using System.IO.Compression;
using System.Text;

namespace AllWod;

/// <summary>
/// 日文读音。假名按赫本式转写，带促音、长音处理；汉字先按词表做最长匹配，
/// 词表没有的再按单字训读（无训读则音读）兜底，两者都没有就原样保留。
/// </summary>
public static class Japanese
{
    // 假名到罗马字。两字符组合在前，单字符在后。
    private const string KanaPairs =
        "きゃkya きゅkyu きょkyo きぇkye しゃsha しゅshu しょsho しぇshe " +
        "ちゃcha ちゅchu ちょcho ちぇche にゃnya にゅnyu にょnyo ひゃhya ひゅhyu ひょhyo " +
        "みゃmya みゅmyu みょmyo りゃrya りゅryu りょryo ぎゃgya ぎゅgyu ぎょgyo " +
        "じゃja じゅju じょjo じぇje びゃbya びゅbyu びょbyo ぴゃpya ぴゅpyu ぴょpyo " +
        "ふぁfa ふぃfi ふぇfe ふぉfo ふゅfyu てぃti てゅtyu でぃdi でゅdyu うぃwi うぇwe うぉwo " +
        "ゔぁva ゔぃvi ゔぇve ゔぉvo とぅtu どぅdu つぁtsa つぃtsi つぇtse つぉtso いぇye " +
        "あa いi うu えe おo かka きki くku けke こko さsa しshi すsu せse そso " +
        "たta ちchi つtsu てte とto なna にni ぬnu ねne のno はha ひhi ふfu へhe ほho " +
        "まma みmi むmu めme もmo やya ゆyu よyo らra りri るru れre ろro わwa をo んn " +
        "がga ぎgi ぐgu げge ごgo ざza じji ずzu ぜze ぞzo だda ぢji づzu でde どdo " +
        "ばba びbi ぶbu べbe ぼbo ぱpa ぴpi ぷpu ぺpe ぽpo ゔvu ゐi ゑe " +
        "ぁa ぃi ぅu ぇe ぉo ゃya ゅyu ょyo ゎwa";

    private static readonly Lazy<Dictionary<string, string>> Pairs = new(ParsePairs);
    private static readonly Lazy<Tables> Reference = new(Load);

    private sealed record Tables(Dictionary<string, string> Words, Dictionary<char, string> Chars);

    public static string Romanize(string? text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        var tables = Reference.Value;
        var builder = new StringBuilder(text.Length * 4);
        var index = 0;
        while (index < text.Length)
        {
            var ch = text[index];
            if (ch == 'っ')
            {
                var (sound, next) = Syllable(text, index + 1);
                if (sound.Length > 0)
                    builder.Append(sound.StartsWith("ch", StringComparison.Ordinal) ? "t" + sound : (char)sound[0] + sound);
                index = next;
                continue;
            }
            if (ch == 'ー')
            {
                if (builder.Length > 0)
                    for (var i = builder.Length - 1; i >= 0; i--)
                        if ("aiueo".Contains(builder[i])) { builder.Append(builder[i]); break; }
                index++;
                continue;
            }
            if (IsKana(ch))
            {
                var (sound, next) = Syllable(text, index);
                builder.Append(sound);
                index = next;
                continue;
            }
            if (TryWord(text, index, tables.Words, out var length, out var word))
            {
                builder.Append(word);
                index += length;
                continue;
            }
            if (tables.Chars.TryGetValue(ch, out var reading))
            {
                builder.Append(reading);
                index++;
                continue;
            }
            builder.Append(char.ToLowerInvariant(ch));
            index++;
        }
        return builder.ToString();
    }

    public static bool HasKana(string? text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        foreach (var ch in text) if (IsKana(ch) || ch == 'ー') return true;
        return false;
    }

    private static bool IsKana(char ch) => ch is >= '\u3041' and <= '\u3096' or >= '\u30A1' and <= '\u30FA';

    private static (string Sound, int Next) Syllable(string text, int index)
    {
        if (index >= text.Length) return ("", index);
        if (index + 1 < text.Length && text[index + 1] != 'っ' && text[index + 1] != 'ー')
        {
            var pair = string.Concat(Hiragana(text[index]), Hiragana(text[index + 1]));
            if (Pairs.Value.TryGetValue(pair, out var combo)) return (combo, index + 2);
        }
        if (Pairs.Value.TryGetValue(Hiragana(text[index]).ToString(), out var single)) return (single, index + 1);
        return ("", index + 1);
    }

    // 片假名折成平假名再查表
    private static char Hiragana(char ch) => ch is >= '\u30A1' and <= '\u30F6' ? (char)(ch - 0x60) : ch;

    private static bool TryWord(string text, int index, Dictionary<string, string> words,
        out int length, out string sound)
    {
        // 单字也要查：名字表里有大量单字姓名（葵、蓮、凛），比通用单字兜底更准。
        for (var size = Math.Min(4, text.Length - index); size >= 1; size--)
        {
            if (words.TryGetValue(text.Substring(index, size), out sound!))
            {
                length = size;
                return true;
            }
        }
        length = 0;
        sound = "";
        return false;
    }

    private static Dictionary<string, string> ParsePairs()
    {
        var map = new Dictionary<string, string>(256);
        foreach (var item in KanaPairs.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var split = item.Length - 1;
            while (split > 0 && char.IsAsciiLetterLower(item[split - 1])) split--;
            map[item[..split]] = item[split..];
        }
        return map;
    }

    private static Tables Load()
    {
        var words = new Dictionary<string, string>(JapaneseData.WordCount);
        foreach (var line in Lines(JapaneseData.Words))
        {
            var tab = line.IndexOf('\t');
            if (tab > 0) words[line[..tab]] = line[(tab + 1)..];
        }
        var chars = new Dictionary<char, string>(JapaneseData.CharCount);
        foreach (var line in Lines(JapaneseData.Chars))
        {
            var tab = line.IndexOf('\t');
            if (tab <= 0) continue;
            if (int.TryParse(line.AsSpan(0, tab), System.Globalization.NumberStyles.HexNumber,
                    System.Globalization.CultureInfo.InvariantCulture, out var code) && code <= char.MaxValue)
                chars[(char)code] = line[(tab + 1)..];
        }
        return new Tables(words, chars);
    }

    private static IEnumerable<string> Lines(string packed)
    {
        using var source = new MemoryStream(Convert.FromBase64String(packed));
        using var gzip = new GZipStream(source, CompressionMode.Decompress);
        using var reader = new StreamReader(gzip, Encoding.UTF8);
        for (var line = reader.ReadLine(); line != null; line = reader.ReadLine()) yield return line;
    }
}
