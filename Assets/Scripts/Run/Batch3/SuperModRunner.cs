using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 超级模组（第三批）的运行时效果。由 RunManager 在 Awake 时挂到自己身上，读 RunStats 的开关。
///   Doodle Master：敌方子弹飞行 doodleMasterDelay 秒后变成友方（BasicBullet.TurnFriendly），追踪最近的原阵营敌人；
///                  代价：刷怪间隔 × doodleMasterSpawnIntervalMult（GameController.ModSpawnIntervalMultiplier）。
///   One-Stroke Art：画圈成功后在原地留下持续 zoneDuration 秒的区域（LoopZone），进入的敌人倒戈（EnemyFaction）。
///   Ruler &amp; Compass：玩家这一笔结束（松开画线键或墨水耗尽）时拉直成线段（InkStroke.Straighten）；
///                  被直线反弹（含荧光笔滑出）的子弹伤害 × straightDamageMult，每颗只翻倍一次。
///   Carbon Copy：生成镜像分身（CarbonCopyClone），分身复制玩家正在画的线（左右镜像）；敌方子弹按种子瞄准两者之一。
///                分身被击中后消失 cloneRespawnTime 秒。
/// Passed Note Network 的效果在 ThemeMods 里（和老师巡视在一起）。
/// </summary>
public class SuperModRunner : MonoBehaviour
{
    [Header("Doodle Master")]
    [Tooltip("敌方子弹飞行多少秒后变成友方")]
    public float doodleMasterDelay = 1f;
    [Tooltip("变成友方后是否追踪最近的敌人")]
    public bool doodleMasterHoming = true;
    [Tooltip("刷怪间隔倍率（代价：0.75 = 间隔缩短 25%）")]
    public float doodleMasterSpawnIntervalMult = 0.75f;
    [Tooltip("友方子弹的染色")]
    public Color friendlyBulletTint = new Color(0.9f, 0.12f, 0.16f, 1f);

    [Header("One-Stroke Art")]
    [Tooltip("倒戈区域持续时间（秒）")]
    public float zoneDuration = 5f;
    [Tooltip("区域让敌人倒戈的时长（秒）；敌人留在区域里会一直刷新")]
    public float zoneFlipDuration = 4f;
    [Tooltip("区域检测敌人的间隔（秒）")]
    public float zoneCheckInterval = 0.2f;
    [Tooltip("同时存在的区域上限，超出时最早的先消失")]
    public int maxZones = 4;
    [Tooltip("区域填充色（半透明）")]
    public Color zoneFillColor = new Color(0.9f, 0.12f, 0.16f, 0.12f);
    [Tooltip("区域轮廓线宽倍率（相对 InkSystem.lineWidth）")]
    public float zoneOutlineWidthMult = 1.4f;

    [Header("Ruler & Compass")]
    [Tooltip("直线反弹的子弹伤害倍率")]
    public int straightDamageMult = 2;
    [Tooltip("判定\"被直线反弹\"的距离：子弹离直线笔画这么近（再加碰撞半径）算是直线反弹的")]
    public float straightHitRadius = 0.35f;

    [Header("Carbon Copy")]
    [Tooltip("分身被击中后消失的时间（秒）")]
    public float cloneRespawnTime = 5f;
    [Tooltip("分身的染色和透明度")]
    public Color cloneTint = new Color(0.55f, 0.7f, 1f, 0.6f);
    [Tooltip("分身受击半径相对飞船贴图的比例")]
    public float cloneHitRadiusScale = 0.35f;
    [Tooltip("true：以开局时镜头中心的 x 为镜像轴；false：用 mirrorAxisX")]
    public bool mirrorAroundCamera = true;
    public float mirrorAxisX = 0f;

    RunManager run;
    readonly List<BasicBullet> bullets = new List<BasicBullet>();
    readonly List<LoopZone> zones = new List<LoopZone>();
    readonly HashSet<BasicBullet> doubled = new HashSet<BasicBullet>();
    readonly List<Vector2> straightA = new List<Vector2>();
    readonly List<Vector2> straightB = new List<Vector2>();
    float pruneTimer;

    // 玩家正在画的这一笔（ReferenceEquals 比较：画圈销毁的笔画在本帧末尾才真正销毁）
    InkStroke trackedStroke;

    // Carbon Copy
    CarbonCopyClone clone;
    float cloneRespawnAt = -1f;
    bool axisReady;
    InkStroke mirrorSource;
    InkStroke mirror;

    RunStats Stats { get { return run != null ? run.Stats : null; } }

    /// <summary>当前的分身（没有或已消失时为 null）。</summary>
    public CarbonCopyClone Clone { get { return clone != null && clone.gameObject.activeSelf ? clone : null; } }

    void Awake()
    {
        run = GetComponent<RunManager>();
        CombatEvents.OnLoopClosed += HandleLoopClosed;
        CombatEvents.OnBulletReflected += HandleBulletReflected;
    }

    void OnDestroy()
    {
        CombatEvents.OnLoopClosed -= HandleLoopClosed;
        CombatEvents.OnBulletReflected -= HandleBulletReflected;
        TargetService.SetAltAimTarget(null);
        if (clone != null) Destroy(clone.gameObject);
    }

    void Update()
    {
        RunStats s = Stats;
        if (s == null) return;

        ApplySpawnInterval(s);
        if (s.doodleMaster && Time.timeScale > 0f) ConvertBullets();

        pruneTimer += Time.unscaledDeltaTime;
        if (pruneTimer > 5f)
        {
            pruneTimer = 0f;
            doubled.RemoveWhere(b => b == null);
        }
    }

    // 放在 LateUpdate：InkSystem 本帧已经结束/延长了笔画，分身也跟着玩家本帧的位置
    void LateUpdate()
    {
        RunStats s = Stats;
        if (s == null) return;
        UpdateClone(s);
        UpdateStrokes(s);
    }

    // ---------------- Doodle Master ----------------

    void ApplySpawnInterval(RunStats s)
    {
        GameController gc = TargetService.GameController;
        if (gc == null) return;
        float want = s.doodleMaster ? Mathf.Max(0.05f, doodleMasterSpawnIntervalMult) : 1f;
        if (Mathf.Abs(gc.ModSpawnIntervalMultiplier - want) > 1e-4f)
            gc.ModSpawnIntervalMultiplier = want;
    }

    void ConvertBullets()
    {
        BasicBullet.CopyActive(bullets);
        foreach (BasicBullet b in bullets)
        {
            if (b == null || b.IsAllyBullet || b.Age < doodleMasterDelay) continue;
            b.TurnFriendly(doodleMasterHoming, friendlyBulletTint);
        }
        bullets.Clear();
    }

    // ---------------- One-Stroke Art ----------------

    void HandleLoopClosed(List<Vector2> poly, List<BasicEnemy> inside)
    {
        RunStats s = Stats;
        if (s == null || !s.oneStrokeArt || poly == null || poly.Count < 3) return;
        InkSystem ink = InkSystem.Instance;
        if (ink == null) return;

        zones.RemoveAll(z => z == null);
        while (zones.Count >= Mathf.Max(1, maxZones))
        {
            if (zones[0] != null) Destroy(zones[0].gameObject);
            zones.RemoveAt(0);
        }

        Color outline = ink.inkColor;
        PenStyle st = ink.Pens != null ? ink.Pens.Style(ink.CurrentPen) : null;
        if (st != null && ink.CurrentPen != PenType.Pencil) outline = st.color;

        LoopZone zone = LoopZone.Create(ink, poly, outline, zoneFillColor, ink.lineWidth * zoneOutlineWidthMult,
                                        zoneDuration, zoneFlipDuration, zoneCheckInterval);
        if (zone != null) zones.Add(zone);
    }

    // ---------------- Ruler & Compass ----------------

    void HandleBulletReflected(BasicBullet bullet, bool first)
    {
        RunStats s = Stats;
        if (s == null || !s.rulerCompass || bullet == null || doubled.Contains(bullet)) return;
        if (!NearStraightStroke(bullet.transform.position)) return;
        doubled.Add(bullet);
        bullet.damage *= Mathf.Max(1, straightDamageMult);
    }

    bool NearStraightStroke(Vector2 p)
    {
        InkSystem ink = InkSystem.Instance;
        if (ink == null) return false;
        Transform root = ink.transform;
        for (int i = 0; i < root.childCount; i++)
        {
            InkStroke st = root.GetChild(i).GetComponent<InkStroke>();
            if (st == null || !st.IsStraight || !st.IsSolid) continue;
            List<Vector2> pts = st.Points;
            float t;
            Vector2 c = InkGeometry.ClosestPointOnSegment(p, pts[0], pts[pts.Count - 1], out t);
            EdgeCollider2D edge = st.GetComponent<EdgeCollider2D>();
            float r = straightHitRadius + (edge != null ? edge.edgeRadius : 0f);
            if ((p - c).sqrMagnitude <= r * r) return true;
        }
        return false;
    }

    // ---------------- 笔画跟踪（Ruler & Compass 拉直 + Carbon Copy 复制） ----------------

    void UpdateStrokes(RunStats s)
    {
        InkSystem ink = InkSystem.Instance;
        InkStroke cur = ink != null && ink.inkEnabled ? ink.CurrentStroke : null;

        if (!ReferenceEquals(trackedStroke, cur))
        {
            // 上一笔结束：松开画线键 / 墨水耗尽时已 Finish；画圈时被销毁（IsFinished = false），不拉直
            InkStroke ended = trackedStroke;
            if (ended != null && ended.IsFinished && s.rulerCompass)
                ended.Straighten(ink != null ? ink.pointSpacing : 0.2f);
            if (ReferenceEquals(mirrorSource, ended)) FinishMirror(ink, ended);
            trackedStroke = cur;
        }

        // Carbon Copy：分身在场时复制正在画的这一笔
        bool copying = s.carbonCopy && Clone != null && cur != null;
        if (copying)
        {
            if (!ReferenceEquals(mirrorSource, cur))
            {
                FinishMirror(ink, null);
                mirrorSource = cur;
                mirror = InkStroke.Create(ink, MirrorPoint(cur.Points[0]));
            }
            SyncMirror(cur);
        }
        else if (mirrorSource != null && ReferenceEquals(mirrorSource, cur))
        {
            // 分身在画的过程中被击中：分身的这一笔就此结束
            FinishMirror(ink, null);
        }
    }

    void SyncMirror(InkStroke src)
    {
        if (mirror == null) return; // 被擦掉/翻页清掉：等下一笔
        List<Vector2> pts = src.Points;
        for (int i = mirror.Count; i < pts.Count; i++)
            mirror.AddPoint(MirrorPoint(pts[i]), src.WidthAt(i));
        Transform p = TargetService.PlayerTransform;
        if (p != null) mirror.SetTip(MirrorPoint(p.position));
    }

    /// <summary>结束分身的这一笔：源笔画还在时补齐点，源笔画被拉直时一起拉直，然后按同样的留存时间 Finish。</summary>
    void FinishMirror(InkSystem ink, InkStroke src)
    {
        InkStroke m = mirror;
        mirror = null;
        mirrorSource = null;
        if (m == null) return;
        if (src != null && src.IsFinished && !src.IsStraight) SyncMirror2(m, src);
        if (src != null && src.IsStraight) m.Straighten(ink != null ? ink.pointSpacing : 0.2f);
        float life = ink != null ? ink.strokeLifetime : 4f;
        PenStyle st = m.Style;
        if (st != null) life *= Mathf.Max(0.1f, st.lifetimeMult);
        m.Finish(life, ink != null ? ink.fadeDuration : 1f);
    }

    void SyncMirror2(InkStroke m, InkStroke src)
    {
        List<Vector2> pts = src.Points;
        for (int i = m.Count; i < pts.Count; i++)
            m.AddPoint(MirrorPoint(pts[i]), src.WidthAt(i));
    }

    // ---------------- Carbon Copy ----------------

    float AxisX()
    {
        if (!axisReady && mirrorAroundCamera)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                mirrorAxisX = cam.transform.position.x;
                axisReady = true;
            }
        }
        return mirrorAxisX;
    }

    public Vector2 MirrorPoint(Vector2 p)
    {
        return new Vector2(2f * AxisX() - p.x, p.y);
    }

    void UpdateClone(RunStats s)
    {
        Transform player = TargetService.PlayerTransform;
        if (!s.carbonCopy || player == null)
        {
            if (clone != null) Destroy(clone.gameObject);
            clone = null;
            TargetService.SetAltAimTarget(null);
            return;
        }

        if (clone == null)
        {
            clone = CarbonCopyClone.Create(this, player, cloneTint, cloneHitRadiusScale);
            if (clone == null) return;
            TargetService.SetAltAimTarget(clone.transform);
            cloneRespawnAt = -1f;
        }

        if (!clone.gameObject.activeSelf)
        {
            if (cloneRespawnAt >= 0f && Time.time >= cloneRespawnAt)
            {
                cloneRespawnAt = -1f;
                clone.gameObject.SetActive(true);
            }
            else return;
        }
        clone.Follow(player, this);
    }

    /// <summary>分身被敌方子弹击中：消失 cloneRespawnTime 秒（期间不复制线，子弹改追玩家）。</summary>
    public void OnCloneHit()
    {
        if (clone == null) return;
        clone.gameObject.SetActive(false);
        cloneRespawnAt = Time.time + Mathf.Max(0f, cloneRespawnTime);
    }
}
