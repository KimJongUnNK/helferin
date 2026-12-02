using System.Globalization;
using System.Text;

namespace Helferlein.Core;

/// <summary>
/// Findet zu einem gesprochenen Programmnamen die passende installierte App.
/// Rechnet exakt wie AppMatcher.swift (Mac). Beide werden gegen Tests/Fixtures/app-matching.json geprüft.
/// </summary>
public static class AppMatcher
{
    /// <summary>Ab dieser Punktzahl gilt ein Treffer.</summary>
    public const int MinScore = 60;

    /// <summary>Kleinbuchstaben, ohne Akzente, ß → ss, nur Buchstaben und Ziffern (ASCII).</summary>
    public static string Normalize(string s)
    {
        var sb = new StringBuilder();
        foreach (var c in Fold(s))
            if (IsAsciiAlnum(c)) sb.Append(c);
        return sb.ToString();
    }

    public static List<string> Tokens(string s)
    {
        var result = new List<string>();
        var sb = new StringBuilder();
        foreach (var c in Fold(s))
        {
            if (IsAsciiAlnum(c)) { sb.Append(c); continue; }
            if (sb.Length > 0) { result.Add(sb.ToString()); sb.Clear(); }
        }
        if (sb.Length > 0) result.Add(sb.ToString());
        return result;
    }

    private static bool IsAsciiAlnum(char c) => c is >= 'a' and <= 'z' or >= '0' and <= '9';

    private static string Fold(string s)
    {
        var lower = s.ToLowerInvariant().Replace("ß", "ss");
        var decomposed = lower.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    /// <summary>0 = passt nicht, 100 = exakt.</summary>
    public static int Score(string query, string name)
    {
        var q = Normalize(query);
        var n = Normalize(name);
        if (q.Length < 2 || n.Length == 0) return 0;
        if (q == n) return 100;

        var qt = Tokens(query);
        var nt = Tokens(name);
        // Versionsnummern weg: „Adobe Photoshop 2025“ → „adobephotoshop“
        var nCore = string.Concat(nt.Where(t => !t.All(char.IsAsciiDigit)));
        if (nCore.Length > 0 && q == nCore) return 98;
        if (qt.Count == 1 && nt.Contains(q)) return 92;
        if (q.Length >= 3 && n.StartsWith(q, StringComparison.Ordinal)) return 90;
        var wordTokens = qt.Where(t => t.Length >= 2).ToList();
        if (wordTokens.Count > 0 && wordTokens.All(t =>
                nt.Any(x => x == t || (t.Length >= 3 && x.StartsWith(t, StringComparison.Ordinal)))))
            return 85;
        if (q.Length >= 4 && n.Contains(q, StringComparison.Ordinal)) return 75;
        if (n.Length >= 4 && qt.Count <= 2 && q.Contains(n, StringComparison.Ordinal)) return 70;

        var best = 0.0;
        foreach (var candidate in new[] { n, nCore }.Concat(nt.Where(t => t.Length >= 4)))
            if (candidate.Length > 0) best = Math.Max(best, Similarity(q, candidate));
        return best >= 0.74 ? (int)(best * 85) : 0;
    }

    /// <summary>Bester Treffer (Index in names) oder null. Gleichstand: kürzerer Name gewinnt, dann der erste.</summary>
    public static (int Index, int Score)? BestIndex(string query, IReadOnlyList<string> names, int minScore = MinScore)
    {
        (int Index, int Score, int Length)? best = null;
        for (var i = 0; i < names.Count; i++)
        {
            var s = Score(query, names[i]);
            if (s < minScore) continue;
            var len = Normalize(names[i]).Length;
            if (best is null || s > best.Value.Score || (s == best.Value.Score && len < best.Value.Length))
                best = (i, s, len);
        }
        return best is { } b ? (b.Index, b.Score) : null;
    }

    public static double Similarity(string a, string b)
    {
        var longest = Math.Max(a.Length, b.Length);
        return longest == 0 ? 1 : 1 - (double)Levenshtein(a, b) / longest;
    }

    public static int Levenshtein(string a, string b)
    {
        if (a.Length == 0) return b.Length;
        if (b.Length == 0) return a.Length;
        var prev = new int[b.Length + 1];
        var cur = new int[b.Length + 1];
        for (var j = 0; j <= b.Length; j++) prev[j] = j;
        for (var i = 1; i <= a.Length; i++)
        {
            cur[0] = i;
            for (var j = 1; j <= b.Length; j++)
                cur[j] = Math.Min(Math.Min(prev[j] + 1, cur[j - 1] + 1), prev[j - 1] + (a[i - 1] == b[j - 1] ? 0 : 1));
            (prev, cur) = (cur, prev);
        }
        return prev[b.Length];
    }
}
