using System.Collections;
using UnityEngine;

/// <summary>
/// 第二批敌人的协程宿主：图钉弹出子弹后要"等一帧再设一次方向"（新建的子弹 Start 会重新瞄准玩家），
/// 而图钉本身随即回池（协程会停），所以协程挂在这个场景物体上。随场景销毁，第一次用到时自动创建。
/// </summary>
public class Batch2Runner : MonoBehaviour
{
    static Batch2Runner instance;

    static Batch2Runner Instance
    {
        get
        {
            if (instance == null)
                instance = new GameObject("[Batch2Runner]").AddComponent<Batch2Runner>();
            return instance;
        }
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    /// <summary>
    /// 让子弹沿 dir 直线飞出并处于激活状态（可伤敌、可伤玩家）：立即设一次，等一帧（新实例的 Start 之后）再设一次。
    /// 与 RunManager 的分裂子弹相同的做法；Redirect 会把子弹视为"已反弹"（不再追踪）。
    /// </summary>
    public static void LaunchActive(BasicBullet b, Vector2 dir, float lockTime)
    {
        if (b == null) return;
        b.gameObject.tag = "Bullet";
        b.Redirect(dir, lockTime);
        Instance.StartCoroutine(Instance.RedirectNextFrame(b, dir, lockTime));
    }

    IEnumerator RedirectNextFrame(BasicBullet b, Vector2 dir, float lockTime)
    {
        // Redirect 过的子弹被视为"已反弹"，Die 时直接销毁不回池，所以这里不会改到被别人复用的子弹
        GameObject go = b.gameObject;
        yield return null;
        if (b == null || go == null || !go.activeInHierarchy) yield break;
        if (!go.CompareTag("Bullet")) yield break; // 保险：已回池（回池时 tag 会恢复成初始值）
        b.Redirect(dir, lockTime);
    }
}
