using System.Globalization;
using System.IO.Compression;
using System.Text;

namespace AllWod;

/// <summary>
/// 读音转写。汉字取不带声调的小写拼音并把音节直接拼接；其余文字按各自的读音表逐字转写；
/// 没有读音的文字原样保留，仍照常参与原文匹配。
/// </summary>
public static class Translit
{
    private static readonly Lazy<Dictionary<int, string>> Reference = new(Load);

    public static string Romanize(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var table = Reference.Value;
        var builder = new StringBuilder(text.Length * 4);
        var pending = "";
        foreach (var rune in text.EnumerateRunes())
        {
            var code = rune.Value;
            string piece;
            if (code >= '0' && code <= '9') piece = rune.ToString();
            else if (code < 0x80) piece = char.ToLowerInvariant((char)code).ToString();
            else if (IsLeadingThaiVowel(code)) { pending += table.GetValueOrDefault(code, ""); continue; }
            else if (Rune.GetUnicodeCategory(rune) == UnicodeCategory.NonSpacingMark) continue;
            else piece = table.TryGetValue(code, out var value) ? value : rune.ToString().ToLowerInvariant();

            // 泰文的 เ แ โ ใ ไ 写在辅音前面，读音却跟在辅音后面。
            if (pending.Length > 0 && IsThaiConsonant(code))
            {
                builder.Append(piece).Append(pending);
                pending = "";
            }
            else builder.Append(piece);
        }
        builder.Append(pending);
        return builder.ToString();
    }

    private static bool IsLeadingThaiVowel(int code) => code is >= 0x0E40 and <= 0x0E44;
    private static bool IsThaiConsonant(int code) => code is >= 0x0E01 and <= 0x0E2E;

    private static Dictionary<int, string> Load()
    {
        var map = new Dictionary<int, string>(TranslitData.Count);
        using var packed = new MemoryStream(Convert.FromBase64String(TranslitData.Packed));
        using var gzip = new GZipStream(packed, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip, Encoding.UTF8);
        for (var line = reader.ReadLine(); line != null; line = reader.ReadLine())
        {
            var tab = line.IndexOf('\t');
            if (tab <= 0) continue;
            if (!int.TryParse(line.AsSpan(0, tab), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var code)) continue;
            map[code] = line[(tab + 1)..];
        }
        return map;
    }
}
