using System.Diagnostics;
using Helferlein.Core;

namespace Helferlein;

/// <summary>Einstellungsfenster – gleiche Bereiche wie auf dem Mac. Jede Änderung gilt sofort.</summary>
public sealed class SettingsForm : Form
{
    private readonly Assistant _a;
    private readonly Action _editProfile;

    public SettingsForm(Assistant a, Action editProfile)
    {
        _a = a;
        _editProfile = editProfile;
        Text = "Helferlein – Einstellungen";
        Icon = Theme.AppIcon;
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(640, 600);
        MinimumSize = new Size(560, 480);
        Font = Theme.Body;

        var tabs = new TabControl { Dock = DockStyle.Fill };
        tabs.TabPages.Add(Page("Profil & Stil", ProfilePane()));
        tabs.TabPages.Add(Page("Programme", AppsPane()));
        tabs.TabPages.Add(Page("Stimme", VoicePane()));
        tabs.TabPages.Add(Page("Zuhören", ListenPane()));
        tabs.TabPages.Add(Page("KI-Modell", ModelPane()));
        tabs.TabPages.Add(Page("Dokumente", DocsPane()));
        tabs.TabPages.Add(Page("System & Hilfe", SystemPane()));
        Controls.Add(tabs);
    }

    // ── Bausteine ───────────────────────────────────────────────────────

    private static TabPage Page(string title, Control content)
    {
        var page = new TabPage(title) { Padding = new Padding(12), AutoScroll = true };
        content.Dock = DockStyle.Top;
        page.Controls.Add(content);
        return page;
    }

    private static FlowLayoutPanel Stack() => new()
    {
        FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
    };

    private static Label Heading(string t) => new() { Text = t, Font = Theme.Title, AutoSize = true, Margin = new Padding(0, 12, 0, 4) };

    private static Label Hint(string t) => new() { Text = t, AutoSize = true, MaximumSize = new Size(560, 0), ForeColor = Color.DimGray, Font = Theme.Small };

    private static FlowLayoutPanel Row(params Control[] controls)
    {
        var r = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 2, 0, 2) };
        foreach (var c in controls) { c.Anchor = AnchorStyles.Left; r.Controls.Add(c); }
        return r;
    }

    private static Label L(string t) => new() { Text = t, AutoSize = true, Padding = new Padding(0, 6, 6, 0) };

    private CheckBox Check(string text, bool value, Action<Settings, bool> set)
    {
        var cb = new CheckBox { Text = text, Checked = value, AutoSize = true };
        cb.CheckedChanged += (_, _) => _a.UpdateSettings(s => set(s, cb.Checked));
        return cb;
    }

    private NumericUpDown Number(decimal value, decimal min, decimal max, decimal step, int decimals, Action<Settings, decimal> set)
    {
        var n = new NumericUpDown { Minimum = min, Maximum = max, Increment = step, DecimalPlaces = decimals, Width = 80 };
        n.Value = Math.Clamp(value, min, max);
        n.ValueChanged += (_, _) => _a.UpdateSettings(s => set(s, n.Value));
        return n;
    }

    // ── Bereiche ────────────────────────────────────────────────────────

    private Control ProfilePane()
    {
        var p = Stack();
        p.Controls.Add(Heading("Profil"));
        p.Controls.Add(L($"Vorname: {_a.Profile?.FirstName ?? "–"}"));
        p.Controls.Add(L($"Wofür: {(_a.Profile?.PurposeText is { Length: > 0 } t ? t : "–")}"));
        var edit = Theme.SecondaryButton("Einrichtung neu durchgehen …");
        edit.Click += (_, _) => { _editProfile(); Close(); };
        p.Controls.Add(edit);

        p.Controls.Add(Heading("Sprechstil"));
        var style = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 360 };
        foreach (var s in Enum.GetValues<Style>()) style.Items.Add($"{s.Emoji()} {s.Label()} – {s.Detail()}");
        style.SelectedIndex = (int)(_a.Profile?.Style ?? Style.Casual);
        style.SelectedIndexChanged += (_, _) =>
        {
            if (_a.Profile is not { } prof) return;
            prof.Style = (Style)style.SelectedIndex;
            _a.SaveProfile(prof);
        };
        var listen = Theme.SecondaryButton("🔊 Probehören");
        listen.Click += (_, _) => _a.PreviewVoice((Style)style.SelectedIndex);
        p.Controls.Add(Row(style, listen));
        p.Controls.Add(Hint("Ehrenlos roastet dich liebevoll – Dokumente bleiben trotzdem seriös."));
        return p;
    }

    private Control AppsPane()
    {
        var p = Stack();
        p.Controls.Add(Heading("Jedes Programm öffnen"));
        var count = L($"{WindowsApps.Shared.Count} Programme gefunden");
        var reload = Theme.SecondaryButton("Neu einlesen");
        var list = new ListBox { Width = 520, Height = 220, Font = Theme.Small };
        var search = new TextBox { Width = 360, PlaceholderText = "Suchen, z. B. „Spotify“ oder „Rechner“" };
        void Fill()
        {
            list.BeginUpdate();
            list.Items.Clear();
            var q = search.Text.Trim();
            IEnumerable<AppEntry> apps = WindowsApps.Shared.All.OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase);
            if (q.Length > 0)
                apps = AppCatalog.Match(q, WindowsApps.Shared.All) is { } best
                    ? new[] { best }.Concat(apps.Where(x => x != best && AppMatcher.Score(q, x.Name) >= 60))
                    : apps.Where(x => AppMatcher.Score(q, x.Name) >= 60);
            foreach (var x in apps) list.Items.Add(x);
            list.DisplayMember = nameof(AppEntry.Name);
            list.EndUpdate();
            count.Text = $"{WindowsApps.Shared.Count} Programme gefunden";
        }
        reload.Click += async (_, _) =>
        {
            reload.Enabled = false;
            count.Text = "Lese Programme ein …";
            await Task.Run(WindowsApps.Shared.Reload);
            Fill();
            reload.Enabled = true;
        };
        search.TextChanged += (_, _) => Fill();
        var test = Theme.SecondaryButton("Testen (öffnen)");
        test.Click += (_, _) =>
        {
            if (list.SelectedItem is AppEntry app && WindowsApps.Launch(app) is { } hint) MessageBox.Show(this, hint, "Helferlein");
        };
        p.Controls.Add(Row(count, reload));
        p.Controls.Add(Row(search, test));
        p.Controls.Add(list);
        p.Controls.Add(Hint("Sag einfach „Öffne Spotify“, „Mach den Rechner auf“ oder „Starte Word“. Eindeutige Befehle öffnet Helferlein sofort, ganz ohne KI. Neu installierte Programme findet er automatisch."));
        Fill();

        p.Controls.Add(Heading("Internet"));
        var browser = new ComboBox { Width = 220, Text = _a.Settings.Browser };
        browser.Items.AddRange(["Standard", "Brave", "Microsoft Edge", "Google Chrome", "Firefox"]);
        browser.TextChanged += (_, _) => _a.UpdateSettings(s => s.Browser = browser.Text.Trim());
        var engine = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 220 };
        foreach (var e in Enum.GetValues<SearchEngine>()) engine.Items.Add(e);
        engine.SelectedItem = _a.Settings.SearchEngine;
        engine.SelectedIndexChanged += (_, _) => _a.UpdateSettings(s => s.SearchEngine = (SearchEngine)engine.SelectedItem!);
        p.Controls.Add(Row(L("Browser"), browser));
        p.Controls.Add(Row(L("Suchmaschine"), engine));
        return p;
    }

    private Control VoicePane()
    {
        var p = Stack();
        p.Controls.Add(Heading("Stimme"));
        var voice = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 340 };
        voice.Items.Add("Automatisch (beste deutsche Stimme)");
        foreach (var n in Voice.AllVoiceNames()) voice.Items.Add(n);
        voice.SelectedItem = string.IsNullOrEmpty(_a.Settings.VoiceName) ? voice.Items[0] : _a.Settings.VoiceName;
        if (voice.SelectedIndex < 0) voice.SelectedIndex = 0;
        voice.SelectedIndexChanged += (_, _) =>
            _a.UpdateSettings(s => s.VoiceName = voice.SelectedIndex <= 0 ? "" : (string)voice.SelectedItem!);
        var listen = Theme.SecondaryButton("🔊 Probehören");
        listen.Click += (_, _) => _a.PreviewVoice();
        p.Controls.Add(Row(voice, listen));
        p.Controls.Add(Hint("Mehr Stimmen: Windows-Einstellungen › Zeit und Sprache › Sprache › Deutsch › Optionen. Natürlicher klingen die Stimmen aus „Sprachausgabe“ (Narrator)."));

        var rate = new TrackBar { Minimum = -10, Maximum = 10, Value = _a.Settings.SpeechRate, Width = 260, TickFrequency = 2 };
        rate.ValueChanged += (_, _) => _a.UpdateSettings(s => s.SpeechRate = rate.Value);
        p.Controls.Add(Row(L("Tempo (0 = vom Stil)"), rate));
        var volume = new TrackBar { Minimum = 0, Maximum = 100, Value = _a.Settings.VoiceVolume, Width = 260, TickFrequency = 10 };
        volume.ValueChanged += (_, _) => _a.UpdateSettings(s => s.VoiceVolume = volume.Value);
        p.Controls.Add(Row(L("Lautstärke"), volume));
        return p;
    }

    private Control ListenPane()
    {
        var p = Stack();
        var s = _a.Settings;
        p.Controls.Add(Heading("Zuhören"));
        p.Controls.Add(Check("Strg zweimal drücken = Helferlein hört zu (in jedem Programm)", s.DoubleCtrl, (x, v) => x.DoubleCtrl = v));
        p.Controls.Add(Check("Beim Anmelden begrüßen", s.GreetOnLogin, (x, v) => x.GreetOnLogin = v));
        var mode = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
        mode.Items.AddRange(["Sprechen", "Tippen (leise)"]);
        mode.SelectedIndex = s.StartMode == StartMode.Voice ? 0 : 1;
        mode.SelectedIndexChanged += (_, _) => _a.UpdateSettings(x => x.StartMode = mode.SelectedIndex == 0 ? StartMode.Voice : StartMode.Text);
        p.Controls.Add(Row(L("Starten mit"), mode));
        p.Controls.Add(Row(L("Pause bis Satzende (Sek.)"), Number((decimal)s.SilenceSeconds, 0.5m, 4, 0.1m, 1, (x, v) => x.SilenceSeconds = (double)v)));
        p.Controls.Add(Row(L("Stille bis zur Nachfrage (Sek.)"), Number((decimal)s.NoSpeechSeconds, 3, 30, 1, 0, (x, v) => x.NoSpeechSeconds = (double)v)));
        p.Controls.Add(Row(L("Wie oft nachfragen"), Number(s.MaxReprompts, 0, 3, 1, 0, (x, v) => x.MaxReprompts = (int)v)));

        p.Controls.Add(Heading("Spracherkennung"));
        var rec = Voice.BestRecognizer();
        p.Controls.Add(L(rec is null ? "⚠ Keine Spracherkennung installiert – Tippen geht immer." : $"✅ {rec.Culture.DisplayName}"));
        var open = Theme.SecondaryButton("Spracheinstellungen öffnen");
        open.Click += (_, _) => Process.Start(new ProcessStartInfo("ms-settings:speech") { UseShellExecute = true });
        var mic = Theme.SecondaryButton("Mikrofon-Datenschutz");
        mic.Click += (_, _) => Process.Start(new ProcessStartInfo("ms-settings:privacy-microphone") { UseShellExecute = true });
        p.Controls.Add(Row(open, mic));
        return p;
    }

    private Control ModelPane()
    {
        var p = Stack();
        var status = Hint("");
        var active = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 300 };
        var models = Stack();
        async Task RefreshModels()
        {
            var installed = await _a.Llm.InstalledModelsAsync();
            active.BeginUpdate();
            active.Items.Clear();
            foreach (var m in installed) active.Items.Add(m.Name);
            if (!active.Items.Contains(_a.Settings.Model)) active.Items.Add(_a.Settings.Model);
            active.SelectedItem = _a.Settings.Model;
            active.EndUpdate();
            models.Controls.Clear();
            foreach (var m in OllamaClient.RecommendedModels)
            {
                var have = installed.Any(i => i.Name == m.Name);
                var name = new Label { Text = m.Name, Width = 130, Font = new Font("Consolas", 10f), Padding = new Padding(0, 6, 0, 0) };
                var info = new Label { Text = m.Info, Width = 280, Padding = new Padding(0, 6, 0, 0), ForeColor = Color.DimGray };
                Control action;
                if (have) action = new Label { Text = "geladen ✓", ForeColor = Color.Green, AutoSize = true, Padding = new Padding(0, 6, 0, 0) };
                else
                {
                    var load = Theme.SecondaryButton("Laden");
                    var model = m.Name;
                    load.Click += async (_, _) =>
                    {
                        load.Enabled = false;
                        var s = _a.Settings.Clone();
                        s.Model = model;
                        try
                        {
                            await _a.NewClient(s).PullAsync((f, t) => BeginInvoke(() => status.Text = $"{model}: {(f >= 0 ? $"{f:P0} · " : "")}{t}"));
                            _a.UpdateSettings(x => x.Model = model);
                            status.Text = $"{model} geladen und aktiv.";
                        }
                        catch (Exception e) when (e is HttpRequestException or InvalidOperationException) { status.Text = "Fehler: " + e.Message; }
                        await RefreshModels();
                    };
                    action = load;
                }
                models.Controls.Add(Row(name, info, action));
            }
        }
        active.SelectedIndexChanged += (_, _) =>
        {
            if (active.SelectedItem is string m && m != _a.Settings.Model)
            {
                _a.UpdateSettings(s => s.Model = m);
                _ = _a.Llm.WarmUpAsync();
            }
        };

        p.Controls.Add(Heading("Aktives Modell"));
        p.Controls.Add(active);
        p.Controls.Add(Hint("Standard ist qwen2.5:0.5b – das leichteste und schnellste Modell. Programme öffnen geht meist ganz ohne KI. Für schönere Briefe und Präsentationen ein größeres Modell laden."));
        p.Controls.Add(Heading("Modelle laden"));
        p.Controls.Add(models);
        p.Controls.Add(status);

        p.Controls.Add(Heading("Antworten"));
        var temp = new TrackBar { Minimum = 0, Maximum = 10, Value = (int)Math.Round(_a.Settings.Temperature * 10), Width = 240 };
        temp.ValueChanged += (_, _) => _a.UpdateSettings(s => s.Temperature = temp.Value / 10.0);
        p.Controls.Add(Row(L("genau"), temp, L("kreativ")));
        var len = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 240 };
        foreach (var l in Enum.GetValues<AnswerLength>()) len.Items.Add(Settings.AnswerLengthLabel(l));
        len.SelectedIndex = (int)_a.Settings.AnswerLength;
        len.SelectedIndexChanged += (_, _) => _a.UpdateSettings(s => s.AnswerLength = (AnswerLength)len.SelectedIndex);
        p.Controls.Add(Row(L("Antwortlänge"), len));

        p.Controls.Add(Heading("Ollama"));
        var host = new TextBox { Text = _a.Settings.OllamaHost, Width = 260 };
        host.Leave += (_, _) => _a.UpdateSettings(s => s.OllamaHost = host.Text.Trim());
        p.Controls.Add(Row(L("Adresse"), host));
        p.Controls.Add(Hint("Nur ändern, wenn Ollama auf einem anderen Rechner läuft."));
        Load += async (_, _) => await RefreshModels();
        return p;
    }

    private Control DocsPane()
    {
        var p = Stack();
        var s = _a.Settings;
        p.Controls.Add(Heading("Dokumente"));
        p.Controls.Add(L(_a.Platform.DocumentsAvailable
            ? "✅ Dokument-Werkzeug bereit (Word, Excel, PowerPoint, PDF)"
            : "⚠ Dokument-Werkzeug fehlt – bitte Helferlein-Windows.zip neu entpacken."));
        var folder = new TextBox { Text = s.OutputDir, Width = 360, ReadOnly = true };
        var pick = Theme.SecondaryButton("Wählen …");
        pick.Click += (_, _) =>
        {
            using var d = new FolderBrowserDialog { SelectedPath = _a.Settings.OutputDir };
            if (d.ShowDialog(this) != DialogResult.OK) return;
            _a.UpdateSettings(x => x.DocumentsFolder = d.SelectedPath);
            folder.Text = d.SelectedPath;
        };
        p.Controls.Add(Row(L("Speicherort"), folder, pick));
        var lang = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 200 };
        string[] codes = ["auto", "de-AT", "de-DE", "de-CH"];
        lang.Items.AddRange(["Automatisch", "Österreich", "Deutschland", "Schweiz"]);
        lang.SelectedIndex = Math.Max(0, Array.IndexOf(codes, s.DocumentLanguage));
        lang.SelectedIndexChanged += (_, _) => _a.UpdateSettings(x => x.DocumentLanguage = codes[lang.SelectedIndex]);
        p.Controls.Add(Row(L("Sprache"), lang));
        var font = new TextBox { Text = s.DocumentFont, Width = 160 };
        font.Leave += (_, _) => _a.UpdateSettings(x => x.DocumentFont = font.Text.Trim().Length > 0 ? font.Text.Trim() : "Calibri");
        p.Controls.Add(Row(L("Schrift"), font, Number((decimal)s.DocumentFontSize, 8, 24, 1, 0, (x, v) => x.DocumentFontSize = (double)v)));
        p.Controls.Add(Check("Erstellte Dateien gleich öffnen", s.OpenCreatedFiles, (x, v) => x.OpenCreatedFiles = v));
        return p;
    }

    private Control SystemPane()
    {
        var p = Stack();
        p.Controls.Add(Heading("Start"));
        var auto = new CheckBox { Text = "Beim Anmelden starten", Checked = Autostart.IsEnabled, AutoSize = true };
        auto.CheckedChanged += (_, _) => { Autostart.Set(auto.Checked); _a.UpdateSettings(s => s.Autostart = auto.Checked); };
        p.Controls.Add(auto);

        p.Controls.Add(Heading("Wartung"));
        var restart = Theme.PrimaryButton("Alles neu starten");
        restart.Click += (_, _) => Assistant.RestartAll();
        var clear = Theme.SecondaryButton("Gespräch löschen");
        clear.Click += (_, _) => _a.ClearConversation();
        var reset = Theme.SecondaryButton("Einstellungen zurücksetzen");
        reset.Click += (_, _) =>
        {
            if (MessageBox.Show(this, "Alle Einstellungen auf Standard zurücksetzen? Dein Profil bleibt.", "Helferlein",
                    MessageBoxButtons.YesNo) == DialogResult.Yes) { _a.ResetSettings(); Close(); }
        };
        var folder = Theme.SecondaryButton("Einstellungs-Ordner");
        folder.Click += (_, _) => Process.Start("explorer.exe", $"\"{Settings.SupportDir}\"");
        p.Controls.Add(Row(restart, clear));
        p.Controls.Add(Row(reset, folder));
        p.Controls.Add(Hint("„Alles neu starten“ beendet auch die KI (Ollama) und startet Helferlein frisch – hilft fast immer."));

        p.Controls.Add(Heading("Info"));
        var version = typeof(SettingsForm).Assembly.GetName().Version?.ToString(3) ?? "?";
        p.Controls.Add(L($"Helferlein {version} für Windows · alles läuft lokal"));
        var updates = Theme.SecondaryButton("Nach Updates suchen");
        updates.Click += (_, _) => Process.Start(new ProcessStartInfo("https://github.com/KimJongUnNK/helferin/releases/latest") { UseShellExecute = true });
        p.Controls.Add(updates);
        return p;
    }
}
