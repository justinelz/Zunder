using System.Runtime.InteropServices;

namespace ZunderWerkbank;

/// <summary>Windows-Funktionen für Fensterwechsel und Taskleiste.</summary>
static class Native
{
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string? cls, string? title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string? cls, string? title);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, System.Text.StringBuilder sb, int max);
    public delegate bool EnumWindowsProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc cb, IntPtr l);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr h, uint cmd);
    [DllImport("user32.dll")] static extern int GetWindowTextLength(IntPtr h);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll", SetLastError = true)] static extern bool SystemParametersInfo(uint action, uint param, ref RECT r, uint winIni);
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);

    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }

    public const int SW_HIDE = 0, SW_MAXIMIZE = 3, SW_SHOW = 5, SW_SHOWMINNOACTIVE = 7, SW_RESTORE = 9;
    const uint SPI_GETWORKAREA = 0x30, SPI_SETWORKAREA = 0x2F, SPIF_SENDCHANGE = 0x2;

    public static uint PidOf(IntPtr h) { GetWindowThreadProcessId(h, out var pid); return pid; }

    public static string ClassOf(IntPtr h)
    {
        var sb = new System.Text.StringBuilder(128);
        GetClassName(h, sb, sb.Capacity);
        return sb.ToString();
    }

    /// <summary>Holt ein Fenster nach vorne – auch wenn Windows das sonst verhindern würde.</summary>
    public static void ForceForeground(IntPtr h)
    {
        if (h == IntPtr.Zero) return;
        if (IsIconic(h)) ShowWindow(h, SW_RESTORE);
        // Kurz „Alt“ antippen: Danach erlaubt Windows den Fensterwechsel aus einem Hintergrund-Programm.
        keybd_event(0x12, 0, 0, UIntPtr.Zero);
        keybd_event(0x12, 0, 2, UIntPtr.Zero);
        SetForegroundWindow(h);
    }

    /// <summary>Sichtbare Hauptfenster der angegebenen Prozesse, größtes zuerst.</summary>
    public static List<IntPtr> TopWindowsOf(HashSet<uint> pids)
    {
        var found = new List<(IntPtr h, long area)>();
        EnumWindows((h, _) =>
        {
            if (!pids.Contains(PidOf(h))) return true;
            if (!IsWindowVisible(h) || GetWindow(h, 4 /* GW_OWNER */) != IntPtr.Zero || GetWindowTextLength(h) == 0) return true;
            GetWindowRect(h, out var r);
            found.Add((h, (long)(r.Right - r.Left) * (r.Bottom - r.Top)));
            return true;
        }, IntPtr.Zero);
        return found.OrderByDescending(x => x.area).Select(x => x.h).ToList();
    }

    // ---------------- Taskleiste ----------------
    static RECT? savedWorkArea;
    public static bool TaskbarHidden { get; private set; }

    static IEnumerable<IntPtr> TaskbarWindows()
    {
        var main = FindWindow("Shell_TrayWnd", null);
        if (main != IntPtr.Zero) yield return main;
        var h = IntPtr.Zero;
        while ((h = FindWindowEx(IntPtr.Zero, h, "Shell_SecondaryTrayWnd", null)) != IntPtr.Zero) yield return h;
    }

    /// <summary>Taskleiste weg und Arbeitsbereich auf den ganzen Bildschirm – maximierte Programme wirken dann wie Vollbild.</summary>
    public static void HideTaskbar(Rectangle screen)
    {
        if (!TaskbarHidden)
        {
            var cur = new RECT();
            if (SystemParametersInfo(SPI_GETWORKAREA, 0, ref cur, 0)) savedWorkArea = cur;
        }
        foreach (var h in TaskbarWindows()) if (IsWindowVisible(h)) ShowWindow(h, SW_HIDE);
        var full = new RECT { Left = screen.Left, Top = screen.Top, Right = screen.Right, Bottom = screen.Bottom };
        var now = new RECT();
        SystemParametersInfo(SPI_GETWORKAREA, 0, ref now, 0);
        if (now.Bottom != full.Bottom || now.Right != full.Right || now.Top != full.Top || now.Left != full.Left)
            SystemParametersInfo(SPI_SETWORKAREA, 0, ref full, SPIF_SENDCHANGE);
        TaskbarHidden = true;
    }

    public static void RestoreTaskbar()
    {
        if (!TaskbarHidden) return;
        foreach (var h in TaskbarWindows()) ShowWindow(h, SW_SHOW);
        if (savedWorkArea is RECT r) SystemParametersInfo(SPI_SETWORKAREA, 0, ref r, SPIF_SENDCHANGE);
        TaskbarHidden = false;
    }
}
