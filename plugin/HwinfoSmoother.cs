using System.IO.MemoryMappedFiles;

namespace InfoPanel.HomeAssistant
{
    /// <summary>
    /// Liest einzelne Werte aus dem HWiNFO-Shared-Memory und glaettet sie
    /// (exponentieller gleitender Mittelwert), damit die Graphen weicher verlaufen.
    /// </summary>
    internal sealed class HwinfoSmoother
    {
        private readonly uint _sensorId, _instance, _entryId;
        private double? _smoothed;
        private DateTime _last = DateTime.MinValue;

        public HwinfoSmoother(uint sensorId, uint instance, uint entryId)
        {
            _sensorId = sensorId; _instance = instance; _entryId = entryId;
        }

        public static HwinfoSmoother? Parse(string spec)
        {
            var p = spec.Split(':', StringSplitOptions.TrimEntries);
            return p.Length == 3 && uint.TryParse(p[0], out var s) && uint.TryParse(p[1], out var i) && uint.TryParse(p[2], out var e)
                ? new HwinfoSmoother(s, i, e) : null;
        }

        /// <summary>Neuen Rohwert holen und geglaetteten Wert liefern (null, wenn nicht lesbar).</summary>
        public double? Update(double tauSeconds)
        {
            var raw = Read();
            if (raw == null) return _smoothed;
            var now = DateTime.UtcNow;
            if (_smoothed == null || tauSeconds <= 0)
            {
                _smoothed = raw;
            }
            else
            {
                var dt = Math.Clamp((now - _last).TotalSeconds, 0, 10);
                var alpha = 1 - Math.Exp(-dt / tauSeconds);
                _smoothed += alpha * (raw.Value - _smoothed.Value);
            }
            _last = now;
            return _smoothed;
        }

        private double? Read()
        {
            try
            {
                using var mmf = MemoryMappedFile.OpenExisting("Global\\HWiNFO_SENS_SM2", MemoryMappedFileRights.Read);
                using var v = mmf.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read);
                uint sensorOffset = v.ReadUInt32(20), sensorSize = v.ReadUInt32(24), sensorCount = v.ReadUInt32(28);
                uint readingOffset = v.ReadUInt32(32), readingSize = v.ReadUInt32(36), readingCount = v.ReadUInt32(40);

                int sensorIndex = -1;
                for (uint i = 0; i < sensorCount; i++)
                {
                    long o = sensorOffset + i * sensorSize;
                    if (v.ReadUInt32(o) == _sensorId && v.ReadUInt32(o + 4) == _instance) { sensorIndex = (int)i; break; }
                }
                if (sensorIndex < 0) return null;

                for (uint i = 0; i < readingCount; i++)
                {
                    long o = readingOffset + i * readingSize;
                    if (v.ReadUInt32(o + 4) == sensorIndex && v.ReadUInt32(o + 8) == _entryId)
                        return v.ReadDouble(o + 284);
                }
            }
            catch { }
            return null;
        }
    }
}
