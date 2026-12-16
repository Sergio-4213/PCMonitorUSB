using System.Runtime.InteropServices;
using static PCMonitorUSB.Localization.AppLanguage;

namespace PCMonitorUSB.UI;

/// <summary>
/// Records a keyboard shortcut by pressing it (e.g. CTRL+SHIFT+F13) instead of typing it.
/// The text uses the same tokens the command parser accepts. Backspace/Delete alone clears it.
/// </summary>
internal sealed class HotkeyBox : TextBox
{
    public event EventHandler? HotkeyChanged;

    public string Combo { get; private set; } = "";

    public HotkeyBox()
    {
        ReadOnly = true;
        ShortcutsEnabled = false;
        Cursor = Cursors.Hand;
        BackColor = Theme.Background;
        ForeColor = Theme.Foreground;
        BorderStyle = BorderStyle.FixedSingle;
        Font = new Font("Segoe UI Semibold", 11f);
        TextAlign = HorizontalAlignment.Center;
        PlaceholderText = T("Clique aqui e pressione as teclas do atalho", "Click here and press the shortcut keys");
    }

    public void SetCombo(string? combo, bool notify)
    {
        Combo = PCMonitorUSB.Commands.InputSender.NormalizeShortcut(combo);
        Text = Combo;
        if (notify) HotkeyChanged?.Invoke(this, EventArgs.Empty);
    }

    protected override bool IsInputKey(Keys keyData) => true;

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        // Swallow everything while recording (also Alt+F4, Tab, Enter) so the shortcut is captured, not executed.
        if (!Focused) return base.ProcessCmdKey(ref msg, keyData);
        Record(keyData);
        return true;
    }

    protected override void OnKeyUp(KeyEventArgs e)
    {
        base.OnKeyUp(e);
        if (Text.EndsWith("…", StringComparison.Ordinal)) Text = Combo;
    }

    protected override void OnEnter(EventArgs e)
    {
        base.OnEnter(e);
        BackColor = Theme.Tint(Theme.Accent, 0.18f, Theme.Background);
    }

    protected override void OnLeave(EventArgs e)
    {
        base.OnLeave(e);
        BackColor = Theme.Background;
        Text = Combo;
    }

    private void Record(Keys keyData)
    {
        var key = keyData & Keys.KeyCode;
        var parts = new List<string>(5);
        if ((keyData & Keys.Control) != 0) parts.Add("CTRL");
        if ((keyData & Keys.Alt) != 0) parts.Add("ALT");
        if ((keyData & Keys.Shift) != 0) parts.Add("SHIFT");
        if (IsDown(0x5B) || IsDown(0x5C) || key is Keys.LWin or Keys.RWin) parts.Add("WIN");

        if (parts.Count == 0 && key is Keys.Back or Keys.Delete)
        {
            SetCombo("", true);
            return;
        }
        var main = KeyName(key);
        if (main is null)
        {
            // Only modifiers so far: show progress until the main key arrives.
            if (parts.Count > 0) Text = string.Join("+", parts) + "+…";
            return;
        }
        parts.Add(main);
        SetCombo(string.Join("+", parts), true);
    }

    internal static string? KeyName(Keys key) => key switch
    {
        >= Keys.A and <= Keys.Z => ((char)key).ToString(),
        >= Keys.D0 and <= Keys.D9 => ((char)('0' + (key - Keys.D0))).ToString(),
        >= Keys.NumPad0 and <= Keys.NumPad9 => "NUM" + (key - Keys.NumPad0),
        >= Keys.F1 and <= Keys.F24 => "F" + (key - Keys.F1 + 1),
        Keys.Enter => "ENTER", Keys.Escape => "ESC", Keys.Space => "SPACE", Keys.Tab => "TAB",
        Keys.Up => "UP", Keys.Down => "DOWN", Keys.Left => "LEFT", Keys.Right => "RIGHT",
        Keys.Home => "HOME", Keys.End => "END", Keys.PageUp => "PGUP", Keys.PageDown => "PGDN",
        Keys.Delete => "DELETE", Keys.Back => "BACKSPACE", Keys.Insert => "INSERT",
        Keys.PrintScreen => "PRTSC", Keys.Pause => "PAUSE",
        _ => null
    };

    private static bool IsDown(int virtualKey) => (GetKeyState(virtualKey) & 0x8000) != 0;

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int virtualKey);
}
