using UnityEngine;

/// <summary>
/// 程序生成墨线笔迹纹理：白色 + 透明度变化（颜色由 LineRenderer 顶点色决定）。
/// u 方向（沿线长）可无缝平铺，v 方向（跨线宽）两侧柔和淡出，
/// 叠加颗粒噪点和沿笔画方向的细条纹，模拟圆珠笔/钢笔在纸上"断墨"的质感。
/// </summary>
public static class InkTexture
{
    /// <summary>
    /// 生成笔迹纹理。width 为沿线方向的像素数（平铺周期），height 为跨线方向像素数。
    /// grain 为颗粒强度（0 = 纯色线，1 = 很粗糙）。同一 seed 生成结果一致。
    /// </summary>
    public static Texture2D CreateStrokeTexture(int width, int height, float grain, int seed)
    {
        width = Mathf.Max(8, width);
        height = Mathf.Max(4, height);
        grain = Mathf.Clamp01(grain);

        Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
        tex.name = "InkStrokeTexture";
        tex.wrapModeU = TextureWrapMode.Repeat;
        tex.wrapModeV = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        tex.hideFlags = HideFlags.DontSave;

        System.Random rng = new System.Random(seed);

        // 每一行（跨线方向的一条"笔芯纹路"）各自一条可平铺的一维噪声，产生沿线方向的条纹
        int streakPeriod = 8; // 一维噪声的格点数（必须整除到平铺周期内，保证无缝）
        float[,] streak = new float[height, streakPeriod];
        for (int y = 0; y < height; y++)
            for (int k = 0; k < streakPeriod; k++)
                streak[y, k] = (float)rng.NextDouble();

        Color32[] pixels = new Color32[width * height];
        for (int y = 0; y < height; y++)
        {
            // 跨线剖面：中心最浓，两侧柔和淡出（像笔尖压痕）
            float v = (y + 0.5f) / height;
            float d = Mathf.Abs(v - 0.5f) * 2f;             // 0 中心 → 1 边缘
            float profile = 1f - SmoothStep(0.65f, 1f, d);
            float edgeFactor = SmoothStep(0.3f, 1f, d);     // 越靠边越容易断墨

            for (int x = 0; x < width; x++)
            {
                // 可平铺的一维值噪声（周期 = 纹理宽度）
                float fu = (float)x / width * streakPeriod;
                int k0 = Mathf.FloorToInt(fu) % streakPeriod;
                int k1 = (k0 + 1) % streakPeriod;
                float s = Mathf.Lerp(streak[y, k0], streak[y, k1], SmoothStep(0f, 1f, fu - Mathf.Floor(fu)));

                // 条纹：靠边的纹路偶尔变淡（断墨），中心几乎不受影响
                float streakMul = 1f - grain * edgeFactor * Mathf.Clamp01((0.6f - s) * 1.8f);
                // 颗粒：逐像素随机
                float noiseMul = 1f - grain * 0.35f * (float)rng.NextDouble();
                // 中心一条略深的笔芯线
                float core = 1f - SmoothStep(0f, 0.35f, d);

                float a = profile * streakMul * noiseMul;
                a = Mathf.Clamp01(a * (0.85f + 0.15f * core));
                // 颜色几乎纯白（由顶点色上色），中心稍亮、边缘稍暗，加一点深浅变化
                float shade = Mathf.Clamp01(0.88f + 0.12f * core - grain * 0.08f * (float)rng.NextDouble());
                byte c = (byte)Mathf.RoundToInt(shade * 255f);
                pixels[y * width + x] = new Color32(c, c, c, (byte)Mathf.RoundToInt(a * 255f));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply(false, true); // 不再需要 CPU 端数据
        return tex;
    }

    static float SmoothStep(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }
}
