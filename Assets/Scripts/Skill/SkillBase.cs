using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 主动技能（右键释放）的抽象基类：诱饵 SkillBait、护盾 SkillShield、无敌 SkillInvensible。
///
/// 统一处理冷却：释放后 available = false，每帧累加 coolingTimer 并更新冷却遮罩（coolingMask.fillAmount），
/// 到 coolingTime 后恢复可用。技能释放只看冷却，不扣金币（解锁价格在 SkillSave.price，只在菜单购买时用）。
/// SkillManager 通过 SkillController 接口调用：Init（开局按存档设置数值）→ Available / Enable（右键）。
///
/// 扩展点（新增一个技能）：
///  - TryActivate()（必须实现）：真正放出技能；放出了返回 true（进入冷却），条件不满足（例如还没有飞船）返回 false。
///  - InitStats(settings)（必须实现）：读技能自己的数值，例如 settings.GetStat("time", 默认值)。冷却时间 "cooling" 基类已读。
///  - Start()：覆写时先调 base.Start()（重置冷却）。
/// 之后做一个带本组件和冷却遮罩 Image 的技能图标，加进场景里 SkillManager.skillList，并在存档默认值（SaveSystem）里加技能。
/// </summary>
public abstract class SkillBase : MonoBehaviour, SkillController
{
    [Tooltip("冷却遮罩（Image 填充方式），冷却中从 1 减到 0")]
    public Image coolingMask;

    /// <summary>冷却时间（秒），来自存档的 "cooling" 数值。</summary>
    protected float coolingTime;
    /// <summary>本次冷却已经过去的时间（秒）。</summary>
    protected float coolingTimer;
    /// <summary>是否可以释放（不在冷却中）。</summary>
    protected bool available;

    /// <summary>开局可用、冷却清零。子类覆写时先调 base.Start()。</summary>
    protected virtual void Start()
    {
        coolingTimer = 0;
        available = true;
    }

    /// <summary>冷却计时并更新遮罩。</summary>
    protected virtual void Update()
    {
        if (!available)
        {
            coolingTimer += Time.deltaTime;

            coolingMask.fillAmount = 1 - coolingTimer / coolingTime;

            if (coolingTimer >= coolingTime)
            {
                coolingTimer = 0;
                available = true;
            }
        }
    }

    /// <summary>释放技能（SkillManager 在右键时调用）：可用且 TryActivate 成功时进入冷却。</summary>
    public void Enable()
    {
        if (!available) return;
        if (TryActivate())
            available = false;
    }

    /// <summary>真正放出技能（扩展点）。放出了返回 true，基类随后进入冷却。</summary>
    protected abstract bool TryActivate();

    /// <summary>按存档设置技能数值：先读冷却时间，再交给 InitStats 读其他数值。</summary>
    public void Init(SkillSave settings)
    {
        coolingTime = settings.GetStat("cooling", coolingTime);
        InitStats(settings);
    }

    /// <summary>读技能自己的数值（扩展点），例如 settings.GetStat("number", 默认值)。</summary>
    protected abstract void InitStats(SkillSave settings);

    /// <summary>是否可以释放（不在冷却中）。</summary>
    public bool Available()
    {
        return available;
    }
}
