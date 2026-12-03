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

    public GameObject activePanel;
    public GameObject pausePanel;
    public GameObject endPanel;
    public Text text;
    public Text scoreText;

    public Image countdownImage;
    public Text countdownText;

    float generateTimer;
    float elapsedTime;       // 本局已进行时间（暂停时不计）
    float currentGenerateTime;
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
        generateTimer = 0;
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
            elapsedTime += Time.deltaTime;
            currentGenerateTime = CurrentGenerateTime();
            generateTimer  -= Time.deltaTime;
            countdownImage.fillAmount = generateTimer / currentGenerateTime;
            countdownText.text = Mathf.Floor(generateTimer).ToString();
            if (generateTimer <= 0)
            {
                GenerateOneEnemy();
                generateTimer = currentGenerateTime;
            }

            if (Input.GetKeyUp(KeyCode.Escape))
            {
                Pause();
            }
        }
    }

    /// <summary>
    /// 当前生成间隔：速率 = 基础速率 × (1 + 已进行时间 / spawnRampSeconds)，
    /// 即间隔 = generateTime / (1 + t / spawnRampSeconds)，且不低于 minGenerateTime。
    /// </summary>
    float CurrentGenerateTime()
    {
        if (spawnRampSeconds <= 0f) return generateTime;
        float t = generateTime / (1f + elapsedTime / spawnRampSeconds);
        return Mathf.Max(Mathf.Min(minGenerateTime, generateTime), t);
    }

    void GenerateOneEnemy()
    {
        Transform birth = birthPoint[Random.Range(0, birthPoint.Length)];
        GameObject tmp = Instantiate(enemyList[Random.Range(0, enemyList.Length)], birth.position, birth.rotation);
        tmp.GetComponent<Enemy>().SetPosition(new Vector3(endRange[0].x + (endRange[1].x-endRange[0].x) * Random.value, endRange[0].y + (endRange[1].y - endRange[0].y) * Random.value, 0));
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
