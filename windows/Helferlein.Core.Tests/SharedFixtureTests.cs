using System.Text.Json;
using Helferlein.Core;
using Xunit;

namespace Helferlein.Core.Tests;

/// <summary>Dieselben Testfälle wie die Mac-Version (Tests/Fixtures/*.json).</summary>
public class SharedFixtureTests
{
    private static JsonElement Fixture(string name) =>
        JsonDocument.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "fixtures", name))).RootElement;

    public static IEnumerable<object?[]> MatchingCases()
    {
        foreach (var c in Fixture("app-matching.json").GetProperty("cases").EnumerateArray())
            yield return [c.GetProperty("query").GetString()!, c.GetProperty("expect").ValueKind == JsonValueKind.Null ? null : c.GetProperty("expect").GetString()];
    }

    public static IEnumerable<object?[]> IntentCases()
    {
        foreach (var c in Fixture("quick-intent.json").GetProperty("cases").EnumerateArray())
        {
            var kind = c.GetProperty("kind").ValueKind == JsonValueKind.Null ? null : c.GetProperty("kind").GetString();
            var target = c.TryGetProperty("target", out var t) ? t.GetString() : null;
            yield return [c.GetProperty("text").GetString()!, kind, target];
        }
    }

    [Theory]
    [MemberData(nameof(MatchingCases))]
    public void Matching(string query, string? expect)
    {
        var apps = Fixture("app-matching.json").GetProperty("apps").EnumerateArray().Select(a => a.GetString()!).ToList();
        var hit = AppMatcher.BestIndex(query, apps) is { } b ? apps[b.Index] : null;
        Assert.Equal(expect, hit);
    }

    [Theory]
    [MemberData(nameof(IntentCases))]
    public void Intent(string text, string? kind, string? target)
    {
        var result = QuickIntent.Parse(text);
        if (kind is null) { Assert.Null(result); return; }
        Assert.NotNull(result);
        Assert.Equal(kind == "app" ? QuickKind.App : QuickKind.Website, result!.Kind);
        Assert.Equal(target, result.Target);
    }

    [Fact]
    public void NormalizeAndDistance()
    {
        Assert.Equal("bucherstrasse2", AppMatcher.Normalize("Bücher & Straße 2"));
        Assert.Equal(["adobe", "photoshop", "2025"], AppMatcher.Tokens("Adobe Photoshop 2025"));
        Assert.Equal(2, AppMatcher.Levenshtein("spotifei", "spotify"));
    }
}
