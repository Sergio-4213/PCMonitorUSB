using System.Security.Cryptography;
using Windows.Media.Control;

namespace PCMonitorUSB.Core;

public sealed record MediaState(
    bool Available,
    bool HasSession,
    string Title,
    string Artist,
    string Album,
    string App,
    string Status,
    double? Position,
    double? Duration,
    bool CanPlayPause,
    bool CanNext,
    bool CanPrevious,
    string? ArtId,
    int? Volume,
    bool? Muted)
{
    public static MediaState Unavailable(VolumeState? volume) =>
        new(false, false, "", "", "", "", "none", null, null, false, false, false, null, volume?.Level, volume?.Muted);
}

public sealed record MediaArt(byte[] Bytes, string ContentType);

/// <summary>
/// Reads what is playing on the PC from the Windows media session API (the same source as the volume
/// flyout) and controls it. Read-only metadata plus a fixed set of transport actions.
/// </summary>
public sealed class MediaService
{
    private const int MaxArtBytes = 3 * 1024 * 1024;
    private static readonly TimeSpan CallTimeout = TimeSpan.FromMilliseconds(1500);
    private static readonly string[] Actions = ["play_pause", "next", "previous"];

    private readonly SemaphoreSlim _gate = new(1, 1);
    private GlobalSystemMediaTransportControlsSessionManager? _manager;
    private bool _unsupported;
    private MediaState? _cached;
    private long _cachedAt;
    private string? _artKey;
    private MediaArt? _art;
    private string? _artId;

    public static bool IsAllowedAction(string? action) =>
        action is not null && Actions.Contains(action, StringComparer.Ordinal);

    public MediaArt? CurrentArt(string? id)
    {
        var art = _art;
        return art is not null && (id is null || string.Equals(id, _artId, StringComparison.Ordinal)) ? art : null;
    }

    public async Task<MediaState> GetStateAsync()
    {
        if (_cached is { } fresh && Environment.TickCount64 - _cachedAt < 400) return fresh;
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_cached is { } again && Environment.TickCount64 - _cachedAt < 400) return again;
            var volume = SystemVolume.TryRead();
            MediaState state;
            try { state = await ReadAsync(volume).ConfigureAwait(false); }
            catch (Exception ex)
            {
                SimpleLog.Warn("Falha ao ler a mídia em reprodução: " + ex.Message);
                state = MediaState.Unavailable(volume);
            }
            _cached = state;
            _cachedAt = Environment.TickCount64;
            return state;
        }
        finally { _gate.Release(); }
    }

    public async Task<bool> ControlAsync(string action)
    {
        if (!IsAllowedAction(action)) return false;
        _cached = null;
        var session = await CurrentSessionAsync().ConfigureAwait(false);
        if (session is not null)
        {
            try
            {
                var operation = action switch
                {
                    "next" => session.TrySkipNextAsync(),
                    "previous" => session.TrySkipPreviousAsync(),
                    _ => session.TryTogglePlayPauseAsync()
                };
                if (await WithTimeout(operation.AsTask()).ConfigureAwait(false)) return true;
            }
            catch (Exception ex) { SimpleLog.Warn("Controle de mídia pela sessão falhou: " + ex.Message); }
        }
        // No session (or it refused): fall back to the standard media keys.
        return Commands.InputSender.Tap(action switch { "next" => (ushort)0xB0, "previous" => (ushort)0xB1, _ => (ushort)0xB3 });
    }

    public void Invalidate() => _cached = null;

    private async Task<MediaState> ReadAsync(VolumeState? volume)
    {
        var session = await CurrentSessionAsync().ConfigureAwait(false);
        if (_manager is null) return MediaState.Unavailable(volume);
        if (session is null)
            return new MediaState(true, false, "", "", "", "", "none", null, null, false, false, false, null, volume?.Level, volume?.Muted);

        var properties = await WithTimeout(session.TryGetMediaPropertiesAsync().AsTask()).ConfigureAwait(false);
        var playback = session.GetPlaybackInfo();
        var timeline = session.GetTimelineProperties();
        var status = StatusName(playback?.PlaybackStatus);
        var title = Clean(properties?.Title);
        var artist = Clean(properties?.Artist);
        if (artist.Length == 0) artist = Clean(properties?.AlbumArtist);
        var album = Clean(properties?.AlbumTitle);
        var app = FriendlyAppName(session.SourceAppUserModelId);

        double? duration = null, position = null;
        if (timeline is not null)
        {
            var length = (timeline.EndTime - timeline.StartTime).TotalSeconds;
            if (length > 0.5)
            {
                duration = Math.Round(length, 1);
                position = ComputePosition(timeline.Position.TotalSeconds, timeline.LastUpdatedTime, length,
                    status == "playing", playback?.PlaybackRate ?? 1.0, DateTimeOffset.UtcNow);
            }
        }

        var artId = await UpdateArtAsync(properties, app, title, artist, album).ConfigureAwait(false);
        var controls = playback?.Controls;
        return new MediaState(true, true, title, artist, album, app, status, position, duration,
            controls?.IsPlayPauseToggleEnabled ?? true, controls?.IsNextEnabled ?? true, controls?.IsPreviousEnabled ?? true,
            artId, volume?.Level, volume?.Muted);
    }

    private async Task<string?> UpdateArtAsync(GlobalSystemMediaTransportControlsSessionMediaProperties? properties,
        string app, string title, string artist, string album)
    {
        if (properties?.Thumbnail is null || title.Length == 0)
        {
            _artKey = null; _art = null; _artId = null;
            return null;
        }
        var key = $"{app}\n{title}\n{artist}\n{album}";
        if (key == _artKey) return _artId;
        _artKey = key;
        try
        {
            using var stream = await WithTimeout(properties.Thumbnail.OpenReadAsync().AsTask()).ConfigureAwait(false);
            if (stream is null || stream.Size == 0 || stream.Size > MaxArtBytes) { _art = null; _artId = null; return null; }
            await using var input = stream.AsStreamForRead();
            using var buffer = new MemoryStream((int)stream.Size);
            await input.CopyToAsync(buffer).ConfigureAwait(false);
            var bytes = buffer.ToArray();
            var type = string.IsNullOrWhiteSpace(stream.ContentType) || !stream.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                ? "image/jpeg" : stream.ContentType;
            _art = new MediaArt(bytes, type);
            _artId = Convert.ToHexString(SHA256.HashData(bytes))[..16];
        }
        catch (Exception ex)
        {
            SimpleLog.Warn("Capa do álbum indisponível: " + ex.Message);
            _art = null; _artId = null;
        }
        return _artId;
    }

    private async Task<GlobalSystemMediaTransportControlsSession?> CurrentSessionAsync()
    {
        if (_unsupported) return null;
        try
        {
            _manager ??= await WithTimeout(GlobalSystemMediaTransportControlsSessionManager.RequestAsync().AsTask()).ConfigureAwait(false);
            return _manager?.GetCurrentSession();
        }
        catch (Exception ex)
        {
            // Windows N/KN without the Media Feature Pack, or an older build: report "unavailable" forever.
            _unsupported = true;
            SimpleLog.Warn("API de mídia do Windows indisponível: " + ex.Message);
            return null;
        }
    }

    private static async Task<T?> WithTimeout<T>(Task<T> task)
    {
        var finished = await Task.WhenAny(task, Task.Delay(CallTimeout)).ConfigureAwait(false);
        if (finished != task) throw new TimeoutException("A API de mídia do Windows não respondeu.");
        return await task.ConfigureAwait(false);
    }

    public static double ComputePosition(double reportedSeconds, DateTimeOffset lastUpdated, double durationSeconds,
        bool playing, double rate, DateTimeOffset now)
    {
        var position = reportedSeconds;
        // Apps only refresh the timeline every few seconds; extrapolate while playing.
        if (playing && lastUpdated.Year > 2000)
        {
            var elapsed = (now - lastUpdated).TotalSeconds;
            if (elapsed > 0 && elapsed < 6 * 3600) position += elapsed * (rate > 0 ? rate : 1.0);
        }
        return Math.Round(Math.Clamp(position, 0, durationSeconds), 1);
    }

    public static string FriendlyAppName(string? appUserModelId)
    {
        if (string.IsNullOrWhiteSpace(appUserModelId)) return "";
        var id = appUserModelId.Trim();
        // Packaged apps: "SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify" -> "Spotify".
        var bang = id.LastIndexOf('!');
        if (bang >= 0 && bang < id.Length - 1) id = id[(bang + 1)..];
        // Desktop apps: "Spotify.exe", "C:\\...\\vlc.exe" or "Chrome".
        id = Path.GetFileName(id);
        if (id.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) id = id[..^4];
        // "Microsoft.ZuneMusic" -> "ZuneMusic".
        var lastDot = id.LastIndexOf('.');
        if (lastDot >= 0 && lastDot < id.Length - 1) id = id[(lastDot + 1)..];
        if (id.Equals("App", StringComparison.OrdinalIgnoreCase) && bang > 0)
        {
            var package = appUserModelId[..appUserModelId.IndexOf('!')];
            var dot = package.IndexOf('.');
            var underscore = package.IndexOf('_');
            id = package[(dot + 1)..(underscore > dot ? underscore : package.Length)];
        }
        return id.Length == 0 ? "" : char.ToUpperInvariant(id[0]) + id[1..];
    }

    private static string StatusName(GlobalSystemMediaTransportControlsSessionPlaybackStatus? status) => status switch
    {
        GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing => "playing",
        GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused => "paused",
        GlobalSystemMediaTransportControlsSessionPlaybackStatus.Stopped => "stopped",
        GlobalSystemMediaTransportControlsSessionPlaybackStatus.Changing => "changing",
        _ => "none"
    };

    private static string Clean(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return "";
        var trimmed = text.Trim();
        return trimmed.Length > 200 ? trimmed[..200] : trimmed;
    }
}
