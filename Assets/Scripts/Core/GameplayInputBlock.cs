using UnityEngine;

/// <summary>
/// 选卡（RunManager）和课间（Intermission）共用的"暂时禁用画线和技能"，按引用计数：
/// 第一个 Acquire 记下 InkSystem / SkillManager 原来的 enabled 并关掉，最后一个 Release 才恢复。
/// 以前两边各自保存、恢复 enabled，交接时（课间关闭的下一帧才恢复、同一帧弹出升级选卡）
/// 后打开的一方会把"已被禁用"当成原状态记下，结束后画线和技能就一直是关的。
/// 调用方自己用一个 bool 记住是否持有，保证 Acquire / Release 成对（OnDestroy 时也要 Release）。
/// </summary>
public static class GameplayInputBlock
{
    static int count;
    static InkSystem ink;
    static bool inkWasEnabled;
    static SkillManager skill;
    static bool skillWasEnabled;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        count = 0;
        ink = null;
        skill = null;
    }

    public static bool IsBlocked { get { return count > 0; } }

    public static void Acquire()
    {
        if (count++ > 0) return;
        ink = InkSystem.Instance;
        if (ink != null)
        {
            inkWasEnabled = ink.enabled;
            ink.enabled = false;
        }
        skill = Object.FindAnyObjectByType<SkillManager>();
        if (skill != null)
        {
            skillWasEnabled = skill.enabled;
            skill.enabled = false;
        }
    }

    public static void Release()
    {
        if (count <= 0) return;
        if (--count > 0) return;
        if (ink != null) ink.enabled = inkWasEnabled;
        if (skill != null) skill.enabled = skillWasEnabled;
        ink = null;
        skill = null;
    }
}
