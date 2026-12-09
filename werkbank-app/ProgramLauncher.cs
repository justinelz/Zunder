using System.Diagnostics;

namespace ZunderWerkbank;

/// <summary>Startet Programme, hält sie im Hintergrund am Laufen und holt ihr Fenster nach vorne.</summary>
class ProgramLauncher
{
    readonly Func<AppConfig> config;
    readonly Action<string> toast;

    public ProgramLauncher(Func<AppConfig> config, Action<string> toast)
    {
        this.config = config;
        this.toast = toast;
    }

    public ProgramEntry? Find(string id) =>
        config().Programs.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));

    static Process[] Running(ProgramEntry p)
    {
        if (string.IsNullOrWhiteSpace(p.Path)) return Array.Empty<Process>();
        try { return Process.GetProcessesByName(System.IO.Path.GetFileNameWithoutExtension(p.Path)); }
        catch { return Array.Empty<Process>(); }
    }

    public static bool IsRunning(ProgramEntry p) => Running(p).Length > 0;

    public static IntPtr MainWindow(ProgramEntry p)
    {
        var pids = Running(p).Select(x => (uint)x.Id).ToHashSet();
        return pids.Count == 0 ? IntPtr.Zero : Native.TopWindowsOf(pids).FirstOrDefault();
    }

    /// <summary>Alle Fenster-Prozesse der eingetragenen Programme (für den Zurück-Knopf).</summary>
    public HashSet<uint> ProgramPids() =>
        config().Programs.SelectMany(Running).Select(x => (uint)x.Id).ToHashSet();

    public static string? Start(ProgramEntry p, bool minimized)
    {
        if (!File.Exists(p.Path)) return $"{Label(p)}: Programm nicht gefunden – Pfad in den Werkbank-Einstellungen prüfen:\n{p.Path}";
        try
        {
            Process.Start(new ProcessStartInfo(p.Path, p.Args ?? "")
            {
                UseShellExecute = true,
                WorkingDirectory = System.IO.Path.GetDirectoryName(p.Path) ?? "",
                WindowStyle = minimized ? ProcessWindowStyle.Minimized : ProcessWindowStyle.Maximized,
            });
            return null;
        }
        catch (Exception e) { return $"{Label(p)} ließ sich nicht starten: {e.Message}"; }
    }

    static string Label(ProgramEntry p) => string.IsNullOrWhiteSpace(p.Name) ? p.Id : p.Name;

    /// <summary>Knopf in Zunder angetippt: laufendes Fenster maximiert nach vorne, sonst starten.</summary>
    public async Task Activate(string id)
    {
        var p = Find(id);
        if (p == null)
        {
            toast($"„{id}“ ist in den Werkbank-Einstellungen noch nicht eingetragen (oben links 5× tippen).");
            return;
        }
        var h = MainWindow(p);
        if (h == IntPtr.Zero)
        {
            var err = Start(p, false);
            if (err != null) { toast(err); return; }
            toast($"{Label(p)} wird gestartet …");
            for (var i = 0; i < 60 && h == IntPtr.Zero; i++) { await Task.Delay(250); h = MainWindow(p); }
            if (h == IntPtr.Zero) { toast($"{Label(p)} läuft, zeigt aber (noch) kein Fenster."); return; }
        }
        Native.ForceForeground(h);
        Native.ShowWindow(h, Native.SW_MAXIMIZE);
        Native.SetForegroundWindow(h);
    }

    /// <summary>Programme mit „Im Hintergrund“ starten (minimiert), falls sie nicht laufen.</summary>
    public async Task StartBackground(Action refocus, bool quiet)
    {
        var started = new List<ProgramEntry>();
        foreach (var p in config().Programs.Where(p => p.Background && !string.IsNullOrWhiteSpace(p.Path)))
        {
            if (IsRunning(p)) continue;
            var err = Start(p, true);
            if (err != null) { if (!quiet) toast(err); continue; }
            started.Add(p);
        }
        if (started.Count == 0) return;
        // Manche Programme ignorieren „minimiert starten“ – dann holen wir den Fokus zurück und legen sie ab.
        var pending = started.ToList();
        for (var i = 0; i < 80 && pending.Count > 0; i++)
        {
            await Task.Delay(250);
            foreach (var p in pending.ToList())
            {
                var h = MainWindow(p);
                if (h == IntPtr.Zero) continue;
                if (!Native.IsIconic(h)) Native.ShowWindow(h, Native.SW_SHOWMINNOACTIVE);
                pending.Remove(p);
            }
            refocus();
        }
        refocus();
    }
}
