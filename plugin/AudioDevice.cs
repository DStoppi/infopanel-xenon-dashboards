using System.Runtime.InteropServices;

namespace InfoPanel.HomeAssistant
{
    /// <summary>
    /// Liest den Namen des aktuellen Standard-Audioausgabegeraets (Windows Core Audio).
    /// Direkte vtable-Aufrufe statt [ComImport], weil InfoPanel Plugins in einem
    /// sammelbaren Ladekontext laedt, in dem COM-Interop-Typen nicht erlaubt sind.
    /// </summary>
    internal static unsafe class AudioDevice
    {
        private static readonly string[] GenericNames =
            ["Lautsprecher", "Kopfhörer", "Speakers", "Headphones", "Digitale Ausgabe", "Digital Output", "Headset"];

        private static Guid CLSID_MMDeviceEnumerator = new("BCDE0395-E52F-467C-8E3D-C4579291692E");
        private static Guid IID_IMMDeviceEnumerator = new("A95664D2-9614-4F35-A746-DE8DB63617E6");

        public static string LastError { get; private set; } = "";

        public static string GetDefaultOutputName()
        {
            IntPtr enumerator = IntPtr.Zero, device = IntPtr.Zero, store = IntPtr.Zero;
            try
            {
                CoInitializeEx(IntPtr.Zero, 0 /*COINIT_MULTITHREADED*/); // S_FALSE/RPC_E_CHANGED_MODE sind ok
                var hr = CoCreateInstance(ref CLSID_MMDeviceEnumerator, IntPtr.Zero, 1 /*CLSCTX_INPROC_SERVER*/, ref IID_IMMDeviceEnumerator, out enumerator);
                if (hr != 0) { LastError = $"CoCreateInstance 0x{hr:X8}"; return "-"; }

                // IMMDeviceEnumerator::GetDefaultAudioEndpoint (vtable 4)
                var getDefault = (delegate* unmanaged[Stdcall]<IntPtr, int, int, IntPtr*, int>)VTable(enumerator, 4);
                IntPtr dev;
                hr = getDefault(enumerator, 0 /*eRender*/, 1 /*eMultimedia*/, &dev);
                device = dev;
                if (hr != 0 || device == IntPtr.Zero) { LastError = $"GetDefault 0x{hr:X8}"; return "-"; }

                // IMMDevice::OpenPropertyStore (vtable 4)
                var openStore = (delegate* unmanaged[Stdcall]<IntPtr, int, IntPtr*, int>)VTable(device, 4);
                IntPtr st;
                hr = openStore(device, 0 /*STGM_READ*/, &st);
                store = st;
                if (hr != 0 || store == IntPtr.Zero) { LastError = $"OpenPropertyStore 0x{hr:X8}"; return "-"; }

                var desc = ReadString(store, new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), 2);
                var iface = ReadString(store, new Guid("b3f8fa53-0004-438e-9003-51a46e139bfc"), 6);
                var name = !string.IsNullOrWhiteSpace(desc) && !GenericNames.Contains(desc, StringComparer.OrdinalIgnoreCase)
                    ? desc
                    : (string.IsNullOrWhiteSpace(iface) ? desc : iface);
                LastError = "";
                return string.IsNullOrWhiteSpace(name) ? "-" : Shorten(name!);
            }
            catch (Exception ex)
            {
                LastError = ex.GetType().Name + ": " + ex.Message;
                return "-";
            }
            finally
            {
                Release(store);
                Release(device);
                Release(enumerator);
            }
        }

        // "Game-Headset XY" -> "Headset XY"; sehr lange Namen kuerzen
        private static string Shorten(string name)
        {
            name = name.Trim();
            foreach (var prefix in new[] { "Game-", "Chat-", "Game -", "Chat -" })
                if (name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) name = name[prefix.Length..].Trim();
            const int max = 18;
            return name.Length <= max ? name : name[..(max - 1)].TrimEnd() + "…";
        }

        private static string? ReadString(IntPtr store, Guid fmtid, int pid)
        {
            var key = new PropertyKey { fmtid = fmtid, pid = pid };
            var pv = new PropVariant();
            try
            {
                // IPropertyStore::GetValue (vtable 5)
                var getValue = (delegate* unmanaged[Stdcall]<IntPtr, PropertyKey*, PropVariant*, int>)VTable(store, 5);
                if (getValue(store, &key, &pv) != 0) return null;
                return pv.vt == 31 /*VT_LPWSTR*/ ? Marshal.PtrToStringUni(pv.pointerValue) : null;
            }
            finally { PropVariantClear(&pv); }
        }

        private static IntPtr VTable(IntPtr obj, int index) => (*(IntPtr**)obj)[index];

        private static void Release(IntPtr obj)
        {
            if (obj == IntPtr.Zero) return;
            var release = (delegate* unmanaged[Stdcall]<IntPtr, uint>)VTable(obj, 2);
            release(obj);
        }

        [DllImport("ole32.dll")]
        private static extern int CoInitializeEx(IntPtr reserved, int coInit);

        [DllImport("ole32.dll")]
        private static extern int CoCreateInstance(ref Guid clsid, IntPtr outer, int clsContext, ref Guid iid, out IntPtr obj);

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(PropVariant* pvar);

        [StructLayout(LayoutKind.Sequential)]
        private struct PropertyKey
        {
            public Guid fmtid;
            public int pid;
        }

        [StructLayout(LayoutKind.Explicit, Size = 24)]
        private struct PropVariant
        {
            [FieldOffset(0)] public ushort vt;
            [FieldOffset(8)] public IntPtr pointerValue;
        }
    }
}
