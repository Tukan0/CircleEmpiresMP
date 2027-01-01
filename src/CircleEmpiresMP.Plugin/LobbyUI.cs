using System;
using System.Collections.Generic;
using System.Text;
using CircleEmpiresMP.Protocol;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CircleEmpiresMP.Plugin
{
    public class LobbyUI
    {
        private readonly MultiplayerManager _mgr;
        private bool _visible;
        private bool _uiBuilt;
        private bool _suppressEvents;
        private int _preLobbyTab; // 0 = Browse LAN/VPN, 1 = Host
        private bool _wasBrowsing;
        private float _lastNickSyncTime;
        private string _lastSyncedNick = "";
        private float _copiedNoticeTimer;
        private string _copiedNotice = "";
        private float _nextBrowserRefresh;
        private string _lastBrowserFingerprint = "";
        private string _lastIpFingerprint = "";
        private int _lastChatCount = -1;
        private uint _lastSeedValue;
        private bool _racesBuilt;

        private string _hostPortText;
        private string _roomNameText;
        private string _joinIpText;
        private string _joinPortText;
        private string _playerNameText;
        private string _seedText = "123456";

        // Root Canvas & Theme
        private NativeUiTheme _theme;
        private GameObject _canvasGo;
        private RectTransform _canvasRt;
        private CanvasScaler _canvasScaler;
        private GameObject _backdropGo;
        private Image _backdropImg;

        // Header
        private InputField _nickInput;
        private Image _statusBadgeBg;
        private Text _statusBadgeText;
        private NativeButton _headerBackBtn;
        private GameObject _errorStripGo;
        private Text _errorStripText;

        // Pre-Lobby Containers
        private GameObject _preLobbyGo;
        private GameObject _reconnectBannerGo;
        private Text _reconnectBannerText;
        private NativeButton _tabBrowseBtn;
        private NativeButton _tabHostBtn;
        private GameObject _browserTabGo;
        private GameObject _hostTabGo;

        // Browser Tab
        private NativeScrollView _browserScroll;
        private Text _browserEmptyText;
        private InputField _joinIpInput;
        private InputField _joinPortInput;

        // Host Tab
        private InputField _roomNameInput;
        private Text _roomNameHintText;
        private InputField _hostPortInput;
        private Toggle _lanBroadcastToggle;
        private Transform _localIpsContainer;
        private Text _copiedNoticeText;

        // Room Lobby Containers
        private GameObject _roomLobbyGo;
        private Text _playersHeaderText;
        private readonly PlayerSlotRow[] _slotRows = new PlayerSlotRow[ProtocolConstants.MaxHumanPlayers];
        private Text _playersFreeText;
        private Text _playersAiText;

        private Text _leaderCardTitleText;
        private NativeScrollView _raceScroll;
        private readonly List<RaceTileRef> _raceTiles = new List<RaceTileRef>();
        private Text _selectedLeaderPreviewText;

        private NativeScrollView _chatScroll;
        private Text _chatBodyText;
        private InputField _chatInput;

        // Match Settings
        private readonly NativeButton[] _modeBtns = new NativeButton[3];
        private readonly NativeButton[] _gameModeBtns = new NativeButton[3];
        private readonly NativeButton[] _mapSizeBtns = new NativeButton[8];
        private Text _mapSizeHeaderText;
        private NativeButton _diffPrevBtn;
        private NativeButton _diffNextBtn;
        private Text _diffValueText;
        private NativeButton _aiMinusBtn;
        private NativeButton _aiPlusBtn;
        private Text _aiCountText;
        private NativeButton _aiDiffPrevBtn;
        private NativeButton _aiDiffNextBtn;
        private Text _aiDiffValueText;
        private InputField _seedInput;
        private NativeButton _seedRandomBtn;
        private NativeButton _resourceUpgradeToggleBtn;
        private GameObject _clientSettingsHintGo;

        // Bottom Action Bar
        private NativeButton _primaryActionBtn;
        private NativeButton _secondaryActionBtn;

        // Floating Leader Tooltip
        private GameObject _tooltipGo;
        private RectTransform _tooltipRt;
        private Image _tooltipPortraitImg;
        private Text _tooltipTitleText;
        private Text _tooltipDescText;
        private Text _tooltipPerkText;
        private Text _tooltipStatsText;
        private Race _hoveredRace;

        private static readonly string[] MapSizeLabels = { "XS 2x2", "S 3x3", "M 4x4", "L 5x5", "XL 7x7", "XXL 9x9", "Huge 12x12", "Epic 15x15" };
        private static readonly int[] MapSizeValues = { 2, 3, 4, 5, 7, 9, 12, 15 };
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

        private class PlayerSlotRow
        {
            public GameObject Root;
            public Image Swatch;
            public Image Portrait;
            public Text NameText;
            public Image BadgeBg;
            public Text BadgeText;
            public NativeButton KickBtn;
            public NativeHoverFeedback Hover;
            public Race BoundRace;
            public int BoundPeerId;
        }

        private class RaceTileRef
        {
            public GameObject Root;
            public Race Race;
            public Image Bg;
            public Outline Outline;
            public Image Portrait;
            public Text NameText;
            public Button Button;
        }

        public bool IsVisible => _visible;
        public bool IsNativeUiReady => _uiBuilt && _canvasGo != null;
        public int BuiltRaceTileCount => _raceTiles.Count;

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

        public void EnsureNativeUi()
        {
            if (_uiBuilt && _canvasGo != null)
            {
                if (!_racesBuilt) RebuildRaceTiles();
                return;
            }
            BuildNativeUi();
        }

        public void OpenFromMainMenu()
        {
            General g = _mgr.GeneralRef;
            if (g != null && g.manageUI != null && g.isInMainMenu > 0 && !_mgr.Session.IsInMatch)
            {
                ManageUI ui = g.manageUI;
                GameObject[] others =
                {
                    ui.newGameGameModeMenu, ui.newGameRacesMenu, ui.newGameMonsterHuntMenu,
                    ui.newGameFullConquestMenu, ui.newGameSkirmishMenu, ui.multiStep1Menu,
                    ui.settingsMenu, ui.creditsMenu, ui.loadGameMenu, ui.controlsMenu,
                    ui.statsMenu, ui.treasureMenu, ui.unlockedMenu, ui.saveGameMenu, ui.overWriteMenu
                };
                for (int i = 0; i < others.Length; i++)
                {
                    if (others[i] != null) others[i].SetActive(false);
                }
                if (ui.menuBackImage != null) ui.menuBackImage.SetActive(true);
                ui.SetStartMenuAndLogoActive(false);
                if (ui.buildNumberGroup != null) ui.buildNumberGroup.SetActive(false);
            }
            SetVisible(true, restoreStartMenu: false);
        }

        public void SetVisible(bool visible, bool restoreStartMenu = true)
        {
            if (visible)
            {
                EnsureNativeUi();
                _seedText = _mgr.Session.Lobby.Seed.ToString();
                _lastSeedValue = _mgr.Session.Lobby.Seed;
                if (_nickInput != null && !_nickInput.isFocused) SetInputText(_nickInput, _playerNameText);
                if (_seedInput != null && !_seedInput.isFocused) SetInputText(_seedInput, _seedText);
                _lastBrowserFingerprint = "__force__";
                _lastIpFingerprint = "__force__";
                _lastChatCount = -1;
            }
            else
            {
                HideTooltip();
            }

            _visible = visible;
            if (_canvasGo != null)
            {
                _canvasGo.SetActive(visible);
            }

            if (!visible && restoreStartMenu)
            {
                General g = _mgr.GeneralRef;
                if (g != null && g.manageUI != null && g.isInMainMenu > 0 && !_mgr.Session.IsInMatch)
                {
                    if (g.manageUI.menuBackImage != null) g.manageUI.menuBackImage.SetActive(true);
                    g.manageUI.SetStartMenuAndLogoActive(true);
                    if (g.manageUI.buildNumberGroup != null) g.manageUI.buildNumberGroup.SetActive(true);
                }
            }

            if (visible)
            {
                RefreshDynamicUi();
            }
            if (_mgr.InputBlocker != null) _mgr.InputBlocker.SyncState();
        }

        public void Update()
        {
            if (Input.GetKeyDown(KeyCode.F8))
            {
                if (!_visible && _mgr.GeneralRef != null && _mgr.GeneralRef.isInMainMenu > 0 && !_mgr.Session.IsInMatch)
                {
                    OpenFromMainMenu();
                }
                else
                {
                    SetVisible(!_visible, restoreStartMenu: !_mgr.Session.IsInMatch);
                }
            }
            else if (_visible && Input.GetKeyDown(KeyCode.Escape) && !IsAnyInputFocused())
            {
                if (_mgr.Session.IsInMatch)
                {
                    SetVisible(false, restoreStartMenu: false);
                }
                else if (_mgr.Session.Role == MpRole.None)
                {
                    SetVisible(false, restoreStartMenu: true);
                }
            }

            if (_copiedNoticeTimer > 0f)
            {
                _copiedNoticeTimer -= Time.unscaledDeltaTime;
                if (_copiedNoticeTimer <= 0f)
                {
                    _copiedNotice = "";
                    if (_copiedNoticeText != null) _copiedNoticeText.text = "";
                }
            }

            // Auto-close lobby once a match is running
            if (_mgr.Session.IsInMatch && _visible && !_mgr.Session.MatchEnded && _mgr.Config.AutoRole != "none")
            {
                // Auto-close is already triggered by HostStartMatch / ClientStartMatch; keep F8 toggleable.
            }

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

            if (!_visible || !_uiBuilt) return;

            // Debounced live nickname sync if edited while already in a room
            SessionState s = _mgr.Session;
            if (s.Role != MpRole.None && s.HandshakeComplete && Time.unscaledTime - _lastNickSyncTime > 0.6f)
            {
                string cleanNow = ModSettings.SanitizeNick(_playerNameText, "Player");
                if (cleanNow != _lastSyncedNick)
                {
                    _lastSyncedNick = cleanNow;
                    _lastNickSyncTime = Time.unscaledTime;
                    if (s.IsHost)
                    {
                        s.Lobby.HostName = cleanNow;
                        _mgr.BroadcastLobbyState();
                    }
                    else
                    {
                        s.Lobby.ClientName = cleanNow;
                        _mgr.SendClientLobbyUpdate();
                    }
                }
            }

            RefreshDynamicUi();
            UpdateTooltipPosition();
        }

        // Kept as a no-op for compatibility; all lobby rendering is now native Unity uGUI.
        public void Draw()
        {
        }

        public static bool IsAnyTextFieldFocused()
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            return mgr != null && mgr.LobbyUi != null && mgr.LobbyUi.IsVisible && mgr.LobbyUi.IsAnyInputFocused();
        }

        private bool IsAnyInputFocused()
        {
            if (_nickInput != null && _nickInput.isFocused) return true;
            if (_joinIpInput != null && _joinIpInput.isFocused) return true;
            if (_joinPortInput != null && _joinPortInput.isFocused) return true;
            if (_roomNameInput != null && _roomNameInput.isFocused) return true;
            if (_hostPortInput != null && _hostPortInput.isFocused) return true;
            if (_chatInput != null && _chatInput.isFocused) return true;
            if (_seedInput != null && _seedInput.isFocused) return true;
            return false;
        }

        private void SetInputText(InputField field, string value)
        {
            if (field == null) return;
            if (field.text == (value ?? "")) return;
            bool prev = _suppressEvents;
            _suppressEvents = true;
            field.text = value ?? "";
            _suppressEvents = prev;
        }

        // ==================== NATIVE uGUI CONSTRUCTION ====================

        private void BuildNativeUi()
        {
            if (_uiBuilt && _canvasGo != null) return;

            General g = _mgr.GeneralRef;
            ManageUI ui = g != null ? g.manageUI : null;
            _theme = NativeUiTheme.Harvest(ui);

            _canvasGo = new GameObject("CircleEmpiresMP_LobbyCanvas");
            UnityEngine.Object.DontDestroyOnLoad(_canvasGo);

            Canvas canvas = _canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            _canvasScaler = _canvasGo.AddComponent<CanvasScaler>();
            _canvasScaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            _canvasScaler.referenceResolution = new Vector2(1280f, 720f);
            _canvasScaler.matchWidthOrHeight = 0.5f;

            _canvasGo.AddComponent<GraphicRaycaster>();
            _canvasRt = _canvasGo.GetComponent<RectTransform>();

            // Full-screen raycast-blocking backdrop so clicks never fall through to Main Menu
            _backdropGo = NativeUiFactory.CreatePanel(_canvasGo.transform, "Backdrop", null, Image.Type.Simple, new Color(0.04f, 0.04f, 0.03f, 0.55f), raycastTarget: true);
            NativeUiFactory.Stretch(_backdropGo.GetComponent<RectTransform>());
            _backdropImg = _backdropGo.GetComponent<Image>();

            // Centered main native frame
            GameObject windowGo = NativeUiFactory.CreatePanel(_backdropGo.transform, "MainWindow", _theme.PanelSprite, _theme.PanelImageType, _theme.FrameBg, raycastTarget: true, outlineColor: _theme.GoldBorder, outlineSize: 2f);
            RectTransform winRt = windowGo.GetComponent<RectTransform>();
            winRt.anchorMin = new Vector2(0.5f, 0.5f);
            winRt.anchorMax = new Vector2(0.5f, 0.5f);
            winRt.pivot = new Vector2(0.5f, 0.5f);
            winRt.sizeDelta = new Vector2(1180f, 656f);
            winRt.anchoredPosition = Vector2.zero;

            NativeUiFactory.AddVerticalLayout(windowGo, 14, 14, 12, 12, 8f, childForceExpandW: true, childForceExpandH: false);

            BuildHeader(windowGo.transform);

            // Disconnect / error strip
            _errorStripGo = NativeUiFactory.CreatePanel(windowGo.transform, "ErrorStrip", null, Image.Type.Simple, new Color(0.38f, 0.10f, 0.10f, 0.85f), raycastTarget: false, outlineColor: new Color(0.85f, 0.30f, 0.30f, 0.8f), outlineSize: 1f);
            NativeUiFactory.AddLayoutElement(_errorStripGo, prefH: 26f, minH: 24f);
            _errorStripText = NativeUiFactory.CreateText(_errorStripGo.transform, "ErrorText", _theme, "", 13, TextAnchor.MiddleCenter, _theme.TextDanger, FontStyle.Bold);
            NativeUiFactory.Stretch(_errorStripText.rectTransform, 10f, 2f, 10f, 2f);
            _errorStripGo.SetActive(false);

            // Body container (holds PreLobby or RoomLobby)
            GameObject bodyGo = NativeUiFactory.CreateRectObject("Body", windowGo.transform);
            NativeUiFactory.AddLayoutElement(bodyGo, flexH: 1f, minH: 400f);

            BuildPreLobby(bodyGo.transform);
            BuildRoomLobby(bodyGo.transform);
            BuildTooltip(_canvasGo.transform);

            _canvasGo.SetActive(_visible);
            _uiBuilt = true;
            MpLog.Info("[UI] Native Unity uGUI Lobby initialized (font=" + (_theme.Font != null ? _theme.Font.name : "null")
                + ", panelSprite=" + (_theme.PanelSprite != null ? _theme.PanelSprite.name : "none")
                + ", btnSprite=" + (_theme.ButtonSprite != null ? _theme.ButtonSprite.name : "none")
                + ", raceTiles=" + _raceTiles.Count + ").");
        }

        private void BuildHeader(Transform parent)
        {
            GameObject header = NativeUiFactory.CreatePanel(parent, "Header", _theme.PanelSprite, _theme.PanelImageType, _theme.CardBg, raycastTarget: false, outlineColor: new Color(0.65f, 0.54f, 0.25f, 0.55f), outlineSize: 1f);
            NativeUiFactory.AddLayoutElement(header, prefH: 54f, minH: 54f);
            NativeUiFactory.AddHorizontalLayout(header, 14, 14, 6, 6, 10f, childForceExpandW: false, childForceExpandH: false, align: TextAnchor.MiddleLeft);

            Text title = NativeUiFactory.CreateText(header.transform, "Title", _theme, "CIRCLE EMPIRES — MULTIPLAYER", 20, TextAnchor.MiddleLeft, _theme.TextGold, FontStyle.Bold, addShadow: true);
            NativeUiFactory.AddLayoutElement(title.gameObject, prefW: 360f, prefH: 36f);

            GameObject verBadge = NativeUiFactory.CreatePanel(header.transform, "VersionBadge", null, Image.Type.Simple, _theme.BtnBlue, raycastTarget: false);
            NativeUiFactory.AddLayoutElement(verBadge, prefW: 60f, prefH: 24f);
            Text verTxt = NativeUiFactory.CreateText(verBadge.transform, "VerText", _theme, "v" + Plugin.PluginVersion, 12, TextAnchor.MiddleCenter, _theme.TextPrimary, FontStyle.Bold);
            NativeUiFactory.Stretch(verTxt.rectTransform);

            GameObject spacer1 = NativeUiFactory.CreateRectObject("Spacer1", header.transform);
            NativeUiFactory.AddLayoutElement(spacer1, prefW: 16f);

            Text nickLbl = NativeUiFactory.CreateText(header.transform, "NickLabel", _theme, "Nick:", 14, TextAnchor.MiddleRight, _theme.TextMuted, FontStyle.Bold);
            NativeUiFactory.AddLayoutElement(nickLbl.gameObject, prefW: 44f, prefH: 30f);

            _nickInput = NativeUiFactory.CreateInputField(header.transform, "NickInput", _theme, "Twój nick...", 20, 14, val =>
            {
                if (_suppressEvents) return;
                _playerNameText = val;
                string clean = ModSettings.SanitizeNick(_playerNameText, "Player");
                if (string.IsNullOrEmpty(_mgr.Config.AutoRole)) ModSettings.PlayerName = clean;
                if (_mgr.Session.IsHost) _mgr.Session.Lobby.HostName = clean;
                else _mgr.Session.Lobby.ClientName = clean;
            });
            NativeUiFactory.AddLayoutElement(_nickInput.gameObject, prefW: 190f, prefH: 32f);
            SetInputText(_nickInput, _playerNameText);

            GameObject flex = NativeUiFactory.CreateRectObject("Flex", header.transform);
            NativeUiFactory.AddLayoutElement(flex, flexW: 1f);

            GameObject badge = NativeUiFactory.CreatePanel(header.transform, "StatusBadge", null, Image.Type.Simple, _theme.BtnBlue, raycastTarget: false);
            NativeUiFactory.AddLayoutElement(badge, prefW: 210f, prefH: 28f, minW: 120f);
            _statusBadgeBg = badge.GetComponent<Image>();
            _statusBadgeText = NativeUiFactory.CreateText(badge.transform, "StatusText", _theme, "Offline", 12, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
            NativeUiFactory.Stretch(_statusBadgeText.rectTransform, 6f, 2f, 6f, 2f);

            _headerBackBtn = NativeUiFactory.CreateButton(header.transform, "BackBtn", _theme, "Wróć do menu", 13, _theme.BtnNeutral, () =>
            {
                if (_mgr.Session.IsInMatch)
                {
                    SetVisible(false, restoreStartMenu: false);
                }
                else
                {
                    SetVisible(false, restoreStartMenu: true);
                }
            }, hoverScale: 1.04f);
            NativeUiFactory.AddLayoutElement(_headerBackBtn.GameObject, prefW: 136f, prefH: 34f);
        }

        private void BuildPreLobby(Transform parent)
        {
            _preLobbyGo = NativeUiFactory.CreateRectObject("PreLobby", parent);
            NativeUiFactory.Stretch(_preLobbyGo.GetComponent<RectTransform>());
            NativeUiFactory.AddVerticalLayout(_preLobbyGo, 0, 0, 0, 0, 8f, childForceExpandW: true, childForceExpandH: false);

            // Reconnect banner
            _reconnectBannerGo = NativeUiFactory.CreatePanel(_preLobbyGo.transform, "ReconnectBanner", _theme.PanelSprite, _theme.PanelImageType, new Color(0.18f, 0.28f, 0.14f, 0.95f), raycastTarget: false, outlineColor: _theme.ColorHappyGreen, outlineSize: 1f);
            NativeUiFactory.AddLayoutElement(_reconnectBannerGo, prefH: 46f, minH: 46f);
            NativeUiFactory.AddHorizontalLayout(_reconnectBannerGo, 14, 14, 6, 6, 10f, childForceExpandW: false, childForceExpandH: false, align: TextAnchor.MiddleLeft);
            _reconnectBannerText = NativeUiFactory.CreateText(_reconnectBannerGo.transform, "Text", _theme, "Ostatni mecz nadal może trwać.", 14, TextAnchor.MiddleLeft, _theme.TextPrimary, FontStyle.Bold);
            NativeUiFactory.AddLayoutElement(_reconnectBannerText.gameObject, flexW: 1f, prefH: 30f);
            NativeButton reconnectBtn = NativeUiFactory.CreateButton(_reconnectBannerGo.transform, "ReconnectBtn", _theme, "Wróć do gry", 14, _theme.BtnGreen, () => _mgr.ReconnectClient());
            NativeUiFactory.AddLayoutElement(reconnectBtn.GameObject, prefW: 150f, prefH: 32f);
            _reconnectBannerGo.SetActive(false);

            // Tabs
            GameObject tabBar = NativeUiFactory.CreateRectObject("TabBar", _preLobbyGo.transform);
            NativeUiFactory.AddLayoutElement(tabBar, prefH: 42f, minH: 42f);
            NativeUiFactory.AddHorizontalLayout(tabBar, 0, 0, 0, 0, 10f, childForceExpandW: true, childForceExpandH: true);

            _tabBrowseBtn = NativeUiFactory.CreateButton(tabBar.transform, "TabBrowse", _theme, "Znajdź grę (LAN / Radmin VPN / ZeroTier)", 15, _theme.BtnBlue, () =>
            {
                _preLobbyTab = 0;
                _lastBrowserFingerprint = "__force__";
                RefreshDynamicUi();
            }, hoverScale: 1.02f);

            _tabHostBtn = NativeUiFactory.CreateButton(tabBar.transform, "TabHost", _theme, "Stwórz pokój (Host — do " + ProtocolConstants.MaxHumanPlayers + " graczy)", 15, _theme.BtnNeutral, () =>
            {
                _preLobbyTab = 1;
                _lastIpFingerprint = "__force__";
                RefreshDynamicUi();
            }, hoverScale: 1.02f);

            // Tab content area
            GameObject tabContent = NativeUiFactory.CreateRectObject("TabContent", _preLobbyGo.transform);
            NativeUiFactory.AddLayoutElement(tabContent, flexH: 1f, minH: 350f);

            BuildBrowserTab(tabContent.transform);
            BuildHostTab(tabContent.transform);
        }

        private void BuildBrowserTab(Transform parent)
        {
            _browserTabGo = NativeUiFactory.CreateRectObject("BrowserTab", parent);
            NativeUiFactory.Stretch(_browserTabGo.GetComponent<RectTransform>());
            NativeUiFactory.AddVerticalLayout(_browserTabGo, 0, 0, 0, 0, 10f, childForceExpandW: true, childForceExpandH: false);

            // Server List Card
            GameObject listCard = NativeUiFactory.CreatePanel(_browserTabGo.transform, "ServerListCard", _theme.PanelSprite, _theme.PanelImageType, _theme.CardBg, raycastTarget: false, outlineColor: new Color(0.60f, 0.50f, 0.25f, 0.45f), outlineSize: 1f);
            NativeUiFactory.AddLayoutElement(listCard, flexH: 1f, minH: 260f);
            NativeUiFactory.AddVerticalLayout(listCard, 12, 12, 10, 12, 8f, childForceExpandW: true, childForceExpandH: false);

            GameObject listHeader = NativeUiFactory.CreateRectObject("ListHeader", listCard.transform);
            NativeUiFactory.AddLayoutElement(listHeader, prefH: 32f, minH: 32f);
            NativeUiFactory.AddHorizontalLayout(listHeader, 0, 0, 0, 0, 8f, childForceExpandW: false, childForceExpandH: false, align: TextAnchor.MiddleLeft);

            Text listTitle = NativeUiFactory.CreateText(listHeader.transform, "Title", _theme, "Wykryte gry w sieci lokalnej / VPN (UDP " + ProtocolConstants.DiscoveryPort + ")", 15, TextAnchor.MiddleLeft, _theme.TextGold, FontStyle.Bold, addShadow: true);
            NativeUiFactory.AddLayoutElement(listTitle.gameObject, flexW: 1f, prefH: 28f);

            NativeButton refreshBtn = NativeUiFactory.CreateButton(listHeader.transform, "RefreshBtn", _theme, "Odśwież", 13, _theme.BtnBlue, () =>
            {
                if (_mgr.Discovery != null)
                {
                    if (!_mgr.Discovery.IsBrowsing) _mgr.Discovery.StartBrowsing();
                    _mgr.Discovery.SendProbe();
                }
                _lastBrowserFingerprint = "__force__";
                _nextBrowserRefresh = 0f;
            });
            NativeUiFactory.AddLayoutElement(refreshBtn.GameObject, prefW: 110f, prefH: 30f);

            _browserScroll = NativeUiFactory.CreateScrollView(listCard.transform, "ServerScroll", _theme, isGrid: false, spacing: new Vector2(0f, 6f), pad: 6);
            NativeUiFactory.AddLayoutElement(_browserScroll.Root, flexH: 1f, minH: 220f);

            _browserEmptyText = NativeUiFactory.CreateText(_browserScroll.Viewport, "EmptyText", _theme,
                "Brak wykrytych gier.\nPoproś Hosta o kliknięcie „Stwórz pokój”, albo połącz się ręcznie przez IP poniżej.",
                15, TextAnchor.MiddleCenter, _theme.TextMuted, FontStyle.Italic);
            NativeUiFactory.Stretch(_browserEmptyText.rectTransform, 40f, 20f, 40f, 20f);

            // Direct IP Card
            GameObject directCard = NativeUiFactory.CreatePanel(_browserTabGo.transform, "DirectIpCard", _theme.PanelSprite, _theme.PanelImageType, _theme.CardBg, raycastTarget: false, outlineColor: new Color(0.60f, 0.50f, 0.25f, 0.45f), outlineSize: 1f);
            NativeUiFactory.AddLayoutElement(directCard, prefH: 82f, minH: 82f);
            NativeUiFactory.AddVerticalLayout(directCard, 12, 12, 8, 10, 6f, childForceExpandW: true, childForceExpandH: false);

            Text directTitle = NativeUiFactory.CreateText(directCard.transform, "Title", _theme, "Połączenie bezpośrednie (IP:Port — np. Radmin VPN / ZeroTier / 127.0.0.1)", 14, TextAnchor.MiddleLeft, _theme.TextGold, FontStyle.Bold);
            NativeUiFactory.AddLayoutElement(directTitle.gameObject, prefH: 22f);

            GameObject directRow = NativeUiFactory.CreateRectObject("Row", directCard.transform);
            NativeUiFactory.AddLayoutElement(directRow, prefH: 34f, minH: 34f);
            NativeUiFactory.AddHorizontalLayout(directRow, 0, 0, 0, 0, 8f, childForceExpandW: false, childForceExpandH: false, align: TextAnchor.MiddleLeft);

            Text ipLbl = NativeUiFactory.CreateText(directRow.transform, "IpLabel", _theme, "IP:", 14, TextAnchor.MiddleRight, _theme.TextPrimary, FontStyle.Bold);
            NativeUiFactory.AddLayoutElement(ipLbl.gameObject, prefW: 30f, prefH: 32f);

            _joinIpInput = NativeUiFactory.CreateInputField(directRow.transform, "IpInput", _theme, "np. 26.x.x.x lub 127.0.0.1", 45, 14, val =>
            {
                if (!_suppressEvents) _joinIpText = val;
            }, val => ConnectDirectIp());
            NativeUiFactory.AddLayoutElement(_joinIpInput.gameObject, flexW: 1f, prefH: 32f);
            SetInputText(_joinIpInput, _joinIpText);

            Text portLbl = NativeUiFactory.CreateText(directRow.transform, "PortLabel", _theme, "Port:", 14, TextAnchor.MiddleRight, _theme.TextPrimary, FontStyle.Bold);
            NativeUiFactory.AddLayoutElement(portLbl.gameObject, prefW: 48f, prefH: 32f);

            _joinPortInput = NativeUiFactory.CreateInputField(directRow.transform, "PortInput", _theme, "25565", 6, 14, val =>
            {
                if (!_suppressEvents) _joinPortText = val;
            }, val => ConnectDirectIp());
            NativeUiFactory.AddLayoutElement(_joinPortInput.gameObject, prefW: 90f, prefH: 32f);
            SetInputText(_joinPortInput, _joinPortText);

            NativeButton connectBtn = NativeUiFactory.CreateButton(directRow.transform, "ConnectBtn", _theme, "Połącz", 14, _theme.BtnBlue, ConnectDirectIp);
            NativeUiFactory.AddLayoutElement(connectBtn.GameObject, prefW: 130f, prefH: 34f);
        }

        private void ConnectDirectIp()
        {
            int port;
            if (!int.TryParse(_joinPortText, out port) || port <= 0 || port > 65535) port = ProtocolConstants.DefaultPort;
            _mgr.StartClient((_joinIpText ?? "").Trim(), port, _playerNameText);
        }

        private void BuildHostTab(Transform parent)
        {
            _hostTabGo = NativeUiFactory.CreateRectObject("HostTab", parent);
            NativeUiFactory.Stretch(_hostTabGo.GetComponent<RectTransform>());
            NativeUiFactory.AddVerticalLayout(_hostTabGo, 0, 0, 0, 0, 10f, childForceExpandW: true, childForceExpandH: false);

            GameObject card = NativeUiFactory.CreatePanel(_hostTabGo.transform, "HostCard", _theme.PanelSprite, _theme.PanelImageType, _theme.CardBg, raycastTarget: false, outlineColor: new Color(0.60f, 0.50f, 0.25f, 0.45f), outlineSize: 1f);
            NativeUiFactory.AddLayoutElement(card, flexH: 1f, minH: 320f);
            NativeUiFactory.AddVerticalLayout(card, 18, 18, 14, 16, 10f, childForceExpandW: true, childForceExpandH: false);

            Text title = NativeUiFactory.CreateText(card.transform, "Title", _theme, "Konfiguracja pokoju (do " + ProtocolConstants.MaxHumanPlayers + " graczy)", 16, TextAnchor.MiddleLeft, _theme.TextGold, FontStyle.Bold, addShadow: true);
            NativeUiFactory.AddLayoutElement(title.gameObject, prefH: 26f);

            // Room name row
            GameObject rNameRow = NativeUiFactory.CreateRectObject("RoomNameRow", card.transform);
            NativeUiFactory.AddLayoutElement(rNameRow, prefH: 34f, minH: 34f);
            NativeUiFactory.AddHorizontalLayout(rNameRow, 0, 0, 0, 0, 10f, childForceExpandW: false, childForceExpandH: false, align: TextAnchor.MiddleLeft);
            Text rnLbl = NativeUiFactory.CreateText(rNameRow.transform, "Label", _theme, "Nazwa pokoju:", 14, TextAnchor.MiddleLeft, _theme.TextPrimary, FontStyle.Bold);
            NativeUiFactory.AddLayoutElement(rnLbl.gameObject, prefW: 130f, prefH: 30f);
            _roomNameInput = NativeUiFactory.CreateInputField(rNameRow.transform, "RoomNameInput", _theme, "Np. Bitwa ze znajomymi", 32, 14, val =>
            {
                if (!_suppressEvents) _roomNameText = val;
            });
            NativeUiFactory.AddLayoutElement(_roomNameInput.gameObject, prefW: 420f, prefH: 32f);
            SetInputText(_roomNameInput, _roomNameText);

            _roomNameHintText = NativeUiFactory.CreateText(card.transform, "RoomHint", _theme, "Zostaw puste, aby użyć „Pokój " + ModSettings.SanitizeNick(_playerNameText, "Player") + "”.", 12, TextAnchor.MiddleLeft, _theme.TextMuted, FontStyle.Italic);
            NativeUiFactory.AddLayoutElement(_roomNameHintText.gameObject, prefH: 20f);

            // Port + Broadcast row
            GameObject portRow = NativeUiFactory.CreateRectObject("PortRow", card.transform);
            NativeUiFactory.AddLayoutElement(portRow, prefH: 34f, minH: 34f);
            NativeUiFactory.AddHorizontalLayout(portRow, 0, 0, 0, 0, 10f, childForceExpandW: false, childForceExpandH: false, align: TextAnchor.MiddleLeft);
            Text pLbl = NativeUiFactory.CreateText(portRow.transform, "Label", _theme, "Port TCP:", 14, TextAnchor.MiddleLeft, _theme.TextPrimary, FontStyle.Bold);
            NativeUiFactory.AddLayoutElement(pLbl.gameObject, prefW: 130f, prefH: 30f);
            _hostPortInput = NativeUiFactory.CreateInputField(portRow.transform, "HostPortInput", _theme, "25565", 6, 14, val =>
            {
                if (!_suppressEvents) _hostPortText = val;
            });
            NativeUiFactory.AddLayoutElement(_hostPortInput.gameObject, prefW: 100f, prefH: 32f);
            SetInputText(_hostPortInput, _hostPortText);

            GameObject pGap = NativeUiFactory.CreateRectObject("Gap", portRow.transform);
            NativeUiFactory.AddLayoutElement(pGap, prefW: 18f);

            _lanBroadcastToggle = NativeUiFactory.CreateToggle(portRow.transform, "BroadcastToggle", _theme, "Widoczny w LAN / Radmin VPN (UDP " + ProtocolConstants.DiscoveryPort + ")", ModSettings.BroadcastLan, 13, val =>
            {
                if (!_suppressEvents) ModSettings.BroadcastLan = val;
            });
            NativeUiFactory.AddLayoutElement(_lanBroadcastToggle.gameObject, flexW: 1f, prefH: 30f);

            // Local IP addresses list
            Text ipHeader = NativeUiFactory.CreateText(card.transform, "IpHeader", _theme, "Twoje adresy IP (wyślij znajomym, jeśli auto-wykrywanie nie działa):", 14, TextAnchor.MiddleLeft, _theme.TextGold, FontStyle.Bold);
            NativeUiFactory.AddLayoutElement(ipHeader.gameObject, prefH: 24f);

            GameObject ipList = NativeUiFactory.CreatePanel(card.transform, "IpListBox", null, Image.Type.Simple, _theme.RowBg, raycastTarget: false, outlineColor: new Color(0.45f, 0.40f, 0.30f, 0.45f), outlineSize: 1f);
            NativeUiFactory.AddLayoutElement(ipList, prefH: 152f, minH: 120f);
            NativeUiFactory.AddVerticalLayout(ipList, 10, 10, 8, 8, 6f, childForceExpandW: true, childForceExpandH: false);
            _localIpsContainer = ipList.transform;

            _copiedNoticeText = NativeUiFactory.CreateText(card.transform, "CopiedNotice", _theme, "", 13, TextAnchor.MiddleLeft, _theme.TextStat, FontStyle.Bold);
            NativeUiFactory.AddLayoutElement(_copiedNoticeText.gameObject, prefH: 20f);

            GameObject flex = NativeUiFactory.CreateRectObject("Flex", card.transform);
            NativeUiFactory.AddLayoutElement(flex, flexH: 1f);

            NativeButton createBtn = NativeUiFactory.CreateButton(card.transform, "CreateRoomBtn", _theme, "UTWÓRZ POKÓJ (HOST)", 18, _theme.BtnGreen, () =>
            {
                int port;
                if (!int.TryParse(_hostPortText, out port) || port <= 0 || port > 65535) port = ProtocolConstants.DefaultPort;
                uint sd;
                if (!uint.TryParse(_seedText, out sd)) sd = (uint)UnityEngine.Random.Range(10000, 99999999);
                _mgr.Session.Lobby.Seed = sd;
                string cleanNick = ModSettings.SanitizeNick(_playerNameText, "Player");
                _mgr.Session.Lobby.HostName = cleanNick;
                ModSettings.PlayerName = cleanNick;
                ModSettings.RoomName = ModSettings.SanitizeRoomName(_roomNameText);
                ModSettings.HostPort = port;
                _mgr.Session.RoomName = ModSettings.RoomName;
                _mgr.StartHost(port);
            }, hoverScale: 1.02f);
            NativeUiFactory.AddLayoutElement(createBtn.GameObject, prefH: 52f, minH: 48f);

            _hostTabGo.SetActive(false);
        }

        private void BuildRoomLobby(Transform parent)
        {
            _roomLobbyGo = NativeUiFactory.CreateRectObject("RoomLobby", parent);
            NativeUiFactory.Stretch(_roomLobbyGo.GetComponent<RectTransform>());
            NativeUiFactory.AddVerticalLayout(_roomLobbyGo, 0, 0, 0, 0, 8f, childForceExpandW: true, childForceExpandH: false);

            GameObject cols = NativeUiFactory.CreateRectObject("Columns", _roomLobbyGo.transform);
            NativeUiFactory.AddLayoutElement(cols, flexH: 1f, minH: 430f);
            NativeUiFactory.AddHorizontalLayout(cols, 0, 0, 0, 0, 10f, childForceExpandW: false, childForceExpandH: true);

            // LEFT COLUMN (~640px): Players + Leader Grid + Chat
            GameObject leftCol = NativeUiFactory.CreateRectObject("LeftColumn", cols.transform);
            NativeUiFactory.AddLayoutElement(leftCol, prefW: 642f, minW: 540f, flexW: 1.15f);
            NativeUiFactory.AddVerticalLayout(leftCol, 0, 0, 0, 0, 8f, childForceExpandW: true, childForceExpandH: false);

            BuildPlayersCard(leftCol.transform);
            BuildLeaderGridCard(leftCol.transform);
            BuildChatCard(leftCol.transform);

            // RIGHT COLUMN (~500px): Match Settings
            GameObject rightCol = NativeUiFactory.CreateRectObject("RightColumn", cols.transform);
            NativeUiFactory.AddLayoutElement(rightCol, prefW: 500f, minW: 420f, flexW: 0.9f);
            NativeUiFactory.AddVerticalLayout(rightCol, 0, 0, 0, 0, 8f, childForceExpandW: true, childForceExpandH: false);

            BuildSettingsCard(rightCol.transform);

            // Bottom Action Bar
            GameObject bottom = NativeUiFactory.CreateRectObject("BottomBar", _roomLobbyGo.transform);
            NativeUiFactory.AddLayoutElement(bottom, prefH: 48f, minH: 48f);
            NativeUiFactory.AddHorizontalLayout(bottom, 0, 0, 0, 0, 10f, childForceExpandW: false, childForceExpandH: true);

            _primaryActionBtn = NativeUiFactory.CreateButton(bottom.transform, "PrimaryAction", _theme, "ROZPOCZNIJ MECZ", 16, _theme.BtnGreen, OnPrimaryActionClicked, hoverScale: 1.02f);
            NativeUiFactory.AddLayoutElement(_primaryActionBtn.GameObject, flexW: 1f, prefH: 46f);

            _secondaryActionBtn = NativeUiFactory.CreateButton(bottom.transform, "SecondaryAction", _theme, "Zamknij pokój", 14, _theme.BtnRed, OnSecondaryActionClicked, hoverScale: 1.03f);
            NativeUiFactory.AddLayoutElement(_secondaryActionBtn.GameObject, prefW: 170f, prefH: 46f);

            _roomLobbyGo.SetActive(false);
        }

        private void BuildPlayersCard(Transform parent)
        {
            GameObject card = NativeUiFactory.CreatePanel(parent, "PlayersCard", _theme.PanelSprite, _theme.PanelImageType, _theme.CardBg, raycastTarget: false, outlineColor: new Color(0.60f, 0.50f, 0.25f, 0.45f), outlineSize: 1f);
            NativeUiFactory.AddLayoutElement(card, prefH: 178f, minH: 165f);
            NativeUiFactory.AddVerticalLayout(card, 10, 10, 6, 6, 4f, childForceExpandW: true, childForceExpandH: false);

            _playersHeaderText = NativeUiFactory.CreateText(card.transform, "Header", _theme, "Gracze w pokoju (1/" + ProtocolConstants.MaxHumanPlayers + ")", 14, TextAnchor.MiddleLeft, _theme.TextGold, FontStyle.Bold, addShadow: true);
            NativeUiFactory.AddLayoutElement(_playersHeaderText.gameObject, prefH: 20f);

            for (int i = 0; i < ProtocolConstants.MaxHumanPlayers; i++)
            {
                int slotIdx = i;
                GameObject row = NativeUiFactory.CreatePanel(card.transform, "Slot_" + i, null, Image.Type.Simple, _theme.RowBg, raycastTarget: true);
                NativeUiFactory.AddLayoutElement(row, prefH: 28f, minH: 26f);
                NativeUiFactory.AddHorizontalLayout(row, 6, 6, 2, 2, 6f, childForceExpandW: false, childForceExpandH: false, align: TextAnchor.MiddleLeft);

                GameObject sw = NativeUiFactory.CreatePanel(row.transform, "Swatch", null, Image.Type.Simple, SlotColors[i], raycastTarget: false);
                NativeUiFactory.AddLayoutElement(sw, prefW: 10f, prefH: 18f);

                GameObject portGo = NativeUiFactory.CreateRectObject("Portrait", row.transform);
                NativeUiFactory.AddLayoutElement(portGo, prefW: 24f, prefH: 24f);
                Image portImg = portGo.AddComponent<Image>();
                portImg.preserveAspect = true;
                portImg.raycastTarget = false;

                Text nameTxt = NativeUiFactory.CreateText(row.transform, "Name", _theme, "-", 13, TextAnchor.MiddleLeft, _theme.TextPrimary, FontStyle.Bold);
                NativeUiFactory.AddLayoutElement(nameTxt.gameObject, flexW: 1f, prefH: 24f);

                GameObject badgeGo = NativeUiFactory.CreatePanel(row.transform, "Badge", null, Image.Type.Simple, _theme.BtnBlue, raycastTarget: false);
                NativeUiFactory.AddLayoutElement(badgeGo, prefW: 72f, prefH: 20f);
                Text badgeTxt = NativeUiFactory.CreateText(badgeGo.transform, "Text", _theme, "HOST", 11, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
                NativeUiFactory.Stretch(badgeTxt.rectTransform);

                NativeButton kickBtn = NativeUiFactory.CreateButton(row.transform, "KickBtn", _theme, "X", 11, _theme.BtnRed, () =>
                {
                    PlayerSlotRow sr = _slotRows[slotIdx];
                    if (sr != null && sr.BoundPeerId > 0) _mgr.KickPeer(sr.BoundPeerId);
                }, hoverScale: 1.08f, addOutline: false);
                NativeUiFactory.AddLayoutElement(kickBtn.GameObject, prefW: 24f, prefH: 20f);

                NativeHoverFeedback hover = row.AddComponent<NativeHoverFeedback>();
                hover.HoverScale = 1.0f;
                hover.PlayClickSound = false;
                hover.OnEnter = ed =>
                {
                    PlayerSlotRow sr = _slotRows[slotIdx];
                    if (sr != null && sr.BoundRace != null) ShowTooltip(sr.BoundRace);
                };
                hover.OnExit = () =>
                {
                    PlayerSlotRow sr = _slotRows[slotIdx];
                    if (sr != null && _hoveredRace == sr.BoundRace) HideTooltip();
                };

                _slotRows[i] = new PlayerSlotRow
                {
                    Root = row,
                    Swatch = sw.GetComponent<Image>(),
                    Portrait = portImg,
                    NameText = nameTxt,
                    BadgeBg = badgeGo.GetComponent<Image>(),
                    BadgeText = badgeTxt,
                    KickBtn = kickBtn,
                    Hover = hover
                };
            }

            GameObject footerRow = NativeUiFactory.CreateRectObject("Footer", card.transform);
            NativeUiFactory.AddLayoutElement(footerRow, prefH: 18f);
            NativeUiFactory.AddHorizontalLayout(footerRow, 2, 2, 0, 0, 8f, childForceExpandW: false, childForceExpandH: false);
            _playersFreeText = NativeUiFactory.CreateText(footerRow.transform, "FreeSlots", _theme, "", 11, TextAnchor.MiddleLeft, _theme.TextMuted);
            NativeUiFactory.AddLayoutElement(_playersFreeText.gameObject, flexW: 1f, prefH: 16f);
            _playersAiText = NativeUiFactory.CreateText(footerRow.transform, "AiSummary", _theme, "", 11, TextAnchor.MiddleRight, _theme.TextGold, FontStyle.Bold);
            NativeUiFactory.AddLayoutElement(_playersAiText.gameObject, prefW: 150f, prefH: 16f);
        }

        private void BuildLeaderGridCard(Transform parent)
        {
            GameObject card = NativeUiFactory.CreatePanel(parent, "LeaderCard", _theme.PanelSprite, _theme.PanelImageType, _theme.CardBg, raycastTarget: false, outlineColor: new Color(0.60f, 0.50f, 0.25f, 0.45f), outlineSize: 1f);
            NativeUiFactory.AddLayoutElement(card, flexH: 1f, minH: 210f);
            NativeUiFactory.AddVerticalLayout(card, 10, 10, 6, 6, 4f, childForceExpandW: true, childForceExpandH: false);

            _leaderCardTitleText = NativeUiFactory.CreateText(card.transform, "Title", _theme, "Twój lider (najedź dla opisu)", 14, TextAnchor.MiddleLeft, _theme.TextGold, FontStyle.Bold, addShadow: true);
            NativeUiFactory.AddLayoutElement(_leaderCardTitleText.gameObject, prefH: 20f);

            _raceScroll = NativeUiFactory.CreateScrollView(card.transform, "RaceScroll", _theme, isGrid: true, gridColumns: 5, cellSize: new Vector2(114f, 84f), spacing: new Vector2(5f, 5f), pad: 4);
            NativeUiFactory.AddLayoutElement(_raceScroll.Root, flexH: 1f, minH: 145f);

            _selectedLeaderPreviewText = NativeUiFactory.CreateText(card.transform, "SelectedPreview", _theme, "", 11, TextAnchor.MiddleLeft, _theme.TextMuted, FontStyle.Normal);
            NativeUiFactory.AddLayoutElement(_selectedLeaderPreviewText.gameObject, prefH: 30f, minH: 26f);

            RebuildRaceTiles();
        }

        private void RebuildRaceTiles()
        {
            if (_raceScroll == null) return;
            for (int i = _raceScroll.Content.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(_raceScroll.Content.GetChild(i).gameObject);
            }
            _raceTiles.Clear();

            List<Race> races = GetSelectableRaces();
            if (races.Count == 0)
            {
                _racesBuilt = false;
                return;
            }

            for (int i = 0; i < races.Count; i++)
            {
                Race r = races[i];
                GameObject tile = NativeUiFactory.CreatePanel(_raceScroll.Content, "Race_" + r.id, _theme.RaceTileSprite, _theme.RaceTileImageType, _theme.TileBg, raycastTarget: true, outlineColor: new Color(0.1f, 0.08f, 0.06f, 0.7f), outlineSize: 1.5f);
                Image bg = tile.GetComponent<Image>();
                Outline ol = tile.GetComponent<Outline>();

                Button btn = tile.AddComponent<Button>();
                btn.targetGraphic = bg;
                Navigation nav = new Navigation { mode = Navigation.Mode.None };
                btn.navigation = nav;

                Race captured = r;
                btn.onClick.AddListener(() => OnRaceTileClicked(captured));

                GameObject portGo = NativeUiFactory.CreateRectObject("Portrait", tile.transform);
                RectTransform portRt = portGo.GetComponent<RectTransform>();
                portRt.anchorMin = new Vector2(0.5f, 1f);
                portRt.anchorMax = new Vector2(0.5f, 1f);
                portRt.pivot = new Vector2(0.5f, 1f);
                portRt.anchoredPosition = new Vector2(0f, -5f);
                portRt.sizeDelta = new Vector2(46f, 46f);
                Image portImg = portGo.AddComponent<Image>();
                portImg.sprite = r.sprite;
                portImg.preserveAspect = true;
                portImg.raycastTarget = false;

                Text nameTxt = NativeUiFactory.CreateText(tile.transform, "Name", _theme, r.name, 11, TextAnchor.UpperCenter, _theme.TextPrimary, FontStyle.Bold, addShadow: true);
                RectTransform nameRt = nameTxt.rectTransform;
                nameRt.anchorMin = new Vector2(0f, 0f);
                nameRt.anchorMax = new Vector2(1f, 0f);
                nameRt.pivot = new Vector2(0.5f, 0f);
                nameRt.anchoredPosition = new Vector2(0f, 2f);
                nameRt.sizeDelta = new Vector2(-6f, 30f);

                NativeHoverFeedback hover = tile.AddComponent<NativeHoverFeedback>();
                hover.HoverScale = 1.05f;
                hover.PlayClickSound = true;
                hover.OnEnter = ed => ShowTooltip(captured);
                hover.OnExit = () =>
                {
                    if (_hoveredRace == captured) HideTooltip();
                };

                _raceTiles.Add(new RaceTileRef
                {
                    Root = tile,
                    Race = r,
                    Bg = bg,
                    Outline = ol,
                    Portrait = portImg,
                    NameText = nameTxt,
                    Button = btn
                });
            }
            _racesBuilt = true;
        }

        private void OnRaceTileClicked(Race r)
        {
            SessionState s = _mgr.Session;
            if (r == null || s.IsInMatch) return;
            if (s.Role == MpRole.Client && s.Lobby.Mode == MpMode.ArchonCoop) return;

            if (s.IsClient)
            {
                if (s.Lobby.ClientRaceId != r.id)
                {
                    s.Lobby.ClientRaceId = r.id;
                    ModSettings.LastClientRaceId = r.id;
                    _mgr.SendClientLobbyUpdate();
                }
            }
            else
            {
                if (s.Lobby.HostRaceId != r.id)
                {
                    s.Lobby.HostRaceId = r.id;
                    ModSettings.LastHostRaceId = r.id;
                    _mgr.BroadcastLobbyState();
                }
            }
            RefreshDynamicUi();
        }

        private void BuildChatCard(Transform parent)
        {
            GameObject card = NativeUiFactory.CreatePanel(parent, "ChatCard", _theme.PanelSprite, _theme.PanelImageType, _theme.CardBg, raycastTarget: false, outlineColor: new Color(0.60f, 0.50f, 0.25f, 0.45f), outlineSize: 1f);
            NativeUiFactory.AddLayoutElement(card, prefH: 132f, minH: 120f);
            NativeUiFactory.AddVerticalLayout(card, 10, 10, 6, 6, 4f, childForceExpandW: true, childForceExpandH: false);

            Text title = NativeUiFactory.CreateText(card.transform, "Title", _theme, "Czat w lobby", 13, TextAnchor.MiddleLeft, _theme.TextGold, FontStyle.Bold, addShadow: true);
            NativeUiFactory.AddLayoutElement(title.gameObject, prefH: 18f);

            _chatScroll = NativeUiFactory.CreateScrollView(card.transform, "ChatScroll", _theme, isGrid: false, spacing: new Vector2(0f, 2f), pad: 4);
            NativeUiFactory.AddLayoutElement(_chatScroll.Root, flexH: 1f, minH: 60f);

            _chatBodyText = NativeUiFactory.CreateText(_chatScroll.Content, "ChatText", _theme, "", 12, TextAnchor.LowerLeft, _theme.TextPrimary);
            _chatBodyText.verticalOverflow = VerticalWrapMode.Overflow;
            NativeUiFactory.AddLayoutElement(_chatBodyText.gameObject, flexW: 1f);

            GameObject inputRow = NativeUiFactory.CreateRectObject("InputRow", card.transform);
            NativeUiFactory.AddLayoutElement(inputRow, prefH: 28f, minH: 28f);
            NativeUiFactory.AddHorizontalLayout(inputRow, 0, 0, 0, 0, 6f, childForceExpandW: false, childForceExpandH: false, align: TextAnchor.MiddleLeft);

            _chatInput = NativeUiFactory.CreateInputField(inputRow.transform, "ChatInput", _theme, "Napisz wiadomość...", 140, 12, null, val => SendChatMessage());
            NativeUiFactory.AddLayoutElement(_chatInput.gameObject, flexW: 1f, prefH: 26f);

            NativeButton sendBtn = NativeUiFactory.CreateButton(inputRow.transform, "SendBtn", _theme, "Wyślij", 12, _theme.BtnBlue, SendChatMessage);
            NativeUiFactory.AddLayoutElement(sendBtn.GameObject, prefW: 80f, prefH: 26f);
        }

        private void SendChatMessage()
        {
            if (_chatInput == null) return;
            string txt = (_chatInput.text ?? "").Trim();
            if (string.IsNullOrEmpty(txt)) return;
            _mgr.SendLobbyChat(txt);
            SetInputText(_chatInput, "");
            _chatInput.ActivateInputField();
        }

        private void BuildSettingsCard(Transform parent)
        {
            GameObject card = NativeUiFactory.CreatePanel(parent, "SettingsCard", _theme.PanelSprite, _theme.PanelImageType, _theme.CardBg, raycastTarget: false, outlineColor: new Color(0.60f, 0.50f, 0.25f, 0.45f), outlineSize: 1f);
            NativeUiFactory.AddLayoutElement(card, flexH: 1f, minH: 430f);
            NativeUiFactory.AddVerticalLayout(card, 14, 14, 10, 12, 6f, childForceExpandW: true, childForceExpandH: false);

            Text title = NativeUiFactory.CreateText(card.transform, "Title", _theme, "Ustawienia meczu", 16, TextAnchor.MiddleLeft, _theme.TextGold, FontStyle.Bold, addShadow: true);
            NativeUiFactory.AddLayoutElement(title.gameObject, prefH: 24f);

            // Multiplayer Mode
            AddSmallLabel(card.transform, "Tryb rozgrywki:");
            string[] modeNames =
            {
                "Archon Co-op (wspólne królestwo vs AI)",
                "Osobne Imperia — PvP (2–4 graczy FFA)",
                "Osobne Imperia — Sojusz (Co-op vs AI)"
            };
            MpMode[] modeVals = { MpMode.ArchonCoop, MpMode.SeparatePvP, MpMode.SeparateCoop };
            for (int i = 0; i < 3; i++)
            {
                MpMode m = modeVals[i];
                _modeBtns[i] = NativeUiFactory.CreateButton(card.transform, "Mode_" + i, _theme, modeNames[i], 13, _theme.BtnNeutral, () =>
                {
                    if (!CanHostEditSettings()) return;
                    if (_mgr.Session.Lobby.Mode != m)
                    {
                        _mgr.Session.Lobby.Mode = m;
                        ModSettings.LastMode = (int)m;
                        _mgr.BroadcastLobbyState();
                        RefreshDynamicUi();
                    }
                }, hoverScale: 1.02f);
                NativeUiFactory.AddLayoutElement(_modeBtns[i].GameObject, prefH: 30f);
            }

            // Map Goal
            AddSmallLabel(card.transform, "Cel mapy:");
            GameObject gmRow = NativeUiFactory.CreateRectObject("GameModeRow", card.transform);
            NativeUiFactory.AddLayoutElement(gmRow, prefH: 30f);
            NativeUiFactory.AddHorizontalLayout(gmRow, 0, 0, 0, 0, 5f, childForceExpandW: true, childForceExpandH: true);
            for (int i = 0; i < GameModeLabels.Length; i++)
            {
                int gm = i;
                _gameModeBtns[i] = NativeUiFactory.CreateButton(gmRow.transform, "GameMode_" + i, _theme, GameModeLabels[i], 12, _theme.BtnNeutral, () =>
                {
                    if (!CanHostEditSettings()) return;
                    if (_mgr.Session.Lobby.GameModeId != gm)
                    {
                        _mgr.Session.Lobby.GameModeId = gm;
                        ModSettings.LastGameModeId = gm;
                        _mgr.BroadcastLobbyState();
                        RefreshDynamicUi();
                    }
                }, hoverScale: 1.03f);
            }

            // Map Size (2 clean rows of 4 buttons, up to Epic 15x15 = 225 circles)
            _mapSizeHeaderText = NativeUiFactory.CreateText(card.transform, "Lbl_MapSize", _theme, "Rozmiar mapy:", 12, TextAnchor.MiddleLeft, _theme.TextMuted, FontStyle.Bold);
            NativeUiFactory.AddLayoutElement(_mapSizeHeaderText.gameObject, prefH: 16f);

            for (int rowIdx = 0; rowIdx < 2; rowIdx++)
            {
                GameObject szRow = NativeUiFactory.CreateRectObject("MapSizeRow" + (rowIdx + 1), card.transform);
                NativeUiFactory.AddLayoutElement(szRow, prefH: 28f);
                NativeUiFactory.AddHorizontalLayout(szRow, 0, 0, 0, 0, 5f, childForceExpandW: true, childForceExpandH: true);
                int start = rowIdx * 4;
                int end = Mathf.Min(start + 4, MapSizeValues.Length);
                for (int i = start; i < end; i++)
                {
                    int sz = MapSizeValues[i];
                    _mapSizeBtns[i] = NativeUiFactory.CreateButton(szRow.transform, "Size_" + sz, _theme, MapSizeLabels[i], 11, _theme.BtnNeutral, () =>
                    {
                        if (!CanHostEditSettings()) return;
                        if (_mgr.Session.Lobby.MapSize != sz)
                        {
                            _mgr.Session.Lobby.MapSize = sz;
                            ModSettings.LastMapSize = sz;
                            _mgr.BroadcastLobbyState();
                            RefreshDynamicUi();
                        }
                    }, hoverScale: 1.03f);
                }
            }

            // Difficulty Stepper
            BuildStepperRow(card.transform, "Trudność mapy:", out _diffPrevBtn, out _diffValueText, out _diffNextBtn,
                () => StepDifficulty(-1), () => StepDifficulty(1));

            // AI Count Stepper
            BuildStepperRow(card.transform, "Liczba AI:", out _aiMinusBtn, out _aiCountText, out _aiPlusBtn,
                () => StepAiCount(-1), () => StepAiCount(1), "-", "+");

            // AI Difficulty Stepper
            BuildStepperRow(card.transform, "Poziom AI:", out _aiDiffPrevBtn, out _aiDiffValueText, out _aiDiffNextBtn,
                () => StepAiDifficulty(-1), () => StepAiDifficulty(1));

            // Seed row
            GameObject seedRow = NativeUiFactory.CreateRectObject("SeedRow", card.transform);
            NativeUiFactory.AddLayoutElement(seedRow, prefH: 32f);
            NativeUiFactory.AddHorizontalLayout(seedRow, 0, 0, 0, 0, 8f, childForceExpandW: false, childForceExpandH: false, align: TextAnchor.MiddleLeft);
            Text sLbl = NativeUiFactory.CreateText(seedRow.transform, "Label", _theme, "Seed:", 13, TextAnchor.MiddleLeft, _theme.TextPrimary, FontStyle.Bold);
            NativeUiFactory.AddLayoutElement(sLbl.gameObject, prefW: 130f, prefH: 28f);

            _seedInput = NativeUiFactory.CreateInputField(seedRow.transform, "SeedInput", _theme, "123456", 12, 13, val =>
            {
                if (_suppressEvents || !CanHostEditSettings()) return;
                _seedText = val;
                uint parsed;
                if (uint.TryParse(_seedText, out parsed))
                {
                    _mgr.Session.Lobby.Seed = parsed;
                    _lastSeedValue = parsed;
                    _mgr.BroadcastLobbyState();
                }
            });
            NativeUiFactory.AddLayoutElement(_seedInput.gameObject, flexW: 1f, prefH: 30f);

            _seedRandomBtn = NativeUiFactory.CreateButton(seedRow.transform, "RandomSeedBtn", _theme, "Losuj", 12, _theme.BtnNeutral, () =>
            {
                if (!CanHostEditSettings()) return;
                uint sd = (uint)UnityEngine.Random.Range(10000, 99999999);
                _mgr.Session.Lobby.Seed = sd;
                _seedText = sd.ToString();
                _lastSeedValue = sd;
                SetInputText(_seedInput, _seedText);
                _mgr.BroadcastLobbyState();
            });
            NativeUiFactory.AddLayoutElement(_seedRandomBtn.GameObject, prefW: 84f, prefH: 30f);

            // Unit Resource Upgrades toggle
            _resourceUpgradeToggleBtn = NativeUiFactory.CreateButton(card.transform, "ResourceUpgradeToggle", _theme, "Ulepszanie jednostek za zasoby [U]: TAK", 12, _theme.BtnGreen, () =>
            {
                if (!CanHostEditSettings()) return;
                _mgr.Session.Lobby.AllowResourceUpgrades = !_mgr.Session.Lobby.AllowResourceUpgrades;
                _mgr.Session.AllowResourceUpgrades = _mgr.Session.Lobby.AllowResourceUpgrades;
                ModSettings.AllowResourceUpgrades = _mgr.Session.Lobby.AllowResourceUpgrades;
                _mgr.BroadcastLobbyState();
                RefreshDynamicUi();
            }, hoverScale: 1.02f);
            NativeUiFactory.AddLayoutElement(_resourceUpgradeToggleBtn.GameObject, prefH: 28f);

            // Client info hint
            _clientSettingsHintGo = NativeUiFactory.CreatePanel(card.transform, "ClientHint", null, Image.Type.Simple, new Color(0.18f, 0.22f, 0.28f, 0.72f), raycastTarget: false);
            NativeUiFactory.AddLayoutElement(_clientSettingsHintGo, prefH: 32f);
            Text hintTxt = NativeUiFactory.CreateText(_clientSettingsHintGo.transform, "Text", _theme, "Ustawienia zmienia Host (podgląd na żywo).", 12, TextAnchor.MiddleCenter, _theme.TextMuted, FontStyle.Italic);
            NativeUiFactory.Stretch(hintTxt.rectTransform, 6f, 2f, 6f, 2f);

            GameObject flex = NativeUiFactory.CreateRectObject("Flex", card.transform);
            NativeUiFactory.AddLayoutElement(flex, flexH: 1f);
        }

        private void AddSmallLabel(Transform parent, string text)
        {
            Text t = NativeUiFactory.CreateText(parent, "Lbl_" + text, _theme, text, 12, TextAnchor.MiddleLeft, _theme.TextMuted, FontStyle.Bold);
            NativeUiFactory.AddLayoutElement(t.gameObject, prefH: 16f);
        }

        private void BuildStepperRow(Transform parent, string label, out NativeButton prevBtn, out Text valueText, out NativeButton nextBtn, Action onPrev, Action onNext, string prevSymbol = "<", string nextSymbol = ">")
        {
            GameObject row = NativeUiFactory.CreateRectObject("Step_" + label, parent);
            NativeUiFactory.AddLayoutElement(row, prefH: 30f);
            NativeUiFactory.AddHorizontalLayout(row, 0, 0, 0, 0, 8f, childForceExpandW: false, childForceExpandH: false, align: TextAnchor.MiddleLeft);

            Text lbl = NativeUiFactory.CreateText(row.transform, "Label", _theme, label, 13, TextAnchor.MiddleLeft, _theme.TextPrimary, FontStyle.Bold);
            NativeUiFactory.AddLayoutElement(lbl.gameObject, prefW: 130f, prefH: 26f);

            prevBtn = NativeUiFactory.CreateButton(row.transform, "Prev", _theme, prevSymbol, 14, _theme.BtnNeutral, onPrev, hoverScale: 1.06f);
            NativeUiFactory.AddLayoutElement(prevBtn.GameObject, prefW: 36f, prefH: 28f);

            GameObject valBox = NativeUiFactory.CreatePanel(row.transform, "ValBox", null, Image.Type.Simple, _theme.RowBg, raycastTarget: false);
            NativeUiFactory.AddLayoutElement(valBox, flexW: 1f, prefH: 28f);
            valueText = NativeUiFactory.CreateText(valBox.transform, "Val", _theme, "-", 13, TextAnchor.MiddleCenter, _theme.TextPrimary, FontStyle.Bold);
            NativeUiFactory.Stretch(valueText.rectTransform);

            nextBtn = NativeUiFactory.CreateButton(row.transform, "Next", _theme, nextSymbol, 14, _theme.BtnNeutral, onNext, hoverScale: 1.06f);
            NativeUiFactory.AddLayoutElement(nextBtn.GameObject, prefW: 36f, prefH: 28f);
        }

        private bool CanHostEditSettings()
        {
            return _mgr.Session.Role != MpRole.Client && !_mgr.Session.IsInMatch;
        }

        private void StepDifficulty(int delta)
        {
            if (!CanHostEditSettings()) return;
            int idx = Array.IndexOf(DifficultyValues, _mgr.Session.Lobby.Difficulty);
            if (idx < 0) idx = 1;
            idx = Mathf.Clamp(idx + delta, 0, DifficultyValues.Length - 1);
            _mgr.Session.Lobby.Difficulty = DifficultyValues[idx];
            ModSettings.LastDifficulty = _mgr.Session.Lobby.Difficulty;
            _mgr.BroadcastLobbyState();
            RefreshDynamicUi();
        }

        private void StepAiCount(int delta)
        {
            if (!CanHostEditSettings()) return;
            LobbyStatePacket lobby = _mgr.Session.Lobby;
            int count = lobby.Players != null && lobby.Players.Count > 0 ? lobby.Players.Count : 1;
            int maxAi = AllianceRules.GetMaxAiCount(lobby.Mode, Math.Max(1, count));
            lobby.AiCount = Mathf.Clamp(lobby.AiCount + delta, 0, maxAi);
            ModSettings.LastAiCount = lobby.AiCount;
            _mgr.BroadcastLobbyState();
            RefreshDynamicUi();
        }

        private void StepAiDifficulty(int delta)
        {
            if (!CanHostEditSettings()) return;
            int idx = Mathf.Clamp(_mgr.Session.Lobby.AiDifficultyIndex + delta, 0, AiDiffLabels.Length - 1);
            _mgr.Session.Lobby.AiDifficultyIndex = idx;
            ModSettings.LastAiDifficultyIndex = idx;
            _mgr.BroadcastLobbyState();
            RefreshDynamicUi();
        }

        private void OnPrimaryActionClicked()
        {
            SessionState s = _mgr.Session;
            if (s.IsHost && !s.IsInMatch)
            {
                _mgr.HostStartMatch();
            }
            else if (s.IsClient && !s.IsInMatch)
            {
                s.Lobby.ClientReady = !s.Lobby.ClientReady;
                _mgr.SendClientLobbyUpdate();
                RefreshDynamicUi();
            }
            else
            {
                OnExitMatchClicked();
            }
        }

        private void OnSecondaryActionClicked()
        {
            SessionState s = _mgr.Session;
            if (s.IsHost && !s.IsInMatch)
            {
                _mgr.Disconnect("Pokój zamknięty przez Hosta");
            }
            else if (s.IsClient && !s.IsInMatch)
            {
                _mgr.Disconnect("Opuszczono pokój");
            }
            else
            {
                OnExitMatchClicked();
            }
            RefreshDynamicUi();
        }

        private void OnExitMatchClicked()
        {
            SessionState s = _mgr.Session;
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

        // ==================== TOOLTIP ====================

        private void BuildTooltip(Transform parent)
        {
            _tooltipGo = NativeUiFactory.CreatePanel(parent, "LeaderTooltip", _theme.PanelSprite, _theme.PanelImageType, _theme.TooltipBg, raycastTarget: false, outlineColor: _theme.GoldBorder, outlineSize: 1.5f);
            _tooltipRt = _tooltipGo.GetComponent<RectTransform>();
            _tooltipRt.anchorMin = new Vector2(0.5f, 0.5f);
            _tooltipRt.anchorMax = new Vector2(0.5f, 0.5f);
            _tooltipRt.pivot = new Vector2(0f, 1f);
            _tooltipRt.sizeDelta = new Vector2(340f, 160f);

            CanvasGroup cg = _tooltipGo.AddComponent<CanvasGroup>();
            cg.blocksRaycasts = false;
            cg.interactable = false;

            ContentSizeFitter csf = _tooltipGo.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            NativeUiFactory.AddVerticalLayout(_tooltipGo, 12, 12, 10, 10, 6f, childForceExpandW: true, childForceExpandH: false);

            GameObject head = NativeUiFactory.CreateRectObject("Header", _tooltipGo.transform);
            NativeUiFactory.AddLayoutElement(head, prefH: 52f);
            NativeUiFactory.AddHorizontalLayout(head, 0, 0, 0, 0, 10f, childForceExpandW: false, childForceExpandH: false, align: TextAnchor.MiddleLeft);

            GameObject portGo = NativeUiFactory.CreateRectObject("Portrait", head.transform);
            NativeUiFactory.AddLayoutElement(portGo, prefW: 50f, prefH: 50f);
            _tooltipPortraitImg = portGo.AddComponent<Image>();
            _tooltipPortraitImg.preserveAspect = true;
            _tooltipPortraitImg.raycastTarget = false;

            _tooltipTitleText = NativeUiFactory.CreateText(head.transform, "Title", _theme, "", 16, TextAnchor.MiddleLeft, _theme.TextGold, FontStyle.Bold, addShadow: true);
            NativeUiFactory.AddLayoutElement(_tooltipTitleText.gameObject, flexW: 1f, prefH: 48f);

            _tooltipDescText = NativeUiFactory.CreateText(_tooltipGo.transform, "Desc", _theme, "", 12, TextAnchor.UpperLeft, _theme.TextPrimary);
            _tooltipDescText.verticalOverflow = VerticalWrapMode.Overflow;

            _tooltipPerkText = NativeUiFactory.CreateText(_tooltipGo.transform, "Perk", _theme, "", 12, TextAnchor.UpperLeft, _theme.TextPerk, FontStyle.Bold);
            _tooltipPerkText.verticalOverflow = VerticalWrapMode.Overflow;

            _tooltipStatsText = NativeUiFactory.CreateText(_tooltipGo.transform, "Stats", _theme, "", 12, TextAnchor.UpperLeft, _theme.TextStat);
            _tooltipStatsText.verticalOverflow = VerticalWrapMode.Overflow;

            _tooltipGo.SetActive(false);
        }

        private void ShowTooltip(Race r)
        {
            if (r == null || _tooltipGo == null) return;
            _hoveredRace = r;
            _tooltipPortraitImg.sprite = r.sprite;
            _tooltipTitleText.text = r.name ?? "";

            string desc = r.description ?? "";
            _tooltipDescText.text = desc;
            _tooltipDescText.gameObject.SetActive(!string.IsNullOrEmpty(desc));

            string perk = r.perkDescription ?? "";
            _tooltipPerkText.text = perk;
            _tooltipPerkText.gameObject.SetActive(!string.IsNullOrEmpty(perk));

            string stats = FormatRaceBonuses(r);
            _tooltipStatsText.text = stats;
            _tooltipStatsText.gameObject.SetActive(!string.IsNullOrEmpty(stats));

            _tooltipGo.transform.SetAsLastSibling();
            _tooltipGo.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(_tooltipRt);
            UpdateTooltipPosition();
        }

        private void HideTooltip()
        {
            _hoveredRace = null;
            if (_tooltipGo != null) _tooltipGo.SetActive(false);
        }

        private void UpdateTooltipPosition()
        {
            if (_hoveredRace == null || _tooltipGo == null || !_tooltipGo.activeSelf || _canvasRt == null) return;
            Vector2 localPoint;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(_canvasRt, Input.mousePosition, null, out localPoint))
            {
                return;
            }
            float halfW = _canvasRt.rect.width * 0.5f;
            float halfH = _canvasRt.rect.height * 0.5f;
            float tipW = _tooltipRt.rect.width > 10f ? _tooltipRt.rect.width : 340f;
            float tipH = _tooltipRt.rect.height > 10f ? _tooltipRt.rect.height : 140f;

            float x = localPoint.x + 18f;
            float y = localPoint.y - 14f;
            if (x + tipW > halfW - 10f) x = localPoint.x - tipW - 16f;
            if (y - tipH < -halfH + 10f) y = -halfH + tipH + 10f;
            x = Mathf.Clamp(x, -halfW + 10f, halfW - tipW - 10f);
            y = Mathf.Clamp(y, -halfH + tipH + 10f, halfH - 10f);
            _tooltipRt.anchoredPosition = new Vector2(x, y);
        }

        // ==================== DYNAMIC STATE SYNC ====================

        private void RefreshDynamicUi()
        {
            if (!_uiBuilt) return;
            SessionState s = _mgr.Session;
            LobbyStatePacket lobby = s.Lobby;

            if (_backdropImg != null)
            {
                _backdropImg.color = s.IsInMatch
                    ? new Color(0.03f, 0.03f, 0.03f, 0.78f)
                    : new Color(0.04f, 0.04f, 0.03f, 0.55f);
            }

            // Header
            if (_nickInput != null && !_nickInput.isFocused) SetInputText(_nickInput, _playerNameText);
            string statusBadge = s.PeerConnected ? (s.StatusText + " • " + s.PingMs + "ms") : s.StatusText;
            if (_statusBadgeText != null) _statusBadgeText.text = statusBadge ?? "";
            if (_statusBadgeBg != null) _statusBadgeBg.color = s.PeerConnected ? _theme.BtnGreen : _theme.BtnBlue;
            if (_headerBackBtn != null) _headerBackBtn.Label.text = s.IsInMatch ? "Ukryj [F8]" : "Wróć do menu";

            // Error strip
            bool hasErr = !string.IsNullOrEmpty(s.DisconnectReason);
            if (_errorStripGo.activeSelf != hasErr) _errorStripGo.SetActive(hasErr);
            if (hasErr) _errorStripText.text = s.DisconnectReason;

            bool inPreLobby = s.Role == MpRole.None;
            if (_preLobbyGo.activeSelf != inPreLobby) _preLobbyGo.SetActive(inPreLobby);
            if (_roomLobbyGo.activeSelf == inPreLobby) _roomLobbyGo.SetActive(!inPreLobby);

            if (inPreLobby)
            {
                RefreshPreLobby(s);
            }
            else
            {
                RefreshRoomLobby(s, lobby);
            }
        }

        private void RefreshPreLobby(SessionState s)
        {
            bool showReconnect = s.CanReconnect && !string.IsNullOrEmpty(s.LastConnectedIp);
            if (_reconnectBannerGo.activeSelf != showReconnect) _reconnectBannerGo.SetActive(showReconnect);
            if (showReconnect)
            {
                _reconnectBannerText.text = "Ostatni mecz nadal może trwać (" + s.LastConnectedIp + ":" + s.LastConnectedPort + ").";
            }

            _tabBrowseBtn.SetColors(_preLobbyTab == 0 ? _theme.BtnBlue : _theme.BtnNeutral, true);
            _tabHostBtn.SetColors(_preLobbyTab == 1 ? _theme.BtnBlue : _theme.BtnNeutral, true);

            if (_browserTabGo.activeSelf != (_preLobbyTab == 0)) _browserTabGo.SetActive(_preLobbyTab == 0);
            if (_hostTabGo.activeSelf != (_preLobbyTab == 1)) _hostTabGo.SetActive(_preLobbyTab == 1);

            if (_preLobbyTab == 0)
            {
                RefreshBrowserList();
            }
            else
            {
                _roomNameHintText.text = "Zostaw puste, aby użyć „Pokój " + ModSettings.SanitizeNick(_playerNameText, "Player") + "”.";
                if (_lanBroadcastToggle != null && _lanBroadcastToggle.isOn != ModSettings.BroadcastLan)
                {
                    bool prev = _suppressEvents;
                    _suppressEvents = true;
                    _lanBroadcastToggle.isOn = ModSettings.BroadcastLan;
                    _suppressEvents = prev;
                }
                RefreshLocalIps();
            }
        }

        private void RefreshBrowserList()
        {
            if (Time.unscaledTime < _nextBrowserRefresh && _lastBrowserFingerprint != "__force__") return;
            _nextBrowserRefresh = Time.unscaledTime + 0.4f;

            List<DiscoveredGame> games = _mgr.Discovery != null ? _mgr.Discovery.GetGames() : new List<DiscoveredGame>();
            StringBuilder fp = new StringBuilder();
            for (int i = 0; i < games.Count; i++)
            {
                DiscoveredGame dg = games[i];
                fp.Append(dg.HostIp).Append(':').Append(dg.TcpPort).Append('|').Append(dg.RoomName).Append('|')
                  .Append(dg.HostName).Append('|').Append((int)dg.Mode).Append('|').Append(dg.MapSize).Append('|')
                  .Append(dg.AiCount).Append('|').Append(dg.PlayerCount).Append('/').Append(dg.MaxPlayers).Append('|')
                  .Append(dg.InMatch ? '1' : '0').Append('|').Append(dg.ProtocolVersion).Append(';');
            }
            string currentFp = fp.ToString();
            if (currentFp == _lastBrowserFingerprint) return;
            _lastBrowserFingerprint = currentFp;

            for (int i = _browserScroll.Content.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(_browserScroll.Content.GetChild(i).gameObject);
            }

            _browserEmptyText.gameObject.SetActive(games.Count == 0);
            for (int i = 0; i < games.Count; i++)
            {
                DiscoveredGame g = games[i];
                GameObject row = NativeUiFactory.CreatePanel(_browserScroll.Content, "Srv_" + i, _theme.PanelSprite, _theme.PanelImageType, _theme.RowBg, raycastTarget: false, outlineColor: new Color(0.50f, 0.42f, 0.25f, 0.45f), outlineSize: 1f);
                NativeUiFactory.AddLayoutElement(row, prefH: 60f, minH: 56f);
                NativeUiFactory.AddHorizontalLayout(row, 12, 12, 8, 8, 10f, childForceExpandW: false, childForceExpandH: false, align: TextAnchor.MiddleLeft);

                GameObject info = NativeUiFactory.CreateRectObject("Info", row.transform);
                NativeUiFactory.AddLayoutElement(info, flexW: 1f, prefH: 44f);
                NativeUiFactory.AddVerticalLayout(info, 0, 0, 0, 0, 2f, childForceExpandW: true, childForceExpandH: false);

                string title = !string.IsNullOrEmpty(g.RoomName) ? g.RoomName : ("Pokój " + g.HostName);
                Text t1 = NativeUiFactory.CreateText(info.transform, "Title", _theme, title + "  •  Host: " + g.HostName, 14, TextAnchor.MiddleLeft, _theme.TextPrimary, FontStyle.Bold);
                NativeUiFactory.AddLayoutElement(t1.gameObject, prefH: 20f);

                string modeShort = g.Mode == MpMode.ArchonCoop ? "Archon Co-op" : (g.Mode == MpMode.SeparatePvP ? "PvP FFA" : "Sojusz Co-op");
                string verWarn = g.ProtocolVersion != ProtocolConstants.ProtocolVersion ? "  [INNA WERSJA PROTOK. v" + g.ProtocolVersion + "!]" : "";
                Text t2 = NativeUiFactory.CreateText(info.transform, "Meta", _theme, modeShort + "  |  " + MapSizeLabelFor(g.MapSize) + "  |  AI: " + g.AiCount + "  |  " + g.HostIp + ":" + g.TcpPort + verWarn, 12, TextAnchor.MiddleLeft, _theme.TextMuted);
                NativeUiFactory.AddLayoutElement(t2.gameObject, prefH: 18f);

                bool canReconnect = g.InMatch && g.PlayerCount < g.MaxPlayers && g.ProtocolVersion == ProtocolConstants.ProtocolVersion;
                bool canJoin = (!g.InMatch || canReconnect) && g.PlayerCount < g.MaxPlayers && g.ProtocolVersion == ProtocolConstants.ProtocolVersion;
                string stateLabel = canReconnect
                    ? ("POWRÓT " + g.PlayerCount + "/" + g.MaxPlayers)
                    : (g.InMatch ? "W TRAKCIE" : (g.PlayerCount + "/" + g.MaxPlayers));

                GameObject badge = NativeUiFactory.CreatePanel(row.transform, "StateBadge", null, Image.Type.Simple, (g.InMatch && !canReconnect) || g.PlayerCount >= g.MaxPlayers ? _theme.BtnWarn : _theme.BtnBlue, raycastTarget: false);
                NativeUiFactory.AddLayoutElement(badge, prefW: 102f, prefH: 28f);
                Text badgeTxt = NativeUiFactory.CreateText(badge.transform, "Text", _theme, stateLabel, 12, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
                NativeUiFactory.Stretch(badgeTxt.rectTransform);

                string ipCopy = g.HostIp;
                int portCopy = g.TcpPort;
                NativeButton joinBtn = NativeUiFactory.CreateButton(row.transform, "JoinBtn", _theme, canReconnect ? "Wróć" : "Dołącz", 14, _theme.BtnGreen, () =>
                {
                    _joinIpText = ipCopy;
                    _joinPortText = portCopy.ToString();
                    SetInputText(_joinIpInput, _joinIpText);
                    SetInputText(_joinPortInput, _joinPortText);
                    _mgr.StartClient(ipCopy, portCopy, _playerNameText);
                });
                joinBtn.SetColors(_theme.BtnGreen, canJoin);
                NativeUiFactory.AddLayoutElement(joinBtn.GameObject, prefW: 100f, prefH: 36f);
            }
        }

        private void RefreshLocalIps()
        {
            List<string> ips = LanDiscovery.GetLocalIpv4Addresses();
            string fp = string.Join(",", ips.ToArray()) + "|" + _hostPortText;
            if (fp == _lastIpFingerprint) return;
            _lastIpFingerprint = fp;

            for (int i = _localIpsContainer.childCount - 1; i >= 0; i--)
            {
                UnityEngine.Object.Destroy(_localIpsContainer.GetChild(i).gameObject);
            }

            if (ips.Count == 0)
            {
                Text empty = NativeUiFactory.CreateText(_localIpsContainer, "NoIp", _theme, "Nie wykryto aktywnych interfejsów IPv4 (lokalnie: 127.0.0.1).", 13, TextAnchor.MiddleLeft, _theme.TextMuted, FontStyle.Italic);
                NativeUiFactory.AddLayoutElement(empty.gameObject, prefH: 28f);
                return;
            }

            for (int i = 0; i < Math.Min(ips.Count, 4); i++)
            {
                string ip = ips[i];
                string tag = (ip.StartsWith("26.") || ip.StartsWith("25.")) ? " (VPN / Radmin)" : (ip.StartsWith("192.168.") || ip.StartsWith("10.") ? " (LAN)" : "");
                GameObject row = NativeUiFactory.CreateRectObject("IpRow_" + i, _localIpsContainer);
                NativeUiFactory.AddLayoutElement(row, prefH: 28f);
                NativeUiFactory.AddHorizontalLayout(row, 0, 0, 0, 0, 8f, childForceExpandW: false, childForceExpandH: false, align: TextAnchor.MiddleLeft);

                Text lbl = NativeUiFactory.CreateText(row.transform, "Ip", _theme, "• " + ip + ":" + _hostPortText + tag, 13, TextAnchor.MiddleLeft, _theme.TextPrimary);
                NativeUiFactory.AddLayoutElement(lbl.gameObject, flexW: 1f, prefH: 24f);

                string copyTarget = ip;
                NativeButton copyBtn = NativeUiFactory.CreateButton(row.transform, "CopyBtn", _theme, "Kopiuj IP", 12, _theme.BtnNeutral, () =>
                {
                    GUIUtility.systemCopyBuffer = copyTarget;
                    _copiedNotice = "Skopiowano: " + copyTarget;
                    _copiedNoticeTimer = 2.5f;
                    if (_copiedNoticeText != null) _copiedNoticeText.text = _copiedNotice;
                });
                NativeUiFactory.AddLayoutElement(copyBtn.GameObject, prefW: 100f, prefH: 26f);
            }
        }

        private void RefreshRoomLobby(SessionState s, LobbyStatePacket lobby)
        {
            if (!_racesBuilt) RebuildRaceTiles();

            List<LobbyPlayerSlot> players = lobby.Players != null && lobby.Players.Count > 0
                ? lobby.Players
                : BuildFallbackSlots(s, lobby);

            _playersHeaderText.text = "Gracze w pokoju (" + players.Count + "/" + ProtocolConstants.MaxHumanPlayers + ")";
            for (int i = 0; i < ProtocolConstants.MaxHumanPlayers; i++)
            {
                PlayerSlotRow row = _slotRows[i];
                if (i < players.Count && players[i] != null)
                {
                    LobbyPlayerSlot slot = players[i];
                    row.Root.SetActive(true);
                    int colorIdx = Mathf.Clamp(i, 0, SlotColors.Length - 1);
                    if (lobby.Mode != MpMode.ArchonCoop && slot.PlayerId >= ProtocolConstants.FirstActivePlayerId)
                    {
                        colorIdx = Mathf.Clamp(slot.PlayerId - ProtocolConstants.FirstActivePlayerId, 0, SlotColors.Length - 1);
                    }
                    Race slotRace = FindRaceById(lobby.Mode == MpMode.ArchonCoop ? lobby.HostRaceId : slot.RaceId);
                    row.BoundRace = slotRace;
                    row.BoundPeerId = slot.PeerId;
                    row.Swatch.color = SlotColors[colorIdx];
                    row.Portrait.sprite = slotRace != null ? slotRace.sprite : null;
                    row.Portrait.color = slotRace != null && slotRace.sprite != null ? Color.white : new Color(1f, 1f, 1f, 0f);

                    string raceLabel = lobby.Mode == MpMode.ArchonCoop && !slot.IsHost
                        ? "Wspólne imperium"
                        : (slotRace != null ? slotRace.name : ("#" + slot.RaceId));
                    string pingPart = (!slot.IsHost && slot.PingMs > 0) ? (" • " + slot.PingMs + "ms") : "";
                    row.NameText.text = slot.Name + "  (" + raceLabel + ")" + pingPart;

                    if (slot.IsHost)
                    {
                        row.BadgeBg.color = _theme.BtnBlue;
                        row.BadgeText.text = "HOST";
                        row.KickBtn.GameObject.SetActive(false);
                    }
                    else
                    {
                        row.BadgeBg.color = slot.Ready ? _theme.BtnGreen : _theme.BtnWarn;
                        row.BadgeText.text = slot.Ready ? "GOTOWY" : "CZEKA";
                        row.KickBtn.GameObject.SetActive(s.IsHost && !s.IsInMatch);
                    }
                }
                else
                {
                    row.Root.SetActive(false);
                    row.BoundRace = null;
                    row.BoundPeerId = 0;
                }
            }

            _playersFreeText.text = players.Count < ProtocolConstants.MaxHumanPlayers
                ? ("Wolne miejsca: " + (ProtocolConstants.MaxHumanPlayers - players.Count) + " (LAN/VPN lub IP)")
                : "Pokój pełny (4/4).";
            int aiDiff = Mathf.Clamp(lobby.AiDifficultyIndex, 0, AiDiffLabels.Length - 1);
            _playersAiText.text = lobby.AiCount > 0 ? ("+ " + lobby.AiCount + " AI (" + AiDiffLabels[aiDiff] + ")") : "Bez AI";

            // Leader grid highlight & title
            _leaderCardTitleText.text = s.IsClient
                ? (lobby.Mode == MpMode.ArchonCoop ? "Lider (wybiera Host — najedź dla opisu)" : "Twój lider (najedź dla opisu)")
                : "Twój lider (Host — najedź dla opisu)";

            bool canPickRace = !s.IsInMatch && (s.Role != MpRole.Client || lobby.Mode != MpMode.ArchonCoop);
            int selectedRaceId = s.IsClient ? lobby.ClientRaceId : lobby.HostRaceId;
            Race selectedRaceObj = null;

            for (int i = 0; i < _raceTiles.Count; i++)
            {
                RaceTileRef tile = _raceTiles[i];
                bool active = tile.Race != null && tile.Race.id == selectedRaceId;
                if (active) selectedRaceObj = tile.Race;
                tile.Bg.color = active ? _theme.TileSelectedBg : _theme.TileBg;
                tile.Outline.effectColor = active ? _theme.GoldBorder : new Color(0.10f, 0.08f, 0.06f, 0.7f);
                tile.Button.interactable = canPickRace;
            }

            if (selectedRaceObj != null)
            {
                string preview = selectedRaceObj.name;
                if (!string.IsNullOrEmpty(selectedRaceObj.description)) preview += " — " + selectedRaceObj.description;
                if (!string.IsNullOrEmpty(selectedRaceObj.perkDescription)) preview += " | " + selectedRaceObj.perkDescription;
                _selectedLeaderPreviewText.text = preview;
            }
            else
            {
                _selectedLeaderPreviewText.text = "";
            }

            // Chat sync
            if (s.LobbyChat.Count != _lastChatCount)
            {
                _lastChatCount = s.LobbyChat.Count;
                StringBuilder cb = new StringBuilder();
                for (int i = 0; i < s.LobbyChat.Count; i++)
                {
                    if (i > 0) cb.Append('\n');
                    cb.Append(s.LobbyChat[i]);
                }
                _chatBodyText.text = cb.ToString();
                if (_chatScroll != null && _chatScroll.ScrollRect != null)
                {
                    Canvas.ForceUpdateCanvases();
                    _chatScroll.ScrollRect.verticalNormalizedPosition = 0f;
                }
            }

            // Settings
            bool hostEdit = CanHostEditSettings();
            MpMode[] modeVals = { MpMode.ArchonCoop, MpMode.SeparatePvP, MpMode.SeparateCoop };
            for (int i = 0; i < 3; i++) _modeBtns[i].SetColors(lobby.Mode == modeVals[i] ? _theme.BtnBlue : _theme.BtnNeutral, hostEdit);
            for (int i = 0; i < GameModeLabels.Length; i++) _gameModeBtns[i].SetColors(lobby.GameModeId == i ? _theme.BtnBlue : _theme.BtnNeutral, hostEdit);
            if (_mapSizeHeaderText != null)
            {
                int circles = lobby.MapSize * lobby.MapSize;
                string extraWarn = lobby.MapSize >= 12 ? " — duże mapy wymagają więcej RAM/CPU" : "";
                _mapSizeHeaderText.text = "Rozmiar mapy: " + MapSizeLabelFor(lobby.MapSize) + " (" + circles + " kół)" + extraWarn;
            }
            for (int i = 0; i < MapSizeValues.Length; i++) _mapSizeBtns[i].SetColors(lobby.MapSize == MapSizeValues[i] ? _theme.BtnBlue : _theme.BtnNeutral, hostEdit);

            int diffIdx = Array.IndexOf(DifficultyValues, lobby.Difficulty);
            if (diffIdx < 0) diffIdx = 1;
            _diffValueText.text = DifficultyLabels[diffIdx];
            _diffPrevBtn.SetColors(_theme.BtnNeutral, hostEdit && diffIdx > 0);
            _diffNextBtn.SetColors(_theme.BtnNeutral, hostEdit && diffIdx < DifficultyValues.Length - 1);

            int maxAi = AllianceRules.GetMaxAiCount(lobby.Mode, Math.Max(1, players.Count));
            if (lobby.AiCount > maxAi)
            {
                lobby.AiCount = maxAi;
                if (s.IsHost) _mgr.BroadcastLobbyState();
            }
            _aiCountText.text = lobby.AiCount + " / " + maxAi;
            _aiMinusBtn.SetColors(_theme.BtnNeutral, hostEdit && lobby.AiCount > 0);
            _aiPlusBtn.SetColors(_theme.BtnNeutral, hostEdit && lobby.AiCount < maxAi);

            int aiDiffIdx = Mathf.Clamp(lobby.AiDifficultyIndex, 0, AiDiffLabels.Length - 1);
            _aiDiffValueText.text = AiDiffLabels[aiDiffIdx];
            _aiDiffPrevBtn.SetColors(_theme.BtnNeutral, hostEdit && aiDiffIdx > 0);
            _aiDiffNextBtn.SetColors(_theme.BtnNeutral, hostEdit && aiDiffIdx < AiDiffLabels.Length - 1);

            if (_seedInput != null)
            {
                _seedInput.interactable = hostEdit;
                if (!_seedInput.isFocused && lobby.Seed != _lastSeedValue)
                {
                    _lastSeedValue = lobby.Seed;
                    _seedText = lobby.Seed.ToString();
                    SetInputText(_seedInput, _seedText);
                }
            }
            _seedRandomBtn.SetColors(_theme.BtnNeutral, hostEdit);
            if (_resourceUpgradeToggleBtn != null)
            {
                bool allowUpg = lobby.AllowResourceUpgrades;
                _resourceUpgradeToggleBtn.Label.text = "Ulepszanie jednostek za zasoby [U]: " + (allowUpg ? "TAK" : "NIE");
                _resourceUpgradeToggleBtn.SetColors(allowUpg ? _theme.BtnGreen : _theme.BtnNeutral, hostEdit);
            }
            _clientSettingsHintGo.SetActive(!s.IsHost && !s.IsInMatch);

            // Bottom action bar
            if (s.IsHost && !s.IsInMatch)
            {
                int connectedClients = s.HandshakeClientsCount;
                int readyClients = s.ReadyClientsCount;
                string startLabel = connectedClients == 0
                    ? "OCZEKIWANIE NA GRACZY..."
                    : ("ROZPOCZNIJ MECZ (" + readyClients + "/" + connectedClients + " gotowych)");
                _primaryActionBtn.Label.text = startLabel;
                _primaryActionBtn.SetColors(_theme.BtnGreen, connectedClients >= 1);
                _secondaryActionBtn.GameObject.SetActive(true);
                _secondaryActionBtn.Label.text = "Zamknij pokój";
                _secondaryActionBtn.SetColors(_theme.BtnRed, true);
            }
            else if (s.IsClient && !s.IsInMatch)
            {
                bool ready = lobby.ClientReady;
                _primaryActionBtn.Label.text = ready ? "COFNIJ GOTOWOŚĆ" : "JESTEM GOTOWY";
                _primaryActionBtn.SetColors(ready ? _theme.BtnWarn : _theme.BtnGreen, true);
                _secondaryActionBtn.GameObject.SetActive(true);
                _secondaryActionBtn.Label.text = "Opuść pokój";
                _secondaryActionBtn.SetColors(_theme.BtnRed, true);
            }
            else
            {
                _primaryActionBtn.Label.text = "Wyjdź do menu głównego";
                _primaryActionBtn.SetColors(_theme.BtnRed, true);
                _secondaryActionBtn.GameObject.SetActive(false);
            }
        }

        // ==================== HELPERS ====================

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
            if (g != null && g.manageContent != null)
            {
                return CustomContent.FindRaceByIdOrTukan(g.manageContent, raceId);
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
