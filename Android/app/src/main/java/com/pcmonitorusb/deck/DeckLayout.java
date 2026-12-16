package com.pcmonitorusb.deck;

import com.pcmonitorusb.model.PanelConfig;

import org.json.JSONArray;
import org.json.JSONException;
import org.json.JSONObject;

import java.util.ArrayList;
import java.util.List;

/**
 * Stream-Deck style layout kept on the phone: pages of fixed-size grids whose tiles point at command
 * IDs the PC has registered. The phone only arranges and decorates tiles; what a command does is
 * defined on the PC (the API never receives paths, URLs or key combos from here).
 */
public final class DeckLayout {
    /** Grid sizes offered in the editor, as columns x rows for landscape (portrait transposes). */
    public static final int[][] SIZES = {{3, 2}, {4, 2}, {4, 3}, {5, 3}, {6, 3}};
    public static final int MAX_PAGES = 8;

    public int columns = 4;
    public int rows = 3;
    /** True while the layout is the generated default: it then follows the PC's button list. */
    public boolean auto;
    public final List<Tile[]> pages = new ArrayList<>();

    public static final class Tile {
        public String command;
        /** Empty: use the label the PC sends. */
        public String label = "";
        /** Empty: use the icon the PC sends. */
        public String icon = "";
        /** Index in {@link DeckColors}; 0 follows the Windows accent color. */
        public int color;

        public Tile(String command) { this.command = command; }

        public Tile copy() {
            Tile tile = new Tile(command);
            tile.label = label;
            tile.icon = icon;
            tile.color = color;
            return tile;
        }
    }

    public int capacity() { return columns * rows; }

    public int pageCount() { return pages.size(); }

    public Tile[] page(int index) {
        while (pages.size() <= index) pages.add(new Tile[capacity()]);
        return pages.get(index);
    }

    public void addPage() {
        if (pages.size() < MAX_PAGES) pages.add(new Tile[capacity()]);
    }

    public void removePage(int index) {
        if (pages.size() > 1 && index >= 0 && index < pages.size()) pages.remove(index);
    }

    /** Changes the grid size keeping every tile in order (extra tiles flow into new pages). */
    public void resize(int newColumns, int newRows) {
        List<Tile> all = new ArrayList<>();
        for (Tile[] page : pages) for (Tile tile : page) if (tile != null) all.add(tile);
        columns = newColumns;
        rows = newRows;
        pages.clear();
        int capacity = capacity();
        for (int i = 0; i < all.size() && i < capacity * MAX_PAGES; i++) page(i / capacity)[i % capacity] = all.get(i);
        if (pages.isEmpty()) addPage();
    }

    /** Swaps a tile with its neighbor (delta -1 / +1), crossing page boundaries. */
    public int move(int page, int slot, int delta) {
        int capacity = capacity();
        int from = page * capacity + slot;
        int to = from + delta;
        if (to < 0) return from;
        if (to >= pages.size() * capacity) {
            if (pages.size() >= MAX_PAGES) return from;
            addPage();
        }
        Tile[] source = page(from / capacity);
        Tile[] target = page(to / capacity);
        Tile swap = target[to % capacity];
        target[to % capacity] = source[from % capacity];
        source[from % capacity] = swap;
        return to;
    }

    public static DeckLayout fromButtons(List<PanelConfig.PanelButton> buttons) {
        DeckLayout layout = new DeckLayout();
        layout.auto = true;
        int index = 0;
        int capacity = layout.capacity();
        for (PanelConfig.PanelButton button : buttons) {
            if (index >= capacity * MAX_PAGES) break;
            Tile tile = new Tile(button.id);
            tile.color = DeckColors.suggestFor(button.id);
            layout.page(index / capacity)[index % capacity] = tile;
            index++;
        }
        if (layout.pages.isEmpty()) layout.addPage();
        return layout;
    }

    public String toJson() {
        try {
            JSONObject root = new JSONObject();
            root.put("v", 1);
            root.put("columns", columns);
            root.put("rows", rows);
            root.put("auto", auto);
            JSONArray pageArray = new JSONArray();
            for (Tile[] page : pages) {
                JSONArray tiles = new JSONArray();
                for (Tile tile : page) {
                    if (tile == null || tile.command == null) { tiles.put(JSONObject.NULL); continue; }
                    JSONObject item = new JSONObject();
                    item.put("c", tile.command);
                    if (tile.label.length() > 0) item.put("l", tile.label);
                    if (tile.icon.length() > 0) item.put("i", tile.icon);
                    item.put("k", tile.color);
                    tiles.put(item);
                }
                pageArray.put(tiles);
            }
            root.put("pages", pageArray);
            return root.toString();
        } catch (JSONException impossible) {
            return "{}";
        }
    }

    /** @return null when the text is missing or invalid (caller then builds the default layout). */
    public static DeckLayout fromJson(String text) {
        if (text == null || text.length() == 0) return null;
        try {
            JSONObject root = new JSONObject(text);
            DeckLayout layout = new DeckLayout();
            int columns = root.optInt("columns", 4), rows = root.optInt("rows", 3);
            boolean known = false;
            for (int[] size : SIZES) if (size[0] == columns && size[1] == rows) known = true;
            if (known) { layout.columns = columns; layout.rows = rows; }
            layout.auto = root.optBoolean("auto", false);
            JSONArray pageArray = root.optJSONArray("pages");
            if (pageArray != null) {
                for (int p = 0; p < pageArray.length() && p < MAX_PAGES; p++) {
                    Tile[] page = layout.page(p);
                    JSONArray tiles = pageArray.optJSONArray(p);
                    if (tiles == null) continue;
                    for (int i = 0; i < tiles.length() && i < page.length; i++) {
                        JSONObject item = tiles.optJSONObject(i);
                        if (item == null) continue;
                        String command = item.optString("c", "");
                        if (!validCommandId(command)) continue;
                        Tile tile = new Tile(command);
                        tile.label = clip(item.optString("l", ""), 24);
                        tile.icon = clip(item.optString("i", ""), 24);
                        tile.color = Math.max(0, Math.min(DeckColors.COUNT - 1, item.optInt("k", 0)));
                        page[i] = tile;
                    }
                }
            }
            if (layout.pages.isEmpty()) layout.addPage();
            return layout;
        } catch (JSONException invalid) {
            return null;
        }
    }

    static boolean validCommandId(String id) {
        if (id == null || id.length() == 0 || id.length() > 64) return false;
        for (int i = 0; i < id.length(); i++) {
            char c = id.charAt(i);
            if (!(c == '_' || c == '-' || (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || (c >= '0' && c <= '9'))) return false;
        }
        return true;
    }

    private static String clip(String value, int max) {
        String text = value == null ? "" : value.trim();
        return text.length() > max ? text.substring(0, max) : text;
    }
}
