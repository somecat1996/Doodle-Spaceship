using System;
using UnityEngine;

/// <summary>
/// 玩家设置（T11）：音量、震屏强度、全屏，存在存档 SaveData.settings 里（旧存档没有 → 默认值）。
/// - 主音量：AudioListener.volume（项目目前没有 AudioSource / AudioMixer；以后加了音乐 / 音效，
///   用 MusicVolume / SfxVolume 乘到 AudioSource.volume 上，或调用 ApplyTo）。
/// - 震屏强度：ShakeScale（0~1）。InkCameraShake.Shake（画圈、敌人降落、板擦、直尺激光）、
///   飞船受伤的 Cinemachine Impulse、Boss 阶段转换抖动、弱点预警抖动都乘这个系数。
/// - 全屏：Screen.fullScreenMode；存档里 fullscreen = -1 表示从没设置过，不去动它（编辑器里无效）。
/// 语言仍由 Loc 管（SaveData.language）。
/// </summary>
public static class GameSettings
{
    /// <summary>任何一项设置改变（已写存档或将要写）。</summary>
    public static event Action Changed;

    static SettingsSave S
    {
        get
        {
            SaveData d = SaveSystem.Data;
            if (d.settings == null) d.settings = new SettingsSave();
            return d.settings;
        }
    }

    public static float MasterVolume { get { return Mathf.Clamp01(S.masterVolume); } }
    public static float MusicVolume { get { return Mathf.Clamp01(S.musicVolume); } }
    public static float SfxVolume { get { return Mathf.Clamp01(S.sfxVolume); } }
    /// <summary>震屏系数 0~1（1 = 原样）。</summary>
    public static float ShakeScale { get { return Mathf.Clamp01(S.shake); } }
    public static bool Fullscreen { get { return S.fullscreen < 0 ? Screen.fullScreen : S.fullscreen == 1; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Changed = null; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void ApplyOnStart()
    {
        AudioListener.volume = MasterVolume;
        if (S.fullscreen >= 0) ApplyFullscreen(S.fullscreen == 1);
    }

    public static void SetMasterVolume(float v, bool save = true)
    {
        S.masterVolume = Mathf.Clamp01(v);
        AudioListener.volume = S.masterVolume;
        Finish(save);
    }

    public static void SetMusicVolume(float v, bool save = true) { S.musicVolume = Mathf.Clamp01(v); Finish(save); }
    public static void SetSfxVolume(float v, bool save = true) { S.sfxVolume = Mathf.Clamp01(v); Finish(save); }

    public static void SetShake(float v, bool save = true) { S.shake = Mathf.Clamp01(v); Finish(save); }

    public static void SetFullscreen(bool on)
    {
        S.fullscreen = on ? 1 : 0;
        ApplyFullscreen(on);
        Finish(true);
    }

    /// <summary>以后加音乐 / 音效时用：按类别乘音量（主音量已经由 AudioListener 统一处理）。</summary>
    public static void ApplyTo(AudioSource src, bool music, float baseVolume = 1f)
    {
        if (src == null) return;
        src.volume = baseVolume * (music ? MusicVolume : SfxVolume);
    }

    /// <summary>震屏幅度乘系数（所有屏幕 / 物体抖动统一走这里）。</summary>
    public static float Shake(float amplitude) { return amplitude * ShakeScale; }

    public static void Save() { SaveSystem.Save(); }

    static void ApplyFullscreen(bool on)
    {
        if (on)
        {
            Screen.fullScreenMode = FullScreenMode.FullScreenWindow;
            Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
        }
        else
        {
            int w = Mathf.Max(640, Mathf.RoundToInt(Display.main.systemWidth * 0.75f));
            int h = Mathf.Max(360, Mathf.RoundToInt(Display.main.systemHeight * 0.75f));
            Screen.SetResolution(w, h, FullScreenMode.Windowed);
        }
    }

    static void Finish(bool save)
    {
        if (save) SaveSystem.Save();
        Action h = Changed;
        if (h != null) h();
    }
}
