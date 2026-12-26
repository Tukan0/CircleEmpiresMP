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
        private int _roleTab; // 0 = Host, 1 = Join
        private string _hostPortText = ProtocolConstants.DefaultPort.ToString();
        private string _joinIpText = "127.0.0.1";
        private string _joinPortText = ProtocolConstants.DefaultPort.ToString();
        private string _playerNameText = "Player";
        private string _seedText = "123456";
        private Rect _windowRect = new Rect(20, 20, 420, 500);
        private Vector2 _raceScroll;
        private bool _wasInMainMenu;

        private static readonly string[] MapSizeLabels = { "XS (2x2)", "S (3x3)", "M (4x4)", "L (5x5)", "XL (7x7)" };
        private static readonly int[] MapSizeValues = { 2, 3, 4, 5, 7 };
        private static readonly string[] GameModeLabels = { "Monster Hunt", "Full Conquest", "Imperial Conflict" };
        private static readonly int[] DifficultyValues = { 1000, 1600, 2200, 4000, 6000, 12000 };
        private static readonly string[] DifficultyLabels = { "Easy", "Normal", "Hard", "Extreme", "Nightmare", "Impossible" };

        public bool IsVisible => _visible;

        public LobbyUI(MultiplayerManager mgr)
        {
            _mgr = mgr;
            _playerNameText = Environment.UserName ?? "Player";
            if (_playerNameText.Length > 16) _playerNameText = _playerNameText.Substring(0, 16);
        }

        public void Update()
        {
            if (Input.GetKeyDown(KeyCode.F8))
            {
                _visible = !_visible;
                _userToggledClosed = !_visible;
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
        }

        public void SetVisible(bool visible)
        {
            _visible = visible;
            _userToggledClosed = !visible;
        }

        public void Draw()
        {
            if (!_visible) return;
            _windowRect.width = Mathf.Min(430f, Screen.width - 20f);
            _windowRect.height = Mathf.Min(520f, Screen.height - 20f);
            _windowRect.x = Mathf.Clamp(_windowRect.x, 5f, Mathf.Max(5f, Screen.width - _windowRect.width - 5f));
            _windowRect.y = Mathf.Clamp(_windowRect.y, 5f, Mathf.Max(5f, Screen.height - _windowRect.height - 5f));
            _windowRect = GUILayout.Window(481516, _windowRect, DrawWindow, "Circle Empires MP Lobby [F8]");
        }

        private void DrawWindow(int id)
        {
            SessionState s = _mgr.Session;
            LobbyStatePacket lobby = s.Lobby;

            GUILayout.BeginVertical();

            // Status bar
            GUILayout.BeginHorizontal("box");
            GUILayout.Label("Status: " + s.StatusText + (s.PeerConnected ? " | Ping: " + s.PingMs + "ms" : ""));
            if (GUILayout.Button("Hide", GUILayout.Width(50)))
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

            // Player Name
            GUILayout.BeginHorizontal();
            GUILayout.Label("Nick:", GUILayout.Width(50));
            _playerNameText = GUILayout.TextField(_playerNameText, 20);
            GUILayout.EndHorizontal();

            // Connection controls
            if (s.Role == MpRole.None)
            {
                GUILayout.BeginHorizontal();
                if (GUILayout.Toggle(_roleTab == 0, "Host (Server)", "Button")) _roleTab = 0;
                if (GUILayout.Toggle(_roleTab == 1, "Join (IP:Port)", "Button")) _roleTab = 1;
                GUILayout.EndHorizontal();

                if (_roleTab == 0)
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("Port:", GUILayout.Width(50));
                    _hostPortText = GUILayout.TextField(_hostPortText, 6, GUILayout.Width(80));
                    if (GUILayout.Button("Start Hosting"))
                    {
                        int port;
                        if (!int.TryParse(_hostPortText, out port) || port <= 0 || port > 65535) port = ProtocolConstants.DefaultPort;
                        uint sd;
                        if (!uint.TryParse(_seedText, out sd)) sd = (uint)UnityEngine.Random.Range(10000, 99999999);
                        lobby.Seed = sd;
                        lobby.HostName = _playerNameText;
                        _mgr.StartHost(port);
                    }
                    GUILayout.EndHorizontal();
                }
                else
                {
                    GUILayout.BeginHorizontal();
                    GUILayout.Label("IP:", GUILayout.Width(28));
                    _joinIpText = GUILayout.TextField(_joinIpText, 45);
                    GUILayout.Label("Port:", GUILayout.Width(36));
                    _joinPortText = GUILayout.TextField(_joinPortText, 6, GUILayout.Width(60));
                    GUILayout.EndHorizontal();
                    if (GUILayout.Button("Connect"))
                    {
                        int port;
                        if (!int.TryParse(_joinPortText, out port) || port <= 0 || port > 65535) port = ProtocolConstants.DefaultPort;
                        _mgr.StartClient(_joinIpText.Trim(), port, _playerNameText);
                    }
                }
            }
            else
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Role: " + s.Role + (s.PeerConnected ? " (Peer connected)" : " (Waiting for peer...)"));
                if (GUILayout.Button(s.IsHost ? "Stop Hosting" : "Disconnect", GUILayout.Width(110)))
                {
                    _mgr.Disconnect("Closed by user");
                }
                GUILayout.EndHorizontal();
            }

            GUILayout.Space(6);

            bool hostEditable = s.Role != MpRole.Client;
            bool changed = false;

            // Multiplayer Mode
            GUILayout.Label("Tryb gry (MP Mode):", GUI.skin.box);
            MpMode oldMode = lobby.Mode;
            GUI.enabled = hostEditable && !s.IsInMatch;
            if (GUILayout.Toggle(lobby.Mode == MpMode.ArchonCoop, "1. Archon Co-op (Wspólne Imperium vs AI)")) lobby.Mode = MpMode.ArchonCoop;
            if (GUILayout.Toggle(lobby.Mode == MpMode.SeparatePvP, "2a. Osobne Imperia — PvP (1v1)")) lobby.Mode = MpMode.SeparatePvP;
            if (GUILayout.Toggle(lobby.Mode == MpMode.SeparateCoop, "2b. Osobne Imperia — Sojusz (Co-op vs AI)")) lobby.Mode = MpMode.SeparateCoop;
            if (lobby.Mode != oldMode) changed = true;

            // Match settings
            GUILayout.Space(4);
            GUILayout.BeginHorizontal();
            GUILayout.Label("Tryb mapy:", GUILayout.Width(80));
            for (int i = 0; i < GameModeLabels.Length; i++)
            {
                if (GUILayout.Toggle(lobby.GameModeId == i, GameModeLabels[i], "Button"))
                {
                    if (lobby.GameModeId != i) { lobby.GameModeId = i; changed = true; }
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Mapa:", GUILayout.Width(50));
            for (int i = 0; i < MapSizeValues.Length; i++)
            {
                if (GUILayout.Toggle(lobby.MapSize == MapSizeValues[i], MapSizeLabels[i], "Button"))
                {
                    if (lobby.MapSize != MapSizeValues[i]) { lobby.MapSize = MapSizeValues[i]; changed = true; }
                }
            }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Trudność:", GUILayout.Width(70));
            int curDiffIdx = Array.IndexOf(DifficultyValues, lobby.Difficulty);
            if (curDiffIdx < 0) curDiffIdx = 1;
            if (GUILayout.Button("<", GUILayout.Width(28)))
            {
                curDiffIdx = Mathf.Max(0, curDiffIdx - 1);
                lobby.Difficulty = DifficultyValues[curDiffIdx];
                changed = true;
            }
            GUILayout.Label(DifficultyLabels[curDiffIdx], GUILayout.Width(90));
            if (GUILayout.Button(">", GUILayout.Width(28)))
            {
                curDiffIdx = Mathf.Min(DifficultyValues.Length - 1, curDiffIdx + 1);
                lobby.Difficulty = DifficultyValues[curDiffIdx];
                changed = true;
            }
            GUILayout.Label("AI:", GUILayout.Width(25));
            int maxAi = lobby.Mode == MpMode.ArchonCoop ? 3 : 2;
            if (lobby.AiCount > maxAi) { lobby.AiCount = maxAi; changed = true; }
            if (GUILayout.Button("-", GUILayout.Width(24))) { lobby.AiCount = Mathf.Max(0, lobby.AiCount - 1); changed = true; }
            GUILayout.Label(lobby.AiCount.ToString(), GUILayout.Width(18));
            if (GUILayout.Button("+", GUILayout.Width(24))) { lobby.AiCount = Mathf.Min(maxAi, lobby.AiCount + 1); changed = true; }
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            GUILayout.Label("Seed:", GUILayout.Width(45));
            string newSeedText = GUILayout.TextField(_seedText, 12, GUILayout.Width(110));
            if (newSeedText != _seedText)
            {
                _seedText = newSeedText;
                uint parsed;
                if (uint.TryParse(_seedText, out parsed)) { lobby.Seed = parsed; changed = true; }
            }
            if (GUILayout.Button("Random", GUILayout.Width(70)))
            {
                lobby.Seed = (uint)UnityEngine.Random.Range(10000, 99999999);
                _seedText = lobby.Seed.ToString();
                changed = true;
            }
            GUILayout.EndHorizontal();
            GUI.enabled = true;

            // Leader selection
            GUILayout.Space(6);
            string leaderTitle = s.IsClient
                ? (lobby.Mode == MpMode.ArchonCoop ? "Lider wspólnego imperium (wybiera Host):" : "Twój lider (Client):")
                : "Twój lider (Host):";
            GUILayout.Label(leaderTitle);

            bool canPickRace = !s.IsInMatch && (s.Role != MpRole.Client || lobby.Mode != MpMode.ArchonCoop);
            GUI.enabled = canPickRace;
            int selectedRaceId = s.IsClient ? lobby.ClientRaceId : lobby.HostRaceId;
            List<Race> races = GetSelectableRaces();
            _raceScroll = GUILayout.BeginScrollView(_raceScroll, GUILayout.Height(115));
            foreach (Race r in races)
            {
                if (GUILayout.Toggle(selectedRaceId == r.id, r.id + ". " + r.name, "Button"))
                {
                    if (selectedRaceId != r.id)
                    {
                        if (s.IsClient)
                        {
                            lobby.ClientRaceId = r.id;
                            _mgr.SendClientLobbyUpdate();
                        }
                        else
                        {
                            lobby.HostRaceId = r.id;
                            changed = true;
                        }
                    }
                }
            }
            GUILayout.EndScrollView();
            GUI.enabled = true;

            if (changed && s.IsHost)
            {
                _mgr.BroadcastLobbyState();
            }

            GUILayout.Space(6);
            // Bottom action buttons
            if (s.IsHost && !s.IsInMatch)
            {
                GUILayout.Label("Client: " + (s.PeerConnected ? (lobby.ClientName + (lobby.ClientReady ? " [READY]" : " [not ready]")) : "brak połączenia"));
                GUI.enabled = s.HandshakeComplete;
                if (GUILayout.Button("START MATCH", GUILayout.Height(30)))
                {
                    _mgr.HostStartMatch();
                }
                GUI.enabled = true;
            }
            else if (s.IsClient && !s.IsInMatch)
            {
                bool ready = GUILayout.Toggle(lobby.ClientReady, lobby.ClientReady ? "READY (kliknij aby cofnąć)" : "Oznacz jako READY", "Button", GUILayout.Height(28));
                if (ready != lobby.ClientReady)
                {
                    lobby.ClientReady = ready;
                    _mgr.SendClientLobbyUpdate();
                }
            }

            GUILayout.EndVertical();
            GUI.DragWindow();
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
                    // Filter out DLC races if DLC not installed to avoid missing assets
                    if (r.inDLCs != null && r.inDLCs.Count > 0 && g.manageContent.CheckRaceDLCRequirements(r) <= 0) continue;
                    result.Add(r);
                }
            }
            return result;
        }
    }
}
