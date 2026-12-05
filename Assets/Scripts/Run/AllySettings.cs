using System;
using UnityEngine;

/// <summary>
/// 倒戈（被画圈策反）的统一参数（T10）。挂在 RunManager.ally 上（Inspector 可调，运行时生效）；
/// 没有 RunManager 时用默认值。倒戈时长、同时倒戈上限在 RunStats（flipDuration / flipCap，模组会改）。
/// </summary>
[Serializable]
public class AllySettings
{
    [Header("统一标记")]
    [Tooltip("倒戈期间身体染成的墨水色")]
    public Color allyColor = new Color(0.22f, 0.45f, 1f, 1f);
    [Tooltip("染色强度：0 = 不染色，1 = 完全变成 allyColor")]
    [Range(0f, 1f)] public float tintStrength = 0.55f;
    [Tooltip("描边（在身体贴图后面放一份放大的蓝色剪影）")]
    public bool outline = true;
    [Tooltip("描边相对原贴图的放大倍数")]
    public float outlineScale = 1.2f;
    public Color outlineColor = new Color(0.15f, 0.35f, 1f, 0.85f);
    [Tooltip("头顶的小涂鸦标记（蓝色小星星）")]
    public bool marker = true;
    [Tooltip("标记在身体顶部之上多高（世界单位）")]
    public float markerHeight = 0.22f;
    [Tooltip("标记大小（世界单位）")]
    public float markerSize = 0.32f;
    [Tooltip("剩余时间低于这个值（秒）时闪烁，提示快结束了")]
    public float blinkTime = 1f;

    [Header("倒戈结束：墨水爆开")]
    [Tooltip("倒戈结束时不再变回敌人，而是墨水爆开（伤害周围原阵营敌人和 Boss）然后消失；关掉 = 变回敌人（旧行为）")]
    public bool burstOnEnd = true;
    [Tooltip("爆开半径（世界单位），模组 Leaky Pen 会乘 RunStats.allyBurstRadiusMult")]
    public float burstRadius = 1.3f;
    [Tooltip("爆开伤害（对普通敌人；Boss 本体按 T1 规则再乘本体倍率），模组会加 RunStats.allyBurstDamageBonus")]
    public int burstDamage = 2;
    [Tooltip("爆开消失时照常掉这个敌人的铅笔屑（倒戈中消失，Yearbook 会翻倍）；关掉 = 不掉")]
    public bool burstDropsShavings = true;
    public Color burstColor = new Color(0.12f, 0.25f, 0.85f, 0.85f);
    [Tooltip("爆开特效时长（秒）")]
    public float burstFxDuration = 0.45f;

    [Header("课本骑士：移动护盾")]
    [Tooltip("站在飞船朝最近威胁方向多远处（世界单位）")]
    public float knightGuardDistance = 1.3f;
    [Tooltip("跟随速度（世界单位/秒）")]
    public float knightFollowSpeed = 7f;
    [Tooltip("挡下多少发敌方子弹后碎掉（碎掉 = 倒戈提前结束）")]
    public int knightBlocks = 6;
    [Tooltip("护盾状态下是否还开火")]
    public bool knightKeepsShooting = false;

    [Header("图钉怪：在敌人密集处布雷")]
    [Tooltip("按图钉间隔的倍率（0.5 = 快一倍）")]
    public float minerPlaceIntervalMultiplier = 0.5f;
    [Tooltip("找\"敌人最密集处\"时统计的半径（世界单位）")]
    public float minerClusterRadius = 1.6f;

    [Header("Dog：反复冲撞")]
    [Tooltip("倒戈时的感应范围（世界单位）")]
    public float dogSensorRange = 6f;
    [Tooltip("一次冲刺持续多久后停下重新找目标（秒）")]
    public float dogDashTime = 0.6f;
    [Tooltip("重新冲刺前的蓄力（秒）")]
    public float dogRewindup = 0.4f;

    [Header("橡皮怪：擦子弹")]
    [Tooltip("发现敌方子弹的距离（世界单位）")]
    public float eraserBulletDetect = 5f;
    [Tooltip("擦掉子弹的半径（世界单位）")]
    public float eraserBulletRadius = 0.5f;
    [Tooltip("追子弹的速度（世界单位/秒）")]
    public float eraserChaseSpeed = 3.5f;

    static readonly AllySettings defaults = new AllySettings();

    /// <summary>当前生效的设置（RunManager.ally，没有时用默认值）。</summary>
    public static AllySettings Current
    {
        get
        {
            RunManager rm = RunManager.Instance;
            return rm != null && rm.ally != null ? rm.ally : defaults;
        }
    }
}
