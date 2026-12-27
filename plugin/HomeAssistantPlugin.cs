using InfoPanel.Plugins;
using System.Globalization;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text.Json;

namespace InfoPanel.HomeAssistant
{
    /// <summary>
    /// Liest Werte aus der Home-Assistant-REST-API.
    /// Sensor-Pfade in InfoPanel:
    ///   /homeassistant-plugin/room/temp          Temperatur (°C)
    ///   /homeassistant-plugin/room/window        Fenster als Text ("offen" / "zu")
    ///   /homeassistant-plugin/room/window_open   Fenster als Zahl (1 = offen, 0 = zu)
    ///   /homeassistant-plugin/room/status        Verbindungsstatus als Text (leer = ok)
    ///   /homeassistant-plugin/nas/problem         NAS: 0 = alles ok, 1 = Problem / nicht erreichbar
    ///   /homeassistant-plugin/alert/blink        1/0 im Halbsekundentakt fuer einige Sekunden nach Ausloesen der Automation
    /// Der Token steht nur in config.ini neben der DLL und wird nie geloggt oder angezeigt.
    /// Test des Blinkens: leere Datei "alert-test" neben die DLL legen (wird danach geloescht).
    /// </summary>
    public class HomeAssistantPlugin : BasePlugin
    {
        private readonly PluginSensor _temp = new("temp", "Temperatur", 0, "°C");
        private readonly PluginText _window = new("window", "Fenster", "-");
        private readonly PluginSensor _windowOpen = new("window_open", "Fenster offen", 0);
        private readonly PluginText _status = new("status", "Status", " ");
        private readonly PluginSensor _nasProblem = new("problem", "NAS Problem", 0);
        private readonly PluginSensor _alertBlink = new("blink", "Alert Blinken", 0);

        private readonly PluginText _audioOut = new("output", "Ausgabegeraet", "-");
        private DateTime _nextAudioPoll = DateTime.MinValue;

        // Spiel-Erkennung: 1 = kein Spiel im Vordergrund (FPS wird abgedeckt), 0 = Spiel laeuft
        private readonly PluginSensor _fpsHidden = new("fps_hidden", "FPS ausblenden", 1);
        private readonly PluginText _gameProcess = new("process", "Vordergrund-Programm", "-");
        private readonly PluginSensor _likeState = new("like", "Like (0 aus, 1 sichtbar, 2 aktiv)", 0);
        private readonly PluginSensor _dislikeState = new("dislike", "Dislike (0 aus, 1 sichtbar, 2 aktiv)", 0);
        private LikeBridge? _likeBridge;
        private Spectrum? _eq;
        private readonly PluginSensor[,] _eqS = new PluginSensor[10, Spectrum.Bands];
        private int _eqGroup;
        private DateTime _nextLikeCfg = DateTime.MinValue;
        private DateTime _nextGameCheck = DateTime.MinValue;
        private string[] _games = [], _excluded = [], _gameFolders = [];

        // Laufende Wiedergabe (Spotify, YouTube ...): leer, wenn nichts spielt oder ein Spiel laeuft
        private readonly PluginSensor _mActive = new("active", "Wiedergabe aktiv", 0);
        private readonly PluginText _mSource = new("source", "Quelle", " ");
        private readonly PluginText _mTitle = new("title", "Titel", " ");
        private readonly PluginText _mArtist = new("artist", "Interpret", " ");
        private readonly PluginText _mPos = new("position", "Position", " ");
        private readonly PluginText _mDur = new("duration", "Dauer", " ");
        private readonly PluginSensor _mProgress = new("progress", "Fortschritt", 0, "%");
        private readonly PluginSensor _mPlayState = new("playstate", "Wiedergabe (0 aus, 1 Pause, 2 spielt)", 0);
        private string _mFullTitle = "";
        private readonly PluginSensor _mGlow = new("glow", "Cover-Farbe (0 aus, 1-8 Farbgruppe)", 0);
        private DateTime _nextMedia = DateTime.MinValue;
        private bool _mediaBusy;

        // Freier Speicher der Laufwerke
        private readonly PluginText _driveC = new("c_free", "C: frei", "-");
        private readonly PluginText _driveD = new("d_free", "D: frei", "-");
        private readonly PluginText _driveCShort = new("c_short", "C: frei (kurz)", "-");
        private readonly PluginText _driveDShort = new("d_short", "D: frei (kurz)", "-");
        private readonly PluginText _nasText = new("status_text", "NAS Status", "-");
        private DateTime _nextDriveCheck = DateTime.MinValue;

        // Geglaettete Temperaturen fuer die Graphen (Quelle: HWiNFO "Sensor-ID:Instanz:Eintrag-ID")
        private readonly PluginSensor _gpuSmooth = new("gpu_temp", "GPU Temp (geglaettet)", 0, "°C");
        private readonly PluginSensor _cpuSmooth = new("cpu_temp", "CPU Package (geglaettet)", 0, "°C");
        private HwinfoSmoother? _gpuSrc, _cpuSrc;
        private string _gpuSpec = "", _cpuSpec = "";
        private double _smoothTau = 4;
        private DateTime _nextSmooth = DateTime.MinValue;
        private DateTime _nextSmoothCfg = DateTime.MinValue;

        private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(8) };
        private readonly string _dir;
        private readonly string _configPath;
        private DateTime _nextPoll = DateTime.MinValue;
        private DateTime _nextAlertPoll = DateTime.MinValue;
        private string? _alertLastTriggered;
        private DateTime _blinkUntil = DateTime.MinValue;
        private DateTime _blinkStart = DateTime.MinValue;

        public HomeAssistantPlugin() : base("homeassistant-plugin", "Home Assistant", "Werte aus Home Assistant")
        {
            _dir = Path.GetDirectoryName(Assembly.GetExecutingAssembly().Location)!;
            _configPath = Path.Combine(_dir, "config.ini");
        }

        public override string? ConfigFilePath => _configPath;

        // Kurzes Intervall fuer das Blinken; HA-Abfragen richten sich nach config.ini
        public override TimeSpan UpdateInterval => TimeSpan.FromMilliseconds(100);

        public override void Initialize() { }

        public override void Load(List<IPluginContainer> containers)
        {
            var room = new PluginContainer("room", "Room");
            room.Entries.Add(_temp);
            room.Entries.Add(_window);
            room.Entries.Add(_windowOpen);
            room.Entries.Add(_status);
            containers.Add(room);

            var nas = new PluginContainer("nas", "NAS");
            nas.Entries.Add(_nasProblem);
            nas.Entries.Add(_nasText);
            containers.Add(nas);

            var alert = new PluginContainer("alert", "Alert");
            alert.Entries.Add(_alertBlink);
            containers.Add(alert);

            var graph = new PluginContainer("graph", "Graph (geglaettet)");
            graph.Entries.Add(_gpuSmooth);
            graph.Entries.Add(_cpuSmooth);
            containers.Add(graph);

            var game = new PluginContainer("game", "Spiel-Erkennung");
            game.Entries.Add(_fpsHidden);
            game.Entries.Add(_gameProcess);
            containers.Add(game);

            var drives = new PluginContainer("drives", "Laufwerke");
            drives.Entries.Add(_driveC);
            drives.Entries.Add(_driveD);
            drives.Entries.Add(_driveCShort);
            drives.Entries.Add(_driveDShort);
            containers.Add(drives);

            var music = new PluginContainer("music", "Laeuft gerade");
            music.Entries.Add(_mActive);
            music.Entries.Add(_mSource);
            music.Entries.Add(_mTitle);
            music.Entries.Add(_mArtist);
            music.Entries.Add(_mPos);
            music.Entries.Add(_mDur);
            music.Entries.Add(_mProgress);
            music.Entries.Add(_mPlayState);
            music.Entries.Add(_mGlow);
            music.Entries.Add(_likeState);
            music.Entries.Add(_dislikeState);
            containers.Add(music);

            var audio = new PluginContainer("audio", "Audio");
            audio.Entries.Add(_audioOut);
            containers.Add(audio);

            // Equalizer: je Farbgruppe 1-9 ein Satz Baender; nur die Gruppe der aktuellen Cover-Farbe bekommt Werte
            var eq = new PluginContainer("eq", "Equalizer");
            for (int g = 1; g <= 9; g++)
                for (int b = 0; b < Spectrum.Bands; b++)
                {
                    _eqS[g, b] = new PluginSensor($"eq{g}_{b + 1:00}", $"EQ Farbe {g} Band {b + 1}", 0);
                    eq.Entries.Add(_eqS[g, b]);
                }
            containers.Add(eq);
            try { _eq = new Spectrum { OnFrame = SetEq }; } catch { _eq = null; }
        }

        public override void Update() => throw new NotImplementedException();

        public override async Task UpdateAsync(CancellationToken cancellationToken)
        {
            var now = DateTime.UtcNow;

            // Blinken: 2x pro Sekunde an/aus, solange das Zeitfenster laeuft
            if (now < _blinkUntil)
                _alertBlink.Value = ((now - _blinkStart).TotalMilliseconds % 500) < 250 ? 1 : 0;
            else if (_alertBlink.Value != 0)
                _alertBlink.Value = 0;

            // Standard-Audioausgabe jede Sekunde pruefen (unabhaengig von Home Assistant)
            if (now >= _nextAudioPoll)
            {
                _nextAudioPoll = now.AddSeconds(1);
                _audioOut.Value = AudioDevice.GetDefaultOutputName();
            }

            // Graph-Glaettung alle 250 ms (Einstellungen alle 10 s neu lesen)
            if (now >= _nextSmoothCfg)
            {
                _nextSmoothCfg = now.AddSeconds(10);
                var c = ReadConfig();
                var g = Get(c, "Graph", "GPU"); if (g.Length == 0) g = "3758104576:0:16777216";
                var p = Get(c, "Graph", "CPU"); if (p.Length == 0) p = "4026542592:0:16777220";
                if (g != _gpuSpec) { _gpuSpec = g; _gpuSrc = HwinfoSmoother.Parse(g); }
                if (p != _cpuSpec) { _cpuSpec = p; _cpuSrc = HwinfoSmoother.Parse(p); }
                static string[] List(string s) => s.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
                _games = List(Get(c, "Spiele", "Spiele"));
                _excluded = List(Get(c, "Spiele", "Ausnahmen"));
                _gameFolders = List(Get(c, "Spiele", "Ordner"));
                _smoothTau = double.TryParse(Get(c, "Graph", "Glaettung"), NumberStyles.Float, CultureInfo.InvariantCulture, out var tau) && tau >= 0 ? tau : 4;
            }
            if (now >= _nextSmooth)
            {
                _nextSmooth = now.AddMilliseconds(250);
                if (_gpuSrc?.Update(_smoothTau) is double gv) _gpuSmooth.Value = (float)gv;
                if (_cpuSrc?.Update(_smoothTau) is double cv) _cpuSmooth.Value = (float)cv;
            }

            // Spiel im Vordergrund? alle 500 ms
            if (now >= _nextGameCheck)
            {
                _nextGameCheck = now.AddMilliseconds(500);
                try
                {
                    var (isGame, proc) = GameDetector.Check(_games, _excluded, _gameFolders);
                    _fpsHidden.Value = isGame ? 0 : 1;
                    _gameProcess.Value = proc.Length > 0 ? proc : "-";
                }
                catch { _fpsHidden.Value = 1; }
            }

            // Wiedergabe jede Sekunde
            if (now >= _nextMedia && !_mediaBusy)
            {
                _nextMedia = now.AddSeconds(1);
                _mediaBusy = true;
                try
                {
                    var m = _fpsHidden.Value == 0 ? null : await MediaInfo.GetAsync();
                    ShowMedia(m);
                }
                catch { ShowMedia(null); }
                finally { _mediaBusy = false; }
            }

            // Like/Dislike (Chrome-Erweiterung + Tippen auf dem Xeneon)
            if (now >= _nextLikeCfg)
            {
                _nextLikeCfg = now.AddSeconds(10);
                try
                {
                    var c = ReadConfig();
                    var port = int.TryParse(Get(c, "Like", "Port"), out var lp) && lp > 1024 ? lp : 52817;
                    var off = Get(c, "Like", "Aktiv").Equals("nein", StringComparison.OrdinalIgnoreCase);
                    if (off) { _likeBridge?.Dispose(); _likeBridge = null; }
                    else
                    {
                        if (_likeBridge == null)
                        {
                            _likeBridge = new LikeBridge(port);
                            _likeBridge.OnMedia = cmd => { MediaInfo.ControlAsync(cmd).GetAwaiter().GetResult(); _nextMedia = DateTime.MinValue; };
                        }
                        static LikeBridge.Area? Ar(string v) { var n = v.Split(',', StringSplitOptions.TrimEntries); return n.Length == 4 && n.All(x => int.TryParse(x, out _)) ? new LikeBridge.Area { X = int.Parse(n[0]), Y = int.Parse(n[1]), W = int.Parse(n[2]), H = int.Parse(n[3]) } : null; }
                        if (Ar(Get(c, "Like", "LikeFeld")) is { } la) _likeBridge.LikeArea = la;
                        if (Ar(Get(c, "Like", "DislikeFeld")) is { } da) _likeBridge.DislikeArea = da;
                    }
                }
                catch { }
            }
            if (_eq != null) _eq.Active = _fpsHidden.Value != 0 && _mPlayState.Value == 2;
            if (_likeBridge != null)
            {
                _likeBridge.Enabled = _fpsHidden.Value != 0 && _mActive.Value != 0;
                _likeBridge.MediaEnabled = _likeBridge.Enabled;
                _likeBridge.CurrentTitle = _mFullTitle;
                var (lk, dl) = _likeBridge.GetStates();
                _likeState.Value = lk; _dislikeState.Value = dl;
            }
            else { _likeState.Value = 0; _dislikeState.Value = 0; }

            // Freier Speicher alle 30 s
            if (now >= _nextDriveCheck)
            {
                _nextDriveCheck = now.AddSeconds(30);
                _driveC.Value = FreeSpace("C");
                _driveD.Value = FreeSpace("D");
                _driveCShort.Value = _driveC.Value.Replace(" frei", "");
                _driveDShort.Value = _driveD.Value.Replace(" frei", "");
            }

            var testFlag = Path.Combine(_dir, "alert-test");
            if (File.Exists(testFlag))
            {
                try { File.Delete(testFlag); } catch { }
                StartBlink();
            }

            if (now < _nextAlertPoll && now < _nextPoll) return;

            var cfg = ReadConfig();
            var url = Get(cfg, "HomeAssistant", "Url").TrimEnd('/');
            var token = Get(cfg, "HomeAssistant", "Token");
            if (url.Length == 0 || token.Length == 0)
            {
                _status.Value = "nicht eingerichtet";
                _nextPoll = _nextAlertPoll = now.AddSeconds(5);
                return;
            }

            if (now >= _nextAlertPoll)
            {
                var alertId = Get(cfg, "Alert", "Automation");
                var alertSec = int.TryParse(Get(cfg, "Alert", "Intervall"), out var hs) && hs >= 1 ? hs : 2;
                _nextAlertPoll = now.AddSeconds(alertSec);
                if (alertId.Length > 0)
                    await PollAlertAsync(url, token, alertId, cfg, cancellationToken);
            }

            if (now >= _nextPoll)
            {
                var interval = int.TryParse(Get(cfg, "HomeAssistant", "Intervall"), out var s) && s >= 5 ? s : 30;
                _nextPoll = now.AddSeconds(interval);
                await PollStatesAsync(url, token, cfg, cancellationToken);
            }
        }

        private void ShowMedia(MediaInfo.Now? m)
        {
            if (m == null)
            {
                _mActive.Value = 0; _mProgress.Value = 0; _mPlayState.Value = 0; _mGlow.Value = 0; _mFullTitle = "";
                _mSource.Value = _mTitle.Value = _mArtist.Value = _mPos.Value = _mDur.Value = " ";
                return;
            }
            static string Cut(string s, int max) => s.Length <= max ? s : s[..(max - 1)].TrimEnd() + "…";
            static string Time(TimeSpan t) => t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss") : t.ToString(@"m\:ss");
            _mActive.Value = 1;
            _mPlayState.Value = m.Playing ? 2 : 1;
            _mGlow.Value = m.Hue;
            _mFullTitle = m.Title;
            _mSource.Value = (m.Playing ? "LÄUFT GERADE · " : "PAUSIERT · ") + (m.Source is "CHROME" or "EDGE" && _likeBridge?.SiteName() is { } site ? site : m.Source);
            _mTitle.Value = Cut(m.Title, 32);
            _mArtist.Value = m.Artist.Length > 0 ? Cut(m.Artist, 48) : " ";
            var hasTime = m.Duration > TimeSpan.Zero;
            _mPos.Value = hasTime ? Time(m.Position) : " ";
            _mDur.Value = hasTime ? Time(m.Duration) : " ";
            _mProgress.Value = hasTime ? (float)Math.Clamp(m.Position.TotalSeconds / m.Duration.TotalSeconds * 100, 0, 100) : 0;
        }

        // "314 GB frei" bzw. ab 1000 GB "1,2 TB frei" (wie im Explorer: 1 GB = 1024^3 Byte)
        private static string FreeSpace(string letter)
        {
            try
            {
                var d = new DriveInfo(letter);
                if (!d.IsReady) return "-";
                var gb = d.AvailableFreeSpace / 1024.0 / 1024 / 1024;
                var de = CultureInfo.GetCultureInfo("de-DE");
                return gb >= 1000
                    ? (gb / 1024).ToString("0.0", de) + " TB frei"
                    : Math.Floor(gb).ToString("0", de) + " GB frei";
            }
            catch { return "-"; }
        }

        private void StartBlink(int seconds = 4)
        {
            _blinkStart = DateTime.UtcNow;
            _blinkUntil = _blinkStart.AddSeconds(seconds);
        }

        private async Task PollAlertAsync(string url, string token, string entityId, Dictionary<string, string> cfg, CancellationToken ct)
        {
            using var doc = await GetJsonAsync($"{url}/api/states/{Uri.EscapeDataString(entityId)}", token, ct);
            if (doc == null) return;
            string? last = null;
            if (doc.RootElement.TryGetProperty("attributes", out var attrs) && attrs.TryGetProperty("last_triggered", out var lt) && lt.ValueKind == JsonValueKind.String)
                last = lt.GetString();

            if (_alertLastTriggered != null && last != null && last != _alertLastTriggered)
            {
                var secs = int.TryParse(Get(cfg, "Alert", "Dauer"), out var d) && d > 0 ? d : 4;
                StartBlink(secs);
            }
            if (last != null) _alertLastTriggered = last; // erster Abruf: nur merken, nicht blinken
        }

        private async Task PollStatesAsync(string url, string token, Dictionary<string, string> cfg, CancellationToken ct)
        {
            using var doc = await GetJsonAsync($"{url}/api/states", token, ct);
            if (doc == null)
            {
                _status.Value = "keine Verbindung";
                _nasProblem.Value = 1;
                _nasText.Value = "Problem";
                return;
            }

            var states = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var e in doc.RootElement.EnumerateArray())
            {
                if (e.TryGetProperty("entity_id", out var id) && e.TryGetProperty("state", out var st))
                    states[id.GetString() ?? ""] = st.GetString() ?? "";
            }

            var errors = 0;

            var tempId = Get(cfg, "Room", "Temperatur");
            if (tempId.Length > 0)
            {
                if (states.TryGetValue(tempId, out var t) && float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out var tv))
                    _temp.Value = tv;
                else errors++;
            }

            var windowId = Get(cfg, "Room", "Fenster");
            if (windowId.Length > 0)
            {
                states.TryGetValue(windowId, out var w);
                if (w is "on" or "open") { _window.Value = "offen"; _windowOpen.Value = 1; }
                else if (w is "off" or "closed") { _window.Value = "zu"; _windowOpen.Value = 0; }
                else { _window.Value = "-"; errors++; }
            }

            // NAS: jede Zeile "entity_id = erwarteter Zustand"; alles passt => ok
            var nasChecks = cfg.Where(kv => kv.Key.StartsWith("NAS.", StringComparison.OrdinalIgnoreCase)).ToList();
            if (nasChecks.Count > 0)
            {
                var problem = false;
                foreach (var kv in nasChecks)
                {
                    var entity = kv.Key[4..];
                    if (!states.TryGetValue(entity, out var actual) || !string.Equals(actual, kv.Value, StringComparison.OrdinalIgnoreCase))
                    {
                        problem = true;
                        break;
                    }
                }
                _nasProblem.Value = problem ? 1 : 0;
                _nasText.Value = problem ? "Problem" : "ok";
            }

            _status.Value = errors == 0 ? " " : "keine Verbindung";
        }

        private async Task<JsonDocument?> GetJsonAsync(string requestUrl, string token, CancellationToken ct)
        {
            try
            {
                using var req = new HttpRequestMessage(HttpMethod.Get, requestUrl);
                req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                using var resp = await _http.SendAsync(req, ct);
                if (!resp.IsSuccessStatusCode) return null;
                return JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested)
            {
                throw;
            }
            catch
            {
                return null;
            }
        }

        // Minimaler INI-Leser: [Abschnitt], Schluessel = Wert, Kommentare mit ; oder #
        private Dictionary<string, string> ReadConfig()
        {
            var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                if (!File.Exists(_configPath)) return result;
                var section = "";
                foreach (var raw in File.ReadAllLines(_configPath))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith(';') || line.StartsWith('#')) continue;
                    if (line.StartsWith('[') && line.EndsWith(']')) { section = line[1..^1].Trim(); continue; }
                    var eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    result[$"{section}.{line[..eq].Trim()}"] = line[(eq + 1)..].Trim();
                }
            }
            catch { }
            return result;
        }

        private static string Get(Dictionary<string, string> cfg, string section, string key) =>
            cfg.TryGetValue($"{section}.{key}", out var v) ? v : "";

        public override void Close() { _eq?.Dispose(); _likeBridge?.Dispose(); _http.Dispose(); }

        private void SetEq(float[] v)
        {
            int g = (int)_mGlow.Value;
            if (g < 1 || g > 9) g = 0;
            if (g != _eqGroup && _eqGroup != 0)
                for (int b = 0; b < Spectrum.Bands; b++) _eqS[_eqGroup, b].Value = 0;
            _eqGroup = g;
            if (g == 0) return;
            for (int b = 0; b < Spectrum.Bands; b++) _eqS[g, b].Value = v[b];
        }
    }
}
