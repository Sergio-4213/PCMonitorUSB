using System.Diagnostics;
using System.Net;
using System.Net.Http.Json;
using System.Net.Sockets;
using PCMonitorUSB;
using PCMonitorUSB.ADB;
using PCMonitorUSB.Commands;
using PCMonitorUSB.Config;
using PCMonitorUSB.Core;
using PCMonitorUSB.Server;
using PCMonitorUSB.UI;
using PCMonitorUSB.Localization;
using System.Text.Json;

AppLanguage.Configure("pt");

var tests = new List<(string Name, Func<Task> Run)>
{
    ("Parser ADB distingue autorizado e unauthorized", TestAdbParser),
    ("Versão do APK é validada contra o servidor e relançamento usa backoff", TestApkVersionAndBackoff),
    ("Seleção de sensores usa tipo, nome e prioridade", TestSensorSelection),
    ("GPU principal é escolhida sem misturar vídeo integrado e dedicado", TestPrimaryGpuSelection),
    ("Configuração normaliza porta e intervalo", TestConfigNormalization),
    ("Wake-on-LAN calcula broadcast e publica somente configuração validada", TestWakeOnLan),
    ("PresentMon calcula FPS real e valida o binário incorporado", TestPresentMonFps),
    ("Idioma alterna entre português e inglês", TestLocalization),
    ("Cor do Windows preserva RGB e descarta transparência", TestWindowsAccent),
    ("Inicialização elevada exige pasta protegida", TestStartupSecurity),
    ("Lista de comandos nega comando arbitrário", TestCommandAllowlist),
    ("API local exige token em todos os endpoints e limita abuso", TestLocalApi),
    ("Mídia: nome do app, posição e lista fixa de ações", TestMediaHelpers),
    ("Mídia e volume pela API autenticada (PC real)", TestMediaApi),
    ("Botões: ícones vetoriais, novos atalhos e 12 personalizados", TestButtonDefaults),
    ("Janela mantém título e botão Salvar dentro da área visível", TestWindowLayout),
    ("ADB genérico conecta Android USB real quando disponível", TestRealAdbCompatibility),
    ("LibreHardwareMonitor coleta no computador real", TestRealHardwareMonitor)
};

var failed = 0;
foreach (var test in tests)
{
    try
    {
        await test.Run();
        Console.WriteLine($"PASS  {test.Name}");
    }
    catch (Exception ex)
    {
        failed++;
        Console.WriteLine($"FAIL  {test.Name}: {ex.Message}");
    }
}

Console.WriteLine($"RESULTADO: {tests.Count - failed}/{tests.Count} testes passaram.");
return failed == 0 ? 0 : 1;

static Task TestWindowsAccent()
{
    Require(WindowsAccent.ToRgbHex(0xA17835C1) == "#7835C1", "Canais RGB trocados.");
    Require(WindowsAccent.ToRgbHex(0x00000000) == "#000000", "Preto válido perdido.");
    Require(WindowsAccent.ToRgbHex(0xFFFFFFFF) == "#FFFFFF", "Branco válido perdido.");
    var current = WindowsAccent.Read();
    Require(System.Text.RegularExpressions.Regex.IsMatch(current, "^#[0-9A-F]{6}$"), "Cor inválida.");
    Console.WriteLine($"      Windows accent={current}");
    return Task.CompletedTask;
}

static Task TestAdbParser()
{
    var devices = AdbManager.ParseDevices("""
        List of devices attached
        R58M123 unauthorized usb:1-2 transport_id:1
        192.0.2.1:5555 device product:j4core model:SM_J410F device:j4core transport_id:2
        """);
    Require(devices.Count == 2, "Quantidade incorreta.");
    Require(devices[0].State == "unauthorized", "Estado unauthorized perdido.");
    Require(devices[1].Model == "SM-J410F", "Modelo não normalizado.");
    Require(AdbManager.IsPhysicalUsbSerial("R58M123"), "Dispositivo USB físico foi rejeitado.");
    Require(!AdbManager.IsPhysicalUsbSerial("192.0.2.1:5555"), "ADB por rede não pode ser tratado como USB.");
    return Task.CompletedTask;
}

static Task TestApkVersionAndBackoff()
{
    Require(AdbManager.ParseVersionName("Packages:\n  Package [com.pcmonitorusb]\n    versionCode=15 minSdk=21\n    versionName=2.4.0\n") == "2.4.0", "versionName não extraído.");
    Require(AdbManager.ParseVersionName("Unable to find package") is null, "Pacote ausente deveria resultar em null.");
    Require(AdbManager.IsApkCompatible("2.4.0", "2.4.0"), "Mesma versão rejeitada.");
    Require(AdbManager.IsApkCompatible("2.4.3", "2.4.0"), "Patch diferente deveria ser compatível.");
    Require(!AdbManager.IsApkCompatible("2.3.3", "2.4.0"), "Minor diferente deveria ser incompatível.");
    Require(!AdbManager.IsApkCompatible("2.4.0-preview", "2.4.0"), "Build preview não publicado deveria ser sinalizado.");
    Require(AdbManager.IsApkCompatible(null, "2.4.0"), "Versão desconhecida não deve bloquear.");
    Require(AdbManager.RelaunchBackoff(1) == TimeSpan.FromSeconds(5), "Backoff inicial incorreto.");
    Require(AdbManager.RelaunchBackoff(3) == TimeSpan.FromSeconds(20), "Backoff intermediário incorreto.");
    Require(AdbManager.RelaunchBackoff(50) == TimeSpan.FromSeconds(60), "Backoff deve ser limitado a 60 s.");
    Console.WriteLine($"      Servidor={AdbManager.ServerVersion}");
    return Task.CompletedTask;
}

static Task TestSensorSelection()
{
    RawSensor[] sensors =
    [
        new("AMD Ryzen", "Cpu", "Core #1", "Temperature", 51, "/cpu/0/temp/1"),
        new("AMD Ryzen", "Cpu", "CPU Package", "Temperature", 63, "/cpu/0/temp/0"),
        new("AMD Ryzen", "Cpu", "CPU Total", "Load", 42, "/cpu/0/load/0")
    ];
    var package = HardwareMonitor.Pick(sensors, "Temperature", x =>
        x.Sensor.Equals("CPU Package", StringComparison.OrdinalIgnoreCase) ? 100 : 10);
    Require(package == 63, "CPU Package não foi priorizado.");
    var missing = HardwareMonitor.Pick(sensors, "Power", _ => 100);
    Require(!missing.HasValue, "Sensor inexistente não pode virar valor falso.");

    RawSensor[] motherboardSensors =
    [
        new("Nuvoton", "SuperIO", "System", "Temperature", 38, "/lpc/temp/0"),
        new("Nuvoton", "SuperIO", "CPU Core", "Temperature", 59, "/lpc/temp/1")
    ];
    var fallback = HardwareMonitor.PickCpuTemperature([], motherboardSensors, out var source);
    Require(fallback == 59 && source.Contains("placa-mãe", StringComparison.OrdinalIgnoreCase),
        "Fallback seguro da temperatura da CPU não foi selecionado.");
    return Task.CompletedTask;
}

static Task TestConfigNormalization()
{
    var config = new AppConfig { Port = 1, UpdateIntervalMs = 1300, CpuElevatedTemperature = 85, CpuCriticalTemperature = 80, Language = "inválido" };
    config.Normalize();
    Require(config.Port == 1024, "Porta mínima não aplicada.");
    Require(config.UpdateIntervalMs == 1000, "Intervalo não normalizado.");
    Require(config.CpuCriticalTemperature > config.CpuElevatedTemperature, "Limites térmicos inconsistentes.");
    Require(!config.RestrictAndroidModels && config.AutoInstallApk, "Compatibilidade Android ampla não está ativa por padrão.");
    Require(config.Language == "auto", "Idioma inválido não voltou ao modo automático.");

    var legacyRoot = Path.Combine(Path.GetTempPath(), "PCMonitorUSBTests", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(legacyRoot);
    var legacyPath = Path.Combine(legacyRoot, "config.json");
    File.WriteAllText(legacyPath, "{\"AllowedModelPrefixes\":[\"SM-J410\"]}");
    var migrated = new ConfigStore(legacyPath).Current;
    Require(!migrated.RestrictAndroidModels, "Configuração antiga continuou bloqueada ao Galaxy J4.");
    return Task.CompletedTask;
}

static Task TestWakeOnLan()
{
    var broadcast = WakeOnLanService.CalculateBroadcast(
        IPAddress.Parse("192.168.15.42"), IPAddress.Parse("255.255.255.0"));
    Require(broadcast.Equals(IPAddress.Parse("192.168.15.255")), "Broadcast /24 incorreto.");

    var broadcast16 = WakeOnLanService.CalculateBroadcast(
        IPAddress.Parse("10.20.30.40"), IPAddress.Parse("255.255.0.0"));
    Require(broadcast16.Equals(IPAddress.Parse("10.20.255.255")), "Broadcast /16 incorreto.");
    var detected = WakeOnLanService.Detect(true);
    Console.WriteLine(detected.Available
        ? $"      Adaptador={detected.AdapterName}; Broadcast={detected.BroadcastAddress}; Porta={detected.Port}"
        : $"      Wake-on-LAN indisponível neste ambiente: {detected.Reason}");
    return Task.CompletedTask;
}

static async Task TestPresentMonFps()
{
    var fps = PresentMonFpsProvider.CalculateFps([16.666, 16.667, 16.666, 16.667]);
    Require(fps is >= 59.9f and <= 60.1f, "Conversão de frame time para FPS está incorreta.");
    Require(!PresentMonFpsProvider.CalculateFps([double.NaN, 0.1]).HasValue,
        "A fonte de FPS aceitou amostras inválidas.");
    var csv = PresentMonFpsProvider.ParseCsvLine("\"Game, Test.exe\",123,0xABC,16.667");
    Require(csv.Count == 4 && csv[0] == "Game, Test.exe", "Parser CSV do PresentMon não preservou campo entre aspas.");

    var root = Path.Combine(Path.GetTempPath(), "PCMonitorUSBTests", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);
    using var provider = new PresentMonFpsProvider(root);
    provider.ProcessLine("Application,ProcessID,SwapChainAddress,MsBetweenPresents");
    provider.ProcessLine("game.exe,123,0xABC,16.666");
    provider.ProcessLine("game.exe,123,0xABC,16.667");
    provider.ProcessLine("game.exe,123,0xABC,16.666");
    var parsedFps = provider.GetFpsForProcess(123);
    Require(parsedFps is >= 59.9f and <= 60.1f, "Pipeline CSV do PresentMon não produziu 60 FPS.");
    provider.PrepareExecutable();
    Require(File.Exists(provider.ExecutablePath), "Binário incorporado do PresentMon não foi extraído.");
    using var stream = File.OpenRead(provider.ExecutablePath);
    var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));
    Require(hash == PresentMonFpsProvider.ExpectedSha256, "SHA-256 do PresentMon extraído é diferente do oficial.");
    var startInfo = new ProcessStartInfo(provider.ExecutablePath, "--help")
    {
        UseShellExecute = false,
        CreateNoWindow = true,
        RedirectStandardError = true,
        RedirectStandardOutput = true
    };
    using var process = Process.Start(startInfo) ?? throw new InvalidOperationException("PresentMon não abriu para validação.");
    var outputTask = process.StandardOutput.ReadToEndAsync();
    var errorTask = process.StandardError.ReadToEndAsync();
    await process.WaitForExitAsync();
    var versionOutput = (await outputTask) + (await errorTask);
    Require(versionOutput.Contains("PresentMon " + PresentMonFpsProvider.Version, StringComparison.Ordinal),
        "O binário incorporado não informou a versão esperada.");
    Console.WriteLine($"      PresentMon={PresentMonFpsProvider.Version}; SHA-256={hash[..12]}…; binário executável validado");
}

static Task TestLocalization()
{
    AppLanguage.Configure("en");
    Require(AppLanguage.CurrentCode == "en" && AppLanguage.T("Português", "English") == "English", "Idioma inglês não foi aplicado.");
    Require(AppLanguage.BuiltInButtonLabel("media_next", "fallback") == "NEXT", "Botão interno não foi traduzido para inglês.");
    AppLanguage.Configure("pt");
    Require(AppLanguage.CurrentCode == "pt" && AppLanguage.T("Português", "English") == "Português", "Idioma português não foi restaurado.");
    return Task.CompletedTask;
}

static Task TestStartupSecurity()
{
    var protectedPath = MainForm.GetSecureStartupExecutablePath();
    Require(MainForm.IsSecureStartupLocation(protectedPath), "O destino protegido de inicialização não foi reconhecido.");
    var writablePath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "PCMonitorServer.exe");
    Require(!MainForm.IsSecureStartupLocation(writablePath), "Uma cópia portátil gravável foi aceita como destino elevado.");
    return Task.CompletedTask;
}

static Task TestPrimaryGpuSelection()
{
    RawSensor[] sensors =
    [
        new("Intel UHD Graphics", "GpuIntel", "GPU Core", "Load", 12, "/gpu-intel/0/load/0", "/gpu-intel/0"),
        new("Intel UHD Graphics", "GpuIntel", "GPU Core", "Clock", 700, "/gpu-intel/0/clock/0", "/gpu-intel/0"),
        new("NVIDIA GeForce RTX", "GpuNvidia", "GPU Core", "Load", 2, "/gpu-nvidia/0/load/0", "/gpu-nvidia/0"),
        new("NVIDIA GeForce RTX", "GpuNvidia", "GPU Core", "Temperature", 45, "/gpu-nvidia/0/temp/0", "/gpu-nvidia/0"),
        new("NVIDIA GeForce RTX", "GpuNvidia", "GPU Core", "Clock", 1500, "/gpu-nvidia/0/clock/0", "/gpu-nvidia/0"),
        new("NVIDIA GeForce RTX", "GpuNvidia", "GPU Memory Total", "SmallData", 8192, "/gpu-nvidia/0/data/0", "/gpu-nvidia/0")
    ];
    var selected = HardwareMonitor.SelectPrimaryGpuSensors(sensors, null, out var key);
    Require(key == "/gpu-nvidia/0", "GPU dedicada com VRAM não foi priorizada.");
    Require(selected.All(x => x.Hardware == "NVIDIA GeForce RTX"), "Sensores de GPUs diferentes foram misturados.");
    return Task.CompletedTask;
}

static Task TestCommandAllowlist()
{
    var store = NewStore(FindFreePort());
    var service = new CommandService(store);
    foreach (var payload in new[]
    {
        "powershell -enc qualquer-coisa", "cmd.exe /c whoami", "../../Windows/System32/cmd.exe",
        "open_program", "media_play_pause;calc.exe", new string('A', 1024), "custom_1"
    })
    {
        var result = service.Execute(payload);
        Require(!result.Success, "Comando arbitrário foi aceito: " + payload[..Math.Min(payload.Length, 40)]);
    }
    return Task.CompletedTask;
}

static async Task TestLocalApi()
{
    var port = FindFreePort();
    var store = NewStore(port);
    var apiConfig = store.Current;
    apiConfig.ShowFps = true;
    store.Save(apiConfig);
    var commands = new CommandService(store);
    await using var server = new LocalServer(new FakeStatsProvider(), store, commands);
    await server.StartAsync();
    using var client = new HttpClient(new HttpClientHandler { UseProxy = false }) { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
    var root = await client.GetAsync("/");
    Require(root.StatusCode == HttpStatusCode.OK, "Painel local não respondeu 200.");
    Require(!root.Headers.Contains("Server"), "O servidor revelou sua implementação no cabeçalho Server.");
    Require(root.Headers.TryGetValues("Content-Security-Policy", out var csp) && csp.Any(), "Content-Security-Policy ausente.");
    Require(!root.Headers.Contains("Access-Control-Allow-Origin"), "CORS foi aberto indevidamente.");
    var statsWithoutToken = await client.GetAsync("/api/stats");
    Require(statsWithoutToken.StatusCode == HttpStatusCode.Unauthorized, "Stats sem token não foi negado.");
    client.DefaultRequestHeaders.Add("X-PCMonitor-Token", "token-incorreto");
    var statsWithWrongToken = await client.GetAsync("/api/stats");
    Require(statsWithWrongToken.StatusCode == HttpStatusCode.Unauthorized, "Stats com token incorreto não foi negado.");
    client.DefaultRequestHeaders.Remove("X-PCMonitor-Token");
    client.DefaultRequestHeaders.Add("X-PCMonitor-Token", server.ApiToken);
    var stats = await client.GetAsync("/api/stats");
    Require(stats.StatusCode == HttpStatusCode.OK, "Stats autenticado não respondeu 200.");
    var statsJson = await stats.Content.ReadFromJsonAsync<JsonElement>();
    Require(statsJson.GetProperty("fps").GetSingle() == 144, "A API não publicou o FPS real disponível.");
    var system = await client.GetFromJsonAsync<SystemProfile>("/api/system");
    Require(system?.Cpu == "AMD Ryzen 7 3800XT", "Configuração exata do PC não foi publicada.");
    var panelConfig = await client.GetFromJsonAsync<JsonElement>("/api/config");
    Require(panelConfig.GetProperty("accentColor").GetString() == WindowsAccent.Read(),
        "A API não publicou a cor de destaque real do Windows.");
    Require(panelConfig.GetProperty("language").GetString() == "pt", "A API não publicou o idioma selecionado para o Android.");
    Require(panelConfig.GetProperty("showFps").GetBoolean(), "A API não publicou a opção de FPS habilitada.");
    var wake = panelConfig.GetProperty("wakeOnLan");
    Require(wake.GetProperty("computerName").GetString() == Environment.MachineName,
        "A configuração Wake-on-LAN não identificou o computador real.");
    Require(wake.GetProperty("port").GetInt32() == 9, "A porta Wake-on-LAN não foi limitada ao valor seguro.");

    using var duplicateTokenRequest = new HttpRequestMessage(HttpMethod.Get, "/api/stats");
    duplicateTokenRequest.Headers.TryAddWithoutValidation("X-PCMonitor-Token", new[] { server.ApiToken, server.ApiToken });
    var duplicateToken = await client.SendAsync(duplicateTokenRequest);
    Require(duplicateToken.StatusCode == HttpStatusCode.Unauthorized, "Cabeçalho de token duplicado não foi negado.");

    using var invalidContent = new StringContent("command=cmd.exe");
    var invalidContentResponse = await client.PostAsync("/api/command", invalidContent);
    Require(invalidContentResponse.StatusCode == HttpStatusCode.BadRequest, "Content-Type inválido não foi negado.");
    using var oversized = new StringContent("{\"command\":\"" + new string('A', 9000) + "\"}", System.Text.Encoding.UTF8, "application/json");
    var oversizedResponse = await client.PostAsync("/api/command", oversized);
    Require(oversizedResponse.StatusCode == HttpStatusCode.RequestEntityTooLarge, "Corpo acima do limite não foi negado.");

    await Task.Delay(100);
    var rejected = await client.PostAsJsonAsync("/api/command", new { command = "cmd.exe" });
    Require(rejected.StatusCode == HttpStatusCode.BadRequest, "Comando fora da lista não foi rejeitado.");
    var flood = await client.PostAsJsonAsync("/api/command", new { command = "cmd.exe" });
    Require((int)flood.StatusCode == 429, "Limite de comandos em sequência não foi aplicado.");
    await server.StopAsync();
}

static async Task TestRealHardwareMonitor()
{
    using var monitor = new HardwareMonitor(1000);
    monitor.Start();
    await Task.Delay(2500);
    var snapshot = monitor.Current;
    Require(snapshot.Ram.Total > 0, "RAM física não foi lida.");
    Require(monitor.DetectedSensors.Count > 0, "LibreHardwareMonitor não enumerou sensores.");
    Console.WriteLine($"      CPU={snapshot.Cpu.Name}; Temp={snapshot.Cpu.Temperature?.ToString() ?? "--"}; Uso={snapshot.Cpu.Usage?.ToString() ?? "--"}");
    Console.WriteLine($"      GPU={snapshot.Gpu.Name}; Temp={snapshot.Gpu.Temperature?.ToString() ?? "--"}; Uso={snapshot.Gpu.Usage?.ToString() ?? "--"}; Sensores={monitor.DetectedSensors.Count}");
}

static Task TestWindowLayout()
{
    Exception? failure = null;
    var thread = new Thread(() =>
    {
        try
        {
            AppLanguage.Configure("pt");
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.SetDefaultFont(new Font("Segoe UI", 10f));
            var store = NewStore(FindFreePort());
            using var hardware = new HardwareMonitor(1000);
            var commands = new CommandService(store);
            var server = new LocalServer(hardware, store, commands);
            var dummyAdb = Path.Combine(Path.GetTempPath(), "PCMonitorUSBTests", "adb-dummy.exe");
            Directory.CreateDirectory(Path.GetDirectoryName(dummyAdb)!);
            File.WriteAllBytes(dummyAdb, []);
            var adb = new AdbManager(store, server, dummyAdb);
            using var form = new MainForm(store, hardware, server, adb, false, commands)
            {
                Size = new Size(947, 844), StartPosition = FormStartPosition.Manual,
                Location = new Point(-32000, -32000)
            };
            var tabs = Descendants(form).OfType<TabControl>().Single();
            tabs.SelectedIndex = 3;
            form.Show();
            Application.DoEvents();

            var title = Descendants(form).OfType<Label>().Single(x => x.Text == "PC MONITOR USB");
            var save = Descendants(form).OfType<Button>().Single(x => x.Text == "Salvar configurações");
            var serverToggle = Descendants(form).OfType<Button>().Single(x => x.Text == "Ligar servidor");
            Require(serverToggle.Enabled, "O botão para ligar o servidor não está disponível quando ele está parado.");
            var output = Path.Combine(Path.GetTempPath(), "PCMonitorUSBTests", "settings-layout-2.3.2.png");
            Directory.CreateDirectory(Path.GetDirectoryName(output)!);
            using var bitmap = new Bitmap(form.ClientSize.Width, form.ClientSize.Height);
            form.DrawToBitmap(bitmap, form.ClientRectangle);
            bitmap.Save(output);
            Console.WriteLine("      Captura=" + output);
            var saveBounds = new Rectangle(form.PointToClient(save.Parent!.PointToScreen(save.Location)), save.Size);
            Console.WriteLine($"      Janela={form.ClientSize}; Título={title.Bounds}; Salvar={saveBounds}");
            Require(title.Height >= title.PreferredHeight, "O nome do aplicativo ficou cortado no cabeçalho.");
            Require(saveBounds.Left >= 0 && saveBounds.Top >= 0 &&
                    saveBounds.Right <= form.ClientSize.Width && saveBounds.Bottom <= form.ClientSize.Height,
                "O botão Salvar ficou fora da janela.");

            // Buttons tab: list + editor, then turn custom_1 into a recorded shortcut and save it.
            tabs.SelectedIndex = 2;
            Application.DoEvents();
            var editor = Descendants(form).OfType<ButtonsEditor>().Single();
            SaveCapture(form, "buttons-list-2.5.1.png");
            editor.Select("custom_1");
            Descendants(editor).OfType<RadioButton>().Single(x => x.Text == "Atalho de teclado").Checked = true;
            Descendants(editor).OfType<HotkeyBox>().Single().SetCombo("ctrl + f13", notify: true);
            Application.DoEvents();
            SaveCapture(form, "buttons-hotkey-2.5.1.png");
            Require(editor.HasUnsavedChanges, "Editar o botão deveria marcar alterações pendentes.");
            editor.Save();
            var saved = store.Current.Buttons.Single(x => x.Id == "custom_1");
            Require(saved.Enabled && saved.Action == "hotkey" && saved.Target == "CTRL+F13" && saved.Icon == "keyboard",
                $"Botão salvo incorreto: {saved.Enabled} {saved.Action} {saved.Target} {saved.Icon}");
            Require(!editor.HasUnsavedChanges, "Depois de salvar não deveria haver alterações pendentes.");
            editor.Select("custom_2");
            Descendants(editor).OfType<RadioButton>().Single(x => x.Text == "Abrir site").Checked = true;
            Descendants(editor).OfType<TextBox>().Single(x => x.PlaceholderText == "https://").Text = "https://www.youtube.com/";
            Application.DoEvents();
            SaveCapture(form, "buttons-url-2.5.1.png");
            editor.Save();
            var site = store.Current.Buttons.Single(x => x.Id == "custom_2");
            Require(site.Enabled && site.Action == "open_url" && site.Label == "YOUTUBE" && site.Icon == "globe",
                $"Botão de site salvo incorreto: {site.Enabled} {site.Action} {site.Label} {site.Icon}");
            editor.Select("media_play_pause");
            Application.DoEvents();
            SaveCapture(form, "buttons-builtin-2.5.1.png");

            tabs.SelectedIndex = 0;
            Application.DoEvents();
            var dashboardOutput = Path.Combine(Path.GetTempPath(), "PCMonitorUSBTests", "dashboard-server-toggle-2.3.2.png");
            using var dashboardBitmap = new Bitmap(form.ClientSize.Width, form.ClientSize.Height);
            form.DrawToBitmap(dashboardBitmap, form.ClientRectangle);
            dashboardBitmap.Save(dashboardOutput);
            Console.WriteLine("      Captura do servidor=" + dashboardOutput);
            server.DisposeAsync().AsTask().GetAwaiter().GetResult();
            adb.DisposeAsync().AsTask().GetAwaiter().GetResult();
            form.Dispose();
        }
        catch (Exception ex)
        {
            failure = ex;
        }
    });
    thread.SetApartmentState(ApartmentState.STA);
    thread.Start();
    thread.Join();
    if (failure is not null) throw failure;
    return Task.CompletedTask;
}

static IEnumerable<Control> Descendants(Control root)
{
    foreach (Control child in root.Controls)
    {
        yield return child;
        foreach (var descendant in Descendants(child)) yield return descendant;
    }
}


static async Task TestRealAdbCompatibility()
{
    var adbPath = AdbProvisioner.FindAdbPath();
    if (!File.Exists(adbPath))
    {
        Console.WriteLine("      SKIP: ADB gerenciado não está disponível nesta máquina.");
        return;
    }

    var port = FindFreePort();
    var store = NewStore(port);
    var config = store.Current;
    config.AutoInstallApk = false;
    config.RestrictAndroidModels = false;
    store.Save(config);
    var commands = new CommandService(store);
    await using var server = new LocalServer(new FakeStatsProvider(), store, commands);
    await server.StartAsync();
    await using var adb = new AdbManager(store, server, adbPath);
    await adb.CheckAsync();
    Require(adb.Status.State is AdbConnectionState.Connected or AdbConnectionState.NoDevice,
        "ADB genérico entrou em estado inesperado: " + adb.Status.Message);
    if (adb.Status.State == AdbConnectionState.Connected)
        Console.WriteLine($"      Android USB={adb.Status.Model ?? adb.Status.Serial}; status={adb.Status.Message}");
    await server.StopAsync();
}

static Task TestMediaHelpers()
{
    Require(MediaService.FriendlyAppName("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify") == "Spotify", "AUMID empacotado.");
    Require(MediaService.FriendlyAppName("chrome.exe") == "Chrome", "Executável.");
    Require(MediaService.FriendlyAppName(@"C:\Program Files\VideoLAN\VLC\vlc.exe") == "Vlc", "Caminho completo.");
    Require(MediaService.FriendlyAppName("Microsoft.ZuneMusic_8wekyb3d8bbwe!Microsoft.ZuneMusic") == "ZuneMusic", "Nome com ponto.");
    Require(MediaService.FriendlyAppName(null) == "", "Nulo.");
    var now = DateTimeOffset.UtcNow;
    Require(MediaService.ComputePosition(10, now.AddSeconds(-5), 200, true, 1, now) == 15, "Extrapolação ao tocar.");
    Require(MediaService.ComputePosition(10, now.AddSeconds(-5), 200, false, 1, now) == 10, "Pausado não avança.");
    Require(MediaService.ComputePosition(198, now.AddSeconds(-30), 200, true, 1, now) == 200, "Limitado à duração.");
    Require(MediaService.ComputePosition(10, default, 200, true, 1, now) == 10, "Sem data de atualização.");
    foreach (var ok in new[] { "play_pause", "next", "previous" }) Require(MediaService.IsAllowedAction(ok), ok);
    foreach (var bad in new[] { null, "", "PLAY_PAUSE", "seek", "cmd.exe", "next;calc" }) Require(!MediaService.IsAllowedAction(bad), "Aceitou " + bad);
    Require(SystemVolume.ToPercent(0.456f) == 46 && SystemVolume.ToPercent(2f) == 100 && SystemVolume.ToPercent(-1f) == 0, "Escala de volume.");
    return Task.CompletedTask;
}

static async Task TestMediaApi()
{
    var port = FindFreePort();
    var store = NewStore(port);
    await using var server = new LocalServer(new FakeStatsProvider(), store, new CommandService(store), new MediaService());
    await server.StartAsync();
    using var client = new HttpClient { BaseAddress = new Uri($"http://127.0.0.1:{port}") };
    Require((await client.GetAsync("/api/media")).StatusCode == HttpStatusCode.Unauthorized, "Mídia sem token.");
    client.DefaultRequestHeaders.Add("X-PCMonitor-Token", server.ApiToken);
    using var media = JsonDocument.Parse(await client.GetStringAsync("/api/media"));
    var root = media.RootElement;
    Require(root.TryGetProperty("available", out _) && root.TryGetProperty("title", out _) && root.TryGetProperty("volume", out _), "Formato de /api/media.");
    var bad = await client.PostAsJsonAsync("/api/media/control", new { action = "cmd.exe /c calc" });
    Require(bad.StatusCode == HttpStatusCode.BadRequest, "Ação arbitrária de mídia aceita.");
    await Task.Delay(100);
    var badVolume = await client.PostAsJsonAsync("/api/media/volume", new { level = 150 });
    Require(badVolume.StatusCode == HttpStatusCode.BadRequest, "Volume fora da faixa aceito.");
    Console.WriteLine($"      disponível={root.GetProperty("available")} sessão={root.GetProperty("hasSession")} " +
                      $"app={root.GetProperty("app")} status={root.GetProperty("status")} volume={root.GetProperty("volume")}");
    // The real volume is read but deliberately not changed by the test.
    await server.StopAsync();
}

static Task TestButtonDefaults()
{
    var defaults = ButtonConfig.CreateDefaults();
    Require(defaults.Count(x => !x.BuiltIn) == ButtonConfig.CustomSlots && ButtonConfig.CustomSlots == 12, "Slots personalizados.");
    Require(defaults.Select(x => x.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() == defaults.Count, "IDs duplicados.");
    foreach (var button in defaults)
        Require(ButtonIcons.Keys.Contains(button.Icon), $"Ícone sem desenho no Android: {button.Id}={button.Icon}");
    Require(ButtonConfig.DefaultIcon("media_play_pause") == "play_pause" && ButtonConfig.DefaultIcon("custom_1") == "", "Ícone padrão.");
    Require(InputSender.CanParseShortcut("CTRL+SHIFT+F13") && InputSender.CanParseShortcut("WIN+NUM5") && InputSender.CanParseShortcut("PRTSC"), "Atalhos F13–F24, teclado numérico e PrintScreen.");
    Require(!InputSender.CanParseShortcut("CTRL+F25") && !InputSender.CanParseShortcut("CTRL+;") && !InputSender.CanParseShortcut("powershell"), "Atalho inválido aceito.");
    Require(InputSender.NormalizeShortcut(" ctrl + shift + f13 ") == "CTRL+SHIFT+F13", "Normalização do atalho.");
    Require(defaults.Single(x => x.Id == "lock_pc").Enabled == false, "Bloquear PC deve vir desligado.");
    return Task.CompletedTask;
}


static void SaveCapture(Form form, string name)
{
    var output = Path.Combine(Path.GetTempPath(), "PCMonitorUSBTests", name);
    Directory.CreateDirectory(Path.GetDirectoryName(output)!);
    using var bitmap = new Bitmap(form.ClientSize.Width, form.ClientSize.Height);
    form.DrawToBitmap(bitmap, form.ClientRectangle);
    bitmap.Save(output);
    Console.WriteLine("      Captura=" + output);
}

static ConfigStore NewStore(int port)
{
    var root = Path.Combine(Path.GetTempPath(), "PCMonitorUSBTests", Guid.NewGuid().ToString("N"));
    Directory.CreateDirectory(root);
    SimpleLog.Initialize(Path.Combine(root, "test.log"));
    var store = new ConfigStore(Path.Combine(root, "config.json"));
    var config = store.Current;
    config.Port = port;
    store.Save(config);
    return store;
}

static int FindFreePort()
{
    var listener = new TcpListener(IPAddress.Loopback, 0);
    listener.Start();
    var port = ((IPEndPoint)listener.LocalEndpoint).Port;
    listener.Stop();
    return port;
}

static void Require(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

sealed class FakeStatsProvider : IStatsProvider
{
    public SystemProfile Profile { get; } = new(
        "PC-TESTE", "Windows 11", "MSI B550M PRO-VDH WIFI", "AMD Ryzen 7 3800XT",
        "AMD Radeon RX 7600", ["AMD Radeon RX 7600"], 32);
    public StatsSnapshot Current { get; } = new(
        DateTimeOffset.UtcNow,
        new CpuStats("AMD Ryzen 7 3800XT", 62, 41, 4300, 71),
        new GpuStats("AMD Radeon RX 7600", 66, 78, 98, 2650, 2250, 5.4f, 8, 155, 1850, 52),
        new RamStats(14.2f, 32, 44),
        new NetworkStats(18.5f, 1.4f),
        new DiskStats(7, 55),
        144);
    public IReadOnlyList<RawSensor> DetectedSensors { get; } = Array.Empty<RawSensor>();
}
