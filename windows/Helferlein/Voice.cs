using System.Globalization;
using System.Speech.Recognition;
using System.Speech.Synthesis;

namespace Helferlein;

/// <summary>
/// Stimme und Zuhören über die Windows-Sprachfunktionen (offline). Sprechen: beste deutsche Stimme (Katja, Hedda …).
/// Zuhören: deutsche Spracherkennung, wenn installiert (Einstellungen › Zeit und Sprache › Sprache › Deutsch › Spracherkennung).
/// </summary>
public sealed class Voice : IDisposable
{
    private readonly SynchronizationContext _ui;
    private readonly SpeechSynthesizer _tts = new();
    private SpeechRecognitionEngine? _sr;
    private Action? _afterSpeak;
    private bool _listening;

    public event Action<int>? Level;

    public Voice(SynchronizationContext ui)
    {
        _ui = ui;
        _tts.SetOutputToDefaultAudioDevice();
        _tts.SpeakCompleted += (_, _) => _ui.Post(_ =>
        {
            var next = _afterSpeak;
            _afterSpeak = null;
            next?.Invoke();
        }, null);
    }

    // ── Sprechen ────────────────────────────────────────────────────────

    public static IReadOnlyList<InstalledVoice> GermanVoices()
    {
        using var s = new SpeechSynthesizer();
        return s.GetInstalledVoices().Where(v => v.Enabled && v.VoiceInfo.Culture.TwoLetterISOLanguageName == "de").ToList();
    }

    public static IReadOnlyList<string> AllVoiceNames()
    {
        using var s = new SpeechSynthesizer();
        return s.GetInstalledVoices().Where(v => v.Enabled)
            .OrderByDescending(v => v.VoiceInfo.Culture.TwoLetterISOLanguageName == "de")
            .Select(v => v.VoiceInfo.Name).ToList();
    }

    public void Configure(string voiceName, int rate, int volume)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(voiceName)) _tts.SelectVoice(voiceName);
            else
            {
                var german = GermanVoices();
                var pick = german.FirstOrDefault(v => v.VoiceInfo.Gender == VoiceGender.Female) ?? german.FirstOrDefault();
                if (pick is not null) _tts.SelectVoice(pick.VoiceInfo.Name);
            }
        }
        catch (ArgumentException) { }
        _tts.Rate = Math.Clamp(rate, -10, 10);
        _tts.Volume = Math.Clamp(volume, 0, 100);
    }

    public string CurrentVoice => _tts.Voice?.Name ?? "";

    public void Speak(string text, Action? then = null)
    {
        _tts.SpeakAsyncCancelAll();
        _afterSpeak = then;
        _tts.SpeakAsync(text);
    }

    public void StopSpeaking()
    {
        _afterSpeak = null;
        _tts.SpeakAsyncCancelAll();
    }

    // ── Zuhören ─────────────────────────────────────────────────────────

    /// <summary>Gibt es eine Spracherkennung (am liebsten Deutsch)?</summary>
    public static RecognizerInfo? BestRecognizer()
    {
        try
        {
            var all = SpeechRecognitionEngine.InstalledRecognizers();
            return all.FirstOrDefault(r => r.Culture.Name.Equals(CultureInfo.CurrentUICulture.Name, StringComparison.OrdinalIgnoreCase)
                                           && r.Culture.TwoLetterISOLanguageName == "de")
                   ?? all.FirstOrDefault(r => r.Culture.TwoLetterISOLanguageName == "de")
                   ?? all.FirstOrDefault();
        }
        catch (Exception e) when (e is PlatformNotSupportedException or InvalidOperationException) { return null; }
    }

    public static bool CanListen => BestRecognizer() is not null;

    /// <summary>
    /// Einen Satz hören. final("") = Stille. failure = Mikrofon/Erkennung fehlt (Text für die Person).
    /// </summary>
    public void Listen(double noSpeechSeconds, double silenceSeconds, Action<string> partial, Action<string> final, Action<string> failure)
    {
        StopListening();
        var info = BestRecognizer();
        if (info is null)
        {
            failure("Keine Spracherkennung installiert. Windows-Einstellungen › Zeit und Sprache › Sprache › Deutsch › Optionen › Spracherkennung. Bis dahin: einfach tippen.");
            return;
        }
        try
        {
            var sr = new SpeechRecognitionEngine(info);
            sr.LoadGrammar(new DictationGrammar());
            sr.SetInputToDefaultAudioDevice();
            sr.InitialSilenceTimeout = TimeSpan.FromSeconds(Math.Clamp(noSpeechSeconds, 2, 30));
            sr.EndSilenceTimeout = TimeSpan.FromSeconds(Math.Clamp(silenceSeconds, 0.3, 4));
            sr.BabbleTimeout = TimeSpan.FromSeconds(20);
            var done = false;
            void Finish(string text)
            {
                if (done) return;
                done = true;
                // Abgebrochen (Strg-Strg, Fenster zu, Tippen) → nicht als Stille werten
                _ui.Post(_ => { if (!ReferenceEquals(_sr, sr)) return; _listening = false; final(text); }, null);
            }
            sr.SpeechHypothesized += (_, e) => _ui.Post(_ => partial(e.Result.Text), null);
            sr.SpeechRecognized += (_, e) => Finish(e.Result.Confidence < 0.15 ? "" : e.Result.Text);
            sr.RecognizeCompleted += (_, e) =>
            {
                if (e.Cancelled) { done = true; return; }
                if (e.Error is not null) { done = true; _ui.Post(_ => { _listening = false; failure("Mikrofon: " + e.Error.Message); }, null); }
                else Finish(e.Result?.Text ?? "");
            };
            sr.AudioLevelUpdated += (_, e) => _ui.Post(_ => Level?.Invoke(e.AudioLevel), null);
            _sr = sr;
            _listening = true;
            sr.RecognizeAsync(RecognizeMode.Single);
        }
        catch (Exception e) when (e is InvalidOperationException or ArgumentException or PlatformNotSupportedException
                                      or System.Runtime.InteropServices.COMException)
        {
            _listening = false;
            failure("Kein Mikrofon gefunden oder kein Zugriff (Windows-Einstellungen › Datenschutz › Mikrofon). Du kannst tippen.");
        }
    }

    public bool IsListening => _listening;

    public void StopListening()
    {
        var sr = _sr;
        _sr = null;
        _listening = false;
        if (sr is null) return;
        try { sr.RecognizeAsyncCancel(); } catch (InvalidOperationException) { }
        // Entsorgen erst nach dem Abbrechen, sonst hängt die Erkennung
        Task.Delay(500).ContinueWith(_ => sr.Dispose());
    }

    public void StopAll()
    {
        StopSpeaking();
        StopListening();
    }

    public void Dispose()
    {
        StopAll();
        _tts.Dispose();
    }
}
