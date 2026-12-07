using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 第二批敌人的占位涂鸦精灵：运行时用代码画到 Texture2D 上（黑色笔触 + 少量填色），不依赖美术资源。
/// 每种精灵只生成一次并缓存（跨场景复用）。
/// 画法：对每个像素求到图形的有向距离（像素单位），按距离做抗锯齿覆盖率，再叠加到画布上。
/// </summary>
public static class DoodleArt
{
    /// <summary>笔触颜色（铅笔/钢笔黑）。</summary>
    public static Color InkBlack = new Color(0.08f, 0.08f, 0.1f, 1f);
    /// <summary>墨渍的填色（深蓝黑墨水）。</summary>
    public static Color BlotFill = new Color(0.07f, 0.09f, 0.26f, 1f);
    /// <summary>纸白填色（让图形盖住背后的格线）。</summary>
    public static Color PaperFill = new Color(0.97f, 0.96f, 0.92f, 1f);
    /// <summary>课本封面颜色。</summary>
    public static Color BookFill = new Color(0.62f, 0.78f, 0.95f, 1f);

    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    // ---------------- 画布 ----------------

    class Canvas
    {
        public readonly int w, h;
        readonly Color[] px;

        public Canvas(int w, int h)
        {
            this.w = w;
            this.h = h;
            px = new Color[w * h];
            for (int i = 0; i < px.Length; i++) px[i] = new Color(0f, 0f, 0f, 0f);
        }

        /// <summary>按有向距离填充：sdf(p) &lt; 0 为内部。</summary>
        public void Fill(Func<Vector2, float> sdf, Color c)
        {
            Paint(p => Mathf.Clamp01(0.5f - sdf(p)), c);
        }

        /// <summary>沿图形边界描边，thickness 为线宽（像素）。</summary>
        public void Stroke(Func<Vector2, float> sdf, float thickness, Color c)
        {
            float half = thickness * 0.5f;
            Paint(p => Mathf.Clamp01(0.5f - (Mathf.Abs(sdf(p)) - half)), c);
        }

        void Paint(Func<Vector2, float> coverage, Color c)
        {
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float a = coverage(new Vector2(x + 0.5f, y + 0.5f)) * c.a;
                    if (a <= 0f) continue;
                    int i = y * w + x;
                    Color d = px[i];
                    float outA = a + d.a * (1f - a);
                    if (outA <= 1e-5f) continue;
                    Color o = (c * a + d * d.a * (1f - a)) / outA;
                    o.a = outA;
                    px[i] = o;
                }
        }

        public Sprite ToSprite(string name, float worldWidth)
        {
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            tex.name = name;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;
            tex.SetPixels(px);
            tex.Apply();
            float ppu = w / Mathf.Max(0.01f, worldWidth);
            Sprite s = Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), ppu);
            s.name = name;
            return s;
        }
    }

    // ---------------- 距离函数 ----------------

    /// <summary>手绘感的圆：半径随角度轻微起伏。</summary>
    static Func<Vector2, float> WobblyCircle(Vector2 c, float r, float wobble, int lobes, float phase)
    {
        return p =>
        {
            Vector2 d = p - c;
            float ang = Mathf.Atan2(d.y, d.x);
            float rr = r * (1f + wobble * Mathf.Sin(ang * lobes + phase) + wobble * 0.5f * Mathf.Sin(ang * (lobes + 3) + phase * 1.7f));
            return d.magnitude - rr;
        };
    }

    static Func<Vector2, float> Circle(Vector2 c, float r)
    {
        return p => (p - c).magnitude - r;
    }

    static Func<Vector2, float> Segment(Vector2 a, Vector2 b)
    {
        return p =>
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-5f, ab.sqrMagnitude));
            return (p - (a + ab * t)).magnitude;
        };
    }

    static Func<Vector2, float> Box(Vector2 c, Vector2 half, float round)
    {
        return p =>
        {
            Vector2 q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - half + new Vector2(round, round);
            Vector2 outside = new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f));
            return outside.magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0f) - round;
        };
    }

    static void Line(Canvas cv, Vector2 a, Vector2 b, float thickness, Color c)
    {
        Func<Vector2, float> seg = Segment(a, b);
        cv.Fill(p => seg(p) - thickness * 0.5f, c);
    }

    static Sprite Cached(string key, Func<Sprite> make)
    {
        Sprite s;
        if (cache.TryGetValue(key, out s) && s != null) return s;
        s = make();
        cache[key] = s;
        return s;
    }

    // ---------------- 各个精灵 ----------------

    /// <summary>墨渍：一团不规则的深色墨水，带几颗飞溅的墨点和一双小眼睛。worldWidth 为整张图的世界宽度。</summary>
    public static Sprite InkBlot(float worldWidth)
    {
        return Cached("InkBlot" + worldWidth, () =>
        {
            const int S = 128;
            Canvas cv = new Canvas(S, S);
            Vector2 c = new Vector2(S * 0.5f, S * 0.5f);
            Func<Vector2, float> body = WobblyCircle(c, S * 0.33f, 0.09f, 5, 0.8f);
            cv.Fill(body, BlotFill);
            cv.Stroke(body, 3f, InkBlack);
            // 飞溅的墨点
            Vector2[] drops = { new Vector2(S * 0.86f, S * 0.70f), new Vector2(S * 0.14f, S * 0.24f), new Vector2(S * 0.80f, S * 0.15f) };
            float[] dr = { S * 0.055f, S * 0.045f, S * 0.03f };
            for (int i = 0; i < drops.Length; i++)
                cv.Fill(Circle(drops[i], dr[i]), BlotFill);
            // 眼睛
            Vector2 e1 = c + new Vector2(-S * 0.09f, S * 0.06f), e2 = c + new Vector2(S * 0.09f, S * 0.06f);
            cv.Fill(Circle(e1, S * 0.055f), Color.white);
            cv.Fill(Circle(e2, S * 0.055f), Color.white);
            cv.Fill(Circle(e1 + new Vector2(0f, -S * 0.015f), S * 0.025f), InkBlack);
            cv.Fill(Circle(e2 + new Vector2(0f, -S * 0.015f), S * 0.025f), InkBlack);
            // 高光
            cv.Stroke(Circle(c + new Vector2(-S * 0.12f, -S * 0.1f), S * 0.06f), 2f, new Color(1f, 1f, 1f, 0.35f));
            return cv.ToSprite("InkBlot", worldWidth);
        });
    }

    /// <summary>课本骑士的身体（朝 +x）：圆脑袋 + 头盔面罩 + 羽毛。</summary>
    public static Sprite KnightBody(float worldWidth)
    {
        return Cached("KnightBody" + worldWidth, () =>
        {
            const int S = 128;
            Canvas cv = new Canvas(S, S);
            Vector2 c = new Vector2(S * 0.5f, S * 0.5f);
            Func<Vector2, float> head = WobblyCircle(c, S * 0.3f, 0.025f, 3, 0.3f);
            cv.Fill(head, PaperFill);
            cv.Stroke(head, 4f, InkBlack);
            // 面罩：朝前（+x）的一条竖缝和几道横纹
            Line(cv, c + new Vector2(S * 0.16f, -S * 0.16f), c + new Vector2(S * 0.16f, S * 0.16f), 3.5f, InkBlack);
            for (int i = -1; i <= 1; i++)
                Line(cv, c + new Vector2(S * 0.16f, i * S * 0.07f), c + new Vector2(S * 0.27f, i * S * 0.07f), 3f, InkBlack);
            // 羽毛（脑后，-x 方向的波浪线）
            Vector2 prev = c + new Vector2(-S * 0.26f, 0f);
            for (int i = 1; i <= 6; i++)
            {
                Vector2 next = c + new Vector2(-S * 0.26f - i * S * 0.035f, Mathf.Sin(i * 1.6f) * S * 0.05f);
                Line(cv, prev, next, 3f, InkBlack);
                prev = next;
            }
            // 侧面的小手臂（举书）
            Line(cv, c + new Vector2(0f, S * 0.28f), c + new Vector2(S * 0.3f, S * 0.32f), 3f, InkBlack);
            Line(cv, c + new Vector2(0f, -S * 0.28f), c + new Vector2(S * 0.3f, -S * 0.32f), 3f, InkBlack);
            return cv.ToSprite("KnightBody", worldWidth);
        });
    }

    /// <summary>课本（俯视，竖着举在骑士前方）：浅蓝封面 + 黑边 + 书脊和书页线。worldHeight 为书的世界高度。</summary>
    public static Sprite Book(float worldHeight)
    {
        return Cached("Book" + worldHeight, () =>
        {
            const int W = 40, H = 128;
            Canvas cv = new Canvas(W, H);
            Vector2 c = new Vector2(W * 0.5f, H * 0.5f);
            Func<Vector2, float> cover = Box(c, new Vector2(W * 0.4f, H * 0.46f), 3f);
            cv.Fill(cover, BookFill);
            cv.Stroke(cover, 4f, InkBlack);
            // 书脊（靠骑士的一侧）
            Line(cv, new Vector2(W * 0.3f, H * 0.06f), new Vector2(W * 0.3f, H * 0.94f), 3f, InkBlack);
            // 书页的横线
            for (int i = 1; i < 5; i++)
            {
                float y = H * (0.12f + i * 0.15f);
                Line(cv, new Vector2(W * 0.45f, y), new Vector2(W * 0.78f, y), 2f, new Color(0.08f, 0.08f, 0.1f, 0.6f));
            }
            // 宽度按高度等比换算
            return cv.ToSprite("Book", worldHeight * W / H);
        });
    }

    /// <summary>图钉怪：圆身体 + 六条腿 + 安全帽（帽灯朝上）。</summary>
    public static Sprite Miner(float worldWidth)
    {
        return Cached("Miner" + worldWidth, () =>
        {
            const int S = 128;
            Canvas cv = new Canvas(S, S);
            Vector2 c = new Vector2(S * 0.5f, S * 0.46f);
            // 腿：三对，带一个折角
            for (int i = 0; i < 6; i++)
            {
                float side = i < 3 ? -1f : 1f;
                float k = (i % 3) - 1f;
                Vector2 a = c + new Vector2(side * S * 0.18f, k * S * 0.12f);
                Vector2 knee = c + new Vector2(side * S * 0.34f, k * S * 0.18f + S * 0.06f);
                Vector2 foot = c + new Vector2(side * S * 0.44f, k * S * 0.22f - S * 0.05f);
                Line(cv, a, knee, 3.5f, InkBlack);
                Line(cv, knee, foot, 3.5f, InkBlack);
            }
            Func<Vector2, float> body = WobblyCircle(c, S * 0.24f, 0.03f, 4, 1.1f);
            cv.Fill(body, PaperFill);
            cv.Stroke(body, 4f, InkBlack);
            // 安全帽：半圆 + 帽檐 + 帽灯
            Vector2 hc = c + new Vector2(0f, S * 0.12f);
            Func<Vector2, float> helmet = p => Mathf.Max((p - hc).magnitude - S * 0.2f, hc.y - p.y);
            cv.Fill(helmet, new Color(0.98f, 0.85f, 0.3f, 1f));
            cv.Stroke(helmet, 3.5f, InkBlack);
            Line(cv, hc + new Vector2(-S * 0.26f, 0f), hc + new Vector2(S * 0.26f, 0f), 4f, InkBlack);
            cv.Fill(Circle(hc + new Vector2(0f, S * 0.2f), S * 0.045f), Color.white);
            cv.Stroke(Circle(hc + new Vector2(0f, S * 0.2f), S * 0.045f), 2.5f, InkBlack);
            // 眼睛
            cv.Fill(Circle(c + new Vector2(-S * 0.07f, -S * 0.04f), S * 0.025f), InkBlack);
            cv.Fill(Circle(c + new Vector2(S * 0.07f, -S * 0.04f), S * 0.025f), InkBlack);
            return cv.ToSprite("Miner", worldWidth);
        });
    }

    /// <summary>图钉（俯视）：圆帽 + 内圈 + 中心点，帽子填浅红色。</summary>
    public static Sprite Thumbtack(float worldWidth)
    {
        return Cached("Thumbtack" + worldWidth, () =>
        {
            const int S = 64;
            Canvas cv = new Canvas(S, S);
            Vector2 c = new Vector2(S * 0.5f, S * 0.5f);
            Func<Vector2, float> head = Circle(c, S * 0.4f);
            cv.Fill(head, new Color(0.93f, 0.45f, 0.42f, 1f));
            cv.Stroke(head, 3f, InkBlack);
            cv.Stroke(Circle(c, S * 0.22f), 2.5f, InkBlack);
            cv.Fill(Circle(c, S * 0.07f), InkBlack);
            cv.Stroke(Circle(c + new Vector2(-S * 0.14f, S * 0.14f), S * 0.06f), 2f, new Color(1f, 1f, 1f, 0.7f));
            return cv.ToSprite("Thumbtack", worldWidth);
        });
    }

    // ================= 第三批敌人（T13） =================

    /// <summary>修正液怪：一支修正液瓶（白瓶身 + 蓝瓶盖 + 刷头），瓶身上一双眯眯眼。朝上。</summary>
    public static Sprite WhiteOut(float worldWidth)
    {
        return Cached("WhiteOut" + worldWidth, () =>
        {
            const int S = 128;
            Canvas cv = new Canvas(S, S);
            Vector2 c = new Vector2(S * 0.5f, S * 0.42f);
            Func<Vector2, float> bottle = Box(c, new Vector2(S * 0.22f, S * 0.27f), S * 0.08f);
            cv.Fill(bottle, Color.white);
            cv.Stroke(bottle, 4f, InkBlack);
            Vector2 capC = c + new Vector2(0f, S * 0.36f);
            Func<Vector2, float> cap = Box(capC, new Vector2(S * 0.12f, S * 0.1f), S * 0.03f);
            cv.Fill(cap, new Color(0.35f, 0.55f, 0.95f, 1f));
            cv.Stroke(cap, 3.5f, InkBlack);
            // 标签
            Func<Vector2, float> label = Box(c + new Vector2(0f, -S * 0.02f), new Vector2(S * 0.18f, S * 0.08f), 2f);
            cv.Fill(label, new Color(0.35f, 0.55f, 0.95f, 0.8f));
            cv.Stroke(label, 2.5f, InkBlack);
            // 眯眯眼
            Line(cv, c + new Vector2(-S * 0.12f, S * 0.14f), c + new Vector2(-S * 0.04f, S * 0.12f), 3f, InkBlack);
            Line(cv, c + new Vector2(S * 0.04f, S * 0.12f), c + new Vector2(S * 0.12f, S * 0.14f), 3f, InkBlack);
            // 底下滴着的一滴修正液
            Func<Vector2, float> drip = Circle(c + new Vector2(S * 0.12f, -S * 0.33f), S * 0.05f);
            cv.Fill(drip, Color.white);
            cv.Stroke(drip, 2.5f, InkBlack);
            return cv.ToSprite("WhiteOut", worldWidth);
        });
    }

    /// <summary>修正液水洼：一摊不规则的白色修正液（浅灰边，带一圈虚线提示"这里不能画"）。</summary>
    public static Sprite WhiteOutPuddle(float worldWidth)
    {
        return Cached("WhiteOutPuddle" + worldWidth, () =>
        {
            const int S = 128;
            Canvas cv = new Canvas(S, S);
            Vector2 c = new Vector2(S * 0.5f, S * 0.5f);
            Func<Vector2, float> body = WobblyCircle(c, S * 0.44f, 0.05f, 6, 0.4f);
            cv.Fill(body, new Color(1f, 1f, 1f, 0.95f));
            cv.Stroke(body, 3f, new Color(0.55f, 0.58f, 0.66f, 1f));
            // 虚线：沿内圈每隔一段画一小截
            for (int i = 0; i < 16; i += 2)
            {
                float a0 = i * Mathf.PI * 2f / 16f, a1 = (i + 1) * Mathf.PI * 2f / 16f;
                Line(cv, c + new Vector2(Mathf.Cos(a0), Mathf.Sin(a0)) * S * 0.3f, c + new Vector2(Mathf.Cos(a1), Mathf.Sin(a1)) * S * 0.3f, 2f, new Color(0.6f, 0.64f, 0.72f, 0.9f));
            }
            return cv.ToSprite("WhiteOutPuddle", worldWidth);
        });
    }

    /// <summary>计算器怪：方形机身 + 液晶屏 + 3×3 按键 + 一双眼睛（在屏幕上）。</summary>
    public static Sprite Calculator(float worldWidth)
    {
        return Cached("Calculator" + worldWidth, () =>
        {
            const int S = 128;
            Canvas cv = new Canvas(S, S);
            Vector2 c = new Vector2(S * 0.5f, S * 0.5f);
            Func<Vector2, float> body = Box(c, new Vector2(S * 0.32f, S * 0.42f), S * 0.06f);
            cv.Fill(body, new Color(0.78f, 0.8f, 0.84f, 1f));
            cv.Stroke(body, 4f, InkBlack);
            Vector2 sc = c + new Vector2(0f, S * 0.24f);
            Func<Vector2, float> screen = Box(sc, new Vector2(S * 0.25f, S * 0.11f), 3f);
            cv.Fill(screen, new Color(0.72f, 0.86f, 0.66f, 1f));
            cv.Stroke(screen, 3f, InkBlack);
            cv.Fill(Circle(sc + new Vector2(-S * 0.08f, 0f), S * 0.035f), InkBlack);
            cv.Fill(Circle(sc + new Vector2(S * 0.08f, 0f), S * 0.035f), InkBlack);
            for (int r = 0; r < 3; r++)
                for (int k = 0; k < 3; k++)
                {
                    Vector2 bc = c + new Vector2((k - 1) * S * 0.17f, -S * 0.02f - r * S * 0.12f);
                    Func<Vector2, float> key = Box(bc, new Vector2(S * 0.06f, S * 0.04f), 2f);
                    cv.Fill(key, PaperFill);
                    cv.Stroke(key, 2.5f, InkBlack);
                }
            return cv.ToSprite("Calculator", worldWidth);
        });
    }

    /// <summary>胶水怪：一支胶棒（橙色瓶身 + 白色胶头），胶头往下滴。</summary>
    public static Sprite GlueStick(float worldWidth)
    {
        return Cached("GlueStick" + worldWidth, () =>
        {
            const int S = 128;
            Canvas cv = new Canvas(S, S);
            Vector2 c = new Vector2(S * 0.5f, S * 0.55f);
            Func<Vector2, float> tube = Box(c, new Vector2(S * 0.17f, S * 0.3f), S * 0.04f);
            cv.Fill(tube, new Color(0.98f, 0.66f, 0.28f, 1f));
            cv.Stroke(tube, 4f, InkBlack);
            Line(cv, c + new Vector2(-S * 0.17f, S * 0.12f), c + new Vector2(S * 0.17f, S * 0.12f), 3f, InkBlack);
            Vector2 tipC = c + new Vector2(0f, -S * 0.36f);
            Func<Vector2, float> tip = Box(tipC, new Vector2(S * 0.14f, S * 0.07f), S * 0.05f);
            cv.Fill(tip, new Color(0.97f, 0.97f, 0.9f, 1f));
            cv.Stroke(tip, 3f, InkBlack);
            Func<Vector2, float> drip = Circle(tipC + new Vector2(-S * 0.06f, -S * 0.1f), S * 0.04f);
            cv.Fill(drip, new Color(0.97f, 0.97f, 0.9f, 1f));
            cv.Stroke(drip, 2f, InkBlack);
            cv.Fill(Circle(c + new Vector2(-S * 0.07f, -S * 0.04f), S * 0.03f), InkBlack);
            cv.Fill(Circle(c + new Vector2(S * 0.07f, -S * 0.04f), S * 0.03f), InkBlack);
            Line(cv, c + new Vector2(-S * 0.05f, -S * 0.13f), c + new Vector2(S * 0.05f, -S * 0.13f), 2.5f, InkBlack);
            return cv.ToSprite("GlueStick", worldWidth);
        });
    }

    /// <summary>实心小圆点（计算器屏幕上的数字预览）。</summary>
    public static Sprite Dot(float worldWidth)
    {
        return Cached("Dot" + worldWidth, () =>
        {
            const int S = 16;
            Canvas cv = new Canvas(S, S);
            cv.Fill(Circle(new Vector2(S * 0.5f, S * 0.5f), S * 0.4f), Color.white);
            return cv.ToSprite("Dot", worldWidth);
        });
    }

    /// <summary>胶水痕：一小摊半透明的胶水（浅黄，带亮边），颜色由 SpriteRenderer 再染。</summary>
    public static Sprite GlueBlob(float worldWidth)
    {
        return Cached("GlueBlob" + worldWidth, () =>
        {
            const int S = 64;
            Canvas cv = new Canvas(S, S);
            Vector2 c = new Vector2(S * 0.5f, S * 0.5f);
            Func<Vector2, float> body = WobblyCircle(c, S * 0.42f, 0.08f, 5, 1.3f);
            cv.Fill(body, new Color(1f, 1f, 1f, 0.55f));
            cv.Stroke(body, 2.5f, new Color(1f, 1f, 1f, 0.9f));
            cv.Stroke(Circle(c + new Vector2(-S * 0.12f, S * 0.12f), S * 0.08f), 2f, new Color(1f, 1f, 1f, 0.95f));
            return cv.ToSprite("GlueBlob", worldWidth);
        });
    }

    // ---------------- 打击反馈（T17）：白色绘制，颜色由 SpriteRenderer 再染 ----------------

    /// <summary>被击中的"啪"：笔划星形（几道放射短线 + 中间小点）。</summary>
    public static Sprite HitStar(float worldWidth)
    {
        return Cached("HitStar" + worldWidth, () =>
        {
            const int S = 64;
            Canvas cv = new Canvas(S, S);
            Vector2 c = new Vector2(S * 0.5f, S * 0.5f);
            const int rays = 7;
            for (int i = 0; i < rays; i++)
            {
                float a = (i + 0.15f * Mathf.Sin(i * 2.3f)) * Mathf.PI * 2f / rays;
                Vector2 d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                float inner = S * (0.14f + 0.03f * Mathf.Sin(i * 1.7f));
                float outer = S * (i % 2 == 0 ? 0.46f : 0.34f);
                Line(cv, c + d * inner, c + d * outer, i % 2 == 0 ? 4f : 3f, Color.white);
            }
            cv.Fill(WobblyCircle(c, S * 0.08f, 0.15f, 3, 0.4f), Color.white);
            return cv.ToSprite("HitStar", worldWidth);
        });
    }

    /// <summary>反弹点的小"V"形墨点（开口朝 +y）。</summary>
    public static Sprite InkCheck(float worldWidth)
    {
        return Cached("InkCheck" + worldWidth, () =>
        {
            const int S = 32;
            Canvas cv = new Canvas(S, S);
            Vector2 bottom = new Vector2(S * 0.5f, S * 0.22f);
            Line(cv, bottom, new Vector2(S * 0.2f, S * 0.8f), 3.5f, Color.white);
            Line(cv, bottom, new Vector2(S * 0.82f, S * 0.74f), 3.5f, Color.white);
            cv.Fill(Circle(bottom, 2.6f), Color.white);
            return cv.ToSprite("InkCheck", worldWidth);
        });
    }

    // ---------------- 第 4 页敌人（T30）----------------

    /// <summary>涂改带小车（车头朝 +x）：圆头的涂改带盒，中间带卷，车尾拖出一截白带。</summary>
    public static Sprite TapeRacer(float worldWidth)
    {
        return Cached("TapeRacer" + worldWidth, () =>
        {
            const int S = 128;
            Canvas cv = new Canvas(S, S);
            Vector2 c = new Vector2(S * 0.52f, S * 0.54f);
            Func<Vector2, float> strip = Box(new Vector2(S * 0.13f, S * 0.5f), new Vector2(S * 0.12f, S * 0.05f), 2f);
            cv.Fill(strip, Color.white);
            cv.Stroke(strip, 3f, InkBlack);
            Func<Vector2, float> nose = Box(c + new Vector2(S * 0.16f, -S * 0.08f), new Vector2(S * 0.28f, S * 0.15f), S * 0.1f);
            Func<Vector2, float> round = Circle(c, S * 0.31f);
            Func<Vector2, float> body = p => Mathf.Min(nose(p), round(p));
            cv.Fill(body, new Color(0.45f, 0.72f, 0.9f, 1f));
            cv.Stroke(body, 4f, InkBlack);
            Func<Vector2, float> roll = Circle(c + new Vector2(-S * 0.05f, S * 0.03f), S * 0.16f);
            cv.Fill(roll, Color.white);
            cv.Stroke(roll, 3f, InkBlack);
            cv.Stroke(Circle(c + new Vector2(-S * 0.05f, S * 0.03f), S * 0.06f), 3f, InkBlack);
            Vector2 eye = c + new Vector2(S * 0.26f, S * 0.0f);
            cv.Fill(Circle(eye, S * 0.065f), Color.white);
            cv.Stroke(Circle(eye, S * 0.065f), 2.5f, InkBlack);
            cv.Fill(Circle(eye + new Vector2(S * 0.02f, 0f), S * 0.03f), InkBlack);
            Line(cv, eye + new Vector2(-S * 0.08f, S * 0.11f), eye + new Vector2(S * 0.07f, S * 0.07f), 4f, InkBlack); // 凶眉毛
            return cv.ToSprite("TapeRacer", worldWidth);
        });
    }

    /// <summary>一段涂改带：白色长条，上下两道浅灰边（在白纸上也看得见）。1×0.5 世界单位，用的时候缩放。</summary>
    public static Sprite TapePiece()
    {
        return Cached("TapePiece", () =>
        {
            const int W = 32, H = 16;
            Canvas cv = new Canvas(W, H);
            cv.Fill(p => -1f, Color.white);
            cv.Fill(p => p.y - 2.2f, new Color(0.45f, 0.48f, 0.55f, 1f));
            cv.Fill(p => (H - 2.2f) - p.y, new Color(0.45f, 0.48f, 0.55f, 1f));
            return cv.ToSprite("TapePiece", 1f);
        });
    }

    /// <summary>选择题：A/B/C/D 四个方框从上到下一列。</summary>
    public static Sprite MultipleChoice(float worldHeight)
    {
        return Cached("MultipleChoice" + worldHeight, () =>
        {
            const int W = 64, H = 256;
            Canvas cv = new Canvas(W, H);
            for (int i = 0; i < 4; i++)
            {
                Vector2 c = new Vector2(32f, H - 32f - i * 64f);
                Func<Vector2, float> box = Box(c, new Vector2(26f, 26f), 5f);
                cv.Fill(box, PaperFill);
                cv.Stroke(box, 5f, InkBlack);
                const float th = 5f;
                if (i == 0)
                {
                    Line(cv, c + new Vector2(-11f, -14f), c + new Vector2(0f, 15f), th, InkBlack);
                    Line(cv, c + new Vector2(11f, -14f), c + new Vector2(0f, 15f), th, InkBlack);
                    Line(cv, c + new Vector2(-7f, -4f), c + new Vector2(7f, -4f), th, InkBlack);
                }
                else if (i == 1)
                {
                    cv.Stroke(Box(c + new Vector2(0f, 7.5f), new Vector2(9f, 7.5f), 5f), th, InkBlack);
                    cv.Stroke(Box(c + new Vector2(0f, -7.5f), new Vector2(10f, 7.5f), 5f), th, InkBlack);
                }
                else if (i == 2)
                {
                    Func<Vector2, float> ring = Circle(c, 13f);
                    cv.Fill(p => Mathf.Max(Mathf.Abs(ring(p)) - th * 0.5f, (p.x - c.x) - 7f), InkBlack);
                }
                else
                {
                    Line(cv, c + new Vector2(-9f, -13f), c + new Vector2(-9f, 13f), th, InkBlack);
                    Func<Vector2, float> bow = Circle(c + new Vector2(-6f, 0f), 13.5f);
                    cv.Fill(p => Mathf.Max(Mathf.Abs(bow(p)) - th * 0.5f, (c.x - 9f) - p.x), InkBlack);
                }
            }
            return cv.ToSprite("MultipleChoice", worldHeight * W / H);
        });
    }

    /// <summary>选择题涂黑的那一格：黑方块，留一点铅笔涂抹的斜纹。</summary>
    public static Sprite ChoiceMark(float worldWidth)
    {
        return Cached("ChoiceMark" + worldWidth, () =>
        {
            const int S = 48;
            Canvas cv = new Canvas(S, S);
            cv.Fill(Box(new Vector2(24f, 24f), new Vector2(20f, 20f), 4f), InkBlack);
            for (int i = 0; i < 4; i++)
                Line(cv, new Vector2(8f, 12f + i * 8f), new Vector2(16f + i * 6f, 6f + i * 9f), 1.2f, new Color(0.4f, 0.4f, 0.45f, 1f));
            return cv.ToSprite("ChoiceMark", worldWidth);
        });
    }

    /// <summary>假子弹：虚线空心圆圈，没有实心核心。</summary>
    public static Sprite FakeBullet(float worldWidth)
    {
        return Cached("FakeBullet" + worldWidth, () =>
        {
            const int S = 64;
            Canvas cv = new Canvas(S, S);
            Vector2 c = new Vector2(S * 0.5f, S * 0.5f);
            Func<Vector2, float> ring = Circle(c, S * 0.4f);
            cv.Fill(p =>
            {
                float a = Mathf.Repeat(Mathf.Atan2(p.y - c.y, p.x - c.x) / (2f * Mathf.PI) * 8f, 1f);
                return a < 0.6f ? Mathf.Abs(ring(p)) - 3f : 10f;
            }, InkBlack);
            return cv.ToSprite("FakeBullet", worldWidth);
        });
    }

    /// <summary>纸团碎屑：一小段弯折的线条（variant 0~2 三种形状）。</summary>
    public static Sprite PaperShard(float worldWidth, int variant)
    {
        variant = Mathf.Abs(variant) % 3;
        return Cached("PaperShard" + worldWidth + "_" + variant, () =>
        {
            const int S = 32;
            Canvas cv = new Canvas(S, S);
            Vector2[] pts;
            if (variant == 0) pts = new[] { new Vector2(4, 10), new Vector2(14, 22), new Vector2(20, 12), new Vector2(28, 20) };
            else if (variant == 1) pts = new[] { new Vector2(5, 16), new Vector2(16, 26), new Vector2(26, 8) };
            else pts = new[] { new Vector2(6, 24), new Vector2(12, 8), new Vector2(20, 22), new Vector2(26, 6) };
            for (int i = 0; i + 1 < pts.Length; i++) Line(cv, pts[i], pts[i + 1], 2.6f, Color.white);
            return cv.ToSprite("PaperShard" + variant, worldWidth);
        });
    }
}
