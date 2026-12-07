using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 铅笔母舰用的程序生成涂鸦贴图（黑色轮廓 + 浅色填充），按 key 缓存，整局复用。
///  - Pencil()：横躺的铅笔，笔尖朝左（精灵 x = -0.5 处），橡皮朝右。宽 1 世界单位，高 = PencilAspect。
///  - Sharpener()：卷笔刀（炮台），1×1 世界单位。
///  - RulerTexture()：直尺刻度纹理（沿线平铺用，Repeat）。
/// </summary>
public static class PencilDoodle
{
    /// <summary>铅笔贴图的高宽比（世界里高度 = 长度 × PencilAspect）。</summary>
    public const float PencilAspect = PencilH / (float)PencilW;
    const int PencilW = 512;
    const int PencilH = 60;

    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
    static Texture2D rulerTex;

    static readonly Color Outline = new Color(0.05f, 0.05f, 0.08f, 1f);
    static readonly Color Graphite = new Color(0.2f, 0.2f, 0.24f, 1f);
    static readonly Color Wood = new Color(0.96f, 0.86f, 0.66f, 1f);
    static readonly Color Yellow = new Color(0.99f, 0.85f, 0.3f, 1f);
    static readonly Color YellowDark = new Color(0.85f, 0.66f, 0.15f, 1f);
    static readonly Color Ferrule = new Color(0.76f, 0.77f, 0.8f, 1f);
    static readonly Color Eraser = new Color(0.96f, 0.62f, 0.66f, 1f);
    static readonly Color SharpenerBody = new Color(0.72f, 0.8f, 0.92f, 1f);

    internal static Sprite Cached(string key)
    {
        Sprite s;
        return cache.TryGetValue(key, out s) && s != null ? s : null;
    }

    internal static Sprite MakeSprite(string key, Texture2D tex)
    {
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply();
        // pixelsPerUnit = 贴图宽度 → 精灵在世界里宽 1，靠 localScale 控制大小
        Sprite s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
        s.name = key;
        cache[key] = s;
        return s;
    }

    /// <summary>把 inside 形状画成带黑色描边的贴图；fill(u, v) 给内部颜色。</summary>
    internal static Texture2D Paint(int w, int h, bool[] inside, int stroke, System.Func<float, float, Color> fill)
    {
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = y * w + x;
                if (!inside[i]) { px[i] = Color.clear; continue; }
                if (NearOutside(inside, w, h, x, y, stroke)) { px[i] = Outline; continue; }
                px[i] = fill((x + 0.5f) / w, (y + 0.5f) / h);
            }
        tex.SetPixels(px);
        return tex;
    }

    static bool NearOutside(bool[] inside, int w, int h, int x, int y, int r)
    {
        for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                if (dx * dx + dy * dy > r * r) continue;
                int xx = x + dx, yy = y + dy;
                if (xx < 0 || yy < 0 || xx >= w || yy >= h) return true;
                if (!inside[yy * w + xx]) return true;
            }
        return false;
    }

    // ---------------- 铅笔 ----------------

    // 沿长度的分段（u：0 = 笔尖，1 = 橡皮末端）
    const float ConeEnd = 0.16f;     // 削尖的木头部分结束
    const float LeadEnd = 0.045f;    // 笔芯部分结束
    const float FerruleStart = 0.84f;
    const float EraserStart = 0.9f;

    public static Sprite Pencil()
    {
        const string key = "PencilCarrierBody";
        Sprite c = Cached(key);
        if (c != null) return c;

        int w = PencilW, h = PencilH;
        bool[] inside = new bool[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                inside[y * w + x] = PencilShape((x + 0.5f) / w, (y + 0.5f) / h);

        Texture2D tex = Paint(w, h, inside, 2, (u, v) =>
        {
            float dv = Mathf.Abs(v - 0.5f);
            // 削尖处的锯齿边（木头和漆面的分界）
            float scallop = ConeEnd + 0.012f * Mathf.Abs(Mathf.Sin(v * Mathf.PI * 3f));
            if (u < LeadEnd) return Graphite;
            if (u < scallop) return Wood;
            if (u < FerruleStart)
            {
                // 六棱柱的两条棱线
                if (Mathf.Abs(dv - 0.17f) < 0.025f) return YellowDark;
                return v > 0.7f ? Color.Lerp(Yellow, Color.white, 0.25f) : Yellow;
            }
            if (u < EraserStart)
            {
                // 金属箍上的几道竖纹
                float k = (u - FerruleStart) / (EraserStart - FerruleStart);
                if (Mathf.Abs(k - 0.33f) < 0.06f || Mathf.Abs(k - 0.66f) < 0.06f) return Outline;
                return Ferrule;
            }
            return Eraser;
        });
        return MakeSprite(key, tex);
    }

    static bool PencilShape(float u, float v)
    {
        float dv = Mathf.Abs(v - 0.5f);
        const float half = 0.46f;
        if (u < ConeEnd)
        {
            // 圆锥：从笔尖的 0 半高线性张开到 half
            float k = u / ConeEnd;
            return dv <= Mathf.Lerp(0.04f, half, k);
        }
        if (u > 0.995f) return false;
        if (u > 0.97f)
        {
            // 橡皮末端：两角削圆一点
            float k = (u - 0.97f) / 0.025f;
            return dv <= half - 0.16f * k * k;
        }
        return dv <= half;
    }

    // ---------------- 卷笔刀 ----------------

    public static Sprite Sharpener()
    {
        const string key = "PencilSharpener";
        Sprite c = Cached(key);
        if (c != null) return c;

        const int n = 64;
        bool[] inside = new bool[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                inside[y * n + x] = RoundRect((x + 0.5f) / n, (y + 0.5f) / n, 0.08f, 0.14f, 0.92f, 0.88f, 0.12f);

        Texture2D tex = Paint(n, n, inside, 3, (u, v) =>
        {
            // 削笔孔（朝下开的炮口）
            float dx = u - 0.5f, dy = v - 0.4f;
            float d = Mathf.Sqrt(dx * dx + dy * dy);
            if (d < 0.15f) return Graphite;
            if (d < 0.2f) return Outline;
            // 刀片 + 螺丝
            if (v > 0.66f && v < 0.74f && u > 0.22f && u < 0.78f) return new Color(0.55f, 0.57f, 0.62f, 1f);
            float sx = u - 0.66f, sy = v - 0.7f;
            if (sx * sx + sy * sy < 0.004f) return Outline;
            return SharpenerBody;
        });
        return MakeSprite(key, tex);
    }

    static bool RoundRect(float u, float v, float x0, float y0, float x1, float y1, float r)
    {
        if (u < x0 || u > x1 || v < y0 || v > y1) return false;
        float cx = Mathf.Clamp(u, x0 + r, x1 - r);
        float cy = Mathf.Clamp(v, y0 + r, y1 - r);
        float dx = u - cx, dy = v - cy;
        return dx * dx + dy * dy <= r * r;
    }

    // ---------------- 直尺纹理 ----------------

    /// <summary>
    /// 直尺刻度：浅黄底、上下黑边、上沿每 1/8 一道短刻度、每 1/2 一道长刻度。
    /// 沿 LineRenderer 平铺（textureMode = Tile），一块纹理对应一段长度。
    /// </summary>
    public static Texture2D RulerTexture()
    {
        if (rulerTex != null) return rulerTex;
        const int w = 128, h = 32;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        Color fill = new Color(1f, 0.96f, 0.74f, 1f);
        Color[] px = new Color[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                Color c = fill;
                if (y < 2 || y >= h - 2) c = Outline;
                else
                {
                    int fromTop = h - 1 - y;
                    int tickLen = x % 64 < 2 ? 14 : x % 16 < 2 ? 8 : 0;
                    if (tickLen > 0 && fromTop < tickLen) c = Outline;
                }
                px[y * w + x] = c;
            }
        tex.SetPixels(px);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.Apply();
        tex.name = "RulerTicks";
        rulerTex = tex;
        return tex;
    }
}
