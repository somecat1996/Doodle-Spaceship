using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 激光折线计算（从 EnemyLaser 提取出来，激光敌人和铅笔母舰的直尺激光共用）：
/// 从 origin 沿 dir 射出，最长 length；碰到墨线（InkSystem.RaycastInk）按法线反射，最多反射 maxInkBounces 次，
/// 反射次数用完后被墨线挡住。各种笔的表现由 RaycastInk 决定：钢笔的线不挡激光（直接穿过），
/// 荧光笔、修正带、铅笔的线都按线的法线反射。
/// </summary>
public static class LaserPath
{
    /// <summary>把折线顶点写进 path（会先清空）。第一个点是 origin。</summary>
    public static void Build(Vector2 origin, Vector2 dir, float length, int maxInkBounces, List<Vector2> path)
    {
        path.Clear();
        float remain = length;
        path.Add(origin);
        if (dir.sqrMagnitude < 1e-8f) dir = Vector2.right;
        dir = dir.normalized;

        InkSystem ink = InkSystem.Instance;
        for (int bounce = 0; bounce <= maxInkBounces && remain > 0f; bounce++)
        {
            float d;
            Vector2 n;
            if (ink != null && ink.RaycastInk(origin, dir, remain, out d, out n))
            {
                Vector2 hit = origin + dir * d;
                path.Add(hit);
                remain -= d;
                if (bounce == maxInkBounces) return; // 反射次数用完，被墨线挡住
                dir = Vector2.Reflect(dir, n).normalized;
                origin = hit + n * 0.01f;
            }
            else
            {
                path.Add(origin + dir * remain);
                return;
            }
        }
    }

    /// <summary>点到线段的距离。</summary>
    public static float DistanceToSegment(Vector2 p, Vector2 a, Vector2 b)
    {
        Vector2 ab = b - a;
        float len2 = ab.sqrMagnitude;
        float t = len2 > 1e-8f ? Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2) : 0f;
        return (p - (a + ab * t)).magnitude;
    }
}
