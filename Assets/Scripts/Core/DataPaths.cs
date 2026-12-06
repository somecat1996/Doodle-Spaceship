using UnityEngine;

/// <summary>
/// 存档、图鉴图片、对局记录的根目录（T23）。平时就是 Application.persistentDataPath；
/// 自动化测试把 RootOverride 指到临时目录，避免改动正在用的真实存档（编辑器和测试的 persistentDataPath 是同一个）。
/// </summary>
public static class DataPaths
{
    /// <summary>非空时代替 persistentDataPath（只给测试用；不随 Play 重置）。</summary>
    public static string RootOverride;

    public static string Root
    {
        get { return string.IsNullOrEmpty(RootOverride) ? Application.persistentDataPath : RootOverride; }
    }
}
