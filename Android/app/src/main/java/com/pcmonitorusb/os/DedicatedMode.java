package com.pcmonitorusb.os;

import android.content.ComponentName;
import android.content.Context;
import android.content.Intent;
import android.content.pm.PackageManager;
import android.content.pm.ResolveInfo;

import java.util.List;

/**
 * PCMonitorOS dedicated mode.
 *
 * The mode is represented by a single activity-alias (".DedicatedHome") that declares the HOME
 * category. It is disabled in the manifest, so the conventional PCMonitorUSB app keeps behaving
 * like any other app. Enabling the alias (from the admin panel or with
 * {@code adb shell pm enable com.pcmonitorusb/com.pcmonitorusb.DedicatedHome}) turns the panel
 * into the device launcher: it starts after boot, survives the Home button and returns after
 * recoverable crashes. Disabling it restores the stock launcher. Nothing here needs root.
 */
public final class DedicatedMode {
    public static final String ALIAS = "com.pcmonitorusb.DedicatedHome";

    private DedicatedMode() { }

    public static boolean isEnabled(Context context) {
        int state = context.getPackageManager().getComponentEnabledSetting(component(context));
        return state == PackageManager.COMPONENT_ENABLED_STATE_ENABLED;
    }

    public static void setEnabled(Context context, boolean enabled) {
        context.getPackageManager().setComponentEnabledSetting(component(context),
                enabled ? PackageManager.COMPONENT_ENABLED_STATE_ENABLED
                        : PackageManager.COMPONENT_ENABLED_STATE_DEFAULT,
                PackageManager.DONT_KILL_APP);
        EventLog.add(enabled ? "Modo dedicado ativado" : "Modo dedicado desativado");
    }

    /** Opens the first launcher that is not PCMonitorOS (e.g. the manufacturer launcher). */
    public static boolean openStockLauncher(Context context) {
        Intent home = new Intent(Intent.ACTION_MAIN).addCategory(Intent.CATEGORY_HOME);
        List<ResolveInfo> launchers = context.getPackageManager().queryIntentActivities(home, 0);
        for (ResolveInfo info : launchers) {
            if (info.activityInfo == null || context.getPackageName().equals(info.activityInfo.packageName)) continue;
            Intent intent = new Intent(Intent.ACTION_MAIN)
                    .addCategory(Intent.CATEGORY_HOME)
                    .setClassName(info.activityInfo.packageName, info.activityInfo.name)
                    .addFlags(Intent.FLAG_ACTIVITY_NEW_TASK);
            try {
                context.startActivity(intent);
                EventLog.add("Launcher original aberto: " + info.activityInfo.packageName);
                return true;
            } catch (RuntimeException ignored) { }
        }
        return false;
    }

    private static ComponentName component(Context context) {
        return new ComponentName(context.getPackageName(), ALIAS);
    }
}
