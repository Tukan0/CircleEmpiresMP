using System;
using System.Collections.Generic;
using CircleEmpiresMP.Protocol;
using UnityEngine;

namespace CircleEmpiresMP.Plugin
{
    public class LobbyUI
    {
        private const int MainWindowId = 481516;
        private const int TooltipWindowId = 481517;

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
        private Rect _windowRect = new Rect(100, 40, 860, 620);
        private Vector2 _raceScroll;
        private Vector2 _browserScroll;
        private Vector2 _chatScroll;
        private bool _wasInMainMenu;
        private bool _wasBrowsing;
        private bool _stylesReady;
        private float _lastNickSyncTime;
        private string _lastSyncedNick = "";

        // Hover tooltip tracking (cleared inside DrawWindow Repaint, rendered as top-most window)
        private Race _hoveredRace;
        private Vector2 _hoverScreenPos;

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
        private GUIStyle _tileNameStyle;
        private GUIStyle _tooltipBoxStyle;
        private GUIStyle _tooltipTitleStyle;
        private GUIStyle _tooltipBodyStyle;
        private GUIStyle _tooltipPerkStyle;
        private GUIStyle _tooltipStatStyle;

        private Texture2D _texBg;
        private Texture2D _texCard;
        private Texture2D _texTile;
        private Texture2D _texTileHover;
        private Texture2D _texTileSelected;
        private Texture2D _texTooltipBg;
        private Texture2D _texBorderGold;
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

        private static readonly Color[] SlotColors =
        {
            new Color(0.35f, 0.58f, 0.95f), // P4 Host - blue
            new Color(1.00f, 0.42f, 0.58f), // P5 - pink
            new Color(0.76f, 0.44f, 1.00f), // P6 - purple
            new Color(0.18f, 0.80f, 0.74f)  // P7 - teal
        };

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

            _texBg = MakeTex(new Color(0.10f, 0.12f, 0.16f, 0.98f));
            _texCard = MakeTex(new Color(0.15f, 0.18f, 0.24f, 0.96f));
            _texTile = MakeTex(new Color(0.19f, 0.22f, 0.29f, 0.96f));
            _texTileHover = MakeTex(new Color(0.25f, 0.30f, 0.40f, 1f));
            _texTileSelected = MakeTex(new Color(0.18f, 0.40f, 0.76f, 1f));
            _texTooltipBg = MakeTex(new Color(0.06f, 0.08f, 0.12f, 0.98f));
            _texBorderGold = MakeTex(new Color(0.92f, 0.76f, 0.32f, 0.95f));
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
            _mutedStyle.wordWrap = true;
            _mutedStyle.normal.textColor = new Color(0.68f, 0.72f, 0.80f);

            _tileNameStyle = new GUIStyle(GUI.skin.label);
            _tileNameStyle.fontSize = 10;
            _tileNameStyle.alignment = TextAnchor.UpperCenter;
            _tileNameStyle.wordWrap = true;
            _tileNameStyle.normal.textColor = new Color(0.94f, 0.96f, 1f);

            _tooltipBoxStyle = new GUIStyle(GUI.skin.box);
            _tooltipBoxStyle.normal.background = _texTooltipBg;
            _tooltipBoxStyle.padding = new RectOffset(0, 0, 0, 0);
            _tooltipBoxStyle.margin = new RectOffset(0, 0, 0, 0);

            _tooltipTitleStyle = new GUIStyle(GUI.skin.label);
            _tooltipTitleStyle.fontSize = 14;
            _tooltipTitleStyle.fontStyle = FontStyle.Bold;
            _tooltipTitleStyle.normal.textColor = new Color(1f, 0.88f, 0.45f);
            _tooltipTitleStyle.wordWrap = true;

            _tooltipBodyStyle = new GUIStyle(GUI.skin.label);
            _tooltipBodyStyle.fontSize = 11;
            _tooltipBodyStyle.wordWrap = true;
            _tooltipBodyStyle.normal.textColor = new Color(0.90f, 0.92f, 0.96f);

            _tooltipPerkStyle = new GUIStyle(GUI.skin.label);
            _tooltipPerkStyle.fontSize = 11;
            _tooltipPerkStyle.wordWrap = true;
            _tooltipPerkStyle.fontStyle = FontStyle.Bold;
            _tooltipPerkStyle.normal.textColor = new Color(0.50f, 0.90f, 1f);

            _tooltipStatStyle = new GUIStyle(GUI.skin.label);
            _tooltipStatStyle.fontSize = 11;
            _tooltipStatStyle.wordWrap = true;
            _tooltipStatStyle.normal.textColor = new Color(0.68f, 0.95f, 0.65f);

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
            if (!_visible)
            {
                _hoveredRace = null;
            }
            else
            {
                _seedText = _mgr.Session.Lobby.Seed.ToString();
            }
            if (_mgr.InputBlocker != null) _mgr.InputBlocker.SyncState();
        }

        public void Draw()
        {
            if (!_visible) return;
            EnsureStyles();

            float targetW = Mathf.Min(860f, Screen.width - 16f);
            float targetH = Mathf.Min(620f, Screen.height - 16f);
            if (_windowRect.width != targetW || _windowRect.height != targetH)
            {
                _windowRect.width = targetW;
                _windowRect.height = targetH;
                _windowRect.x = Mathf.Max(8f, (Screen.width - targetW) * 0.5f);
                _windowRect.y = Mathf.Max(8f, (Screen.height - targetH) * 0.5f);
            }
            _windowRect.x = Mathf.Clamp(_windowRect.x, 4f, Mathf.Max(4f, Screen.width - _windowRect.width - 4f));
            _windowRect.y = Mathf.Clamp(_windowRect.y, 4f, Mathf.Max(4f, Screen.height - _windowRect.height - 4f));

            _windowRect = GUILayout.Window(MainWindowId, _windowRect, DrawWindow, "Circle Empires MP v" + Plugin.PluginVersion + " — Lobby [F8]", _windowStyle);

            if (_hoveredRace != null)
            {
                DrawHoveredRaceTooltip(_hoveredRace, _hoverScreenPos);
            }
        }

        private void DrawWindow(int id)
        {
            if (Event.current.type == EventType.Repaint)
            {
                _hoveredRace = null;
            }
            SessionState s = _mgr.Session;
            LobbyStatePacket lobby = s.Lobby;

            GUILayout.BeginVertical();

            // ===== HEADER BAR =====
            GUILayout.BeginHorizontal(_cardStyle);
            GUILayout.Label("Circle Empires MP", _titleStyle, GUILayout.Width(160));
            GUILayout.Label("Nick:", GUILayout.Width(36));
            string editedNick = GUILayout.TextField(_playerNameText, 20, GUILayout.Width(140));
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
            GUI.DragWindow(new Rect(0, 0, _windowRect.width, 22));
        }

        private void DrawPreLobby(SessionState s, LobbyStatePacket lobby)
        {
            if (s.CanReconnect && !string.IsNullOrEmpty(s.LastConnectedIp))
            {
                GUILayout.BeginHorizontal(_cardStyle);
                GUILayout.Label("Ostatni mecz nadal może trwać (" + s.LastConnectedIp + ":" + s.LastConnectedPort + ").", _sectionStyle);
                GUILayout.FlexibleSpace();
                if (GUILayout.Button("Wróć do gry", _greenBtnStyle, GUILayout.Width(130), GUILayout.Height(28)))
                {
                    _mgr.ReconnectClient();
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(4);
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Znajdź grę (LAN / Radmin VPN / ZeroTier)", _preLobbyTab == 0 ? _tabActiveStyle : _tabStyle, GUILayout.Height(30)))
            {
                _preLobbyTab = 0;
            }
            if (GUILayout.Button("Stwórz pokój (Host — do 4 graczy)", _preLobbyTab == 1 ? _tabActiveStyle : _tabStyle, GUILayout.Height(30)))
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
            _browserScroll = GUILayout.BeginScrollView(_browserScroll, GUILayout.Height(340));
            if (games.Count == 0)
            {
                GUILayout.Space(95);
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
                    string modeShort = g.Mode == MpMode.ArchonCoop ? "Archon Co-op" : (g.Mode == MpMode.SeparatePvP ? "PvP FFA" : "Sojusz Co-op");
                    string sizeShort = MapSizeLabelFor(g.MapSize);
                    string verWarn = g.ProtocolVersion != ProtocolConstants.ProtocolVersion ? "  [INNA WERSJA PROTOK. v" + g.ProtocolVersion + "!]" : "";
                    GUILayout.Label(modeShort + "  |  " + sizeShort + "  |  AI: " + g.AiCount + "  |  " + g.HostIp + ":" + g.TcpPort + verWarn, _mutedStyle);
                    GUILayout.EndVertical();

                    GUILayout.FlexibleSpace();
                    bool canReconnect = g.InMatch && g.PlayerCount < g.MaxPlayers && g.ProtocolVersion == ProtocolConstants.ProtocolVersion;
                    bool canJoin = (!g.InMatch || canReconnect) && g.PlayerCount < g.MaxPlayers && g.ProtocolVersion == ProtocolConstants.ProtocolVersion;
                    string stateLabel = canReconnect
                        ? ("POWRÓT " + g.PlayerCount + "/" + g.MaxPlayers)
                        : (g.InMatch ? "W TRAKCIE" : (g.PlayerCount + "/" + g.MaxPlayers));
                    GUILayout.Label(stateLabel, (g.InMatch && !canReconnect) || g.PlayerCount >= g.MaxPlayers ? _badgeWarnStyle : _badgeBlueStyle, GUILayout.Width(86), GUILayout.Height(24));
                    GUILayout.Space(6);

                    GUI.enabled = canJoin;
                    if (GUILayout.Button(canReconnect ? "Wróć" : "Dołącz", _greenBtnStyle, GUILayout.Width(80), GUILayout.Height(30)))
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
            GUILayout.Label("Konfiguracja pokoju (do " + ProtocolConstants.MaxHumanPlayers + " graczy)", _sectionStyle);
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
            GUILayout.Label("Twoje adresy IP (wyślij znajomym, jeśli auto-wykrywanie nie działa):", _sectionStyle);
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

            GUILayout.Space(18);
            if (GUILayout.Button("UTWÓRZ POKÓJ (HOST)", _greenBtnStyle, GUILayout.Height(40)))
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
            List<LobbyPlayerSlot> players = lobby.Players != null && lobby.Players.Count > 0
                ? lobby.Players
                : BuildFallbackSlots(s, lobby);

            GUILayout.BeginHorizontal();

            // ===== LEFT COLUMN: PLAYERS + LEADER PORTRAITS + CHAT =====
            float leftWidth = _windowRect.width * 0.53f - 10f;
            GUILayout.BeginVertical(GUILayout.Width(leftWidth));

            // Player Slots Card (up to 4 human players)
            GUILayout.BeginVertical(_cardStyle);
            GUILayout.Label("Gracze w pokoju (" + players.Count + "/" + ProtocolConstants.MaxHumanPlayers + ")", _sectionStyle);

            for (int i = 0; i < players.Count; i++)
            {
                LobbyPlayerSlot slot = players[i];
                if (slot == null) continue;
                int colorIdx = Mathf.Clamp(i, 0, SlotColors.Length - 1);
                if (lobby.Mode != MpMode.ArchonCoop && slot.PlayerId >= ProtocolConstants.FirstActivePlayerId)
                {
                    colorIdx = Mathf.Clamp(slot.PlayerId - ProtocolConstants.FirstActivePlayerId, 0, SlotColors.Length - 1);
                }

                Race slotRace = FindRaceById(lobby.Mode == MpMode.ArchonCoop ? lobby.HostRaceId : slot.RaceId);

                GUILayout.BeginHorizontal(GUILayout.Height(26f));

                GUI.color = SlotColors[colorIdx];
                GUILayout.Label("■", GUILayout.Width(14));
                GUI.color = Color.white;

                Rect iconRect = GUILayoutUtility.GetRect(22f, 22f, GUILayout.Width(22f), GUILayout.Height(22f));
                if (Event.current.type == EventType.Repaint)
                {
                    DrawSprite(iconRect, slotRace != null ? slotRace.sprite : null);
                }
                GUILayout.Space(4);

                string raceLabel = lobby.Mode == MpMode.ArchonCoop && !slot.IsHost
                    ? "Wspólne imperium"
                    : (slotRace != null ? slotRace.name : ("#" + slot.RaceId));
                string pingPart = (!slot.IsHost && slot.PingMs > 0) ? (" • " + slot.PingMs + "ms") : "";
                GUILayout.Label(slot.Name + "  (" + raceLabel + ")" + pingPart);
                GUILayout.FlexibleSpace();

                if (slot.IsHost)
                {
                    GUILayout.Label("HOST", _badgeBlueStyle, GUILayout.Width(60));
                }
                else
                {
                    GUILayout.Label(slot.Ready ? "GOTOWY" : "CZEKA", slot.Ready ? _badgeGreenStyle : _badgeWarnStyle, GUILayout.Width(60));
                    if (s.IsHost && !s.IsInMatch)
                    {
                        GUILayout.Space(3);
                        if (GUILayout.Button("X", _dangerBtnStyle, GUILayout.Width(22), GUILayout.Height(20)))
                        {
                            _mgr.KickPeer(slot.PeerId);
                        }
                    }
                }
                GUILayout.EndHorizontal();

                if (Event.current.type == EventType.Repaint && slotRace != null && GUILayoutUtility.GetLastRect().Contains(Event.current.mousePosition))
                {
                    _hoveredRace = slotRace;
                    _hoverScreenPos = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
                }
            }

            if (players.Count < ProtocolConstants.MaxHumanPlayers)
            {
                GUILayout.Label("Wolne miejsca dla graczy: " + (ProtocolConstants.MaxHumanPlayers - players.Count) + " (można dołączyć przez LAN/VPN lub IP)", _mutedStyle);
            }
            if (lobby.AiCount > 0)
            {
                int aiDiff = Mathf.Clamp(lobby.AiDifficultyIndex, 0, AiDiffLabels.Length - 1);
                GUILayout.Label("+ " + lobby.AiCount + " AI (" + AiDiffLabels[aiDiff] + ")", _mutedStyle);
            }
            GUILayout.EndVertical();

            // Leader Portrait Grid Card
            GUILayout.BeginVertical(_cardStyle);
            string leaderTitle = s.IsClient
                ? (lobby.Mode == MpMode.ArchonCoop ? "Lider (wybiera Host — najedź dla opisu)" : "Twój lider (najedź dla opisu)")
                : "Twój lider (Host — najedź dla opisu)";
            GUILayout.Label(leaderTitle, _sectionStyle);

            bool canPickRace = !s.IsInMatch && (s.Role != MpRole.Client || lobby.Mode != MpMode.ArchonCoop);
            int selectedRaceId = s.IsClient ? lobby.ClientRaceId : lobby.HostRaceId;
            List<Race> races = GetSelectableRaces();

            const int cols = 4;
            float tileW = Mathf.Floor((leftWidth - 46f) / cols);
            float tileH = 82f;
            Race selectedRaceObj = null;
            _raceScroll = GUILayout.BeginScrollView(_raceScroll, GUILayout.Height(192));
            for (int i = 0; i < races.Count; i += cols)
            {
                GUILayout.BeginHorizontal();
                for (int c = 0; c < cols; c++)
                {
                    int idx = i + c;
                    if (idx < races.Count)
                    {
                        Race r = races[idx];
                        bool active = selectedRaceId == r.id;
                        if (active) selectedRaceObj = r;
                        Rect tileRect = GUILayoutUtility.GetRect(tileW, tileH, GUILayout.Width(tileW), GUILayout.Height(tileH));
                        bool hovered = tileRect.Contains(Event.current.mousePosition);

                        if (Event.current.type == EventType.Repaint)
                        {
                            if (hovered)
                            {
                                _hoveredRace = r;
                                _hoverScreenPos = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
                            }

                            GUI.DrawTexture(tileRect, active ? _texTileSelected : (hovered ? _texTileHover : _texTile));
                            if (active)
                            {
                                DrawRectOutline(tileRect, _texBorderGold, 2f);
                            }

                            Rect portraitRect = new Rect(tileRect.x + (tileRect.width - 46f) * 0.5f, tileRect.y + 4f, 46f, 46f);
                            DrawSprite(portraitRect, r.sprite);

                            Rect nameRect = new Rect(tileRect.x + 2f, tileRect.y + 52f, tileRect.width - 4f, 28f);
                            GUI.Label(nameRect, r.name, _tileNameStyle);
                        }

                        if (canPickRace && Event.current.type == EventType.MouseDown && Event.current.button == 0 && hovered)
                        {
                            Event.current.Use();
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
                    else
                    {
                        GUILayout.Space(tileW);
                    }
                    if (c < cols - 1) GUILayout.Space(4);
                }
                GUILayout.EndHorizontal();
                GUILayout.Space(4);
            }
            GUILayout.EndScrollView();
            if (selectedRaceObj != null)
            {
                string previewText = selectedRaceObj.name;
                if (!string.IsNullOrEmpty(selectedRaceObj.description)) previewText += " — " + selectedRaceObj.description;
                if (!string.IsNullOrEmpty(selectedRaceObj.perkDescription)) previewText += " | " + selectedRaceObj.perkDescription;
                GUILayout.Label(previewText, _mutedStyle, GUILayout.Height(32f));
            }
            GUILayout.EndVertical();

            // Lobby Chat Card
            GUILayout.BeginVertical(_cardStyle);
            GUILayout.Label("Czat w lobby", _sectionStyle);
            _chatScroll = GUILayout.BeginScrollView(_chatScroll, GUILayout.Height(78));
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
            if (GUILayout.Button("Osobne Imperia — PvP (2–4 graczy FFA)", lobby.Mode == MpMode.SeparatePvP ? _tabActiveStyle : _tabStyle, GUILayout.Height(25))) lobby.Mode = MpMode.SeparatePvP;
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
            int maxAi = AllianceRules.GetMaxAiCount(lobby.Mode, Math.Max(1, players.Count));
            if (lobby.AiCount > maxAi) { lobby.AiCount = maxAi; ModSettings.LastAiCount = lobby.AiCount; changed = true; }
            if (GUILayout.Button("-", _tabStyle, GUILayout.Width(28)))
            {
                lobby.AiCount = Mathf.Max(0, lobby.AiCount - 1);
                ModSettings.LastAiCount = lobby.AiCount;
                changed = true;
            }
            GUILayout.Label(lobby.AiCount + " / " + maxAi, new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter }, GUILayout.Width(96));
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
                int connectedClients = s.HandshakeClientsCount;
                int readyClients = s.ReadyClientsCount;
                GUI.enabled = connectedClients >= 1;
                string startLabel = connectedClients == 0
                    ? "OCZEKIWANIE NA GRACZY..."
                    : ("ROZPOCZNIJ MECZ (" + readyClients + "/" + connectedClients + " gotowych)");
                if (GUILayout.Button(startLabel, _greenBtnStyle, GUILayout.Height(36)))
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
                if (GUILayout.Button("Wyjdź do menu głównego", _dangerBtnStyle, GUILayout.Height(32)))
                {
                    if (s.IsClient)
                    {
                        _mgr.Disconnect("Opuszczono mecz — możesz wrócić.", preserveReconnect: true);
                        _mgr.CleanupWorldToMainMenu(openLobby: true);
                    }
                    else
                    {
                        _mgr.ReturnToMainMenu(keepRoomConnected: false, openLobby: true, disconnectReason: "Host zakończył mecz.");
                    }
                }
            }
            GUILayout.EndHorizontal();
        }

        private void DrawHoveredRaceTooltip(Race r, Vector2 screenPos)
        {
            const float tipW = 320f;
            const float pad = 10f;
            const float innerW = tipW - pad * 2f;

            string desc = !string.IsNullOrEmpty(r.description) ? r.description : "";
            string perk = !string.IsNullOrEmpty(r.perkDescription) ? r.perkDescription : "";
            string stats = FormatRaceBonuses(r);

            float headerH = 54f;
            float descH = string.IsNullOrEmpty(desc) ? 0f : _tooltipBodyStyle.CalcHeight(new GUIContent(desc), innerW) + 6f;
            float perkH = string.IsNullOrEmpty(perk) ? 0f : _tooltipPerkStyle.CalcHeight(new GUIContent(perk), innerW) + 6f;
            float statsH = string.IsNullOrEmpty(stats) ? 0f : _tooltipStatStyle.CalcHeight(new GUIContent(stats), innerW) + 4f;
            float tipH = pad * 2f + headerH + descH + perkH + statsH + 6f;

            float x = screenPos.x + 18f;
            float y = screenPos.y + 18f;
            if (x + tipW > Screen.width - 8f) x = screenPos.x - tipW - 14f;
            if (y + tipH > Screen.height - 8f) y = Screen.height - tipH - 8f;
            x = Mathf.Clamp(x, 6f, Mathf.Max(6f, Screen.width - tipW - 6f));
            y = Mathf.Clamp(y, 6f, Mathf.Max(6f, Screen.height - tipH - 6f));

            Rect tipRect = new Rect(x, y, tipW, tipH);
            GUI.Window(TooltipWindowId, tipRect, id =>
            {
                Rect full = new Rect(0, 0, tipRect.width, tipRect.height);
                GUI.DrawTexture(full, _texTooltipBg);
                DrawRectOutline(full, _texBorderGold, 1.5f);

                float cy = pad;
                Rect portRect = new Rect(pad, cy, 48f, 48f);
                DrawSprite(portRect, r.sprite);
                GUI.Label(new Rect(pad + 56f, cy + 6f, innerW - 56f, 40f), r.name, _tooltipTitleStyle);
                cy += headerH;

                if (!string.IsNullOrEmpty(desc))
                {
                    float h = _tooltipBodyStyle.CalcHeight(new GUIContent(desc), innerW);
                    GUI.Label(new Rect(pad, cy, innerW, h + 2f), desc, _tooltipBodyStyle);
                    cy += h + 6f;
                }
                if (!string.IsNullOrEmpty(perk))
                {
                    float h = _tooltipPerkStyle.CalcHeight(new GUIContent(perk), innerW);
                    GUI.Label(new Rect(pad, cy, innerW, h + 2f), perk, _tooltipPerkStyle);
                    cy += h + 6f;
                }
                if (!string.IsNullOrEmpty(stats))
                {
                    float h = _tooltipStatStyle.CalcHeight(new GUIContent(stats), innerW);
                    GUI.Label(new Rect(pad, cy, innerW, h + 2f), stats, _tooltipStatStyle);
                }
            }, "", _tooltipBoxStyle);
            GUI.BringWindowToFront(TooltipWindowId);
        }

        private static string FormatRaceBonuses(Race r)
        {
            List<string> lines = new List<string>();
            if (r.startResourceBonuses != null && r.startResourceBonuses.Count >= 3)
            {
                List<string> res = new List<string>();
                if (r.startResourceBonuses[0] != 0) res.Add("Drewno " + Signed(r.startResourceBonuses[0]));
                if (r.startResourceBonuses[1] != 0) res.Add("Jedzenie " + Signed(r.startResourceBonuses[1]));
                if (r.startResourceBonuses[2] != 0) res.Add("Złoto " + Signed(r.startResourceBonuses[2]));
                if (res.Count > 0) lines.Add("Startowe zasoby: " + string.Join(", ", res.ToArray()));
            }

            List<string> mults = new List<string>();
            if (r.workSpeedFactor != 1000 && r.workSpeedFactor > 0) mults.Add("Praca: " + (r.workSpeedFactor / 10) + "%");
            if (r.killLootFactor != 1000 && r.killLootFactor > 0) mults.Add("Łup: " + (r.killLootFactor / 10) + "%");
            if (r.techPriceFactor != 1000 && r.techPriceFactor > 0) mults.Add("Koszt tech.: " + (r.techPriceFactor / 10) + "%");
            if (mults.Count > 0) lines.Add(string.Join("  |  ", mults.ToArray()));

            if (r.startThings != null && r.startThings.Count > 0)
            {
                List<string> units = new List<string>();
                for (int i = 0; i < r.startThings.Count && units.Count < 4; i++)
                {
                    ThingPack tp = r.startThings[i];
                    if (tp == null || tp.thingType == null || string.IsNullOrEmpty(tp.thingType.name)) continue;
                    string cnt = tp.countMin == tp.countMax ? tp.countMin.ToString() : (tp.countMin + "-" + tp.countMax);
                    units.Add(cnt + "x " + tp.thingType.name);
                }
                if (units.Count > 0) lines.Add("Start: " + string.Join(", ", units.ToArray()));
            }

            return string.Join("\n", lines.ToArray());
        }

        private static string Signed(int v) => v > 0 ? ("+" + v) : v.ToString();

        private static void DrawSprite(Rect dest, Sprite sp)
        {
            if (sp == null || sp.texture == null)
            {
                GUI.Box(dest, "?");
                return;
            }
            Texture2D tex = sp.texture;
            if (tex.width <= 0 || tex.height <= 0)
            {
                GUI.Box(dest, "?");
                return;
            }
            Rect tr = sp.textureRect;
            if (tr.width <= 0 || tr.height <= 0)
            {
                GUI.DrawTexture(dest, tex, ScaleMode.ScaleToFit, true);
                return;
            }

            float aspect = tr.width / tr.height;
            float drawW = dest.width;
            float drawH = dest.height;
            if (drawW / drawH > aspect) drawW = drawH * aspect;
            else drawH = drawW / aspect;
            Rect fit = new Rect(dest.x + (dest.width - drawW) * 0.5f, dest.y + (dest.height - drawH) * 0.5f, drawW, drawH);
            Rect uv = new Rect(tr.x / tex.width, tr.y / tex.height, tr.width / tex.width, tr.height / tex.height);
            GUI.DrawTextureWithTexCoords(fit, tex, uv, true);
        }

        private static void DrawRectOutline(Rect r, Texture2D tex, float t)
        {
            GUI.DrawTexture(new Rect(r.x, r.y, r.width, t), tex);
            GUI.DrawTexture(new Rect(r.x, r.yMax - t, r.width, t), tex);
            GUI.DrawTexture(new Rect(r.x, r.y, t, r.height), tex);
            GUI.DrawTexture(new Rect(r.xMax - t, r.y, t, r.height), tex);
        }

        private static List<LobbyPlayerSlot> BuildFallbackSlots(SessionState s, LobbyStatePacket lobby)
        {
            List<LobbyPlayerSlot> list = new List<LobbyPlayerSlot>();
            list.Add(new LobbyPlayerSlot
            {
                PeerId = 0,
                PlayerId = ProtocolConstants.HostPlayerId,
                Name = s.DisplayHostName,
                RaceId = lobby.HostRaceId,
                Ready = true,
                IsHost = true
            });
            if (s.PeerConnected && !string.IsNullOrEmpty(s.DisplayClientName))
            {
                list.Add(new LobbyPlayerSlot
                {
                    PeerId = 1,
                    PlayerId = AllianceRules.GetPlayerIdForSlot(lobby.Mode, 1),
                    Name = s.DisplayClientName,
                    RaceId = lobby.ClientRaceId,
                    Ready = lobby.ClientReady,
                    IsHost = false
                });
            }
            return list;
        }

        private Race FindRaceById(int raceId)
        {
            General g = _mgr.GeneralRef;
            if (g != null && g.manageContent != null && g.manageContent.races != null && raceId >= 0 && raceId < g.manageContent.races.Count)
            {
                return g.manageContent.races[raceId];
            }
            return null;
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
