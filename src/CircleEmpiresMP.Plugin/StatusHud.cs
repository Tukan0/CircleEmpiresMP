using CircleEmpiresMP.Protocol;
using UnityEngine;

namespace CircleEmpiresMP.Plugin
{
    public class StatusHud
    {
        private readonly MultiplayerManager _mgr;
        private bool _collapsed;

        public StatusHud(MultiplayerManager mgr)
        {
            _mgr = mgr;
        }

        public void Draw()
        {
            SessionState s = _mgr.Session;
            if (!s.IsInMatch && string.IsNullOrEmpty(s.DisconnectReason)) return;

            if (s.IsInMatch && s.IsLocalSpectator)
            {
                Rect bannerRect = new Rect(Screen.width * 0.5f - 230f, 10f, 460f, 46f);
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

            float width = _collapsed ? 155f : 295f;
            float height = _collapsed ? 26f : (string.IsNullOrEmpty(s.DisconnectReason) ? 104f : 126f);
            Rect rect = new Rect(Screen.width - width - 10f, 10f, width, height);

            GUI.Box(rect, "");
            GUILayout.BeginArea(new Rect(rect.x + 6, rect.y + 4, rect.width - 12, rect.height - 8));

            GUILayout.BeginHorizontal();
            string obsTag = s.IsLocalSpectator ? " [OBS]" : "";
            string playersLabel = s.CurrentMode == MpMode.SeparatePvP
                ? (s.DisplayHostName + " vs " + s.DisplayClientName)
                : (s.DisplayHostName + " + " + s.DisplayClientName);
            GUILayout.Label(playersLabel + obsTag + (s.PeerConnected ? " (" + s.PingMs + "ms)" : " [OFF]"));
            if (GUILayout.Button(_collapsed ? "+" : "-", GUILayout.Width(22), GUILayout.Height(18)))
            {
                _collapsed = !_collapsed;
            }
            GUILayout.EndHorizontal();

            if (!_collapsed)
            {
                GUILayout.Label("Tryb: " + AllianceRules.GetModeDisplayName(s.CurrentMode));
                General g = _mgr.GeneralRef;
                string paused = (g != null && g.isPaused > 0) ? " | PAUSED" : "";
                GUILayout.Label("Encje: " + _mgr.Registry.Count + paused + " | [F8] Lobby");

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
            }

            GUILayout.EndArea();
        }
    }
}
