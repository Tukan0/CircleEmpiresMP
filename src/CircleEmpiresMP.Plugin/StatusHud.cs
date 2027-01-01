using System.Collections.Generic;
using CircleEmpiresMP.Protocol;
using UnityEngine;

namespace CircleEmpiresMP.Plugin
{
    public class StatusHud
    {
        private readonly MultiplayerManager _mgr;
        private bool _collapsed;
        private bool _tributeOpen;
        private int _selectedTargetPlayerId = -1;
        private int _selectedResId = 0; // 0=Wood, 1=Food, 2=Gold
        private string _toastMsg = "";
        private float _toastTimer;

        private static readonly int[] TributeAmounts = { 50, 100, 250, 500 };
        private static readonly string[] ResLabels = { "Drewno", "Jedzenie", "Złoto" };

        public bool HasVisibleRect { get; private set; }
        public Rect LastHudRect { get; private set; }
        public bool HasSpectatorRect { get; private set; }
        public Rect LastSpectatorRect { get; private set; }
        public bool HasTributeRect { get; private set; }
        public Rect LastTributeRect { get; private set; }
        public bool HasPostMatchRect { get; private set; }
        public Rect LastPostMatchRect { get; private set; }
        public bool HasUpgradeBarRect { get; private set; }
        public Rect LastUpgradeBarRect { get; private set; }

        public StatusHud(MultiplayerManager mgr)
        {
            _mgr = mgr;
        }

        public void ShowToast(string msg)
        {
            if (string.IsNullOrEmpty(msg)) return;
            _toastMsg = msg;
            _toastTimer = 4.5f;
        }

        public void Draw()
        {
            HasVisibleRect = false;
            HasSpectatorRect = false;
            HasTributeRect = false;
            HasPostMatchRect = false;
            HasUpgradeBarRect = false;

            if (_toastTimer > 0f)
            {
                _toastTimer -= Time.unscaledDeltaTime;
                if (_toastTimer <= 0f) _toastMsg = "";
            }

            SessionState s = _mgr.Session;
            General gTop = _mgr.GeneralRef;
            bool lobbyOpen = _mgr.LobbyUi != null && _mgr.LobbyUi.IsVisible;

            // Contextual bottom Unit Resource Upgrade bar (works in BOTH Singleplayer and Multiplayer!)
            if (!lobbyOpen && gTop != null && gTop.isInMainMenu == 0 && gTop.levelIsFinished == 0
                && !s.IsLocalSpectator && UnitUpgradeSystem.IsEnabledForCurrentGame())
            {
                DrawUpgradeBar(gTop);
            }
            if (s.MatchEnded && gTop != null && gTop.levelIsFinished != 0 && !lobbyOpen)
            {
                Rect pmRect = new Rect(Screen.width * 0.5f - 230f, 12f, 460f, 82f);
                HasPostMatchRect = true;
                LastPostMatchRect = pmRect;
                GUI.Box(pmRect, "");
                GUILayout.BeginArea(new Rect(pmRect.x + 10, pmRect.y + 8, pmRect.width - 20, pmRect.height - 16));
                bool won = s.LastMatchResult == 1;
                GUI.color = won ? new Color(0.55f, 1f, 0.55f) : new Color(1f, 0.55f, 0.55f);
                GUILayout.Label(won ? "ZWYCIĘSTWO!" : "PORAŻKA", new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, fontSize = 14 });
                GUI.color = Color.white;
                if (!string.IsNullOrEmpty(s.LastMatchEndMessage))
                {
                    GUILayout.Label(s.LastMatchEndMessage, new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 11 });
                }
                GUILayout.BeginHorizontal();
                if (s.Role != MpRole.None && s.PeerConnected)
                {
                    GUI.backgroundColor = new Color(0.25f, 0.72f, 0.35f);
                    if (GUILayout.Button("Wróć do Lobby MP (Rewanż)", GUILayout.Height(26)))
                    {
                        _mgr.ReturnToMainMenu(keepRoomConnected: true, openLobby: true);
                    }
                    GUI.backgroundColor = Color.white;
                }
                if (GUILayout.Button("Menu główne", GUILayout.Height(26)))
                {
                    _mgr.ReturnToMainMenu(keepRoomConnected: false, openLobby: false);
                }
                GUILayout.EndHorizontal();
                GUILayout.EndArea();
            }

            if (!s.IsInMatch && !s.MatchEnded && string.IsNullOrEmpty(s.DisconnectReason) && string.IsNullOrEmpty(_toastMsg)) return;

            if (s.IsInMatch && s.IsLocalSpectator)
            {
                Rect bannerRect = new Rect(Screen.width * 0.5f - 230f, 10f, 460f, 46f);
                HasSpectatorRect = true;
                LastSpectatorRect = bannerRect;
                GUI.Box(bannerRect, "");
                GUILayout.BeginArea(new Rect(bannerRect.x + 8, bannerRect.y + 4, bannerRect.width - 16, bannerRect.height - 8));
                GUI.color = new Color(1f, 0.9f, 0.45f);
                GUILayout.Label("TRYB OBSERWATORA (brak mgły wojny)");
                GUI.color = Color.white;
                if (!string.IsNullOrEmpty(s.SpectatorMessage))
                {
                    GUILayout.Label(s.SpectatorMessage);
                }
                GUILayout.EndArea();
            }

            if (!string.IsNullOrEmpty(_toastMsg))
            {
                float ty = HasPostMatchRect ? 100f : (HasSpectatorRect ? 62f : 12f);
                Rect toastRect = new Rect(Screen.width * 0.5f - 190f, ty, 380f, 28f);
                GUI.Box(toastRect, "");
                GUI.color = new Color(0.65f, 1f, 0.65f);
                GUI.Label(toastRect, _toastMsg, new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold });
                GUI.color = Color.white;
            }

            if (!s.IsInMatch && !s.MatchEnded && string.IsNullOrEmpty(s.DisconnectReason)) return;

            int totalHumans = s.IsHost ? (1 + s.HandshakeClientsCount) : s.HumanPlayersCount;
            bool canSendResources = s.IsInMatch && s.CurrentMode != MpMode.ArchonCoop && !s.IsLocalSpectator && totalHumans >= 2;
            bool showReconnect = !s.PeerConnected && s.CanReconnect && !string.IsNullOrEmpty(s.LastConnectedIp);
            bool showMenuEscape = !s.PeerConnected && (s.IsInMatch || (!string.IsNullOrEmpty(s.DisconnectReason) && gTop != null && gTop.isInMainMenu == 0));

            float width = _collapsed ? 175f : 315f;
            float extraH = (string.IsNullOrEmpty(s.DisconnectReason) ? 0f : 20f) + ((showReconnect || showMenuEscape) ? 28f : 0f);
            float height = _collapsed ? 26f : (108f + extraH);
            Rect rect = new Rect(Screen.width - width - 10f, 10f, width, height);
            HasVisibleRect = true;
            LastHudRect = rect;

            GUI.Box(rect, "");
            GUILayout.BeginArea(new Rect(rect.x + 6, rect.y + 4, rect.width - 12, rect.height - 8));

            GUILayout.BeginHorizontal();
            string obsTag = s.IsLocalSpectator ? " [OBS]" : "";
            string playersLabel;
            if (s.CurrentMode == MpMode.ArchonCoop)
            {
                playersLabel = s.GetArchonJoinedNames();
            }
            else if (totalHumans > 2)
            {
                playersLabel = totalHumans + " graczy (" + (s.CurrentMode == MpMode.SeparatePvP ? "PvP" : "Co-op") + ")";
            }
            else
            {
                string n0 = s.GetPlayerDisplayName(ProtocolConstants.HostPlayerId);
                string n1 = s.GetPlayerDisplayName(ProtocolConstants.SeparateClientPlayerId);
                playersLabel = s.CurrentMode == MpMode.SeparatePvP ? (n0 + " vs " + n1) : (n0 + " + " + n1);
            }
            GUILayout.Label(playersLabel + obsTag + (s.PeerConnected ? " (" + s.PingMs + "ms)" : " [OFF]"));
            if (GUILayout.Button(_collapsed ? "+" : "-", GUILayout.Width(22), GUILayout.Height(18)))
            {
                _collapsed = !_collapsed;
            }
            GUILayout.EndHorizontal();

            if (!_collapsed)
            {
                GUILayout.BeginHorizontal();
                GUILayout.Label("Tryb: " + AllianceRules.GetModeDisplayName(s.CurrentMode));
                if (canSendResources)
                {
                    GUILayout.FlexibleSpace();
                    if (GUILayout.Button(_tributeOpen ? "Zasoby ▲" : "Zasoby ▼", GUILayout.Width(76), GUILayout.Height(19)))
                    {
                        _tributeOpen = !_tributeOpen;
                    }
                }
                GUILayout.EndHorizontal();

                General g = _mgr.GeneralRef;
                GUILayout.Label("Encje: " + _mgr.Registry.Count + " | [F8] Lobby");

                NetStats st = _mgr.Stats;
                if (st != null && s.IsInMatch)
                {
                    if (s.IsClientInMatch)
                    {
                        int worstMs = Mathf.Max(s.PingMs, st.LastCmdRttMs);
                        if (worstMs > 200) GUI.color = new Color(1f, 0.45f, 0.45f);
                        else if (worstMs > 100) GUI.color = new Color(1f, 0.9f, 0.4f);
                        GUILayout.Label("Cmd: " + st.LastCmdRttMs + "ms | Jit: " + st.JitterMs + "ms | " + st.RxKBps.ToString("F1") + "KB/s | " + st.Fps + " FPS");
                        GUI.color = Color.white;
                    }
                    else if (s.IsHostInMatch)
                    {
                        int outQ = _mgr.Transport != null ? _mgr.Transport.OutgoingQueueCount : 0;
                        if (outQ > 4) GUI.color = new Color(1f, 0.9f, 0.4f);
                        GUILayout.Label("TX: " + st.TxKBps.ToString("F1") + "KB/s | Upd: " + st.AvgUpdatedPerTick + " | Q: " + outQ + " | " + st.Fps + " FPS");
                        GUI.color = Color.white;
                    }
                }

                if (!string.IsNullOrEmpty(s.DisconnectReason))
                {
                    GUI.color = new Color(1f, 0.5f, 0.5f);
                    GUILayout.Label(s.DisconnectReason);
                    GUI.color = Color.white;
                }

                if (showReconnect || showMenuEscape)
                {
                    GUILayout.BeginHorizontal();
                    if (showReconnect)
                    {
                        GUI.backgroundColor = new Color(0.25f, 0.78f, 0.35f);
                        if (GUILayout.Button("Wróć do gry", GUILayout.Height(24)))
                        {
                            _mgr.ReconnectClient();
                        }
                        GUI.backgroundColor = Color.white;
                    }
                    if (showMenuEscape)
                    {
                        if (GUILayout.Button("Menu główne", GUILayout.Height(24)))
                        {
                            _mgr.ReturnToMainMenu(keepRoomConnected: false, openLobby: true);
                        }
                    }
                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.EndArea();

            if (!_collapsed && _tributeOpen && canSendResources)
            {
                DrawTributePanel(s, rect);
            }
        }

        private void DrawUpgradeBar(General g)
        {
            if (g == null || g.manageUI == null || g.locallyControlledPlayer == null) return;
            Player me = g.locallyControlledPlayer;
            List<Thing> upgradeable = UnitUpgradeSystem.FilterAndSortUpgradeable(me, g.manageUI.selectedThings);
            if (upgradeable.Count == 0) return;

            Thing best = upgradeable[0];
            ThingType nextType = best.thingType.nextLevelThingType;
            if (nextType == null) return;

            List<int> cost = UnitUpgradeSystem.CalculateMobileUpgradeCost(g, best);
            bool canAffordOne = g.manageUI.HasResourcesForThisAction(cost, me) == 1;
            int affordableCount = 0;
            for (int i = 0; i < upgradeable.Count; i++)
            {
                List<int> ci = UnitUpgradeSystem.CalculateMobileUpgradeCost(g, upgradeable[i]);
                if (g.manageUI.HasResourcesForThisAction(ci, me) == 1) affordableCount++;
            }

            bool isTukan = CustomContent.IsTukanPlayer(me);
            float barW = upgradeable.Count > 1 ? 470f : 340f;
            float barH = 56f;
            Rect barRect = new Rect((Screen.width - barW) * 0.5f, Screen.height - barH - 14f, barW, barH);
            HasUpgradeBarRect = true;
            LastUpgradeBarRect = barRect;

            GUI.Box(barRect, "");
            GUILayout.BeginArea(new Rect(barRect.x + 8f, barRect.y + 5f, barRect.width - 16f, barRect.height - 10f));

            string title = best.thingType.name + "  \u2192  " + nextType.name;
            if (isTukan) title += "  (-20% Tukan)";
            int xpPct = best.xpMax > 0 ? Mathf.RoundToInt(100f * Mathf.Clamp01((float)best.xp / best.xpMax)) : 0;
            if (xpPct > 0) title += "  [XP " + xpPct + "%]";
            GUI.color = new Color(1f, 0.92f, 0.55f);
            GUILayout.Label(title, new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, fontSize = 12, alignment = TextAnchor.MiddleCenter });
            GUI.color = Color.white;

            GUILayout.BeginHorizontal();
            GUI.enabled = canAffordOne;
            GUI.backgroundColor = canAffordOne ? new Color(0.28f, 0.72f, 0.35f) : Color.gray;
            if (GUILayout.Button("Ulepsz [U] (" + UnitUpgradeSystem.FormatCost(cost) + ")", GUILayout.Height(24f)))
            {
                _mgr.RequestUpgradeSelectedUnits(false);
            }
            if (upgradeable.Count > 1)
            {
                GUI.enabled = affordableCount > 0;
                GUI.backgroundColor = affordableCount > 0 ? new Color(0.26f, 0.56f, 0.90f) : Color.gray;
                if (GUILayout.Button("Wszystkie (" + upgradeable.Count + ") [Shift+U]", GUILayout.Height(24f), GUILayout.Width(175f)))
                {
                    _mgr.RequestUpgradeSelectedUnits(true);
                }
            }
            GUI.backgroundColor = Color.white;
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }

        private void DrawTributePanel(SessionState s, Rect hudRect)
        {
            General g = _mgr.GeneralRef;
            if (g == null) return;
            int myId = s.LocalPlayerId;
            if (myId < 0 || myId >= g.players.Count || g.players[myId] == null) return;
            Player me = g.players[myId];

            int first = ProtocolConstants.FirstActivePlayerId;
            int last = first + Mathf.Clamp(s.HumanPlayersCount, 1, ProtocolConstants.MaxHumanPlayers) - 1;
            List<int> targets = new List<int>();
            for (int pid = first; pid <= last && pid < g.players.Count; pid++)
            {
                if (pid != myId && !s.IsPlayerEliminated(pid)) targets.Add(pid);
            }
            if (targets.Count == 0) return;
            if (!targets.Contains(_selectedTargetPlayerId)) _selectedTargetPlayerId = targets[0];

            Rect panel = new Rect(hudRect.x, hudRect.yMax + 6f, hudRect.width, 118f);
            HasTributeRect = true;
            LastTributeRect = panel;

            GUI.Box(panel, "");
            GUILayout.BeginArea(new Rect(panel.x + 8, panel.y + 6, panel.width - 16, panel.height - 12));

            GUILayout.Label("Przekaż zasoby graczowi:");
            GUILayout.BeginHorizontal();
            for (int i = 0; i < targets.Count; i++)
            {
                int tid = targets[i];
                bool sel = tid == _selectedTargetPlayerId;
                GUI.backgroundColor = sel ? new Color(0.32f, 0.62f, 1f) : Color.white;
                if (GUILayout.Button(s.GetPlayerDisplayName(tid), GUILayout.Height(22)))
                {
                    _selectedTargetPlayerId = tid;
                }
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            GUILayout.BeginHorizontal();
            for (int r = 0; r < 3; r++)
            {
                int have = (me.resources != null && r < me.resources.Count) ? me.resources[r] : 0;
                bool sel = r == _selectedResId;
                GUI.backgroundColor = sel ? new Color(0.32f, 0.80f, 0.45f) : Color.white;
                if (GUILayout.Button(ResLabels[r] + " (" + have + ")", GUILayout.Height(22)))
                {
                    _selectedResId = r;
                }
            }
            GUI.backgroundColor = Color.white;
            GUILayout.EndHorizontal();

            int stock = (me.resources != null && _selectedResId < me.resources.Count) ? me.resources[_selectedResId] : 0;
            GUILayout.BeginHorizontal();
            for (int i = 0; i < TributeAmounts.Length; i++)
            {
                int amt = TributeAmounts[i];
                GUI.enabled = stock >= amt;
                if (GUILayout.Button("+" + amt, GUILayout.Height(24)))
                {
                    _mgr.RequestSendResources(_selectedTargetPlayerId, _selectedResId, amt);
                }
            }
            GUI.enabled = true;
            GUILayout.EndHorizontal();

            GUILayout.EndArea();
        }
    }
}
