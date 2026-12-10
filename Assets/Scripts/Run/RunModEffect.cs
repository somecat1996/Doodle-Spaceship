using UnityEngine;

/// <summary>
/// 模组运行时效果组件的抽象基类（ThemeMods、SuperModRunner）。
///
/// RunMod 选中时只把开关 / 倍率写进 RunStats；需要每帧运行、订阅战斗事件的效果写成本类的子类，
/// 由 RunManager 在 Awake 时 AddComponent 挂到自己身上（不需要预制体），每帧读 Stats 里的开关决定是否生效。
///
/// 扩展点（新增一组运行时效果）：
///  - 继承本类；Awake 覆写时先调 base.Awake()（取得 run），在里面订阅事件；OnDestroy 里退订、还原改过的全局状态。
///  - Update 里先取 Stats（可能为 null），按开关执行效果。
///  - 在 RunManager.Awake 里 gameObject.AddComponent&lt;你的类&gt;()。
/// </summary>
public abstract class RunModEffect : MonoBehaviour
{
    /// <summary>挂在同一个物体上的 RunManager（本局成长的入口）。</summary>
    protected RunManager run;

    /// <summary>本局属性（模组开关、倍率）；RunManager 还没准备好时为 null。</summary>
    protected RunStats Stats { get { return run != null ? run.Stats : null; } }

    /// <summary>取得 RunManager。子类覆写时先调 base.Awake()。</summary>
    protected virtual void Awake()
    {
        run = GetComponent<RunManager>();
    }
}
