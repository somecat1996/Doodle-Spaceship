using UnityEngine;

/// <summary>
/// 散弹敌人：复用三棱镜的蓄力动画，蓄力结束时朝目标呈扇形发射多发直线子弹。
/// </summary>
public class EnemySpread : EnemyPrism
{
    [Header("散弹")]
    [Tooltip("每次发射的子弹数")]
    public int bulletCount = 3;
    [Tooltip("相邻子弹之间的夹角（度）")]
    public float spreadAngle = 18f;

    public override void ShootPrism()
    {
        int n = Mathf.Max(1, bulletCount);
        float start = -spreadAngle * (n - 1) * 0.5f;
        for (int i = 0; i < n; i++)
        {
            GameObject b = ObjectPool.Spawn(bullet, transform.position, transform.rotation);
            if (b == null) continue;
            // 子弹的初始化（新建时在 Start、池复用时在第一次 Update）在此之后才执行，此时设置偏转角即可生效
            PrismBullet pb = b.GetComponent<PrismBullet>();
            if (pb != null)
                pb.aimOffset = start + spreadAngle * i;
        }
    }
}
