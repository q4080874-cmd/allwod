using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace AllWod;

internal static class ShellImages
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct FileInfo
    {
        public IntPtr Icon;
        public int IconIndex;
        public uint Attributes;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string DisplayName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string TypeName;
    }
    [StructLayout(LayoutKind.Sequential)]
    private struct NativeSize
    {
        public int Width;
        public int Height;
    }

    private enum SIIGBF
    {
        ResizeToFit = 0x00, BiggerSizeOk = 0x01, MemoryOnly = 0x02,
        IconOnly = 0x04, ThumbnailOnly = 0x08, InCacheOnly = 0x10
    }

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IShellItemImageFactory
    {
        void GetImage(NativeSize size, SIIGBF flags, out IntPtr bitmap);
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    private static extern void SHCreateItemFromParsingName(
        [MarshalAs(UnmanagedType.LPWStr)] string path, IntPtr bindContext,
        [MarshalAs(UnmanagedType.LPStruct)] Guid interfaceId,
        [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory factory);

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr SHGetFileInfo(string path, uint attributes, ref FileInfo info, uint size, uint flags);
    [DllImport("user32.dll")] private static extern bool DestroyIcon(IntPtr icon);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr handle);
    [DllImport("uxtheme.dll", CharSet = CharSet.Unicode)]
    public static extern int SetWindowTheme(IntPtr window, string appName, string? idList);
    [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr handle, int message, IntPtr wParam, IntPtr lParam);

    public static Icon Get(bool folder, string extension = ".txt")
    {
        var info = new FileInfo();
        var result = SHGetFileInfo(folder ? "folder" : "file" + extension, folder ? 0x10u : 0x80u,
            ref info, (uint)Marshal.SizeOf<FileInfo>(), 0x100 | 0x10);
        if (result == IntPtr.Zero || info.Icon == IntPtr.Zero) return (Icon)SystemIcons.Application.Clone();
        try { return (Icon)Icon.FromHandle(info.Icon).Clone(); }
        finally { DestroyIcon(info.Icon); }
    }

    /// <summary>系统缩略图：图片和视频能拿到画面，其余退回文件图标。</summary>
    public static Bitmap? Thumbnail(string path, int size = 64)
    {
        var handle = IntPtr.Zero;
        try
        {
            SHCreateItemFromParsingName(path, IntPtr.Zero, typeof(IShellItemImageFactory).GUID, out var factory);
            factory.GetImage(new NativeSize { Width = size, Height = size },
                SIIGBF.BiggerSizeOk | SIIGBF.ThumbnailOnly, out handle);
            if (handle != IntPtr.Zero) return Image.FromHbitmap(handle);
        }
        catch { /* 拿不到缩略图就走图标 */ }
        finally { if (handle != IntPtr.Zero) DeleteObject(handle); }
        try { return Get(false, Path.GetExtension(path)).ToBitmap(); }
        catch { return null; }
    }

    public static Bitmap? FromBase64(string? data)
    {
        if (string.IsNullOrEmpty(data)) return null;
        try
        {
            using var stream = new MemoryStream(Convert.FromBase64String(data));
            using var image = Image.FromStream(stream);
            return new Bitmap(image);
        }
        catch { return null; }
    }

    /// <summary>把图片缩到不超过 size×size，存成 PNG 的 base64，作为实例图标。</summary>
    public static string? ToBase64(Image image, int size = 64)
    {
        try
        {
            var scale = Math.Min((double)size / image.Width, (double)size / image.Height);
            var width = Math.Max(1, (int)Math.Round(image.Width * Math.Min(1, scale)));
            var height = Math.Max(1, (int)Math.Round(image.Height * Math.Min(1, scale)));
            using var canvas = new Bitmap(width, height);
            using (var graphics = Graphics.FromImage(canvas))
            {
                graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(image, 0, 0, width, height);
            }
            using var buffer = new MemoryStream();
            canvas.Save(buffer, ImageFormat.Png);
            return Convert.ToBase64String(buffer.ToArray());
        }
        catch { return null; }
    }

    public static ImageList Create()
    {
        var images = new ImageList { ImageSize = new Size(32, 32), ColorDepth = ColorDepth.Depth32Bit };
        foreach (var type in WodDocument.Types.Keys)
        {
            using var icon = Get(type is "folder" or "world" or "map", type == "character" ? ".contact" : ".txt");
            images.Images.Add(type, icon.ToBitmap());
        }
        return images;
    }
    public static void SetSpacing(ListView view, int width, int height) =>
        SendMessage(view.Handle, 0x1000 + 53, IntPtr.Zero, (IntPtr)((height << 16) | (width & 0xffff)));
}
