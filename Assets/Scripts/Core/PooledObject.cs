using UnityEngine;

/// <summary>
/// 可被对象池复用的组件实现此接口，用来在出池/回池时重置自身状态。
/// 接口方法只会在挂了 PooledObject 的根物体上的组件里被调用。
/// </summary>
public interface IPoolable
{
    /// <summary>出池后调用（物体已激活、位置和旋转已设置）。reused = false 表示这是新创建的实例（Awake/Start 照常执行）。</summary>
    void OnSpawnedFromPool(bool reused);

    /// <summary>回池前调用（物体仍处于激活状态，随后会被 SetActive(false)）。</summary>
    void OnReturnedToPool();
}

/// <summary>
/// 对象池记账组件：由 ObjectPool 在创建实例时自动添加，不要手动挂。
/// 字段都不序列化，所以 Instantiate 复制出的物体（例如分裂子弹）不会被认作池内对象，回收时直接 Destroy。
/// </summary>
[DisallowMultipleComponent]
public class PooledObject : MonoBehaviour
{
    ObjectPool owner;
    GameObject prefab;
    int boundId;
    IPoolable[] handlers;

    internal bool InPool;
    internal bool ReleasePending;

    internal GameObject Prefab { get { return prefab; } }

    internal void Bind(ObjectPool pool, GameObject sourcePrefab)
    {
        owner = pool;
        prefab = sourcePrefab;
        boundId = gameObject.GetInstanceID();
        handlers = GetComponents<IPoolable>();
    }

    /// <summary>是否是 pool 创建并仍归它管理的实例。</summary>
    internal bool IsOwnedBy(ObjectPool pool)
    {
        return pool != null && owner == pool && prefab != null && boundId == gameObject.GetInstanceID();
    }

    internal void NotifySpawned(bool reused)
    {
        if (handlers == null) return;
        for (int i = 0; i < handlers.Length; i++)
        {
            if ((handlers[i] as Object) == null) continue;
            try { handlers[i].OnSpawnedFromPool(reused); }
            catch (System.Exception ex) { Debug.LogException(ex, this); }
        }
    }

    internal void NotifyReturned()
    {
        if (handlers == null) return;
        for (int i = 0; i < handlers.Length; i++)
        {
            if ((handlers[i] as Object) == null) continue;
            try { handlers[i].OnReturnedToPool(); }
            catch (System.Exception ex) { Debug.LogException(ex, this); }
        }
    }
}
