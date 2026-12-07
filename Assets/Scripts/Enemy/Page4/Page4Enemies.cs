using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 第 4 页的两种敌人（涂改带小车、选择题方框，T30）的模板工厂，做法同 Batch3Enemies。
/// 模板总是追加到 enemyList（调试面板随时能生成），但刷怪权重默认是 0：
/// 只有 Page4Options.Enemies 打开、而且是第 4 页，PageConfig.BuildSpawnSettings 才给它们 SpawnWeight。
/// </summary>
public static class Page4Enemies
{
    public const string RacerName = "TapeRacer";
    public const string ChoiceName = "MultipleChoice";
    public static readonly string[] Names = { RacerName, ChoiceName };

    /// <summary>从第几页开始出现（从 1 开始）。</summary>
    public static int minPage = 4;
    /// <summary>打开开关后的刷怪权重（和 Dog 一样）。</summary>
    public static float spawnWeight = 2f;

    public static float racerSize = 0.75f;
    public static int racerHealth = 2;
    public static int racerMoney = 10;
    public static float choiceHeight = 1.15f;
    public static int choiceHealth = 3;
    public static int choiceMoney = 14;
    public static float fakeBulletSize = 0.36f;

    static GameObject holder, racer, choice;

    public static GameObject[] AppendTemplates(GameObject[] list)
    {
        EnsureTemplates(list);
        List<GameObject> result = new List<GameObject>(list ?? new GameObject[0]);
        foreach (GameObject t in new[] { racer, choice })
            if (!result.Exists(e => e != null && e.name == t.name)) result.Add(t);
        return result.ToArray();
    }

    static void EnsureTemplates(GameObject[] source)
    {
        if (holder != null && racer != null && choice != null) return;
        if (holder != null) Object.Destroy(holder);
        holder = new GameObject("[Page4EnemyTemplates]");
        holder.SetActive(false);
        Object.DontDestroyOnLoad(holder);

        GameObject straight, any, smoke;
        int layer, order;
        Batch2Enemies.FindBorrowedAssets(source, out straight, out any, out smoke, out layer, out order);
        TapeTrail.Configure(DoodleArt.TapePiece(), layer, order - 2);
        FakeBullets.Configure(DoodleArt.FakeBullet(fakeBulletSize), layer, order);

        {
            racer = NewTemplate(RacerName);
            CircleCollider2D c = racer.AddComponent<CircleCollider2D>();
            c.isTrigger = true;
            c.radius = racerSize * 0.36f;
            AddSprite(racer, "Sprite", DoodleArt.TapeRacer(racerSize), layer, order);
            EnemyTapeRacer e = racer.AddComponent<EnemyTapeRacer>();
            e.smoke = smoke;
            e.health = racerHealth;
            e.money = racerMoney;
        }
        {
            choice = NewTemplate(ChoiceName);
            float step = choiceHeight / 4f;
            BoxCollider2D c = choice.AddComponent<BoxCollider2D>();
            c.isTrigger = true;
            c.size = new Vector2(step * 0.95f, choiceHeight * 0.95f);
            AddSprite(choice, "Sprite", DoodleArt.MultipleChoice(choiceHeight), layer, order);
            EnemyMultipleChoice e = choice.AddComponent<EnemyMultipleChoice>();
            e.mark = AddSprite(choice, "Mark", DoodleArt.ChoiceMark(step * 0.86f), layer, order + 1);
            e.smoke = smoke;
            e.health = choiceHealth;
            e.money = choiceMoney;
            e.bullet = straight != null ? straight : any;
            e.boxStep = step;
            e.wanderSpeed = 0.6f;
        }
    }

    static GameObject NewTemplate(string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(holder.transform, false);
        go.tag = "Enemy";
        Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        return go;
    }

    static SpriteRenderer AddSprite(GameObject parent, string name, Sprite sprite, int layer, int order)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerID = layer;
        sr.sortingOrder = order;
        return sr;
    }
}
