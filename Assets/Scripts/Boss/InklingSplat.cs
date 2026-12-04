using UnityEngine;

/// <summary>
/// Inkling 第二阶段喷出的墨团：从瓶口飞向落点并胀大，盖住一大片纸面（半透明黑色，只挡视线），
/// 停留一段时间后淡出并自毁。没有碰撞体，不挡子弹、不伤人。
/// </summary>
public class InklingSplat : MonoBehaviour
{
    Vector2 from, to;
    float size;
    float travel, hold, fade;
    float alpha;
    Color color;
    float timer;
    float spin;
    SpriteRenderer sr;

    public static InklingSplat Spawn(Transform parent, Vector2 from, Vector2 to, float size, Color color, float alpha,
                                     float travelTime, float duration, float fadeTime, int sortingLayerId, int sortingOrder, int seed)
    {
        GameObject go = new GameObject("InkSplat");
        go.transform.SetParent(parent, false);
        go.transform.position = from;
        go.transform.rotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        InklingSplat s = go.AddComponent<InklingSplat>();
        s.from = from;
        s.to = to;
        s.size = Mathf.Max(0.1f, size);
        s.travel = Mathf.Max(0.01f, travelTime);
        s.fade = Mathf.Clamp(fadeTime, 0.01f, Mathf.Max(0.01f, duration));
        s.hold = Mathf.Max(0f, duration - s.fade);
        s.color = color;
        s.alpha = Mathf.Clamp01(alpha);
        s.spin = Random.Range(-40f, 40f);
        s.sr = go.AddComponent<SpriteRenderer>();
        s.sr.sprite = BossDoodle.Blob(seed);
        s.sr.sortingLayerID = sortingLayerId;
        s.sr.sortingOrder = sortingOrder;
        s.Apply(0f, 0.15f, s.alpha);
        return s;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        timer += dt;

        if (timer < travel)
        {
            // 飞行：从瓶口飞向落点，边飞边转、边胀大
            float k = timer / travel;
            float e = 1f - (1f - k) * (1f - k);
            transform.Rotate(0f, 0f, spin * 6f * dt);
            Apply(e, Mathf.Lerp(0.15f, 1f, e * e), alpha);
            return;
        }

        float t = timer - travel;
        if (t < hold)
        {
            // 落地后轻微"晕开"
            Apply(1f, 1f + 0.04f * Mathf.Clamp01(t / 0.3f), alpha);
            return;
        }

        float f = Mathf.Clamp01((t - hold) / fade);
        Apply(1f, 1.04f + 0.04f * f, alpha * (1f - f));
        if (f >= 1f) Destroy(gameObject);
    }

    void Apply(float travelK, float scaleK, float a)
    {
        transform.position = Vector2.Lerp(from, to, travelK);
        float s = size * scaleK;
        transform.localScale = new Vector3(s, s, 1f);
        Color c = color;
        c.a = a;
        sr.color = c;
    }
}
