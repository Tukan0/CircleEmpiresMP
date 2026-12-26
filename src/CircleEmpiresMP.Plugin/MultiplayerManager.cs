using System;
using System.Diagnostics;
using CircleEmpiresMP.Protocol;
using UnityEngine;

namespace CircleEmpiresMP.Plugin
{
    public class MultiplayerManager : MonoBehaviour
    {
        public static MultiplayerManager Instance { get; private set; }

        public readonly SessionState Session = new SessionState();
        public readonly NetEntityRegistry Registry = new NetEntityRegistry();
        public TcpTransport Transport { get; private set; }
        public LanDiscovery Discovery { get; private set; }
        public LobbyUI LobbyUi { get; private set; }
        public StatusHud Hud { get; private set; }
        public HostWorldSync HostSync { get; private set; }
        public ClientWorldSync ClientSync { get; private set; }
        public HostCommandHandler CmdHandler { get; private set; }
        public NetStats Stats { get; private set; }
        public LiveVerifyHarness VerifyHarness { get; private set; }
        public CliConfig Config { get; private set; }

        private General _general;
        private float _pingTimer;
        private bool _autoStarted;
        private uint _nextClientCmdSeq;

        public General GeneralRef
        {
            get
            {
                if (_general == null)
                {
                    GameObject mgr = GameObject.Find("Manager");
                    if (mgr != null) _general = mgr.GetComponent<General>();
                }
                return _general;
            }
        }

        public void Init(CliConfig config)
        {
            Instance = this;
            Config = config ?? new CliConfig();
            Transport = new TcpTransport(msg => MpLog.Info(msg));
            Discovery = new LanDiscovery(msg => MpLog.Info(msg));
            LobbyUi = new LobbyUI(this);
            Hud = new StatusHud(this);
            HostSync = new HostWorldSync(this);
            ClientSync = new ClientWorldSync(this);
            CmdHandler = new HostCommandHandler(this);
            Stats = new NetStats(this);
            VerifyHarness = new LiveVerifyHarness(this);

            // Load persistent lobby settings from BepInEx config
            Session.Lobby.HostName = ModSettings.PlayerName;
            Session.Lobby.ClientName = ModSettings.PlayerName;
            Session.RoomName = ModSettings.RoomName;
            Session.HostPort = ModSettings.HostPort;
            Session.Lobby.GameModeId = Mathf.Clamp(ModSettings.LastGameModeId, 0, 2);
            Session.Lobby.MapSize = ModSettings.LastMapSize;
            Session.Lobby.Difficulty = ModSettings.LastDifficulty;
            Session.Lobby.AiCount = ModSettings.LastAiCount;
            Session.Lobby.AiDifficultyIndex = ModSettings.LastAiDifficultyIndex;
            Session.Lobby.HostRaceId = ModSettings.LastHostRaceId;
            Session.Lobby.ClientRaceId = ModSettings.LastClientRaceId;
            if (Enum.IsDefined(typeof(MpMode), (byte)ModSettings.LastMode))
            {
                Session.Lobby.Mode = (MpMode)ModSettings.LastMode;
            }

            if (Config.Seed > 0) Session.Lobby.Seed = Config.Seed;
            if (!string.IsNullOrEmpty(Config.AutoRole))
            {
                Session.Lobby.Mode = Config.Mode;
                Session.Lobby.MapSize = Config.MapSize;
                Session.Lobby.AiCount = Config.AiCount;
                if (Config.AutoRole == "host") Session.Lobby.HostRaceId = Config.RaceId;
                if (Config.AutoRole == "client") Session.Lobby.ClientRaceId = Config.RaceId;
            }
            VerifyHarness.Init(Config.VerifyScenario);

            MpLog.Info("MultiplayerManager initialized (Protocol v" + ProtocolConstants.ProtocolVersion + ").");
        }

        private void Update()
        {
            if (Transport == null) return;

            LobbyUi.Update();

            Transport.Poll(OnPeerConnected, OnPeerDisconnected, OnPacketReceived);

            if (Session.PeerConnected)
            {
                _pingTimer += Time.unscaledDeltaTime;
                if (_pingTimer >= 1.5f)
                {
                    _pingTimer = 0f;
                    Transport.Send(PacketType.Ping, new PingPongPacket { TimestampTicks = Stopwatch.GetTimestamp() }.ToBytes());
                }
            }

            if (Session.IsHostInMatch)
            {
                HostSync.Update(Time.unscaledDeltaTime);
                Stats.Update(Time.unscaledDeltaTime);
            }
            else if (Session.IsClientInMatch)
            {
                ClientSync.UpdateInterpolation(Time.unscaledDeltaTime);
                Stats.Update(Time.unscaledDeltaTime);
            }

            General g = GeneralRef;
            if (!_autoStarted && g != null && g.manageContent != null && g.manageContent.appInitializationDone > 0)
            {
                _autoStarted = true;
                if (Config.AutoRole == "host")
                {
                    MpLog.Info("[AUTO] Starting host on port " + Config.Port + " mode=" + Config.Mode);
                    StartHost(Config.Port);
                }
                else if (Config.AutoRole == "client")
                {
                    MpLog.Info("[AUTO] Starting client connecting to " + Config.Ip + ":" + Config.Port);
                    StartClient(Config.Ip, Config.Port, "AutoClient");
                }
            }

            VerifyHarness.Update(Time.unscaledDeltaTime);
        }

        private void OnGUI()
        {
            if (LobbyUi != null) LobbyUi.Draw();
            if (Hud != null) Hud.Draw();
        }

        public void StartHost(int port)
        {
            Session.DisconnectReason = "";
            Session.Role = MpRole.Host;
            Session.HostPort = port;
            Session.PeerConnected = false;
            Session.HandshakeComplete = false;
            Session.Lobby.ClientReady = false;
            Session.Lobby.HostName = ModSettings.SanitizeNick(Session.Lobby.HostName, ModSettings.PlayerName);
            Session.LobbyChat.Clear();
            Session.AddChatLine("[System] Pokój utworzony na porcie TCP " + port + ".");
            Session.StatusText = "Hosting :" + port;
            Transport.StartHost(port);

            if (ModSettings.BroadcastLan && string.IsNullOrEmpty(Config.AutoRole) && Discovery != null)
            {
                Discovery.StartHosting(BuildLanBeacon);
            }
        }

        private LanBeaconData BuildLanBeacon()
        {
            LobbyStatePacket l = Session.Lobby;
            string room = !string.IsNullOrEmpty(Session.RoomName) ? Session.RoomName : ("Pokój " + Session.DisplayHostName);
            return new LanBeaconData
            {
                ProtocolVersion = ProtocolConstants.ProtocolVersion,
                TcpPort = Session.HostPort,
                Mode = l.Mode,
                GameModeId = l.GameModeId,
                MapSize = l.MapSize,
                Difficulty = l.Difficulty,
                AiCount = l.AiCount,
                PlayerCount = (byte)(Session.PeerConnected ? 2 : 1),
                MaxPlayers = 2,
                InMatch = Session.IsInMatch,
                HostName = Session.DisplayHostName,
                RoomName = room
            };
        }

        public void StartClient(string ip, int port, string playerName)
        {
            string nick = ModSettings.SanitizeNick(playerName, ModSettings.PlayerName);
            if (string.IsNullOrEmpty(Config.AutoRole))
            {
                ModSettings.PlayerName = nick;
                ModSettings.JoinIp = ip;
                ModSettings.JoinPort = port;
            }
            if (Discovery != null) Discovery.Stop();
            Session.DisconnectReason = "";
            Session.Role = MpRole.Client;
            Session.PeerConnected = false;
            Session.HandshakeComplete = false;
            Session.Lobby.ClientName = nick;
            Session.Lobby.ClientReady = false;
            Session.LobbyChat.Clear();
            Session.StatusText = "Connecting " + ip + ":" + port;
            Transport.StartClient(ip, port);
        }

        public void Disconnect(string reason)
        {
            if (Discovery != null) Discovery.Stop();
            Transport.Stop();
            Session.Role = MpRole.None;
            Session.PeerConnected = false;
            Session.HandshakeComplete = false;
            Session.StatusText = "Idle";
            Session.DisconnectReason = reason ?? "";
            Session.LobbyChat.Clear();
            if (Session.IsInMatch)
            {
                MpLog.Warn("Disconnected during match: " + reason);
                Session.ResetMatchState();
                HostSync.Reset();
                ClientSync.Reset();
                CmdHandler.Reset();
                Stats.Reset();
            }
        }

        public void SendLobbyChat(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            string clean = text.Trim();
            if (clean.Length == 0) return;
            if (clean.Length > 140) clean = clean.Substring(0, 140);
            string sender = Session.IsHost ? Session.DisplayHostName : Session.DisplayClientName;
            string line = sender + ": " + clean;
            Session.AddChatLine(line);
            if (Session.PeerConnected && Session.HandshakeComplete)
            {
                Transport.Send(PacketType.Notice, new NoticePacket { Message = "[CHAT]" + line }.ToBytes());
            }
        }

        public void BroadcastLobbyState()
        {
            if (!Session.IsHost || !Session.PeerConnected) return;
            Transport.Send(PacketType.LobbyState, Session.Lobby.ToBytes());
        }

        public void SendClientLobbyUpdate()
        {
            if (!Session.IsClient || !Session.HandshakeComplete) return;
            Transport.Send(PacketType.ClientLobbyUpdate, new ClientLobbyUpdatePacket
            {
                ClientRaceId = Session.Lobby.ClientRaceId,
                ClientReady = Session.Lobby.ClientReady,
                ClientName = Session.Lobby.ClientName
            }.ToBytes());
        }

        public void SendClientCommand(ClientCommandPacket cmd)
        {
            if (!Session.IsClientInMatch || !Session.PeerConnected || cmd == null || Session.ClientEliminated) return;
            cmd.CmdSeq = ++_nextClientCmdSeq;
            Stats.RecordClientCommandSent(cmd.CmdSeq);
            Transport.Send(PacketType.ClientCommand, cmd.ToBytes());
        }

        public void SendMatchEnd(byte result, string message)
        {
            if (!Session.IsHostInMatch || Session.MatchEnded) return;
            Session.MatchEnded = true;
            MpLog.Info("[HOST] MatchEnd result=" + result + " msg=" + message);
            Transport.Send(PacketType.MatchEnd, new MatchEndPacket { Result = result, Message = message }.ToBytes());
        }

        public void SendClientSpectator(string message)
        {
            if (!Session.IsHostInMatch || Session.ClientEliminated) return;
            Session.ClientEliminated = true;
            MpLog.Info("[HOST] Client eliminated -> Spectator Mode: " + message);
            Transport.Send(PacketType.MatchEnd, new MatchEndPacket { Result = 2, Message = message ?? "" }.ToBytes());
            HostSync.ForceSendImmediate();
        }

        public void EnterHostSpectator(General g, string message)
        {
            if (!Session.IsHostInMatch || Session.HostEliminated) return;
            Session.HostEliminated = true;
            Session.SpectatorMessage = message ?? "";
            MpLog.Info("[HOST] Host eliminated -> Spectator Mode: " + message);
            RevealAllCirclesLocally(g);
            Transport.Send(PacketType.Notice, new NoticePacket { Message = "Host eliminated -> spectating." }.ToBytes());
        }

        public static void RevealAllCirclesLocally(General g)
        {
            if (g == null || g.circles == null) return;
            using (NetSyncGuard.Enter())
            {
                for (int i = 0; i < g.circles.Count; i++)
                {
                    Circle c = g.circles[i];
                    if (c == null) continue;
                    c.hasEverBeenDiscovered = 1;
                    if (c.isVisible == 0)
                    {
                        c.isVisible = 1;
                        c.ShowVisualsOfCirclesAndCircleThings();
                        if (c.circleBadge == null && g.manageUI != null)
                        {
                            c.circleBadge = g.manageUI.CreateCircleBadge(c);
                        }
                    }
                    if (c.things != null)
                    {
                        for (int j = 0; j < c.things.Count; j++)
                        {
                            Thing t = c.things[j];
                            if (t != null && t.hasBeenDestroyed == 0)
                            {
                                t.ShowVisual();
                            }
                        }
                    }
                }
                if (g.allThings != null)
                {
                    for (int i = 0; i < g.allThings.Count; i++)
                    {
                        Thing t = g.allThings[i];
                        if (t != null && t.hasBeenDestroyed == 0)
                        {
                            t.ShowVisual();
                        }
                    }
                }
            }
        }

        public void HostStartMatch()
        {
            General g = GeneralRef;
            if (!Session.IsHost || !Session.HandshakeComplete || g == null) return;

            LobbyStatePacket lobby = Session.Lobby;
            MpMode mode = lobby.Mode;
            int activePlayers = AllianceRules.GetActivePlayersCount(mode, lobby.AiCount);
            int clientPlayerId = AllianceRules.GetClientPlayerId(mode);

            int[] raceIds = new int[ProtocolConstants.PassivePlayersCount + activePlayers];
            raceIds[ProtocolConstants.HostPlayerId] = lobby.HostRaceId > 0 ? lobby.HostRaceId : 1;
            if (mode != MpMode.ArchonCoop && raceIds.Length > ProtocolConstants.SeparateClientPlayerId)
            {
                raceIds[ProtocolConstants.SeparateClientPlayerId] = lobby.ClientRaceId > 0 ? lobby.ClientRaceId : 2;
            }

            Session.CurrentMode = mode;
            Session.HostPlayerId = ProtocolConstants.HostPlayerId;
            Session.ClientPlayerId = clientPlayerId;
            Session.MatchPlayerRaceIds = raceIds;
            Session.MatchEnded = false;
            Session.ApplyingMatchStart = true;

            try
            {
                g.isNetworkGame = 0; // Bypass broken UNet lockstep!
                g.gameMode = g.manageContent.gameModes[Mathf.Clamp(lobby.GameModeId, 0, g.manageContent.gameModes.Count - 1)];
                g.mapSize = lobby.MapSize;
                g.difficulty = lobby.Difficulty;
                g.activePlayersNr = activePlayers;
                g.RefreshPlayersNr();
                g.activeAIDifficultyIndex = Mathf.Clamp(lobby.AiDifficultyIndex, 0, g.aiDifficultyLevelMultipliers.Count - 1);
                g.activeAIStrength = g.aiDifficultyLevelMultipliers[g.activeAIDifficultyIndex];
                g.victoryCondition = lobby.GameModeId == 0 ? 0 : 1;
                if (g.gameMode.id == 0 && g.selectedMonsterHuntType == null && g.manageContent.monsterHuntTypes.Count > 0)
                {
                    g.selectedMonsterHuntType = g.manageContent.monsterHuntTypes[0];
                }
                g.multiplayerSeed = lobby.Seed;
                g.seed = lobby.Seed;
                g.rnd = new RandomMT(lobby.Seed);
                g.playerScriptRnd = new RandomMT(lobby.Seed);
                g.selectedRace = g.manageContent.races[raceIds[ProtocolConstants.HostPlayerId]];
                g.noMoreIntro = 1;
                g.isInMainMenu = 0;
                g.gameStepsPerLockstep = 1;

                using (NetSyncGuard.Enter())
                {
                    g.StartGame(0);
                }

                Session.ApplyingMatchStart = false;
                Session.IsInMatch = true;
                CmdHandler.Reset();
                Stats.Reset();

                MatchStartSnapshotPacket snap = MatchSync.BuildStartSnapshot(this, g);
                HostSync.PrimeFromStartSnapshot(g, snap);
                BroadcastLobbyState();
                Transport.Send(PacketType.MatchStartSnapshot, snap.ToBytes());

                LobbyUi.SetVisible(false);
                Session.StatusText = "In match (" + AllianceRules.GetModeDisplayName(mode) + ")";
                MpLog.Info("[HOST] Match started: mode=" + mode
                    + " activePlayers=" + activePlayers
                    + " circles=" + g.circles.Count
                    + " initialThings=" + snap.InitialThings.Count
                    + " terrainHash=" + MatchSync.ComputeTerrainHash(g));
            }
            catch (Exception ex)
            {
                Session.ApplyingMatchStart = false;
                MpLog.Error("[HOST] Failed to start match: " + ex);
            }
        }

        private void ClientStartMatch(MatchStartSnapshotPacket snap)
        {
            General g = GeneralRef;
            if (!Session.IsClient || g == null || snap == null) return;

            Session.CurrentMode = snap.Mode;
            Session.HostPlayerId = ProtocolConstants.HostPlayerId;
            Session.ClientPlayerId = snap.ClientPlayerId;
            Session.MatchPlayerRaceIds = snap.PlayerRaceIds;
            Session.PendingStartSnapshot = snap;
            Session.MatchEnded = false;
            Session.ApplyingMatchStart = true;

            try
            {
                g.isNetworkGame = 0; // Bypass broken UNet lockstep!
                g.gameMode = g.manageContent.gameModes[Mathf.Clamp(snap.GameModeId, 0, g.manageContent.gameModes.Count - 1)];
                g.mapSize = snap.MapSize;
                g.difficulty = snap.Difficulty;
                g.activePlayersNr = snap.ActivePlayersNr;
                g.RefreshPlayersNr();
                g.activeAIDifficultyIndex = Mathf.Clamp(snap.AiDifficultyIndex, 0, g.aiDifficultyLevelMultipliers.Count - 1);
                g.activeAIStrength = g.aiDifficultyLevelMultipliers[g.activeAIDifficultyIndex];
                g.victoryCondition = snap.VictoryCondition;
                g.multiplayerSeed = snap.Seed;
                g.seed = snap.Seed;
                g.rnd = new RandomMT(snap.Seed);
                g.playerScriptRnd = new RandomMT(snap.Seed);
                int localRace = (snap.PlayerRaceIds != null && snap.ClientPlayerId < snap.PlayerRaceIds.Length) ? snap.PlayerRaceIds[snap.ClientPlayerId] : 1;
                if (localRace > 0 && localRace < g.manageContent.races.Count) g.selectedRace = g.manageContent.races[localRace];
                g.noMoreIntro = 1;
                g.isInMainMenu = 0;
                g.gameStepsPerLockstep = 1;

                using (NetSyncGuard.Enter())
                {
                    g.StartGame(0);
                }

                Session.ApplyingMatchStart = false;
                Session.IsInMatch = true;
                _nextClientCmdSeq = 0;
                ClientSync.Reset();
                Stats.Reset();

                LobbyUi.SetVisible(false);
                Session.StatusText = "In match (" + AllianceRules.GetModeDisplayName(snap.Mode) + ")";
                MpLog.Info("[CLIENT] Match started: mode=" + snap.Mode + " clientPlayer=P" + snap.ClientPlayerId);
            }
            catch (Exception ex)
            {
                Session.ApplyingMatchStart = false;
                Session.PendingStartSnapshot = null;
                MpLog.Error("[CLIENT] Failed to start match: " + ex);
            }
        }

        private void OnPeerConnected(string endpoint)
        {
            Session.PeerConnected = true;
            Session.DisconnectReason = "";
            MpLog.Info("Peer connected: " + endpoint);
            if (Session.IsClient)
            {
                Session.StatusText = "Handshaking...";
                Transport.Send(PacketType.Hello, new HelloPacket
                {
                    ProtocolVersion = ProtocolConstants.ProtocolVersion,
                    PlayerName = Session.Lobby.ClientName
                }.ToBytes());
            }
            else
            {
                Session.StatusText = "Peer connected (awaiting Hello)";
            }
        }

        private void OnPeerDisconnected(string reason)
        {
            Session.PeerConnected = false;
            Session.HandshakeComplete = false;
            Session.DisconnectReason = "Disconnected: " + reason;
            Session.StatusText = "Disconnected";
            MpLog.Warn("Peer disconnected: " + reason);
            if (Session.IsHost && !Session.IsInMatch)
            {
                Session.Lobby.ClientReady = false;
            }
        }

        private void OnPacketReceived(RawPacket pkt)
        {
            try
            {
                switch (pkt.Type)
                {
                    case PacketType.Hello:
                        if (Session.IsHost)
                        {
                            HelloPacket hello = HelloPacket.FromBytes(pkt.Payload);
                            bool ok = hello.ProtocolVersion == ProtocolConstants.ProtocolVersion;
                            Transport.Send(PacketType.HelloAck, new HelloAckPacket
                            {
                                Accepted = ok,
                                ProtocolVersion = ProtocolConstants.ProtocolVersion,
                                Message = ok ? "OK" : "Protocol version mismatch (host v" + ProtocolConstants.ProtocolVersion + ", client v" + hello.ProtocolVersion + ")"
                            }.ToBytes());
                            if (ok)
                            {
                                Session.HandshakeComplete = true;
                                Session.Lobby.ClientName = ModSettings.SanitizeNick(hello.PlayerName, "Client");
                                Session.StatusText = "Client connected";
                                MpLog.Info("Handshake OK with client '" + Session.Lobby.ClientName + "'");
                                Session.AddChatLine("[System] " + Session.Lobby.ClientName + " dołączył do pokoju.");
                                BroadcastLobbyState();
                            }
                            else
                            {
                                MpLog.Warn("Rejected client due to version mismatch: " + hello.ProtocolVersion);
                                Disconnect("Client version mismatch");
                            }
                        }
                        break;

                    case PacketType.HelloAck:
                        if (Session.IsClient)
                        {
                            HelloAckPacket ack = HelloAckPacket.FromBytes(pkt.Payload);
                            if (ack.Accepted)
                            {
                                Session.HandshakeComplete = true;
                                Session.StatusText = "Connected to Host";
                                MpLog.Info("Handshake ACK received (OK).");
                                SendClientLobbyUpdate();
                            }
                            else
                            {
                                Disconnect(ack.Message);
                            }
                        }
                        break;

                    case PacketType.LobbyState:
                        if (Session.IsClient)
                        {
                            LobbyStatePacket st = LobbyStatePacket.FromBytes(pkt.Payload);
                            int myRace = Session.Lobby.ClientRaceId;
                            bool myReady = Session.Lobby.ClientReady;
                            string myName = Session.Lobby.ClientName;
                            Session.Lobby = st;
                            if (st.Mode != MpMode.ArchonCoop)
                            {
                                Session.Lobby.ClientRaceId = myRace;
                            }
                            Session.Lobby.ClientReady = myReady;
                            Session.Lobby.ClientName = myName;
                        }
                        break;

                    case PacketType.ClientLobbyUpdate:
                        if (Session.IsHost)
                        {
                            ClientLobbyUpdatePacket upd = ClientLobbyUpdatePacket.FromBytes(pkt.Payload);
                            Session.Lobby.ClientRaceId = upd.ClientRaceId;
                            Session.Lobby.ClientReady = upd.ClientReady;
                            Session.Lobby.ClientName = ModSettings.SanitizeNick(upd.ClientName, "Client");
                            BroadcastLobbyState();
                        }
                        break;

                    case PacketType.MatchStartSnapshot:
                        if (Session.IsClient)
                        {
                            ClientStartMatch(MatchStartSnapshotPacket.FromBytes(pkt.Payload));
                        }
                        break;

                    case PacketType.WorldDeltaSnapshot:
                        if (Session.IsClientInMatch)
                        {
                            long t0 = Stopwatch.GetTimestamp();
                            WorldDeltaSnapshotPacket dp = WorldDeltaSnapshotPacket.FromBytes(pkt.Payload);
                            ClientSync.ApplyWorldDelta(dp);
                            float applyMs = (float)((Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency);
                            Stats.RecordClientSnapshotFrame(Time.unscaledTime, pkt.Payload != null ? pkt.Payload.Length : 0, applyMs, dp.LastProcessedCmdSeq);
                        }
                        break;

                    case PacketType.ClientCommand:
                        if (Session.IsHostInMatch)
                        {
                            CmdHandler.Handle(ClientCommandPacket.FromBytes(pkt.Payload));
                        }
                        break;

                    case PacketType.MatchEnd:
                        if (Session.IsClientInMatch)
                        {
                            MatchEndPacket end = MatchEndPacket.FromBytes(pkt.Payload);
                            General g = GeneralRef;
                            if (end.Result == 2)
                            {
                                Session.ClientEliminated = true;
                                Session.SpectatorMessage = end.Message ?? "";
                                MpLog.Info("[CLIENT] Entered Spectator Mode (no Fog of War): " + end.Message);
                                if (g != null)
                                {
                                    RevealAllCirclesLocally(g);
                                }
                            }
                            else
                            {
                                Session.MatchEnded = true;
                                MpLog.Info("[CLIENT] MatchEnd received: result=" + end.Result + " msg=" + end.Message);
                                if (g != null)
                                {
                                    using (NetSyncGuard.Enter())
                                    {
                                        if (end.Result == 0) RevealAllCirclesLocally(g);
                                        if (end.Result == 1) g.DeclareVictory();
                                        else g.LoseLevel();
                                    }
                                }
                            }
                        }
                        break;

                    case PacketType.Ping:
                        PingPongPacket ping = PingPongPacket.FromBytes(pkt.Payload);
                        Transport.Send(PacketType.Pong, ping.ToBytes());
                        break;

                    case PacketType.Pong:
                        PingPongPacket pong = PingPongPacket.FromBytes(pkt.Payload);
                        double elapsedMs = (Stopwatch.GetTimestamp() - pong.TimestampTicks) * 1000.0 / Stopwatch.Frequency;
                        Session.PingMs = Mathf.Clamp(Mathf.RoundToInt((float)elapsedMs), 0, 9999);
                        break;

                    case PacketType.Notice:
                        NoticePacket n = NoticePacket.FromBytes(pkt.Payload);
                        if (n.Message != null && n.Message.StartsWith("[CHAT]"))
                        {
                            Session.AddChatLine(n.Message.Substring(6));
                        }
                        else
                        {
                            MpLog.Info("[NOTICE] " + n.Message);
                        }
                        break;
                }
            }
            catch (Exception ex)
            {
                MpLog.Error("Error handling packet " + pkt.Type + ": " + ex);
            }
        }

        private void OnDestroy()
        {
            if (Discovery != null)
            {
                Discovery.Dispose();
                Discovery = null;
            }
            if (Transport != null)
            {
                Transport.Dispose();
                Transport = null;
            }
            MpLog.Shutdown();
        }
    }
}
