package com.pcmonitorusb.os;

import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;
import android.content.IntentFilter;
import android.os.BatteryManager;

/**
 * Reads the battery state from the sticky ACTION_BATTERY_CHANGED broadcast (no extra permission,
 * no polling). Only reports what the hardware exposes; it never simulates a charge limit.
 */
public final class BatteryMonitor {
    public static final double WARM_C = 42.0;
    public static final double HOT_C = 47.0;

    public interface Listener { void onBatteryChanged(BatteryMonitor monitor); }

    public volatile int level = -1;
    public volatile double temperatureC = Double.NaN;
    public volatile int health = BatteryManager.BATTERY_HEALTH_UNKNOWN;
    public volatile int status = BatteryManager.BATTERY_STATUS_UNKNOWN;
    public volatile int plugged;
    public volatile int voltageMv;

    private final Context context;
    private final Listener listener;
    private boolean registered;
    private int lastAlertLevel = -1;

    private final BroadcastReceiver receiver = new BroadcastReceiver() {
        @Override public void onReceive(Context ctx, Intent intent) { update(intent); }
    };

    public BatteryMonitor(Context context, Listener listener) {
        this.context = context.getApplicationContext();
        this.listener = listener;
    }

    public void start() {
        if (registered) return;
        Intent sticky = context.registerReceiver(receiver, new IntentFilter(Intent.ACTION_BATTERY_CHANGED));
        registered = true;
        if (sticky != null) update(sticky);
    }

    public void stop() {
        if (!registered) return;
        try { context.unregisterReceiver(receiver); } catch (RuntimeException ignored) { }
        registered = false;
    }

    /** 0 = normal, 1 = warm, 2 = hot / unsafe health. */
    public int alertLevel() {
        if (health == BatteryManager.BATTERY_HEALTH_OVERHEAT || health == BatteryManager.BATTERY_HEALTH_DEAD
                || health == BatteryManager.BATTERY_HEALTH_OVER_VOLTAGE) return 2;
        if (Double.isNaN(temperatureC)) return 0;
        if (temperatureC >= HOT_C) return 2;
        if (temperatureC >= WARM_C) return 1;
        return 0;
    }

    public String healthLabel() {
        switch (health) {
            case BatteryManager.BATTERY_HEALTH_GOOD: return "boa / good";
            case BatteryManager.BATTERY_HEALTH_OVERHEAT: return "SUPERAQUECIDA / OVERHEAT";
            case BatteryManager.BATTERY_HEALTH_DEAD: return "SEM VIDA / DEAD";
            case BatteryManager.BATTERY_HEALTH_OVER_VOLTAGE: return "SOBRETENSÃO / OVER VOLTAGE";
            case BatteryManager.BATTERY_HEALTH_COLD: return "fria / cold";
            case BatteryManager.BATTERY_HEALTH_UNSPECIFIED_FAILURE: return "falha / failure";
            default: return "--";
        }
    }

    public String statusLabel() {
        switch (status) {
            case BatteryManager.BATTERY_STATUS_CHARGING: return "carregando / charging";
            case BatteryManager.BATTERY_STATUS_DISCHARGING: return "descarregando / discharging";
            case BatteryManager.BATTERY_STATUS_FULL: return "cheia / full";
            case BatteryManager.BATTERY_STATUS_NOT_CHARGING: return "sem carga / not charging";
            default: return "--";
        }
    }

    private void update(Intent intent) {
        int raw = intent.getIntExtra(BatteryManager.EXTRA_LEVEL, -1);
        int scale = intent.getIntExtra(BatteryManager.EXTRA_SCALE, 100);
        level = raw < 0 || scale <= 0 ? -1 : Math.round(raw * 100f / scale);
        int tenths = intent.getIntExtra(BatteryManager.EXTRA_TEMPERATURE, Integer.MIN_VALUE);
        temperatureC = tenths == Integer.MIN_VALUE ? Double.NaN : tenths / 10.0;
        health = intent.getIntExtra(BatteryManager.EXTRA_HEALTH, BatteryManager.BATTERY_HEALTH_UNKNOWN);
        status = intent.getIntExtra(BatteryManager.EXTRA_STATUS, BatteryManager.BATTERY_STATUS_UNKNOWN);
        plugged = intent.getIntExtra(BatteryManager.EXTRA_PLUGGED, 0);
        voltageMv = intent.getIntExtra(BatteryManager.EXTRA_VOLTAGE, 0);
        int alert = alertLevel();
        if (alert != lastAlertLevel) {
            if (lastAlertLevel != -1 || alert > 0)
                EventLog.add(String.format(java.util.Locale.US, "Bateria %d%% %.1f°C alerta=%d", level, temperatureC, alert));
            lastAlertLevel = alert;
        }
        if (listener != null) listener.onBatteryChanged(this);
    }
}
