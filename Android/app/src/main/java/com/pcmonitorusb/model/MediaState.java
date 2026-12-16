package com.pcmonitorusb.model;

/** What is playing on the PC, as reported by GET /api/media (server 2.5+). */
public final class MediaState {
    /** False when the server is older than 2.5 or Windows has no media session API. */
    public boolean supported;
    public boolean available;
    public boolean hasSession;
    public String title = "";
    public String artist = "";
    public String album = "";
    public String app = "";
    public String status = "none";
    public double position = Double.NaN;
    public double duration = Double.NaN;
    public boolean canPlayPause;
    public boolean canNext;
    public boolean canPrevious;
    public String artId = "";
    public int volume = -1;
    public boolean muted;

    public boolean isPlaying() { return "playing".equals(status); }

    public boolean hasTrack() { return hasSession && title.length() > 0; }
}
