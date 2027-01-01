using System;
using System.Text;
using BepInEx.Configuration;
using CircleEmpiresMP.Protocol;

namespace CircleEmpiresMP.Plugin
{
    public static class ModSettings
    {
        private static ConfigEntry<string> _playerName;
        private static ConfigEntry<string> _roomName;
        private static ConfigEntry<int> _hostPort;
        private static ConfigEntry<string> _joinIp;
        private static ConfigEntry<int> _joinPort;
        private static ConfigEntry<bool> _broadcastLan;
        private static ConfigEntry<int> _lastMode;
        private static ConfigEntry<int> _lastGameModeId;
        private static ConfigEntry<int> _lastMapSize;
        private static ConfigEntry<int> _lastDifficulty;
        private static ConfigEntry<int> _lastAiCount;
        private static ConfigEntry<int> _lastAiDifficultyIndex;
        private static ConfigEntry<int> _lastHostRaceId;
        private static ConfigEntry<int> _lastClientRaceId;
        private static ConfigEntry<bool> _allowResourceUpgrades;

        public static void Init(ConfigFile cfg)
        {
            if (cfg == null) return;
            string defaultNick = SanitizeNick(Environment.UserName, "Player");

            _playerName = cfg.Bind("Profile", "PlayerName", defaultNick, "Saved multiplayer nickname (shown in lobby and in-game)");
            _roomName = cfg.Bind("Profile", "RoomName", "", "Default room name when hosting (empty = auto)");

            _hostPort = cfg.Bind("Network", "HostPort", ProtocolConstants.DefaultPort, "Default TCP port when hosting");
            _joinIp = cfg.Bind("Network", "JoinIp", "127.0.0.1", "Last direct-connect IP address");
            _joinPort = cfg.Bind("Network", "JoinPort", ProtocolConstants.DefaultPort, "Last direct-connect TCP port");
            _broadcastLan = cfg.Bind("Network", "BroadcastLan", true, "Broadcast hosted game on LAN/VPN (UDP 25566)");

            _lastMode = cfg.Bind("Lobby", "LastMode", (int)MpMode.ArchonCoop, "Last selected multiplayer mode");
            _lastGameModeId = cfg.Bind("Lobby", "LastGameModeId", 1, "Last selected map game mode");
            _lastMapSize = cfg.Bind("Lobby", "LastMapSize", 3, "Last selected map size");
            _lastDifficulty = cfg.Bind("Lobby", "LastDifficulty", 1600, "Last selected map difficulty");
            _lastAiCount = cfg.Bind("Lobby", "LastAiCount", 0, "Last selected AI player count");
            _lastAiDifficultyIndex = cfg.Bind("Lobby", "LastAiDifficultyIndex", 1, "Last selected AI difficulty index");
            _lastHostRaceId = cfg.Bind("Lobby", "LastHostRaceId", 1, "Last selected Host leader race ID");
            _lastClientRaceId = cfg.Bind("Lobby", "LastClientRaceId", 2, "Last selected Client leader race ID");
            _allowResourceUpgrades = cfg.Bind("Lobby", "AllowResourceUpgrades", true, "Allow upgrading mobile units using resources (hotkey U)");
        }

        public static string PlayerName
        {
            get { return _playerName != null ? SanitizeNick(_playerName.Value, "Player") : "Player"; }
            set { if (_playerName != null) _playerName.Value = SanitizeNick(value, "Player"); }
        }

        public static string RoomName
        {
            get { return _roomName != null ? (_roomName.Value ?? "") : ""; }
            set { if (_roomName != null) _roomName.Value = SanitizeRoomName(value); }
        }

        public static int HostPort
        {
            get { return _hostPort != null ? _hostPort.Value : ProtocolConstants.DefaultPort; }
            set { if (_hostPort != null && value > 0 && value <= 65535) _hostPort.Value = value; }
        }

        public static string JoinIp
        {
            get { return _joinIp != null && !string.IsNullOrEmpty(_joinIp.Value) ? _joinIp.Value : "127.0.0.1"; }
            set { if (_joinIp != null && !string.IsNullOrEmpty(value)) _joinIp.Value = value.Trim(); }
        }

        public static int JoinPort
        {
            get { return _joinPort != null ? _joinPort.Value : ProtocolConstants.DefaultPort; }
            set { if (_joinPort != null && value > 0 && value <= 65535) _joinPort.Value = value; }
        }

        public static bool BroadcastLan
        {
            get { return _broadcastLan == null || _broadcastLan.Value; }
            set { if (_broadcastLan != null) _broadcastLan.Value = value; }
        }

        public static int LastMode
        {
            get { return _lastMode != null ? _lastMode.Value : 0; }
            set { if (_lastMode != null) _lastMode.Value = value; }
        }

        public static int LastGameModeId
        {
            get { return _lastGameModeId != null ? _lastGameModeId.Value : 1; }
            set { if (_lastGameModeId != null) _lastGameModeId.Value = value; }
        }

        public static int LastMapSize
        {
            get { return _lastMapSize != null ? _lastMapSize.Value : 3; }
            set { if (_lastMapSize != null) _lastMapSize.Value = value; }
        }

        public static int LastDifficulty
        {
            get { return _lastDifficulty != null ? _lastDifficulty.Value : 1600; }
            set { if (_lastDifficulty != null) _lastDifficulty.Value = value; }
        }

        public static int LastAiCount
        {
            get { return _lastAiCount != null ? _lastAiCount.Value : 0; }
            set { if (_lastAiCount != null) _lastAiCount.Value = value; }
        }

        public static int LastAiDifficultyIndex
        {
            get { return _lastAiDifficultyIndex != null ? _lastAiDifficultyIndex.Value : 1; }
            set { if (_lastAiDifficultyIndex != null) _lastAiDifficultyIndex.Value = value; }
        }

        public static int LastHostRaceId
        {
            get { return _lastHostRaceId != null ? _lastHostRaceId.Value : 1; }
            set { if (_lastHostRaceId != null && value > 0) _lastHostRaceId.Value = value; }
        }

        public static int LastClientRaceId
        {
            get { return _lastClientRaceId != null ? _lastClientRaceId.Value : 2; }
            set { if (_lastClientRaceId != null && value > 0) _lastClientRaceId.Value = value; }
        }

        public static bool AllowResourceUpgrades
        {
            get { return _allowResourceUpgrades == null || _allowResourceUpgrades.Value; }
            set { if (_allowResourceUpgrades != null) _allowResourceUpgrades.Value = value; }
        }

        public static string SanitizeNick(string raw, string fallback)
        {
            if (string.IsNullOrEmpty(raw)) return fallback;
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < raw.Length && sb.Length < 20; i++)
            {
                char ch = raw[i];
                if (!char.IsControl(ch)) sb.Append(ch);
            }
            string clean = sb.ToString().Trim();
            return clean.Length > 0 ? clean : fallback;
        }

        public static string SanitizeRoomName(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < raw.Length && sb.Length < 32; i++)
            {
                char ch = raw[i];
                if (!char.IsControl(ch)) sb.Append(ch);
            }
            return sb.ToString().Trim();
        }
    }
}
