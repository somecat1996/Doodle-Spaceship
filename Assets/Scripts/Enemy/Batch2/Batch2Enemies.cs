using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 第二批敌人（墨渍 InkBlot、课本骑士 BookKnight、图钉怪 ThumbtackMiner）的模板工厂，以及它们共用的墨线工具。
///
/// 这三种敌人没有预制体：第一次初始化刷怪时（ExtraEnemyRoster.Merge）用代码生成"模板"物体，
/// 挂在一个未激活、DontDestroyOnLoad 的父物体下（所以模板本身不会运行、也不会被 FindObjectsByType 找到），
/// 然后像预制体一样追加到 GameController.enemyList，GameController 照常 Instantiate（克隆体没有父物体，自动激活）。
/// 子弹和烟雾借用 enemyList 里已有敌人的预制体（优先 Prism 的直线弹）。
/// 解锁时间和权重在 SpawnSettings.DefaultRules 里按名称配置。
/// </summary>
public static class Batch2Enemies
{
    public const string InkBlotName = "InkBlot";
    public const string BookKnightName = "BookKnight";
    public const string MinerName = "ThumbtackMiner";
    public const string TackName = "Thumbtack";

    /// <summary>体型倍率：和其他敌人一样按 0.7 倍缩放（下面的尺寸都是缩放前的设计尺寸）。</summary>
    public static float sizeScale = 0.7f;
    /// <summary>墨渍的设计直径（世界单位，缩放前）。</summary>
    public static float blotSize = 0.9f;
    /// <summary>课本骑士身体的设计直径。</summary>
    public static float knightSize = 0.9f;
    /// <summary>课本的设计高度。</summary>
    public static float bookHeight = 1.0f;
    /// <summary>图钉怪的设计直径。</summary>
    public static float minerSize = 0.95f;
    /// <summary>图钉的设计直径。</summary>
    public static float tackSize = 0.42f;

    /// <summary>大墨渍的生命（画圈伤害 2 正好圈死；被玩家撞一下还剩 1）。小墨渍的生命见 EnemyInkBlot.smallHealth。</summary>
    public static int blotHealth = 2;
    public static int blotMoney = 5;
    /// <summary>课本骑士的生命（只能打背面/侧面）。</summary>
    public static int knightHealth = 3;
    public static int knightMoney = 15;
    public static int minerHealth = 2;
    public static int minerMoney = 12;

    /// <summary>图钉相对敌人精灵的排序偏移：要盖在墨线（InkSystem.sortingOrder 默认 10）上面，看起来是"钉住"了墨线。</summary>
    public static int tackSortingOffset = 11;

    static GameObject holder;
    static GameObject blotTemplate, knightTemplate, minerTemplate, tackTemplate;

    /// <summary>
    /// 把三种敌人的模板追加到 list 末尾（按名称去重：如果以后做了同名预制体并手动加进列表，就不再追加）。
    /// </summary>
    public static GameObject[] AppendTemplates(GameObject[] list)
    {
        EnsureTemplates(list);
        List<GameObject> result = new List<GameObject>();
        HashSet<string> names = new HashSet<string>();
        if (list != null)
            foreach (GameObject e in list)
            {
                result.Add(e);
                if (e != null) names.Add(e.name);
            }
        foreach (GameObject t in new[] { blotTemplate, knightTemplate, minerTemplate })
        {
            if (t == null || names.Contains(t.name)) continue;
            names.Add(t.name);
            result.Add(t);
        }
        return result.ToArray();
    }

    // ---------------- 模板 ----------------

    static void EnsureTemplates(GameObject[] source)
    {
        if (holder != null && blotTemplate != null && knightTemplate != null && minerTemplate != null && tackTemplate != null)
            return;
        if (holder != null) Object.Destroy(holder);

        holder = new GameObject("[Batch2EnemyTemplates]");
        holder.SetActive(false); // 先关掉父物体，之后挂上的组件不会 Awake/OnEnable
        Object.DontDestroyOnLoad(holder);

        GameObject straightBullet, anyBullet, smoke;
        int sortingLayer, sortingOrder;
        FindBorrowedAssets(source, out straightBullet, out anyBullet, out smoke, out sortingLayer, out sortingOrder);
        GameObject bullet = straightBullet != null ? straightBullet : anyBullet;
        if (bullet == null) Debug.LogWarning("[Batch2Enemies] No bullet prefab found in enemyList; BookKnight and Thumbtack will not shoot.");

        float k = sizeScale;

        // ---- 图钉（先建，图钉怪要引用）----
        {
            GameObject go = NewTemplate(TackName, null);
            go.layer = 2; // Ignore Raycast：与墨线同层，避免飞船碰到时触发 Cinemachine 碰撞震屏（伤害时 TakeHit 自己会震）
            AddBody(go, tackSize * k * 0.5f, true);
            AddSprite(go, "Sprite", DoodleArt.Thumbtack(tackSize * k), Vector3.zero, sortingLayer, sortingOrder + tackSortingOffset);
            Thumbtack t = go.AddComponent<Thumbtack>();
            t.burstBullet = bullet;
            t.smoke = smoke;
            tackTemplate = go;
        }

        // ---- 墨渍 ----
        {
            GameObject go = NewTemplate(InkBlotName, "Enemy");
            AddBody(go, blotSize * k * 0.36f, false);
            AddSprite(go, "Sprite", DoodleArt.InkBlot(blotSize * k), Vector3.zero, sortingLayer, sortingOrder);
            EnemyInkBlot e = go.AddComponent<EnemyInkBlot>();
            e.smoke = smoke;
            e.health = blotHealth;
            e.money = blotMoney;
            blotTemplate = go;
        }

        // ---- 课本骑士 ----
        {
            GameObject go = NewTemplate(BookKnightName, "Enemy");
            AddBody(go, knightSize * k * 0.34f, false);
            AddSprite(go, "Sprite", DoodleArt.KnightBody(knightSize * k), Vector3.zero, sortingLayer, sortingOrder);
            Vector3 bookPos = new Vector3(knightSize * k * 0.36f, 0f, 0f);
            SpriteRenderer book = AddSprite(go, "Book", DoodleArt.Book(bookHeight * k), bookPos, sortingLayer, sortingOrder + 1);
            // 课本比身体宽：在根物体上再加一个盒形碰撞体盖住课本（放在根上，碰撞回调和 Damage 都在同一个物体上）
            BoxCollider2D bookBox = go.AddComponent<BoxCollider2D>();
            bookBox.isTrigger = true;
            bookBox.offset = bookPos;
            bookBox.size = new Vector2(bookHeight * k * 0.25f, bookHeight * k * 0.9f);
            EnemyBookKnight e = go.AddComponent<EnemyBookKnight>();
            e.smoke = smoke;
            e.health = knightHealth;
            e.money = knightMoney;
            e.bullet = bullet;
            e.book = book;
            knightTemplate = go;
        }

        // ---- 图钉怪 ----
        {
            GameObject go = NewTemplate(MinerName, "Enemy");
            AddBody(go, minerSize * k * 0.3f, false);
            AddSprite(go, "Sprite", DoodleArt.Miner(minerSize * k), Vector3.zero, sortingLayer, sortingOrder);
            EnemyThumbtackMiner e = go.AddComponent<EnemyThumbtackMiner>();
            e.smoke = smoke;
            e.health = minerHealth;
            e.money = minerMoney;
            e.tackPrefab = tackTemplate;
            minerTemplate = go;
        }
    }

    static GameObject NewTemplate(string name, string tag)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(holder.transform, false); // 立刻挂到未激活的父物体下，再加组件
        if (!string.IsNullOrEmpty(tag)) go.tag = tag;
        return go;
    }

    /// <summary>和现有敌人预制体一致：Dynamic 刚体（重力 0）+ Trigger 圆形碰撞体。图钉用 Kinematic（不会动）。</summary>
    static void AddBody(GameObject go, float radius, bool kinematic)
    {
        Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        if (kinematic) rb.bodyType = RigidbodyType2D.Kinematic;
        CircleCollider2D c = go.AddComponent<CircleCollider2D>();
        c.isTrigger = true;
        c.radius = radius;
    }

    static SpriteRenderer AddSprite(GameObject parent, string name, Sprite sprite, Vector3 localPos, int sortingLayer, int sortingOrder)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = localPos;
        go.layer = parent.layer;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerID = sortingLayer;
        sr.sortingOrder = sortingOrder;
        return sr;
    }

    /// <summary>从现有敌人预制体里借：直线子弹（PrismBullet，优先 Prism）、任意子弹、烟雾、精灵排序层。</summary>
    internal static void FindBorrowedAssets(GameObject[] source, out GameObject straightBullet, out GameObject anyBullet,
                                   out GameObject smoke, out int sortingLayer, out int sortingOrder)
    {
        straightBullet = null;
        anyBullet = null;
        smoke = null;
        sortingLayer = SortingLayer.NameToID("Gameobject");
        sortingOrder = 0;
        bool sortingFound = false;
        if (source == null) return;

        foreach (GameObject e in source)
        {
            if (e == null) continue;
            BasicEnemy be = e.GetComponent<BasicEnemy>();
            if (be != null && smoke == null && be.smoke != null) smoke = be.smoke;
            if (!sortingFound)
            {
                SpriteRenderer sr = e.GetComponentInChildren<SpriteRenderer>(true);
                if (sr != null)
                {
                    sortingFound = true;
                    sortingLayer = sr.sortingLayerID;
                    sortingOrder = sr.sortingOrder;
                }
            }
            BasicShooter shooter = e.GetComponent<BasicShooter>();
            if (shooter == null || shooter.bullet == null) continue;
            if (anyBullet == null) anyBullet = shooter.bullet;
            bool straight = shooter.bullet.GetComponent<PrismBullet>() != null;
            if (straight && (straightBullet == null || e.name == "Prism")) straightBullet = shooter.bullet;
        }
    }

    // ---------------- 墨线工具 ----------------

    static readonly List<InkStroke> strokeBuffer = new List<InkStroke>();

    /// <summary>墨线系统是否可用（存在且没被 F1 关掉）。</summary>
    public static bool InkActive
    {
        get { InkSystem ink = InkSystem.Instance; return ink != null && ink.inkEnabled; }
    }

    /// <summary>
    /// 找出离 pos 不超过 radius 的所有可碰撞墨线（结果写进共享缓冲区，调用方不要长期持有）。
    /// 墨线关闭时返回空列表。
    /// </summary>
    public static List<InkStroke> StrokesNear(Vector2 pos, float radius)
    {
        strokeBuffer.Clear();
        InkSystem ink = InkSystem.Instance;
        if (ink == null || !ink.inkEnabled) return strokeBuffer;
        float r2 = radius * radius;
        Transform root = ink.transform;
        for (int c = 0; c < root.childCount; c++)
        {
            // TryGetComponent：墨线系统下还有闭合提示、画圈特效等没有 InkStroke 的子物体，GetComponent 找不到时在编辑器里会分配内存
            InkStroke s;
            if (!root.GetChild(c).TryGetComponent(out s) || !s.IsSolid) continue;
            if (DistanceSqToStroke(s, pos) <= r2) strokeBuffer.Add(s);
        }
        return strokeBuffer;
    }

    /// <summary>点到一笔墨线的最短距离平方。</summary>
    public static float DistanceSqToStroke(InkStroke s, Vector2 pos)
    {
        List<Vector2> pts = s.Points;
        float best = float.MaxValue;
        for (int i = 0; i < pts.Count - 1; i++)
        {
            float t;
            Vector2 p = InkGeometry.ClosestPointOnSegment(pos, pts[i], pts[i + 1], out t);
            float d2 = (p - pos).sqrMagnitude;
            if (d2 < best) best = d2;
        }
        return best;
    }

    /// <summary>整笔擦掉墨线并留下淡出残影（和橡皮怪一样）。</summary>
    public static void EraseStroke(InkStroke s, Color fxColor, float fxDuration)
    {
        if (s == null) return;
        InkEraseFx.Spawn(new List<Vector2>(s.Points), s.GetComponent<LineRenderer>(), fxColor, fxDuration);
        // 如果擦的是玩家正在画的那一笔，InkSystem 下一帧会发现它已销毁，按住画线键时从飞船处重新起笔
        Object.Destroy(s.gameObject);
    }

    /// <summary>游走范围：GameController.endRange 的矩形（就位点范围）；没有时用屏幕中部的默认矩形。</summary>
    public static Rect PlayArea()
    {
        GameController gc = TargetService.GameController;
        if (gc != null && gc.endRange != null && gc.endRange.Length >= 2)
        {
            Vector2 a = gc.endRange[0], b = gc.endRange[1];
            return Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
        }
        return Rect.MinMaxRect(-7f, -3.5f, 7f, 3.5f);
    }
}
