using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 通用对象池（按预制体分组）。首次使用时在当前场景里自动创建一个 "[ObjectPool]" 物体，
/// 池里的物体都挂在它下面；切换场景时随场景一起销毁，下次使用再重新创建。
///
/// 用法：
///   ObjectPool.Spawn(prefab, pos, rot)          代替 Instantiate
///   ObjectPool.Release(go)                       立即回池（代替 Destroy）
///   ObjectPool.Release(go, deferred: true)       本帧末尾再回池，语义接近 Destroy（本帧内其他碰撞回调仍能看到它）
/// 不是从池里取出的物体传给 Release 时直接 Destroy，所以调用方不用区分来源。
/// 需要重置状态的组件实现 IPoolable。
/// </summary>
[DefaultExecutionOrder(32000)] // LateUpdate 尽量排在最后，延迟回池更接近 Destroy 的时机
public class ObjectPool : MonoBehaviour
{
    [Tooltip("每种预制体最多缓存多少个空闲实例，超出时直接销毁")]
    [SerializeField] int maxIdlePerPrefab = 256;

    static ObjectPool instance;
    static bool quitting;

    readonly Dictionary<GameObject, Stack<PooledObject>> idle = new Dictionary<GameObject, Stack<PooledObject>>();
    readonly List<PooledObject> pending = new List<PooledObject>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        instance = null;
        quitting = false;
    }

    static ObjectPool Instance
    {
        get
        {
            if (instance == null && !quitting)
            {
                GameObject go = new GameObject("[ObjectPool]");
                instance = go.AddComponent<ObjectPool>();
            }
            return instance;
        }
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(this);
            return;
        }
        instance = this;
        // 池根节点保持单位变换，子物体的世界坐标 = 本地坐标
        transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        transform.localScale = Vector3.one;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void OnApplicationQuit()
    {
        quitting = true;
    }

    // ---------------- 静态接口 ----------------

    /// <summary>从池里取出（没有就新建）一个 prefab 的实例，放到 position/rotation，缩放恢复成预制体的值。</summary>
    public static GameObject Spawn(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        if (prefab == null) return null;
        ObjectPool pool = Instance;
        if (pool == null) return Instantiate(prefab, position, rotation); // 退出游戏过程中
        return pool.SpawnInternal(prefab, position, rotation);
    }

    /// <summary>
    /// 回收物体。deferred = true 时在本帧 LateUpdate 末尾才回池（期间物体保持原样），
    /// 用于在碰撞回调里"销毁自己"的场合，避免同一物理步里对方的回调读到已重置的状态。
    /// 不是池创建的物体直接 Destroy。重复回收同一个物体是安全的。
    /// </summary>
    public static void Release(GameObject go, bool deferred = false)
    {
        if (go == null) return;
        PooledObject po;
        if (!go.TryGetComponent(out po) || !po.IsOwnedBy(instance))
        {
            Destroy(go);
            return;
        }
        if (po.InPool || po.ReleasePending) return;

        if (deferred)
        {
            po.ReleasePending = true;
            instance.pending.Add(po);
        }
        else
        {
            instance.ReleaseNow(po);
        }
    }

    // ---------------- 内部实现 ----------------

    GameObject SpawnInternal(GameObject prefab, Vector3 position, Quaternion rotation)
    {
        Stack<PooledObject> stack;
        if (idle.TryGetValue(prefab, out stack))
        {
            while (stack.Count > 0)
            {
                PooledObject po = stack.Pop();
                if (po == null) continue; // 被外部销毁了

                GameObject go = po.gameObject;
                Transform t = go.transform;
                t.SetPositionAndRotation(position, rotation);
                t.localScale = prefab.transform.localScale;
                po.InPool = false;
                po.ReleasePending = false;
                go.SetActive(true);
                po.NotifySpawned(true);
                return go;
            }
        }

        GameObject created = Instantiate(prefab, position, rotation, transform);
        // TryGetComponent：大多数预制体没有粒子，GetComponent 找不到时在编辑器里会分配内存
        ParticleSystem ps;
        PooledParticle pp;
        if (created.TryGetComponent(out ps) && !created.TryGetComponent(out pp))
            created.AddComponent<PooledParticle>();
        PooledObject record = created.AddComponent<PooledObject>();
        record.Bind(this, prefab);
        record.NotifySpawned(false);
        return created;
    }

    void ReleaseNow(PooledObject po)
    {
        if (po == null) return;
        po.ReleasePending = false;
        if (po.InPool) return;
        po.InPool = true;

        po.NotifyReturned();
        GameObject go = po.gameObject;
        go.SetActive(false);

        GameObject prefab = po.Prefab;
        Stack<PooledObject> stack;
        if (!idle.TryGetValue(prefab, out stack))
        {
            stack = new Stack<PooledObject>();
            idle.Add(prefab, stack);
        }
        if (stack.Count >= maxIdlePerPrefab)
        {
            Destroy(go);
            return;
        }
        stack.Push(po);
    }

    void LateUpdate()
    {
        // 回池回调里可能再触发回收，所以按下标遍历，新加入的也会在本帧处理
        for (int i = 0; i < pending.Count; i++)
        {
            PooledObject po = pending[i];
            if (po != null && po.ReleasePending) ReleaseNow(po);
        }
        pending.Clear();
    }

    /// <summary>调试用：当前空闲实例总数。</summary>
    public static int IdleCount
    {
        get
        {
            if (instance == null) return 0;
            int n = 0;
            foreach (KeyValuePair<GameObject, Stack<PooledObject>> kv in instance.idle) n += kv.Value.Count;
            return n;
        }
    }
}
