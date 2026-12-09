using System.Text.Json;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace ZunderWerkbank;

/// <summary>Vollbild-Fenster mit Zunder. Fängt die Programm-Knöpfe (zunder-xyz://) ab und öffnet Webseiten im eingebauten Browser.</summary>
class MainForm : Form
{
    static readonly Color Bg = Color.FromArgb(20, 17, 15);
    static readonly Color Card = Color.FromArgb(34, 29, 26);
    static readonly Color Orange = Color.FromArgb(255, 106, 26);

    AppConfig cfg;
    readonly WebView2 web;
    CoreWebView2Environment? env;
    readonly ProgramLauncher launcher;
    readonly FloatButton floatBtn = new();
    readonly System.Windows.Forms.Timer watch = new() { Interval = 500 };
    readonly System.Windows.Forms.Timer toastTimer = new() { Interval = 5000 };
    readonly Label toastLbl;
    readonly NotifyIcon tray;
    readonly Dictionary<string, (Panel panel, WebView2 view)> browsers = new();
    int ticks;
    bool settingsOpen;

    const string InjectJs = """
        (function () {
          window.ZUNDER_WERKBANK_APP = true;
          // 5× schnell oben links tippen → Einstellungen der Werkbank-App
          let n = 0, t = 0;
          addEventListener('pointerdown', (e) => {
            if (e.clientX > 80 || e.clientY > 80) return;
            const now = Date.now(); n = now - t < 700 ? n + 1 : 1; t = now;
            if (n >= 5) { n = 0; window.chrome.webview.postMessage({ type: 'settings' }); }
          }, true);
          // Der Hinweis auf die .reg-Datei ist in der App überflüssig
          const hide = () => document.querySelectorAll('.toast').forEach((el) => { if (/\.reg/.test(el.textContent)) el.style.display = 'none'; });
          new MutationObserver(hide).observe(document.documentElement, { childList: true, subtree: true });
        })();
        """;

    public MainForm(AppConfig cfg)
    {
        this.cfg = cfg;
        Text = "Zunder Werkbank";
        Icon = Program.AppIcon;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.Manual;
        Bounds = Screen.PrimaryScreen!.Bounds;
        BackColor = Bg;

        web = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Bg };
        Controls.Add(web);

        toastLbl = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(900, 0),
            Padding = new Padding(20, 14, 20, 14),
            BackColor = Card,
            ForeColor = Color.White,
            Font = new Font("Segoe UI", 14),
            Visible = false,
        };
        Controls.Add(toastLbl);
        toastTimer.Tick += (_, _) => { toastLbl.Visible = false; toastTimer.Stop(); };

        launcher = new ProgramLauncher(() => this.cfg, Toast);

        floatBtn.Tapped += ShowMain;
        floatBtn.Place(cfg.ButtonCorner);

        var menu = new ContextMenuStrip();
        menu.Items.Add("Werkbank zeigen", null, (_, _) => ShowMain());
        menu.Items.Add("Einstellungen …", null, (_, _) => ShowSettings());
        menu.Items.Add("Neu laden", null, (_, _) => web.CoreWebView2?.Reload());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Werkbank beenden", null, (_, _) => Close());
        tray = new NotifyIcon { Icon = Program.AppIcon, Text = "Zunder Werkbank", Visible = true, ContextMenuStrip = menu };
        tray.DoubleClick += (_, _) => ShowMain();

        watch.Tick += (_, _) => Watch();
        Load += async (_, _) => await InitAsync();
    }

    async Task InitAsync()
    {
        try
        {
            env = await CoreWebView2Environment.CreateAsync(null, AppConfig.WebDataDir);
            await web.EnsureCoreWebView2Async(env);
        }
        catch (WebView2RuntimeNotFoundException)
        {
            MessageBox.Show("Auf diesem PC fehlt die „Microsoft Edge WebView2 Runtime“.\n\nBitte bei Microsoft „WebView2 Runtime Evergreen“ herunterladen und installieren (kostenlos), dann die Werkbank neu starten.",
                "Zunder Werkbank", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            Close();
            return;
        }

        var core = web.CoreWebView2;
        Setup(core, newWindow: OpenBrowser);
        await core.AddScriptToExecuteOnDocumentCreatedAsync(InjectJs);
        core.WebMessageReceived += (_, e) =>
        {
            try
            {
                using var doc = JsonDocument.Parse(e.WebMessageAsJson);
                if (doc.RootElement.TryGetProperty("type", out var t) && t.GetString() == "settings") BeginInvoke(ShowSettings);
            }
            catch { }
        };
        // Server mal nicht erreichbar (z. B. NAS startet noch)? Nach 15 s erneut versuchen.
        core.NavigationCompleted += async (_, e) =>
        {
            if (e.IsSuccess) return;
            Toast("Zunder ist gerade nicht erreichbar – neuer Versuch in 15 Sekunden …");
            await Task.Delay(15000);
            core.Reload();
        };
        Navigate();

        Native.RegisterHotKey(Handle, 1, 0x0001 | 0x0002 /* Alt+Strg */, (uint)Keys.W);
        ApplyTaskbar();
        watch.Start();
        await Task.Delay(1500);
        await launcher.StartBackground(RefocusIfOurs, quiet: false);
    }

    void Navigate()
    {
        if (cfg.Uri is Uri u) web.CoreWebView2.Navigate(u.ToString());
    }

    void Setup(CoreWebView2 core, Action<string> newWindow)
    {
        var s = core.Settings;
        s.AreDefaultContextMenusEnabled = false;
        s.AreDevToolsEnabled = false;
        s.IsStatusBarEnabled = false;
        s.IsZoomControlEnabled = false;
        s.IsPinchZoomEnabled = false;
        s.IsSwipeNavigationEnabled = false;

        // Programm-Knöpfe aus Zunder: zunder-rdnet://start → eigenes Programm statt Windows-Nachfrage
        core.LaunchingExternalUriScheme += (_, e) =>
        {
            e.Cancel = true;
            HandleScheme(e.Uri);
        };
        core.NavigationStarting += (_, e) => { if (IsProgramLink(e.Uri)) { e.Cancel = true; HandleScheme(e.Uri); } };
        core.FrameNavigationStarting += (_, e) => { if (IsProgramLink(e.Uri)) { e.Cancel = true; HandleScheme(e.Uri); } };
        core.NewWindowRequested += (_, e) =>
        {
            e.Handled = true;
            if (IsProgramLink(e.Uri)) HandleScheme(e.Uri);
            else newWindow(e.Uri);
        };
    }

    static bool IsProgramLink(string uri) => uri.StartsWith("zunder-", StringComparison.OrdinalIgnoreCase);

    void HandleScheme(string uri)
    {
        var i = uri.IndexOf(':');
        if (i < 0) return;
        var scheme = uri[..i];
        if (!scheme.StartsWith("zunder-", StringComparison.OrdinalIgnoreCase)) { Toast($"Dieser Link-Typ wird hier nicht geöffnet: {scheme}"); return; }
        var id = scheme["zunder-".Length..];
        BeginInvoke(async () => await launcher.Activate(id));
    }

    // ---------------- Eingebauter Browser (Rentman, Dateien …) ----------------
    async void OpenBrowser(string url)
    {
        if (env == null || !Uri.TryCreate(url, UriKind.Absolute, out var target)) return;
        if (target.Scheme != "http" && target.Scheme != "https") { Toast("Dieser Link lässt sich hier nicht öffnen."); return; }
        if (browsers.TryGetValue(url, out var open))
        {
            open.panel.Visible = true;
            open.panel.BringToFront();
            toastLbl.BringToFront();
            return;
        }

        var panel = new Panel { Dock = DockStyle.Fill, BackColor = Bg };
        var bar = new Panel { Dock = DockStyle.Top, Height = 76, BackColor = Card, Padding = new Padding(12) };
        var view = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = Color.White };

        Button Btn(string text, int width, Color bg, Action click)
        {
            var b = new Button
            {
                Text = text,
                Width = width,
                Dock = DockStyle.Left,
                FlatStyle = FlatStyle.Flat,
                BackColor = bg,
                ForeColor = Color.White,
                Font = new Font("Segoe UI", 15, FontStyle.Bold),
                Margin = new Padding(0),
            };
            b.FlatAppearance.BorderSize = 0;
            b.Click += (_, _) => click();
            return b;
        }
        var title = new Label
        {
            Dock = DockStyle.Fill,
            ForeColor = Color.FromArgb(200, 190, 180),
            Font = new Font("Segoe UI", 14),
            TextAlign = ContentAlignment.MiddleLeft,
            Padding = new Padding(16, 0, 0, 0),
            Text = target.Host,
        };
        var gap = new Panel { Dock = DockStyle.Left, Width = 12, BackColor = Card };
        // Reihenfolge rückwärts, weil Dock=Left von hinten auffüllt
        bar.Controls.Add(title);
        bar.Controls.Add(Btn("⟳", 70, Color.FromArgb(61, 52, 46), () => view.CoreWebView2?.Reload()));
        bar.Controls.Add(Btn("›", 70, Color.FromArgb(61, 52, 46), () => { if (view.CoreWebView2?.CanGoForward == true) view.CoreWebView2.GoForward(); }));
        bar.Controls.Add(Btn("‹", 70, Color.FromArgb(61, 52, 46), () => { if (view.CoreWebView2?.CanGoBack == true) view.CoreWebView2.GoBack(); }));
        bar.Controls.Add(gap);
        bar.Controls.Add(Btn("← Werkbank", 220, Orange, () => panel.Visible = false));

        panel.Controls.Add(bar);
        panel.Controls.Add(view);
        view.BringToFront();
        Controls.Add(panel);
        panel.BringToFront();
        toastLbl.BringToFront();
        browsers[url] = (panel, view);

        await view.EnsureCoreWebView2Async(env);
        Setup(view.CoreWebView2, newWindow: u => view.CoreWebView2.Navigate(u));
        view.CoreWebView2.DocumentTitleChanged += (_, _) => title.Text = view.CoreWebView2.DocumentTitle;
        view.CoreWebView2.Navigate(url);
    }

    // ---------------- Fenster, Zurück-Knopf, Taskleiste ----------------
    bool OursInFront()
    {
        var fg = Native.GetForegroundWindow();
        return fg == IntPtr.Zero || Native.PidOf(fg) == (uint)Environment.ProcessId;
    }

    void RefocusIfOurs()
    {
        // Nur zurückholen, wenn niemand gerade bewusst ein anderes Programm vorne hat
        var fg = Native.GetForegroundWindow();
        if (fg == IntPtr.Zero || launcher.ProgramPids().Contains(Native.PidOf(fg)) || Native.PidOf(fg) == (uint)Environment.ProcessId)
            Native.ForceForeground(Handle);
    }

    void ShowMain()
    {
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Bounds = Screen.PrimaryScreen!.Bounds;
        Show();
        Native.ForceForeground(Handle);
        Activate();
        floatBtn.Hide();
    }

    void Watch()
    {
        ticks++;
        var fg = Native.GetForegroundWindow();
        var cls = fg == IntPtr.Zero ? "" : Native.ClassOf(fg);
        var showBtn = !settingsOpen && !OursInFront() && cls is not ("Progman" or "WorkerW" or "Shell_TrayWnd");
        if (showBtn && !floatBtn.Visible) { floatBtn.Show(); floatBtn.TopMost = true; }
        else if (!showBtn && floatBtn.Visible) floatBtn.Hide();

        if (ticks % 4 == 0) ApplyTaskbar();
        // Alle 30 s: abgestürzte Hintergrund-Programme wieder starten (minimiert, ohne Fokus zu klauen)
        if (ticks % 60 == 0) _ = launcher.StartBackground(RefocusIfOurs, quiet: true);
    }

    void ApplyTaskbar()
    {
        if (cfg.HideTaskbar) Native.HideTaskbar(Screen.PrimaryScreen!.Bounds);
        else Native.RestoreTaskbar();
    }

    void Toast(string text)
    {
        if (InvokeRequired) { BeginInvoke(() => Toast(text)); return; }
        toastLbl.Text = text;
        toastLbl.Location = new Point((ClientSize.Width - toastLbl.PreferredSize.Width) / 2, ClientSize.Height - toastLbl.PreferredSize.Height - 40);
        toastLbl.Visible = true;
        toastLbl.BringToFront();
        toastTimer.Stop();
        toastTimer.Start();
    }

    void ShowSettings()
    {
        if (settingsOpen) return;
        settingsOpen = true;
        floatBtn.Hide();
        Native.RestoreTaskbar(); // Damit Dateiauswahl & Co. normal funktionieren
        try
        {
            using var f = new SettingsForm(cfg, firstRun: false);
            var res = f.ShowDialog(this);
            if (f.ExitRequested) { Close(); return; }
            if (res != DialogResult.OK) return;
            var urlChanged = f.Result.Url != cfg.Url;
            cfg = f.Result;
            cfg.Save();
            cfg.ApplyAutostart();
            floatBtn.Place(cfg.ButtonCorner);
            if (urlChanged) Navigate();
            _ = launcher.StartBackground(RefocusIfOurs, quiet: false);
        }
        finally
        {
            settingsOpen = false;
            ApplyTaskbar();
            ShowMain();
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x0312 /* WM_HOTKEY */ && m.WParam == 1) { ShowMain(); ShowSettings(); return; }
        base.WndProc(ref m);
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        watch.Stop();
        Native.UnregisterHotKey(Handle, 1);
        Native.RestoreTaskbar();
        tray.Visible = false;
        tray.Dispose();
        floatBtn.Close();
        base.OnFormClosing(e);
    }
}
