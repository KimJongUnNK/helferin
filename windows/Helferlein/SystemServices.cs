using System.Diagnostics;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Helferlein;

/// <summary>Ollama (die lokale KI) unter Windows finden, starten und bei Bedarf installieren.</summary>
public static class OllamaWindows
{
    public static readonly Uri DownloadUrl = new("https://ollama.com/download/OllamaSetup.exe");

    public static string? ExePath
    {
        get
        {
            var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var programFiles = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            var candidates = new[]
            {
                Path.Combine(local, "Programs", "Ollama", "ollama.exe"),
                Path.Combine(programFiles, "Ollama", "ollama.exe"),
            };
            var hit = candidates.FirstOrDefault(File.Exists);
            if (hit is not null) return hit;
            foreach (var dir in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
            {
                try
                {
                    var p = Path.Combine(dir.Trim(), "ollama.exe");
                    if (File.Exists(p)) return p;
                }
                catch (ArgumentException) { }
            }
            return null;
        }
    }

    public static bool IsInstalled => ExePath is not null;

    /// <summary>„ollama serve“ unsichtbar starten.</summary>
    public static bool StartServer()
    {
        if (ExePath is not { } exe) return false;
        try
        {
            Process.Start(new ProcessStartInfo(exe, "serve") { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden });
            return true;
        }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    /// <summary>Lädt den offiziellen Installer und installiert still für den aktuellen Benutzer (kein Admin nötig).</summary>
    public static async Task InstallAsync(IProgress<string> status, CancellationToken ct)
    {
        var setup = Path.Combine(Path.GetTempPath(), "OllamaSetup.exe");
        using (var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) })
        {
            status.Report("Lade das KI-Programm Ollama …");
            using var resp = await http.GetAsync(DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct);
            resp.EnsureSuccessStatusCode();
            var total = resp.Content.Headers.ContentLength ?? 0;
            await using var src = await resp.Content.ReadAsStreamAsync(ct);
            await using var dst = File.Create(setup);
            var buffer = new byte[81920];
            long done = 0;
            int read;
            var lastReport = DateTime.MinValue;
            while ((read = await src.ReadAsync(buffer, ct)) > 0)
            {
                await dst.WriteAsync(buffer.AsMemory(0, read), ct);
                done += read;
                if (total > 0 && DateTime.UtcNow - lastReport > TimeSpan.FromMilliseconds(300))
                {
                    lastReport = DateTime.UtcNow;
                    status.Report($"Lade Ollama … {done * 100 / total} %");
                }
            }
        }
        status.Report("Installiere Ollama …");
        using var p = Process.Start(new ProcessStartInfo(setup, "/VERYSILENT /NORESTART /SUPPRESSMSGBOXES /SP-") { UseShellExecute = true })
                      ?? throw new InvalidOperationException("Installer startet nicht.");
        await p.WaitForExitAsync(ct);
        try { File.Delete(setup); } catch (IOException) { }
        if (!IsInstalled) throw new InvalidOperationException("Ollama wurde nicht installiert (Code " + p.ExitCode + ").");
    }

    /// <summary>Alle Ollama-Prozesse beenden (für „Alles neu starten“).</summary>
    public static void Stop()
    {
        foreach (var name in new[] { "ollama", "ollama app", "ollama_llama_server" })
            foreach (var proc in Process.GetProcessesByName(name))
            {
                try { proc.Kill(true); } catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception) { }
                proc.Dispose();
            }
    }
}

/// <summary>Beim Anmelden starten (HKCU\…\Run – kein Admin nötig).</summary>
public static class Autostart
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string Name = "Helferlein";

    public static bool IsEnabled
    {
        get
        {
            using var k = Registry.CurrentUser.OpenSubKey(RunKey);
            return k?.GetValue(Name) is string v && v.Contains(Environment.ProcessPath ?? "\0", StringComparison.OrdinalIgnoreCase);
        }
    }

    public static void Set(bool enabled)
    {
        using var k = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled && Environment.ProcessPath is { } exe) k.SetValue(Name, $"\"{exe}\" --autostart");
        else k.DeleteValue(Name, false);
    }
}

/// <summary>
/// Strg zweimal kurz drücken – in jedem Programm. Globaler Tastatur-Hook, zählt nur Strg ohne andere Tasten dazwischen
/// (Strg+C, Strg+V lösen also nichts aus). Gegenstück zu ⌘⌘ auf dem Mac.
/// </summary>
public sealed class DoubleCtrlHook : IDisposable
{
    private const int WhKeyboardLl = 13, WmKeyDown = 0x100, WmKeyUp = 0x101, WmSysKeyDown = 0x104, WmSysKeyUp = 0x105;
    private const int VkLControl = 0xA2, VkRControl = 0xA3, VkControl = 0x11;
    private static readonly TimeSpan Window = TimeSpan.FromMilliseconds(450);

    private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr SetWindowsHookEx(int idHook, HookProc fn, IntPtr hMod, uint threadId);

    [DllImport("user32.dll")]
    private static extern bool UnhookWindowsHookEx(IntPtr hook);

    [DllImport("user32.dll")]
    private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)]
    private static extern IntPtr GetModuleHandle(string? name);

    private readonly HookProc _proc;
    private IntPtr _hook;
    private DateTime _lastCtrlUp = DateTime.MinValue;
    private bool _ctrlDown, _otherKey;

    public event Action? Triggered;

    public DoubleCtrlHook() => _proc = Callback;

    public bool Enabled
    {
        get => _hook != IntPtr.Zero;
        set
        {
            if (value == Enabled) return;
            if (value) _hook = SetWindowsHookEx(WhKeyboardLl, _proc, GetModuleHandle(null), 0);
            else { UnhookWindowsHookEx(_hook); _hook = IntPtr.Zero; }
        }
    }

    private IntPtr Callback(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            var vk = Marshal.ReadInt32(lParam);
            var msg = (int)wParam;
            var isCtrl = vk is VkLControl or VkRControl or VkControl;
            if (msg is WmKeyDown or WmSysKeyDown)
            {
                if (isCtrl) { if (!_ctrlDown) { _ctrlDown = true; _otherKey = false; } }
                else { _otherKey = true; _lastCtrlUp = DateTime.MinValue; }
            }
            else if (msg is WmKeyUp or WmSysKeyUp && isCtrl)
            {
                _ctrlDown = false;
                if (!_otherKey)
                {
                    var now = DateTime.UtcNow;
                    if (now - _lastCtrlUp < Window) { _lastCtrlUp = DateTime.MinValue; Triggered?.Invoke(); }
                    else _lastCtrlUp = now;
                }
            }
        }
        return CallNextHookEx(_hook, code, wParam, lParam);
    }

    public void Dispose() => Enabled = false;
}
