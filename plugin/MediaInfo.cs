using Windows.Media.Control;

namespace InfoPanel.HomeAssistant
{
    /// <summary>
    /// Liest die Wiedergabe aus den Windows-Mediensteuerungen (Spotify, YouTube/Apple Music im Browser, ...)
    /// und steuert sie (zurueck, Play/Pause, vor). Liefert null, wenn es keine Sitzung mit Titel gibt.
    /// Pausierte Sitzungen bleiben sichtbar, solange sie existieren.
    /// </summary>
    internal static class MediaInfo
    {
        public sealed record Now(string Source, string Title, string Artist, TimeSpan Position, TimeSpan Duration, bool Playing, int Hue);

        private static GlobalSystemMediaTransportControlsSessionManager? _manager;
        private static GlobalSystemMediaTransportControlsSession? _last;
        private static string _lastKey = "";
        private static DateTime _lastPlaying = DateTime.MinValue;
        private static string _hueKey = ""; private static int _hue;

        public static async Task<Now?> GetAsync()
        {
            _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();

            // Bevorzugt eine Sitzung, die spielt; sonst die zuletzt angezeigte bzw. die aktuelle (pausiert)
            var sessions = _manager.GetSessions();
            var current = _manager.GetCurrentSession();
            GlobalSystemMediaTransportControlsSession? session = null;
            if (current != null && IsPlaying(current)) session = current;
            else session = sessions.FirstOrDefault(IsPlaying);
            bool playing = session != null;
            if (session == null)
            {
                session = sessions.FirstOrDefault(s => s.SourceAppUserModelId == _lastKey) ?? current;
                if (session == null) { _last = null; return null; }
            }
            else _lastPlaying = DateTime.UtcNow;

            var props = await session.TryGetMediaPropertiesAsync();
            var title = props?.Title?.Trim() ?? "";
            if (title.Length == 0) { _last = null; return null; }
            _last = session; _lastKey = session.SourceAppUserModelId ?? "";

            var tl = session.GetTimelineProperties();
            var duration = tl.EndTime - tl.StartTime;
            var position = tl.Position - tl.StartTime;
            // Position wird nur gelegentlich gemeldet: beim Abspielen seit der letzten Meldung weiterzaehlen
            var since = DateTimeOffset.Now - tl.LastUpdatedTime;
            if (playing && since > TimeSpan.Zero && since < TimeSpan.FromHours(6)) position += since;
            if (duration > TimeSpan.Zero && position > duration) position = duration;
            if (position < TimeSpan.Zero) position = TimeSpan.Zero;

            var key = title + "|" + (props?.Artist ?? "");
            if (key != _hueKey)
            {
                if (props?.Thumbnail != null) _hueKey = key; // ohne Cover beim naechsten Mal erneut versuchen
                _hue = await CoverHueAsync(props?.Thumbnail);
            }
            return new Now(SourceName(session.SourceAppUserModelId), title, props?.Artist?.Trim() ?? "", position, duration, playing, _hue);
        }

        /// <summary>prev | toggle | next fuer die angezeigte Sitzung</summary>
        public static async Task ControlAsync(string cmd)
        {
            try
            {
                _manager ??= await GlobalSystemMediaTransportControlsSessionManager.RequestAsync();
                var s = _last ?? _manager.GetCurrentSession();
                if (s == null) return;
                switch (cmd)
                {
                    case "prev": await s.TrySkipPreviousAsync(); break;
                    case "next": await s.TrySkipNextAsync(); break;
                    case "toggle": await s.TryTogglePlayPauseAsync(); break;
                }
            }
            catch { }
        }

        /// <summary>Hauptfarbe des Covers als Farbgruppe: 9 silberblau (grau/kein Cover), 1 rot, 2 orange, 3 gelb, 4 gruen, 5 tuerkis, 6 blau, 7 lila, 8 pink</summary>
        private static async Task<int> CoverHueAsync(Windows.Storage.Streams.IRandomAccessStreamReference? thumb)
        {
            if (thumb == null) return 9;
            try
            {
                using var stream = await thumb.OpenReadAsync();
                var dec = await Windows.Graphics.Imaging.BitmapDecoder.CreateAsync(stream);
                var tr = new Windows.Graphics.Imaging.BitmapTransform { ScaledWidth = 48, ScaledHeight = 48, InterpolationMode = Windows.Graphics.Imaging.BitmapInterpolationMode.Linear };
                var pd = await dec.GetPixelDataAsync(Windows.Graphics.Imaging.BitmapPixelFormat.Bgra8, Windows.Graphics.Imaging.BitmapAlphaMode.Ignore, tr,
                    Windows.Graphics.Imaging.ExifOrientationMode.IgnoreExifOrientation, Windows.Graphics.Imaging.ColorManagementMode.DoNotColorManage);
                var px = pd.DetachPixelData();
                var w = new double[9]; double total = 0;
                for (int i = 0; i + 3 < px.Length; i += 4)
                {
                    double b = px[i] / 255.0, g = px[i + 1] / 255.0, r = px[i + 2] / 255.0;
                    double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
                    total += 1;
                    if (max < 0.22 || d < 0.001) continue;
                    double s = d / max; if (s < 0.30) continue;
                    double h = max == r ? 60 * (((g - b) / d) % 6) : max == g ? 60 * ((b - r) / d + 2) : 60 * ((r - g) / d + 4);
                    if (h < 0) h += 360;
                    int bucket = h < 15 ? 1 : h < 42 ? 2 : h < 70 ? 3 : h < 160 ? 4 : h < 195 ? 5 : h < 250 ? 6 : h < 295 ? 7 : h < 340 ? 8 : 1;
                    w[bucket] += s * max;
                }
                int best = 1; for (int k = 2; k <= 8; k++) if (w[k] > w[best]) best = k;
                return total > 0 && w[best] / total > 0.04 ? best : 9;
            }
            catch { return 9; }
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
