using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 图钉：由图钉怪按在场上（走 ObjectPool）。
///  - 碰到玩家造成 damage 点伤害（走 PlayerCollider.TakeHit，遵守无敌时间）；图钉不会消失，是一块持续的"钉子地"。
///    刚按下的 armDelay 秒内不伤人（淡入），给玩家反应时间。
///  - 被激活的子弹碰到，或被"新的"墨线碰到：向四周弹出 burstCount 颗激活状态的子弹（可伤敌，也会伤玩家），然后消失。
///  - 按下时压住的墨线（pinRadius 内）被钉住：那几笔不会淡出，直到图钉消失；这几笔也不会触发弹射。
///    之后再画过来的墨线才会触发弹射 —— 玩家可以主动画一笔"引爆"图钉。
///  - 倒戈的图钉怪按下的是红色的倒戈图钉：不伤玩家，碰到原阵营敌人就弹射，弹出的是倒戈子弹（不伤玩家）。
///  - 存在 lifetime 秒后自动消失；翻页时立即消失。
/// </summary>
public class Thumbtack : MonoBehaviour, IPoolable
{
    [Tooltip("碰到玩家造成的伤害")]
    public int damage = 1;
    [Tooltip("存在时间（秒），到时自动消失")]
    public float lifetime = 20f;
    [Tooltip("刚按下后多久才开始伤人/可被引爆（秒）")]
    public float armDelay = 0.5f;

    [Header("弹射")]
    [Tooltip("弹射用的子弹预制体（直线弹）")]
    public GameObject burstBullet;
    [Tooltip("弹出的子弹数量")]
    public int burstCount = 4;
    [Tooltip("弹出的子弹速度（<=0 用预制体自己的速度）")]
    public int burstBulletSpeed = 9;
    [Tooltip("子弹生成在离图钉中心多远处（世界单位）")]
    public float burstSpawnOffset = 0.22f;
    [Tooltip("弹出后多久内不被墨线反弹（秒），避免刚弹出就被引爆它的那笔墨线弹回来")]
    public float burstInkLockTime = 0.15f;
    [Tooltip("弹射方向是否随机旋转（否则固定为上下左右）")]
    public bool randomBurstRotation = true;

    [Header("墨线")]
    [Tooltip("按下时压住墨线的判定半径（世界单位）")]
    public float pinRadius = 0.16f;
    [Tooltip("新墨线碰到图钉的判定半径（世界单位）")]
    public float inkTouchRadius = 0.14f;

    [Header("表现")]
    public GameObject smoke;
    [Tooltip("倒戈图钉的颜色")]
    public Color allyTint = new Color(0.45f, 0.62f, 1f, 1f); // T10：和倒戈的统一标记一样用蓝墨水色

    EnemyThumbtackMiner owner;
    bool ally;
    float age;
    bool removed;
    readonly List<InkStroke> pinned = new List<InkStroke>();
    SpriteRenderer sr;

    /// <summary>是否是倒戈图钉（不伤玩家）。</summary>
    public bool IsAlly { get { return ally; } }
    bool Armed { get { return age >= armDelay; } }

    void Awake()
    {
        sr = GetComponentInChildren<SpriteRenderer>();
    }

    /// <summary>按下图钉：记录主人和阵营，钉住脚下的墨线。</summary>
    public void Setup(EnemyThumbtackMiner miner, bool isAlly)
    {
        owner = miner;
        ally = isAlly;
        age = 0f;
        removed = false;
        UnpinAll();
        foreach (InkStroke s in Batch2Enemies.StrokesNear(transform.position, pinRadius))
        {
            s.Pin();
            pinned.Add(s);
        }
        UpdateVisual();
    }

    void Update()
    {
        if (removed) return;
        age += Time.deltaTime;

        // 翻页：清掉场上的图钉（不弹射）
        PageDirector pd = PageDirector.Instance;
        if (age >= lifetime || (pd != null && pd.Phase == PageDirector.PagePhase.Turning))
        {
            Remove(false);
            return;
        }

        pinned.RemoveAll(s => s == null); // 被擦掉的墨线
        if (Armed && Batch2Enemies.InkActive)
        {
            foreach (InkStroke s in Batch2Enemies.StrokesNear(transform.position, inkTouchRadius))
            {
                if (pinned.Contains(s)) continue;
                Burst();
                return;
            }
        }
        UpdateVisual();
    }

    void UpdateVisual()
    {
        if (sr == null) return;
        Color c = ally ? allyTint : Color.white;
        if (!Armed) c.a = Mathf.Lerp(0.3f, 1f, age / Mathf.Max(0.01f, armDelay));
        // 快到时间时闪烁
        if (lifetime - age < 2f && Mathf.Repeat(age * 6f, 1f) < 0.5f) c.a *= 0.4f;
        sr.color = c;
    }

    void OnTriggerEnter2D(Collider2D collision) { HandleContact(collision); }
    void OnTriggerStay2D(Collider2D collision) { HandleContact(collision); }

    void HandleContact(Collider2D collision)
    {
        if (removed || !Armed) return;

        if (collision.CompareTag("Bullet"))
        {
            BasicBullet b = collision.GetComponentInParent<BasicBullet>();
            if (b == null || !b.isActiveAndEnabled) return;
            if (ally && b.IsAllyBullet) return; // 倒戈图钉不被自己人的子弹引爆
            b.Die();
            Burst();
        }
        else if (collision.CompareTag("Player"))
        {
            if (ally) return;
            PlayerCollider pc = collision.GetComponentInParent<PlayerCollider>();
            if (pc != null) pc.TakeHit(damage); // 无敌期间无效；图钉留在原地
        }
        else if (ally && collision.CompareTag("Enemy"))
        {
            BasicEnemy e = collision.GetComponentInParent<BasicEnemy>();
            if (e != null && !e.IsAlly) Burst();
        }
    }

    /// <summary>向四周弹出 burstCount 颗激活状态的子弹，然后消失。</summary>
    public void Burst()
    {
        if (removed) return;
        Vector2 pos = transform.position;
        int n = Mathf.Max(0, burstCount);
        float start = randomBurstRotation ? Random.value * 360f : 0f;
        if (burstBullet != null)
        {
            for (int i = 0; i < n; i++)
            {
                float a = (start + i * 360f / Mathf.Max(1, n)) * Mathf.Deg2Rad;
                Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                GameObject go = ObjectPool.Spawn(burstBullet, pos + dir * burstSpawnOffset, Quaternion.identity);
                if (go == null) continue;
                BasicBullet b = go.GetComponent<BasicBullet>();
                if (b == null) continue;
                b.SetAlly(ally, false);
                if (ally && owner != null) b.Shooter = owner.gameObject; // 倒戈统计：算在布雷的图钉怪头上
                if (burstBulletSpeed > 0) b.speed = burstBulletSpeed;
                Batch2Runner.LaunchActive(b, dir, burstInkLockTime);
            }
        }
        Remove(true);
    }

    /// <summary>主人死亡：图钉留在场上，不再归它管。</summary>
    public void Detach()
    {
        owner = null;
    }

    /// <summary>移除图钉（松开钉住的墨线、通知主人、回池）。</summary>
    public void Remove(bool withSmoke)
    {
        if (removed) return;
        removed = true;
        UnpinAll();
        if (owner != null) owner.OnTackRemoved(this);
        owner = null;
        if (withSmoke && smoke != null) ObjectPool.Spawn(smoke, transform.position, Quaternion.identity);
        ObjectPool.Release(gameObject, true);
    }

    void UnpinAll()
    {
        foreach (InkStroke s in pinned)
            if (s != null) s.Unpin();
        pinned.Clear();
    }

    // ===== 对象池 =====

    public void OnSpawnedFromPool(bool reused)
    {
        removed = false;
        age = 0f;
        owner = null;
        ally = false;
        pinned.Clear();
    }

    public void OnReturnedToPool()
    {
        UnpinAll();
        removed = true;
        owner = null;
    }

    void OnDestroy()
    {
        UnpinAll(); // 场景卸载等情况
    }
}
