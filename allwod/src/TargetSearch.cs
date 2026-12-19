namespace AllWod;

/// <summary>
/// 关系目标候选的排序：先原文匹配，再读音匹配，最后没有匹配的。
/// 读音先按汉字拼音与各脚本转写匹配，没命中再按日文读音匹配（山田 → yamada）。
/// 同一类里按首次出现位置升序，位置相同则保持候选项的原始次序。
/// 每次排序都从原始候选列表重算，不沿用上一次结果。
/// </summary>
public static class TargetSearch
{
    public static List<T> Rank<T>(IReadOnlyList<T> items, Func<T, string> nameOf, string? term)
    {
        var text = term ?? "";
        var phonetic = Translit.Romanize(text);
        var japanese = Japanese.Romanize(text);
        var keys = new (int Category, int Position, int Origin)[items.Count];
        for (var origin = 0; origin < items.Count; origin++)
        {
            var name = nameOf(items[origin]) ?? "";
            if (text.Length == 0)
            {
                keys[origin] = (0, 0, origin);
                continue;
            }
            var direct = name.IndexOf(text, StringComparison.OrdinalIgnoreCase);
            if (direct >= 0)
            {
                keys[origin] = (0, direct, origin);
                continue;
            }
            var bySound = phonetic.Length == 0 ? -1 : Translit.Romanize(name).IndexOf(phonetic, StringComparison.Ordinal);
            if (bySound < 0 && japanese.Length > 0)
                bySound = Japanese.Romanize(name).IndexOf(japanese, StringComparison.Ordinal);
            keys[origin] = bySound >= 0 ? (1, bySound, origin) : (2, int.MaxValue, origin);
        }
        return Enumerable.Range(0, items.Count)
            .OrderBy(i => keys[i].Category)
            .ThenBy(i => keys[i].Position)
            .ThenBy(i => keys[i].Origin)
            .Select(i => items[i])
            .ToList();
    }
}
