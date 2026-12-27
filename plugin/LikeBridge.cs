using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;

namespace InfoPanel.HomeAssistant
{
    /// <summary>
    /// Like/Dislike fuer YouTube, YouTube Music und Apple Music im Browser.
    /// - Die Chrome-Erweiterung "InfoPanel Like Bridge" meldet jede Sekunde an http://127.0.0.1:PORT/status,
    ///   was im spielenden Tab laeuft und ob es geliked/disliked ist, und bekommt ggf. einen Befehl zurueck.
    /// - Ein Low-Level-Maushook erkennt Tippen/Klicken auf die Daumen-Symbole auf dem Xeneon-Display.
    /// Nur lokal (127.0.0.1), keine Daten nach aussen.
    /// </summary>
    internal sealed class LikeBridge : IDisposable
    {
        public sealed class Area { public int X, Y, W, H; public bool Hit(int x, int y) => x >= X && x < X + W && y >= Y && y < Y + H; }

        private readonly object _lock = new();
        private readonly TcpListener _listener;
        private readonly CancellationTokenSource _cts = new();
        private Thread? _hookThread;
        private uint _hookThreadId;
        private IntPtr _hook;
        private LowLevelProc? _proc; // Referenz halten, sonst raeumt der GC den Callback weg

        // Zustand aus der Erweiterung
        private DateTime _lastStatus = DateTime.MinValue;
        private string _state = "none";      // like | dislike | none
        private bool _canDislike;
        private bool _playing;
        private string _site = "";
        // Befehl an die Erweiterung
        private string? _cmd; private int _cmdId; private DateTime _cmdTime;
        // Sofortanzeige nach dem Tippen
        private string? _optimistic; private DateTime _optimisticUntil;

        public Area LikeArea { get; set; } = new() { X = 1406, Y = 468, W = 68, H = 52 };
        public Area DislikeArea { get; set; } = new() { X = 1086, Y = 468, W = 68, H = 52 };
        public int PanelWidth { get; set; } = 2560;
        public int PanelHeight { get; set; } = 720;
        public bool Enabled { get; set; } = true; // false waehrend eines Spiels / ohne Wiedergabe
        // Mediensteuerung unter dem Fortschrittsbalken
        public Area PrevArea { get; set; } = new() { X = 1166, Y = 468, W = 68, H = 52 };
        public Area ToggleArea { get; set; } = new() { X = 1246, Y = 468, W = 68, H = 52 };
        public Area NextArea { get; set; } = new() { X = 1326, Y = 468, W = 68, H = 52 };
        public bool MediaEnabled { get; set; }
        public Action<string>? OnMedia { get; set; }
        /// <summary>Titel der angezeigten Windows-Mediensitzung: nur der passende Tab darf den Status melden.</summary>
        public string CurrentTitle { get; set; } = "";

        public LikeBridge(int port)
        {
            _listener = new TcpListener(IPAddress.Loopback, port);
            _listener.Start();
            _ = Task.Run(() => AcceptLoop(_cts.Token));
            _hookThread = new Thread(HookLoop) { IsBackground = true, Name = "InfoPanel Like Hook" };
            _hookThread.Start();
        }

        /// <summary>0 = ausgeblendet, 1 = sichtbar (nicht aktiv), 2 = aktiv (ausgefuellt)</summary>
        public (int like, int dislike) GetStates()
        {
            lock (_lock)
            {
                var now = DateTime.UtcNow;
                bool fresh = (now - _lastStatus).TotalSeconds < 3;
                if (!fresh || !Enabled) return (0, 0);
                var st = (_optimistic != null && now < _optimisticUntil) ? _optimistic : _state;
                int like = st == "like" ? 2 : 1;
                int dislike = !_canDislike ? 0 : st == "dislike" ? 2 : 1;
                return (like, dislike);
            }
        }

        /// <summary>Seite des passenden Browser-Tabs (APPLE MUSIC, YOUTUBE, YOUTUBE MUSIC) oder null, wenn unbekannt.</summary>
        public string? SiteName()
        {
            lock (_lock)
            {
                if ((DateTime.UtcNow - _lastStatus).TotalSeconds >= 3) return null;
                return _site switch { "applemusic" => "APPLE MUSIC", "youtube" => "YOUTUBE", "ytmusic" => "YOUTUBE MUSIC", _ => null };
            }
        }

        private void Request(string cmd)
        {
            lock (_lock)
            {
                var now = DateTime.UtcNow;
                if ((now - _lastStatus).TotalSeconds >= 3 || !Enabled) return;
                if (cmd == "dislike" && !_canDislike) return;
                // Zweites Tippen nimmt nichts zurueck: ist es schon aktiv, passiert nichts
                if (_state == cmd) return;
                _cmd = cmd; _cmdId++; _cmdTime = now;
                _optimistic = cmd; _optimisticUntil = now.AddSeconds(4);
            }
        }

        // ---------------- HTTP (nur 127.0.0.1) ----------------
        private async Task AcceptLoop(CancellationToken ct)
        {
            while (!ct.IsCancellationRequested)
            {
                TcpClient c;
                try { c = await _listener.AcceptTcpClientAsync(ct); } catch { break; }
                _ = Task.Run(() => Handle(c));
            }
        }

        private void Handle(TcpClient client)
        {
            try
            {
                using (client)
                {
                    client.ReceiveTimeout = 2000; client.SendTimeout = 2000;
                    var s = client.GetStream();
                    var buf = new byte[16384]; int len = 0, headerEnd = -1;
                    while (len < buf.Length)
                    {
                        int n = s.Read(buf, len, buf.Length - len); if (n <= 0) break; len += n;
                        headerEnd = IndexOf(buf, len, "\r\n\r\n"u8); if (headerEnd >= 0) break;
                    }
                    if (headerEnd < 0) return;
                    var head = Encoding.ASCII.GetString(buf, 0, headerEnd);
                    int contentLength = 0;
                    foreach (var line in head.Split("\r\n"))
                        if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase)) int.TryParse(line[15..].Trim(), out contentLength);
                    int bodyStart = headerEnd + 4;
                    contentLength = Math.Min(contentLength, buf.Length - bodyStart);
                    while (len < bodyStart + contentLength) { int n = s.Read(buf, len, bodyStart + contentLength - len); if (n <= 0) break; len += n; }
                    string reply = "{}";
                    if (head.StartsWith("POST /status", StringComparison.Ordinal) && contentLength > 0)
                        reply = OnStatus(Encoding.UTF8.GetString(buf, bodyStart, contentLength));
                    var body = Encoding.UTF8.GetBytes(reply);
                    var resp = "HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nAccess-Control-Allow-Origin: *\r\nAccess-Control-Allow-Headers: content-type\r\n" +
                               $"Content-Length: {body.Length}\r\nConnection: close\r\n\r\n";
                    s.Write(Encoding.ASCII.GetBytes(resp)); s.Write(body);
                }
            }
            catch { }
        }

        private string OnStatus(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json);
                var r = doc.RootElement;
                bool playing = r.TryGetProperty("playing", out var p) && p.ValueKind == JsonValueKind.True;
                var title = r.TryGetProperty("title", out var ti) ? ti.GetString() ?? "" : "";
                // Pausierte Tabs nur, wenn ihr Titel zur angezeigten Wiedergabe passt
                if (!playing && !TitleMatches(title, CurrentTitle)) return "{}";
                lock (_lock)
                {
                    _playing = playing;
                    _site = r.TryGetProperty("site", out var si) ? si.GetString() ?? "" : "";
                    _state = r.TryGetProperty("state", out var st) ? st.GetString() ?? "none" : "none";
                    _canDislike = r.TryGetProperty("canDislike", out var cd) && cd.ValueKind == JsonValueKind.True;
                    _lastStatus = DateTime.UtcNow;
                    int done = r.TryGetProperty("done", out var d) && d.TryGetInt32(out var di) ? di : 0;
                    if (_cmd != null && (done == _cmdId || (DateTime.UtcNow - _cmdTime).TotalSeconds > 5)) _cmd = null;
                    if (_optimistic != null && _state == _optimistic) _optimisticUntil = DateTime.UtcNow.AddSeconds(1);
                    return _cmd != null ? JsonSerializer.Serialize(new { cmd = _cmd, id = _cmdId }) : "{}";
                }
            }
            catch { return "{}"; }
        }

        private static string Norm(string s) => new string((s ?? "").ToLowerInvariant().Where(char.IsLetterOrDigit).ToArray());
        private static bool TitleMatches(string tabTitle, string mediaTitle)
        {
            var a = Norm(tabTitle); var b = Norm(mediaTitle);
            return a.Length >= 2 && b.Length >= 2 && (a.Contains(b) || b.Contains(a));
        }

        private static int IndexOf(byte[] b, int len, ReadOnlySpan<byte> pat)
        {
            for (int i = 0; i + pat.Length <= len; i++) if (b.AsSpan(i, pat.Length).SequenceEqual(pat)) return i;
            return -1;
        }

        // ---------------- Tippen/Klicken auf dem Xeneon ----------------
        private delegate IntPtr LowLevelProc(int nCode, IntPtr wParam, IntPtr lParam);
        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] private struct MSLLHOOKSTRUCT { public POINT pt; public uint mouseData, flags, time; public IntPtr extra; }
        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int L, T, R, B; }
        [StructLayout(LayoutKind.Sequential)] private struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }
        [StructLayout(LayoutKind.Sequential)] private struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public POINT pt; }
        private delegate bool MonitorEnumProc(IntPtr hMon, IntPtr hdc, ref RECT r, IntPtr data);

        [DllImport("user32.dll")] private static extern IntPtr SetWindowsHookExW(int id, LowLevelProc fn, IntPtr hMod, uint thread);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] private static extern int GetMessageW(out MSG m, IntPtr h, uint min, uint max);
        [DllImport("user32.dll")] private static extern bool PostThreadMessageW(uint thread, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc fn, IntPtr data);
        [DllImport("user32.dll")] private static extern bool GetMonitorInfoW(IntPtr hMon, ref MONITORINFO mi);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandleW(string? name);

        private RECT _panel; private DateTime _panelChecked = DateTime.MinValue;

        private void HookLoop()
        {
            _hookThreadId = GetCurrentThreadId();
            _proc = HookProc;
            _hook = SetWindowsHookExW(14 /* WH_MOUSE_LL */, _proc, GetModuleHandleW(null), 0);
            while (GetMessageW(out _, IntPtr.Zero, 0, 0) > 0) { }
            if (_hook != IntPtr.Zero) UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }

        private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
        {
            try
            {
                if (nCode >= 0 && wParam == 0x0201 /* WM_LBUTTONDOWN */)
                {
                    var m = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
                    var p = FindPanel();
                    int x = m.pt.X - p.L, y = m.pt.Y - p.T;
                    if (p.R > p.L && x >= 0 && y >= 0 && x < p.R - p.L && y < p.B - p.T)
                    {
                        if (LikeArea.Hit(x, y)) Request("like");
                        else if (DislikeArea.Hit(x, y)) Request("dislike");
                        else if (MediaEnabled && OnMedia is { } cb)
                        {
                            string? mc = PrevArea.Hit(x, y) ? "prev" : ToggleArea.Hit(x, y) ? "toggle" : NextArea.Hit(x, y) ? "next" : null;
                            if (mc != null) Task.Run(() => cb(mc)); // Hook nicht blockieren
                        }
                    }
                }
            }
            catch { }
            return CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        /// <summary>Bildschirm mit der Panel-Aufloesung (Xeneon Edge 2560x720) suchen, alle 30 s neu.</summary>
        private RECT FindPanel()
        {
            if ((DateTime.UtcNow - _panelChecked).TotalSeconds < 30) return _panel;
            _panelChecked = DateTime.UtcNow;
            RECT found = default;
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr h, IntPtr dc, ref RECT r, IntPtr d) =>
            {
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (GetMonitorInfoW(h, ref mi) && mi.rcMonitor.R - mi.rcMonitor.L == PanelWidth && mi.rcMonitor.B - mi.rcMonitor.T == PanelHeight)
                    found = mi.rcMonitor;
                return true;
            }, IntPtr.Zero);
            _panel = found;
            return found;
        }

        public void Dispose()
        {
            _cts.Cancel();
            try { _listener.Stop(); } catch { }
            if (_hookThreadId != 0) PostThreadMessageW(_hookThreadId, 0x0012 /* WM_QUIT */, IntPtr.Zero, IntPtr.Zero);
            _hookThread?.Join(1000);
        }
    }
}
