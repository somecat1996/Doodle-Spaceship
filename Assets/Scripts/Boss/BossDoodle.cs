using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Boss 用的程序生成涂鸦贴图（黑色笔触风格），按参数缓存，整局复用。
/// 贴图本身是白色/灰度的，颜色由 SpriteRenderer.color 决定（墨迹、墨团）；墨水瓶自带颜色。
/// </summary>
public static class BossDoodle
{
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    static readonly Color Outline = new Color(0.05f, 0.05f, 0.08f, 1f);
    static readonly Color Ink = new Color(0.1f, 0.1f, 0.2f, 1f);
    static readonly Color Glass = new Color(0.93f, 0.95f, 0.98f, 1f);

    static Sprite Cached(string key)
    {
        Sprite s;
        return cache.TryGetValue(key, out s) && s != null ? s : null;
    }

    static Sprite MakeSprite(string key, Texture2D tex)
    {
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply();
        // pixelsPerUnit = 贴图宽度 → 精灵在世界里是 1×1，靠 localScale 控制大小
        Sprite s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width);
        s.name = key;
        cache[key] = s;
        return s;
    }

    // ---------------- 墨水瓶 ----------------

    /// <summary>
    /// 竖直的墨水瓶（瓶口朝上，在精灵的 (0, +0.45) 处）：黑色轮廓、玻璃色瓶身、下半瓶墨水。1×1 世界单位。
    /// </summary>
    public static Sprite Bottle()
    {
        const string key = "InkBottle";
        Sprite c = Cached(key);
        if (c != null) return c;

        const int n = 128;
        bool[] inside = new bool[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                inside[y * n + x] = BottleShape((x + 0.5f) / n, (y + 0.5f) / n);

        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        Color[] px = new Color[n * n];
        const int stroke = 4;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int i = y * n + x;
                if (!inside[i]) { px[i] = Color.clear; continue; }
                if (NearOutside(inside, n, x, y, stroke)) { px[i] = Outline; continue; }
                float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                // 瓶身下 60% 是墨水，液面带一点波纹
                float level = 0.42f + 0.015f * Mathf.Sin(u * 30f);
                Color col = v < level ? Ink : Glass;
                // 玻璃高光
                if (u > 0.27f && u < 0.33f && v > 0.18f && v < 0.55f) col = Color.Lerp(col, Color.white, 0.6f);
                px[i] = col;
            }
        tex.SetPixels(px);
        return MakeSprite(key, tex);
    }

    static bool BottleShape(float u, float v)
    {
        // 瓶身：圆角矩形
        if (RoundRect(u, v, 0.18f, 0.04f, 0.82f, 0.64f, 0.12f)) return true;
        // 肩部：梯形
        if (v >= 0.6f && v <= 0.74f)
        {
            float t = (v - 0.6f) / 0.14f;
            float half = Mathf.Lerp(0.3f, 0.14f, t);
            if (Mathf.Abs(u - 0.5f) <= half) return true;
        }
        // 瓶颈 + 瓶口
        if (v >= 0.72f && v <= 0.9f && Mathf.Abs(u - 0.5f) <= 0.13f) return true;
        if (v >= 0.86f && v <= 0.96f && Mathf.Abs(u - 0.5f) <= 0.17f) return true;
        return false;
    }

    static bool RoundRect(float u, float v, float x0, float y0, float x1, float y1, float r)
    {
        if (u < x0 || u > x1 || v < y0 || v > y1) return false;
        float cx = Mathf.Clamp(u, x0 + r, x1 - r);
        float cy = Mathf.Clamp(v, y0 + r, y1 - r);
        float dx = u - cx, dy = v - cy;
        return dx * dx + dy * dy <= r * r;
    }

    static bool NearOutside(bool[] inside, int n, int x, int y, int r)
    {
        for (int dy = -r; dy <= r; dy++)
            for (int dx = -r; dx <= r; dx++)
            {
                if (dx * dx + dy * dy > r * r) continue;
                int xx = x + dx, yy = y + dy;
                if (xx < 0 || yy < 0 || xx >= n || yy >= n) return true;
                if (!inside[yy * n + xx]) return true;
            }
        return false;
    }

    // ---------------- 眼睛 ----------------

    /// <summary>白色眼白 + 黑色轮廓的圆。1×1 世界单位。</summary>
    public static Sprite EyeWhite()
    {
        const string key = "InkEyeWhite";
        Sprite c = Cached(key);
        if (c != null) return c;
        const int n = 48;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                px[y * n + x] = d > 0.48f ? Color.clear : d > 0.38f ? Outline : Color.white;
            }
        tex.SetPixels(px);
        return MakeSprite(key, tex);
    }

    /// <summary>实心白色圆（用 SpriteRenderer.color 上色）。1×1 世界单位。</summary>
    public static Sprite Dot()
    {
        const string key = "InkDot";
        Sprite c = Cached(key);
        if (c != null) return c;
        const int n = 32;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01((0.48f - d) * n));
            }
        tex.SetPixels(px);
        return MakeSprite(key, tex);
    }

    // ---------------- 墨团 / 墨迹 ----------------

    /// <summary>
    /// 不规则的墨团（白色，用 SpriteRenderer.color 上色）：主体半径约 0.4，带几颗溅出的小墨点。1×1 世界单位。
    /// seed 不同形状不同；同一个 seed 只生成一次。
    /// </summary>
    public static Sprite Blob(int seed)
    {
        string key = "InkBlob" + seed;
        Sprite c = Cached(key);
        if (c != null) return c;

        System.Random rng = new System.Random(seed * 7919 + 17);
        float a1 = (float)rng.NextDouble() * 6.28f, a2 = (float)rng.NextDouble() * 6.28f, a3 = (float)rng.NextDouble() * 6.28f;
        int dropCount = 5 + rng.Next(4);
        Vector3[] drops = new Vector3[dropCount]; // x,y,r
        for (int i = 0; i < dropCount; i++)
        {
            float ang = (float)rng.NextDouble() * Mathf.PI * 2f;
            float dist = 0.38f + (float)rng.NextDouble() * 0.08f;
            drops[i] = new Vector3(0.5f + Mathf.Cos(ang) * dist, 0.5f + Mathf.Sin(ang) * dist, 0.015f + (float)rng.NextDouble() * 0.035f);
        }

        const int n = 128;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        Color[] px = new Color[n * n];
        float edge = 1.5f / n;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n, v = (y + 0.5f) / n;
                float dx = u - 0.5f, dy = v - 0.5f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float th = Mathf.Atan2(dy, dx);
                float r = 0.33f + 0.04f * Mathf.Sin(3f * th + a1) + 0.03f * Mathf.Sin(5f * th + a2) + 0.02f * Mathf.Sin(9f * th + a3);
                float a = Mathf.Clamp01((r - d) / edge + 0.5f);
                for (int i = 0; i < dropCount && a < 1f; i++)
                {
                    float ex = u - drops[i].x, ey = v - drops[i].y;
                    float dd = Mathf.Sqrt(ex * ex + ey * ey);
                    a = Mathf.Max(a, Mathf.Clamp01((drops[i].z - dd) / edge + 0.5f));
                }
                px[y * n + x] = new Color(1f, 1f, 1f, a);
            }
        tex.SetPixels(px);
        return MakeSprite(key, tex);
    }
}
