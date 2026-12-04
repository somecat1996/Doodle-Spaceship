using System;
using System.Collections.Generic;

/// <summary>
/// 波次刷怪调度器（纯 C#，不依赖 MonoBehaviour，便于离线模拟）。
///
/// 节奏：普通 → 预警 → 高峰 → 喘息 → 普通 …
///  普通：间隔 = baseInterval / (1 + t / rampSeconds)，不低于 minInterval（与旧版加速公式一致）。
///  预警：高峰前 surgeWarningSeconds 秒，暂停普通刷怪，UI 显示 "!" 倒计时。
///  高峰：每 surgeSpawnInterval 秒生成一只，共 2~4 只（默认值）（随高峰次数略增）。
///  喘息：restSeconds 秒不刷怪，之后回到普通。
/// 任何时候存活数达到上限都不生成（高峰期间上限额外放宽 surgeExtraAlive）。
///
/// 使用：每帧调用 Tick(dt, 存活数, 输出列表)，输出列表里是本帧要生成的 enemyList 下标。
/// 暂停/结束时不要调用 Tick（或传 dt = 0）。
/// </summary>
public class SpawnDirector
{
    public enum Phase { Normal, Warning, Surge, Rest }

    readonly SpawnSettings s;
    readonly float baseInterval;
    readonly float rampSeconds;
    readonly float minInterval;
    readonly Random rng;

    readonly string[] names;
    readonly float[] unlockTimes;
    readonly float[] weights;
    readonly bool[] unlocked;
    readonly Queue<int> introduceQueue = new Queue<int>();

    public float Elapsed { get; private set; }
    public Phase CurrentPhase { get; private set; }
    public int SurgeIndex { get; private set; }      // 已开始的高峰次数
    public float NextSurgeTime { get; private set; }  // 下一次高峰开始的时间（含预警之后）

    float timer;            // 当前阶段的倒计时
    float timerLength;      // 当前倒计时的总长度（用于 UI 填充比例）
    int surgeRemaining;     // 本次高峰还要生成几只
    int surgeTotal;

    /// <summary>本帧新解锁的敌人下标（供外部提示/日志用，每帧清空）。</summary>
    public readonly List<int> JustUnlocked = new List<int>();

    public SpawnDirector(SpawnSettings settings, IList<string> enemyNames,
                         float baseInterval, float rampSeconds, float minInterval, int seed)
    {
        s = settings ?? new SpawnSettings();
        this.baseInterval = Math.Max(0.05f, baseInterval);
        this.rampSeconds = rampSeconds;
        this.minInterval = Math.Max(0.05f, minInterval);
        rng = new Random(seed);

        int n = enemyNames != null ? enemyNames.Count : 0;
        names = new string[n];
        unlockTimes = new float[n];
        weights = new float[n];
        unlocked = new bool[n];
        for (int i = 0; i < n; i++)
        {
            EnemySpawnRule r = s.GetRule(enemyNames[i]);
            names[i] = enemyNames[i];
            unlockTimes[i] = r.unlockTime;
            weights[i] = r.weight;
        }

        // 防御：如果没有任何敌人在 0 秒解锁，把最早解锁的那种提前到 0 秒，保证开局有怪
        float earliest = float.MaxValue;
        for (int i = 0; i < n; i++)
            if (weights[i] > 0f && unlockTimes[i] < earliest) earliest = unlockTimes[i];
        if (earliest > 0f && earliest < float.MaxValue)
            for (int i = 0; i < n; i++)
                if (weights[i] > 0f && unlockTimes[i] == earliest) unlockTimes[i] = 0f;

        Elapsed = 0f;
        CurrentPhase = Phase.Normal;
        timerLength = Math.Max(0f, s.firstSpawnDelay);
        timer = timerLength;
        NextSurgeTime = s.firstSurgeTime > 0f ? s.firstSurgeTime : float.MaxValue;
        UpdateUnlocks(false);
    }

    public int EnemyCount { get { return names.Length; } }
    public string EnemyName(int i) { return names[i]; }
    public float UnlockTime(int i) { return unlockTimes[i]; }
    public float Weight(int i) { return weights[i]; }

    /// <summary>生成间隔倍率（调参面板用，默认 1）。作用于普通生成间隔和高峰内的生成间隔，不影响解锁和高峰时间点。</summary>
    public float IntervalMultiplier { get; private set; } = 1f;

    /// <summary>设置生成间隔倍率，并按比例缩放正在进行的倒计时，使改动立即生效。</summary>
    public void SetIntervalMultiplier(float mult)
    {
        mult = Math.Max(0.05f, mult);
        if (Math.Abs(mult - IntervalMultiplier) < 1e-5f) return;
        if (CurrentPhase == Phase.Normal || CurrentPhase == Phase.Surge)
        {
            float k = mult / IntervalMultiplier;
            timer *= k;
            timerLength *= k;
        }
        IntervalMultiplier = mult;
    }

    /// <summary>普通阶段的生成间隔（随时间加速）。</summary>
    public float CurrentInterval()
    {
        if (rampSeconds <= 0f) return baseInterval * IntervalMultiplier;
        float t = baseInterval / (1f + Elapsed / rampSeconds);
        return Math.Max(Math.Min(minInterval, baseInterval), t) * IntervalMultiplier;
    }

    /// <summary>当前同屏上限（随时间增长）。</summary>
    public int CurrentMaxAlive()
    {
        int cap = Math.Max(1, s.maxAliveStart);
        if (s.maxAliveGrowthSeconds > 0f)
            cap += (int)(Elapsed / s.maxAliveGrowthSeconds);
        cap = Math.Min(cap, Math.Max(s.maxAliveStart, s.maxAliveLimit));
        if (CurrentPhase == Phase.Surge) cap += Math.Max(0, s.surgeExtraAlive);
        return Math.Max(1, cap);
    }

    /// <summary>UI 用：倒计时填充比例 0~1（不会除零）。</summary>
    public float CountdownFill
    {
        get
        {
            if (CurrentPhase == Phase.Surge)
                return surgeTotal > 0 ? Clamp01((float)surgeRemaining / surgeTotal) : 0f;
            return timerLength > 1e-4f ? Clamp01(timer / timerLength) : 0f;
        }
    }

    /// <summary>UI 用：倒计时显示的秒数（向下取整，不小于 0）。</summary>
    public int CountdownSeconds { get { return (int)Math.Floor(Math.Max(0f, timer)); } }

    /// <summary>是否处于"高峰提示"状态（预警或高峰中）。</summary>
    public bool IsAlert { get { return CurrentPhase == Phase.Warning || CurrentPhase == Phase.Surge; } }

    /// <summary>预警剩余秒数（向上取整），用于 "!3" 这样的提示。</summary>
    public int WarningSecondsLeft { get { return (int)Math.Ceiling(Math.Max(0f, timer)); } }

    /// <summary>
    /// 推进时间。spawns 会被清空后填入本帧要生成的 enemyList 下标。
    /// </summary>
    public void Tick(float dt, int aliveCount, List<int> spawns)
    {
        spawns.Clear();
        JustUnlocked.Clear();
        if (dt <= 0f || names.Length == 0) return;

        Elapsed += dt;
        UpdateUnlocks(true);
        timer -= dt;

        switch (CurrentPhase)
        {
            case Phase.Normal:
                // 预警开始的时刻到了：切到预警（预警期间不刷普通怪）
                if (Elapsed >= NextSurgeTime - Math.Max(0f, s.surgeWarningSeconds))
                {
                    CurrentPhase = Phase.Warning;
                    timerLength = Math.Max(0f, NextSurgeTime - Elapsed);
                    timer = timerLength;
                    if (timer <= 0f) StartSurge();
                    break;
                }
                if (timer <= 0f)
                {
                    if (aliveCount < CurrentMaxAlive() && TryPick(out int idx))
                    {
                        spawns.Add(idx);
                        timerLength = CurrentInterval();
                    }
                    else
                    {
                        timerLength = Math.Max(0.1f, s.capRetryDelay);
                    }
                    timer = timerLength;
                }
                break;

            case Phase.Warning:
                if (timer <= 0f) StartSurge();
                break;

            case Phase.Surge:
                if (timer <= 0f)
                {
                    // 满员时这一只直接作废，避免高峰无限拖长
                    if (aliveCount < CurrentMaxAlive() && TryPick(out int surgeIdx))
                        spawns.Add(surgeIdx);
                    surgeRemaining--;
                    timerLength = Math.Max(0.05f, s.surgeSpawnInterval) * IntervalMultiplier;
                    timer = timerLength;
                    if (surgeRemaining <= 0) StartRest();
                }
                break;

            case Phase.Rest:
                if (timer <= 0f)
                {
                    CurrentPhase = Phase.Normal;
                    timerLength = CurrentInterval();
                    timer = timerLength;
                    float gap = s.surgeIntervalMin + (float)rng.NextDouble() * Math.Max(0f, s.surgeIntervalMax - s.surgeIntervalMin);
                    NextSurgeTime = s.firstSurgeTime > 0f ? Elapsed + Math.Max(s.surgeWarningSeconds + 1f, gap) : float.MaxValue;
                }
                break;
        }
    }

    void StartSurge()
    {
        CurrentPhase = Phase.Surge;
        int min = Math.Max(1, s.surgeMinCount);
        int max = Math.Max(min, s.surgeMaxCount);
        int count = rng.Next(min, max + 1) + (int)Math.Floor(SurgeIndex * Math.Max(0f, s.surgeCountGrowth));
        count = Math.Min(count, Math.Max(min, s.surgeCountLimit));
        surgeTotal = surgeRemaining = count;
        SurgeIndex++;
        timer = 0f; // 预警结束立刻出第一只
        timerLength = Math.Max(0.05f, s.surgeSpawnInterval) * IntervalMultiplier;
    }

    void StartRest()
    {
        CurrentPhase = Phase.Rest;
        timerLength = Math.Max(0f, s.restSeconds);
        timer = timerLength;
        surgeRemaining = 0;
    }

    void UpdateUnlocks(bool introduce)
    {
        for (int i = 0; i < names.Length; i++)
        {
            if (!unlocked[i] && weights[i] > 0f && Elapsed >= unlockTimes[i])
            {
                unlocked[i] = true;
                JustUnlocked.Add(i);
                if (introduce && s.introduceNewEnemies) introduceQueue.Enqueue(i);
            }
        }
    }

    /// <summary>选一个敌人：优先介绍新解锁的，否则在已解锁中按权重随机。</summary>
    bool TryPick(out int index)
    {
        if (introduceQueue.Count > 0)
        {
            index = introduceQueue.Dequeue();
            return true;
        }

        float total = 0f;
        for (int i = 0; i < names.Length; i++)
            if (unlocked[i]) total += weights[i];
        if (total <= 0f) { index = -1; return false; }

        double r = rng.NextDouble() * total;
        for (int i = 0; i < names.Length; i++)
        {
            if (!unlocked[i]) continue;
            r -= weights[i];
            if (r < 0) { index = i; return true; }
        }
        // 浮点误差兜底：返回最后一个已解锁的
        for (int i = names.Length - 1; i >= 0; i--)
            if (unlocked[i]) { index = i; return true; }
        index = -1;
        return false;
    }

    static float Clamp01(float v) { return v < 0f ? 0f : (v > 1f ? 1f : v); }
}
