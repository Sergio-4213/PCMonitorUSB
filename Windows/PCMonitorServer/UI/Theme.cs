using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using static PCMonitorUSB.Localization.AppLanguage;

namespace PCMonitorUSB.UI;

/// <summary>Shared colors, fonts and control factories so every tab looks the same.</summary>
internal static class Theme
{
    public static readonly Color Background = Color.FromArgb(18, 20, 23);
    public static readonly Color Surface = Color.FromArgb(29, 32, 37);
    public static readonly Color Raised = Color.FromArgb(38, 42, 48);
    public static readonly Color Raised2 = Color.FromArgb(46, 51, 58);
    public static readonly Color Border = Color.FromArgb(62, 68, 77);
    public static readonly Color Foreground = Color.FromArgb(238, 240, 243);
    public static readonly Color Muted = Color.FromArgb(150, 157, 166);
    public static readonly Color Accent = Color.FromArgb(42, 199, 218);
    public static readonly Color Green = Color.FromArgb(70, 205, 125);
    public static readonly Color Orange = Color.FromArgb(245, 167, 66);
    public static readonly Color Red = Color.FromArgb(238, 83, 83);

    public static readonly Font Body = new("Segoe UI", 10f);
    public static readonly Font Small = new("Segoe UI", 8.75f);
    public static readonly Font Strong = new("Segoe UI Semibold", 10f);
    public static readonly Font Title = new("Segoe UI Semibold", 13f);
    public static readonly Font Section = new("Segoe UI Semibold", 8.5f);
    public static readonly Font Tag = new("Segoe UI Semibold", 7.5f);

    /// <summary>Mixes <paramref name="color"/> into the surface color; 0 = surface, 1 = color.</summary>
    public static Color Tint(Color color, float amount, Color? over = null)
    {
        var b = over ?? Surface;
        return Color.FromArgb(
            (int)(b.R + (color.R - b.R) * amount),
            (int)(b.G + (color.G - b.G) * amount),
            (int)(b.B + (color.B - b.B) * amount));
    }

    public static GraphicsPath Rounded(Rectangle r, int radius)
    {
        var d = Math.Max(1, Math.Min(radius * 2, Math.Min(r.Width, r.Height)));
        var path = new GraphicsPath();
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    public static void Smooth(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
    }

    /// <summary>Flat button; <paramref name="primary"/> uses the accent color for the main action of a screen.</summary>
    public static Button Button(string text, EventHandler? handler, bool primary = false)
    {
        var button = new Button
        {
            Text = text, AutoSize = true, MinimumSize = new Size(0, 36), FlatStyle = FlatStyle.Flat,
            BackColor = primary ? Color.FromArgb(24, 120, 134) : Raised2, ForeColor = Foreground,
            Font = primary ? Strong : Body, Margin = new Padding(4), Padding = new Padding(10, 0, 10, 0),
            Cursor = Cursors.Hand, UseVisualStyleBackColor = false
        };
        button.FlatAppearance.BorderColor = primary ? Accent : Border;
        button.FlatAppearance.MouseOverBackColor = primary ? Color.FromArgb(30, 142, 158) : Color.FromArgb(58, 64, 73);
        button.FlatAppearance.MouseDownBackColor = primary ? Color.FromArgb(20, 100, 112) : Raised;
        if (handler is not null) button.Click += handler;
        return button;
    }

    public static Label SectionLabel(string text) => new()
    {
        Text = text.ToUpperInvariant(), AutoSize = true, ForeColor = Accent, Font = Section,
        Margin = new Padding(0, 18, 0, 6)
    };
}

/// <summary>
/// Maps the panel's icon keys (shared with the Android app) to glyphs of the Windows icon font,
/// so the PC shows the same symbol the phone draws. Segoe Fluent Icons (Windows 11) or MDL2 (Windows 10).
/// </summary>
internal static class IconGlyphs
{
    private static readonly Dictionary<string, string> Map = new(StringComparer.OrdinalIgnoreCase)
    {
        ["star"] = "\uE734", ["bolt"] = "\uE945", ["apps"] = "\uE71D", ["window"] = "\uE7C4",
        ["globe"] = "\uE774", ["folder"] = "\uE8B7", ["music"] = "\uEC4F", ["headphones"] = "\uE7F6",
        ["mic"] = "\uE720", ["chat"] = "\uE8BD", ["gamepad"] = "\uE7FC", ["record"] = "\uE7C8",
        ["screenshot"] = "\uE722", ["keyboard"] = "\uE765", ["calculator"] = "\uE8EF", ["activity"] = "\uE9D9",
        ["chip"] = "\uE950", ["desktop"] = "\uE7F4", ["home"] = "\uE80F", ["lock"] = "\uE72E",
        ["power"] = "\uE7E8", ["moon"] = "\uE708", ["tune"] = "\uE9E9", ["play_pause"] = "\uE768",
        ["play"] = "\uE768", ["pause"] = "\uE769", ["prev"] = "\uE892", ["next"] = "\uE893",
        ["volume"] = "\uE767", ["mute"] = "\uE74F", ["vol_down"] = "\uE993", ["vol_up"] = "\uE995"
    };

    private static readonly Dictionary<float, Font> Fonts = new();
    private static string? _family;

    public static string Glyph(string? key) => key is not null && Map.TryGetValue(key, out var glyph) ? glyph : "\uE734";

    public static Font Font(float size)
    {
        if (Fonts.TryGetValue(size, out var font)) return font;
        _family ??= FindFamily();
        font = new Font(_family, size);
        Fonts[size] = font;
        return font;
    }

    private static string FindFamily()
    {
        using var installed = new InstalledFontCollection();
        var names = installed.Families.Select(x => x.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return names.Contains("Segoe Fluent Icons") ? "Segoe Fluent Icons" : "Segoe MDL2 Assets";
    }

    public static string Name(string key) => key switch
    {
        "star" => T("Estrela", "Star"), "bolt" => T("Raio", "Bolt"),
        "apps" => T("Aplicativos", "Apps"), "window" => T("Janelas", "Windows"),
        "globe" => T("Site", "Website"), "folder" => T("Pasta", "Folder"),
        "music" => T("Música", "Music"), "headphones" => T("Fones", "Headphones"),
        "mic" => T("Microfone", "Microphone"), "chat" => T("Conversa", "Chat"),
        "gamepad" => T("Jogos", "Games"), "record" => T("Gravar", "Record"),
        "screenshot" => T("Captura", "Screenshot"), "keyboard" => T("Teclado", "Keyboard"),
        "calculator" => T("Calculadora", "Calculator"), "activity" => T("Desempenho", "Performance"),
        "chip" => T("Processador", "Chip"), "desktop" => T("Monitor", "Display"),
        "home" => T("Início", "Home"), "lock" => T("Cadeado", "Lock"),
        "power" => T("Energia", "Power"), "moon" => T("Suspender", "Sleep"),
        "tune" => T("Ajustes", "Settings"), "play_pause" => T("Tocar/pausar", "Play/pause"),
        "play" => T("Tocar", "Play"), "pause" => T("Pausar", "Pause"),
        "prev" => T("Anterior", "Previous"), "next" => T("Próxima", "Next"),
        "volume" => "Volume", "mute" => T("Mudo", "Mute"),
        "vol_down" => T("Volume −", "Volume −"), "vol_up" => T("Volume +", "Volume +"),
        _ => key
    };

}
