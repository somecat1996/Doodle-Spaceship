using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// 进入 Main 场景时先生成几张较大的代码贴图（T31）：粉笔擦预警圈等（约 1.5 MB 分配）、倒戈爆开的墨团（约 2 MB）。
/// 原来是第一次扔粉笔擦 / 第一次爆开时才生成，那一帧会卡一下。贴图本身有缓存，这里只是把时机提前，外观不变。
/// </summary>
public static class SpritePrewarm
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        OnSceneLoaded(SceneManager.GetActiveScene(), LoadSceneMode.Single);
    }

    static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        if (!scene.IsValid() || scene.name != "Main") return;
        ChalkSprites.Ring();
        ChalkSprites.Disc();
        ChalkSprites.Eraser();
        ChalkSprites.Puff();
        AllyInkBurstFx.PrewarmSprites();
    }
}
