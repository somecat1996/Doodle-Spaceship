using UnityEngine;

/// <summary>
/// Carbon Copy 的镜像分身：位置是玩家关于竖直镜像轴（SuperModRunner.MirrorPoint）的镜像，外观复制飞船贴图（左右翻转、染淡蓝半透明）。
/// 标签为 Bait：敌方子弹碰到它会像碰到诱饵一样消失（BasicBullet 原有逻辑）；但它不注册到 TargetService 的诱饵列表，
/// 只作为 TargetService 的备选瞄准目标，由每颗子弹的种子决定追玩家还是追分身。
/// 被原阵营子弹击中后通知 SuperModRunner 隐藏 cloneRespawnTime 秒。由 SuperModRunner 创建和驱动。
/// </summary>
public class CarbonCopyClone : MonoBehaviour
{
    SuperModRunner owner;
    SpriteRenderer sr;
    SpriteRenderer source;
    Rigidbody2D rb;
    Color tint;

    public static CarbonCopyClone Create(SuperModRunner owner, Transform player, Color tint, float hitRadiusScale)
    {
        if (owner == null || player == null) return null;

        GameObject go = new GameObject("CarbonCopyClone");
        if (owner.gameObject.scene.IsValid())
            UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, owner.gameObject.scene);
        try { go.tag = "Bait"; } catch (UnityException) { } // 项目里已有 Bait 标签；防御：没有时保持 Untagged

        CarbonCopyClone c = go.AddComponent<CarbonCopyClone>();
        c.owner = owner;
        c.tint = tint;
        c.source = FindShipSprite(player);

        GameObject spriteGo = new GameObject("Sprite");
        spriteGo.transform.SetParent(go.transform, false);
        c.sr = spriteGo.AddComponent<SpriteRenderer>();
        if (c.source != null)
        {
            c.sr.sortingLayerID = c.source.sortingLayerID;
            c.sr.sortingOrder = c.source.sortingOrder - 1;
        }

        c.rb = go.AddComponent<Rigidbody2D>();
        c.rb.bodyType = RigidbodyType2D.Kinematic;
        c.rb.gravityScale = 0f;
        CircleCollider2D col = go.AddComponent<CircleCollider2D>();
        col.isTrigger = true;
        float r = 0.25f;
        if (c.source != null && c.source.sprite != null)
        {
            Vector3 ext = c.source.bounds.extents;
            r = Mathf.Max(0.08f, Mathf.Max(ext.x, ext.y) * 2f * Mathf.Max(0.05f, hitRadiusScale));
        }
        col.radius = r;

        c.Follow(player, owner);
        return c;
    }

    /// <summary>飞船的主贴图：优先取 PlayerCollider 所在物体上的 SpriteRenderer（受击闪烁用的那张）。</summary>
    static SpriteRenderer FindShipSprite(Transform player)
    {
        PlayerCollider pc = player.GetComponentInChildren<PlayerCollider>();
        SpriteRenderer s = pc != null ? pc.GetComponent<SpriteRenderer>() : null;
        if (s == null) s = player.GetComponentInChildren<SpriteRenderer>();
        return s;
    }

    /// <summary>跟随玩家的镜像位置和朝向，并同步贴图（飞船动画帧）。</summary>
    public void Follow(Transform player, SuperModRunner runner)
    {
        if (player == null || runner == null) return;
        Vector2 p = runner.MirrorPoint(player.position);
        transform.position = new Vector3(p.x, p.y, player.position.z);
        if (rb != null) rb.position = p;

        if (source == null) source = FindShipSprite(player);
        if (source == null || sr == null) return;
        sr.sprite = source.sprite;
        sr.flipX = !source.flipX;
        sr.flipY = source.flipY;
        Color c = tint;
        c.a = tint.a * source.color.a;
        sr.color = c;
        // 镜像：绕竖直轴翻转 = 贴图左右翻转 + 旋转角取反
        Transform st = source.transform;
        sr.transform.rotation = Quaternion.Euler(0f, 0f, -st.eulerAngles.z);
        sr.transform.localScale = st.lossyScale;
        Vector2 off = st.position - player.position;
        sr.transform.position = transform.position + new Vector3(-off.x, off.y, 0f);
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (owner == null || !other.CompareTag("Bullet")) return; // 只算已激活的子弹
        BasicBullet b = other.GetComponentInParent<BasicBullet>();
        if (b == null || b.IsAllyBullet) return; // 友方子弹穿过分身
        owner.OnCloneHit();
    }
}
