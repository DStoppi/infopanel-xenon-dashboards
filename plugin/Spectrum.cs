using System.Runtime.InteropServices;

namespace InfoPanel.HomeAssistant
{
    /// <summary>
    /// Optischer Equalizer: liest per WASAPI-Loopback mit, was die Standard-Ausgabe abspielt,
    /// und zerlegt es per FFT in Baender (0..100). Direkte vtable-Aufrufe wie in AudioDevice,
    /// weil COM-Interop-Typen im sammelbaren Ladekontext von InfoPanel nicht erlaubt sind.
    /// Laeuft nur, solange Active = true (Musik sichtbar und kein Spiel).
    /// </summary>
    internal sealed unsafe class Spectrum : IDisposable
    {
        public const int Bands = 28;
        private const int N = 2048;

        private readonly float[] _ring = new float[N];
        private int _ringPos;
        private readonly double[] _level = new double[Bands];
        private readonly float[] _out = new float[Bands];
        private readonly Thread _thread;
        private volatile bool _stop;

        public volatile bool Active;
        public Action<float[]>? OnFrame;
        public string LastError { get; private set; } = "";

        /// <summary>Aktuelle Bandwerte 0..100 (Kopie).</summary>
        public float[] Values { get { lock (_out) return (float[])_out.Clone(); } }

        public Spectrum()
        {
            _thread = new Thread(Run) { IsBackground = true, Name = "InfoPanel-Equalizer", Priority = ThreadPriority.BelowNormal };
            _thread.Start();
        }

        public void Dispose() { _stop = true; }

        private void Run()
        {
            CoInitializeEx(IntPtr.Zero, 0);
            while (!_stop)
            {
                if (!Active) { Clear(); Thread.Sleep(200); continue; }
                try { Capture(); }
                catch (Exception ex) { LastError = ex.Message; }
                Clear();
                if (!_stop) Thread.Sleep(1000);
            }
        }

        private void Clear()
        {
            Array.Clear(_level); lock (_out) Array.Clear(_out);
            OnFrame?.Invoke(Values);
        }

        private static Guid CLSID_MMDeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
        private static Guid IID_IMMDeviceEnumerator = new("A95664D2-9614-4F35-A746-DE8DB63617E6");
        private static Guid IID_IAudioClient = new("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2");
        private static Guid IID_IAudioCaptureClient = new("C8ADBD64-E71E-48A0-A4DE-185C395CD317");

        /// <summary>Eine Aufnahmesitzung; kehrt zurueck bei Fehler, Geraetewechsel oder Active = false.</summary>
        private void Capture()
        {
            IntPtr en = IntPtr.Zero, dev = IntPtr.Zero, client = IntPtr.Zero, cap = IntPtr.Zero, fmt = IntPtr.Zero;
            try
            {
                Check(CoCreateInstance(ref CLSID_MMDeviceEnumerator, IntPtr.Zero, 1, ref IID_IMMDeviceEnumerator, out en), "Enumerator");
                dev = DefaultDevice(en);
                var devId = DeviceId(dev);

                IntPtr p;
                var iid = IID_IAudioClient;
                // IMMDevice::Activate (3)
                Check(((delegate* unmanaged[Stdcall]<IntPtr, Guid*, int, IntPtr, IntPtr*, int>)VT(dev, 3))(dev, &iid, 23, IntPtr.Zero, &p), "Activate");
                client = p;
                // IAudioClient::GetMixFormat (8)
                Check(((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)VT(client, 8))(client, &p), "MixFormat");
                fmt = p;
                var tag = *(ushort*)fmt; int ch = *(ushort*)(fmt + 2); int rate = *(int*)(fmt + 4); int bits = *(ushort*)(fmt + 14);
                bool isFloat = tag == 3 || (tag == 0xFFFE && *(ushort*)(fmt + 24) == 3);
                // IAudioClient::Initialize (3): shared, LOOPBACK, 100 ms
                Check(((delegate* unmanaged[Stdcall]<IntPtr, int, int, long, long, IntPtr, IntPtr, int>)VT(client, 3))(client, 0, 0x20000, 1_000_000, 0, fmt, IntPtr.Zero), "Initialize");
                var iidc = IID_IAudioCaptureClient;
                Check(((delegate* unmanaged[Stdcall]<IntPtr, Guid*, IntPtr*, int>)VT(client, 14))(client, &iidc, &p), "GetService");
                cap = p;
                Check(((delegate* unmanaged[Stdcall]<IntPtr, int>)VT(client, 10))(client), "Start");
                LastError = "";

                var getNext = (delegate* unmanaged[Stdcall]<IntPtr, uint*, int>)VT(cap, 5);
                var getBuf = (delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, uint*, uint*, ulong*, ulong*, int>)VT(cap, 3);
                var relBuf = (delegate* unmanaged[Stdcall]<IntPtr, uint, int>)VT(cap, 4);

                var edges = BandEdges(rate);
                var re = new double[N]; var im = new double[N];
                var window = new double[N];
                for (int i = 0; i < N; i++) window[i] = 0.5 - 0.5 * Math.Cos(2 * Math.PI * i / (N - 1));
                var lastCheck = Environment.TickCount64; var lastFrame = 0L;

                while (!_stop && Active)
                {
                    uint packet;
                    Check(getNext(cap, &packet), "NextPacket");
                    while (packet > 0)
                    {
                        IntPtr data; uint frames, flags; ulong a, b;
                        Check(getBuf(cap, &data, &frames, &flags, &a, &b), "GetBuffer");
                        bool silent = (flags & 2) != 0;
                        for (uint f = 0; f < frames; f++)
                        {
                            float s = 0;
                            if (!silent)
                            {
                                if (isFloat && bits == 32) { var fp = (float*)data + f * ch; s = ch > 1 ? (fp[0] + fp[1]) * 0.5f : fp[0]; }
                                else if (bits == 16) { var sp = (short*)data + f * ch; s = (ch > 1 ? (sp[0] + sp[1]) * 0.5f : sp[0]) / 32768f; }
                            }
                            _ring[_ringPos] = s; _ringPos = (_ringPos + 1) & (N - 1);
                        }
                        relBuf(cap, frames);
                        Check(getNext(cap, &packet), "NextPacket");
                    }

                    var now = Environment.TickCount64;
                    if (now - lastFrame >= 33) { lastFrame = now; Analyse(re, im, window, edges); }
                    if (now - lastCheck > 3000)
                    {
                        lastCheck = now;
                        IntPtr d2 = DefaultDevice(en); var id2 = DeviceId(d2); Release(d2);
                        if (id2 != devId) return; // Standard-Ausgabe gewechselt -> neu verbinden
                    }
                    Thread.Sleep(10);
                }
            }
            finally
            {
                if (client != IntPtr.Zero) ((delegate* unmanaged[Stdcall]<IntPtr, int>)VT(client, 11))(client);
                Release(cap); Release(client); Release(dev); Release(en);
                if (fmt != IntPtr.Zero) Marshal.FreeCoTaskMem(fmt);
            }
        }

        private void Analyse(double[] re, double[] im, double[] window, int[] edges)
        {
            int pos = _ringPos;
            for (int i = 0; i < N; i++) { re[i] = _ring[(pos + i) & (N - 1)] * window[i]; im[i] = 0; }
            Fft(re, im);
            for (int b = 0; b < Bands; b++)
            {
                double max = 0;
                for (int k = edges[b]; k < edges[b + 1]; k++) { var m = re[k] * re[k] + im[k] * im[k]; if (m > max) max = m; }
                var amp = Math.Sqrt(max) / (N / 4.0);           // Vollaussteuerung ~ 1
                amp *= 1 + b * 0.08;                             // Hoehen leicht anheben (Musik faellt nach oben ab)
                var db = 20 * Math.Log10(amp + 1e-9);
                var target = Math.Clamp((db + 54) / 50.0, 0, 1) * 100;   // -54 dB..-4 dB -> 0..100
                var cur = _level[b];
                _level[b] = target > cur ? cur + (target - cur) * 0.6 : Math.Max(target, cur - 4.5); // schnell hoch, weich runter
            }
            lock (_out) for (int b = 0; b < Bands; b++) _out[b] = (float)Math.Round(_level[b], 1);
            OnFrame?.Invoke(Values);
        }

        private static int[] BandEdges(int rate)
        {
            var e = new int[Bands + 1];
            double lo = 40, hi = Math.Min(16000, rate / 2.0 - 100);
            for (int b = 0; b <= Bands; b++)
            {
                var f = lo * Math.Pow(hi / lo, (double)b / Bands);
                e[b] = Math.Max(1, (int)Math.Round(f * N / rate));
                if (b > 0 && e[b] <= e[b - 1]) e[b] = e[b - 1] + 1;
            }
            return e;
        }

        private static void Fft(double[] re, double[] im)
        {
            int n = re.Length;
            for (int i = 1, j = 0; i < n; i++)
            {
                int bit = n >> 1;
                for (; (j & bit) != 0; bit >>= 1) j ^= bit;
                j ^= bit;
                if (i < j) { (re[i], re[j]) = (re[j], re[i]); (im[i], im[j]) = (im[j], im[i]); }
            }
            for (int len = 2; len <= n; len <<= 1)
            {
                double ang = -2 * Math.PI / len, wr = Math.Cos(ang), wi = Math.Sin(ang);
                for (int i = 0; i < n; i += len)
                {
                    double cr = 1, ci = 0;
                    for (int k = 0; k < len / 2; k++)
                    {
                        int u = i + k, v = i + k + len / 2;
                        double tr = re[v] * cr - im[v] * ci, ti = re[v] * ci + im[v] * cr;
                        re[v] = re[u] - tr; im[v] = im[u] - ti; re[u] += tr; im[u] += ti;
                        var ncr = cr * wr - ci * wi; ci = cr * wi + ci * wr; cr = ncr;
                    }
                }
            }
        }

        private static IntPtr DefaultDevice(IntPtr en)
        {
            IntPtr d;
            Check(((delegate* unmanaged[Stdcall]<IntPtr, int, int, IntPtr*, int>)VT(en, 4))(en, 0, 1, &d), "DefaultDevice");
            return d;
        }

        private static string DeviceId(IntPtr dev)
        {
            IntPtr s;
            if (((delegate* unmanaged[Stdcall]<IntPtr, IntPtr*, int>)VT(dev, 5))(dev, &s) != 0) return "";
            var id = Marshal.PtrToStringUni(s) ?? ""; Marshal.FreeCoTaskMem(s); return id;
        }

        private static void Check(int hr, string what) { if (hr < 0) throw new InvalidOperationException($"{what} 0x{hr:X8}"); }
        private static IntPtr VT(IntPtr obj, int i) => (*(IntPtr**)obj)[i];
        private static void Release(IntPtr obj) { if (obj != IntPtr.Zero) ((delegate* unmanaged[Stdcall]<IntPtr, uint>)VT(obj, 2))(obj); }

        [DllImport("ole32.dll")] private static extern int CoInitializeEx(IntPtr reserved, int coInit);
        [DllImport("ole32.dll")] private static extern int CoCreateInstance(ref Guid clsid, IntPtr outer, int ctx, ref Guid iid, out IntPtr obj);
    }
}
