using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 极简的手写"笔画字体"：只用来在程序生成的纸面纹理上写淡淡的算式和透印的题号。
/// 每个字符是若干条折线，坐标在 (0,0)~(约 0.6,1) 的格子里，y 向上，基线 y = 0。
/// 只收录用得到的字符：数字、+ - = x y ( ) . / 以及 NAME / SCORE 需要的大写字母。
/// </summary>
public static class DoodleStrokeFont
{
    static Dictionary<char, Vector2[][]> glyphs;

    /// <summary>字符的前进宽度（以字高为 1）。</summary>
    public static float Advance(char c)
    {
        if (c == ' ') return 0.5f;
        if (c == '.') return 0.3f;
        if (c == 'M') return 0.85f;
        return 0.72f;
    }

    public static Vector2[][] Get(char c)
    {
        if (glyphs == null) Build();
        Vector2[][] g;
        return glyphs.TryGetValue(c, out g) ? g : null;
    }

    static Vector2[] P(params float[] xy)
    {
        Vector2[] r = new Vector2[xy.Length / 2];
        for (int i = 0; i < r.Length; i++) r[i] = new Vector2(xy[i * 2], xy[i * 2 + 1]);
        return r;
    }

    /// <summary>椭圆弧（角度为度，逆时针）。</summary>
    static Vector2[] Arc(float cx, float cy, float rx, float ry, float fromDeg, float toDeg, int seg)
    {
        Vector2[] r = new Vector2[seg + 1];
        for (int i = 0; i <= seg; i++)
        {
            float a = Mathf.Lerp(fromDeg, toDeg, (float)i / seg) * Mathf.Deg2Rad;
            r[i] = new Vector2(cx + Mathf.Cos(a) * rx, cy + Mathf.Sin(a) * ry);
        }
        return r;
    }

    static void Add(char c, params Vector2[][] lines) { glyphs[c] = lines; }

    static void Build()
    {
        glyphs = new Dictionary<char, Vector2[][]>();
        Add('0', Arc(0.3f, 0.5f, 0.27f, 0.5f, 90f, 450f, 14));
        Add('1', P(0.15f, 0.78f, 0.35f, 1f, 0.35f, 0f));
        Add('2', P(0.05f, 0.75f, 0.2f, 0.96f, 0.42f, 0.96f, 0.55f, 0.75f, 0.48f, 0.52f, 0.05f, 0f, 0.6f, 0f));
        Add('3', P(0.05f, 0.88f, 0.3f, 1f, 0.53f, 0.86f, 0.5f, 0.62f, 0.25f, 0.53f),
                 P(0.25f, 0.53f, 0.55f, 0.4f, 0.55f, 0.13f, 0.3f, 0f, 0.05f, 0.1f));
        Add('4', P(0.45f, 0f, 0.45f, 1f, 0.02f, 0.3f, 0.62f, 0.3f));
        Add('5', P(0.55f, 1f, 0.1f, 1f, 0.07f, 0.55f, 0.35f, 0.62f, 0.55f, 0.45f, 0.55f, 0.15f, 0.3f, 0f, 0.05f, 0.1f));
        Add('6', P(0.5f, 0.96f, 0.25f, 0.9f, 0.07f, 0.55f, 0.08f, 0.15f, 0.3f, 0f, 0.52f, 0.12f, 0.53f, 0.4f, 0.3f, 0.53f, 0.08f, 0.4f));
        Add('7', P(0.02f, 1f, 0.58f, 1f, 0.2f, 0f));
        Add('8', Arc(0.3f, 0.75f, 0.2f, 0.25f, -90f, 270f, 12), Arc(0.3f, 0.26f, 0.26f, 0.26f, 90f, 450f, 12));
        Add('9', Arc(0.3f, 0.7f, 0.25f, 0.3f, 0f, 360f, 12), P(0.55f, 0.7f, 0.45f, 0f));
        Add('+', P(0.05f, 0.45f, 0.55f, 0.45f), P(0.3f, 0.2f, 0.3f, 0.7f));
        Add('-', P(0.08f, 0.45f, 0.5f, 0.45f));
        Add('=', P(0.05f, 0.58f, 0.5f, 0.58f), P(0.05f, 0.34f, 0.5f, 0.34f));
        Add('x', P(0.05f, 0.6f, 0.5f, 0.02f), P(0.05f, 0.02f, 0.5f, 0.6f));
        Add('y', P(0.05f, 0.6f, 0.3f, 0.18f), P(0.55f, 0.6f, 0.15f, -0.32f));
        Add('(', Arc(0.5f, 0.45f, 0.35f, 0.62f, 120f, 240f, 8));
        Add(')', Arc(0.1f, 0.45f, 0.35f, 0.62f, 60f, -60f, 8));
        Add('.', P(0.1f, 0f, 0.13f, 0.03f));
        Add('/', P(0.02f, -0.05f, 0.5f, 1.05f));
        Add('S', P(0.55f, 0.85f, 0.35f, 1f, 0.1f, 0.92f, 0.1f, 0.63f, 0.5f, 0.42f, 0.56f, 0.14f, 0.3f, 0f, 0.04f, 0.12f));
        Add('C', Arc(0.33f, 0.5f, 0.3f, 0.5f, 45f, 315f, 12));
        Add('O', Arc(0.31f, 0.5f, 0.3f, 0.5f, 90f, 450f, 14));
        Add('R', P(0.05f, 0f, 0.05f, 1f, 0.4f, 1f, 0.55f, 0.86f, 0.55f, 0.66f, 0.4f, 0.53f, 0.05f, 0.53f), P(0.3f, 0.53f, 0.58f, 0f));
        Add('E', P(0.55f, 1f, 0.05f, 1f, 0.05f, 0f, 0.55f, 0f), P(0.05f, 0.5f, 0.42f, 0.5f));
        Add('N', P(0.05f, 0f, 0.05f, 1f, 0.55f, 0f, 0.55f, 1f));
        Add('A', P(0f, 0f, 0.3f, 1f, 0.6f, 0f), P(0.12f, 0.4f, 0.48f, 0.4f));
        Add('M', P(0.02f, 0f, 0.08f, 1f, 0.36f, 0.4f, 0.64f, 1f, 0.7f, 0f));
    }
}
