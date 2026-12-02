using Microsoft.Win32;

namespace Helferlein;

/// <summary>Farben und Schriften – orange wie das Logo, hell oder dunkel je nach Windows-Einstellung.</summary>
public static class Theme
{
    public static readonly Color Accent = Color.FromArgb(0xF2, 0x67, 0x0A);
    public static readonly Color AccentLight = Color.FromArgb(0xFF, 0xA4, 0x43);

    public static bool Dark
    {
        get
        {
            try
            {
                using var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                return k?.GetValue("AppsUseLightTheme") is int v && v == 0;
            }
            catch (System.Security.SecurityException) { return false; }
        }
    }

    public static Color Background => Dark ? Color.FromArgb(0x1F, 0x1F, 0x1F) : Color.FromArgb(0xFA, 0xF7, 0xF2);
    public static Color Surface => Dark ? Color.FromArgb(0x2B, 0x2B, 0x2B) : Color.White;
    public static Color Text => Dark ? Color.FromArgb(0xF2, 0xF2, 0xF2) : Color.FromArgb(0x1C, 0x1C, 0x1C);
    public static Color Muted => Dark ? Color.FromArgb(0xA8, 0xA8, 0xA8) : Color.FromArgb(0x6B, 0x6B, 0x6B);
    public static Color AssistantBubble => Dark ? Color.FromArgb(0x33, 0x33, 0x33) : Color.FromArgb(0xEF, 0xEA, 0xE2);
    public static Color InfoBubble => Dark ? Color.FromArgb(0x3A, 0x2A, 0x1C) : Color.FromArgb(0xFF, 0xF0, 0xE0);
    public static Color ErrorBubble => Dark ? Color.FromArgb(0x4A, 0x22, 0x22) : Color.FromArgb(0xFD, 0xE4, 0xE4);

    public static Font Body { get; } = new("Segoe UI", 10.5f);
    public static Font Small { get; } = new("Segoe UI", 9f);
    public static Font Title { get; } = new("Segoe UI Semibold", 12f);
    public static Font Big { get; } = new("Segoe UI Semibold", 16f);

    public static Icon AppIcon { get; } = LoadIcon();

    private static Icon LoadIcon()
    {
        using var s = typeof(Theme).Assembly.GetManifestResourceStream("Helferlein.helferlein.ico");
        return s is null ? SystemIcons.Application : new Icon(s);
    }

    public static Button PrimaryButton(string text)
    {
        var b = new Button
        {
            Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = Accent, ForeColor = Color.White,
            Font = new Font("Segoe UI Semibold", 10f), Padding = new Padding(10, 4, 10, 4), Cursor = Cursors.Hand,
        };
        b.FlatAppearance.BorderSize = 0;
        return b;
    }

    public static Button SecondaryButton(string text)
    {
        var b = new Button
        {
            Text = text, AutoSize = true, FlatStyle = FlatStyle.Flat, BackColor = Surface, ForeColor = Text,
            Font = Small, Padding = new Padding(8, 2, 8, 2), Cursor = Cursors.Hand,
        };
        b.FlatAppearance.BorderColor = Muted;
        return b;
    }
}
