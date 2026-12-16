package com.pcmonitorusb.media;

import android.app.Activity;
import android.graphics.Bitmap;
import android.graphics.BitmapFactory;
import android.graphics.drawable.GradientDrawable;
import android.os.SystemClock;
import android.view.View;
import android.widget.ImageButton;
import android.widget.ImageView;
import android.widget.ProgressBar;
import android.widget.SeekBar;
import android.widget.TextView;

import com.pcmonitorusb.R;
import com.pcmonitorusb.model.MediaState;
import com.pcmonitorusb.network.ApiClient;
import com.pcmonitorusb.theme.AccentPalette;

import java.util.Locale;
import java.util.concurrent.Executor;

/** The MÍDIA tab: what is playing on the PC, transport controls and the Windows master volume. */
public final class MediaController {
    public interface Host {
        ApiClient api();
        Executor worker();
        void runOnUi(Runnable action);
        void showMessage(String text);
    }

    private static final long VOLUME_SEND_INTERVAL_MS = 120;
    private static final long VOLUME_HOLD_AFTER_TOUCH_MS = 1500;
    private static final int MAX_ART_PX = 640;

    private final Activity activity;
    private final Host host;
    private final float density;
    private volatile MediaState state;
    private volatile String loadedArtId = "";
    private volatile Bitmap art;
    private AccentPalette palette = new AccentPalette(AccentPalette.DEFAULT);

    private View panel;
    private ImageView artView, placeholder;
    private TextView app, title, artist, album, elapsed, duration, volumeValue, hint;
    private ProgressBar progress;
    private ImageButton previous, playPause, next, mute;
    private SeekBar volume;
    private boolean draggingVolume;
    private long lastVolumeTouch;
    private long lastVolumeSent;
    private int pendingVolume = -1;

    public MediaController(Activity activity, Host host) {
        this.activity = activity;
        this.host = host;
        this.density = activity.getResources().getDisplayMetrics().density;
    }

    public void bind(View root) {
        panel = root.findViewById(R.id.media_panel);
        artView = root.findViewById(R.id.media_art);
        placeholder = root.findViewById(R.id.media_art_placeholder);
        app = root.findViewById(R.id.media_app);
        title = root.findViewById(R.id.media_title);
        artist = root.findViewById(R.id.media_artist);
        album = root.findViewById(R.id.media_album);
        elapsed = root.findViewById(R.id.media_elapsed);
        duration = root.findViewById(R.id.media_duration);
        progress = root.findViewById(R.id.media_progress);
        previous = root.findViewById(R.id.media_prev);
        playPause = root.findViewById(R.id.media_play);
        next = root.findViewById(R.id.media_next);
        mute = root.findViewById(R.id.media_mute);
        volume = root.findViewById(R.id.media_volume);
        volumeValue = root.findViewById(R.id.media_volume_value);
        hint = root.findViewById(R.id.media_hint);
        artView.setClipToOutline(true);
        previous.setOnClickListener(v -> control("previous"));
        playPause.setOnClickListener(v -> control("play_pause"));
        next.setOnClickListener(v -> control("next"));
        mute.setOnClickListener(v -> toggleMute());
        volume.setOnSeekBarChangeListener(new SeekBar.OnSeekBarChangeListener() {
            @Override public void onProgressChanged(SeekBar bar, int value, boolean fromUser) {
                if (!fromUser) return;
                lastVolumeTouch = SystemClock.elapsedRealtime();
                volumeValue.setText(value + "%");
                pendingVolume = value;
                if (lastVolumeTouch - lastVolumeSent >= VOLUME_SEND_INTERVAL_MS) sendVolume();
            }
            @Override public void onStartTrackingTouch(SeekBar bar) { draggingVolume = true; }
            @Override public void onStopTrackingTouch(SeekBar bar) {
                draggingVolume = false;
                lastVolumeTouch = SystemClock.elapsedRealtime();
                pendingVolume = bar.getProgress();
                sendVolume();
            }
        });
        applyPalette();
        render();
    }

    public void setPalette(AccentPalette value) {
        palette = value;
        applyPalette();
    }

    public MediaState current() { return state; }

    /** Worker thread. Fetches state and, when the tab is visible, new album art. */
    public void poll(boolean wantArt) {
        ApiClient api = host.api();
        if (api == null) return;
        MediaState fresh;
        try {
            fresh = api.fetchMedia();
        } catch (Exception failure) {
            return;
        }
        state = fresh;
        String artId = fresh.hasTrack() ? fresh.artId : "";
        if (wantArt && !artId.equals(loadedArtId)) {
            Bitmap decoded = artId.length() == 0 ? null : decode(api.fetchMediaArt(artId));
            art = decoded;
            loadedArtId = artId;
        }
        host.runOnUi(this::render);
    }

    public void clear() {
        state = null;
        host.runOnUi(this::render);
    }

    public void render() {
        if (panel == null) return;
        MediaState current = state;
        boolean track = current != null && current.hasTrack();
        set(title, track ? current.title : activity.getString(R.string.media_nothing_title));
        set(artist, track ? current.artist : "");
        set(album, track ? current.album : "");
        set(app, track && current.app.length() > 0 ? current.app.toUpperCase(Locale.getDefault()) : activity.getString(R.string.media_now_playing));
        album.setVisibility(track && current.album.length() > 0 && !current.album.equals(current.title) ? View.VISIBLE : View.GONE);
        artist.setVisibility(track && current.artist.length() > 0 ? View.VISIBLE : View.GONE);

        Bitmap image = track ? art : null;
        if (image != null) {
            artView.setImageBitmap(image);
            artView.setVisibility(View.VISIBLE);
            placeholder.setVisibility(View.GONE);
        } else {
            artView.setImageDrawable(null);
            artView.setVisibility(View.INVISIBLE);
            placeholder.setVisibility(View.VISIBLE);
        }

        boolean timeline = track && !Double.isNaN(current.duration) && current.duration > 0;
        progress.setVisibility(timeline ? View.VISIBLE : View.INVISIBLE);
        elapsed.setVisibility(timeline ? View.VISIBLE : View.INVISIBLE);
        duration.setVisibility(timeline ? View.VISIBLE : View.INVISIBLE);
        if (timeline) {
            double position = Double.isNaN(current.position) ? 0 : current.position;
            progress.setMax(1000);
            progress.setProgress((int) Math.round(1000 * Math.min(1, position / current.duration)));
            set(elapsed, time(position));
            set(duration, time(current.duration));
        }

        boolean session = current != null && current.hasSession;
        playPause.setImageResource(current != null && current.isPlaying() ? R.drawable.ic_deck_pause : R.drawable.ic_deck_play);
        enable(playPause, session && current.canPlayPause || current == null || !current.supported || !session);
        enable(previous, !session || current.canPrevious);
        enable(next, !session || current.canNext);

        boolean hasVolume = current != null && current.volume >= 0;
        volume.setEnabled(hasVolume);
        mute.setEnabled(hasVolume);
        mute.setAlpha(hasVolume ? 1f : 0.35f);
        if (hasVolume) {
            mute.setImageResource(current.muted || current.volume == 0 ? R.drawable.ic_deck_mute : R.drawable.ic_deck_volume);
            boolean userBusy = draggingVolume || SystemClock.elapsedRealtime() - lastVolumeTouch < VOLUME_HOLD_AFTER_TOUCH_MS;
            if (!userBusy) {
                volume.setProgress(current.volume);
                set(volumeValue, current.muted ? activity.getString(R.string.media_muted) : current.volume + "%");
            }
        } else set(volumeValue, "--");

        String message = "";
        if (current == null) message = activity.getString(R.string.media_waiting);
        else if (!current.supported) message = activity.getString(R.string.media_update_server);
        else if (!current.available) message = activity.getString(R.string.media_unavailable);
        else if (!current.hasSession) message = activity.getString(R.string.media_no_session);
        set(hint, message);
        hint.setVisibility(message.length() == 0 ? View.GONE : View.VISIBLE);
    }

    private void control(String action) {
        MediaState current = state;
        if (current != null && current.hasSession && "play_pause".equals(action)) {
            // Optimistic icon flip; the next poll confirms it.
            playPause.setImageResource(current.isPlaying() ? R.drawable.ic_deck_play : R.drawable.ic_deck_pause);
            current.status = current.isPlaying() ? "paused" : "playing";
        }
        host.worker().execute(() -> {
            ApiClient api = host.api();
            boolean ok = api != null && (current != null && current.supported ? api.mediaControl(action)
                    : api.sendCommand("media_" + (action.equals("play_pause") ? "play_pause" : action.equals("next") ? "next" : "previous")));
            if (!ok) host.runOnUi(() -> host.showMessage(activity.getString(R.string.command_failed)));
            try { Thread.sleep(250); } catch (InterruptedException ignored) { return; }
            poll(true);
        });
    }

    private void toggleMute() {
        MediaState current = state;
        if (current == null || current.volume < 0) return;
        boolean target = !current.muted;
        current.muted = target;
        render();
        host.worker().execute(() -> {
            ApiClient api = host.api();
            if (api == null || !api.setMuted(target)) host.runOnUi(() -> host.showMessage(activity.getString(R.string.command_failed)));
        });
    }

    private void sendVolume() {
        final int value = pendingVolume;
        if (value < 0) return;
        pendingVolume = -1;
        lastVolumeSent = SystemClock.elapsedRealtime();
        MediaState current = state;
        if (current != null) { current.volume = value; current.muted = false; }
        host.worker().execute(() -> {
            ApiClient api = host.api();
            if (api != null) api.setVolume(value);
        });
    }

    private void applyPalette() {
        if (panel == null) return;
        app.setTextColor(palette.accent);
        GradientDrawable artBackground = new GradientDrawable();
        artBackground.setColor(palette.raised);
        artBackground.setCornerRadius(14 * density);
        artBackground.setStroke(Math.max(1, Math.round(density)), palette.line);
        artView.setBackground(artBackground);
        GradientDrawable placeholderBackground = new GradientDrawable();
        placeholderBackground.setColor(palette.raised);
        placeholderBackground.setCornerRadius(14 * density);
        placeholderBackground.setStroke(Math.max(1, Math.round(density)), palette.line);
        placeholder.setBackground(placeholderBackground);
        placeholder.setColorFilter(palette.line);
        for (ImageButton button : new ImageButton[] {previous, next, mute}) {
            button.setColorFilter(0xffeef0f3);
            button.setBackground(circle(palette.raised, palette.line));
        }
        playPause.setColorFilter(0xff0b0b0b);
        playPause.setBackground(circle(palette.accent, palette.accent));
        progress.getProgressDrawable().setColorFilter(palette.accent, android.graphics.PorterDuff.Mode.SRC_IN);
        volume.getProgressDrawable().setColorFilter(palette.accent, android.graphics.PorterDuff.Mode.SRC_IN);
        volume.getThumb().setColorFilter(palette.accent, android.graphics.PorterDuff.Mode.SRC_IN);
    }

    private GradientDrawable circle(int fill, int border) {
        GradientDrawable drawable = new GradientDrawable();
        drawable.setShape(GradientDrawable.OVAL);
        drawable.setColor(fill);
        drawable.setStroke(Math.max(1, Math.round(density)), border);
        return drawable;
    }

    private static void enable(View view, boolean enabled) {
        view.setEnabled(enabled);
        view.setAlpha(enabled ? 1f : 0.35f);
    }

    private static Bitmap decode(byte[] bytes) {
        if (bytes == null || bytes.length == 0) return null;
        try {
            BitmapFactory.Options bounds = new BitmapFactory.Options();
            bounds.inJustDecodeBounds = true;
            BitmapFactory.decodeByteArray(bytes, 0, bytes.length, bounds);
            if (bounds.outWidth <= 0 || bounds.outHeight <= 0) return null;
            int sample = 1;
            while (Math.max(bounds.outWidth, bounds.outHeight) / (sample * 2) >= MAX_ART_PX) sample *= 2;
            BitmapFactory.Options options = new BitmapFactory.Options();
            options.inSampleSize = sample;
            options.inPreferredConfig = Bitmap.Config.RGB_565;
            return BitmapFactory.decodeByteArray(bytes, 0, bytes.length, options);
        } catch (OutOfMemoryError tooBig) {
            return null;
        }
    }

    static String time(double seconds) {
        long total = Math.max(0, Math.round(seconds));
        long hours = total / 3600, minutes = (total % 3600) / 60, secs = total % 60;
        return hours > 0 ? String.format(Locale.ROOT, "%d:%02d:%02d", hours, minutes, secs)
                : String.format(Locale.ROOT, "%d:%02d", minutes, secs);
    }

    private static void set(TextView view, String value) {
        if (!value.contentEquals(view.getText())) view.setText(value);
    }
}
