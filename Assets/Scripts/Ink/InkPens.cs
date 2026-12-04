using UnityEngine;

/// <summary>笔（局内 Pen 槽）：决定墨线碰到子弹/敌人时的效果。画圈对所有笔都一样。</summary>
public enum PenType
{
    Pencil = 0,          // 默认：反弹子弹
    Fountain = 1,        // 钢笔：不反弹子弹，敌人碰到墨线受伤
    Highlighter = 2,     // 荧光笔：子弹吸附在线上滑到末端，再沿切线飞出
    CorrectionTape = 3,  // 修正带：白色实墙，挡敌人和子弹（子弹消失）
}

/// <summary>一支笔的外观和消耗参数。</summary>
[System.Serializable]
public class PenStyle
{
    [Tooltip("墨线颜色（Pencil 使用 InkSystem.inkColor，忽略此项）")]
    public Color color = Color.black;
    [Tooltip("显示线宽倍率（乘在 InkSystem.lineWidth 上）")]
    public float widthMult = 1f;
    [Tooltip("碰撞半径倍率（乘在 InkSystem.edgeRadius 上）")]
    public float colliderMult = 1f;
    [Tooltip("留存时间倍率（乘在 InkSystem.strokeLifetime 上）")]
    public float lifetimeMult = 1f;
    [Tooltip("墨水消耗倍率：每画 1 单位长度消耗的墨水")]
    public float inkCostMult = 1f;
    [Tooltip("是否贴墨迹纹理（关闭时纯色，适合半透明/白色）")]
    public bool useInkTexture = true;

    public PenStyle() { }

    public PenStyle(Color color, float widthMult, float colliderMult, float lifetimeMult, float inkCostMult, bool useInkTexture)
    {
        this.color = color;
        this.widthMult = widthMult;
        this.colliderMult = colliderMult;
        this.lifetimeMult = lifetimeMult;
        this.inkCostMult = inkCostMult;
        this.useInkTexture = useInkTexture;
    }
}

/// <summary>
/// 四支笔的参数，由 InkSystem 在 Awake 时挂在自己身上（不改场景）。
/// 当前用哪支笔由 RunStats.pen 决定（见 InkSystem.CurrentPen）。
/// </summary>
public class InkPens : MonoBehaviour
{
    [Header("外观与消耗")]
    public PenStyle pencil = new PenStyle(new Color(0.08f, 0.12f, 0.38f, 1f), 1f, 1f, 1f, 1f, true);
    public PenStyle fountain = new PenStyle(new Color(0.03f, 0.08f, 0.5f, 1f), 1.15f, 1f, 1f, 1f, true);
    public PenStyle highlighter = new PenStyle(new Color(1f, 0.95f, 0.1f, 0.5f), 3f, 2.5f, 1f, 1f, false);
    public PenStyle correctionTape = new PenStyle(new Color(0.99f, 0.99f, 0.97f, 1f), 2.6f, 2f, 1.75f, 1.8f, false);

    [Header("Fountain Pen：敌人碰到墨线受伤")]
    [Tooltip("每次接触造成的伤害")]
    public int fountainDamage = 1;
    [Tooltip("同一笔对同一敌人两次伤害的最短间隔（秒）")]
    public float fountainHitCooldown = 1f;
    [Tooltip("敌人半径（取碰撞体包围盒较短半边）之外再加的判定距离")]
    public float fountainHitPadding = 0.1f;
    [Tooltip("找不到碰撞体时使用的敌人半径")]
    public float fallbackEnemyRadius = 0.3f;

    [Header("Highlighter：子弹沿线滑行")]
    [Tooltip("滑行速度 = 子弹速度 × 此倍率")]
    public float slideSpeedMult = 1.5f;
    [Tooltip("滑到末端飞出后，忽略墨线的时间（秒）")]
    public float launchLockTime = 0.3f;
    [Tooltip("单颗子弹最长滑行时间（秒），超时直接从当前位置飞出")]
    public float maxSlideTime = 3f;

    [Header("Correction Tape：实墙")]
    [Tooltip("敌人与墙之间保持的额外距离")]
    public float tapeEnemyPadding = 0.05f;
    [Tooltip("墙的描边颜色（白色在纸上不明显，加一圈灰边）")]
    public Color tapeOutlineColor = new Color(0.55f, 0.56f, 0.62f, 1f);
    [Tooltip("描边比墙宽出的比例")]
    public float tapeOutlineExtra = 0.35f;

    public PenStyle Style(PenType pen)
    {
        switch (pen)
        {
            case PenType.Fountain: return fountain;
            case PenType.Highlighter: return highlighter;
            case PenType.CorrectionTape: return correctionTape;
            default: return pencil;
        }
    }

    /// <summary>F5 调试用：下一支笔。</summary>
    public static PenType Next(PenType pen)
    {
        return (PenType)(((int)pen + 1) % 4);
    }
}
