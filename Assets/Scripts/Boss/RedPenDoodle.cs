using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 红笔老师用的程序生成涂鸦贴图和虚线（T29），画法沿用 PencilDoodle（黑色轮廓 + 浅色填充，按 key 缓存）。
///  - Pen()：横放的红水笔，笔尖朝左（x = -0.5），透明笔杆里看得到红色笔芯。高 = 长 × PencilDoodle.PencilAspect。
///  - Cap()：套在笔尾的红笔帽，宽 1，高 = CapAspect。
///  - Latch()：笔帽卡扣；Clip()：笔夹。
///  - DashTexture()：虚线纹理（LineRenderer 平铺用）。
/// </summary>
public static class RedPenDoodle
{
    public const float CapAspect = 80f / 200f;

    public static readonly Color Red = new Color(0.86f, 0.16f, 0.18f, 1f);
    static readonly Color RedDark = new Color(0.62f, 0.08f, 0.12f, 1f);
    static readonly Color RedLight = new Color(0.96f, 0.45f, 0.45f, 1f);
    static readonly Color Barrel = new Color(0.95f, 0.96f, 0.98f, 1f);
    static readonly Color Metal = new Color(0.76f, 0.77f, 0.8f, 1f);
    static readonly Color Outline = new Color(0.05f, 0.05f, 0.08f, 1f);

    static Texture2D dash;

    public static Sprite Pen()
    {
        const string key = "RedPenBody";
        Sprite c = PencilDoodle.Cached(key);
        if (c != null) return c;
        const int w = 512, h = 60;
        bool[] inside = new bool[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, dv = Mathf.Abs((y + 0.5f) / h - 0.5f);
                float half = u < 0.03f ? Mathf.Lerp(0.05f, 0.1f, u / 0.03f)
                           : u < 0.14f ? Mathf.Lerp(0.14f, 0.44f, (u - 0.03f) / 0.11f) : 0.44f;
                inside[y * w + x] = u < 0.992f && dv <= half;
            }
        Texture2D tex = PencilDoodle.Paint(w, h, inside, 2, (u, v) =>
        {
            float dv = Mathf.Abs(v - 0.5f);
            if (u < 0.03f) return Red;                 // 露出来的笔芯尖
            if (u < 0.07f) return Metal;
            if (u < 0.14f) return RedDark;
            if (u < 0.3f) return Mathf.Repeat(u * 60f, 1f) < 0.25f ? RedDark : Red; // 握笔处的防滑纹
            if (u > 0.95f) return RedDark;
            if (dv < 0.13f) return v > 0.53f ? RedLight : Red; // 透明笔杆里的红色笔芯
            return v > 0.74f ? Color.white : Barrel;
        });
        return PencilDoodle.MakeSprite(key, tex);
    }

    public static Sprite Cap()
    {
        const string key = "RedPenCap";
        Sprite c = PencilDoodle.Cached(key);
        if (c != null) return c;
        const int w = 200, h = 80;
        bool[] inside = new bool[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float u = (x + 0.5f) / w, dv = Mathf.Abs((y + 0.5f) / h - 0.5f);
                float half = u > 0.85f ? Mathf.Lerp(0.46f, 0.3f, (u - 0.85f) / 0.13f) : 0.46f;
                inside[y * w + x] = u > 0.02f && u < 0.98f && dv <= half;
            }
        Texture2D tex = PencilDoodle.Paint(w, h, inside, 3, (u, v) =>
            u < 0.12f ? RedDark : v > 0.7f && v < 0.8f ? RedLight : Red);
        return PencilDoodle.MakeSprite(key, tex);
    }

    /// <summary>笔帽卡扣：金属圆角小方块，中间一个红圆钮。</summary>
    public static Sprite Latch()
    {
        const string key = "RedPenLatch";
        Sprite c = PencilDoodle.Cached(key);
        if (c != null) return c;
        const int n = 64;
        bool[] inside = new bool[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = Mathf.Max(0f, Mathf.Abs((x + 0.5f) / n - 0.5f) - 0.3f);
                float dy = Mathf.Max(0f, Mathf.Abs((y + 0.5f) / n - 0.5f) - 0.3f);
                inside[y * n + x] = dx * dx + dy * dy < 0.02f;
            }
        Texture2D tex = PencilDoodle.Paint(n, n, inside, 3, (u, v) =>
        {
            float r = Mathf.Sqrt((u - 0.5f) * (u - 0.5f) + (v - 0.5f) * (v - 0.5f));
            return r < 0.15f ? Red : r < 0.2f ? Outline : Metal;
        });
        return PencilDoodle.MakeSprite(key, tex);
    }

    /// <summary>笔夹：金属长条。</summary>
    public static Sprite Clip()
    {
        const string key = "RedPenClip";
        Sprite c = PencilDoodle.Cached(key);
        if (c != null) return c;
        const int w = 96, h = 24;
        bool[] inside = new bool[w * h];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                inside[y * w + x] = x > 1 && x < w - 2 && y > 1 && y < h - 2;
        Texture2D tex = PencilDoodle.Paint(w, h, inside, 3, (u, v) => v > 0.6f ? Color.white : Metal);
        return PencilDoodle.MakeSprite(key, tex);
    }

    /// <summary>虚线纹理：前 60% 实、后 40% 空，沿线平铺。</summary>
    public static Texture2D DashTexture()
    {
        if (dash != null) return dash;
        const int w = 32;
        dash = new Texture2D(w, 1, TextureFormat.RGBA32, false);
        for (int x = 0; x < w; x++) dash.SetPixel(x, 0, x < w * 0.6f ? Color.white : new Color(1f, 1f, 1f, 0f));
        dash.wrapMode = TextureWrapMode.Repeat;
        dash.filterMode = FilterMode.Bilinear;
        dash.name = "RedPenDash";
        dash.Apply();
        return dash;
    }

    /// <summary>新建一条世界坐标的线；dashLength &gt; 0 = 虚线（每段虚线的长度，材质要用 DashTexture）。</summary>
    public static LineRenderer NewLine(Transform parent, string name, Material mat, int layerId, int order, float dashLength = 0f)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = mat;
        lr.useWorldSpace = true;
        lr.numCapVertices = dashLength > 0f ? 0 : 3;
        lr.numCornerVertices = 2;
        lr.sortingLayerID = layerId;
        lr.sortingOrder = order;
        if (dashLength > 0f)
        {
            lr.textureMode = LineTextureMode.Tile;
            lr.textureScale = new Vector2(1f / dashLength, 1f);
        }
        lr.positionCount = 0;
        lr.enabled = false;
        return lr;
    }

    public static void SetLine(LineRenderer lr, List<Vector2> pts, Color c, float width)
    {
        if (lr == null) return;
        if (pts.Count < 2 || width <= 0f) { lr.enabled = false; return; }
        lr.enabled = true;
        lr.startColor = lr.endColor = c;
        lr.widthMultiplier = width;
        lr.positionCount = pts.Count;
        for (int i = 0; i < pts.Count; i++) lr.SetPosition(i, pts[i]);
    }
}
