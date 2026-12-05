using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 运行时 UI 字体统一入口：所有 uGUI Text 都用 Unity 自带的 LegacyRuntime.ttf（UIFont.Default）。
/// LegacyRuntime 本身没有中文字形，中文靠操作系统字体回退显示（Windows 一般是微软雅黑 / 宋体）。
///
/// 代码创建的界面直接取 UIFont.Default。场景和预制体里的 Text（还引用着手写体 MEllybO0_fONt）不改 YAML，
/// 由自动创建的 [UIFont] 物体在运行时覆盖：每次加载场景时扫一遍全部 Text（含未激活的），之后每 sweepInterval 秒
/// （不受 timeScale 影响）再扫一遍新出现的 Text：换字体，并把 LocTable.StaticTexts 里写死的英文换成当前语言。
/// 纸面装饰用的 DoodleStrokeFont 是线条画的字，不受影响。
/// </summary>
public class UIFont : MonoBehaviour
{
    /// <summary>新 Text 的扫描间隔（秒，实时）。</summary>
    public static float sweepInterval = 0.5f;

    static Font font;
    static UIFont instance;

    /// <summary>运行时 UI 用的字体（Unity 自带 LegacyRuntime.ttf）。</summary>
    public static Font Default
    {
        get
        {
            if (font == null) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            return font;
        }
    }

    readonly HashSet<int> processed = new HashSet<int>();
    float nextSweep;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        font = null;
        instance = null;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (instance != null) return;
        GameObject go = new GameObject("[UIFont]");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<UIFont>();
    }

    void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        Loc.LanguageChanged += OnLanguageChanged;
        SweepAll(true);
    }

    void OnDisable()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Loc.LanguageChanged -= OnLanguageChanged;
    }

    void OnSceneLoaded(Scene s, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single) processed.Clear();
        SweepAll(true);
    }

    void OnLanguageChanged()
    {
        // 已经翻译过的静态文字不再是英文原文，这里只能处理还没碰过的；菜单的切换按钮会重新加载场景
        processed.Clear();
        SweepAll(true);
    }

    void Update()
    {
        if (Time.unscaledTime < nextSweep) return;
        nextSweep = Time.unscaledTime + Mathf.Max(0.05f, sweepInterval);
        SweepAll(false);
    }

    void SweepAll(bool includeInactive)
    {
        Text[] texts = FindObjectsByType<Text>(includeInactive ? FindObjectsInactive.Include : FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < texts.Length; i++) Apply(texts[i]);
    }

    /// <summary>换成统一字体；第一次碰到这个 Text 时顺便翻译写死的英文。</summary>
    void Apply(Text t)
    {
        if (t == null) return;
        Font f = Default;
        if (f != null && t.font != f) t.font = f;
        if (!processed.Add(t.GetInstanceID())) return;
        string tr = Loc.TranslateStatic(t.text);
        if (tr != null && tr != t.text) t.text = tr;
    }

    /// <summary>给代码创建的界面用：把 root 下所有 Text 换成统一字体。</summary>
    public static void ApplyTo(GameObject root)
    {
        if (root == null) return;
        Font f = Default;
        foreach (Text t in root.GetComponentsInChildren<Text>(true))
            if (t.font != f) t.font = f;
    }
}
