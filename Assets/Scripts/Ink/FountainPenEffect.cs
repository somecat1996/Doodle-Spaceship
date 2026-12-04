using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fountain Pen：墨线不反弹子弹（子弹直接穿过），也不反射激光和 Dog；
/// 敌人碰到墨线时受 fountainDamage 点伤害，同一笔对同一敌人有 fountainHitCooldown 秒冷却。
/// 用几何距离判定（敌人按 transform 移动，不依赖物理回调）。
/// </summary>
public class FountainPenEffect : InkPenEffect
{
    readonly Dictionary<BasicEnemy, float> nextHitTime = new Dictionary<BasicEnemy, float>();
    readonly List<BasicEnemy> buffer = new List<BasicEnemy>();
    GameController gameController;

    public override bool ReflectsRaycasts { get { return false; } }

    void Update()
    {
        if (stroke == null || pens == null || !stroke.IsSolid || Time.deltaTime <= 0f) return;
        if (InkSystem.Instance != null && !InkSystem.Instance.inkEnabled) return;

        List<Vector2> pts = stroke.Points;
        float now = Time.time;
        float edgeR = EdgeRadius;
        TargetService.CopyEnemies(buffer);
        foreach (BasicEnemy e in buffer)
        {
            if (e == null || e.health <= 0 || e.IsAlly) continue; // 策反中的敌人是自己人
            float until;
            if (nextHitTime.TryGetValue(e, out until) && now < until) continue;

            Vector2 c;
            int seg;
            float t;
            float d = ClosestOnPolyline(pts, e.transform.position, out c, out seg, out t);
            if (d > EnemyRadius(e) + edgeR + pens.fountainHitPadding) continue;

            nextHitTime[e] = now + Mathf.Max(0.05f, pens.fountainHitCooldown);
            int money = e.money;
            e.Hurt(Mathf.Max(1, pens.fountainDamage));
            if (gameController == null) gameController = TargetService.GameController;
            if (gameController != null) gameController.AddMoney(money); // 与画圈伤害一致：每次命中给钱
        }
        buffer.Clear();
    }
}
