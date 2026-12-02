using System.Globalization;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Helferlein.Core;

public sealed record ChatMessage(string Role, string Content);

public sealed record ModelInfo(string Name, string Info);

/// <summary>Lokales Sprachmodell über Ollama (http://127.0.0.1:11434) – Windows-Fassung von Ollama.swift.</summary>
public sealed class OllamaClient
{
    /// <summary>Modelle zum Nachladen, vom leichtesten zum klügsten.</summary>
    public static readonly ModelInfo[] RecommendedModels =
    [
        new("qwen2.5:0.5b", "Standard · am schnellsten · 0,4 GB"),
        new("qwen2.5:1.5b", "Schnell, bessere Briefe · 1,0 GB"),
        new("qwen2.5:3b", "Ausgewogen · 1,9 GB"),
        new("qwen2.5:7b", "Beste Texte, langsamer · 4,7 GB · 16 GB RAM"),
        new("gemma2:9b", "Sehr gutes Deutsch, langsam · 5,4 GB"),
    ];

    /// <summary>Modell bleibt so lange im Speicher – die nächste Antwort kommt ohne Ladezeit.</summary>
    public const string KeepAlive = "2h";

    public static string ApproxSize(string model) =>
        RecommendedModels.FirstOrDefault(m => m.Name == model)?.Info.Split(" · ").FirstOrDefault(p => p.EndsWith("GB")) ?? "einige GB";

    private readonly HttpClient _http;
    private readonly string _model;
    private readonly double _temperature;

    /// <summary>Startet Ollama, wenn es nicht läuft (Windows: ollama.exe serve). Für Tests ersetzbar.</summary>
    public Func<bool>? StartServer { get; init; }

    public OllamaClient(Settings s, HttpMessageHandler? handler = null)
    {
        _http = handler is null ? new HttpClient() : new HttpClient(handler);
        _http.BaseAddress = new Uri(s.OllamaHost.TrimEnd('/') + "/");
        _http.Timeout = Timeout.InfiniteTimeSpan;
        _model = s.Model;
        _temperature = Math.Clamp(s.Temperature, 0, 1.2);
    }

    public async Task<bool> IsRunningAsync(CancellationToken ct = default)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(2));
            using var r = await _http.GetAsync("api/tags", cts.Token);
            return r.IsSuccessStatusCode;
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException) { return false; }
    }

    /// <summary>Startet Ollama, falls nötig, und wartet bis zu 30 Sekunden.</summary>
    public async Task<bool> EnsureRunningAsync(CancellationToken ct = default)
    {
        if (await IsRunningAsync(ct)) return true;
        if (StartServer is null || !StartServer()) return false;
        for (var i = 0; i < 30; i++)
        {
            await Task.Delay(1000, ct);
            if (await IsRunningAsync(ct)) return true;
        }
        return false;
    }

    public async Task<List<ModelInfo>> InstalledModelsAsync(CancellationToken ct = default)
    {
        try
        {
            using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            cts.CancelAfter(TimeSpan.FromSeconds(5));
            var obj = await _http.GetFromJsonAsync<JsonObject>("api/tags", cts.Token);
            var models = obj?["models"]?.AsArray() ?? [];
            return models.Select(m => new ModelInfo(
                    m?["name"]?.GetValue<string>() ?? "",
                    string.Format(CultureInfo.GetCultureInfo("de-DE"), "{0:0.0} GB", (m?["size"]?.GetValue<double>() ?? 0) / 1e9)))
                .Where(m => m.Name.Length > 0).OrderBy(m => m.Name).ToList();
        }
        catch (Exception e) when (e is HttpRequestException or OperationCanceledException or JsonException) { return []; }
    }

    public async Task<bool> HasModelAsync(CancellationToken ct = default)
    {
        var wanted = _model.Contains(':') ? _model : _model + ":latest";
        return (await InstalledModelsAsync(ct)).Any(m => m.Name == wanted);
    }

    public async Task DeleteModelAsync(string name, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Delete, "api/delete") { Content = JsonContent.Create(new { model = name }) };
        try { using var _ = await _http.SendAsync(req, ct); } catch (HttpRequestException) { }
    }

    /// <summary>Lädt das Modell und meldet den Fortschritt (0…1 oder -1 = unbekannt, Statustext).</summary>
    public async Task PullAsync(Action<double, string> progress, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, "api/pull")
        {
            Content = JsonContent.Create(new { model = _model, stream = true }),
        };
        using var resp = await _http.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, ct);
        if (!resp.IsSuccessStatusCode) throw new InvalidOperationException("Modell-Download: Server antwortet nicht");
        using var stream = await resp.Content.ReadAsStreamAsync(ct);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        string? line;
        while ((line = await reader.ReadLineAsync(ct)) is not null)
        {
            if (line.Length == 0) continue;
            JsonObject? obj;
            try { obj = JsonNode.Parse(line)?.AsObject(); } catch (JsonException) { continue; }
            if (obj is null) continue;
            if (obj["error"]?.GetValue<string>() is { } err) throw new InvalidOperationException("Modell-Download: " + err);
            var status = obj["status"]?.GetValue<string>() ?? "";
            if (status == "success") { progress(1, "Fertig"); return; }
            var total = obj["total"]?.GetValue<double>() ?? 0;
            if (total > 0)
            {
                var done = obj["completed"]?.GetValue<double>() ?? 0;
                var de = CultureInfo.GetCultureInfo("de-DE");
                progress(done / total, string.Format(de, "{0:0.0} von {1:0.0} GB", done / 1e9, total / 1e9));
            }
            else progress(-1, status);
        }
        if (!await HasModelAsync(ct)) throw new InvalidOperationException("Modell-Download abgebrochen");
    }

    /// <summary>Lädt das Modell in den Speicher, damit die erste Antwort schnell kommt.</summary>
    public async Task WarmUpAsync(CancellationToken ct = default)
    {
        if (!await EnsureRunningAsync(ct)) return;
        try
        {
            using var _ = await _http.PostAsJsonAsync("api/generate", new { model = _model, keep_alive = KeepAlive }, ct);
        }
        catch (HttpRequestException) { }
    }

    public JsonObject BuildChatRequest(string system, IEnumerable<ChatMessage> history, IEnumerable<AgentAction> allowed)
    {
        var messages = new JsonArray { new JsonObject { ["role"] = "system", ["content"] = system } };
        foreach (var m in history.TakeLast(12)) messages.Add(new JsonObject { ["role"] = m.Role, ["content"] = m.Content });
        return new JsonObject
        {
            ["model"] = _model,
            ["messages"] = messages,
            ["stream"] = false,
            ["format"] = AgentReply.Schema(allowed),
            ["keep_alive"] = KeepAlive,
            ["options"] = new JsonObject { ["temperature"] = _temperature, ["num_ctx"] = 4096 },
        };
    }

    public async Task<AgentReply> ChatAsync(string system, IEnumerable<ChatMessage> history, IEnumerable<AgentAction> allowed,
        CancellationToken ct = default)
    {
        if (!await EnsureRunningAsync(ct)) throw new InvalidOperationException("Ollama läuft nicht.");
        var body = BuildChatRequest(system, history, allowed);
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromMinutes(5));
        using var resp = await _http.PostAsync("api/chat",
            new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"), cts.Token);
        var text = await resp.Content.ReadAsStringAsync(cts.Token);
        if (!resp.IsSuccessStatusCode) throw new InvalidOperationException($"Ollama-Fehler {(int)resp.StatusCode}: {text}");
        var content = JsonNode.Parse(text)?["message"]?["content"]?.GetValue<string>()
                      ?? throw new InvalidOperationException("Unerwartete Antwort von Ollama");
        return AgentReply.Parse(content);
    }
}
