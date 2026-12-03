using UnityEngine;

/// <summary>
/// 经验掉落物"铅笔屑"：敌人被击杀时掉落，先向外散开，玩家靠近到 magnetRadius 内时被吸过去，碰到即拾取加经验。
/// 不用物理，纯距离判断；贴图由代码生成（几种灰色小碎片）。
/// </summary>
public class PencilShaving : MonoBehaviour
{
    RunManager owner;
    SpriteRenderer sr;
    int xp = 1;
    Vector2 velocity;
    float age;
    float spin;
    bool magnetized;   // 一旦被吸住就一直追向玩家

    static Sprite[] sprites;

    public static PencilShaving Spawn(RunManager owner, Vector3 position, int xp, System.Random rng)
    {
        if (sprites == null) sprites = CreateSprites(4);

        GameObject go = new GameObject("PencilShaving");
        go.transform.position = new Vector3(position.x, position.y, 0f);
        go.transform.rotation = Quaternion.Euler(0, 0, (float)rng.NextDouble() * 360f);
        float s = owner.shavingScale * (0.8f + 0.4f * (float)rng.NextDouble());
        go.transform.localScale = new Vector3(s, s, 1f);

        PencilShaving p = go.AddComponent<PencilShaving>();
        p.owner = owner;
        p.xp = Mathf.Max(1, xp);
        p.sr = go.AddComponent<SpriteRenderer>();
        p.sr.sprite = sprites[rng.Next(sprites.Length)];
        if (owner.SortingLayerId.HasValue) p.sr.sortingLayerID = owner.SortingLayerId.Value;
        p.sr.sortingOrder = owner.shavingSortingOrder;

        float a = (float)rng.NextDouble() * Mathf.PI * 2f;
        float sp = owner.shavingBurstSpeed * (0.5f + 0.5f * (float)rng.NextDouble());
        p.velocity = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * sp;
        p.spin = ((float)rng.NextDouble() * 2f - 1f) * 360f;
        return p;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || owner == null) return; // 暂停时不动

        age += dt;
        Vector2 pos = transform.position;
        Transform player = owner.PlayerTransform;

        if (player != null)
        {
            Vector2 to = (Vector2)player.position - pos;
            float d = to.magnitude;
            if (d <= owner.pickupRadius)
            {
                owner.CollectShaving(xp);
                Destroy(gameObject);
                return;
            }
            if (d <= owner.magnetRadius) magnetized = true;
            if (magnetized && d > 1e-4f)
            {
                // 吸附：速度朝玩家方向快速收敛，越吸越快
                float speed = owner.magnetSpeed + owner.magnetAcceleration * age;
                velocity = Vector2.Lerp(velocity, to / d * speed, 1f - Mathf.Exp(-dt * 10f));
            }
        }

        if (!magnetized)
            velocity *= Mathf.Exp(-owner.shavingDrag * dt); // 散开后减速停下

        pos += velocity * dt;
        transform.position = new Vector3(pos.x, pos.y, 0f);
        transform.Rotate(0f, 0f, spin * dt * (magnetized ? 3f : Mathf.Clamp01(velocity.magnitude)));

        // 超时：最后几秒闪烁，然后消失
        if (owner.shavingLifetime > 0f && !magnetized)
        {
            float left = owner.shavingLifetime - age;
            if (left <= 0f)
            {
                owner.OnShavingExpired();
                Destroy(gameObject);
                return;
            }
            if (left < 4f)
                sr.enabled = Mathf.Repeat(age * 8f, 1f) > 0.35f;
        }
        else if (!sr.enabled)
        {
            sr.enabled = true;
        }
    }

    /// <summary>生成几张不规则的灰色小碎片贴图（带深色描边，像削下来的铅笔屑）。</summary>
    static Sprite[] CreateSprites(int count)
    {
        const int size = 16;
        Sprite[] result = new Sprite[count];
        System.Random rng = new System.Random(4242);
        for (int k = 0; k < count; k++)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.filterMode = FilterMode.Point;
            tex.wrapMode = TextureWrapMode.Clamp;

            // 不规则多边形：极坐标下随机半径
            int verts = 5 + rng.Next(3);
            float[] radii = new float[verts];
            for (int i = 0; i < verts; i++)
                radii[i] = 3.5f + (float)rng.NextDouble() * 3.5f;
            float grey = 0.35f + (float)rng.NextDouble() * 0.25f;

            Color32[] px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - c, dy = y - c;
                    float ang = Mathf.Atan2(dy, dx);
                    if (ang < 0f) ang += Mathf.PI * 2f;
                    float f = ang / (Mathf.PI * 2f) * verts;
                    int i0 = (int)f % verts;
                    int i1 = (i0 + 1) % verts;
                    float r = Mathf.Lerp(radii[i0], radii[i1], f - Mathf.Floor(f));
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    Color col = new Color(0, 0, 0, 0);
                    if (dist <= r)
                    {
                        float g = grey + ((float)rng.NextDouble() - 0.5f) * 0.12f; // 颗粒
                        col = dist > r - 1.2f ? new Color(0.18f, 0.18f, 0.2f, 1f) : new Color(g, g, g * 1.04f, 1f);
                    }
                    px[y * size + x] = col;
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            result[k] = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 64f);
            result[k].name = "PencilShaving" + k;
        }
        return result;
    }
}
