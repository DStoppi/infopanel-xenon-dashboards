using Windows.Media.Control;

namespace InfoPanel.HomeAssistant
{
    /// <summary>
    /// Liest die laufende Wiedergabe aus den Windows-Mediensteuerungen
    /// (Spotify, YouTube im Browser, ...). Liefert null, wenn nichts abgespielt wird.
    /// </summary>
    internal static class MediaInfo
    {
        public sealed record Now(string Source, string Title, string Artist, TimeSpan Position, TimeSpan Duration);

        private static GlobalSystemMediaTransportControlsSessionManager? _manager;

        public static async Task<Now?> GetAsync()
        {
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();

            // Bevorzugt die "aktuelle" Sitzung, sonst irgendeine, die gerade spielt
            var sessions = _manager.GetSessions();
            var current = _manager.GetCurrentSession();
            GlobalSystemMediaTransportControlsSession? session = null;
            if (current != null && IsPlaying(current)) session = current;
            else session = sessions.FirstOrDefault(IsPlaying);
            if (session == null) return null;

            var props = await session.TryGetMediaPropertiesAsync();
            var title = props?.Title?.Trim() ?? "";
            if (title.Length == 0) return null;

            var tl = session.GetTimelineProperties();
            var duration = tl.EndTime - tl.StartTime;
            var position = tl.Position - tl.StartTime;
            // Position wird nur gelegentlich gemeldet: seit der letzten Meldung weiterzaehlen
            var since = DateTimeOffset.Now - tl.LastUpdatedTime;
            if (since > TimeSpan.Zero && since < TimeSpan.FromHours(6)) position += since;
            if (duration > TimeSpan.Zero && position > duration) position = duration;
            if (position < TimeSpan.Zero) position = TimeSpan.Zero;

            return new Now(SourceName(session.SourceAppUserModelId), title, props?.Artist?.Trim() ?? "", position, duration);
        }

        private static bool IsPlaying(GlobalSystemMediaTransportControlsSession s)
        {
            try { return s.GetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing; }
            catch { return false; }
        }

        private static string SourceName(string? appId)
        {
            var id = (appId ?? "").ToLowerInvariant();
            if (id.Contains("spotify")) return "SPOTIFY";
            if (id.Contains("chrome")) return "CHROME";
            if (id.Contains("msedge")) return "EDGE";
            if (id.Contains("firefox")) return "FIREFOX";
            if (id.Contains("vlc")) return "VLC";
            if (id.Contains("zunemusic") || id.Contains("media")) return "MEDIENWIEDERGABE";
            var name = id.Split('!', '\\', '/').LastOrDefault(p => p.Length > 0) ?? "";
            name = name.Replace(".exe", "");
            return name.Length == 0 ? "WIEDERGABE" : name.ToUpperInvariant();
        }
    }
}
