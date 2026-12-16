namespace PCMonitorUSB.Config;

public sealed class AppConfig
{
    public int Port { get; set; } = 8765;
    public int UpdateIntervalMs { get; set; } = 1000;
    public bool StartWithWindows { get; set; }
    public bool StartMinimized { get; set; }
    public bool ShowCpu { get; set; } = true;
    public bool ShowGpu { get; set; } = true;
    public bool ShowRam { get; set; } = true;
    public bool ShowVram { get; set; } = true;
    public bool ShowNetwork { get; set; }
    public bool ShowDisk { get; set; }
    public bool ShowFps { get; set; }
    public float CpuElevatedTemperature { get; set; } = 75;
    public float CpuCriticalTemperature { get; set; } = 90;
    public float GpuElevatedTemperature { get; set; } = 75;
    public float GpuCriticalTemperature { get; set; } = 90;
    public string Theme { get; set; } = "dark";
    public string Language { get; set; } = "auto";
    public bool AutoInstallApk { get; set; } = true;
    public bool EnableWakeOnLan { get; set; } = true;
    public bool RestrictAndroidModels { get; set; }
    public List<string> AllowedModelPrefixes { get; set; } = [];
    public List<ButtonConfig> Buttons { get; set; } = ButtonConfig.CreateDefaults();

    public void Normalize()
    {
        Port = Math.Clamp(Port, 1024, 65535);
        UpdateIntervalMs = UpdateIntervalMs switch
        {
            <= 750 => 500,
            <= 1500 => 1000,
            _ => 2000
        };
        CpuElevatedTemperature = Math.Clamp(CpuElevatedTemperature, 30, 110);
        CpuCriticalTemperature = Math.Clamp(CpuCriticalTemperature, CpuElevatedTemperature + 1, 120);
        GpuElevatedTemperature = Math.Clamp(GpuElevatedTemperature, 30, 110);
        GpuCriticalTemperature = Math.Clamp(GpuCriticalTemperature, GpuElevatedTemperature + 1, 120);
        Buttons ??= ButtonConfig.CreateDefaults();
        AllowedModelPrefixes ??= [];
        Language = Language?.ToLowerInvariant() is "pt" or "en" ? Language.ToLowerInvariant() : "auto";
    }
}

public sealed class ButtonConfig
{
    public string Id { get; set; } = "";
    public string Label { get; set; } = "";
    public string Icon { get; set; } = "";
    public string Action { get; set; } = "";
    public string? Target { get; set; }
    public bool Enabled { get; set; } = true;
    public bool BuiltIn { get; set; } = true;

    public const int CustomSlots = 12;

    public static List<ButtonConfig> CreateDefaults()
    {
        var list = new List<ButtonConfig>
        {
            new() { Id = "media_previous", Label = "ANTERIOR", Icon = "prev", Action = "media_previous" },
            new() { Id = "media_play_pause", Label = "PLAY/PAUSE", Icon = "play_pause", Action = "media_play_pause" },
            new() { Id = "media_next", Label = "PRÓXIMA", Icon = "next", Action = "media_next" },
            new() { Id = "mute", Label = "MUTE", Icon = "mute", Action = "mute" },
            new() { Id = "volume_down", Label = "VOL -", Icon = "vol_down", Action = "volume_down" },
            new() { Id = "volume_up", Label = "VOL +", Icon = "vol_up", Action = "volume_up" },
            new() { Id = "show_desktop", Label = "DESKTOP", Icon = "desktop", Action = "show_desktop" },
            new() { Id = "screenshot", Label = "CAPTURA", Icon = "screenshot", Action = "screenshot" },
            new() { Id = "open_explorer", Label = "ARQUIVOS", Icon = "folder", Action = "open_explorer" },
            new() { Id = "open_calculator", Label = "CALCULADORA", Icon = "calculator", Action = "open_calculator" },
            new() { Id = "task_view", Label = "JANELAS", Icon = "window", Action = "task_view" },
            new() { Id = "lock_pc", Label = "BLOQUEAR", Icon = "lock", Action = "lock_pc", Enabled = false },
            new() { Id = "open_settings", Label = "CONFIGURAÇÕES", Icon = "tune", Action = "open_settings", Enabled = false },
            new() { Id = "open_task_manager", Label = "TAREFAS", Icon = "activity", Action = "open_task_manager", Enabled = false },
            new() { Id = "open_steam", Label = "STEAM", Icon = "gamepad", Action = "open_steam", Enabled = false },
            new() { Id = "open_amd", Label = "AMD", Icon = "chip", Action = "open_amd", Enabled = false }
        };
        for (var i = 1; i <= CustomSlots; i++)
            list.Add(new ButtonConfig { Id = $"custom_{i}", Label = $"PERSONALIZADO {i}", Icon = "star", Action = "none", Enabled = false, BuiltIn = false });
        return list;
    }

    /// <summary>Icon of a built-in button; built-ins always use the current default (older configs stored emoji).</summary>
    public static string DefaultIcon(string id) =>
        CreateDefaults().FirstOrDefault(x => x.BuiltIn && string.Equals(x.Id, id, StringComparison.OrdinalIgnoreCase))?.Icon ?? "";
}

/// <summary>Icon keys understood by the Android panel (vector icons). Other text is shown as-is.</summary>
public static class ButtonIcons
{
    public static readonly string[] Keys =
    [
        "star", "bolt", "apps", "window", "globe", "folder", "music", "headphones", "mic", "chat",
        "gamepad", "record", "screenshot", "keyboard", "calculator", "activity", "chip", "desktop", "home",
        "lock", "power", "moon", "tune", "play_pause", "play", "pause", "prev", "next", "volume", "mute", "vol_down", "vol_up"
    ];
}
