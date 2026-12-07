using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 选择题方框的"假子弹"（T30）：只是会飞的图，没有碰撞体、没有 BasicBullet、没有 Bullet 标签，
/// 所以不伤人、不能反弹、不算擦弹、不被倒戈 / 吸附 / 统计等子弹系统看到。
/// 外观：虚线空心圈、半透明、没有墨点核心。碰到墨线、碰到飞船、被圈住、飞出场外或到时间就散掉（放大淡出）。
/// </summary>
public class FakeBullets : MonoBehaviour
{
    public float life = 8f;
    public float alpha = 0.45f;
    public float touchInk = 0.12f;
    public float touchPlayer = 0.35f;
    public float popTime = 0.18f;
    public float range = 15f;

    struct Item
    {
        public SpriteRenderer sr;
        public Vector2 vel;
        public float age;
        public float pop; // >0：正在散掉
    }

    static FakeBullets instance;
    static Sprite sprite;
    static int sortingLayer, sortingOrder;

    readonly List<Item> items = new List<Item>();
    readonly Stack<SpriteRenderer> free = new Stack<SpriteRenderer>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; }

    /// <summary>还在飞的假子弹数量（不含正在散掉的）。</summary>
    public static int Flying
    {
        get
        {
            int n = 0;
            if (instance != null) foreach (Item it in instance.items) if (it.pop <= 0f) n++;
            return n;
        }
    }

    public static void Configure(Sprite s, int layer, int order) { sprite = s; sortingLayer = layer; sortingOrder = order; }

    public static void Fire(Vector2 pos, Vector2 velocity)
    {
        if (instance == null) instance = new GameObject("[FakeBullets]").AddComponent<FakeBullets>();
        instance.Add(pos, velocity);
    }

    /// <summary>全部清掉（翻页、课间、调试面板清子弹），返回清掉几颗。</summary>
    public static int ClearAll()
    {
        if (instance == null) return 0;
        int n = instance.items.Count;
        while (instance.items.Count > 0) instance.Remove(instance.items.Count - 1);
        return n;
    }

    void OnEnable() { CombatEvents.OnLoopClosed += OnLoop; }
    void OnDisable() { CombatEvents.OnLoopClosed -= OnLoop; }
    void OnDestroy() { if (instance == this) instance = null; }

    void Add(Vector2 pos, Vector2 vel)
    {
        SpriteRenderer r = free.Count > 0 ? free.Pop() : null;
        if (r == null)
        {
            GameObject go = new GameObject("FakeBullet");
            go.transform.SetParent(transform, false);
            r = go.AddComponent<SpriteRenderer>();
        }
        r.sprite = sprite;
        r.sortingLayerID = sortingLayer;
        r.sortingOrder = sortingOrder;
        r.color = new Color(1f, 1f, 1f, alpha);
        r.transform.position = new Vector3(pos.x, pos.y, 0f);
        r.transform.localScale = Vector3.one;
        r.gameObject.SetActive(true);
        items.Add(new Item { sr = r, vel = vel });
    }

    void OnLoop(List<Vector2> poly, List<BasicEnemy> inside)
    {
        for (int i = 0; i < items.Count; i++)
        {
            Item it = items[i];
            if (it.pop > 0f || !InkGeometry.PointInPolygon(it.sr.transform.position, poly)) continue;
            it.pop = popTime;
            items[i] = it;
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        GameObject player = TargetService.Player;
        for (int i = items.Count - 1; i >= 0; i--)
        {
            Item it = items[i];
            Transform t = it.sr.transform;
            if (it.pop > 0f)
            {
                it.pop -= dt;
                if (it.pop <= 0f) { Remove(i); continue; }
                float k = it.pop / Mathf.Max(0.01f, popTime);
                t.localScale = Vector3.one * Mathf.Lerp(1.8f, 1f, k);
                it.sr.color = new Color(1f, 1f, 1f, alpha * k);
                items[i] = it;
                continue;
            }
            it.age += dt;
            t.position += (Vector3)(it.vel * dt);
            t.Rotate(0f, 0f, 60f * dt);
            Vector2 p = t.position;
            if (it.age > life || p.magnitude > range) { Remove(i); continue; }
            bool hitPlayer = player != null && ((Vector2)player.transform.position - p).sqrMagnitude <= touchPlayer * touchPlayer;
            if (hitPlayer || Batch2Enemies.StrokesNear(p, touchInk).Count > 0) it.pop = Mathf.Max(0.02f, popTime);
            items[i] = it;
        }
    }

    void Remove(int i)
    {
        SpriteRenderer r = items[i].sr;
        items.RemoveAt(i);
        r.gameObject.SetActive(false);
        free.Push(r);
    }
}
