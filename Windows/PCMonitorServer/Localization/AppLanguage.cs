using System.Globalization;

namespace PCMonitorUSB.Localization;

public static class AppLanguage
{
    private static bool _english = DetectEnglish();

    public static bool IsEnglish => _english;
    public static string CurrentCode => _english ? "en" : "pt";

    public static void Configure(string? setting)
    {
        _english = setting?.ToLowerInvariant() switch
        {
            "en" => true,
            "pt" => false,
            _ => DetectEnglish()
        };
    }

    public static string T(string portuguese, string english) => _english ? english : portuguese;

    public static string BuiltInButtonLabel(string id, string fallback) => id switch
    {
        "media_previous" => T("ANTERIOR", "PREVIOUS"),
        "media_play_pause" => "PLAY/PAUSE",
        "media_next" => T("PRÓXIMA", "NEXT"),
        "mute" => "MUTE",
        "volume_down" => "VOL -",
        "volume_up" => "VOL +",
        "show_desktop" => "DESKTOP",
        "open_task_manager" => T("TAREFAS", "TASK MANAGER"),
        "open_steam" => "STEAM",
        "open_amd" => "AMD",
        "screenshot" => T("CAPTURA", "SCREENSHOT"),
        "open_explorer" => T("ARQUIVOS", "FILES"),
        "open_calculator" => T("CALCULADORA", "CALCULATOR"),
        "task_view" => T("JANELAS", "TASK VIEW"),
        "lock_pc" => T("BLOQUEAR", "LOCK"),
        "open_settings" => T("CONFIGURAÇÕES", "SETTINGS"),
        _ => fallback
    };

    /// <summary>What a built-in button does, in plain words, for the Buttons tab.</summary>
    public static string BuiltInButtonDescription(string id) => id switch
    {
        "media_previous" => T("Volta para a música anterior (tecla de mídia do Windows).", "Goes back to the previous track (Windows media key)."),
        "media_play_pause" => T("Toca ou pausa o que estiver tocando no PC.", "Plays or pauses whatever is playing on the PC."),
        "media_next" => T("Pula para a próxima música.", "Skips to the next track."),
        "mute" => T("Liga ou desliga o mudo do Windows.", "Turns Windows mute on or off."),
        "volume_down" => T("Diminui o volume do Windows.", "Turns the Windows volume down."),
        "volume_up" => T("Aumenta o volume do Windows.", "Turns the Windows volume up."),
        "show_desktop" => T("Mostra a área de trabalho (Win+D).", "Shows the desktop (Win+D)."),
        "screenshot" => T("Abre a Ferramenta de Captura para recortar a tela (Win+Shift+S).", "Opens the Snipping Tool to capture the screen (Win+Shift+S)."),
        "open_explorer" => T("Abre o Explorador de Arquivos.", "Opens File Explorer."),
        "open_calculator" => T("Abre a Calculadora.", "Opens Calculator."),
        "task_view" => T("Mostra todas as janelas abertas (Win+Tab).", "Shows all open windows (Win+Tab)."),
        "lock_pc" => T("Bloqueia o computador, como Win+L.", "Locks the computer, like Win+L."),
        "open_settings" => T("Abre as Configurações do Windows.", "Opens Windows Settings."),
        "open_task_manager" => T("Abre o Gerenciador de Tarefas.", "Opens Task Manager."),
        "open_steam" => T("Abre a Steam, se estiver instalada.", "Opens Steam, if installed."),
        "open_amd" => T("Abre o AMD Software: Adrenalin, se estiver instalado.", "Opens AMD Software: Adrenalin, if installed."),
        _ => ""
    };

    private static bool DetectEnglish() =>
        !CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("pt", StringComparison.OrdinalIgnoreCase);
}
