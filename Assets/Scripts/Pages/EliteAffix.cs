using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

/// <summary>精英词缀种类。</summary>
public enum EliteAffixType { None, Bold, Sketchy, Layered, Crayon }

/// <summary>
/// 精英词缀（由 EnemyPageScaling 在敌人生成时挂上）。只改数值、加"画法"表现，不改敌人的行为逻辑：
///  Bold    ：线条加粗（深色描边），生命 +boldHealthBonus（默认 +1）
///  Sketchy ：线条抖动（两道抖动的草稿线），移动和射击速度 ×sketchySpeedMultiplier（默认 1.3）
///  Layered ：错位叠影；死亡时分裂成 2 个小一号的同类（生命 1），由 EnemyPageScaling 处理
///  Crayon  ：蜡笔色描边；子弹绕开它（靠近的子弹被推开，并忽略与它的碰撞，不会被诱导去打它）
///
/// 复制体（墨渍分裂、Layered 分裂时 Instantiate 场上的敌人）会把这个组件和叠影子物体一起复制过来：
/// Awake 里发现自己已经初始化过 → 说明是复制体 → 还原被改的数值、删掉叠影、移除自己。
/// </summary>
public class EliteAffix : MonoBehaviour
{
    [Serializable]
    struct FieldBackup
    {
        public string field;
        public float value;
    }

    // 以下字段都序列化：Instantiate 复制体时会一并复制（子物体引用会映射到复制体里的子物体），用于识别和还原复制体
    [SerializeField] EliteAffixType affix;
    [SerializeField] bool initialized;
    [SerializeField] List<GameObject> ghosts = new List<GameObject>();
    [SerializeField] List<FieldBackup> backups = new List<FieldBackup>();

    BasicEnemy enemy;
    SpriteRenderer mainSr;
    SpriteRenderer[] ghostSrs = new SpriteRenderer[0];
    Vector3[] ghostBase = new Vector3[0];
    float sketchTimer;
    bool stripped;

    // Crayon
    Collider2D[] myColliders = new Collider2D[0];
    readonly HashSet<int> ignoredBullets = new HashSet<int>();
    readonly List<Collider2D> hits = new List<Collider2D>();
    ContactFilter2D filter;

    EnemyPageScaling cfg;

    public EliteAffixType Affix { get { return affix; } }
    /// <summary>有效的精英（复制体被还原后不算）。</summary>
    public bool IsActiveElite { get { return initialized && !stripped && affix != EliteAffixType.None; } }

    /// <summary>某个物体是不是（有效的）精英。</summary>
    public static bool IsElite(GameObject go)
    {
        if (go == null) return false;
        EliteAffix a = go.GetComponent<EliteAffix>();
        return a != null && a.IsActiveElite;
    }

    public static string AffixName(EliteAffixType t)
    {
        switch (t)
        {
            case EliteAffixType.Bold: return "Bold";
            case EliteAffixType.Sketchy: return "Sketchy";
            case EliteAffixType.Layered: return "Layered";
            case EliteAffixType.Crayon: return "Crayon";
            default: return "None";
        }
    }

    // Sketchy：按字段名放大的"速度"类字段、缩短的"间隔"类字段（只改存在的字段；各敌人的逻辑不动）
    static readonly string[] SpeedFields = { "speed", "dashSpeed", "chaseSpeed", "smallChaseSpeed", "wanderSpeed", "turnSpeed" };
    static readonly string[] IntervalFields = { "shootTime", "dashCountdown", "placeInterval" };

    void Awake()
    {
        if (initialized) StripClone();
    }

    /// <summary>给刚生成的敌人加上词缀（只调用一次）。</summary>
    public void Init(EliteAffixType type, EnemyPageScaling settings)
    {
        if (initialized || type == EliteAffixType.None) return;
        cfg = settings;
        affix = type;
        enemy = GetComponent<BasicEnemy>();

        switch (type)
        {
            case EliteAffixType.Bold:
                if (enemy != null) enemy.health += Mathf.Max(0, cfg.boldHealthBonus);
                break;
            case EliteAffixType.Sketchy:
                float m = Mathf.Max(0.01f, cfg.sketchySpeedMultiplier);
                foreach (string f in SpeedFields) ScaleField(f, m, true);
                foreach (string f in IntervalFields) ScaleField(f, 1f / m, false);
                break;
            case EliteAffixType.Crayon:
                SetupCrayon();
                break;
        }
        BuildGhosts();
        initialized = true;
    }

    // ---------------- Sketchy：数值 ----------------

    void ScaleField(string name, float factor, bool roundUp)
    {
        if (enemy == null) return;
        FieldInfo fi = enemy.GetType().GetField(name, BindingFlags.Public | BindingFlags.Instance);
        if (fi == null) return;
        if (fi.FieldType == typeof(int))
        {
            int v = (int)fi.GetValue(enemy);
            backups.Add(new FieldBackup { field = name, value = v });
            float scaled = v * factor;
            fi.SetValue(enemy, Mathf.Max(1, roundUp ? Mathf.CeilToInt(scaled - 1e-4f) : Mathf.RoundToInt(scaled)));
        }
        else if (fi.FieldType == typeof(float))
        {
            float v = (float)fi.GetValue(enemy);
            backups.Add(new FieldBackup { field = name, value = v });
            fi.SetValue(enemy, v * factor);
        }
    }

    void RestoreFields()
    {
        BasicEnemy e = enemy != null ? enemy : GetComponent<BasicEnemy>();
        if (e == null) return;
        foreach (FieldBackup b in backups)
        {
            FieldInfo fi = e.GetType().GetField(b.field, BindingFlags.Public | BindingFlags.Instance);
            if (fi == null) continue;
            if (fi.FieldType == typeof(int)) fi.SetValue(e, Mathf.RoundToInt(b.value));
            else if (fi.FieldType == typeof(float)) fi.SetValue(e, b.value);
        }
        backups.Clear();
    }

    /// <summary>复制体：还原数值、删掉叠影、移除自己（生命由复制方自己设置）。</summary>
    void StripClone()
    {
        stripped = true;
        RestoreFields();
        foreach (GameObject g in ghosts) if (g != null) Destroy(g);
        ghosts.Clear();
        enabled = false;
        Destroy(this);
    }

    // ---------------- 画法表现 ----------------

    void BuildGhosts()
    {
        mainSr = FindMainRenderer();
        if (mainSr == null) return;

        Color ink = cfg.boldOutlineColor;
        switch (affix)
        {
            case EliteAffixType.Bold:
                AddRing(8, cfg.boldOutlineWidth, ink, -1);
                break;
            case EliteAffixType.Sketchy:
                Color sk = new Color(cfg.sketchyColor.r, cfg.sketchyColor.g, cfg.sketchyColor.b, cfg.sketchyColor.a);
                AddGhost(Vector2.zero, sk, -1);
                AddGhost(Vector2.zero, new Color(sk.r, sk.g, sk.b, sk.a * 0.7f), -1);
                break;
            case EliteAffixType.Layered:
                Vector2 step = cfg.layeredOffset;
                AddGhost(step, new Color(cfg.layeredColor.r, cfg.layeredColor.g, cfg.layeredColor.b, cfg.layeredColor.a), -1);
                AddGhost(step * 2f, new Color(cfg.layeredColor.r, cfg.layeredColor.g, cfg.layeredColor.b, cfg.layeredColor.a * 0.55f), -2);
                break;
            case EliteAffixType.Crayon:
                AddRing(8, cfg.crayonOutlineWidth, cfg.crayonColor, -1);
                break;
        }
        CacheGhosts();
    }

    SpriteRenderer FindMainRenderer()
    {
        SpriteRenderer best = null;
        float bestArea = -1f;
        foreach (SpriteRenderer r in GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (r == null || r.sprite == null) continue;
            Vector3 size = r.bounds.size;
            float area = size.x * size.y;
            if (area > bestArea)
            {
                bestArea = area;
                best = r;
            }
        }
        return best;
    }

    void AddRing(int count, float worldRadius, Color color, int orderOffset)
    {
        for (int i = 0; i < count; i++)
        {
            float a = i * Mathf.PI * 2f / count;
            AddGhost(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * worldRadius, color, orderOffset);
        }
    }

    void AddGhost(Vector2 worldOffset, Color color, int orderOffset)
    {
        GameObject g = new GameObject("EliteGhost_" + AffixName(affix));
        g.transform.SetParent(mainSr.transform, false);
        float s = Mathf.Max(1e-4f, Mathf.Abs(mainSr.transform.lossyScale.x));
        g.transform.localPosition = new Vector3(worldOffset.x / s, worldOffset.y / s, 0f);
        SpriteRenderer r = g.AddComponent<SpriteRenderer>();
        r.sprite = mainSr.sprite;
        r.flipX = mainSr.flipX;
        r.flipY = mainSr.flipY;
        r.sharedMaterial = mainSr.sharedMaterial;
        r.sortingLayerID = mainSr.sortingLayerID;
        r.sortingOrder = mainSr.sortingOrder + orderOffset;
        r.color = color;
        ghosts.Add(g);
    }

    void CacheGhosts()
    {
        List<SpriteRenderer> list = new List<SpriteRenderer>();
        List<Vector3> bases = new List<Vector3>();
        foreach (GameObject g in ghosts)
        {
            if (g == null) continue;
            SpriteRenderer r = g.GetComponent<SpriteRenderer>();
            if (r == null) continue;
            list.Add(r);
            bases.Add(g.transform.localPosition);
        }
        ghostSrs = list.ToArray();
        ghostBase = bases.ToArray();
    }

    void LateUpdate()
    {
        if (stripped || mainSr == null) return;
        // 跟随本体当前帧的贴图（动画）
        for (int i = 0; i < ghostSrs.Length; i++)
        {
            SpriteRenderer r = ghostSrs[i];
            if (r == null) continue;
            if (r.sprite != mainSr.sprite) r.sprite = mainSr.sprite;
            r.flipX = mainSr.flipX;
            r.flipY = mainSr.flipY;
            r.enabled = mainSr.enabled;
        }

        if (affix == EliteAffixType.Sketchy && Time.timeScale > 0f)
        {
            // 抖动：每隔一小段时间给两道草稿线换一个随机偏移和角度
            sketchTimer -= Time.deltaTime;
            if (sketchTimer <= 0f)
            {
                sketchTimer = Mathf.Max(0.02f, cfg != null ? cfg.sketchyJitterInterval : 0.07f);
                float amp = cfg != null ? cfg.sketchyJitterAmount : 0.06f;
                float rot = cfg != null ? cfg.sketchyJitterAngle : 6f;
                float s = Mathf.Max(1e-4f, Mathf.Abs(mainSr.transform.lossyScale.x));
                for (int i = 0; i < ghostSrs.Length; i++)
                {
                    if (ghostSrs[i] == null) continue;
                    Vector2 o = UnityEngine.Random.insideUnitCircle * amp / s;
                    Transform t = ghostSrs[i].transform;
                    t.localPosition = ghostBase[i] + new Vector3(o.x, o.y, 0f);
                    t.localRotation = Quaternion.Euler(0f, 0f, UnityEngine.Random.Range(-rot, rot));
                }
            }
        }
    }

    // ---------------- Crayon：子弹绕开 ----------------

    void SetupCrayon()
    {
        List<Collider2D> cols = new List<Collider2D>();
        foreach (Collider2D c in GetComponentsInChildren<Collider2D>(true))
            if (c != null) cols.Add(c);
        myColliders = cols.ToArray();
        filter = new ContactFilter2D();
        filter.useTriggers = true;
        filter.useLayerMask = false;
    }

    void FixedUpdate()
    {
        if (stripped || affix != EliteAffixType.Crayon || cfg == null) return;
        hits.Clear();
        Physics2D.OverlapCircle(transform.position, cfg.crayonAvoidRadius, filter, hits);
        Vector2 me = transform.position;
        foreach (Collider2D h in hits)
        {
            if (h == null) continue;
            BasicBullet b = h.GetComponentInParent<BasicBullet>();
            if (b == null || !b.isActiveAndEnabled) continue;
            // 还没激活的子弹（刚出膛、还在发射者体内，tag 不是 Bullet）不处理：它们要靠离开敌人碰撞体的 TriggerExit 激活
            if (!b.gameObject.CompareTag("Bullet")) continue;

            // 忽略和这颗子弹的碰撞（含触发器）：子弹穿过去也不会打中它
            if (ignoredBullets.Add(h.GetInstanceID()))
                foreach (Collider2D mc in myColliders)
                    if (mc != null) Physics2D.IgnoreCollision(h, mc, true);

            // 推开：把速度往远离自己的方向偏，看起来像"绕开"
            Rigidbody2D rb = b.GetComponent<Rigidbody2D>();
            if (rb == null) continue;
            Vector2 v = rb.linearVelocity;
            float speed = v.magnitude;
            if (speed < 1e-3f) continue;
            Vector2 away = (Vector2)b.transform.position - me;
            float dist = away.magnitude;
            if (dist < 1e-3f) continue;
            away /= dist;
            if (Vector2.Dot(v, away) > 0f) continue; // 已经在远离
            float k = (1f - Mathf.Clamp01(dist / cfg.crayonAvoidRadius)) * cfg.crayonPushStrength * Time.fixedDeltaTime;
            Vector2 nv = (v / speed + away * k).normalized * speed;
            rb.linearVelocity = nv;
        }
        if (ignoredBullets.Count > 512) ignoredBullets.Clear(); // 池化子弹会反复出现；忽略关系仍保留在物理系统里
    }
}
