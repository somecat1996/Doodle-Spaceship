using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// 轻量音频系统（T16）。第一次加载场景时自动创建 [Audio]（DontDestroyOnLoad，菜单和战斗共用）。
/// - 音效：按名字播放（Sfx.Play("reflect", 位置)），AudioSource 池；每个音效有最小间隔、同时最多几个、随机音高，
///   大量子弹同时反弹时不会叠成爆音。音色全部由 SfxSynth 程序合成（defs 列表，Play 模式下在 Inspector 里改参数会重新合成）。
/// - 音乐：一路循环的"课堂环境"底噪（SfxSynth.BuildAmbience），默认很小声。
/// - 音量：主音量 = AudioListener.volume（GameSettings 管）；音乐 / 音效各乘 GameSettings.MusicVolume / SfxVolume。
/// - 暂停（Esc）：AudioListener.pause，音效全部停住；底噪和按钮声不停（ignoreListenerPause）。
/// - 画线沙沙声：InkSystem 正在画线时循环播放，音量和音高随笔速变化；选卡 / 课间（InkSystem 被禁用、timeScale = 0）时停止。
/// - 战斗事件全部通过订阅接入（CombatEvents、TeacherPatrol、PageDirector、BossWeakPointCycle、RunManager 选卡），
///   按钮声由这里检测鼠标点到可交互的 UI（Selectable）时播放，不需要在每个按钮上加代码。
/// </summary>
public class Sfx : MonoBehaviour
{
    // ---------------- 名字（也是 defs 里的 name）----------------
    public const string DrawLoop = "draw_loop";
    public const string Reflect = "reflect";
    public const string LoopClose = "loop_close";
    public const string EnemyKill = "enemy_kill";
    public const string EnemyLand = "enemy_land";
    public const string AllyTurn = "ally_turn";
    public const string AllyBurst = "ally_burst";
    public const string PlayerHurt = "player_hurt";
    public const string TeacherWarn = "teacher_warn";
    public const string TeacherCaught = "teacher_caught";
    public const string EraserLand = "eraser_land";
    public const string BossLeave = "boss_leave";
    public const string BossReturn = "boss_return";
    public const string WeakPointHit = "weak_point_hit";
    public const string PageTurn = "page_turn";
    public const string LevelUp = "level_up";
    public const string CardPick = "card_pick";
    public const string UiClick = "ui_click";

    public static Sfx Instance { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        if (Instance != null) return;
        GameObject go = new GameObject("[Audio]");
        DontDestroyOnLoad(go);
        go.AddComponent<Sfx>();
    }

    /// <summary>播放音效（找不到 / 被限流时什么都不做）。position 用于左右声像，不传则居中。</summary>
    public static void Play(string name, Vector3? position = null, float volumeScale = 1f)
    {
        if (Instance != null) Instance.PlayInternal(name, position, volumeScale, false);
    }

    [Header("音效池")]
    [Tooltip("同时最多几个音效")] public int poolSize = 20;
    [Tooltip("按位置左右声像的强度（0 = 都在中间）")] [Range(0f, 1f)] public float stereoSpread = 0.5f;

    [Header("画线沙沙声")]
    [Tooltip("笔速（世界单位/秒）达到这个值时最响")] public float drawFastSpeed = 25f;
    [Range(0f, 1f)] public float drawMinVolume = 0.12f;
    public float drawMinPitch = 0.85f;
    public float drawMaxPitch = 1.35f;
    [Tooltip("音量跟随笔速的平滑时间（秒）")] public float drawSmoothing = 0.06f;

    [Header("音乐（课堂环境底噪）")]
    public SfxSynth.AmbienceDef ambience = new SfxSynth.AmbienceDef();
    public bool playAmbience = true;

    [Header("音效参数（Play 模式下改了会重新合成）")]
    public List<SfxDef> defs = DefaultDefs();

    readonly Dictionary<string, SfxDef> byName = new Dictionary<string, SfxDef>();
    readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    readonly Dictionary<string, float> lastPlayed = new Dictionary<string, float>();

    AudioSource[] pool;
    string[] poolName;
    float[] poolBaseVolume;
    int nextVoice;
    AudioSource uiSource;
    AudioSource musicSource;
    AudioSource drawSource;
    AudioClip ambienceClip;
    float drawLevel;
    Vector3 lastPenPos;
    bool hasPenPos;
    bool rebuildRequested;

    // ---------------- 生命周期 ----------------

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        pool = new AudioSource[Mathf.Max(4, poolSize)];
        poolName = new string[pool.Length];
        poolBaseVolume = new float[pool.Length];
        for (int i = 0; i < pool.Length; i++) pool[i] = NewSource("Voice" + i);

        uiSource = NewSource("UI");
        uiSource.ignoreListenerPause = true; // 暂停菜单里的按钮也要有声音

        musicSource = NewSource("Music");
        musicSource.loop = true;
        musicSource.ignoreListenerPause = true;
        musicSource.priority = 0;

        drawSource = NewSource("Draw");
        drawSource.loop = true;

        RebuildClips();
        GameSettings.Changed += ApplyVolumes;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnEnable()
    {
        CombatEvents.OnBulletReflected += HandleReflected;
        CombatEvents.OnLoopClosed += HandleLoop;
        CombatEvents.OnEnemyKilled += HandleKilled;
        CombatEvents.OnEnemyLanded += HandleLanded;
        CombatEvents.OnEnemyTurned += HandleTurned;
        CombatEvents.OnAllyBurst += HandleBurst;
        CombatEvents.OnPlayerDamaged += HandleHurt;
        CombatEvents.OnTeacherStrikeImpact += HandleStrike;
        CombatEvents.OnLevelUp += HandleLevelUp;
        CombatEvents.OnModPicked += HandleModPicked;
        TeacherPatrol.OnPatrolWarning += HandleTeacherWarn;
        TeacherPatrol.OnCaught += HandleCaught;
        PageDirector.PageTurnStarted += HandlePageTurn;
        BossWeakPointCycle.PhaseChanged += HandleBossPhase;
    }

    void OnDisable()
    {
        CombatEvents.OnBulletReflected -= HandleReflected;
        CombatEvents.OnLoopClosed -= HandleLoop;
        CombatEvents.OnEnemyKilled -= HandleKilled;
        CombatEvents.OnEnemyLanded -= HandleLanded;
        CombatEvents.OnEnemyTurned -= HandleTurned;
        CombatEvents.OnAllyBurst -= HandleBurst;
        CombatEvents.OnPlayerDamaged -= HandleHurt;
        CombatEvents.OnTeacherStrikeImpact -= HandleStrike;
        CombatEvents.OnLevelUp -= HandleLevelUp;
        CombatEvents.OnModPicked -= HandleModPicked;
        TeacherPatrol.OnPatrolWarning -= HandleTeacherWarn;
        TeacherPatrol.OnCaught -= HandleCaught;
        PageDirector.PageTurnStarted -= HandlePageTurn;
        BossWeakPointCycle.PhaseChanged -= HandleBossPhase;
    }

    void OnDestroy()
    {
        if (Instance != this) return;
        GameSettings.Changed -= ApplyVolumes;
        SceneManager.sceneLoaded -= OnSceneLoaded;
        AudioListener.pause = false;
        foreach (AudioClip c in clips.Values) if (c != null) Destroy(c);
        if (ambienceClip != null) Destroy(ambienceClip);
        Instance = null;
    }

    void OnValidate()
    {
        if (Application.isPlaying && Instance == this) rebuildRequested = true;
    }

    void OnSceneLoaded(Scene s, LoadSceneMode m)
    {
        AudioListener.pause = false; // 暂停中回菜单 / 重开
        StopAllVoices();
    }

    AudioSource NewSource(string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        AudioSource a = go.AddComponent<AudioSource>();
        a.playOnAwake = false;
        a.spatialBlend = 0f;
        return a;
    }

    // ---------------- 合成 ----------------

    void RebuildClips()
    {
        foreach (AudioClip c in clips.Values) if (c != null) Destroy(c);
        clips.Clear();
        byName.Clear();
        foreach (SfxDef d in defs)
        {
            if (d == null || string.IsNullOrEmpty(d.name)) continue;
            byName[d.name] = d;
            clips[d.name] = SfxSynth.Build(d);
        }

        if (ambienceClip != null) Destroy(ambienceClip);
        ambienceClip = SfxSynth.BuildAmbience(ambience);
        musicSource.clip = ambienceClip;
        if (playAmbience) musicSource.Play(); else musicSource.Stop();

        AudioClip draw;
        drawSource.Stop();
        drawSource.clip = clips.TryGetValue(DrawLoop, out draw) ? draw : null;
        ApplyVolumes();
    }

    void ApplyVolumes()
    {
        if (musicSource != null) musicSource.volume = Mathf.Clamp01(ambience.volume) * GameSettings.MusicVolume;
        if (pool == null) return;
        for (int i = 0; i < pool.Length; i++)
            if (pool[i] != null && pool[i].isPlaying) pool[i].volume = poolBaseVolume[i] * GameSettings.SfxVolume;
    }

    // ---------------- 播放 ----------------

    void PlayInternal(string name, Vector3? position, float volumeScale, bool ui)
    {
        SfxDef d;
        AudioClip clip;
        if (string.IsNullOrEmpty(name) || !byName.TryGetValue(name, out d) || !clips.TryGetValue(name, out clip) || clip == null) return;
        if (GameSettings.SfxVolume <= 0f || volumeScale <= 0f) return;

        // 限流：最小间隔
        float now = Time.unscaledTime;
        float last;
        if (lastPlayed.TryGetValue(name, out last) && now - last < Mathf.Max(0f, d.minInterval)) return;

        float baseVol = Mathf.Max(0f, d.volume) * volumeScale;
        float pitch = 1f + Random.Range(-d.pitchJitter, d.pitchJitter);
        float pan = 0f;
        if (position.HasValue && stereoSpread > 0f)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                float vx = cam.WorldToViewportPoint(position.Value).x;
                pan = Mathf.Clamp((vx - 0.5f) * 2f, -1f, 1f) * stereoSpread;
            }
        }

        if (ui)
        {
            lastPlayed[name] = now;
            uiSource.pitch = pitch;
            uiSource.panStereo = 0f;
            uiSource.PlayOneShot(clip, baseVol * GameSettings.SfxVolume);
            return;
        }

        // Esc 暂停中（AudioListener.pause）请求的普通音效不播：否则会被挂起、继续游戏时才突然响
        if (AudioListener.pause) return;

        // 限流：同时最多几个（超过时抢掉同名里最早的那个）
        int same = 0, oldestSame = -1;
        for (int i = 0; i < pool.Length; i++)
        {
            if (!pool[i].isPlaying || poolName[i] != name) continue;
            same++;
            if (oldestSame < 0 || pool[i].time > pool[oldestSame].time) oldestSame = i; // time 越大 = 越早开始
        }
        int slot;
        if (same >= Mathf.Max(1, d.maxVoices)) slot = oldestSame;
        else slot = FreeVoice();
        if (slot < 0) return;

        lastPlayed[name] = now;
        AudioSource a = pool[slot];
        a.Stop();
        a.clip = clip;
        a.loop = false;
        a.pitch = pitch;
        a.panStereo = pan;
        poolName[slot] = name;
        poolBaseVolume[slot] = baseVol;
        a.volume = baseVol * GameSettings.SfxVolume;
        a.Play();
    }

    int FreeVoice()
    {
        for (int k = 0; k < pool.Length; k++)
        {
            int i = (nextVoice + k) % pool.Length;
            if (!pool[i].isPlaying)
            {
                nextVoice = (i + 1) % pool.Length;
                return i;
            }
        }
        // 都在响：抢掉播得最久的
        int best = 0;
        for (int i = 1; i < pool.Length; i++)
            if (pool[i].time > pool[best].time) best = i;
        return best;
    }

    void StopAllVoices()
    {
        if (pool != null) foreach (AudioSource a in pool) if (a != null) a.Stop();
        if (drawSource != null) drawSource.Stop();
        drawLevel = 0f;
        hasPenPos = false;
    }

    // ---------------- 每帧 ----------------

    void Update()
    {
        if (rebuildRequested)
        {
            rebuildRequested = false;
            RebuildClips();
        }

        GameController gc = TargetService.GameController;
        bool paused = gc != null && gc.IsPaused && !gc.IsEnded;
        if (AudioListener.pause != paused) AudioListener.pause = paused;

        UpdateDrawLoop(paused);
        DetectUiClick();
    }

    void UpdateDrawLoop(bool paused)
    {
        InkSystem ink = InkSystem.Instance;
        bool drawing = !paused && ink != null && ink.isActiveAndEnabled && ink.IsDrawing && Time.timeScale > 0f;
        float target = 0f;
        if (drawing)
        {
            Camera cam = Camera.main;
            if (cam != null)
            {
                Vector3 p = cam.ScreenToWorldPoint(Input.mousePosition);
                p.z = 0f;
                float dt = Mathf.Max(1e-4f, Time.unscaledDeltaTime);
                float speed = hasPenPos ? Vector3.Distance(p, lastPenPos) / dt : 0f;
                lastPenPos = p;
                hasPenPos = true;
                target = Mathf.Lerp(drawMinVolume, 1f, Mathf.Clamp01(speed / Mathf.Max(0.1f, drawFastSpeed)));
            }
        }
        else hasPenPos = false;

        float k = 1f - Mathf.Exp(-Time.unscaledDeltaTime / Mathf.Max(0.005f, drawSmoothing));
        drawLevel = Mathf.Lerp(drawLevel, target, k);
        if (!drawing && drawLevel < 0.01f) drawLevel = 0f;

        if (drawSource.clip == null) return;
        if (drawLevel <= 0f || GameSettings.SfxVolume <= 0f)
        {
            if (drawSource.isPlaying) drawSource.Stop();
            return;
        }
        SfxDef d;
        float baseVol = byName.TryGetValue(DrawLoop, out d) ? d.volume : 0.3f;
        drawSource.volume = baseVol * drawLevel * GameSettings.SfxVolume;
        drawSource.pitch = Mathf.Lerp(drawMinPitch, drawMaxPitch, Mathf.InverseLerp(drawMinVolume, 1f, drawLevel));
        if (!drawSource.isPlaying) drawSource.Play();
    }

    static readonly List<RaycastResult> uiHits = new List<RaycastResult>();
    PointerEventData uiPointer;
    EventSystem uiPointerOwner;

    /// <summary>鼠标左键按下时点在可交互的 UI 上 → 按钮声（选卡时由 card_pick 代替）。</summary>
    void DetectUiClick()
    {
        if (!Input.GetMouseButtonDown(0)) return;
        EventSystem es = EventSystem.current;
        if (es == null) return;
        GameController gc = TargetService.GameController;
        bool pauseMenu = gc != null && gc.IsPaused;
        // 选卡时点卡片由 card_pick 代替；但选卡中按 Esc 打开的暂停菜单照常有按钮声
        if (RunManager.Instance != null && RunManager.Instance.IsChoosing && !pauseMenu) return;
        if (uiPointer == null || uiPointerOwner != es)
        {
            uiPointer = new PointerEventData(es);
            uiPointerOwner = es;
        }
        uiPointer.position = Input.mousePosition;
        uiHits.Clear();
        es.RaycastAll(uiPointer, uiHits);
        if (uiHits.Count == 0) return;
        GameObject top = uiHits[0].gameObject;
        uiHits.Clear();
        Selectable sel = top != null ? top.GetComponentInParent<Selectable>() : null;
        if (sel != null && sel.IsInteractable()) PlayInternal(UiClick, null, 1f, true);
    }

    // ---------------- 事件 ----------------

    void HandleReflected(BasicBullet b, bool first)
    {
        Play(Reflect, b != null ? b.transform.position : (Vector3?)null, first ? 1f : 0.7f);
    }

    void HandleLoop(List<Vector2> poly, List<BasicEnemy> inside)
    {
        int n = inside != null ? inside.Count : 0;
        Play(LoopClose, null, Mathf.Min(1.3f, 0.85f + 0.1f * n));
    }

    void HandleKilled(Vector3 pos, GameObject enemy) { Play(EnemyKill, pos); }
    void HandleLanded(Vector3 pos) { Play(EnemyLand, pos); }
    void HandleTurned(BasicEnemy e) { Play(AllyTurn, e != null ? e.transform.position : (Vector3?)null); }
    void HandleBurst(BasicEnemy e, Vector2 pos, int hits) { Play(AllyBurst, pos); }
    void HandleHurt(int amount, string kind, GameObject src) { Play(PlayerHurt); }
    void HandleStrike(Vector2 pos) { Play(EraserLand, pos); }
    void HandleTeacherWarn() { Play(TeacherWarn); }
    void HandleCaught() { Play(TeacherCaught); }
    void HandlePageTurn(int page) { Play(PageTurn); }
    void HandleLevelUp(int level) { Play(LevelUp); }

    void HandleModPicked(RunMod mod)
    {
        // 选卡时 timeScale = 0，但没有 Esc 暂停，普通音效池照常响
        Play(CardPick);
    }

    void HandleBossPhase(PageBoss boss, BossWeakPointCycle.State state, bool hit)
    {
        Vector3? pos = boss != null ? boss.transform.position : (Vector3?)null;
        if (state == BossWeakPointCycle.State.LeaveWarning) Play(BossLeave, pos);
        else if (state == BossWeakPointCycle.State.ReturnWarning) Play(BossReturn, pos);
        else if (state == BossWeakPointCycle.State.Result && hit) Play(WeakPointHit, pos);
        else if (state == BossWeakPointCycle.State.SelfHitStun) Play(EraserLand, pos); // T33：被自己打中晕住，借用板擦落地的"咚"
    }

    // ---------------- 默认音色 ----------------

    /// <summary>所有占位音效的默认参数（纸、笔、粉笔、橡皮的感觉）。</summary>
    public static List<SfxDef> DefaultDefs()
    {
        return new List<SfxDef>
        {
            // 画线：铅笔在纸上的沙沙声（高通噪声 + 细碎噼啪），循环
            new SfxDef { name = DrawLoop, duration = 1.2f, volume = 0.28f, loop = true, noiseLevel = 0.8f,
                lowpassStart = 6000f, lowpassEnd = 6000f, highpass = 1800f, crackleLevel = 0.35f, crackleDensity = 260f,
                decay = 0f, pitchJitter = 0f, minInterval = 0f, maxVoices = 1, seed = 11 },
            // 反弹：笔尖敲纸的"嗒"
            new SfxDef { name = Reflect, duration = 0.06f, volume = 0.45f, toneLevel = 0.5f, wave = SfxWave.Triangle,
                freqStart = 2200f, freqEnd = 1300f, noiseLevel = 0.6f, lowpassStart = 7000f, lowpassEnd = 2500f, highpass = 900f,
                attack = 0.001f, decay = 5f, pitchJitter = 0.12f, minInterval = 0.035f, maxVoices = 4, seed = 12 },
            // 画圈闭合：笔一圈划过去 + 轻轻的"叮"
            new SfxDef { name = LoopClose, duration = 0.4f, volume = 0.5f, toneLevel = 0.35f, wave = SfxWave.Sine,
                freqStart = 660f, freqEnd = 990f, noiseLevel = 0.7f, lowpassStart = 900f, lowpassEnd = 5500f, highpass = 400f,
                attack = 0.03f, decay = 2.5f, pitchJitter = 0.04f, minInterval = 0.08f, maxVoices = 2, seed = 13 },
            // 敌人被击杀：纸团揉碎
            new SfxDef { name = EnemyKill, duration = 0.32f, volume = 0.5f, noiseLevel = 0.35f, lowpassStart = 3500f,
                lowpassEnd = 1500f, highpass = 300f, crackleLevel = 1f, crackleDensity = 140f, attack = 0.005f, decay = 1.6f,
                pitchJitter = 0.15f, minInterval = 0.04f, maxVoices = 4, seed = 14 },
            // 敌人降落落地：闷闷的"咚"
            new SfxDef { name = EnemyLand, duration = 0.2f, volume = 0.5f, toneLevel = 0.8f, wave = SfxWave.Sine,
                freqStart = 140f, freqEnd = 55f, noiseLevel = 0.4f, lowpassStart = 700f, lowpassEnd = 250f,
                attack = 0.002f, decay = 3f, pitchJitter = 0.1f, minInterval = 0.06f, maxVoices = 2, seed = 15 },
            // 倒戈：蜡笔涂一笔，音往上扬
            new SfxDef { name = AllyTurn, duration = 0.3f, volume = 0.45f, toneLevel = 0.45f, wave = SfxWave.Triangle,
                freqStart = 520f, freqEnd = 1250f, vibratoRate = 18f, vibratoDepth = 0.04f, noiseLevel = 0.5f,
                lowpassStart = 3000f, lowpassEnd = 6000f, highpass = 1200f, attack = 0.01f, decay = 2f,
                pitchJitter = 0.06f, minInterval = 0.05f, maxVoices = 3, seed = 16 },
            // 墨水爆开："噗"的一下墨水溅开
            new SfxDef { name = AllyBurst, duration = 0.38f, volume = 0.55f, toneLevel = 0.45f, wave = SfxWave.Sine,
                freqStart = 220f, freqEnd = 70f, noiseLevel = 0.8f, lowpassStart = 2200f, lowpassEnd = 300f,
                crackleLevel = 0.25f, crackleDensity = 90f, attack = 0.003f, decay = 2.2f,
                pitchJitter = 0.1f, minInterval = 0.05f, maxVoices = 3, seed = 17 },
            // 受伤：纸被撕了一下
            new SfxDef { name = PlayerHurt, duration = 0.28f, volume = 0.6f, toneLevel = 0.3f, wave = SfxWave.Square,
                freqStart = 320f, freqEnd = 140f, noiseLevel = 0.9f, lowpassStart = 6000f, lowpassEnd = 1500f, highpass = 500f,
                crackleLevel = 0.4f, crackleDensity = 200f, attack = 0.002f, decay = 2f,
                pitchJitter = 0.05f, minInterval = 0.15f, maxVoices = 1, seed = 18 },
            // 老师张望预警：粉笔敲黑板两下"嗒、嗒"
            new SfxDef { name = TeacherWarn, duration = 0.36f, volume = 0.6f, toneLevel = 0.4f, wave = SfxWave.Triangle,
                freqStart = 1100f, freqEnd = 900f, noiseLevel = 0.7f, lowpassStart = 5000f, lowpassEnd = 2000f, highpass = 700f,
                attack = 0.001f, decay = 6f, bursts = 2, burstPitchStep = 0.9f, pitchJitter = 0.02f, minInterval = 0.5f,
                maxVoices = 1, seed = 19 },
            // 被老师抓到：粉笔在黑板上"吱——"
            new SfxDef { name = TeacherCaught, duration = 0.55f, volume = 0.4f, toneLevel = 0.35f, wave = SfxWave.Square,
                freqStart = 2600f, freqEnd = 2900f, vibratoRate = 23f, vibratoDepth = 0.03f, noiseLevel = 0.5f,
                lowpassStart = 7000f, lowpassEnd = 7000f, highpass = 2000f, attack = 0.02f, decay = 1.2f,
                pitchJitter = 0.03f, minInterval = 0.5f, maxVoices = 1, seed = 20 },
            // 板擦落地："啪"+ 粉笔灰
            new SfxDef { name = EraserLand, duration = 0.35f, volume = 0.6f, toneLevel = 0.5f, wave = SfxWave.Sine,
                freqStart = 110f, freqEnd = 50f, noiseLevel = 0.8f, lowpassStart = 1800f, lowpassEnd = 400f,
                crackleLevel = 0.5f, crackleDensity = 160f, attack = 0.001f, decay = 2.5f,
                pitchJitter = 0.08f, minInterval = 0.08f, maxVoices = 3, seed = 21 },
            // Boss 要离场：上扬的"嗖——"
            new SfxDef { name = BossLeave, duration = 0.7f, volume = 0.5f, toneLevel = 0.4f, wave = SfxWave.Saw,
                freqStart = 220f, freqEnd = 660f, noiseLevel = 0.6f, lowpassStart = 600f, lowpassEnd = 4500f,
                attack = 0.08f, decay = 1.5f, pitchJitter = 0f, minInterval = 0.5f, maxVoices = 1, seed = 22 },
            // Boss 要回场：下降的"嗖——"
            new SfxDef { name = BossReturn, duration = 0.7f, volume = 0.5f, toneLevel = 0.4f, wave = SfxWave.Saw,
                freqStart = 660f, freqEnd = 200f, noiseLevel = 0.6f, lowpassStart = 4500f, lowpassEnd = 600f,
                attack = 0.08f, decay = 1.5f, pitchJitter = 0f, minInterval = 0.5f, maxVoices = 1, seed = 23 },
            // 圈中弱点：清脆的三连"叮叮叮"往上
            new SfxDef { name = WeakPointHit, duration = 0.45f, volume = 0.55f, toneLevel = 0.8f, wave = SfxWave.Triangle,
                freqStart = 880f, freqEnd = 860f, noiseLevel = 0.15f, lowpassStart = 8000f, lowpassEnd = 4000f, highpass = 2000f,
                attack = 0.002f, decay = 3f, bursts = 3, burstPitchStep = 1.26f, pitchJitter = 0f, minInterval = 0.3f,
                maxVoices = 1, seed = 24 },
            // 翻页：纸"哗啦"
            new SfxDef { name = PageTurn, duration = 0.6f, volume = 0.55f, noiseLevel = 1f, lowpassStart = 900f,
                lowpassEnd = 6500f, highpass = 250f, crackleLevel = 0.35f, crackleDensity = 70f, attack = 0.15f, decay = 1.8f,
                pitchJitter = 0.05f, minInterval = 0.5f, maxVoices = 1, seed = 25 },
            // 升级（选卡出现）：上行两音"叮咚"
            new SfxDef { name = LevelUp, duration = 0.32f, volume = 0.5f, toneLevel = 0.8f, wave = SfxWave.Sine,
                freqStart = 660f, freqEnd = 660f, attack = 0.004f, decay = 2.5f, bursts = 2, burstPitchStep = 1.335f,
                pitchJitter = 0f, minInterval = 0.2f, maxVoices = 1, seed = 26 },
            // 选卡：便利贴"啪"地贴上
            new SfxDef { name = CardPick, duration = 0.12f, volume = 0.5f, toneLevel = 0.35f, wave = SfxWave.Sine,
                freqStart = 380f, freqEnd = 260f, noiseLevel = 0.7f, lowpassStart = 3000f, lowpassEnd = 1200f, highpass = 200f,
                attack = 0.001f, decay = 3.5f, pitchJitter = 0.05f, minInterval = 0.1f, maxVoices = 1, seed = 27 },
            // 菜单按钮：轻轻的纸"嗒"
            new SfxDef { name = UiClick, duration = 0.06f, volume = 0.4f, toneLevel = 0.4f, wave = SfxWave.Triangle,
                freqStart = 900f, freqEnd = 600f, noiseLevel = 0.5f, lowpassStart = 4000f, lowpassEnd = 1500f, highpass = 300f,
                attack = 0.001f, decay = 4f, pitchJitter = 0.06f, minInterval = 0.05f, maxVoices = 1, seed = 28 },
        };
    }
}
