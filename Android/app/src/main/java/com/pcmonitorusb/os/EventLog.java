package com.pcmonitorusb.os;

import java.text.SimpleDateFormat;
import java.util.ArrayDeque;
import java.util.Date;
import java.util.Locale;

/**
 * Small in-memory ring buffer shown in the admin diagnostics screen.
 * Kept in RAM on purpose: no flash wear and nothing sensitive is persisted.
 */
public final class EventLog {
    private static final int CAPACITY = 60;
    private static final ArrayDeque<String> ENTRIES = new ArrayDeque<>(CAPACITY);

    private EventLog() { }

    public static synchronized void add(String message) {
        if (ENTRIES.size() >= CAPACITY) ENTRIES.removeFirst();
        String time = new SimpleDateFormat("HH:mm:ss", Locale.US).format(new Date());
        ENTRIES.addLast(time + "  " + message);
    }

    public static synchronized String dump() {
        StringBuilder builder = new StringBuilder(ENTRIES.size() * 48);
        for (String entry : ENTRIES) builder.insert(0, entry + "\n");
        return builder.length() == 0 ? "--" : builder.toString();
    }
}
