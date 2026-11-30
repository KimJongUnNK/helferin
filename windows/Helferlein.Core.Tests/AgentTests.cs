using System.Net;
using System.Text;
using System.Text.Json.Nodes;
using Helferlein.Core;
using Xunit;

namespace Helferlein.Core.Tests;

/// <summary>Attrappe für den Rechner: merkt sich, was geöffnet wurde.</summary>
internal sealed class FakePlatform : IPlatform
{
    public List<AppEntry> Apps { get; } =
    [
        new("Spotify", LaunchKind.Path, @"C:\Users\x\AppData\Roaming\Spotify\Spotify.exe"),
        new("Rechner", LaunchKind.AppsFolder, "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"),
        new("Microsoft Word", LaunchKind.Path, @"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Word.lnk"),
        new("Steam", LaunchKind.Path, @"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Steam\Steam.lnk"),
    ];
    public List<string> Launched { get; } = [];
    public List<string> Urls { get; } = [];
    public List<string> OpenedFiles { get; } = [];
    public List<JsonObject> Documents { get; } = [];
    public string? FileToFind { get; set; }
    public bool DocumentsAvailable { get; set; } = true;

    public AppEntry? FindApp(string spoken, int minScore) => AppCatalog.Match(spoken, Apps, minScore);
    public string? Launch(AppEntry app) { Launched.Add(app.Name); return null; }
    public void OpenUrl(string url) => Urls.Add(url);
    public string? OpenFile(string path) { OpenedFiles.Add(path); return "Word"; }
    public string? FindFile(string query) => FileToFind;
    public string CreateDocument(JsonObject request)
    {
        Documents.Add(request);
        return Path.Combine(request["out_dir"]!.GetValue<string>(), request["title"]!.GetValue<string>() + "." + request["kind"]);
    }
}

/// <summary>Ollama-Attrappe: antwortet mit einer festen Modellantwort und merkt sich die Anfrage.</summary>
internal sealed class FakeOllama(string modelContent) : HttpMessageHandler
{
    public List<string> Requests { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var path = request.RequestUri!.AbsolutePath;
        Requests.Add(path + (request.Content is null ? "" : " " + await request.Content.ReadAsStringAsync(ct)));
        var body = path switch
        {
            "/api/tags" => """{"models":[{"name":"qwen2.5:0.5b","size":397821319}]}""",
            "/api/chat" => new JsonObject { ["message"] = new JsonObject { ["role"] = "assistant", ["content"] = modelContent } }.ToJsonString(),
            _ => "{}",
        };
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/json") };
    }
}

public class AgentTests
{
    private static (Agent Agent, FakePlatform Platform, FakeOllama Ollama) Make(string modelReply, Style style = Style.Casual)
    {
        var platform = new FakePlatform();
        var ollama = new FakeOllama(modelReply);
        var settings = new Settings { DocumentsFolder = Path.Combine(Path.GetTempPath(), "helferlein-test") };
        var profile = new Profile { FirstName = "Emil", Style = style };
        var agent = new Agent(platform, () => settings, () => profile, s => new OllamaClient(s, ollama));
        return (agent, platform, ollama);
    }

    [Fact]
    public async Task FastPathOpensAppWithoutAskingTheModel()
    {
        var (agent, platform, ollama) = Make("""{"reply":"sollte nicht kommen","action":"none"}""");
        var o = await agent.SendAsync("Öffne mir bitte mal Spotify");
        Assert.Equal(["Spotify"], platform.Launched);
        Assert.False(o.UsedModel);
        Assert.Equal("Spotify ist offen.", o.Spoken);
        Assert.Empty(ollama.Requests);
        Assert.Equal(2, agent.History.Count);
    }

    [Fact]
    public async Task FastPathUsesAliasesAndStyle()
    {
        var (agent, platform, _) = Make("{}", Style.Ehrenlos);
        var o = await agent.SendAsync("Mach mal den Taschenrechner auf");
        Assert.Equal(["Rechner"], platform.Launched);
        Assert.StartsWith("Rechner ist offen.", o.Spoken);
    }

    [Fact]
    public async Task FastPathOpensWebsite()
    {
        var (agent, platform, ollama) = Make("{}");
        await agent.SendAsync("öffne orf punkt at");
        Assert.Equal(["https://orf.at/"], platform.Urls);
        Assert.Empty(ollama.Requests);
    }

    [Fact]
    public async Task UnknownAppFallsBackToModel()
    {
        var (agent, platform, ollama) = Make("""{"reply":"Ich finde Fortnite nicht.","action":"none"}""");
        var o = await agent.SendAsync("Starte Fortnite");
        Assert.Empty(platform.Launched);
        Assert.True(o.UsedModel);
        Assert.Contains(ollama.Requests, r => r.StartsWith("/api/chat"));
    }

    [Fact]
    public async Task ModelOpenAppWithFreeName()
    {
        var (agent, platform, ollama) = Make("""{"reply":"Viel Spaß beim Zocken!","action":"open_app","app":"steam"}""");
        var o = await agent.SendAsync("Ich will jetzt zocken, mach mir das Spiele-Ding auf");
        Assert.Equal(["Steam"], platform.Launched);
        Assert.Equal("Viel Spaß beim Zocken!", o.Spoken);
        var chat = ollama.Requests.Single(r => r.StartsWith("/api/chat"));
        Assert.Contains("\"model\":\"qwen2.5:0.5b\"", chat);
        Assert.Contains("\"keep_alive\":\"2h\"", chat);
        Assert.DoesNotContain("\"enum\":[\"word\"", chat); // "app" ist frei, kein Enum mehr
    }

    [Fact]
    public async Task ModelOpenAppNotInstalled()
    {
        var (agent, platform, _) = Make("""{"reply":"Mach ich.","action":"open_app","app":"Fortnite"}""");
        var o = await agent.SendAsync("Ich will Fortnite spielen");
        Assert.Empty(platform.Launched);
        Assert.Contains("kein Programm namens „Fortnite“", o.Spoken);
    }

    [Fact]
    public async Task DocumentBecomesPdfWhenUserSaysPdf()
    {
        var (agent, platform, _) = Make("""{"reply":"Fertig.","action":"create_document","title":"Einladung","sections":[{"heading":"","text":"Hallo"}]}""");
        var o = await agent.SendAsync("Mach mir die Einladung als PDF");
        var doc = Assert.Single(platform.Documents);
        Assert.Equal("pdf", doc["kind"]!.GetValue<string>());
        Assert.Equal("Hallo", doc["sections"]![0]!["text"]!.GetValue<string>());
        Assert.Single(platform.OpenedFiles);
        Assert.Equal(NoteKind.File, o.Note!.Kind);
    }

    [Fact]
    public async Task SpreadsheetRequestHasColumnsAndRows()
    {
        var (agent, platform, _) = Make("""{"reply":"Hier.","action":"create_spreadsheet","title":"Budget","columns":["Was","Betrag"],"rows":[["Miete","700"]]}""");
        await agent.SendAsync("Tabelle für mein Budget");
        var doc = Assert.Single(platform.Documents);
        Assert.Equal("xlsx", doc["kind"]!.GetValue<string>());
        Assert.Equal("700", doc["rows"]![0]![1]!.GetValue<string>());
    }

    [Fact]
    public async Task WithoutDocumentToolDocumentsAreNotAllowed()
    {
        var (agent, platform, ollama) = Make("""{"reply":"Fertig.","action":"create_document","title":"X"}""");
        platform.DocumentsAvailable = false;
        await agent.SendAsync("Schreib einen Brief");
        Assert.Empty(platform.Documents);
        var chat = ollama.Requests.Single(r => r.StartsWith("/api/chat"));
        Assert.DoesNotContain("create_document", chat.Split("\"format\"")[1]);
    }

    [Fact]
    public async Task OpenFileFallsBackToApp()
    {
        var (agent, platform, _) = Make("""{"reply":"Okay.","action":"open_file","query":"spotify"}""");
        var o = await agent.SendAsync("Mach mir meine Musik auf");
        Assert.Equal(["Spotify"], platform.Launched);
        Assert.Contains("Spotify", o.Spoken);
    }

    [Fact]
    public async Task WebSearchUsesChosenEngine()
    {
        var (agent, platform, _) = Make("""{"reply":"Gesucht.","action":"web_search","query":"Wetter Dornbirn"}""");
        await agent.SendAsync("Wie wird das Wetter in Dornbirn?");
        Assert.Equal(["https://search.brave.com/search?q=Wetter%20Dornbirn"], platform.Urls);
    }

    [Fact]
    public async Task CloseAndBrokenJson()
    {
        var (agent, _, _) = Make("""{"reply":"Tschüss!","action":"close"}""");
        Assert.True((await agent.SendAsync("Nein danke")).Close);
        var (agent2, _, _) = Make("Das ist kein JSON");
        Assert.Equal("Das ist kein JSON", (await agent2.SendAsync("Hallo")).Spoken);
    }

    [Theory]
    [InlineData("orf.at", "https://orf.at/")]
    [InlineData("https://www.youtube.com/watch?v=1", "https://www.youtube.com/watch?v=1")]
    [InlineData("localhost", null)]
    [InlineData("hallo welt.at", null)]
    public void NormalizeUrl(string raw, string? expected) => Assert.Equal(expected, Agent.NormalizeUrl(raw));
}
