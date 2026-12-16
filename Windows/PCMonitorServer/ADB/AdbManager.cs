using System.Diagnostics;
using System.IO.Compression;
using PCMonitorUSB.Commands;
using PCMonitorUSB.Config;
using static PCMonitorUSB.Localization.AppLanguage;
using PCMonitorUSB.Server;

namespace PCMonitorUSB.ADB;

public enum AdbConnectionState
{
    AdbMissing,
    NoDevice,
    Unauthorized,
    Offline,
    Incompatible,
    ReverseFailed,
    AppMissing,
    Connected,
    Error
}

public sealed record AdbStatus(AdbConnectionState State, string Message, string? Serial = null, string? Model = null)
{
    public static AdbStatus Initial { get; } = new(AdbConnectionState.AdbMissing, "ADB ainda nÃ£o verificado.");
}

public sealed record AdbDevice(
    string Serial,
    string State,
    string? Model,
    int? ApiLevel = null,
    bool AppInstalled = false);

public sealed class AdbManager : IAsyncDisposable
{
    public const string AndroidPackage = "com.pcmonitorusb";
    public const string AndroidActivity = "com.pcmonitorusb/.MainActivity";
    private const string LegacyAndroidPackage = "com.j4pcmonitor";
    public const int MinimumAndroidApi = 21;
    private readonly ConfigStore _config;
    private readonly LocalServer _server;
    private readonly string _adbPath;
    private CancellationTokenSource? _cts;
    private Task? _loop;
    private AdbStatus _status = AdbStatus.Initial;
    private string? _preparedSerial;
    private DateTimeOffset _nextRepair;
    private int _unansweredLaunches;
    private string? _versionCheckedSerial;
    private string? _installedApkVersion;

    /// <summary>Server version without build metadata, e.g. "2.4.0".</summary>
    public static string ServerVersion { get; } = (typeof(AdbManager).Assembly.GetName().Version is { } v)
        ? $"{v.Major}.{v.Minor}.{Math.Max(0, v.Build)}"
        : "0.0.0";

    /// <summary>Version name of the panel APK installed on the selected device, when known.</summary>
    public string? InstalledApkVersion => _installedApkVersion;

    /// <summary>
    /// Panel and server speak the same protocol when major.minor match. A mismatch (for example an
    /// unpublished preview APK) authenticates differently and leaves the panel disconnected forever.
    /// </summary>
    public static bool IsApkCompatible(string? apkVersion, string serverVersion)
    {
        if (string.IsNullOrWhiteSpace(apkVersion)) return true;
        static string MajorMinor(string value)
        {
            var core = value.Split('-', '+', ' ')[0];
            var parts = core.Split('.');
            return parts.Length >= 2 ? parts[0] + "." + parts[1] : core;
        }
        return string.Equals(MajorMinor(apkVersion.Trim()), MajorMinor(serverVersion), StringComparison.Ordinal)
               && !apkVersion.Contains("preview", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Delay before relaunching a panel that did not answer: 5, 10, 20, 40, 60 sâ€¦</summary>
    public static TimeSpan RelaunchBackoff(int unansweredLaunches) =>
        TimeSpan.FromSeconds(Math.Min(60, 5 * (1 << Math.Clamp(unansweredLaunches - 1, 0, 4))));

    public AdbManager(ConfigStore config, LocalServer server, string adbPath)
    {
        _config = config;
        _server = server;
        _adbPath = adbPath;
    }

    public event EventHandler<AdbStatus>? StatusChanged;
    public AdbStatus Status => _status;
    public string AdbPath => _adbPath;

    public void Start()
    {
        if (_loop is not null) return;
        _cts = new CancellationTokenSource();
        _loop = Task.Run(() => MonitorAsync(_cts.Token));
    }

    private async Task MonitorAsync(CancellationToken cancellationToken)
    {
        while (!cancellationToken.IsCancellationRequested)
        {
            try
            {
                await CheckAsync(cancellationToken).ConfigureAwait(false);
            }
            catch (OperationCanceledException) { break; }
            catch (Exception ex)
            {
                SetStatus(new AdbStatus(AdbConnectionState.Error, T("Falha ao consultar o ADB.", "Failed to query ADB.")));
                SimpleLog.Error("Falha no monitor ADB.", ex);
            }

            try { await Task.Delay(2000, cancellationToken).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
        }
    }

    public async Task CheckAsync(CancellationToken cancellationToken = default)
    {
        if (!File.Exists(_adbPath))
        {
            _preparedSerial = null;
            SetStatus(new AdbStatus(AdbConnectionState.AdbMissing, T("Os componentes ADB ainda nÃ£o foram baixados.", "ADB components have not been downloaded yet.")));
            return;
        }

        var result = await RunAdbAsync(["devices", "-l"], cancellationToken).ConfigureAwait(false);
        if (!result.Success)
        {
            SetStatus(new AdbStatus(AdbConnectionState.Error, T("O ADB nÃ£o respondeu corretamente.", "ADB did not respond correctly.")));
            return;
        }

        var devices = ParseDevices(result.Output);
        if (devices.Count == 0)
        {
            _preparedSerial = null;
            _versionCheckedSerial = null;
            SetStatus(new AdbStatus(AdbConnectionState.NoDevice, T("Nenhum dispositivo Android encontrado.", "No Android device was found.")));
            return;
        }

        var online = devices.Where(x => x.State.Equals("device", StringComparison.OrdinalIgnoreCase)).ToArray();
        if (online.Length == 0)
        {
            _preparedSerial = null;
            var unauthorized = devices.FirstOrDefault(x => x.State.Equals("unauthorized", StringComparison.OrdinalIgnoreCase));
            if (unauthorized is not null)
            {
                SetStatus(new AdbStatus(AdbConnectionState.Unauthorized,
                    T("Desbloqueie o Android e aceite a autorizaÃ§Ã£o de depuraÃ§Ã£o USB.", "Unlock the Android device and accept USB debugging authorization."), unauthorized.Serial, unauthorized.Model));
                return;
            }
            SetStatus(new AdbStatus(AdbConnectionState.Offline, T("Dispositivo ADB offline. Reconecte o cabo USB.", "ADB device is offline. Reconnect the USB cable.")));
            return;
        }

        var compatible = new List<AdbDevice>(online.Length);
        var foundNetworkDevice = false;
        var foundUnsupportedAndroid = false;
        foreach (var candidate in online)
        {
            if (!IsPhysicalUsbSerial(candidate.Serial))
            {
                foundNetworkDevice = true;
                continue;
            }

            var model = candidate.Model;
            var modelResult = await RunAdbAsync(["-s", candidate.Serial, "shell", "getprop", "ro.product.model"], cancellationToken).ConfigureAwait(false);
            if (modelResult.Success && !string.IsNullOrWhiteSpace(modelResult.Output)) model = modelResult.Output.Trim();
            model = NormalizeModel(model);

            var apiResult = await RunAdbAsync(["-s", candidate.Serial, "shell", "getprop", "ro.build.version.sdk"], cancellationToken).ConfigureAwait(false);
            int? apiLevel = apiResult.Success && int.TryParse(apiResult.Output.Trim(), out var parsedApi) ? parsedApi : null;
            if (apiLevel.HasValue && apiLevel.Value < MinimumAndroidApi)
            {
                foundUnsupportedAndroid = true;
                continue;
            }

            if (!IsCompatibleModel(model)) continue;
            var package = await RunAdbAsync(["-s", candidate.Serial, "shell", "pm", "path", AndroidPackage], cancellationToken).ConfigureAwait(false);
            var appInstalled = package.Success && package.Output.Contains("package:", StringComparison.OrdinalIgnoreCase);
            compatible.Add(candidate with { Model = model, ApiLevel = apiLevel, AppInstalled = appInstalled });
        }

        var selected = compatible
            .OrderByDescending(x => string.Equals(x.Serial, _preparedSerial, StringComparison.Ordinal))
            .ThenByDescending(x => x.AppInstalled)
            .ThenBy(x => x.Serial, StringComparer.Ordinal)
            .FirstOrDefault();

        if (selected is null)
        {
            _preparedSerial = null;
            var unauthorizedUsb = devices.FirstOrDefault(x =>
                x.State.Equals("unauthorized", StringComparison.OrdinalIgnoreCase) && IsPhysicalUsbSerial(x.Serial));
            if (unauthorizedUsb is not null)
            {
                SetStatus(new AdbStatus(AdbConnectionState.Unauthorized,
                    T("Desbloqueie o Android e aceite a autorizaÃ§Ã£o de depuraÃ§Ã£o USB.", "Unlock the Android device and accept USB debugging authorization."), unauthorizedUsb.Serial, unauthorizedUsb.Model));
                return;
            }
            var first = online[0];
            var reason = foundNetworkDevice && !foundUnsupportedAndroid
                ? T("Somente dispositivos Android conectados por USB sÃ£o aceitos; o ADB por rede foi ignorado.", "Only Android devices connected by USB are accepted; network ADB was ignored.")
                : foundUnsupportedAndroid
                    ? T($"O Android conectado Ã© antigo demais. Ã‰ necessÃ¡rio Android 5.0 / API {MinimumAndroidApi} ou superior.", $"The connected Android version is too old. Android 5.0 / API {MinimumAndroidApi} or later is required.")
                    : T("Android conectado, mas bloqueado pela restriÃ§Ã£o opcional de modelos.", "Android connected, but blocked by the optional model restriction.");
            SetStatus(new AdbStatus(AdbConnectionState.Incompatible,
                reason, first.Serial, NormalizeModel(first.Model)));
            return;
        }

        var newDevice = !string.Equals(_preparedSerial, selected.Serial, StringComparison.Ordinal);
        if (newDevice) _unansweredLaunches = 0;
        var panelConnected = _server.Connection.IsPanelConnected;
        if (panelConnected) _unansweredLaunches = 0;

        if (newDevice || (!panelConnected && DateTimeOffset.UtcNow >= _nextRepair))
        {
            // Full preparation: USB channel + (re)launch the panel with the current token.
            await PrepareDeviceAsync(selected, cancellationToken).ConfigureAwait(false);
        }
        else if (panelConnected && DateTimeOffset.UtcNow >= _nextRepair)
        {
            // Panel is answering: only keep the reverse channel fresh. Never relaunch the activity here,
            // so a phone in conventional mode is not pulled back to the panel every few seconds.
            await RefreshReverseAsync(selected, cancellationToken).ConfigureAwait(false);
            _nextRepair = DateTimeOffset.UtcNow.AddSeconds(30);
            SetConnectedStatus(selected);
        }
        else
            SetConnectedStatus(selected);
    }

    private async Task RefreshReverseAsync(AdbDevice device, CancellationToken cancellationToken)
    {
        var port = _config.Current.Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var reverse = await RunAdbAsync(["-s", device.Serial, "reverse", $"tcp:{port}", $"tcp:{port}"], cancellationToken).ConfigureAwait(false);
        if (!reverse.Success) SimpleLog.Warn($"adb reverse (manutenÃ§Ã£o) falhou: {TrimForLog(reverse.Output)}");
    }

    private async Task CheckInstalledVersionAsync(AdbDevice device, CancellationToken cancellationToken)
    {
        if (string.Equals(_versionCheckedSerial, device.Serial, StringComparison.Ordinal)) return;
        var dump = await RunAdbAsync(["-s", device.Serial, "shell", "dumpsys", "package", AndroidPackage], cancellationToken).ConfigureAwait(false);
        _installedApkVersion = dump.Success ? ParseVersionName(dump.Output) : null;
        _versionCheckedSerial = device.Serial;
        if (_installedApkVersion is not null && !IsApkCompatible(_installedApkVersion, ServerVersion))
            SimpleLog.Warn($"APK {_installedApkVersion} no Android nÃ£o corresponde ao servidor {ServerVersion}. Instale o APK da mesma versÃ£o.");
        else if (_installedApkVersion is not null)
            SimpleLog.Info($"APK do painel: {_installedApkVersion} (servidor {ServerVersion}).");
    }

    public static string? ParseVersionName(string dumpsysOutput)
    {
        foreach (var raw in dumpsysOutput.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!raw.StartsWith("versionName=", StringComparison.Ordinal)) continue;
            var value = raw["versionName=".Length..].Trim();
            return value.Length == 0 ? null : value;
        }
        return null;
    }

    private async Task PrepareDeviceAsync(AdbDevice device, CancellationToken cancellationToken)
    {
        var port = _config.Current.Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
        var reverse = await RunAdbAsync(["-s", device.Serial, "reverse", $"tcp:{port}", $"tcp:{port}"], cancellationToken).ConfigureAwait(false);
        if (!reverse.Success)
        {
            _preparedSerial = null;
            SetStatus(new AdbStatus(AdbConnectionState.ReverseFailed, T("NÃ£o foi possÃ­vel configurar o canal USB.", "Could not configure the USB channel."), device.Serial, device.Model));
            SimpleLog.Warn($"adb reverse falhou: {TrimForLog(reverse.Output)}");
            return;
        }

        if (!device.AppInstalled)
        {
            var apkPath = Path.Combine(AppContext.BaseDirectory, "PCMonitorUSB.apk");
            if (_config.Current.AutoInstallApk && File.Exists(apkPath))
            {
                var install = await RunAdbAsync(["-s", device.Serial, "install", "-r", apkPath], cancellationToken).ConfigureAwait(false);
                if (!install.Success || !install.Output.Contains("Success", StringComparison.OrdinalIgnoreCase))
                {
                    _preparedSerial = device.Serial;
                    _nextRepair = DateTimeOffset.UtcNow.AddSeconds(10);
                    SetStatus(new AdbStatus(AdbConnectionState.AppMissing,
                        T("Android conectado, mas a instalaÃ§Ã£o automÃ¡tica do APK falhou. Use 'Instalar/atualizar APK'.", "Android connected, but automatic APK installation failed. Use 'Install/update APK'."), device.Serial, device.Model));
                    SimpleLog.Warn($"InstalaÃ§Ã£o automÃ¡tica do APK falhou: {TrimForLog(install.Output)}");
                    return;
                }
                SimpleLog.Info($"APK instalado automaticamente em {device.Model ?? device.Serial}.");
            }
            else
            {
                _preparedSerial = device.Serial;
                _nextRepair = DateTimeOffset.UtcNow.AddSeconds(10);
                SetStatus(new AdbStatus(AdbConnectionState.AppMissing, T("Android conectado; instale o APK para iniciar o painel.", "Android connected; install the APK to start the panel."), device.Serial, device.Model));
                return;
            }
        }

        var package = await RunAdbAsync(["-s", device.Serial, "shell", "pm", "path", AndroidPackage], cancellationToken).ConfigureAwait(false);
        if (!package.Success || !package.Output.Contains("package:", StringComparison.OrdinalIgnoreCase))
        {
            _preparedSerial = device.Serial;
            _nextRepair = DateTimeOffset.UtcNow.AddSeconds(10);
            SetStatus(new AdbStatus(AdbConnectionState.AppMissing, T("Android conectado; instale o APK para iniciar o painel.", "Android connected; install the APK to start the panel."), device.Serial, device.Model));
            return;
        }

        await CheckInstalledVersionAsync(device, cancellationToken).ConfigureAwait(false);

        var start = await RunAdbAsync([
            "-s", device.Serial, "shell", "am", "start", "-n", AndroidActivity,
            "--es", "api_token", _server.ApiToken, "--ei", "api_port", port
        ], cancellationToken).ConfigureAwait(false);

        if (!start.Success)
        {
            _preparedSerial = device.Serial;
            _unansweredLaunches++;
            _nextRepair = DateTimeOffset.UtcNow + RelaunchBackoff(_unansweredLaunches);
            SetStatus(new AdbStatus(AdbConnectionState.Error, T("Canal USB criado, mas o APK nÃ£o pÃ´de ser iniciado.", "USB channel created, but the APK could not be started."), device.Serial, device.Model));
            SimpleLog.Warn($"Falha ao iniciar APK: {TrimForLog(start.Output)}");
            return;
        }

        await RemoveLegacyAndroidAppAsync(device.Serial, cancellationToken).ConfigureAwait(false);

        if (!string.Equals(_preparedSerial, device.Serial, StringComparison.Ordinal))
            SimpleLog.Info($"Dispositivo conectado e autorizado: {device.Model}.");
        _preparedSerial = device.Serial;
        // Give the panel time to answer; if it keeps silent, relaunch with exponential backoff
        // (5 s â†’ 60 s) instead of every few seconds forever.
        _unansweredLaunches++;
        _nextRepair = DateTimeOffset.UtcNow + RelaunchBackoff(_unansweredLaunches);
        if (_unansweredLaunches == 4)
            SimpleLog.Warn($"O painel Android nÃ£o respondeu apÃ³s {_unansweredLaunches} inicializaÃ§Ãµes (APK {_installedApkVersion ?? "?"}, servidor {ServerVersion}).");
        SetConnectedStatus(device);
    }

    private void SetConnectedStatus(AdbDevice device)
    {
        string message;
        if (_server.Connection.IsPanelConnected)
            message = T("Android conectado; painel comunicando por USB.", "Android connected; panel communicating over USB.");
        else if (!IsApkCompatible(_installedApkVersion, ServerVersion))
            message = T($"APK {_installedApkVersion} incompatÃ­vel com o servidor {ServerVersion}. Use 'Instalar/atualizar APK'.",
                        $"APK {_installedApkVersion} is incompatible with server {ServerVersion}. Use 'Install/update APK'.");
        else if (_unansweredLaunches >= 4)
            message = T("Canal USB pronto, mas o painel nÃ£o responde. Verifique se o app estÃ¡ aberto e atualizado.",
                        "USB channel ready, but the panel does not respond. Check that the app is open and up to date.");
        else
            message = T("Canal USB pronto; aguardando resposta do painel.", "USB channel ready; waiting for the panel to respond.");
        SetStatus(new AdbStatus(AdbConnectionState.Connected, message, device.Serial, device.Model));
    }

    public async Task<CommandResult> InstallApkAsync(string apkPath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(apkPath)) return new CommandResult(false, T("O arquivo APK nÃ£o foi encontrado ao lado do servidor.", "The APK file was not found next to the server."));
        var serial = _status.Serial;
        if (string.IsNullOrWhiteSpace(serial)) return new CommandResult(false, T("Conecte e autorize o dispositivo Android primeiro.", "Connect and authorize the Android device first."));
        var result = await RunAdbAsync(["-s", serial, "install", "-r", apkPath], cancellationToken).ConfigureAwait(false);
        if (!result.Success || !result.Output.Contains("Success", StringComparison.OrdinalIgnoreCase))
            return new CommandResult(false, T("Falha ao instalar o APK: ", "Failed to install the APK: ") + TrimForLog(result.Output));
        _preparedSerial = null;
        _versionCheckedSerial = null;
        _unansweredLaunches = 0;
        await RemoveLegacyAndroidAppAsync(serial, cancellationToken).ConfigureAwait(false);
        SimpleLog.Info("APK instalado/atualizado pelo ADB.");
        return new CommandResult(true);
    }

    private async Task RemoveLegacyAndroidAppAsync(string serial, CancellationToken cancellationToken)
    {
        var legacy = await RunAdbAsync(["-s", serial, "shell", "pm", "path", LegacyAndroidPackage], cancellationToken).ConfigureAwait(false);
        if (!legacy.Success || !legacy.Output.Contains("package:", StringComparison.OrdinalIgnoreCase)) return;

        var uninstall = await RunAdbAsync(["-s", serial, "uninstall", LegacyAndroidPackage], cancellationToken).ConfigureAwait(false);
        if (uninstall.Success && uninstall.Output.Contains("Success", StringComparison.OrdinalIgnoreCase))
            SimpleLog.Info("Aplicativo Android antigo removido apÃ³s validar a nova instalaÃ§Ã£o.");
        else
            SimpleLog.Warn("NÃ£o foi possÃ­vel remover automaticamente o aplicativo Android antigo.");
    }

    public static IReadOnlyList<AdbDevice> ParseDevices(string output)
    {
        var devices = new List<AdbDevice>();
        foreach (var rawLine in output.Split(['\r', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (rawLine.StartsWith("List of devices", StringComparison.OrdinalIgnoreCase) || rawLine.StartsWith('*')) continue;
            var parts = rawLine.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 2) continue;
            var modelPart = parts.FirstOrDefault(x => x.StartsWith("model:", StringComparison.OrdinalIgnoreCase));
            devices.Add(new AdbDevice(parts[0], parts[1], NormalizeModel(modelPart?[6..])));
        }
        return devices;
    }

    private bool IsCompatibleModel(string? model)
    {
        if (!_config.Current.RestrictAndroidModels) return true;
        var prefixes = _config.Current.AllowedModelPrefixes;
        if (prefixes.Count == 0) return true;
        return !string.IsNullOrWhiteSpace(model) && prefixes.Any(prefix =>
            model.StartsWith(prefix, StringComparison.OrdinalIgnoreCase));
    }

    private static string? NormalizeModel(string? model) => string.IsNullOrWhiteSpace(model)
        ? null
        : model.Trim().Replace('_', '-');

    public static bool IsPhysicalUsbSerial(string serial) =>
        !string.IsNullOrWhiteSpace(serial) &&
        !serial.Contains(':') &&
        !serial.StartsWith("emulator-", StringComparison.OrdinalIgnoreCase) &&
        !serial.StartsWith("adb-", StringComparison.OrdinalIgnoreCase);

    private async Task<(bool Success, string Output)> RunAdbAsync(IReadOnlyList<string> arguments, CancellationToken cancellationToken)
    {
        var start = new ProcessStartInfo
        {
            FileName = _adbPath,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        foreach (var argument in arguments) start.ArgumentList.Add(argument);
        using var process = new Process { StartInfo = start };
        process.Start();
        var stdout = process.StandardOutput.ReadToEndAsync(cancellationToken);
        var stderr = process.StandardError.ReadToEndAsync(cancellationToken);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(12));
        try
        {
            await process.WaitForExitAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            try { process.Kill(true); } catch { }
            return (false, "Tempo limite do ADB excedido.");
        }
        var output = (await stdout.ConfigureAwait(false)) + (await stderr.ConfigureAwait(false));
        return (process.ExitCode == 0, output.Trim());
    }

    private void SetStatus(AdbStatus status)
    {
        if (_status == status) return;
        _status = status;
        StatusChanged?.Invoke(this, status);
    }

    private static string TrimForLog(string text)
    {
        var safe = text.Replace('\r', ' ').Replace('\n', ' ').Trim();
        return safe.Length <= 240 ? safe : safe[..240];
    }

    public async ValueTask DisposeAsync()
    {
        _cts?.Cancel();
        if (_loop is not null)
        {
            try { await _loop.WaitAsync(TimeSpan.FromSeconds(3)); } catch { }
        }
        if (File.Exists(_adbPath) && !string.IsNullOrWhiteSpace(_preparedSerial))
        {
            var port = _config.Current.Port.ToString(System.Globalization.CultureInfo.InvariantCulture);
            try { await RunAdbAsync(["-s", _preparedSerial, "reverse", "--remove", $"tcp:{port}"], CancellationToken.None).ConfigureAwait(false); }
            catch { }
        }
        _cts?.Dispose();
    }
}

public static class AdbProvisioner
{
    public const string OfficialDownloadUrl = "https://dl.google.com/android/repository/platform-tools-latest-windows.zip";

    public static string GetManagedAdbPath() => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "PCMonitorUSB", "platform-tools", "adb.exe");

    public static string FindAdbPath()
    {
        var adjacent = Path.Combine(AppContext.BaseDirectory, "tools", "platform-tools", "adb.exe");
        if (File.Exists(adjacent)) return adjacent;
        var managed = GetManagedAdbPath();
        if (File.Exists(managed)) return managed;
        return managed;
    }

    public static async Task ProvisionAsync(IProgress<int>? progress = null, CancellationToken cancellationToken = default)
    {
        var appData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "PCMonitorUSB");
        Directory.CreateDirectory(appData);
        var zipPath = Path.Combine(appData, "platform-tools.download.zip");
        var installRoot = Path.Combine(appData, "platform-tools");
        var staging = Path.Combine(appData, "platform-tools.staging-" + Guid.NewGuid().ToString("N"));
        try
        {
            using var client = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            using var response = await client.GetAsync(OfficialDownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            var total = response.Content.Headers.ContentLength;
            await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken))
            await using (var output = new FileStream(zipPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, true))
            {
                var buffer = new byte[81920];
                long copied = 0;
                int read;
                while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
                {
                    await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                    copied += read;
                    if (total > 0) progress?.Report((int)(copied * 100 / total.Value));
                }
            }

            Directory.CreateDirectory(staging);
            using (var archive = ZipFile.OpenRead(zipPath))
            {
                var stagingFull = Path.GetFullPath(staging) + Path.DirectorySeparatorChar;
                foreach (var entry in archive.Entries)
                {
                    var relative = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                    if (relative.StartsWith("platform-tools" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                        relative = relative[("platform-tools".Length + 1)..];
                    if (string.IsNullOrWhiteSpace(relative)) continue;
                    var destination = Path.GetFullPath(Path.Combine(staging, relative));
                    if (!destination.StartsWith(stagingFull, StringComparison.OrdinalIgnoreCase))
                        throw new InvalidDataException("Entrada insegura no pacote Platform-Tools.");
                    if (entry.FullName.EndsWith('/')) Directory.CreateDirectory(destination);
                    else
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                        entry.ExtractToFile(destination, true);
                    }
                }
            }

            if (!File.Exists(Path.Combine(staging, "adb.exe")))
                throw new InvalidDataException("O pacote oficial nÃ£o contÃ©m adb.exe.");
            if (Directory.Exists(installRoot)) Directory.Move(installRoot, installRoot + ".old-" + Guid.NewGuid().ToString("N"));
            Directory.Move(staging, installRoot);
            progress?.Report(100);
            SimpleLog.Info("Android Platform-Tools baixado da fonte oficial.");
        }
        finally
        {
            try { if (File.Exists(zipPath)) File.Delete(zipPath); } catch { }
            try { if (Directory.Exists(staging)) Directory.Delete(staging, true); } catch { }
        }
    }
}
