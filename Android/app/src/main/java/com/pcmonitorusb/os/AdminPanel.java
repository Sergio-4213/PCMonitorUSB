package com.pcmonitorusb.os;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.ActivityNotFoundException;
import android.content.Intent;
import android.provider.Settings;
import android.text.InputFilter;
import android.text.InputType;
import android.view.WindowManager;
import android.widget.EditText;
import android.widget.ScrollView;
import android.widget.TextView;
import android.widget.Toast;

import com.pcmonitorusb.R;

/**
 * Owner-only administration for PCMonitorOS: opened by holding the logo for 3 seconds and
 * entering the PIN. Keeps the device administrable and recoverable while in dedicated mode.
 */
public final class AdminPanel {
    public interface Host {
        void setPanelBrightness(float value);
        void restartPanel();
        void onDedicatedModeChanged();
        String diagnosticsText();
    }

    private final Activity activity;
    private final Host host;
    private final AdminPin pin;

    public AdminPanel(Activity activity, Host host) {
        this.activity = activity;
        this.host = host;
        this.pin = new AdminPin(activity);
    }

    public void open() {
        long locked = pin.lockoutRemainingMs();
        if (locked > 0) {
            toast(activity.getString(R.string.admin_locked, (int) Math.ceil(locked / 1000.0)));
            return;
        }
        if (!pin.isSet()) createPin(false);
        else askPin();
    }

    private void askPin() {
        final EditText input = pinField();
        AlertDialog dialog = builder()
                .setTitle(R.string.admin_title)
                .setMessage(R.string.admin_enter_pin)
                .setView(input)
                .setPositiveButton(R.string.admin_ok, (d, w) -> {
                    if (pin.verify(input.getText().toString())) showMenu();
                    else {
                        long locked = pin.lockoutRemainingMs();
                        toast(locked > 0 ? activity.getString(R.string.admin_locked, (int) Math.ceil(locked / 1000.0))
                                : activity.getString(R.string.admin_pin_wrong));
                    }
                })
                .setNegativeButton(R.string.admin_cancel, null)
                .create();
        showWithKeyboard(dialog);
    }

    private void createPin(final boolean fromMenu) {
        final EditText first = pinField();
        AlertDialog dialog = builder()
                .setTitle(R.string.admin_title)
                .setMessage(R.string.admin_create_pin)
                .setView(first)
                .setPositiveButton(R.string.admin_ok, (d, w) -> {
                    final String value = first.getText().toString();
                    if (!AdminPin.isValidFormat(value)) { toast(activity.getString(R.string.admin_pin_invalid)); return; }
                    final EditText second = pinField();
                    AlertDialog confirm = builder()
                            .setTitle(R.string.admin_title)
                            .setMessage(R.string.admin_confirm_pin)
                            .setView(second)
                            .setPositiveButton(R.string.admin_ok, (d2, w2) -> {
                                if (!value.equals(second.getText().toString())) { toast(activity.getString(R.string.admin_pin_mismatch)); return; }
                                if (pin.set(value)) { toast(activity.getString(R.string.admin_pin_saved)); if (!fromMenu) showMenu(); }
                            })
                            .setNegativeButton(R.string.admin_cancel, null)
                            .create();
                    showWithKeyboard(confirm);
                })
                .setNegativeButton(R.string.admin_cancel, null)
                .create();
        showWithKeyboard(dialog);
    }

    private void showMenu() {
        final boolean dedicated = DedicatedMode.isEnabled(activity);
        String[] items = {
                activity.getString(R.string.admin_android_settings),
                activity.getString(R.string.admin_wifi),
                activity.getString(R.string.admin_brightness),
                activity.getString(R.string.admin_diagnostics),
                activity.getString(R.string.admin_restart),
                activity.getString(R.string.admin_stock_launcher),
                activity.getString(dedicated ? R.string.admin_disable_dedicated : R.string.admin_enable_dedicated),
                activity.getString(R.string.admin_change_pin)
        };
        builder().setTitle(R.string.admin_title).setItems(items, (d, which) -> {
            switch (which) {
                case 0: startSafely(new Intent(Settings.ACTION_SETTINGS)); break;
                case 1: startSafely(new Intent(Settings.ACTION_WIFI_SETTINGS)); break;
                case 2: showBrightness(); break;
                case 3: showDiagnostics(); break;
                case 4: host.restartPanel(); break;
                case 5: if (!DedicatedMode.openStockLauncher(activity)) toast(activity.getString(R.string.admin_no_launcher)); break;
                case 6: confirmDedicatedToggle(!dedicated); break;
                case 7: createPin(true); break;
                default: break;
            }
        }).setNegativeButton(R.string.admin_cancel, null).show();
    }

    private void showBrightness() {
        final float[] values = {1f, 0.55f, 0.28f, 0.06f};
        String[] labels = {"100%", "55%", "28%", "6%"};
        builder().setTitle(R.string.admin_brightness)
                .setItems(labels, (d, which) -> host.setPanelBrightness(values[which]))
                .show();
    }

    private void showDiagnostics() {
        TextView text = new TextView(activity);
        int pad = Math.round(18 * activity.getResources().getDisplayMetrics().density);
        text.setPadding(pad, pad / 2, pad, pad / 2);
        text.setTextIsSelectable(true);
        text.setTextSize(12);
        text.setTypeface(android.graphics.Typeface.MONOSPACE);
        text.setText(host.diagnosticsText() + "\n\n" + EventLog.dump());
        ScrollView scroll = new ScrollView(activity);
        scroll.addView(text);
        builder().setTitle(R.string.admin_diagnostics).setView(scroll)
                .setPositiveButton(R.string.admin_ok, null).show();
    }

    private void confirmDedicatedToggle(final boolean enable) {
        builder().setTitle(R.string.admin_title)
                .setMessage(enable ? R.string.admin_enable_dedicated_confirm : R.string.admin_disable_dedicated_confirm)
                .setPositiveButton(R.string.admin_ok, (d, w) -> {
                    DedicatedMode.setEnabled(activity, enable);
                    host.onDedicatedModeChanged();
                    if (!enable) DedicatedMode.openStockLauncher(activity);
                })
                .setNegativeButton(R.string.admin_cancel, null)
                .show();
    }

    private void startSafely(Intent intent) {
        try {
            activity.startActivity(intent.addFlags(Intent.FLAG_ACTIVITY_NEW_TASK));
        } catch (ActivityNotFoundException exception) {
            toast(activity.getString(R.string.admin_unavailable));
        }
    }

    private EditText pinField() {
        EditText input = new EditText(activity);
        input.setInputType(InputType.TYPE_CLASS_NUMBER | InputType.TYPE_NUMBER_VARIATION_PASSWORD);
        input.setFilters(new InputFilter[]{new InputFilter.LengthFilter(AdminPin.MAX_LENGTH)});
        input.setSingleLine(true);
        return input;
    }

    private void showWithKeyboard(AlertDialog dialog) {
        if (dialog.getWindow() != null)
            dialog.getWindow().setSoftInputMode(WindowManager.LayoutParams.SOFT_INPUT_STATE_ALWAYS_VISIBLE);
        dialog.show();
    }

    private AlertDialog.Builder builder() {
        return new AlertDialog.Builder(activity, android.R.style.Theme_DeviceDefault_Dialog_Alert);
    }

    private void toast(String text) {
        Toast.makeText(activity, text, Toast.LENGTH_LONG).show();
    }
}
