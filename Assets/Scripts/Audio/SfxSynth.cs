using System;
using UnityEngine;

/// <summary>音色里的音调层的波形。</summary>
public enum SfxWave { Sine, Triangle, Square, Saw }

/// <summary>
/// 一个程序合成音效的参数（T16）。全部是占位音色，风格往"纸和笔"靠：
/// 由三层叠加——音调层（扫频的正弦 / 三角 / 方波）、噪声层（低通 / 高通的白噪声，截止频率可以扫）、
/// 噼啪层（随机的小脉冲，模拟纸团揉碎、粉笔灰）；外面套一个包络（起音 + 指数衰减），可以重复几下（bursts）。
/// 播放时的限流（最小间隔、同时最多几个）和随机音高也在这里。在 Play 模式下改 [Audio] 物体上的参数会重新合成。
/// </summary>
[Serializable]
public class SfxDef
{
    public string name;
    [Tooltip("总长度（秒），包含所有 bursts")] public float duration = 0.2f;
    [Range(0f, 1.5f)] public float volume = 0.6f;
    [Tooltip("循环播放（画线沙沙声）：包络不衰减，首尾交叉淡化")] public bool loop;

    [Header("音调层")]
    [Range(0f, 1f)] public float toneLevel;
    public SfxWave wave = SfxWave.Sine;
    public float freqStart = 440f;
    public float freqEnd = 440f;
    [Tooltip("颤音：频率（Hz）")] public float vibratoRate;
    [Tooltip("颤音：深度（相对频率）")] public float vibratoDepth;

    [Header("噪声层")]
    [Range(0f, 1f)] public float noiseLevel;
    [Tooltip("低通截止（Hz），开始 → 结束")] public float lowpassStart = 4000f;
    public float lowpassEnd = 4000f;
    [Tooltip("高通截止（Hz），0 = 不用")] public float highpass;

    [Header("噼啪层（纸团、粉笔灰）")]
    [Range(0f, 1f)] public float crackleLevel;
    [Tooltip("每秒脉冲数")] public float crackleDensity = 80f;

    [Header("包络")]
    [Tooltip("起音（秒）")] public float attack = 0.005f;
    [Tooltip("衰减曲线：越大越快（0 = 不衰减）")] public float decay = 4f;
    [Tooltip("重复几下（每下都是完整包络）")] public int bursts = 1;
    [Tooltip("每下音高乘这个（>1 越来越高）")] public float burstPitchStep = 1f;

    [Header("播放")]
    [Tooltip("随机音高 ±")] [Range(0f, 0.5f)] public float pitchJitter = 0.05f;
    [Tooltip("同一个音效两次播放的最小间隔（秒，实时）")] public float minInterval = 0.03f;
    [Tooltip("同一个音效同时最多几个")] public int maxVoices = 3;
    public int seed = 1;

    public SfxDef Clone() { return (SfxDef)MemberwiseClone(); }
}

/// <summary>按 SfxDef 合成 AudioClip；另外生成"课堂环境"底噪循环。</summary>
public static class SfxSynth
{
    public const int SampleRate = 22050;

    public static AudioClip Build(SfxDef d)
    {
        float[] data = Render(d);
        AudioClip clip = AudioClip.Create("sfx_" + d.name, data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>按参数合成采样（单声道，SampleRate）。</summary>
    public static float[] Render(SfxDef d)
    {
        int n = Mathf.Max(16, Mathf.RoundToInt(Mathf.Max(0.01f, d.duration) * SampleRate));
        int fade = d.loop ? Mathf.Min(n / 4, SampleRate / 10) : 0;
        n += fade; // 循环：多生成 fade 个采样，最后折回开头做交叉淡化
        float[] data = new float[n];
        System.Random rng = new System.Random(d.seed);
        int bursts = Mathf.Max(1, d.bursts);
        int burstLen = n / bursts;

        for (int b = 0; b < bursts; b++)
        {
            int start = b * burstLen;
            int len = b == bursts - 1 ? n - start : burstLen;
            float pitch = Mathf.Pow(Mathf.Max(0.01f, d.burstPitchStep), b);
            RenderBurst(d, data, start, len, pitch, rng);
        }

        if (fade > 0) data = FoldLoop(data, fade);
        Normalize(data, 0.95f);
        return data;
    }

    static void RenderBurst(SfxDef d, float[] data, int start, int len, float pitch, System.Random rng)
    {
        float dt = 1f / SampleRate;
        float phase = 0f;
        float lp = 0f, hpPrev = 0f, hpOut = 0f;
        float crackle = 0f;
        float crackleChance = Mathf.Max(0f, d.crackleDensity) / SampleRate;
        float attack = Mathf.Max(0.0005f, d.attack);

        for (int i = 0; i < len; i++)
        {
            float t = i * dt;
            float u = len > 1 ? (float)i / (len - 1) : 0f;

            // 包络：线性起音 + (1-u)^decay 衰减（loop 时恒定）
            float env = d.loop ? 1f : Mathf.Clamp01(t / attack) * (d.decay > 0f ? Mathf.Pow(1f - u, d.decay) : 1f);
            float s = 0f;

            if (d.toneLevel > 0f)
            {
                float f = ExpLerp(d.freqStart, d.freqEnd, u) * pitch;
                if (d.vibratoRate > 0f) f *= 1f + d.vibratoDepth * Mathf.Sin(2f * Mathf.PI * d.vibratoRate * t);
                phase += f * dt;
                phase -= Mathf.Floor(phase);
                s += d.toneLevel * Wave(d.wave, phase);
            }

            if (d.noiseLevel > 0f)
            {
                float white = (float)(rng.NextDouble() * 2.0 - 1.0);
                float cut = ExpLerp(d.lowpassStart, d.lowpassEnd, u) * pitch;
                float a = OnePole(cut);
                lp += a * (white - lp);
                float x = lp;
                if (d.highpass > 0f)
                {
                    // 一阶高通
                    float rc = 1f / (2f * Mathf.PI * d.highpass * pitch);
                    float k = rc / (rc + dt);
                    hpOut = k * (hpOut + x - hpPrev);
                    hpPrev = x;
                    x = hpOut;
                }
                s += d.noiseLevel * x * 1.6f;
            }

            if (d.crackleLevel > 0f)
            {
                if (rng.NextDouble() < crackleChance) crackle = (float)(rng.NextDouble() * 2.0 - 1.0);
                s += d.crackleLevel * crackle;
                crackle *= 0.86f; // 每个脉冲很快衰减成"啪"
            }

            data[start + i] += s * env;
        }
    }

    static float Wave(SfxWave w, float p)
    {
        switch (w)
        {
            case SfxWave.Triangle: return 4f * Mathf.Abs(p - 0.5f) - 1f;
            case SfxWave.Square: return p < 0.5f ? 0.6f : -0.6f;
            case SfxWave.Saw: return (2f * p - 1f) * 0.7f;
            default: return Mathf.Sin(2f * Mathf.PI * p);
        }
    }

    static float ExpLerp(float a, float b, float t)
    {
        a = Mathf.Max(1f, a);
        b = Mathf.Max(1f, b);
        return a * Mathf.Pow(b / a, t);
    }

    /// <summary>一阶低通的系数。</summary>
    static float OnePole(float cutoff)
    {
        cutoff = Mathf.Clamp(cutoff, 10f, SampleRate * 0.45f);
        float x = Mathf.Exp(-2f * Mathf.PI * cutoff / SampleRate);
        return 1f - x;
    }

    static void Normalize(float[] data, float peak)
    {
        float m = 0f;
        for (int i = 0; i < data.Length; i++) m = Mathf.Max(m, Mathf.Abs(data[i]));
        if (m < 1e-5f) return;
        float k = peak / m;
        for (int i = 0; i < data.Length; i++) data[i] *= k;
    }

    /// <summary>
    /// 无缝循环：src 比要的长度多 fade 个采样，把多出来的尾巴淡出、叠到开头（开头同时淡入）。
    /// 结果长度 = src.Length - fade；播到结尾跳回开头时，开头第一个采样正好是 src[n] 的延续，没有咔哒声。
    /// </summary>
    static float[] FoldLoop(float[] src, int fade)
    {
        int n = src.Length - fade;
        float[] dst = new float[n];
        Array.Copy(src, dst, n);
        for (int i = 0; i < fade; i++)
        {
            float k = (float)i / fade;
            dst[i] = src[i] * k + src[n + i] * (1f - k);
        }
        return dst;
    }

    // ---------------- 课堂环境底噪 ----------------

    /// <summary>"课堂环境"的参数：空调白噪 + 远处的粉笔声 + 偶尔翻书。</summary>
    [Serializable]
    public class AmbienceDef
    {
        [Tooltip("循环长度（秒）")] public float length = 24f;
        [Range(0f, 1f)] public float volume = 0.25f;
        [Tooltip("空调白噪的响度")] [Range(0f, 1f)] public float hum = 0.35f;
        [Tooltip("空调白噪的低通（Hz）")] public float humLowpass = 500f;
        [Tooltip("远处粉笔：每段写几笔")] public int chalkPhrases = 3;
        [Range(0f, 1f)] public float chalk = 0.35f;
        [Tooltip("翻书次数")] public int pageFlips = 2;
        [Range(0f, 1f)] public float pageFlip = 0.4f;
        public int seed = 7;
    }

    public static AudioClip BuildAmbience(AmbienceDef a)
    {
        int n = Mathf.Max(SampleRate, Mathf.RoundToInt(Mathf.Max(2f, a.length) * SampleRate));
        int fade = SampleRate / 2;
        float[] data = new float[n + fade];
        System.Random rng = new System.Random(a.seed);

        // 空调：棕噪声（积分白噪）再低通，加一点 60Hz 左右的嗡声；首尾交叉淡化
        float brown = 0f, lp = 0f, ph = 0f;
        float alp = OnePole(a.humLowpass);
        for (int i = 0; i < data.Length; i++)
        {
            brown += (float)(rng.NextDouble() * 2.0 - 1.0) * 0.02f;
            brown *= 0.998f;
            lp += alp * (brown - lp);
            ph += 58f / SampleRate;
            data[i] = a.hum * (lp * 1.5f + 0.04f * Mathf.Sin(2f * Mathf.PI * ph));
        }
        data = FoldLoop(data, fade); // 之后混进去的粉笔声、翻书声超出结尾时绕回开头，也是连续的

        // 远处的粉笔：一串短促的"嗒嗒、吱"（高通噪声的短脉冲）
        SfxDef tap = new SfxDef
        {
            name = "amb_chalk", duration = 0.05f, noiseLevel = 1f, lowpassStart = 5000f, lowpassEnd = 3000f,
            highpass = 1500f, toneLevel = 0.15f, freqStart = 2400f, freqEnd = 2000f, wave = SfxWave.Triangle, decay = 3f,
        };
        for (int p = 0; p < Mathf.Max(0, a.chalkPhrases); p++)
        {
            float t0 = (float)rng.NextDouble() * (a.length - 3f) + 0.5f;
            int strokes = 4 + rng.Next(6);
            float t = t0;
            for (int s = 0; s < strokes; s++)
            {
                tap.seed = rng.Next();
                tap.duration = 0.03f + (float)rng.NextDouble() * 0.12f; // 点 / 短划
                Mix(data, Render(tap), t, a.chalk * (0.5f + 0.5f * (float)rng.NextDouble()));
                t += 0.12f + (float)rng.NextDouble() * 0.25f;
            }
        }

        // 翻书：低通扫上去的噪声 + 一点纸的噼啪
        SfxDef flip = new SfxDef
        {
            name = "amb_flip", duration = 0.5f, noiseLevel = 1f, lowpassStart = 800f, lowpassEnd = 4000f, highpass = 300f,
            crackleLevel = 0.3f, crackleDensity = 60f, attack = 0.12f, decay = 2f,
        };
        for (int p = 0; p < Mathf.Max(0, a.pageFlips); p++)
        {
            flip.seed = rng.Next();
            float t = (float)rng.NextDouble() * (a.length - 1.5f) + 0.3f;
            Mix(data, Render(flip), t, a.pageFlip);
        }

        float m = 0f;
        for (int i = 0; i < n; i++) m = Mathf.Max(m, Mathf.Abs(data[i]));
        if (m > 0.95f) for (int i = 0; i < n; i++) data[i] *= 0.95f / m;

        AudioClip clip = AudioClip.Create("ambience_classroom", data.Length, 1, SampleRate, false);
        clip.SetData(data, 0);
        return clip;
    }

    /// <summary>把一段短音效混进去（超出结尾的部分绕回开头，保证循环处连续）。</summary>
    static void Mix(float[] dst, float[] src, float atSeconds, float gain)
    {
        int off = Mathf.RoundToInt(atSeconds * SampleRate);
        for (int i = 0; i < src.Length; i++)
        {
            int j = (off + i) % dst.Length;
            if (j < 0) j += dst.Length;
            dst[j] += src[i] * gain;
        }
    }
}
