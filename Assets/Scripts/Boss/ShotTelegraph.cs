using UnityEngine;

/// <summary>
/// 开火预警（T22）：一个从大缩到小的圆圈 + 一条指向目标的细瞄准线，开火前显示，开火时隐藏。
/// 用两个 LineRenderer 画（不需要贴图）。由开火方每帧调用 Show(进度 0..1)，开火 / 中断时调用 Hide。
/// 挂在开火方的子物体上，跟着开火方一起销毁。
/// </summary>
public class ShotTelegraph : MonoBehaviour
{
    const int RingPoints = 24;

    LineRenderer ring;
    LineRenderer[] aims = new LineRenderer[0];
    Color color = new Color(0.9f, 0.15f, 0.1f, 1f);
    float radius = 0.3f;
    float aimLength = 3.5f;

    /// <summary>创建在 parent 下。aimCount = 同时显示几条瞄准线（扇形弹幕用多条）。</summary>
    public static ShotTelegraph Create(Transform parent, Material mat, int sortingLayerId, int sortingOrder, float radius, int aimCount = 1)
    {
        GameObject go = new GameObject("ShotTelegraph");
        go.transform.SetParent(parent, false);
        ShotTelegraph t = go.AddComponent<ShotTelegraph>();
        t.radius = Mathf.Max(0.05f, radius);
        t.ring = NewLine(go.transform, "Ring", mat, sortingLayerId, sortingOrder, true, RingPoints);
        t.aims = new LineRenderer[Mathf.Max(0, aimCount)];
        for (int i = 0; i < t.aims.Length; i++)
            t.aims[i] = NewLine(go.transform, "Aim" + i, mat, sortingLayerId, sortingOrder, false, 2);
        t.Hide();
        return t;
    }

    static LineRenderer NewLine(Transform parent, string name, Material mat, int layer, int order, bool loop, int points)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = mat;
        lr.useWorldSpace = true;
        lr.loop = loop;
        lr.positionCount = points;
        lr.numCapVertices = 2;
        lr.sortingLayerID = layer;
        lr.sortingOrder = order;
        lr.enabled = false;
        return lr;
    }

    public void SetStyle(Color c, float aimLen)
    {
        color = c;
        aimLength = Mathf.Max(0f, aimLen);
    }

    /// <summary>
    /// 显示预警：center 是开火点，dir 是瞄准方向（第 i 条线再偏 angles[i] 度；angles 为 null 时全部沿 dir），
    /// k 是进度（0 = 刚开始，1 = 马上开火）：圆圈从 2.4 倍缩到 1 倍，颜色变深，瞄准线变实。
    /// </summary>
    public void Show(Vector2 center, Vector2 dir, float k, float[] angles = null)
    {
        k = Mathf.Clamp01(k);
        if (ring != null)
        {
            ring.enabled = true;
            float r = radius * Mathf.Lerp(2.4f, 1f, k * k);
            for (int i = 0; i < RingPoints; i++)
            {
                float a = i * Mathf.PI * 2f / RingPoints;
                ring.SetPosition(i, new Vector3(center.x + Mathf.Cos(a) * r, center.y + Mathf.Sin(a) * r, 0f));
            }
            Color c = color;
            c.a = Mathf.Lerp(0.25f, 0.95f, k);
            ring.startColor = ring.endColor = c;
            ring.startWidth = ring.endWidth = Mathf.Lerp(0.03f, 0.07f, k);
        }
        if (dir.sqrMagnitude < 1e-8f) dir = Vector2.down;
        dir.Normalize();
        for (int i = 0; i < aims.Length; i++)
        {
            LineRenderer lr = aims[i];
            if (lr == null) continue;
            bool on = aimLength > 0f && (angles == null ? i == 0 : i < angles.Length);
            lr.enabled = on;
            if (!on) continue;
            Vector2 d = angles == null ? dir : (Vector2)(Quaternion.Euler(0f, 0f, angles[i]) * dir);
            Vector2 from = center + d * radius;
            lr.SetPosition(0, new Vector3(from.x, from.y, 0f));
            Vector2 to = from + d * aimLength;
            lr.SetPosition(1, new Vector3(to.x, to.y, 0f));
            Color s = color, e = color;
            s.a = Mathf.Lerp(0.15f, 0.55f, k);
            e.a = 0f;
            lr.startColor = s;
            lr.endColor = e;
            lr.startWidth = lr.endWidth = 0.035f;
        }
    }

    public void Hide()
    {
        if (ring != null) ring.enabled = false;
        for (int i = 0; i < aims.Length; i++)
            if (aims[i] != null) aims[i].enabled = false;
    }
}
