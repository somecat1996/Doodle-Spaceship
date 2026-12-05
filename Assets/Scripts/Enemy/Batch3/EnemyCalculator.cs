using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 计算器怪 Calculator（T13）：在原地附近慢慢晃，每隔 fireInterval 秒按一个数字（1–9 随机）的点阵笔画
/// 发射一整排子弹：子弹排成正立的数字形状、一起平行飞向目标，形状好认，适合引诱 / 反弹。
/// 发射前 windup 秒，屏幕上先显示这个数字的小点阵（预警）。
/// 倒戈：同样的数字弹幕打向最近的原阵营敌人 / Boss 部位。
/// 由 Batch3Enemies 用代码生成，不需要预制体。
/// </summary>
public class EnemyCalculator : Batch3Enemy
{
    [Header("数字弹幕")]
    public GameObject bullet;
    [Tooltip("开火间隔（秒，从上一次发射算起）")]
    public float fireInterval = 4.5f;
    [Tooltip("发射前在屏幕上预览数字的时间（秒），期间停下不动")]
    public float windup = 0.8f;
    [Tooltip("点阵间距（世界单位）")]
    public float cellSpacing = 0.3f;
    [Tooltip("子弹速度倍率（借用的直线弹原速 20）")]
    public float bulletSpeedMult = 0.22f;
    [Tooltip("可能出现的数字")]
    public string digits = "123456789";

    [Header("预览")]
    [Tooltip("预览点的精灵（代码生成）")]
    public Sprite dotSprite;
    [Tooltip("预览点阵在机身屏幕上的间距（本地单位）")]
    public float previewSpacing = 0.055f;
    public Vector2 previewOffset = new Vector2(0f, 0.15f);
    public Color previewColor = new Color(0.08f, 0.08f, 0.1f, 1f);

    // 3 列 × 5 行点阵，从上到下
    static readonly Dictionary<char, string[]> Patterns = new Dictionary<char, string[]>
    {
        { '0', new[] { "111", "101", "101", "101", "111" } },
        { '1', new[] { "010", "110", "010", "010", "111" } },
        { '2', new[] { "111", "001", "111", "100", "111" } },
        { '3', new[] { "111", "001", "111", "001", "111" } },
        { '4', new[] { "101", "101", "111", "001", "001" } },
        { '5', new[] { "111", "100", "111", "001", "111" } },
        { '6', new[] { "111", "100", "111", "101", "111" } },
        { '7', new[] { "111", "001", "010", "010", "010" } },
        { '8', new[] { "111", "101", "111", "101", "111" } },
        { '9', new[] { "111", "101", "111", "001", "111" } },
    };

    float fireTimer;
    float windupTimer = -1f;
    char nextDigit = '7';
    readonly List<SpriteRenderer> preview = new List<SpriteRenderer>();

    /// <summary>最近一次发射的数字（调试 / 图鉴用）。</summary>
    public char LastDigit { get; private set; }

    protected override void Awake()
    {
        base.Awake();
        fireTimer = fireInterval * Random.Range(0.4f, 0.8f);
        BuildPreview();
    }

    protected override void Tick(float dt)
    {
        if (windupTimer >= 0f)
        {
            windupTimer -= dt;
            pauseTimer = Mathf.Max(pauseTimer, 0.05f); // 蓄力时站定
            if (windupTimer < 0f) Fire();
            return;
        }
        if (CombatRules.HoldFire(this)) return; // Passing Notes：巡视期间不蓄力
        fireTimer -= dt;
        if (fireTimer > 0f) return;
        if (AttackTarget() == null) return; // 倒戈且没有敌人：等着
        fireTimer = fireInterval;
        nextDigit = PickDigit();
        windupTimer = Mathf.Max(0.05f, windup);
        ShowPreview(nextDigit);
    }

    char PickDigit()
    {
        string pool = string.IsNullOrEmpty(digits) ? "7" : digits;
        for (int tries = 0; tries < 5; tries++)
        {
            char c = pool[Random.Range(0, pool.Length)];
            if (Patterns.ContainsKey(c) && c != LastDigit) return c;
        }
        return Patterns.ContainsKey(pool[0]) ? pool[0] : '7';
    }

    void Fire()
    {
        HidePreview();
        windupTimer = -1f;
        Transform target = AttackTarget();
        if (target == null) return;
        LastDigit = nextDigit;
        string[] rows;
        if (!Patterns.TryGetValue(nextDigit, out rows)) return;

        Vector2 center = transform.position;
        Vector2 dir = (Vector2)target.position - center;
        if (dir.sqrMagnitude < 1e-6f) dir = Vector2.down;
        dir.Normalize();
        // 编队中心放在机身前方：整个点阵都在自己的碰撞体外面（敌方子弹一激活就会误伤碰到的敌人）
        float sp = Mathf.Max(0.05f, cellSpacing);
        float halfDiag = Mathf.Sqrt(1f + 4f) * sp; // 3×5 点阵的半对角线（列 ±1、行 ±2）
        Vector2 formation = center + dir * (BodyRadius() + halfDiag + 0.15f);
        for (int r = 0; r < rows.Length; r++)
        {
            string row = rows[r];
            for (int c = 0; c < row.Length; c++)
            {
                if (row[c] != '1') continue;
                // 数字保持正立（世界坐标的上下左右），不随发射方向旋转，玩家一眼能认出来
                Vector2 offset = new Vector2((c - 1) * sp, (2 - r) * sp);
                FireStraight(bullet, formation + offset, dir, bulletSpeedMult);
            }
        }
    }

    protected override Vector2 PickWanderPoint(Rect area)
    {
        // 在当前位置附近小范围晃动（计算器不爱走动）
        Vector2 p = (Vector2)transform.position + Random.insideUnitCircle * 1.2f;
        return p;
    }

    protected override float CurrentWanderSpeed { get { return wanderSpeed * 0.6f; } }

    // ---------------- 预览点阵 ----------------

    void BuildPreview()
    {
        if (preview.Count > 0 || sr == null) return;
        for (int r = 0; r < 5; r++)
            for (int c = 0; c < 3; c++)
            {
                GameObject go = new GameObject("Dot" + r + c);
                go.transform.SetParent(sr.transform, false);
                go.transform.localPosition = new Vector3(previewOffset.x + (c - 1) * previewSpacing, previewOffset.y + (2 - r) * previewSpacing * 0.6f, 0f);
                SpriteRenderer d = go.AddComponent<SpriteRenderer>();
                d.sprite = dotSprite;
                d.sortingLayerID = sr.sortingLayerID;
                d.sortingOrder = sr.sortingOrder + 1;
                d.color = previewColor;
                d.enabled = false;
                preview.Add(d);
            }
    }

    void ShowPreview(char digit)
    {
        string[] rows;
        if (!Patterns.TryGetValue(digit, out rows)) return;
        for (int r = 0; r < 5; r++)
            for (int c = 0; c < 3; c++)
            {
                int i = r * 3 + c;
                if (i < preview.Count && preview[i] != null) preview[i].enabled = rows[r][c] == '1';
            }
    }

    void HidePreview()
    {
        for (int i = 0; i < preview.Count; i++)
            if (preview[i] != null) preview[i].enabled = false;
    }

    protected override void UpdateVisual(float dt)
    {
        if (sr == null) return;
        // 蓄力时轻轻抖动
        if (windupTimer >= 0f)
            sr.transform.localPosition = (Vector3)(Random.insideUnitCircle * 0.025f);
        else if (sr.transform.localPosition != Vector3.zero)
            sr.transform.localPosition = Vector3.zero;
    }
}
