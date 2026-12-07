using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 打击反馈的单个特效（T17），走 ObjectPool。HitFeedback 用两个模板生成：带 SpriteRenderer 的（星形、V、碎屑、剪影）
/// 和带 LineRenderer 的（画圈加粗）。按游戏时间（Time.deltaTime）播放：暂停 / 选卡时停住，顿帧时变慢。
/// 回池时清掉所有引用和颜色（OnReturnedToPool），出池后由 Play* 重新设置。
/// </summary>
public class FeedbackFx : MonoBehaviour, IPoolable
{
    enum Mode { None, Pop, Shard, Follow, Loop }

    SpriteRenderer sr;
    LineRenderer lr;

    Mode mode;
    float t, life;
    Color color;
    float scaleFrom, scaleTo;
    Vector3 velocity;
    float spin;

    // Follow：跟随一个 SpriteRenderer 画它的剪影
    SpriteRenderer source;
    float followScale;
    int orderOffset;
    float blinkRate;

    float widthFrom, widthTo;

    void Awake()
    {
        FindRenderer();
    }

    /// <summary>正在播放的特效数量（HitFeedback 用来限制上限）。</summary>
    public static int ActiveCount { get; private set; }

    void OnEnable() { ActiveCount++; }
    void OnDisable() { ActiveCount--; }

    // 两个模板各只有一种渲染器。TryGetComponent：GetComponent 找不到时在编辑器里会分配内存，成批击杀时一帧累积几百 KB（T31）
    void FindRenderer()
    {
        if (sr == null) TryGetComponent(out sr);
        if (lr == null) TryGetComponent(out lr);
    }

    // ---------------- 播放 ----------------

    /// <summary>原地弹出再淡出（星形、V）。</summary>
    public void PlayPop(Sprite sprite, Color c, float size, float duration, int sortingLayer, int sortingOrder, float popFrom = 0.6f)
    {
        Begin(Mode.Pop, duration, c);
        SetSprite(sprite, size, sortingLayer, sortingOrder);
        scaleFrom = popFrom;
        scaleTo = 1f;
        Apply(0f);
    }

    /// <summary>飞散的碎屑：初速度、旋转，减速并淡出。</summary>
    public void PlayShard(Sprite sprite, Color c, float size, float duration, Vector3 vel, float spinDegPerSec, int sortingLayer, int sortingOrder)
    {
        Begin(Mode.Shard, duration, c);
        SetSprite(sprite, size, sortingLayer, sortingOrder);
        velocity = vel;
        spin = spinDegPerSec;
        scaleFrom = 1f;
        scaleTo = 0.7f;
        Apply(0f);
    }

    /// <summary>
    /// 跟随 src 画它的剪影：scale 放大倍数（描边 &gt; 1），orderOffset 相对 src 的排序（-1 在后面当描边，+1 在前面）；
    /// blinkHz &gt; 0 时按频率闪烁。src 被销毁时提前结束。
    /// </summary>
    public void PlayFollow(SpriteRenderer src, Color c, float scale, float duration, int orderOffsetFromSource, float blinkHz)
    {
        Begin(Mode.Follow, duration, c);
        source = src;
        followScale = scale;
        orderOffset = orderOffsetFromSource;
        blinkRate = blinkHz;
        if (sr != null) sr.enabled = true;
        SyncFollow();
        Apply(0f);
    }

    /// <summary>画圈加粗：沿多边形画一圈，从 wFrom 变细到 wTo 并淡出。</summary>
    public void PlayLoop(List<Vector2> polygon, Material mat, Color c, float wFrom, float wTo, float duration, int sortingLayer, int sortingOrder)
    {
        Begin(Mode.Loop, duration, c);
        if (lr == null) return;
        lr.enabled = true;
        lr.loop = true;
        lr.useWorldSpace = true;
        lr.sharedMaterial = mat;
        lr.sortingLayerID = sortingLayer;
        lr.sortingOrder = sortingOrder;
        lr.numCornerVertices = 2;
        lr.numCapVertices = 2;
        lr.positionCount = polygon.Count;
        for (int i = 0; i < polygon.Count; i++) lr.SetPosition(i, new Vector3(polygon[i].x, polygon[i].y, 0f));
        widthFrom = wFrom;
        widthTo = wTo;
        Apply(0f);
    }

    void Begin(Mode m, float duration, Color c)
    {
        mode = m;
        t = 0f;
        life = Mathf.Max(0.01f, duration);
        color = c;
        transform.localScale = Vector3.one;
    }

    void SetSprite(Sprite sprite, float size, int sortingLayer, int sortingOrder)
    {
        if (sr == null) return;
        sr.enabled = true;
        sr.sprite = sprite;
        sr.sortingLayerID = sortingLayer;
        sr.sortingOrder = sortingOrder;
        sr.flipX = sr.flipY = false;
        // 精灵按 1 世界单位宽生成时 size 就是世界宽度；其他宽度按 bounds 换算
        float w = sprite != null ? sprite.bounds.size.x : 1f;
        baseScale = w > 1e-4f ? size / w : 1f;
    }

    float baseScale = 1f;

    // ---------------- 每帧 ----------------

    void Update()
    {
        if (mode == Mode.None) return;
        float dt = Time.deltaTime;
        t += dt;
        float k = t / life;
        if (mode == Mode.Shard)
        {
            transform.position += velocity * dt;
            velocity *= Mathf.Exp(-4f * dt);
            transform.Rotate(0f, 0f, spin * dt);
        }
        if (k >= 1f || (mode == Mode.Follow && source == null))
        {
            mode = Mode.None;
            ObjectPool.Release(gameObject);
            return;
        }
        Apply(k);
    }

    void LateUpdate()
    {
        if (mode == Mode.Follow) SyncFollow(); // 敌人在 Update 里移动后再跟上
    }

    void SyncFollow()
    {
        if (source == null || sr == null) return;
        sr.sprite = source.sprite;
        sr.flipX = source.flipX;
        sr.flipY = source.flipY;
        sr.sortingLayerID = source.sortingLayerID;
        sr.sortingOrder = source.sortingOrder + orderOffset;
        Transform s = source.transform;
        // 绕精灵中心放大（不是绕轴心）：轴心不在中心的精灵（例如底部轴心），描边才是四周均匀变粗
        Vector3 center = source.bounds.center;
        Vector3 pos = center + (s.position - center) * followScale;
        pos.z = s.position.z;
        transform.SetPositionAndRotation(pos, s.rotation);
        transform.localScale = s.lossyScale * followScale;
    }

    void Apply(float k)
    {
        Color c = color;
        switch (mode)
        {
            case Mode.Pop:
            {
                // 前 30% 弹大，之后保持并淡出
                float pop = Mathf.Clamp01(k / 0.3f);
                float s = Mathf.Lerp(scaleFrom, scaleTo, 1f - (1f - pop) * (1f - pop));
                transform.localScale = Vector3.one * baseScale * s;
                c.a *= k < 0.4f ? 1f : 1f - (k - 0.4f) / 0.6f;
                break;
            }
            case Mode.Shard:
                transform.localScale = Vector3.one * baseScale * Mathf.Lerp(scaleFrom, scaleTo, k);
                c.a *= 1f - k * k;
                break;
            case Mode.Follow:
                c.a *= 1f - k * 0.5f;
                if (blinkRate > 0f && Mathf.Repeat(t * blinkRate, 1f) >= 0.5f) c.a = 0f;
                break;
            case Mode.Loop:
                if (lr != null)
                {
                    float w = Mathf.Lerp(widthFrom, widthTo, k);
                    lr.startWidth = lr.endWidth = w;
                    c.a *= 1f - k;
                    lr.startColor = lr.endColor = c;
                }
                return;
        }
        if (sr != null) sr.color = c;
    }

    // ---------------- 对象池 ----------------

    public void OnSpawnedFromPool(bool reused)
    {
        if (sr == null && lr == null) FindRenderer();
        mode = Mode.None;
    }

    public void OnReturnedToPool()
    {
        mode = Mode.None;
        source = null;
        velocity = Vector3.zero;
        spin = 0f;
        blinkRate = 0f;
        transform.rotation = Quaternion.identity;
        transform.localScale = Vector3.one;
        if (sr != null)
        {
            sr.sprite = null;
            sr.color = Color.white;
            sr.enabled = false;
        }
        if (lr != null)
        {
            lr.positionCount = 0;
            lr.enabled = false;
        }
    }
}
