using System;
using System.Collections.Generic;
using CircleEmpiresMP.Protocol;

namespace CircleEmpiresMP.Plugin
{
    public class MatchHumanSlot
    {
        public int PlayerId;
        public string Name = "";
        public int RaceId = 1;
        public int ActivePeerId = -1; // -1 means disconnected / open for reconnect
    }

    public class PeerSlotState
    {
        public int PeerId;
        public int PlayerId;
        public string Endpoint = "";
        public string Name = "Client";
        public int RaceId = 2;
        public bool Ready;
        public bool HandshakeComplete;
        public int PingMs;
        public bool Eliminated;
        public uint LastProcessedCmdSeq;
    }

    public class SessionState
    {
        public MpRole Role = MpRole.None;
        public int HostPort = ProtocolConstants.DefaultPort;
        public string RoomName = "";
        public readonly List<string> LobbyChat = new List<string>();
        public readonly Dictionary<int, PeerSlotState> Peers = new Dictionary<int, PeerSlotState>();
        public readonly List<MatchHumanSlot> MatchRoster = new List<MatchHumanSlot>();

        public string LastConnectedIp = "";
        public int LastConnectedPort = ProtocolConstants.DefaultPort;
        public bool CanReconnect;

        public int LocalPeerId;
        public bool PeerConnected;
        public bool HandshakeComplete;
        public bool IsInMatch;
        public bool ApplyingMatchStart;
        public bool MatchEnded;
        public byte LastMatchResult; // 0 = defeat, 1 = victory
        public string LastMatchEndMessage = "";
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
            MatchStarting = false,
            MaxPlayers = ProtocolConstants.MaxHumanPlayers,
            AllowResourceUpgrades = true
        };

        public MpMode CurrentMode = MpMode.ArchonCoop;
        public bool AllowResourceUpgrades = true;
        public int HostPlayerId = ProtocolConstants.HostPlayerId;
        public int ClientPlayerId = ProtocolConstants.HostPlayerId;
        public int HumanPlayersCount = 2;
        public string[] PlayerNames = new string[8];
        public bool[] PlayerEliminated = new bool[8];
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
        public bool IsLocalSpectator => IsPlayerEliminated(LocalPlayerId) || (IsHost && HostEliminated) || (IsClient && ClientEliminated);
        public string DisplayHostName => !string.IsNullOrEmpty(Lobby.HostName) ? Lobby.HostName : "Host";
        public string DisplayClientName => !string.IsNullOrEmpty(Lobby.ClientName) ? Lobby.ClientName : "Client";

        public int HandshakeClientsCount
        {
            get
            {
                int count = 0;
                foreach (PeerSlotState p in Peers.Values)
                {
                    if (p != null && p.HandshakeComplete) count++;
                }
                return count;
            }
        }

        public bool AllClientsReady
        {
            get
            {
                int count = 0;
                foreach (PeerSlotState p in Peers.Values)
                {
                    if (p == null || !p.HandshakeComplete) continue;
                    count++;
                    if (!p.Ready) return false;
                }
                return count > 0;
            }
        }

        public int ReadyClientsCount
        {
            get
            {
                int count = 0;
                foreach (PeerSlotState p in Peers.Values)
                {
                    if (p != null && p.HandshakeComplete && p.Ready) count++;
                }
                return count;
            }
        }

        public List<PeerSlotState> GetHandshakePeersSorted()
        {
            List<PeerSlotState> list = new List<PeerSlotState>();
            foreach (PeerSlotState p in Peers.Values)
            {
                if (p != null && p.HandshakeComplete) list.Add(p);
            }
            list.Sort((a, b) => a.PeerId.CompareTo(b.PeerId));
            return list;
        }

        public PeerSlotState FindPeerByPlayerId(int playerId)
        {
            foreach (PeerSlotState p in Peers.Values)
            {
                if (p != null && p.HandshakeComplete && p.PlayerId == playerId) return p;
            }
            return null;
        }

        public bool IsPlayerEliminated(int playerId)
        {
            return PlayerEliminated != null && playerId >= 0 && playerId < PlayerEliminated.Length && PlayerEliminated[playerId];
        }

        public void SetPlayerEliminated(int playerId, bool val)
        {
            if (PlayerEliminated == null || PlayerEliminated.Length < 8) PlayerEliminated = new bool[8];
            if (playerId >= 0 && playerId < PlayerEliminated.Length) PlayerEliminated[playerId] = val;
            if (playerId == ProtocolConstants.HostPlayerId) HostEliminated = val;
            foreach (PeerSlotState p in Peers.Values)
            {
                if (p != null && p.PlayerId == playerId) p.Eliminated = val;
            }
            if (IsClient && playerId == ClientPlayerId) ClientEliminated = val;
        }

        public string GetPlayerDisplayName(int playerId)
        {
            if (PlayerNames != null && playerId >= 0 && playerId < PlayerNames.Length && !string.IsNullOrEmpty(PlayerNames[playerId]))
            {
                return PlayerNames[playerId];
            }
            if (Lobby != null && Lobby.Players != null)
            {
                for (int i = 0; i < Lobby.Players.Count; i++)
                {
                    LobbyPlayerSlot slot = Lobby.Players[i];
                    if (slot != null && slot.PlayerId == playerId && !string.IsNullOrEmpty(slot.Name))
                    {
                        return slot.Name;
                    }
                }
            }
            if (playerId == ProtocolConstants.HostPlayerId) return DisplayHostName;
            if (playerId == ProtocolConstants.SeparateClientPlayerId) return DisplayClientName;
            return "P" + playerId;
        }

        public string GetArchonJoinedNames()
        {
            if (Lobby != null && Lobby.Players != null && Lobby.Players.Count > 0)
            {
                List<string> names = new List<string>();
                for (int i = 0; i < Lobby.Players.Count; i++)
                {
                    LobbyPlayerSlot slot = Lobby.Players[i];
                    if (slot != null && !string.IsNullOrEmpty(slot.Name)) names.Add(slot.Name);
                }
                if (names.Count == 1) return names[0];
                if (names.Count == 2) return names[0] + " & " + names[1];
                if (names.Count > 2) return string.Join(", ", names.ToArray());
            }
            if (PlayerNames != null && !string.IsNullOrEmpty(PlayerNames[ProtocolConstants.HostPlayerId]))
            {
                return PlayerNames[ProtocolConstants.HostPlayerId];
            }
            return DisplayHostName + " & " + DisplayClientName;
        }

        public void RebuildLobbyPlayersList()
        {
            List<LobbyPlayerSlot> list = new List<LobbyPlayerSlot>();
            list.Add(new LobbyPlayerSlot
            {
                PeerId = 0,
                PlayerId = ProtocolConstants.HostPlayerId,
                Name = DisplayHostName,
                RaceId = Lobby.HostRaceId,
                Ready = true,
                PingMs = 0,
                IsHost = true
            });

            List<PeerSlotState> clients = GetHandshakePeersSorted();
            for (int i = 0; i < clients.Count; i++)
            {
                PeerSlotState c = clients[i];
                int slotIdx = i + 1;
                c.PlayerId = AllianceRules.GetPlayerIdForSlot(Lobby.Mode, slotIdx);
                list.Add(new LobbyPlayerSlot
                {
                    PeerId = c.PeerId,
                    PlayerId = c.PlayerId,
                    Name = !string.IsNullOrEmpty(c.Name) ? c.Name : ("Client" + slotIdx),
                    RaceId = Lobby.Mode == MpMode.ArchonCoop ? Lobby.HostRaceId : c.RaceId,
                    Ready = c.Ready,
                    PingMs = c.PingMs,
                    IsHost = false
                });
            }

            Lobby.Players = list;
            Lobby.MaxPlayers = ProtocolConstants.MaxHumanPlayers;
            if (clients.Count > 0)
            {
                Lobby.ClientName = clients[0].Name;
                Lobby.ClientRaceId = clients[0].RaceId;
                Lobby.ClientReady = AllClientsReady;
            }
            else
            {
                Lobby.ClientName = "";
                Lobby.ClientReady = false;
            }

            int maxAi = AllianceRules.GetMaxAiCount(Lobby.Mode, list.Count);
            if (Lobby.AiCount > maxAi) Lobby.AiCount = maxAi;
        }

        public void AddChatLine(string line)
        {
            if (string.IsNullOrEmpty(line)) return;
            LobbyChat.Add(line);
            while (LobbyChat.Count > 30) LobbyChat.RemoveAt(0);
        }

        public int LocalPlayerId
        {
            get
            {
                if (Role == MpRole.Client) return ClientPlayerId;
                return HostPlayerId;
            }
        }

        public bool HasOpenReconnectSlot
        {
            get
            {
                if (!IsInMatch) return false;
                if (CurrentMode == MpMode.ArchonCoop) return HandshakeClientsCount < ProtocolConstants.MaxClients;
                for (int i = 0; i < MatchRoster.Count; i++)
                {
                    if (MatchRoster[i] != null && MatchRoster[i].ActivePeerId < 0) return true;
                }
                return false;
            }
        }

        public MatchHumanSlot FindDisconnectedSlotForReconnect(MpMode mode, string nick)
        {
            if (mode == MpMode.ArchonCoop)
            {
                if (HandshakeClientsCount >= ProtocolConstants.MaxClients) return null;
                for (int i = 0; i < MatchRoster.Count; i++)
                {
                    if (MatchRoster[i] != null && MatchRoster[i].ActivePeerId < 0) return MatchRoster[i];
                }
                MatchHumanSlot archonSlot = new MatchHumanSlot
                {
                    PlayerId = ProtocolConstants.HostPlayerId,
                    Name = nick ?? "Client",
                    RaceId = Lobby.HostRaceId,
                    ActivePeerId = -1
                };
                MatchRoster.Add(archonSlot);
                return archonSlot;
            }

            if (!string.IsNullOrEmpty(nick))
            {
                for (int i = 0; i < MatchRoster.Count; i++)
                {
                    MatchHumanSlot s = MatchRoster[i];
                    if (s != null && s.ActivePeerId < 0 && string.Equals(s.Name, nick, StringComparison.OrdinalIgnoreCase))
                    {
                        return s;
                    }
                }
            }
            for (int i = 0; i < MatchRoster.Count; i++)
            {
                MatchHumanSlot s = MatchRoster[i];
                if (s != null && s.ActivePeerId < 0) return s;
            }
            return null;
        }

        public void ResetMatchState()
        {
            IsInMatch = false;
            ApplyingMatchStart = false;
            MatchEnded = false;
            LastMatchResult = 0;
            LastMatchEndMessage = "";
            HostEliminated = false;
            ClientEliminated = false;
            PlayerEliminated = new bool[8];
            SpectatorMessage = "";
            PendingStartSnapshot = null;
            MatchPlayerRaceIds = new int[0];
            MatchRoster.Clear();
            if (Lobby != null)
            {
                Lobby.MatchStarting = false;
                Lobby.ClientReady = false;
            }
            foreach (PeerSlotState p in Peers.Values)
            {
                if (p != null)
                {
                    p.Eliminated = false;
                    p.LastProcessedCmdSeq = 0;
                    p.Ready = false;
                }
            }
        }
    }
}
