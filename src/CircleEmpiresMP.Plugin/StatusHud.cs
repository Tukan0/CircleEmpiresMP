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

            float width = _collapsed ? 150f : 270f;
            float height = _collapsed ? 26f : (string.IsNullOrEmpty(s.DisconnectReason) ? 86f : 108f);
            Rect rect = new Rect(Screen.width - width - 10f, 10f, width, height);

            GUI.Box(rect, "");
            GUILayout.BeginArea(new Rect(rect.x + 6, rect.y + 4, rect.width - 12, rect.height - 8));

            GUILayout.BeginHorizontal();
            GUILayout.Label("MP: " + s.Role + (s.PeerConnected ? " (" + s.PingMs + "ms)" : " [OFF]"));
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
