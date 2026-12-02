using System.Diagnostics;
using Helferlein.Core;

namespace Helferlein;

/// <summary>Das Chatfenster unten rechts über der Taskleiste: Status-Kugel, Verlauf, Eingabe, „Sprechen“.</summary>
public sealed class ChatForm : Form
{
    private readonly Assistant _a;
    private readonly FlowLayoutPanel _chat = new();
    private readonly TextBox _input = new();
    private readonly Button _send;
    private readonly Button _talk;
    private readonly Label _status = new();
    private readonly Label _live = new();
    private readonly Orb _orb = new();
    private readonly FlowLayoutPanel _quick = new();

    public event Action? OpenSettings;

    public ChatForm(Assistant assistant)
    {
        _a = assistant;
        Text = "Helferlein";
        Icon = Theme.AppIcon;
        FormBorderStyle = FormBorderStyle.SizableToolWindow;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        MinimumSize = new Size(360, 460);
        Size = new Size(440, 640);
        BackColor = Theme.Background;
        ForeColor = Theme.Text;
        Font = Theme.Body;
        KeyPreview = true;

        // Kopf: Kugel, Status, Zahnrad
        var header = new TableLayoutPanel { Dock = DockStyle.Top, Height = 56, ColumnCount = 3, Padding = new Padding(10, 8, 8, 4) };
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 44));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        header.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _orb.Size = new Size(36, 36);
        _status.Font = Theme.Title;
        _status.AutoSize = false;
        _status.Dock = DockStyle.Fill;
        _status.TextAlign = ContentAlignment.MiddleLeft;
        var gear = Theme.SecondaryButton("⚙ Einstellungen");
        gear.Click += (_, _) => OpenSettings?.Invoke();
        header.Controls.Add(_orb, 0, 0);
        header.Controls.Add(_status, 1, 0);
        header.Controls.Add(gear, 2, 0);

        _chat.Dock = DockStyle.Fill;
        _chat.FlowDirection = FlowDirection.TopDown;
        _chat.WrapContents = false;
        _chat.AutoScroll = true;
        _chat.Padding = new Padding(8);
        _chat.BackColor = Theme.Background;
        _chat.Resize += (_, _) => RelayoutBubbles();

        // Startkarten, solange noch nichts gesagt wurde
        _quick.Dock = DockStyle.Bottom;
        _quick.AutoSize = true;
        _quick.Padding = new Padding(8, 0, 8, 4);
        foreach (var q in new[] { "Öffne Spotify", "Schreib einen Brief an meine Oma", "Mach eine Einkaufsliste als Tabelle", "Such das Wetter für morgen" })
        {
            var b = Theme.SecondaryButton(q);
            b.Margin = new Padding(2);
            b.Click += (_, _) => _a.Submit(q);
            _quick.Controls.Add(b);
        }

        _live.Dock = DockStyle.Bottom;
        _live.Height = 22;
        _live.ForeColor = Theme.Muted;
        _live.Font = Theme.Small;
        _live.Padding = new Padding(12, 0, 12, 0);

        // Eingabe
        var bottom = new TableLayoutPanel { Dock = DockStyle.Bottom, Height = 52, ColumnCount = 3, Padding = new Padding(8, 6, 8, 8) };
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottom.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _input.Dock = DockStyle.Fill;
        _input.Font = Theme.Body;
        _input.PlaceholderText = "Schreib mir … (Enter = senden)";
        _input.BackColor = Theme.Surface;
        _input.ForeColor = Theme.Text;
        _input.BorderStyle = BorderStyle.FixedSingle;
        _send = Theme.PrimaryButton("Senden");
        _send.Click += (_, _) => SubmitInput();
        _talk = Theme.SecondaryButton("🎤 Sprechen");
        _talk.Click += (_, _) => { if (_a.Mode == Mode.Voice && _a.Phase == Phase.Listening) _a.SwitchToText(); else _a.SwitchToVoice(); };
        bottom.Controls.Add(_input, 0, 0);
        bottom.Controls.Add(_send, 1, 0);
        bottom.Controls.Add(_talk, 2, 0);

        Controls.Add(_chat);
        Controls.Add(_quick);
        Controls.Add(_live);
        Controls.Add(bottom);
        Controls.Add(header);

        // Enter im Sprachmodus = leise stellen und tippen; Enter beim Tippen = senden
        KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Escape) { Hide(); e.Handled = true; }
            if (e.KeyCode != Keys.Enter) return;
            if (_a.Mode == Mode.Voice && _a.Phase != Phase.Thinking) { _a.SwitchToText(); e.SuppressKeyPress = true; return; }
            if (ActiveControl == _input && !e.Shift) { SubmitInput(); e.SuppressKeyPress = true; }
        };

        _a.LineAdded += AddBubble;
        _a.Changed += Refresh;
        _a.LiveTranscript += t => _live.Text = t.Length == 0 ? "" : "„" + t + "“";
        _a.Level += l => _orb.Level = l / 100f;
        _a.FocusInput += () => { if (Visible) { Activate(); _input.Focus(); } };
        FormClosing += (_, e) =>
        {
            if (e.CloseReason != CloseReason.UserClosing) return;
            e.Cancel = true; // X = nur verstecken, Helferlein bleibt im Tray
            Hide();
        };
        VisibleChanged += (_, _) => { if (!Visible) _a.Closed(); };
        foreach (var line in _a.Lines) AddBubble(line);
        Refresh();
    }

    /// <summary>Unten rechts über der Taskleiste zeigen.</summary>
    public void ShowNearTray()
    {
        var area = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1280, 800);
        Location = new Point(area.Right - Width - 12, area.Bottom - Height - 12);
        if (!Visible) Show();
        WindowState = FormWindowState.Normal;
        Activate();
        BringToFront();
    }

    private void SubmitInput()
    {
        var text = _input.Text;
        if (string.IsNullOrWhiteSpace(text)) return;
        _input.Clear();
        _a.Submit(text);
    }

    private new void Refresh()
    {
        _status.Text = _a.Phase switch
        {
            Phase.Listening => "Ich höre zu …",
            Phase.Thinking => "Ich denke nach …",
            Phase.Speaking => "Ich spreche …",
            _ => _a.Mode == Mode.Voice ? "Bereit" : "Schreib mir",
        };
        _orb.Phase = _a.Phase;
        _talk.Text = _a.Mode == Mode.Voice && _a.Phase == Phase.Listening ? "⌨ Tippen" : "🎤 Sprechen";
        _send.Enabled = _a.Phase != Phase.Thinking;
        _quick.Visible = !_a.Lines.Any(l => l.Role == ChatRole.User);
    }

    private void AddBubble(ChatLine line)
    {
        var row = new BubbleRow(line, _chat.ClientSize.Width - _chat.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth);
        _chat.Controls.Add(row);
        _chat.ScrollControlIntoView(row);
        Refresh();
    }

    private void RelayoutBubbles()
    {
        var w = _chat.ClientSize.Width - _chat.Padding.Horizontal - SystemInformation.VerticalScrollBarWidth;
        _chat.SuspendLayout();
        foreach (BubbleRow r in _chat.Controls) r.Relayout(w);
        _chat.ResumeLayout();
    }

    /// <summary>Eine Sprechblase (rechts = du, links = Helferlein, Karte = Info mit „Öffnen“/„Im Ordner zeigen“).</summary>
    private sealed class BubbleRow : Panel
    {
        private readonly Label _label = new();
        private readonly ChatLine _line;
        private readonly FlowLayoutPanel? _buttons;

        public BubbleRow(ChatLine line, int width)
        {
            _line = line;
            Margin = new Padding(0, 3, 0, 3);
            _label.Text = line.Text;
            _label.AutoSize = true;
            _label.Padding = new Padding(10, 7, 10, 7);
            _label.Font = line.Role == ChatRole.Info ? Theme.Small : Theme.Body;
            (_label.BackColor, _label.ForeColor) = line.Role switch
            {
                ChatRole.User => (Theme.Accent, Color.White),
                ChatRole.Info when line.Kind == NoteKind.Error => (Theme.ErrorBubble, Theme.Text),
                ChatRole.Info => (Theme.InfoBubble, Theme.Text),
                _ => (Theme.AssistantBubble, Theme.Text),
            };
            if (line.Role == ChatRole.Info)
                _label.Text = line.Kind switch
                {
                    NoteKind.App => "▶ ", NoteKind.Web => "🌐 ", NoteKind.File => "📄 ", NoteKind.Error => "⚠ ", _ => "ℹ ",
                } + line.Text;
            Controls.Add(_label);
            if (line.FilePath is { } path && File.Exists(path))
            {
                _buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
                var open = Theme.SecondaryButton("Öffnen");
                open.Click += (_, _) => Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
                var reveal = Theme.SecondaryButton("Im Ordner zeigen");
                reveal.Click += (_, _) => Process.Start("explorer.exe", $"/select,\"{path}\"");
                _buttons.Controls.Add(open);
                _buttons.Controls.Add(reveal);
                Controls.Add(_buttons);
            }
            Relayout(width);
        }

        public void Relayout(int width)
        {
            width = Math.Max(width, 200);
            Width = width;
            _label.MaximumSize = new Size((int)(width * 0.82), 0);
            var size = _label.GetPreferredSize(new Size(_label.MaximumSize.Width, 0));
            _label.Size = size;
            _label.Location = new Point(_line.Role == ChatRole.User ? width - size.Width : 0, 0);
            var h = size.Height;
            if (_buttons is not null)
            {
                _buttons.Location = new Point(0, h + 2);
                h += _buttons.PreferredSize.Height + 4;
            }
            Height = h;
        }
    }
}

/// <summary>Animierte Status-Kugel: atmet beim Zuhören mit der Lautstärke, dreht beim Nachdenken.</summary>
public sealed class Orb : Control
{
    private readonly System.Windows.Forms.Timer _timer = new() { Interval = 40 };
    private float _t;
    public Phase Phase { get; set; }
    public float Level { get; set; }

    public Orb()
    {
        DoubleBuffered = true;
        SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint, true);
        BackColor = Color.Transparent;
        _timer.Tick += (_, _) => { _t += 0.08f; Level *= 0.85f; Invalidate(); };
        _timer.Start();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
        var pulse = Phase switch
        {
            Phase.Listening => 0.82f + 0.18f * Math.Min(1, Level * 1.5f),
            Phase.Speaking => 0.88f + 0.1f * (float)Math.Sin(_t * 3),
            Phase.Thinking => 0.9f,
            _ => 0.86f + 0.03f * (float)Math.Sin(_t),
        };
        var d = Math.Min(Width, Height) * pulse;
        var r = new RectangleF((Width - d) / 2, (Height - d) / 2, d, d);
        using var brush = new System.Drawing.Drawing2D.LinearGradientBrush(r, Theme.AccentLight, Theme.Accent, 90f);
        g.FillEllipse(brush, r);
        if (Phase == Phase.Thinking)
        {
            using var pen = new Pen(Color.White, 2.5f);
            g.DrawArc(pen, r.X + 6, r.Y + 6, r.Width - 12, r.Height - 12, _t * 180 % 360, 100);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _timer.Dispose();
        base.Dispose(disposing);
    }
}
