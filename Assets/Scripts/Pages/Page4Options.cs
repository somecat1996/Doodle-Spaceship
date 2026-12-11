using UnityEngine;

/// <summary>
/// 第 4 页新内容的开关。12-11 Lin 定了（PLAYTEST 第 37 条）：默认全部打开——第 4 页 Boss 是红笔阅卷老师，
/// 涂改带小车、选择题方框加入第 4 页刷怪表。
/// 在调试面板（` 或 F12）里可以关掉 / 再打开，本次运行里重开一局也保持；退出 Play 模式 / 重启游戏恢复默认（打开）。
/// 不存档：PlayerPrefs / 存档里没有这两个开关，所以不会有旧存档把它们盖回关闭。
/// 默认值只看这里的 DefaultXxx；PageDirector 上的 useRedPenBoss / usePage4Enemies 保持 false，
/// 它们只是"在 Inspector 里额外强制打开"用（读取时两者取或），设成 true 会让调试面板关不掉。
/// </summary>
public static class Page4Options
{
    static readonly bool DefaultRedPenBoss = true;
    static readonly bool DefaultEnemies = true;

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
