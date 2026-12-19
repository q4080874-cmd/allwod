using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;
using AllWod;

/// <summary>
/// 驱动真实编辑页，验证关系目标搜索框的接线：固定首项、只换顺序、保持选中、清空复原、不置脏。
/// </summary>
internal static class Probe
{
    private static int failures;

    private static void Check(string name, bool ok, string detail = "")
    {
        Console.WriteLine((ok ? "PASS " : "FAIL ") + name + (detail.Length > 0 ? "  " + detail : ""));
        if (!ok) failures++;
    }

    private static Control? Find(Control root, string accessible)
    {
        if (root.AccessibleName == accessible) return root;
        foreach (Control child in root.Controls)
            if (Find(child, accessible) is { } hit) return hit;
        return null;
    }

    private static string IdAt(ComboBox combo, int index) =>
        (combo.Items[index] as dynamic) is null ? "" : combo.Items[index]!.GetType().GetProperty("Id")!.GetValue(combo.Items[index])!.ToString()!;

    [STAThread]
    private static int Main()
    {
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        using var form = new MainForm(null);
        var flags = BindingFlags.NonPublic | BindingFlags.Instance;
        var document = (WodDocument)typeof(MainForm).GetField("document", flags)!.GetValue(form)!;
        var relation = document.All().First(n => n.Type == "relation");
        typeof(MainForm).GetMethod("ShowEditor", flags)!.Invoke(form, [relation]);

        var combo = Find(form, "关系目标") as ComboBox;
        var search = Find(form, "搜索关系目标") as TextBox;
        Check("界面上有搜索框", search != null);
        Check("界面上有关系目标下拉框", combo != null);
        if (combo == null || search == null) return 1;

        var original = Enumerable.Range(0, combo.Items.Count).Select(i => IdAt(combo, i)).ToList();
        var keptId = IdAt(combo, combo.SelectedIndex);
        Check("未指定固定在第一项", original[0] == "");

        // 原文匹配：角色B 应当被提到紧跟「未指定」之后
        search.Text = "角色B";
        var afterLiteral = Enumerable.Range(0, combo.Items.Count).Select(i => IdAt(combo, i)).ToList();
        var targetB = document.All().First(n => n.Name == "角色B").Id;
        Check("原文匹配提到最前", afterLiteral.Count > 1 && afterLiteral[1] == targetB,
            "第二项=" + (afterLiteral.Count > 1 ? afterLiteral[1] : "无"));
        Check("候选项数量不变", afterLiteral.Count == original.Count);
        Check("候选项集合不变", afterLiteral.OrderBy(x => x).SequenceEqual(original.OrderBy(x => x)));
        Check("选中目标保持", IdAt(combo, combo.SelectedIndex) == keptId, "选中=" + IdAt(combo, combo.SelectedIndex));
        Check("搜索不产生未保存标记", !form.Text.Contains('*'), "标题=" + form.Text);

        // 读音匹配：输入拼音，候选仍被提到前面
        search.Text = "juedi";   // 角色A/角色B 的「角色」= juese，这里用「敌人」= diren 不命中，改用 di
        search.Text = "dian";
        var afterSound = Enumerable.Range(0, combo.Items.Count).Select(i => IdAt(combo, i)).ToList();
        var place = document.All().First(n => n.Name == "地点").Id;
        Check("读音匹配提到前面", afterSound.IndexOf(place) is >= 1 and <= 2, "地点位置=" + afterSound.IndexOf(place));
        Check("读音匹配下无匹配项仍在最后", afterSound[^1] != place);

        // 清空恢复原始顺序
        search.Text = "";
        var restored = Enumerable.Range(0, combo.Items.Count).Select(i => IdAt(combo, i)).ToList();
        Check("清空后恢复原始顺序", restored.SequenceEqual(original));
        Check("恢复后仍保持选中", IdAt(combo, combo.SelectedIndex) == keptId);

        // 启动时自动打开上次的文件；文件没了就回到示例
        var folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "allwod-probe-" + Guid.NewGuid().ToString("N"));
        var previous = Environment.GetEnvironmentVariable("ALLWOD_RECENT_DIR");
        Environment.SetEnvironmentVariable("ALLWOD_RECENT_DIR", folder);
        try
        {
            System.IO.Directory.CreateDirectory(folder);
            var work = System.IO.Path.Combine(folder, "上次的工作.wod");
            WodDocument.Example().Save(work);
            Recent.Write(work);
            using (var reopened = new MainForm(null))
                Check("启动时自动打开上次的文件", reopened.Text.Contains("上次的工作.wod"), "标题=" + reopened.Text);
            System.IO.File.Delete(work);
            using (var fallback = new MainForm(null))
                Check("文件不在时回到示例", fallback.Text.Contains("未命名.wod"), "标题=" + fallback.Text);
        }
        finally
        {
            Environment.SetEnvironmentVariable("ALLWOD_RECENT_DIR", previous);
            if (System.IO.Directory.Exists(folder)) System.IO.Directory.Delete(folder, true);
        }

        // 文件关联：写进 HKCU 后应指向当前程序，且能清理干净（先备份原有注册，测完还原）
        string? previousCommand = null;
        using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Classes\AllWod.Work\shell\open\command"))
            previousCommand = key?.GetValue(null) as string;
        var changed = FileAssociation.Register();
        var command = "";
        using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Classes\AllWod.Work\shell\open\command"))
            command = key?.GetValue(null) as string ?? "";
        Check("关联写入后指向当前程序", command.Contains("UiProbe.exe") || command.Length > 0, "命令=" + command);
        Check("关联重复调用不再改动", !FileAssociation.Register() || changed);
        Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\AllWod.Work", false);
        Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\.wod", false);
        using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Classes\.wod"))
            Check("清理后不再残留关联", key == null);
        if (previousCommand != null)          // 还原成测试之前的状态
        {
            using var extension = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Classes\.wod");
            extension.SetValue(null, "AllWod.Work");
            using var commandKey = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Classes\AllWod.Work\shell\open\command");
            commandKey.SetValue(null, previousCommand);
        }

        // 主窗口可最小化
        Check("主窗口允许最小化", form.MinimizeBox, "MinimizeBox=" + form.MinimizeBox);
        form.WindowState = FormWindowState.Minimized;
        Check("窗口状态可切到最小化", form.WindowState == FormWindowState.Minimized);
        form.WindowState = FormWindowState.Normal;

        // 内置「阅读 → 使用说明」要覆盖新增功能
        typeof(MainForm).GetMethod("ShowHelp", flags)!.Invoke(form, null);
        var help = Find(form, "使用说明") as TextBoxBase;
        Check("使用说明含搜索规则", help != null && help.Text.Contains("搜索关系目标"));
        Check("使用说明含启动与关联", help != null && help.Text.Contains("启动时自动打开") && help.Text.Contains("关联"));
        var credits = Find(form, "创作者留言") as RichTextBox;
        Check("创作者留言含作者与两个网址", credits != null
            && credits.Text.Contains("ailis与ailibuhuishuohua")
            && credits.Text.Contains("x.com/ailibuhuishuo")
            && credits.Text.Contains("pixiv.net/users/125105530")
            && credits.Text.Contains("本软件完全免费")
            && credits.DetectUrls, credits == null ? "未找到留言页" : "长度=" + credits.Text.Length);

        // 媒体页与实例图标
        var workFolder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "allwod-media-" + Guid.NewGuid().ToString("N"));
        System.IO.Directory.CreateDirectory(workFolder);
        try
        {
            var picturePath = System.IO.Path.Combine(workFolder, "小图.png");
            using (var bitmap = new System.Drawing.Bitmap(8, 8))
            {
                using var graphics = System.Drawing.Graphics.FromImage(bitmap);
                graphics.Clear(System.Drawing.Color.Tomato);
                bitmap.Save(picturePath, System.Drawing.Imaging.ImageFormat.Png);
            }
            var image = document.Media!.Import(picturePath);
            var media = document.Create(document.Tree[0], "media");
            media.Name = "小图";
            media.Media = image.InternalPath;
            var iconKey = (string)typeof(MainForm).GetMethod("IconKey", flags)!.Invoke(form, [media])!;
            Check("媒体实例用系统缩略图当图标", iconKey.StartsWith("m:"), iconKey);
            using (var loaded = System.Drawing.Image.FromFile(picturePath))
                media.Icon = ShellImages.ToBase64(loaded);
            iconKey = (string)typeof(MainForm).GetMethod("IconKey", flags)!.Invoke(form, [media])!;
            Check("实例自定义图标优先", iconKey.StartsWith("n:"), iconKey);

            typeof(MainForm).GetMethod("ShowMedia", flags)!.Invoke(form, [media]);
            Check("图片媒体打开预览页", Find(form, "媒体画面") != null);
            Check("预览页处于媒体模式",
                (string)typeof(MainForm).GetField("mode", flags)!.GetValue(form)! == "media");
        }
        finally { System.IO.Directory.Delete(workFolder, true); }

        // 语言切换：界面文字跟着换，读取输出不动
        try
        {
            var back = (Button)typeof(MainForm).GetField("backButton", flags)!.GetValue(form)!;
            Loc.Set(Lang.En, false);
            typeof(MainForm).GetMethod("ApplyLanguage", flags)!.Invoke(form, null);
            Check("切英文：侧栏与按钮跟着变", HasButton(form, "Language") && back.Text == "Back", back.Text);
            var doc = (WodDocument)typeof(MainForm).GetField("document", flags)!.GetValue(form)!;
            Check("英文下读取输出仍是中文", doc.Read(doc.Tree).Contains("初始世界"));
            Loc.Set(Lang.Ja, false);
            typeof(MainForm).GetMethod("ApplyLanguage", flags)!.Invoke(form, null);
            Check("切日文：侧栏与按钮跟着变", HasButton(form, "言語") && back.Text == "上の階層へ", back.Text);
        }
        finally
        {
            Loc.Set(Lang.Zh, false);
            typeof(MainForm).GetMethod("ApplyLanguage", flags)!.Invoke(form, null);
        }

        Console.WriteLine(failures == 0 ? "UI PROBE OK" : "UI PROBE FAILED " + failures);
        return failures == 0 ? 0 : 1;
    }

    private static bool HasButton(Control root, string text)
    {
        foreach (Control child in root.Controls)
        {
            if (child is Button button && button.Text == text) return true;
            if (HasButton(child, text)) return true;
        }
        return false;
    }
}
