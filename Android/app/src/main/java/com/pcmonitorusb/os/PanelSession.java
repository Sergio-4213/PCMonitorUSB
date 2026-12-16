package com.pcmonitorusb.os;

import android.content.Intent;

/**
 * Process-wide handoff of the server token in dedicated mode.
 *
 * The Windows server starts ".MainActivity" explicitly with the token. In dedicated mode the panel
 * runs as the HOME instance, so that launch must not create a second panel (or yank the owner out
 * of Settings): the short-lived launch hands the extras to the live HOME instance through here.
 * Kept in memory only; the token is never written to storage.
 */
public final class PanelSession {
    public interface Receiver { void onServerIntent(Intent intent); }

    private static Receiver home;

    private PanelSession() { }

    public static synchronized void attachHome(Receiver receiver) { home = receiver; }

    public static synchronized void detachHome(Receiver receiver) { if (home == receiver) home = null; }

    /** @return true when a live HOME panel received the intent. */
    public static synchronized boolean deliver(Intent intent) {
        if (home == null) return false;
        home.onServerIntent(intent);
        return true;
    }
}
