using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 额外敌人名单：不改场景就能把新敌人接入刷怪。
/// 名单资源放在 Resources/ExtraEnemies.asset，GameController 初始化刷怪时调用 Merge，
/// 把名单里的预制体追加到 enemyList 末尾（按预制体名称去重：场景里已经手动加过的不会重复）。
/// 解锁时间和权重仍然按名称走 SpawnSettings 的规则表。
/// </summary>
[CreateAssetMenu(fileName = "ExtraEnemies", menuName = "Doodle/Extra Enemy Roster")]
public class ExtraEnemyRoster : ScriptableObject
{
    /// <summary>Resources 下的资源路径（不含扩展名）。</summary>
    public const string ResourcePath = "ExtraEnemies";

    [Tooltip("追加到 GameController.enemyList 末尾的敌人预制体")]
    public GameObject[] enemies = new GameObject[0];

    /// <summary>返回合并后的新数组；找不到名单资源时原样返回。</summary>
    public static GameObject[] Merge(GameObject[] list)
    {
        ExtraEnemyRoster roster = Resources.Load<ExtraEnemyRoster>(ResourcePath);
        if (roster == null || roster.enemies == null || roster.enemies.Length == 0) return list;

        List<GameObject> result = new List<GameObject>();
        HashSet<string> names = new HashSet<string>();
        if (list != null)
            foreach (GameObject e in list)
            {
                result.Add(e);
                if (e != null) names.Add(e.name);
            }
        foreach (GameObject e in roster.enemies)
        {
            if (e == null || names.Contains(e.name)) continue;
            names.Add(e.name);
            result.Add(e);
        }
        return result.ToArray();
    }
}
