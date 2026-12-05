using UnityEngine;

/// <summary>
/// 不依赖 Cinemachine 的轻量屏幕震动：只在主摄像机渲染期间临时偏移它的位置
/// （Camera.onPreCull 加偏移，onPostRender 还原），因此不会和 CinemachineBrain
/// 每帧写入的摄像机位置、也不会和玩家受伤时的 Cinemachine Impulse 震动互相覆盖。
/// 仅适用于内置渲染管线（本项目即是）。
/// </summary>
public class InkCameraShake : MonoBehaviour
{
    float amplitude;
    float duration;
    float timer;

    Camera target;          // 正在被偏移的摄像机
    Vector3 appliedOffset;  // 本次渲染加上的偏移（渲染后减回去）
    bool applied;

    /// <summary>开始一次震动。若已在震动，取较强的一次。</summary>
    public void Shake(float amp, float dur)
    {
        amp = GameSettings.Shake(amp); // 设置里的震屏强度（T11）
        if (amp <= 0f || dur <= 0f) return;
        float remainAmp = timer < duration ? amplitude * Decay() : 0f;
        if (amp >= remainAmp)
        {
            amplitude = amp;
            duration = dur;
            timer = 0f;
        }
    }

    float Decay()
    {
        float k = 1f - Mathf.Clamp01(timer / duration);
        return k * k;
    }

    void OnEnable()
    {
        Camera.onPreCull += HandlePreCull;
        Camera.onPostRender += HandlePostRender;
    }

    void OnDisable()
    {
        Camera.onPreCull -= HandlePreCull;
        Camera.onPostRender -= HandlePostRender;
        Restore();
    }

    void Update()
    {
        if (timer < duration) timer += Time.unscaledDeltaTime;
    }

    void HandlePreCull(Camera cam)
    {
        if (timer >= duration || cam == null) return;
        Camera main = Camera.main;
        if (cam != main) return;

        Restore(); // 上一帧若因故没走到 onPostRender，先还原，避免偏移累积
        Vector2 r = Random.insideUnitCircle * (amplitude * Decay());
        appliedOffset = new Vector3(r.x, r.y, 0f);
        target = cam;
        target.transform.position += appliedOffset;
        applied = true;
    }

    void HandlePostRender(Camera cam)
    {
        if (cam == target) Restore();
    }

    void Restore()
    {
        if (applied && target != null)
            target.transform.position -= appliedOffset;
        applied = false;
        target = null;
    }
}
