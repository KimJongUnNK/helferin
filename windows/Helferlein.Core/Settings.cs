using System.Text.Json;
using System.Text.Json.Serialization;

namespace Helferlein.Core;

public enum AnswerLength { Short, Normal, Long }
public enum StartMode { Voice, Text }
public enum SearchEngine { Brave, DuckDuckGo, Startpage, Ecosia, Google }

/// <summary>
/// Alle Einstellungen aus %APPDATA%\Helferlein\config.json – gleiche Schlüssel wie die Mac-Version.
/// Fehlende Werte fallen auf die Standardwerte zurück; die Datei ist optional.
/// </summary>
public sealed class Settings
{
    public const string DefaultModel = "qwen2.5:0.5b";
    public const int CurrentVersion = 2;
    /// <summary>Bis v1.1 der Standard – wer ihn nie geändert hat, bekommt das schnelle Modell.</summary>
    public const string LegacyDefaultModel = "qwen2.5:7b";

    // KI
    public string Model { get; set; } = DefaultModel;
    public string OllamaHost { get; set; } = "http://127.0.0.1:11434";
    public double Temperature { get; set; } = 0.4;
    public AnswerLength AnswerLength { get; set; } = AnswerLength.Normal;

    // Stimme
    /// <summary>Exakter Stimmenname, z. B. „Microsoft Katja“. Leer = automatisch beste deutsche Stimme.</summary>
    public string VoiceName { get; set; } = "";
    /// <summary>-10 … 10 (Windows-Sprachausgabe). 0 = Tempo kommt vom Stil.</summary>
    public int SpeechRate { get; set; }
    public int VoiceVolume { get; set; } = 100;

    // Zuhören
    public double SilenceSeconds { get; set; } = 1.6;
    public double NoSpeechSeconds { get; set; } = 7;
    public int MaxReprompts { get; set; } = 1;

    // Start
    public bool GreetOnLogin { get; set; } = true;
    public StartMode StartMode { get; set; } = StartMode.Voice;
    /// <summary>Strg zweimal kurz drücken (in jedem Programm) = Helferlein springt auf und hört zu.</summary>
    public bool DoubleCtrl { get; set; } = true;
    public bool Autostart { get; set; } = true;

    // Programme & Internet
    public string Browser { get; set; } = "Brave";
    public SearchEngine SearchEngine { get; set; } = SearchEngine.Brave;

    // Dokumente
    public string DocumentsFolder { get; set; } = "";
    public string DocumentLanguage { get; set; } = "auto";
    public string DocumentFont { get; set; } = "Calibri";
    public double DocumentFontSize { get; set; } = 12;
    public bool OpenCreatedFiles { get; set; } = true;

    public int SettingsVersion { get; set; } = CurrentVersion;

    // ── Pfade ───────────────────────────────────────────────────────────

    [JsonIgnore]
    public static string SupportDir { get; set; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Helferlein");

    [JsonIgnore] public static string ConfigPath => Path.Combine(SupportDir, "config.json");

    [JsonIgnore]
    public string OutputDir => string.IsNullOrWhiteSpace(DocumentsFolder)
        ? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Helferlein")
        : DocumentsFolder;

    /// <summary>Sprache der Dokumente: gewählt, oder Deutsch mit der Region dieses PCs.</summary>
    [JsonIgnore]
    public string ResolvedDocumentLanguage
    {
        get
        {
            if (DocumentLanguage != "auto" && DocumentLanguage.Length > 0) return DocumentLanguage;
            var region = System.Globalization.RegionInfo.CurrentRegion.TwoLetterISORegionName.ToUpperInvariant();
            return new[] { "AT", "CH", "LI", "LU", "BE" }.Contains(region) ? $"de-{region}" : "de-DE";
        }
    }

    public string AnswerLengthInstruction => AnswerLength switch
    {
        AnswerLength.Short => "höchstens 1–2 kurze Sätze",
        AnswerLength.Long => "bis zu 5 Sätze, ruhig etwas genauer erklärt",
        _ => "höchstens 2–3 kurze Sätze",
    };

    public static string AnswerLengthLabel(AnswerLength a) => a switch
    {
        AnswerLength.Short => "Kurz (1–2 Sätze)",
        AnswerLength.Long => "Ausführlich (bis 5 Sätze)",
        _ => "Normal (2–3 Sätze)",
    };

    public string SearchUrl(string query)
    {
        var b = SearchEngine switch
        {
            SearchEngine.DuckDuckGo => "https://duckduckgo.com/",
            SearchEngine.Startpage => "https://www.startpage.com/do/search",
            SearchEngine.Ecosia => "https://www.ecosia.org/search",
            SearchEngine.Google => "https://www.google.com/search",
            _ => "https://search.brave.com/search",
        };
        return $"{b}?q={Uri.EscapeDataString(query)}";
    }

    // ── Laden & Speichern ───────────────────────────────────────────────

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static Settings FromJson(string json)
    {
        Settings s;
        try { s = JsonSerializer.Deserialize<Settings>(json, Json) ?? new Settings(); }
        catch (JsonException) { return new Settings(); }
        // Ohne Versionsangabe = alte Datei (Version 1)
        if (!json.Contains("\"settingsVersion\"", StringComparison.OrdinalIgnoreCase)) s.SettingsVersion = 1;
        if (s.SettingsVersion < 2)
        {
            if (s.Model == LegacyDefaultModel) s.Model = DefaultModel;
            s.SettingsVersion = CurrentVersion;
        }
        if (string.IsNullOrWhiteSpace(s.Model)) s.Model = DefaultModel;
        return s;
    }

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public static Settings Load()
    {
        try { return File.Exists(ConfigPath) ? FromJson(File.ReadAllText(ConfigPath)) : new Settings(); }
        catch (IOException) { return new Settings(); }
    }

    public void Save()
    {
        Directory.CreateDirectory(SupportDir);
        var tmp = ConfigPath + ".tmp";
        File.WriteAllText(tmp, ToJson());
        File.Move(tmp, ConfigPath, overwrite: true);
    }

    public Settings Clone() => FromJson(ToJson());
}
