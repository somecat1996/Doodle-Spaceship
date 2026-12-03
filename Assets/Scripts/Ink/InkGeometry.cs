using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 墨线玩法用到的纯几何工具函数（不依赖场景状态）。
/// </summary>
public static class InkGeometry
{
    /// <summary>二维叉积 a×b。</summary>
    public static float Cross(Vector2 a, Vector2 b)
    {
        return a.x * b.y - a.y * b.x;
    }

    /// <summary>
    /// 线段 p1p2 与 q1q2 求交。平行/共线视为不相交。
    /// t 为交点在 p1p2 上的参数（0~1）。
    /// </summary>
    public static bool SegmentIntersect(Vector2 p1, Vector2 p2, Vector2 q1, Vector2 q2, out Vector2 hit, out float t)
    {
        hit = Vector2.zero;
        t = 0f;
        Vector2 r = p2 - p1;
        Vector2 s = q2 - q1;
        float denom = Cross(r, s);
        if (Mathf.Abs(denom) < 1e-8f)
            return false;

        Vector2 qp = q1 - p1;
        t = Cross(qp, s) / denom;
        float u = Cross(qp, r) / denom;
        if (t < 0f || t > 1f || u < 0f || u > 1f)
            return false;

        hit = p1 + r * t;
        return true;
    }

    /// <summary>射线法判断点是否在多边形内（多边形首尾自动闭合）。</summary>
    public static bool PointInPolygon(Vector2 p, List<Vector2> poly)
    {
        bool inside = false;
        int n = poly.Count;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            Vector2 pi = poly[i];
            Vector2 pj = poly[j];
            if ((pi.y > p.y) != (pj.y > p.y) &&
                p.x < (pj.x - pi.x) * (p.y - pi.y) / (pj.y - pi.y) + pi.x)
            {
                inside = !inside;
            }
        }
        return inside;
    }

    /// <summary>多边形面积（鞋带公式，取绝对值）。</summary>
    public static float PolygonArea(List<Vector2> poly)
    {
        float sum = 0f;
        int n = poly.Count;
        for (int i = 0, j = n - 1; i < n; j = i++)
            sum += Cross(poly[j], poly[i]);
        return Mathf.Abs(sum) * 0.5f;
    }

    /// <summary>闭合多边形周长。</summary>
    public static float PolygonPerimeter(List<Vector2> poly)
    {
        float sum = 0f;
        int n = poly.Count;
        for (int i = 0, j = n - 1; i < n; j = i++)
            sum += (poly[i] - poly[j]).magnitude;
        return sum;
    }

    /// <summary>点到闭合多边形边界的最短距离。</summary>
    public static float DistanceToPolygonEdge(Vector2 p, List<Vector2> poly)
    {
        float best = float.MaxValue;
        int n = poly.Count;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            float t;
            Vector2 c = ClosestPointOnSegment(p, poly[j], poly[i], out t);
            best = Mathf.Min(best, (p - c).sqrMagnitude);
        }
        return Mathf.Sqrt(best);
    }

    /// <summary>点 p 到线段 ab 的最近点，t 为参数（0~1）。</summary>
    public static Vector2 ClosestPointOnSegment(Vector2 p, Vector2 a, Vector2 b, out float t)
    {
        Vector2 ab = b - a;
        float len2 = ab.sqrMagnitude;
        if (len2 < 1e-10f)
        {
            t = 0f;
            return a;
        }
        t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / len2);
        return a + ab * t;
    }
}
