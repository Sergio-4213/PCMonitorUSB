using System.Drawing;
using PCMonitorUSB.Commands;
using PCMonitorUSB.Config;
using PCMonitorUSB.Localization;
using static PCMonitorUSB.Localization.AppLanguage;

namespace PCMonitorUSB.UI;

/// <summary>
/// "Botões" tab: a Stream Deck style editor. Left: every button with its icon and state.
/// Right: preview, name, what it does (program / website / recorded shortcut), icon picker and a test button.
/// Edits happen on a copy and only reach the phone when saved.
/// </summary>
internal sealed class ButtonsEditor : UserControl
{
    private const int NameLimit = 18;

    private readonly ConfigStore _store;
    private readonly CommandService? _commands;
    private List<ButtonConfig> _items = [];
    private ButtonConfig? _current;
    private bool _loading;
    private bool _dirty;
    private string? _autoLabel;

    private readonly ListBox _list;
    private readonly Label _counter;
    private readonly Panel _preview;
    private readonly Label _kind;
    private readonly TextBox _name;
    private readonly CheckBox _enabled;
    private readonly Label _description;
    private readonly FlowLayoutPanel _typeRow;
    private readonly RadioButton _typeProgram;
    private readonly RadioButton _typeUrl;
    private readonly RadioButton _typeHotkey;
    private readonly TableLayoutPanel _targetRow;
    private readonly TextBox _target;
    private readonly HotkeyBox _hotkey;
    private readonly Button _browse;
    private readonly Button _freeKey;
    private readonly Label _targetHint;
    private readonly Label _validation;
    private readonly Label _iconTitle;
    private readonly FlowLayoutPanel _icons;
    private readonly Button _test;
    private readonly Button _clear;
    private readonly Label _testStatus;
    private readonly Label _footerStatus;
    private readonly Button _save;
    private readonly Button _undo;
    private readonly System.Windows.Forms.Timer _hotkeyDelay = new() { Interval = 2000 };
    private readonly ToolTip _tips = new();

    public ButtonsEditor(ConfigStore store, CommandService? commands)
    {
        _store = store;
        _commands = commands;
        Dock = DockStyle.Fill;
        BackColor = Theme.Surface;
        ForeColor = Theme.Foreground;
        AutoScaleMode = AutoScaleMode.Inherit;

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2, BackColor = Theme.Surface, Padding = new Padding(12, 12, 12, 0) };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 330));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.Absolute, 60));

        // ---- left: list ----
        var left = new TableLayoutPanel { Dock = DockStyle.Fill, RowCount = 3, BackColor = Theme.Surface, Margin = new Padding(0, 0, 14, 0) };
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.RowStyles.Add(new RowStyle(SizeType.Absolute, 50));
        _counter = new Label { Dock = DockStyle.Fill, ForeColor = Theme.Muted, Font = Theme.Small, TextAlign = ContentAlignment.MiddleLeft };
        left.Controls.Add(_counter, 0, 0);
        _list = new ListBox
        {
            Dock = DockStyle.Fill, DrawMode = DrawMode.OwnerDrawVariable, BorderStyle = BorderStyle.None,
            BackColor = Theme.Background, ForeColor = Theme.Foreground, IntegralHeight = false
        };
        _list.MeasureItem += (_, e) => e.ItemHeight = ((Entry)_list.Items[e.Index]).Header is null ? 54 : 34;
        _list.DrawItem += DrawEntry;
        _list.SelectedIndexChanged += (_, _) => OnListSelection();
        left.Controls.Add(_list, 0, 1);
        var add = Theme.Button("+  " + T("Novo botão personalizado", "New custom button"), (_, _) => AddCustom(), primary: false);
        add.Dock = DockStyle.Fill;
        add.Margin = new Padding(0, 8, 0, 4);
        left.Controls.Add(add, 0, 2);
        root.Controls.Add(left, 0, 0);

        // ---- right: editor ----
        var scroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, BackColor = Theme.Surface };
        var editor = new TableLayoutPanel
        {
            Dock = DockStyle.Top, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, ColumnCount = 1,
            BackColor = Theme.Surface, Padding = new Padding(4, 0, 18, 12)
        };
        editor.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        var head = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, BackColor = Theme.Surface, Margin = new Padding(0) };
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 168));
        head.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _preview = new Panel { Size = new Size(150, 112), Margin = new Padding(0, 4, 18, 0), BackColor = Theme.Surface };
        _preview.Paint += PaintPreview;
        head.Controls.Add(_preview, 0, 0);
        var headText = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, BackColor = Theme.Surface, Margin = new Padding(0) };
        _kind = new Label { AutoSize = true, ForeColor = Theme.Accent, Font = Theme.Section, Margin = new Padding(0, 4, 0, 4) };
        _name = new TextBox { Width = 300, MaxLength = NameLimit, BackColor = Theme.Background, ForeColor = Theme.Foreground, BorderStyle = BorderStyle.FixedSingle, Font = Theme.Title, Margin = new Padding(0, 0, 0, 6) };
        _name.PlaceholderText = T("Nome no botão", "Button label");
        _name.TextChanged += (_, _) => Edit(b => b.Label = _name.Text);
        _enabled = new CheckBox { AutoSize = true, Text = T("Mostrar este botão no celular", "Show this button on the phone"), ForeColor = Theme.Foreground, Margin = new Padding(0, 2, 0, 0) };
        _enabled.CheckedChanged += (_, _) => Edit(b => b.Enabled = _enabled.Checked);
        headText.Controls.AddRange([_kind, _name, _enabled]);
        head.Controls.Add(headText, 1, 0);
        editor.Controls.Add(head);

        editor.Controls.Add(Theme.SectionLabel(T("O que este botão faz", "What this button does")));
        _description = new Label { AutoSize = true, MaximumSize = new Size(560, 0), ForeColor = Theme.Foreground, Margin = new Padding(0, 0, 0, 4) };
        editor.Controls.Add(_description);

        _typeRow = new FlowLayoutPanel { AutoSize = true, WrapContents = true, BackColor = Theme.Surface, Margin = new Padding(0, 0, 0, 8) };
        _typeProgram = TypeChoice(T("Abrir programa", "Open program"), "open_program");
        _typeUrl = TypeChoice(T("Abrir site", "Open website"), "open_url");
        _typeHotkey = TypeChoice(T("Atalho de teclado", "Keyboard shortcut"), "hotkey");
        _typeRow.Controls.AddRange([_typeProgram, _typeUrl, _typeHotkey]);
        editor.Controls.Add(_typeRow);

        _targetRow = new TableLayoutPanel { Dock = DockStyle.Top, AutoSize = true, ColumnCount = 2, BackColor = Theme.Surface, Margin = new Padding(0) };
        _targetRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _targetRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _target = new TextBox { Dock = DockStyle.Fill, BackColor = Theme.Background, ForeColor = Theme.Foreground, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 6, 6, 0) };
        _target.TextChanged += (_, _) => Edit(b =>
        {
            b.Target = _target.Text.Trim();
            // A website button without its own name takes the site name: "youtube.com" becomes "YOUTUBE".
            if (b.Action == "open_url" && (IsPlaceholderLabel(b.Label) || b.Label == _autoLabel) && SiteName(b.Target) is { } site)
            {
                b.Label = _autoLabel = site;
                _loading = true;
                _name.Text = site;
                _loading = false;
            }
        });
        _hotkey = new HotkeyBox { Dock = DockStyle.Fill, Margin = new Padding(0, 4, 6, 0), Height = 34 };
        _hotkey.HotkeyChanged += (_, _) => Edit(b => b.Target = _hotkey.Combo);
        _browse = Theme.Button(T("Procurar…", "Browse…"), (_, _) => BrowseProgram());
        var targetHost = new Panel { Dock = DockStyle.Fill, Height = 40, BackColor = Theme.Surface, Margin = new Padding(0) };
        targetHost.Controls.Add(_target);
        targetHost.Controls.Add(_hotkey);
        // F13–F24 are not on physical keyboards, so they cannot be recorded: offer them in a list.
        var freeMenu = new ContextMenuStrip { BackColor = Theme.Raised, ForeColor = Theme.Foreground, ShowImageMargin = false, Renderer = new ToolStripProfessionalRenderer(new DarkMenuColors()) };
        foreach (var prefix in new[] { "", "CTRL+" })
        {
            var group = new ToolStripMenuItem(prefix.Length == 0 ? "F13 – F24" : "CTRL + F13 – F24") { ForeColor = Theme.Foreground };
            for (var f = 13; f <= 24; f++)
            {
                var combo = prefix + "F" + f;
                group.DropDownItems.Add(new ToolStripMenuItem(combo, null, (_, _) => _hotkey.SetCombo(combo, notify: true)) { ForeColor = Theme.Foreground, BackColor = Theme.Raised });
            }
            freeMenu.Items.Add(group);
        }
        _freeKey = Theme.Button(T("Tecla livre  ▾", "Free key  ▾"), null);
        _freeKey.Click += (_, _) => freeMenu.Show(_freeKey, new Point(0, _freeKey.Height));
        _tips.SetToolTip(_freeKey, T("Teclas que não existem no teclado: ótimas para ligar no OBS, Discord ou jogos sem conflito.",
            "Keys that do not exist on keyboards: great to bind in OBS, Discord or games without conflicts."));
        var side = new FlowLayoutPanel { AutoSize = true, WrapContents = false, BackColor = Theme.Surface, Margin = new Padding(0) };
        side.Controls.AddRange([_browse, _freeKey]);
        _targetRow.Controls.Add(targetHost, 0, 0);
        _targetRow.Controls.Add(side, 1, 0);
        editor.Controls.Add(_targetRow);
        _targetHint = new Label { AutoSize = true, MaximumSize = new Size(560, 0), ForeColor = Theme.Muted, Font = Theme.Small, Margin = new Padding(0, 4, 0, 0) };
        editor.Controls.Add(_targetHint);
        _validation = new Label { AutoSize = true, MaximumSize = new Size(560, 0), Font = Theme.Strong, Margin = new Padding(0, 8, 0, 0) };
        editor.Controls.Add(_validation);

        _iconTitle = Theme.SectionLabel(T("Ícone", "Icon"));
        editor.Controls.Add(_iconTitle);
        _icons = new FlowLayoutPanel { AutoSize = true, MaximumSize = new Size(9 * 46, 0), BackColor = Theme.Surface, Margin = new Padding(0) };
        foreach (var key in ButtonIcons.Keys)
        {
            var icon = new Button
            {
                Size = new Size(42, 42), Margin = new Padding(0, 0, 4, 4), FlatStyle = FlatStyle.Flat, Tag = key,
                Text = IconGlyphs.Glyph(key), Font = IconGlyphs.Font(14f), BackColor = Theme.Background,
                ForeColor = Theme.Foreground, Cursor = Cursors.Hand, UseVisualStyleBackColor = false
            };
            icon.FlatAppearance.BorderColor = Theme.Border;
            icon.FlatAppearance.MouseOverBackColor = Theme.Raised2;
            icon.Click += (_, _) => Edit(b => b.Icon = key);
            _tips.SetToolTip(icon, IconGlyphs.Name(key));
            _icons.Controls.Add(icon);
        }
        editor.Controls.Add(_icons);

        editor.Controls.Add(Theme.SectionLabel(T("Testar", "Try it")));
        var actions = new FlowLayoutPanel { AutoSize = true, BackColor = Theme.Surface, Margin = new Padding(0), WrapContents = false };
        _test = Theme.Button("▶  " + T("Testar no PC", "Test on this PC"), (_, _) => RunTest());
        _test.Margin = new Padding(0, 0, 8, 0);
        _clear = Theme.Button(T("Limpar este botão", "Clear this button"), (_, _) => ClearCurrent());
        _testStatus = new Label { AutoSize = true, ForeColor = Theme.Muted, Margin = new Padding(8, 9, 0, 0), MaximumSize = new Size(360, 0) };
        actions.Controls.AddRange([_test, _clear, _testStatus]);
        editor.Controls.Add(actions);

        scroll.Controls.Add(editor);
        root.Controls.Add(scroll, 1, 0);

        // ---- footer ----
        var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 3, BackColor = Theme.Surface, Margin = new Padding(0, 6, 0, 8) };
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        _footerStatus = new Label { Dock = DockStyle.Fill, ForeColor = Theme.Muted, Font = Theme.Small, TextAlign = ContentAlignment.MiddleLeft, AutoEllipsis = true };
        _undo = Theme.Button(T("Desfazer alterações", "Discard changes"), (_, _) => Reload());
        _save = Theme.Button(T("Salvar botões", "Save buttons"), (_, _) => Save(), primary: true);
        _save.MinimumSize = new Size(160, 38);
        footer.Controls.Add(_footerStatus, 0, 0);
        footer.Controls.Add(_undo, 1, 0);
        footer.Controls.Add(_save, 2, 0);
        root.Controls.Add(footer, 0, 1);
        root.SetColumnSpan(footer, 2);
        Controls.Add(root);

        _hotkeyDelay.Tick += (_, _) => { _hotkeyDelay.Stop(); FinishHotkeyTest(); };
        Reload();
    }

    // ------------------------------------------------------------------ data

    private sealed record Entry(string? Header, ButtonConfig? Button)
    {
        public override string ToString() => Header ?? Button?.Id ?? "";
    }

    private static ButtonConfig Clone(ButtonConfig b) => new()
    {
        Id = b.Id, Label = b.Label, Icon = b.Icon, Action = b.Action, Target = b.Target, Enabled = b.Enabled, BuiltIn = b.BuiltIn
    };

    private static string DefaultCustomLabel(ButtonConfig b) =>
        T("PERSONALIZADO ", "CUSTOM ") + b.Id.Replace("custom_", "", StringComparison.OrdinalIgnoreCase);

    private static bool IsPlaceholderLabel(string? label) =>
        string.IsNullOrWhiteSpace(label) || label.StartsWith("PERSONALIZADO", StringComparison.OrdinalIgnoreCase) ||
        label.StartsWith("CUSTOM", StringComparison.OrdinalIgnoreCase) || label.Equals(T("NOVO BOTÃO", "NEW BUTTON"), StringComparison.OrdinalIgnoreCase) ||
        label.Equals(T("SITE", "WEBSITE"), StringComparison.OrdinalIgnoreCase) || label.Equals(T("ATALHO", "SHORTCUT"), StringComparison.OrdinalIgnoreCase);

    private static string? SiteName(string? url)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Host.Length == 0) return null;
        var parts = uri.Host.Split('.', StringSplitOptions.RemoveEmptyEntries).Where(x => x is not ("www" or "m")).ToArray();
        if (parts.Length == 0) return null;
        var name = parts[0].ToUpperInvariant();
        return name.Length > NameLimit ? name[..NameLimit] : name;
    }

    private static string DisplayName(ButtonConfig b) =>
        b.BuiltIn ? AppLanguage.BuiltInButtonLabel(b.Id, b.Label) : string.IsNullOrWhiteSpace(b.Label) ? DefaultCustomLabel(b) : b.Label.Trim();

    private static string IconKey(ButtonConfig b)
    {
        var key = b.BuiltIn ? ButtonConfig.DefaultIcon(b.Id) : b.Icon;
        return ButtonIcons.Keys.Contains(key) ? key : "star";
    }

    private bool IsEmptySlot(ButtonConfig b) => !b.BuiltIn && b.Action is "none" or "";

    private bool Works(ButtonConfig b) => _commands?.IsAvailable(b) ?? Validate(b).Ok;

    /// <summary>Plain-language check of a button's setup.</summary>
    private static (bool Ok, string Text) Validate(ButtonConfig b)
    {
        if (b.BuiltIn) return (true, "");
        var target = b.Target?.Trim() ?? "";
        switch (b.Action)
        {
            case "open_program":
                if (target.Length == 0) return (false, T("Escolha o programa em Procurar… (.exe ou atalho .lnk).", "Pick the program with Browse… (.exe or .lnk shortcut)."));
                var ext = Path.GetExtension(target);
                if (!ext.Equals(".exe", StringComparison.OrdinalIgnoreCase) && !ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase))
                    return (false, T("Use um arquivo .exe ou um atalho .lnk.", "Use an .exe file or a .lnk shortcut."));
                return CommandService.IsAllowedProgram(target)
                    ? (true, T("Pronto: abre ", "Ready: opens ") + Path.GetFileName(target))
                    : (false, T("Arquivo não encontrado neste PC.", "File not found on this PC."));
            case "open_url":
                if (target.Length == 0) return (false, T("Digite o endereço, por exemplo https://www.youtube.com", "Type the address, e.g. https://www.youtube.com"));
                return CommandService.IsAllowedUrl(target)
                    ? (true, T("Pronto: abre ", "Ready: opens ") + (Uri.TryCreate(target, UriKind.Absolute, out var uri) && uri.Host.Length > 0 ? uri.Host : target))
                    : (false, T("O endereço precisa começar com https://, http:// ou steam://", "The address must start with https://, http:// or steam://"));
            case "hotkey":
                if (target.Length == 0) return (false, T("Clique na caixa e pressione o atalho.", "Click the box and press the shortcut."));
                return InputSender.CanParseShortcut(target)
                    ? (true, T("Pronto: envia ", "Ready: sends ") + target + T(" para a janela ativa do PC.", " to the active window on the PC."))
                    : (false, T("Atalho não reconhecido. Grave de novo pressionando as teclas.", "Shortcut not recognized. Record it again by pressing the keys."));
            default:
                return (false, T("Escolha acima o que este botão deve fazer.", "Choose above what this button should do."));
        }
    }

    private static string Subtitle(ButtonConfig b)
    {
        if (b.BuiltIn) return AppLanguage.BuiltInButtonDescription(b.Id);
        var target = b.Target?.Trim() ?? "";
        return b.Action switch
        {
            "open_program" => target.Length > 0 ? T("Programa: ", "Program: ") + Path.GetFileNameWithoutExtension(target) : T("Programa (não escolhido)", "Program (not chosen)"),
            "open_url" => target.Length > 0 ? T("Site: ", "Website: ") + (Uri.TryCreate(target, UriKind.Absolute, out var uri) && uri.Host.Length > 0 ? uri.Host : target) : T("Site (sem endereço)", "Website (no address)"),
            "hotkey" => target.Length > 0 ? T("Atalho: ", "Shortcut: ") + target : T("Atalho (não gravado)", "Shortcut (not recorded)"),
            _ => T("Vaga livre — clique para configurar", "Free slot — click to set up")
        };
    }

    // ------------------------------------------------------------------ list

    private void Reload()
    {
        _hotkeyDelay.Stop();
        var keep = _current?.Id;
        _items = _store.Current.Buttons.Select(Clone).ToList();
        _dirty = false;
        FillList(keep);
        UpdateFooter(null);
    }

    private void FillList(string? selectId)
    {
        _list.BeginUpdate();
        _list.Items.Clear();
        _list.Items.Add(new Entry(T("PRONTOS PARA USAR", "READY TO USE"), null));
        foreach (var b in _items.Where(x => x.BuiltIn)) _list.Items.Add(new Entry(null, b));
        _list.Items.Add(new Entry(T("PERSONALIZADOS", "CUSTOM"), null));
        foreach (var b in _items.Where(x => !x.BuiltIn)) _list.Items.Add(new Entry(null, b));
        _list.EndUpdate();
        var index = 1;
        if (selectId is not null)
            for (var i = 0; i < _list.Items.Count; i++)
                if (((Entry)_list.Items[i]).Button?.Id == selectId) { index = i; break; }
        _list.SelectedIndex = index;
        UpdateCounter();
    }

    private void UpdateCounter()
    {
        var active = _items.Count(x => x.Enabled);
        var used = _items.Count(x => !x.BuiltIn && !IsEmptySlot(x));
        _counter.Text = T($"{active} no celular  •  {used} de {ButtonConfig.CustomSlots} personalizados em uso",
            $"{active} on the phone  •  {used} of {ButtonConfig.CustomSlots} custom in use");
    }

    private void OnListSelection()
    {
        if (_list.SelectedItem is not Entry entry) return;
        if (entry.Button is null)
        {
            // Section headers are not selectable: jump to the next real button.
            var next = Math.Min(_list.SelectedIndex + 1, _list.Items.Count - 1);
            if (next != _list.SelectedIndex) _list.SelectedIndex = next;
            return;
        }
        _hotkeyDelay.Stop();
        _testStatus.Text = "";
        _current = entry.Button;
        LoadCurrent();
    }

    private void DrawEntry(object? sender, DrawItemEventArgs e)
    {
        if (e.Index < 0 || e.Index >= _list.Items.Count) return;
        var entry = (Entry)_list.Items[e.Index];
        var g = e.Graphics;
        Theme.Smooth(g);
        using (var bg = new SolidBrush(Theme.Background)) g.FillRectangle(bg, e.Bounds);
        if (entry.Header is { } header)
        {
            TextRenderer.DrawText(g, header, Theme.Section, new Rectangle(e.Bounds.X + 14, e.Bounds.Y + 10, e.Bounds.Width - 20, e.Bounds.Height - 10),
                Theme.Muted, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
            return;
        }

        var b = entry.Button!;
        var selected = (e.State & DrawItemState.Selected) != 0;
        var card = Rectangle.Inflate(e.Bounds, -6, -3);
        using (var path = Theme.Rounded(card, 8))
        using (var fill = new SolidBrush(selected ? Theme.Raised2 : Theme.Background))
            g.FillPath(fill, path);
        if (selected)
            using (var bar = new SolidBrush(Theme.Accent)) g.FillRectangle(bar, card.X, card.Y + 10, 3, card.Height - 20);

        var empty = IsEmptySlot(b);
        var on = b.Enabled && !empty;
        var iconBox = new Rectangle(card.X + 12, card.Y + (card.Height - 34) / 2, 34, 34);
        using (var path = Theme.Rounded(iconBox, 8))
        using (var fill = new SolidBrush(on ? Theme.Tint(Theme.Accent, 0.22f, Theme.Background) : Theme.Raised))
            g.FillPath(fill, path);
        TextRenderer.DrawText(g, empty ? "\uE710" : IconGlyphs.Glyph(IconKey(b)), IconGlyphs.Font(13f), iconBox,
            on ? Theme.Accent : Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);

        var (tag, tagColor) = empty ? ("", Theme.Muted)
            : !b.Enabled ? (T("DESLIGADO", "OFF"), Theme.Muted)
            : Works(b) ? (T("NO CELULAR", "ON PHONE"), Theme.Green)
            : (T("VERIFICAR", "CHECK"), Theme.Orange);
        var right = card.Right - 10;
        if (tag.Length > 0)
        {
            var size = TextRenderer.MeasureText(g, tag, Theme.Tag);
            var pill = new Rectangle(right - size.Width - 10, card.Y + (card.Height - 20) / 2, size.Width + 10, 20);
            using (var path = Theme.Rounded(pill, 10))
            using (var fill = new SolidBrush(Theme.Tint(tagColor, 0.18f, Theme.Background)))
                g.FillPath(fill, path);
            TextRenderer.DrawText(g, tag, Theme.Tag, pill, tagColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            right = pill.X - 8;
        }
        var textX = iconBox.Right + 12;
        var width = Math.Max(20, right - textX);
        TextRenderer.DrawText(g, empty ? T("Vaga livre", "Free slot") : DisplayName(b), Theme.Strong,
            new Rectangle(textX, card.Y + 7, width, 22), empty ? Theme.Muted : Theme.Foreground,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, empty ? b.Id.Replace("custom_", "#", StringComparison.OrdinalIgnoreCase) : Subtitle(b), Theme.Small,
            new Rectangle(textX, card.Y + 27, width, 18), Theme.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    // ------------------------------------------------------------------ editor

    private RadioButton TypeChoice(string text, string action)
    {
        var radio = new RadioButton
        {
            Appearance = Appearance.Button, AutoSize = false, Size = new Size(150, 40), FlatStyle = FlatStyle.Flat,
            Text = text, Tag = action, TextAlign = ContentAlignment.MiddleCenter, Margin = new Padding(0, 0, 8, 0),
            BackColor = Theme.Background, ForeColor = Theme.Foreground, Cursor = Cursors.Hand, UseVisualStyleBackColor = false
        };
        radio.FlatAppearance.BorderColor = Theme.Border;
        radio.FlatAppearance.CheckedBackColor = Theme.Tint(Theme.Accent, 0.25f, Theme.Background);
        radio.FlatAppearance.MouseOverBackColor = Theme.Raised2;
        radio.CheckedChanged += (_, _) =>
        {
            radio.FlatAppearance.BorderColor = radio.Checked ? Theme.Accent : Theme.Border;
            if (radio.Checked) ChangeType(action);
        };
        return radio;
    }

    private void LoadCurrent()
    {
        var b = _current;
        if (b is null) return;
        _loading = true;
        try
        {
            var custom = !b.BuiltIn;
            _kind.Text = custom
                ? T("BOTÃO PERSONALIZADO  ", "CUSTOM BUTTON  ") + b.Id.Replace("custom_", "#", StringComparison.OrdinalIgnoreCase)
                : T("AÇÃO PRONTA DO PC MONITOR", "BUILT-IN ACTION");
            _name.Text = custom ? (IsEmptySlot(b) && IsPlaceholderLabel(b.Label) ? "" : b.Label) : DisplayName(b);
            _name.ReadOnly = !custom;
            _name.BackColor = custom ? Theme.Background : Theme.Surface;
            _enabled.Checked = b.Enabled;
            _tips.SetToolTip(_name, custom ? "" : T("O nome das ações prontas pode ser trocado no celular (DECK › EDITAR).", "Built-in names can be changed on the phone (DECK › EDIT)."));

            _description.Text = custom
                ? T("Escolha uma opção. Tudo fica guardado neste PC; o celular só envia o número do botão.", "Pick one. Everything is stored on this PC; the phone only sends the button number.")
                : AppLanguage.BuiltInButtonDescription(b.Id);
            _typeRow.Visible = custom;
            _typeProgram.Checked = b.Action == "open_program";
            _typeUrl.Checked = b.Action == "open_url";
            _typeHotkey.Checked = b.Action == "hotkey";
            if (b.Action is not ("open_program" or "open_url" or "hotkey"))
                foreach (var radio in new[] { _typeProgram, _typeUrl, _typeHotkey }) radio.FlatAppearance.BorderColor = Theme.Border;

            _iconTitle.Visible = custom;
            _icons.Visible = custom;
            _clear.Visible = custom && !IsEmptySlot(b);
            ShowTargetEditor();
        }
        finally { _loading = false; }
        RefreshDetails();
    }

    private void ShowTargetEditor()
    {
        var b = _current!;
        var custom = !b.BuiltIn;
        var action = custom ? b.Action : "";
        _targetRow.Visible = action is "open_program" or "open_url" or "hotkey";
        _hotkey.Visible = action == "hotkey";
        _target.Visible = action is "open_program" or "open_url";
        _browse.Visible = action == "open_program";
        _freeKey.Visible = action == "hotkey";
        _target.PlaceholderText = action == "open_url" ? "https://" : T("Caminho do programa", "Program path");
        if (action == "hotkey") _hotkey.SetCombo(b.Target, notify: false);
        else _target.Text = b.Target ?? "";
        _targetHint.Visible = custom && _targetRow.Visible;
        _targetHint.Text = action switch
        {
            "open_program" => T("Dica: os atalhos .lnk do Menu Iniciar também funcionam — a janela Procurar já abre nessa pasta.", "Tip: Start menu shortcuts (.lnk) work too — Browse opens in that folder."),
            "open_url" => T("Também aceita steam://rungameid/NÚMERO para abrir um jogo da Steam.", "steam://rungameid/NUMBER also works to start a Steam game."),
            "hotkey" => T("Clique na caixa e pressione as teclas (ex.: CTRL+SHIFT+M). Para não conflitar com nada, escolha uma tecla livre F13–F24 e configure a mesma no OBS, Discord ou jogo. Backspace apaga.",
                "Click the box and press the keys (e.g. CTRL+SHIFT+M). To avoid conflicts, pick a free key F13–F24 and bind the same in OBS, Discord or a game. Backspace clears."),
            _ => ""
        };
    }

    private void RefreshDetails()
    {
        var b = _current;
        if (b is null) return;
        _preview.Invalidate();
        foreach (Button icon in _icons.Controls)
        {
            var selected = string.Equals((string)icon.Tag!, IconKey(b), StringComparison.OrdinalIgnoreCase);
            icon.BackColor = selected ? Theme.Tint(Theme.Accent, 0.3f, Theme.Background) : Theme.Background;
            icon.ForeColor = selected ? Theme.Accent : Theme.Foreground;
            icon.FlatAppearance.BorderColor = selected ? Theme.Accent : Theme.Border;
        }
        if (b.BuiltIn)
        {
            var works = Works(b);
            _validation.Text = works ? "✓  " + T("Pronto para usar.", "Ready to use.") : "⚠  " + T("Programa não encontrado neste PC.", "Program not found on this PC.");
            _validation.ForeColor = works ? Theme.Green : Theme.Orange;
        }
        else
        {
            var (ok, text) = Validate(b);
            _validation.Text = (ok ? "✓  " : IsEmptySlot(b) ? "" : "⚠  ") + text;
            _validation.ForeColor = ok ? Theme.Green : IsEmptySlot(b) ? Theme.Muted : Theme.Orange;
        }
        if (!b.Enabled && !IsEmptySlot(b))
        {
            _validation.Text += "\n" + T("Desligado: marque \"Mostrar este botão no celular\" para usar.", "Off: tick \"Show this button on the phone\" to use it.");
        }
        _test.Enabled = _commands is not null && !IsEmptySlot(b);
        _list.Invalidate();
        UpdateCounter();
    }

    private void Edit(Action<ButtonConfig> change)
    {
        if (_loading || _current is null) return;
        change(_current);
        MarkDirty();
        RefreshDetails();
    }

    private void ChangeType(string action)
    {
        if (_loading || _current is null || _current.BuiltIn || _current.Action == action) return;
        var wasEmpty = IsEmptySlot(_current);
        _current.Action = action;
        _current.Target = null;
        if (wasEmpty)
        {
            _current.Enabled = true;
            if (IsPlaceholderLabel(_current.Label)) _current.Label = action switch { "open_url" => T("SITE", "WEBSITE"), "hotkey" => T("ATALHO", "SHORTCUT"), _ => "" };
            if (_current.Icon is "" or "star")
                _current.Icon = action switch { "open_url" => "globe", "hotkey" => "keyboard", _ => "apps" };
        }
        MarkDirty();
        LoadCurrent();
        if (action == "hotkey") _hotkey.Focus();
        else if (action == "open_url") _target.Focus();
    }

    private void BrowseProgram()
    {
        if (_current is null) return;
        using var dialog = new OpenFileDialog
        {
            Title = T("Escolha o programa ou atalho", "Choose the program or shortcut"),
            Filter = T("Programas e atalhos (*.exe;*.lnk)|*.exe;*.lnk", "Programs and shortcuts (*.exe;*.lnk)|*.exe;*.lnk"),
            InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu)
        };
        if (dialog.ShowDialog(FindForm()) != DialogResult.OK) return;
        _current.Target = dialog.FileName;
        _current.Enabled = true;
        if (IsPlaceholderLabel(_current.Label))
        {
            var name = Path.GetFileNameWithoutExtension(dialog.FileName).ToUpperInvariant();
            _current.Label = name.Length > NameLimit ? name[..NameLimit] : name;
        }
        MarkDirty();
        LoadCurrent();
    }

    private void AddCustom()
    {
        var slot = _items.FirstOrDefault(x => !x.BuiltIn && IsEmptySlot(x));
        if (slot is null)
        {
            MessageBox.Show(FindForm(), T($"As {ButtonConfig.CustomSlots} vagas personalizadas já estão em uso. Limpe uma delas para criar outro botão.",
                $"All {ButtonConfig.CustomSlots} custom slots are in use. Clear one to create another button."), "PC Monitor USB",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        for (var i = 0; i < _list.Items.Count; i++)
            if (((Entry)_list.Items[i]).Button == slot) { _list.SelectedIndex = i; break; }
        _typeProgram.Focus();
    }

    private void ClearCurrent()
    {
        if (_current is null || _current.BuiltIn) return;
        _current.Action = "none";
        _current.Target = null;
        _current.Enabled = false;
        _current.Icon = "star";
        _current.Label = DefaultCustomLabel(_current);
        MarkDirty();
        LoadCurrent();
    }

    private void PaintPreview(object? sender, PaintEventArgs e)
    {
        var g = e.Graphics;
        Theme.Smooth(g);
        g.Clear(Theme.Surface);
        var b = _current;
        var tile = new Rectangle(0, 0, _preview.Width - 1, _preview.Height - 19);
        var empty = b is null || IsEmptySlot(b);
        var on = b is not null && b.Enabled && !empty;
        using (var path = Theme.Rounded(tile, 14))
        {
            using var fill = new SolidBrush(on ? Theme.Tint(Theme.Accent, 0.2f, Theme.Background) : Theme.Background);
            g.FillPath(fill, path);
            using var pen = new Pen(on ? Theme.Tint(Theme.Accent, 0.6f, Theme.Background) : Theme.Border, 1.5f) { DashStyle = empty ? System.Drawing.Drawing2D.DashStyle.Dash : System.Drawing.Drawing2D.DashStyle.Solid };
            g.DrawPath(pen, path);
        }
        var glyph = empty ? "\uE710" : IconGlyphs.Glyph(IconKey(b!));
        TextRenderer.DrawText(g, glyph, IconGlyphs.Font(22f), new Rectangle(tile.X, tile.Y + 12, tile.Width, 40),
            on ? Theme.Accent : Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
        var label = b is null || empty ? T("VAGA LIVRE", "FREE SLOT") : DisplayName(b).ToUpperInvariant();
        TextRenderer.DrawText(g, label, Theme.Strong, new Rectangle(tile.X + 6, tile.Y + 56, tile.Width - 12, 26),
            on ? Theme.Foreground : Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        TextRenderer.DrawText(g, T("prévia no celular", "phone preview"), Theme.Tag, new Rectangle(0, tile.Bottom + 3, _preview.Width, 16),
            Theme.Muted, TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPadding);
    }

    // ------------------------------------------------------------------ test / save

    private ButtonConfig? _pendingTest;

    private void RunTest()
    {
        if (_commands is null || _current is null) return;
        var copy = Clone(_current);
        copy.Enabled = true;
        if (copy.Action == "hotkey")
        {
            // The shortcut goes to the active window: give the user time to click it.
            _pendingTest = copy;
            _testStatus.ForeColor = Theme.Accent;
            _testStatus.Text = T("Clique na janela que deve receber o atalho — enviando em 2 s…", "Click the window that should receive it — sending in 2 s…");
            _hotkeyDelay.Start();
            return;
        }
        ShowTestResult(_commands.Test(copy));
    }

    private void FinishHotkeyTest()
    {
        if (_pendingTest is null || _commands is null) return;
        ShowTestResult(_commands.Test(_pendingTest));
        _pendingTest = null;
    }

    private void ShowTestResult(CommandResult result)
    {
        _testStatus.ForeColor = result.Success ? Theme.Green : Theme.Orange;
        _testStatus.Text = result.Success ? "✓  " + T("Funcionou.", "It worked.") : "⚠  " + (result.Error ?? T("Não funcionou.", "It did not work."));
    }

    private void MarkDirty()
    {
        _dirty = true;
        UpdateFooter(null);
    }

    private void UpdateFooter(string? message)
    {
        _save.Enabled = _dirty;
        _undo.Enabled = _dirty;
        if (message is not null)
        {
            _footerStatus.ForeColor = Theme.Green;
            _footerStatus.Text = message;
        }
        else if (_dirty)
        {
            _footerStatus.ForeColor = Theme.Orange;
            _footerStatus.Text = "●  " + T("Alterações ainda não salvas (Ctrl+S salva).", "Unsaved changes (Ctrl+S saves).");
        }
        else
        {
            _footerStatus.ForeColor = Theme.Muted;
            _footerStatus.Text = T("Posição, cor e páginas dos botões são arrumadas no celular: aba DECK › EDITAR.",
                "Position, color and pages are arranged on the phone: DECK tab › EDIT.");
        }
    }

    public bool HasUnsavedChanges => _dirty;

    /// <summary>Selects a button in the list by id (used by the window and by the UI test).</summary>
    internal void Select(string id)
    {
        for (var i = 0; i < _list.Items.Count; i++)
            if (((Entry)_list.Items[i]).Button?.Id == id) { _list.SelectedIndex = i; return; }
    }

    public void Save()
    {
        if (!_dirty) return;
        foreach (var b in _items.Where(x => !x.BuiltIn))
        {
            b.Label = string.IsNullOrWhiteSpace(b.Label) ? DefaultCustomLabel(b) : b.Label.Trim();
            if (b.Label.Length > NameLimit) b.Label = b.Label[..NameLimit];
            if (b.Action == "hotkey") b.Target = InputSender.NormalizeShortcut(b.Target);
            if (!ButtonIcons.Keys.Contains(b.Icon)) b.Icon = "star";
            if (b.Action is "none" or "") b.Enabled = false;
        }
        var problems = _items.Where(x => x.Enabled && !Works(x)).Select(DisplayName).ToArray();
        if (problems.Length > 0 &&
            MessageBox.Show(FindForm(),
                T("Estes botões estão ligados mas ainda não funcionam e vão aparecer apagados no celular:\n\n• ", "These buttons are on but do not work yet and will appear dimmed on the phone:\n\n• ") +
                string.Join("\n• ", problems) + T("\n\nSalvar mesmo assim?", "\n\nSave anyway?"),
                "PC Monitor USB", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
            return;

        var config = _store.Current;
        config.Buttons = _items.Select(Clone).ToList();
        _store.Save(config);
        _dirty = false;
        LoadCurrent();
        UpdateFooter("✓  " + T("Salvo. O celular recebe os botões novos em alguns segundos.", "Saved. The phone gets the new buttons in a few seconds."));
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == (Keys.Control | Keys.S) && !_hotkey.Focused)
        {
            Save();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _hotkeyDelay.Dispose();
            _tips.Dispose();
        }
        base.Dispose(disposing);
    }
}

/// <summary>Dark colors for the "free key" menu.</summary>
internal sealed class DarkMenuColors : ProfessionalColorTable
{
    public override Color ToolStripDropDownBackground => Theme.Raised;
    public override Color MenuItemSelected => Theme.Raised2;
    public override Color MenuItemSelectedGradientBegin => Theme.Raised2;
    public override Color MenuItemSelectedGradientEnd => Theme.Raised2;
    public override Color MenuItemBorder => Theme.Accent;
    public override Color MenuBorder => Theme.Border;
    public override Color ImageMarginGradientBegin => Theme.Raised;
    public override Color ImageMarginGradientMiddle => Theme.Raised;
    public override Color ImageMarginGradientEnd => Theme.Raised;
}
