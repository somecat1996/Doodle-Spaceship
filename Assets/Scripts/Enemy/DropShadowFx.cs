using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 敌人降落的落点阴影 + 落地扬起的灰（EnemyDropIn 通过 ObjectPool 取用）。
/// 阴影是代码生成的柔边椭圆；落地后阴影淡出，几团灰向外散开淡出，然后回池。时间按 Time.deltaTime。
/// </summary>
public class DropShadowFx : MonoBehaviour, IPoolable
{
    SpriteRenderer shadow;
    readonly List<SpriteRenderer> dust = new List<SpriteRenderer>();
    readonly List<Vector2> dustDir = new List<Vector2>();
    DropInSettings cfg;
    float size = 1f;
    bool landed;
    float t;
    bool built;

    /// <summary>从池里取一个，放在 position。</summary>
    public static DropShadowFx Get(Vector2 position)
    {
        GameObject go = ObjectPool.Spawn(EnemyDropIn.ShadowTemplate, position, Quaternion.identity);
        return go != null ? go.GetComponent<DropShadowFx>() : null;
    }

    void Awake() { Build(); }

    void Build()
    {
        if (built) return;
        built = true;
        GameObject go = new GameObject("Shadow");
        go.transform.SetParent(transform, false);
        shadow = go.AddComponent<SpriteRenderer>();
        shadow.sprite = ShadowSprite();
    }

    public void OnSpawnedFromPool(bool reused) { }

    public void OnReturnedToPool()
    {
        cfg = null;
        landed = false;
        alphaScale = 1f;
    }

    float alphaScale = 1f;

    /// <summary>alpha：阴影整体透明度倍数（T21 原地淡入用更淡的阴影）。</summary>
    public void Setup(DropInSettings settings, float enemySize, float alpha = 1f)
    {
        Build();
        cfg = settings;
        alphaScale = Mathf.Clamp01(alpha);
        size = Mathf.Max(0.2f, enemySize) * Mathf.Max(0.1f, settings.shadowSizeMultiplier);
        landed = false;
        t = 0f;
        shadow.enabled = true;
        shadow.sortingOrder = settings.shadowSortingOrder;
        shadow.color = new Color(settings.shadowColor.r, settings.shadowColor.g, settings.shadowColor.b, 0f);
        shadow.transform.localScale = Vector3.zero;
        while (dust.Count < Mathf.Max(0, settings.dustCount))
        {
            GameObject d = new GameObject("Dust" + dust.Count);
            d.transform.SetParent(transform, false);
            SpriteRenderer sr = d.AddComponent<SpriteRenderer>();
            sr.sprite = DustSprite();
            dust.Add(sr);
            dustDir.Add(Vector2.zero);
        }
        foreach (SpriteRenderer sr in dust) sr.enabled = false;
    }

    /// <summary>降落进度 0..1：阴影由小变大、由淡变深。</summary>
    public void SetProgress(float k)
    {
        if (cfg == null || landed) return;
        float s = size * Mathf.Lerp(Mathf.Clamp01(cfg.shadowStartScale), 1f, Mathf.SmoothStep(0f, 1f, k));
        shadow.transform.localScale = new Vector3(s, s * 0.6f, 1f); // 扁一点，像投在纸上的影子
        Color c = cfg.shadowColor;
        c.a *= Mathf.Lerp(0.3f, 1f, k) * alphaScale;
        shadow.color = c;
    }

    /// <summary>落地：阴影淡出，扬起一圈灰，结束后回池。</summary>
    public void Land()
    {
        if (cfg == null) { ObjectPool.Release(gameObject); return; }
        landed = true;
        t = 0f;
        int n = Mathf.Min(dust.Count, Mathf.Max(0, cfg.dustCount));
        for (int i = 0; i < dust.Count; i++)
        {
            bool on = i < n;
            dust[i].enabled = on;
            if (!on) continue;
            float a = (i + Random.Range(-0.3f, 0.3f)) * Mathf.PI * 2f / Mathf.Max(1, n);
            dustDir[i] = new Vector2(Mathf.Cos(a), Mathf.Sin(a) * 0.6f) * Random.Range(0.6f, 1f);
            dust[i].sortingOrder = cfg.shadowSortingOrder + 1;
            dust[i].transform.localPosition = Vector3.zero;
            dust[i].transform.localScale = Vector3.zero; // 本帧 Update 可能已经跑过：先缩到 0、透明，免得闪一帧 1×1 的白块
            dust[i].color = new Color(cfg.dustColor.r, cfg.dustColor.g, cfg.dustColor.b, 0f);
            dust[i].transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        }
    }

    /// <summary>降落中途被清场：直接回池。</summary>
    public void Cancel()
    {
        cfg = null;
        ObjectPool.Release(gameObject);
    }

    void Update()
    {
        if (cfg == null || !landed) return;
        t += Time.deltaTime;
        float life = Mathf.Max(0.05f, cfg.dustLife);
        float k = Mathf.Clamp01(t / life);

        Color c = cfg.shadowColor;
        c.a *= (1f - k) * alphaScale;
        shadow.color = c;

        float travel = 1f - (1f - k) * (1f - k);
        Color dc = cfg.dustColor;
        dc.a *= 1f - k;
        float ds = size * 0.35f * (0.7f + 0.6f * k);
        for (int i = 0; i < dust.Count; i++)
        {
            if (!dust[i].enabled) continue;
            dust[i].transform.localPosition = dustDir[i] * (size * 0.5f + cfg.dustSpread * travel);
            dust[i].transform.localScale = new Vector3(ds, ds, 1f);
            dust[i].color = dc;
        }

        if (t >= life) ObjectPool.Release(gameObject);
    }

    // ---------------- 贴图（1×1 世界单位） ----------------

    static Sprite shadowSprite, dustSprite;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        shadowSprite = dustSprite = null;
    }

    static Sprite ShadowSprite()
    {
        if (shadowSprite != null) return shadowSprite;
        const int n = 64;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy) * 2f; // 0 中心，1 边缘
                float a = Mathf.Clamp01(1f - d);
                a = Mathf.SmoothStep(0f, 1f, a * 1.6f);
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(px);
        shadowSprite = Make(tex, "DropShadow");
        return shadowSprite;
    }

    static Sprite DustSprite()
    {
        if (dustSprite != null) return dustSprite;
        const int n = 32;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                float r = 0.38f + 0.07f * Mathf.Sin(ang * 4f) + 0.04f * Mathf.Sin(ang * 7f + 1f);
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((r - d) * n * 0.3f));
            }
        tex.SetPixels(px);
        dustSprite = Make(tex, "DropDust");
        return dustSprite;
    }

    static Sprite Make(Texture2D tex, string name)
    {
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply();
        Sprite s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
        s.name = name;
        return s;
    }
}
