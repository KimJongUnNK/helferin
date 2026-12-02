using Helferlein.Core;
using Xunit;

namespace Helferlein.Core.Tests;

public class CoreTests
{
    [Fact]
    public void LegacyModelMigratesToLightestModel()
    {
        Assert.Equal("qwen2.5:0.5b", Settings.FromJson("""{"model":"qwen2.5:7b"}""").Model);
        Assert.Equal("qwen2.5:7b", Settings.FromJson("""{"model":"qwen2.5:7b","settingsVersion":2}""").Model);
        Assert.Equal("gemma2:9b", Settings.FromJson("""{"model":"gemma2:9b"}""").Model);
        Assert.Equal("qwen2.5:0.5b", new Settings().Model);
        Assert.Equal("qwen2.5:0.5b", Settings.FromJson("kaputt").Model);
    }

    [Fact]
    public void SettingsRoundTripUsesMacKeys()
    {
        var s = new Settings { SearchEngine = SearchEngine.DuckDuckGo, VoiceName = "Microsoft Katja", DoubleCtrl = false };
        var json = s.ToJson();
        Assert.Contains("\"searchEngine\": \"duckDuckGo\"", json);
        Assert.Contains("\"ollamaHost\"", json);
        var back = Settings.FromJson(json);
        Assert.Equal(SearchEngine.DuckDuckGo, back.SearchEngine);
        Assert.False(back.DoubleCtrl);
        Assert.Equal("Microsoft Katja", back.VoiceName);
    }

    [Fact]
    public void ProfileRoundTrip()
    {
        var p = new Profile { FirstName = "Emil", Purposes = ["Arbeit"], PurposeNote = "Events", Style = Style.Ehrenlos };
        var back = Profile.FromJson(p.ToJson())!;
        Assert.Equal("Emil", back.FirstName);
        Assert.Equal(Style.Ehrenlos, back.Style);
        Assert.Equal("Arbeit, Events", back.PurposeText);
        Assert.Null(Profile.FromJson("""{"firstName":""}"""));
    }

    [Fact]
    public void PromptMentionsAnyProgramAndStyle()
    {
        var p = new Profile { FirstName = "Emil", Style = Style.Witzig };
        var withDocs = Prompt.System(new Settings(), p, documents: true, new DateTime(2026, 11, 30));
        Assert.Contains("IRGENDEIN Programm", withDocs);
        Assert.Contains("Montag, 30. November 2026", withDocs);
        Assert.Contains("Grußformel mit Name Emil", withDocs);
        Assert.Contains("\n- \"create_spreadsheet\"", withDocs);
        Assert.Contains(Style.Witzig.Instruction(), withDocs);
        var noDocs = Prompt.System(new Settings(), p, documents: false);
        Assert.DoesNotContain("create_document", noDocs);
        Assert.Contains("Dokument-Werkzeug fehlt", noDocs);
    }

    [Fact]
    public void ParseStartAppsAcceptsListAndSingleObject()
    {
        var list = AppCatalog.ParseStartApps("""[{"Name":"Rechner","AppID":"Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"},{"Name":"Spotify","AppID":"Spotify.exe"},{"Name":"","AppID":"x"}]""");
        Assert.Equal(2, list.Count);
        Assert.Equal(LaunchKind.AppsFolder, list[0].Kind);
        Assert.Single(AppCatalog.ParseStartApps("""{"Name":"Editor","AppID":"notepad"}"""));
        Assert.Empty(AppCatalog.ParseStartApps(""));
    }

    [Fact]
    public void MergeDropsDuplicatesAndUninstallers()
    {
        var merged = AppCatalog.Merge([
            new("Spotify", LaunchKind.Path, "a.lnk"),
            new("spotify", LaunchKind.AppsFolder, "b"),
            new("Spotify deinstallieren", LaunchKind.Path, "c.lnk"),
            new("Uninstall Steam", LaunchKind.Path, "d.lnk"),
            new("Steam", LaunchKind.Path, "e.lnk"),
        ]);
        Assert.Equal(["Spotify", "Steam"], merged.Select(m => m.Name));
        Assert.Equal("a.lnk", merged[0].Target);
    }

    [Fact]
    public void CacheRoundTrip()
    {
        var apps = new List<AppEntry> { new("Rechner", LaunchKind.AppsFolder, "calc") { Aliases = ["calc"] } };
        var back = AppCatalog.Deserialize(AppCatalog.Serialize(apps));
        Assert.Equal("Rechner", back[0].Name);
        Assert.Equal(LaunchKind.AppsFolder, back[0].Kind);
        Assert.Equal(["calc"], back[0].Aliases);
        Assert.Empty(AppCatalog.Deserialize("kaputt"));
    }

    [Theory]
    [InlineData("Taschenrechner", "Calculator")]
    [InlineData("Einstellungen", "Settings")]
    [InlineData("Explorer", "File Explorer")]
    [InlineData("Finder", "File Explorer")]
    [InlineData("VS Code", "Visual Studio Code")]
    [InlineData("Word", "Microsoft Word")]
    [InlineData("Excel", "GridCraft")]
    [InlineData("Taskmanager", "Task Manager")]
    public void AliasesWorkOnEnglishWindows(string spoken, string expected)
    {
        var apps = new[] { "Calculator", "Settings", "File Explorer", "Visual Studio Code", "Microsoft Word", "GridCraft", "Task Manager", "Notepad" }
            .Select(n => new AppEntry(n, LaunchKind.AppsFolder, n)).ToList();
        Assert.Equal(expected, AppCatalog.Match(spoken, apps)?.Name);
    }

    [Fact]
    public void ExeAliasesAreSearchable()
    {
        var apps = new List<AppEntry> { new("Google Chrome", LaunchKind.Path, "chrome.lnk") { Aliases = ["chrome"] } };
        Assert.Equal("Google Chrome", AppCatalog.Match("chrome", apps)?.Name);
        Assert.Null(AppCatalog.Match("firefox", apps));
    }

    [Fact]
    public void FileFinderPicksBestNameThenNewest()
    {
        var dir = Path.Combine(Path.GetTempPath(), "hf-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Path.Combine(dir, "sub"));
        try
        {
            File.WriteAllText(Path.Combine(dir, "Brief an die Gemeinde.docx"), "x");
            File.WriteAllText(Path.Combine(dir, "sub", "Gemeinde Protokoll.pdf"), "x");
            File.WriteAllText(Path.Combine(dir, "Einkaufsliste.xlsx"), "x");
            File.SetLastWriteTimeUtc(Path.Combine(dir, "Einkaufsliste.xlsx"), DateTime.UtcNow.AddMinutes(5));
            Assert.EndsWith("Brief an die Gemeinde.docx", FileFinder.Find("meinen Brief an die Gemeinde", [dir]));
            Assert.EndsWith("Gemeinde Protokoll.pdf", FileFinder.Find("Protokoll Gemeinde", [dir]));
            Assert.EndsWith("Einkaufsliste.xlsx", FileFinder.Find("", [dir]));
            Assert.Null(FileFinder.Find("Steuererklärung", [dir]));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void StylesHaveAllTexts()
    {
        foreach (var s in Enum.GetValues<Style>())
        {
            Assert.Contains("Emil", s.Greeting("Emil", "Hallo"));
            Assert.Contains("Emil", s.Reprompt("Emil"));
            Assert.Contains("Spotify", s.Opened("Spotify"));
            Assert.NotEmpty(s.Label());
        }
        Assert.Equal("Guten Morgen", StyleText.TimeGreeting(new DateTime(2026, 1, 1, 8, 0, 0)));
        Assert.Equal("Guten Abend", StyleText.TimeGreeting(new DateTime(2026, 1, 1, 22, 0, 0)));
    }

    [Fact]
    public void ModelSizes()
    {
        Assert.Equal("0,4 GB", OllamaClient.ApproxSize("qwen2.5:0.5b"));
        Assert.Equal("einige GB", OllamaClient.ApproxSize("irgendwas"));
        Assert.Equal("qwen2.5:0.5b", OllamaClient.RecommendedModels[0].Name);
    }
}
