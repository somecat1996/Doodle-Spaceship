using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 倒戈结束"墨水爆开"的特效（AllyInkBurst 调用，走 ObjectPool）：一团蓝墨水溅开到爆开半径、几滴墨点向外飞，然后淡出回池。
/// 时间按 Time.deltaTime（暂停 / 选卡时停住）。
/// </summary>
public class AllyInkBurstFx : MonoBehaviour, IPoolable
{
    const int DropCount = 7;

    SpriteRenderer splat;
    readonly List<SpriteRenderer> drops = new List<SpriteRenderer>();
    readonly Vector2[] dropDir = new Vector2[DropCount];
    float radius = 1f;
    float duration = 0.45f;
    Color color = Color.blue;
    float t;
    bool running;

    static GameObject template;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { template = null; }

    static GameObject Template
    {
        get
        {
            if (template == null)
            {
                // 模板放在未激活的父物体下（复制出来的实例是激活的；模板本身不跑 Awake）
                GameObject holder = new GameObject("[AllyBurstTemplate]");
                holder.SetActive(false);
                template = new GameObject("AllyInkBurst");
                template.transform.SetParent(holder.transform, false);
                template.AddComponent<AllyInkBurstFx>();
            }
            return template;
        }
    }

    public static void Play(Vector2 center, float radius, Color color, float duration)
    {
        GameObject go = ObjectPool.Spawn(Template, center, Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
        if (go == null) return;
        AllyInkBurstFx fx = go.GetComponent<AllyInkBurstFx>();
        if (fx != null) fx.Begin(radius, color, duration);
    }

    /// <summary>先生成要用的墨团贴图（SpritePrewarm 在进场景时调用）。</summary>
    public static void PrewarmSprites()
    {
        BossDoodle.Blob(907);
        for (int i = 0; i < DropCount; i++) BossDoodle.Blob(911 + i);
    }

    void Awake() { Build(); }

    void Build()
    {
        if (splat != null) return;
        GameObject s = new GameObject("Splat");
        s.transform.SetParent(transform, false);
        splat = s.AddComponent<SpriteRenderer>();
        splat.sprite = BossDoodle.Blob(907);
        splat.sortingLayerName = "Gameobject";
        splat.sortingOrder = 12; // 敌人和墨线之上
        for (int i = 0; i < DropCount; i++)
        {
            GameObject d = new GameObject("Drop" + i);
            d.transform.SetParent(transform, false);
            SpriteRenderer sr = d.AddComponent<SpriteRenderer>();
            sr.sprite = BossDoodle.Blob(911 + i);
            sr.sortingLayerName = "Gameobject";
            sr.sortingOrder = 12;
            drops.Add(sr);
        }
    }

    public void OnSpawnedFromPool(bool reused) { }

    public void OnReturnedToPool() { running = false; }

    void Begin(float r, Color c, float d)
    {
        Build();
        radius = Mathf.Max(0.1f, r);
        color = c;
        duration = Mathf.Max(0.05f, d);
        t = 0f;
        running = true;
        for (int i = 0; i < DropCount; i++)
        {
            float a = (i + Random.Range(-0.3f, 0.3f)) * Mathf.PI * 2f / DropCount;
            dropDir[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * Random.Range(0.7f, 1.1f);
        }
        Apply(0f);
    }

    void Update()
    {
        if (!running) return;
        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / duration);
        Apply(k);
        if (k >= 1f)
        {
            running = false;
            ObjectPool.Release(gameObject);
        }
    }

    void Apply(float k)
    {
        float grow = 1f - (1f - k) * (1f - k); // 先快后慢地溅开
        float size = SpriteSize(splat);
        float s = radius * 2f * Mathf.Lerp(0.35f, 1f, grow) / size;
        splat.transform.localScale = new Vector3(s, s, 1f);
        Color c = color;
        c.a *= k < 0.5f ? 1f : 1f - (k - 0.5f) * 2f;
        splat.color = c;
        for (int i = 0; i < drops.Count; i++)
        {
            SpriteRenderer d = drops[i];
            float ds = radius * 0.22f * (1f - 0.5f * k) / SpriteSize(d);
            d.transform.localScale = new Vector3(ds, ds, 1f);
            d.transform.localPosition = dropDir[i] * radius * Mathf.Lerp(0.3f, 1.15f, grow);
            d.color = c;
        }
    }

    static float SpriteSize(SpriteRenderer r)
    {
        if (r == null || r.sprite == null) return 1f;
        Vector2 b = r.sprite.bounds.size;
        return Mathf.Max(0.01f, Mathf.Max(b.x, b.y));
    }
}
