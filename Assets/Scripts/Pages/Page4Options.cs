using UnityEngine;

/// <summary>
/// 第 4 页新内容的开关（12-07，等 Lin 决定），默认全部关闭；关着时玩法和以前完全一样。
/// 在调试面板（` 或 F12）里打开，本次运行里重开一局也保持；退出 Play 模式 / 重启游戏恢复关闭。
/// 想默认打开：把 DefaultXxx 改成 true（或改 PageDirector 上对应字段的默认值）。
/// </summary>
public static class Page4Options
{
    static readonly bool DefaultRedPenBoss = false;
    static readonly bool DefaultEnemies = false;

    static bool redPenBoss;
    static bool enemies;

    /// <summary>第 4 页 Boss 换成红笔阅卷老师（T29），试卷背面多出红笔批改痕迹。</summary>
    public static bool RedPenBoss
    {
        get { return redPenBoss || (PageDirector.Instance != null && PageDirector.Instance.useRedPenBoss); }
        set
        {
            redPenBoss = value;
            if (PageDirector.Instance != null) PageDirector.Instance.useRedPenBoss = value;
        }
    }

    /// <summary>涂改带小车、选择题方框加入第 4 页的刷怪表（T30）。进入第 4 页时生效。</summary>
    public static bool Enemies
    {
        get { return enemies || (PageDirector.Instance != null && PageDirector.Instance.usePage4Enemies); }
        set
        {
            enemies = value;
            if (PageDirector.Instance != null) PageDirector.Instance.usePage4Enemies = value;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { redPenBoss = DefaultRedPenBoss; enemies = DefaultEnemies; }
}
