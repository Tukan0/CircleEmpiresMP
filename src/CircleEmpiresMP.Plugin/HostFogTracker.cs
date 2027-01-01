using System.Collections.Generic;
using CircleEmpiresMP.Protocol;

namespace CircleEmpiresMP.Plugin
{
    public class HostFogTracker
    {
        private bool[] _visible = new bool[0];
        private bool[] _everDiscovered = new bool[0];
        private int[] _timer = new int[0];

        public void Reset(int circleCount)
        {
            _visible = new bool[circleCount];
            _everDiscovered = new bool[circleCount];
            _timer = new int[circleCount];
        }

        public void Update(General g, MpMode mode, int clientPlayerId, int deltaMs, bool clientSpectating = false)
        {
            if (g == null || g.circles == null) return;
            int count = g.circles.Count;
            if (_visible.Length != count) Reset(count);
            int humanCount = (MultiplayerManager.Instance != null && MultiplayerManager.Instance.Session != null)
                ? MultiplayerManager.Instance.Session.HumanPlayersCount
                : 2;

            if (clientSpectating)
            {
                for (int i = 0; i < count; i++)
                {
                    _visible[i] = true;
                    _everDiscovered[i] = true;
                    _timer[i] = g.timeBeforeCircleUnDiscoversItself;
                }
                return;
            }

            if (mode == MpMode.ArchonCoop)
            {
                for (int i = 0; i < count; i++)
                {
                    Circle c = g.circles[i];
                    if (c == null) continue;
                    _visible[i] = c.isVisible > 0;
                    _everDiscovered[i] = c.hasEverBeenDiscovered > 0;
                }
                return;
            }

            if (clientPlayerId < 0 || clientPlayerId >= g.players.Count) return;
            Player clientPlayer = g.players[clientPlayerId];
            if (clientPlayer == null) return;

            for (int i = 0; i < count; i++)
            {
                Circle c = g.circles[i];
                if (c == null) continue;
                bool seenNow = c.ContainsPlayerThings(clientPlayer) > 0;
                if (!seenNow && c.connectedCircles != null)
                {
                    for (int j = 0; j < c.connectedCircles.Count; j++)
                    {
                        Circle nb = c.connectedCircles[j];
                        if (nb != null && nb.ContainsPlayerThings(clientPlayer) > 0)
                        {
                            seenNow = true;
                            break;
                        }
                    }
                }
                if (!seenNow)
                {
                    seenNow = FlyingToucanSystem.IsCircleRevealedByPlayerBirds(g, clientPlayer, c, mode, humanCount, true);
                }

                if (seenNow)
                {
                    _visible[i] = true;
                    _everDiscovered[i] = true;
                    _timer[i] = g.timeBeforeCircleUnDiscoversItself;
                }
                else if (_visible[i])
                {
                    _timer[i] -= deltaMs;
                    if (_timer[i] <= 0)
                    {
                        _timer[i] = 0;
                        _visible[i] = false;
                    }
                }
            }
        }

        public bool IsVisible(int circleIdx)
        {
            return circleIdx >= 0 && circleIdx < _visible.Length && _visible[circleIdx];
        }

        public bool IsEverDiscovered(int circleIdx)
        {
            return circleIdx >= 0 && circleIdx < _everDiscovered.Length && _everDiscovered[circleIdx];
        }
    }
}
