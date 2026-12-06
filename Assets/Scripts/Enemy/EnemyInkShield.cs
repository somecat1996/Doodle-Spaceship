using UnityEngine;

/// <summary>
/// 墨盾怪：身上有一圈护盾，普通的敌方子弹打上来只会被挡掉；
/// 只有被墨线反弹过的子弹（伤害加倍）和画圈才能伤害它。
/// 它自己射的是直线子弹，在它和玩家之间画一道墨线就能把子弹"原路奉还"。
/// 墨线系统关闭（F1）或不存在时护盾消失，按普通三棱镜受伤。
/// 激光直接调用 Hurt，视为穿透护盾（与画圈相同）。
/// </summary>
public class EnemyInkShield : EnemyPrism
{
    [Header("墨盾")]
    [Tooltip("被墨线反弹过的子弹造成的伤害倍数")]
    public int reflectedDamageMultiplier = 2;
    [Tooltip("护盾圈半径（世界单位）")]
    public float shieldRadius = 0.33f;
    public float shieldWidth = 0.04f;
    public Color shieldColor = new Color(0.25f, 0.45f, 1f, 0.6f);
    [Tooltip("挡下子弹时护盾闪烁的颜色")]
    public Color blockFlashColor = new Color(1f, 1f, 1f, 1f);
    [Tooltip("挡下子弹时的闪烁时长（秒）")]
    public float blockFlashTime = 0.15f;

    const int ShieldSegments = 28;

    LineRenderer shieldLine;
    float flashTimer;
    GameController gameController;

    /// <summary>护盾是否生效：只在墨线系统存在且开启时生效，否则玩家没有手段破盾。</summary>
    bool ShieldActive
    {
        get { return InkSystem.Instance != null && InkSystem.Instance.inkEnabled; }
    }

    // 覆盖 BasicShooter 的同名私有方法（Unity 只调用最派生类型上的消息方法）
    void OnTriggerEnter2D(Collider2D collision)
    {
        if (!collision.CompareTag("Bullet") && !collision.CompareTag("Player")) return;
        if (CombatRules.IgnoreHitOn(this, collision)) return; // 策反中不吃策反子弹、不因碰玩家受伤
        Damage src = collision.gameObject.GetComponent<Damage>();
        if (src == null) return;
        int dmg = src.Damage() + CombatRules.BulletBonusVsEnemy(collision);

        if (collision.CompareTag("Bullet") && ShieldActive)
        {
            BasicBullet b = collision.GetComponentInParent<BasicBullet>();
            if (b == null || !b.IsReflected)
            {
                // 挡下：子弹自己会在碰到 Enemy 时销毁（有穿透时也在这里强制销毁，护盾不能被穿透）
                if (b != null) b.Die();
                flashTimer = blockFlashTime;
                return;
            }
            dmg *= Mathf.Max(1, reflectedDamageMultiplier);
        }

        if (collision.CompareTag("Bullet")) CombatEvents.RaiseBulletHitTarget(gameObject, collision.GetComponentInParent<BasicBullet>()); // 统计用
        HurtFrom(dmg, collision);
        if (gameController == null)
            gameController = TargetService.GameController;
        if (gameController != null) gameController.AddMoney(money);
    }

    void LateUpdate()
    {
        if (!ShieldActive)
        {
            if (shieldLine != null && shieldLine.enabled) shieldLine.enabled = false;
            return;
        }

        if (shieldLine == null) CreateShieldLine();
        shieldLine.enabled = true;

        if (flashTimer > 0f) flashTimer -= Time.deltaTime;
        float k = blockFlashTime > 0f ? Mathf.Clamp01(flashTimer / blockFlashTime) : 0f;
        // 平时轻微呼吸，挡子弹时闪白并变粗
        Color c = Color.Lerp(shieldColor, blockFlashColor, k);
        c.a *= 0.8f + 0.2f * Mathf.Sin(Time.time * 4f);
        shieldLine.startColor = c;
        shieldLine.endColor = c;
        shieldLine.widthMultiplier = shieldWidth * (1f + k);

        Vector2 center = transform.position;
        float r = shieldRadius * (1f + 0.15f * k);
        float spin = Time.time * 0.8f; // 慢慢转，配合下面的不均匀半径看起来像手绘的圈
        for (int i = 0; i < ShieldSegments; i++)
        {
            float a = spin + i * Mathf.PI * 2f / ShieldSegments;
            float wobble = 1f + 0.04f * Mathf.Sin(i * 2.3f);
            shieldLine.SetPosition(i, center + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * r * wobble);
        }
    }

    void CreateShieldLine()
    {
        GameObject go = new GameObject("InkShield");
        go.transform.SetParent(transform, false);
        shieldLine = go.AddComponent<LineRenderer>();
        shieldLine.useWorldSpace = true;
        shieldLine.loop = true;
        shieldLine.positionCount = ShieldSegments;
        shieldLine.material = new Material(Shader.Find("Sprites/Default"));
        shieldLine.numCornerVertices = 2;
        SpriteRenderer sr = GetComponentInChildren<SpriteRenderer>();
        if (sr != null)
        {
            shieldLine.sortingLayerID = sr.sortingLayerID;
            shieldLine.sortingOrder = sr.sortingOrder + 1;
        }
    }

    void OnDestroy()
    {
        if (shieldLine != null && shieldLine.material != null)
            Destroy(shieldLine.material);
    }
}
