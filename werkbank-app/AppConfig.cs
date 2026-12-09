using System.Text.Json;
using Microsoft.Win32;

namespace ZunderWerkbank;

public class ProgramEntry
{
    /// <summary>Kennung wie in Zunder (Knopf ruft zunder-&lt;Id&gt;:// auf), z. B. „rdnet“.</summary>
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Path { get; set; } = "";
    public string Args { get; set; } = "";
    /// <summary>Beim Start der Werkbank schon minimiert starten und laufen lassen.</summary>
    public bool Background { get; set; }

    public ProgramEntry Clone() => (ProgramEntry)MemberwiseClone();
}

public class AppConfig
{
    public string Url { get; set; } = "";
    public List<ProgramEntry> Programs { get; set; } = new();
    public bool Autostart { get; set; } = true;
    public bool HideTaskbar { get; set; } = true;
    public string ButtonCorner { get; set; } = "unten links";

    public static string Dir => System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "ZunderWerkbank");
    public static string WebDataDir => System.IO.Path.Combine(Dir, "WebView");
    static string FilePath => System.IO.Path.Combine(Dir, "config.json");
    static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public static AppConfig Load()
    {
        try
        {
            if (File.Exists(FilePath)) return JsonSerializer.Deserialize<AppConfig>(File.ReadAllText(FilePath)) ?? new AppConfig();
        }
        catch { /* kaputte Datei → mit Standardwerten weiter */ }
        return new AppConfig();
    }

    public void Save()
    {
        Directory.CreateDirectory(Dir);
        File.WriteAllText(FilePath, JsonSerializer.Serialize(this, Json));
    }

    public AppConfig Clone()
    {
        var c = (AppConfig)MemberwiseClone();
        c.Programs = Programs.Select(p => p.Clone()).ToList();
        return c;
    }

    public Uri? Uri => System.Uri.TryCreate(Url.Trim(), UriKind.Absolute, out var u) && (u.Scheme == "http" || u.Scheme == "https") ? u : null;

    /// <summary>Geräte-Schlüssel aus dem Werkbank-Link (…/werkbank.html?token=…).</summary>
    public string? Token
    {
        get
        {
            var q = Uri?.Query.TrimStart('?') ?? "";
            foreach (var part in q.Split('&', StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split('=', 2);
                if (kv[0] == "token" && kv.Length == 2) return System.Uri.UnescapeDataString(kv[1]);
            }
            return null;
        }
    }

    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    /// <summary>Trägt die Werkbank in den Windows-Autostart ein (nur dieser Benutzer) oder entfernt sie.</summary>
    public void ApplyAutostart()
    {
        try
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (Autostart) key.SetValue("ZunderWerkbank", $"\"{Environment.ProcessPath}\"");
            else key.DeleteValue("ZunderWerkbank", false);
        }
        catch { }
    }
}
