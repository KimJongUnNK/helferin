using Helferlein.Core;

namespace Helferlein;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        if (args.Length >= 2 && args[0] == "--selftest")
            return SelfTest.Run(args[1], launch: args.Contains("--launch"));

        // Nur eine Instanz. Nach „Alles neu starten“ kurz warten, bis die alte weg ist.
        using var mutex = new Mutex(true, @"Local\Helferlein-Einzelinstanz", out var first);
        if (!first && !(args.Contains("--restarted") && mutex.WaitOne(TimeSpan.FromSeconds(8))))
        {
            SignalExisting();
            return 0;
        }
        ApplicationConfiguration.Initialize();
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);
        Application.ThreadException += (_, e) => MessageBox.Show(e.Exception.Message, "Helferlein – Fehler");
        Application.Run(new TrayApp(args.Contains("--autostart")));
        return 0;
    }

    /// <summary>Zweiter Start (z. B. Doppelklick) → das laufende Helferlein öffnet sein Fenster.</summary>
    private static void SignalExisting()
    {
        try
        {
            using var e = EventWaitHandle.OpenExisting(TrayApp.ShowEventName);
            e.Set();
        }
        catch (WaitHandleCannotBeOpenedException) { }
    }
}

/// <summary>Läuft unsichtbar im Tray (unten rechts neben der Uhr). Klick = Fenster, Rechtsklick = Menü.</summary>
public sealed class TrayApp : ApplicationContext
{
    public const string ShowEventName = @"Local\Helferlein-Zeigen";

    private readonly SynchronizationContext _ui;
    private readonly Assistant _a;
    private readonly NotifyIcon _tray;
    private readonly ChatForm _chat;
    private readonly DoubleCtrlHook _hook = new();
    private readonly EventWaitHandle _showEvent = new(false, EventResetMode.AutoReset, ShowEventName);
    private SettingsForm? _settings;
    private bool _ready;

    public TrayApp(bool autostart)
    {
        _ui = SynchronizationContext.Current ?? new WindowsFormsSynchronizationContext();
        _a = new Assistant(_ui);
        _chat = new ChatForm(_a);
        _chat.OpenSettings += ShowSettings;
        _a.CloseRequested += () => _chat.Hide();
        _a.Changed += () => _hook.Enabled = _a.Settings.DoubleCtrl && _ready;

        var menu = new ContextMenuStrip();
        menu.Items.Add("Helferlein öffnen", null, (_, _) => ShowChat());
        menu.Items.Add("Zuhören (Strg Strg)", null, (_, _) => ListenNow());
        menu.Items.Add("Einstellungen …", null, (_, _) => ShowSettings());
        menu.Items.Add("Programme neu einlesen", null, (_, _) => WindowsApps.Shared.RefreshInBackground());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Beenden", null, (_, _) => ExitThread());
        _tray = new NotifyIcon { Icon = Theme.AppIcon, Text = "Helferlein", Visible = true, ContextMenuStrip = menu };
        _tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowChat(); };

        _hook.Triggered += ListenNow;
        WindowsApps.Shared.Start();

        // Zweiter Start → Fenster zeigen
        var wait = new Thread(() =>
        {
            while (_showEvent.WaitOne()) _ui.Post(_ => ShowChat(), null);
        }) { IsBackground = true };
        wait.Start();

        _ui.Post(async _ => await StartAsync(autostart), null);
    }

    private async Task StartAsync(bool autostart)
    {
        // 1. Vorbereitung (Ollama, Modell) – beim ersten Mal mit Fenster
        if (!await SetupForm.IsReadyAsync(_a))
        {
            using var setup = new SetupForm(_a);
            setup.ShowDialog();
            if (!setup.Ready)
            {
                _tray.ShowBalloonTip(5000, "Helferlein", "Die Vorbereitung ist noch nicht fertig. Klick aufs Symbol, um es nochmal zu versuchen.", ToolTipIcon.Warning);
                return;
            }
        }
        // 2. Einrichtung beim allerersten Start
        if (_a.NeedsOnboarding && !RunOnboarding()) return;
        if (_a.Settings.Autostart && !Autostart.IsEnabled) Autostart.Set(true);

        _ready = true;
        _hook.Enabled = _a.Settings.DoubleCtrl;
        _a.Start();
        if (!autostart || _a.Settings.GreetOnLogin)
        {
            _chat.ShowNearTray();
            _a.Greet();
        }
    }

    private bool RunOnboarding()
    {
        using var form = new OnboardingForm(_a, _a.Profile);
        if (form.ShowDialog() != DialogResult.OK || form.Result is null) return !_a.NeedsOnboarding;
        _a.SaveProfile(form.Result);
        if (_a.Settings.Autostart) Autostart.Set(true);
        return true;
    }

    private async void ShowChat()
    {
        if (!_ready) { await StartAsync(autostart: false); return; }
        _chat.ShowNearTray();
        _a.Reopened();
    }

    private void ListenNow()
    {
        if (!_ready) return;
        _chat.ShowNearTray();
        _a.ActivateVoice();
    }

    private void ShowSettings()
    {
        if (_settings is { IsDisposed: false }) { _settings.Activate(); return; }
        _settings = new SettingsForm(_a, () =>
        {
            if (RunOnboarding()) { _chat.ShowNearTray(); _a.Greet(); }
        });
        _settings.Show();
    }

    protected override void ExitThreadCore()
    {
        _hook.Dispose();
        _tray.Visible = false;
        _tray.Dispose();
        _a.Dispose();
        base.ExitThreadCore();
    }
}
