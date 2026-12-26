using System;
using System.Collections.Generic;
using CircleEmpiresMP.Protocol;
using UnityEngine;

namespace CircleEmpiresMP.Plugin
{
    public class LobbyUI
    {
        private readonly MultiplayerManager _mgr;
        private bool _visible;
        private bool _userToggledClosed;
        private int _preLobbyTab; // 0 = Browse LAN/VPN, 1 = Host
        private string _hostPortText;
        private string _roomNameText;
        private string _joinIpText;
        private string _joinPortText;
        private string _playerNameText;
        private string _seedText = "123456";
        private string _chatInput = "";
        private string _copiedNotice = "";
        private float _copiedNoticeTimer;
        private Rect _windowRect = new Rect(100, 40, 760, 560);
        private Vector2 _raceScroll;
        private Vector2 _browserScroll;
        private Vector2 _chatScroll;
        private bool _wasInMainMenu;
        private bool _wasBrowsing;
        private bool _stylesReady;
        private float _lastNickSyncTime;
        private string _lastSyncedNick = "";

        private GUIStyle _windowStyle;
        private GUIStyle _cardStyle;
        private GUIStyle _titleStyle;
        private GUIStyle _sectionStyle;
        private GUIStyle _mutedStyle;
        private GUIStyle _accentBtnStyle;
        private GUIStyle _greenBtnStyle;
        private GUIStyle _dangerBtnStyle;
        private GUIStyle _tabStyle;
        private GUIStyle _tabActiveStyle;
        private GUIStyle _badgeGreenStyle;
        private GUIStyle _badgeWarnStyle;
        private GUIStyle _badgeBlueStyle;

        private Texture2D _texBg;
        private Texture2D _texCard;
        private Texture2D _texBlue;
        private Texture2D _texGreen;
        private Texture2D _texRed;
        private Texture2D _texTab;
        private Texture2D _texWarn;

        private static readonly string[] MapSizeLabels = { "XS 2x2", "S 3x3", "M 4x4", "L 5x5", "XL 7x7" };
        private static readonly int[] MapSizeValues = { 2, 3, 4, 5, 7 };
        private static readonly string[] GameModeLabels = { "Monster Hunt", "Full Conquest", "Imperial Conflict" };
        private static readonly int[] DifficultyValues = { 1000, 1600, 2200, 4000, 6000, 12000 };
        private static readonly string[] DifficultyLabels = { "Easy", "Normal", "Hard", "Extreme", "Nightmare", "Impossible" };
        private static readonly string[] AiDiffLabels = { "Easy", "Normal", "Hard", "Extreme", "Nightmare", "Impossible" };

        public bool IsVisible => _visible;

        public LobbyUI(MultiplayerManager mgr)
        {
            _mgr = mgr;
            _playerNameText = ModSettings.PlayerName;
            _roomNameText = ModSettings.RoomName;
            _hostPortText = ModSettings.HostPort.ToString();
            _joinIpText = ModSettings.JoinIp;
            _joinPortText = ModSettings.JoinPort.ToString();
            _lastSyncedNick = _playerNameText;
        }

        private static Texture2D MakeTex(Color c)
        {
            Texture2D t = new Texture2D(1, 1);
            t.SetPixel(0, 0, c);
            t.Apply();
            return t;
        }

        private void EnsureStyles()
        {
            if (_stylesReady) return;
            _stylesReady = true;

            _texBg = MakeTex(new Color(0.10f, 0.12f, 0.16f, 0.96f));
            _texCard = MakeTex(new Color(0.15f, 0.18f, 0.24f, 0.95f));
            _texBlue = MakeTex(new Color(0.19f, 0.42f, 0.82f, 1f));
            _texGreen = MakeTex(new Color(0.16f, 0.56f, 0.30f, 1f));
            _texRed = MakeTex(new Color(0.66f, 0.20f, 0.20f, 1f));
            _texTab = MakeTex(new Color(0.20f, 0.23f, 0.30f, 1f));
            _texWarn = MakeTex(new Color(0.75f, 0.55f, 0.12f, 1f));

            _windowStyle = new GUIStyle(GUI.skin.window);
            _windowStyle.normal.background = _texBg;
            _windowStyle.onNormal.background = _texBg;
            _windowStyle.normal.textColor = new Color(0.92f, 0.95f, 1f);
            _windowStyle.onNormal.textColor = new Color(0.92f, 0.95f, 1f);
            _windowStyle.fontStyle = FontStyle.Bold;
            _windowStyle.padding = new RectOffset(12, 12, 24, 12);

            _cardStyle = new GUIStyle(GUI.skin.box);
            _cardStyle.normal.background = _texCard;
            _cardStyle.padding = new RectOffset(8, 8, 6, 6);
            _cardStyle.margin = new RectOffset(2, 2, 3, 3);

            _titleStyle = new GUIStyle(GUI.skin.label);
            _titleStyle.fontSize = 15;
            _titleStyle.fontStyle = FontStyle.Bold;
            _titleStyle.normal.textColor = Color.white;

            _sectionStyle = new GUIStyle(GUI.skin.label);
            _sectionStyle.fontStyle = FontStyle.Bold;
            _sectionStyle.normal.textColor = new Color(0.72f, 0.84f, 1f);

            _mutedStyle = new GUIStyle(GUI.skin.label);
            _mutedStyle.fontSize = 11;
            _mutedStyle.normal.textColor = new Color(0.68f, 0.72f, 0.80f);

            _accentBtnStyle = MakeBtnStyle(_texBlue, Color.white, FontStyle.Bold);
            _greenBtnStyle = MakeBtnStyle(_texGreen, Color.white, FontStyle.Bold);
            _dangerBtnStyle = MakeBtnStyle(_texRed, Color.white, FontStyle.Bold);
            _tabStyle = MakeBtnStyle(_texTab, new Color(0.82f, 0.86f, 0.92f), FontStyle.Normal);
            _tabActiveStyle = MakeBtnStyle(_texBlue, Color.white, FontStyle.Bold);

            _badgeGreenStyle = MakeBadgeStyle(_texGreen, Color.white);
            _badgeWarnStyle = MakeBadgeStyle(_texWarn, Color.black);
            _badgeBlueStyle = MakeBadgeStyle(_texBlue, Color.white);
        }

        private static GUIStyle MakeBtnStyle(Texture2D bg, Color fg, FontStyle fs)
        {
            GUIStyle st = new GUIStyle(GUI.skin.button);
            st.normal.background = bg;
            st.hover.background = bg;
            st.active.background = bg;
            st.focused.background = bg;
            st.normal.textColor = fg;
            st.hover.textColor = fg;
            st.active.textColor = fg;
            st.fontStyle = fs;
            return st;
        }

        private static GUIStyle MakeBadgeStyle(Texture2D bg, Color fg)
        {
            GUIStyle st = new GUIStyle(GUI.skin.label);
            st.normal.background = bg;
            st.normal.textColor = fg;
            st.fontSize = 11;
            st.fontStyle = FontStyle.Bold;
            st.alignment = TextAnchor.MiddleCenter;
            st.padding = new RectOffset(6, 6, 2, 2);
            return st;
        }

        public void Update()
        {
            if (Input.GetKeyDown(KeyCode.F8))
            {
                SetVisible(!_visible);
            }

            if (_copiedNoticeTimer > 0f)
            {
                _copiedNoticeTimer -= Time.unscaledDeltaTime;
                if (_copiedNoticeTimer <= 0f) _copiedNotice = "";
            }

            General g = _mgr.GeneralRef;
            bool inMenu = g != null && g.isInMainMenu > 0 && !_mgr.Session.IsInMatch;
            if (inMenu && !_wasInMainMenu && !_userToggledClosed)
            {
                _visible = true;
            }
            if (_mgr.Session.IsInMatch && _wasInMainMenu)
            {
                _visible = false;
            }
            _wasInMainMenu = inMenu;

            // Auto-start/stop LAN/VPN discovery while browsing in pre-lobby
            bool shouldBrowse = _visible && _mgr.Session.Role == MpRole.None && _preLobbyTab == 0 && string.IsNullOrEmpty(_mgr.Config.AutoRole);
            if (shouldBrowse && !_wasBrowsing && _mgr.Discovery != null)
            {
                _mgr.Discovery.StartBrowsing();
                _wasBrowsing = true;
            }
            else if (!shouldBrowse && _wasBrowsing && _mgr.Discovery != null)
            {
                if (_mgr.Session.Role == MpRole.None) _mgr.Discovery.Stop();
                _wasBrowsing = false;
            }
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            _userToggledClosed = !visible;
            if (_visible)
            {
                _seedText = _mgr.Session.Lobby.Seed.ToString();
            }
        }

        public void Draw()
        {
            if (!_visible) return;
            EnsureStyles();

            float targetW = Mathf.Min(760f, Screen.width - 16f);
            float targetH = Mathf.Min(560f, Screen.height - 16f);
            if (_windowRect.width != targetW || _windowRect.height != targetH)
            {
                _windowRect.width = targetW;
                _windowRect.height = targetH;
                _windowRect.x = Mathf.Max(8f, (Screen.width - targetW) * 0.5f);
                _windowRect.y = Mathf.Max(8f, (Screen.height - targetH) * 0.5f);
            }
            _windowRect.x = Mathf.Clamp(_windowRect.x, 4f, Mathf.Max(4f, Screen.width - _windowRect.width - 4f));
            _windowRect.y = Mathf.Clamp(_windowRect.y, 4f, Mathf.Max(4f, Screen.height - _windowRect.height - 4f));

            _windowRect = GUILayout.Window(481516, _windowRect, DrawWindow, "Circle Empires MP v" + Plugin.PluginVersion + " — Lobby [F8]", _windowStyle);
        }

        private void DrawWindow(int id)
        {
            SessionState s = _mgr.Session;
            LobbyStatePacket lobby = s.Lobby;

            GUILayout.BeginVertical();

            // ===== HEADER BAR =====
            GUILayout.BeginHorizontal(_cardStyle);
            GUILayout.Label("Circle Empires MP", _titleStyle, GUILayout.Width(155));
            GUILayout.Label("Nick:", GUILayout.Width(36));
            string editedNick = GUILayout.TextField(_playerNameText, 20, GUILayout.Width(135));
            if (editedNick != _playerNameText)
            {
                _playerNameText = editedNick;
                string clean = ModSettings.SanitizeNick(_playerNameText, "Player");
                if (string.IsNullOrEmpty(_mgr.Config.AutoRole)) ModSettings.PlayerName = clean;
                if (s.IsHost) lobby.HostName = clean;
                else lobby.ClientName = clean;
            }
            // Debounced live nickname sync if changed while already in a room
            if (s.Role != MpRole.None && s.HandshakeComplete && Time.unscaledTime - _lastNickSyncTime > 0.6f)
            {
                string cleanNow = ModSettings.SanitizeNick(_playerNameText, "Player");
                if (cleanNow != _lastSyncedNick)
                {
                    _lastSyncedNick = cleanNow;
                    _lastNickSyncTime = Time.unscaledTime;
                    if (s.IsHost)
                    {
                        lobby.HostName = cleanNow;
                        _mgr.BroadcastLobbyState();
                    }
                    else
                    {
                        lobby.ClientName = cleanNow;
                        _mgr.SendClientLobbyUpdate();
                    }
                }
            }

            GUILayout.FlexibleSpace();
            string statusBadge = s.PeerConnected ? (s.StatusText + " • " + s.PingMs + "ms") : s.StatusText;
            GUILayout.Label(statusBadge, s.PeerConnected ? _badgeGreenStyle : _badgeBlueStyle);
            GUILayout.Space(6);
            if (GUILayout.Button("Ukryj", _tabStyle, GUILayout.Width(54)))
            {
                SetVisible(false);
            }
            GUILayout.EndHorizontal();

            if (!string.IsNullOrEmpty(s.DisconnectReason))
            {
                GUI.color = new Color(1f, 0.5f, 0.5f);
                GUILayout.Label(s.DisconnectReason);
                GUI.color = Color.white;
            }

            GUILayout.Space(4);

            if (s.Role == MpRole.None)
            {
                DrawPreLobby(s, lobby);
            }
            else
            {
                DrawRoomLobby(s, lobby);
            }

            GUILayout.EndVertical();
            GUI.DragWindow();
        }

        private void DrawPreLobby(SessionState s, LobbyStatePacket lobby)
        {
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Znajdź grę (LAN / Radmin VPN / ZeroTier)", _preLobbyTab == 0 ? _tabActiveStyle : _tabStyle, GUILayout.Height(30)))
            {
                _preLobbyTab = 0;
            }
            if (GUILayout.Button("Stwórz pokój (Host)", _preLobbyTab == 1 ? _tabActiveStyle : _tabStyle, GUILayout.Height(30)))
            {
                _preLobbyTab = 1;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6);

            if (_preLobbyTab == 0)
            {
                DrawBrowserTab();
            }
            else
            {
                DrawHostCreateTab(lobby);
            }
        }

        private void DrawBrowserTab()
        {
            GUILayout.BeginVertical(_cardStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Wykryte gry w sieci lokalnej / VPN (UDP " + ProtocolConstants.DiscoveryPort + ")", _sectionStyle);
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Odśwież", _accentBtnStyle, GUILayout.Width(85), GUILayout.Height(24)))
            {
                if (_mgr.Discovery != null)
                {
                    if (!_mgr.Discovery.IsBrowsing) _mgr.Discovery.StartBrowsing();
                    _mgr.Discovery.SendProbe();
                }
            }
            GUILayout.EndHorizontal();

            List<DiscoveredGame> games = _mgr.Discovery != null ? _mgr.Discovery.GetGames() : new List<DiscoveredGame>();
            _browserScroll = GUILayout.BeginScrollView(_browserScroll, GUILayout.Height(290));
            if (games.Count == 0)
            {
                GUILayout.Space(70);
                GUIStyle centerMuted = new GUIStyle(_mutedStyle) { alignment = TextAnchor.MiddleCenter, fontSize = 13 };
                GUILayout.Label("Brak wykrytych gier.\nPoproś Hosta o kliknięcie „Stwórz pokój”, albo połącz się ręcznie przez IP poniżej.", centerMuted);
            }
            else
            {
                for (int i = 0; i < games.Count; i++)
                {
                    DiscoveredGame g = games[i];
                    GUILayout.BeginHorizontal(_cardStyle);
                    GUILayout.BeginVertical();
                    string title = !string.IsNullOrEmpty(g.RoomName) ? g.RoomName : ("Pokój " + g.HostName);
                    GUILayout.Label(title + "  •  Host: " + g.HostName, _sectionStyle);
                    string modeShort = g.Mode == MpMode.ArchonCoop ? "Archon Co-op" : (g.Mode == MpMode.SeparatePvP ? "PvP 1v1" : "Sojusz Co-op");
                    string sizeShort = MapSizeLabelFor(g.MapSize);
                    string verWarn = g.ProtocolVersion != ProtocolConstants.ProtocolVersion ? "  [INNA WERSJA PROTOK. v" + g.ProtocolVersion + "!]" : "";
                    GUILayout.Label(modeShort + "  |  " + sizeShort + "  |  AI: " + g.AiCount + "  |  " + g.HostIp + ":" + g.TcpPort + verWarn, _mutedStyle);
                    GUILayout.EndVertical();

                    GUILayout.FlexibleSpace();
                    string stateLabel = g.InMatch ? "W TRAKCIE" : (g.PlayerCount + "/" + g.MaxPlayers);
                    GUILayout.Label(stateLabel, g.InMatch || g.PlayerCount >= g.MaxPlayers ? _badgeWarnStyle : _badgeBlueStyle, GUILayout.Width(76), GUILayout.Height(24));
                    GUILayout.Space(6);

                    bool canJoin = !g.InMatch && g.PlayerCount < g.MaxPlayers && g.ProtocolVersion == ProtocolConstants.ProtocolVersion;
                    GUI.enabled = canJoin;
                    if (GUILayout.Button("Dołącz", _greenBtnStyle, GUILayout.Width(80), GUILayout.Height(30)))
                    {
                        _joinIpText = g.HostIp;
                        _joinPortText = g.TcpPort.ToString();
                        _mgr.StartClient(g.HostIp, g.TcpPort, _playerNameText);
                    }
                    GUI.enabled = true;
                    GUILayout.EndHorizontal();
                }
            }
            GUILayout.EndScrollView();
            GUILayout.EndVertical();

            GUILayout.Space(8);

            // Direct IP fallback
            GUILayout.BeginVertical(_cardStyle);
            GUILayout.Label("Połączenie bezpośrednie (IP:Port — np. Radmin VPN / ZeroTier / 127.0.0.1)", _sectionStyle);
            GUILayout.BeginHorizontal();
            GUILayout.Label("IP:", GUILayout.Width(24));
            _joinIpText = GUILayout.TextField(_joinIpText, 45);
            GUILayout.Label("Port:", GUILayout.Width(36));
            _joinPortText = GUILayout.TextField(_joinPortText, 6, GUILayout.Width(64));
            if (GUILayout.Button("Połącz", _accentBtnStyle, GUILayout.Width(100), GUILayout.Height(26)))
            {
                int port;
                if (!int.TryParse(_joinPortText, out port) || port <= 0 || port > 65535) port = ProtocolConstants.DefaultPort;
                _mgr.StartClient(_joinIpText.Trim(), port, _playerNameText);
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();
        }

        private void DrawHostCreateTab(LobbyStatePacket lobby)
        {
            GUILayout.BeginVertical(_cardStyle);
            GUILayout.Label("Konfiguracja pokoju", _sectionStyle);
            GUILayout.Space(6);

            GUILayout.BeginHorizontal();
            GUILayout.Label("Nazwa pokoju:", GUILayout.Width(110));
            _roomNameText = GUILayout.TextField(_roomNameText, 32);
            GUILayout.EndHorizontal();
            GUILayout.Label("Zostaw puste, aby użyć „Pokój " + ModSettings.SanitizeNick(_playerNameText, "Player") + "”.", _mutedStyle);

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Port TCP:", GUILayout.Width(110));
            _hostPortText = GUILayout.TextField(_hostPortText, 6, GUILayout.Width(80));
            GUILayout.Space(12);
            bool bcast = GUILayout.Toggle(ModSettings.BroadcastLan, " Widoczny w LAN / Radmin VPN (UDP " + ProtocolConstants.DiscoveryPort + ")");
            if (bcast != ModSettings.BroadcastLan) ModSettings.BroadcastLan = bcast;
            GUILayout.EndHorizontal();

            GUILayout.Space(10);
            GUILayout.Label("Twoje adresy IP (wyślij koledze, jeśli auto-wykrywanie nie działa):", _sectionStyle);
            List<string> ips = LanDiscovery.GetLocalIpv4Addresses();
            if (ips.Count == 0)
            {
                GUILayout.Label("Nie wykryto aktywnych interfejsów IPv4 (lokalnie: 127.0.0.1).", _mutedStyle);
            }
            else
            {
                for (int i = 0; i < Math.Min(ips.Count, 4); i++)
                {
                    string ip = ips[i];
                    string tag = (ip.StartsWith("26.") || ip.StartsWith("25.")) ? " (VPN / Radmin)" : (ip.StartsWith("192.168.") || ip.StartsWith("10.") ? " (LAN)" : "");
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("• " + ip + ":" + _hostPortText + tag, _mutedStyle);
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button("Kopiuj IP", _tabStyle, GUILayout.Width(82), GUILayout.Height(22)))
                    {
                        GUIUtility.systemCopyBuffer = ip;
                        _copiedNotice = "Skopiowano: " + ip;
                        _copiedNoticeTimer = 2.5f;
                    }
                    GUILayout.EndHorizontal();
                }
                if (!string.IsNullOrEmpty(_copiedNotice))
                {
                    GUI.color = new Color(0.5f, 1f, 0.55f);
                    GUILayout.Label(_copiedNotice, _mutedStyle);
                    GUI.color = Color.white;
                }
            }

            GUILayout.Space(16);
            if (GUILayout.Button("UTWÓRZ POKÓJ (HOST)", _greenBtnStyle, GUILayout.Height(38)))
            {
                int port;
                if (!int.TryParse(_hostPortText, out port) || port <= 0 || port > 65535) port = ProtocolConstants.DefaultPort;
                uint sd;
                if (!uint.TryParse(_seedText, out sd)) sd = (uint)UnityEngine.Random.Range(10000, 99999999);
                lobby.Seed = sd;
                string cleanNick = ModSettings.SanitizeNick(_playerNameText, "Player");
                lobby.HostName = cleanNick;
                ModSettings.PlayerName = cleanNick;
                ModSettings.RoomName = ModSettings.SanitizeRoomName(_roomNameText);
                ModSettings.HostPort = port;
                _mgr.Session.RoomName = ModSettings.RoomName;
                _mgr.StartHost(port);
            }
            GUILayout.EndVertical();
        }

        private void DrawRoomLobby(SessionState s, LobbyStatePacket lobby)
        {
            GUILayout.BeginHorizontal();

            // ===== LEFT COLUMN: PLAYERS + LEADER + CHAT =====
            GUILayout.BeginVertical(GUILayout.Width(_windowRect.width * 0.49f - 10f));

            // Player Slots Card
            GUILayout.BeginVertical(_cardStyle);
            GUILayout.Label("Gracze w pokoju", _sectionStyle);

            // Host Slot
            GUILayout.BeginHorizontal();
            GUI.color = new Color(0.35f, 0.58f, 0.95f);
            GUILayout.Label("■", GUILayout.Width(16));
            GUI.color = Color.white;
            GUILayout.Label(s.DisplayHostName + "  (" + RaceNameFor(lobby.HostRaceId) + ")");
            GUILayout.FlexibleSpace();
            GUILayout.Label("HOST", _badgeBlueStyle, GUILayout.Width(64));
            GUILayout.EndHorizontal();

            // Client Slot
            GUILayout.BeginHorizontal();
            GUI.color = new Color(1f, 0.42f, 0.58f);
            GUILayout.Label("■", GUILayout.Width(16));
            GUI.color = Color.white;
            if (s.PeerConnected)
            {
                string cRace = lobby.Mode == MpMode.ArchonCoop ? "Wspólne imperium" : RaceNameFor(lobby.ClientRaceId);
                GUILayout.Label(s.DisplayClientName + "  (" + cRace + ")");
                GUILayout.FlexibleSpace();
                GUILayout.Label(lobby.ClientReady ? "GOTOWY" : "CZEKA", lobby.ClientReady ? _badgeGreenStyle : _badgeWarnStyle, GUILayout.Width(64));
            }
            else
            {
                GUILayout.Label("(Oczekiwanie na gracza...)", _mutedStyle);
            }
            GUILayout.EndHorizontal();

            if (lobby.AiCount > 0)
            {
                int aiDiff = Mathf.Clamp(lobby.AiDifficultyIndex, 0, AiDiffLabels.Length - 1);
                GUILayout.Label("+ " + lobby.AiCount + " AI (" + AiDiffLabels[aiDiff] + ")", _mutedStyle);
            }
            GUILayout.EndVertical();

            // Leader selection Card
            GUILayout.BeginVertical(_cardStyle);
            string leaderTitle = s.IsClient
                ? (lobby.Mode == MpMode.ArchonCoop ? "Lider (wybiera Host)" : "Twój lider")
                : "Twój lider (Host)";
            GUILayout.Label(leaderTitle, _sectionStyle);

            bool canPickRace = !s.IsInMatch && (s.Role != MpRole.Client || lobby.Mode != MpMode.ArchonCoop);
            GUI.enabled = canPickRace;
            int selectedRaceId = s.IsClient ? lobby.ClientRaceId : lobby.HostRaceId;
            List<Race> races = GetSelectableRaces();
            Race selectedRaceObj = null;
            _raceScroll = GUILayout.BeginScrollView(_raceScroll, GUILayout.Height(155));
            foreach (Race r in races)
            {
                bool active = selectedRaceId == r.id;
                if (active) selectedRaceObj = r;
                if (GUILayout.Button(r.name, active ? _tabActiveStyle : _tabStyle, GUILayout.Height(22)))
                {
                    if (!active)
                    {
                        if (s.IsClient)
                        {
                            lobby.ClientRaceId = r.id;
                            ModSettings.LastClientRaceId = r.id;
                            _mgr.SendClientLobbyUpdate();
                        }
                        else
                        {
                            lobby.HostRaceId = r.id;
                            ModSettings.LastHostRaceId = r.id;
                            _mgr.BroadcastLobbyState();
                        }
                    }
                }
            }
            GUILayout.EndScrollView();
            GUI.enabled = true;
            if (selectedRaceObj != null && !string.IsNullOrEmpty(selectedRaceObj.description))
            {
                GUILayout.Label(selectedRaceObj.description, _mutedStyle);
            }
            GUILayout.EndVertical();

            // Lobby Chat Card
            GUILayout.BeginVertical(_cardStyle);
            GUILayout.Label("Czat w lobby", _sectionStyle);
            _chatScroll = GUILayout.BeginScrollView(_chatScroll, GUILayout.Height(90));
            for (int i = 0; i < s.LobbyChat.Count; i++)
            {
                GUILayout.Label(s.LobbyChat[i], _mutedStyle);
            }
            GUILayout.EndScrollView();
            GUILayout.BeginHorizontal();
            GUI.SetNextControlName("LobbyChatInput");
            _chatInput = GUILayout.TextField(_chatInput, 140);
            bool sendEnter = Event.current.type == EventType.KeyDown && (Event.current.keyCode == KeyCode.Return || Event.current.keyCode == KeyCode.KeypadEnter) && GUI.GetNameOfFocusedControl() == "LobbyChatInput";
            if ((GUILayout.Button("Wyślij", _accentBtnStyle, GUILayout.Width(64)) || sendEnter) && !string.IsNullOrEmpty(_chatInput.Trim()))
            {
                _mgr.SendLobbyChat(_chatInput);
                _chatInput = "";
                _chatScroll.y = 99999f;
            }
            GUILayout.EndHorizontal();
            GUILayout.EndVertical();

            GUILayout.EndVertical();

            GUILayout.Space(8);

            // ===== RIGHT COLUMN: MATCH SETTINGS =====
            GUILayout.BeginVertical(_cardStyle);
            bool hostEditable = s.Role != MpRole.Client && !s.IsInMatch;
            bool changed = false;

            GUILayout.Label("Ustawienia meczu", _sectionStyle);
            GUI.enabled = hostEditable;

            MpMode oldMode = lobby.Mode;
            GUILayout.Space(4);
            GUILayout.Label("Tryb rozgrywki:", _mutedStyle);
            if (GUILayout.Button("Archon Co-op (wspólne królestwo vs AI)", lobby.Mode == MpMode.ArchonCoop ? _tabActiveStyle : _tabStyle, GUILayout.Height(25))) lobby.Mode = MpMode.ArchonCoop;
            if (GUILayout.Button("Osobne Imperia — PvP (1v1)", lobby.Mode == MpMode.SeparatePvP ? _tabActiveStyle : _tabStyle, GUILayout.Height(25))) lobby.Mode = MpMode.SeparatePvP;
            if (GUILayout.Button("Osobne Imperia — Sojusz (Co-op vs AI)", lobby.Mode == MpMode.SeparateCoop ? _tabActiveStyle : _tabStyle, GUILayout.Height(25))) lobby.Mode = MpMode.SeparateCoop;
            if (lobby.Mode != oldMode) { changed = true; ModSettings.LastMode = (int)lobby.Mode; }

            GUILayout.Space(8);
            GUILayout.Label("Cel mapy:", _mutedStyle);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < GameModeLabels.Length; i++)
            {
                if (GUILayout.Button(GameModeLabels[i], lobby.GameModeId == i ? _tabActiveStyle : _tabStyle, GUILayout.Height(24)))
                {
                    if (lobby.GameModeId != i) { lobby.GameModeId = i; ModSettings.LastGameModeId = i; changed = true; }
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(8);
            GUILayout.Label("Rozmiar mapy:", _mutedStyle);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < MapSizeValues.Length; i++)
            {
                if (GUILayout.Button(MapSizeLabels[i], lobby.MapSize == MapSizeValues[i] ? _tabActiveStyle : _tabStyle, GUILayout.Height(24)))
                {
                    if (lobby.MapSize != MapSizeValues[i]) { lobby.MapSize = MapSizeValues[i]; ModSettings.LastMapSize = lobby.MapSize; changed = true; }
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Trudność mapy:", GUILayout.Width(105));
            int curDiffIdx = Array.IndexOf(DifficultyValues, lobby.Difficulty);
            if (curDiffIdx < 0) curDiffIdx = 1;
            if (GUILayout.Button("<", _tabStyle, GUILayout.Width(28)))
            {
                curDiffIdx = Mathf.Max(0, curDiffIdx - 1);
                lobby.Difficulty = DifficultyValues[curDiffIdx];
                ModSettings.LastDifficulty = lobby.Difficulty;
                changed = true;
            }
            GUILayout.Label(DifficultyLabels[curDiffIdx], new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter }, GUILayout.Width(96));
            if (GUILayout.Button(">", _tabStyle, GUILayout.Width(28)))
            {
                curDiffIdx = Mathf.Min(DifficultyValues.Length - 1, curDiffIdx + 1);
                lobby.Difficulty = DifficultyValues[curDiffIdx];
                ModSettings.LastDifficulty = lobby.Difficulty;
                changed = true;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Liczba AI:", GUILayout.Width(105));
            int maxAi = lobby.Mode == MpMode.ArchonCoop ? 3 : 2;
            if (lobby.AiCount > maxAi) { lobby.AiCount = maxAi; ModSettings.LastAiCount = lobby.AiCount; changed = true; }
            if (GUILayout.Button("-", _tabStyle, GUILayout.Width(28)))
            {
                lobby.AiCount = Mathf.Max(0, lobby.AiCount - 1);
                ModSettings.LastAiCount = lobby.AiCount;
                changed = true;
            }
            GUILayout.Label(lobby.AiCount.ToString(), new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter }, GUILayout.Width(96));
            if (GUILayout.Button("+", _tabStyle, GUILayout.Width(28)))
            {
                lobby.AiCount = Mathf.Min(maxAi, lobby.AiCount + 1);
                ModSettings.LastAiCount = lobby.AiCount;
                changed = true;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Poziom AI:", GUILayout.Width(105));
            int curAiIdx = Mathf.Clamp(lobby.AiDifficultyIndex, 0, AiDiffLabels.Length - 1);
            if (GUILayout.Button("<", _tabStyle, GUILayout.Width(28)))
            {
                lobby.AiDifficultyIndex = Mathf.Max(0, curAiIdx - 1);
                ModSettings.LastAiDifficultyIndex = lobby.AiDifficultyIndex;
                changed = true;
            }
            GUILayout.Label(AiDiffLabels[Mathf.Clamp(lobby.AiDifficultyIndex, 0, AiDiffLabels.Length - 1)], new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter }, GUILayout.Width(96));
            if (GUILayout.Button(">", _tabStyle, GUILayout.Width(28)))
            {
                lobby.AiDifficultyIndex = Mathf.Min(AiDiffLabels.Length - 1, curAiIdx + 1);
                ModSettings.LastAiDifficultyIndex = lobby.AiDifficultyIndex;
                changed = true;
            }
            GUILayout.EndHorizontal();

            GUILayout.Space(8);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Seed:", GUILayout.Width(48));
            string newSeedText = GUILayout.TextField(_seedText, 12, GUILayout.Width(130));
            if (newSeedText != _seedText)
            {
                _seedText = newSeedText;
                uint parsed;
                if (uint.TryParse(_seedText, out parsed)) { lobby.Seed = parsed; changed = true; }
            }
            if (GUILayout.Button("Losuj", _tabStyle, GUILayout.Width(68)))
            {
                lobby.Seed = (uint)UnityEngine.Random.Range(10000, 99999999);
                _seedText = lobby.Seed.ToString();
                changed = true;
            }
            GUILayout.EndHorizontal();

            if (!s.IsHost && !s.IsInMatch)
            {
                GUILayout.Space(8);
                GUILayout.Label("Ustawienia zmienia Host (podgląd na żywo).", _mutedStyle);
            }

            GUI.enabled = true;

            if (changed && s.IsHost)
            {
                _mgr.BroadcastLobbyState();
            }

            GUILayout.FlexibleSpace();
            GUILayout.EndVertical();

            GUILayout.EndHorizontal();

            // ===== BOTTOM ACTION BAR =====
            GUILayout.Space(6);
            GUILayout.BeginHorizontal();
            if (s.IsHost && !s.IsInMatch)
            {
                GUI.enabled = s.HandshakeComplete;
                if (GUILayout.Button(lobby.ClientReady ? "ROZPOCZNIJ MECZ (Klient GOTOWY)" : "ROZPOCZNIJ MECZ", _greenBtnStyle, GUILayout.Height(36)))
                {
                    _mgr.HostStartMatch();
                }
                GUI.enabled = true;
                GUILayout.Space(8);
                if (GUILayout.Button("Zamknij pokój", _dangerBtnStyle, GUILayout.Width(130), GUILayout.Height(36)))
                {
                    _mgr.Disconnect("Pokój zamknięty przez Hosta");
                }
            }
            else if (s.IsClient && !s.IsInMatch)
            {
                bool ready = lobby.ClientReady;
                if (GUILayout.Button(ready ? "COFNIJ GOTOWOŚĆ" : "JESTEM GOTOWY", ready ? _badgeWarnStyle : _greenBtnStyle, GUILayout.Height(36)))
                {
                    lobby.ClientReady = !ready;
                    _mgr.SendClientLobbyUpdate();
                }
                GUILayout.Space(8);
                if (GUILayout.Button("Opuść pokój", _dangerBtnStyle, GUILayout.Width(130), GUILayout.Height(36)))
                {
                    _mgr.Disconnect("Opuszczono pokój");
                }
            }
            else
            {
                if (GUILayout.Button("Rozłącz z meczem", _dangerBtnStyle, GUILayout.Height(32)))
                {
                    _mgr.Disconnect("Rozłączono przez użytkownika");
                }
            }
            GUILayout.EndHorizontal();
        }

        private string RaceNameFor(int raceId)
        {
            General g = _mgr.GeneralRef;
            if (g != null && g.manageContent != null && g.manageContent.races != null && raceId >= 0 && raceId < g.manageContent.races.Count)
            {
                Race r = g.manageContent.races[raceId];
                if (r != null && !string.IsNullOrEmpty(r.name)) return r.name;
            }
            return "#" + raceId;
        }

        private static string MapSizeLabelFor(int size)
        {
            for (int i = 0; i < MapSizeValues.Length; i++)
            {
                if (MapSizeValues[i] == size) return MapSizeLabels[i];
            }
            return size + "x" + size;
        }

        private List<Race> GetSelectableRaces()
        {
            List<Race> result = new List<Race>();
            General g = _mgr.GeneralRef;
            if (g != null && g.manageContent != null && g.manageContent.races != null)
            {
                for (int i = 0; i < g.manageContent.races.Count; i++)
                {
                    Race r = g.manageContent.races[i];
                    if (r == null || r.selectableByPlayer <= 0) continue;
                    if (r.inDLCs != null && r.inDLCs.Count > 0 && g.manageContent.CheckRaceDLCRequirements(r) <= 0) continue;
                    result.Add(r);
                }
            }
            return result;
        }
    }
}
