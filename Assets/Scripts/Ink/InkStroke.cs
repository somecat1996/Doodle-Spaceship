using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 一笔墨线：负责显示（LineRenderer）、碰撞（EdgeCollider2D，Trigger）、
/// 画完后的留存与淡出，以及对敌方子弹的反弹。
/// 由 InkSystem 创建和驱动，不需要手动挂到场景里。
/// </summary>
public class InkStroke : MonoBehaviour
{
    InkSystem owner;
    readonly List<Vector2> points = new List<Vector2>();

    LineRenderer line;
    EdgeCollider2D edge;

    bool finished;          // 是否已画完（开始计算留存时间）
    float timer;            // 画完后经过的时间
    float lifetime;         // 画完后的总留存时间
    float fadeDuration;     // 末尾淡出时长
    Color baseColor;

    bool hasTip;            // 正在画时，笔尖（飞船当前位置）作为显示用的最后一个点
    Vector2 tip;

    // 笔迹粗细（仅影响显示，碰撞半径不变）
    readonly List<float> widths = new List<float>();
    bool varyWidth;         // 是否按每个点的粗细生成 widthCurve
    AnimationCurve widthCurve;
    Keyframe[] widthKeys;

    // 图钉固定（图钉怪 Thumbtack）：被压住期间不计留存时间、不淡出
    int pinCount;

    /// <summary>是否被图钉压住（压住期间不淡出）。</summary>
    public bool IsPinned { get { return pinCount > 0; } }
    /// <summary>压住这一笔（可叠加，每次 Pin 要对应一次 Unpin）。</summary>
    public void Pin() { pinCount++; }
    /// <summary>松开一次压住。</summary>
    public void Unpin() { if (pinCount > 0) pinCount--; }

    // 笔（局内 Pen 槽）：创建时按 InkSystem.CurrentPen 决定外观和效果
    PenType pen = PenType.Pencil;
    PenStyle style;
    InkPenEffect effect;

    public List<Vector2> Points { get { return points; } }
    public int Count { get { return points.Count; } }
    /// <summary>是否是可碰撞的墨线（画圈闪光不算）。</summary>
    public bool IsSolid { get { return edge != null && points.Count >= 2; } }
    public Vector2 LastPoint { get { return points[points.Count - 1]; } }
    /// <summary>这一笔用的笔。</summary>
    public PenType Pen { get { return pen; } }
    /// <summary>这一笔的笔参数（留存时间、墨水消耗倍率等）；画圈闪光为 null。</summary>
    public PenStyle Style { get { return style; } }
    /// <summary>是否已画完（开始留存计时）。</summary>
    public bool IsFinished { get { return finished; } }
    public Color BaseColor { get { return baseColor; } }
    /// <summary>激光、Dog 冲刺（InkSystem.RaycastInk）是否会被这笔反射；钢笔不会。</summary>
    public bool ReflectsRaycasts { get { return effect == null || effect.ReflectsRaycasts; } }

    /// <summary>创建一笔可碰撞的墨线。</summary>
    public static InkStroke Create(InkSystem owner, Vector2 start)
    {
        PenType pen = owner.CurrentPen;
        PenStyle style = owner.Pens != null ? owner.Pens.Style(pen) : null;
        Color color = owner.inkColor; // Pencil 沿用 InkSystem 的墨色
        float width = owner.lineWidth;
        if (style != null)
        {
            if (pen != PenType.Pencil) color = style.color;
            width *= style.widthMult;
        }
        InkStroke s = CreateBase(owner, "InkStroke", color, width, false);
        s.pen = pen;
        s.style = style;

        // 笔迹质感：贴程序生成的墨迹纹理，沿线平铺
        if (owner.InkMaterial != null && (style == null || style.useInkTexture))
        {
            s.line.material = owner.InkMaterial;
            s.line.textureMode = LineTextureMode.Tile;
            s.line.textureScale = new Vector2(1f / Mathf.Max(0.01f, owner.inkTextureTileLength), 1f);
        }
        s.varyWidth = owner.widthBySpeed || owner.strokeTaper > 0f;

        // 碰撞：静态 EdgeCollider2D（子弹是 Dynamic 刚体，可以触发 Trigger 回调）
        s.edge = s.gameObject.AddComponent<EdgeCollider2D>();
        s.edge.isTrigger = true;
        s.edge.edgeRadius = owner.edgeRadius * (style != null ? style.colliderMult : 1f);
        s.edge.enabled = false; // 少于 2 个点时不启用

        s.points.Add(start);
        s.widths.Add(1f);
        s.RefreshLine();

        // 笔的效果组件（反弹 / 伤敌 / 吸附滑行 / 实墙）
        if (owner.Pens != null)
            s.effect = InkPenEffect.Attach(s, pen, owner.Pens);
        return s;
    }

    /// <summary>创建一个画圈成功时的闪光轮廓（无碰撞，立即开始淡出）。</summary>
    public static InkStroke CreateFlash(InkSystem owner, List<Vector2> polygon)
    {
        InkStroke s = CreateBase(owner, "InkLoopFlash", owner.loopFlashColor, owner.lineWidth * 1.8f, true);
        s.points.AddRange(polygon);
        s.RefreshLine();
        s.Finish(owner.loopFlashDuration, owner.loopFlashDuration);
        return s;
    }

    static InkStroke CreateBase(InkSystem owner, string name, Color color, float width, bool loop)
    {
        GameObject go = new GameObject(name);
        // 放到独立层：飞船上的 CinemachineCollisionImpulseSource 只对 Default 层触发震动，
        // 墨线在 Default 层会导致飞船碰到墨线就震屏（进而让画线和飞船位置偏移）
        go.layer = owner.strokeLayer;
        go.transform.SetParent(owner.transform, false);
        go.transform.position = Vector3.zero;   // 保证本地坐标 = 世界坐标
        go.transform.rotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        InkStroke s = go.AddComponent<InkStroke>();
        s.owner = owner;
        s.baseColor = color;

        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.loop = loop;
        lr.material = owner.LineMaterial;
        lr.widthMultiplier = width;
        lr.numCapVertices = 3;
        lr.numCornerVertices = 2;
        lr.startColor = color;
        lr.endColor = color;
        lr.positionCount = 0;
        if (owner.SortingLayerId.HasValue)
            lr.sortingLayerID = owner.SortingLayerId.Value;
        lr.sortingOrder = owner.sortingOrder;
        s.line = lr;
        return s;
    }

    /// <summary>追加一个采样点并同步碰撞体（粗细沿用上一个点）。</summary>
    public void AddPoint(Vector2 p)
    {
        AddPoint(p, widths.Count > 0 ? widths[widths.Count - 1] : 1f);
    }

    /// <summary>追加一个采样点并同步碰撞体；widthScale 为该点的显示粗细倍率（不影响碰撞）。</summary>
    public void AddPoint(Vector2 p, float widthScale)
    {
        points.Add(p);
        widths.Add(widthScale);
        if (edge != null && points.Count >= 2)
        {
            edge.points = points.ToArray();
            edge.enabled = true;
        }
        RefreshLine();
    }

    // ---------------- 局内模组（第三批） ----------------

    /// <summary>是否已被拉直成线段（Ruler &amp; Compass）。</summary>
    public bool IsStraight { get; private set; }

    /// <summary>第 i 个采样点的显示粗细倍率（Carbon Copy 复制笔画用）。</summary>
    public float WidthAt(int i)
    {
        return i >= 0 && i < widths.Count ? widths[i] : 1f;
    }

    /// <summary>
    /// 把整笔拉直成起点→终点的线段（Ruler &amp; Compass），按 spacing 重新等距采样，
    /// 碰撞体和显示同步更新。太短（起终点几乎重合）时不处理，返回 false。
    /// </summary>
    public bool Straighten(float spacing)
    {
        if (points.Count < 2) return false;
        Vector2 a = points[0], b = points[points.Count - 1];
        float len = (b - a).magnitude;
        if (len < 1e-3f) return false;

        float avgWidth = 0f;
        foreach (float w in widths) avgWidth += w;
        avgWidth = widths.Count > 0 ? avgWidth / widths.Count : 1f;

        int n = Mathf.Max(2, Mathf.CeilToInt(len / Mathf.Max(0.01f, spacing)) + 1);
        points.Clear();
        widths.Clear();
        for (int i = 0; i < n; i++)
        {
            points.Add(Vector2.Lerp(a, b, i / (float)(n - 1)));
            widths.Add(avgWidth);
        }
        hasTip = false;
        IsStraight = true;
        if (edge != null)
        {
            edge.points = points.ToArray();
            edge.enabled = true;
        }
        RefreshLine();
        return true;
    }

    /// <summary>设置显示用的笔尖位置（不参与碰撞）。</summary>
    public void SetTip(Vector2 p)
    {
        hasTip = true;
        tip = p;
        RefreshLine();
    }

    /// <summary>结束这一笔，开始留存计时。</summary>
    public void Finish(float life, float fade)
    {
        if (finished) return;
        finished = true;
        hasTip = false;
        timer = 0f;
        lifetime = life;
        fadeDuration = Mathf.Max(0.0001f, fade);
        RefreshLine();

        // 只有一个点的笔画没有意义，直接销毁
        if (points.Count < 2)
            Destroy(gameObject);
    }

    void RefreshLine()
    {
        if (line == null) return;
        bool showTip = hasTip && (tip - points[points.Count - 1]).sqrMagnitude > 1e-4f;
        int n = points.Count + (showTip ? 1 : 0);
        line.positionCount = n;
        for (int i = 0; i < points.Count; i++)
            line.SetPosition(i, points[i]);
        if (showTip)
            line.SetPosition(n - 1, tip);
        if (varyWidth && widths.Count == points.Count)
            RefreshWidth(n, showTip);
    }

    /// <summary>
    /// 按每个点的粗细倍率生成 LineRenderer.widthCurve。
    /// 采样点等间距，所以用点序号的比例近似曲线时间。起笔（以及画完后的收笔）略微收细，像笔尖落纸/提笔。
    /// </summary>
    void RefreshWidth(int n, bool showTip)
    {
        if (n < 2)
        {
            line.widthCurve = AnimationCurve.Constant(0f, 1f, 1f);
            return;
        }
        if (widthKeys == null || widthKeys.Length != n)
            widthKeys = new Keyframe[n];
        if (widthCurve == null)
            widthCurve = new AnimationCurve();

        float taper = owner != null ? Mathf.Clamp01(owner.strokeTaper) : 0f;
        float inv = 1f / (n - 1);
        for (int i = 0; i < n; i++)
        {
            float w = i < widths.Count ? widths[i] : widths[widths.Count - 1]; // 笔尖沿用最后一个点
            if (i == 0) w *= 1f - taper;                     // 起笔
            if (i == n - 1 && finished) w *= 1f - taper;     // 收笔（画完后）
            widthKeys[i] = new Keyframe(i * inv, w);
        }
        // 线性切线，避免关键帧之间鼓包
        for (int i = 0; i < n; i++)
        {
            int a = Mathf.Max(0, i - 1), b = Mathf.Min(n - 1, i + 1);
            float slope = (widthKeys[b].value - widthKeys[a].value) / Mathf.Max(1e-5f, widthKeys[b].time - widthKeys[a].time);
            widthKeys[i].inTangent = slope;
            widthKeys[i].outTangent = slope;
        }
        widthCurve.keys = widthKeys;
        line.widthCurve = widthCurve;
    }

    void Update()
    {
        if (!finished) return;

        if (pinCount > 0)
        {
            // 被图钉压住：计时暂停，恢复不透明
            line.startColor = baseColor;
            line.endColor = baseColor;
            return;
        }

        timer += Time.deltaTime;
        float remain = lifetime - timer;
        if (remain <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        // 最后 fadeDuration 秒逐渐透明
        float alpha = remain < fadeDuration ? remain / fadeDuration : 1f;
        Color c = baseColor;
        c.a *= alpha;
        line.startColor = c;
        line.endColor = c;
    }

    // ---------------- 子弹反弹 ----------------

    // 碰撞交给笔的效果组件；没有效果组件时按原来的行为反弹
    void OnTriggerEnter2D(Collider2D other)
    {
        if (effect != null) effect.OnInkTrigger(other);
        else TryReflect(other);
    }

    void OnTriggerStay2D(Collider2D other)
    {
        if (effect != null) effect.OnInkTrigger(other);
        else TryReflect(other);
    }

    /// <summary>按墨线法线反弹子弹（Pencil 的效果）。</summary>
    public void TryReflect(Collider2D other)
    {
        if (owner == null || !owner.inkEnabled || points.Count < 2) return;

        Rigidbody2D rb = other.attachedRigidbody;
        // TryGetComponent：碰到的大多是敌人、飞船等非子弹刚体，GetComponent 找不到时在编辑器里会分配内存
        BasicBullet bullet;
        if (rb != null) rb.TryGetComponent(out bullet);
        else bullet = other.GetComponentInParent<BasicBullet>();
        if (bullet == null || bullet.IsReflectLocked()) return;
        if (rb == null) rb = bullet.GetComponent<Rigidbody2D>();
        if (rb == null) return;

        Vector2 pos = rb.position;
        Vector2 vel = rb.linearVelocity;
        if (vel.sqrMagnitude < 1e-6f) return;

        // 找到离子弹最近的线段
        int best = 0;
        float bestDist = float.MaxValue;
        float bestT = 0f;
        Vector2 bestPoint = points[0];
        for (int i = 0; i < points.Count - 1; i++)
        {
            float t;
            Vector2 c = InkGeometry.ClosestPointOnSegment(pos, points[i], points[i + 1], out t);
            float d = (pos - c).sqrMagnitude;
            if (d < bestDist)
            {
                bestDist = d;
                best = i;
                bestT = t;
                bestPoint = c;
            }
        }

        Vector2 seg = points[best + 1] - points[best];
        Vector2 normal;
        bool atStartCap = best == 0 && bestT <= 0f;
        bool atEndCap = best == points.Count - 2 && bestT >= 1f;
        Vector2 toBullet = pos - bestPoint;
        if ((atStartCap || atEndCap) && toBullet.sqrMagnitude > 1e-6f)
        {
            // 打在笔画两端的"笔帽"上：法线取端点指向子弹的方向
            normal = toBullet.normalized;
        }
        else
        {
            if (seg.sqrMagnitude < 1e-10f) return;
            Vector2 nBest = new Vector2(-seg.y, seg.x).normalized;
            // 法线取子弹所在（即来向）的一侧；sideSign 记录取的是线的哪一侧，相邻线段用同一侧
            float side = Vector2.Dot(toBullet, nBest);
            float sideSign = (side < 0f || (Mathf.Abs(side) < 1e-5f && Vector2.Dot(vel, nBest) > 0f)) ? -1f : 1f;
            nBest *= sideSign;
            normal = nBest;

            // ---- 拐角平滑：最近点靠近线段端点时，与相邻线段的法线按距离混合 ----
            // 在顶点处正好是两段法线的平均，离开顶点 cornerBlendRadius（且不超过半段长）后完全用本段法线，
            // 相邻两段在顶点两侧得到的法线连续，不会因为"最近线段"跳变而出现突兀的反弹角度。
            bool nearStart = bestT < 0.5f;
            int nb = nearStart ? best - 1 : best + 1;
            if (nb >= 0 && nb <= points.Count - 2)
            {
                Vector2 vertex = nearStart ? points[best] : points[best + 1];
                Vector2 nbSeg = points[nb + 1] - points[nb];
                float radius = Mathf.Min(owner.cornerBlendRadius, 0.5f * seg.magnitude, 0.5f * nbSeg.magnitude);
                if (radius > 1e-5f && nbSeg.sqrMagnitude > 1e-10f)
                {
                    float dv = (bestPoint - vertex).magnitude;
                    float w = 0.5f * Mathf.Clamp01(1f - dv / radius);
                    if (w > 0f)
                    {
                        Vector2 nNb = new Vector2(-nbSeg.y, nbSeg.x).normalized * sideSign;
                        Vector2 blended = nBest * (1f - w) + nNb * w;
                        if (blended.sqrMagnitude > 0.04f)
                        {
                            normal = blended.normalized;
                        }
                        else
                        {
                            // 近乎 180° 的折返尖角：两段法线相互抵消，按"笔帽"处理（尖端指向子弹）
                            Vector2 fromTip = pos - vertex;
                            normal = fromTip.sqrMagnitude > 1e-6f ? fromTip.normalized : -vel.normalized;
                        }

                        // 混合后的法线判定为"远离线"时，按子弹来向在两段中选更迎着它的那段
                        if (Vector2.Dot(vel, normal) >= 0f)
                        {
                            float dBest = Vector2.Dot(vel, nBest);
                            float dNb = Vector2.Dot(vel, nNb);
                            if (dBest < 0f || dNb < 0f)
                                normal = dBest <= dNb ? nBest : nNb;
                        }
                    }
                }
            }
        }

        // 只有朝线运动时才反弹；反弹后速度背离线，同一段线不会再次触发（另有 reflectLockTime 锁定）
        if (Vector2.Dot(vel, normal) >= 0f) return;

        bullet.Reflect(normal, owner.reflectLockTime);

        // 防止贴线：把子弹中心沿法线推出到至少 pushOutDistance
        float dist = Vector2.Dot(pos - bestPoint, normal);
        if (dist < owner.pushOutDistance)
            rb.position = pos + normal * (owner.pushOutDistance - dist);
    }
}
