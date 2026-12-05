using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 铅笔母舰的直尺激光。由 PencilCarrier 创建（子物体）并调用 Begin，参数都读 owner 的字段。
///
///  预警（owner.laserWarningDuration 秒）：从起点沿锁定的方向，在纸上"画"出一条淡淡的铅笔线（前 laserWarningDrawTime 秒逐渐画长）；
///  发射（owner.laserBeamDuration 秒）：沿同一条线拉出一道直尺激光（刻度纹理 + 红色光晕）。
///  折线用 LaserPath（和 LaserShooter 一样）：每帧重算，碰到墨线按法线反射（最多 owner.laserMaxInkBounces 次），
///  所以预警期间画的墨线也会改变激光的走向，预警线会实时显示反射后的路线。
///  各种笔：铅笔 / 荧光笔 / 修正带的线反射激光；钢笔的线不挡激光（RaycastInk 跳过）。
///
///  伤害：玩家（走 PlayerCollider.TakeHit，类型 "Laser"）、诱饵；经过的炮台直接摧毁（包括母舰自己的）；
///  反射回来打中本体时（两个阶段都算）：本体受 owner.laserBodyDamage × 本体倍率的伤害，并请求露出弱点（第一段从笔尖出发，不算打中本体）。
///  每次发射每个目标只结算一次。
/// </summary>
public class RulerLaser : MonoBehaviour
{
    enum State { Idle, Warning, Beam }

    PencilCarrier owner;
    State state = State.Idle;
    float timer;
    Vector2 origin;
    Vector2 dir;

    LineRenderer warnLine;
    LineRenderer glowLine;
    LineRenderer rulerLine;
    Material plainMat;
    Material rulerMat;

    readonly List<Vector2> path = new List<Vector2>();
    readonly List<Vector2> partial = new List<Vector2>();
    readonly HashSet<int> hitThisShot = new HashSet<int>();

    /// <summary>正在预警或发射。</summary>
    public bool Busy { get { return state != State.Idle; } }
    public bool Firing { get { return state == State.Beam; } }

    public static RulerLaser Create(PencilCarrier owner, int sortingLayerId, int sortingOrder)
    {
        GameObject go = new GameObject("RulerLaser");
        go.transform.SetParent(owner.transform, false);
        RulerLaser l = go.AddComponent<RulerLaser>();
        l.owner = owner;
        l.plainMat = new Material(Shader.Find("Sprites/Default"));
        l.rulerMat = new Material(l.plainMat);
        l.rulerMat.name = "RulerLaserMaterial";
        l.rulerMat.mainTexture = PencilDoodle.RulerTexture();
        l.warnLine = l.NewLine("Warning", l.plainMat, sortingLayerId, sortingOrder);
        l.glowLine = l.NewLine("Glow", l.plainMat, sortingLayerId, sortingOrder + 1);
        l.rulerLine = l.NewLine("Ruler", l.rulerMat, sortingLayerId, sortingOrder + 2);
        l.rulerLine.textureMode = LineTextureMode.Tile;
        l.rulerLine.textureScale = new Vector2(1f / Mathf.Max(0.05f, owner.rulerTileLength), 1f);
        return l;
    }

    LineRenderer NewLine(string name, Material mat, int sortingLayerId, int sortingOrder)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        LineRenderer lr = go.AddComponent<LineRenderer>();
        lr.useWorldSpace = true;
        lr.material = mat;
        lr.numCapVertices = 2;
        lr.numCornerVertices = 2;
        lr.sortingLayerID = sortingLayerId;
        lr.sortingOrder = sortingOrder;
        lr.positionCount = 0;
        lr.enabled = false;
        return lr;
    }

    /// <summary>开始一次预警 + 发射：起点和方向在预警开始时锁定。</summary>
    public void Begin(Vector2 from, Vector2 direction)
    {
        origin = from;
        dir = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector2.down;
        state = State.Warning;
        timer = 0f;
        hitThisShot.Clear();
    }

    /// <summary>立刻取消（阶段切换、死亡）。</summary>
    public void Cancel()
    {
        state = State.Idle;
        warnLine.enabled = glowLine.enabled = rulerLine.enabled = false;
    }

    void LateUpdate()
    {
        if (owner == null || state == State.Idle) return;
        float dt = Time.deltaTime;
        if (dt <= 0f) return; // 暂停/选卡：保持画面

        timer += dt;
        LaserPath.Build(origin, dir, owner.laserLength, owner.laserMaxInkBounces, path);

        if (state == State.Warning)
        {
            float draw = owner.laserWarningDrawTime > 0f ? Mathf.Clamp01(timer / owner.laserWarningDrawTime) : 1f;
            TruncatePath(draw);
            // 快发射时闪烁提醒
            float left = owner.laserWarningDuration - timer;
            float blink = left < 0.45f ? (Mathf.Sin(timer * 40f) > 0f ? 1f : 0.45f) : 1f;
            Color c = owner.laserWarningColor;
            c.a *= blink;
            SetLine(warnLine, partial, c, owner.laserWarningWidth);

            if (timer >= owner.laserWarningDuration)
            {
                state = State.Beam;
                timer = 0f;
                warnLine.enabled = false;
                InkCameraShakeSafe();
            }
            return;
        }

        // 发射：开头 0.08 秒展开，最后 0.15 秒收窄淡出
        float dur = Mathf.Max(0.01f, owner.laserBeamDuration);
        float grow = Mathf.Clamp01(timer / 0.08f);
        float fade = Mathf.Clamp01((dur - timer) / 0.15f);
        float w = owner.laserBeamWidth * grow * Mathf.Lerp(0.3f, 1f, fade);
        float flicker = 0.9f + 0.1f * Mathf.Sin(timer * 60f);
        Color glow = owner.laserGlowColor;
        glow.a *= fade * flicker;
        SetLine(glowLine, path, glow, w * owner.laserGlowWidthMult);
        SetLine(rulerLine, path, new Color(1f, 1f, 1f, fade), w);

        ApplyHits();

        if (state == State.Beam && timer >= dur) Cancel();
    }

    void InkCameraShakeSafe()
    {
        // 发射瞬间的小震动（借用 InkSystem 上的 InkCameraShake，不依赖 Cinemachine）；没有时忽略
        InkSystem ink = InkSystem.Instance;
        InkCameraShake shake = ink != null ? ink.GetComponent<InkCameraShake>() : null;
        if (shake != null) shake.Shake(owner.laserFireShake, 0.15f);
    }

    /// <summary>按长度比例截断折线（预警线逐渐画长）。</summary>
    void TruncatePath(float fraction)
    {
        partial.Clear();
        if (path.Count == 0) return;
        float total = 0f;
        for (int i = 0; i < path.Count - 1; i++) total += (path[i + 1] - path[i]).magnitude;
        float want = total * Mathf.Clamp01(fraction);
        partial.Add(path[0]);
        for (int i = 0; i < path.Count - 1; i++)
        {
            float len = (path[i + 1] - path[i]).magnitude;
            if (want <= len)
            {
                partial.Add(len > 1e-5f ? Vector2.Lerp(path[i], path[i + 1], want / len) : path[i + 1]);
                return;
            }
            want -= len;
            partial.Add(path[i + 1]);
        }
    }

    static void SetLine(LineRenderer lr, List<Vector2> pts, Color c, float width)
    {
        if (pts.Count < 2 || width <= 0f)
        {
            lr.enabled = false;
            return;
        }
        lr.enabled = true;
        lr.startColor = lr.endColor = c;
        lr.widthMultiplier = width;
        lr.positionCount = pts.Count;
        for (int i = 0; i < pts.Count; i++) lr.SetPosition(i, pts[i]);
    }

    // ---------------- 伤害 ----------------

    void ApplyHits()
    {
        float half = owner.laserHitWidth * 0.5f;
        for (int i = 0; i < path.Count - 1; i++)
        {
            if (state != State.Beam) return; // 最后一个炮台被打掉 → 母舰进入第二阶段时会取消这发激光
            Vector2 a = path[i];
            Vector2 b = path[i + 1];

            // 炮台：几何判定（圆和线段），扫到就摧毁
            foreach (PencilTurret t in owner.Turrets)
            {
                if (t == null || t.Broken) continue;
                if (LaserPath.DistanceToSegment(t.Center, a, b) <= t.Radius + half)
                    owner.OnLaserHitTurret(t);
            }
            if (state != State.Beam) return; // 刚才打掉炮台引发离场 / 第二阶段，激光已被取消

            Vector2 seg = b - a;
            float len = seg.magnitude;
            if (len < 1e-4f) continue;
            RaycastHit2D[] hits = Physics2D.CircleCastAll(a, half, seg / len, len);
            foreach (RaycastHit2D h in hits)
            {
                if (state != State.Beam) return; // 打中本体引发离场时激光已被取消
                Collider2D col = h.collider;
                if (col == null) continue;

                PlayerCollider pc = col.GetComponent<PlayerCollider>();
                if (pc != null)
                {
                    if (hitThisShot.Add(pc.GetInstanceID()))
                        pc.TakeHit(owner.laserDamage, "Laser", owner.gameObject);
                    continue;
                }

                Bait bait = col.GetComponentInParent<Bait>();
                if (bait != null)
                {
                    if (hitThisShot.Add(bait.GetInstanceID())) bait.Hurt(owner.laserDamage);
                    continue;
                }

                // 本体：只有反射回来的段（i >= 1）才算，第一段从笔尖出发
                if (i >= 1 && col.gameObject == owner.gameObject && hitThisShot.Add(owner.GetInstanceID()))
                    owner.OnLaserHitBody(h.point, seg / len);
            }
        }
    }

    void OnDestroy()
    {
        if (plainMat != null) Destroy(plainMat);
        if (rulerMat != null) Destroy(rulerMat);
    }
}
