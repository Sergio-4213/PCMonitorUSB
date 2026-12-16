package com.pcmonitorusb.deck;

/** Tile colors. Index 0 means "follow the Windows accent color". */
public final class DeckColors {
    public static final int ACCENT = 0;
    private static final int[] COLORS = {
            0,          // accent (resolved at runtime)
            0xff3b82f6, // blue
            0xff06b6d4, // cyan
            0xff22c55e, // green
            0xffeab308, // yellow
            0xfff97316, // orange
            0xffef4444, // red
            0xffec4899, // pink
            0xff8b5cf6, // purple
            0xff94a3b8  // gray
    };
    public static final int COUNT = COLORS.length;

    private DeckColors() { }

    public static int resolve(int index, int accent) {
        if (index <= 0 || index >= COUNT) return accent;
        return COLORS[index];
    }

    /** Default colors so the first layout already reads as groups. */
    public static int suggestFor(String id) {
        if (id == null) return ACCENT;
        if (id.startsWith("media_")) return ACCENT;
        if (id.equals("mute") || id.startsWith("volume_")) return 8;
        if (id.equals("show_desktop") || id.equals("task_view") || id.equals("screenshot")) return 1;
        if (id.startsWith("open_steam") || id.startsWith("open_amd")) return 5;
        if (id.equals("lock_pc")) return 6;
        if (id.startsWith("open_")) return 3;
        if (id.startsWith("custom_")) return 4;
        return ACCENT;
    }

    /** Fill for a tile: the color blended into the dark surface so labels stay readable. */
    public static int fill(int color, int surface, double amount) {
        int result = 0xff000000;
        for (int shift = 0; shift <= 16; shift += 8) {
            int a = (surface >> shift) & 255, b = (color >> shift) & 255;
            result |= ((int) Math.round(a + (b - a) * amount)) << shift;
        }
        return result;
    }
}
