using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 修正液水洼（T13，修正液怪喷出，走对象池）：
///  - 原阵营：盖住的墨线被擦掉（整笔擦，和橡皮怪、墨渍一致），笔尖在水洼里不能画线（InkSystem 查 BlocksDrawing）。
///  - 倒戈：不擦墨线、不挡画线，改为擦掉盖住的敌方子弹（没被反弹过的、不是倒戈子弹的）。
/// 先渐显（这段时间还没有效果，给玩家反应），持续 life 秒后淡出。
/// </summary>
public class WhiteOutPuddle : MonoBehaviour, IPoolable
{
    static readonly List<WhiteOutPuddle> active = new List<WhiteOutPuddle>();
    static readonly List<BasicBullet> bulletBuffer = new List<BasicBullet>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { active.Clear(); }

    [Tooltip("渐显时长（秒，期间没有效果）")]
    public float fadeIn = 0.45f;
    [Tooltip("淡出时长（秒，期间没有效果）")]
    public float fadeOut = 0.5f;
    [Tooltip("检查墨线 / 子弹的间隔（秒）")]
    public float checkInterval = 0.1f;
    public Color eraseFxColor = new Color(0.95f, 0.95f, 0.95f, 0.9f);
    public float eraseFxDuration = 0.3f;
    public Color allyTint = new Color(0.7f, 0.82f, 1f, 1f);

    SpriteRenderer sr;
    float radius = 0.9f;
    float life = 5f;
    float t;
    float checkTimer;
    bool ally;
    bool running;

    /// <summary>pos 是否在某个生效中的原阵营水洼里（不能画线）。</summary>
    public static bool BlocksDrawing(Vector2 pos)
    {
        for (int i = 0; i < active.Count; i++)
        {
            WhiteOutPuddle p = active[i];
            if (p == null || p.ally || !p.Effective) continue;
            if (((Vector2)p.transform.position - pos).sqrMagnitude <= p.radius * p.radius) return true;
        }
        return false;
    }

    /// <summary>生效中（渐显结束、淡出之前）。</summary>
    public bool Effective { get { return running && t >= fadeIn && t <= fadeIn + life; } }

    void Awake()
    {
        sr = GetComponentInChildren<SpriteRenderer>();
    }

    /// <summary>喷出这摊的修正液怪（回池后为 null；池子复用后是别人的）。</summary>
    public Object Owner { get; private set; }

    public void Setup(float r, float duration, bool isAlly, Object owner)
    {
        Owner = owner;
        radius = Mathf.Max(0.1f, r);
        life = Mathf.Max(0.1f, duration);
        ally = isAlly;
        t = 0f;
        checkTimer = 0f;
        running = true;
        if (sr != null && sr.sprite != null)
        {
            float size = Mathf.Max(0.01f, Mathf.Max(sr.sprite.bounds.size.x, sr.sprite.bounds.size.y));
            float s = radius * 2f / size;
            sr.transform.localScale = new Vector3(s, s, 1f);
        }
        if (!active.Contains(this)) active.Add(this);
        Apply();
    }

    public void OnSpawnedFromPool(bool reused) { }

    public void OnReturnedToPool()
    {
        running = false;
        Owner = null;
        active.Remove(this);
    }

    void OnDisable() { active.Remove(this); }

    void Update()
    {
        if (!running) return;
        t += Time.deltaTime;
        Apply();
        if (t >= fadeIn + life + fadeOut)
        {
            running = false;
            active.Remove(this);
            ObjectPool.Release(gameObject);
            return;
        }
        if (!Effective) return;
        checkTimer -= Time.deltaTime;
        if (checkTimer > 0f) return;
        checkTimer = checkInterval;
        if (ally) EraseBullets();
        else EraseInk();
    }

    void EraseInk()
    {
        if (!Batch2Enemies.InkActive) return;
        List<InkStroke> near = Batch2Enemies.StrokesNear(transform.position, radius);
        if (near.Count == 0) return;
        // StrokesNear 返回共享缓冲区：先拷一份再擦
        InkStroke[] copy = near.ToArray();
        for (int i = 0; i < copy.Length; i++)
            Batch2Enemies.EraseStroke(copy[i], eraseFxColor, eraseFxDuration);
    }

    void EraseBullets()
    {
        BasicBullet.CopyActive(bulletBuffer);
        Vector2 c = transform.position;
        float r2 = radius * radius;
        for (int i = 0; i < bulletBuffer.Count; i++)
        {
            BasicBullet b = bulletBuffer[i];
            if (b == null || b.IsAllyBullet || b.IsReflected) continue;
            if (((Vector2)b.transform.position - c).sqrMagnitude > r2) continue;
            b.Die();
        }
        bulletBuffer.Clear();
    }

    void Apply()
    {
        if (sr == null) return;
        float a;
        if (t < fadeIn) a = Mathf.Lerp(0.15f, 0.6f, t / Mathf.Max(0.01f, fadeIn)); // 渐显期间半透明：提示"马上要盖住了"
        else if (t <= fadeIn + life) a = 1f;
        else a = 1f - Mathf.Clamp01((t - fadeIn - life) / Mathf.Max(0.01f, fadeOut));
        Color c = ally ? allyTint : Color.white;
        c.a = a;
        sr.color = c;
    }
}
