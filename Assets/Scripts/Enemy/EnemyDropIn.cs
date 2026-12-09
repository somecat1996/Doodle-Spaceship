using System.Collections.Generic;
using UnityEngine;

/// <summary>敌人入场的表现方式。</summary>
public enum DropInStyle
{
    /// <summary>T21 默认：在落点原地由大变小、同时由透明变不透明。</summary>
    FadeScale,
    /// <summary>T5 原来的：从落点上方落下、由大变小。</summary>
    Fall,
}

/// <summary>敌人降落的可调参数（GameController.dropIn；场景里没有时用默认值）。</summary>
[System.Serializable]
public class DropInSettings
{
    [Tooltip("普通敌人降落入场（关掉则恢复原来的从出生点飞入）")]
    public bool enabled = true;
    [Tooltip("入场表现：FadeScale = 原地由大变小并淡入（T21 默认）；Fall = 从上方落下（旧）")]
    public DropInStyle style = DropInStyle.FadeScale;

    [Header("原地淡入（style = FadeScale）")]
    [Tooltip("入场总时长（秒）：期间不可交互、不可被瞄准")]
    public float appearDuration = 1.0f;
    [Tooltip("开始时的缩放倍数（结束时恢复 1）")]
    public float appearStartScale = 1.8f;
    [Tooltip("透明度从 0 到 1 用掉总时长的多少（剩下的时间保持不透明、继续缩小）")]
    [Range(0.1f, 1f)] public float appearFadePortion = 0.7f;
    [Tooltip("落点显示淡淡的地面阴影")]
    public bool appearShadow = true;
    [Tooltip("阴影透明度相对 shadowColor 的倍数（淡入方式用更淡的阴影）")]
    [Range(0f, 1f)] public float appearShadowAlpha = 0.5f;

    [Header("从上方落下（style = Fall）")]
    [Tooltip("落点阴影从小变大的时长（秒）：阴影出现到敌人落地")]
    public float shadowDuration = 0.9f;
    [Tooltip("下落时长（秒，算在 shadowDuration 的最后一段里）")]
    public float fallDuration = 0.3f;
    [Tooltip("敌人从落点上方多高处落下（世界单位，一般在屏幕外）")]
    public float fallHeight = 7f;
    [Tooltip("下落开始时的缩放倍数（越高越大，落地时恢复 1）")]
    public float fallStartScale = 1.6f;
    [Tooltip("阴影开始时的大小（相对最终大小）")]
    [Range(0.05f, 1f)] public float shadowStartScale = 0.25f;
    [Header("阴影（两种方式共用）")]
    [Tooltip("阴影最终大小相对敌人尺寸的倍数")]
    public float shadowSizeMultiplier = 1.1f;
    public Color shadowColor = new Color(0.05f, 0.05f, 0.12f, 0.4f);
    [Tooltip("阴影的排序（纸面 -1000 之上，敌人之下）")]
    public int shadowSortingOrder = -6;

    [Header("落地冲击")]
    [Tooltip("落地扬起的纸屑 / 灰颗数，0 = 不要")]
    public int dustCount = 7;
    public float dustSpread = 0.9f;
    public float dustLife = 0.4f;
    public Color dustColor = new Color(0.35f, 0.35f, 0.42f, 0.6f);
    [Tooltip("落地震屏幅度（借用 InkCameraShake），0 = 不震")]
    public float shakeAmplitude = 0.04f;
    public float shakeDuration = 0.1f;
    [Tooltip("两次落地震屏的最短间隔（秒）：多个敌人同时落地只震一次，不叠加")]
    public float shakeCooldown = 0.2f;

    [Header("落点")]
    [Tooltip("落点离玩家的最短距离（世界单位）")]
    public float minPlayerDistance = 3f;
    [Tooltip("落点离可玩区域（GameController.endRange）边缘的内缩距离")]
    public float areaInset = 0.3f;
    [Tooltip("随机落点时最多重抽几次来满足最短距离")]
    public int landingTries = 12;
    [Tooltip("出生点（落点）离可玩区域（GameController.endRange）边缘至少多远（世界单位，T37）。刷怪、Boss 召唤、调试面板随机落点都走它；" +
             "取它和 areaInset 中较大的那个。0 = 只用 areaInset（旧行为）")]
    public float spawnEdgeMargin = 1.2f;
}

/// <summary>
/// 普通敌人的降落入场（PLAYTEST 设计 D）。统一入口：
///   EnemyDropIn.Spawn(prefab, legacyFrom, landing)  生成并降落（刷怪、Boss 召唤都用它）
///   EnemyDropIn.Begin(go, landing)                  让已经生成的敌人降落
///   EnemyDropIn.PickLanding(preferred)              在可玩区域内挑落点（离玩家至少 minPlayerDistance）
///
/// 过程（style = FadeScale，T21 默认）：敌人就在落点，appearDuration 秒内由大变小（appearStartScale → 1）、透明度 0 → 1
/// （所有子物体的 SpriteRenderer、LineRenderer 一起淡入），脚下一个淡阴影由小变大；结束时扬起一点灰、轻微震屏。
/// 过程（style = Fall，旧）：落点出现阴影，由小变大（shadowDuration）；最后 fallDuration 秒敌人从上方落下、由大变小。
/// 降落期间：敌人脚本被禁用（不移动、不射击、不冲刺，也不在 TargetService 里注册，不会被当成目标），
/// 所有 Collider2D 被关掉（不碰玩家，子弹、画圈、激光、板擦都打不到），BasicEnemy.IsDropping = true。
/// 落地后恢复碰撞体、启用脚本，调用 BasicEnemy.FinishDropIn 从落点开始正常行动。
/// 敌人本身不走对象池（死亡是 Destroy），这个组件落地后自行移除，所以不会残留降落状态。阴影和落地灰走 ObjectPool。
/// </summary>
public class EnemyDropIn : MonoBehaviour
{
    // ---------------- 静态入口 ----------------

    static readonly DropInSettings defaults = new DropInSettings();
    static float lastShakeTime = -999f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        lastShakeTime = -999f;
        shadowTemplate = null;
    }

    /// <summary>当前参数（GameController.dropIn）。</summary>
    public static DropInSettings Settings
    {
        get
        {
            GameController gc = TargetService.GameController;
            return gc != null && gc.dropIn != null ? gc.dropIn : defaults;
        }
    }

    /// <summary>
    /// 生成一个敌人并让它降落到 landing（会按 PickLanding 修正到可玩区域内、离玩家足够远）。
    /// 降落关闭或预制体不是 BasicEnemy 时，按原来的方式在 legacyFrom 生成并飞到 landing。
    /// </summary>
    public static GameObject Spawn(GameObject prefab, Vector3 legacyFrom, Vector2 landing)
    {
        if (prefab == null) return null;
        DropInSettings s = Settings;
        if (!s.enabled || prefab.GetComponent<BasicEnemy>() == null)
        {
            GameObject old = Instantiate(prefab, legacyFrom, Quaternion.identity);
            Enemy e = old.GetComponent<Enemy>();
            if (e != null) e.SetPosition(Clamp(landing, SpawnArea())); // 不降落时也不让就位点贴边（T37）
            return old;
        }
        Vector2 land = PickLanding(landing);
        GameObject go = Instantiate(prefab, land, Quaternion.identity);
        Begin(go, land);
        return go;
    }

    /// <summary>让刚生成的敌人降落到 landing（不再修正落点）。不是 BasicEnemy 时返回 false。</summary>
    public static bool Begin(GameObject go, Vector2 landing)
    {
        if (go == null) return false;
        BasicEnemy be = go.GetComponent<BasicEnemy>();
        if (be == null) return false;
        EnemyDropIn d = go.GetComponent<EnemyDropIn>();
        if (d == null) d = go.AddComponent<EnemyDropIn>();
        d.Init(be, landing, Settings);
        return true;
    }

    /// <summary>可玩区域（GameController.endRange，向内缩 areaInset）。</summary>
    public static Rect PlayArea()
    {
        return Inset(RawArea(), Settings.areaInset);
    }

    /// <summary>
    /// 出生区域（T37）：可玩区域向内缩 max(areaInset, spawnEdgeMargin)，敌人中心不会生成在贴边的位置。
    /// 区域太小缩不下时，每个方向最多缩到中线（不会变成负宽度）。
    /// </summary>
    public static Rect SpawnArea()
    {
        DropInSettings s = Settings;
        return Inset(RawArea(), Mathf.Max(s.areaInset, s.spawnEdgeMargin));
    }

    /// <summary>GameController.endRange 的矩形（没有时用默认矩形）。</summary>
    public static Rect RawArea()
    {
        Rect r = Rect.MinMaxRect(-8f, -4f, 8f, 4f);
        GameController gc = TargetService.GameController;
        if (gc != null && gc.endRange != null && gc.endRange.Length >= 2)
        {
            Vector2 a = gc.endRange[0], b = gc.endRange[1];
            r = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }
        return r;
    }

    static Rect Inset(Rect r, float inset)
    {
        inset = Mathf.Max(0f, inset);
        float ix = Mathf.Min(inset, r.width * 0.5f);
        float iy = Mathf.Min(inset, r.height * 0.5f);
        return Rect.MinMaxRect(r.xMin + ix, r.yMin + iy, r.xMax - ix, r.yMax - iy);
    }

    /// <summary>
    /// 挑落点（都在出生区域 SpawnArea 内，T37）：preferred 为 null 时在区域内随机；否则先夹到区域内，离玩家太近时沿"玩家 → 落点"方向推开，
    /// 推开后仍不够远（比如被区域边挡住）就改用随机点。都满足不了时返回离玩家最远的一次尝试。
    /// </summary>
    public static Vector2 PickLanding(Vector2? preferred)
    {
        DropInSettings s = Settings;
        Rect area = SpawnArea();
        Transform p = TargetService.PlayerTransform;
        float minD = Mathf.Max(0f, s.minPlayerDistance);

        if (preferred.HasValue)
        {
            Vector2 v = Clamp(preferred.Value, area);
            if (p == null || minD <= 0f) return v;
            Vector2 pp = p.position;
            Vector2 away = v - pp;
            if (away.magnitude >= minD) return v;
            if (away.sqrMagnitude < 1e-4f) away = Random.insideUnitCircle.normalized;
            Vector2 pushed = Clamp(pp + away.normalized * minD, area);
            if ((pushed - pp).magnitude >= minD * 0.95f) return pushed;
        }

        Vector2 best = Clamp(area.center, area);
        float bestD = -1f;
        int tries = Mathf.Max(1, s.landingTries);
        for (int i = 0; i < tries; i++)
        {
            Vector2 c = new Vector2(Random.Range(area.xMin, area.xMax), Random.Range(area.yMin, area.yMax));
            float d = p != null ? Vector2.Distance(c, p.position) : float.PositiveInfinity;
            if (d >= minD) return c;
            if (d > bestD) { bestD = d; best = c; }
        }
        return best;
    }

    static Vector2 Clamp(Vector2 v, Rect r)
    {
        return new Vector2(Mathf.Clamp(v.x, r.xMin, r.xMax), Mathf.Clamp(v.y, r.yMin, r.yMax));
    }

    // ---------------- 单个敌人的降落过程 ----------------

    BasicEnemy enemy;
    DropInSettings cfg;
    Vector2 land;
    Vector3 baseScale;
    float timer;
    float size = 1f;
    bool running;
    readonly List<Collider2D> disabledColliders = new List<Collider2D>();
    DropShadowFx shadow;

    // 淡入：记下每个渲染器原来的颜色，按进度乘透明度；结束 / 被移除时还原
    readonly List<SpriteRenderer> fadeSprites = new List<SpriteRenderer>();
    readonly List<Color> fadeSpriteColors = new List<Color>();
    readonly List<LineRenderer> fadeLines = new List<LineRenderer>();
    readonly List<Color> fadeLineStart = new List<Color>();
    readonly List<Color> fadeLineEnd = new List<Color>();

    bool Fading { get { return cfg != null && cfg.style == DropInStyle.FadeScale; } }

    float Total { get { return Mathf.Max(0.05f, Fading ? cfg.appearDuration : cfg.shadowDuration); } }

    void Init(BasicEnemy be, Vector2 landing, DropInSettings settings)
    {
        enemy = be;
        cfg = settings;
        land = landing;
        timer = 0f;
        running = true;
        baseScale = transform.localScale;
        size = EstimateSize();

        // 关掉碰撞体（含子物体，例如 Dog 的感应器）和敌人脚本
        disabledColliders.Clear();
        foreach (Collider2D c in GetComponentsInChildren<Collider2D>(true))
        {
            if (c != null && c.enabled)
            {
                c.enabled = false;
                disabledColliders.Add(c);
            }
        }
        be.IsDropping = true;
        be.enabled = false; // OnDisable：从 TargetService 注销；Start 推迟到落地时

        float startHeight = Fading ? 0f : Mathf.Max(0f, cfg.fallHeight);
        transform.position = new Vector3(land.x, land.y + startHeight, transform.position.z);

        if (Fading) CaptureFade();
        if (!Fading || cfg.appearShadow)
        {
            shadow = DropShadowFx.Get(land);
            if (shadow != null) shadow.Setup(cfg, size, Fading ? cfg.appearShadowAlpha : 1f);
        }
        UpdateVisual();
    }

    float EstimateSize()
    {
        float s = 0f;
        foreach (SpriteRenderer sr in GetComponentsInChildren<SpriteRenderer>())
        {
            if (sr == null || !sr.enabled || sr.sprite == null) continue;
            Vector3 e = sr.bounds.extents;
            s = Mathf.Max(s, Mathf.Max(e.x, e.y) * 2f);
        }
        return s > 0.01f ? Mathf.Clamp(s, 0.4f, 3f) : 1f;
    }

    void Update()
    {
        if (!running) return;
        if (enemy == null) { Destroy(this); return; }
        timer += Time.deltaTime; // 暂停 / 选卡时停住
        UpdateVisual();
        if (timer >= Total) Land();
    }

    void UpdateVisual()
    {
        float total = Total;
        float k = Mathf.Clamp01(timer / total);
        if (shadow != null) shadow.SetProgress(k);

        if (Fading)
        {
            // 原地：缩放先快后慢（ease-out），透明度在 appearFadePortion 内从 0 到 1
            float ease = 1f - (1f - k) * (1f - k);
            transform.position = new Vector3(land.x, land.y, transform.position.z);
            transform.localScale = baseScale * Mathf.Lerp(Mathf.Max(0.1f, cfg.appearStartScale), 1f, ease);
            ApplyFade(Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / Mathf.Max(0.05f, cfg.appearFadePortion))));
            return;
        }

        float fall = Mathf.Clamp(cfg.fallDuration, 0.01f, total);
        float f = Mathf.Clamp01((timer - (total - fall)) / fall);
        float e = f * f; // 加速下落
        float h = Mathf.Max(0f, cfg.fallHeight) * (1f - e);
        transform.position = new Vector3(land.x, land.y + h, transform.position.z);
        float sc = Mathf.Lerp(Mathf.Max(0.1f, cfg.fallStartScale), 1f, e);
        transform.localScale = baseScale * sc;
    }

    void Land()
    {
        running = false;
        transform.position = new Vector3(land.x, land.y, transform.position.z);
        transform.localScale = baseScale;
        RestoreFade();

        foreach (Collider2D c in disabledColliders)
            if (c != null) c.enabled = true;
        disabledColliders.Clear();

        if (enemy != null)
        {
            enemy.enabled = true;     // OnEnable：重新注册到 TargetService；第一次启用时跑 Start
            enemy.FinishDropIn();     // 从落点开始正常行动
        }

        if (shadow != null)
        {
            shadow.Land();
            shadow = null;
        }
        CombatEvents.RaiseEnemyLanded(transform.position); // T16 音效

        // 落地震屏：多个敌人同时落地只震一次
        if (cfg.shakeAmplitude > 0f && Time.time - lastShakeTime >= Mathf.Max(0f, cfg.shakeCooldown))
        {
            lastShakeTime = Time.time;
            InkSystem ink = InkSystem.Instance;
            InkCameraShake shake = ink != null ? ink.GetComponent<InkCameraShake>() : null;
            if (shake != null) shake.Shake(cfg.shakeAmplitude, cfg.shakeDuration);
        }

        Destroy(this);
    }

    // ---------------- 淡入 ----------------

    void CaptureFade()
    {
        fadeSprites.Clear();
        fadeSpriteColors.Clear();
        fadeLines.Clear();
        fadeLineStart.Clear();
        fadeLineEnd.Clear();
        foreach (SpriteRenderer sr in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (sr == null) continue;
            fadeSprites.Add(sr);
            fadeSpriteColors.Add(sr.color);
        }
        foreach (LineRenderer lr in GetComponentsInChildren<LineRenderer>(true))
        {
            if (lr == null) continue;
            fadeLines.Add(lr);
            fadeLineStart.Add(lr.startColor);
            fadeLineEnd.Add(lr.endColor);
        }
    }

    void ApplyFade(float a)
    {
        for (int i = 0; i < fadeSprites.Count; i++)
        {
            SpriteRenderer sr = fadeSprites[i];
            if (sr == null) continue;
            Color c = fadeSpriteColors[i];
            c.a *= a;
            sr.color = c;
        }
        for (int i = 0; i < fadeLines.Count; i++)
        {
            LineRenderer lr = fadeLines[i];
            if (lr == null) continue;
            Color s = fadeLineStart[i], e = fadeLineEnd[i];
            s.a *= a;
            e.a *= a;
            lr.startColor = s;
            lr.endColor = e;
        }
    }

    /// <summary>还原所有渲染器原来的颜色（落地、或降落中途组件被移除时）。只还原一次。</summary>
    void RestoreFade()
    {
        if (fadeSprites.Count == 0 && fadeLines.Count == 0) return;
        ApplyFade(1f);
        fadeSprites.Clear();
        fadeSpriteColors.Clear();
        fadeLines.Clear();
        fadeLineStart.Clear();
        fadeLineEnd.Clear();
    }

    void OnDestroy()
    {
        // 只移除了这个组件（敌人还在）：颜色恢复，不留半透明
        if (running && enemy != null) RestoreFade();
        // 降落途中被清场（翻页、玩家死亡）：阴影也收掉
        if (shadow != null)
        {
            shadow.Cancel();
            shadow = null;
        }
    }

    // ---------------- 阴影 / 落地灰的池化模板 ----------------

    static GameObject shadowTemplate;

    internal static GameObject ShadowTemplate
    {
        get
        {
            if (shadowTemplate == null)
            {
                // 模板放在未激活的父物体下（自己保持激活，复制出来的实例是激活的；模板本身不跑 Awake）
                GameObject holder = new GameObject("[DropInTemplates]");
                holder.SetActive(false);
                shadowTemplate = new GameObject("DropShadow");
                shadowTemplate.transform.SetParent(holder.transform, false);
                shadowTemplate.AddComponent<DropShadowFx>();
            }
            return shadowTemplate;
        }
    }
}
