using System;
using UnityEngine;

/// <summary>
/// 打击反馈（T17）的全部参数。挂在 Main 场景自动创建的 [HitFeedback] 上（Inspector 可调，运行时生效）；
/// enabled = false 整体关闭。震屏类的效果（目前没有新增震屏）照常乘 GameSettings.Shake。
/// </summary>
[Serializable]
public class FeedbackSettings
{
    [Tooltip("总开关：关掉后所有打击反馈都不出现（顿帧也不顿）")]
    public bool enabled = true;
    [Tooltip("同时最多几个特效（星形、碎屑、描边、V 形墨点），超出的不生成；画圈加粗和飞船受伤闪烁不受限。0 = 不限")]
    public int maxActiveFx = 300;

    [Header("敌人被击中：墨线描边加粗 + 小星形")]
    public bool enemyHit = true;
    [Tooltip("描边：在敌人身后放一份放大的墨色剪影")]
    public float hitOutlineScale = 1.18f;
    public Color hitOutlineColor = new Color(0.08f, 0.08f, 0.1f, 0.9f);
    [Tooltip("描边 / 闪的持续时间（秒，游戏时间）")]
    public float hitFlashTime = 0.15f;
    [Tooltip("小星形大小（世界单位）")]
    public float hitStarSize = 0.45f;
    public Color hitStarColor = new Color(0.1f, 0.1f, 0.12f, 1f);
    public float hitStarTime = 0.15f;

    [Header("Boss 被击中")]
    public bool bossHit = true;
    [Tooltip("打到 Boss 本体时星形缩小成这个比例（本体更轻）；部位、弱点用 1")]
    [Range(0f, 1f)] public float bossBodyScale = 0.6f;

    [Header("敌人被击杀：纸团碎屑 + 顿帧")]
    public bool killDebris = true;
    [Tooltip("碎屑数量")]
    public int debrisCount = 7;
    public float debrisSize = 0.22f;
    public float debrisSpeed = 3.2f;
    public float debrisTime = 0.45f;
    public Color debrisColor = new Color(0.1f, 0.1f, 0.12f, 1f);
    [Tooltip("顿帧（hit stop）：击杀瞬间时间几乎停住一下；一帧内多个击杀只顿一次")]
    public bool hitStop = true;
    [Tooltip("顿帧时长（秒，实时）")]
    public float hitStopDuration = 0.03f;
    [Tooltip("顿帧期间的 timeScale（不用 0：0 会被各系统当成暂停）")]
    [Range(0.001f, 0.5f)] public float hitStopTimeScale = 0.02f;
    [Tooltip("两次顿帧之间至少隔多久（秒，实时）：连续击杀时不会一直顿、整体变慢")]
    public float hitStopCooldown = 0.15f;

    [Header("子弹被反弹：接触点的小 V 形墨点")]
    public bool reflectMark = true;
    public float reflectMarkSize = 0.28f;
    public float reflectMarkTime = 0.35f;
    public Color reflectMarkColor = new Color(0.08f, 0.1f, 0.3f, 0.95f);
    [Tooltip("一帧最多画几个（大量子弹同时反弹时）")]
    public int reflectMarkPerFrame = 6;

    [Header("画圈闭合：圈线加粗后淡出，圈内敌人同步闪")]
    public bool loopFlash = true;
    public float loopWidthFrom = 0.24f;
    public float loopWidthTo = 0.04f;
    public float loopTime = 0.35f;
    public Color loopColor = new Color(0.08f, 0.08f, 0.12f, 0.9f);

    [Header("玩家受伤：屏幕边缘红色铅笔暗角 + 飞船闪烁")]
    public bool playerHurt = true;
    public float vignetteTime = 0.3f;
    public Color vignetteColor = new Color(0.85f, 0.12f, 0.1f, 0.85f);
    [Tooltip("暗角宽度（占屏幕短边的比例）")]
    [Range(0.05f, 0.5f)] public float vignetteWidth = 0.16f;
    public float shipBlinkTime = 0.3f;
    [Tooltip("闪烁频率（次/秒）")]
    public float shipBlinkRate = 16f;
    public Color shipBlinkColor = new Color(1f, 0.25f, 0.2f, 0.8f);

    [Header("连击计数（不影响分数）")]
    public bool combo = true;
    [Tooltip("两次击杀间隔不超过这个时间（秒，游戏时间）算连击")]
    public float comboWindow = 1.2f;
    [Tooltip("连击达到几次才显示")]
    public int comboMin = 3;
    public Color comboColor = new Color(0.12f, 0.12f, 0.16f, 1f);
    public int comboFontSize = 40;

    /// <summary>当前生效的设置（场景里没有 [HitFeedback] 时用默认值）。</summary>
    public static FeedbackSettings Current
    {
        get
        {
            HitFeedback h = HitFeedback.Instance;
            if (h != null && h.settings != null) return h.settings;
            if (fallback == null) fallback = new FeedbackSettings();
            return fallback;
        }
    }

    static FeedbackSettings fallback;
}
