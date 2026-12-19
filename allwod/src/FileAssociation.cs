using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace AllWod;

/// <summary>
/// 把 .wod 关联到当前这份程序。只写 HKEY_CURRENT_USER，不需要管理员权限，
/// 换位置运行会在下一次保存时自动改到新路径。卸载时删掉
/// HKCU\Software\Classes\.wod 与 AllWod.Work 即可恢复。
/// </summary>
internal static class FileAssociation
{
    private const string Extension = ".wod";
    private const string ProgId = "AllWod.Work";

    private static string Executable => Application.ExecutablePath;

    private static string Command => "\"" + Executable + "\" \"%1\"";

    public static bool IsCurrent()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey($@"Software\Classes\{ProgId}\shell\open\command");
            return key?.GetValue(null) as string == Command;
        }
        catch { return false; }
    }

    /// <summary>写关联；已经指向本程序时返回 false，不重复写。</summary>
    public static bool Register()
    {
        try
        {
            if (IsCurrent()) return false;
            using (var extension = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{Extension}"))
                extension.SetValue(null, ProgId);
            using (var progId = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{ProgId}"))
                progId.SetValue(null, T("all wod 工作文件"));
            using (var icon = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{ProgId}\DefaultIcon"))
                icon.SetValue(null, "\"" + Executable + "\",0");
            using (var command = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{ProgId}\shell\open\command"))
                command.SetValue(null, Command);
            NotifyShell();
            return true;
        }
        catch { return false; }
    }

    private const int SHCNE_ASSOCCHANGED = 0x08000000;
    private const uint SHCNF_IDLIST = 0x0000;

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern void SHChangeNotify(int eventId, uint flags, IntPtr item1, IntPtr item2);

    private static void NotifyShell()
    {
        try { SHChangeNotify(SHCNE_ASSOCCHANGED, SHCNF_IDLIST, IntPtr.Zero, IntPtr.Zero); }
        catch { /* 通知失败不影响关联本身 */ }
    }
}
