using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[System.Serializable]
public struct ShipPrefab
{
    public string name;
    public GameObject prefab;
}

public class GameController : MonoBehaviour
{
    public GameObject[] enemyList;
    public ShipPrefab[] shipPrefabs;
    public Transform[] birthPoint;
    public Vector2[] endRange;
    public float generateTime;

    [Header("敌人降落（T4）")]
    [Tooltip("普通敌人和 Boss 召唤的小怪从上方降落：阴影、下落、落地冲击、落点离玩家的最短距离等")]
    public DropInSettings dropIn = new DropInSettings();

    [Header("刷怪加速")]
    [Tooltip("每经过这么多秒，生成速率增加一个基础速率（线性增长）。0 = 不加速")]
    public float spawnRampSeconds = 90f;
    [Tooltip("生成间隔的下限（秒）")]
    public float minGenerateTime = 2.5f;

    [Header("波次与解锁")]
    [Tooltip("解锁时间/权重/小高峰/同屏上限等参数。解锁表按预制体名称匹配，查不到的用默认值")]
    public SpawnSettings spawnSettings = new SpawnSettings();
    [Tooltip("随机种子，0 = 每局随机")]
    public int spawnSeed = 0;

    public GameObject activePanel;
    public GameObject pausePanel;
    public GameObject endPanel;
    public Text text;
    public Text scoreText;

    public Image countdownImage;
    public Text countdownText;

    SpawnDirector spawnDirector;                                   // 刷怪调度（纯 C#）
    readonly List<GameObject> aliveEnemies = new List<GameObject>(); // 本控制器生成且仍存活的敌人
    readonly List<int> spawnBuffer = new List<int>();
    Color countdownImageColor = Color.white;
    Color countdownTextColor = Color.white;
    Dictionary<string, GameObject> shipPrefabDict;
    SkillManager skillManager;

    bool pause;
    bool end;
    bool walletLoaded;  // 已从存档读到开局金币（没读到之前不能结算，否则会把存档金币写成 0）
    bool walletSettled; // 本局金币是否已经写进存档（结算 / 从暂停菜单退出 / 重开，只结算一次）

    // ===== 纸页结构钩子（PageDirector 使用）=====
    /// <summary>是否推进普通刷怪。纸页的 Boss 阶段/翻页时关闭。</summary>
    public bool SpawningEnabled { get; set; } = true;
    /// <summary>本局是否已结束（结算面板已打开）。</summary>
    public bool IsEnded { get { return end; } }
    /// <summary>是否处于 Esc 暂停。</summary>
    public bool IsPaused { get { return pause; } }
    SpawnSettings activeSpawnSettings;   // 当前页使用的刷怪参数（null = 用 spawnSettings）
    float spawnIntervalMultiplier = 1f;  // 调参面板（F9）设置的生成间隔倍率，只在本局有效

    /// <summary>调参面板用：生成间隔倍率（默认 1），立即作用于当前刷怪，换页重建刷怪后保留。</summary>
    public float SpawnIntervalMultiplier
    {
        get { return spawnIntervalMultiplier; }
        set
        {
            spawnIntervalMultiplier = Mathf.Max(0.05f, value);
            if (spawnDirector != null) spawnDirector.SetIntervalMultiplier(CombinedIntervalMultiplier);
        }
    }
    float modSpawnIntervalMultiplier = 1f; // 局内模组（Doodle Master）设置的生成间隔倍率，和调参面板的倍率相乘

    /// <summary>局内模组用：生成间隔倍率（默认 1，Doodle Master 为 0.75），与调参面板的倍率相乘，换页后保留。</summary>
    public float ModSpawnIntervalMultiplier
    {
        get { return modSpawnIntervalMultiplier; }
        set
        {
            modSpawnIntervalMultiplier = Mathf.Max(0.05f, value);
            if (spawnDirector != null) spawnDirector.SetIntervalMultiplier(CombinedIntervalMultiplier);
        }
    }
    float CombinedIntervalMultiplier { get { return spawnIntervalMultiplier * modSpawnIntervalMultiplier; } }
    float activeIntervalScale = 1f;      // 当前页的生成间隔倍率
    bool enemyListMerged;
    bool countdownColorsCaptured;

    int wallet;
    int score;
    // 目标服务：敌人加钱等通过 TargetService 取 GameController
    void OnEnable()
    {
        TargetService.RegisterGameController(this);
    }

    void OnDisable()
    {
        TargetService.UnregisterGameController(this);
    }

    // Start is called before the first frame update
    void Start()
    {
        shipPrefabDict = new Dictionary<string, GameObject>();
        for (int i = 0; i < shipPrefabs.Length; i++)
        {
            if (!shipPrefabDict.ContainsKey(shipPrefabs[i].name))
            {
                shipPrefabDict.Add(shipPrefabs[i].name, shipPrefabs[i].prefab);
            }
        }
        skillManager = GameObject.FindGameObjectWithTag("SkillManager").GetComponent<SkillManager>();
        InitSpawner();
        LoadSave();
        SettingsPanel.CreatePauseButton(pausePanel); // 暂停菜单里的"设置"（T11）
        pause = false;
        end = false;

        score = 0;
    }

    // Update is called once per frame
    void Update()
    {
        if (!end)
        {
            // 暂停（timeScale = 0）时不推进刷怪计时
            if (!pause && Time.timeScale > 0f && SpawningEnabled)
                UpdateSpawning(Time.deltaTime);

            // 设置面板打开时 Esc 只关设置面板，不切换暂停
            if (Input.GetKeyUp(KeyCode.Escape) && !SettingsPanel.IsOpen && SettingsPanel.ClosedByEscapeFrame != Time.frameCount)
            {
                Pause();
            }
        }
    }

    // ===== 刷怪：波次 + 解锁 =====
    // 生成间隔仍是 generateTime / (1 + t / spawnRampSeconds)，下限 minGenerateTime；
    // 在此之上由 SpawnDirector 加入：按时间解锁、按权重选怪、周期小高峰（含预警和喘息）、同屏上限。

    void InitSpawner()
    {
        // 不改场景：把 Resources/ExtraEnemies 名单里的敌人（目前是 Dog）追加到 enemyList 末尾
        if (!enemyListMerged)
        {
            enemyList = ExtraEnemyRoster.Merge(enemyList);
            enemyListMerged = true;
        }
        List<string> names = new List<string>();
        if (enemyList != null)
            foreach (GameObject e in enemyList)
                names.Add(e != null ? e.name : "");
        int seed = spawnSeed != 0 ? spawnSeed : System.Environment.TickCount;
        SpawnSettings settings = ActiveSpawnSettings;
        float scale = Mathf.Max(0.05f, activeIntervalScale);
        spawnDirector = new SpawnDirector(settings, names, generateTime * scale, spawnRampSeconds, minGenerateTime * scale, seed);
        spawnDirector.SetIntervalMultiplier(CombinedIntervalMultiplier);
        aliveEnemies.Clear();
        // 只在第一次记录原始颜色（换页重建刷怪时 UI 可能还是预警红色）
        if (!countdownColorsCaptured)
        {
            countdownColorsCaptured = true;
            if (countdownImage != null) countdownImageColor = countdownImage.color;
            if (countdownText != null) countdownTextColor = countdownText.color;
        }
    }

    SpawnSettings ActiveSpawnSettings { get { return activeSpawnSettings ?? spawnSettings; } }

    /// <summary>
    /// 纸页结构：用新的刷怪参数从 0 秒重新开始刷怪（解锁、高峰、加速都重新计时），并打开刷怪。
    /// settings 为 null 时用 Inspector 里的 spawnSettings；intervalScale 乘到 generateTime 和 minGenerateTime 上。
    /// </summary>
    public void RestartSpawner(SpawnSettings settings, float intervalScale)
    {
        activeSpawnSettings = settings;
        activeIntervalScale = intervalScale;
        InitSpawner();
        SpawningEnabled = true;
    }

    /// <summary>关闭刷怪时把倒计时 UI 清成"空闲"样子。</summary>
    public void ShowSpawnerIdle()
    {
        if (countdownImage != null)
        {
            countdownImage.fillAmount = 0f;
            countdownImage.color = countdownImageColor;
        }
        if (countdownText != null)
        {
            countdownText.text = "-";
            countdownText.color = countdownTextColor;
        }
    }

    void UpdateSpawning(float dt)
    {
        if (spawnDirector == null) InitSpawner();

        aliveEnemies.RemoveAll(e => e == null); // Destroy 后的对象判等为 null
        spawnDirector.Tick(dt, aliveEnemies.Count, spawnBuffer);
        for (int i = 0; i < spawnBuffer.Count; i++)
            GenerateOneEnemy(spawnBuffer[i]);

        UpdateCountdownUI();
    }

    /// <summary>
    /// 复用倒计时 UI：普通/喘息阶段显示下一次生成的倒计时；
    /// 预警阶段变红并显示 "!3"、"!2"…；高峰中显示 "!!"，填充表示剩余数量。
    /// </summary>
    void UpdateCountdownUI()
    {
        bool alert = spawnDirector.IsAlert;
        if (countdownImage != null)
        {
            countdownImage.fillAmount = spawnDirector.CountdownFill;
            countdownImage.color = alert ? ActiveSpawnSettings.warningColor : countdownImageColor;
        }
        if (countdownText != null)
        {
            switch (spawnDirector.CurrentPhase)
            {
                case SpawnDirector.Phase.Warning:
                    countdownText.text = "!" + spawnDirector.WarningSecondsLeft;
                    break;
                case SpawnDirector.Phase.Surge:
                    countdownText.text = "!!";
                    break;
                default:
                    countdownText.text = spawnDirector.CountdownSeconds.ToString();
                    break;
            }
            countdownText.color = alert ? ActiveSpawnSettings.warningColor : countdownTextColor;
        }
    }

    void GenerateOneEnemy(int index)
    {
        if (enemyList == null || index < 0 || index >= enemyList.Length || enemyList[index] == null) return;
        if (birthPoint == null || birthPoint.Length == 0 || endRange == null || endRange.Length < 2) return;

        Transform birth = birthPoint[Random.Range(0, birthPoint.Length)];
        GameObject tmp;
        if (dropIn != null && dropIn.enabled)
        {
            // 降落：在可玩区域内挑一个离玩家足够远的落点（EnemyDropIn）
            tmp = EnemyDropIn.Spawn(enemyList[index], birth.position, EnemyDropIn.PickLanding(null));
        }
        else
        {
            tmp = Instantiate(enemyList[index], birth.position, birth.rotation);
            Enemy enemy = tmp.GetComponent<Enemy>();
            if (enemy != null)
                enemy.SetPosition(new Vector3(endRange[0].x + (endRange[1].x-endRange[0].x) * Random.value, endRange[0].y + (endRange[1].y - endRange[0].y) * Random.value, 0));
        }
        if (tmp != null) aliveEnemies.Add(tmp);
    }

    public void End()
    {
        SettleWallet();
        scoreText.text = Loc.Format("ui.score", score);
        endPanel.SetActive(true);
        activePanel.SetActive(false);
        end = true;
    }

    // 暂停菜单和结算面板的 Back / Restart 按钮都走这里：没结算过（从暂停菜单直接退出 / 重开）时先把本局金币存下
    public void Back()
    {
        SettleWallet();
        Time.timeScale = 1;
        SceneManager.LoadScene(0);
    }

    public void Restart()
    {
        SettleWallet();
        Time.timeScale = 1;
        SceneManager.LoadScene(1);
    }

    public void Pause()
    {
        if (pause && SettingsPanel.Current != null) SettingsPanel.Current.Close(); // 继续游戏时顺手关掉设置
        if (pause)
        {
            pausePanel.SetActive(false);
            activePanel.SetActive(true);
            Time.timeScale = 1;
            pause = false;
        }
        else
        {
            pausePanel.SetActive(true);
            activePanel.SetActive(false);
            Time.timeScale = 0;
            pause = true;
        }
    }

    // 存档统一由 SaveSystem 读写（persistentDataPath/save.json），与菜单共用同一份数据
    void LoadSave()
    {
        SaveData data = SaveSystem.Data;
        wallet = data.coins;
        walletLoaded = true;
        text.text = wallet.ToString();

        InitShip(data.GetShip(data.activeShip));
        skillManager.ActiveSkill(data.activeSkill);

        foreach (SkillSave skill in data.skills)
        {
            skillManager.InitSkill(skill);
        }
    }

    /// <summary>
    /// 把本局金币写进存档，每局只执行一次（正常结算、从暂停菜单退出或重开共用）。
    /// wallet = 开局读到的金币 + 本局赚到的，SetCoins 写的是总数而不是增量，所以即使重复调用也不会多加。
    /// </summary>
    void SettleWallet()
    {
        if (walletSettled) return;
        walletSettled = true;
        SaveSystem.SetCoins(wallet);
    }

    /// <summary>一局中途直接关窗（Alt+F4 / 编辑器停止 Play）：本局金币也结算一次（Lin 12-05 决定）。</summary>
    void OnApplicationQuit()
    {
        if (walletLoaded) SettleWallet();
    }

    // 实时跟随鼠标后 speed 只用于估算朝向（PlayerController.FollowMouse 中归一化移动速度），
    // 不再来自存档；acceleration 已完全不用。
    const float FollowSpeedReference = 10f;
    const float FollowAccelerationUnused = 0f;

    void InitShip(ShipSave settings)
    {
        if (settings == null)
        {
            Debug.LogError("[GameController] Active ship not found in save.");
            return;
        }
        int health = Mathf.RoundToInt(settings.health.Value);
        int shield = Mathf.RoundToInt(settings.shield.Value);
        float maxInk = settings.ink.Value;
        float inkRegen = settings.inkRegen.Value;

        GameObject prefab;
        if (!shipPrefabDict.TryGetValue(settings.name, out prefab) || prefab == null)
        {
            Debug.LogError("[GameController] No prefab for ship " + settings.name);
            return;
        }
        GameObject ship = Instantiate(prefab, Vector3.zero, Quaternion.Euler(0, 0, 0));
        ship.GetComponent<Player>().Init(health, shield, FollowSpeedReference, FollowAccelerationUnused);

        StartCoroutine(ApplyInkStats(maxInk, inkRegen));
    }

    /// <summary>
    /// 把飞船的墨水属性写入墨线系统。InkSystem 在场景加载后自动创建，通常此时已存在；
    /// 若还没创建（或被禁用），最多等待若干帧，仍没有就放弃（墨线系统使用自身默认值）。
    /// </summary>
    IEnumerator ApplyInkStats(float maxInk, float inkRegen)
    {
        const int maxWaitFrames = 10;
        for (int i = 0; i < maxWaitFrames && InkSystem.Instance == null; i++)
            yield return null;

        InkSystem ink = InkSystem.Instance;
        if (ink == null) yield break;

        // 开局按新上限装满墨水
        ink.SetInkStats(maxInk, inkRegen, true);
    }

    /// <summary>本局当前金币（开局读到的 + 本局赚的；测试用）。</summary>
    public int Wallet { get { return wallet; } }

    public void AddMoney(int n)
    {
        wallet += n;
        text.text = wallet.ToString();

        score += 1;
    }
}
