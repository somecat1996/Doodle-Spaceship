using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一次粉笔擦攻击的表现（由 TeacherStrike 通过 ObjectPool 生成）：
///   预警：红色手绘虚线圈 + 从中心慢慢涨满的淡红色填充（涨满 = 落地）。
///   飞行：预警最后 flightTime 秒，粉笔擦从老师阴影那一侧沿弧线飞来、边飞边转。
///   落地：回调 TeacherStrike.Impact 结算伤害，圈闪一下后淡出，扬起一圈粉笔灰，粉笔擦在纸上停一会儿再淡出，然后回池。
/// 贴图全部代码生成（白色灰度，颜色由 SpriteRenderer.color 决定），整局缓存复用。时间按 Time.deltaTime（暂停时停住）。
/// </summary>
public class ChalkStrikeFx : MonoBehaviour, IPoolable
{
    TeacherStrike owner;
    Vector2 center;
    float radius;
    Vector2 start;
    float t;
    bool impacted;
    float endTime;

    SpriteRenderer ring, fill, eraser;
    readonly List<SpriteRenderer> dust = new List<SpriteRenderer>();
    readonly List<Vector2> dustDir = new List<Vector2>();
    readonly List<float> dustSize = new List<float>();
    bool built;

    // ---------------- 生成 / 回收 ----------------

    void Awake()
    {
        Build();
    }

    void Build()
    {
        if (built) return;
        built = true;
        fill = NewRenderer("Fill", ChalkSprites.Disc());
        ring = NewRenderer("Ring", ChalkSprites.Ring());
        eraser = NewRenderer("Eraser", ChalkSprites.Eraser());
    }

    SpriteRenderer NewRenderer(string name, Sprite sprite)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        return sr;
    }

    public void OnSpawnedFromPool(bool reused) { }

    public void OnReturnedToPool()
    {
        owner = null;
        impacted = false;
    }

    /// <summary>开始一次攻击。center 是锁定的落点，start 是粉笔擦起飞点（屏幕外）。</summary>
    public void Begin(TeacherStrike strike, Vector2 center, float radius, Vector2 start)
    {
        Build();
        owner = strike;
        this.center = center;
        this.radius = Mathf.Max(0.1f, radius);
        this.start = start;
        t = 0f;
        impacted = false;
        transform.position = center;
        transform.rotation = Quaternion.identity;
        transform.localScale = Vector3.one;

        float d = this.radius * 2f;
        ring.transform.localPosition = Vector3.zero;
        ring.transform.localScale = new Vector3(d, d, 1f);
        ring.transform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        ring.sortingOrder = strike.circleSortingOrder + 1;
        ring.color = strike.warningColor;
        ring.enabled = true;

        fill.transform.localPosition = Vector3.zero;
        fill.transform.localScale = Vector3.zero;
        fill.sortingOrder = strike.circleSortingOrder;
        fill.color = strike.fillColor;
        fill.enabled = true;

        int layer = SortingLayer.NameToID(strike.eraserSortingLayer);
        if (!SortingLayer.IsValid(layer)) layer = 0;
        eraser.sortingLayerID = layer;
        eraser.sortingOrder = strike.eraserSortingOrder;
        eraser.transform.localScale = new Vector3(strike.eraserSize.x, strike.eraserSize.y, 1f);
        eraser.color = Color.white;
        eraser.enabled = false;

        EnsureDust(Mathf.Max(0, strike.dustCount));
        for (int i = 0; i < dust.Count; i++)
        {
            dust[i].enabled = false;
            dust[i].sortingLayerID = layer;
            dust[i].sortingOrder = strike.eraserSortingOrder - 1;
        }

        float after = Mathf.Max(strike.dustLife, strike.eraserLinger + strike.eraserFade);
        endTime = Mathf.Max(0.05f, strike.warningDuration) + Mathf.Max(0.3f, after);
    }

    /// <summary>立即回收（本局结束等），不结算伤害。</summary>
    public void Cancel()
    {
        owner = null;
        ObjectPool.Release(gameObject);
    }

    void EnsureDust(int n)
    {
        while (dust.Count < n)
        {
            SpriteRenderer sr = NewRenderer("Dust" + dust.Count, ChalkSprites.Puff());
            sr.enabled = false;
            dust.Add(sr);
            dustDir.Add(Vector2.zero);
            dustSize.Add(0f);
        }
    }

    // ---------------- 每帧 ----------------

    void Update()
    {
        if (owner == null) return;
        t += Time.deltaTime;
        float warn = Mathf.Max(0.05f, owner.warningDuration);

        if (!impacted)
        {
            float k = Mathf.Clamp01(t / warn);
            // 填充从中心涨满：涨满的那一刻落地
            float d = radius * 2f * k;
            fill.transform.localScale = new Vector3(d, d, 1f);
            // 圈的透明度闪烁，越接近落地越快
            Color rc = owner.warningColor;
            rc.a *= 0.65f + 0.35f * Mathf.Abs(Mathf.Sin(t * Mathf.Lerp(5f, 16f, k)));
            ring.color = rc;

            // 粉笔擦飞行
            float fly = Mathf.Clamp(owner.flightTime, 0.05f, warn);
            float f = (t - (warn - fly)) / fly;
            if (f >= 0f)
            {
                f = Mathf.Clamp01(f);
                eraser.enabled = true;
                Vector2 p = Vector2.Lerp(start, center, f) + Vector2.up * (owner.arcHeight * 4f * f * (1f - f));
                eraser.transform.position = p;
                eraser.transform.rotation = Quaternion.Euler(0f, 0f, 540f * (1f - f) + 12f);
                float s = 1f + 0.6f * Mathf.Sin(Mathf.PI * f); // 抛高时更大，像离镜头更近
                eraser.transform.localScale = new Vector3(owner.eraserSize.x * s, owner.eraserSize.y * s, 1f);
            }

            if (t >= warn) Land();
            return;
        }

        // ---- 落地之后 ----
        float a = t - warn;

        // 圈：闪白后淡出
        float ringFade = Mathf.Clamp01(1f - a / 0.3f);
        Color c = Color.Lerp(Color.white, owner.warningColor, Mathf.Clamp01(a / 0.08f));
        c.a = owner.warningColor.a * ringFade;
        ring.color = c;
        ring.transform.localScale = Vector3.one * radius * 2f * (1f + 0.08f * Mathf.Clamp01(a / 0.3f));
        Color fc = owner.fillColor;
        fc.a *= ringFade * (1f + 2f * Mathf.Clamp01(1f - a / 0.1f));
        fill.color = fc;

        // 粉笔擦：落地压扁回弹，停一会儿后淡出
        float squash = 1f + 0.25f * Mathf.Exp(-a * 18f) * Mathf.Cos(a * 40f);
        eraser.transform.localScale = new Vector3(owner.eraserSize.x * squash, owner.eraserSize.y / squash, 1f);
        float ea = a <= owner.eraserLinger ? 1f : 1f - Mathf.Clamp01((a - owner.eraserLinger) / Mathf.Max(0.01f, owner.eraserFade));
        eraser.color = new Color(1f, 1f, 1f, ea);

        // 粉笔灰：向外扩散、减速、变大、淡出
        float life = Mathf.Max(0.05f, owner.dustLife);
        float dk = Mathf.Clamp01(a / life);
        float travel = 1f - (1f - dk) * (1f - dk);
        Color dc = owner.dustColor;
        dc.a *= 1f - dk;
        for (int i = 0; i < dust.Count; i++)
        {
            if (!dust[i].enabled) continue;
            dust[i].transform.position = center + dustDir[i] * (radius * owner.dustSpread * travel);
            float sz = dustSize[i] * (0.6f + 0.8f * dk);
            dust[i].transform.localScale = new Vector3(sz, sz, 1f);
            dust[i].color = dc;
        }

        if (t >= endTime) ObjectPool.Release(gameObject);
    }

    void Land()
    {
        impacted = true;
        eraser.enabled = true;
        eraser.transform.position = center;
        eraser.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(-15f, 15f));

        int n = Mathf.Min(dust.Count, Mathf.Max(0, owner.dustCount));
        for (int i = 0; i < dust.Count; i++)
        {
            bool on = i < n;
            dust[i].enabled = on;
            if (!on) continue;
            float ang = (i + Random.Range(-0.35f, 0.35f)) * Mathf.PI * 2f / Mathf.Max(1, n);
            dustDir[i] = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * Random.Range(0.55f, 1f);
            dustSize[i] = Random.Range(0.35f, 0.7f);
            dust[i].transform.position = center;
            dust[i].transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        }

        TeacherStrike s = owner;
        if (s != null) s.Impact(center, radius);
    }
}

/// <summary>粉笔擦攻击用的程序生成贴图（1×1 世界单位，靠 localScale 控制大小）。</summary>
public static class ChalkSprites
{
    static Sprite ring, disc, eraser, puff;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        ring = disc = eraser = puff = null;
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

    /// <summary>手绘感的虚线圈：半径略有起伏，笔画粗细不均，一圈 18 段短划。</summary>
    public static Sprite Ring()
    {
        if (ring != null) return ring;
        const int n = 256;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        Color[] px = new Color[n * n];
        System.Random rng = new System.Random(7);
        float p1 = (float)rng.NextDouble() * 6.28f, p2 = (float)rng.NextDouble() * 6.28f;
        const int dashes = 18;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                float r = 0.465f + 0.008f * Mathf.Sin(ang * 3f + p1) + 0.005f * Mathf.Sin(ang * 7f + p2);
                float w = 0.012f + 0.005f * Mathf.Sin(ang * 5f + p2);
                float a = Mathf.Clamp01((w - Mathf.Abs(d - r)) * n * 0.5f);
                // 虚线：每段 70% 实、30% 空，边缘柔和
                float seg = Mathf.Repeat((ang + Mathf.PI) / (2f * Mathf.PI) * dashes, 1f);
                a *= Mathf.Clamp01((0.7f - seg) * 20f) * Mathf.Clamp01(seg * 20f + 0.2f);
                // 内侧再画一圈细实线
                float r2 = r - 0.04f;
                a = Mathf.Max(a, 0.6f * Mathf.Clamp01((0.004f - Mathf.Abs(d - r2)) * n * 0.5f));
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(px);
        return ring = Make(tex, "ChalkRing");
    }

    /// <summary>实心圆（边缘柔和），用作预警填充。</summary>
    public static Sprite Disc()
    {
        if (disc != null) return disc;
        const int n = 128;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((0.47f - d) * n * 0.5f));
            }
        tex.SetPixels(px);
        return disc = Make(tex, "ChalkDisc");
    }

    /// <summary>黑板擦：上半是浅木色的握把，下半是深灰的绒面，黑色手绘轮廓，绒面上沾着白色粉笔灰。</summary>
    public static Sprite Eraser()
    {
        if (eraser != null) return eraser;
        const int w = 128, h = 64;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color[] px = new Color[w * h];
        Color outline = new Color(0.08f, 0.07f, 0.06f, 1f);
        Color wood = new Color(0.86f, 0.68f, 0.45f, 1f);
        Color woodLine = new Color(0.72f, 0.53f, 0.32f, 1f);
        Color felt = new Color(0.25f, 0.25f, 0.3f, 1f);
        Color chalk = new Color(0.95f, 0.95f, 0.93f, 1f);
        System.Random rng = new System.Random(11);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                // 圆角矩形，边缘带一点手抖
                float jitter = 0.8f * Mathf.Sin(x * 0.31f) + 0.6f * Mathf.Sin(y * 0.47f);
                float inset = 4f + jitter * 0.5f;
                float cx = Mathf.Max(0f, Mathf.Max(inset - x, x - (w - 1 - inset)));
                float cy = Mathf.Max(0f, Mathf.Max(inset - y, y - (h - 1 - inset)));
                float outside = Mathf.Sqrt(cx * cx + cy * cy);
                Color col;
                if (outside > 2.5f) col = Color.clear;
                else if (outside > 0f || x < inset + 1.5f || x > w - inset - 2.5f || y < inset + 1.5f || y > h - inset - 2.5f) col = outline;
                else
                {
                    bool top = y > h * 0.48f;
                    if (Mathf.Abs(y - h * 0.48f) < 1.6f) col = outline; // 握把和绒面的分界线
                    else if (top)
                    {
                        col = wood;
                        if ((int)(y + 2f * Mathf.Sin(x * 0.12f)) % 7 == 0) col = woodLine; // 木纹
                    }
                    else
                    {
                        col = felt;
                        if (rng.NextDouble() < 0.18) col = Color.Lerp(felt, chalk, 0.55f + 0.4f * (float)rng.NextDouble());
                    }
                }
                px[y * w + x] = col;
            }
        tex.SetPixels(px);
        return eraser = Make(tex, "ChalkEraser");
    }

    /// <summary>一团不规则的粉笔灰（白色，用 color 控制透明度）。</summary>
    public static Sprite Puff()
    {
        if (puff != null) return puff;
        const int n = 48;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float ang = Mathf.Atan2(dy, dx);
                float r = 0.36f + 0.06f * Mathf.Sin(ang * 5f) + 0.04f * Mathf.Sin(ang * 3f + 1f);
                float a = Mathf.Clamp01((r - d) * n * 0.25f);
                px[y * n + x] = new Color(1f, 1f, 1f, a * 0.9f);
            }
        tex.SetPixels(px);
        return puff = Make(tex, "ChalkPuff");
    }
}
