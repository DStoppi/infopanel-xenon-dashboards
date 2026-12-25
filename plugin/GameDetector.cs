using System.Runtime.InteropServices;
using System.Text;

namespace InfoPanel.HomeAssistant
{
    /// <summary>
    /// Erkennt, ob im Vordergrund ein Spiel laeuft: Das Programm muss in einem Spieleordner
    /// liegen (Steam, Epic, Xbox, ...) oder in der Spiele-Liste der config.ini stehen,
    /// und darf nicht auf der Ausnahmeliste stehen. Browser, Videoplayer usw. zaehlen nie.
    /// </summary>
    internal static class GameDetector
    {
        public static readonly string[] DefaultGameFolders =
        [
            @"\steamapps\common\", @"\Epic Games\", @"\XboxGames\", @"\Riot Games\", @"\EA Games\",
            @"\Ubisoft Game Launcher\games\", @"\GOG Galaxy\Games\", @"\Roberts Space Industries\",
            @"\Black Tree Gaming", @"\Rockstar Games\", @"\Battle.net\"
        ];

        public static readonly string[] DefaultExcluded =
        [
            "chrome", "msedge", "firefox", "opera", "brave", "vivaldi", "discord", "spotify", "explorer",
            "vlc", "mpc-hc64", "mpc-be64", "obs64", "claude", "infopanel", "steam", "steamwebhelper",
            "epicgameslauncher", "rsi launcher", "wgc", "applicationframehost", "searchhost", "shellexperiencehost"
        ];

        public static (bool isGame, string process) Check(IEnumerable<string> extraGames, IEnumerable<string> extraExcluded, IEnumerable<string> extraFolders)
        {
            var hwnd = GetForegroundWindow();
            if (hwnd == IntPtr.Zero) return (false, "");
            GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == 0 || pid == Environment.ProcessId) return (false, "");

            var path = GetProcessPath(pid);
            if (path.Length == 0) return (false, "");
            var name = Path.GetFileNameWithoutExtension(path);

            bool Match(IEnumerable<string> list) => list.Any(n => string.Equals(n.Trim().Replace(".exe", "", StringComparison.OrdinalIgnoreCase), name, StringComparison.OrdinalIgnoreCase));

            if (Match(DefaultExcluded) || Match(extraExcluded)) return (false, name);
            if (Match(extraGames)) return (true, name);
            var inGameFolder = DefaultGameFolders.Concat(extraFolders)
                .Any(f => f.Length > 0 && path.Contains(f, StringComparison.OrdinalIgnoreCase));
            return (inGameFolder, name);
        }

        private static string GetProcessPath(uint pid)
        {
            var h = OpenProcess(0x1000 /*PROCESS_QUERY_LIMITED_INFORMATION*/, false, pid);
            if (h == IntPtr.Zero) return "";
            try
            {
                var sb = new StringBuilder(1024);
                int size = sb.Capacity;
                return QueryFullProcessImageName(h, 0, sb, ref size) ? sb.ToString() : "";
            }
            finally { CloseHandle(h); }
        }

        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool QueryFullProcessImageName(IntPtr h, int flags, StringBuilder name, ref int size);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
    }
}
