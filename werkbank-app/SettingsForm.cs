using System.ComponentModel;
using System.Net.Http.Headers;
using System.Text.Json;

namespace ZunderWerkbank;

/// <summary>Einstellungen: Werkbank-Link, Programme (Pfad, im Hintergrund), Autostart, Taskleiste.</summary>
class SettingsForm : Form
{
    public AppConfig Result { get; private set; }
    public bool ExitRequested { get; private set; }

    readonly TextBox url;
    readonly BindingList<ProgramEntry> programs;
    readonly DataGridView grid;
    readonly CheckBox autostart, hideTaskbar;
    readonly ComboBox corner;
    readonly Label status;

    public SettingsForm(AppConfig cfg, bool firstRun)
    {
        Result = cfg.Clone();
        programs = new BindingList<ProgramEntry>(Result.Programs.Select(p => p.Clone()).ToList());

        Text = "Zunder Werkbank – Einstellungen";
        Icon = Program.AppIcon;
        Font = new Font("Segoe UI", 12);
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1100, 760);
        MinimumSize = new Size(900, 600);
        TopMost = true;

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(20), ColumnCount = 1 };
        Controls.Add(root);

        Label Lbl(string t, bool bold = false) => new()
        {
            Text = t, AutoSize = true, MaximumSize = new Size(1000, 0), Margin = new Padding(0, 10, 0, 4),
            Font = bold ? new Font("Segoe UI", 13, FontStyle.Bold) : Font,
        };

        if (firstRun)
            root.Controls.Add(Lbl("Willkommen! Einmal den Werkbank-Link aus Zunder einfügen (Team-Zeiten → Einrichtung → Kasten „Werkbank-PC“ → Link kopieren). Danach den Pfad zu RDNet wählen.", true));

        root.Controls.Add(Lbl("Werkbank-Link", true));
        url = new TextBox { Text = Result.Url, Dock = DockStyle.Top, PlaceholderText = "http://192.168.x.x:8080/werkbank.html?token=…" };
        root.Controls.Add(url);

        var loadBtn = new Button { Text = "Programme aus Zunder holen", AutoSize = true, Padding = new Padding(8, 4, 8, 4), Margin = new Padding(0, 8, 0, 0) };
        loadBtn.Click += async (_, _) => await LoadFromZunder(showErrors: true);
        root.Controls.Add(loadBtn);

        root.Controls.Add(Lbl("Programme auf diesem PC", true));
        root.Controls.Add(Lbl("Die Kennung muss zum Knopf in Zunder passen (z. B. „rdnet“). „Im Hintergrund“ = startet mit der Werkbank minimiert und läuft immer. Webseiten wie Rentman oder Zunder-Dateien trägst du in Zunder als „Webseite“ ein – die öffnen sich hier im eingebauten Browser."));

        grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AutoGenerateColumns = false,
            DataSource = programs,
            RowHeadersVisible = false,
            AllowUserToAddRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            RowTemplate = { Height = 44 },
            ColumnHeadersHeight = 40,
            BackgroundColor = SystemColors.Window,
        };
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Name", DataPropertyName = nameof(ProgramEntry.Name), Width = 140 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Kennung", DataPropertyName = nameof(ProgramEntry.Id), Width = 110 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Pfad zur .exe", DataPropertyName = nameof(ProgramEntry.Path), AutoSizeMode = DataGridViewAutoSizeColumnMode.Fill });
        grid.Columns.Add(new DataGridViewButtonColumn { HeaderText = "", Text = "Wählen …", UseColumnTextForButtonValue = true, Width = 100 });
        grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Parameter", DataPropertyName = nameof(ProgramEntry.Args), Width = 120 });
        grid.Columns.Add(new DataGridViewCheckBoxColumn { HeaderText = "Im Hintergrund", DataPropertyName = nameof(ProgramEntry.Background), Width = 130 });
        grid.Columns.Add(new DataGridViewButtonColumn { HeaderText = "", Text = "Testen", UseColumnTextForButtonValue = true, Width = 90 });
        grid.CellContentClick += GridClick;
        root.Controls.Add(grid);
        root.RowStyles.Clear();

        var rowBtns = new FlowLayoutPanel { AutoSize = true, Margin = new Padding(0, 6, 0, 0) };
        var add = new Button { Text = "+ Programm", AutoSize = true };
        add.Click += (_, _) => programs.Add(new ProgramEntry { Id = "", Name = "Neu" });
        var del = new Button { Text = "Entfernen", AutoSize = true };
        del.Click += (_, _) => { if (grid.CurrentRow?.DataBoundItem is ProgramEntry p) programs.Remove(p); };
        rowBtns.Controls.AddRange(new Control[] { add, del });
        root.Controls.Add(rowBtns);

        autostart = new CheckBox { Text = "Mit Windows starten", Checked = Result.Autostart, AutoSize = true, Margin = new Padding(0, 12, 0, 0) };
        hideTaskbar = new CheckBox { Text = "Taskleiste ausblenden (Programme laufen dann wie im Vollbild)", Checked = Result.HideTaskbar, AutoSize = true };
        root.Controls.Add(autostart);
        root.Controls.Add(hideTaskbar);

        var cornerRow = new FlowLayoutPanel { AutoSize = true };
        corner = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
        corner.Items.AddRange(new object[] { "unten links", "unten rechts", "oben links", "oben rechts" });
        corner.SelectedItem = corner.Items.Contains(Result.ButtonCorner) ? Result.ButtonCorner : "unten links";
        cornerRow.Controls.Add(new Label { Text = "„← Zunder“-Knopf über anderen Programmen:", AutoSize = true, Margin = new Padding(0, 8, 8, 0) });
        cornerRow.Controls.Add(corner);
        root.Controls.Add(cornerRow);

        root.Controls.Add(Lbl("Einstellungen öffnen: oben links 5× schnell tippen oder Strg+Alt+W."));

        status = new Label { AutoSize = true, ForeColor = Color.DarkRed, MaximumSize = new Size(1000, 0) };
        root.Controls.Add(status);

        var bottom = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft, Margin = new Padding(0, 10, 0, 0) };
        var save = new Button { Text = "Speichern", AutoSize = true, Padding = new Padding(16, 6, 16, 6), BackColor = Color.FromArgb(255, 106, 26), ForeColor = Color.White, FlatStyle = FlatStyle.Flat };
        save.Click += async (_, _) => await Save();
        var cancel = new Button { Text = firstRun ? "Abbrechen" : "Abbrechen", AutoSize = true, Padding = new Padding(16, 6, 16, 6), DialogResult = DialogResult.Cancel };
        bottom.Controls.Add(save);
        bottom.Controls.Add(cancel);
        if (!firstRun)
        {
            var exit = new Button { Text = "Werkbank beenden", AutoSize = true, Padding = new Padding(16, 6, 16, 6) };
            exit.Click += (_, _) => { ExitRequested = true; DialogResult = DialogResult.Cancel; Close(); };
            bottom.Controls.Add(exit);
        }
        root.Controls.Add(bottom);
        CancelButton = cancel;

        // Tabellenzeile soll den Platz bekommen
        for (var i = 0; i < root.Controls.Count; i++)
            root.RowStyles.Add(root.Controls[i] == grid ? new RowStyle(SizeType.Percent, 100) : new RowStyle(SizeType.AutoSize));
    }

    void GridClick(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0 || grid.Rows[e.RowIndex].DataBoundItem is not ProgramEntry p) return;
        var col = grid.Columns[e.ColumnIndex];
        if (col is not DataGridViewButtonColumn btn) return;
        grid.EndEdit();
        if (btn.Text == "Wählen …")
        {
            using var dlg = new OpenFileDialog { Filter = "Programme (*.exe)|*.exe|Alle Dateien|*.*", Title = $"Programm für „{p.Name}“ wählen" };
            try { if (File.Exists(p.Path)) dlg.InitialDirectory = System.IO.Path.GetDirectoryName(p.Path); } catch { }
            if (dlg.ShowDialog(this) == DialogResult.OK) { p.Path = dlg.FileName; grid.Refresh(); }
        }
        else
        {
            var err = ProgramLauncher.Start(p, minimized: false);
            status.ForeColor = err == null ? Color.DarkGreen : Color.DarkRed;
            status.Text = err ?? $"{p.Name} gestartet.";
        }
    }

    /// <summary>Liest die Programm-Knöpfe aus Zunder (gleicher Geräte-Schlüssel wie das Terminal).</summary>
    async Task<bool> LoadFromZunder(bool showErrors)
    {
        var tmp = new AppConfig { Url = url.Text.Trim() };
        if (tmp.Uri is not Uri u || tmp.Token is not string token)
        {
            if (showErrors) { status.ForeColor = Color.DarkRed; status.Text = "Im Link fehlt „?token=…“ – bitte den Link aus Zunder (Kasten „Werkbank-PC“) einfügen."; }
            return false;
        }
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(10) };
            using var req = new HttpRequestMessage(HttpMethod.Get, new Uri(u, "/api/werkbank/state"));
            req.Headers.Add("X-Kiosk-Token", token);
            req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            using var res = await http.SendAsync(req);
            if (!res.IsSuccessStatusCode) throw new Exception(res.StatusCode == System.Net.HttpStatusCode.Unauthorized ? "Geräte-Schlüssel ungültig" : $"Fehler {(int)res.StatusCode}");
            using var doc = JsonDocument.Parse(await res.Content.ReadAsStringAsync());
            var added = 0;
            foreach (var el in doc.RootElement.GetProperty("programs").EnumerateArray())
            {
                if (el.TryGetProperty("kind", out var k) && k.GetString() != "app") continue;
                var id = el.GetProperty("id").GetString() ?? "";
                var name = el.TryGetProperty("name", out var n) ? n.GetString() ?? id : id;
                var existing = programs.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
                if (existing != null) { existing.Name = name; continue; }
                programs.Add(new ProgramEntry { Id = id, Name = name, Background = id.Contains("rdnet", StringComparison.OrdinalIgnoreCase) });
                added++;
            }
            grid.Refresh();
            status.ForeColor = Color.DarkGreen;
            status.Text = added > 0 ? $"{added} Programm(e) aus Zunder übernommen – jetzt jeweils den Pfad wählen." : "Programme aus Zunder sind aktuell.";
            return true;
        }
        catch (Exception ex)
        {
            if (showErrors) { status.ForeColor = Color.DarkRed; status.Text = $"Zunder nicht erreichbar: {ex.Message}"; }
            return false;
        }
    }

    async Task Save()
    {
        grid.EndEdit();
        var tmp = new AppConfig { Url = url.Text.Trim() };
        if (tmp.Uri == null) { status.ForeColor = Color.DarkRed; status.Text = "Bitte einen gültigen Werkbank-Link einfügen (beginnt mit http:// oder https://)."; return; }
        if (programs.Count == 0) await LoadFromZunder(showErrors: false);
        foreach (var p in programs)
        {
            p.Id = new string((p.Id ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
            p.Path = (p.Path ?? "").Trim().Trim('"');
        }
        Result.Url = tmp.Url;
        Result.Programs = programs.Where(p => p.Id.Length > 0).ToList();
        Result.Autostart = autostart.Checked;
        Result.HideTaskbar = hideTaskbar.Checked;
        Result.ButtonCorner = corner.SelectedItem as string ?? "unten links";
        DialogResult = DialogResult.OK;
        Close();
    }
}
