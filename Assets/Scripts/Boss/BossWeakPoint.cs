using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>弱点外观。</summary>
public enum WeakPointLook
{
    /// <summary>橡皮王：掉下的一块"橡皮屑芯"。</summary>
    EraserCore,
    /// <summary>墨水瓶第一阶段：眼睛。</summary>
    InklingEye,
    /// <summary>墨水瓶第二阶段：弹出的瓶塞。</summary>
    InklingStopper,
    /// <summary>铅笔母舰：断掉的笔芯。</summary>
    PencilLead,
    /// <summary>红笔老师：红笔芯尖（T29）。</summary>
    RedPenTip,
}

/// <summary>弱点机制的可调参数（每个 Boss 一份：PageBoss.weakPoint）。</summary>
[Serializable]
public class WeakPointTuning
{
    [Tooltip("弱点机制开关；关掉则露出请求只打日志（T1 的行为）")]
    public bool enabled = true;

    [Header("节奏（秒，游戏时间，暂停 / 选卡时不走）")]
    [Tooltip("离场预警：Boss 停下发抖、横幅提示")]
    public float leaveWarning = 0.9f;
    [Tooltip("飞出画面的时间")]
    public float leaveDuration = 0.6f;
    [Tooltip("弱点停留时间（超时算没圈到）")]
    public float weakPointDuration = 4f;
    [Tooltip("圈中 / 圈空 / 超时后，弱点的结果动画停留时间")]
    public float resultPause = 0.5f;
    [Tooltip("回场预警：回场位置出现标记、横幅提示")]
    public float returnWarning = 0.8f;
    [Tooltip("飞回画面的时间")]
    public float returnDuration = 0.6f;
    [Tooltip("兜底：每个阶段这么多秒内没露出过弱点就强制露出一次；0 = 不兜底")]
    public float forceExposeInterval = 20f;
    [Tooltip("回场后这么久内的露出请求先排队，到时再露出（避免刚回来又走）")]
    public float requestCooldownAfterReturn = 1f;

    [Header("被自己的攻击打中：先晕住再离场（T33）")]
    [Tooltip("露出原因是 LaserReflected（铅笔的直尺激光 / 红笔的叉被墨线反射回去打中自己）时，先原地晕住这么久再开始离场预警；" +
             "晕住期间本体和部位照常能挨打，已经在放的激光 / 叉照常播完，不开始新的攻击。0 = 关（立即离场，T33 之前的行为）")]
    public float selfHitStunDuration = 2.5f;
    [Tooltip("晕住时 Boss 原地摇晃的幅度（比离场预警的 warningShake 小）")]
    public float selfHitStunShake = 0.05f;
    [Tooltip("晕住时头顶转圈的小星星个数")]
    public int selfHitStunStars = 3;
    public Color selfHitStarColor = new Color(1f, 0.85f, 0.2f, 1f);

    [Header("弱点")]
    [Tooltip("弱点大小（世界单位，和普通敌人差不多）")]
    public float weakPointSize = 0.9f;
    [Tooltip("画圈判定的额外余量（世界单位）")]
    public float loopMargin = 0.3f;
    [Tooltip("弱点离可玩区域边缘至少这么远")]
    public float areaInset = 0.8f;
    [Tooltip("倒计时圈开始时的大小（相对弱点大小），随时间缩到 1")]
    public float timerRingStartScale = 2.6f;
    public Color timerRingColor = new Color(0.95f, 0.25f, 0.2f, 0.85f);
    [Tooltip("离场 / 回场预警时 Boss 的抖动幅度")]
    public float warningShake = 0.12f;
    [Tooltip("离场 / 回场时飞到画面上方多远（在屏幕上沿之外再加这么多）")]
    public float offscreenMargin = 3f;
    public Color bannerColor = new Color(0.85f, 0.15f, 0.1f, 1f);

    [Header("调试")]
    [Tooltip("按这个键让当前 Boss 立即露出一次弱点；None = 关闭")]
    public KeyCode debugExposeKey = KeyCode.F10;
}

/// <summary>
/// Boss 离场时留在场上的弱点（BossWeakPointCycle 生成）。实现 IBossTarget（Zone = WeakPoint），登记到 TargetService，
/// 所以画圈（InkSystem）会自动对它调用 TakeBossHit。只认画圈：圈中一次 → PageBoss.DamageWeakPoint（本体最大血量 × weakPointDamageFraction），
/// 之后不能再被打。子弹、激光、冲撞、板擦都不生效；倒戈敌人不会把它当目标（NearestHostileTarget 跳过弱点）。
/// 不攻击、没有碰撞体（没有接触伤害），原地不动。外观是代码生成的涂鸦占位图。
/// </summary>
public class BossWeakPoint : MonoBehaviour, IBossTarget
{
    PageBoss boss;
    WeakPointTuning cfg;
    Action<bool> resolved;
    bool done;
    bool hitResult;
    float resultTimer = -1f;
    float spawnTimer;
    float baseSize;

    SpriteRenderer body, ring;

    /// <summary>生成一个弱点。onResolved(true) = 被圈中（伤害已结算）。</summary>
    public static BossWeakPoint Create(PageBoss boss, WeakPointLook look, Vector2 position, WeakPointTuning cfg, Action<bool> onResolved)
    {
        GameObject go = new GameObject("WeakPoint_" + look);
        go.transform.position = new Vector3(position.x, position.y, 0f);
        BossWeakPoint wp = go.AddComponent<BossWeakPoint>();
        wp.boss = boss;
        wp.cfg = cfg;
        wp.resolved = onResolved;
        wp.baseSize = Mathf.Max(0.1f, cfg.weakPointSize);
        wp.Build(look);
        return wp;
    }

    void Build(WeakPointLook look)
    {
        int layer = SortingLayer.NameToID("Gameobject");
        if (!SortingLayer.IsValid(layer)) layer = 0;

        GameObject r = new GameObject("TimerRing");
        r.transform.SetParent(transform, false);
        ring = r.AddComponent<SpriteRenderer>();
        ring.sprite = ChalkSprites.Ring();
        ring.color = cfg.timerRingColor;
        ring.sortingLayerID = layer;
        ring.sortingOrder = 7;

        GameObject b = new GameObject("Body");
        b.transform.SetParent(transform, false);
        body = b.AddComponent<SpriteRenderer>();
        body.sprite = WeakPointSprites.Get(look);
        body.sortingLayerID = layer;
        body.sortingOrder = 8;
        body.transform.localScale = Vector3.zero; // 弹出动画
    }

    void OnEnable() { TargetService.RegisterBossTarget(this); }
    void OnDisable() { TargetService.UnregisterBossTarget(this); }

    // ---------------- IBossTarget ----------------

    public PageBoss Boss { get { return boss; } }
    public BossHitZone Zone { get { return BossHitZone.WeakPoint; } }
    public bool CanBeHit { get { return !done && boss != null && !boss.IsDead; } }
    public Transform AimTransform { get { return transform; } }

    public bool OverlapsLoop(List<Vector2> polygon, float margin)
    {
        return BossDamage.PointInLoop(transform.position, polygon, Mathf.Max(margin, cfg != null ? cfg.loopMargin : 0f));
    }

    public int TakeBossHit(BossHitInfo hit)
    {
        if (!CanBeHit || hit.source != BossDamageSource.Loop) return 0; // 只认画圈
        done = true;
        // 这一下会打死 Boss：先把（画面外的）Boss 挪到弱点这里，死亡烟雾才看得见
        if (boss.BodyHealth <= boss.WeakPointDamage) boss.transform.position = new Vector3(transform.position.x, transform.position.y, boss.transform.position.z);
        // damage = 0 → PageBoss 用默认弱点伤害（本体最大血量 × weakPointDamageFraction）
        BossHitInfo wp = new BossHitInfo(0, BossDamageSource.Loop, hit.instigator, hit.direction, transform.position);
        int applied = boss.DamageWeakPoint(wp, this);
        Action<bool> h = resolved;
        resolved = null;
        if (h != null) h(true);
        return applied;
    }

    /// <summary>没圈中（圈空、超时）：标记用掉，播放失败动画。</summary>
    public void Miss()
    {
        if (done) return;
        done = true;
        resolved = null;
    }

    /// <summary>倒计时圈进度：1 = 刚出现，0 = 到时。</summary>
    public void SetTimeLeft(float fraction)
    {
        if (ring == null || done) return;
        float s = baseSize * Mathf.Lerp(1f, Mathf.Max(1f, cfg.timerRingStartScale), Mathf.Clamp01(fraction));
        ring.transform.localScale = new Vector3(s, s, 1f);
    }

    /// <summary>播放结果动画（hit：放大消散；miss：变灰缩小），结束后自行销毁。</summary>
    public void PlayResult(bool hit, float duration)
    {
        hitResult = hit;
        resultTimer = Mathf.Max(0.05f, duration);
        resultDuration = resultTimer;
        if (ring != null) ring.enabled = false;
    }

    float resultDuration;

    void Update()
    {
        float dt = Time.deltaTime;
        spawnTimer += dt;
        if (resultTimer < 0f)
        {
            // 弹出 + 轻微呼吸
            float pop = Mathf.Clamp01(spawnTimer / 0.18f);
            float s = baseSize * (pop < 1f ? Mathf.Lerp(0f, 1.25f, pop) : 1f + 0.08f * Mathf.Sin(spawnTimer * 9f));
            body.transform.localScale = new Vector3(s, s, 1f);
            if (ring != null && ring.enabled)
            {
                Color c = cfg.timerRingColor;
                c.a *= 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(spawnTimer * 6f));
                ring.color = c;
            }
            return;
        }

        resultTimer -= dt;
        float k = 1f - Mathf.Clamp01(resultTimer / resultDuration);
        if (hitResult)
        {
            float s = baseSize * (1f + 1.2f * k);
            body.transform.localScale = new Vector3(s, s, 1f);
            body.color = new Color(1f, 1f, 1f, 1f - k);
        }
        else
        {
            float s = baseSize * (1f - 0.6f * k);
            body.transform.localScale = new Vector3(s, s, 1f);
            body.color = new Color(0.55f, 0.55f, 0.55f, 1f - k);
        }
        if (resultTimer <= 0f) Destroy(gameObject);
    }
}

/// <summary>弱点的涂鸦占位图（白底黑轮廓 + 少量颜色，1×1 世界单位），整局缓存。</summary>
public static class WeakPointSprites
{
    static readonly Dictionary<WeakPointLook, Sprite> cache = new Dictionary<WeakPointLook, Sprite>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { cache.Clear(); }

    static readonly Color Outline = new Color(0.06f, 0.06f, 0.1f, 1f);

    public static Sprite Get(WeakPointLook look)
    {
        Sprite s;
        if (cache.TryGetValue(look, out s) && s != null) return s;
        const int n = 64;
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n - 0.5f, v = (y + 0.5f) / n - 0.5f; // -0.5..0.5
                px[y * n + x] = Pixel(look, u, v);
            }
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.SetPixels(px);
        tex.filterMode = FilterMode.Bilinear;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.Apply();
        s = Sprite.Create(tex, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
        s.name = "WeakPoint_" + look;
        cache[look] = s;
        return s;
    }

    /// <summary>有符号距离 d（&lt;0 在内部）→ 轮廓 / 填充 / 透明。</summary>
    static Color Shade(float d, Color fill, float outline = 0.035f)
    {
        if (d > outline) return Color.clear;
        if (d > 0f) return Outline;
        if (d > -outline * 0.4f) return Outline;
        return fill;
    }

    static Color Pixel(WeakPointLook look, float u, float v)
    {
        float r = Mathf.Sqrt(u * u + v * v);
        float a = Mathf.Atan2(v, u);
        switch (look)
        {
            case WeakPointLook.EraserCore:
            {
                // 不规则的粉色橡皮团，上面有几道擦痕
                float edge = 0.36f + 0.04f * Mathf.Sin(a * 5f + 1f) + 0.03f * Mathf.Sin(a * 9f);
                Color c = Shade(r - edge, new Color(1f, 0.6f, 0.68f, 1f));
                if (c == new Color(1f, 0.6f, 0.68f, 1f))
                {
                    float stripe = Mathf.Abs(Mathf.Sin((u + v * 0.4f) * 28f));
                    if (stripe < 0.12f && r < edge - 0.08f) c = new Color(0.85f, 0.42f, 0.5f, 1f);
                    if (r < 0.1f) c = new Color(1f, 0.85f, 0.88f, 1f); // 高光"芯"
                }
                return c;
            }
            case WeakPointLook.InklingEye:
            {
                // 大眼睛：眼白 + 黑瞳孔 + 高光
                float edge = 0.4f;
                Color c = Shade(r - edge, Color.white);
                if (c == Color.white)
                {
                    float pr = Mathf.Sqrt((u + 0.04f) * (u + 0.04f) + (v + 0.03f) * (v + 0.03f));
                    if (pr < 0.17f) c = new Color(0.08f, 0.08f, 0.2f, 1f);
                    float hr = Mathf.Sqrt((u + 0.09f) * (u + 0.09f) + (v - 0.04f) * (v - 0.04f));
                    if (hr < 0.05f) c = Color.white;
                    if (r > edge - 0.07f && Mathf.Abs(Mathf.Sin(a * 6f)) < 0.15f) c = new Color(0.9f, 0.3f, 0.3f, 1f); // 血丝
                }
                return c;
            }
            case WeakPointLook.InklingStopper:
            {
                // 软木塞：上宽下窄的梯形，带点状纹理
                float halfW = Mathf.Lerp(0.26f, 0.36f, Mathf.InverseLerp(-0.38f, 0.38f, v));
                float d = Mathf.Max(Mathf.Abs(u) - halfW, Mathf.Abs(v) - 0.38f);
                Color cork = new Color(0.82f, 0.62f, 0.4f, 1f);
                Color c = Shade(d, cork);
                if (c == cork)
                {
                    float speck = Mathf.Sin(u * 61f) * Mathf.Sin(v * 47f);
                    if (speck > 0.82f) c = new Color(0.6f, 0.42f, 0.25f, 1f);
                    if (v > 0.3f) c = new Color(0.72f, 0.52f, 0.32f, 1f); // 顶面
                }
                return c;
            }
            case WeakPointLook.RedPenTip:
            {
                // 竖着的红笔芯：金属锥头朝下，尖上一滴红墨
                float halfT = v < -0.02f ? Mathf.Lerp(0.03f, 0.16f, Mathf.InverseLerp(-0.36f, -0.02f, v)) : 0.16f;
                float d = Mathf.Max(Mathf.Abs(u) - halfT, Mathf.Max(v - 0.42f, -v - 0.36f));
                float drop = Mathf.Sqrt(u * u + (v + 0.36f) * (v + 0.36f)) - 0.07f;
                Color red = new Color(0.86f, 0.16f, 0.18f, 1f);
                Color c = Shade(Mathf.Min(d, drop), red);
                if (c == red && drop > 0f)
                {
                    if (v < -0.02f) c = new Color(0.78f, 0.79f, 0.83f, 1f);       // 金属锥头
                    else if (u < -0.05f && u > -0.09f) c = new Color(1f, 0.6f, 0.6f, 1f); // 高光
                }
                return c;
            }
            default:
            {
                // 断掉的笔芯：斜放的深灰细条，一头尖、一头参差的断口，外面裹一点木头
                float ca = Mathf.Cos(-0.7f), sa = Mathf.Sin(-0.7f);
                float x = u * ca - v * sa, y = u * sa + v * ca; // 旋转到笔芯方向
                float len = 0.42f;
                float jag = 0.03f * Mathf.Sin(y * 90f);
                float halfT = x > len - 0.12f ? Mathf.Lerp(0.09f, 0f, (x - (len - 0.12f)) / 0.12f) : 0.09f; // 笔尖
                float d = Mathf.Max(Mathf.Abs(y) - halfT, Mathf.Max(x - len, -x - len + jag));
                Color lead = new Color(0.28f, 0.28f, 0.32f, 1f);
                Color c = Shade(d, lead, 0.03f);
                if (c == lead)
                {
                    if (x < -0.12f && Mathf.Abs(y) > 0.04f) c = new Color(0.95f, 0.78f, 0.45f, 1f); // 断口处残留的木头
                    if (Mathf.Abs(y + 0.03f) < 0.012f && x > -0.1f) c = new Color(0.6f, 0.6f, 0.68f, 1f); // 高光
                }
                return c;
            }
        }
    }
}
