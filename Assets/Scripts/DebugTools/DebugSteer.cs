using UnityEngine;

/// <summary>
/// 自动测试用的"假鼠标"：Active 时飞船跟随 Target 而不是鼠标，PenHeld 相当于按住画线键。
/// 只有测试脚本（压力测试 T28）会打开；正常游戏里 Active 一直是 false，不影响任何行为。
/// </summary>
public static class DebugSteer
{
    public static bool Active;
    public static Vector2 Target;
    public static bool PenHeld;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { Active = false; PenHeld = false; Target = Vector2.zero; }
}
