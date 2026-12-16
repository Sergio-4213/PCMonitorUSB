package com.pcmonitorusb.ui;

import com.pcmonitorusb.R;

import java.util.Arrays;
import java.util.Collections;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Map;

/** Icon keys shared with the Windows server (ButtonIcons.Keys) mapped to the bundled vector drawables. */
public final class Icons {
    private static final Map<String, Integer> MAP = new LinkedHashMap<>();

    static {
        MAP.put("star", R.drawable.ic_deck_star);
        MAP.put("bolt", R.drawable.ic_deck_bolt);
        MAP.put("apps", R.drawable.ic_deck_apps);
        MAP.put("window", R.drawable.ic_deck_window);
        MAP.put("globe", R.drawable.ic_deck_globe);
        MAP.put("folder", R.drawable.ic_deck_folder);
        MAP.put("music", R.drawable.ic_deck_music);
        MAP.put("headphones", R.drawable.ic_deck_headphones);
        MAP.put("mic", R.drawable.ic_deck_mic);
        MAP.put("chat", R.drawable.ic_deck_chat);
        MAP.put("gamepad", R.drawable.ic_deck_gamepad);
        MAP.put("record", R.drawable.ic_deck_record);
        MAP.put("screenshot", R.drawable.ic_deck_screenshot);
        MAP.put("keyboard", R.drawable.ic_deck_keyboard);
        MAP.put("calculator", R.drawable.ic_deck_calculator);
        MAP.put("activity", R.drawable.ic_deck_activity);
        MAP.put("chip", R.drawable.ic_deck_chip);
        MAP.put("desktop", R.drawable.ic_deck_desktop);
        MAP.put("home", R.drawable.ic_deck_home);
        MAP.put("lock", R.drawable.ic_deck_lock);
        MAP.put("power", R.drawable.ic_deck_power);
        MAP.put("moon", R.drawable.ic_deck_moon);
        MAP.put("tune", R.drawable.ic_deck_tune);
        MAP.put("play_pause", R.drawable.ic_deck_play_pause);
        MAP.put("play", R.drawable.ic_deck_play);
        MAP.put("pause", R.drawable.ic_deck_pause);
        MAP.put("prev", R.drawable.ic_deck_prev);
        MAP.put("next", R.drawable.ic_deck_next);
        MAP.put("volume", R.drawable.ic_deck_volume);
        MAP.put("mute", R.drawable.ic_deck_mute);
        MAP.put("vol_down", R.drawable.ic_deck_vol_down);
        MAP.put("vol_up", R.drawable.ic_deck_vol_up);
    }

    public static final List<String> KEYS = Collections.unmodifiableList(Arrays.asList(MAP.keySet().toArray(new String[0])));

    private Icons() { }

    /** @return drawable for a key, or 0 when the server sent free text (shown as a glyph instead). */
    public static int resolve(String key) {
        if (key == null) return 0;
        Integer id = MAP.get(key);
        return id == null ? 0 : id;
    }
}
