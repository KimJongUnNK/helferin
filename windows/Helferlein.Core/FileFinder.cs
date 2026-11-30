using System.Globalization;
using System.Text;

namespace Helferlein.Core;

/// <summary>Sucht Dateien nach Stichwörtern im Namen („mein Brief an die Gemeinde“) – wie Actions.findFile auf dem Mac.</summary>
public static class FileFinder
{
    public static readonly HashSet<string> KnownExtensions =
    [
        "docx", "doc", "odt", "rtf", "txt", "md", "xlsx", "xls", "ods", "csv", "pptx", "ppt", "odp", "pdf",
        "png", "jpg", "jpeg", "heic", "webp", "gif", "bmp", "tif", "tiff", "psd", "svg", "ai", "eps",
        "mp4", "mov", "m4v", "avi", "mkv", "wav", "mp3", "aiff", "m4a", "flac", "dwg", "dxf",
    ];

    private static readonly HashSet<string> StopWords =
        ["der", "die", "das", "den", "dem", "mein", "meine", "meinen", "dokument", "datei", "von", "vom", "an", "fur", "mit", "und", "ein", "eine"];

    public static string Normalize(string s)
    {
        var d = s.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var c in d)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString().Normalize(NormalizationForm.FormC);
    }

    public static List<string> SearchWords(string query) =>
        System.Text.RegularExpressions.Regex.Split(Normalize(query), @"[^\p{L}\p{N}]+")
            .Where(w => w.Length >= 2 && !StopWords.Contains(w)).ToList();

    /// <summary>Bester Treffer: meiste Stichwörter im Namen, bei Gleichstand die neueste. Leere Suche = neueste Datei im ersten Ordner.</summary>
    public static string? Find(string query, IReadOnlyList<string> roots, ISet<string>? extensions = null, int maxDepth = 4)
    {
        var exts = extensions ?? KnownExtensions;
        var words = SearchWords(query);
        var searchRoots = words.Count == 0 ? roots.Take(1) : roots;
        (int Score, DateTime Date, string Path)? best = null;
        foreach (var root in searchRoots.Where(Directory.Exists).Distinct())
        {
            foreach (var file in Walk(root, maxDepth))
            {
                var ext = Path.GetExtension(file).TrimStart('.').ToLowerInvariant();
                if (!exts.Contains(ext)) continue;
                var name = Normalize(Path.GetFileNameWithoutExtension(file));
                var score = words.Count == 0 ? 1 : words.Count(w => name.Contains(w, StringComparison.Ordinal));
                if (score == 0) continue;
                DateTime date;
                try { date = File.GetLastWriteTimeUtc(file); } catch (IOException) { date = DateTime.MinValue; }
                if (best is null || score > best.Value.Score || (score == best.Value.Score && date > best.Value.Date))
                    best = (score, date, file);
            }
        }
        return best?.Path;
    }

    private static IEnumerable<string> Walk(string root, int maxDepth)
    {
        var stack = new Stack<(string Dir, int Depth)>();
        stack.Push((root, 0));
        while (stack.Count > 0)
        {
            var (dir, depth) = stack.Pop();
            string[] files, dirs;
            try
            {
                files = Directory.GetFiles(dir);
                dirs = depth < maxDepth ? Directory.GetDirectories(dir) : [];
            }
            catch (Exception e) when (e is UnauthorizedAccessException or IOException) { continue; }
            foreach (var f in files)
                if (!Path.GetFileName(f).StartsWith('.')) yield return f;
            foreach (var d in dirs)
            {
                var n = Path.GetFileName(d);
                if (n.StartsWith('.') || n is "node_modules" or "AppData") continue;
                stack.Push((d, depth + 1));
            }
        }
    }
}
