using System.Text.Json;
using System.Text.Json.Serialization;

namespace Helferlein.Core;

/// <summary>Wie ein Programm gestartet wird.</summary>
public enum LaunchKind
{
    /// <summary>Startmenü-Verknüpfung (.lnk) oder .exe – per ShellExecute.</summary>
    Path,
    /// <summary>Eintrag aus „Alle Apps“ (auch Store-Apps): explorer.exe shell:AppsFolder\&lt;AppID&gt;.</summary>
    AppsFolder,
    /// <summary>URI wie ms-settings:.</summary>
    Uri,
}

public sealed record AppEntry(string Name, LaunchKind Kind, string Target)
{
    /// <summary>Weitere Namen, unter denen die App gefunden wird (z. B. Datei- oder Exe-Name).</summary>
    public List<string> Aliases { get; init; } = [];

    [JsonIgnore]
    public IEnumerable<string> AllNames => new[] { Name }.Concat(Aliases);
}

/// <summary>Zuordnung gesprochener Name → App, mit Spitznamen für deutsche und englische Windows-Versionen.</summary>
public static class AppCatalog
{
    public static readonly IReadOnlyDictionary<string, string[]> Aliases = new Dictionary<string, string[]>
    {
        ["taschenrechner"] = ["Rechner", "Calculator"], ["rechner"] = ["Rechner", "Calculator"],
        ["einstellungen"] = ["Einstellungen", "Settings"], ["systemeinstellungen"] = ["Einstellungen", "Settings"],
        ["systemsteuerung"] = ["Systemsteuerung", "Control Panel"],
        ["editor"] = ["Editor", "Notepad"], ["notepad"] = ["Editor", "Notepad"], ["texteditor"] = ["Editor", "Notepad"],
        ["explorer"] = ["Datei-Explorer", "File Explorer", "Explorer"], ["dateiexplorer"] = ["Datei-Explorer", "File Explorer", "Explorer"],
        ["finder"] = ["Datei-Explorer", "File Explorer", "Explorer"], ["dateien"] = ["Datei-Explorer", "File Explorer", "Explorer"],
        ["dateimanager"] = ["Datei-Explorer", "File Explorer", "Explorer"], ["arbeitsplatz"] = ["Datei-Explorer", "File Explorer", "Explorer"],
        ["taskmanager"] = ["Task-Manager", "Task Manager"], ["aktivitatsanzeige"] = ["Task-Manager", "Task Manager"],
        ["terminal"] = ["Terminal", "Windows Terminal", "Eingabeaufforderung", "Command Prompt"],
        ["konsole"] = ["Terminal", "Windows Terminal", "Eingabeaufforderung", "Command Prompt"],
        ["kommandozeile"] = ["Eingabeaufforderung", "Command Prompt", "Terminal"],
        ["cmd"] = ["Eingabeaufforderung", "Command Prompt", "Terminal"],
        ["eingabeaufforderung"] = ["Eingabeaufforderung", "Command Prompt"],
        ["powershell"] = ["Windows PowerShell", "PowerShell"],
        ["kalender"] = ["Kalender", "Calendar", "Outlook", "Outlook (new)"],
        ["mail"] = ["Mail", "Outlook", "Outlook (new)"], ["email"] = ["Mail", "Outlook", "Outlook (new)"],
        ["fotos"] = ["Fotos", "Photos"], ["kamera"] = ["Kamera", "Camera"],
        ["uhr"] = ["Uhr", "Clock", "Alarm & Uhr", "Alarms & Clock"], ["wecker"] = ["Uhr", "Clock", "Alarm & Uhr", "Alarms & Clock"],
        ["wetter"] = ["Wetter", "Weather", "MSN Wetter", "MSN Weather"],
        ["bildschirmfoto"] = ["Snipping Tool", "Ausschneide-Tool"], ["screenshot"] = ["Snipping Tool", "Ausschneide-Tool"],
        ["store"] = ["Microsoft Store"], ["appstore"] = ["Microsoft Store"],
        ["edge"] = ["Microsoft Edge"], ["chrome"] = ["Google Chrome"], ["firefox"] = ["Firefox", "Mozilla Firefox"],
        ["vscode"] = ["Visual Studio Code"], ["code"] = ["Visual Studio Code"],
        ["word"] = ["Word", "Microsoft Word", "WordCraft"], ["excel"] = ["Excel", "Microsoft Excel", "GridCraft"],
        ["powerpoint"] = ["PowerPoint", "Microsoft PowerPoint", "DeckCraft"],
        ["outlook"] = ["Outlook", "Microsoft Outlook", "Outlook (new)"], ["teams"] = ["Microsoft Teams", "Teams"],
        ["acrobat"] = ["Adobe Acrobat", "Adobe Acrobat Reader", "Adobe Acrobat Reader DC"],
        ["pdfacrobat"] = ["Adobe Acrobat", "Adobe Acrobat Reader", "Adobe Acrobat Reader DC"],
        ["zoom"] = ["Zoom", "Zoom Workplace"], ["notizen"] = ["OneNote", "Kurznotizen", "Sticky Notes", "Notizen"],
        ["paint"] = ["Paint"], ["karten"] = ["Karten", "Maps"],
    };

    /// <summary>Verknüpfungen, die keine Programme zum Öffnen sind.</summary>
    public static bool IsNoise(string name) =>
        System.Text.RegularExpressions.Regex.IsMatch(name,
            @"\b(uninstall|deinstall|deinstallieren|entfernen|readme|liesmich|release notes|documentation|dokumentation|handbuch|manual|license|lizenz|website|web site|support|help|hilfe)\b",
            System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

    /// <summary>Beste App zu einem gesprochenen Namen.</summary>
    public static AppEntry? Match(string spoken, IReadOnlyList<AppEntry> apps, int minScore = AppMatcher.MinScore)
    {
        var key = AppMatcher.Normalize(spoken);
        if (key.Length == 0) return null;
        // 1. Bekannter Spitzname → exakter App-Name
        if (Aliases.TryGetValue(key, out var targets))
            foreach (var t in targets)
            {
                var nt = AppMatcher.Normalize(t);
                var hit = apps.FirstOrDefault(a => a.AllNames.Any(n => AppMatcher.Normalize(n) == nt));
                if (hit is not null) return hit;
            }
        // 2. Unscharf über alle Namen jeder App
        var flat = new List<(int Entry, string Name)>();
        for (var i = 0; i < apps.Count; i++)
            foreach (var n in apps[i].AllNames) flat.Add((i, n));
        var best = AppMatcher.BestIndex(spoken, flat.Select(f => f.Name).ToList(), minScore);
        return best is { } b ? apps[flat[b.Index].Entry] : null;
    }

    /// <summary>Doppelte Namen zusammenführen: der erste Eintrag gewinnt (Reihenfolge = Priorität der Quelle).</summary>
    public static List<AppEntry> Merge(IEnumerable<AppEntry> entries)
    {
        var seen = new HashSet<string>();
        var result = new List<AppEntry>();
        foreach (var e in entries)
        {
            if (string.IsNullOrWhiteSpace(e.Name) || IsNoise(e.Name)) continue;
            if (seen.Add(AppMatcher.Normalize(e.Name))) result.Add(e);
        }
        return result;
    }

    /// <summary>Ausgabe von <c>Get-StartApps | ConvertTo-Json</c> lesen (ein Objekt oder eine Liste).</summary>
    public static List<AppEntry> ParseStartApps(string json)
    {
        var result = new List<AppEntry>();
        if (string.IsNullOrWhiteSpace(json)) return result;
        using var doc = JsonDocument.Parse(json);
        var items = doc.RootElement.ValueKind == JsonValueKind.Array
            ? doc.RootElement.EnumerateArray().ToList()
            : [doc.RootElement];
        foreach (var it in items)
        {
            if (it.ValueKind != JsonValueKind.Object) continue;
            var name = it.TryGetProperty("Name", out var n) ? n.GetString() : null;
            var id = it.TryGetProperty("AppID", out var a) ? a.GetString() : null;
            if (!string.IsNullOrWhiteSpace(name) && !string.IsNullOrWhiteSpace(id))
                result.Add(new AppEntry(name.Trim(), LaunchKind.AppsFolder, id.Trim()));
        }
        return result;
    }

    private static readonly JsonSerializerOptions CacheJson = new() { WriteIndented = false, Converters = { new JsonStringEnumConverter() } };

    public static string Serialize(List<AppEntry> apps) => JsonSerializer.Serialize(apps, CacheJson);

    public static List<AppEntry> Deserialize(string json)
    {
        try { return JsonSerializer.Deserialize<List<AppEntry>>(json, CacheJson) ?? []; }
        catch (JsonException) { return []; }
    }
}
