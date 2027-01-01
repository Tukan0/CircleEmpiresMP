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
        private RectTransform _tributeBlockerRt;
        private RectTransform _postMatchBlockerRt;
        private RectTransform _upgradeBarBlockerRt;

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
            if (mgr.Hud.HasTributeRect && mgr.Hud.LastTributeRect.Contains(guiMouse)) return true;
            if (mgr.Hud.HasPostMatchRect && mgr.Hud.LastPostMatchRect.Contains(guiMouse)) return true;
            if (mgr.Hud.HasUpgradeBarRect && mgr.Hud.LastUpgradeBarRect.Contains(guiMouse)) return true;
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

            // 4. Invisible raycast blocker synced to the Resource Tribute panel
            GameObject tribGo = new GameObject("TributeBlocker");
            tribGo.transform.SetParent(_canvasGo.transform, false);
            _tributeBlockerRt = tribGo.AddComponent<RectTransform>();
            _tributeBlockerRt.anchorMin = Vector2.zero;
            _tributeBlockerRt.anchorMax = Vector2.zero;
            _tributeBlockerRt.pivot = Vector2.zero;
            Image tribImg = tribGo.AddComponent<Image>();
            tribImg.color = new Color(0f, 0f, 0f, 0f);
            tribImg.raycastTarget = true;
            tribGo.SetActive(false);

            // 5. Invisible raycast blocker synced to the Post-Match action bar
            GameObject pmGo = new GameObject("PostMatchBlocker");
            pmGo.transform.SetParent(_canvasGo.transform, false);
            _postMatchBlockerRt = pmGo.AddComponent<RectTransform>();
            _postMatchBlockerRt.anchorMin = Vector2.zero;
            _postMatchBlockerRt.anchorMax = Vector2.zero;
            _postMatchBlockerRt.pivot = Vector2.zero;
            Image pmImg = pmGo.AddComponent<Image>();
            pmImg.color = new Color(0f, 0f, 0f, 0f);
            pmImg.raycastTarget = true;
            pmGo.SetActive(false);

            // 6. Invisible raycast blocker synced to the bottom Unit Upgrade bar
            GameObject upgGo = new GameObject("UpgradeBarBlocker");
            upgGo.transform.SetParent(_canvasGo.transform, false);
            _upgradeBarBlockerRt = upgGo.AddComponent<RectTransform>();
            _upgradeBarBlockerRt.anchorMin = Vector2.zero;
            _upgradeBarBlockerRt.anchorMax = Vector2.zero;
            _upgradeBarBlockerRt.pivot = Vector2.zero;
            Image upgImg = upgGo.AddComponent<Image>();
            upgImg.color = new Color(0f, 0f, 0f, 0f);
            upgImg.raycastTarget = true;
            upgGo.SetActive(false);
        }

        public void SyncState()
        {
            if (_mgr == null) return;
            EnsureCanvas();

            // Native uGUI Lobby handles its own raycast-blocking backdrop on sortingOrder=100;
            // keep this legacy IMGUI blocker inactive so it never eats clicks meant for the native Lobby.
            bool lobbyOpen = _mgr.LobbyUi != null && _mgr.LobbyUi.IsVisible;
            if (_lobbyBackdropGo != null && _lobbyBackdropGo.activeSelf)
            {
                _lobbyBackdropGo.SetActive(false);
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

            if (_tributeBlockerRt != null)
            {
                bool showTrib = !lobbyOpen && _mgr.Hud != null && _mgr.Hud.HasTributeRect;
                if (_tributeBlockerRt.gameObject.activeSelf != showTrib)
                {
                    _tributeBlockerRt.gameObject.SetActive(showTrib);
                }
                if (showTrib)
                {
                    SyncRect(_tributeBlockerRt, _mgr.Hud.LastTributeRect);
                }
            }

            if (_postMatchBlockerRt != null)
            {
                bool showPm = !lobbyOpen && _mgr.Hud != null && _mgr.Hud.HasPostMatchRect;
                if (_postMatchBlockerRt.gameObject.activeSelf != showPm)
                {
                    _postMatchBlockerRt.gameObject.SetActive(showPm);
                }
                if (showPm)
                {
                    SyncRect(_postMatchBlockerRt, _mgr.Hud.LastPostMatchRect);
                }
            }

            if (_upgradeBarBlockerRt != null)
            {
                bool showUpg = !lobbyOpen && _mgr.Hud != null && _mgr.Hud.HasUpgradeBarRect;
                if (_upgradeBarBlockerRt.gameObject.activeSelf != showUpg)
                {
                    _upgradeBarBlockerRt.gameObject.SetActive(showUpg);
                }
                if (showUpg)
                {
                    SyncRect(_upgradeBarBlockerRt, _mgr.Hud.LastUpgradeBarRect);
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
