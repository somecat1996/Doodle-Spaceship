using UnityEngine;

/// <summary>
/// 辣条（T35）：墨线不反弹子弹（子弹直接穿过，同钢笔），也不反射激光和 Dog（ReflectsRaycasts = false）；墨线本身不伤敌人。
/// 它的作用在画圈：圈住的普通敌人不受伤，按倒戈名额倒戈（InkSystem.ResolveLoop → RunManager.FlipEnemiesInLoop）。
/// 外观：红油色主线 + 深红描边 + 中间一道油亮的高光，像一根辣条（参数在 InkPens.spicyXxx）。
/// </summary>
public class SpicyStripPenEffect : InkPenEffect
{
    LineRenderer line;
    LineRenderer edge;
    LineRenderer sheen;

    public override bool ReflectsRaycasts { get { return false; } }

    protected override void Setup()
    {
        line = GetComponent<LineRenderer>();
        InkSystem owner = InkSystem.Instance;
        if (line == null || owner == null || pens == null) return;
        edge = NewLine("SpicyEdge", owner, line.sortingOrder - 1, pens.spicyEdgeColor);
        sheen = NewLine("SpicySheen", owner, line.sortingOrder + 1, pens.spicySheenColor);
    }

    LineRenderer NewLine(string name, InkSystem owner, int order, Color c)
    {
        GameObject go = new GameObject(name);
        go.layer = gameObject.layer;
        go.transform.SetParent(transform, false);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.material = owner.LineMaterial;
        lr.numCapVertices = line.numCapVertices;
        lr.numCornerVertices = line.numCornerVertices;
        lr.sortingLayerID = line.sortingLayerID;
        lr.sortingOrder = order;
        lr.startColor = lr.endColor = c;
        lr.positionCount = 0;
        return lr;
    }

    void LateUpdate()
    {
        if (line == null || pens == null) return;
        // 跟随主线的形状、粗细和淡出
        float fade = stroke != null ? line.startColor.a / Mathf.Max(1e-4f, stroke.BaseColor.a) : 1f;
        Copy(edge, 1f + pens.spicyEdgeExtra, pens.spicyEdgeColor, fade);
        Copy(sheen, Mathf.Clamp01(pens.spicySheenWidth), pens.spicySheenColor, fade);
    }

    void Copy(LineRenderer lr, float widthMult, Color c, float fade)
    {
        if (lr == null) return;
        int n = line.positionCount;
        if (lr.positionCount != n) lr.positionCount = n;
        for (int i = 0; i < n; i++) lr.SetPosition(i, line.GetPosition(i));
        lr.widthCurve = line.widthCurve;
        lr.widthMultiplier = line.widthMultiplier * widthMult;
        c.a *= fade;
        lr.startColor = lr.endColor = c;
    }
}
