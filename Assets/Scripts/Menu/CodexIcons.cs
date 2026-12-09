using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 图鉴里模组 / 装备的小涂鸦（T24）：全部用代码画，黑色手绘线条，透明底。
/// 每个模组 id 一幅画（没有专门画法的按第一个标签画一个通用图案），第一次用到时画出来并缓存。
/// 坐标用 0..1（左下角为原点），线条有一点固定的抖动，看起来像随手画的。
/// </summary>
public static class CodexIcons
{
    const int Size = 128;
    static readonly Color Ink = new Color(0.1f, 0.1f, 0.12f, 1f);
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { cache.Clear(); }

    /// <summary>取模组 / 装备的涂鸦图标；mod 为 null 时返回 null。</summary>
    public static Sprite Get(RunMod mod)
    {
        if (mod == null) return null;
        Sprite s;
        if (cache.TryGetValue(mod.id, out s) && s != null) return s;
        Doodle d = new Doodle(mod.id);
        if (!Draw(mod.id, d)) DrawByTag(mod.tags != null && mod.tags.Length > 0 ? mod.tags[0] : "", d);
        s = d.ToSprite(mod.id);
        cache[mod.id] = s;
        return s;
    }

    /// <summary>测试 / 调试用：这个 id 有没有专门的画法。</summary>
    public static bool HasCustom(string id) { return Draw(id, null); }

    // ---------------- 每个模组的画法 ----------------

    static bool Draw(string id, Doodle d)
    {
        switch (id)
        {
            // ---- 第一批：墨水 / 反弹 / 画圈 ----
            case "long_refill": // 长效笔芯：一根细长笔芯 + 加号
                if (d == null) return true;
                d.Bar(0.18f, 0.2f, 0.72f, 0.74f, 0.045f);
                d.Line(0.72f, 0.74f, 0.8f, 0.82f);
                d.Plus(0.74f, 0.28f, 0.1f);
                return true;
            case "quick_dry_ink": // 速干墨水：墨滴 + 三道热气
                if (d == null) return true;
                d.Drop(0.4f, 0.42f, 0.26f, true);
                for (int i = 0; i < 3; i++)
                {
                    float x = 0.66f + i * 0.09f;
                    d.Line(x, 0.42f, x - 0.03f, 0.52f, x + 0.02f, 0.62f, x - 0.02f, 0.72f);
                }
                return true;
            case "thick_marker": // 粗头马克笔：马克笔 + 一道粗线
                if (d == null) return true;
                d.Bar(0.5f, 0.42f, 0.86f, 0.78f, 0.09f);
                d.Line(0.44f, 0.36f, 0.5f, 0.42f);
                d.Width = 14f;
                d.Line(0.12f, 0.2f, 0.26f, 0.26f, 0.4f, 0.22f);
                return true;
            case "speed_strip": // 加速贴纸：子弹 + 速度线
                if (d == null) return true;
                d.Circle(0.68f, 0.5f, 0.13f);
                d.Dot(0.68f, 0.5f, 0.05f);
                d.Line(0.14f, 0.62f, 0.46f, 0.62f);
                d.Line(0.08f, 0.5f, 0.46f, 0.5f);
                d.Line(0.14f, 0.38f, 0.46f, 0.38f);
                return true;
            case "split_nib": // 分叉笔尖：一个箭头分成两个
                if (d == null) return true;
                d.Line(0.12f, 0.5f, 0.45f, 0.5f);
                d.Arrow(0.45f, 0.5f, 0.86f, 0.78f, 0.1f);
                d.Arrow(0.45f, 0.5f, 0.86f, 0.22f, 0.1f);
                return true;
            case "loop_practice": // 画圈练习：一圈螺旋 + 墨滴
                if (d == null) return true;
                d.Spiral(0.42f, 0.48f, 0.08f, 0.3f, 1.8f);
                d.Drop(0.8f, 0.76f, 0.12f, true);
                return true;
            case "blackout": // 涂黑：圈里来回涂满
                if (d == null) return true;
                d.Circle(0.5f, 0.5f, 0.34f);
                d.Width = 7f;
                d.Zigzag(0.5f, 0.5f, 0.27f, 7);
                return true;
            case "paper_armor": // 纸板盔甲：盾牌 + 爱心
                if (d == null) return true;
                d.Shield(0.5f, 0.5f, 0.36f);
                d.Heart(0.5f, 0.52f, 0.13f);
                return true;

            // ---- 第二批：倒戈 / 子弹 ----
            case "graffiti_turn": // 旧涂鸦策反（T35 已删，图标留着无害）：两个首尾相接的弯箭头
                if (d == null) return true;
                d.ArcArrow(0.5f, 0.5f, 0.3f, 20f, 160f);
                d.ArcArrow(0.5f, 0.5f, 0.3f, 200f, 340f);
                return true;
            case "red_ink": // 红墨水：墨滴拐弯追向一个叉
                if (d == null) return true;
                d.Drop(0.22f, 0.28f, 0.12f, true);
                d.Line(0.3f, 0.36f, 0.45f, 0.6f, 0.62f, 0.66f);
                d.Arrow(0.62f, 0.66f, 0.72f, 0.62f, 0.07f);
                d.Line(0.74f, 0.82f, 0.9f, 0.66f);
                d.Line(0.9f, 0.82f, 0.74f, 0.66f);
                return true;
            case "whole_class": // 全班起立：三个小人
                if (d == null) return true;
                d.Person(0.22f, 0.4f, 0.17f);
                d.Person(0.5f, 0.44f, 0.2f);
                d.Person(0.78f, 0.4f, 0.17f);
                return true;
            case "yearbook": // 毕业纪念册：一本书 + 星星
                if (d == null) return true;
                d.Rect(0.24f, 0.16f, 0.76f, 0.84f);
                d.Line(0.32f, 0.16f, 0.32f, 0.84f);
                d.Star(0.55f, 0.52f, 0.15f);
                return true;
            case "overtime": // 拖堂：闹钟
                if (d == null) return true;
                d.Clock(0.5f, 0.46f, 0.3f, 0.7f, 0.5f);
                d.Line(0.26f, 0.8f, 0.36f, 0.74f);
                d.Line(0.74f, 0.8f, 0.64f, 0.74f);
                return true;
            case "study_group": // 学习小组：两个小人 + 加号
                if (d == null) return true;
                d.Person(0.28f, 0.42f, 0.19f);
                d.Person(0.56f, 0.42f, 0.19f);
                d.Plus(0.82f, 0.72f, 0.09f);
                return true;
            case "leaky_pen": // 漏墨钢笔：斜放的笔 + 往下滴的墨
                if (d == null) return true;
                d.Bar(0.36f, 0.5f, 0.84f, 0.86f, 0.06f);
                d.Line(0.36f, 0.5f, 0.28f, 0.42f);
                d.Drop(0.24f, 0.26f, 0.08f, true);
                d.Drop(0.42f, 0.18f, 0.06f, true);
                d.Splat(0.66f, 0.18f, 0.08f);
                return true;
            case "heavy_ink": // 浓墨：大墨滴压在线上
                if (d == null) return true;
                d.Drop(0.5f, 0.52f, 0.3f, false);
                d.Line(0.1f, 0.12f, 0.9f, 0.12f);
                return true;
            case "bleed_through": // 力透纸背：箭头穿过两张纸
                if (d == null) return true;
                d.Line(0.36f, 0.2f, 0.36f, 0.8f);
                d.Line(0.6f, 0.2f, 0.6f, 0.8f);
                d.Arrow(0.08f, 0.5f, 0.9f, 0.5f, 0.1f);
                return true;
            case "graze_refill": // 擦边蘸墨：子弹从飞船旁边擦过 + 墨滴
                if (d == null) return true;
                d.Plane(0.36f, 0.42f, 0.22f);
                d.Line(0.08f, 0.82f, 0.4f, 0.74f, 0.66f, 0.56f, 0.82f, 0.26f);
                d.Dot(0.82f, 0.26f, 0.05f);
                d.Drop(0.78f, 0.78f, 0.1f, true);
                return true;
            case "double_tape": // 双面胶：一卷胶带
                if (d == null) return true;
                d.Circle(0.42f, 0.54f, 0.28f);
                d.Circle(0.42f, 0.54f, 0.12f);
                d.Line(0.7f, 0.54f, 0.88f, 0.3f, 0.82f, 0.18f, 0.66f, 0.26f);
                return true;

            // ---- 第三批：老师 ----
            case "act_natural": // 假装认真听讲：眼睛往旁边瞟的笑脸
                if (d == null) return true;
                d.Circle(0.5f, 0.5f, 0.34f);
                d.Circle(0.38f, 0.58f, 0.07f);
                d.Circle(0.62f, 0.58f, 0.07f);
                d.Dot(0.42f, 0.58f, 0.03f);
                d.Dot(0.66f, 0.58f, 0.03f);
                d.Line(0.38f, 0.36f, 0.5f, 0.32f, 0.62f, 0.36f);
                return true;
            case "desk_cover": // 课本挡脸：立起来的书挡住半张脸
                if (d == null) return true;
                d.Circle(0.5f, 0.7f, 0.15f);
                d.Line(0.16f, 0.62f, 0.5f, 0.5f, 0.84f, 0.62f, 0.84f, 0.18f, 0.5f, 0.08f, 0.16f, 0.18f, 0.16f, 0.62f);
                d.Line(0.5f, 0.5f, 0.5f, 0.08f);
                return true;
            case "passing_notes": // 传小纸条：折起来的纸条 + 虚线
                if (d == null) return true;
                d.Note(0.6f, 0.56f, 0.22f);
                d.Dashed(0.08f, 0.24f, 0.4f, 0.44f, 5);
                return true;

            // ---- 超级模组 ----
            case "doodle_master": // 涂鸦大师：皇冠
                if (d == null) return true;
                d.Line(0.14f, 0.3f, 0.14f, 0.66f, 0.32f, 0.48f, 0.5f, 0.76f, 0.68f, 0.48f, 0.86f, 0.66f, 0.86f, 0.3f, 0.14f, 0.3f);
                d.Dot(0.5f, 0.42f, 0.04f);
                d.Line(0.14f, 0.2f, 0.86f, 0.2f);
                return true;
            case "one_stroke_art": // 一笔画：一个圈，里面有虚线涟漪
                if (d == null) return true;
                d.Spiral(0.5f, 0.5f, 0.34f, 0.36f, 1.05f);
                d.DashedCircle(0.5f, 0.5f, 0.2f, 10);
                d.Dot(0.5f, 0.5f, 0.04f);
                return true;
            case "ruler_compass": // 尺规作图：直尺 + 圆规
                if (d == null) return true;
                d.Bar(0.1f, 0.18f, 0.9f, 0.18f, 0.06f);
                for (int i = 1; i < 8; i++) d.Line(0.1f + i * 0.1f, 0.24f, 0.1f + i * 0.1f, 0.2f);
                d.Line(0.3f, 0.32f, 0.5f, 0.84f, 0.7f, 0.32f);
                d.Circle(0.5f, 0.84f, 0.04f);
                return true;
            case "carbon_copy": // 复写纸：中间一条虚线，左右镜像的两架飞机
                if (d == null) return true;
                d.Dashed(0.5f, 0.1f, 0.5f, 0.9f, 7);
                d.Plane(0.28f, 0.5f, 0.18f);
                d.Plane(0.72f, 0.5f, 0.18f, true);
                return true;
            case "passed_note_network": // 纸条情报网：三张纸条连成一张网
                if (d == null) return true;
                d.Dashed(0.22f, 0.72f, 0.78f, 0.72f, 6);
                d.Dashed(0.22f, 0.72f, 0.5f, 0.26f, 5);
                d.Dashed(0.78f, 0.72f, 0.5f, 0.26f, 5);
                d.Note(0.22f, 0.72f, 0.11f);
                d.Note(0.78f, 0.72f, 0.11f);
                d.Note(0.5f, 0.26f, 0.11f);
                return true;

            // ---- 装备：笔 ----
            case "pen_pencil": // 铅笔
                if (d == null) return true;
                d.Pencil(0.18f, 0.18f, 0.84f, 0.84f, 0.08f);
                return true;
            case "pen_fountain": // 钢笔笔尖
                if (d == null) return true;
                d.Line(0.5f, 0.1f, 0.26f, 0.5f, 0.32f, 0.74f, 0.68f, 0.74f, 0.74f, 0.5f, 0.5f, 0.1f);
                d.Line(0.5f, 0.1f, 0.5f, 0.44f);
                d.Circle(0.5f, 0.5f, 0.05f);
                d.Rect(0.3f, 0.74f, 0.7f, 0.9f);
                return true;
            case "pen_highlighter": // 荧光笔：粗笔身 + 斜切笔头 + 一道宽线
                if (d == null) return true;
                d.Bar(0.44f, 0.44f, 0.86f, 0.86f, 0.11f);
                d.Line(0.36f, 0.48f, 0.3f, 0.3f, 0.48f, 0.36f);
                d.Width = 12f;
                d.Line(0.08f, 0.16f, 0.36f, 0.16f);
                return true;
            case "pen_correctiontape": // 修正带：带盒 + 拉出来的一段白带
                if (d == null) return true;
                d.Line(0.2f, 0.3f, 0.2f, 0.76f, 0.62f, 0.76f, 0.8f, 0.5f, 0.62f, 0.3f, 0.2f, 0.3f);
                d.Circle(0.4f, 0.53f, 0.12f);
                d.Line(0.8f, 0.5f, 0.9f, 0.44f);
                d.Rect(0.1f, 0.1f, 0.9f, 0.18f);
                return true;
            case "pen_spicystrip": // 辣条（T35）：一根斜放的波纹长条 + 几粒辣椒籽
                if (d == null) return true;
                {
                    const int n = 9;
                    float[] top = new float[(n + 1) * 2];
                    float[] bottom = new float[(n + 1) * 2];
                    for (int i = 0; i <= n; i++)
                    {
                        float k = (float)i / n;
                        float x = Mathf.Lerp(0.14f, 0.86f, k), y = Mathf.Lerp(0.18f, 0.82f, k);
                        float w = 0.035f * Mathf.Sin(k * Mathf.PI * 6f); // 波纹
                        top[i * 2] = x - 0.08f + w; top[i * 2 + 1] = y + 0.08f + w;
                        bottom[i * 2] = x + 0.08f + w; bottom[i * 2 + 1] = y - 0.08f + w;
                    }
                    d.Line(top);
                    d.Line(bottom);
                    d.Line(top[0], top[1], bottom[0], bottom[1]);
                    d.Line(top[n * 2], top[n * 2 + 1], bottom[n * 2], bottom[n * 2 + 1]);
                    d.Dot(0.38f, 0.42f, 0.02f);
                    d.Dot(0.52f, 0.5f, 0.02f);
                    d.Dot(0.64f, 0.66f, 0.02f);
                }
                return true;

            // ---- 装备：文具（技能） ----
            case "tool_Bait": // 纸团：揉皱的纸球
                if (d == null) return true;
                d.Crumple(0.5f, 0.5f, 0.32f);
                return true;
            case "tool_Shield": // 胶带护盾：盾牌上贴一条胶带
                if (d == null) return true;
                d.Shield(0.5f, 0.5f, 0.36f);
                d.Line(0.2f, 0.62f, 0.8f, 0.42f);
                d.Line(0.22f, 0.5f, 0.78f, 0.3f);
                return true;
            case "tool_Invensible": // 修正液：小瓶子 + 刷头 + 星光
                if (d == null) return true;
                d.Line(0.3f, 0.12f, 0.3f, 0.52f, 0.4f, 0.6f, 0.4f, 0.7f, 0.6f, 0.7f, 0.6f, 0.6f, 0.7f, 0.52f, 0.7f, 0.12f, 0.3f, 0.12f);
                d.Rect(0.42f, 0.7f, 0.58f, 0.86f);
                d.Line(0.34f, 0.36f, 0.66f, 0.36f);
                d.Sparkle(0.84f, 0.76f, 0.08f);
                return true;

            // ---- 装备：机身 ----
            case "hull_paper_plane": // 纸飞机
                if (d == null) return true;
                d.Line(0.1f, 0.42f, 0.9f, 0.72f, 0.42f, 0.22f, 0.1f, 0.42f);
                d.Line(0.42f, 0.22f, 0.46f, 0.44f, 0.9f, 0.72f);
                d.Line(0.46f, 0.44f, 0.36f, 0.36f);
                return true;
            case "hull_ufo_mode": // UFO
                if (d == null) return true;
                d.Ellipse(0.5f, 0.46f, 0.38f, 0.12f);
                d.Arc(0.5f, 0.52f, 0.18f, 0f, 180f);
                d.Dot(0.32f, 0.46f, 0.025f);
                d.Dot(0.5f, 0.42f, 0.025f);
                d.Dot(0.68f, 0.46f, 0.025f);
                d.Dashed(0.38f, 0.32f, 0.3f, 0.12f, 3);
                d.Dashed(0.62f, 0.32f, 0.7f, 0.12f, 3);
                return true;
            case "hull_pencil_tank": // 铅笔坦克：履带 + 炮塔 + 铅笔炮管
                if (d == null) return true;
                d.Capsule(0.12f, 0.18f, 0.88f, 0.36f);
                for (int i = 0; i < 4; i++) d.Circle(0.25f + i * 0.17f, 0.27f, 0.05f);
                d.Rect(0.28f, 0.36f, 0.66f, 0.56f);
                d.Pencil(0.6f, 0.48f, 0.92f, 0.72f, 0.045f);
                return true;
        }
        return false;
    }

    /// <summary>没有专门画法的模组：按第一个标签画一个通用图案。</summary>
    static void DrawByTag(string tag, Doodle d)
    {
        switch (tag)
        {
            case "ink": d.Drop(0.5f, 0.5f, 0.3f, true); break;
            case "loop": d.Spiral(0.5f, 0.5f, 0.1f, 0.32f, 1.6f); break;
            case "ally": d.ArcArrow(0.5f, 0.5f, 0.3f, 20f, 160f); d.ArcArrow(0.5f, 0.5f, 0.3f, 200f, 340f); break;
            case "teacher": d.Circle(0.32f, 0.5f, 0.15f); d.Circle(0.68f, 0.5f, 0.15f); d.Line(0.47f, 0.52f, 0.53f, 0.52f); break;
            default: d.Star(0.5f, 0.5f, 0.32f); break;
        }
    }

    // ---------------- 画笔 ----------------

    /// <summary>一张 128×128 的透明画布，往上画抖动的黑线。</summary>
    sealed class Doodle
    {
        readonly float[] alpha = new float[Size * Size];
        readonly System.Random rng;
        public float Width = 5f; // 像素

        public Doodle(string seed)
        {
            int h = 17;
            if (seed != null) foreach (char c in seed) h = h * 31 + c;
            rng = new System.Random(h);
        }

        float J() { return ((float)rng.NextDouble() - 0.5f) * 0.016f; }

        /// <summary>折线：参数是 x0, y0, x1, y1, ...（0..1）。每个点有一点抖动，长线段中间再加一个抖动点。</summary>
        public void Line(params float[] xy)
        {
            List<Vector2> pts = new List<Vector2>();
            for (int i = 0; i + 1 < xy.Length; i += 2) pts.Add(new Vector2(xy[i], xy[i + 1]));
            Poly(pts, false);
        }

        void Poly(List<Vector2> pts, bool closed)
        {
            if (pts.Count == 0) return;
            List<Vector2> j = new List<Vector2>();
            int n = closed ? pts.Count + 1 : pts.Count;
            Vector2 first = pts[0] + new Vector2(J(), J());
            j.Add(first);
            for (int i = 1; i < n; i++)
            {
                Vector2 a = pts[i - 1], b = pts[i % pts.Count];
                if ((b - a).magnitude > 0.3f) j.Add((a + b) * 0.5f + new Vector2(J(), J()));
                j.Add(closed && i == pts.Count ? first : b + new Vector2(J(), J()));
            }
            for (int i = 1; i < j.Count; i++) Seg(j[i - 1], j[i]);
            if (j.Count == 1) Seg(j[0], j[0]);
        }

        /// <summary>把一段线段按距离场画进 alpha（边缘 1.5 像素柔化）。</summary>
        void Seg(Vector2 a, Vector2 b)
        {
            a *= Size; b *= Size;
            float r = Width * 0.5f;
            int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x) - r - 2)), x1 = Mathf.Min(Size - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x) + r + 2));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y) - r - 2)), y1 = Mathf.Min(Size - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y) + r + 2));
            Vector2 ab = b - a;
            float len2 = Mathf.Max(1e-6f, ab.sqrMagnitude);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    Vector2 p = new Vector2(x + 0.5f, y + 0.5f);
                    float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
                    float dist = (p - (a + ab * t)).magnitude;
                    float v = Mathf.Clamp01(r + 0.75f - dist);
                    int k = y * Size + x;
                    if (v > alpha[k]) alpha[k] = v;
                }
        }

        public void Arc(float cx, float cy, float r, float fromDeg, float toDeg) { Ellipse(cx, cy, r, r, fromDeg, toDeg); }

        public void Circle(float cx, float cy, float r) { Ellipse(cx, cy, r, r); }

        public void Ellipse(float cx, float cy, float rx, float ry, float fromDeg = 0f, float toDeg = 360f)
        {
            int n = Mathf.Max(8, Mathf.CeilToInt(Mathf.Abs(toDeg - fromDeg) / 12f));
            List<Vector2> pts = new List<Vector2>();
            bool full = Mathf.Abs(toDeg - fromDeg) >= 359.9f;
            int count = full ? n : n + 1;
            for (int i = 0; i < count; i++)
            {
                float a = Mathf.Lerp(fromDeg, toDeg, i / (float)n) * Mathf.Deg2Rad;
                pts.Add(new Vector2(cx + Mathf.Cos(a) * rx, cy + Mathf.Sin(a) * ry));
            }
            Poly(pts, full);
        }

        public void Dot(float cx, float cy, float r)
        {
            float w = Width;
            Width = r * 2f * Size;
            Seg(new Vector2(cx, cy), new Vector2(cx, cy));
            Width = w;
        }

        public void Rect(float x0, float y0, float x1, float y1)
        {
            Poly(new List<Vector2> { new Vector2(x0, y0), new Vector2(x0, y1), new Vector2(x1, y1), new Vector2(x1, y0) }, true);
        }

        /// <summary>沿 a→b 的长方条（半宽 hw），两端封口。</summary>
        public void Bar(float ax, float ay, float bx, float by, float hw)
        {
            Vector2 a = new Vector2(ax, ay), b = new Vector2(bx, by);
            Vector2 n = Vector2.Perpendicular((b - a).normalized) * hw;
            Poly(new List<Vector2> { a + n, b + n, b - n, a - n }, true);
        }

        public void Capsule(float x0, float y0, float x1, float y1)
        {
            float r = (y1 - y0) * 0.5f, cy = (y0 + y1) * 0.5f;
            Line(x0 + r, y1, x1 - r, y1);
            Line(x0 + r, y0, x1 - r, y0);
            Arc(x1 - r, cy, r, -90f, 90f);
            Arc(x0 + r, cy, r, 90f, 270f);
        }

        /// <summary>铅笔：笔杆从 a 到 b（b 端是橡皮），a 端是削尖的笔头。</summary>
        public void Pencil(float ax, float ay, float bx, float by, float hw)
        {
            Vector2 a = new Vector2(ax, ay), b = new Vector2(bx, by);
            Vector2 dir = (b - a).normalized, n = Vector2.Perpendicular(dir) * hw;
            Vector2 tipBase = a + dir * hw * 3f;
            Poly(new List<Vector2> { tipBase + n, b + n, b - n, tipBase - n }, true);
            Poly(new List<Vector2> { tipBase + n, a, tipBase - n }, false);
            Vector2 band = b - dir * hw * 1.6f;
            Seg(band + n, band - n);
            Vector2 lead = a + dir * hw * 1.1f;
            Seg(lead + n * 0.35f, lead - n * 0.35f);
        }

        public void Arrow(float ax, float ay, float bx, float by, float head)
        {
            Line(ax, ay, bx, by);
            Vector2 b = new Vector2(bx, by), dir = (b - new Vector2(ax, ay)).normalized;
            Vector2 l = b - (Vector2)(Quaternion.Euler(0f, 0f, 30f) * dir) * head;
            Vector2 r = b - (Vector2)(Quaternion.Euler(0f, 0f, -30f) * dir) * head;
            Line(l.x, l.y, bx, by, r.x, r.y);
        }

        /// <summary>圆弧箭头：沿圆从 fromDeg 逆时针画到 toDeg，终点带箭头。</summary>
        public void ArcArrow(float cx, float cy, float r, float fromDeg, float toDeg)
        {
            Arc(cx, cy, r, fromDeg, toDeg);
            float a = toDeg * Mathf.Deg2Rad;
            Vector2 end = new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r);
            Vector2 tan = new Vector2(-Mathf.Sin(a), Mathf.Cos(a));
            Vector2 l = end - (Vector2)(Quaternion.Euler(0f, 0f, 35f) * tan) * 0.1f;
            Vector2 rr = end - (Vector2)(Quaternion.Euler(0f, 0f, -35f) * tan) * 0.1f;
            Line(l.x, l.y, end.x, end.y, rr.x, rr.y);
        }

        public void Spiral(float cx, float cy, float r0, float r1, float turns)
        {
            int n = Mathf.CeilToInt(turns * 30f);
            List<Vector2> pts = new List<Vector2>();
            for (int i = 0; i <= n; i++)
            {
                float t = i / (float)n;
                float a = t * turns * Mathf.PI * 2f;
                float r = Mathf.Lerp(r0, r1, t);
                pts.Add(new Vector2(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r));
            }
            Poly(pts, false);
        }

        /// <summary>墨滴：尖朝上，size 约为高度的一半。hollow = 空心带一点高光，否则涂实。</summary>
        public void Drop(float cx, float cy, float size, bool hollow)
        {
            float r = size * 0.6f;
            Vector2 c = new Vector2(cx, cy - size * 0.3f);
            List<Vector2> pts = new List<Vector2> { new Vector2(cx, cy + size) };
            for (int i = 0; i <= 14; i++)
            {
                float a = Mathf.Lerp(40f, -220f, i / 14f) * Mathf.Deg2Rad;
                pts.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r);
            }
            pts.Add(new Vector2(cx, cy + size));
            Poly(pts, false);
            if (hollow) Arc(c.x, c.y, r * 0.55f, 200f, 250f); // 小高光
            else
            {
                float w = Width;
                Width = r * Size * 1.1f;
                Seg(c, c);
                Width = w;
            }
        }

        public void Splat(float cx, float cy, float r)
        {
            Dot(cx, cy, r * 0.6f);
            for (int i = 0; i < 5; i++)
            {
                float a = (i * 72f + 15f) * Mathf.Deg2Rad;
                Dot(cx + Mathf.Cos(a) * r, cy + Mathf.Sin(a) * r * 0.6f, r * 0.18f);
            }
        }

        public void Plus(float cx, float cy, float r)
        {
            Line(cx - r, cy, cx + r, cy);
            Line(cx, cy - r, cx, cy + r);
        }

        public void Star(float cx, float cy, float r)
        {
            List<Vector2> pts = new List<Vector2>();
            for (int i = 0; i < 10; i++)
            {
                float a = (90f + i * 36f) * Mathf.Deg2Rad;
                float rr = i % 2 == 0 ? r : r * 0.42f;
                pts.Add(new Vector2(cx + Mathf.Cos(a) * rr, cy + Mathf.Sin(a) * rr));
            }
            Poly(pts, true);
        }

        public void Sparkle(float cx, float cy, float r)
        {
            Line(cx - r, cy, cx + r, cy);
            Line(cx, cy - r, cx, cy + r);
            Line(cx - r * 0.5f, cy - r * 0.5f, cx + r * 0.5f, cy + r * 0.5f);
            Line(cx - r * 0.5f, cy + r * 0.5f, cx + r * 0.5f, cy - r * 0.5f);
        }

        public void Heart(float cx, float cy, float s)
        {
            List<Vector2> pts = new List<Vector2>();
            for (int i = 0; i <= 28; i++)
            {
                float t = i / 28f * Mathf.PI * 2f;
                float x = 16f * Mathf.Pow(Mathf.Sin(t), 3f);
                float y = 13f * Mathf.Cos(t) - 5f * Mathf.Cos(2f * t) - 2f * Mathf.Cos(3f * t) - Mathf.Cos(4f * t);
                pts.Add(new Vector2(cx + x / 16f * s, cy + y / 16f * s));
            }
            Poly(pts, false);
        }

        public void Shield(float cx, float cy, float r)
        {
            Line(cx - r * 0.8f, cy + r * 0.8f, cx, cy + r, cx + r * 0.8f, cy + r * 0.8f,
                 cx + r * 0.75f, cy - r * 0.1f, cx, cy - r, cx - r * 0.75f, cy - r * 0.1f, cx - r * 0.8f, cy + r * 0.8f);
        }

        /// <summary>钟：handLong / handShort 是指针长度占半径的比例。</summary>
        public void Clock(float cx, float cy, float r, float handLong, float handShort)
        {
            Circle(cx, cy, r);
            Line(cx, cy, cx, cy + r * handLong);
            Line(cx, cy, cx + r * handShort, cy);
            Dot(cx, cy, 0.025f);
        }

        /// <summary>简笔小人：(cx, cy) 是身体中点，s 是身高的一半。</summary>
        public void Person(float cx, float cy, float s)
        {
            Circle(cx, cy + s * 0.75f, s * 0.28f);
            Line(cx, cy + s * 0.47f, cx, cy - s * 0.35f);
            Line(cx - s * 0.4f, cy + s * 0.5f, cx, cy + s * 0.2f, cx + s * 0.4f, cy + s * 0.5f); // 举手
            Line(cx - s * 0.32f, cy - s * 1f, cx, cy - s * 0.35f, cx + s * 0.32f, cy - s * 1f);
        }

        /// <summary>折起来的小纸条（菱形 + 中间折痕）。</summary>
        public void Note(float cx, float cy, float r)
        {
            Line(cx - r, cy, cx, cy + r * 0.7f, cx + r, cy, cx, cy - r * 0.7f, cx - r, cy);
            Line(cx - r, cy, cx + r, cy);
        }

        public void Dashed(float ax, float ay, float bx, float by, int dashes)
        {
            for (int i = 0; i < dashes; i++)
            {
                float t0 = i / (float)dashes, t1 = (i + 0.55f) / dashes;
                Line(Mathf.Lerp(ax, bx, t0), Mathf.Lerp(ay, by, t0), Mathf.Lerp(ax, bx, t1), Mathf.Lerp(ay, by, t1));
            }
        }

        public void DashedCircle(float cx, float cy, float r, int dashes)
        {
            for (int i = 0; i < dashes; i++)
            {
                float a0 = i * 360f / dashes;
                Arc(cx, cy, r, a0, a0 + 360f / dashes * 0.55f);
            }
        }

        /// <summary>在圆里来回涂（之字形填满）。</summary>
        public void Zigzag(float cx, float cy, float r, int rows)
        {
            List<Vector2> pts = new List<Vector2>();
            for (int i = 0; i <= rows; i++)
            {
                float y = cy + r - i * 2f * r / rows;
                float hw = Mathf.Sqrt(Mathf.Max(0f, r * r - (y - cy) * (y - cy)));
                pts.Add(new Vector2(i % 2 == 0 ? cx - hw : cx + hw, y));
            }
            Poly(pts, false);
        }

        /// <summary>小飞船（三角形 + 尾焰），mirror = 朝左。</summary>
        public void Plane(float cx, float cy, float s, bool mirror = false)
        {
            float m = mirror ? -1f : 1f;
            Line(cx - s * 0.5f * m, cy - s * 0.6f, cx + s * 0.7f * m, cy, cx - s * 0.5f * m, cy + s * 0.6f, cx - s * 0.2f * m, cy, cx - s * 0.5f * m, cy - s * 0.6f);
        }

        /// <summary>揉皱的纸团：不规则的圆 + 几道折痕。</summary>
        public void Crumple(float cx, float cy, float r)
        {
            List<Vector2> pts = new List<Vector2>();
            for (int i = 0; i < 11; i++)
            {
                float a = i * Mathf.PI * 2f / 11f;
                float rr = r * (0.82f + (float)rng.NextDouble() * 0.22f);
                pts.Add(new Vector2(cx + Mathf.Cos(a) * rr, cy + Mathf.Sin(a) * rr));
            }
            Poly(pts, true);
            Line(cx - r * 0.5f, cy + r * 0.3f, cx - r * 0.05f, cy + r * 0.05f, cx + r * 0.3f, cy + r * 0.45f);
            Line(cx - r * 0.05f, cy + r * 0.05f, cx + r * 0.1f, cy - r * 0.5f);
            Line(cx + r * 0.1f, cy - r * 0.2f, cx + r * 0.55f, cy - r * 0.1f);
            Line(cx - r * 0.6f, cy - r * 0.25f, cx - r * 0.2f, cy - r * 0.35f);
        }

        public Sprite ToSprite(string name)
        {
            Texture2D tex = new Texture2D(Size, Size, TextureFormat.RGBA32, false);
            tex.name = "CodexIcon_" + name;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            Color32[] px = new Color32[Size * Size];
            Color32 ink = Ink;
            for (int i = 0; i < px.Length; i++)
            {
                byte a = (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha[i]) * 255f);
                px[i] = new Color32(ink.r, ink.g, ink.b, a);
            }
            tex.SetPixels32(px);
            tex.Apply(false, false); // 保持可读：冒烟测试会导出 PNG 检查
            Sprite s = Sprite.Create(tex, new Rect(0, 0, Size, Size), new Vector2(0.5f, 0.5f), 100f);
            s.name = tex.name;
            return s;
        }
    }
}
