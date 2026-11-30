using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;
using Helferlein.Core;

namespace Helferlein;

/// <summary>Was Helferlein auf Windows tun darf: Programme und Dateien öffnen, Browser, Dokumente bauen.</summary>
public sealed class WindowsPlatform(Func<Settings> settings) : IPlatform
{
    public static string AppDir => AppContext.BaseDirectory;
    public static string PythonPath => Path.Combine(AppDir, "python", "python.exe");
    public static string HelperPath => Path.Combine(AppDir, "craftdocs.py");

    public AppEntry? FindApp(string spoken, int minScore)
    {
        // „Browser“ / „Internet“ = der eingestellte Browser
        var key = AppMatcher.Normalize(spoken);
        if (key is "browser" or "internet" or "webbrowser")
            return BrowserApp() ?? WindowsApps.Shared.Find("Microsoft Edge");
        return WindowsApps.Shared.Find(spoken, minScore);
    }

    public string? Launch(AppEntry app) => WindowsApps.Launch(app);

    private AppEntry? BrowserApp()
    {
        var b = settings().Browser;
        return string.IsNullOrWhiteSpace(b) || b.Equals("Standard", StringComparison.OrdinalIgnoreCase)
            ? null
            : WindowsApps.Shared.Find(b, 75);
    }

    /// <summary>Im gewählten Browser öffnen (Brave), sonst im Standardbrowser.</summary>
    public void OpenUrl(string url)
    {
        if (BrowserApp() is { Kind: LaunchKind.Path } browser && WindowsApps.Launch(browser, url) is null) return;
        Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
    }

    public string? OpenFile(string path)
    {
        Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        return FriendlyAppName(Path.GetExtension(path));
    }

    public string? FindFile(string query)
    {
        string Folder(Environment.SpecialFolder f) => Environment.GetFolderPath(f);
        var home = Folder(Environment.SpecialFolder.UserProfile);
        var roots = new List<string>
        {
            settings().OutputDir,
            Folder(Environment.SpecialFolder.MyDocuments),
            Folder(Environment.SpecialFolder.Desktop),
            Path.Combine(home, "Downloads"),
            Folder(Environment.SpecialFolder.MyPictures),
            Folder(Environment.SpecialFolder.MyVideos),
            Folder(Environment.SpecialFolder.MyMusic),
        };
        if (Environment.GetEnvironmentVariable("OneDrive") is { Length: > 0 } od) roots.Add(od);
        return FileFinder.Find(query, roots.Where(r => r.Length > 0).ToList());
    }

    public bool DocumentsAvailable => File.Exists(PythonPath) && File.Exists(HelperPath);

    /// <summary>craftdocs.py mit eingebautem Python: JSON rein, Pfad der fertigen Datei raus.</summary>
    public string CreateDocument(JsonObject request)
    {
        if (!DocumentsAvailable) throw new InvalidOperationException("Das Dokument-Werkzeug fehlt. Bitte Helferlein neu herunterladen.");
        var psi = new ProcessStartInfo(PythonPath, $"-I -B \"{HelperPath}\"")
        {
            UseShellExecute = false, CreateNoWindow = true,
            RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
            StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
            StandardInputEncoding = new UTF8Encoding(false),
        };
        psi.Environment["PYTHONUTF8"] = "1";
        psi.Environment["PYTHONIOENCODING"] = "utf-8";
        psi.Environment["PYTHONDONTWRITEBYTECODE"] = "1";
        using var p = Process.Start(psi) ?? throw new InvalidOperationException("Python startet nicht.");
        p.StandardInput.Write(request.ToJsonString());
        p.StandardInput.Close();
        var output = p.StandardOutput.ReadToEndAsync();
        var errors = p.StandardError.ReadToEndAsync();
        if (!p.WaitForExit(60000)) { p.Kill(); throw new InvalidOperationException("Dokument-Werkzeug antwortet nicht."); }
        if (p.ExitCode != 0) throw new InvalidOperationException("Dokument-Werkzeug: " + errors.Result.Trim());
        return output.Result.Trim();
    }

    public bool HelperWorks()
    {
        if (!DocumentsAvailable) return false;
        try
        {
            using var p = Process.Start(new ProcessStartInfo(PythonPath, "-I -B -c \"import docx, pptx, reportlab, openpyxl\"")
            {
                UseShellExecute = false, CreateNoWindow = true,
            });
            return p is not null && p.WaitForExit(30000) && p.ExitCode == 0;
        }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    // ── Name des Programms, das eine Dateiendung öffnet („Word“, „Excel“) ─────

    [DllImport("shlwapi.dll", CharSet = CharSet.Unicode)]
    private static extern uint AssocQueryString(uint flags, uint str, string pszAssoc, string? pszExtra,
        [Out] StringBuilder? pszOut, ref uint pcchOut);

    public static string? FriendlyAppName(string extension)
    {
        const uint friendlyAppName = 4; // ASSOCSTR_FRIENDLYAPPNAME
        try
        {
            uint size = 0;
            AssocQueryString(0, friendlyAppName, extension, null, null, ref size);
            if (size == 0) return null;
            var sb = new StringBuilder((int)size);
            AssocQueryString(0, friendlyAppName, extension, null, sb, ref size);
            var name = sb.ToString().Trim();
            return name.Length == 0 ? null : name;
        }
        catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { return null; }
    }
}
