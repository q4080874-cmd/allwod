using System.Text;

namespace AllWod;

public sealed partial class MainForm
{
    private bool FinishEditor() => mode != "editor" || applyEditor == null || applyEditor();
    private Panel BeginPage(string page)
    {
        ClearSurface(); mode = page; commands.Visible = false;
        var panel = new Panel { Dock = DockStyle.Fill, Padding = new Padding(18), BackColor = SystemColors.Control };
        surface.Controls.Add(panel); UpdatePath(); UpdateCommands(); return panel;
    }
    private static Button ButtonFor(string text, Action action, int width = 110)
    {
        var button = new Button { Text = text, Width = width, Height = 32, AutoSize = false, Margin = new Padding(0, 0, 8, 0) };
        button.Click += (_, _) => action(); return button;
    }
    private static FlowLayoutPanel BottomButtons(params Control[] buttons)
    {
        var panel = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 42, Padding = new Padding(0, 9, 0, 0), WrapContents = false };
        panel.Controls.AddRange(buttons); return panel;
    }
    private sealed record TargetChoice(string Id, string Display, string? MatchName = null)
    {
        public override string ToString() => Display;
    }

    private void ShowEditor(WodNode? node)
    {
        if (node == null || !FinishEditor()) return;
        var panel = BeginPage("editor"); editingNode = node;
        var body = new TextBox
        {
            Multiline = true, AcceptsReturn = true, AcceptsTab = true,
            ScrollBars = ScrollBars.Both, Dock = DockStyle.Fill, WordWrap = false,
            Text = node.Body ?? "", AccessibleName = "正文"
        };
        var grid = new TableLayoutPanel { Dock = DockStyle.Top, ColumnCount = 2, AutoSize = true, Padding = new Padding(0, 0, 0, 12) };
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 76));
        grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        var name = new TextBox { Text = node.Name, Dock = DockStyle.Fill, AccessibleName = "名称" };
        var id = new TextBox { Text = node.Id, Dock = DockStyle.Fill, AccessibleName = "ID" };
        var type = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, AccessibleName = "属性" };
        foreach (var t in WodDocument.Types)
        {
            if ((node.Type == "map" || document.Parent(node)?.Type == "map") && t.Key != node.Type) continue;
            if (t.Key == "map" && node.Type != "map") continue;
            if (document.Tree.Contains(node) && t.Key != "folder") continue;
            type.Items.Add(new TargetChoice(t.Key, Loc.TypeName(t.Key)));
        }
        if (!WodDocument.Types.ContainsKey(node.Type)) type.Items.Add(new TargetChoice(node.Type, node.Type));
        type.SelectedItem = type.Items.Cast<TargetChoice>().First(t => t.Id == node.Type);
        var target = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill, AccessibleName = "关系目标" };
        var search = new TextBox { Dock = DockStyle.Fill, AccessibleName = "搜索关系目标", PlaceholderText = T("输入名称筛选") };
        // 候选只建一次：搜索只改变显示顺序，名称、ID、数量都不动。
        var candidates = new List<TargetChoice> { new("", T("（未指定）"), "") };
        foreach (var n in document.All()) candidates.Add(new TargetChoice(n.Id, $"{n.Name}（{n.Id}）", n.Name));
        if (node.Target != null && document.Find(node.Target) == null)
            candidates.Add(new TargetChoice(node.Target, F("该对象已消失（{0}）", node.Target), T("该对象已消失")));
        var resorting = false;
        void Refill(string term)
        {
            // 每次都从原始候选列表重排，不继承上一次的次序。
            var kept = (target.SelectedItem as TargetChoice)?.Id ?? "";
            var ranked = TargetSearch.Rank(candidates.Skip(1).ToList(), c => c.MatchName ?? c.Display, term);
            resorting = true;
            target.BeginUpdate();
            try
            {
                target.Items.Clear();
                target.Items.Add(candidates[0]);            // 「未指定」永远第一，不参与排序
                foreach (var choice in ranked) target.Items.Add(choice);
                var restored = target.Items.Cast<TargetChoice>().FirstOrDefault(c => c.Id == kept);
                // 保持原有选择，不自动跳到排序后的第一项。
                target.SelectedItem = restored ?? candidates[0];
            }
            finally { target.EndUpdate(); resorting = false; }
        }
        Refill("");
        target.SelectedItem = target.Items.Cast<TargetChoice>().FirstOrDefault(t => t.Id == (node.Target ?? "")) ?? candidates[0];
        var relation = new TextBox { Text = node.Label ?? "", Dock = DockStyle.Fill, AccessibleName = "关系说明" };
        void Field(string label, Control control)
        {
            var row = grid.RowCount++; grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            grid.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 8, 8) }, 0, row);
            control.Margin = new Padding(0, 3, 0, 5); grid.Controls.Add(control, 1, row);
        }
        // 实例自己的图标；不选就跟随属性默认图标
        var iconData = node.Icon;
        var iconPreview = new PictureBox
        {
            Size = new Size(32, 32), SizeMode = PictureBoxSizeMode.Zoom,
            BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 3, 8, 3)
        };
        void RefreshIconPreview()
        {
            iconPreview.Image?.Dispose();
            var bitmap = ShellImages.FromBase64(iconData);
            if (bitmap == null && document.TypeIcons != null && document.TypeIcons.TryGetValue(node.Type, out var fallback))
                bitmap = ShellImages.FromBase64(fallback);
            iconPreview.Image = bitmap ?? ShellImages.Get(node.Type is "folder" or "world").ToBitmap();
        }
        RefreshIconPreview();
        var iconPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0, 3, 0, 5) };
        var pickIcon = ButtonFor(T("选择图片…"), () =>
        {
            using var dialog = new OpenFileDialog { Title = T("选择图标"), Filter = T("图片 (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico|所有文件 (*.*)|*.*") };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            try
            {
                using var image = Image.FromFile(dialog.FileName);
                if (ShellImages.ToBase64(image) is { } encoded) { iconData = encoded; RefreshIconPreview(); Changed(); }
            }
            catch (Exception ex) { Error(T("图标读取失败"), ex); }
        }, 110);
        var clearIcon = ButtonFor(T("跟随属性"), () => { iconData = null; RefreshIconPreview(); Changed(); }, 100);
        iconPanel.Controls.Add(iconPreview);
        iconPanel.Controls.Add(pickIcon);
        iconPanel.Controls.Add(clearIcon);

        void SetRelationState()
        {
            var enabled = (type.SelectedItem as TargetChoice)?.Id == "relation";
            target.Enabled = search.Enabled = relation.Enabled = enabled;
        }
        SetRelationState();

        Field(T("名称"), name); Field("ID", id); Field(T("属性"), type); Field(T("关系目标"), target); Field(T("搜索"), search); Field(T("关系说明"), relation);
        Field(T("图标"), iconPanel);

        var header = new Label { Text = F("属性 / 正文 — {0}", node.Name), Dock = DockStyle.Top, Height = 38, Font = new Font(Font, FontStyle.Bold) };
        var bodyGroup = new GroupBox { Text = T("正文"), Dock = DockStyle.Fill, Padding = new Padding(10, 22, 10, 10) };
        bodyGroup.Controls.Add(body);
        applyEditor = () =>
        {
            try
            {
                if (string.IsNullOrWhiteSpace(name.Text)) throw new InvalidOperationException(T("名称不能为空。"));
                var newType = (type.SelectedItem as TargetChoice)?.Id ?? node.Type;
                var newTarget = newType == "relation" ? (target.SelectedItem as TargetChoice)?.Id : null;
                if (newTarget == "") newTarget = null;
                // ChangeId updates references throughout the tree, including a self-reference.
                var oldId = node.Id; document.ChangeId(node, id.Text);
                if (newTarget == oldId) newTarget = node.Id;
                var newBody = string.IsNullOrEmpty(body.Text) ? null : body.Text;
                var newIcon = iconData;
                var newLabel = newType == "relation" ? relation.Text : null;
                if (node.Name != name.Text || node.Type != newType || node.Body != newBody || node.Target != newTarget || node.Label != newLabel || node.Icon != newIcon || oldId != node.Id)
                {
                    node.Name = name.Text; node.Type = newType; node.Body = newBody; node.Target = newTarget; node.Label = newLabel;
                    node.Icon = newIcon; Changed();
                }
                if (oldId != node.Id)
                {
                    var selected = newTarget;
                    for (var i = 0; i < target.Items.Count; i++)
                        if (target.Items[i] is TargetChoice choice && choice.Id == oldId)
                            target.Items[i] = new TargetChoice(node.Id, $"{node.Name}（{node.Id}）");
                    target.SelectedItem = target.Items.Cast<TargetChoice>().FirstOrDefault(t => t.Id == (selected ?? ""));
                }
                UpdatePath(); return true;
            }
            catch (Exception ex) { Error(T("属性未应用"), ex); return false; }
        };
        void ReturnToBrowse() { if (applyEditor!()) ShowBrowse(current == node ? null : [node]); }
        panel.Controls.Add(bodyGroup); panel.Controls.Add(grid); panel.Controls.Add(header);
        panel.Controls.Add(BottomButtons(ButtonFor(T("应用并返回"), ReturnToBrowse),
            ButtonFor(T("打开子实例"), () => { if (applyEditor!()) { current = node; ShowBrowse(); } }),
            ButtonFor(T("读取此实例"), ShowRead)));
        foreach (var control in new Control[] { name, id, body, relation }) control.TextChanged += (_, _) => Changed();
        // 搜索词只是临时的界面状态：重排候选不修改数据，也不产生未保存标记。
        search.TextChanged += (_, _) => Refill(search.Text);
        target.SelectedIndexChanged += (_, _) => { if (!resorting) Changed(); };
        type.SelectedIndexChanged += (_, _) => { SetRelationState(); Changed(); };
        UpdateCommands(); name.Focus();
    }

    private void ShowRead()
    {
        var edited = editingNode;
        if (!FinishEditor()) return;
        var roots = mode == "editor" && edited != null ? new List<WodNode> { edited } : Selected();
        if (roots.Count == 0 && current != null) roots.Add(current);
        if (roots.Count == 0) return;
        var result = document.Read(document.OrderedRoots(roots));
        var panel = BeginPage("read");
        var text = new TextBox
        {
            Multiline = true, ReadOnly = true, WordWrap = false, ScrollBars = ScrollBars.Both,
            Dock = DockStyle.Fill, BackColor = SystemColors.Window, Text = result,
            Font = new Font("Consolas", 10f), AccessibleName = "读取结果"
        };
        panel.Controls.Add(text);
        panel.Controls.Add(new Label { Text = T("读取结果"), Dock = DockStyle.Top, Height = 34, Font = new Font(Font, FontStyle.Bold) });
        panel.Controls.Add(BottomButtons(ButtonFor(T("返回工作台"), () => Navigate(current)), ButtonFor(T("另存为…"), () =>
        {
            using var dialog = new SaveFileDialog { Title = T("另存读取结果"), Filter = T("文本文件 (*.txt)|*.txt|所有文件 (*.*)|*.*"), FileName = T("读取结果.txt"), AddExtension = false };
            if (dialog.ShowDialog(this) == DialogResult.OK) Run(() => { File.WriteAllText(dialog.FileName, text.Text, new UTF8Encoding(false)); status.Text = T("读取结果已另存"); });
        })));
        text.Select(0, 0); text.Focus();
    }

    private void ShowSettings()
    {
        if (!FinishEditor()) return;
        var panel = BeginPage("settings");
        var flow = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoScroll = true };
        flow.Controls.Add(new Label { Text = T("设置"), Height = 36, Width = 450, Font = new Font(Font, FontStyle.Bold) });
        flow.Controls.Add(new Label { Text = T("工作文件"), AutoSize = true, Margin = new Padding(0, 8, 0, 12) });
        flow.Controls.Add(ButtonFor(T("打开工作…"), OpenFile, 160));
        flow.Controls.Add(new Label { Text = filePath ?? T("当前工作尚未保存为文件"), AutoSize = true, MaximumSize = new Size(650, 0), Margin = new Padding(0, 8, 0, 16) });
        flow.Controls.Add(ButtonFor(T("另存工作…"), () => Save(true), 160));
        flow.Controls.Add(new Label { Text = "", Height = 16 });
        flow.Controls.Add(ButtonFor(T("新建工作"), () =>
        {
            if (!CanLeave(T("新建工作"))) return;
            document = WodDocument.Example(); current = null; filePath = null; dirty = false; clipboard.Clear();
            UpdateTitle(); ShowBrowse();
        }, 160));
        flow.Controls.Add(new Label { Text = T("编辑只保存在内存中。点保存后才写入 .wod 文件。"), AutoSize = true, Margin = new Padding(0, 24, 0, 0) });
        flow.Controls.Add(new Label { Text = T("文件关联"), AutoSize = true, Margin = new Padding(0, 24, 0, 8) });
        var association = new Label
        {
            Text = FileAssociation.IsCurrent() ? T("已关联：双击 .wod 直接用 all wod 打开") : T("未关联：双击 .wod 目前不会打开本程序"),
            AutoSize = true, MaximumSize = new Size(650, 0), Margin = new Padding(0, 0, 0, 6)
        };
        flow.Controls.Add(association);
        flow.Controls.Add(ButtonFor(T("关联 .wod 文件"), () =>
        {
            var changed = FileAssociation.Register();
            association.Text = FileAssociation.IsCurrent()
                ? (changed ? T("已关联：双击 .wod 直接用 all wod 打开") : T("已关联：关联本来就指向本程序"))
                : T("关联失败：可能是系统策略限制，或程序在受保护目录里");
        }, 160));

        // 打包：把 document.json 与用到的媒体摊到一个文件夹
        flow.Controls.Add(new Label { Text = T("打包"), AutoSize = true, Margin = new Padding(0, 24, 0, 8) });
        var packHint = new Label
        {
            Text = T("把工作导出成一个文件夹：document.json 加 media 原文件，方便备份或发给别人。"),
            AutoSize = true, MaximumSize = new Size(650, 0), Margin = new Padding(0, 0, 0, 6)
        };
        flow.Controls.Add(packHint);
        flow.Controls.Add(ButtonFor(T("打包工程…"), () =>
        {
            if (!FinishEditor()) return;
            using var dialog = new FolderBrowserDialog
            {
                Description = T("选择打包到哪个文件夹（会写入 document.json 与 media 子目录）"),
                UseDescriptionForTitle = true, ShowNewFolderButton = true
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            Run(() =>
            {
                var count = WodContainer.Export(document, dialog.SelectedPath);
                packHint.Text = F("已打包到 {0}（媒体 {1} 个）", dialog.SelectedPath, count);
            });
        }, 160));

        // 每种属性的默认图标：改完对之后新建的实例生效，没单独设图标的也跟随
        flow.Controls.Add(new Label { Text = T("图标"), AutoSize = true, Margin = new Padding(0, 24, 0, 8) });
        flow.Controls.Add(new Label
        {
            Text = T("给每种属性设默认图标。实例自己在「属性 / 正文 → 图标」里设过图的，以实例为准。"),
            AutoSize = true, MaximumSize = new Size(650, 0), Margin = new Padding(0, 0, 0, 8)
        });
        foreach (var type in WodDocument.Types)
        {
            if (type.Key == "media") continue;
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 2) };
            var preview = new PictureBox
            {
                Size = new Size(28, 28), SizeMode = PictureBoxSizeMode.Zoom,
                BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 4, 8, 0)
            };
            void Refresh()
            {
                preview.Image?.Dispose();
                var bitmap = document.TypeIcons != null && document.TypeIcons.TryGetValue(type.Key, out var data)
                    ? ShellImages.FromBase64(data)
                    : null;
                preview.Image = bitmap ?? ShellImages.Get(type.Key is "folder" or "world").ToBitmap();
            }
            Refresh();
            var label = new Label { Text = Loc.TypeName(type.Key), AutoSize = true, Width = 70, Margin = new Padding(0, 9, 8, 0) };
            var choose = ButtonFor(T("选择图片…"), () =>
            {
                using var dialog = new OpenFileDialog { Title = F("选择「{0}」的图标", Loc.TypeName(type.Key)), Filter = T("图片 (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico|所有文件 (*.*)|*.*") };
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
                try
                {
                    using var image = Image.FromFile(dialog.FileName);
                    if (ShellImages.ToBase64(image) is { } encoded)
                    {
                        (document.TypeIcons ??= new Dictionary<string, string>())[type.Key] = encoded;
                        Refresh(); Changed();
                    }
                }
                catch (Exception ex) { Error(T("图标读取失败"), ex); }
            }, 100);
            var reset = ButtonFor(T("恢复默认"), () =>
            {
                if (document.TypeIcons != null && document.TypeIcons.Remove(type.Key)) { Refresh(); Changed(); }
            }, 90);
            row.Controls.Add(preview); row.Controls.Add(label); row.Controls.Add(choose); row.Controls.Add(reset);
            flow.Controls.Add(row);
        }

        flow.Controls.Add(new Label { Text = "all wod  1.1.0", AutoSize = true, Margin = new Padding(0, 24, 0, 0), ForeColor = SystemColors.GrayText });
        panel.Controls.Add(flow); panel.Controls.Add(BottomButtons(ButtonFor(T("返回工作台"), () => Navigate(current))));
    }
    private void ShowHelp()
    {
        if (!FinishEditor()) return;
        var panel = BeginPage("help");
        var tabs = new TabControl { Dock = DockStyle.Fill };
        void AddTab(string title, string content)
        {
            var page = new TabPage(title) { Padding = new Padding(12) };
            var box = new RichTextBox
            {
                Text = content.Replace("\n", Environment.NewLine), Multiline = true, ReadOnly = true,
                Dock = DockStyle.Fill, DetectUrls = true, WordWrap = true,
                ScrollBars = RichTextBoxScrollBars.Vertical, BorderStyle = BorderStyle.None,
                BackColor = SystemColors.Window, AccessibleName = title
            };
            box.LinkClicked += (_, e) =>
            {
                // 留言里的网址点一下就用默认浏览器打开
                try
                {
                    if (e.LinkText is { Length: > 0 } url)
                        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(url) { UseShellExecute = true });
                }
                catch { /* 打不开浏览器就算了，网址仍可复制 */ }
            };
            page.Controls.Add(box);
            tabs.TabPages.Add(page);
        }
        AddTab(T("使用说明"), T("打开与浏览\n\n桌面只放文件夹，最多 10 × 8 个。双击进入实例，顶部路径标出当前位置；点路径或右侧「返回上一层」回到上层。\n\n启动时自动打开上次保存或打开的工作文件。没有记录、或那个文件被移走删掉时，从示例开始。\n\n新建与编辑\n\n在工作台空白处右键，或点工具栏「新建」。进入文件夹后，可以创建世界、角色、物品、规则、技能、地点、历史、介绍和关系。每种实例都能继续放入子实例。\n\n选中实例，点「属性 / 正文」编辑名称、ID、属性和正文。关系可以指定目标实例与关系说明。介绍与关系双击后直接编辑；点「打开子实例」浏览它们下面的内容。\n\n名称可以重复。ID 必须唯一，可以是英文、中文、数字、罗马数字或日文；修改 ID 后，关系会同步跟随。引用对象删除后，原位置显示「该对象已消失」。\n\n选择与整理\n\nCtrl 点选加选，Shift 点选连选，拖动空白处框选。复制、剪切、粘贴和删除对整组选中实例生效。\n\n拖到图标中央移入实例，拖到图标上方或下方边缘换位；拖到顶部路径或右侧「返回上一层」移出。剪切保留 ID；复制会为整棵子树生成新 ID，树内关系一起更新。\n\n删除会同时删除全部子实例，没有撤销。\n\n媒体与图标\n\n把视频、音频、图片直接拖进当前打开的文件夹，就会导入成媒体实例；文件字节存在工作文件里，换电脑、换目录都不会丢。桌面只放文件夹，要导入媒体请先进入一个文件夹。\n\n双击媒体实例打开预览页：图片显示大图，可以切换「实际大小」；音频和视频用内置播放器，有播放/暂停、进度、音量和时间。离开预览页就停止播放。\n\n图标分两层：属性 / 正文页里的「图标」改的是这一个实例；设置页「图标」里改的是这一属性的默认图标，对之后新建的实例生效，没单独设图的实例也跟着变。\n\n搜索关系目标\n\n关系目标的候选列表下方有搜索框，属性为「关系」时才可用。输入即时重排候选：先原文匹配，再读音匹配，最后是没有匹配的；同一类里按首次出现的位置，位置相同保持原顺序。\n\n搜索只改变显示顺序，候选项一个不少，名称和 ID 都不动；已选中的目标按 ID 保留，不会被自动换成排序后的第一项；清空搜索框立刻恢复原顺序。搜索词不写入文件，也不产生未保存标记。\n\n读音匹配覆盖中文拼音、各语言文字的转写，以及日文读音：山田 可以用 yamada 找到，東京 用 toukyou，Кирилл 用 kirill，한글 用 hangeul。\n\n读取\n\n选中实例点右侧「读取当前实例」，未选中时读取当前打开的实例。每行一个实例，两个空格表示一层，ID 放在名称后的括号里。结果临时保留，离开读取视图即清除；点「另存为」可写入任意扩展名的文件。\n\n保存与文件\n\n点左侧「保存」或按 Ctrl+S。首次选择位置，之后覆盖同一文件。标题里的 * 表示尚有工作未保存。\n\n工作文件是 .wod，本质是一个 zip：里面放 document.json（就是原来的 JSON）和 media 下的媒体原文件。用解压软件能直接看到，也能单独取出素材。旧版纯 JSON 的 .wod 仍然能打开，下次保存时自动升级成容器。\n\n设置页的「打包工程…」会把 document.json 与 media 原样导到一个文件夹，方便备份或发给别人。\n\n首次保存时会把 .wod 关联到本程序，之后双击工作文件就用 all wod 打开；关联只写在当前用户下，不需要管理员权限，设置页里有手动修复按钮。\n\n没有自动保存和撤销。未保存便退出，本次编辑消失。误删后尚未保存，可以退出并重新打开上次保存的文件。\n\n快捷键\n\nF2：重命名\nCtrl+Shift+I：改 ID\nCtrl+Shift+N：新建文件夹\nCtrl+A：全选\nCtrl+C / X / V：复制 / 剪切 / 粘贴\nDelete：删除\nBackspace 或 Alt+↑：返回上一层\nCtrl+S：保存\nCtrl+O：打开工作\nEscape：取消剪切标记"));
        AddTab(T("地图"), T("在文件夹内新建地图，双击进入。横竖各 1450 格，每格放一段线或一份介绍。\n\n选线型后单击或拖动绘制。半线从格心连到边或角。切回「选择」后点线段，再调线色、亮度或发光，只改变选中格。背景颜色对整张地图生效。\n\n选「介绍」后点空格放置。双击介绍进入普通容器，在「属性 / 正文」中编辑。按 Alt + ↑ 返回原处。\n\n选择模式下拖动可移到空格，Delete 删除所选对象。橡皮只擦线。滚轮上下滚动，Shift + 滚轮左右移动，Ctrl + 滚轮缩放。按 Esc 回到选择模式。Ctrl + S 保存整份工作。"));
        AddTab(T("创作者留言"), T("本软件由ailis与ailibuhuishuohua开发制作，希望你们喜欢。\n\nX账号：https://x.com/ailibuhuishuo\nPixiv：https://www.pixiv.net/users/125105530\n\n本软件完全免费。"));
        panel.Controls.Add(tabs); panel.Controls.Add(BottomButtons(ButtonFor(T("返回工作台"), () => Navigate(current))));
    }

    private bool Save(bool saveAs = false)
    {
        if (!FinishEditor()) return false;
        var target = filePath;
        if (target == null || saveAs)
        {
            var documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            var preferred = Path.Combine(documents, "all wod");
            // Creating the default directory is part of an explicit Save action only.
            try { Directory.CreateDirectory(preferred); }
            catch { preferred = documents; }
            using var dialog = new SaveFileDialog
            {
                Title = T("保存工作"), Filter = T("all wod 工作 (*.wod)|*.wod|所有文件 (*.*)|*.*"),
                FileName = target == null ? T("未命名.wod") : Path.GetFileName(target), DefaultExt = "wod",
                InitialDirectory = target == null ? preferred : Path.GetDirectoryName(target), AddExtension = true
            };
            if (dialog.ShowDialog(this) != DialogResult.OK) return false;
            target = dialog.FileName;
        }
        try
        {
            document.Save(target); filePath = target; dirty = false; Recent.Write(target);
            FileAssociation.Register();          // 首次保存后把 .wod 关联到本程序，之后静默跳过
            UpdateTitle(); status.Text = T("工作已保存"); return true;
        }
        catch (Exception ex) { Error(T("保存失败"), ex); return false; }
    }
    private void OpenFile()
    {
        if (!FinishEditor()) return;
        using var dialog = new OpenFileDialog { Title = T("打开工作"), Filter = T("all wod 工作 (*.wod)|*.wod|所有文件 (*.*)|*.*") };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;
        try
        {
            var loaded = WodDocument.Load(dialog.FileName);
            if (!CanLeave(T("打开另一份工作"))) return;
            document = loaded; current = null; filePath = dialog.FileName; dirty = false; clipboard.Clear();
            Recent.Write(filePath); UpdateTitle(); ShowBrowse();
        }
        catch (Exception ex) { Error(T("打开失败"), ex); }
    }
    private bool CanLeave(string action)
    {
        if (!dirty) return true;
        using var prompt = new Form
        {
            Text = "all wod", FormBorderStyle = FormBorderStyle.FixedDialog,
            StartPosition = FormStartPosition.CenterParent, MinimizeBox = false, MaximizeBox = false,
            ShowInTaskbar = false, ClientSize = new Size(470, 145), Font = Font
        };
        prompt.Controls.Add(new Label
        {
            Text = action == T("退出") ? T("你还有工作未保存，是否退出") : F("你还有工作未保存，是否{0}", action),
            Dock = DockStyle.Top, Height = 75, Padding = new Padding(20, 22, 10, 0)
        });
        var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 54, FlowDirection = FlowDirection.RightToLeft, Padding = new Padding(12, 4, 12, 10) };
        var cancel = ButtonFor(T("取消"), () => prompt.DialogResult = DialogResult.Cancel, 90);
        var discard = ButtonFor(action == T("退出") ? T("直接退出") : T("不保存并继续"), () => prompt.DialogResult = DialogResult.No, 130);
        var save = ButtonFor(action == T("退出") ? T("保存并退出") : T("保存并继续"), () => prompt.DialogResult = DialogResult.Yes, 130);
        buttons.Controls.AddRange([cancel, discard, save]); prompt.Controls.Add(buttons);
        prompt.CancelButton = cancel; prompt.AcceptButton = cancel;
        var answer = prompt.ShowDialog(this);
        return answer == DialogResult.No || answer == DialogResult.Yes && Save();
    }
    private void OnClosing(object? sender, FormClosingEventArgs e)
    {
        // The discard option must remain available even with an invalid staged ID.
        if (!CanLeave(T("退出"))) e.Cancel = true;
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { icons.Dispose(); context.Dispose(); view.Dispose(); Icon?.Dispose(); }
        base.Dispose(disposing);
    }
}
