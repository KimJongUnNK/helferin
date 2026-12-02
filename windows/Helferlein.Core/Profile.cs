using System.Text.Json;
using System.Text.Json.Serialization;

namespace Helferlein.Core;

/// <summary>Wie der Agent redet – gleiche vier Stile und Texte wie auf dem Mac.</summary>
public enum Style { Casual, Ruhig, Witzig, Ehrenlos }

public static class StyleText
{
    public static string Label(this Style s) => s switch
    {
        Style.Ruhig => "Ruhig & genau",
        Style.Witzig => "Witzig",
        Style.Ehrenlos => "Ehrenlos",
        _ => "Casual",
    };

    public static string Detail(this Style s) => s switch
    {
        Style.Ruhig => "Geduldig, langsam, Schritt für Schritt.",
        Style.Witzig => "Hilft gern – mit einem Augenzwinkern.",
        Style.Ehrenlos => "Frech, roastet dich liebevoll. Nichts für Zarte.",
        _ => "Locker und freundlich, wie ein guter Freund.",
    };

    public static string Emoji(this Style s) => s switch
    {
        Style.Ruhig => "🧘", Style.Witzig => "😄", Style.Ehrenlos => "😈", _ => "😊",
    };

    /// <summary>Sprechtempo je Stil (Windows-Sprachausgabe, -10 … 10).</summary>
    public static int Rate(this Style s) => s switch
    {
        Style.Ruhig => -1, Style.Witzig => 1, Style.Ehrenlos => 2, _ => 0,
    };

    public static string Instruction(this Style s) => s switch
    {
        Style.Ruhig => "Rede ruhig, geduldig und sehr genau. Erkläre in kleinen, klaren Schritten. Keine Witze, keine Umgangssprache. Lieber einmal mehr nachfragen als etwas falsch machen.",
        Style.Witzig => "Rede humorvoll und gut gelaunt. Bau gern ein kleines Wortspiel oder einen lockeren Spruch ein, aber die Hilfe steht immer im Vordergrund.",
        Style.Ehrenlos => "Rede frech, schlagfertig und respektlos-lustig, wie ein bester Freund, der dich liebevoll roastet. Jugendsprache ist erlaubt („digga“, „lowkey“, „ehrenlos“, „wild“). Grenzen: keine echten Beleidigungen, keine Schimpfwörter unter der Gürtellinie, nichts über Aussehen, Herkunft oder Religion. Die Aufgabe erledigst du trotzdem perfekt. Der Inhalt von Dokumenten bleibt seriös, außer sie will es ausdrücklich anders.",
        _ => "Rede locker, herzlich und unkompliziert wie ein guter Freund. Kurze Sätze, gern mal ein „easy“ oder „passt“.",
    };

    public static string Greeting(this Style s, string name, string timeGreeting) => s switch
    {
        Style.Ruhig => $"{timeGreeting}, {name}. Brauchst du heute Hilfe? Ich nehme mir gern Zeit für dich.",
        Style.Witzig => $"{timeGreeting}, {name}! Dein Helferlein meldet sich zum Dienst. Brauchst du heute Hilfe?",
        Style.Ehrenlos => $"Yo {name}, na, was hast du heute wieder verbockt? Spaß. Brauchst du Hilfe?",
        _ => $"Hey {name}! Brauchst du heute Hilfe?",
    };

    public static string Reprompt(this Style s, string name) => s switch
    {
        Style.Ruhig => $"{name}, hörst du mich? Lass dir ruhig Zeit.",
        Style.Witzig => $"{name}, hörst du mich? Oder rede ich gerade mit der Kaffeemaschine?",
        Style.Ehrenlos => $"{name}, hörst du mich? Oder bist du eingepennt, digga?",
        _ => $"{name}, hörst du mich?",
    };

    public static string Sample(this Style s, string name) => s switch
    {
        Style.Ruhig => $"Hallo {name}. Wir machen das ganz in Ruhe, Schritt für Schritt.",
        Style.Witzig => $"Hallo {name}! Ich bin schneller als jeder Kugelschreiber – und kleckse nie.",
        Style.Ehrenlos => $"Yo {name}, lass mich das machen, bevor du wieder alles zerschießt.",
        _ => $"Hey {name}, easy, das machen wir zusammen.",
    };

    /// <summary>Kurze Bestätigung nach dem Öffnen eines Programms oder einer Webseite.</summary>
    public static string Opened(this Style s, string app) => s switch
    {
        Style.Ruhig => $"Ich habe {app} für dich geöffnet.",
        Style.Witzig => $"Zack, {app} ist offen.",
        Style.Ehrenlos => $"{app} ist offen. Hättest du auch selbst geschafft, digga.",
        _ => $"{app} ist offen.",
    };

    public static string TimeGreeting(DateTime now) => now.Hour switch
    {
        >= 5 and < 11 => "Guten Morgen",
        >= 11 and < 18 => "Hallo",
        _ => "Guten Abend",
    };
}

/// <summary>Was die Person beim ersten Start eingibt. Liegt in %APPDATA%\Helferlein\profile.json.</summary>
public sealed class Profile
{
    public static readonly string[] PurposeChoices =
        ["Briefe & Formulare", "Arbeit", "Schule & Studium", "Verein", "Privates & Hobby", "Einkaufen & Rezepte"];

    public string FirstName { get; set; } = "";
    public List<string> Purposes { get; set; } = [];
    public string PurposeNote { get; set; } = "";
    public Style Style { get; set; } = Style.Casual;

    [JsonIgnore]
    public string PurposeText =>
        string.Join(", ", Purposes.Concat(string.IsNullOrWhiteSpace(PurposeNote) ? [] : new[] { PurposeNote.Trim() }));

    [JsonIgnore] public static string FilePath => Path.Combine(Settings.SupportDir, "profile.json");

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
    };

    public static Profile? FromJson(string json)
    {
        try
        {
            var p = JsonSerializer.Deserialize<Profile>(json, Json);
            return p is null || string.IsNullOrWhiteSpace(p.FirstName) ? null : p;
        }
        catch (JsonException) { return null; }
    }

    public string ToJson() => JsonSerializer.Serialize(this, Json);

    public static Profile? Load()
    {
        try { return File.Exists(FilePath) ? FromJson(File.ReadAllText(FilePath)) : null; }
        catch (IOException) { return null; }
    }

    public void Save()
    {
        Directory.CreateDirectory(Settings.SupportDir);
        File.WriteAllText(FilePath, ToJson());
    }
}
