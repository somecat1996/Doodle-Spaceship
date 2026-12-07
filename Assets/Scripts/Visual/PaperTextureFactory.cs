using UnityEngine;

/// <summary>
/// 程序生成四种纸面纹理（静态纹理，每页只生成一次，不逐帧生成）：
///  0 方格纸：浅蓝网格（每 gridMajorEvery 格一条粗线）；
///  1 横线纸：浅蓝横线 + 左侧红色边距线 + 活页孔；
///  2 草稿纸：微黄纸色，淡淡的被擦掉的算式、划掉的算式和橡皮擦痕；
///  3 试卷背面：白纸，透出镜像的题号、文字条、分数框（模糊、很淡）。
/// 都带颗粒噪点和低频斑驳。
///
/// 纹理覆盖 texWorld（镜头视野 + 防震边距），纸张本身占 sheet（= 飞船可活动范围，
/// 即视野向内缩 PlayerController.screenMargin），sheet 之外画下层纸页、投影和桌面。
/// </summary>
public static class PaperTextureFactory
{
    public const int Grid = 0, Lined = 1, Scratch = 2, ExamBack = 3;
    public const int MaxTextureSize = 4096;

    /// <summary>
    /// 课间 Swap Paper 用：页序号 → 指定的纸面样式（返回 &lt; 0 表示不改）。由 Pages/Intermission 设置，销毁时清空。
    /// </summary>
    public static System.Func<int, int> StyleOverride;

    /// <summary>页序号 → 纸面样式（超过 4 页时循环）。</summary>
    public static int StyleForPage(int pageIndex)
    {
        if (StyleOverride != null)
        {
            int o = StyleOverride(pageIndex);
            if (o >= 0) return o % 4;
        }
        return ((pageIndex % 4) + 4) % 4;
    }

    public static Texture2D Generate(int style, PaperSettings s, Rect texWorld, Rect sheet, float pixelsPerUnit, int seed)
    {
        int w = Mathf.Clamp(Mathf.RoundToInt(texWorld.width * pixelsPerUnit), 8, MaxTextureSize);
        int h = Mathf.Clamp(Mathf.RoundToInt(texWorld.height * pixelsPerUnit), 8, MaxTextureSize);
        float ppx = w / texWorld.width;
        float ppy = h / texWorld.height;

        System.Random rng = new System.Random(seed);
        float ox = (float)(rng.NextDouble() * 500.0) + 10f;
        float oy = (float)(rng.NextDouble() * 500.0) + 10f;

        // 铅笔/印刷层（灰度 alpha）
        InkCanvas ink = null;
        InkCanvas red = null; // 红笔批改痕迹（T29，默认没有）
        Color inkColor = Color.black;
        Color paper;
        switch (style)
        {
            case Grid: paper = s.gridPaper; break;
            case Lined: paper = s.linedPaper; break;
            case Scratch:
                paper = s.scratchPaper;
                inkColor = s.graphite;
                ink = new InkCanvas(w, h, texWorld, ppx, ppy);
                BuildScratch(ink, s, sheet, rng, ox, oy);
                break;
            default:
                paper = s.examPaper;
                inkColor = s.examPrint;
                ink = new InkCanvas(w, h, texWorld, ppx, ppy);
                BuildExamBack(ink, s, sheet, rng, ox, oy);
                if (Page4Options.RedPenBoss)
                {
                    red = new InkCanvas(w, h, texWorld, ppx, ppy);
                    BuildRedMarks(red, s, sheet, new System.Random(seed + 77));
                }
                break;
        }

        // 活页孔（只在横线纸上）
        int holes = style == Lined ? Mathf.Max(0, s.punchHoles) : 0;
        Vector2[] holeCenters = new Vector2[holes];
        for (int i = 0; i < holes; i++)
            holeCenters[i] = new Vector2(sheet.xMin + s.marginX * 0.38f,
                                         Mathf.Lerp(sheet.yMax, sheet.yMin, (i + 1f) / (holes + 1f)));
        float holeR2 = s.punchHoleRadius * s.punchHoleRadius;

        Color32[] px = new Color32[w * h];
        float gridHalf = s.gridLineWidthPx * 0.5f;
        float linedHalf = s.linedLineWidthPx * 0.5f;
        int majorEvery = Mathf.Max(1, s.gridMajorEvery);
        float cell = Mathf.Max(0.05f, s.gridCell);
        float spacing = Mathf.Max(0.05f, s.lineSpacing);

        for (int y = 0; y < h; y++)
        {
            float wy = texWorld.yMin + (y + 0.5f) / ppy;
            for (int x = 0; x < w; x++)
            {
                float wx = texWorld.xMin + (x + 0.5f) / ppx;
                int i = y * w + x;

                bool inSheet = wx >= sheet.xMin && wx <= sheet.xMax && wy >= sheet.yMin && wy <= sheet.yMax;
                bool inHole = false;
                if (inSheet && holes > 0)
                {
                    for (int k = 0; k < holes; k++)
                    {
                        float hx = wx - holeCenters[k].x, hy = wy - holeCenters[k].y;
                        if (hx * hx + hy * hy < holeR2) { inHole = true; break; }
                    }
                }

                Color c;
                if (inSheet && !inHole)
                {
                    c = paper;
                    if (style == Grid)
                    {
                        float gx = wx - sheet.xMin, gy = sheet.yMax - wy;
                        int ix = Mathf.RoundToInt(gx / cell), iy = Mathf.RoundToInt(gy / cell);
                        float covX = Mathf.Clamp01(gridHalf + 0.5f - Mathf.Abs(gx - ix * cell) * ppx);
                        float covY = Mathf.Clamp01(gridHalf + 0.5f - Mathf.Abs(gy - iy * cell) * ppy);
                        if (covX > 0f) c = Blend(c, ix % majorEvery == 0 ? s.gridMajorLine : s.gridLine, covX);
                        if (covY > 0f) c = Blend(c, iy % majorEvery == 0 ? s.gridMajorLine : s.gridLine, covY);
                    }
                    else if (style == Lined)
                    {
                        float gy = sheet.yMax - wy - s.lineTopGap;
                        if (gy > -spacing * 0.5f)
                        {
                            int iy = Mathf.Max(0, Mathf.RoundToInt(gy / spacing));
                            float cov = Mathf.Clamp01(linedHalf + 0.5f - Mathf.Abs(gy - iy * spacing) * ppy);
                            if (cov > 0f) c = Blend(c, s.linedLine, cov);
                        }
                        float mx = wx - (sheet.xMin + s.marginX);
                        float m1 = Mathf.Clamp01(linedHalf + 0.5f - Mathf.Abs(mx) * ppx);
                        float m2 = Mathf.Clamp01(linedHalf * 0.6f + 0.5f - Mathf.Abs(mx - 0.08f) * ppx) * 0.6f;
                        float m = Mathf.Max(m1, m2);
                        if (m > 0f) c = Blend(c, s.linedMargin, m);
                    }

                    if (ink != null)
                    {
                        float a = ink.a[i];
                        if (a > 0f) c = Color.Lerp(c, inkColor, Mathf.Clamp01(a));
                    }

                    if (red != null && red.a[i] > 0f) c = Color.Lerp(c, s.examRedMark, Mathf.Clamp01(red.a[i]) * s.examRedMarkAlpha);

                    // 纸边内侧轻微变暗
                    float din = Mathf.Min(Mathf.Min(wx - sheet.xMin, sheet.xMax - wx), Mathf.Min(wy - sheet.yMin, sheet.yMax - wy));
                    if (din < s.innerEdgeWidth)
                    {
                        float k = 1f - din / Mathf.Max(0.001f, s.innerEdgeWidth);
                        c *= 1f - s.innerEdgeDarken * k * k;
                        if (din * Mathf.Min(ppx, ppy) < 1f) c *= 0.85f; // 1 像素的纸边线
                    }
                }
                else
                {
                    c = Outside(s, sheet, wx, wy, ppx, ox, oy);
                    if (inHole)
                    {
                        // 孔里能看到下层的纸，孔的上沿有一点阴影
                        float hy = 0f;
                        for (int k = 0; k < holes; k++)
                        {
                            float dx = wx - holeCenters[k].x, dy = wy - holeCenters[k].y;
                            if (dx * dx + dy * dy < holeR2) { hy = dy; break; }
                        }
                        float t = Mathf.Clamp01(0.5f + 0.5f * hy / Mathf.Max(0.001f, s.punchHoleRadius));
                        c = Color.Lerp(s.stackPaperColor, s.stackPaperColor * 0.7f, t);
                        c.a = 1f;
                    }
                }

                // 纸张颗粒和斑驳
                float n = (Hash(x, y, seed) - 0.5f) * 2f * s.grainStrength
                        + (Mathf.PerlinNoise(wx * s.blotchFrequency + ox, wy * s.blotchFrequency + oy) - 0.5f) * 2f * s.blotchStrength;
                float f = 1f + n;
                px[i] = new Color32(ToByte(c.r * f), ToByte(c.g * f), ToByte(c.b * f), 255);
            }
        }

        Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.name = "Paper_" + style;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.SetPixels32(px);
        tex.Apply(false, true); // 上传后释放 CPU 端内存
        return tex;
    }

    // ---------------- 纸外：下层纸页、投影、桌面 ----------------

    static Color Outside(PaperSettings s, Rect sheet, float wx, float wy, float ppx, float ox, float oy)
    {
        // 桌面木纹：横向拉伸的噪声
        float wood = Mathf.PerlinNoise(wx * 0.35f + ox, wy * 5f + oy);
        Color c = s.deskColor * (0.9f + 0.2f * wood);
        c.a = 1f;

        float px1 = 1f / Mathf.Max(1f, ppx);
        for (int k = Mathf.Max(0, s.stackPages); k >= 1; k--)
        {
            Rect r = Shift(sheet, s.stackOffset * k);
            c *= 1f - s.shadowStrength * 0.6f * Falloff(RectSdf(Shift(r, s.shadowOffset), wx, wy), s.shadowSoftness);
            float d = RectSdf(r, wx, wy);
            if (d <= 0f)
            {
                c = s.stackPaperColor * (1f - 0.04f * k);
                if (d > -px1) c *= 0.8f; // 纸边线
                c.a = 1f;
            }
        }
        c *= 1f - s.shadowStrength * Falloff(RectSdf(Shift(sheet, s.shadowOffset), wx, wy), s.shadowSoftness);
        c.a = 1f;
        return c;
    }

    static Rect Shift(Rect r, Vector2 o) { return new Rect(r.x + o.x, r.y + o.y, r.width, r.height); }

    /// <summary>点到矩形的有符号距离（内部为负）。</summary>
    static float RectSdf(Rect r, float x, float y)
    {
        float dx = Mathf.Max(r.xMin - x, x - r.xMax);
        float dy = Mathf.Max(r.yMin - y, y - r.yMax);
        float ox = Mathf.Max(dx, 0f), oy = Mathf.Max(dy, 0f);
        return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(dx, dy), 0f);
    }

    static float Falloff(float d, float softness)
    {
        if (d <= 0f) return 1f;
        float t = Mathf.Clamp01(1f - d / Mathf.Max(0.001f, softness));
        return t * t;
    }

    static Color Blend(Color c, Color line, float coverage)
    {
        Color r = Color.Lerp(c, line, line.a * coverage);
        r.a = 1f;
        return r;
    }

    static byte ToByte(float v) { return (byte)Mathf.Clamp(Mathf.RoundToInt(v * 255f), 0, 255); }

    static float Hash(int x, int y, int s)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + s * 982451653);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777216f;
        }
    }

    static float Range(System.Random rng, float a, float b) { return a + (float)rng.NextDouble() * (b - a); }

    // ---------------- 草稿纸 ----------------

    static readonly string[] Formulas =
    {
        "3x+5=17", "x=4", "y=2x-1", "(x+2)(x-3)=0", "12/4=3", "x+y=10", "2x=8", "45+38=83",
        "7x7=49", "y=3", "x=-2", "0.5x=6", "16-9=7", "(3+4)x2=14", "x=12", "9/3=3", "y=x+1", "128+64=192"
    };

    static void BuildScratch(InkCanvas ink, PaperSettings s, Rect sheet, System.Random rng, float ox, float oy)
    {
        System.Collections.Generic.List<Rect> used = new System.Collections.Generic.List<Rect>();

        // 1. 被擦掉的算式：画完整体模糊，再按噪声"擦"掉一部分
        for (int i = 0; i < s.erasedFormulas; i++)
        {
            string f = Formulas[rng.Next(Formulas.Length)];
            float hgt = Range(rng, 0.32f, 0.52f);
            Vector2 o = Place(used, sheet, TextWidth(f) * hgt, hgt, rng);
            DrawText(ink, f, o, hgt, Range(rng, -6f, 6f), hgt * 0.075f, s.erasedAlpha * Range(rng, 0.6f, 1f), false, rng, 0.05f);
        }
        ink.Blur(1);
        ink.EraseByNoise(2.2f, ox + 31f, oy + 17f);

        // 2. 划掉的算式：更清楚一点，上面画删除线或乱涂
        for (int i = 0; i < s.crossedFormulas; i++)
        {
            string f = Formulas[rng.Next(Formulas.Length)];
            float hgt = Range(rng, 0.38f, 0.55f);
            float width = TextWidth(f) * hgt;
            Vector2 o = Place(used, sheet, width, hgt, rng);
            float ang = Range(rng, -4f, 4f);
            float a = s.crossedAlpha * Range(rng, 0.8f, 1f);
            DrawText(ink, f, o, hgt, ang, hgt * 0.08f, a, false, rng, 0.05f);

            Quaternion q = Quaternion.Euler(0f, 0f, ang);
            if (rng.NextDouble() < 0.5)
            {
                // 两道删除线
                for (int k = 0; k < 2; k++)
                {
                    float yy = hgt * (0.38f + 0.2f * k) + Range(rng, -0.03f, 0.03f);
                    Vector2 p0 = o + (Vector2)(q * new Vector3(-0.1f, yy, 0f));
                    Vector2 p1 = o + (Vector2)(q * new Vector3(width + 0.05f, yy + Range(rng, -0.06f, 0.06f), 0f));
                    ink.Segment(p0, p1, hgt * 0.06f, a);
                }
            }
            else
            {
                // 锯齿乱涂
                int zig = Mathf.Max(4, Mathf.RoundToInt(width / (hgt * 0.22f)));
                Vector2 prev = o + (Vector2)(q * new Vector3(-0.08f, hgt * 0.2f, 0f));
                for (int k = 1; k <= zig; k++)
                {
                    float xx = Mathf.Lerp(-0.08f, width + 0.05f, (float)k / zig);
                    float yy = (k % 2 == 0 ? 0.05f : 0.95f) * hgt + Range(rng, -0.05f, 0.05f);
                    Vector2 p = o + (Vector2)(q * new Vector3(xx, yy, 0f));
                    ink.Segment(prev, p, hgt * 0.05f, a * 0.9f);
                    prev = p;
                }
            }
        }

        // 3. 橡皮擦痕：带横纹的灰色椭圆 + 几粒橡皮屑
        for (int i = 0; i < s.smudges; i++)
        {
            Vector2 c = new Vector2(Range(rng, sheet.xMin + 1f, sheet.xMax - 1f), Range(rng, sheet.yMin + 0.8f, sheet.yMax - 0.8f));
            float rx = Range(rng, 0.6f, 1.6f), ry = Range(rng, 0.18f, 0.45f);
            ink.Smudge(c, rx, ry, Range(rng, -25f, 25f), s.smudgeAlpha * Range(rng, 0.6f, 1f), ox + i * 7.3f, oy + i * 3.1f);
            int crumbs = rng.Next(2, 6);
            for (int k = 0; k < crumbs; k++)
            {
                Vector2 p = c + new Vector2(Range(rng, -rx, rx) * 1.2f, Range(rng, -ry, ry) * 1.5f);
                ink.Segment(p, p + new Vector2(Range(rng, -0.04f, 0.04f), Range(rng, -0.02f, 0.02f)), Range(rng, 0.015f, 0.03f), 0.22f);
            }
        }
    }

    /// <summary>随机找一个不和已有算式重叠的位置（最多试 12 次，找不到就用最后一次）。</summary>
    static Vector2 Place(System.Collections.Generic.List<Rect> used, Rect sheet, float width, float hgt, System.Random rng)
    {
        Vector2 o = Vector2.zero;
        for (int attempt = 0; attempt < 12; attempt++)
        {
            o = new Vector2(Range(rng, sheet.xMin + 0.5f, Mathf.Max(sheet.xMin + 0.6f, sheet.xMax - width - 0.4f)),
                            Range(rng, sheet.yMin + 0.5f, sheet.yMax - 0.6f - hgt));
            Rect r = new Rect(o.x - 0.25f, o.y - 0.3f, width + 0.5f, hgt + 0.6f);
            bool hit = false;
            foreach (Rect u in used) if (u.Overlaps(r)) { hit = true; break; }
            if (!hit) break;
        }
        used.Add(new Rect(o.x - 0.25f, o.y - 0.3f, width + 0.5f, hgt + 0.6f));
        return o;
    }

    // ---------------- 试卷背面 ----------------

    static void BuildExamBack(InkCanvas ink, PaperSettings s, Rect sheet, System.Random rng, float ox, float oy)
    {
        float a = 1f; // 先按 1 画，模糊后统一乘 bleedAlpha
        float stroke = 0.03f;
        float top = sheet.yMax;

        // 下面的坐标都是"正面"的布局，用 M() 镜像到背面
        // 姓名栏（正面左上）
        float nameH = 0.3f;
        Vector2 nameO = new Vector2(sheet.xMin + 0.9f, top - 0.75f);
        DrawMirrored(ink, sheet, "NAME", nameO, nameH, stroke, a, rng);
        float nameEnd = nameO.x + TextWidth("NAME") * nameH + 0.2f;
        MirroredSegment(ink, sheet, new Vector2(nameEnd, nameO.y - 0.05f), new Vector2(nameEnd + 3.2f, nameO.y - 0.05f), stroke * 0.6f, a);

        // 标题（正面居中的粗字条）
        float cx = sheet.center.x;
        MirroredSegment(ink, sheet, new Vector2(cx - 2.2f, top - 0.6f), new Vector2(cx + 1.6f, top - 0.6f), 0.11f, a * 0.9f);
        MirroredSegment(ink, sheet, new Vector2(cx - 1.4f, top - 0.95f), new Vector2(cx + 0.9f, top - 0.95f), 0.05f, a * 0.7f);

        // 分数框（正面右上）
        Rect box = Rect.MinMaxRect(sheet.xMax - 3.3f, top - 1.35f, sheet.xMax - 0.6f, top - 0.3f);
        MirroredRect(ink, sheet, box, stroke * 1.3f, a);
        float split = box.xMin + 1.6f;
        MirroredSegment(ink, sheet, new Vector2(split, box.yMin), new Vector2(split, box.yMax), stroke, a);
        DrawMirrored(ink, sheet, "SCORE", new Vector2(box.xMin + 0.15f, box.center.y - 0.13f), 0.26f, stroke, a, rng);
        MirroredSegment(ink, sheet, new Vector2(sheet.xMin + 0.5f, top - 1.6f), new Vector2(sheet.xMax - 0.5f, top - 1.6f), stroke * 0.7f, a * 0.8f);

        // 题目：题号 + 文字条 + 右侧答题括号
        int n = Mathf.Max(1, s.examQuestions);
        float y0 = top - 2.3f;
        float rowH = (y0 - (sheet.yMin + 0.4f)) / n;
        for (int q = 0; q < n; q++)
        {
            float by = y0 - q * rowH;
            DrawMirrored(ink, sheet, (q + 1) + ".", new Vector2(sheet.xMin + 0.6f, by), 0.3f, stroke, a, rng);

            int lines = rng.NextDouble() < 0.45 ? 2 : 1;
            for (int l = 0; l < lines; l++)
            {
                float ly = by + 0.1f - l * 0.42f;
                float xx = sheet.xMin + 1.3f;
                float end = Mathf.Lerp(sheet.xMin + 6f, sheet.xMax - 2.4f, (float)rng.NextDouble());
                if (l == 1) end = Mathf.Min(end, Mathf.Lerp(xx + 2f, sheet.xMax - 3f, (float)rng.NextDouble()));
                while (xx < end)
                {
                    float wlen = Range(rng, 0.3f, 1.1f);
                    MirroredSegment(ink, sheet, new Vector2(xx, ly), new Vector2(Mathf.Min(end, xx + wlen), ly), 0.07f, a * 0.75f);
                    xx += wlen + 0.18f;
                }
            }

            Rect ans = Rect.MinMaxRect(sheet.xMax - 1.7f, by - 0.08f, sheet.xMax - 0.7f, by + 0.38f);
            MirroredRect(ink, sheet, ans, stroke, a);
        }

        ink.Blur(Mathf.Max(0, s.bleedBlurPx));
        ink.Mottle(s.bleedAlpha, 1.3f, ox + 5f, oy + 9f);
    }

    /// <summary>红笔批改痕迹：每道题一个勾或叉，左上角分数框里画圈的 "59" 和两道下划线。淡淡的，不会看成攻击。</summary>
    static void BuildRedMarks(InkCanvas ink, PaperSettings s, Rect sheet, System.Random rng)
    {
        int n = Mathf.Max(1, s.examQuestions);
        float y0 = sheet.yMax - 2.3f;
        float rowH = (y0 - (sheet.yMin + 0.4f)) / n;
        for (int q = 0; q < n; q++)
        {
            Vector2 p = new Vector2(Range(rng, sheet.xMin + 2f, sheet.xMax - 2f), y0 - q * rowH + 0.1f);
            float z = Range(rng, 0.25f, 0.4f);
            if (rng.NextDouble() < 0.45)
            {
                ink.Segment(p + new Vector2(-z, 0.1f), p + new Vector2(-z * 0.3f, -z * 0.6f), 0.03f, 1f);
                ink.Segment(p + new Vector2(-z * 0.3f, -z * 0.6f), p + new Vector2(z * 1.3f, z), 0.03f, 1f);
            }
            else
            {
                ink.Segment(p + new Vector2(-z, z), p + new Vector2(z, -z), 0.03f, 1f);
                ink.Segment(p + new Vector2(z, z), p + new Vector2(-z, -z), 0.03f, 1f);
            }
        }
        Vector2 o = new Vector2(sheet.xMin + 1.2f, sheet.yMax - 1.15f);
        DrawText(ink, "59", o, 0.6f, 0f, 0.04f, 1f, false, rng, 0.02f);
        Vector2 c = o + new Vector2(0.45f, 0.3f);
        for (int i = 0; i < 30; i++)
        {
            float a0 = i * Mathf.PI * 2f / 30f, a1 = (i + 1) * Mathf.PI * 2f / 30f;
            ink.Segment(c + new Vector2(Mathf.Cos(a0) * 0.85f, Mathf.Sin(a0) * 0.55f), c + new Vector2(Mathf.Cos(a1) * 0.85f, Mathf.Sin(a1) * 0.55f), 0.03f, 1f);
        }
        ink.Segment(c + new Vector2(-0.8f, -0.7f), c + new Vector2(0.9f, -0.65f), 0.03f, 1f);
        ink.Segment(c + new Vector2(-0.6f, -0.85f), c + new Vector2(0.8f, -0.8f), 0.03f, 1f);
    }

    static float Mirror(Rect sheet, float x) { return sheet.xMin + sheet.xMax - x; }

    static void MirroredSegment(InkCanvas ink, Rect sheet, Vector2 a, Vector2 b, float r, float alpha)
    {
        ink.Segment(new Vector2(Mirror(sheet, a.x), a.y), new Vector2(Mirror(sheet, b.x), b.y), r, alpha);
    }

    static void MirroredRect(InkCanvas ink, Rect sheet, Rect r, float t, float alpha)
    {
        MirroredSegment(ink, sheet, new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin), t, alpha);
        MirroredSegment(ink, sheet, new Vector2(r.xMax, r.yMin), new Vector2(r.xMax, r.yMax), t, alpha);
        MirroredSegment(ink, sheet, new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax), t, alpha);
        MirroredSegment(ink, sheet, new Vector2(r.xMin, r.yMax), new Vector2(r.xMin, r.yMin), t, alpha);
    }

    static void DrawMirrored(InkCanvas ink, Rect sheet, string text, Vector2 frontOrigin, float height, float stroke, float alpha, System.Random rng)
    {
        DrawText(ink, text, new Vector2(Mirror(sheet, frontOrigin.x), frontOrigin.y), height, 0f, stroke, alpha, true, rng, 0.015f);
    }

    // ---------------- 文字 ----------------

    static float TextWidth(string text)
    {
        float w = 0f;
        foreach (char c in text) w += DoodleStrokeFont.Advance(c);
        return w;
    }

    /// <summary>用笔画字体写一行字。origin = 基线左端（镜像时为右端），height = 字高（世界单位）。</summary>
    static void DrawText(InkCanvas ink, string text, Vector2 origin, float height, float angleDeg, float thickness,
                         float alpha, bool mirror, System.Random rng, float jitter)
    {
        float dir = mirror ? -1f : 1f;
        float cs = Mathf.Cos(angleDeg * Mathf.Deg2Rad), sn = Mathf.Sin(angleDeg * Mathf.Deg2Rad);
        float cursor = 0f;
        foreach (char ch in text)
        {
            Vector2[][] g = DoodleStrokeFont.Get(ch);
            if (g != null)
            {
                for (int l = 0; l < g.Length; l++)
                {
                    Vector2[] line = g[l];
                    Vector2 prev = Vector2.zero;
                    for (int k = 0; k < line.Length; k++)
                    {
                        float lx = dir * (cursor + line[k].x) * height + (float)(rng.NextDouble() - 0.5) * jitter * height;
                        float ly = line[k].y * height + (float)(rng.NextDouble() - 0.5) * jitter * height;
                        Vector2 p = origin + new Vector2(lx * cs - ly * sn, lx * sn + ly * cs);
                        if (k > 0) ink.Segment(prev, p, thickness, alpha);
                        prev = p;
                    }
                }
            }
            cursor += DoodleStrokeFont.Advance(ch);
        }
    }

    // ---------------- 灰度画布 ----------------

    /// <summary>单通道 alpha 画布，最大值混合（同一笔重叠不会越叠越黑）。</summary>
    class InkCanvas
    {
        public readonly float[] a;
        readonly int w, h;
        readonly Rect tex;
        readonly float ppx, ppy;

        public InkCanvas(int w, int h, Rect tex, float ppx, float ppy)
        {
            this.w = w; this.h = h; this.tex = tex; this.ppx = ppx; this.ppy = ppy;
            a = new float[w * h];
        }

        Vector2 ToPx(Vector2 world)
        {
            return new Vector2((world.x - tex.xMin) * ppx - 0.5f, (world.y - tex.yMin) * ppy - 0.5f);
        }

        void Stamp(float cx, float cy, float r, float alpha)
        {
            int x0 = Mathf.Max(0, Mathf.FloorToInt(cx - r - 1f)), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(cx + r + 1f));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(cy - r - 1f)), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(cy + r + 1f));
            for (int y = y0; y <= y1; y++)
            {
                float dy = y - cy;
                int row = y * w;
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - cx;
                    float v = alpha * Mathf.Clamp01(r + 0.5f - Mathf.Sqrt(dx * dx + dy * dy));
                    if (v > a[row + x]) a[row + x] = v;
                }
            }
        }

        /// <summary>画一段线（世界坐标，radius 为世界单位的半宽）。</summary>
        public void Segment(Vector2 p0, Vector2 p1, float radius, float alpha)
        {
            Vector2 a0 = ToPx(p0), a1 = ToPx(p1);
            float r = Mathf.Max(0.6f, radius * ppx);
            float len = Vector2.Distance(a0, a1);
            float step = Mathf.Max(0.5f, r * 0.5f);
            int n = Mathf.Max(1, Mathf.CeilToInt(len / step));
            for (int i = 0; i <= n; i++)
            {
                Vector2 p = Vector2.Lerp(a0, a1, (float)i / n);
                Stamp(p.x, p.y, r, alpha);
            }
        }

        /// <summary>带横纹的椭圆擦痕。</summary>
        public void Smudge(Vector2 center, float rx, float ry, float angleDeg, float alpha, float nx, float ny)
        {
            Vector2 c = ToPx(center);
            float rxp = rx * ppx, ryp = ry * ppy;
            float rmax = Mathf.Max(rxp, ryp);
            float cs = Mathf.Cos(angleDeg * Mathf.Deg2Rad), sn = Mathf.Sin(angleDeg * Mathf.Deg2Rad);
            int x0 = Mathf.Max(0, Mathf.FloorToInt(c.x - rmax)), x1 = Mathf.Min(w - 1, Mathf.CeilToInt(c.x + rmax));
            int y0 = Mathf.Max(0, Mathf.FloorToInt(c.y - rmax)), y1 = Mathf.Min(h - 1, Mathf.CeilToInt(c.y + rmax));
            for (int y = y0; y <= y1; y++)
            {
                for (int x = x0; x <= x1; x++)
                {
                    float dx = x - c.x, dy = y - c.y;
                    float lx = (dx * cs + dy * sn) / rxp;
                    float ly = (-dx * sn + dy * cs) / ryp;
                    float e = lx * lx + ly * ly;
                    if (e >= 1f) continue;
                    float streak = Mathf.PerlinNoise(lx * 1.5f + nx, ly * 9f + ny);
                    float v = alpha * (1f - e) * (0.4f + 0.9f * streak);
                    int i = y * w + x;
                    if (v > a[i]) a[i] = v;
                }
            }
        }

        /// <summary>按噪声把一部分笔迹擦淡（模拟被橡皮擦过）。</summary>
        public void EraseByNoise(float frequency, float nx, float ny)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (a[i] <= 0f) continue;
                    float n = Mathf.PerlinNoise(x / ppx * frequency + nx, y / ppy * frequency + ny);
                    a[i] *= Mathf.Lerp(0.2f, 1f, Mathf.SmoothStep(0.3f, 0.7f, n));
                }
            }
        }

        /// <summary>整体乘以 strength，并按噪声做不均匀的浓淡（透印效果）。</summary>
        public void Mottle(float strength, float frequency, float nx, float ny)
        {
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    int i = y * w + x;
                    if (a[i] <= 0f) continue;
                    float n = Mathf.PerlinNoise(x / ppx * frequency + nx, y / ppy * frequency + ny);
                    a[i] *= strength * (0.55f + 0.45f * n);
                }
            }
        }

        /// <summary>可分离的盒式模糊（滑动窗口求和）。</summary>
        public void Blur(int radius)
        {
            if (radius <= 0) return;
            float[] tmp = new float[a.Length];
            float inv = 1f / (radius * 2 + 1);
            for (int y = 0; y < h; y++)
            {
                int row = y * w;
                float sum = 0f;
                for (int x = -radius; x <= radius; x++) sum += a[row + Mathf.Clamp(x, 0, w - 1)];
                for (int x = 0; x < w; x++)
                {
                    tmp[row + x] = sum * inv;
                    sum += a[row + Mathf.Min(w - 1, x + radius + 1)] - a[row + Mathf.Max(0, x - radius)];
                }
            }
            for (int x = 0; x < w; x++)
            {
                float sum = 0f;
                for (int y = -radius; y <= radius; y++) sum += tmp[Mathf.Clamp(y, 0, h - 1) * w + x];
                for (int y = 0; y < h; y++)
                {
                    a[y * w + x] = sum * inv;
                    sum += tmp[Mathf.Min(h - 1, y + radius + 1) * w + x] - tmp[Mathf.Max(0, y - radius) * w + x];
                }
            }
        }
    }
}
