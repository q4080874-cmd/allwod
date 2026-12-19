using System.Diagnostics;
using System.Text;

namespace AllWod;

public enum MediaKind { Image, Audio, Video, Other }

public sealed class MediaEntry
{
    public string InternalPath { get; init; } = "";
    public string FilePath { get; init; } = "";
    public MediaKind Kind { get; init; }
}

/// <summary>
/// 媒体文件的运行时仓库。导入的文件先落在临时目录，保存时整体写进 .wod 容器，
/// 打开容器时再解包到临时目录供图标与播放使用；退出时清理。
/// </summary>
public sealed class MediaStore : IDisposable
{
    private static readonly string[] ImageExtensions =
        [".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".ico", ".tif", ".tiff", ".avif"];
    private static readonly string[] AudioExtensions =
        [".mp3", ".wav", ".wma", ".m4a", ".aac", ".flac", ".ogg", ".oga", ".opus", ".aiff", ".mid"];
    private static readonly string[] VideoExtensions =
        [".mp4", ".wmv", ".avi", ".mov", ".mkv", ".webm", ".m4v", ".mpg", ".mpeg", ".ts", ".3gp"];

    private readonly Dictionary<string, MediaEntry> entries = new(StringComparer.OrdinalIgnoreCase);
    private string? root;
    private bool disposed;

    public static MediaKind KindOf(string extension) =>
        ImageExtensions.Contains(extension) ? MediaKind.Image :
        AudioExtensions.Contains(extension) ? MediaKind.Audio :
        VideoExtensions.Contains(extension) ? MediaKind.Video : MediaKind.Other;

    public string Root
    {
        get
        {
            if (root != null) return root;
            root = Path.Combine(Path.GetTempPath(), "allwod-media",
                Environment.ProcessId.ToString() + "-" + Guid.NewGuid().ToString("N")[..8]);
            Directory.CreateDirectory(root);
            AppDomain.CurrentDomain.ProcessExit += (_, _) => Dispose();
            return root;
        }
    }

    /// <summary>把外部文件复制进仓库，返回内部路径（形如 media/abc123.mp4）。</summary>
    public MediaEntry Import(string sourcePath)
    {
        var extension = Path.GetExtension(sourcePath).ToLowerInvariant();
        var internalPath = "media/" + Guid.NewGuid().ToString("N")[..12] + extension;
        var target = Path.Combine(Root, Path.GetFileName(internalPath));
        File.Copy(sourcePath, target, true);
        var entry = new MediaEntry { InternalPath = internalPath, FilePath = target, Kind = KindOf(extension) };
        entries[internalPath] = entry;
        return entry;
    }

    /// <summary>打开容器时把条目写进临时目录。</summary>
    public MediaEntry Add(string internalPath, byte[] bytes)
    {
        var extension = Path.GetExtension(internalPath).ToLowerInvariant();
        var target = Path.Combine(Root, Path.GetFileName(internalPath));
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        File.WriteAllBytes(target, bytes);
        var entry = new MediaEntry { InternalPath = internalPath, FilePath = target, Kind = KindOf(extension) };
        entries[internalPath] = entry;
        return entry;
    }

    public MediaEntry? Find(string? internalPath) =>
        internalPath != null && entries.TryGetValue(internalPath, out var entry) ? entry : null;

    public string? FileOf(string? internalPath) => Find(internalPath)?.FilePath;

    public IEnumerable<MediaEntry> Referenced(WodDocument document)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var node in document.All())
        {
            if (node.Media == null || !seen.Add(node.Media)) continue;
            if (entries.TryGetValue(node.Media, out var entry) && File.Exists(entry.FilePath))
                yield return entry;
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        try { if (root != null && Directory.Exists(root)) Directory.Delete(root, true); }
        catch { /* 临时文件删不掉不影响使用 */ }
    }
}
