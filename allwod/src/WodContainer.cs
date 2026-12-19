using System.IO.Compression;
using System.Text;
using System.Text.Json;

namespace AllWod;

/// <summary>
/// .wod 容器：本质是 zip，里面放 document.json 与 media/ 下的原始媒体文件。
/// 旧的纯 JSON .wod 仍能打开，下次保存时自动升级成容器。
/// </summary>
public static class WodContainer
{
    private const string DocumentEntry = "document.json";

    public static bool IsContainer(string path)
    {
        using var stream = File.OpenRead(path);
        Span<byte> magic = stackalloc byte[4];
        return stream.Read(magic) == 4 && magic[0] == (byte)'P' && magic[1] == (byte)'K'
               && magic[2] == 3 && magic[3] == 4;
    }

    public static WodDocument Load(string path)
    {
        var document = IsContainer(path) ? LoadContainer(path) : LoadLegacy(path);
        document.Validate();
        return document;
    }

    private static WodDocument LoadLegacy(string path)
    {
        var document = JsonSerializer.Deserialize<WodDocument>(File.ReadAllText(path, Encoding.UTF8), WodDocument.JsonOptions)
                       ?? throw new InvalidDataException("工作文件为空。");
        document.Media = new MediaStore();
        return document;
    }

    private static WodDocument LoadContainer(string path)
    {
        using var archive = ZipFile.OpenRead(path);
        var entry = archive.GetEntry(DocumentEntry)
                    ?? throw new InvalidDataException("工作文件缺少 document.json。");
        using var stream = entry.Open();
        var document = JsonSerializer.Deserialize<WodDocument>(stream, WodDocument.JsonOptions)
                       ?? throw new InvalidDataException("工作文件为空。");
        var store = new MediaStore();
        document.Media = store;
        foreach (var media in archive.Entries)
        {
            if (!media.FullName.StartsWith("media/", StringComparison.OrdinalIgnoreCase) || media.Length == 0) continue;
            using var source = media.Open();
            using var buffer = new MemoryStream();
            source.CopyTo(buffer);
            store.Add(media.FullName, buffer.ToArray());
        }
        return document;
    }

    public static void Save(WodDocument document, string path)
    {
        document.Validate();
        path = Path.GetFullPath(path);
        var temporary = Path.Combine(Path.GetDirectoryName(path)!,
            "." + Path.GetFileName(path) + "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            using (var file = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            using (var archive = new ZipArchive(file, ZipArchiveMode.Create))
            {
                var documentEntry = archive.CreateEntry(DocumentEntry, CompressionLevel.Optimal);
                using (var target = documentEntry.Open())
                using (var writer = new StreamWriter(target, new UTF8Encoding(false)))
                    writer.Write(JsonSerializer.Serialize(document, WodDocument.JsonOptions));

                if (document.Media != null)
                {
                    foreach (var media in document.Media.Referenced(document))
                    {
                        var mediaEntry = archive.CreateEntry(media.InternalPath, CompressionLevel.Optimal);
                        using var target = mediaEntry.Open();
                        using var source = File.OpenRead(media.FilePath);
                        source.CopyTo(target);
                    }
                }
            }
            if (File.Exists(path)) File.Replace(temporary, path, null);
            else File.Move(temporary, path);
        }
        finally { if (File.Exists(temporary)) File.Delete(temporary); }
    }

    /// <summary>打包：把 document.json 与用到的媒体原样摊到一个文件夹里。</summary>
    public static int Export(WodDocument document, string folder)
    {
        Directory.CreateDirectory(folder);
        var mediaFolder = Path.Combine(folder, "media");
        File.WriteAllText(Path.Combine(folder, DocumentEntry),
            JsonSerializer.Serialize(document, WodDocument.JsonOptions), new UTF8Encoding(false));
        var count = 0;
        if (document.Media == null) return count;
        foreach (var media in document.Media.Referenced(document))
        {
            Directory.CreateDirectory(mediaFolder);
            var target = Path.Combine(folder, media.InternalPath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(media.FilePath, target, true);
            count++;
        }
        return count;
    }
}
