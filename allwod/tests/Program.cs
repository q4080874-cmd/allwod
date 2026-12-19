using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using AllWod;

var passed = 0;
void Check(string name, Action test)
{
    try { test(); passed++; Console.WriteLine("PASS " + name); }
    catch (Exception ex) { Console.Error.WriteLine("FAIL " + name + ": " + ex); Environment.Exit(1); }
}
void Assert(bool condition) { if (!condition) throw new Exception("Assertion failed"); }
void Reject(Action action) { try { action(); } catch (InvalidOperationException) { return; } throw new Exception("Expected rejection"); }

Check("Initial hierarchy and relation examples", () =>
{
    var d = WodDocument.Example(); d.Validate();
    Assert(d.Tree.Count == 1 && d.Tree[0].Children[0].Children.Count == 4);
    var a = d.All().Single(n => n.Name == "角色A");
    Assert(a.Children.Count == 3 && a.Children[0].Body == "这是角色A");
    Assert(a.Children[1].Target == a.Id && d.Read([a]).Contains("角色A ↔ 角色B：敌人"));
});
Check("Desktop type restrictions and 80-folder capacity", () =>
{
    var d = new WodDocument(); Reject(() => d.Create(null, "world"));
    for (var i = 0; i < 80; i++) d.Create(null, "folder");
    Reject(() => d.Create(null, "folder"));
    d.Delete([d.Tree[0]]); d.Create(null, "folder"); Assert(d.Tree.Count == 80);
});
Check("Rename ID updates every reference and rejects collisions atomically", () =>
{
    var d = WodDocument.Example(); var a = d.All().Single(n => n.Name == "角色A");
    d.ChangeId(a, "猫／Ⅰ・ねこ"); Assert(a.Children[1].Target == a.Id);
    var before = a.Id; Reject(() => d.ChangeId(a, d.Tree[0].Id)); Assert(a.Id == before);
    Reject(() => d.ChangeId(a, " ")); Assert(a.Id == before);
});
Check("Delete retains reference position as a missing-object placeholder", () =>
{
    var d = WodDocument.Example(); var a = d.All().Single(n => n.Name == "角色A");
    var b = d.All().Single(n => n.Name == "角色B"); var target = b.Id;
    d.Delete([b]); Assert(a.Children.Count == 3 && a.Children[2].Target == target);
    Assert(d.Read([a]).Contains("该对象已消失"));
    Reject(() => d.ChangeId(a, target));
});
Check("Copy remaps a whole forest including cross-root references", () =>
{
    var d = WodDocument.Example(); var a = d.All().Single(n => n.Name == "角色A"); var b = d.All().Single(n => n.Name == "角色B");
    var copies = d.Copy(WodDocument.Snapshot([a, b]), d.Parent(a));
    Assert(copies[0].Id != a.Id && copies[0].Children[1].Target == copies[0].Id);
    Assert(copies[0].Children[2].Target == copies[1].Id);
    Assert(d.All().Select(n => n.Id).Distinct().Count() == d.All().Count());
});
Check("Copy keeps external references and captures the copy-time content", () =>
{
    var d = WodDocument.Example(); var a = d.All().Single(n => n.Name == "角色A"); var b = d.All().Single(n => n.Name == "角色B");
    var snapshot = WodDocument.Snapshot([a]); a.Name = "已修改";
    var copy = d.Copy(snapshot, d.Parent(a))[0];
    Assert(copy.Name == "角色A" && copy.Children[2].Target == b.Id);
});
Check("Cut moves preserve identity and batch relative order", () =>
{
    var d = WodDocument.Example(); var world = d.Tree[0].Children[0]; var a = world.Children[0]; var b = world.Children[1];
    var target = d.Create(world, "folder"); var id = a.Id;
    d.Move([b, a], target); Assert(target.Children.SequenceEqual([a, b]) && a.Id == id);
    Assert(a.Children[2].Target == b.Id);
});
Check("Reject self/descendant moves and forbidden desktop moves without mutation", () =>
{
    var d = WodDocument.Example(); var folder = d.Tree[0]; var world = folder.Children[0];
    Reject(() => d.Move([folder], world)); Reject(() => d.Move([world], null));
    Assert(d.Tree[0] == folder && folder.Children[0] == world);
});
Check("Reorder a selection accounts for removals before the insertion index", () =>
{
    var d = WodDocument.Example(); var w = d.Tree[0].Children[0]; var before = w.Children.ToArray();
    d.Move([before[0], before[1]], w, 4);
    Assert(w.Children.SequenceEqual([before[2], before[3], before[0], before[1]]));
});
Check("Selecting an ancestor and descendant processes the subtree once", () =>
{
    var d = WodDocument.Example(); var a = d.All().Single(n => n.Name == "角色A");
    Assert(d.OrderedRoots([a.Children[0], a]).SequenceEqual([a]));
    d.Delete([a.Children[0], a]); Assert(!d.Contains(a));
});
Check("Read uses two-space indentation and preserves hierarchy order", () =>
{
    var d = new WodDocument(); var f = d.Create(null, "folder"); f.Name = "外层";
    var a = d.Create(f, "character"); a.Name = "角色";
    var i = d.Create(a, "intro"); i.Name = "介绍"; i.Body = "正文";
    Assert(d.Read([f]) == $"外层（1）{Environment.NewLine}  角色（2）{Environment.NewLine}    介绍（3）：正文");
});
Check("Save/reopen UTF-8 data, overwrite atomically, and remove temporary files", () =>
{
    var folder = Path.Combine(Environment.CurrentDirectory, ".allwod-check-" + Guid.NewGuid().ToString("N")); Directory.CreateDirectory(folder);
    try
    {
        var path = Path.Combine(folder, "test.wod"); var d = WodDocument.Example(); d.Save(path);
        var copy = WodDocument.Load(path); Assert(copy.Read(copy.Tree) == d.Read(d.Tree));
        d.Tree[0].Name = "中文・日本語"; d.Save(path); Assert(WodDocument.Load(path).Tree[0].Name == "中文・日本語");
        Assert(Directory.GetFiles(folder).Length == 1);
    }
    finally { Directory.Delete(folder, true); }
});
Check("Legacy numeric IDs and future extension fields round trip", () =>
{
    var json = "{\"version\":1,\"nextId\":1,\"custom\":42,\"tree\":[{\"id\":5,\"type\":\"folder\",\"name\":\"文件夹\",\"color\":\"red\",\"children\":[{\"id\":6,\"type\":\"relation\",\"name\":\"关系\",\"target\":5}]}]}";
    var d = System.Text.Json.JsonSerializer.Deserialize<WodDocument>(json, WodDocument.JsonOptions)!; d.Validate();
    Assert(d.Tree[0].Id == "5" && d.Tree[0].Children[0].Target == "5" && d.NextId == 7);
    Assert(d.Extra!["custom"].GetInt32() == 42 && d.Tree[0].Extra!["color"].GetString() == "red");
});
Check("Duplicate IDs and invalid root data cannot load", () =>
{
    var d = WodDocument.Example(); d.Tree[0].Children[0].Id = d.Tree[0].Id;
    try { d.Validate(); } catch (InvalidDataException) { return; }
    throw new Exception("Duplicate ID accepted");
});
Check("Romanize covers Chinese pinyin and other scripts", () =>
{
    Assert(Translit.Romanize("文件夹") == "wenjianjia");
    Assert(Translit.Romanize("闻") == "wen");
    Assert(Translit.Romanize("温度") == "wendu");
    Assert(Translit.Romanize("123") == "123");
    Assert(Translit.Romanize("Кирилл") == "kirill");
    Assert(Translit.Romanize("かな") == "kana");
    Assert(Translit.Romanize("한글") == "hangeul");
    Assert(Translit.Romanize("ไทย").Contains("thai"));
    Assert(Translit.Romanize("Café") == "cafe");
});
Check("Target search ranks by first literal match position", () =>
{
    var names = new List<string> { "123", "41", "23", "12" };
    Assert(string.Join(",", TargetSearch.Rank(names, n => n, "1")) == "123,12,41,23");
    Assert(string.Join(",", TargetSearch.Rank(names, n => n, "")) == "123,41,23,12");
});
Check("Target search puts literal matches before phonetic ones", () =>
{
    var names = new List<string> { "文件夹", "新闻", "闻讯", "温度", "其他" };
    Assert(string.Join(",", TargetSearch.Rank(names, n => n, "闻")) == "闻讯,新闻,文件夹,温度,其他");
    var mixed = new List<string> { "Кирилл", "Иван", "kirill" };
    Assert(string.Join(",", TargetSearch.Rank(mixed, n => n, "kir"))[0] == 'k');
});
Check("Japanese kanji use Japanese readings, not Chinese pinyin", () =>
{
    Assert(Japanese.Romanize("山田") == "yamada");
    Assert(Japanese.Romanize("田中") == "tanaka");
    Assert(Japanese.Romanize("東京") == "toukyou");
    Assert(Japanese.Romanize("会社") == "kaisha");
    Assert(Japanese.Romanize("五十嵐") == "igarashi");
    Assert(Japanese.Romanize("一ノ瀬") == "ichinose");
    Assert(Japanese.Romanize("宇都宮") == "utsunomiya");
    Assert(Japanese.Romanize("陽菜") == "hina");
    Assert(Japanese.Romanize("葵") == "aoi");
    Assert(Japanese.Romanize("かな") == "kana");
    Assert(Japanese.Romanize("まっちゃ") == "matcha");
    Assert(Japanese.Romanize("コーヒー") == "koohii");
    Assert(Japanese.Romanize("がっこう") == "gakkou");
    var names = new List<string> { "田中", "鈴木", "山田" };
    Assert(TargetSearch.Rank(names, n => n, "yamada")[0] == "山田");
    Assert(TargetSearch.Rank(names, n => n, "suzuki")[0] == "鈴木");
    var mixed = new List<string> { "山田太郎", "田中花子", "佐藤" };
    Assert(TargetSearch.Rank(mixed, n => n, "hanako")[0] == "田中花子");
});
Check("Recent remembers the last work file and forgets missing ones", () =>
{
    var folder = Path.Combine(Path.GetTempPath(), "allwod-recent-" + Guid.NewGuid().ToString("N"));
    var previous = Environment.GetEnvironmentVariable("ALLWOD_RECENT_DIR");
    Environment.SetEnvironmentVariable("ALLWOD_RECENT_DIR", folder);
    try
    {
        Directory.CreateDirectory(folder);
        Assert(Recent.Read() == null);
        var work = Path.Combine(folder, "示例.wod");
        File.WriteAllText(work, "{}");
        Recent.Write(work);
        Assert(Recent.Read() == work);
        File.Delete(work);
        Assert(Recent.Read() == null);
    }
    finally
    {
        Environment.SetEnvironmentVariable("ALLWOD_RECENT_DIR", previous);
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
    }
});
Check("Container keeps media bytes, icons and type icons", () =>
{
    var folder = Path.Combine(Path.GetTempPath(), "allwod-container-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(folder);
    try
    {
        var source = Path.Combine(folder, "片段.mp4");
        var payload = new byte[] { 0, 1, 2, 3, 4, 5, 250, 251 };
        File.WriteAllBytes(source, payload);

        var document = WodDocument.Example();
        document.Media = new MediaStore();
        var entry = document.Media.Import(source);
        var media = document.Create(document.Tree[0], "media");
        media.Name = "片段";
        media.Media = entry.InternalPath;
        media.Icon = Convert.ToBase64String([1, 2, 3]);
        document.TypeIcons = new Dictionary<string, string> { ["folder"] = Convert.ToBase64String([9, 9]) };

        var path = Path.Combine(folder, "工作.wod");
        document.Save(path);
        Assert(WodContainer.IsContainer(path));

        var copy = WodDocument.Load(path);
        var loaded = copy.All().Single(n => n.Type == "media");
        Assert(loaded.Media == entry.InternalPath && loaded.Name == "片段");
        Assert(loaded.Icon == media.Icon);
        Assert(copy.TypeIcons!["folder"] == document.TypeIcons["folder"]);
        var stored = copy.Media!.Find(loaded.Media)!;
        Assert(File.ReadAllBytes(stored.FilePath).SequenceEqual(payload));
        Assert(Directory.GetFiles(folder, "*.tmp").Length == 0);
    }
    finally { Directory.Delete(folder, true); }
});
Check("Legacy JSON work files still open and upgrade on save", () =>
{
    var folder = Path.Combine(Path.GetTempPath(), "allwod-legacy-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(folder);
    try
    {
        var path = Path.Combine(folder, "旧.wod");
        var json = "{\"version\":1,\"nextId\":2,\"tree\":[{\"id\":\"1\",\"type\":\"folder\",\"name\":\"旧工作\",\"children\":[]}]}";
        File.WriteAllText(path, json);
        var document = WodDocument.Load(path);
        Assert(document.Tree[0].Name == "旧工作" && !WodContainer.IsContainer(path));
        document.Save(path);
        Assert(WodContainer.IsContainer(path));
        Assert(WodDocument.Load(path).Tree[0].Name == "旧工作");
    }
    finally { Directory.Delete(folder, true); }
});
Check("Export writes document.json and media files side by side", () =>
{
    var folder = Path.Combine(Path.GetTempPath(), "allwod-export-" + Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(folder);
    try
    {
        var source = Path.Combine(folder, "音.mp3");
        File.WriteAllBytes(source, [7, 7, 7]);
        var document = WodDocument.Example();
        document.Media = new MediaStore();
        var entry = document.Media.Import(source);
        document.Create(document.Tree[0], "media").Media = entry.InternalPath;

        var target = Path.Combine(folder, "打包");
        var count = WodContainer.Export(document, target);
        Assert(count == 1);
        Assert(File.Exists(Path.Combine(target, "document.json")));
        var exported = Directory.GetFiles(Path.Combine(target, "media")).Single();
        Assert(File.ReadAllBytes(exported).SequenceEqual(new byte[] { 7, 7, 7 }));
        Assert(File.ReadAllText(Path.Combine(target, "document.json")).Contains(entry.InternalPath));
    }
    finally { Directory.Delete(folder, true); }
});
Check("Media kind is decided by extension", () =>
{
    Assert(MediaStore.KindOf(".mp4") == MediaKind.Video);
    Assert(MediaStore.KindOf(".png") == MediaKind.Image);
    Assert(MediaStore.KindOf(".mp3") == MediaKind.Audio);
    Assert(MediaStore.KindOf(".txt") == MediaKind.Other);
});
Check("Map sparse coordinates and nested introductions survive save and reopen", () =>
{
    var d = WodDocument.Example();
    var map = d.Create(d.Tree[0], "map");
    var g = map.Grid!;
    Assert(map.Name == "地图" && g.Lines.Count == 0);
    g.Background = 0x102030;
    for (int i=0;i<12;i++) g.Lines.Add(MapGrid.Cell(i,0),new MapStroke(i,0xff00+i,80+i,i%2==0, i==0 ? Convert.ToBase64String([1,2,3]) : null));
    int end = MapGrid.Cell(1449,1449);
    var note = d.Create(map,"intro",end);
    note.Body = "城门";
    d.Create(note,"character").Name = "守卫";
    var path = Path.Combine(Environment.CurrentDirectory,Guid.NewGuid()+".wod");
    try
    {
        d.Save(path);
        var restored = WodDocument.Load(path).Find(map.Id)!;
        Assert(restored.Grid!.Background == g.Background && restored.Grid.Lines.Count==12);
        Assert(g.Lines.All(p=>restored.Grid.Lines[p.Key]==p.Value));
        Assert(restored.Grid.Lines[MapGrid.Cell(0,0)].Icon == Convert.ToBase64String([1,2,3]));
        Assert(restored.Children.Single().MapCell == 2102499 && restored.Children[0].Body=="城门" &&
            restored.Children[0].Children[0].Name=="守卫");
    }
    finally { if(File.Exists(path)) File.Delete(path); }
});
Check("Map rejects occupied cells, invalid coordinates and unsupported children", () =>
{
    var d=WodDocument.Example();
    var map=d.Create(d.Tree[0],"map");
    map.Grid!.Lines[0]=new MapStroke(2,123,100,false);
    Reject(()=>d.Create(map,"intro",0));
    Reject(()=>d.Create(map,"intro",MapGrid.Capacity));
    Reject(()=>d.Create(map,"intro",-1));
    Reject(()=>d.Move([d.Tree[0].Children[0]],map));
    Reject(()=>d.Create(map,"character"));
    var note=d.Create(map,"intro");
    Assert(note.MapCell==1);
    Reject(()=>d.Create(map,"intro",1));
    map.Grid.Lines[1]=map.Grid.Lines[0];
    try { d.Validate(); } catch(InvalidDataException) { return; }
    throw new Exception("Accepted overlap");
});
Check("Map copies have independent lines and moving introductions preserves identity", () =>
{
    var d=WodDocument.Example();
    var folder=d.Tree[0];
    var map=d.Create(folder,"map");
    map.Grid!.Lines[0]=new MapStroke(4,42,40,true);
    var note=d.Create(map,"intro",88);
    var copy=d.Copy([map],folder).Single();
    copy.Grid!.Lines.Clear();
    Assert(map.Grid.Lines.Count==1 && copy.Children[0].MapCell==88 && copy.Children[0].Id!=note.Id);
    d.Move([note],folder);
    Assert(note.MapCell==null);
    d.Move([note],copy);
    Assert(note.MapCell==0 && d.Find(note.Id)==note);
    d.Validate();
});
Check("Map reads as a grid of coordinates with shapes, images, names and question marks", () =>
{
    var d = WodDocument.Example();
    var map = d.Create(d.Tree[0], "map");
    map.Name = "王城地图";
    var grid = map.Grid!;
    grid.Lines[MapGrid.Cell(0, 0)] = new MapStroke(1, 0x336699, 100, false);                    // (1,1) 竖线
    grid.Lines[MapGrid.Cell(1, 0)] = new MapStroke(1, 0x336699, 100, false);                    // (2,1) 竖线
    grid.Lines[MapGrid.Cell(4, 4)] = new MapStroke(0, 0x336699, 100, false, Convert.ToBase64String([1]));   // (5,5) 图片
    grid.Lines[MapGrid.Cell(5, 4)] = new MapStroke(0, 0x336699, 100, false, Convert.ToBase64String([1]), "北门"); // (6,5) 北门
    grid.Lines[MapGrid.Cell(8, 8)] = new MapStroke(0, 0x336699, 100, false, null, "秘密通道入口"); // (9,9) 超过三个字 → ?
    var note = d.Create(map, "intro", MapGrid.Cell(2, 2));
    note.Name = "城门";
    note.Body = "入口有守卫";
    var guard = d.Create(note, "character");
    guard.Name = "守卫";
    var longNote = d.Create(map, "intro", MapGrid.Cell(6, 6));
    longNote.Name = "王城东门守卫";                                                              // (7,7) 超过三个字 → ?
    var text = d.Read([map]);
    var lines = text.Split(Environment.NewLine);
    Assert(lines[0].Contains("王城地图（" + map.Id + "）：地图 1450 × 1450 格") && lines[0].Contains("左上角为 (1, 1)"));
    Assert(lines[1].Contains("1") && lines[1].Contains("2") && lines[1].Contains("9"));         // 列号
    Assert(lines[2].Contains("│") && lines[2].Contains("·"));                                   // 第一行：竖线与空点
    Assert(text.Contains("城门") && text.Contains("图片") && text.Contains("北门"));
    Assert(text.Contains("?"));
    Assert(text.Contains("(9, 9) 秘密通道入口"));
    Assert(text.Contains("(7, 7) 王城东门守卫（" + longNote.Id + "）"));
    Assert(text.Contains("(3, 3) 城门（" + note.Id + "）：入口有守卫"));
    Assert(text.Contains("守卫（" + guard.Id + "）"));
    // 列 4 没有内容，不应出现
    Assert(!lines[1].Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Contains("4"));
});
Check("Example comes in Chinese, English and Japanese worlds", () =>
{
    var d = WodDocument.Example();
    Assert(d.Tree[0].Children.Count == 3);
    Assert(d.Tree[0].Children[0].Name == "初始世界" && d.Tree[0].Children[1].Name == "Initial World" && d.Tree[0].Children[2].Name == "はじまりの世界");
    Assert(d.All().Any(n => n.Name == "Character A") && d.All().Any(n => n.Name == "キャラA"));
});
Check("Language switch translates labels and type names; read output stays Chinese", () =>
{
    var d = WodDocument.Example();
    var map = d.Create(d.Tree[0], "map");
    var textZh = d.Read([map]);
    try
    {
        Loc.Set(Lang.En, false);
        Assert(T("新建") == "New" && Loc.TypeName("character") == "Character");
        Assert(d.Create(d.Tree[0], "character").Name == "Character");
        Assert(d.Read([map]) == textZh);
        Loc.Set(Lang.Ja, false);
        Assert(T("新建") == "新規" && Loc.TypeName("character") == "キャラクター");
        Assert(d.Create(d.Tree[0], "character").Name == "キャラクター");
        Assert(d.Read([map]) == textZh);
    }
    finally { Loc.Set(Lang.Zh, false); }
});
Console.WriteLine($"{passed} checks passed.");
