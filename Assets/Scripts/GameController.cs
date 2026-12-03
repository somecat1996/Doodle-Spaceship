using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using System.Xml;
using System.IO;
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

    [Header("刷怪加速")]
    [Tooltip("每经过这么多秒，生成速率增加一个基础速率（线性增长）。0 = 不加速")]
    public float spawnRampSeconds = 30f;
    [Tooltip("生成间隔的下限（秒）")]
    public float minGenerateTime = 1f;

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

    int wallet;
    int score;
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
        LoadXml();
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
            if (!pause && Time.timeScale > 0f)
                UpdateSpawning(Time.deltaTime);

            if (Input.GetKeyUp(KeyCode.Escape))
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
        List<string> names = new List<string>();
        if (enemyList != null)
            foreach (GameObject e in enemyList)
                names.Add(e != null ? e.name : "");
        int seed = spawnSeed != 0 ? spawnSeed : System.Environment.TickCount;
        spawnDirector = new SpawnDirector(spawnSettings, names, generateTime, spawnRampSeconds, minGenerateTime, seed);
        aliveEnemies.Clear();
        if (countdownImage != null) countdownImageColor = countdownImage.color;
        if (countdownText != null) countdownTextColor = countdownText.color;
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
            countdownImage.color = alert ? spawnSettings.warningColor : countdownImageColor;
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
            countdownText.color = alert ? spawnSettings.warningColor : countdownTextColor;
        }
    }

    void GenerateOneEnemy(int index)
    {
        if (enemyList == null || index < 0 || index >= enemyList.Length || enemyList[index] == null) return;
        if (birthPoint == null || birthPoint.Length == 0 || endRange == null || endRange.Length < 2) return;

        Transform birth = birthPoint[Random.Range(0, birthPoint.Length)];
        GameObject tmp = Instantiate(enemyList[index], birth.position, birth.rotation);
        Enemy enemy = tmp.GetComponent<Enemy>();
        if (enemy != null)
            enemy.SetPosition(new Vector3(endRange[0].x + (endRange[1].x-endRange[0].x) * Random.value, endRange[0].y + (endRange[1].y - endRange[0].y) * Random.value, 0));
        aliveEnemies.Add(tmp);
    }

    public void End()
    {
        SaveWallet();
        scoreText.text = "SCORE: " + score.ToString();
        endPanel.SetActive(true);
        activePanel.SetActive(false);
        end = true;
    }

    public void Back()
    {
        Time.timeScale = 1;
        SceneManager.LoadScene(0);
    }

    public void Restart()
    {
        Time.timeScale = 1;
        SceneManager.LoadScene(1);
    }

    public void Pause()
    {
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

    void LoadXml()
    {
        // string path = Application.dataPath + "/data.xml";
        string path = Path.Combine(Application.streamingAssetsPath, "data.xml");
        XmlDocument xml = new XmlDocument();
        xml.Load(path);
        ShipSaveData.Migrate(xml); // 旧存档（speed/acceleration）在内存中迁移为 ink/inkRegen
        XmlNode root = xml.SelectSingleNode("data");
        XmlNode activeSettings = root.SelectSingleNode("ActiveSettings");
        XmlNode shipSettings = root.SelectSingleNode("ShipSettings");
        XmlNode skillSettings = root.SelectSingleNode("SkillSettings");


        string activeShip = activeSettings.SelectSingleNode("ActiveShip").InnerText;
        string activeSkill = activeSettings.SelectSingleNode("ActiveSkill").InnerText;
        wallet = int.Parse(activeSettings.SelectSingleNode("Money").InnerText);
        text.text = wallet.ToString();

        InitShip((XmlElement)shipSettings.SelectSingleNode(activeShip));
        skillManager.ActiveSkill(activeSkill);
        
        foreach (XmlElement skillElement in skillSettings.ChildNodes)
        {
            skillManager.InitSkill(skillElement);
        }
    }

    void SaveWallet()
    {
        // string path = Application.dataPath + "/data.xml";
        string path = Path.Combine(Application.streamingAssetsPath, "data.xml");
        XmlDocument xml = new XmlDocument();
        xml.Load(path);
        XmlNode root = xml.SelectSingleNode("data");
        XmlNode activeSettings = root.SelectSingleNode("ActiveSettings");
        activeSettings.SelectSingleNode("Money").InnerText = wallet.ToString();

        xml.Save(path);
    }

    // 实时跟随鼠标后 speed 只用于估算朝向（PlayerController.FollowMouse 中归一化移动速度），
    // 不再来自存档；acceleration 已完全不用。
    const float FollowSpeedReference = 10f;
    const float FollowAccelerationUnused = 0f;

    void InitShip(XmlElement settings)
    {
        int health = int.Parse(settings.SelectSingleNode("health").InnerText) + int.Parse(((XmlElement)settings.SelectSingleNode("health")).GetAttribute("upgrade")) * int.Parse(((XmlElement)settings.SelectSingleNode("health")).GetAttribute("level"));
        int shield = int.Parse(settings.SelectSingleNode("shield").InnerText) + int.Parse(((XmlElement)settings.SelectSingleNode("shield")).GetAttribute("upgrade")) * int.Parse(((XmlElement)settings.SelectSingleNode("shield")).GetAttribute("level"));
        float maxInk = ShipSaveData.ReadStat(settings, ShipSaveData.InkNode);
        float inkRegen = ShipSaveData.ReadStat(settings, ShipSaveData.InkRegenNode);

        GameObject ship = Instantiate(shipPrefabDict[settings.GetAttribute("name")], Vector3.zero, Quaternion.Euler(0, 0, 0));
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

        ink.maxInk = Mathf.Max(0.1f, maxInk);
        ink.inkRegenPerSecond = Mathf.Max(0f, inkRegen);
        RefillInk(ink);
    }

    /// <summary>
    /// 开局时让墨水按新的上限装满。InkSystem 在 Awake 中按旧的 maxInk 装满，且没有公开接口修改当前墨水，
    /// 这里通过反射写入私有字段 ink；字段不存在（被改名）时跳过，墨水会自然恢复到新上限。
    /// </summary>
    static void RefillInk(InkSystem ink)
    {
        System.Reflection.FieldInfo field = typeof(InkSystem).GetField("ink",
            System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
        if (field != null && field.FieldType == typeof(float))
            field.SetValue(ink, ink.maxInk);
    }

    public void AddMoney(int n)
    {
        wallet += n;
        text.text = wallet.ToString();

        score += 1;
    }

    public bool UseSkill(int p)
    {
        if (wallet > p)
        {
            wallet -= p;
            text.text = wallet.ToString();
            return true;
        }
        else
            return false;
    }
}
