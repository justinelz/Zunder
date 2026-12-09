namespace ZunderWerkbank;

static class Program
{
    public static Icon AppIcon { get; private set; } = SystemIcons.Application;

    [STAThread]
    static void Main()
    {
        using var mutex = new Mutex(true, "MyFire.ZunderWerkbank", out var first);
        if (!first)
        {
            // Läuft schon → vorhandenes Fenster nach vorne holen
            var h = Native.FindWindow(null, "Zunder Werkbank");
            if (h != IntPtr.Zero) Native.ForceForeground(h);
            return;
        }

        ApplicationConfiguration.Initialize();
        try
        {
            using var s = typeof(Program).Assembly.GetManifestResourceStream("ZunderWerkbank.flamme.ico");
            if (s != null) AppIcon = new Icon(s);
        }
        catch { }

        // Taskleiste bei jedem Absturz zurückholen
        AppDomain.CurrentDomain.UnhandledException += (_, _) => Native.RestoreTaskbar();
        AppDomain.CurrentDomain.ProcessExit += (_, _) => Native.RestoreTaskbar();
        Application.ThreadException += (_, e) =>
            MessageBox.Show($"Unerwarteter Fehler:\n{e.Exception.Message}", "Zunder Werkbank", MessageBoxButtons.OK, MessageBoxIcon.Warning);

        var cfg = AppConfig.Load();
        if (cfg.Uri == null)
        {
            using var f = new SettingsForm(cfg, firstRun: true);
            if (f.ShowDialog() != DialogResult.OK) return;
            cfg = f.Result;
            cfg.Save();
            cfg.ApplyAutostart();
        }

        Application.Run(new MainForm(cfg));
    }
}
