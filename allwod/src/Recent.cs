namespace AllWod;

/// <summary>
/// 记住上次打开或保存的工作文件。记录放在 %APPDATA%\all wod\last.txt，
/// 不碰注册表；读写失败一律当作没有记录，不影响启动。
/// 测试时可用环境变量 ALLWOD_RECENT_DIR 换个目录。
/// </summary>
public static class Recent
{
    private static string Folder =>
        Environment.GetEnvironmentVariable("ALLWOD_RECENT_DIR") is { Length: > 0 } custom
            ? custom
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "all wod");

    private static string Location => Path.Combine(Folder, "last.txt");

    public static string? Read()
    {
        try
        {
            if (!File.Exists(Location)) return null;
            var path = File.ReadAllText(Location).Trim();
            return path.Length > 0 && File.Exists(path) ? path : null;
        }
        catch { return null; }
    }

    public static void Write(string path)
    {
        try
        {
            Directory.CreateDirectory(Folder);
            File.WriteAllText(Location, path);
        }
        catch { /* 记录失败不影响使用 */ }
    }
}
