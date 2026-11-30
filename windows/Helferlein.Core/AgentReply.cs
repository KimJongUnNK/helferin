using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Helferlein.Core;

public enum AgentAction
{
    none, create_document, create_pdf, create_presentation, create_spreadsheet,
    open_app, open_file, open_website, web_search, close,
}

public sealed class Section
{
    [JsonPropertyName("heading")] public string Heading { get; set; } = "";
    [JsonPropertyName("text")] public string Text { get; set; } = "";
}

public sealed class Slide
{
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("bullets")] public List<string> Bullets { get; set; } = [];
}

/// <summary>Strukturierte Antwort des Modells. Ollama erzwingt dieses Format per JSON-Schema (wie Ollama.swift).</summary>
public sealed class AgentReply
{
    public string Reply { get; set; } = "";
    public AgentAction Action { get; set; } = AgentAction.none;
    public string? Title { get; set; }
    public List<Section>? Sections { get; set; }
    public List<Slide>? Slides { get; set; }
    public string? Query { get; set; }
    public string? Url { get; set; }
    public string? App { get; set; }
    public List<string>? Columns { get; set; }
    public List<List<string>>? Rows { get; set; }

    /// <summary>Welche Aktionen gerade möglich sind (ohne Dokument-Werkzeug keine Dokumente).</summary>
    public static List<AgentAction> Allowed(bool documents) =>
        Enum.GetValues<AgentAction>().Where(a => documents || a is not (AgentAction.create_document or AgentAction.create_pdf
            or AgentAction.create_presentation or AgentAction.create_spreadsheet)).ToList();

    public static JsonObject Schema(IEnumerable<AgentAction> allowed)
    {
        JsonObject Str() => new() { ["type"] = "string" };
        JsonObject StrArray() => new() { ["type"] = "array", ["items"] = Str() };
        return new JsonObject
        {
            ["type"] = "object",
            ["properties"] = new JsonObject
            {
                ["reply"] = Str(),
                ["action"] = new JsonObject { ["type"] = "string", ["enum"] = new JsonArray(allowed.Select(a => (JsonNode)a.ToString()).ToArray()) },
                ["title"] = Str(),
                ["sections"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject
                    {
                        ["type"] = "object",
                        ["properties"] = new JsonObject { ["heading"] = Str(), ["text"] = Str() },
                        ["required"] = new JsonArray("heading", "text"),
                    },
                },
                ["slides"] = new JsonObject
                {
                    ["type"] = "array",
                    ["items"] = new JsonObject
                    {
                        ["type"] = "object",
                        ["properties"] = new JsonObject { ["title"] = Str(), ["bullets"] = StrArray() },
                        ["required"] = new JsonArray("title", "bullets"),
                    },
                },
                ["query"] = Str(),
                ["url"] = Str(),
                // Freier Name: jedes Programm auf dem PC („Spotify“, „Rechner“, „Word“)
                ["app"] = Str(),
                ["columns"] = StrArray(),
                ["rows"] = new JsonObject { ["type"] = "array", ["items"] = StrArray() },
            },
            ["required"] = new JsonArray("reply", "action"),
        };
    }

    /// <summary>Modellantwort lesen; kaputtes JSON wird als normale Antwort behandelt.</summary>
    public static AgentReply Parse(string content)
    {
        try
        {
            using var doc = JsonDocument.Parse(content);
            var r = doc.RootElement;
            if (r.ValueKind == JsonValueKind.Object)
            {
                var reply = new AgentReply
                {
                    Reply = Str(r, "reply") ?? "",
                    Action = Enum.TryParse<AgentAction>(Str(r, "action") ?? "none", out var a) ? a : AgentAction.none,
                    Title = Str(r, "title"),
                    Query = Str(r, "query"),
                    Url = Str(r, "url"),
                    App = Str(r, "app"),
                    Sections = Get<List<Section>>(r, "sections"),
                    Slides = Get<List<Slide>>(r, "slides"),
                    Columns = Get<List<string>>(r, "columns"),
                    Rows = Get<List<List<string>>>(r, "rows"),
                };
                if (reply.Reply.Length > 0 || reply.Action != AgentAction.none) return reply;
            }
        }
        catch (JsonException) { }
        return new AgentReply { Reply = content.Trim() };
    }

    private static string? Str(JsonElement e, string key) =>
        e.TryGetProperty(key, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static T? Get<T>(JsonElement e, string key) where T : class
    {
        if (!e.TryGetProperty(key, out var v) || v.ValueKind != JsonValueKind.Array) return null;
        try { return v.Deserialize<T>(); } catch (JsonException) { return null; }
    }
}
