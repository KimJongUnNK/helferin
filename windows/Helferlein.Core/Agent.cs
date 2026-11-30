using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Helferlein.Core;

/// <summary>Was Helferlein auf dem Rechner tun darf. Windows setzt das um; die Tests benutzen eine Attrappe.</summary>
public interface IPlatform
{
    AppEntry? FindApp(string spoken, int minScore);
    /// <summary>null = gestartet, sonst Hinweis, warum nicht.</summary>
    string? Launch(AppEntry app);
    void OpenUrl(string url);
    /// <summary>Öffnet eine Datei im Standardprogramm. Gibt den Programmnamen zurück (oder null).</summary>
    string? OpenFile(string path);
    string? FindFile(string query);
    bool DocumentsAvailable { get; }
    /// <summary>Baut .docx/.pdf/.pptx/.xlsx (craftdocs.py) und gibt den Pfad zurück.</summary>
    string CreateDocument(JsonObject request);
}

public enum NoteKind { Info, App, Web, File, Error }

public sealed record Note(NoteKind Kind, string Text, string? FilePath = null);

/// <summary>Ergebnis eines Satzes: was gesagt wird, was im Chat als Karte erscheint, ob das Fenster zugeht.</summary>
public sealed record Outcome(string Spoken, Note? Note = null, bool Close = false, bool UsedModel = true);

/// <summary>Gesprächsablauf ohne Oberfläche: Schnellweg, Modell fragen, Aktion ausführen (wie Assistant.swift).</summary>
public sealed class Agent
{
    private readonly IPlatform _platform;
    private readonly Func<Settings> _settings;
    private readonly Func<Profile> _profile;
    private readonly Func<Settings, OllamaClient> _llm;
    private readonly List<ChatMessage> _history = [];

    public IReadOnlyList<ChatMessage> History => _history;

    public Agent(IPlatform platform, Func<Settings> settings, Func<Profile> profile, Func<Settings, OllamaClient> llm)
    {
        _platform = platform;
        _settings = settings;
        _profile = profile;
        _llm = llm;
    }

    public void Remember(string role, string content) => _history.Add(new ChatMessage(role, content));

    public void Clear() => _history.Clear();

    public async Task<Outcome> SendAsync(string text, CancellationToken ct = default)
    {
        _history.Add(new ChatMessage("user", text));
        var outcome = QuickOpen(text) ?? await AskModelAsync(ct);
        _history.Add(new ChatMessage("assistant", outcome.Spoken + (outcome.Note is { } n ? $" [{n.Text}]" : "")));
        return outcome;
    }

    /// <summary>Schnellweg: „Öffne Spotify“ braucht keine KI – sofort öffnen, ohne auf das Modell zu warten.</summary>
    public Outcome? QuickOpen(string text)
    {
        var intent = QuickIntent.Parse(text);
        if (intent is null) return null;
        var style = _profile().Style;
        if (intent.Kind == QuickKind.Website)
        {
            var url = NormalizeUrl(intent.Target);
            if (url is null) return null;
            _platform.OpenUrl(url);
            return new Outcome(style.Opened(intent.Target), new Note(NoteKind.Web, $"{intent.Target} geöffnet."), UsedModel: false);
        }
        // Im Schnellweg nur sichere Treffer – bei Unsicherheit entscheidet die KI
        var app = _platform.FindApp(intent.Target, 70);
        if (app is null) return null;
        var hint = _platform.Launch(app);
        return hint is null
            ? new Outcome(style.Opened(app.Name), new Note(NoteKind.App, $"{app.Name} geöffnet."), UsedModel: false)
            : new Outcome(hint, new Note(NoteKind.Error, hint), UsedModel: false);
    }

    private async Task<Outcome> AskModelAsync(CancellationToken ct)
    {
        var s = _settings();
        var p = _profile();
        var docs = _platform.DocumentsAvailable;
        var allowed = AgentReply.Allowed(docs);
        var reply = await _llm(s).ChatAsync(Prompt.System(s, p, docs), _history, allowed, ct);
        return Execute(reply, allowed);
    }

    public Outcome Execute(AgentReply reply, IReadOnlyCollection<AgentAction> allowed)
    {
        var s = _settings();
        var spoken = string.IsNullOrWhiteSpace(reply.Reply) ? "Okay." : reply.Reply;
        // Sicherheitsnetz: nur erlaubte Aktionen
        var action = allowed.Contains(reply.Action) ? reply.Action : AgentAction.none;
        // Sagt sie „PDF“, wird es ein PDF – egal, was das Modell gewählt hat
        if (action == AgentAction.create_document && allowed.Contains(AgentAction.create_pdf) && MentionsPdf(LastUserText))
            action = AgentAction.create_pdf;

        try
        {
            switch (action)
            {
                case AgentAction.create_document:
                case AgentAction.create_pdf:
                    return Created(spoken, Request(action == AgentAction.create_pdf ? "pdf" : "docx", reply.Title ?? "Dokument", s,
                        new JsonObject { ["sections"] = ToJson(reply.Sections ?? []) }));
                case AgentAction.create_presentation:
                    return Created(spoken, Request("pptx", reply.Title ?? "Präsentation", s,
                        new JsonObject { ["slides"] = ToJson(reply.Slides ?? []) }));
                case AgentAction.create_spreadsheet:
                    return Created(spoken, Request("xlsx", reply.Title ?? "Tabelle", s, new JsonObject
                    {
                        ["columns"] = ToJson(reply.Columns ?? []),
                        ["rows"] = ToJson(reply.Rows ?? []),
                    }));

                case AgentAction.open_app:
                {
                    var name = reply.App?.Trim() ?? "";
                    if (name.Length == 0) return new Outcome("Welches Programm soll ich öffnen?");
                    var app = _platform.FindApp(name, AppMatcher.MinScore);
                    if (app is null) return new Outcome($"Ich finde kein Programm namens „{name}“ auf diesem PC. Wie heißt es genau?");
                    var hint = _platform.Launch(app);
                    return hint is null ? new Outcome(spoken, new Note(NoteKind.App, $"{app.Name} geöffnet.")) : new Outcome(hint);
                }

                case AgentAction.open_file:
                {
                    var query = reply.Query ?? "";
                    if (_platform.FindFile(query) is { } file)
                    {
                        var label = _platform.OpenFile(file);
                        return new Outcome(spoken, new Note(NoteKind.File,
                            $"„{Path.GetFileName(file)}“ in {label ?? "der Standard-App"} geöffnet.", file));
                    }
                    // Keine Datei, aber ein installiertes Programm mit dem Namen („Öffne Spotify“)
                    var appName = !string.IsNullOrWhiteSpace(reply.App) ? reply.App : query;
                    if (!string.IsNullOrWhiteSpace(appName) && _platform.FindApp(appName, 75) is { } app)
                    {
                        var hint = _platform.Launch(app);
                        return new Outcome(hint ?? $"Ich habe {app.Name} für dich geöffnet.",
                            hint is null ? new Note(NoteKind.App, $"{app.Name} geöffnet.") : null);
                    }
                    return new Outcome(query.Length == 0
                        ? "Ich habe noch kein Dokument von mir gefunden."
                        : $"Ich habe leider keine Datei mit „{query}“ gefunden. Weißt du noch, wie sie heißt?");
                }

                case AgentAction.open_website:
                {
                    var address = reply.Url ?? "";
                    var url = NormalizeUrl(address) ?? throw new InvalidOperationException($"Ungültige Adresse: {address}");
                    _platform.OpenUrl(url);
                    return new Outcome(spoken, new Note(NoteKind.Web, $"{address} geöffnet."));
                }

                case AgentAction.web_search:
                {
                    var query = !string.IsNullOrWhiteSpace(reply.Query) ? reply.Query : reply.Title ?? LastUserText;
                    _platform.OpenUrl(s.SearchUrl(query));
                    return new Outcome(spoken, new Note(NoteKind.Web, $"Im Internet gesucht: „{query}“"));
                }

                case AgentAction.close:
                    return new Outcome(spoken, Close: true);

                default:
                    return new Outcome(spoken);
            }
        }
        catch (Exception e) when (e is InvalidOperationException or IOException or UnauthorizedAccessException
                                      or System.ComponentModel.Win32Exception)
        {
            return new Outcome("Entschuldige, das hat leider nicht geklappt.", new Note(NoteKind.Error, "Fehler: " + e.Message));
        }
    }

    private Outcome Created(string spoken, JsonObject request)
    {
        var path = _platform.CreateDocument(request);
        if (!_settings().OpenCreatedFiles)
            return new Outcome(spoken, new Note(NoteKind.File, $"„{Path.GetFileName(path)}“ gespeichert.", path));
        var label = _platform.OpenFile(path);
        return new Outcome(spoken, new Note(NoteKind.File,
            $"„{Path.GetFileName(path)}“ gespeichert und in {label ?? "der Standard-App"} geöffnet.", path));
    }

    private static JsonObject Request(string kind, string title, Settings s, JsonObject extra)
    {
        var o = new JsonObject
        {
            ["kind"] = kind,
            ["title"] = string.IsNullOrWhiteSpace(title) ? "Dokument" : title.Trim(),
            ["out_dir"] = s.OutputDir,
            ["lang"] = s.ResolvedDocumentLanguage,
            ["font"] = s.DocumentFont,
            ["font_size"] = s.DocumentFontSize,
        };
        foreach (var (k, v) in extra.ToList())
        {
            extra.Remove(k);
            o[k] = v;
        }
        return o;
    }

    private static JsonNode ToJson<T>(T value) => System.Text.Json.JsonSerializer.SerializeToNode(value)!;

    private string LastUserText => _history.LastOrDefault(m => m.Role == "user")?.Content ?? "";

    public static bool MentionsPdf(string text) => Regex.IsMatch(text, @"\bpdfs?\b", RegexOptions.IgnoreCase);

    /// <summary>„orf.at“ → https://orf.at; nur Adressen mit Punkt im Hostnamen.</summary>
    public static string? NormalizeUrl(string raw)
    {
        var s = raw.Trim();
        if (s.Length == 0) return null;
        if (!s.StartsWith("http://", StringComparison.OrdinalIgnoreCase) && !s.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            s = "https://" + s;
        return Uri.TryCreate(s, UriKind.Absolute, out var u) && u.Host.Contains('.') && !s.Any(char.IsWhiteSpace)
            ? u.AbsoluteUri
            : null;
    }
}
