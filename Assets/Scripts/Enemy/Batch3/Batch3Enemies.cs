using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 第三批敌人（修正液怪 White-Out、计算器怪 Calculator、胶水怪 Glue Stick，T13）的模板工厂。
/// 做法和 Batch2Enemies 一样：没有预制体，第一次初始化刷怪时用代码生成模板，挂在未激活、DontDestroyOnLoad 的父物体下，
/// 追加到 GameController.enemyList（ExtraEnemyRoster.Merge 调用）。子弹、烟雾、排序层借用已有敌人的预制体。
/// 解锁时间和权重在 SpawnSettings.DefaultRules；只从第 2 页开始出现（SpawnSettings.MinPage）。
/// </summary>
public static class Batch3Enemies
{
    public const string WhiteOutName = "WhiteOut";
    public const string CalculatorName = "Calculator";
    public const string GlueStickName = "GlueStick";
    public const string PuddleName = "WhiteOutPuddle";

    /// <summary>三种敌人的名字（图鉴、刷怪表用）。</summary>
    public static readonly string[] Names = { WhiteOutName, CalculatorName, GlueStickName };

    public static float sizeScale = 0.7f;
    public static float whiteOutSize = 0.95f;
    public static float calculatorSize = 0.9f;
    public static float glueSize = 0.9f;

    public static int whiteOutHealth = 3;
    public static int whiteOutMoney = 12;
    public static int calculatorHealth = 3;
    public static int calculatorMoney = 14;
    public static int glueHealth = 2;
    public static int glueMoney = 10;

    static GameObject holder;
    static GameObject whiteOutTemplate, calculatorTemplate, glueTemplate, puddleTemplate;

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
        foreach (GameObject t in new[] { whiteOutTemplate, calculatorTemplate, glueTemplate })
        {
            if (t == null || names.Contains(t.name)) continue;
            names.Add(t.name);
            result.Add(t);
        }
        return result.ToArray();
    }

    static void EnsureTemplates(GameObject[] source)
    {
        if (holder != null && whiteOutTemplate != null && calculatorTemplate != null && glueTemplate != null && puddleTemplate != null)
            return;
        if (holder != null) Object.Destroy(holder);

        holder = new GameObject("[Batch3EnemyTemplates]");
        holder.SetActive(false);
        Object.DontDestroyOnLoad(holder);

        GameObject straightBullet, anyBullet, smoke;
        int sortingLayer, sortingOrder;
        Batch2Enemies.FindBorrowedAssets(source, out straightBullet, out anyBullet, out smoke, out sortingLayer, out sortingOrder);
        GameObject bullet = straightBullet != null ? straightBullet : anyBullet;
        if (bullet == null) Debug.LogWarning("[Batch3Enemies] No bullet prefab found in enemyList; White-Out and Calculator will not shoot.");

        float k = sizeScale;
        GlueTrail.Configure(DoodleArt.GlueBlob(1f), sortingLayer, sortingOrder - 2);

        // ---- 修正液水洼（在敌人下面、墨线下面）----
        {
            GameObject go = new GameObject(PuddleName);
            go.transform.SetParent(holder.transform, false);
            GameObject s = new GameObject("Sprite");
            s.transform.SetParent(go.transform, false);
            SpriteRenderer sr = s.AddComponent<SpriteRenderer>();
            sr.sprite = DoodleArt.WhiteOutPuddle(1f);
            sr.sortingLayerID = sortingLayer;
            sr.sortingOrder = sortingOrder - 1;
            go.AddComponent<WhiteOutPuddle>();
            puddleTemplate = go;
        }

        // ---- 修正液怪 ----
        {
            GameObject go = NewTemplate(WhiteOutName);
            AddBody(go, whiteOutSize * k * 0.3f);
            AddSprite(go, "Sprite", DoodleArt.WhiteOut(whiteOutSize * k), sortingLayer, sortingOrder);
            EnemyWhiteOut e = go.AddComponent<EnemyWhiteOut>();
            e.smoke = smoke;
            e.health = whiteOutHealth;
            e.money = whiteOutMoney;
            e.bullet = bullet;
            e.puddlePrefab = puddleTemplate;
            e.wanderSpeed = 0.9f;
            whiteOutTemplate = go;
        }

        // ---- 计算器怪 ----
        {
            GameObject go = NewTemplate(CalculatorName);
            AddBody(go, calculatorSize * k * 0.32f);
            AddSprite(go, "Sprite", DoodleArt.Calculator(calculatorSize * k), sortingLayer, sortingOrder);
            EnemyCalculator e = go.AddComponent<EnemyCalculator>();
            e.smoke = smoke;
            e.health = calculatorHealth;
            e.money = calculatorMoney;
            e.bullet = bullet;
            e.dotSprite = DoodleArt.Dot(0.035f);
            e.previewOffset = new Vector2(0f, calculatorSize * k * 0.24f);
            e.previewSpacing = calculatorSize * k * 0.07f;
            e.wanderSpeed = 0.8f;
            calculatorTemplate = go;
        }

        // ---- 胶水怪 ----
        {
            GameObject go = NewTemplate(GlueStickName);
            AddBody(go, glueSize * k * 0.28f);
            AddSprite(go, "Sprite", DoodleArt.GlueStick(glueSize * k), sortingLayer, sortingOrder);
            EnemyGlueStick e = go.AddComponent<EnemyGlueStick>();
            e.smoke = smoke;
            e.health = glueHealth;
            e.money = glueMoney;
            e.wanderSpeed = 1.5f;
            e.wanderRetarget = 2.5f;
            glueTemplate = go;
        }
    }

    static GameObject NewTemplate(string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(holder.transform, false);
        go.tag = "Enemy";
        return go;
    }

    static void AddBody(GameObject go, float radius)
    {
        Rigidbody2D rb = go.AddComponent<Rigidbody2D>();
        rb.gravityScale = 0f;
        rb.freezeRotation = true;
        CircleCollider2D c = go.AddComponent<CircleCollider2D>();
        c.isTrigger = true;
        c.radius = radius;
    }

    static SpriteRenderer AddSprite(GameObject parent, string name, Sprite sprite, int sortingLayer, int sortingOrder)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.layer = parent.layer;
        SpriteRenderer sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingLayerID = sortingLayer;
        sr.sortingOrder = sortingOrder;
        return sr;
    }
}
