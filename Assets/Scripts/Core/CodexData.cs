using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>
/// 涂鸦图鉴的数据（T14）：条目目录、解锁和统计（存档 SaveData.codex）、条目图片。
/// - 敌人：普通敌人按预制体名（InkBlotSmall 算 InkBlot），Boss 按 "Boss:类型名"。遇到（生成）就解锁，记累计击杀和倒戈次数。
/// - 模组 / 笔 / 文具 / 机身：按 RunMod.id，拿到（选卡、课间给的）就解锁。铅笔是默认笔，一开始就解锁。
/// - 图片：战斗里第一次遇到某种敌人时，把它身上最大的那张精灵存成 PNG（persistentDataPath/codex/），菜单里读出来显示，
///   这样预制体敌人（菜单场景里没有它们的资源引用）也能显示真实的样子；还没存过时显示占位涂鸦。
/// </summary>
public static class CodexData
{
    public enum Category { Enemies, Mods, Gear }

    public class Entry
    {
        public Category category;
        public string key;          // 敌人 key 或 RunMod.id
        public RunMod mod;          // 模组 / 装备的定义（敌人为 null）
        public bool boss;
    }

    /// <summary>敌人目录（显示顺序）。</summary>
    public static readonly string[] EnemyKeys =
    {
        "BallShooter", "Prism", "SpreadShooter", "LaserShooter", "Dog", "Eraser", "InkShield",
        "InkBlot", "BookKnight", "ThumbtackMiner",
        "Calculator", "WhiteOut", "GlueStick",
        "Boss:EraserKing", "Boss:Inkling", "Boss:PencilCarrier",
    };

    /// <summary>第 4 页新内容的条目：开关打开，或者已经（在调试面板里）遇到过才列出来，关着时图鉴和以前一样。</summary>
    static bool ShowRedPen { get { return Page4Options.RedPenBoss || FindEnemy("Boss:RedPenGrader") != null; } }

    /// <summary>一开始就解锁的装备（默认笔）。</summary>
    public const string DefaultPenId = "pen_pencil";

    static CodexSave Save
    {
        get
        {
            SaveData d = SaveSystem.Data;
            if (d.codex == null) d.codex = new CodexSave();
            if (d.codex.enemies == null) d.codex.enemies = new List<CodexEnemySave>();
            if (d.codex.mods == null) d.codex.mods = new List<string>();
            return d.codex;
        }
    }

    // ---------------- 目录 ----------------

    public static List<Entry> Entries(Category c)
    {
        List<Entry> list = new List<Entry>();
        switch (c)
        {
            case Category.Enemies:
                foreach (string k in EnemyKeys) list.Add(new Entry { category = c, key = k, boss = k.StartsWith("Boss:") });
                foreach (string k in Page4Enemies.Names)
                    if (Page4Options.Enemies || FindEnemy(k) != null) list.Add(new Entry { category = c, key = k });
                if (ShowRedPen) list.Add(new Entry { category = c, key = "Boss:RedPenGrader", boss = true });
                break;
            case Category.Mods:
                foreach (RunMod m in RunModLibrary.All) list.Add(new Entry { category = c, key = m.id, mod = m });
                foreach (RunMod m in RunSuperMods.All) list.Add(new Entry { category = c, key = m.id, mod = m });
                break;
            case Category.Gear:
                LoadoutTuning t = new LoadoutTuning();
                t.offerPencil = true;
                foreach (RunMod m in RunLoadout.Options(LoadoutSlot.Pen, t, null)) list.Add(new Entry { category = c, key = m.id, mod = m });
                foreach (RunMod m in RunLoadout.Options(LoadoutSlot.Tool, t, new[] { "Bait", "Shield", "Invensible" })) list.Add(new Entry { category = c, key = m.id, mod = m });
                foreach (RunMod m in RunLoadout.Options(LoadoutSlot.Hull, t, null)) list.Add(new Entry { category = c, key = m.id, mod = m });
                break;
        }
        return list;
    }

    // ---------------- 解锁与统计 ----------------

    public static bool IsUnlocked(Entry e)
    {
        if (e.category == Category.Enemies) return FindEnemy(e.key) != null;
        if (e.key == DefaultPenId) return true;
        return Save.mods.Contains(e.key);
    }

    public static CodexEnemySave FindEnemy(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        List<CodexEnemySave> list = Save.enemies;
        for (int i = 0; i < list.Count; i++)
            if (list[i] != null && list[i].key == key) return list[i];
        return null;
    }

    /// <summary>记一次"遇到"；第一次遇到返回 true。</summary>
    public static bool MarkSeen(string key)
    {
        if (string.IsNullOrEmpty(key) || FindEnemy(key) != null) return false;
        Save.enemies.Add(new CodexEnemySave { key = key });
        return true;
    }

    public static void AddKill(string key)
    {
        if (string.IsNullOrEmpty(key)) return;
        MarkSeen(key);
        FindEnemy(key).kills++;
    }

    public static void AddTurned(string key)
    {
        if (string.IsNullOrEmpty(key)) return;
        MarkSeen(key);
        FindEnemy(key).turned++;
    }

    public static void MarkMod(string id)
    {
        if (string.IsNullOrEmpty(id)) return;
        if (!Save.mods.Contains(id)) Save.mods.Add(id);
    }

    /// <summary>已解锁数 / 总数。</summary>
    public static void Count(Category c, out int unlocked, out int total)
    {
        List<Entry> list = Entries(c);
        total = list.Count;
        unlocked = 0;
        foreach (Entry e in list) if (IsUnlocked(e)) unlocked++;
    }

    // ---------------- 敌人 key ----------------

    /// <summary>敌人物体 → 图鉴 key（不是敌人时 null）。</summary>
    public static string KeyOf(GameObject go)
    {
        if (go == null) return null;
        PageBoss pb = go.GetComponentInParent<PageBoss>();
        if (pb != null) return "Boss:" + pb.GetType().Name;
        BasicEnemy be = go.GetComponentInParent<BasicEnemy>();
        if (be == null) return null;
        string n = be.gameObject.name.Replace("(Clone)", "").Trim();
        if (n.StartsWith(Batch2Enemies.InkBlotName)) return Batch2Enemies.InkBlotName; // 小墨渍
        return n;
    }

    // ---------------- 文字 ----------------

    public static string Name(Entry e)
    {
        if (e.mod != null) return e.mod.displayName;
        if (e.boss) return Loc.Get("boss." + e.key.Substring(5), e.key.Substring(5));
        return Loc.Get("codex." + e.key + ".name", e.key);
    }

    public static string Description(Entry e)
    {
        if (e.mod != null) return e.mod.description;
        return Loc.Get("codex." + e.key + ".desc", "");
    }

    // ---------------- 图片 ----------------

    static readonly Dictionary<string, Sprite> spriteCache = new Dictionary<string, Sprite>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { spriteCache.Clear(); }

    static string Folder { get { return Path.Combine(DataPaths.Root, "codex"); } }

    static string PathFor(string key)
    {
        string safe = key.Replace(':', '_').Replace('/', '_').Replace('\\', '_');
        return Path.Combine(Folder, safe + ".png");
    }

    public static bool HasPortrait(string key) { return !string.IsNullOrEmpty(key) && File.Exists(PathFor(key)); }

    /// <summary>读出敌人的图片（没有时 null）。</summary>
    public static Sprite Portrait(string key)
    {
        if (string.IsNullOrEmpty(key)) return null;
        Sprite s;
        if (spriteCache.TryGetValue(key, out s) && s != null) return s;
        string p = PathFor(key);
        if (!File.Exists(p)) return null;
        try
        {
            Texture2D tex = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!tex.LoadImage(File.ReadAllBytes(p))) return null;
            tex.wrapMode = TextureWrapMode.Clamp;
            s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
            spriteCache[key] = s;
            return s;
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[Codex] Failed to load portrait " + p + ": " + ex.Message);
            return null;
        }
    }

    /// <summary>把敌人身上面积最大的精灵存成图鉴图片（已经存过就跳过）。</summary>
    public static void CapturePortrait(string key, GameObject go)
    {
        if (string.IsNullOrEmpty(key) || go == null || HasPortrait(key)) return;
        SpriteRenderer best = null;
        float bestArea = 0f;
        foreach (SpriteRenderer r in go.GetComponentsInChildren<SpriteRenderer>(true))
        {
            if (r == null || r.sprite == null || r.GetComponent<AllyVisualPiece>() != null) continue;
            Rect tr = r.sprite.rect;
            float area = tr.width * tr.height;
            if (area > bestArea) { bestArea = area; best = r; }
        }
        if (best == null) return;
        Texture2D img = ReadSprite(best.sprite);
        if (img == null) return;
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllBytes(PathFor(key), img.EncodeToPNG());
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[Codex] Failed to save portrait for " + key + ": " + ex.Message);
        }
        Object.Destroy(img);
    }

    /// <summary>把精灵的像素读成新的可读贴图（贴图不可读时经过 RenderTexture 读回）。</summary>
    static Texture2D ReadSprite(Sprite sprite)
    {
        Texture2D src = sprite.texture;
        if (src == null) return null;
        Rect r = sprite.textureRect;
        int x = Mathf.FloorToInt(r.x), y = Mathf.FloorToInt(r.y);
        int w = Mathf.Max(1, Mathf.FloorToInt(r.width)), h = Mathf.Max(1, Mathf.FloorToInt(r.height));
        Texture2D dst = new Texture2D(w, h, TextureFormat.RGBA32, false);
        try
        {
            if (src.isReadable)
            {
                dst.SetPixels(src.GetPixels(x, y, w, h));
            }
            else
            {
                RenderTexture rt = RenderTexture.GetTemporary(src.width, src.height, 0, RenderTextureFormat.ARGB32);
                RenderTexture prev = RenderTexture.active;
                Graphics.Blit(src, rt);
                RenderTexture.active = rt;
                dst.ReadPixels(new Rect(x, y, w, h), 0, 0);
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }
            dst.Apply();
            return dst;
        }
        catch (System.Exception ex)
        {
            Debug.LogWarning("[Codex] Failed to read sprite " + sprite.name + ": " + ex.Message);
            Object.Destroy(dst);
            return null;
        }
    }
}
