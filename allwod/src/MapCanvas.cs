using System.Drawing.Drawing2D;

namespace AllWod;

// Scroll in cell units. The drawing surface is only as large as the viewport.
internal sealed class MapCanvas : Control
{
    internal static string[] Shapes =>
        [T("─  横线"), T("│  竖线"), T("╱  右斜线"), T("╲  左斜线"), T("╴  左半线"), T("╶  右半线"),
         T("╵  上半线"), T("╷  下半线"), T("↖  左上半线"), T("↗  右上半线"), T("↙  左下半线"), T("↘  右下半线")];
    private static readonly (int X, int Y, int U, int V)[] Ends =
        [(-1,0,1,0),(0,-1,0,1),(-1,1,1,-1),(-1,-1,1,1),
         (0,0,-1,0),(0,0,1,0),(0,0,0,-1),(0,0,0,1),
         (0,0,-1,-1),(0,0,1,-1),(0,0,-1,1),(0,0,1,1)];
    private readonly MapGrid grid;
    internal readonly Dictionary<int,WodNode> Notes;
    internal int Selected = -1;
    internal int SizePx = 48;
    internal readonly HScrollBar Horizontal = new() { Dock = DockStyle.Bottom, Maximum = MapGrid.Side - 1 };
    internal readonly VScrollBar Vertical = new() { Dock = DockStyle.Right, Maximum = MapGrid.Side - 1 };
    internal int LeftCell => Horizontal.Value;
    internal int TopCell => Vertical.Value;
    internal int Hover = -1;
    internal Action? ZoomIn, ZoomOut;
    internal static Color Rgb(int value) => Color.FromArgb(255, Color.FromArgb(value));
    internal MapCanvas(WodNode map)
    {
        grid = map.Grid!;
        Notes = map.Children.ToDictionary(n => n.MapCell!.Value);
        DoubleBuffered = true;
        SetStyle(ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        AccessibleName = "地图网格";
        Dock = DockStyle.Fill;
        Horizontal.ValueChanged += (_,_) => Invalidate();
        Vertical.ValueChanged += (_,_) => Invalidate();
        Resize += (_,_) => ScrollTo(LeftCell, TopCell);
    }
    internal void ScrollTo(int x, int y)
    {
        void Set(ScrollBar bar, int position, int pixels)
        {
            bar.LargeChange = Math.Clamp(pixels / SizePx, 1, MapGrid.Side);
            bar.Value = Math.Clamp(position, 0, MapGrid.Side - bar.LargeChange);
        }
        Set(Horizontal,x,ClientSize.Width);
        Set(Vertical,y,ClientSize.Height);
        Invalidate();
    }
    protected override void OnMouseWheel(MouseEventArgs e)
    {
        if (ModifierKeys.HasFlag(Keys.Control)) (e.Delta > 0 ? ZoomIn : ZoomOut)?.Invoke();
        else if (ModifierKeys.HasFlag(Keys.Shift)) ScrollTo(LeftCell - 3 * Math.Sign(e.Delta), TopCell);
        else ScrollTo(LeftCell, TopCell - 3 * Math.Sign(e.Delta));
    }
    internal int Hit(Point p)
    {
        if (!ClientRectangle.Contains(p)) return -1;
        int x = LeftCell + p.X / SizePx, y = TopCell + p.Y / SizePx;
        return x < MapGrid.Side && y < MapGrid.Side ? MapGrid.Cell(x,y) : -1;
    }
    internal static string Coordinates(int k) => F("列 {0}   行 {1}", k % MapGrid.Side + 1, k / MapGrid.Side + 1);
    private Rectangle BoundsOf(int k) => new((k % MapGrid.Side - LeftCell) * SizePx,
        (k / MapGrid.Side - TopCell) * SizePx, SizePx, SizePx);
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        var bg = Rgb(grid.Background);
        g.Clear(SystemColors.Control);
        int w = Math.Min(Width, (MapGrid.Side - LeftCell) * SizePx);
        int h = Math.Min(Height, (MapGrid.Side - TopCell) * SizePx);
        using var paper = new SolidBrush(bg);
        g.FillRectangle(paper,0,0,w,h);
        var ink = bg.GetBrightness() > .5f ? Color.Black : Color.White;
        using var pen = new Pen(Color.FromArgb(35,ink));
        for (int x=0;x<w;x+=SizePx) g.DrawLine(pen,x,0,x,h);
        for (int y=0;y<h;y+=SizePx) g.DrawLine(pen,0,y,w,y);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        for (int y=0;y<h;y+=SizePx)
        for (int x=0;x<w;x+=SizePx)
        {
            int key = Hit(new Point(x,y));
            if (grid.Lines.TryGetValue(key,out var line)) { DrawStroke(g,BoundsOf(key),line); DrawLineIcon(g,BoundsOf(key),line); }
            else if (Notes.TryGetValue(key,out var note))
            {
                var r = BoundsOf(key);
                int icon = Math.Min(24,SizePx-4);
                g.DrawIcon(SystemIcons.Information,new Rectangle(x+(SizePx-icon)/2,y+2,icon,icon));
                if (SizePx >= 44)
                    TextRenderer.DrawText(g,note.Name,Font,new Rectangle(x+1,y+icon+2,SizePx-2,SizePx-icon-3),
                        ink, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                        TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.NoPadding);
            }
        }
        g.SmoothingMode = SmoothingMode.None;
        foreach (int key in new[]{Hover,Selected})
        {
            if (key < 0) continue;
            var r = BoundsOf(key);
            using var frame = new Pen(key == Selected ? SystemColors.Highlight : Color.FromArgb(130,ink),key == Selected ? 2 : 1);
            g.DrawRectangle(frame,r.X+1,r.Y+1,r.Width-2,r.Height-2);
        }
    }
    private readonly Dictionary<string, Image?> lineIcons = new();

    /// <summary>线段设了图标时，把图标画在格子中央，盖住线段本身。</summary>
    internal void DrawLineIcon(Graphics g, Rectangle r, MapStroke s)
    {
        if (string.IsNullOrEmpty(s.Icon)) return;
        if (!lineIcons.TryGetValue(s.Icon, out var image))
        {
            image = ShellImages.FromBase64(s.Icon);
            lineIcons[s.Icon] = image;
        }
        if (image == null) return;
        int size = Math.Min(r.Width - 8, 48);
        if (size < 8) return;
        var target = new Rectangle(r.X + (r.Width - size) / 2, r.Y + (r.Height - size) / 2, size, size);
        var previous = g.InterpolationMode;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(image, target);
        g.InterpolationMode = previous;
    }

    internal static void DrawStroke(Graphics g, Rectangle r, MapStroke s)
    {
        var (x,y,u,v) = Ends[s.Shape];
        float a = r.Width / 2f, cx = r.X + a, cy = r.Y + a;
        var c = Rgb(s.Color);
        int Adjust(int n) => s.Brightness <= 100 ? n*s.Brightness/100 : n+(255-n)*(s.Brightness-100)/100;
        var color = Color.FromArgb(Adjust(c.R),Adjust(c.G),Adjust(c.B));
        float width = Math.Max(2,r.Width/12f);
        void Stroke(float multiplier,int alpha)
        {
            using var p = new Pen(Color.FromArgb(alpha,color),width*multiplier)
                { StartCap = LineCap.Round, EndCap = LineCap.Round };
            g.DrawLine(p,cx+x*a,cy+y*a,cx+u*a,cy+v*a);
        }
        if (s.Glow) { Stroke(4,25); Stroke(3,45); Stroke(2,75); }
        Stroke(1,255);
    }
}
