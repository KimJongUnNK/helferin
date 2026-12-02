using Helferlein.Core;

namespace Helferlein;

/// <summary>
/// Erste Vorbereitung: Ollama installieren und starten, das Sprachmodell laden (Standard 0,4 GB),
/// Dokument-Werkzeug prüfen, Programme einlesen. Danach geht alles ohne Internet. Wie SetupManager.swift.
/// </summary>
public sealed class SetupForm : Form
{
    private readonly Assistant _a;
    private readonly Label _ollama = new() { AutoSize = true };
    private readonly Label _model = new() { AutoSize = true };
    private readonly ProgressBar _progress = new() { Width = 380, Height = 14, Maximum = 1000 };
    private readonly Label _docs = new() { AutoSize = true };
    private readonly Label _apps = new() { AutoSize = true };
    private readonly Label _voice = new() { AutoSize = true, MaximumSize = new Size(420, 0) };
    private readonly Button _retry;
    private readonly CancellationTokenSource _cts = new();

    public SetupForm(Assistant a)
    {
        _a = a;
        Text = "Helferlein bereitet sich vor";
        Icon = Theme.AppIcon;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Body;

        var root = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Padding = new Padding(22) };
        root.Controls.Add(new Label { Text = "Einmalige Vorbereitung", Font = Theme.Big, AutoSize = true });
        root.Controls.Add(new Label
        {
            Text = $"Helferlein lädt die lokale KI (Ollama) und das Sprachmodell {a.Settings.Model} (ca. {OllamaClient.ApproxSize(a.Settings.Model)}).\nDanach läuft alles auf diesem PC, ohne Internet.",
            AutoSize = true, MaximumSize = new Size(440, 0), ForeColor = Theme.Muted, Margin = new Padding(0, 0, 0, 12),
        });
        foreach (var c in new Control[] { _ollama, _model, _progress, _docs, _apps, _voice }) { c.Margin = new Padding(0, 4, 0, 4); root.Controls.Add(c); }
        _retry = Theme.PrimaryButton("Nochmal versuchen");
        _retry.Visible = false;
        _retry.Click += async (_, _) => await RunAsync();
        root.Controls.Add(_retry);
        Controls.Add(root);

        Shown += async (_, _) => await RunAsync();
        FormClosing += (_, _) => _cts.Cancel();
    }

    public bool Ready { get; private set; }

    /// <summary>Schnell prüfen, ohne etwas zu installieren: läuft Ollama und ist das Modell da?</summary>
    public static async Task<bool> IsReadyAsync(Assistant a)
    {
        var llm = a.Llm;
        return await llm.EnsureRunningAsync() && await llm.HasModelAsync();
    }

    private async Task RunAsync()
    {
        _retry.Visible = false;
        var ct = _cts.Token;
        var llm = _a.Llm;
        try
        {
            // 1. Ollama
            if (!await llm.IsRunningAsync(ct))
            {
                if (!OllamaWindows.IsInstalled)
                {
                    var status = new Progress<string>(s => _ollama.Text = "⏳ " + s);
                    await OllamaWindows.InstallAsync(status, ct);
                }
                _ollama.Text = "⏳ Starte Ollama …";
                if (!await llm.EnsureRunningAsync(ct))
                    throw new SetupException(_ollama, "Ollama startet nicht. Öffne einmal „Ollama“ aus dem Startmenü und versuch es nochmal.");
            }
            _ollama.Text = "✅ KI-Programm (Ollama) läuft";

            // 2. Sprachmodell
            if (!await llm.HasModelAsync(ct))
            {
                _model.Text = $"⏳ Lade Sprachmodell {_a.Settings.Model} …";
                await llm.PullAsync((fraction, text) => BeginInvoke(() =>
                {
                    if (fraction >= 0) _progress.Value = (int)Math.Clamp(fraction * 1000, 0, 1000);
                    if (text.Length > 0) _model.Text = $"⏳ Sprachmodell: {text}";
                }), ct);
            }
            _progress.Value = 1000;
            _model.Text = $"✅ Sprachmodell {_a.Settings.Model} bereit";

            // 3. Dokument-Werkzeug, Programme, Stimme
            _docs.Text = await Task.Run(_a.Platform.HelperWorks, ct)
                ? "✅ Dokument-Werkzeug (Word, Excel, PowerPoint, PDF) bereit"
                : "⚠ Dokument-Werkzeug fehlt – Programme öffnen und suchen geht trotzdem.";
            _apps.Text = "⏳ Suche deine Programme …";
            var apps = await Task.Run(WindowsApps.Shared.Reload, ct);
            _apps.Text = $"✅ {apps.Count} Programme gefunden – ich kann jedes davon öffnen";
            var german = Voice.GermanVoices().Count > 0;
            _voice.Text = german
                ? (Voice.CanListen ? "✅ Deutsche Stimme und Spracherkennung gefunden" : "✅ Deutsche Stimme · ⚠ Spracherkennung fehlt (Einstellungen › Zeit und Sprache › Sprache › Deutsch › Spracherkennung). Tippen geht immer.")
                : "⚠ Keine deutsche Stimme installiert (Einstellungen › Zeit und Sprache › Sprache › Deutsch hinzufügen).";

            Ready = true;
            await Task.Delay(900, ct);
            DialogResult = DialogResult.OK;
            Close();
        }
        catch (OperationCanceledException) { }
        catch (SetupException e) { Fail(e.Target, e.Message); }
        catch (Exception e) when (e is HttpRequestException or InvalidOperationException or IOException
                                      or System.ComponentModel.Win32Exception)
        {
            Fail(_ollama.Text.StartsWith("✅") ? _model : _ollama, e.Message);
        }
    }

    private void Fail(Label where, string message)
    {
        where.Text = "❌ " + message;
        _retry.Visible = true;
    }

    private sealed class SetupException(Label target, string message) : Exception(message)
    {
        public Label Target { get; } = target;
    }
}
