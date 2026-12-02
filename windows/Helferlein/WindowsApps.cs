using System.Diagnostics;
using Helferlein.Core;
using Microsoft.Win32;

namespace Helferlein;

/// <summary>
/// Alle Programme auf diesem PC: Startmenü (auch Store-Apps über „Alle Apps“), App Paths aus der Registry und die
/// eingebauten Windows-Werkzeuge. Hält eine Liste im Speicher und als Datei, damit „Öffne Spotify“ sofort geht.
/// </summary>
public sealed class WindowsApps
{
    public static WindowsApps Shared { get; } = new();

    private readonly object _lock = new();
    private List<AppEntry> _apps = [];
    private DateTime _loadedAt = DateTime.MinValue;
    private Task? _refreshing;

    private static string CachePath => Path.Combine(Settings.SupportDir, "apps-cache.json");

    public int Count { get { lock (_lock) return _apps.Count; } }

    public IReadOnlyList<AppEntry> All { get { lock (_lock) return _apps.ToList(); } }

    /// <summary>Beim Start: sofort die gespeicherte Liste laden, im Hintergrund frisch einlesen.</summary>
    public void Start()
    {
        try
        {
            if (File.Exists(CachePath))
            {
                var cached = AppCatalog.Deserialize(File.ReadAllText(CachePath));
                lock (_lock) _apps = cached;
            }
        }
        catch (IOException) { }
        RefreshInBackground();
    }

    public Task RefreshInBackground()
    {
        lock (_lock)
        {
            if (_refreshing is { IsCompleted: false }) return _refreshing;
            _refreshing = Task.Run(Reload);
            return _refreshing;
        }
    }

    /// <summary>Programme neu einlesen. Startmenü-Verknüpfungen zuerst (schnell), dann „Alle Apps“ (inkl. Store).</summary>
    public List<AppEntry> Reload()
    {
        var entries = new List<AppEntry>();
        entries.AddRange(StartMenuShortcuts());
        entries.AddRange(StartApps());
        entries.AddRange(BuiltIns());
        var merged = AppCatalog.Merge(entries);
        AddAppPaths(merged);
        lock (_lock)
        {
            _apps = merged;
            _loadedAt = DateTime.UtcNow;
        }
        try
        {
            Directory.CreateDirectory(Settings.SupportDir);
            File.WriteAllText(CachePath, AppCatalog.Serialize(merged));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return merged;
    }

    public AppEntry? Find(string spoken, int minScore = AppMatcher.MinScore)
    {
        List<AppEntry> apps;
        DateTime loaded;
        lock (_lock) { apps = _apps; loaded = _loadedAt; }
        if (apps.Count == 0) apps = Reload();
        var hit = AppCatalog.Match(spoken, apps, minScore);
        if (hit is not null) return hit;
        // Nichts gefunden – vielleicht wurde gerade etwas installiert: einmal frisch einlesen (höchstens alle 30 s)
        if (DateTime.UtcNow - loaded < TimeSpan.FromSeconds(30)) return null;
        return AppCatalog.Match(spoken, Reload(), minScore);
    }

    /// <summary>Startet ein Programm. null = gestartet, sonst ein Hinweis für die Person.</summary>
    public static string? Launch(AppEntry app, string? arguments = null)
    {
        try
        {
            switch (app.Kind)
            {
                case LaunchKind.AppsFolder:
                    Process.Start(new ProcessStartInfo("explorer.exe", $"shell:AppsFolder\\{app.Target}") { UseShellExecute = true });
                    break;
                default:
                    var psi = new ProcessStartInfo(app.Target) { UseShellExecute = true };
                    if (arguments is not null) psi.Arguments = arguments;
                    Process.Start(psi);
                    break;
            }
            return null;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            return $"{app.Name} ließ sich nicht starten ({e.Message}).";
        }
    }

    // ── Quellen ─────────────────────────────────────────────────────────

    private static IEnumerable<AppEntry> StartMenuShortcuts()
    {
        var roots = new[]
        {
            Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
            Environment.GetFolderPath(Environment.SpecialFolder.Desktop),
            Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
        };
        foreach (var root in roots.Where(r => r.Length > 0 && Directory.Exists(r)))
        {
            IEnumerable<string> files;
            try
            {
                files = Directory.EnumerateFiles(root, "*.*", new EnumerationOptions
                {
                    RecurseSubdirectories = true, IgnoreInaccessible = true, MaxRecursionDepth = 4,
                });
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }
            foreach (var f in files)
            {
                var ext = Path.GetExtension(f).ToLowerInvariant();
                if (ext is not (".lnk" or ".url" or ".appref-ms")) continue;
                var name = Path.GetFileNameWithoutExtension(f);
                yield return new AppEntry(name, LaunchKind.Path, f);
            }
        }
    }

    /// <summary>„Alle Apps“ inkl. Store-Apps (Rechner, Fotos, WhatsApp, Spotify aus dem Store …) über Get-StartApps.</summary>
    private static List<AppEntry> StartApps()
    {
        try
        {
            var psi = new ProcessStartInfo("powershell.exe",
                "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"[Console]::OutputEncoding=[Text.Encoding]::UTF8; Get-StartApps | Select-Object Name,AppID | ConvertTo-Json -Compress\"")
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = System.Text.Encoding.UTF8,
            };
            using var p = Process.Start(psi);
            if (p is null) return [];
            var output = p.StandardOutput.ReadToEndAsync();
            if (!p.WaitForExit(15000)) { try { p.Kill(); } catch (InvalidOperationException) { } return []; }
            return AppCatalog.ParseStartApps(output.Result);
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or System.Text.Json.JsonException or InvalidOperationException)
        {
            return [];
        }
    }

    /// <summary>Eingebaute Windows-Werkzeuge, falls sie im Startmenü fehlen.</summary>
    private static IEnumerable<AppEntry> BuiltIns() =>
    [
        new("Datei-Explorer", LaunchKind.Path, "explorer.exe") { Aliases = ["File Explorer", "Explorer"] },
        new("Einstellungen", LaunchKind.Uri, "ms-settings:") { Aliases = ["Settings"] },
        new("Editor", LaunchKind.Path, "notepad.exe") { Aliases = ["Notepad"] },
        new("Rechner", LaunchKind.Path, "calc.exe") { Aliases = ["Calculator"] },
        new("Task-Manager", LaunchKind.Path, "taskmgr.exe") { Aliases = ["Task Manager"] },
        new("Systemsteuerung", LaunchKind.Path, "control.exe") { Aliases = ["Control Panel"] },
        new("Eingabeaufforderung", LaunchKind.Path, "cmd.exe") { Aliases = ["Command Prompt"] },
        new("Paint", LaunchKind.Path, "mspaint.exe"),
        new("Snipping Tool", LaunchKind.Uri, "ms-screenclip:") { Aliases = ["Ausschneide-Tool"] },
    ];

    /// <summary>
    /// App Paths (Registry): chrome.exe, winword.exe, excel.exe … Bekannte Apps bekommen den Exe-Namen als
    /// zusätzlichen Suchnamen, unbekannte werden mit ihrer Produktbeschreibung aufgenommen.
    /// </summary>
    private static void AddAppPaths(List<AppEntry> apps)
    {
        foreach (var hive in new[] { Registry.CurrentUser, Registry.LocalMachine })
        {
            using var key = hive.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\App Paths");
            if (key is null) continue;
            foreach (var sub in key.GetSubKeyNames())
            {
                using var k = key.OpenSubKey(sub);
                var exe = (k?.GetValue(null) as string)?.Trim('"');
                if (string.IsNullOrWhiteSpace(exe) || !File.Exists(exe)) continue;
                var exeName = Path.GetFileNameWithoutExtension(sub);
                string? description = null;
                try
                {
                    var info = FileVersionInfo.GetVersionInfo(exe);
                    description = string.IsNullOrWhiteSpace(info.FileDescription) ? info.ProductName : info.FileDescription;
                }
                catch (FileNotFoundException) { }
                var name = string.IsNullOrWhiteSpace(description) ? exeName : description.Trim();
                if (AppCatalog.IsNoise(name)) continue;
                var existing = apps.FirstOrDefault(a => AppMatcher.Normalize(a.Name) == AppMatcher.Normalize(name));
                if (existing is not null)
                {
                    if (!existing.Aliases.Contains(exeName, StringComparer.OrdinalIgnoreCase)) existing.Aliases.Add(exeName);
                }
                else
                {
                    apps.Add(new AppEntry(name, LaunchKind.Path, exe) { Aliases = [exeName] });
                }
            }
        }
    }
}
