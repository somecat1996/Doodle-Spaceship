using UnityEngine;

/// <summary>
/// Boss 正面挡下子弹时的"弹开"残影：复制子弹的贴图，沿反射方向飞出、旋转并淡出，然后自毁。
/// 纯表现，没有碰撞。没有贴图时画一个小叉。
/// </summary>
public class BossBounceFx : MonoBehaviour
{
    Vector2 velocity;
    float life;
    float timer;
    float spin;
    SpriteRenderer sr;
    LineRenderer cross;
    Color color;

    public static void Spawn(SpriteRenderer source, Vector2 position, Vector2 velocity, float life, Color tint)
    {
        GameObject go = new GameObject("BossBounceFx");
        go.transform.position = position;
        BossBounceFx fx = go.AddComponent<BossBounceFx>();
        fx.velocity = velocity;
        fx.life = Mathf.Max(0.05f, life);
        fx.spin = (Random.value < 0.5f ? -1f : 1f) * 900f;

        if (source != null && source.sprite != null)
        {
            go.transform.rotation = source.transform.rotation;
            go.transform.localScale = source.transform.lossyScale;
            fx.sr = go.AddComponent<SpriteRenderer>();
            fx.sr.sprite = source.sprite;
            fx.sr.sortingLayerID = source.sortingLayerID;
            fx.sr.sortingOrder = source.sortingOrder + 1;
            fx.color = Color.Lerp(source.color, tint, 0.5f);
            fx.sr.color = fx.color;
        }
        else
        {
            fx.cross = go.AddComponent<LineRenderer>();
            fx.cross.useWorldSpace = false;
            fx.cross.positionCount = 4;
            fx.cross.SetPositions(new Vector3[] { new Vector3(-0.1f, -0.1f), new Vector3(0.1f, 0.1f), new Vector3(0.1f, -0.1f), new Vector3(-0.1f, 0.1f) });
            fx.cross.widthMultiplier = 0.04f;
            fx.cross.material = new Material(Shader.Find("Sprites/Default"));
            fx.color = tint;
            fx.cross.startColor = fx.cross.endColor = tint;
        }
    }

    void Update()
    {
        float dt = Time.deltaTime;
        timer += dt;
        transform.position += (Vector3)(velocity * dt);
        velocity *= Mathf.Max(0f, 1f - 3f * dt);
        transform.Rotate(0f, 0f, spin * dt);

        float k = 1f - Mathf.Clamp01(timer / life);
        Color c = color;
        c.a *= k;
        if (sr != null) sr.color = c;
        if (cross != null) cross.startColor = cross.endColor = c;
        if (timer >= life) Destroy(gameObject);
    }

    void OnDestroy()
    {
        if (cross != null && cross.material != null) Destroy(cross.material);
    }
}
