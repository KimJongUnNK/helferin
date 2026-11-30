using Helferlein.Core;

namespace Helferlein;

public enum Mode { Voice, Text }
public enum Phase { Idle, Speaking, Listening, Thinking }

/// <summary>Eine Zeile im Chat.</summary>
public sealed record ChatLine(ChatRole Role, string Text, NoteKind Kind = NoteKind.Info, string? FilePath = null);
public enum ChatRole { User, Assistant, Info }

/// <summary>
/// Gesprächsablauf mit Stimme (Windows-Gegenstück zu Assistant.swift): begrüßen, zuhören, bei Stille nachfragen,
/// Satz an den Agenten geben, Antwort vorlesen und wieder zuhören.
/// </summary>
public sealed class Assistant : IDisposable
{
    private readonly SynchronizationContext _ui;
    private readonly Voice _voice;
    private readonly Agent _agent;
    private int _reprompts;

    public Settings Settings { get; private set; }
    public Profile? Profile { get; private set; }
    public WindowsPlatform Platform { get; }
    public Mode Mode { get; private set; } = Mode.Voice;
    public Phase Phase { get; private set; } = Phase.Idle;
    public List<ChatLine> Lines { get; } = [];

    public event Action? Changed;
    public event Action<ChatLine>? LineAdded;
    public event Action<string>? LiveTranscript;
    public event Action<int>? Level;
    public event Action? CloseRequested;
    public event Action? FocusInput;

    public Assistant(SynchronizationContext ui)
    {
        _ui = ui;
        Settings = Settings.Load();
        Profile = Profile.Load();
        Platform = new WindowsPlatform(() => Settings);
        _voice = new Voice(ui);
        _voice.Level += l => Level?.Invoke(l);
        _agent = new Agent(Platform, () => Settings, () => Profile ?? new Profile { FirstName = "du" }, NewClient);
        ApplyVoice();
    }

    public OllamaClient NewClient(Settings s) => new(s) { StartServer = OllamaWindows.StartServer };

    public OllamaClient Llm => NewClient(Settings);

    public bool NeedsOnboarding => Profile is null;

    // ── Einstellungen & Profil ──────────────────────────────────────────

    public void UpdateSettings(Action<Settings> change)
    {
        var s = Settings.Clone();
        change(s);
        Settings = s;
        s.Save();
        ApplyVoice();
        Changed?.Invoke();
    }

    public void ResetSettings() => UpdateSettings(s =>
    {
        var d = new Settings();
        foreach (var prop in typeof(Settings).GetProperties().Where(p => p.CanWrite)) prop.SetValue(s, prop.GetValue(d));
    });

    public void SaveProfile(Profile p)
    {
        var first = Profile is null;
        p.Save();
        Profile = p;
        ApplyVoice();
        if (first)
        {
            Lines.Clear();
            _agent.Clear();
        }
        Changed?.Invoke();
    }

    private void ApplyVoice()
    {
        var rate = Settings.SpeechRate != 0 ? Settings.SpeechRate : Profile?.Style.Rate() ?? 0;
        _voice.Configure(Settings.VoiceName, rate, Settings.VoiceVolume);
    }

    public string CurrentVoiceName => _voice.CurrentVoice;

    public void PreviewVoice(Style? style = null, string? name = null)
    {
        _voice.StopAll();
        var st = style ?? Profile?.Style ?? Style.Casual;
        var rate = Settings.SpeechRate != 0 ? Settings.SpeechRate : st.Rate();
        _voice.Configure(Settings.VoiceName, rate, Settings.VoiceVolume);
        _voice.Speak(st.Sample(string.IsNullOrWhiteSpace(name) ? Profile?.FirstName ?? "du" : name), ApplyVoice);
    }

    // ── Ablauf ──────────────────────────────────────────────────────────

    public void Start() => Task.Run(() => Llm.WarmUpAsync());

    public void Greet()
    {
        if (Profile is not { } p) return;
        var hint = Settings.StartMode == StartMode.Voice
            ? " Wenn du lieber tippen willst, drück einfach Enter."
            : " Schreib mir einfach, oder klick auf „Sprechen“.";
        var text = p.Style.Greeting(p.FirstName, StyleText.TimeGreeting(DateTime.Now)) + hint;
        Add(new ChatLine(ChatRole.Assistant, text));
        _agent.Remember("assistant", text);
        Mode = Settings.StartMode == StartMode.Voice ? Mode.Voice : Mode.Text;
        if (Mode == Mode.Text) FocusInput?.Invoke();
        _reprompts = 0;
        Say(text);
    }

    /// <summary>Fenster wurde über das Tray-Symbol geöffnet: Tippen ist bereit.</summary>
    public void Reopened()
    {
        if (NeedsOnboarding) return;
        if (Lines.Count == 0) { Greet(); return; }
        Mode = Mode.Text;
        FocusInput?.Invoke();
        Changed?.Invoke();
    }

    public void Closed()
    {
        _voice.StopAll();
        Mode = Mode.Text;
        if (Phase != Phase.Thinking) Phase = Phase.Idle;
        LiveTranscript?.Invoke("");
        Changed?.Invoke();
    }

    /// <summary>Strg-Strg: alles stoppen und sofort zuhören.</summary>
    public void ActivateVoice()
    {
        if (NeedsOnboarding) return;
        _voice.StopAll();
        LiveTranscript?.Invoke("");
        Mode = Mode.Voice;
        _reprompts = 0;
        if (Phase == Phase.Thinking) { Changed?.Invoke(); return; }
        Phase = Phase.Idle;
        Say("Ja?");
    }

    public void SwitchToText()
    {
        _voice.StopAll();
        Mode = Mode.Text;
        LiveTranscript?.Invoke("");
        if (Phase != Phase.Thinking) Phase = Phase.Idle;
        FocusInput?.Invoke();
        Changed?.Invoke();
    }

    public void SwitchToVoice()
    {
        _voice.StopAll();
        LiveTranscript?.Invoke("");
        Mode = Mode.Voice;
        _reprompts = 0;
        if (Phase == Phase.Thinking) { Changed?.Invoke(); return; }
        Phase = Phase.Idle;
        Say("Ich höre dir zu.");
    }

    public void ClearConversation()
    {
        _voice.StopAll();
        Lines.Clear();
        _agent.Clear();
        Phase = Phase.Idle;
        Mode = Mode.Text;
        Changed?.Invoke();
    }

    public void Submit(string text)
    {
        text = text.Trim();
        if (text.Length == 0 || Phase == Phase.Thinking) return;
        _voice.StopAll();
        Send(text);
    }

    private void Say(string text, Action? next = null)
    {
        if (Mode != Mode.Voice) { Phase = Phase.Idle; Changed?.Invoke(); next?.Invoke(); return; }
        Phase = Phase.Speaking;
        Changed?.Invoke();
        _voice.Speak(text, () =>
        {
            Phase = Phase.Idle;
            if (next is not null) next(); else Listen();
            Changed?.Invoke();
        });
    }

    private void Listen()
    {
        if (Mode != Mode.Voice || NeedsOnboarding) return;
        Phase = Phase.Listening;
        LiveTranscript?.Invoke("");
        Changed?.Invoke();
        _voice.Listen(Settings.NoSpeechSeconds, Settings.SilenceSeconds,
            partial: t => LiveTranscript?.Invoke(t),
            final: Heard,
            failure: msg =>
            {
                Add(new ChatLine(ChatRole.Info, msg, NoteKind.Error));
                SwitchToText();
            });
    }

    private void Heard(string text)
    {
        LiveTranscript?.Invoke("");
        Phase = Phase.Idle;
        if (text.Trim().Length > 0) { Send(text.Trim()); return; }
        if (Profile is not { } p) return;
        // Stille: erst nachfragen („Emil, hörst du mich?“), dann leise in den Tipp-Modus
        if (_reprompts < Settings.MaxReprompts)
        {
            _reprompts++;
            var ask = p.Style.Reprompt(p.FirstName);
            Add(new ChatLine(ChatRole.Assistant, ask));
            Say(ask);
        }
        else
        {
            _reprompts = 0;
            Add(new ChatLine(ChatRole.Info, "Ich bin unten im Tray, wenn du mich brauchst. Schreib mir oder klick auf „Sprechen“."));
            SwitchToText();
        }
    }

    private void Send(string text)
    {
        if (Profile is null) return;
        _reprompts = 0;
        Add(new ChatLine(ChatRole.User, text));
        Phase = Phase.Thinking;
        Changed?.Invoke();
        Task.Run(async () =>
        {
            Outcome outcome;
            try { outcome = await _agent.SendAsync(text); }
            catch (Exception e)
            {
                outcome = new Outcome("Entschuldige, da hat gerade etwas nicht geklappt. Probier es bitte nochmal oder starte mich in den Einstellungen neu.",
                    new Note(NoteKind.Error, "Technisches Problem: " + e.Message));
            }
            _ui.Post(_ => Handle(outcome), null);
        });
    }

    private void Handle(Outcome o)
    {
        Phase = Phase.Idle;
        Add(new ChatLine(ChatRole.Assistant, o.Spoken));
        if (o.Note is { } n) Add(new ChatLine(ChatRole.Info, n.Text, n.Kind, n.FilePath));
        if (o.Close)
        {
            if (Mode == Mode.Voice) Say(o.Spoken, () => CloseRequested?.Invoke());
            else _ = Task.Delay(2000).ContinueWith(_ => _ui.Post(_ => CloseRequested?.Invoke(), null));
        }
        else Say(o.Spoken);
        Changed?.Invoke();
    }

    private void Add(ChatLine line)
    {
        Lines.Add(line);
        LineAdded?.Invoke(line);
    }

    /// <summary>Alles neu starten: Stimme stoppen, Ollama beenden, Helferlein neu öffnen.</summary>
    public static void RestartAll()
    {
        OllamaWindows.Stop();
        if (Environment.ProcessPath is { } exe)
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, "--restarted") { UseShellExecute = true });
        Application.Exit();
    }

    public void Dispose() => _voice.Dispose();
}
