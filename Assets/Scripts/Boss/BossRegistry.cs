using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 生成 Boss 时 PageDirector 传给工厂的上下文。
/// </summary>
public struct BossSpawnContext
{
    /// <summary>发起生成的 PageDirector（工厂可以读它的 Boss 相关参数）。</summary>
    public PageDirector director;
    /// <summary>当前页序号（从 0 开始）。</summary>
    public int pageIndex;
    /// <summary>按页放大后的通用血量：bossBaseHealth × healthMultiplier。</summary>
    public int scaledHealth;
    /// <summary>本页的血量倍率：1 + bossHealthGrowthPerPage × 页序号。</summary>
    public float healthMultiplier;
    /// <summary>敌人活动范围（GameController.endRange）。</summary>
    public Rect area;
    /// <summary>活动范围向内收缩 bossSweepMargin 后的范围。</summary>
    public Rect sweep;
    /// <summary>屏幕上沿外的入场高度（世界坐标 y）。</summary>
    public float entryY;
    /// <summary>按名称在 GameController.enemyList 里查找敌人预制体（找不到返回 null 并打警告）。</summary>
    public Func<string, GameObject> findEnemyPrefab;

    public GameObject FindEnemyPrefab(string prefabName)
    {
        return findEnemyPrefab != null && !string.IsNullOrEmpty(prefabName) ? findEnemyPrefab(prefabName) : null;
    }
}

/// <summary>
/// 按 id 生成 Boss。PageConfig.bossId 填这里注册过的 id；新 Boss 在静态构造里加一行 Register 即可。
/// 未知 id 时退回 Eraser King 并打警告，保证不会卡关。
/// </summary>
public static class BossRegistry
{
    public const string EraserKingId = "EraserKing";
    public const string InklingId = "Inkling";
    public const string PencilCarrierId = "PencilCarrier";
    public const string RedPenGraderId = "RedPenGrader";

    static readonly Dictionary<string, Func<BossSpawnContext, PageBoss>> factories =
        new Dictionary<string, Func<BossSpawnContext, PageBoss>>(StringComparer.OrdinalIgnoreCase);

    static BossRegistry()
    {
        Register(EraserKingId, EraserKing.Spawn);
        Register(InklingId, Inkling.Spawn);
        Register(PencilCarrierId, PencilCarrier.Spawn);
        Register(RedPenGraderId, RedPenGrader.Spawn); // T29：默认不出现，见 Page4Options
    }

    /// <summary>注册（或替换）一个 Boss 工厂：id 填到 PageConfig.bossId 就会在那一页生成这个 Boss。</summary>
    public static void Register(string id, Func<BossSpawnContext, PageBoss> factory)
    {
        if (string.IsNullOrEmpty(id) || factory == null) return;
        factories[id] = factory;
    }

    public static bool IsKnown(string id)
    {
        return !string.IsNullOrEmpty(id) && factories.ContainsKey(id);
    }

    public static IEnumerable<string> Ids { get { return factories.Keys; } }

    public static PageBoss Spawn(string id, BossSpawnContext ctx)
    {
        Func<BossSpawnContext, PageBoss> f;
        if (string.IsNullOrEmpty(id) || !factories.TryGetValue(id, out f))
        {
            Debug.LogWarning("[BossRegistry] Unknown boss id '" + id + "', falling back to " + EraserKingId + ".");
            f = factories[EraserKingId];
        }
        return f(ctx);
    }
}
