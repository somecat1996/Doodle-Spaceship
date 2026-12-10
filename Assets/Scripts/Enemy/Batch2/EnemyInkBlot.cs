using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 墨渍 Ink Blot：一团慢慢追玩家（有诱饵时追诱饵）的墨水，没有子弹，靠接触造成 damage 点伤害。
///  - 被子弹击中：大墨渍分裂成 splitCount 个小墨渍（小的不再分裂，生命 smallHealth）；
///    吸过墨线、体型变大的墨渍先"吃掉"子弹并缩小一级，缩回原尺寸后才分裂/受伤 —— 所以变大的墨渍能当盾牌。
///  - 碰到墨线：吸收那一笔（整笔擦掉），体型变大 growPerStroke，最多 maxGrowth 倍。
///  - 画圈、激光、Dog 冲撞走 Hurt，直接扣血，不分裂。
///  - 倒戈：改为追最近的原阵营敌人，撞上去造成 allyRamDamage 点伤害（自己也受 1 点），不再吸墨线。
/// 由 Batch2Enemies 用代码生成，不需要预制体。
/// </summary>
public class EnemyInkBlot : BasicEnemy
{
    [Header("移动")]
    [Tooltip("追击速度（世界单位/秒）")]
    public float chaseSpeed = 1.4f;
    [Tooltip("小墨渍的追击速度")]
    public float smallChaseSpeed = 2f;
    [Tooltip("碰到玩家后反弹后退的时间（秒），避免贴着玩家")]
    public float recoilTime = 0.6f;
    [Tooltip("后退速度倍率（相对追击速度）")]
    public float recoilSpeedMultiplier = 1.8f;

    [Header("分裂")]
    [Tooltip("是否是分裂出的小墨渍（不再分裂）")]
    public bool isSmall = false;
    [Tooltip("大墨渍被子弹打中时分裂的数量")]
    public int splitCount = 2;
    [Tooltip("小墨渍的体型倍率")]
    public float smallScale = 0.6f;
    [Tooltip("小墨渍的生命")]
    public int smallHealth = 1;
    [Tooltip("分裂时小墨渍弹开的距离（世界单位）")]
    public float splitSpread = 0.6f;
    [Tooltip("小墨渍刚分裂出来时不吃子弹的时间（秒），避免被打中母体的同一颗子弹立刻打死")]
    public float splitBulletGrace = 0.2f;

    [Header("吸墨线")]
    [Tooltip("每吸收一笔墨线体型增加多少（倍率）")]
    public float growPerStroke = 0.15f;
    [Tooltip("最大体型倍率（相对原尺寸）")]
    public float maxGrowth = 1.5f;
    [Tooltip("体型变化的平滑速度（倍率/秒）")]
    public float growLerpSpeed = 3f;
    [Tooltip("两次吸墨线之间的最短间隔（秒）")]
    public float absorbCooldown = 0.3f;
    [Tooltip("吸墨线的判定距离：碰撞半径之外再加多少（世界单位）")]
    public float absorbMargin = 0.04f;
    [Tooltip("被吸走的墨线残影颜色")]
    public Color absorbFxColor = new Color(0.07f, 0.09f, 0.26f, 0.7f);
    [Tooltip("残影持续时间（秒）")]
    public float absorbFxDuration = 0.3f;

    [Header("倒戈")]
    [Tooltip("倒戈后撞敌人造成的伤害")]
    public int allyRamDamage = 2;
    [Tooltip("倒戈后撞敌人的冷却（秒）")]
    public float allyRamCooldown = 0.5f;

    [Header("表现")]
    [Tooltip("受击闪烁颜色")]
    public Color hitFlashColor = new Color(0.45f, 0.55f, 1f, 1f);
    [Tooltip("闪烁时长（秒）")]
    public float flashTime = 0.12f;
    [Tooltip("呼吸起伏幅度")]
    public float wobbleAmount = 0.06f;

    float growth = 1f;          // 当前目标体型倍率（1 ~ maxGrowth）
    float shownGrowth = 1f;     // 平滑后的显示倍率
    float absorbTimer;
    float recoilTimer;
    float ramTimer;
    float bulletGrace;
    float flashTimer;
    float wobblePhase;
    Transform spriteRoot;
    SpriteRenderer sr;
    CircleCollider2D body;

    /// <summary>当前体型倍率（1 = 原尺寸）。</summary>
    public float Growth { get { return growth; } }

    void Awake()
    {
        body = GetComponent<CircleCollider2D>();
        sr = GetComponentInChildren<SpriteRenderer>();
        spriteRoot = sr != null ? sr.transform : null;
        wobblePhase = Random.value * 10f;
        if (isSmall) health = Mathf.Max(1, smallHealth);
        ApplyScale();
    }

    protected override void Update()
    {
        if (player == null)
        {
            Die(false);
            return;
        }
        if (!activated) return;

        float dt = Time.deltaTime;
        if (absorbTimer > 0f) absorbTimer -= dt;
        if (recoilTimer > 0f) recoilTimer -= dt;
        if (ramTimer > 0f) ramTimer -= dt;
        if (bulletGrace > 0f) bulletGrace -= dt;

        Move();
        if (!IsAlly) TryAbsorbInk();
        UpdateVisual(dt);
    }

    protected override void Move()
    {
        // 入场：先飞到就位点（分裂出的小墨渍也用这一段"弹开"）
        if (!inPosition)
        {
            transform.position += direction * speed * Time.deltaTime;
            if ((transform.position - endPosition).magnitude <= 0.1f || EnteredPlayArea())
                inPosition = true;
            CheckRange();
            return;
        }

        Transform target = FacingTarget(); // 诱饵 > 玩家；倒戈时为最近的原阵营敌人
        if (target != null)
        {
            Vector3 to = target.position - transform.position;
            to.z = 0f;
            if (to.sqrMagnitude > 1e-6f) direction = to.normalized;
            float v = isSmall ? smallChaseSpeed : chaseSpeed;
            if (recoilTimer > 0f)
                transform.position -= direction * v * recoilSpeedMultiplier * Time.deltaTime;
            else
                transform.position += direction * v * Time.deltaTime;
        }
        CheckRange();
    }

    /// <summary>墨渍很慢，进入游走区域就开始追，不必非要走到就位点。</summary>
    bool EnteredPlayArea()
    {
        return Batch2Enemies.PlayArea().Contains((Vector2)transform.position);
    }

    // ---------------- 吸墨线 ----------------

    float WorldRadius()
    {
        if (body == null) return 0.3f;
        return body.radius * Mathf.Abs(transform.lossyScale.x);
    }

    void TryAbsorbInk()
    {
        if (absorbTimer > 0f || !Batch2Enemies.InkActive) return;
        List<InkStroke> near = Batch2Enemies.StrokesNear(transform.position, WorldRadius() + absorbMargin);
        if (near.Count == 0) return;

        InkStroke s = near[0];
        Batch2Enemies.EraseStroke(s, absorbFxColor, absorbFxDuration);
        growth = Mathf.Min(Mathf.Max(1f, maxGrowth), growth + growPerStroke);
        absorbTimer = absorbCooldown;
    }

    // ---------------- 受击 ----------------

    void OnTriggerEnter2D(Collider2D collision)
    {
        if (CombatRules.IgnoreHitOn(this, collision)) return; // 倒戈中不吃倒戈子弹、不因碰玩家受伤
        if (health <= 0) return;

        if (collision.CompareTag("Bullet"))
        {
            BasicBullet b = collision.GetComponentInParent<BasicBullet>();
            if (b == null) return;
            if (b.IsAllyBullet && IsAlly) return;
            if (bulletGrace > 0f) return;
            OnBulletHit(collision);
        }
        else if (collision.CompareTag("Player"))
        {
            // 和其他敌人一样：撞到玩家自己也受伤（玩家那边由 PlayerCollider 扣血），然后后退一下
            recoilTimer = recoilTime;
            Damage d = collision.GetComponentInParent<Damage>();
            int dmg = d != null ? d.Damage() : 1;
            AddMoneyOnHit();
            Flash();
            Hurt(dmg);
        }
        else if (IsAlly && ramTimer <= 0f && collision.CompareTag("Enemy"))
        {
            // 倒戈：撞 Boss 本体 / 部位（统一伤害入口，来源 Ram）
            IBossTarget boss = BossDamage.FindTarget(collision);
            if (boss != null)
            {
                ramTimer = allyRamCooldown;
                recoilTimer = recoilTime * 0.5f;
                int applied = boss.TakeBossHit(new BossHitInfo(allyRamDamage, BossDamageSource.Ram, gameObject, direction, transform.position));
                CombatEvents.RaiseAllyDamage(gameObject, (boss as Component) != null ? ((Component)boss).gameObject : null, applied, true);
                Flash();
                Hurt(1);
                return;
            }
            // 倒戈：撞原阵营敌人
            BasicEnemy other = collision.GetComponentInParent<BasicEnemy>();
            if (other == null || other == this || other.IsAlly || other.health <= 0) return;
            ramTimer = allyRamCooldown;
            recoilTimer = recoilTime * 0.5f;
            int otherMoney = other.money;
            other.HurtByAlly(allyRamDamage, gameObject);
            GameController gc = TargetService.GameController;
            if (gc != null) gc.AddMoney(otherMoney);
            Flash();
            Hurt(1);
        }
    }

    void OnBulletHit(Collider2D collision)
    {
        AddMoneyOnHit();
        Flash();

        // 变大的墨渍：先把子弹"吸"进去，缩小一级（子弹碰到 Enemy 会自己消失）
        if (growth > 1.001f)
        {
            growth = Mathf.Max(1f, growth - growPerStroke);
            return;
        }

        if (!isSmall)
        {
            // 被倒戈子弹打到分裂也算倒戈击杀（统计）
            BasicBullet ab = collision.GetComponentInParent<BasicBullet>();
            bool byAlly = ab != null && ab.IsAllyBullet;
            if (byAlly) MarkAllyHit(ab.Shooter);
            Split();
            if (byAlly) ClearAllyHit();
            return;
        }

        Damage d = collision.GetComponentInParent<Damage>();
        int dmg = (d != null ? d.Damage() : 1) + CombatRules.BulletBonusVsEnemy(collision);
        HurtFrom(dmg, collision);
    }

    void AddMoneyOnHit()
    {
        GameController gc = TargetService.GameController;
        if (gc != null) gc.AddMoney(money);
    }

    /// <summary>分裂成 splitCount 个小墨渍（继承阵营），自己按"被击杀"处理（掉铅笔屑、发 CombatEvents）。</summary>
    void Split()
    {
        int n = Mathf.Max(0, splitCount);
        float baseAngle = Random.value * 360f;
        EnemyFaction faction = GetComponent<EnemyFaction>();
        float allyRemaining = IsAlly && faction != null ? faction.Remaining : 0f;

        for (int i = 0; i < n; i++)
        {
            float a = (baseAngle + i * 360f / Mathf.Max(1, n)) * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
            GameObject go = Instantiate(gameObject, transform.position, Quaternion.identity);
            go.name = Batch2Enemies.InkBlotName + "Small";
            EnemyInkBlot child = go.GetComponent<EnemyInkBlot>();
            if (child == null) continue;
            child.MakeSmall();
            child.SetPosition(transform.position + dir * splitSpread);
            // Instantiate 会把 EnemyFaction 组件也复制过去，但它的运行时状态不会复制：按父体剩余时间重新倒戈
            // （复用复制来的组件；父体不是倒戈状态时，复制来的组件下一帧会自行 End 并停用）
            if (allyRemaining > 0f)
            {
                faction.RestoreOriginalColorsOn(go); // 先还原复制来的倒戈色，让小墨渍记下真正的原色（倒戈结束时还原得对）
                EnemyFaction.Flip(child, allyRemaining, true);
            }
        }
        Die(true);
    }

    /// <summary>把（刚复制出来的）墨渍变成小墨渍：生命 smallHealth、体型 smallScale、不再分裂，吸过的墨水清零。</summary>
    void MakeSmall()
    {
        isSmall = true;
        health = Mathf.Max(1, smallHealth);
        growth = 1f;
        shownGrowth = 1f;
        bulletGrace = splitBulletGrace;
        speed = Mathf.Max(1, speed);
        // 复制体会带着父体当时的颜色（可能是闪烁色或倒戈红），恢复成白色
        if (sr != null) sr.color = Color.white;
        ApplyScale();
    }

    void Flash()
    {
        flashTimer = flashTime;
    }

    // ---------------- 表现 ----------------

    void UpdateVisual(float dt)
    {
        shownGrowth = Mathf.MoveTowards(shownGrowth, growth, growLerpSpeed * dt);
        ApplyScale();

        if (spriteRoot != null)
        {
            float w = 1f + wobbleAmount * Mathf.Sin(Time.time * 5f + wobblePhase);
            float h = 1f + wobbleAmount * Mathf.Sin(Time.time * 5f + wobblePhase + 1.6f);
            spriteRoot.localScale = new Vector3(w, h, 1f);
        }

        // 倒戈时颜色由 EnemyFaction 在 LateUpdate 里接管
        if (sr != null && !IsAlly)
        {
            if (flashTimer > 0f)
            {
                flashTimer -= dt;
                sr.color = Color.Lerp(Color.white, hitFlashColor, Mathf.Clamp01(flashTimer / Mathf.Max(0.01f, flashTime)));
            }
            else if (sr.color != Color.white)
            {
                sr.color = Color.white;
            }
        }
    }

    void ApplyScale()
    {
        float s = (isSmall ? smallScale : 1f) * shownGrowth;
        transform.localScale = new Vector3(s, s, 1f);
    }
}
