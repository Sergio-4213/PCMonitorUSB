package com.pcmonitorusb.os;

import android.content.Context;
import android.content.SharedPreferences;
import android.os.SystemClock;
import android.util.Base64;

import java.security.MessageDigest;
import java.security.SecureRandom;
import java.security.spec.KeySpec;

import javax.crypto.SecretKeyFactory;
import javax.crypto.spec.PBEKeySpec;

/**
 * Owner PIN for the PCMonitorOS admin panel.
 * Stored only as a salted PBKDF2 hash. Wrong attempts trigger an increasing lockout.
 */
public final class AdminPin {
    public static final int MIN_LENGTH = 4;
    public static final int MAX_LENGTH = 8;
    private static final String PREFS = "pcmonitoros_admin";
    private static final int ITERATIONS = 12000;
    private static final int FREE_ATTEMPTS = 5;

    private final SharedPreferences prefs;

    public AdminPin(Context context) {
        prefs = context.getSharedPreferences(PREFS, Context.MODE_PRIVATE);
    }

    public boolean isSet() {
        return prefs.contains("hash") && prefs.contains("salt");
    }

    public static boolean isValidFormat(String pin) {
        if (pin == null || pin.length() < MIN_LENGTH || pin.length() > MAX_LENGTH) return false;
        for (int i = 0; i < pin.length(); i++) if (!Character.isDigit(pin.charAt(i))) return false;
        return true;
    }

    public boolean set(String pin) {
        if (!isValidFormat(pin)) return false;
        byte[] salt = new byte[16];
        new SecureRandom().nextBytes(salt);
        byte[] hash = derive(pin, salt);
        if (hash == null) return false;
        prefs.edit()
                .putString("salt", Base64.encodeToString(salt, Base64.NO_WRAP))
                .putString("hash", Base64.encodeToString(hash, Base64.NO_WRAP))
                .putInt("failures", 0)
                .putLong("locked_until", 0)
                .apply();
        EventLog.add("PIN administrativo definido");
        return true;
    }

    /** Remaining lockout in milliseconds (elapsed-realtime based, so it resets on reboot). */
    public long lockoutRemainingMs() {
        long until = prefs.getLong("locked_until", 0);
        long now = SystemClock.elapsedRealtime();
        return until > now && until - now < 3_600_000L ? until - now : 0;
    }

    public boolean verify(String pin) {
        if (!isSet() || lockoutRemainingMs() > 0 || !isValidFormat(pin)) return false;
        byte[] salt = Base64.decode(prefs.getString("salt", ""), Base64.NO_WRAP);
        byte[] expected = Base64.decode(prefs.getString("hash", ""), Base64.NO_WRAP);
        byte[] actual = derive(pin, salt);
        boolean ok = actual != null && MessageDigest.isEqual(expected, actual);
        if (ok) {
            prefs.edit().putInt("failures", 0).putLong("locked_until", 0).apply();
            EventLog.add("Acesso administrativo concedido");
        } else {
            int failures = prefs.getInt("failures", 0) + 1;
            long lockMs = failures < FREE_ATTEMPTS ? 0 : Math.min(15 * 60_000L, 30_000L << Math.min(5, failures - FREE_ATTEMPTS));
            prefs.edit().putInt("failures", failures)
                    .putLong("locked_until", lockMs == 0 ? 0 : SystemClock.elapsedRealtime() + lockMs)
                    .apply();
            EventLog.add("PIN incorreto (" + failures + ")");
        }
        return ok;
    }

    private static byte[] derive(String pin, byte[] salt) {
        try {
            KeySpec spec = new PBEKeySpec(pin.toCharArray(), salt, ITERATIONS, 256);
            return SecretKeyFactory.getInstance("PBKDF2WithHmacSHA1").generateSecret(spec).getEncoded();
        } catch (Exception exception) {
            return null;
        }
    }
}
