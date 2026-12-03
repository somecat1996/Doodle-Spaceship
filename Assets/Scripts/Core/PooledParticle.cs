using UnityEngine;

/// <summary>
/// 池化的一次性粒子特效（Smoke / SmokeSmall）。由 ObjectPool 自动添加到带 ParticleSystem 的实例上。
/// 原预制体的 Stop Action 是 Destroy（播完自毁）；池内实例改成 Callback，播完后回池，表现不变。
/// 不经过对象池直接 Instantiate 的实例不受影响，仍然播完自毁。
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(ParticleSystem))]
public class PooledParticle : MonoBehaviour, IPoolable
{
    ParticleSystem ps;

    void Awake()
    {
        ps = GetComponent<ParticleSystem>();
        ParticleSystem.MainModule main = ps.main;
        main.stopAction = ParticleSystemStopAction.Callback;
    }

    public void OnSpawnedFromPool(bool reused)
    {
        if (!reused || ps == null) return; // 新实例由 playOnAwake 自动播放
        // 从头重新播放：清掉残留粒子、时间归零
        ps.Simulate(0f, true, true);
        ps.Play(true);
    }

    public void OnReturnedToPool()
    {
        if (ps != null) ps.Clear(true);
    }

    // Stop Action = Callback 时，粒子全部消失后由引擎调用
    void OnParticleSystemStopped()
    {
        ObjectPool.Release(gameObject);
    }
}
