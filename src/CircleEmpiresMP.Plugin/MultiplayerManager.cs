using System;
using System.Collections.Generic;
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
        public UiInputBlocker InputBlocker { get; private set; }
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
        private float _lastLobbyPingBroadcast;
        private float _aerialVisionTimer;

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
            InputBlocker = gameObject.AddComponent<UiInputBlocker>();
            InputBlocker.Init(this);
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
            Session.Lobby.AllowResourceUpgrades = ModSettings.AllowResourceUpgrades;
            Session.AllowResourceUpgrades = ModSettings.AllowResourceUpgrades;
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
                if (Config.AutoRole == "host")
                {
                    Session.Lobby.HostRaceId = Config.RaceId;
                    if (!string.IsNullOrEmpty(Config.Nick)) Session.Lobby.HostName = ModSettings.SanitizeNick(Config.Nick, "Host");
                }
                if (Config.AutoRole == "client")
                {
                    Session.Lobby.ClientRaceId = Config.RaceId;
                    if (!string.IsNullOrEmpty(Config.Nick)) Session.Lobby.ClientName = ModSettings.SanitizeNick(Config.Nick, "AutoClient");
                }
            }
            Session.RebuildLobbyPlayersList();
            VerifyHarness.Init(Config.VerifyScenario);

            MpLog.Info("MultiplayerManager initialized (Protocol v" + ProtocolConstants.ProtocolVersion + ").");
        }

        private void Update()
        {
            if (Transport == null) return;

            LobbyUi.Update();
            if (InputBlocker != null) InputBlocker.SyncState();

            Transport.Poll(OnPeerConnected, OnPeerDisconnected, OnPacketReceived);

            if (Session.PeerConnected)
            {
                _pingTimer += Time.unscaledDeltaTime;
                if (_pingTimer >= 1.5f)
                {
                    _pingTimer = 0f;
                    byte[] pingBytes = new PingPongPacket { TimestampTicks = Stopwatch.GetTimestamp() }.ToBytes();
                    if (Session.IsHost)
                    {
                        Transport.Broadcast(PacketType.Ping, pingBytes);
                    }
                    else if (Session.IsClient)
                    {
                        Transport.SendTo(0, PacketType.Ping, pingBytes);
                    }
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
            // Keep all flying Toucan birds visibly elevated above shadow & flapping smoothly every frame
            if (g != null && g.isInMainMenu == 0)
            {
                FlyingToucanSystem.UpdateAllAirborneVisuals(g);
            }
            // Periodically apply flying Toucan aerial Fog-of-War vision (Singleplayer + Host/Archon)
            if (g != null && g.isInMainMenu == 0 && g.levelIsFinished == 0 && !Session.IsClientInMatch)
            {
                _aerialVisionTimer += Time.unscaledDeltaTime;
                if (_aerialVisionTimer >= 0.20f)
                {
                    _aerialVisionTimer = 0f;
                    FlyingToucanSystem.UpdateLocalAerialVision(g);
                }
            }
            // Hotkey U / Shift+U: upgrade selected mobile unit(s) for resources (works in MP and Singleplayer)
            if (g != null && g.isInMainMenu == 0 && g.levelIsFinished == 0
                && (LobbyUi == null || !LobbyUi.IsVisible)
                && !LobbyUI.IsAnyTextFieldFocused()
                && Input.GetKeyDown(KeyCode.U)
                && UnitUpgradeSystem.IsEnabledForCurrentGame())
            {
                bool upgradeAll = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
                RequestUpgradeSelectedUnits(upgradeAll);
            }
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
                    string nick = !string.IsNullOrEmpty(Config.Nick) ? Config.Nick : "AutoClient";
                    MpLog.Info("[AUTO] Starting client '" + nick + "' connecting to " + Config.Ip + ":" + Config.Port);
                    StartClient(Config.Ip, Config.Port, nick);
                }
            }

            VerifyHarness.Update(Time.unscaledDeltaTime);
        }

        private void OnGUI()
        {
            if (LobbyUi != null) LobbyUi.Draw();
            if (Hud != null) Hud.Draw();
            if (InputBlocker != null) InputBlocker.SyncState();
        }

        public void StartHost(int port)
        {
            Session.DisconnectReason = "";
            Session.Role = MpRole.Host;
            Session.LocalPeerId = 0;
            Session.HostPort = port;
            Session.Peers.Clear();
            Session.PeerConnected = false;
            Session.HandshakeComplete = false;
            Session.Lobby.ClientReady = false;
            Session.Lobby.HostName = ModSettings.SanitizeNick(Session.Lobby.HostName, ModSettings.PlayerName);
            Session.LobbyChat.Clear();
            Session.AddChatLine("[System] Pokój utworzony na porcie TCP " + port + " (maks. " + ProtocolConstants.MaxHumanPlayers + " graczy).");
            Session.StatusText = "Hosting :" + port + " (1/" + ProtocolConstants.MaxHumanPlayers + ")";
            Session.RebuildLobbyPlayersList();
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
            int maxPlayers = Session.IsInMatch
                ? (Session.CurrentMode == MpMode.ArchonCoop ? ProtocolConstants.MaxHumanPlayers : Session.HumanPlayersCount)
                : ProtocolConstants.MaxHumanPlayers;
            return new LanBeaconData
            {
                ProtocolVersion = ProtocolConstants.ProtocolVersion,
                TcpPort = Session.HostPort,
                Mode = Session.IsInMatch ? Session.CurrentMode : l.Mode,
                GameModeId = l.GameModeId,
                MapSize = l.MapSize,
                Difficulty = l.Difficulty,
                AiCount = l.AiCount,
                PlayerCount = (byte)Mathf.Min(maxPlayers, 1 + Session.HandshakeClientsCount),
                MaxPlayers = (byte)maxPlayers,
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
            Session.LastConnectedIp = ip;
            Session.LastConnectedPort = port;
            Session.CanReconnect = false;
            Session.Role = MpRole.Client;
            Session.LocalPeerId = 0;
            Session.Peers.Clear();
            Session.PeerConnected = false;
            Session.HandshakeComplete = false;
            Session.Lobby.ClientName = nick;
            Session.Lobby.ClientReady = false;
            Session.LobbyChat.Clear();
            Session.StatusText = "Connecting " + ip + ":" + port;
            Transport.StartClient(ip, port);
        }

        public void ReconnectClient()
        {
            if (string.IsNullOrEmpty(Session.LastConnectedIp)) return;
            string nick = !string.IsNullOrEmpty(Config.Nick) ? Config.Nick : (!string.IsNullOrEmpty(Session.Lobby.ClientName) ? Session.Lobby.ClientName : ModSettings.PlayerName);
            StartClient(Session.LastConnectedIp, Session.LastConnectedPort > 0 ? Session.LastConnectedPort : ProtocolConstants.DefaultPort, nick);
        }

        public void Disconnect(string reason, bool preserveReconnect = false)
        {
            bool keepReconnect = preserveReconnect && Session.IsClient && !string.IsNullOrEmpty(Session.LastConnectedIp);
            if (Session.IsHost && Session.IsInMatch && Transport != null && Session.HandshakeClientsCount > 0)
            {
                try
                {
                    Transport.Broadcast(PacketType.Notice, new NoticePacket { Message = "[HOST_LEFT]Host zakończył mecz." }.ToBytes());
                    System.Threading.Thread.Sleep(40);
                }
                catch { }
            }
            if (Discovery != null) Discovery.Stop();
            Transport.Stop();
            Session.Role = MpRole.None;
            Session.LocalPeerId = 0;
            Session.Peers.Clear();
            Session.PeerConnected = false;
            Session.HandshakeComplete = false;
            Session.CanReconnect = keepReconnect;
            Session.StatusText = "Idle";
            Session.DisconnectReason = reason ?? "";
            Session.LobbyChat.Clear();
            if (Session.IsInMatch || Session.MatchEnded)
            {
                MpLog.Warn("Disconnected from match: " + reason);
                Session.ResetMatchState();
                HostSync.Reset();
                ClientSync.Reset();
                CmdHandler.Reset();
                Stats.Reset();
            }
        }

        public void FinishMatchToPostGame(byte result, string message)
        {
            Session.MatchEnded = true;
            Session.IsInMatch = false;
            Session.LastMatchResult = result;
            Session.LastMatchEndMessage = message ?? "";
            Session.CanReconnect = false;
            Session.Lobby.MatchStarting = false;
            Session.Lobby.ClientReady = false;
            Session.MatchRoster.Clear();
            foreach (PeerSlotState p in Session.Peers.Values)
            {
                if (p != null) p.Ready = false;
            }
            HostSync.Reset();
            ClientSync.Reset();
            CmdHandler.Reset();
            if (Session.IsHost)
            {
                Session.RebuildLobbyPlayersList();
                UpdateHostStatusText();
                BroadcastLobbyState();
            }
            else
            {
                Session.StatusText = "Match finished (in lobby)";
            }
        }

        public void ReturnToMainMenu(bool keepRoomConnected, bool openLobby, string disconnectReason = "")
        {
            if (!keepRoomConnected)
            {
                Disconnect(disconnectReason, preserveReconnect: false);
            }
            else
            {
                Session.ResetMatchState();
                HostSync.Reset();
                ClientSync.Reset();
                CmdHandler.Reset();
                Stats.Reset();
                Registry.Clear();
                if (Session.IsHost)
                {
                    Session.RebuildLobbyPlayersList();
                    UpdateHostStatusText();
                    BroadcastLobbyState();
                }
                else if (Session.IsClient && Session.HandshakeComplete)
                {
                    SendClientLobbyUpdate();
                }
            }
            CleanupWorldToMainMenu(openLobby);
        }

        public void CleanupWorldToMainMenu(bool openLobby)
        {
            General g = GeneralRef;
            if (g != null)
            {
                g.isPaused = 1; // Vanilla Main Menu must stay paused so General.CustomUpdate does not run on an empty world
                g.levelIsFinished = 0;
                g.certainVictoryDelay = -999;
                g.isInMainMenu = 1;
                try
                {
                    using (NetSyncGuard.Enter())
                    {
                        g.CleanLastGameStuff();
                    }
                }
                catch (Exception ex)
                {
                    MpLog.Warn("[MENU] CleanLastGameStuff warning: " + ex.Message);
                }

                ManageUI ui = g.manageUI;
                if (ui != null)
                {
                    GameObject[] toHide = {
                        ui.inGameMenu, ui.statsMenu, ui.treasureMenu, ui.unlockedMenu,
                        ui.newGameRacesMenu, ui.newGameGameModeMenu, ui.newGameMonsterHuntMenu,
                        ui.newGameFullConquestMenu, ui.newGameSkirmishMenu, ui.settingsMenu,
                        ui.creditsMenu, ui.saveGameMenu, ui.overWriteMenu, ui.menuBackDarken
                    };
                    for (int i = 0; i < toHide.Length; i++)
                    {
                        if (toHide[i] != null) toHide[i].SetActive(false);
                    }
                    if (ui.introMenu != null) ui.introMenu.SetActive(false);
                    if (ui.menuBackImage != null) ui.menuBackImage.SetActive(true);
                    if (!openLobby)
                    {
                        ui.SetStartMenuAndLogoActive(true);
                        if (ui.buildNumberGroup != null) ui.buildNumberGroup.SetActive(true);
                    }
                }

                if (g.manageSound != null)
                {
                    g.manageSound.StopInGameMusic();
                    g.manageSound.PlayMainThemeIfNotPlaying();
                }
            }

            if (LobbyUi != null)
            {
                if (openLobby) LobbyUi.OpenFromMainMenu();
                else LobbyUi.SetVisible(false, restoreStartMenu: false);
            }
            if (InputBlocker != null) InputBlocker.SyncState();
            MpLog.Info("[MENU] Returned cleanly to Main Menu (lobbyOpen=" + openLobby + ", connected=" + Session.PeerConnected + ").");
        }

        public void RequestUpgradeSelectedUnits(bool upgradeAll)
        {
            General g = GeneralRef;
            if (g == null || g.manageUI == null || g.isInMainMenu > 0 || g.levelIsFinished != 0) return;
            if (!UnitUpgradeSystem.IsEnabledForCurrentGame()) return;
            if (Session.IsMultiplayerMatch && Session.IsLocalSpectator) return;

            Player localPlayer = g.locallyControlledPlayer;
            if (localPlayer == null || g.manageUI.selectedThings == null) return;

            List<Thing> candidates = UnitUpgradeSystem.FilterAndSortUpgradeable(localPlayer, g.manageUI.selectedThings);
            if (candidates.Count == 0) return;

            if (Session.IsClientInMatch)
            {
                List<uint> netIds = new List<uint>(candidates.Count);
                for (int i = 0; i < candidates.Count; i++)
                {
                    if (candidates[i].permaId > 0) netIds.Add((uint)candidates[i].permaId);
                }
                if (netIds.Count == 0) return;
                SendClientCommand(new ClientCommandPacket
                {
                    CommandType = ClientCommandType.UpgradeUnits,
                    Int1 = upgradeAll ? 1 : 0,
                    SelectedNetIds = netIds.ToArray()
                });
                return;
            }

            int upgraded = UnitUpgradeSystem.ExecuteUpgradeForPlayer(g, localPlayer, candidates, upgradeAll);
            if (upgraded > 0)
            {
                if (Session.IsHostInMatch) HostSync.ForceSendImmediate();
                if (Hud != null)
                {
                    Hud.ShowToast(upgraded == 1 ? "Ulepszono jednostkę!" : ("Ulepszono " + upgraded + " jednostek!"));
                }
            }
        }

        public void RequestSendResources(int targetPlayerId, int resId, int amount)
        {
            if (!Session.IsInMatch || Session.CurrentMode == MpMode.ArchonCoop || amount <= 0 || resId < 0 || resId > 2) return;
            if (Session.IsLocalSpectator) return;
            if (Session.IsHost)
            {
                TryTransferResources(ProtocolConstants.HostPlayerId, targetPlayerId, resId, amount);
            }
            else if (Session.IsClient)
            {
                SendClientCommand(new ClientCommandPacket
                {
                    CommandType = ClientCommandType.SendResources,
                    Int1 = targetPlayerId,
                    Int2 = resId,
                    X = amount
                });
            }
        }

        public bool TryTransferResources(int fromPlayerId, int toPlayerId, int resId, int amount)
        {
            if (!Session.IsHostInMatch || Session.CurrentMode == MpMode.ArchonCoop) return false;
            if (fromPlayerId == toPlayerId || resId < 0 || resId > 2 || amount <= 0) return false;
            int first = ProtocolConstants.FirstActivePlayerId;
            int last = first + Mathf.Clamp(Session.HumanPlayersCount, 1, ProtocolConstants.MaxHumanPlayers) - 1;
            if (fromPlayerId < first || fromPlayerId > last || toPlayerId < first || toPlayerId > last) return false;
            if (Session.IsPlayerEliminated(fromPlayerId) || Session.IsPlayerEliminated(toPlayerId)) return false;

            General g = GeneralRef;
            if (g == null || fromPlayerId >= g.players.Count || toPlayerId >= g.players.Count) return false;
            Player src = g.players[fromPlayerId];
            Player dst = g.players[toPlayerId];
            if (src == null || dst == null || src.resources == null || dst.resources == null) return false;
            if (resId >= src.resources.Count || resId >= dst.resources.Count) return false;
            if (src.resources[resId] < amount) return false;

            src.resources[resId] -= amount;
            dst.resources[resId] += amount;
            if (g.manageUI != null) g.manageUI.UpdateResourceShowing();
            HostSync.ForceSendImmediate();

            string resName = resId == 0 ? "Drewna" : (resId == 1 ? "Jedzenia" : "Złota");
            string msg = Session.GetPlayerDisplayName(fromPlayerId) + " wysłał " + amount + " " + resName + " do " + Session.GetPlayerDisplayName(toPlayerId) + "!";
            MpLog.Info("[TRIBUTE] P" + fromPlayerId + " -> P" + toPlayerId + " +" + amount + " res=" + resId);
            if (Hud != null) Hud.ShowToast(msg);
            Transport.Broadcast(PacketType.Notice, new NoticePacket { Message = "[TRIBUTE]" + msg }.ToBytes());
            if (dst.startCircle != null && dst.startCircle.isVisible > 0 && g.manageUI != null)
            {
                Color c = resId == 0 ? new Color(0.75f, 0.52f, 0.28f) : (resId == 1 ? new Color(0.55f, 0.92f, 0.45f) : new Color(1f, 0.86f, 0.30f));
                g.manageUI.CreateFlyingLabel(dst.startCircle.currentPos.x, dst.startCircle.currentPos.y, "+" + amount + " " + resName, c);
            }
            return true;
        }

        public void KickPeer(int peerId)
        {
            if (!Session.IsHost || Session.IsInMatch) return;
            PeerSlotState peer;
            if (!Session.Peers.TryGetValue(peerId, out peer)) return;
            string kickedName = !string.IsNullOrEmpty(peer.Name) ? peer.Name : ("Peer#" + peerId);
            Transport.SendTo(peerId, PacketType.HelloAck, new HelloAckPacket
            {
                Accepted = false,
                ProtocolVersion = ProtocolConstants.ProtocolVersion,
                Message = "Zostałeś wyrzucony przez Hosta.",
                AssignedPeerId = 0
            }.ToBytes());
            Transport.DisconnectPeer(peerId, "Kicked by host");
            Session.Peers.Remove(peerId);
            HostSync.RemovePeer(peerId);
            Session.PeerConnected = Session.HandshakeClientsCount > 0;
            Session.HandshakeComplete = Session.PeerConnected;
            Session.RebuildLobbyPlayersList();
            UpdateHostStatusText();
            BroadcastSystemChat(kickedName + " został wyrzucony z pokoju.");
            BroadcastLobbyState();
        }

        private void UpdateHostStatusText()
        {
            if (!Session.IsHost) return;
            if (Session.IsInMatch)
            {
                Session.StatusText = "In match (" + AllianceRules.GetModeDisplayName(Session.CurrentMode) + ")";
            }
            else
            {
                Session.StatusText = "Hosting :" + Session.HostPort + " (" + (1 + Session.HandshakeClientsCount) + "/" + ProtocolConstants.MaxHumanPlayers + ")";
            }
        }

        private void BroadcastSystemChat(string msg)
        {
            string line = "[System] " + msg;
            Session.AddChatLine(line);
            if (Session.IsHost && Session.HandshakeClientsCount > 0)
            {
                Transport.Broadcast(PacketType.Notice, new NoticePacket { Message = "[CHAT]" + line }.ToBytes());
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
            if (!Session.IsHost) return;
            Session.RebuildLobbyPlayersList();
            if (Session.HandshakeClientsCount == 0) return;
            Transport.Broadcast(PacketType.LobbyState, Session.Lobby.ToBytes());
        }

        public void SendClientLobbyUpdate()
        {
            if (!Session.IsClient || !Session.HandshakeComplete) return;
            Transport.SendTo(0, PacketType.ClientLobbyUpdate, new ClientLobbyUpdatePacket
            {
                ClientRaceId = Session.Lobby.ClientRaceId,
                ClientReady = Session.Lobby.ClientReady,
                ClientName = Session.Lobby.ClientName
            }.ToBytes());
        }

        public void SendClientCommand(ClientCommandPacket cmd)
        {
            if (!Session.IsClientInMatch || !Session.PeerConnected || cmd == null || Session.IsLocalSpectator) return;
            cmd.CmdSeq = ++_nextClientCmdSeq;
            Stats.RecordClientCommandSent(cmd.CmdSeq);
            Transport.SendTo(0, PacketType.ClientCommand, cmd.ToBytes());
        }

        public void SendMatchEndAll(byte result, string message)
        {
            if (!Session.IsHostInMatch || Session.MatchEnded) return;
            MpLog.Info("[HOST] MatchEndAll result=" + result + " msg=" + message);
            Transport.Broadcast(PacketType.MatchEnd, new MatchEndPacket { Result = result, Message = message }.ToBytes());
            FinishMatchToPostGame(result, message);
        }

        public void SendMatchEndWinner(int winnerPlayerId, string winnerName, string loserMessage, string winnerMessage)
        {
            if (!Session.IsHostInMatch || Session.MatchEnded) return;
            MpLog.Info("[HOST] MatchEndWinner winner=P" + winnerPlayerId + " (" + winnerName + ")");
            List<PeerSlotState> clients = Session.GetHandshakePeersSorted();
            for (int i = 0; i < clients.Count; i++)
            {
                PeerSlotState p = clients[i];
                bool isWinner = p.PlayerId == winnerPlayerId;
                Transport.SendTo(p.PeerId, PacketType.MatchEnd, new MatchEndPacket
                {
                    Result = (byte)(isWinner ? 1 : 0),
                    Message = isWinner ? winnerMessage : loserMessage
                }.ToBytes());
            }
            bool hostWon = winnerPlayerId == ProtocolConstants.HostPlayerId;
            FinishMatchToPostGame((byte)(hostWon ? 1 : 0), hostWon ? winnerMessage : loserMessage);
        }

        public void SendPeerSpectator(int playerId, string message)
        {
            if (!Session.IsHostInMatch || Session.IsPlayerEliminated(playerId)) return;
            Session.SetPlayerEliminated(playerId, true);
            string pName = Session.GetPlayerDisplayName(playerId);
            MpLog.Info("[HOST] Player P" + playerId + " (" + pName + ") eliminated -> Spectator Mode: " + message);
            byte[] payload = new MatchEndPacket { Result = 2, Message = message ?? "" }.ToBytes();
            List<PeerSlotState> clients = Session.GetHandshakePeersSorted();
            for (int i = 0; i < clients.Count; i++)
            {
                if (clients[i].PlayerId == playerId)
                {
                    Transport.SendTo(clients[i].PeerId, PacketType.MatchEnd, payload);
                }
            }
            HostSync.ForceSendImmediate();
        }

        public void EnterHostSpectator(General g, string message)
        {
            if (!Session.IsHostInMatch || Session.HostEliminated) return;
            Session.SetPlayerEliminated(ProtocolConstants.HostPlayerId, true);
            Session.SpectatorMessage = message ?? "";
            MpLog.Info("[HOST] Host eliminated -> Spectator Mode: " + message);
            RevealAllCirclesLocally(g);
            Transport.Broadcast(PacketType.Notice, new NoticePacket { Message = "Host eliminated -> spectating." }.ToBytes());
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
            if (!Session.IsHost || Session.HandshakeClientsCount == 0 || g == null) return;

            Session.RebuildLobbyPlayersList();
            List<PeerSlotState> clients = Session.GetHandshakePeersSorted();
            LobbyStatePacket lobby = Session.Lobby;
            MpMode mode = lobby.Mode;
            int humanCount = mode == MpMode.ArchonCoop ? 1 : Mathf.Min(ProtocolConstants.MaxHumanPlayers, 1 + clients.Count);
            int maxAi = AllianceRules.GetMaxAiCount(mode, humanCount);
            if (lobby.AiCount > maxAi) lobby.AiCount = maxAi;
            int activePlayers = AllianceRules.GetActivePlayersCount(mode, lobby.AiCount, humanCount);

            int[] raceIds = new int[ProtocolConstants.PassivePlayersCount + activePlayers];
            string[] playerNames = new string[8];
            for (int i = 0; i < 8; i++) playerNames[i] = "";

            raceIds[ProtocolConstants.HostPlayerId] = lobby.HostRaceId > 0 ? lobby.HostRaceId : 1;
            if (mode == MpMode.ArchonCoop)
            {
                playerNames[ProtocolConstants.HostPlayerId] = Session.GetArchonJoinedNames();
            }
            else
            {
                playerNames[ProtocolConstants.HostPlayerId] = Session.DisplayHostName;
                for (int i = 0; i < clients.Count; i++)
                {
                    int pid = clients[i].PlayerId;
                    if (pid >= ProtocolConstants.FirstActivePlayerId && pid < raceIds.Length)
                    {
                        raceIds[pid] = clients[i].RaceId > 0 ? clients[i].RaceId : (2 + i);
                    }
                    if (pid >= 0 && pid < playerNames.Length)
                    {
                        playerNames[pid] = !string.IsNullOrEmpty(clients[i].Name) ? clients[i].Name : ("Client" + (i + 1));
                    }
                }
            }

            Session.CurrentMode = mode;
            Session.AllowResourceUpgrades = lobby.AllowResourceUpgrades;
            Session.HostPlayerId = ProtocolConstants.HostPlayerId;
            Session.ClientPlayerId = AllianceRules.GetClientPlayerId(mode);
            Session.HumanPlayersCount = humanCount;
            Session.PlayerNames = playerNames;
            Session.PlayerEliminated = new bool[8];
            Session.HostEliminated = false;
            Session.ClientEliminated = false;
            Session.MatchPlayerRaceIds = raceIds;
            Session.MatchEnded = false;
            Session.ApplyingMatchStart = true;

            try
            {
                g.isNetworkGame = 0; // Bypass broken UNet lockstep!
                g.gameMode = g.manageContent.gameModes[Mathf.Clamp(lobby.GameModeId, 0, g.manageContent.gameModes.Count - 1)];
                int maxSzHost = g.maxMapSize > 0 ? g.maxMapSize : 18;
                g.mapSize = Mathf.Clamp(lobby.MapSize, 2, maxSzHost);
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
                Race hostRaceObj = CustomContent.FindRaceByIdOrTukan(g.manageContent, raceIds[ProtocolConstants.HostPlayerId]);
                if (hostRaceObj != null) g.selectedRace = hostRaceObj;
                else if (g.manageContent.races.Count > 1) g.selectedRace = g.manageContent.races[1];
                g.noMoreIntro = 1;
                g.isInMainMenu = 0;
                if (g.manageUI != null && g.manageUI.introMenu != null) g.manageUI.introMenu.SetActive(false);
                g.gameStepsPerLockstep = 1;

                using (NetSyncGuard.Enter())
                {
                    g.StartGame(0);
                }

                if (g.manageUI != null && g.manageUI.cameraMoves != null)
                {
                    float desiredMaxCam = Mathf.Max(70f, g.mapSize * 12f);
                    g.manageUI.cameraMoves.cameraDistanceMax = desiredMaxCam;
                    g.manageUI.cameraMoves.cameraDistanceMaxWherePeopleNoticeAttacks = desiredMaxCam * 0.5f;
                }

                Session.ApplyingMatchStart = false;
                Session.IsInMatch = true;
                Session.MatchRoster.Clear();
                for (int i = 0; i < clients.Count; i++)
                {
                    PeerSlotState peer = clients[i];
                    Session.MatchRoster.Add(new MatchHumanSlot
                    {
                        PlayerId = peer.PlayerId,
                        Name = !string.IsNullOrEmpty(peer.Name) ? peer.Name : ("Client" + (i + 1)),
                        RaceId = peer.RaceId,
                        ActivePeerId = peer.PeerId
                    });
                }
                CmdHandler.Reset();
                HostSync.Reset();
                Stats.Reset();

                lobby.MatchStarting = true;
                BroadcastLobbyState();

                for (int i = 0; i < clients.Count; i++)
                {
                    PeerSlotState peer = clients[i];
                    HostFogTracker fog;
                    MatchStartSnapshotPacket snap = MatchSync.BuildStartSnapshot(this, g, peer.PlayerId, out fog);
                    HostSync.PrimePeerFromStartSnapshot(peer.PeerId, peer.PlayerId, g, snap, fog);
                    Transport.SendTo(peer.PeerId, PacketType.MatchStartSnapshot, snap.ToBytes());
                }

                LobbyUi.SetVisible(false);
                UpdateHostStatusText();
                MpLog.Info("[HOST] Match started: mode=" + mode
                    + " humans=" + humanCount
                    + " clients=" + clients.Count
                    + " activePlayers=" + activePlayers
                    + " circles=" + g.circles.Count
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
            Session.AllowResourceUpgrades = snap.AllowResourceUpgrades;
            Session.HostPlayerId = ProtocolConstants.HostPlayerId;
            Session.ClientPlayerId = snap.ClientPlayerId;
            Session.HumanPlayersCount = snap.HumanPlayersCount > 0 ? snap.HumanPlayersCount : 2;
            Session.PlayerNames = new string[8];
            if (snap.PlayerNames != null)
            {
                for (int i = 0; i < 8 && i < snap.PlayerNames.Length; i++)
                {
                    Session.PlayerNames[i] = snap.PlayerNames[i] ?? "";
                }
            }
            Session.PlayerEliminated = new bool[8];
            Session.HostEliminated = false;
            Session.ClientEliminated = false;
            Session.MatchPlayerRaceIds = snap.PlayerRaceIds;
            Session.PendingStartSnapshot = snap;
            Session.MatchEnded = false;
            Session.ApplyingMatchStart = true;

            try
            {
                g.isNetworkGame = 0; // Bypass broken UNet lockstep!
                g.gameMode = g.manageContent.gameModes[Mathf.Clamp(snap.GameModeId, 0, g.manageContent.gameModes.Count - 1)];
                int maxSzClient = g.maxMapSize > 0 ? g.maxMapSize : 18;
                g.mapSize = Mathf.Clamp(snap.MapSize, 2, maxSzClient);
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
                Race localRaceObj = CustomContent.FindRaceByIdOrTukan(g.manageContent, localRace);
                if (localRaceObj != null) g.selectedRace = localRaceObj;
                if (g.selectedRace == null && g.manageContent.races.Count > 1) g.selectedRace = g.manageContent.races[1];
                if (g.gameMode != null && g.gameMode.id == 0 && g.selectedMonsterHuntType == null && g.manageContent.monsterHuntTypes != null && g.manageContent.monsterHuntTypes.Count > 0)
                {
                    g.selectedMonsterHuntType = g.manageContent.monsterHuntTypes[0];
                }
                g.noMoreIntro = 1;
                g.isInMainMenu = 0;
                if (g.manageUI != null && g.manageUI.introMenu != null) g.manageUI.introMenu.SetActive(false);
                g.gameStepsPerLockstep = 1;

                using (NetSyncGuard.Enter())
                {
                    g.StartGame(0);
                }

                if (g.manageUI != null && g.manageUI.cameraMoves != null)
                {
                    float desiredMaxCam = Mathf.Max(70f, g.mapSize * 12f);
                    g.manageUI.cameraMoves.cameraDistanceMax = desiredMaxCam;
                    g.manageUI.cameraMoves.cameraDistanceMaxWherePeopleNoticeAttacks = desiredMaxCam * 0.5f;
                }

                Session.ApplyingMatchStart = false;
                Session.IsInMatch = true;
                _nextClientCmdSeq = 0;
                ClientSync.Reset();
                Stats.Reset();

                LobbyUi.SetVisible(false);
                Session.StatusText = "In match (" + AllianceRules.GetModeDisplayName(snap.Mode) + ")";
                MpLog.Info("[CLIENT] Match started: mode=" + snap.Mode + " clientPlayer=P" + snap.ClientPlayerId + " humans=" + Session.HumanPlayersCount);
            }
            catch (Exception ex)
            {
                Session.ApplyingMatchStart = false;
                Session.PendingStartSnapshot = null;
                MpLog.Error("[CLIENT] Failed to start match: " + ex);
            }
        }

        private int PickDefaultRaceForNewClient(int preferredId)
        {
            HashSet<int> used = new HashSet<int>();
            used.Add(Session.Lobby.HostRaceId);
            foreach (PeerSlotState p in Session.Peers.Values)
            {
                if (p != null && p.HandshakeComplete) used.Add(p.RaceId);
            }
            if (!used.Contains(preferredId)) return preferredId;
            for (int id = 1; id < 20; id++)
            {
                if (!used.Contains(id)) return id;
            }
            return preferredId;
        }

        private void OnPeerConnected(int peerId, string endpoint)
        {
            MpLog.Info("Peer #" + peerId + " connected: " + endpoint);
            if (Session.IsClient)
            {
                Session.PeerConnected = true;
                Session.DisconnectReason = "";
                Session.StatusText = "Handshaking...";
                Transport.SendTo(0, PacketType.Hello, new HelloPacket
                {
                    ProtocolVersion = ProtocolConstants.ProtocolVersion,
                    PlayerName = Session.Lobby.ClientName
                }.ToBytes());
            }
            else if (Session.IsHost)
            {
                Session.Peers[peerId] = new PeerSlotState
                {
                    PeerId = peerId,
                    Endpoint = endpoint ?? "",
                    Name = "Connecting...",
                    RaceId = PickDefaultRaceForNewClient(2 + Session.HandshakeClientsCount)
                };
            }
        }

        private void OnPeerDisconnected(int peerId, string reason)
        {
            if (Session.IsClient)
            {
                Session.PeerConnected = false;
                Session.HandshakeComplete = false;
                if (Session.IsInMatch && !Session.MatchEnded && !string.IsNullOrEmpty(Session.LastConnectedIp))
                {
                    Session.CanReconnect = true;
                    Session.DisconnectReason = "Rozłączono — możesz wrócić do gry!";
                }
                else
                {
                    Session.DisconnectReason = "Disconnected: " + reason;
                }
                Session.StatusText = "Disconnected";
                MpLog.Warn("Disconnected from host: " + reason);
            }
            else if (Session.IsHost)
            {
                PeerSlotState removed;
                string name = "Gracz";
                bool wasHandshaked = false;
                if (Session.Peers.TryGetValue(peerId, out removed))
                {
                    wasHandshaked = removed.HandshakeComplete;
                    if (!string.IsNullOrEmpty(removed.Name)) name = removed.Name;
                    Session.Peers.Remove(peerId);
                }
                HostSync.RemovePeer(peerId);
                if (Session.IsInMatch)
                {
                    for (int i = 0; i < Session.MatchRoster.Count; i++)
                    {
                        if (Session.MatchRoster[i] != null && Session.MatchRoster[i].ActivePeerId == peerId)
                        {
                            Session.MatchRoster[i].ActivePeerId = -1;
                        }
                    }
                }
                Session.PeerConnected = Session.HandshakeClientsCount > 0;
                Session.HandshakeComplete = Session.PeerConnected;
                UpdateHostStatusText();
                MpLog.Warn("Peer #" + peerId + " (" + name + ") disconnected: " + reason);

                if (wasHandshaked)
                {
                    if (Session.IsInMatch)
                    {
                        BroadcastSystemChat(name + " rozłączył się (miejsce czeka na powrót).");
                        if (Hud != null) Hud.ShowToast(name + " rozłączył się (może wrócić).");
                    }
                    else
                    {
                        BroadcastSystemChat(name + " opuścił pokój.");
                        Session.RebuildLobbyPlayersList();
                        BroadcastLobbyState();
                    }
                }
            }
        }

        private void OnPacketReceived(int peerId, RawPacket pkt)
        {
            try
            {
                switch (pkt.Type)
                {
                    case PacketType.Hello:
                        if (Session.IsHost)
                        {
                            HelloPacket hello = HelloPacket.FromBytes(pkt.Payload);
                            string rejectReason = null;
                            if (hello.ProtocolVersion != ProtocolConstants.ProtocolVersion)
                            {
                                rejectReason = "Inna wersja protokołu (host v" + ProtocolConstants.ProtocolVersion + ", klient v" + hello.ProtocolVersion + ")";
                            }
                            else if (Session.IsInMatch)
                            {
                                MatchHumanSlot reopenSlot = Session.FindDisconnectedSlotForReconnect(Session.CurrentMode, hello.PlayerName);
                                if (reopenSlot == null)
                                {
                                    rejectReason = "Mecz już trwa (brak wolnych miejsc do powrotu).";
                                }
                                else
                                {
                                    PeerSlotState rPeer;
                                    if (!Session.Peers.TryGetValue(peerId, out rPeer))
                                    {
                                        rPeer = new PeerSlotState { PeerId = peerId };
                                        Session.Peers[peerId] = rPeer;
                                    }
                                    rPeer.HandshakeComplete = true;
                                    rPeer.PlayerId = reopenSlot.PlayerId;
                                    rPeer.RaceId = reopenSlot.RaceId;
                                    rPeer.Name = ModSettings.SanitizeNick(hello.PlayerName, reopenSlot.Name);
                                    reopenSlot.ActivePeerId = peerId;
                                    if (Session.CurrentMode != MpMode.ArchonCoop && reopenSlot.PlayerId >= 0 && reopenSlot.PlayerId < Session.PlayerNames.Length)
                                    {
                                        Session.PlayerNames[reopenSlot.PlayerId] = rPeer.Name;
                                    }

                                    Transport.SendTo(peerId, PacketType.HelloAck, new HelloAckPacket
                                    {
                                        Accepted = true,
                                        ProtocolVersion = ProtocolConstants.ProtocolVersion,
                                        Message = "RECONNECT",
                                        AssignedPeerId = peerId
                                    }.ToBytes());

                                    General gLive = GeneralRef;
                                    if (gLive != null)
                                    {
                                        HostFogTracker fog;
                                        MatchStartSnapshotPacket snap = MatchSync.BuildStartSnapshot(this, gLive, reopenSlot.PlayerId, out fog);
                                        HostSync.PrimePeerFromStartSnapshot(peerId, reopenSlot.PlayerId, gLive, snap, fog);
                                        Transport.SendTo(peerId, PacketType.MatchStartSnapshot, snap.ToBytes());
                                        if (Session.IsPlayerEliminated(reopenSlot.PlayerId))
                                        {
                                            Transport.SendTo(peerId, PacketType.MatchEnd, new MatchEndPacket
                                            {
                                                Result = 2,
                                                Message = "Wróciłeś do gry jako obserwator."
                                            }.ToBytes());
                                        }
                                    }
                                    Session.PeerConnected = true;
                                    Session.HandshakeComplete = true;
                                    MpLog.Info("[RECONNECT] Peer #" + peerId + " '" + rPeer.Name + "' reclaimed P" + reopenSlot.PlayerId + " mid-match!");
                                    if (Hud != null) Hud.ShowToast(rPeer.Name + " wrócił do gry!");
                                    BroadcastSystemChat(rPeer.Name + " wrócił do gry!");
                                    break;
                                }
                            }
                            else if (Session.HandshakeClientsCount >= ProtocolConstants.MaxClients)
                            {
                                rejectReason = "Pokój jest pełny (maks. " + ProtocolConstants.MaxHumanPlayers + " graczy).";
                            }

                            if (rejectReason != null)
                            {
                                Transport.SendTo(peerId, PacketType.HelloAck, new HelloAckPacket
                                {
                                    Accepted = false,
                                    ProtocolVersion = ProtocolConstants.ProtocolVersion,
                                    Message = rejectReason,
                                    AssignedPeerId = 0
                                }.ToBytes());
                                MpLog.Warn("Rejected peer #" + peerId + ": " + rejectReason);
                                Session.Peers.Remove(peerId);
                                Transport.DisconnectPeer(peerId, rejectReason);
                                break;
                            }

                            PeerSlotState peer;
                            if (!Session.Peers.TryGetValue(peerId, out peer))
                            {
                                peer = new PeerSlotState { PeerId = peerId };
                                Session.Peers[peerId] = peer;
                            }
                            peer.HandshakeComplete = true;
                            peer.Name = ModSettings.SanitizeNick(hello.PlayerName, "Client" + peerId);
                            if (peer.RaceId <= 0) peer.RaceId = PickDefaultRaceForNewClient(2 + Session.HandshakeClientsCount);

                            Transport.SendTo(peerId, PacketType.HelloAck, new HelloAckPacket
                            {
                                Accepted = true,
                                ProtocolVersion = ProtocolConstants.ProtocolVersion,
                                Message = "OK",
                                AssignedPeerId = peerId
                            }.ToBytes());

                            Session.PeerConnected = true;
                            Session.HandshakeComplete = true;
                            Session.DisconnectReason = "";
                            Session.RebuildLobbyPlayersList();
                            UpdateHostStatusText();
                            MpLog.Info("Handshake OK with peer #" + peerId + " '" + peer.Name + "' (" + (1 + Session.HandshakeClientsCount) + "/" + ProtocolConstants.MaxHumanPlayers + ")");
                            BroadcastSystemChat(peer.Name + " dołączył do pokoju.");
                            BroadcastLobbyState();
                        }
                        break;

                    case PacketType.HelloAck:
                        if (Session.IsClient)
                        {
                            HelloAckPacket ack = HelloAckPacket.FromBytes(pkt.Payload);
                            if (ack.Accepted)
                            {
                                Session.LocalPeerId = ack.AssignedPeerId;
                                Session.HandshakeComplete = true;
                                Session.StatusText = "Connected to Host";
                                MpLog.Info("Handshake ACK received (OK, peerId=" + ack.AssignedPeerId + ").");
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
                            Session.Lobby.ClientName = myName;
                            Session.Lobby.ClientReady = myReady;
                            if (st.Mode != MpMode.ArchonCoop)
                            {
                                Session.Lobby.ClientRaceId = myRace;
                            }
                            if (st.Players != null)
                            {
                                for (int i = 0; i < st.Players.Count; i++)
                                {
                                    LobbyPlayerSlot slot = st.Players[i];
                                    if (slot != null && slot.PeerId == Session.LocalPeerId)
                                    {
                                        Session.ClientPlayerId = slot.PlayerId;
                                        break;
                                    }
                                }
                            }
                        }
                        break;

                    case PacketType.ClientLobbyUpdate:
                        if (Session.IsHost)
                        {
                            PeerSlotState peer;
                            if (Session.Peers.TryGetValue(peerId, out peer) && peer.HandshakeComplete)
                            {
                                ClientLobbyUpdatePacket upd = ClientLobbyUpdatePacket.FromBytes(pkt.Payload);
                                if (upd.ClientRaceId > 0) peer.RaceId = upd.ClientRaceId;
                                peer.Ready = upd.ClientReady;
                                peer.Name = ModSettings.SanitizeNick(upd.ClientName, peer.Name);
                                Session.RebuildLobbyPlayersList();
                                BroadcastLobbyState();
                            }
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
                            CmdHandler.Handle(peerId, ClientCommandPacket.FromBytes(pkt.Payload));
                        }
                        break;

                    case PacketType.MatchEnd:
                        if (Session.IsClientInMatch)
                        {
                            MatchEndPacket end = MatchEndPacket.FromBytes(pkt.Payload);
                            General g = GeneralRef;
                            if (end.Result == 2)
                            {
                                Session.SetPlayerEliminated(Session.ClientPlayerId, true);
                                Session.SpectatorMessage = end.Message ?? "";
                                MpLog.Info("[CLIENT] Entered Spectator Mode (no Fog of War): " + end.Message);
                                if (g != null)
                                {
                                    RevealAllCirclesLocally(g);
                                }
                            }
                            else
                            {
                                MpLog.Info("[CLIENT] MatchEnd received: result=" + end.Result + " msg=" + end.Message);
                                FinishMatchToPostGame(end.Result, end.Message);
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
                        Transport.SendTo(peerId, PacketType.Pong, ping.ToBytes());
                        break;

                    case PacketType.Pong:
                        PingPongPacket pong = PingPongPacket.FromBytes(pkt.Payload);
                        int ms = Mathf.Clamp(Mathf.RoundToInt((float)((Stopwatch.GetTimestamp() - pong.TimestampTicks) * 1000.0 / Stopwatch.Frequency)), 0, 9999);
                        if (Session.IsHost)
                        {
                            PeerSlotState peer;
                            if (Session.Peers.TryGetValue(peerId, out peer)) peer.PingMs = ms;
                            int maxPing = 0;
                            foreach (PeerSlotState p in Session.Peers.Values)
                            {
                                if (p != null && p.HandshakeComplete && p.PingMs > maxPing) maxPing = p.PingMs;
                            }
                            Session.PingMs = maxPing;
                            if (!Session.IsInMatch && Time.unscaledTime - _lastLobbyPingBroadcast >= 2.0f)
                            {
                                _lastLobbyPingBroadcast = Time.unscaledTime;
                                BroadcastLobbyState();
                            }
                        }
                        else
                        {
                            Session.PingMs = ms;
                        }
                        break;

                    case PacketType.Notice:
                        NoticePacket n = NoticePacket.FromBytes(pkt.Payload);
                        if (n.Message != null && n.Message.StartsWith("[CHAT]"))
                        {
                            Session.AddChatLine(n.Message.Substring(6));
                            if (Session.IsHost)
                            {
                                // Relay chat message to all other connected clients
                                Transport.Broadcast(PacketType.Notice, pkt.Payload, peerId);
                            }
                        }
                        else if (n.Message != null && n.Message.StartsWith("[TRIBUTE]"))
                        {
                            string tMsg = n.Message.Substring(9);
                            MpLog.Info("[TRIBUTE] " + tMsg);
                            if (Hud != null) Hud.ShowToast(tMsg);
                        }
                        else if (n.Message != null && n.Message.StartsWith("[HOST_LEFT]"))
                        {
                            string leftMsg = n.Message.Substring(11);
                            MpLog.Info("[HOST_LEFT] " + leftMsg);
                            Session.CanReconnect = false;
                            Session.DisconnectReason = leftMsg;
                            if (Hud != null) Hud.ShowToast(leftMsg);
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
                MpLog.Error("Error handling packet " + pkt.Type + " from peer #" + peerId + ": " + ex);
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
