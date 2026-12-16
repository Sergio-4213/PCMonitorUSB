package com.pcmonitorusb.deck;

import android.app.Activity;
import android.app.AlertDialog;
import android.content.Context;
import android.content.SharedPreferences;
import android.content.res.Configuration;
import android.graphics.Typeface;
import android.graphics.drawable.GradientDrawable;
import android.graphics.drawable.StateListDrawable;
import android.text.InputFilter;
import android.text.TextUtils;
import android.view.ContextThemeWrapper;
import android.view.Gravity;
import android.view.View;
import android.view.ViewGroup;
import android.widget.AdapterView;
import android.widget.ArrayAdapter;
import android.widget.Button;
import android.widget.EditText;
import android.widget.GridLayout;
import android.widget.HorizontalScrollView;
import android.widget.ImageView;
import android.widget.LinearLayout;
import android.widget.ScrollView;
import android.widget.Spinner;
import android.widget.TextView;

import com.pcmonitorusb.R;
import com.pcmonitorusb.model.PanelConfig;
import com.pcmonitorusb.theme.AccentPalette;
import com.pcmonitorusb.ui.Icons;

import java.util.ArrayList;
import java.util.LinkedHashMap;
import java.util.List;
import java.util.Locale;
import java.util.Map;

/** The DECK tab: pages of configurable tiles that trigger PC commands, with an on-device editor. */
public final class DeckController {
    public interface Host {
        void runCommand(String commandId);
        void showMessage(String text);
    }

    private static final String PREFS = "deck";
    private static final String KEY_LAYOUT = "layout";
    private static final String KEY_PAGE = "page";

    private final Activity activity;
    private final Host host;
    private final float density;
    private final Map<String, PanelConfig.PanelButton> serverButtons = new LinkedHashMap<>();
    private DeckLayout layout;
    private AccentPalette palette = new AccentPalette(AccentPalette.DEFAULT);
    private int page;
    private boolean editing;
    private boolean receivedServerList;

    private GridLayout grid;
    private TextView pageLabel;
    private Button prevButton, nextButton, editButton, sizeButton, addPageButton, removePageButton, resetButton;
    private View tools;
    private TextView status;

    public DeckController(Activity activity, Host host) {
        this.activity = activity;
        this.host = host;
        this.density = activity.getResources().getDisplayMetrics().density;
        SharedPreferences prefs = activity.getSharedPreferences(PREFS, Context.MODE_PRIVATE);
        layout = DeckLayout.fromJson(prefs.getString(KEY_LAYOUT, null));
        page = prefs.getInt(KEY_PAGE, 0);
    }

    /** Called after every setContentView (layouts differ per orientation). */
    public void bind(View root) {
        grid = root.findViewById(R.id.deck_grid);
        pageLabel = root.findViewById(R.id.deck_page);
        prevButton = root.findViewById(R.id.deck_prev);
        nextButton = root.findViewById(R.id.deck_next);
        editButton = root.findViewById(R.id.deck_edit);
        tools = root.findViewById(R.id.deck_tools);
        sizeButton = root.findViewById(R.id.deck_size);
        addPageButton = root.findViewById(R.id.deck_add_page);
        removePageButton = root.findViewById(R.id.deck_remove_page);
        resetButton = root.findViewById(R.id.deck_reset);
        status = root.findViewById(R.id.deck_status);
        SwipeFrame swipe = root.findViewById(R.id.deck_swipe);
        swipe.setListener(direction -> goToPage(page + direction));
        prevButton.setOnClickListener(v -> goToPage(page - 1));
        nextButton.setOnClickListener(v -> goToPage(page + 1));
        editButton.setOnClickListener(v -> { editing = !editing; render(); });
        sizeButton.setOnClickListener(v -> cycleSize());
        addPageButton.setOnClickListener(v -> addPage());
        removePageButton.setOnClickListener(v -> removePage());
        resetButton.setOnClickListener(v -> confirmReset());
        render();
    }

    public void setPalette(AccentPalette value) {
        palette = value;
        render();
    }

    public void setStatus(String text) {
        if (status != null && !text.contentEquals(status.getText())) status.setText(text);
    }

    public boolean isEditing() { return editing; }

    public void setServerButtons(List<PanelConfig.PanelButton> buttons) {
        boolean changed = !sameButtons(buttons);
        receivedServerList = true;
        if (changed) {
            serverButtons.clear();
            for (PanelConfig.PanelButton button : buttons) serverButtons.put(button.id, button);
        }
        if (!buttons.isEmpty() && (layout == null || (layout.auto && changed))) {
            layout = DeckLayout.fromButtons(buttons);
            save();
            changed = true;
        }
        if (changed) render();
    }

    private boolean sameButtons(List<PanelConfig.PanelButton> buttons) {
        if (buttons.size() != serverButtons.size()) return false;
        for (PanelConfig.PanelButton button : buttons) {
            PanelConfig.PanelButton old = serverButtons.get(button.id);
            if (old == null || old.available != button.available || !old.label.equals(button.label) || !old.icon.equals(button.icon)) return false;
        }
        return true;
    }

    // ---- Rendering --------------------------------------------------------------------------

    public void render() {
        if (grid == null) return;
        grid.removeAllViews();
        DeckLayout current = layout;
        if (current == null) {
            pageLabel.setText(receivedServerList ? activity.getString(R.string.deck_empty) : activity.getString(R.string.deck_waiting));
            prevButton.setVisibility(View.INVISIBLE);
            nextButton.setVisibility(View.INVISIBLE);
            tools.setVisibility(View.GONE);
            styleHeaderButtons();
            return;
        }
        page = Math.max(0, Math.min(page, current.pageCount() - 1));
        boolean portrait = activity.getResources().getConfiguration().orientation != Configuration.ORIENTATION_LANDSCAPE;
        int columns = portrait ? current.rows : current.columns;
        int rows = portrait ? current.columns : current.rows;
        grid.setColumnCount(columns);
        grid.setRowCount(rows);
        DeckLayout.Tile[] tiles = current.page(page);
        int margin = Math.round(4 * density);
        for (int slot = 0; slot < current.capacity(); slot++) {
            View cell = buildTile(tiles[slot], slot, portrait);
            GridLayout.LayoutParams params = new GridLayout.LayoutParams(
                    GridLayout.spec(slot / columns, 1, 1f), GridLayout.spec(slot % columns, 1, 1f));
            params.width = 0;
            params.height = 0;
            params.setMargins(margin, margin, margin, margin);
            grid.addView(cell, params);
        }
        pageLabel.setText(String.format(Locale.ROOT, "%d / %d", page + 1, current.pageCount()));
        boolean many = current.pageCount() > 1;
        prevButton.setVisibility(many || editing ? View.VISIBLE : View.INVISIBLE);
        nextButton.setVisibility(many || editing ? View.VISIBLE : View.INVISIBLE);
        prevButton.setEnabled(page > 0);
        nextButton.setEnabled(page < current.pageCount() - 1);
        prevButton.setAlpha(page > 0 ? 1f : 0.3f);
        nextButton.setAlpha(page < current.pageCount() - 1 ? 1f : 0.3f);
        tools.setVisibility(editing ? View.VISIBLE : View.GONE);
        sizeButton.setText(activity.getString(R.string.deck_grid_size, current.columns, current.rows));
        removePageButton.setEnabled(current.pageCount() > 1);
        removePageButton.setAlpha(current.pageCount() > 1 ? 1f : 0.35f);
        addPageButton.setEnabled(current.pageCount() < DeckLayout.MAX_PAGES);
        styleHeaderButtons();
    }

    private void styleHeaderButtons() {
        editButton.setText(editing ? R.string.deck_done : R.string.deck_edit);
        editButton.setTextColor(editing ? 0xff0b0b0b : palette.accent);
        editButton.setBackground(rounded(editing ? palette.accent : palette.surface, palette.accent, 8, false));
        for (Button button : new Button[] {prevButton, nextButton, sizeButton, addPageButton, removePageButton, resetButton}) {
            button.setTextColor(0xffe8eaed);
            button.setBackground(pressable(palette.raised, palette.pressed, palette.line, 8));
        }
    }

    private View buildTile(DeckLayout.Tile tile, int slot, boolean portrait) {
        LinearLayout cell = new LinearLayout(activity);
        cell.setOrientation(LinearLayout.VERTICAL);
        cell.setGravity(Gravity.CENTER);
        int pad = Math.round(4 * density);
        cell.setPadding(pad, pad, pad, pad);

        if (tile == null) {
            if (editing) {
                TextView plus = new TextView(activity);
                plus.setText("+");
                plus.setTextSize(26);
                plus.setTextColor(palette.accent);
                plus.setGravity(Gravity.CENTER);
                cell.addView(plus);
                cell.setBackground(dashed(palette.line));
                cell.setOnClickListener(v -> openEditor(slot));
                cell.setContentDescription(activity.getString(R.string.deck_add_tile));
            }
            return cell;
        }

        PanelConfig.PanelButton server = serverButtons.get(tile.command);
        boolean available = server != null && server.available;
        int color = DeckColors.resolve(tile.color, palette.accent);
        int iconColor = tile.color == DeckColors.ACCENT ? palette.accent : lighten(color, 0.28);
        String iconKey = tile.icon.length() > 0 ? tile.icon : server != null ? server.icon : "";
        String label = tile.label.length() > 0 ? tile.label : server != null ? server.label : tile.command;

        int iconRes = Icons.resolve(iconKey);
        int iconSize = Math.round((portrait ? 30 : 32) * density);
        if (iconRes != 0) {
            ImageView icon = new ImageView(activity);
            icon.setImageResource(iconRes);
            icon.setColorFilter(iconColor);
            cell.addView(icon, new LinearLayout.LayoutParams(iconSize, iconSize));
        } else if (iconKey.length() > 0) {
            TextView glyph = new TextView(activity);
            glyph.setText(iconKey);
            glyph.setTextSize(22);
            glyph.setTypeface(Typeface.create("sans-serif-medium", Typeface.NORMAL));
            glyph.setTextColor(iconColor);
            glyph.setGravity(Gravity.CENTER);
            glyph.setMaxLines(1);
            cell.addView(glyph, new LinearLayout.LayoutParams(ViewGroup.LayoutParams.WRAP_CONTENT, iconSize));
        }

        TextView text = new TextView(activity);
        text.setText(label.toUpperCase(Locale.getDefault()));
        text.setTextSize(portrait ? 10.5f : 11f);
        text.setTypeface(Typeface.create("sans-serif-condensed", Typeface.BOLD));
        text.setLetterSpacing(0.04f);
        text.setTextColor(0xffeef0f3);
        text.setGravity(Gravity.CENTER);
        text.setMaxLines(2);
        text.setEllipsize(TextUtils.TruncateAt.END);
        LinearLayout.LayoutParams textParams = new LinearLayout.LayoutParams(ViewGroup.LayoutParams.MATCH_PARENT, ViewGroup.LayoutParams.WRAP_CONTENT);
        textParams.topMargin = Math.round(5 * density);
        cell.addView(text, textParams);

        int fill = DeckColors.fill(color, palette.raised, 0.16);
        int pressed = DeckColors.fill(color, palette.raised, 0.42);
        int border = DeckColors.fill(color, palette.raised, 0.55);
        cell.setBackground(editing ? dashed(border) : pressable(fill, pressed, border, 12));
        cell.setAlpha(available || editing ? 1f : 0.38f);
        cell.setContentDescription(label);
        cell.setOnClickListener(v -> {
            if (editing) { openEditor(slot); return; }
            if (!available) {
                host.showMessage(activity.getString(server == null ? R.string.deck_not_on_pc : R.string.deck_unavailable));
                return;
            }
            v.animate().cancel();
            v.setScaleX(0.94f);
            v.setScaleY(0.94f);
            v.animate().scaleX(1f).scaleY(1f).setDuration(140).start();
            host.runCommand(tile.command);
        });
        cell.setOnLongClickListener(v -> { openEditor(slot); return true; });
        return cell;
    }

    // ---- Paging and tools -------------------------------------------------------------------

    private void goToPage(int target) {
        if (layout == null) return;
        int clamped = Math.max(0, Math.min(target, layout.pageCount() - 1));
        if (clamped == page) return;
        page = clamped;
        activity.getSharedPreferences(PREFS, Context.MODE_PRIVATE).edit().putInt(KEY_PAGE, page).apply();
        render();
    }

    private void cycleSize() {
        if (layout == null) return;
        int index = 0;
        for (int i = 0; i < DeckLayout.SIZES.length; i++)
            if (DeckLayout.SIZES[i][0] == layout.columns && DeckLayout.SIZES[i][1] == layout.rows) index = i;
        int[] next = DeckLayout.SIZES[(index + 1) % DeckLayout.SIZES.length];
        layout.resize(next[0], next[1]);
        page = 0;
        saveEdited();
    }

    private void addPage() {
        if (layout == null) layout = new DeckLayout();
        layout.addPage();
        page = layout.pageCount() - 1;
        saveEdited();
    }

    private void removePage() {
        if (layout == null || layout.pageCount() <= 1) return;
        boolean empty = true;
        for (DeckLayout.Tile tile : layout.page(page)) if (tile != null) empty = false;
        if (empty) { layout.removePage(page); saveEdited(); return; }
        dialog().setMessage(R.string.deck_remove_page_confirm)
                .setPositiveButton(R.string.deck_remove, (d, w) -> { layout.removePage(page); saveEdited(); })
                .setNegativeButton(R.string.admin_cancel, null).show();
    }

    private void confirmReset() {
        dialog().setMessage(R.string.deck_reset_confirm)
                .setPositiveButton(R.string.deck_reset, (d, w) -> {
                    layout = DeckLayout.fromButtons(new ArrayList<>(serverButtons.values()));
                    page = 0;
                    save();
                    render();
                })
                .setNegativeButton(R.string.admin_cancel, null).show();
    }

    /** Any change made by the owner: from now on the arrangement is theirs and no longer auto-follows the PC. */
    private void saveEdited() {
        if (layout != null) layout.auto = false;
        save();
        render();
    }

    private void save() {
        if (layout == null) return;
        activity.getSharedPreferences(PREFS, Context.MODE_PRIVATE).edit()
                .putString(KEY_LAYOUT, layout.toJson()).putInt(KEY_PAGE, page).apply();
    }

    // ---- Tile editor ------------------------------------------------------------------------

    private void openEditor(int slot) {
        if (layout == null) layout = new DeckLayout();
        final DeckLayout.Tile[] tiles = layout.page(page);
        final DeckLayout.Tile original = tiles[slot];
        final DeckLayout.Tile draft = original != null ? original.copy() : new DeckLayout.Tile(null);
        Context themed = new ContextThemeWrapper(activity, android.R.style.Theme_Material_Dialog_Alert);

        LinearLayout form = new LinearLayout(themed);
        form.setOrientation(LinearLayout.VERTICAL);
        int pad = Math.round(18 * density);
        form.setPadding(pad, Math.round(8 * density), pad, 0);

        // Action: only commands registered on the PC.
        form.addView(sectionTitle(themed, R.string.deck_field_action));
        final List<String> ids = new ArrayList<>();
        List<String> names = new ArrayList<>();
        ids.add(null);
        names.add(activity.getString(R.string.deck_action_none));
        for (PanelConfig.PanelButton button : serverButtons.values()) {
            ids.add(button.id);
            names.add(button.label + (button.available ? "" : "  " + activity.getString(R.string.deck_suffix_unavailable)));
        }
        if (draft.command != null && !serverButtons.containsKey(draft.command)) {
            ids.add(draft.command);
            names.add(draft.command + "  " + activity.getString(R.string.deck_suffix_missing));
        }
        Spinner action = new Spinner(themed);
        ArrayAdapter<String> adapter = new ArrayAdapter<>(themed, android.R.layout.simple_spinner_item, names);
        adapter.setDropDownViewResource(android.R.layout.simple_spinner_dropdown_item);
        action.setAdapter(adapter);
        action.setSelection(Math.max(0, ids.indexOf(draft.command)));
        form.addView(action);
        TextView hint = new TextView(themed);
        hint.setText(R.string.deck_action_hint);
        hint.setTextSize(11);
        hint.setTextColor(0xff9aa0a6);
        form.addView(hint);

        // Label.
        form.addView(sectionTitle(themed, R.string.deck_field_label));
        final EditText label = new EditText(themed);
        label.setSingleLine(true);
        label.setFilters(new InputFilter[] {new InputFilter.LengthFilter(18)});
        label.setText(draft.label);
        form.addView(label);
        final Runnable updateHint = () -> {
            String id = ids.get(Math.max(0, action.getSelectedItemPosition()));
            PanelConfig.PanelButton server = id == null ? null : serverButtons.get(id);
            label.setHint(server != null ? server.label : activity.getString(R.string.deck_label_hint));
        };
        updateHint.run();
        action.setOnItemSelectedListener(new AdapterView.OnItemSelectedListener() {
            @Override public void onItemSelected(AdapterView<?> parent, View view, int position, long id) { updateHint.run(); }
            @Override public void onNothingSelected(AdapterView<?> parent) { }
        });

        // Icon.
        form.addView(sectionTitle(themed, R.string.deck_field_icon));
        final GridLayout icons = new GridLayout(themed);
        icons.setColumnCount(8);
        final List<View> iconCells = new ArrayList<>();
        final List<String> iconKeys = new ArrayList<>();
        iconKeys.add("");
        iconKeys.addAll(Icons.KEYS);
        int cellSize = Math.round(38 * density);
        for (String key : iconKeys) {
            View cell;
            if (key.length() == 0) {
                TextView auto = new TextView(themed);
                auto.setText("PC");
                auto.setTextSize(11);
                auto.setTypeface(Typeface.DEFAULT_BOLD);
                auto.setTextColor(0xffe8eaed);
                auto.setGravity(Gravity.CENTER);
                cell = auto;
            } else {
                ImageView image = new ImageView(themed);
                image.setImageResource(Icons.resolve(key));
                image.setColorFilter(0xffe8eaed);
                int inner = Math.round(7 * density);
                image.setPadding(inner, inner, inner, inner);
                cell = image;
            }
            cell.setContentDescription(key.length() == 0 ? activity.getString(R.string.deck_icon_auto) : key);
            GridLayout.LayoutParams params = new GridLayout.LayoutParams();
            params.width = cellSize;
            params.height = cellSize;
            params.setMargins(2, 2, 2, 2);
            final String selectedKey = key;
            cell.setOnClickListener(v -> {
                draft.icon = selectedKey;
                highlight(iconCells, iconKeys.indexOf(selectedKey));
            });
            iconCells.add(cell);
            icons.addView(cell, params);
        }
        highlight(iconCells, Math.max(0, iconKeys.indexOf(draft.icon)));
        form.addView(icons);

        // Color.
        form.addView(sectionTitle(themed, R.string.deck_field_color));
        LinearLayout colors = new LinearLayout(themed);
        colors.setOrientation(LinearLayout.HORIZONTAL);
        final List<View> swatches = new ArrayList<>();
        int swatchSize = Math.round(32 * density);
        for (int i = 0; i < DeckColors.COUNT; i++) {
            View swatch = new View(themed);
            final int index = i;
            swatch.setOnClickListener(v -> {
                draft.color = index;
                paintSwatches(swatches, index);
            });
            swatch.setContentDescription(i == 0 ? activity.getString(R.string.deck_color_accent) : "#" + i);
            LinearLayout.LayoutParams params = new LinearLayout.LayoutParams(swatchSize, swatchSize);
            params.setMargins(0, 0, Math.round(8 * density), 0);
            swatches.add(swatch);
            colors.addView(swatch, params);
        }
        paintSwatches(swatches, draft.color);
        HorizontalScrollView colorScroll = new HorizontalScrollView(themed);
        colorScroll.addView(colors);
        form.addView(colorScroll);

        // Position.
        form.addView(sectionTitle(themed, R.string.deck_field_position));
        LinearLayout moves = new LinearLayout(themed);
        moves.setOrientation(LinearLayout.HORIZONTAL);
        Button left = new Button(themed);
        left.setText(R.string.deck_move_left);
        Button right = new Button(themed);
        right.setText(R.string.deck_move_right);
        moves.addView(left, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f));
        moves.addView(right, new LinearLayout.LayoutParams(0, ViewGroup.LayoutParams.WRAP_CONTENT, 1f));
        form.addView(moves);

        ScrollView scroll = new ScrollView(themed);
        scroll.addView(form);

        final AlertDialog dialog = dialog()
                .setTitle(original == null ? R.string.deck_new_tile : R.string.deck_edit_tile)
                .setView(scroll)
                .setPositiveButton(R.string.deck_save, null)
                .setNegativeButton(R.string.admin_cancel, null)
                .setNeutralButton(R.string.deck_remove, (d, w) -> { tiles[slot] = null; saveEdited(); })
                .create();

        final Runnable apply = () -> {
            String id = ids.get(Math.max(0, action.getSelectedItemPosition()));
            if (id == null) { tiles[slot] = null; return; }
            draft.command = id;
            draft.label = label.getText().toString().trim();
            tiles[slot] = draft;
        };
        left.setOnClickListener(v -> { apply.run(); movePage(layout.move(page, slot, -1)); dialog.dismiss(); });
        right.setOnClickListener(v -> { apply.run(); movePage(layout.move(page, slot, 1)); dialog.dismiss(); });
        dialog.setOnShowListener(d -> dialog.getButton(AlertDialog.BUTTON_POSITIVE).setOnClickListener(v -> {
            apply.run();
            saveEdited();
            dialog.dismiss();
        }));
        dialog.show();
    }

    private void movePage(int absoluteIndex) {
        page = absoluteIndex / layout.capacity();
        saveEdited();
    }

    private void highlight(List<View> cells, int selected) {
        for (int i = 0; i < cells.size(); i++)
            cells.get(i).setBackground(rounded(i == selected ? palette.selected : 0x00000000, i == selected ? palette.accent : 0x00000000, 8, false));
    }

    private void paintSwatches(List<View> swatches, int selected) {
        for (int i = 0; i < swatches.size(); i++) {
            GradientDrawable circle = new GradientDrawable();
            circle.setShape(GradientDrawable.OVAL);
            circle.setColor(DeckColors.resolve(i, palette.accent));
            circle.setStroke(Math.round((i == selected ? 3 : 1) * density), i == selected ? 0xffffffff : 0x55ffffff);
            swatches.get(i).setBackground(circle);
        }
    }

    private TextView sectionTitle(Context context, int text) {
        TextView title = new TextView(context);
        title.setText(text);
        title.setTextSize(11);
        title.setLetterSpacing(0.08f);
        title.setTypeface(Typeface.DEFAULT_BOLD);
        title.setTextColor(palette.accent);
        title.setPadding(0, Math.round(14 * density), 0, Math.round(4 * density));
        return title;
    }

    private AlertDialog.Builder dialog() {
        return new AlertDialog.Builder(activity, android.R.style.Theme_Material_Dialog_Alert);
    }

    // ---- Drawables --------------------------------------------------------------------------

    private GradientDrawable rounded(int fill, int border, int radiusDp, boolean dashed) {
        GradientDrawable drawable = new GradientDrawable();
        drawable.setColor(fill);
        drawable.setCornerRadius(radiusDp * density);
        int width = Math.max(1, Math.round(density));
        if (dashed) drawable.setStroke(width, border, 6 * density, 4 * density);
        else drawable.setStroke(width, border);
        return drawable;
    }

    private StateListDrawable pressable(int fill, int pressed, int border, int radiusDp) {
        StateListDrawable states = new StateListDrawable();
        states.addState(new int[] {android.R.attr.state_pressed}, rounded(pressed, palette.accent, radiusDp, false));
        states.addState(new int[0], rounded(fill, border, radiusDp, false));
        return states;
    }

    private GradientDrawable dashed(int border) {
        return rounded(palette.surface, border, 12, true);
    }

    private static int lighten(int color, double amount) {
        return DeckColors.fill(0xffffffff, color, amount);
    }
}
