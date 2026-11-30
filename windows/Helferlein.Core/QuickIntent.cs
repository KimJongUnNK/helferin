using System.Text.RegularExpressions;

namespace Helferlein.Core;

public enum QuickKind { App, Website }

/// <summary>
/// Schnellweg ohne KI: „Öffne Spotify“, „Mach mal den Rechner auf“, „Kannst du Steam starten?“.
/// Erkennt nur eindeutige Öffnen-Befehle; alles andere (Dateien, Dokumente erstellen, Fragen) geht an die KI.
/// Gleiche Regeln wie QuickIntent in AppMatcher.swift, geprüft gegen Tests/Fixtures/quick-intent.json.
/// </summary>
public sealed record QuickIntent(QuickKind Kind, string Target)
{
    private const RegexOptions Opt = RegexOptions.CultureInvariant;

    private static readonly Regex LeadingFillers = new(
        @"^(?:hey|hallo|hi|ok|okay|helferlein|bitte|und|jetzt|dann|also|so|kannst du|könntest du|würdest du|kannst|könntest|can you|could you|please)(?:[\s,]+|$)", Opt);

    private static readonly Regex[] Patterns =
    [
        new(@"^(?:öffne|öffnest|oeffne|öffnen|starte|startest|starten|start|open|launch|run)\s+(.+)$", Opt),
        new(@"^(?:mach|mache|machst|ruf|rufe)\s+(.+?)\s+(?:auf|an)$", Opt),
        new(@"^(.+?)\s+(?:öffnen|oeffnen|starten|aufmachen|öffnest|startest)$", Opt),
    ];

    private static readonly Regex TargetLeading = new(
        @"^(?:mir|mal|bitte|doch|schnell|kurz|einmal|das|die|den|dem|der|the|programm|app|anwendung|application)\s+", Opt);

    private static readonly Regex TargetTrailing = new(
        @"\s+(?:bitte|mal|für mich|for me|please|jetzt|schnell|auf|an|app|programm)$", Opt);

    /// <summary>Klingt nach Datei oder neuem Dokument → nicht hier entscheiden.</summary>
    private static readonly Regex FileWords = new(
        @"\b(?:mein|meine|meinen|meinem|meiner|my|letzte|letzten|letztes|eine|einen|ein|datei|dateien|dokument|ordner|brief|foto|fotos|bild|bilder|präsentation|tabelle|liste|pdf|file|folder)\b", Opt);

    private static readonly Regex Website = new(@"^(?:https?://)?[a-z0-9-]+(?:\.[a-z0-9-]+)+(?:/\S*)?$", Opt);

    public static QuickIntent? Parse(string text)
    {
        var t = Regex.Replace(text.ToLowerInvariant(), @"\s+", " ").Trim().Trim('.', '!', '?', ',', ';', ':', ' ');
        t = StripRepeatedly(t, LeadingFillers);

        string? target = null;
        foreach (var p in Patterns)
        {
            var m = p.Match(t);
            if (m.Success) { target = m.Groups[1].Value; break; }
        }
        if (target is null) return null;
        target = StripRepeatedly(target, TargetLeading);
        target = StripRepeatedly(target, TargetTrailing).Trim();
        if (target.Length == 0) return null;

        var site = target.Replace(" punkt ", ".").Replace(" dot ", ".");
        if (Website.IsMatch(site)) return new QuickIntent(QuickKind.Website, site);

        if (FileWords.IsMatch(t)) return null;
        if (target.Split(' ', StringSplitOptions.RemoveEmptyEntries).Length > 5) return null;
        return new QuickIntent(QuickKind.App, target);
    }

    private static string StripRepeatedly(string s, Regex pattern)
    {
        while (true)
        {
            var m = pattern.Match(s);
            if (!m.Success || m.Length == 0) return s;
            s = s.Remove(m.Index, m.Length).Trim();
        }
    }
}
