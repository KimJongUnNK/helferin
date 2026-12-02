using System.Text;
using System.Text.Json.Nodes;
using Helferlein.Core;

namespace Helferlein;

/// <summary>
/// <c>Helferlein.exe --selftest bericht.txt</c>: prüft auf einem echten Windows ohne Fenster, ob Programme gefunden
/// werden, der Schnellweg greift und das Dokument-Werkzeug Dateien baut. Läuft in der CI nach jedem Build.
/// </summary>
internal static class SelfTest
{
    public static int Run(string reportPath, bool launch)
    {
        var report = new StringBuilder();
        var failed = 0;
        void Ok(string m) => report.AppendLine("OK   " + m);
        void Bad(string m) { report.AppendLine("FAIL " + m); failed++; }

        var apps = WindowsApps.Shared.Reload();
        if (apps.Count >= 10) Ok($"{apps.Count} Programme gefunden");
        else Bad($"nur {apps.Count} Programme gefunden");
        foreach (var a in apps.Take(400)) report.AppendLine($"       · {a.Name} [{a.Kind}]");

        foreach (var spoken in new[] { "Editor", "Notepad", "Rechner", "Taschenrechner", "Explorer", "Einstellungen", "Task Manager", "Paint", "Eingabeaufforderung" })
        {
            var hit = WindowsApps.Shared.Find(spoken);
            if (hit is not null) Ok($"„{spoken}“ → {hit.Name} ({hit.Kind}: {hit.Target})");
            else Bad($"„{spoken}“ nicht gefunden");
        }
        if (WindowsApps.Shared.Find("xyzgibtsnicht") is null) Ok("Unsinn wird nicht geöffnet");
        else Bad("Unsinn hat ein Programm getroffen");

        foreach (var (text, expect) in new[] { ("Öffne bitte den Editor", "Editor"), ("Kannst du mir den Rechner aufmachen?", "Rechner") })
        {
            var intent = QuickIntent.Parse(text);
            var hit = intent is { Kind: QuickKind.App } ? WindowsApps.Shared.Find(intent.Target, 70) : null;
            if (hit is not null) Ok($"Schnellweg „{text}“ → {hit.Name}");
            else Bad($"Schnellweg „{text}“ → nichts (erwartet {expect})");
        }

        if (launch && WindowsApps.Shared.Find("Editor") is { } editor)
        {
            var hint = WindowsApps.Launch(editor);
            if (hint is null) Ok("Editor gestartet");
            else Bad("Editor-Start: " + hint);
            Thread.Sleep(1500);
            foreach (var p in System.Diagnostics.Process.GetProcessesByName("notepad")) { try { p.Kill(); } catch (InvalidOperationException) { } }
        }

        var platform = new WindowsPlatform(() => new Settings { DocumentsFolder = Path.Combine(Path.GetTempPath(), "helferlein-selftest") });
        if (platform.HelperWorks()) Ok("Dokument-Werkzeug (Python) startet");
        else Bad("Dokument-Werkzeug fehlt oder startet nicht");
        if (platform.DocumentsAvailable)
        {
            try
            {
                var docx = platform.CreateDocument(new JsonObject
                {
                    ["kind"] = "docx", ["title"] = "Selbsttest Brief", ["out_dir"] = Path.Combine(Path.GetTempPath(), "helferlein-selftest"),
                    ["lang"] = "de-AT", ["sections"] = new JsonArray(new JsonObject { ["heading"] = "Grüße", ["text"] = "Schöne Grüße aus Österreich\n- eins\n- zwei" }),
                });
                if (File.Exists(docx) && new FileInfo(docx).Length > 1000) Ok("Word-Dokument erstellt: " + docx);
                else Bad("Word-Dokument fehlt: " + docx);
                var xlsx = platform.CreateDocument(new JsonObject
                {
                    ["kind"] = "xlsx", ["title"] = "Selbsttest Tabelle", ["out_dir"] = Path.Combine(Path.GetTempPath(), "helferlein-selftest"),
                    ["columns"] = new JsonArray("Was", "Betrag"), ["rows"] = new JsonArray(new JsonArray("Miete", "700"), new JsonArray("Summe", "=SUM(B2:B2)")),
                });
                if (File.Exists(xlsx)) Ok("Excel-Tabelle erstellt: " + xlsx);
                else Bad("Excel-Tabelle fehlt");
            }
            catch (InvalidOperationException e) { Bad("Dokument: " + e.Message); }
        }

        report.AppendLine($"Ollama installiert: {OllamaWindows.IsInstalled}");
        report.AppendLine($"Deutsche Stimmen: {string.Join(", ", Voice.GermanVoices().Select(v => v.VoiceInfo.Name))}");
        report.AppendLine(failed == 0 ? "ALLES GRÜN" : $"{failed} FEHLER");
        File.WriteAllText(reportPath, report.ToString(), new UTF8Encoding(false));
        return failed == 0 ? 0 : 1;
    }
}
