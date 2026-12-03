using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 橡皮怪擦掉一笔墨线时的残影：复制那一笔的形状，变灰、变细并淡出，然后自毁。
/// 纯表现，没有碰撞。
/// </summary>
public class InkEraseFx : MonoBehaviour
{
    LineRenderer line;
    float duration;
    float timer;
    float startWidth;
    Color color;

    /// <summary>按给定折线生成一个淡出残影。source 为被擦掉那一笔的 LineRenderer（可为 null），用于复制宽度和排序。</summary>
    public static void Spawn(List<Vector2> points, LineRenderer source, Color color, float duration)
    {
        if (points == null || points.Count < 2) return;

        GameObject go = new GameObject("InkEraseFx");
        InkEraseFx fx = go.AddComponent<InkEraseFx>();
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.numCapVertices = 3;
        lr.numCornerVertices = 2;

        InkSystem ink = InkSystem.Instance;
        if (source != null)
        {
            lr.sharedMaterial = source.sharedMaterial;
            lr.widthMultiplier = source.widthMultiplier;
            lr.sortingLayerID = source.sortingLayerID;
            lr.sortingOrder = source.sortingOrder;
        }
        else if (ink != null)
        {
            lr.sharedMaterial = ink.LineMaterial;
            lr.widthMultiplier = ink.lineWidth;
        }

        lr.positionCount = points.Count;
        for (int i = 0; i < points.Count; i++)
            lr.SetPosition(i, points[i]);
        lr.startColor = color;
        lr.endColor = color;

        fx.line = lr;
        fx.color = color;
        fx.startWidth = lr.widthMultiplier;
        fx.duration = Mathf.Max(0.01f, duration);
    }

    void Update()
    {
        timer += Time.deltaTime;
        float k = timer / duration;
        if (k >= 1f || line == null)
        {
            Destroy(gameObject);
            return;
        }
        Color c = color;
        c.a *= 1f - k;
        line.startColor = c;
        line.endColor = c;
        line.widthMultiplier = startWidth * (1f + 0.8f * k); // 擦散开的感觉
    }
}
