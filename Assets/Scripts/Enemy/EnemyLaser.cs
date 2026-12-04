using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 激光敌人：复用三棱镜的蓄力动画。
/// 蓄力开始时显示瞄准线（前段跟踪目标、后段锁定方向），蓄力结束时发射一道短暂的贯穿激光。
/// 激光会伤害玩家，也会误伤路径上的其他敌人；碰到墨线会反射。
/// </summary>
public class EnemyLaser : EnemyPrism
{
    [Header("激光")]
    [Tooltip("蓄力开始后跟踪目标的时间（秒），之后锁定方向。蓄力动画约 1 秒")]
    public float aimTrackTime = 0.6f;
    [Tooltip("激光持续时间（秒）")]
    public float beamDuration = 0.3f;
    [Tooltip("激光最大长度")]
    public float beamLength = 25f;
    [Tooltip("激光伤害判定宽度")]
    public float beamWidth = 0.15f;
    [Tooltip("碰到墨线时最多反射几次（0 = 被墨线挡住）")]
    public int maxInkBounces = 2;
    public Color aimColor = new Color(1f, 0.2f, 0.2f, 0.35f);
    public Color beamColor = new Color(1f, 0.15f, 0.15f, 1f);

    LineRenderer laserLine;
    bool charging;
    float chargeTimer;
    float beamTimer;
    Vector2 aimDir = Vector2.right;
    readonly List<Vector2> path = new List<Vector2>();
    readonly HashSet<int> hitThisShot = new HashSet<int>();
    GameController gameController;

    public override void Shoot()
    {
        bool before = canShoot;
        base.Shoot();
        if (before && !canShoot)
        {
            // 刚触发蓄力
            charging = true;
            chargeTimer = 0f;
            aimDir = TargetDirection();
        }
    }

    public override void ShootPrism()
    {
        charging = false;
        if (CombatRules.HoldFire(this)) return; // Passing Notes：巡视期间不放激光
        beamTimer = beamDuration;
        hitThisShot.Clear();
    }

    void LateUpdate()
    {
        if (charging)
        {
            chargeTimer += Time.deltaTime;
            if (chargeTimer <= aimTrackTime)
                aimDir = TargetDirection();
            BuildPath();
            DrawLine(aimColor, beamWidth * 0.25f);
        }
        else if (beamTimer > 0f)
        {
            beamTimer -= Time.deltaTime;
            BuildPath();
            DrawLine(beamColor, beamWidth);
            ApplyDamage();
        }
        else if (laserLine != null && laserLine.enabled)
        {
            laserLine.enabled = false;
        }
    }

    Vector2 TargetDirection()
    {
        // 诱饵 > 玩家；策反中瞄准最近的原阵营敌人
        Transform t = FacingTarget();
        Vector3 target = t != null ? t.position : transform.position + (Vector3)aimDir;
        Vector2 d = target - transform.position;
        return d.sqrMagnitude > 1e-6f ? d.normalized : aimDir;
    }

    /// <summary>计算激光折线：遇到墨线时反射。</summary>
    void BuildPath()
    {
        path.Clear();
        Vector2 origin = transform.position;
        Vector2 dir = aimDir;
        float remain = beamLength;
        path.Add(origin);

        InkSystem ink = InkSystem.Instance;
        for (int bounce = 0; bounce <= maxInkBounces && remain > 0f; bounce++)
        {
            float d;
            Vector2 n;
            if (ink != null && ink.RaycastInk(origin, dir, remain, out d, out n))
            {
                Vector2 hit = origin + dir * d;
                path.Add(hit);
                remain -= d;
                if (bounce == maxInkBounces) return; // 反射次数用完，被墨线挡住
                dir = Vector2.Reflect(dir, n).normalized;
                origin = hit + n * 0.01f;
            }
            else
            {
                path.Add(origin + dir * remain);
                return;
            }
        }
    }

    void DrawLine(Color color, float width)
    {
        if (laserLine == null)
        {
            GameObject go = new GameObject("Laser");
            go.transform.SetParent(transform, false);
            laserLine = go.AddComponent<LineRenderer>();
            laserLine.useWorldSpace = true;
            laserLine.material = new Material(Shader.Find("Sprites/Default"));
            laserLine.numCapVertices = 2;
            SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
            if (sr != null)
            {
                laserLine.sortingLayerID = sr.sortingLayerID;
                laserLine.sortingOrder = sr.sortingOrder + 5;
            }
        }
        laserLine.enabled = true;
        laserLine.startColor = color;
        laserLine.endColor = color;
        laserLine.widthMultiplier = width;
        laserLine.positionCount = path.Count;
        for (int i = 0; i < path.Count; i++)
            laserLine.SetPosition(i, path[i]);
    }

    /// <summary>沿激光折线检测，每个目标每次射击只受伤一次。</summary>
    void ApplyDamage()
    {
        for (int i = 0; i < path.Count - 1; i++)
        {
            Vector2 a = path[i];
            Vector2 seg = path[i + 1] - a;
            float len = seg.magnitude;
            if (len < 1e-4f) continue;
            RaycastHit2D[] hits = Physics2D.CircleCastAll(a, beamWidth * 0.5f, seg / len, len);
            foreach (RaycastHit2D h in hits)
            {
                Collider2D col = h.collider;
                if (col == null) continue;

                PlayerCollider pc = col.GetComponent<PlayerCollider>();
                if (pc != null)
                {
                    if (IsAlly) continue; // 策反中的激光不伤玩家
                    if (hitThisShot.Add(pc.GetInstanceID()))
                        pc.TakeHit(damage, "Laser", gameObject);
                    continue;
                }

                BasicEnemy e = col.GetComponentInParent<BasicEnemy>();
                if (e != null && e != this && e.health > 0)
                {
                    if (IsAlly && e.IsAlly) continue; // 策反中的激光不打自己人
                    if (hitThisShot.Add(e.GetInstanceID()))
                    {
                        int money = e.money;
                        e.Hurt(damage);
                        if (gameController == null)
                            gameController = TargetService.GameController;
                        if (gameController != null) gameController.AddMoney(money);
                    }
                    continue;
                }

                Bait bait = col.GetComponentInParent<Bait>();
                if (bait != null && !IsAlly && hitThisShot.Add(bait.GetInstanceID()))
                    bait.Hurt(damage);
            }
        }
    }

    void OnDestroy()
    {
        if (laserLine != null && laserLine.material != null)
            Destroy(laserLine.material);
    }
}
