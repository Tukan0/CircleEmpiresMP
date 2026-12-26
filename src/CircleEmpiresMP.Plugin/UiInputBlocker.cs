using UnityEngine;
using UnityEngine.UI;

namespace CircleEmpiresMP.Plugin
{
    public class UiInputBlocker : MonoBehaviour
    {
        private MultiplayerManager _mgr;
        private GameObject _canvasGo;
        private GameObject _lobbyBackdropGo;
        private RectTransform _hudBlockerRt;
        private RectTransform _specBlockerRt;

        public static bool IsLobbyBlocking
        {
            get
            {
                MultiplayerManager mgr = MultiplayerManager.Instance;
                return mgr != null && mgr.LobbyUi != null && mgr.LobbyUi.IsVisible;
            }
        }

        public static bool IsPointerOverOverlay()
        {
            if (IsLobbyBlocking) return true;
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || mgr.Hud == null) return false;

            Vector2 guiMouse = new Vector2(Input.mousePosition.x, Screen.height - Input.mousePosition.y);
            if (mgr.Hud.HasVisibleRect && mgr.Hud.LastHudRect.Contains(guiMouse)) return true;
            if (mgr.Hud.HasSpectatorRect && mgr.Hud.LastSpectatorRect.Contains(guiMouse)) return true;
            return false;
        }

        public void Init(MultiplayerManager mgr)
        {
            _mgr = mgr;
            EnsureCanvas();
        }

        private void EnsureCanvas()
        {
            if (_canvasGo != null) return;

            _canvasGo = new GameObject("CircleEmpiresMP_InputBlockerCanvas");
            DontDestroyOnLoad(_canvasGo);

            Canvas canvas = _canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32760;

            _canvasGo.AddComponent<GraphicRaycaster>();

            // 1. Full-screen modal backdrop that eats ALL uGUI clicks/hovers while the Lobby window is open
            _lobbyBackdropGo = new GameObject("LobbyBackdrop");
            _lobbyBackdropGo.transform.SetParent(_canvasGo.transform, false);
            RectTransform bgRt = _lobbyBackdropGo.AddComponent<RectTransform>();
            bgRt.anchorMin = Vector2.zero;
            bgRt.anchorMax = Vector2.one;
            bgRt.offsetMin = Vector2.zero;
            bgRt.offsetMax = Vector2.zero;
            Image bgImg = _lobbyBackdropGo.AddComponent<Image>();
            bgImg.color = new Color(0.02f, 0.04f, 0.08f, 0.58f);
            bgImg.raycastTarget = true;
            _lobbyBackdropGo.SetActive(false);

            // 2. Invisible raycast blocker synced to the in-game StatusHud rect
            GameObject hudGo = new GameObject("StatusHudBlocker");
            hudGo.transform.SetParent(_canvasGo.transform, false);
            _hudBlockerRt = hudGo.AddComponent<RectTransform>();
            _hudBlockerRt.anchorMin = Vector2.zero;
            _hudBlockerRt.anchorMax = Vector2.zero;
            _hudBlockerRt.pivot = Vector2.zero;
            Image hudImg = hudGo.AddComponent<Image>();
            hudImg.color = new Color(0f, 0f, 0f, 0f);
            hudImg.raycastTarget = true;
            hudGo.SetActive(false);

            // 3. Invisible raycast blocker synced to the Spectator banner rect
            GameObject specGo = new GameObject("SpectatorBannerBlocker");
            specGo.transform.SetParent(_canvasGo.transform, false);
            _specBlockerRt = specGo.AddComponent<RectTransform>();
            _specBlockerRt.anchorMin = Vector2.zero;
            _specBlockerRt.anchorMax = Vector2.zero;
            _specBlockerRt.pivot = Vector2.zero;
            Image specImg = specGo.AddComponent<Image>();
            specImg.color = new Color(0f, 0f, 0f, 0f);
            specImg.raycastTarget = true;
            specGo.SetActive(false);
        }

        public void SyncState()
        {
            if (_mgr == null) return;
            EnsureCanvas();

            bool lobbyOpen = _mgr.LobbyUi != null && _mgr.LobbyUi.IsVisible;
            if (_lobbyBackdropGo != null && _lobbyBackdropGo.activeSelf != lobbyOpen)
            {
                _lobbyBackdropGo.SetActive(lobbyOpen);
            }

            if (_hudBlockerRt != null)
            {
                bool showHud = !lobbyOpen && _mgr.Hud != null && _mgr.Hud.HasVisibleRect;
                if (_hudBlockerRt.gameObject.activeSelf != showHud)
                {
                    _hudBlockerRt.gameObject.SetActive(showHud);
                }
                if (showHud)
                {
                    SyncRect(_hudBlockerRt, _mgr.Hud.LastHudRect);
                }
            }

            if (_specBlockerRt != null)
            {
                bool showSpec = !lobbyOpen && _mgr.Hud != null && _mgr.Hud.HasSpectatorRect;
                if (_specBlockerRt.gameObject.activeSelf != showSpec)
                {
                    _specBlockerRt.gameObject.SetActive(showSpec);
                }
                if (showSpec)
                {
                    SyncRect(_specBlockerRt, _mgr.Hud.LastSpectatorRect);
                }
            }
        }

        private static void SyncRect(RectTransform rt, Rect guiRect)
        {
            rt.anchoredPosition = new Vector2(guiRect.x, Screen.height - guiRect.yMax);
            rt.sizeDelta = new Vector2(guiRect.width, guiRect.height);
        }

        private void OnDestroy()
        {
            if (_canvasGo != null)
            {
                Destroy(_canvasGo);
                _canvasGo = null;
            }
        }
    }
}
