using UnityEngine;

/// <summary>
/// Boss 移动方式轮换（T38）的通用参数：每个 Boss 有几种移动方式（0 = 原来的那种），
/// 每过 minDuration–maxDuration 秒换一种。只在 Boss 正常移动的时候计时、切换：
/// 入场、弱点流程（离场 / 弱点 / 回场 / 晕住）、冲刺、激光、画叉 / 零分圈 / 画勾期间都不计时，也不切换。
/// </summary>
[System.Serializable]
public class BossMoveVariety
{
    [Tooltip("在几种移动方式之间轮换；关掉 = 只用原来的移动方式")]
    public bool enabled = true;
    [Tooltip("每种移动方式至少持续多久（秒）")]
    public float minDuration = 8f;
    [Tooltip("每种移动方式最多持续多久（秒）")]
    public float maxDuration = 13f;
    [Tooltip("换方式时抽到原来那种的权重（其他方式按各自的权重）；越大越接近旧的移动")]
    public float originalWeight = 1.5f;
}

/// <summary>运行时状态：当前方式、剩余时间、切换次数。方式 0 = 原来的移动方式。</summary>
public class BossMoveSwitcher
{
    /// <summary>当前方式（0 = 原来的）。</summary>
    public int Mode { get; private set; }
    /// <summary>本场切换过几次（含调试强制切换）。</summary>
    public int Switches { get; private set; }
    /// <summary>当前方式还剩多久（秒）。</summary>
    public float TimeLeft { get { return timeLeft; } }

    float timeLeft = -1f;

    /// <summary>
    /// 正常移动的每一帧调用（不能切换的时候不要调）。weights[i] = 方式 i 的权重（0 = 关掉这种方式），weights[0] 用 cfg.originalWeight。
    /// 关掉轮换时立刻回到方式 0。返回 true 表示这一帧换了方式。
    /// </summary>
    public bool Tick(BossMoveVariety cfg, float dt, float[] weights)
    {
        if (cfg == null || !cfg.enabled || weights == null || weights.Length < 2)
        {
            if (Mode == 0) return false;
            Mode = 0;
            Switches++;
            return true;
        }
        if (timeLeft < 0f || timeLeft > Mathf.Max(0.5f, cfg.maxDuration)) timeLeft = Duration(cfg); // 第一次计时；运行中把 maxDuration 调小也立刻生效
        timeLeft -= dt;
        if (timeLeft > 0f) return false;
        timeLeft = Duration(cfg);
        int next = Pick(cfg, weights);
        if (next == Mode) return false;
        Mode = next;
        Switches++;
        return true;
    }

    /// <summary>直接切到某种方式（例如当前方式在新阶段不能用了），重新计时。和当前相同时什么都不做，返回 false。</summary>
    public bool SetMode(BossMoveVariety cfg, int mode)
    {
        if (mode == Mode) return false;
        Mode = mode;
        Switches++;
        if (cfg != null) timeLeft = Duration(cfg);
        return true;
    }

    /// <summary>调试：立刻换到下一种开着的方式（按顺序），返回新的方式。</summary>
    public int ForceNext(BossMoveVariety cfg, float[] weights)
    {
        int n = weights != null ? weights.Length : 1;
        for (int i = 1; i <= n; i++)
        {
            int m = (Mode + i) % Mathf.Max(1, n);
            if (m == 0 || weights[m] > 0f)
            {
                if (m == Mode) break;
                Mode = m;
                Switches++;
                timeLeft = Duration(cfg);
                return Mode;
            }
        }
        return Mode;
    }

    static float Duration(BossMoveVariety cfg)
    {
        float lo = Mathf.Max(0.5f, cfg.minDuration);
        float hi = Mathf.Max(lo, cfg.maxDuration);
        return Random.Range(lo, hi);
    }

    /// <summary>按权重抽一种和当前不同的方式；其他都关掉时保持当前。</summary>
    int Pick(BossMoveVariety cfg, float[] weights)
    {
        float total = 0f;
        for (int i = 0; i < weights.Length; i++)
            if (i != Mode) total += W(cfg, weights, i);
        if (total <= 0f) return Mode;
        float r = Random.value * total;
        for (int i = 0; i < weights.Length; i++)
        {
            if (i == Mode) continue;
            float w = W(cfg, weights, i);
            if (w <= 0f) continue;
            if (r < w) return i;
            r -= w;
        }
        return Mode;
    }

    static float W(BossMoveVariety cfg, float[] weights, int i)
    {
        return Mathf.Max(0f, i == 0 ? cfg.originalWeight : weights[i]);
    }
}
