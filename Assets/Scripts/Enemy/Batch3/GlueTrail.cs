using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 胶水痕（T13，胶水怪留下）：统一管理全场的胶水点，按需自动创建（随场景销毁）。
///  - 原阵营的胶水：飞船在上面时最快只能 playerMaxSpeed（PlayerController.Glue）。
///  - 倒戈的胶水：原阵营敌人在上面时移动打折（LateUpdate 里把这一帧的位移按 enemySlowFactor 缩回去）。
///  - 任何胶水：子弹经过时减速（BasicBullet.Slow，敌我子弹都一样，包括被反弹的）。
/// 胶水点用对象池的精灵显示，寿命到了淡出；全场最多 maxBlobs 个，超出时最旧的先消失。
/// </summary>
public class GlueTrail : MonoBehaviour
{
    [Tooltip("全场最多几个胶水点")]
    public int maxBlobs = 80;
    [Tooltip("飞船在原阵营胶水上的最高速度（世界单位/秒）")]
    public float playerMaxSpeed = 3f;
    [Tooltip("子弹经过胶水时的速度倍率")]
    public float bulletSlowFactor = 0.4f;
    [Tooltip("倒戈胶水上原阵营敌人的移动倍率")]
    public float enemySlowFactor = 0.35f;
    [Tooltip("淡出时长（秒）")]
    public float fadeOut = 0.6f;
    public Color glueColor = new Color(1f, 0.93f, 0.55f, 0.85f);
    public Color allyGlueColor = new Color(0.62f, 0.78f, 1f, 0.85f);

    class Blob
    {
        public Vector2 pos;
        public float radius;
        public float life;
        public float age;
        public bool ally;
        public SpriteRenderer sr;
    }

    static GlueTrail instance;
    static Sprite blobSprite;
    static int sortingLayer;
    static int sortingOrder;

    readonly List<Blob> blobs = new List<Blob>();
    readonly Stack<SpriteRenderer> freeRenderers = new Stack<SpriteRenderer>();
    readonly List<BasicBullet> bulletBuffer = new List<BasicBullet>();
    readonly List<BasicEnemy> enemyBuffer = new List<BasicEnemy>();
    readonly Dictionary<BasicEnemy, Vector3> lastEnemyPos = new Dictionary<BasicEnemy, Vector3>();
    readonly List<BasicEnemy> slowedEnemies = new List<BasicEnemy>();
    PlayerController playerCtrl;
    GameObject playerGo;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; }

    /// <summary>设置胶水点的外观（Batch3Enemies 建模板时调用一次）。</summary>
    public static void Configure(Sprite sprite, int layer, int order)
    {
        blobSprite = sprite;
        sortingLayer = layer;
        sortingOrder = order;
    }

    static GlueTrail Instance
    {
        get
        {
            if (instance == null) instance = new GameObject("[GlueTrail]").AddComponent<GlueTrail>();
            return instance;
        }
    }

    /// <summary>在 pos 涂一个胶水点。</summary>
    public static void Add(Vector2 pos, float radius, float life, bool ally)
    {
        GlueTrail g = Instance;
        g.AddBlob(pos, radius, life, ally);
    }

    /// <summary>pos 是否在某个原阵营胶水点上（调试 / 引导用）。</summary>
    public static bool IsOnEnemyGlue(Vector2 pos)
    {
        if (instance == null) return false;
        foreach (Blob b in instance.blobs)
            if (!b.ally && b.age < b.life && (b.pos - pos).sqrMagnitude <= b.radius * b.radius) return true;
        return false;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void AddBlob(Vector2 pos, float radius, float life, bool ally)
    {
        while (blobs.Count >= Mathf.Max(1, maxBlobs)) RemoveAt(0);
        Blob b = new Blob { pos = pos, radius = Mathf.Max(0.05f, radius), life = Mathf.Max(0.1f, life), ally = ally };
        b.sr = TakeRenderer();
        b.sr.transform.position = new Vector3(pos.x, pos.y, 0f);
        b.sr.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        float size = blobSprite != null ? Mathf.Max(0.01f, Mathf.Max(blobSprite.bounds.size.x, blobSprite.bounds.size.y)) : 1f;
        float s = b.radius * 2f / size;
        b.sr.transform.localScale = new Vector3(s, s, 1f);
        b.sr.color = ally ? allyGlueColor : glueColor;
        blobs.Add(b);
    }

    SpriteRenderer TakeRenderer()
    {
        SpriteRenderer sr = freeRenderers.Count > 0 ? freeRenderers.Pop() : null;
        if (sr == null)
        {
            GameObject go = new GameObject("Glue");
            go.transform.SetParent(transform, false);
            sr = go.AddComponent<SpriteRenderer>();
        }
        sr.sprite = blobSprite;
        sr.sortingLayerID = sortingLayer;
        sr.sortingOrder = sortingOrder;
        sr.gameObject.SetActive(true);
        return sr;
    }

    void RemoveAt(int i)
    {
        Blob b = blobs[i];
        blobs.RemoveAt(i);
        if (b.sr != null)
        {
            b.sr.gameObject.SetActive(false);
            freeRenderers.Push(b.sr);
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        bool anyAlly = false;
        // 还在生效的胶水团的包围盒：子弹先和它比，在外面的不用逐个胶水团检查（结果和逐个检查一样）
        Vector2 boxMin = new Vector2(float.MaxValue, float.MaxValue), boxMax = new Vector2(float.MinValue, float.MinValue);
        for (int i = blobs.Count - 1; i >= 0; i--)
        {
            Blob b = blobs[i];
            b.age += dt;
            if (b.age >= b.life + fadeOut)
            {
                RemoveAt(i);
                continue;
            }
            if (b.sr != null)
            {
                Color c = b.ally ? allyGlueColor : glueColor;
                if (b.age > b.life) c.a *= 1f - Mathf.Clamp01((b.age - b.life) / Mathf.Max(0.01f, fadeOut));
                b.sr.color = c;
            }
            if (b.ally && b.age < b.life) anyAlly = true;
            if (b.age < b.life)
            {
                boxMin = Vector2.Min(boxMin, b.pos - new Vector2(b.radius, b.radius));
                boxMax = Vector2.Max(boxMax, b.pos + new Vector2(b.radius, b.radius));
            }
        }
        if (blobs.Count == 0 || dt <= 0f) return;

        // 飞船
        GameObject p = TargetService.Player;
        if (p != playerGo)
        {
            playerGo = p;
            playerCtrl = p != null ? p.GetComponent<PlayerController>() : null;
        }
        if (playerCtrl != null && Inside(p.transform.position, false, 0.05f))
            playerCtrl.Glue(playerMaxSpeed, 0.1f);

        // 子弹（敌我都一样）
        BasicBullet.CopyActive(bulletBuffer);
        for (int i = 0; i < bulletBuffer.Count; i++)
        {
            BasicBullet bl = bulletBuffer[i];
            if (bl == null) continue;
            Vector2 bp = bl.transform.position;
            if (bp.x < boxMin.x || bp.x > boxMax.x || bp.y < boxMin.y || bp.y > boxMax.y) continue;
            if (InsideAny(bp)) bl.Slow(bulletSlowFactor, 0.1f);
        }
        bulletBuffer.Clear();

        // 倒戈胶水：记下原阵营敌人这一帧开始时的位置，LateUpdate 里把位移缩回去
        slowedEnemies.Clear();
        if (!anyAlly)
        {
            lastEnemyPos.Clear();
            return;
        }
        TargetService.CopyEnemies(enemyBuffer);
        for (int i = 0; i < enemyBuffer.Count; i++)
        {
            BasicEnemy e = enemyBuffer[i];
            if (e == null || e.IsAlly || e.health <= 0) continue;
            Vector3 last;
            if (lastEnemyPos.TryGetValue(e, out last) && Inside(last, true, 0f))
                slowedEnemies.Add(e);
        }
        enemyBuffer.Clear();
    }

    void LateUpdate()
    {
        // 被倒戈胶水粘住的敌人：本帧位移只保留 enemySlowFactor
        for (int i = 0; i < slowedEnemies.Count; i++)
        {
            BasicEnemy e = slowedEnemies[i];
            Vector3 last;
            if (e == null || !lastEnemyPos.TryGetValue(e, out last)) continue;
            Vector3 now = e.transform.position;
            e.transform.position = last + (now - last) * Mathf.Clamp01(enemySlowFactor);
        }
        slowedEnemies.Clear();

        // 记录下一帧的起点（只在有倒戈胶水时）
        bool anyAlly = false;
        foreach (Blob b in blobs) if (b.ally && b.age < b.life) { anyAlly = true; break; }
        lastEnemyPos.Clear();
        if (!anyAlly) return;
        TargetService.CopyEnemies(enemyBuffer);
        for (int i = 0; i < enemyBuffer.Count; i++)
        {
            BasicEnemy e = enemyBuffer[i];
            if (e != null && !e.IsAlly) lastEnemyPos[e] = e.transform.position;
        }
        enemyBuffer.Clear();
    }

    bool Inside(Vector2 pos, bool ally, float margin)
    {
        for (int i = 0; i < blobs.Count; i++)
        {
            Blob b = blobs[i];
            if (b.ally != ally || b.age >= b.life) continue;
            float r = b.radius + margin;
            if ((b.pos - pos).sqrMagnitude <= r * r) return true;
        }
        return false;
    }

    bool InsideAny(Vector2 pos)
    {
        for (int i = 0; i < blobs.Count; i++)
        {
            Blob b = blobs[i];
            if (b.age >= b.life) continue;
            if ((b.pos - pos).sqrMagnitude <= b.radius * b.radius) return true;
        }
        return false;
    }
}
