package com.pcmonitorusb.os;

import android.content.BroadcastReceiver;
import android.content.Context;
import android.content.Intent;

/**
 * Lets the Windows tools switch PCMonitorOS dedicated mode over ADB.
 *
 * Android 8.1 refuses `pm enable <component>` from the shell for third-party apps, so the app
 * toggles its own HOME alias. The receiver is protected by android.permission.DUMP in the
 * manifest: the ADB shell holds it, ordinary apps cannot obtain it, so no other app on the
 * phone can flip the mode.
 *
 *   adb shell am broadcast -f 0x20 -n com.pcmonitorusb/.os.ProvisionReceiver -a com.pcmonitorusb.action.ENABLE_DEDICATED
 *   adb shell am broadcast -f 0x20 -n com.pcmonitorusb/.os.ProvisionReceiver -a com.pcmonitorusb.action.DISABLE_DEDICATED
 */
public final class ProvisionReceiver extends BroadcastReceiver {
    public static final String ACTION_ENABLE = "com.pcmonitorusb.action.ENABLE_DEDICATED";
    public static final String ACTION_DISABLE = "com.pcmonitorusb.action.DISABLE_DEDICATED";
    public static final String ACTION_STATUS = "com.pcmonitorusb.action.DEDICATED_STATUS";

    @Override public void onReceive(Context context, Intent intent) {
        String action = intent == null ? null : intent.getAction();
        if (ACTION_ENABLE.equals(action)) DedicatedMode.setEnabled(context, true);
        else if (ACTION_DISABLE.equals(action)) DedicatedMode.setEnabled(context, false);
        else if (!ACTION_STATUS.equals(action)) return;
        setResultCode(DedicatedMode.isEnabled(context) ? 1 : 0);
        setResultData(DedicatedMode.isEnabled(context) ? "dedicated=on" : "dedicated=off");
    }
}
