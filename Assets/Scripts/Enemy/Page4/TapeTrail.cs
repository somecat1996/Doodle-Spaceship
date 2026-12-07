using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 涂改带小车留下的涂改带（T30）：统一管理全场的带子，按需自动创建（随场景销毁），显示用精灵池。
///  - 原阵营的带子（白）：每 checkInterval 秒检查一次，碰到的墨线整笔擦掉。
///  - 倒戈的带子（浅蓝）：擦敌方子弹（不擦倒戈子弹和已反弹的子弹），不擦墨线。
/// </summary>
public class TapeTrail : MonoBehaviour
{
    [Tooltip("全场最多几段，超出时最旧的先消失")]
    public int maxPieces = 200;
    public float checkInterval = 0.08f;
    public float fadeOut = 0.3f;
    public Color tapeColor = new Color(1f, 1f, 1f, 0.95f);
    public Color allyTapeColor = new Color(0.62f, 0.8f, 1f, 0.9f);
    public Color eraseFxColor = new Color(1f, 1f, 1f, 0.9f);
    public float eraseFxDuration = 0.35f;

    struct Piece
    {
        public Vector2 pos;
        public float radius, life, age;
        public bool ally;
        public SpriteRenderer sr;
    }

    static TapeTrail instance;
    static Sprite sprite;
    static int sortingLayer, sortingOrder;

    readonly List<Piece> pieces = new List<Piece>();
    readonly Stack<SpriteRenderer> free = new Stack<SpriteRenderer>();
    readonly List<BasicBullet> bullets = new List<BasicBullet>();
    readonly List<InkStroke> touched = new List<InkStroke>();
    float checkTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { instance = null; }

    public static int Count { get { return instance != null ? instance.pieces.Count : 0; } }

    public static void Configure(Sprite s, int layer, int order) { sprite = s; sortingLayer = layer; sortingOrder = order; }

    public static void Add(Vector2 pos, Vector2 dir, float length, float halfWidth, float life, bool ally)
    {
        if (instance == null) instance = new GameObject("[TapeTrail]").AddComponent<TapeTrail>();
        instance.AddPiece(pos, dir, length, halfWidth, life, ally);
    }

    /// <summary>全部清掉（翻页）。</summary>
    public static void ClearAll()
    {
        if (instance == null) return;
        while (instance.pieces.Count > 0) instance.RemoveAt(instance.pieces.Count - 1);
    }

    void OnDestroy() { if (instance == this) instance = null; }

    void AddPiece(Vector2 pos, Vector2 dir, float length, float halfWidth, float life, bool ally)
    {
        while (pieces.Count >= Mathf.Max(1, maxPieces)) RemoveAt(0);
        SpriteRenderer r = free.Count > 0 ? free.Pop() : null;
        if (r == null)
        {
            GameObject go = new GameObject("Tape");
            go.transform.SetParent(transform, false);
            r = go.AddComponent<SpriteRenderer>();
        }
        r.sprite = sprite;
        r.sortingLayerID = sortingLayer;
        r.sortingOrder = sortingOrder;
        r.color = ally ? allyTapeColor : tapeColor;
        Transform t = r.transform;
        t.position = new Vector3(pos.x, pos.y, 0f);
        t.rotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg);
        Vector2 size = sprite != null ? (Vector2)sprite.bounds.size : Vector2.one;
        t.localScale = new Vector3(length * 1.05f / Mathf.Max(0.01f, size.x), halfWidth * 2f / Mathf.Max(0.01f, size.y), 1f);
        r.gameObject.SetActive(true);
        pieces.Add(new Piece { pos = pos, radius = Mathf.Max(halfWidth, length * 0.5f), life = life, ally = ally, sr = r });
    }

    void RemoveAt(int i)
    {
        SpriteRenderer r = pieces[i].sr;
        pieces.RemoveAt(i);
        if (r == null) return;
        r.gameObject.SetActive(false);
        free.Push(r);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        bool anyAlly = false;
        for (int i = pieces.Count - 1; i >= 0; i--)
        {
            Piece p = pieces[i];
            p.age += dt;
            if (p.age >= p.life + fadeOut) { RemoveAt(i); continue; }
            pieces[i] = p;
            if (p.age > p.life)
            {
                Color c = p.ally ? allyTapeColor : tapeColor;
                c.a *= 1f - Mathf.Clamp01((p.age - p.life) / Mathf.Max(0.01f, fadeOut));
                p.sr.color = c;
            }
            else if (p.ally) anyAlly = true;
        }
        if (pieces.Count == 0) return;
        if (anyAlly) EraseBullets(); // 子弹快，每帧查
        checkTimer -= dt;
        if (checkTimer > 0f) return;
        checkTimer = checkInterval;
        EraseInk();
    }

    void EraseInk()
    {
        InkSystem ink = InkSystem.Instance;
        if (ink == null || !ink.inkEnabled) return;
        touched.Clear();
        Transform root = ink.transform;
        for (int c = 0; c < root.childCount; c++)
        {
            InkStroke s;
            if (!root.GetChild(c).TryGetComponent(out s) || !s.IsSolid) continue;
            for (int i = 0; i < pieces.Count; i++)
            {
                Piece p = pieces[i];
                if (p.ally || p.age > p.life || Batch2Enemies.DistanceSqToStroke(s, p.pos) > p.radius * p.radius) continue;
                touched.Add(s);
                break;
            }
        }
        for (int i = 0; i < touched.Count; i++) Batch2Enemies.EraseStroke(touched[i], eraseFxColor, eraseFxDuration);
        touched.Clear();
    }

    void EraseBullets()
    {
        BasicBullet.CopyActive(bullets);
        for (int b = 0; b < bullets.Count; b++)
        {
            BasicBullet bl = bullets[b];
            if (bl == null || !bl.isActiveAndEnabled || bl.IsAllyBullet || bl.IsReflected) continue;
            Vector2 bp = bl.transform.position;
            for (int i = 0; i < pieces.Count; i++)
            {
                Piece p = pieces[i];
                if (!p.ally || p.age > p.life || (p.pos - bp).sqrMagnitude > p.radius * p.radius) continue;
                bl.Die();
                break;
            }
        }
        bullets.Clear();
    }
}
