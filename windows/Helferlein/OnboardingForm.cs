using Helferlein.Core;

namespace Helferlein;

/// <summary>Einrichtung beim ersten Start: Vorname, wofür, Sprechstil (mit Probehören). Wie OnboardingView.swift.</summary>
public sealed class OnboardingForm : Form
{
    private readonly TextBox _name = new() { Width = 260 };
    private readonly List<CheckBox> _purposes = [];
    private readonly TextBox _note = new() { Width = 360, PlaceholderText = "oder in eigenen Worten …" };
    private readonly List<RadioButton> _styles = [];

    public Profile? Result { get; private set; }

    public OnboardingForm(Assistant a, Profile? existing)
    {
        Text = "Helferlein einrichten";
        Icon = Theme.AppIcon;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        TopMost = true;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Body;

        var root = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, Padding = new Padding(22),
        };
        Label H(string t) => new() { Text = t, Font = Theme.Title, AutoSize = true, Margin = new Padding(0, 14, 0, 4) };

        root.Controls.Add(new Label { Text = "Hallo! Ich bin Helferlein.", Font = Theme.Big, AutoSize = true });
        root.Controls.Add(new Label
        {
            Text = "Ich öffne jedes Programm auf deinem PC, schreibe Briefe, Tabellen und Präsentationen und suche im Internet.\nAlles läuft lokal auf diesem PC.",
            AutoSize = true, MaximumSize = new Size(460, 0), ForeColor = Theme.Muted,
        });

        root.Controls.Add(H("Wie heißt du?"));
        _name.Text = existing?.FirstName ?? Environment.UserName;
        root.Controls.Add(_name);

        root.Controls.Add(H("Wofür brauchst du mich?"));
        var purposes = new FlowLayoutPanel { AutoSize = true, MaximumSize = new Size(480, 0) };
        foreach (var p in Profile.PurposeChoices)
        {
            var cb = new CheckBox { Text = p, AutoSize = true, Checked = existing?.Purposes.Contains(p) ?? false };
            _purposes.Add(cb);
            purposes.Controls.Add(cb);
        }
        root.Controls.Add(purposes);
        _note.Text = existing?.PurposeNote ?? "";
        root.Controls.Add(_note);

        root.Controls.Add(H("Wie soll ich reden?"));
        foreach (var s in Enum.GetValues<Style>())
        {
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0) };
            var rb = new RadioButton
            {
                Text = $"{s.Emoji()} {s.Label()} – {s.Detail()}", AutoSize = true, Tag = s,
                Checked = (existing?.Style ?? Style.Casual) == s,
            };
            _styles.Add(rb);
            var listen = Theme.SecondaryButton("🔊");
            listen.Click += (_, _) => a.PreviewVoice(s, _name.Text);
            row.Controls.Add(rb);
            row.Controls.Add(listen);
            root.Controls.Add(row);
        }

        var go = Theme.PrimaryButton(existing is null ? "Los geht's" : "Speichern");
        go.Margin = new Padding(0, 18, 0, 0);
        go.Click += (_, _) =>
        {
            var name = _name.Text.Trim();
            if (name.Length == 0) { _name.Focus(); return; }
            Result = new Profile
            {
                FirstName = name,
                Purposes = _purposes.Where(c => c.Checked).Select(c => c.Text).ToList(),
                PurposeNote = _note.Text.Trim(),
                Style = (Style)(_styles.First(r => r.Checked).Tag ?? Style.Casual),
            };
            DialogResult = DialogResult.OK;
            Close();
        };
        root.Controls.Add(go);
        AcceptButton = go;
        Controls.Add(root);
    }
}
