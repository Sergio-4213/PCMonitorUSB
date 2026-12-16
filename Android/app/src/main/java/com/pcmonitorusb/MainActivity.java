package com.pcmonitorusb;

import android.app.Activity;
import android.app.ActivityManager;
import android.app.AlarmManager;
import android.app.PendingIntent;
import android.content.Context;
import android.content.Intent;
import android.content.SharedPreferences;
import android.content.res.Configuration;
import android.net.ConnectivityManager;
import android.net.NetworkInfo;
import android.graphics.Color;
import android.os.Build;
import android.os.Bundle;
import android.os.Handler;
import android.os.Looper;
import android.os.Process;
import android.os.SystemClock;
import android.text.format.DateFormat;
import android.util.Log;
import android.view.MotionEvent;
import android.view.View;
import android.view.Window;
import android.view.WindowManager;
import android.widget.Button;
import android.widget.PopupMenu;
import android.widget.TextView;

import com.pcmonitorusb.deck.DeckController;
import com.pcmonitorusb.media.MediaController;
import com.pcmonitorusb.model.MediaState;
import com.pcmonitorusb.model.PanelConfig;
import com.pcmonitorusb.model.StatsSnapshot;
import com.pcmonitorusb.network.ApiClient;
import com.pcmonitorusb.network.WakeOnLanSender;
import com.pcmonitorusb.os.AdminPanel;
import com.pcmonitorusb.os.BatteryMonitor;
import com.pcmonitorusb.os.DedicatedMode;
import com.pcmonitorusb.os.EventLog;
import com.pcmonitorusb.os.PanelSession;
import com.pcmonitorusb.theme.AccentPalette;
import com.pcmonitorusb.theme.PanelTheme;

import java.util.Locale;
import java.util.concurrent.Executor;
import java.util.concurrent.ScheduledThreadPoolExecutor;
import java.util.concurrent.TimeUnit;

public final class MainActivity extends Activity implements AdminPanel.Host, BatteryMonitor.Listener, PanelSession.Receiver,
        DeckController.Host, MediaController.Host {
    private static final String LOG_TAG = "PCMonitorUSB";
    private static final String DISPLAY_PREFS = "display";
    private static final long ADMIN_HOLD_MS = 3000;
    private static final long IDLE_DIM_AFTER_MS = 2 * 60 * 1000L;
    private static final long IDLE_CHECK_MS = 20 * 1000L;
    private static final float IDLE_BRIGHTNESS = 0.06f;
    private static final float HOT_BRIGHTNESS = 0.06f;
    private static final int COLOR_NORMAL = Color.rgb(102, 217, 142);
    private static final int COLOR_ELEVATED = Color.rgb(242, 166, 64);
    private static final int COLOR_CRITICAL = Color.rgb(238, 84, 84);
    private static final int COLOR_PRIMARY = Color.rgb(242, 243, 245);
    private static final int COLOR_SECONDARY = Color.rgb(169, 175, 184);
    private static final long PROTECTION_INTERVAL_MS = 10 * 60 * 1000L;
    private static final String WAKE_PREFS = "wake_on_lan";
    private static final int MODE_MONITOR = 0, MODE_MEDIA = 1, MODE_DECK = 2;
    private static final long MEDIA_POLL_MS = 1000;

    private final Handler ui = new Handler(Looper.getMainLooper());
    private final ScheduledThreadPoolExecutor worker = new ScheduledThreadPoolExecutor(1);
    private ApiClient api;
    private volatile PanelConfig panelConfig = new PanelConfig();
    private volatile StatsSnapshot lastStats;
    private volatile boolean destroyed;
    private volatile int consecutiveFailures;
    private volatile long lastConfigFetch;
    private volatile long lastSuccess;
    private volatile long lastMediaFetch;
    private volatile int mode = MODE_MONITOR;
    private DeckController deck;
    private MediaController media;
    private AccentPalette accentPalette;
    private PanelTheme panelTheme;
    private boolean protectionEnabled;
    private boolean clockRunning;
    private String appliedLanguage = "";
    private String clockPattern = "HH:mm:ss";
    private View root;
    private View monitorContent;
    private View mediaPanel;
    private View deckPanel;
    private View modeBar;
    private View wakePanel;
    private View sensorArea;
    private View cpuCard;
    private View gpuCard;
    private View memoryCard;
    private View cpuDetails;
    private View gpuDetails;
    private View networkGroup;
    private View diskGroup;
    private View fpsGroup;
    private TextView connectionStatus;
    private TextView clockValue;
    private TextView message;
    private TextView cpuName;
    private TextView cpuTemp;
    private TextView cpuUsage;
    private TextView cpuClock;
    private TextView cpuPower;
    private TextView gpuName;
    private TextView gpuTemp;
    private TextView gpuUsage;
    private TextView gpuHotspot;
    private TextView gpuClock;
    private TextView gpuVramClock;
    private TextView gpuPower;
    private TextView gpuFan;
    private TextView ramValue;
    private TextView ramUsage;
    private TextView vramValue;
    private TextView downloadValue;
    private TextView uploadValue;
    private TextView diskActivity;
    private TextView diskUsage;
    private TextView fpsValue;
    private Button modeMonitor;
    private Button modeMedia;
    private Button modeDeck;
    private Button wakeButton;
    private TextView wakeComputer;
    private TextView wakeStatus;
    private boolean dedicated;
    private boolean connectedState;
    private BatteryMonitor battery;
    private AdminPanel adminPanel;
    private float userBrightness = -1f;
    private boolean idleDimmed;
    private long lastTouch = SystemClock.elapsedRealtime();
    private final Runnable adminHold = () -> { if (!destroyed && adminPanel != null) adminPanel.open(); };

    private final Runnable idleTask = new Runnable() {
        @Override public void run() {
            if (destroyed) return;
            boolean pcAway = wakePanel != null && (wakePanel.getVisibility() == View.VISIBLE || consecutiveFailures >= 3);
            if (pcAway && !idleDimmed && SystemClock.elapsedRealtime() - lastTouch > IDLE_DIM_AFTER_MS) {
                idleDimmed = true;
                applyBrightness();
            }
            ui.postDelayed(this, IDLE_CHECK_MS);
        }
    };

    private final Runnable pollTask = new Runnable() {
        @Override public void run() {
            if (destroyed) return;
            try {
                StatsSnapshot stats = api.fetchStats();
                PanelConfig freshConfig = null;
                long now = SystemClock.elapsedRealtime();
                if (now - lastConfigFetch >= 10000 || lastConfigFetch == 0) {
                    freshConfig = api.fetchConfig();
                    panelConfig = freshConfig;
                    saveWakeConfiguration(freshConfig);
                    lastConfigFetch = now;
                }
                lastStats = stats;
                int currentMode = mode;
                if (currentMode != MODE_MONITOR && now - lastMediaFetch >= MEDIA_POLL_MS) {
                    lastMediaFetch = now;
                    media.poll(currentMode == MODE_MEDIA);
                }
                if (!connectedState) EventLog.add("Conectado ao servidor por USB");
                connectedState = true;
                consecutiveFailures = 0;
                lastSuccess = now;
                final PanelConfig updatedConfig = freshConfig;
                ui.post(() -> {
                    if (destroyed) return;
                    showConnected();
                    if (updatedConfig != null) {
                        if (applyServerLanguage(updatedConfig.language)) bindLayout();
                        else applyPanelConfig(updatedConfig);
                    }
                    renderStats(stats);
                });
            } catch (Exception failure) {
                consecutiveFailures++;
                if (consecutiveFailures == 3) {
                    if (connectedState) EventLog.add("Conexão perdida: " + failure.getClass().getSimpleName() + " " + failure.getMessage());
                    connectedState = false;
                }
                if (consecutiveFailures >= 3) ui.post(() -> showDisconnected());
            } finally {
                if (!destroyed) {
                    int base = Math.max(500, Math.min(2000, panelConfig.updateIntervalMs));
                    // Back off while the PC is away (off, sleeping, cable out) to save CPU and battery;
                    // capped at 4 s so the panel still returns quickly when the server comes back.
                    int delay = consecutiveFailures < 3 ? base : Math.min(4000, base * (consecutiveFailures - 1));
                    worker.schedule(this, delay, TimeUnit.MILLISECONDS);
                }
            }
        }
    };

    private final Runnable protectionTask = new Runnable() {
        @Override public void run() {
            if (destroyed) return;
            if (protectionEnabled && root != null) {
                int phase = (int) ((SystemClock.elapsedRealtime() / PROTECTION_INTERVAL_MS) % 5);
                float dp = getResources().getDisplayMetrics().density;
                float x = (phase == 1 ? 2 : phase == 2 ? -2 : phase == 3 ? 1 : phase == 4 ? -1 : 0) * dp;
                float y = (phase == 1 ? -1 : phase == 2 ? 1 : phase == 3 ? 2 : phase == 4 ? -2 : 0) * dp;
                root.setTranslationX(x);
                root.setTranslationY(y);
            }
            ui.postDelayed(this, PROTECTION_INTERVAL_MS);
        }
    };

    private final Runnable clockTask = new Runnable() {
        @Override public void run() {
            if (destroyed || !clockRunning) return;
            updateClock();
            long now = System.currentTimeMillis();
            long delay = 1000 - now % 1000;
            ui.postDelayed(this, Math.max(100, delay));
        }
    };

    @Override protected void onCreate(Bundle savedInstanceState) {
        super.onCreate(savedInstanceState);
        worker.setRemoveOnCancelPolicy(true);
        dedicated = DedicatedMode.isEnabled(this);
        if (dedicated && !launchedAsHome(getIntent())) {
            // The server launches ".MainActivity" explicitly. In dedicated mode the panel lives in the
            // HOME task: hand the token to that single instance instead of running a second panel.
            boolean delivered = PanelSession.deliver(getIntent());
            destroyed = true;
            finish();
            overridePendingTransition(0, 0);
            if (!delivered) new Handler(Looper.getMainLooper()).post(this::goHome);
            return;
        }
        EventLog.add("Painel iniciado" + (dedicated ? " (modo dedicado)" : ""));
        if (launchedAsHome(getIntent())) PanelSession.attachHome(this);
        applyIntent(getIntent());
        panelConfig = loadWakeConfiguration();
        SharedPreferences display = getSharedPreferences(DISPLAY_PREFS, MODE_PRIVATE);
        userBrightness = display.getFloat("brightness", -1f);
        protectionEnabled = display.getBoolean("protection", dedicated);
        mode = display.getInt("mode", MODE_MONITOR);
        adminPanel = new AdminPanel(this, this);
        deck = new DeckController(this, this);
        media = new MediaController(this, this);
        battery = new BatteryMonitor(this, this);
        applyKioskWindow();
        bindLayout();
        enterImmersiveMode();
        applyBrightness();
        battery.start();
        ui.postDelayed(protectionTask, PROTECTION_INTERVAL_MS);
        ui.postDelayed(idleTask, IDLE_CHECK_MS);
        worker.execute(pollTask);
    }

    @Override protected void onResume() {
        super.onResume();
        boolean nowDedicated = DedicatedMode.isEnabled(this);
        if (nowDedicated != dedicated) onDedicatedModeChanged();
        clockPattern = DateFormat.is24HourFormat(this) ? "HH:mm:ss" : "hh:mm:ss a";
        clockRunning = true;
        ui.removeCallbacks(clockTask);
        ui.post(clockTask);
    }

    @Override protected void onPause() {
        clockRunning = false;
        ui.removeCallbacks(clockTask);
        super.onPause();
    }

    @Override protected void onNewIntent(Intent intent) {
        super.onNewIntent(intent);
        setIntent(intent);
        applyIntent(intent);
        lastConfigFetch = 0;
        worker.execute(() -> {
            try { api.fetchConfig(); } catch (Exception ignored) { }
        });
    }

    @Override public void onConfigurationChanged(Configuration newConfig) {
        super.onConfigurationChanged(newConfig);
        bindLayout();
        enterImmersiveMode();
    }

    @Override public void onWindowFocusChanged(boolean hasFocus) {
        super.onWindowFocusChanged(hasFocus);
        if (hasFocus) enterImmersiveMode();
    }

    @Override protected void onDestroy() {
        destroyed = true;
        ui.removeCallbacksAndMessages(null);
        worker.shutdownNow();
        if (battery != null) battery.stop();
        PanelSession.detachHome(this);
        super.onDestroy();
    }

    private boolean launchedAsHome(Intent intent) {
        return intent != null && intent.getComponent() != null
                && DedicatedMode.ALIAS.equals(intent.getComponent().getClassName());
    }

    /** No live HOME panel (e.g. right after an update): open the home screen, which is the panel. */
    private void goHome() {
        Intent home = new Intent(Intent.ACTION_MAIN)
                .addCategory(Intent.CATEGORY_HOME)
                .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
        try {
            getApplicationContext().startActivity(home);
            EventLog.add("Painel HOME reaberto a pedido do servidor");
        } catch (RuntimeException exception) {
            Log.w(LOG_TAG, "Could not open dedicated home", exception);
        }
    }

    @Override public void onServerIntent(Intent intent) {
        ui.post(() -> {
            if (destroyed) return;
            applyIntent(intent);
            lastConfigFetch = 0;
            EventLog.add("Token do servidor atualizado");
        });
    }

    @Override public void onBackPressed() {
        // As the device home screen there is nothing "behind" the panel; Back must not leave it.
        if (!dedicated) super.onBackPressed();
    }

    @Override public boolean dispatchTouchEvent(MotionEvent event) {
        lastTouch = SystemClock.elapsedRealtime();
        if (idleDimmed) {
            idleDimmed = false;
            applyBrightness();
        }
        return super.dispatchTouchEvent(event);
    }

    @SuppressWarnings("deprecation")
    private void applyKioskWindow() {
        Window window = getWindow();
        if (dedicated) {
            // Show the panel directly after boot / over a non-secure keyguard and keep the display on.
            if (Build.VERSION.SDK_INT >= 27) {
                setShowWhenLocked(true);
                setTurnScreenOn(true);
            } else {
                window.addFlags(WindowManager.LayoutParams.FLAG_SHOW_WHEN_LOCKED
                        | WindowManager.LayoutParams.FLAG_DISMISS_KEYGUARD
                        | WindowManager.LayoutParams.FLAG_TURN_SCREEN_ON);
            }
            window.addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        } else {
            if (Build.VERSION.SDK_INT >= 27) {
                setShowWhenLocked(false);
                setTurnScreenOn(false);
            } else {
                window.clearFlags(WindowManager.LayoutParams.FLAG_SHOW_WHEN_LOCKED
                        | WindowManager.LayoutParams.FLAG_DISMISS_KEYGUARD
                        | WindowManager.LayoutParams.FLAG_TURN_SCREEN_ON);
            }
        }
    }

    private void applyBrightness() {
        float value = userBrightness;
        boolean hot = battery != null && battery.alertLevel() >= 2;
        if (hot) value = HOT_BRIGHTNESS;
        else if (idleDimmed) value = value < 0 ? IDLE_BRIGHTNESS : Math.min(value, IDLE_BRIGHTNESS);
        WindowManager.LayoutParams params = getWindow().getAttributes();
        if (params.screenBrightness != value) {
            params.screenBrightness = value;
            getWindow().setAttributes(params);
        }
    }

    // ---- AdminPanel.Host -------------------------------------------------------------------

    @Override public void setPanelBrightness(float value) {
        setActivityBrightness(value);
    }

    @Override public void restartPanel() {
        EventLog.add("Reinício do painel solicitado");
        Intent restart = new Intent(this, MainActivity.class).addFlags(Intent.FLAG_ACTIVITY_NEW_TASK | Intent.FLAG_ACTIVITY_CLEAR_TASK);
        int flags = PendingIntent.FLAG_CANCEL_CURRENT | (Build.VERSION.SDK_INT >= 23 ? PendingIntent.FLAG_IMMUTABLE : 0);
        PendingIntent pending = PendingIntent.getActivity(this, 1, restart, flags);
        AlarmManager alarms = (AlarmManager) getSystemService(Context.ALARM_SERVICE);
        if (alarms != null) alarms.set(AlarmManager.ELAPSED_REALTIME, SystemClock.elapsedRealtime() + 600, pending);
        finishAffinity();
        Process.killProcess(Process.myPid());
    }

    @Override public void onDedicatedModeChanged() {
        dedicated = DedicatedMode.isEnabled(this);
        applyKioskWindow();
        if (!destroyed) bindLayout();
        enterImmersiveMode();
    }

    @Override public String diagnosticsText() {
        StringBuilder out = new StringBuilder(640);
        String version = "--";
        try { version = getPackageManager().getPackageInfo(getPackageName(), 0).versionName; } catch (Exception ignored) { }
        out.append("PCMonitorOS / PCMonitorUSB ").append(version).append('\n');
        out.append("Modo dedicado: ").append(dedicated ? "ATIVO" : "desativado").append('\n');
        out.append("Aparelho: ").append(Build.MANUFACTURER).append(' ').append(Build.MODEL)
                .append(" • Android ").append(Build.VERSION.RELEASE).append(" (API ").append(Build.VERSION.SDK_INT).append(")\n");
        long since = lastSuccess == 0 ? -1 : (SystemClock.elapsedRealtime() - lastSuccess) / 1000;
        out.append("Servidor: ").append(connectedState ? "conectado" : "desconectado")
                .append(" • última resposta: ").append(since < 0 ? "nunca" : since + " s")
                .append(" • falhas seguidas: ").append(consecutiveFailures).append('\n');
        if (battery != null) {
            out.append(String.format(Locale.US, "Bateria: %d%% • %.1f °C • %d mV%n", battery.level, battery.temperatureC, battery.voltageMv));
            out.append("Saúde: ").append(battery.healthLabel()).append(" • ").append(battery.statusLabel()).append('\n');
        }
        ActivityManager manager = (ActivityManager) getSystemService(Context.ACTIVITY_SERVICE);
        if (manager != null) {
            ActivityManager.MemoryInfo memory = new ActivityManager.MemoryInfo();
            manager.getMemoryInfo(memory);
            out.append(String.format(Locale.US, "RAM livre: %d / %d MB%s%n", memory.availMem / 1048576, memory.totalMem / 1048576, memory.lowMemory ? " (BAIXA)" : ""));
            out.append(String.format(Locale.US, "Memória do painel: %d MB (heap Java)%n",
                    (Runtime.getRuntime().totalMemory() - Runtime.getRuntime().freeMemory()) / 1048576));
        }
        long uptime = SystemClock.elapsedRealtime() / 1000;
        out.append(String.format(Locale.US, "Tempo ligado: %dh %02dmin%n", uptime / 3600, (uptime % 3600) / 60));
        out.append("Brilho do painel: ").append(userBrightness < 0 ? "sistema" : Math.round(userBrightness * 100) + "%")
                .append(idleDimmed ? " (reduzido por ociosidade)" : "").append('\n');
        out.append("Proteção de tela: ").append(protectionEnabled ? "ativa" : "desativada");
        return out.toString();
    }

    // ---- BatteryMonitor.Listener -----------------------------------------------------------

    @Override public void onBatteryChanged(BatteryMonitor monitor) {
        ui.post(() -> {
            if (destroyed || message == null) return;
            applyBrightness();
            int alert = monitor.alertLevel();
            String temp = String.format(Locale.US, "%.1f°C", monitor.temperatureC);
            if (alert >= 2) setText(message, getString(R.string.battery_hot, temp));
            else if (alert == 1) setText(message, getString(R.string.battery_warm, temp));
            else {
                CharSequence current = message.getText();
                if (current.length() > 0 && (current.toString().contains("°C"))) setText(message, "");
            }
        });
    }

    private void applyIntent(Intent intent) {
        int port = intent.getIntExtra("api_port", 8765);
        String token = intent.getStringExtra("api_token");
        if (api == null) api = new ApiClient(port, token);
        else api.configure(port, token);
    }

    private void bindLayout() {
        setContentView(R.layout.activity_main);
        panelTheme = null;
        root = findViewById(R.id.root);
        monitorContent = findViewById(R.id.monitor_content);
        mediaPanel = findViewById(R.id.media_panel);
        deckPanel = findViewById(R.id.deck_panel);
        modeBar = findViewById(R.id.mode_bar);
        wakePanel = findViewById(R.id.wake_panel);
        sensorArea = findViewById(R.id.sensor_area);
        cpuCard = findViewById(R.id.cpu_card);
        gpuCard = findViewById(R.id.gpu_card);
        memoryCard = findViewById(R.id.memory_card);
        cpuDetails = findViewById(R.id.cpu_details);
        gpuDetails = findViewById(R.id.gpu_details);
        networkGroup = findViewById(R.id.network_group);
        diskGroup = findViewById(R.id.disk_group);
        fpsGroup = findViewById(R.id.fps_group);
        clockValue = findViewById(R.id.clock_value);
        connectionStatus = findViewById(R.id.connection_status);
        message = findViewById(R.id.message);
        cpuName = findViewById(R.id.cpu_name);
        cpuTemp = findViewById(R.id.cpu_temp);
        cpuUsage = findViewById(R.id.cpu_usage);
        cpuClock = findViewById(R.id.cpu_clock);
        cpuPower = findViewById(R.id.cpu_power);
        gpuName = findViewById(R.id.gpu_name);
        gpuTemp = findViewById(R.id.gpu_temp);
        gpuUsage = findViewById(R.id.gpu_usage);
        gpuHotspot = findViewById(R.id.gpu_hotspot);
        gpuClock = findViewById(R.id.gpu_clock);
        gpuVramClock = findViewById(R.id.gpu_vram_clock);
        gpuPower = findViewById(R.id.gpu_power);
        gpuFan = findViewById(R.id.gpu_fan);
        ramValue = findViewById(R.id.ram_value);
        ramUsage = findViewById(R.id.ram_usage);
        vramValue = findViewById(R.id.vram_value);
        downloadValue = findViewById(R.id.download_value);
        uploadValue = findViewById(R.id.upload_value);
        diskActivity = findViewById(R.id.disk_activity);
        diskUsage = findViewById(R.id.disk_usage);
        fpsValue = findViewById(R.id.fps_value);

        modeMonitor = findViewById(R.id.mode_monitor);
        modeMedia = findViewById(R.id.mode_media);
        modeDeck = findViewById(R.id.mode_deck);
        wakeButton = findViewById(R.id.wake_button);
        wakeComputer = findViewById(R.id.wake_computer);
        wakeStatus = findViewById(R.id.wake_status);
        updateClock();
        modeMonitor.setOnClickListener(v -> selectMode(MODE_MONITOR));
        modeMedia.setOnClickListener(v -> selectMode(MODE_MEDIA));
        modeDeck.setOnClickListener(v -> selectMode(MODE_DECK));
        deck.bind(root);
        media.bind(root);
        wakeButton.setOnClickListener(this::sendWakeOnLan);
        findViewById(R.id.menu_button).setOnClickListener(this::showMenu);
        bindAdminGesture();
        if (dedicated) {
            boolean landscape = getResources().getConfiguration().orientation == Configuration.ORIENTATION_LANDSCAPE;
            setText(findViewById(R.id.app_title), getString(landscape ? R.string.app_header_os_landscape : R.string.app_header_os));
        }
        applyPanelConfig(panelConfig);
        applyMode();
        if (lastStats != null && consecutiveFailures < 3) {
            showConnected();
            renderStats(lastStats);
        } else showDisconnected();
    }

    /** Holding the logo for 3 s opens the PIN-protected admin panel. */
    private void bindAdminGesture() {
        View logo = findViewById(R.id.brand_logo);
        logo.setOnTouchListener((view, event) -> {
            switch (event.getActionMasked()) {
                case MotionEvent.ACTION_DOWN:
                    view.setAlpha(0.6f);
                    ui.removeCallbacks(adminHold);
                    ui.postDelayed(adminHold, ADMIN_HOLD_MS);
                    return true;
                case MotionEvent.ACTION_UP:
                case MotionEvent.ACTION_CANCEL:
                    view.setAlpha(1f);
                    ui.removeCallbacks(adminHold);
                    return true;
                default:
                    return true;
            }
        });
    }

    private void applyPanelConfig(PanelConfig config) {
        applyWindowsAccent(config.accentColor);
        cpuCard.setVisibility(config.showCpu ? View.VISIBLE : View.GONE);
        gpuCard.setVisibility(config.showGpu ? View.VISIBLE : View.GONE);
        memoryCard.setVisibility(config.showRam || config.showVram || config.showNetwork || config.showDisk || config.showFps ? View.VISIBLE : View.GONE);
        ramValue.setVisibility(config.showRam ? View.VISIBLE : View.GONE);
        ramUsage.setVisibility(config.showRam ? View.VISIBLE : View.GONE);
        vramValue.setVisibility(config.showVram ? View.VISIBLE : View.GONE);
        networkGroup.setVisibility(config.showNetwork ? View.VISIBLE : View.GONE);
        diskGroup.setVisibility(config.showDisk ? View.VISIBLE : View.GONE);
        fpsGroup.setVisibility(config.showFps ? View.VISIBLE : View.GONE);
        if (!config.buttons.isEmpty() || lastConfigFetch != 0) deck.setServerButtons(config.buttons);
    }

    private void selectMode(int value) {
        if (value == mode) return;
        mode = value;
        getSharedPreferences(DISPLAY_PREFS, MODE_PRIVATE).edit().putInt("mode", value).apply();
        if (value != MODE_MONITOR) {
            // Fetch immediately instead of waiting for the next poll cycle.
            lastMediaFetch = SystemClock.elapsedRealtime();
            final boolean wantArt = value == MODE_MEDIA;
            worker.execute(() -> media.poll(wantArt));
        }
        applyMode();
    }

    private void applyMode() {
        monitorContent.setVisibility(mode == MODE_MONITOR ? View.VISIBLE : View.GONE);
        mediaPanel.setVisibility(mode == MODE_MEDIA ? View.VISIBLE : View.GONE);
        deckPanel.setVisibility(mode == MODE_DECK ? View.VISIBLE : View.GONE);
        cpuDetails.setVisibility(View.VISIBLE);
        gpuDetails.setVisibility(View.VISIBLE);
        panelTheme.tab(modeMonitor, mode == MODE_MONITOR);
        panelTheme.tab(modeMedia, mode == MODE_MEDIA);
        panelTheme.tab(modeDeck, mode == MODE_DECK);
    }
    private void applyWindowsAccent(String color) {
        String normalized = AccentPalette.normalize(color);
        if (panelTheme != null && accentPalette.source.equals(normalized)) return;
        accentPalette = new AccentPalette(normalized);
        panelTheme = new PanelTheme(accentPalette, getResources().getDisplayMetrics().density);
        root.setBackgroundColor(accentPalette.background);
        panelTheme.apply(root);
        panelTheme.button(wakeButton, true);
        panelTheme.tab(modeMonitor, mode == MODE_MONITOR);
        panelTheme.tab(modeMedia, mode == MODE_MEDIA);
        panelTheme.tab(modeDeck, mode == MODE_DECK);
        deck.setPalette(accentPalette);
        media.setPalette(accentPalette);
    }

    private void sendWakeOnLan(View view) {
        final PanelConfig config = panelConfig;
        if (!config.wakeOnLanAvailable) {
            setText(wakeStatus, getString(R.string.wake_unavailable));
            return;
        }
        if (!isWifiConnected()) {
            setText(wakeStatus, getString(R.string.wake_wifi_required));
            return;
        }

        wakeButton.setEnabled(false);
        wakeButton.setAlpha(0.65f);
        setText(wakeStatus, getString(R.string.wake_sending));
        final Context applicationContext = getApplicationContext();
        worker.execute(() -> {
            try {
                int sent = WakeOnLanSender.send(applicationContext, config.wakeMacAddress,
                        config.wakeBroadcastAddress, config.wakePort);
                Log.i(LOG_TAG, "Wake-on-LAN: " + sent + " magic packets sent over Wi-Fi to " +
                        config.wakeMacAddress + " / " + config.wakeBroadcastAddress);
                ui.post(() -> {
                    if (destroyed || wakeStatus == null) return;
                    setText(wakeStatus, getString(R.string.wake_sent));
                    wakeButton.setEnabled(true);
                    wakeButton.setAlpha(1f);
                });
            } catch (Exception exception) {
                Log.w(LOG_TAG, "Wake-on-LAN send failed", exception);
                ui.post(() -> {
                    if (destroyed || wakeStatus == null) return;
                    setText(wakeStatus, getString(R.string.wake_failed));
                    wakeButton.setEnabled(true);
                    wakeButton.setAlpha(1f);
                });
            }
        });
    }

    // ---- DeckController.Host / MediaController.Host -----------------------------------------

    @Override public void runCommand(String commandId) {
        worker.execute(() -> {
            ApiClient client = api;
            boolean ok = client != null && client.sendCommand(commandId);
            if (!ok) ui.post(() -> { if (!destroyed) showTemporaryMessage(getString(R.string.command_failed)); });
            else if (commandId.startsWith("media_") || commandId.startsWith("volume_") || commandId.equals("mute"))
                lastMediaFetch = 0;
        });
    }

    @Override public void showMessage(String text) {
        if (!destroyed && message != null) showTemporaryMessage(text);
    }

    @Override public ApiClient api() { return api; }

    @Override public Executor worker() { return worker; }

    @Override public void runOnUi(Runnable action) {
        ui.post(() -> { if (!destroyed) action.run(); });
    }
    private void renderStats(StatsSnapshot stats) {
        PanelConfig config = panelConfig;
        setText(cpuName, stats.cpu.name);
        setText(cpuTemp, format(stats.cpu.temperature, "%.0f°C"));
        setText(cpuUsage, format(stats.cpu.usage, "%.0f%%"));
        setText(cpuClock, Double.isNaN(stats.cpu.clock) ? "-- GHz" : String.format(Locale.US, "%.2f GHz", stats.cpu.clock / 1000.0));
        setText(cpuPower, format(stats.cpu.power, "%.0f W"));
        cpuTemp.setTextColor(temperatureColor(stats.cpu.temperature, config.cpuElevated, config.cpuCritical));

        setText(gpuName, stats.gpu.name);
        setText(gpuTemp, format(stats.gpu.temperature, "%.0f°C"));
        setText(gpuUsage, format(stats.gpu.usage, "%.0f%%"));
        setText(gpuHotspot, "HOTSPOT " + format(stats.gpu.hotspot, "%.0f°C"));
        setText(gpuClock, "CORE " + format(stats.gpu.clock, "%.0f MHz"));
        setText(gpuVramClock, "VRAM " + format(stats.gpu.vramClock, "%.0f MHz"));
        setText(gpuPower, format(stats.gpu.power, "%.0f W"));
        setText(gpuFan, "FAN " + format(stats.gpu.fanRPM, "%.0f RPM") + " / " + format(stats.gpu.fanPercent, "%.0f%%"));
        gpuTemp.setTextColor(temperatureColor(stats.gpu.temperature, config.gpuElevated, config.gpuCritical));
        gpuHotspot.setTextColor(temperatureColor(stats.gpu.hotspot, config.gpuElevated, config.gpuCritical));

        setText(ramValue, formatPair(stats.ram.used, stats.ram.total));
        setText(ramUsage, format(stats.ram.usage, "%.0f%%"));
        setText(vramValue, formatPair(stats.gpu.vramUsed, stats.gpu.vramTotal));
        setText(downloadValue, "↓ " + format(stats.network.download, "%.2f MB/s"));
        setText(uploadValue, "↑ " + format(stats.network.upload, "%.2f MB/s"));
        setText(diskActivity, getString(R.string.disk_format, format(stats.disk.activity, "%.0f%%")));
        setText(diskUsage, getString(R.string.usage_format, format(stats.disk.mainUsage, "%.0f%%")));
        setText(fpsValue, format(stats.fps, "%.0f"));
        deck.setStatus(deckStatus(stats));
        fpsGroup.setVisibility(config.showFps ? View.VISIBLE : View.GONE);
    }

    private void showConnected() {
        boolean returningFromWakeScreen = wakePanel.getVisibility() == View.VISIBLE;
        wakePanel.setVisibility(View.GONE);
        modeBar.setVisibility(View.VISIBLE);
        if (returningFromWakeScreen) applyMode();
        setText(connectionStatus, "● USB");
        connectionStatus.setTextColor(COLOR_NORMAL);
        sensorArea.setAlpha(1f);
        mediaPanel.setAlpha(1f);
        deckPanel.setAlpha(1f);
        if (getString(R.string.connection_lost).contentEquals(message.getText())) setText(message, "");
        getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        if (idleDimmed) {
            idleDimmed = false;
            applyBrightness();
        }
    }

    private void showDisconnected() {
        if (destroyed || connectionStatus == null) return;
        setText(connectionStatus, getString(R.string.disconnected));
        connectionStatus.setTextColor(COLOR_CRITICAL);
        setText(message, getString(R.string.connection_lost));
        sensorArea.setAlpha(0.42f);
        mediaPanel.setAlpha(0.42f);
        deckPanel.setAlpha(0.42f);
        clearValues();
        PanelConfig config = panelConfig;
        if (config.wakeOnLanEnabled) {
            boolean openingWakeScreen = wakePanel.getVisibility() != View.VISIBLE;
            modeBar.setVisibility(View.GONE);
            monitorContent.setVisibility(View.GONE);
            mediaPanel.setVisibility(View.GONE);
            deckPanel.setVisibility(View.GONE);
            wakePanel.setVisibility(View.VISIBLE);
            setText(message, "");
            setText(wakeComputer, config.wakeComputerName.length() == 0
                    ? getString(R.string.wake_not_configured) : config.wakeComputerName);
            wakeButton.setEnabled(config.wakeOnLanAvailable);
            wakeButton.setAlpha(config.wakeOnLanAvailable ? 1f : 0.4f);
            if (openingWakeScreen) setText(wakeStatus, config.wakeOnLanAvailable
                    ? getString(R.string.wake_instructions) : getString(R.string.wake_unavailable));
            getWindow().addFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
        } else {
            boolean returningFromWakeScreen = wakePanel.getVisibility() == View.VISIBLE;
            wakePanel.setVisibility(View.GONE);
            modeBar.setVisibility(View.VISIBLE);
            if (returningFromWakeScreen) applyMode();
        }
        if (!dedicated && !config.wakeOnLanEnabled && (lastSuccess == 0 || SystemClock.elapsedRealtime() - lastSuccess > 30000))
            getWindow().clearFlags(WindowManager.LayoutParams.FLAG_KEEP_SCREEN_ON);
    }

    @SuppressWarnings("deprecation")
    private boolean isWifiConnected() {
        ConnectivityManager manager = (ConnectivityManager) getSystemService(Context.CONNECTIVITY_SERVICE);
        NetworkInfo active = manager == null ? null : manager.getActiveNetworkInfo();
        return active != null && active.isConnected() && active.getType() == ConnectivityManager.TYPE_WIFI;
    }

    private void saveWakeConfiguration(PanelConfig config) {
        getSharedPreferences(WAKE_PREFS, MODE_PRIVATE).edit()
                .putString("accent", AccentPalette.normalize(config.accentColor))
                .putBoolean("enabled", config.wakeOnLanEnabled)
                .putBoolean("available", config.wakeOnLanAvailable)
                .putString("computer", config.wakeComputerName)
                .putString("mac", config.wakeMacAddress)
                .putString("broadcast", config.wakeBroadcastAddress)
                .putInt("port", config.wakePort)
                .putString("reason", config.wakeReason)
                .apply();
    }

    private PanelConfig loadWakeConfiguration() {
        SharedPreferences preferences = getSharedPreferences(WAKE_PREFS, MODE_PRIVATE);
        PanelConfig config = new PanelConfig();
        config.accentColor = AccentPalette.normalize(preferences.getString("accent", AccentPalette.DEFAULT));
        config.wakeOnLanEnabled = preferences.getBoolean("enabled", true);
        config.wakeOnLanAvailable = preferences.getBoolean("available", false);
        config.wakeComputerName = preferences.getString("computer", "");
        config.wakeMacAddress = preferences.getString("mac", "");
        config.wakeBroadcastAddress = preferences.getString("broadcast", "");
        config.wakePort = preferences.getInt("port", 9);
        config.wakeReason = preferences.getString("reason", "");
        return config;
    }

    private void clearValues() {
        setText(cpuTemp, "--°C"); setText(cpuUsage, "--%"); setText(cpuClock, "-- GHz"); setText(cpuPower, "-- W");
        setText(gpuTemp, "--°C"); setText(gpuUsage, "--%"); setText(gpuHotspot, "HOTSPOT --°C");
        setText(gpuClock, "CORE -- MHz"); setText(gpuVramClock, "VRAM -- MHz"); setText(gpuPower, "-- W"); setText(gpuFan, "FAN -- RPM / --%");
        setText(ramValue, "-- / -- GB"); setText(ramUsage, "--%"); setText(vramValue, "-- / -- GB");
        setText(downloadValue, "↓ -- MB/s"); setText(uploadValue, "↑ -- MB/s"); setText(diskActivity, getString(R.string.disk_value)); setText(diskUsage, getString(R.string.usage_value)); setText(fpsValue, "--");
        if (deck != null) deck.setStatus("");
    }

    /** One line above the deck: the song playing on the PC, otherwise a CPU/GPU summary. */
    private String deckStatus(StatsSnapshot stats) {
        MediaState playing = media == null ? null : media.current();
        if (playing != null && playing.hasTrack() && playing.isPlaying()) {
            String track = playing.artist.length() > 0 ? playing.title + "  —  " + playing.artist : playing.title;
            return getString(R.string.deck_status_track, track);
        }
        return "CPU " + format(stats.cpu.temperature, "%.0f°C") + "  " + format(stats.cpu.usage, "%.0f%%")
                + "   •   GPU " + format(stats.gpu.temperature, "%.0f°C") + "  " + format(stats.gpu.usage, "%.0f%%")
                + "   •   RAM " + format(stats.ram.usage, "%.0f%%");
    }

    private void showTemporaryMessage(String text) {
        setText(message, text);
        ui.postDelayed(() -> { if (text.contentEquals(message.getText())) setText(message, ""); }, 2200);
    }

    private void showMenu(View anchor) {
        PopupMenu popup = new PopupMenu(this, anchor);
        popup.getMenu().add(0, 1, 0, getString(R.string.brightness_normal));
        popup.getMenu().add(0, 2, 1, getString(R.string.brightness_low));
        popup.getMenu().add(0, 3, 2, getString(R.string.brightness_minimum));
        popup.getMenu().add(0, 4, 3, protectionEnabled ? getString(R.string.disable_protection) : getString(R.string.enable_protection));
        popup.getMenu().add(0, 5, 4, getString(R.string.admin_title));
        popup.setOnMenuItemClickListener(item -> {
            if (item.getItemId() == 1) setActivityBrightness(1f);
            else if (item.getItemId() == 2) setActivityBrightness(0.28f);
            else if (item.getItemId() == 3) setActivityBrightness(0.06f);
            else if (item.getItemId() == 4) {
                protectionEnabled = !protectionEnabled;
                getSharedPreferences(DISPLAY_PREFS, MODE_PRIVATE).edit().putBoolean("protection", protectionEnabled).apply();
                if (!protectionEnabled) { root.setTranslationX(0); root.setTranslationY(0); }
                showTemporaryMessage(getString(protectionEnabled ? R.string.protection_enabled : R.string.protection_disabled));
            } else if (item.getItemId() == 5) adminPanel.open();
            return true;
        });
        popup.show();
    }

    private void setActivityBrightness(float value) {
        userBrightness = value;
        getSharedPreferences(DISPLAY_PREFS, MODE_PRIVATE).edit().putFloat("brightness", value).apply();
        applyBrightness();
    }

    private void updateClock() {
        if (clockValue == null) return;
        setText(clockValue, DateFormat.format(clockPattern, System.currentTimeMillis()).toString());
    }

    @SuppressWarnings("deprecation")
    private boolean applyServerLanguage(String code) {
        if (!("pt".equals(code) || "en".equals(code)) || code.equals(appliedLanguage)) return false;
        Locale locale = new Locale(code);
        Configuration configuration = new Configuration(getResources().getConfiguration());
        configuration.setLocale(locale);
        getResources().updateConfiguration(configuration, getResources().getDisplayMetrics());
        appliedLanguage = code;
        return true;
    }

    private void enterImmersiveMode() {
        Window window = getWindow();
        window.setFlags(WindowManager.LayoutParams.FLAG_FULLSCREEN, WindowManager.LayoutParams.FLAG_FULLSCREEN);
        window.getDecorView().setSystemUiVisibility(
                View.SYSTEM_UI_FLAG_IMMERSIVE_STICKY |
                View.SYSTEM_UI_FLAG_FULLSCREEN |
                View.SYSTEM_UI_FLAG_HIDE_NAVIGATION |
                View.SYSTEM_UI_FLAG_LAYOUT_FULLSCREEN |
                View.SYSTEM_UI_FLAG_LAYOUT_HIDE_NAVIGATION |
                View.SYSTEM_UI_FLAG_LAYOUT_STABLE);
    }

    private static String format(double value, String pattern) {
        return Double.isNaN(value) || Double.isInfinite(value) ? pattern.replaceAll("%\\.?[0-9]*[df]", "--") : String.format(Locale.US, pattern, value);
    }

    private static String formatPair(double used, double total) {
        if (Double.isNaN(used) || Double.isNaN(total)) return "-- / -- GB";
        return String.format(Locale.US, "%.1f / %.1f GB", used, total);
    }

    private static int temperatureColor(double value, double elevated, double critical) {
        if (Double.isNaN(value)) return COLOR_SECONDARY;
        if (value >= critical) return COLOR_CRITICAL;
        if (value >= elevated) return COLOR_ELEVATED;
        return COLOR_PRIMARY;
    }

    private static void setText(TextView view, String value) {
        if (!value.contentEquals(view.getText())) view.setText(value);
    }
}
