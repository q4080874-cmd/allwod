using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace AllWod;

public sealed class TextIdConverter : JsonConverter<string>
{
    public override string Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        reader.TokenType == JsonTokenType.Number ? reader.GetInt64().ToString(CultureInfo.InvariantCulture) :
        reader.TokenType == JsonTokenType.String ? reader.GetString()! : throw new JsonException(T("ID 必须是文字或整数。"));
    public override void Write(Utf8JsonWriter writer, string value, JsonSerializerOptions options) => writer.WriteStringValue(value);
}

// Row-major cell keys let empty areas take no space in the work file.
public sealed record MapStroke(int Shape, int Color, int Brightness, bool Glow, string? Icon = null, string? Name = null)
{
    public static readonly string[] ShapeNames =
        ["横线", "竖线", "右斜线", "左斜线", "左半线", "右半线", "上半线", "下半线",
         "左上半线", "右上半线", "左下半线", "右下半线"];
    public static readonly string[] ShapeGlyphs =
        ["─", "│", "╱", "╲", "╴", "╶", "╵", "╷", "↖", "↗", "↙", "↘"];
}
public sealed class MapGrid
{
    public const int Side = 1450, Capacity = Side * Side;
    public int Background { get; set; } = 0xFFFFFF;
    public Dictionary<int, MapStroke> Lines { get; set; } = new();
    public static int Cell(int x, int y)
    {
        if ((uint)x >= Side || (uint)y >= Side) throw new ArgumentOutOfRangeException();
        return y * Side + x;
    }
    public void Validate(List<WodNode> children)
    {
        if (Lines == null || (uint)Background > 0xffffff ||
            Lines.Any(pair => (uint)pair.Key >= Capacity || pair.Value == null ||
                (uint)pair.Value.Shape >= 12 || (uint)pair.Value.Color > 0xffffff ||
                (uint)pair.Value.Brightness > 200))
            throw new InvalidDataException(T("地图线段或背景数据无效。"));
        var seen = new HashSet<int>();
        foreach (var n in children)
            if (n?.Type != "intro" || n.MapCell is not int key || (uint)key >= Capacity ||
                Lines.ContainsKey(key) || !seen.Add(key))
                throw new InvalidDataException(T("地图中的介绍位置无效或重叠。"));
    }
}

public sealed class WodNode
{
    [JsonConverter(typeof(TextIdConverter))] public string Id { get; set; } = "";
    public string Type { get; set; } = "folder";
    public string Name { get; set; } = "";
    public string? Body { get; set; }
    [JsonConverter(typeof(TextIdConverter))] public string? Target { get; set; }
    public string? Label { get; set; }
    /// <summary>实例自己的图标，PNG 的 base64。为空表示跟随属性默认图标。</summary>
    public string? Icon { get; set; }
    /// <summary>媒体文件的内部路径，形如 media/abc123.mp4；非媒体实例为空。</summary>
    public string? Media { get; set; }
    public MapGrid? Grid { get; set; }
    public int? MapCell { get; set; }
    public List<WodNode> Children { get; set; } = [];
    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }
}

public sealed class WodDocument
{
    public int Version { get; set; } = 1;
    public long NextId { get; set; } = 1;
    public List<WodNode> Tree { get; set; } = [];
    /// <summary>按属性设定的默认图标：type → PNG base64。</summary>
    public Dictionary<string, string>? TypeIcons { get; set; }
    [JsonExtensionData] public Dictionary<string, JsonElement>? Extra { get; set; }

    /// <summary>运行时的媒体仓库，不写进 JSON。</summary>
    [JsonIgnore] public MediaStore? Media { get; set; }

    public static readonly Dictionary<string, string> Types = new()
    {
        ["folder"] = "文件夹", ["world"] = "世界", ["map"] = "地图", ["character"] = "角色", ["item"] = "物品",
        ["rule"] = "规则", ["skill"] = "技能", ["place"] = "地点", ["history"] = "历史",
        ["intro"] = "介绍", ["relation"] = "关系", ["media"] = "媒体"
    };
    public static string TypeName(string type) => Types.GetValueOrDefault(type, type);
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull, MaxDepth = 256
    };

    public IEnumerable<WodNode> All() => Walk(Tree);
    public static IEnumerable<WodNode> Walk(IEnumerable<WodNode> roots)
    {
        foreach (var n in roots) { yield return n; foreach (var child in Walk(n.Children)) yield return child; }
    }
    public WodNode? Find(string? id) => id == null ? null : All().FirstOrDefault(n => n.Id == id);
    public WodNode? Parent(WodNode node) => All().FirstOrDefault(n => n.Children.Contains(node));
    public List<WodNode> Children(WodNode? parent) => parent?.Children ?? Tree;
    public bool Contains(WodNode node) => All().Contains(node);
    public static bool IsWithin(WodNode node, WodNode ancestor) => Walk([ancestor]).Contains(node);

    private string AllocateId(HashSet<string>? reserved = null)
    {
        var used = All().Select(n => n.Id).Concat(All().Select(n => n.Target).OfType<string>()).ToHashSet();
        if (reserved != null) used.UnionWith(reserved);
        while (used.Contains(NextId.ToString(CultureInfo.InvariantCulture))) NextId = checked(NextId + 1);
        var id = NextId.ToString(CultureInfo.InvariantCulture);
        NextId = checked(NextId + 1);
        return id;
    }
    private void CheckDestination(WodNode? parent, IEnumerable<WodNode> nodes, bool copying)
    {
        if (parent != null && !Contains(parent)) throw new InvalidOperationException(T("目标容器已消失。"));
        var list = nodes.ToList();
        if (parent == null)
        {
            if (list.Any(n => n.Type != "folder")) throw new InvalidOperationException(T("桌面只能放文件夹。"));
            var additional = list.Count(n => copying || !Tree.Contains(n));
            if (Tree.Count + additional > 80) throw new InvalidOperationException(T("桌面最多放 80 个文件夹。"));
        }
        if (parent?.Type == "map")
        {
            if (list.Any(n => n.Type != "intro")) throw new InvalidOperationException(T("地图上只能放线段和介绍。"));
            var added = list.Count(n => copying || !parent.Children.Contains(n));
            if (parent.Children.Count + parent.Grid!.Lines.Count + added > MapGrid.Capacity)
                throw new InvalidOperationException(T("地图已满。"));
        }
        if (!copying && parent != null && list.Any(n => IsWithin(parent, n)))
            throw new InvalidOperationException(T("不能把实例移入它自己或它的子实例。"));
    }
    private static void Position(List<WodNode> nodes, WodNode? parent, int? requested = null)
    {
        if (parent?.Type != "map") { foreach (var n in nodes) n.MapCell = null; return; }
        var occupied = parent.Children.Select(n => n.MapCell!.Value).ToHashSet();
        var next = requested ?? 0;
        bool Free(int key) => !occupied.Contains(key) && !parent.Grid!.Lines.ContainsKey(key);
        if (requested.HasValue && ((uint)next >= MapGrid.Capacity || !Free(next)))
            throw new InvalidOperationException(T("请在地图范围内选择空格。"));
        foreach (var n in nodes)
        {
            while (!Free(next)) next = (next + 1) % MapGrid.Capacity;
            n.MapCell = next;
            occupied.Add(next);
        }
    }
    public WodNode Create(WodNode? parent, string type, int? cell = null)
    {
        if (!Types.ContainsKey(type)) throw new InvalidOperationException(T("未知的实例属性。"));
        var n = new WodNode { Type = type, Name = type == "folder" ? T("新建文件夹") : Loc.TypeName(type) };
        CheckDestination(parent, [n], true);
        if (type == "map") n.Grid = new MapGrid();
        Position([n], parent, cell);
        n.Id = AllocateId(); Children(parent).Add(n); return n;
    }
    public void ChangeId(WodNode node, string id)
    {
        if (string.IsNullOrWhiteSpace(id)) throw new InvalidOperationException(T("ID 不能为空。"));
        if (node.Id == id) return;
        if (All().Any(n => n.Id == id)) throw new InvalidOperationException(T("这个 ID 已被使用。"));
        if (All().Any(n => n.Target == id)) throw new InvalidOperationException(T("这个 ID 已被已删除对象的引用占用。"));
        var old = node.Id; node.Id = id;
        foreach (var n in All().Where(n => n.Target == old)) n.Target = id;
    }
    public List<WodNode> OrderedRoots(IEnumerable<WodNode> nodes)
    {
        var set = nodes.Where(Contains).ToHashSet();
        return All().Where(n => set.Contains(n) && !set.Any(a => a != n && IsWithin(n, a))).ToList();
    }
    public void Delete(IEnumerable<WodNode> nodes)
    {
        foreach (var n in OrderedRoots(nodes)) Children(Parent(n)).Remove(n);
    }
    public List<WodNode> Move(IEnumerable<WodNode> nodes, WodNode? parent, int? insertion = null)
    {
        var roots = OrderedRoots(nodes); CheckDestination(parent, roots, false);
        var target = Children(parent); var at = Math.Clamp(insertion ?? target.Count, 0, target.Count);
        at -= roots.Count(n => target.Contains(n) && target.IndexOf(n) < at);
        foreach (var n in roots) Children(Parent(n)).Remove(n);
        Position(roots, parent);
        target.InsertRange(Math.Clamp(at, 0, target.Count), roots); return roots;
    }
    public List<WodNode> Copy(IEnumerable<WodNode> snapshots, WodNode? parent)
    {
        var copies = Snapshot(snapshots); CheckDestination(parent, copies, true);
        var map = new Dictionary<string, string>(); var reserved = new HashSet<string>();
        foreach (var n in Walk(copies)) { var id = AllocateId(reserved); map[n.Id] = id; reserved.Add(id); }
        foreach (var n in Walk(copies))
        {
            n.Id = map[n.Id];
            if (n.Target != null && map.TryGetValue(n.Target, out var replacement)) n.Target = replacement;
        }
        Position(copies, parent);
        Children(parent).AddRange(copies); return copies;
    }
    public static List<WodNode> Snapshot(IEnumerable<WodNode> nodes) =>
        JsonSerializer.Deserialize<List<WodNode>>(JsonSerializer.Serialize(nodes.ToList(), JsonOptions), JsonOptions)!;

    public string Read(IEnumerable<WodNode> roots)
    {
        var text = new StringBuilder();

        // 显示宽度：汉字与全角符号算 2，其余算 1
        static int Width(string value)
        {
            var width = 0;
            foreach (var ch in value)
                width += (ch >= 0x1100 && ch <= 0x115F) || (ch >= 0x2E80 && ch <= 0xA4CF) ||
                         (ch >= 0xAC00 && ch <= 0xD7A3) || (ch >= 0xF900 && ch <= 0xFAFF) ||
                         (ch >= 0xFE30 && ch <= 0xFE4F) || (ch >= 0xFF00 && ch <= 0xFF60) ||
                         (ch >= 0xFFE0 && ch <= 0xFFE6) ? 2 : 1;
            return width;
        }
        static string PadRight(string value, int width) => value + new string(' ', Math.Max(0, width - Width(value)));
        static string PadLeft(string value, int width) => new string(' ', Math.Max(0, width - Width(value))) + value;

        void AppendBody(WodNode n, string indent, WodNode? parent, string lead)
        {
            text.Append(indent).Append(lead).Append(n.Name).Append('（').Append(n.Id).Append('）');
            if (n.Media != null) text.Append("：媒体 ").Append(Path.GetFileName(n.Media));
            if (!string.IsNullOrEmpty(n.Body)) text.Append('：').Append(n.Body.Replace("\r\n", "\n").Replace("\n", Environment.NewLine + indent + "  "));
            if (n.Type == "relation")
            {
                var target = Find(n.Target);
                text.Append('：').Append(parent?.Name ?? "当前实例").Append(" ↔ ")
                    .Append(target?.Name ?? "该对象已消失").Append('：').Append(n.Label ?? n.Name);
            }
            text.AppendLine();
        }

        // 地图画成一张字符网格：列号在上、行号在左，左上角为 (1, 1)；空行空列不画。
        void AppendMap(WodNode map, int depth)
        {
            var indent = new string(' ', depth * 2);
            var grid = map.Grid!;
            const int MaxWidth = 6;          // 一个字宽 2，最多放三个汉字
            var cells = new List<(int Column, int Row, string? Label, WodNode? Note)>();
            foreach (var pair in grid.Lines)
            {
                var stroke = pair.Value;
                var label = !string.IsNullOrWhiteSpace(stroke.Name) ? stroke.Name.Trim()
                    : stroke.Icon != null ? "图片"
                    : MapStroke.ShapeGlyphs[Math.Clamp(stroke.Shape, 0, MapStroke.ShapeGlyphs.Length - 1)];
                cells.Add((pair.Key % MapGrid.Side + 1, pair.Key / MapGrid.Side + 1, label, null));
            }
            foreach (var child in map.Children)
                if (child.MapCell is int cell)
                    cells.Add((cell % MapGrid.Side + 1, cell / MapGrid.Side + 1, child.Name, child));

            text.Append(indent).Append(map.Name).Append('（').Append(map.Id).Append('）')
                .Append("：地图 ").Append(MapGrid.Side).Append(" × ").Append(MapGrid.Side)
                .Append(" 格，左上角为 (1, 1)，背景 #").Append(grid.Background.ToString("X6"))
                .Append("，共 ").Append(cells.Count).Append(" 项");
            if (!string.IsNullOrEmpty(map.Body))
                text.Append('：').Append(map.Body.Replace("\r\n", "\n").Replace("\n", Environment.NewLine + indent + "  "));
            text.AppendLine();
            if (cells.Count == 0) return;

            var columns = cells.Select(c => c.Column).Distinct().OrderBy(c => c).ToList();
            var rows = cells.Select(c => c.Row).Distinct().OrderBy(r => r).ToList();
            var widths = columns.ToDictionary(c => c, _ => 1);
            foreach (var cell in cells)
            {
                var shown = Width(cell.Label!) <= MaxWidth ? cell.Label! : "?";
                widths[cell.Column] = Math.Max(widths[cell.Column], Math.Max(1, Width(shown)));
            }
            var rowWidth = rows.Max(r => r.ToString().Length);
            var gutter = indent + "  ";
            text.AppendLine(gutter + new string(' ', rowWidth) + "  " +
                string.Join("  ", columns.Select(c => PadLeft(c.ToString(), widths[c]))));
            foreach (var row in rows)
            {
                var line = new StringBuilder(gutter).Append(PadLeft(row.ToString(), rowWidth)).Append("  ");
                line.Append(string.Join("  ", columns.Select(column =>
                {
                    var cell = cells.FirstOrDefault(x => x.Column == column && x.Row == row);
                    var shown = cell.Label == null ? "·" : Width(cell.Label) <= MaxWidth ? cell.Label : "?";
                    return PadRight(shown, widths[column]);
                })));
                text.AppendLine(line.ToString());
            }

            var longNames = cells.Where(c => Width(c.Label!) > MaxWidth)
                .OrderBy(c => c.Row).ThenBy(c => c.Column).ToList();
            if (longNames.Count > 0)
            {
                text.AppendLine();
                text.Append(indent).AppendLine("  ? 对应：");
                foreach (var cell in longNames)
                    text.Append(indent).Append("    (").Append(cell.Column).Append(", ").Append(cell.Row).Append(") ")
                        .Append(cell.Label).Append(cell.Note != null ? "（" + cell.Note.Id + "）" : "").AppendLine();
            }

            var notes = map.Children.Where(c => c.MapCell != null).OrderBy(c => c.MapCell).ToList();
            if (notes.Count > 0)
            {
                text.AppendLine();
                text.Append(indent).AppendLine("  格内介绍：");
                foreach (var note in notes)
                {
                    var cell = note.MapCell!.Value;
                    var lead = $"({cell % MapGrid.Side + 1}, {cell / MapGrid.Side + 1}) ";
                    AppendBody(note, indent + "    ", map, lead);
                    foreach (var grandchild in note.Children) Append(grandchild, depth + 3, note);
                }
            }
        }

        void Append(WodNode n, int depth, WodNode? parent)
        {
            if (n.Type == "map" && n.Grid != null) { AppendMap(n, depth); return; }
            var indent = new string(' ', depth * 2);
            AppendBody(n, indent, parent, "");
            foreach (var child in n.Children) Append(child, depth + 1, n);
        }
        foreach (var n in roots) Append(n, 0, Parent(n));
        return text.ToString().TrimEnd('\r', '\n');
    }
    public void Validate()
    {
        if (Version != 1) throw new InvalidDataException(T("无法打开这个版本的工作文件。"));
        if (Tree == null || Tree.Count > 80 || Tree.Any(n => n == null || n.Type != "folder"))
            throw new InvalidDataException(T("桌面数据不符合文件夹规则。"));
        var ids = new HashSet<string>();
        void Check(IEnumerable<WodNode> nodes, int depth)
        {
            if (depth > 100) throw new InvalidDataException(T("实例嵌套超过 100 层。"));
            foreach (var n in nodes)
            {
                if (n == null || string.IsNullOrWhiteSpace(n.Id) || !ids.Add(n.Id) || string.IsNullOrWhiteSpace(n.Name)
                    || string.IsNullOrWhiteSpace(n.Type) || n.Children == null)
                    throw new InvalidDataException(T("工作文件含有空属性或重复 ID。"));
                if (n.Type == "map")
                {
                    if (n.Grid == null) throw new InvalidDataException(T("地图缺少网格数据。"));
                    n.Grid.Validate(n.Children);
                }
                Check(n.Children, depth + 1);
            }
        }
        Check(Tree, 0);
        NextId = Math.Max(1, NextId);
        foreach (var id in ids.Concat(All().Select(n => n.Target).OfType<string>()))
            if (long.TryParse(id, out var number) && number >= NextId)
                NextId = checked(number + 1);
    }
    public static WodDocument Load(string path) => WodContainer.Load(path);
    public void Save(string path) => WodContainer.Save(this, path);
    public static WodDocument Example()
    {
        var d = new WodDocument();
        var folder = d.Create(null, "folder"); folder.Name = "文件夹";
        BuildExampleWorld(d, folder, "初始世界", "角色A", "角色B", "地点", "历史", "介绍", "这是角色A", "本人", "敌人", "初始世界");
        BuildExampleWorld(d, folder, "Initial World", "Character A", "Character B", "Place", "History", "Introduction", "This is Character A", "Self", "Enemy", "Initial World");
        BuildExampleWorld(d, folder, "はじまりの世界", "キャラA", "キャラB", "場所", "歴史", "紹介", "これはキャラAです", "本人", "敵", "はじまりの世界");
        return d;
    }
    private static void BuildExampleWorld(WodDocument d, WodNode folder, string worldName, string aName, string bName,
        string placeName, string historyName, string introName, string introBody, string selfLabel, string enemyLabel, string childName)
    {
        var world = d.Create(folder, "world"); world.Name = worldName;
        var a = d.Create(world, "character"); a.Name = aName;
        var b = d.Create(world, "character"); b.Name = bName;
        var place = d.Create(world, "place"); place.Name = placeName;
        d.Create(world, "history").Name = historyName;
        var intro = d.Create(a, "intro"); intro.Name = introName; intro.Body = introBody;
        var self = d.Create(a, "relation"); self.Name = selfLabel; self.Target = a.Id; self.Label = selfLabel;
        var enemy = d.Create(a, "relation"); enemy.Name = enemyLabel; enemy.Target = b.Id; enemy.Label = enemyLabel;
        d.Create(place, "place").Name = childName;
    }
}
