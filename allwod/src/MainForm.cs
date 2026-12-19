using System.Text;

namespace AllWod;

public sealed partial class MainForm : Form
{
    private WodDocument document = WodDocument.Example();
    private WodNode? current;
    private string? filePath;
    private bool dirty;
    private readonly TableLayoutPanel layout = new() { Dock = DockStyle.Fill, ColumnCount = 3, RowCount = 1 };
    private readonly Panel workspace = new() { Dock = DockStyle.Fill, BackColor = SystemColors.Window };
    private readonly Panel surface = new() { Dock = DockStyle.Fill, AutoScroll = true, BackColor = SystemColors.Window };
    private readonly ListView view = new()
    {
        View = View.LargeIcon, MultiSelect = true, HideSelection = false, LabelEdit = true,
        AllowDrop = true, ShowItemToolTips = true, BorderStyle = BorderStyle.None,
        Alignment = ListViewAlignment.Top, AccessibleName = "实例工作台"
    };
    private readonly ToolStrip path = new() { Dock = DockStyle.Top, GripStyle = ToolStripGripStyle.Hidden, AllowDrop = true };
    private readonly ToolStrip commands = new() { Dock = DockStyle.Top, GripStyle = ToolStripGripStyle.Hidden };
    private readonly ToolStripDropDownButton create = new(T("新建"));
    private readonly ToolStripStatusLabel status = new() { Spring = true, TextAlign = ContentAlignment.MiddleLeft };
    private readonly ToolStripStatusLabel saveStatus = new() { Text = T("尚未保存") };
    private readonly ToolStripButton cutButton = new(T("剪切"));
    private readonly ToolStripButton copyButton = new(T("复制"));
    private readonly ToolStripButton pasteButton = new(T("粘贴"));
    private readonly ToolStripButton deleteButton = new(T("删除"));
    private readonly ToolStripButton propertyButton = new(T("属性 / 正文"));
    private readonly ToolStripButton renameButton = new(T("重命名"));
    private readonly ToolStripButton idButton = new(T("改 ID"));
    private readonly Button backButton = new() { Text = T("返回上一层"), Dock = DockStyle.Top, Height = 34, AllowDrop = true };
    private readonly Button readButton = new() { Text = T("读取当前实例"), Dock = DockStyle.Top, Height = 34 };
    private readonly Panel leftContent = new() { Dock = DockStyle.Fill };
    private readonly Panel rightContent = new() { Dock = DockStyle.Fill };
    private readonly List<(Button Button, string Key)> sideButtons = new();
    private Button? leftToggle, rightToggle;
    private bool leftExpanded = true, rightExpanded = true;
    private readonly ContextMenuStrip context = new();
    private List<WodNode> clipboard = [];
    private bool clipboardCut;
    private bool editId;
    private bool rendering;
    private bool refreshingCommands;
    private List<WodNode>? dragNodes;
    private Func<bool>? applyEditor;
    private WodNode? editingNode;
    private string mode = "browse";
    private readonly ImageList icons = ShellImages.Create();

    public MainForm(string? initialFile)
    {
        Text = T("未命名.wod — all wod");
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(1280, 800); MinimumSize = new Size(900, 600);
        Font = new Font("Microsoft YaHei UI", 9f); MinimizeBox = true; MaximizeBox = true;
        Icon = ShellImages.Get(true);
        AutoScaleMode = AutoScaleMode.Dpi;
        var strip = new StatusStrip(); strip.Items.AddRange([status, saveStatus]);
        Controls.Add(layout); Controls.Add(strip);
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 150));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 166));
        layout.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        layout.Controls.Add(CreateSide(true), 0, 0);
        layout.Controls.Add(workspace, 1, 0);
        layout.Controls.Add(CreateSide(false), 2, 0);
        workspace.Controls.Add(surface); workspace.Controls.Add(commands); workspace.Controls.Add(path);
        view.LargeImageList = icons;
        view.HandleCreated += (_, _) => ShellImages.SetWindowTheme(view.Handle, "Explorer", null);
        surface.Resize += (_, _) => SizeView();

        commands.Items.AddRange([create, new ToolStripSeparator(), cutButton, copyButton, pasteButton, deleteButton,
            new ToolStripSeparator(), renameButton, idButton, propertyButton]);
        commands.AutoSize = false; commands.Height = 34;
        path.AutoSize = false; path.Height = 34;
        cutButton.Click += (_, _) => CaptureClipboard(true);
        copyButton.Click += (_, _) => CaptureClipboard(false);
        pasteButton.Click += (_, _) => Paste();
        deleteButton.Click += (_, _) => Delete();
        renameButton.Click += (_, _) => BeginLabel(false);
        idButton.Click += (_, _) => BeginLabel(true);
        propertyButton.Click += (_, _) => ShowEditor(Selected().FirstOrDefault() ?? current);
        backButton.Click += (_, _) => NavigateUp();
        readButton.Click += (_, _) => ShowRead();
        view.ItemActivate += (_, _) => { if (Selected().FirstOrDefault() is { } node) OpenNode(node); };
        view.SelectedIndexChanged += (_, _) => { if (!rendering) UpdateCommands(); };
        view.AfterLabelEdit += AfterLabelEdit;
        view.KeyDown += ViewKeyDown;
        view.MouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Right) return;
            var item = view.GetItemAt(e.X, e.Y);
            if (item != null && !item.Selected)
            {
                foreach (ListViewItem selected in view.SelectedItems) selected.Selected = false;
                item.Selected = true; item.Focused = true;
            }
            if (item == null) foreach (ListViewItem selected in view.SelectedItems) selected.Selected = false;
        };
        view.ContextMenuStrip = context;
        context.Opening += (_, _) => BuildContextMenu();
        view.ItemDrag += (_, _) =>
        {
            dragNodes = Selected();
            if (dragNodes.Count == 0) return;
            try { view.DoDragDrop("allwod-instances", DragDropEffects.Move); }
            finally { dragNodes = null; }
        };
        view.DragEnter += DragOverView; view.DragOver += DragOverView; view.DragDrop += DropInView;
        path.DragEnter += PathDragOver; path.DragOver += PathDragOver; path.DragDrop += PathDrop;
        backButton.DragEnter += (_, e) => e.Effect = dragNodes != null && current != null ? DragDropEffects.Move : DragDropEffects.None;
        backButton.DragDrop += (_, _) => { if (current != null) MoveDrag(document.Parent(current)); };
        FormClosing += OnClosing;
        // 命令行带文件优先；没有就接上次打开或保存的文件；都不在就用示例。
        var startup = initialFile ?? Recent.Read();
        if (startup != null)
        {
            try { document = WodDocument.Load(startup); filePath = Path.GetFullPath(startup); }
            catch (Exception ex) { Shown += (_, _) => Error(T("打开上次的文件失败，已回到示例"), ex); }
        }
        ShowBrowse(); UpdateTitle();
    }

    private Panel CreateSide(bool left)
    {
        var host = new Panel { Dock = DockStyle.Fill, BorderStyle = BorderStyle.FixedSingle, Margin = Padding.Empty };
        var toggle = new Button { Dock = DockStyle.Top, Height = 31, Text = left ? T("‹　菜单") : T("工具　›") };
        var content = left ? leftContent : rightContent;
        content.Padding = new Padding(8, 12, 8, 8);
        host.Controls.Add(content); host.Controls.Add(toggle);
        if (left) leftToggle = toggle; else rightToggle = toggle;
        toggle.Click += (_, _) =>
        {
            if (left) leftExpanded = !leftExpanded; else rightExpanded = !rightExpanded;
            var expanded = left ? leftExpanded : rightExpanded;
            content.Visible = expanded;
            layout.ColumnStyles[left ? 0 : 2].Width = expanded ? (left ? 150 : 166) : 34;
            toggle.Text = expanded ? (left ? T("‹　菜单") : T("工具　›")) : (left ? "›" : "‹");
        };
        if (left)
        {
            AddSideButton(content, "阅读", ShowHelp);
            AddSideButton(content, "保存", () => Save());
            AddSideButton(content, "设置", ShowSettings);
            AddSideButton(content, "语言", ShowLanguageMenu);
        }
        else
        {
            content.Controls.Add(readButton);
            content.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 8 });
            content.Controls.Add(backButton);
        }
        return host;
    }
    private void AddSideButton(Panel host, string key, Action action)
    {
        var button = new Button { Text = T(key), Dock = DockStyle.Top, Height = 34 };
        button.Click += (_, _) => action();
        sideButtons.Add((button, key));
        host.Controls.Add(new Panel { Dock = DockStyle.Top, Height = 9 }); host.Controls.Add(button);
    }

    private void ShowLanguageMenu()
    {
        var menu = new ContextMenuStrip();
        foreach (var (lang, name) in new[] { (Lang.Zh, "Chinese"), (Lang.En, "English"), (Lang.Ja, "Japanese") })
        {
            var item = new ToolStripMenuItem(name) { Checked = Loc.Current == lang };
            item.Click += (_, _) => SwitchLanguage(lang);
            menu.Items.Add(item);
        }
        menu.Show(Cursor.Position);
    }

    private void SwitchLanguage(Lang lang)
    {
        if (lang == Loc.Current) return;
        if (mode == "editor" && !FinishEditor()) return;
        Loc.Set(lang);
        ApplyLanguage();
    }

    private void ApplyLanguage()
    {
        create.Text = T("新建");
        cutButton.Text = T("剪切"); copyButton.Text = T("复制"); pasteButton.Text = T("粘贴");
        deleteButton.Text = T("删除"); propertyButton.Text = T("属性 / 正文");
        renameButton.Text = T("重命名"); idButton.Text = T("改 ID");
        backButton.Text = T("返回上一层"); readButton.Text = T("读取当前实例");
        foreach (var (button, key) in sideButtons) button.Text = T(key);
        if (leftToggle != null) leftToggle.Text = leftExpanded ? T("‹　菜单") : "›";
        if (rightToggle != null) rightToggle.Text = rightExpanded ? T("工具　›") : "‹";
        UpdateTitle();
        if (mode == "settings") ShowSettings();
        else if (mode == "help") ShowHelp();
        else ShowBrowse(current == null ? null : Selected());
    }
    private List<WodNode> Selected() => mode == "map" ? [] : view.SelectedItems.Cast<ListViewItem>().OrderBy(i => i.Index).Select(i => (WodNode)i.Tag!).ToList();
    private void ClearSurface()
    {
        if (view.Parent == surface) surface.Controls.Remove(view);
        foreach (Control c in surface.Controls.Cast<Control>().ToArray()) { surface.Controls.Remove(c); c.Dispose(); }
        surface.AutoScrollPosition = Point.Empty; surface.AutoScrollMinSize = Size.Empty;
        applyEditor = null; editingNode = null;
    }
    private void UpdateTitle()
    {
        Text = $"{(filePath == null ? T("未命名.wod") : Path.GetFileName(filePath))}{(dirty ? " *" : "")} — all wod";
        saveStatus.Text = dirty ? T("有未保存的更改") : filePath == null ? T("尚未保存") : T("已保存");
    }
    private void Changed() { dirty = true; UpdateTitle(); }
    private void Run(Action action)
    {
        try { action(); }
        catch (Exception ex) { Error(T("操作未完成"), ex); }
    }
    private void Error(string title, Exception error) => MessageBox.Show(this, error.Message, title, MessageBoxButtons.OK, MessageBoxIcon.Warning);
    private void Navigate(WodNode? node)
    {
        if (mode == "editor" && applyEditor != null && !applyEditor()) return;
        if (node != null && !document.Contains(node)) node = null;
        current = node; ShowBrowse();
    }
    private void NavigateUp()
    {
        if (mode is not ("browse" or "map")) { Navigate(current); return; }
        if (current == null) return;
        var old = current; current = document.Parent(current); ShowBrowse([old]);
    }
    private void OpenNode(WodNode node)
    {
        if (node.Type == "media") ShowMedia(node);
        else if (node.Type is "intro" or "relation") ShowEditor(node);
        else { current = node; ShowBrowse(); }
    }
    private void ShowBrowse(IEnumerable<WodNode>? selection = null)
    {
        if (current?.Type == "map") { ShowMap(current, selection?.FirstOrDefault()); return; }
        mode = "browse"; ClearSurface(); commands.Visible = true;
        surface.Controls.Add(view); view.Visible = true; rendering = true;
        view.BeginUpdate();
        try
        {
            view.Items.Clear(); view.AutoArrange = current != null;
            foreach (var n in document.Children(current))
            {
                var item = new ListViewItem(n.Name, IconKey(n)) { Tag = n };
                item.ToolTipText = Loc.TypeName(n.Type) + "\n" + F("ID：{0}", n.Id);
                if (n.Type == "relation") item.ToolTipText += "\n" + F("指向：{0}", document.Find(n.Target)?.Name ?? T("该对象已消失"));
                if (n.Media != null) item.ToolTipText += "\n" + F("媒体：{0}", Path.GetFileName(n.Media));
                if (clipboardCut && clipboard.Contains(n)) item.ForeColor = SystemColors.GrayText;
                view.Items.Add(item);
            }
            SizeView();
            if (current == null)
            {
                ShellImages.SetSpacing(view, 88, 84);
                for (var i = 0; i < view.Items.Count; i++) view.Items[i].Position = new Point(8 + i % 10 * 88, 8 + i / 10 * 84);
            }
            else ShellImages.SetSpacing(view, 96, 90);
            var selected = selection?.ToHashSet();
            if (selected != null) foreach (ListViewItem item in view.Items) item.Selected = selected.Contains((WodNode)item.Tag!);
        }
        finally { view.EndUpdate(); rendering = false; }
        UpdatePath(); UpdateCommands(); view.Focus();
    }
    private void SizeView()
    {
        if (mode != "browse") return;
        if (current == null)
        {
            view.Dock = DockStyle.None;
            view.Location = Point.Empty;
            view.Size = new Size(Math.Max(888, surface.ClientSize.Width), Math.Max(680, surface.ClientSize.Height));
            surface.AutoScrollMinSize = new Size(888, 680);
        }
        else { surface.AutoScrollMinSize = Size.Empty; view.Dock = DockStyle.Fill; }
    }
    private void UpdatePath()
    {
        path.Items.Clear();
        var up = new ToolStripButton("↑") { ToolTipText = T("返回上一层（Alt + ↑）"), Enabled = current != null || mode != "browse" };
        up.Click += (_, _) => NavigateUp(); path.Items.Add(up); path.Items.Add(new ToolStripSeparator());
        AddCrumb(T("桌面"), null);
        var ancestors = new List<WodNode>();
        for (var n = current; n != null; n = document.Parent(n)) ancestors.Add(n);
        ancestors.Reverse();
        foreach (var n in ancestors) { path.Items.Add(new ToolStripLabel("›")); AddCrumb(n.Name, n); }
        if (mode is not ("browse" or "map")) path.Items.Add(new ToolStripLabel("  /  " + (mode switch { "read" => T("读取"), "editor" => T("属性 / 正文"), "settings" => T("设置"), "media" => T("媒体"), _ => T("阅读") })));
    }
    private void AddCrumb(string name, WodNode? node)
    {
        var button = new ToolStripButton(name) { Tag = node, ToolTipText = node == null ? T("桌面") : Loc.TypeName(node.Type) + " · " + node.Id };
        button.Click += (_, _) => Navigate(node); path.Items.Add(button);
    }
    private void UpdateCommands()
    {
        if (refreshingCommands) return;
        refreshingCommands = true;
        try
        {
            var selected = Selected(); var browsing = mode == "browse";
            cutButton.Enabled = copyButton.Enabled = deleteButton.Enabled = browsing && selected.Count > 0;
            renameButton.Enabled = idButton.Enabled = browsing && selected.Count == 1;
            propertyButton.Enabled = browsing && (selected.Count == 1 || selected.Count == 0 && current != null);
            pasteButton.Enabled = browsing && clipboard.Count > 0;
            create.Enabled = browsing && (current != null || document.Tree.Count < 80);
            backButton.Enabled = current != null || !browsing;
            readButton.Enabled = (browsing && (selected.Count > 0 || current != null)) || mode is "editor" or "map";
            create.DropDownItems.Clear();
            foreach (var type in WodDocument.Types)
            {
                if (type.Key == "media") continue;          // 媒体靠拖入，不在新建菜单里空建
                if (current == null && type.Key != "folder") continue;
                var key = type.Key;
                create.DropDownItems.Add(Loc.TypeName(key), icons.Images[key], (_, _) => NewNode(key));
            }
            status.Text = browsing
                ? F("{0} 个实例", document.Children(current).Count) + (selected.Count > 0 ? F("　|　已选中 {0} 个", selected.Count) : "")
                    + (current == null ? T("　|　桌面只接收文件夹 · 最多 80 个") : F("　|　{0} · ID：{1}", Loc.TypeName(current.Type), current.Id))
                : mode switch { "read" => T("读取结果临时保留，离开此视图即清除"), "editor" => T("编辑保留在内存中；点左侧保存才写入文件"), "settings" => T("设置"), "media" => T("媒体预览；离开这一页就停止播放"), _ => T("阅读") };
        }
        finally { refreshingCommands = false; }
    }
    private void NewNode(string type) => Run(() =>
    {
        var node = document.Create(current, type); Changed(); ShowBrowse([node]);
        view.Items.Cast<ListViewItem>().First(i => i.Tag == node).BeginEdit();
    });
    private void BeginLabel(bool id)
    {
        if (mode != "browse" || view.SelectedItems.Count != 1) return;
        editId = id; var item = view.SelectedItems[0];
        if (id) item.Text = ((WodNode)item.Tag!).Id;
        item.BeginEdit();
    }
    private void AfterLabelEdit(object? sender, LabelEditEventArgs e)
    {
        e.CancelEdit = true;
        var node = (WodNode)view.Items[e.Item].Tag!; var id = editId; editId = false;
        if (e.Label != null)
        {
            Run(() =>
            {
                if (string.IsNullOrWhiteSpace(e.Label)) throw new InvalidOperationException(id ? T("ID 不能为空。") : T("名称不能为空。"));
                if (id) { if (node.Id != e.Label) { document.ChangeId(node, e.Label); Changed(); } }
                else if (node.Name != e.Label) { node.Name = e.Label; Changed(); }
            });
        }
        BeginInvoke(() => { if (!IsDisposed && mode == "browse") ShowBrowse([node]); });
    }
    private void CaptureClipboard(bool cut)
    {
        var selected = document.OrderedRoots(Selected()); if (selected.Count == 0) return;
        clipboardCut = cut; clipboard = cut ? selected : WodDocument.Snapshot(selected); ShowBrowse(selected);
    }
    private void Paste() => Run(() =>
    {
        if (clipboard.Count == 0) return;
        var nodes = clipboardCut ? document.Move(clipboard, current) : document.Copy(clipboard, current);
        if (clipboardCut) clipboard.Clear(); Changed(); ShowBrowse(nodes);
    });
    private void Delete()
    {
        var selected = Selected(); if (selected.Count == 0) return;
        document.Delete(selected); if (clipboardCut) clipboard.RemoveAll(n => !document.Contains(n));
        Changed(); ShowBrowse();
    }
    private void ViewKeyDown(object? sender, KeyEventArgs e)
    {
        Action? action = e.KeyData switch
        {
            Keys.Control | Keys.C => () => CaptureClipboard(false),
            Keys.Control | Keys.X => () => CaptureClipboard(true),
            Keys.Control | Keys.V => Paste,
            Keys.Control | Keys.A => () => { foreach (ListViewItem item in view.Items) item.Selected = true; },
            Keys.Control | Keys.Shift | Keys.N => () => { if (create.Enabled) NewNode("folder"); },
            Keys.F2 => () => BeginLabel(false), Keys.Control | Keys.Shift | Keys.I => () => BeginLabel(true),
            Keys.Delete => Delete, Keys.Back => NavigateUp, Keys.Escape => () => { if (clipboardCut) { clipboard.Clear(); ShowBrowse(); } },
            _ => null
        };
        if (action != null) { e.Handled = true; e.SuppressKeyPress = true; action(); }
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.S)) { Save(); return true; }
        if (keyData == (Keys.Control | Keys.O)) { OpenFile(); return true; }
        if (keyData == (Keys.Alt | Keys.Up)) { NavigateUp(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }
    private void BuildContextMenu()
    {
        context.Items.Clear(); var selection = Selected();
        if (selection.Count > 0)
        {
            context.Items.Add(T("打开"), null, (_, _) => OpenNode(selection[0]));
            context.Items.Add(T("读取"), null, (_, _) => ShowRead());
            if (selection.Count == 1)
            {
                context.Items.Add(T("属性 / 正文"), null, (_, _) => ShowEditor(selection[0]));
                context.Items.Add(T("重命名　F2"), null, (_, _) => BeginLabel(false));
                context.Items.Add(T("改 ID　Ctrl+Shift+I"), null, (_, _) => BeginLabel(true));
            }
            context.Items.Add(new ToolStripSeparator());
            context.Items.Add(T("剪切　Ctrl+X"), null, (_, _) => CaptureClipboard(true));
            context.Items.Add(T("复制　Ctrl+C"), null, (_, _) => CaptureClipboard(false));
            context.Items.Add(T("删除　Delete"), null, (_, _) => Delete());
            context.Items.Add(new ToolStripSeparator());
        }
        var menu = new ToolStripMenuItem(T("新建")) { Enabled = current != null || document.Tree.Count < 80 };
        foreach (var type in WodDocument.Types)
        {
            if (type.Key == "media") continue;              // 媒体靠拖入，不在新建菜单里空建
            if (current == null && type.Key != "folder") continue;
            var key = type.Key; menu.DropDownItems.Add(Loc.TypeName(key), icons.Images[key], (_, _) => NewNode(key));
        }
        context.Items.Add(menu);
        context.Items.Add(new ToolStripMenuItem(T("粘贴　Ctrl+V"), null, (_, _) => Paste()) { Enabled = clipboard.Count > 0 });
    }
    private void DragOverView(object? sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effect = current != null ? DragDropEffects.Copy : DragDropEffects.None;
            status.Text = current != null ? T("松开即把媒体导入当前文件夹") : T("桌面只放文件夹：先进一个文件夹，再把媒体拖进来");
            return;
        }
        e.Effect = dragNodes != null ? DragDropEffects.Move : DragDropEffects.None;
        if (dragNodes != null) status.Text = T("拖到图标中央移入；拖到图标边缘换位；拖到路径或「返回上一层」移出");
    }
    private void DropInView(object? sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is string[] files)
        {
            ImportFiles(files);
            return;
        }
        if (dragNodes == null) return;
        var point = view.PointToClient(new Point(e.X, e.Y)); var hit = view.GetItemAt(point.X, point.Y);
        if (hit == null) { MoveDrag(current); return; }
        var bounds = hit.Bounds;
        if (point.Y > bounds.Top + 12 && point.Y < bounds.Bottom - 12)
            MoveDrag((WodNode)hit.Tag!);
        else MoveDrag(current, hit.Index + (point.Y >= bounds.Bottom - 12 ? 1 : 0));
    }
    private void MoveDrag(WodNode? destination, int? at = null) => Run(() =>
    {
        if (dragNodes == null) return;
        var nodes = document.Move(dragNodes, destination, at); Changed(); ShowBrowse(destination == current ? nodes : null);
    });
    private void PathDragOver(object? sender, DragEventArgs e)
    {
        var point = path.PointToClient(new Point(e.X, e.Y)); var hit = path.GetItemAt(point);
        e.Effect = dragNodes != null && hit is ToolStripButton ? DragDropEffects.Move : DragDropEffects.None;
    }
    private void PathDrop(object? sender, DragEventArgs e)
    {
        var hit = path.GetItemAt(path.PointToClient(new Point(e.X, e.Y)));
        if (hit is ToolStripButton && dragNodes != null) MoveDrag(hit.Text == "↑" ? current == null ? null : document.Parent(current) : hit.Tag as WodNode);
    }
}
