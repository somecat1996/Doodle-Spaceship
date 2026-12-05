using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 战斗中记录图鉴（T14）：Main 场景自动创建 [Codex]。
/// - 普通敌人生成时（BasicEnemy.SpawnInitialized）、Boss 出现时（每秒查一次）记"遇到"，第一次遇到时存图片。
/// - 击杀（CombatEvents.OnEnemyKilled）、倒戈（OnEnemyTurned）累加统计；拿到模组 / 装备（OnModPicked）解锁。
/// - 写存档：一局结束时、离开场景时、关游戏时（不在每次击杀时写盘）。
/// </summary>
public class CodexTracker : MonoBehaviour
{
    const string TargetSceneName = "Main";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryCreate(SceneManager.GetActiveScene());
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode) { TryCreate(scene); }

    static void TryCreate(Scene scene)
    {
        if (!scene.IsValid() || scene.name != TargetSceneName) return;
        if (FindAnyObjectByType<CodexTracker>() != null) return;
        GameObject go = new GameObject("[Codex]");
        SceneManager.MoveGameObjectToScene(go, scene);
        go.AddComponent<CodexTracker>();
    }

    bool dirty;
    bool endSaved;
    float bossCheck;
    readonly HashSet<string> capturedThisRun = new HashSet<string>();

    void OnEnable()
    {
        BasicEnemy.SpawnInitialized += HandleSpawn;
        CombatEvents.OnEnemyKilled += HandleKilled;
        CombatEvents.OnEnemyTurned += HandleTurned;
        CombatEvents.OnModPicked += HandleMod;
    }

    void OnDisable()
    {
        BasicEnemy.SpawnInitialized -= HandleSpawn;
        CombatEvents.OnEnemyKilled -= HandleKilled;
        CombatEvents.OnEnemyTurned -= HandleTurned;
        CombatEvents.OnModPicked -= HandleMod;
        Flush();
    }

    void OnApplicationQuit() { Flush(); }

    void Update()
    {
        bossCheck -= Time.unscaledDeltaTime;
        if (bossCheck <= 0f)
        {
            bossCheck = 1f;
            foreach (PageBoss b in FindObjectsByType<PageBoss>(FindObjectsSortMode.None))
                Seen(b.gameObject);
        }
        GameController gc = TargetService.GameController;
        if (!endSaved && gc != null && gc.IsEnded)
        {
            endSaved = true;
            Flush();
        }
    }

    void Flush()
    {
        if (!dirty) return;
        dirty = false;
        SaveSystem.Save();
    }

    void Seen(GameObject go)
    {
        string key = CodexData.KeyOf(go);
        if (key == null) return;
        if (CodexData.MarkSeen(key)) dirty = true;
        if (capturedThisRun.Add(key)) CodexData.CapturePortrait(key, go);
    }

    void HandleSpawn(BasicEnemy e)
    {
        if (e == null || e.GetComponentInParent<PageBoss>() != null) return;
        Seen(e.gameObject);
    }

    void HandleKilled(Vector3 pos, GameObject enemy)
    {
        string key = CodexData.KeyOf(enemy);
        if (key == null) return;
        CodexData.AddKill(key);
        dirty = true;
    }

    void HandleTurned(BasicEnemy e)
    {
        string key = e != null ? CodexData.KeyOf(e.gameObject) : null;
        if (key == null) return;
        CodexData.AddTurned(key);
        dirty = true;
    }

    void HandleMod(RunMod mod)
    {
        if (mod == null || string.IsNullOrEmpty(mod.id)) return;
        CodexData.MarkMod(mod.id);
        dirty = true;
    }
}
