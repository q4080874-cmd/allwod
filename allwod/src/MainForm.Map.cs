using System.Runtime.CompilerServices;

namespace AllWod;

public sealed partial class MainForm
{
    private sealed class MapViewState
    {
        public int X, Y, Zoom = 48, Selection = -1;
        public MapStroke Brush = new(0, 0x2369AD, 100, false);
    }
    private readonly ConditionalWeakTable<WodNode,MapViewState> mapViews = new();

    private void ShowMap(WodNode map, WodNode? returning)
    {
        ClearSurface();
        mode = "map";
        commands.Visible = false;
        UpdatePath();
        UpdateCommands();
        var state = mapViews.GetOrCreateValue(map);
        var grid = map.Grid!;
        var canvas = new MapCanvas(map) { SizePx = state.Zoom, Selected = returning?.MapCell ?? state.Selection };
        var host = new Panel { Dock = DockStyle.Fill };
        var tools = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Dock = DockStyle.Top, AutoSize = false, Height = 34 };
        var style = new ToolStrip { GripStyle = ToolStripGripStyle.Hidden, Dock = DockStyle.Top, AutoSize = false, Height = 34 };
        host.Controls.Add(canvas);
        host.Controls.Add(canvas.Horizontal);
        host.Controls.Add(canvas.Vertical);
        host.Controls.Add(style);
        host.Controls.Add(tools);
        surface.Controls.Add(host);
        canvas.ScrollTo(state.X,state.Y);
        void Remember()
        {
            state.X = canvas.LeftCell;
            state.Y = canvas.TopCell;
            state.Zoom = canvas.SizePx;
            state.Selection = canvas.Selected;
        }
        canvas.Vertical.ValueChanged += (_,_) => Remember();
        canvas.Horizontal.ValueChanged += (_,_) => Remember();
        ToolStripButton Button(ToolStrip strip,string text,Action click)
        {
            var button = new ToolStripButton(text);
            button.Click += (_,_) => Run(click);
            strip.Items.Add(button);
            return button;
        }
        const int SelectMode = -1, NoteMode = -2, EraseMode = -3;
        int tool = SelectMode, last = -1, moving = -1;
        bool syncing = false;
        int selected() => canvas.Selected;
        WodNode? Note() => canvas.Notes.GetValueOrDefault(selected());
        MapStroke? Line() => grid.Lines.GetValueOrDefault(selected());
        var choices = new Dictionary<int,ToolStripButton>();
        ToolStripDropDownButton half = null!;
        ToolStripButton properties = null!;
        ToolStripButton remove = null!;
        ToolStripLabel zoomLabel = null!;
        ToolStripLabel scope = null!;
        ToolStripButton color = null!;
        NumericUpDown brightness = null!;
        ToolStripButton glow = null!;
        ToolStripButton background = null!;
        ToolStripLabel location = null!;
        foreach (var pair in new[]{(SelectMode,T("选择")),(0,"─"),(1,"│"),(2,"╱"),(3,"╲")})
        {
            var b = Button(tools,pair.Item2,()=>Choose(pair.Item1));
            if (pair.Item1 >= 0)
            {
                b.ToolTipText = MapCanvas.Shapes[pair.Item1];
                b.Font = new Font("Segoe UI Symbol",14);
                b.AutoSize = false; b.Width = 34;
            }
            choices[pair.Item1]=b;
        }
        half = new ToolStripDropDownButton(T("半线"));
        tools.Items.Add(half);
        for (int i=4;i<12;i++)
        {
            int shape = i;
            half.DropDownItems.Add(MapCanvas.Shapes[i],null,(_,_)=>Choose(shape));
        }
        choices[NoteMode] = Button(tools,T("放介绍"),()=>Choose(NoteMode));
        choices[EraseMode] = Button(tools,T("擦线"),()=>Choose(EraseMode));
        tools.Items.Add(new ToolStripSeparator());
        properties = Button(tools,T("属性 / 正文"),()=>ShowEditor(Note() ?? map));
        remove = Button(tools,T("删除"),Remove);
        zoomLabel = new ToolStripLabel();
        Button(tools,"－",()=>Zoom(-1));
        tools.Items.Add(zoomLabel);
        Button(tools,"＋",()=>Zoom(1));
        canvas.ZoomIn = ()=>Zoom(1);
        canvas.ZoomOut = ()=>Zoom(-1);
        scope = new ToolStripLabel();
        style.Items.Add(scope);
        color = Button(style,T("线色…"),()=>Pick(false));
        style.Items.Add(new ToolStripLabel(T("亮度 %")));
        brightness = new NumericUpDown { Minimum=0, Maximum=200, Width=65, AccessibleName="线段亮度" };
        style.Items.Add(new ToolStripControlHost(brightness));
        glow = Button(style,T("发光"),()=>Apply(state.Brush with { Glow = !state.Brush.Glow }));
        style.Items.Add(new ToolStripSeparator());
        background = Button(style,T("背景…"),()=>Pick(true));
        style.Items.Add(new ToolStripSeparator());
        location = new ToolStripLabel();
        style.Items.Add(location);
        brightness.ValueChanged += (_,_) => { if (!syncing) Apply(state.Brush with { Brightness=(int)brightness.Value }); };
        void Pick(bool paper)
        {
            using var dialog = new ColorDialog { FullOpen=true, Color=MapCanvas.Rgb(paper ? grid.Background : state.Brush.Color) };
            if (dialog.ShowDialog(this) != DialogResult.OK) return;
            int rgb = dialog.Color.ToArgb() & 0xffffff;
            if (!paper) Apply(state.Brush with { Color=rgb });
            else if (grid.Background != rgb) { grid.Background=rgb; Changed(); RefreshTools(); }
            canvas.Focus();
        }
        void Apply(MapStroke updated)
        {
            state.Brush=updated;
            if (tool == SelectMode && Line() is { } line)
            {
                // 工具栏只改形状/颜色/亮度/发光，线段自己的图标保留
                var candidate = updated with { Icon = line.Icon, Name = line.Name };
                if (candidate != line)
                {
                    grid.Lines[selected()]=candidate;
                    Changed();
                }
            }
            RefreshTools();
        }
        void ShowPosition(int key)
        {
            location.Text = key < 0 ? "1450 × 1450" : MapCanvas.Coordinates(key);
            status.Text = canvas.Notes.TryGetValue(key,out var note) ? F("{0}（{1}）    双击进入容器，右键可编辑属性 / 正文", note.Name, note.Id)
                : tool switch
                {
                    SelectMode when Line()!=null => T("已选中线段    右键直接编辑形状、颜色、亮度、发光；拖到空格可移动"),
                    SelectMode => T("1450 × 1450 格    选择线型后拖动绘制    右键格子可编辑    双击介绍进入    Ctrl + 滚轮缩放"),
                    EraseMode => T("按住左键擦除线段，介绍会保留"),
                    NoteMode => T("单击空格放置介绍，双击介绍进入容器"),
                    _ => T("单击或按住左键绘制    Esc 切回选择    Shift + 滚轮横向移动")
                };
        }
        void RefreshTools()
        {
            syncing = true;
            foreach (var kv in choices) kv.Value.Checked = kv.Key==tool;
            half.Text = tool>=4 ? MapCanvas.Shapes[tool] : T("半线");
            bool single = tool == SelectMode && Line()!=null;
            scope.Text = single ? T("所选线段") : T("画笔");
            color.BackColor=MapCanvas.Rgb(state.Brush.Color);
            background.BackColor=MapCanvas.Rgb(grid.Background);
            foreach (var b in new[]{color,background}) b.ForeColor=b.BackColor.GetBrightness()>.55 ? Color.Black : Color.White;
            brightness.Value=state.Brush.Brightness;
            glow.Checked=state.Brush.Glow;
            glow.Text=glow.Checked ? T("发光 开") : T("发光 关");
            remove.Enabled=Line()!=null || Note()!=null;
            properties.Enabled=Line()==null;
            zoomLabel.Text=$"{canvas.SizePx*100/48}%";
            syncing=false;
            Remember();
            ShowPosition(canvas.Hover>=0 ? canvas.Hover : selected());
            canvas.Invalidate();
        }
        void Choose(int next)
        {
            tool=next;
            last=moving=-1;
            if (next>=0) state.Brush=state.Brush with { Shape=next };
            if (next!=SelectMode) canvas.Selected=-1;
            else if (Line() is { } line) state.Brush=line with { Icon = null, Name = null };   // 画笔不继承图标，新画的线不会带上图片
            canvas.Cursor=tool==SelectMode ? Cursors.Default : Cursors.Cross;
            RefreshTools();
            canvas.Focus();
        }
        void Zoom(int delta)
        {
            int[] sizes=[12,16,24,32,48,64,96,144];
            var point = canvas.PointToClient(Cursor.Position);
            if (!canvas.ClientRectangle.Contains(point)) point = new Point(canvas.Width/2,canvas.Height/2);
            int x=canvas.LeftCell+point.X/canvas.SizePx, y=canvas.TopCell+point.Y/canvas.SizePx;
            canvas.SizePx=sizes[Math.Clamp(Array.IndexOf(sizes,canvas.SizePx)+delta,0,sizes.Length-1)];
            canvas.ScrollTo(x-point.X/canvas.SizePx,y-point.Y/canvas.SizePx);
            RefreshTools();
        }
        void Remove()
        {
            if (Note() is { } note)
            {
                document.Delete([note]);
                canvas.Notes.Remove(selected());
                if (clipboardCut) clipboard.RemoveAll(n=>!document.Contains(n));
            }
            else if (!grid.Lines.Remove(selected())) return;
            canvas.Selected=-1;
            Changed(); RefreshTools();
        }
        void PaintTo(int key)
        {
            if (key<0 || key==last) return;
            int from = last<0 ? key : last;
            int x=from%MapGrid.Side, y=from/MapGrid.Side;
            int dx=key%MapGrid.Side-x, dy=key/MapGrid.Side-y;
            int count=Math.Max(1,Math.Max(Math.Abs(dx),Math.Abs(dy)));
            bool changed=false;
            for (int i=1;i<=count;i++)
            {
                int k=MapGrid.Cell(x+(int)Math.Round((double)i*dx/count),y+(int)Math.Round((double)i*dy/count));
                if (canvas.Notes.ContainsKey(k)) continue;
                if (tool==EraseMode) changed |= grid.Lines.Remove(k);
                else if (grid.Lines.GetValueOrDefault(k)!=state.Brush)
                {
                    grid.Lines[k]=state.Brush;
                    changed=true;
                }
            }
            last=key;
            if (changed) { Changed(); canvas.Invalidate(); }
        }
        WodNode CreateNoteAt(int k)
        {
            var note = document.Create(map, "intro", k);
            canvas.Notes.Add(k, note);
            canvas.Selected = k;
            Choose(SelectMode);
            Changed();
            ShowEditor(note);
            return note;
        }
        void EditLine(int key)
        {
            if (!grid.Lines.TryGetValue(key, out var original)) return;
            using var dialog = new Form
            {
                Text = F("线段属性 — {0}", MapCanvas.Coordinates(key)), StartPosition = FormStartPosition.CenterParent,
                FormBorderStyle = FormBorderStyle.FixedDialog, MinimizeBox = false, MaximizeBox = false,
                ShowInTaskbar = false, ClientSize = new Size(380, 352), Font = Font, Padding = new Padding(14)
            };
            int color = original.Color;
            var shape = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Dock = DockStyle.Fill };
            foreach (var name in MapCanvas.Shapes) shape.Items.Add(name);
            shape.SelectedIndex = Math.Clamp(original.Shape, 0, MapCanvas.Shapes.Length - 1);
            var colorButton = new Button
            {
                Text = T("选择颜色…"), Dock = DockStyle.Fill, Height = 30,
                BackColor = MapCanvas.Rgb(color), FlatStyle = FlatStyle.Flat
            };
            colorButton.ForeColor = colorButton.BackColor.GetBrightness() > .55 ? Color.Black : Color.White;
            colorButton.Click += (_, _) =>
            {
                using var picker = new ColorDialog { FullOpen = true, Color = MapCanvas.Rgb(color) };
                if (picker.ShowDialog(dialog) != DialogResult.OK) return;
                color = picker.Color.ToArgb() & 0xffffff;
                colorButton.BackColor = MapCanvas.Rgb(color);
                colorButton.ForeColor = colorButton.BackColor.GetBrightness() > .55 ? Color.Black : Color.White;
            };
            var brightness = new NumericUpDown
            {
                Minimum = 0, Maximum = 200, Value = Math.Clamp(original.Brightness, 0, 200),
                Dock = DockStyle.Left, Width = 80
            };
            var glow = new CheckBox { Text = T("发光"), Checked = original.Glow, AutoSize = true, Dock = DockStyle.Left };

            string? iconData = original.Icon;
            var iconPreview = new PictureBox
            {
                Size = new Size(28, 28), SizeMode = PictureBoxSizeMode.Zoom,
                BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 3, 8, 3)
            };
            var iconPanel = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, WrapContents = false, Margin = new Padding(0, 6, 0, 6) };
            var iconPick = new Button { Text = T("选择图片…"), Width = 96, Height = 28, Margin = new Padding(0, 2, 6, 0) };
            var iconClear = new Button { Text = T("清除"), Width = 60, Height = 28, Margin = new Padding(0, 2, 0, 0) };
            void RefreshIconPreview()
            {
                iconPreview.Image?.Dispose();
                iconPreview.Image = ShellImages.FromBase64(iconData);
                iconClear.Enabled = iconData != null;
            }
            iconPick.Click += (_, _) =>
            {
                using var picker = new OpenFileDialog { Title = T("选择线段图标"), Filter = T("图片 (*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico)|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico|所有文件 (*.*)|*.*") };
                if (picker.ShowDialog(dialog) != DialogResult.OK) return;
                try
                {
                    using var image = Image.FromFile(picker.FileName);
                    if (ShellImages.ToBase64(image) is { } encoded) { iconData = encoded; RefreshIconPreview(); }
                }
                catch (Exception ex) { Error(T("图标读取失败"), ex); }
            };
            iconClear.Click += (_, _) => { iconData = null; RefreshIconPreview(); };
            iconPanel.Controls.Add(iconPreview);
            iconPanel.Controls.Add(iconPick);
            iconPanel.Controls.Add(iconClear);
            RefreshIconPreview();

            var nameBox = new TextBox
            {
                Text = original.Name ?? "", Dock = DockStyle.Fill,
                PlaceholderText = T("可留空：留空时读取按形状或「图片」显示")
            };
            var grid2 = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 6 };
            grid2.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 70));
            grid2.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            void Row(int index, string label, Control control)
            {
                grid2.RowStyles.Add(new RowStyle(SizeType.Absolute, 42));
                grid2.Controls.Add(new Label { Text = label, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 6, 8, 0) }, 0, index);
                control.Margin = new Padding(0, 6, 0, 6);
                grid2.Controls.Add(control, 1, index);
            }
            Row(0, T("名称"), nameBox);
            Row(1, T("形状"), shape);
            Row(2, T("颜色"), colorButton);
            Row(3, T("亮度 %"), brightness);
            Row(4, T("发光"), glow);
            Row(5, T("图标"), iconPanel);

            var ok = new Button { Text = T("确定"), DialogResult = DialogResult.OK, Width = 90, Height = 32 };
            var cancel = new Button { Text = T("取消"), DialogResult = DialogResult.Cancel, Width = 90, Height = 32 };
            var removeLine = new Button { Text = T("删除线段"), Width = 100, Height = 32 };
            removeLine.Click += (_, _) => { dialog.DialogResult = DialogResult.Yes; dialog.Close(); };
            var buttons = new FlowLayoutPanel { Dock = DockStyle.Bottom, Height = 44, FlowDirection = FlowDirection.RightToLeft };
            buttons.Controls.AddRange([cancel, ok, removeLine]);
            dialog.Controls.Add(grid2);
            dialog.Controls.Add(buttons);
            dialog.AcceptButton = ok;
            dialog.CancelButton = cancel;

            var result = dialog.ShowDialog(this);
            if (result == DialogResult.Yes)
            {
                grid.Lines.Remove(key);
                canvas.Selected = -1;
                Changed();
            }
            else if (result == DialogResult.OK)
            {
                var updated = new MapStroke(shape.SelectedIndex, color, (int)brightness.Value, glow.Checked, iconData,
                    string.IsNullOrWhiteSpace(nameBox.Text) ? null : nameBox.Text.Trim());
                if (updated != original)
                {
                    grid.Lines[key] = updated;
                    Changed();
                }
            }
            RefreshTools();
            canvas.Invalidate();
            canvas.Focus();
        }
        void ShowCanvasMenu(int key, Point at)
        {
            var menu = new ContextMenuStrip();
            if (grid.Lines.TryGetValue(key, out _))
            {
                menu.Items.Add(T("线段属性…"), null, (_, _) => EditLine(key));
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(T("删除线段"), null, (_, _) => Remove());
            }
            else if (canvas.Notes.TryGetValue(key, out var note))
            {
                menu.Items.Add(T("打开"), null, (_, _) => EnterNote(note));
                menu.Items.Add(T("属性 / 正文…"), null, (_, _) => ShowEditor(note));
                menu.Items.Add(T("删除"), null, (_, _) => Remove());
            }
            else
            {
                menu.Items.Add(T("在这里放介绍"), null, (_, _) => CreateNoteAt(key));
                menu.Items.Add(new ToolStripSeparator());
                menu.Items.Add(T("地图背景…"), null, (_, _) => Pick(true));
                menu.Items.Add(T("地图属性 / 正文…"), null, (_, _) => ShowEditor(map));
            }
            menu.Closed += (_, _) => menu.Dispose();
            menu.Show(canvas, at);
        }
        canvas.MouseDown += (_,e) =>
        {
            canvas.Focus();
            int k=canvas.Hit(e.Location);
            if (k<0) return;
            if (e.Button==MouseButtons.Right) { canvas.Selected=k; Choose(SelectMode); ShowCanvasMenu(k, e.Location); return; }
            if (e.Button!=MouseButtons.Left) return;
            if (tool==SelectMode || canvas.Notes.ContainsKey(k) && tool==NoteMode)
            {
                canvas.Selected=k;
                Choose(SelectMode);
                if (Note()!=null || Line()!=null) moving=k;
            }
            else if (tool==NoteMode)
            {
                if (grid.Lines.ContainsKey(k)) { status.Text=T("这个位置已有线段，请选空格。"); return; }
                Run(() => CreateNoteAt(k));
            }
            else { last=-1; PaintTo(k); }
        };
        canvas.MouseMove += (_,e) =>
        {
            int k=canvas.Hit(e.Location);
            if (k==canvas.Hover) return;
            canvas.Hover=k;
            if (e.Button==MouseButtons.Left && last>=0) PaintTo(k);
            ShowPosition(k);
            canvas.Invalidate();
        };
        canvas.MouseLeave += (_,_) => { canvas.Hover=-1; ShowPosition(selected()); canvas.Invalidate(); };
        canvas.MouseUp += (_,e) =>
        {
            last=-1;
            int k=canvas.Hit(e.Location), from=moving;
            moving=-1;
            if (from<0 || k<0 || k==from || e.Button!=MouseButtons.Left) return;
            if (canvas.Notes.ContainsKey(k) || grid.Lines.ContainsKey(k)) { status.Text=T("该格已被占用，原位置保留。"); return; }
            if (canvas.Notes.Remove(from,out var note)) { note.MapCell=k; canvas.Notes.Add(k,note); }
            else if (grid.Lines.Remove(from,out var stroke)) grid.Lines.Add(k,stroke);
            else return;
            canvas.Selected=k;
            Changed(); RefreshTools();
        };
        void EnterNote(WodNode note) { Remember(); current=note; ShowBrowse(); }
        canvas.MouseDoubleClick += (_,e) =>
        {
            if (e.Button==MouseButtons.Left && canvas.Notes.TryGetValue(canvas.Hit(e.Location),out var note))
                EnterNote(note);
        };
        canvas.KeyDown += (_,e) =>
        {
            switch (e.KeyCode)
            {
                case Keys.Escape: Choose(SelectMode); break;
                case Keys.Delete: Remove(); break;
                case Keys.Enter: if (Note() is {} note) EnterNote(note); break;
                case Keys.F2: if (Note() is {} n) ShowEditor(n); break;
                case Keys.Back: NavigateUp(); break;
                default: return;
            }
            e.SuppressKeyPress=true;
        };
        Choose(SelectMode);
    }
}
