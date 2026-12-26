using CircleEmpiresMP.Protocol;

namespace CircleEmpiresMP.Plugin
{
    public class SessionState
    {
        public MpRole Role = MpRole.None;
        public bool PeerConnected;
        public bool HandshakeComplete;
        public bool IsInMatch;
        public bool ApplyingMatchStart;
        public bool MatchEnded;
        public string StatusText = "Idle";
        public string DisconnectReason = "";
        public int PingMs;

        public LobbyStatePacket Lobby = new LobbyStatePacket
        {
            Mode = MpMode.ArchonCoop,
            GameModeId = 1, // Full Conquest
            MapSize = 3,    // S (3x3 = 9 circles)
            Difficulty = 1600, // Normal
            AiCount = 0,
            AiDifficultyIndex = 1,
            Seed = 123456u,
            HostRaceId = 1, // Wolfam
            ClientRaceId = 2, // Wilberforce
            ClientReady = false,
            HostName = "Host",
            ClientName = "Client",
            MatchStarting = false
        };

        public MpMode CurrentMode = MpMode.ArchonCoop;
        public int HostPlayerId = ProtocolConstants.HostPlayerId;
        public int ClientPlayerId = ProtocolConstants.HostPlayerId;
        public bool HostEliminated;
        public bool ClientEliminated;
        public string SpectatorMessage = "";
        public int[] MatchPlayerRaceIds = new int[0];
        public MatchStartSnapshotPacket PendingStartSnapshot;

        public bool IsHost => Role == MpRole.Host;
        public bool IsClient => Role == MpRole.Client;
        public bool IsHostInMatch => Role == MpRole.Host && IsInMatch;
        public bool IsClientInMatch => Role == MpRole.Client && IsInMatch;
        public bool IsMultiplayerMatch => IsInMatch && (Role == MpRole.Host || Role == MpRole.Client);
        public bool IsLocalSpectator => (IsHost && HostEliminated) || (IsClient && ClientEliminated);

        public int LocalPlayerId
        {
            get
            {
                if (Role == MpRole.Client) return ClientPlayerId;
                return HostPlayerId;
            }
        }

        public void ResetMatchState()
        {
            IsInMatch = false;
            ApplyingMatchStart = false;
            MatchEnded = false;
            HostEliminated = false;
            ClientEliminated = false;
            SpectatorMessage = "";
            PendingStartSnapshot = null;
            MatchPlayerRaceIds = new int[0];
        }
    }
}
