using System.Windows.Forms.Integration;
using Wpf = System.Windows.Controls;
using WpfMedia = System.Windows.Media;

namespace AllWod;

public sealed partial class MainForm
{
    private System.Windows.Forms.Timer? mediaTimer;

    /// <summary>列表项用哪张图：实例图标 → 媒体缩略图 → 属性默认图标 → 系统类型图标。</summary>
    private string IconKey(WodNode node)
    {
        if (!string.IsNullOrEmpty(node.Icon))
        {
            var custom = "n:" + node.Id + ":" + node.Icon.GetHashCode();
            if (!icons.Images.ContainsKey(custom) && ShellImages.FromBase64(node.Icon) is { } bitmap)
                icons.Images.Add(custom, bitmap);
            if (icons.Images.ContainsKey(custom)) return custom;
        }

        if (node.Media != null && document.Media?.FileOf(node.Media) is { } file)
        {
            var key = "m:" + node.Media;
            if (!icons.Images.ContainsKey(key) && ShellImages.Thumbnail(file, 64) is { } thumbnail)
                icons.Images.Add(key, thumbnail);
            if (icons.Images.ContainsKey(key)) return key;
        }

        if (document.TypeIcons != null && document.TypeIcons.TryGetValue(node.Type, out var typeIcon))
        {
            var key = "t:" + node.Type + ":" + typeIcon.GetHashCode();
            if (!icons.Images.ContainsKey(key) && ShellImages.FromBase64(typeIcon) is { } bitmap)
                icons.Images.Add(key, bitmap);
            if (icons.Images.ContainsKey(key)) return key;
        }

        return icons.Images.ContainsKey(node.Type) ? node.Type : "intro";
    }

    /// <summary>把拖进来的文件存成媒体实例，落在当前打开的容器里。</summary>
    private void ImportFiles(IEnumerable<string> files) => Run(() =>
    {
        if (current == null)
            throw new InvalidOperationException(T("桌面只放文件夹。先进一个文件夹，再把媒体拖进来。"));
        var store = document.Media ??= new MediaStore();
        var added = new List<WodNode>();
        foreach (var file in files)
        {
            if (!File.Exists(file)) continue;
            var entry = store.Import(file);
            var node = document.Create(current, "media");
            node.Name = Path.GetFileNameWithoutExtension(file);
            node.Media = entry.InternalPath;
            added.Add(node);
        }
        if (added.Count == 0) return;
        Changed();
        ShowBrowse(added);
        status.Text = F("已导入 {0} 个媒体文件", added.Count);
    });

    private void ShowMedia(WodNode node)
    {
        if (!FinishEditor()) return;
        var entry = document.Media?.Find(node.Media);
        if (entry == null || !File.Exists(entry.FilePath))
        {
            Error(T("媒体缺失"), new FileNotFoundException(T("这个实例引用的媒体不在工作文件里，可能是打包时漏掉了。")));
            return;
        }

        var panel = BeginPage("media");
        var header = new Label
        {
            Text = node.Name, Dock = DockStyle.Top, Height = 34,
            Font = new Font(Font, FontStyle.Bold), AutoEllipsis = true
        };
        var stage = new Panel { Dock = DockStyle.Fill, BackColor = Color.Black };
        var bottom = new Panel { Dock = DockStyle.Bottom, Height = 46 };
        panel.Controls.Add(stage);
        panel.Controls.Add(bottom);
        panel.Controls.Add(header);

        if (entry.Kind == MediaKind.Image) ShowImageStage(stage, bottom, entry);
        else ShowPlayerStage(stage, bottom, entry);
    }

    private void ShowImageStage(Panel stage, Panel bottom, MediaEntry entry)
    {
        var picture = new PictureBox
        {
            Dock = DockStyle.Fill, SizeMode = PictureBoxSizeMode.Zoom,
            BackColor = Color.Black, ImageLocation = entry.FilePath, AccessibleName = "媒体画面"
        };
        stage.Controls.Add(picture);
        var actual = new Button { Text = T("实际大小"), Width = 110, Height = 32, Margin = new Padding(0, 7, 0, 0) };
        actual.Click += (_, _) =>
        {
            picture.SizeMode = picture.SizeMode == PictureBoxSizeMode.Zoom
                ? PictureBoxSizeMode.CenterImage
                : PictureBoxSizeMode.Zoom;
            actual.Text = picture.SizeMode == PictureBoxSizeMode.Zoom ? T("实际大小") : T("适应窗口");
        };
        bottom.Controls.Add(new FlowLayoutPanel
        {
            Dock = DockStyle.Fill, Padding = new Padding(8, 0, 0, 0), WrapContents = false,
            Controls = { actual }
        });
    }

    private void ShowPlayerStage(Panel stage, Panel bottom, MediaEntry entry)
    {
        var element = new Wpf.MediaElement
        {
            LoadedBehavior = Wpf.MediaState.Manual,
            UnloadedBehavior = Wpf.MediaState.Manual,
            ScrubbingEnabled = true,
            Stretch = WpfMedia.Stretch.Uniform,
            Source = new Uri(entry.FilePath)
        };
        var host = new ElementHost { Dock = DockStyle.Fill, Child = element, BackColor = Color.Black, AccessibleName = "媒体播放器" };
        stage.Controls.Add(host);

        var play = new Button { Text = T("播放"), Dock = DockStyle.Left, Width = 90, Height = 32, Margin = new Padding(8, 0, 0, 0) };
        var seek = new TrackBar { Dock = DockStyle.Fill, Minimum = 0, Maximum = 1000, TickStyle = TickStyle.None, SmallChange = 5, LargeChange = 50 };
        var time = new Label { Text = "00:00 / 00:00", Dock = DockStyle.Right, Width = 130, TextAlign = ContentAlignment.MiddleCenter };
        var volume = new TrackBar { Minimum = 0, Maximum = 100, Value = 80, Dock = DockStyle.Right, Width = 110, TickStyle = TickStyle.None };

        var bar = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 4, RowCount = 1 };
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 96));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        bar.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 118));
        bar.Controls.Add(play, 0, 0); bar.Controls.Add(seek, 1, 0);
        bar.Controls.Add(time, 2, 0); bar.Controls.Add(volume, 3, 0);
        bottom.Controls.Add(bar);

        var seeking = false;
        element.MediaOpened += (_, _) =>
        {
            play.Enabled = true;
            element.Play();
            play.Text = T("暂停");
        };
        element.MediaEnded += (_, _) => { play.Text = T("播放"); element.Position = TimeSpan.Zero; };
        element.MediaFailed += (_, _) => { play.Enabled = false; play.Text = T("无法播放"); };
        play.Enabled = false;
        play.Click += (_, _) =>
        {
            if (element.IsLoaded is false && element.Source == null) return;
            if (play.Text == T("暂停")) { element.Pause(); play.Text = T("播放"); }
            else { element.Play(); play.Text = T("暂停"); }
        };
        seek.Scroll += (_, _) =>
        {
            if (!element.NaturalDuration.HasTimeSpan) return;
            seeking = true;
            element.Position = TimeSpan.FromMilliseconds(element.NaturalDuration.TimeSpan.TotalMilliseconds * seek.Value / 1000.0);
        };
        seek.MouseUp += (_, _) => seeking = false;
        volume.Scroll += (_, _) => element.Volume = volume.Value / 100.0;

        mediaTimer?.Dispose();
        mediaTimer = new System.Windows.Forms.Timer { Interval = 200 };
        mediaTimer.Tick += (_, _) =>
        {
            if (!element.NaturalDuration.HasTimeSpan) return;
            var total = element.NaturalDuration.TimeSpan;
            var position = element.Position;
            if (!seeking && total.TotalMilliseconds > 0)
                seek.Value = Math.Clamp((int)(position.TotalMilliseconds * 1000 / total.TotalMilliseconds), 0, 1000);
            time.Text = $"{Format(position)} / {Format(total)}";
        };
        mediaTimer.Start();

        // 离开这一页时把播放器停掉，免得声音还在后台继续
        host.Disposed += (_, _) =>
        {
            mediaTimer?.Stop();
            mediaTimer?.Dispose();
            mediaTimer = null;
            try { element.Stop(); element.Close(); } catch { }
        };
    }

    private static string Format(TimeSpan value) =>
        value.TotalHours >= 1 ? value.ToString(@"h\:mm\:ss") : value.ToString(@"mm\:ss");
}
