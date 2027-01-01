namespace CircleEmpiresMP.Protocol
{
    public enum MpMode : byte
    {
        ArchonCoop = 0,
        SeparatePvP = 1,
        SeparateCoop = 2
    }

    public enum MpRole : byte
    {
        None = 0,
        Host = 1,
        Client = 2
    }

    public enum ClientCommandType : byte
    {
        Buy = 0,
        Move = 1,
        RightClickThing = 2,
        ActionButton = 3,
        TogglePause = 4,
        SendResources = 5,
        UpgradeUnits = 6
    }

    public static class ProtocolConstants
    {
        public const ushort ProtocolVersion = 6;
        public const int DefaultPort = 25565;
        public const int DiscoveryPort = 25566;
        public const int MaxPacketSize = 8 * 1024 * 1024;
        public const int HostPlayerId = 4;
        public const int SeparateClientPlayerId = 5;
        public const int MaxActivePlayers = 4;
        public const int MaxHumanPlayers = 4;
        public const int MaxClients = 3;
        public const int FirstActivePlayerId = 4;
        public const int PassivePlayersCount = 4;
        public const float SnapshotIntervalSeconds = 0.05f; // 20 Hz
    }
}
