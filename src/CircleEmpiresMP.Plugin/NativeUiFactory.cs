using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CircleEmpiresMP.Plugin
{
    public class NativeUiTheme
    {
        public Font Font;
        public Sprite ButtonSprite;
        public Image.Type ButtonImageType = Image.Type.Sliced;
        public Sprite PanelSprite;
        public Image.Type PanelImageType = Image.Type.Sliced;
        public Sprite InputSprite;
        public Image.Type InputImageType = Image.Type.Sliced;
        public Sprite RaceTileSprite;
        public Image.Type RaceTileImageType = Image.Type.Simple;
        public Sprite ScrollHandleSprite;
        public Image.Type ScrollHandleImageType = Image.Type.Sliced;
        public Color ColorHappyGreen = new Color(0.51f, 0.86f, 0.19f, 1f);

        // Cohesive warm Circle Empires dark-wood / parchment / gold palette
        public Color FrameBg = new Color(0.11f, 0.10f, 0.09f, 0.95f);
        public Color CardBg = new Color(0.15f, 0.14f, 0.12f, 0.94f);
        public Color RowBg = new Color(0.19f, 0.17f, 0.15f, 0.95f);
        public Color InputBg = new Color(0.08f, 0.08f, 0.07f, 0.96f);
        public Color GoldBorder = new Color(0.80f, 0.66f, 0.30f, 0.95f);
        public Color TextPrimary = new Color(0.96f, 0.94f, 0.89f, 1f);
        public Color TextMuted = new Color(0.74f, 0.71f, 0.64f, 1f);
        public Color TextGold = new Color(1.00f, 0.85f, 0.42f, 1f);
        public Color TextPerk = new Color(0.48f, 0.88f, 1.00f, 1f);
        public Color TextStat = new Color(0.64f, 0.94f, 0.56f, 1f);
        public Color TextDanger = new Color(1.00f, 0.48f, 0.45f, 1f);

        public Color BtnNeutral = new Color(0.32f, 0.28f, 0.24f, 1f);
        public Color BtnActive = new Color(0.26f, 0.54f, 0.20f, 1f);
        public Color BtnGreen = new Color(0.24f, 0.54f, 0.18f, 1f);
        public Color BtnBlue = new Color(0.18f, 0.37f, 0.62f, 1f);
        public Color BtnRed = new Color(0.62f, 0.18f, 0.18f, 1f);
        public Color BtnWarn = new Color(0.72f, 0.52f, 0.14f, 1f);
        public Color BtnDisabled = new Color(0.20f, 0.19f, 0.17f, 0.85f);

        public Color TileBg = new Color(0.21f, 0.19f, 0.16f, 0.96f);
        public Color TileSelectedBg = new Color(0.24f, 0.52f, 0.22f, 1f);
        public Color TooltipBg = new Color(0.07f, 0.06f, 0.05f, 0.98f);

        public static NativeUiTheme Harvest(ManageUI ui)
        {
            NativeUiTheme t = new NativeUiTheme();

            try
            {
                if (ui != null)
                {
                    if (ui.colorHappyGreen.a > 0.1f) t.ColorHappyGreen = ui.colorHappyGreen;

                    // Font: multiPlayerButton text -> raceNameText -> settingsMenu text -> Arial builtin
                    if (ui.multiPlayerButton != null)
                    {
                        Text mpTxt = ui.multiPlayerButton.GetComponentInChildren<Text>(true);
                        if (mpTxt != null && mpTxt.font != null) t.Font = mpTxt.font;
                        Image mpImg = ui.multiPlayerButton.GetComponent<Image>();
                        if (mpImg != null && mpImg.sprite != null)
                        {
                            t.ButtonSprite = mpImg.sprite;
                            t.ButtonImageType = mpImg.type;
                        }
                    }

                    if (t.Font == null && ui.raceNameText != null && ui.raceNameText.font != null)
                    {
                        t.Font = ui.raceNameText.font;
                    }
                    if (t.Font == null && ui.gameModeNameText != null && ui.gameModeNameText.font != null)
                    {
                        t.Font = ui.gameModeNameText.font;
                    }

                    if (t.ButtonSprite == null && ui.startMenu != null)
                    {
                        Button b = ui.startMenu.GetComponentInChildren<Button>(true);
                        if (b != null)
                        {
                            Image bi = b.GetComponent<Image>();
                            if (bi != null && bi.sprite != null)
                            {
                                t.ButtonSprite = bi.sprite;
                                t.ButtonImageType = bi.type;
                            }
                        }
                    }

                    // Panel sprite from native menus
                    GameObject[] panelSources = { ui.settingsMenu, ui.inGameMenu, ui.newGameRacesMenu };
                    for (int i = 0; i < panelSources.Length && t.PanelSprite == null; i++)
                    {
                        if (panelSources[i] == null) continue;
                        Image pi = panelSources[i].GetComponent<Image>();
                        if (pi != null && pi.sprite != null)
                        {
                            t.PanelSprite = pi.sprite;
                            t.PanelImageType = pi.type;
                        }
                    }
                    if (t.PanelSprite == null && ui.toolTipBackImage != null && ui.toolTipBackImage.sprite != null)
                    {
                        t.PanelSprite = ui.toolTipBackImage.sprite;
                        t.PanelImageType = ui.toolTipBackImage.type;
                    }

                    // Input field sprite
                    InputField[] inputSources = { ui.setSeedField, ui.saveFileNameInput };
                    for (int i = 0; i < inputSources.Length && t.InputSprite == null; i++)
                    {
                        if (inputSources[i] == null) continue;
                        Image ii = inputSources[i].GetComponent<Image>();
                        if (ii != null && ii.sprite != null)
                        {
                            t.InputSprite = ii.sprite;
                            t.InputImageType = ii.type;
                        }
                    }

                    // Race button prefab sprite
                    if (ui.raceButtonPref != null)
                    {
                        Image ri = ui.raceButtonPref.GetComponent<Image>();
                        if (ri != null && ri.sprite != null)
                        {
                            t.RaceTileSprite = ri.sprite;
                            t.RaceTileImageType = ri.type;
                        }
                    }

                    // Scrollbar handle sprite (UnLockedItemsScrollbar field is private in ManageUI)
                    if (ui.unlockedMenu != null)
                    {
                        Scrollbar sb = ui.unlockedMenu.GetComponentInChildren<Scrollbar>(true);
                        if (sb != null && sb.handleRect != null)
                        {
                            Image si = sb.handleRect.GetComponent<Image>();
                            if (si != null && si.sprite != null)
                            {
                                t.ScrollHandleSprite = si.sprite;
                                t.ScrollHandleImageType = si.type;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MpLog.Warn("[UI] NativeUiTheme harvest partial fallback: " + ex.Message);
            }

            if (t.Font == null)
            {
                try { t.Font = Resources.GetBuiltinResource<Font>("Arial.ttf"); }
                catch { }
            }

            return t;
        }
    }

    public class NativeButton
    {
        public GameObject GameObject;
        public RectTransform Rect;
        public Button Button;
        public Image Image;
        public Text Label;
        public NativeHoverFeedback Hover;

        public void SetColors(Color normal, bool interactable = true, Color? textColor = null)
        {
            if (Button != null) Button.interactable = interactable;
            if (Image != null) Image.color = interactable ? normal : new Color(normal.r * 0.55f, normal.g * 0.55f, normal.b * 0.55f, 0.78f);
            if (Label != null && textColor.HasValue) Label.color = interactable ? textColor.Value : new Color(0.55f, 0.53f, 0.49f, 1f);
        }
    }

    public class NativeScrollView
    {
        public GameObject Root;
        public RectTransform RootRect;
        public ScrollRect ScrollRect;
        public RectTransform Viewport;
        public RectTransform Content;
        public Scrollbar VerticalScrollbar;
    }

    public class NativeHoverFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler
    {
        public float HoverScale = 1.04f;
        public bool PlayClickSound = true;
        public Action<PointerEventData> OnEnter;
        public Action OnExit;

        private Button _button;
        private Vector3 _baseScale = Vector3.one;

        private void Awake()
        {
            _button = GetComponent<Button>();
            _baseScale = transform.localScale;
        }

        public void OnPointerEnter(PointerEventData eventData)
        {
            if (HoverScale > 1.001f && (_button == null || _button.interactable))
            {
                transform.localScale = _baseScale * HoverScale;
            }
            if (OnEnter != null) OnEnter(eventData);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            transform.localScale = _baseScale;
            if (OnExit != null) OnExit();
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            if (!PlayClickSound) return;
            if (_button != null && !_button.interactable) return;
            try
            {
                MultiplayerManager mgr = MultiplayerManager.Instance;
                General g = mgr != null ? mgr.GeneralRef : null;
                if (g != null && g.manageSound != null && g.manageSound.clickSound != null)
                {
                    g.manageSound.PlaySound(g.manageSound.clickSound);
                }
            }
            catch { }
        }

        private void OnDisable()
        {
            transform.localScale = _baseScale;
            if (OnExit != null) OnExit();
        }
    }

    public static class NativeUiFactory
    {
        public static GameObject CreateRectObject(string name, Transform parent)
        {
            GameObject go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }

        public static void Stretch(RectTransform rt, float left = 0f, float bottom = 0f, float right = 0f, float top = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        public static LayoutElement AddLayoutElement(GameObject go, float prefW = -1f, float prefH = -1f, float minW = -1f, float minH = -1f, float flexW = -1f, float flexH = -1f)
        {
            LayoutElement le = go.AddComponent<LayoutElement>();
            if (prefW >= 0f) le.preferredWidth = prefW;
            if (prefH >= 0f) le.preferredHeight = prefH;
            if (minW >= 0f) le.minWidth = minW;
            if (minH >= 0f) le.minHeight = minH;
            if (flexW >= 0f) le.flexibleWidth = flexW;
            if (flexH >= 0f) le.flexibleHeight = flexH;
            return le;
        }

        public static VerticalLayoutGroup AddVerticalLayout(GameObject go, int padL, int padR, int padT, int padB, float spacing, bool childForceExpandW = true, bool childForceExpandH = false, TextAnchor align = TextAnchor.UpperLeft)
        {
            VerticalLayoutGroup vlg = go.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(padL, padR, padT, padB);
            vlg.spacing = spacing;
            vlg.childAlignment = align;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = childForceExpandW;
            vlg.childForceExpandHeight = childForceExpandH;
            return vlg;
        }

        public static HorizontalLayoutGroup AddHorizontalLayout(GameObject go, int padL, int padR, int padT, int padB, float spacing, bool childForceExpandW = false, bool childForceExpandH = false, TextAnchor align = TextAnchor.MiddleLeft)
        {
            HorizontalLayoutGroup hlg = go.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(padL, padR, padT, padB);
            hlg.spacing = spacing;
            hlg.childAlignment = align;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = childForceExpandW;
            hlg.childForceExpandHeight = childForceExpandH;
            return hlg;
        }

        public static GameObject CreatePanel(Transform parent, string name, Sprite sprite, Image.Type imgType, Color color, bool raycastTarget = false, Color? outlineColor = null, float outlineSize = 1f)
        {
            GameObject go = CreateRectObject(name, parent);
            Image img = go.AddComponent<Image>();
            if (sprite != null)
            {
                img.sprite = sprite;
                img.type = imgType;
            }
            img.color = color;
            img.raycastTarget = raycastTarget;
            if (outlineColor.HasValue)
            {
                Outline ol = go.AddComponent<Outline>();
                ol.effectColor = outlineColor.Value;
                ol.effectDistance = new Vector2(outlineSize, -outlineSize);
            }
            return go;
        }

        public static Text CreateText(Transform parent, string name, NativeUiTheme theme, string content, int fontSize, TextAnchor align, Color color, FontStyle style = FontStyle.Normal, bool addShadow = false)
        {
            GameObject go = CreateRectObject(name, parent);
            Text txt = go.AddComponent<Text>();
            if (theme != null && theme.Font != null) txt.font = theme.Font;
            txt.text = content ?? "";
            txt.fontSize = fontSize;
            txt.alignment = align;
            txt.color = color;
            txt.fontStyle = style;
            txt.supportRichText = false;
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Truncate;
            txt.raycastTarget = false;
            if (addShadow)
            {
                Shadow sh = go.AddComponent<Shadow>();
                sh.effectColor = new Color(0f, 0f, 0f, 0.85f);
                sh.effectDistance = new Vector2(1.2f, -1.2f);
            }
            return txt;
        }

        public static NativeButton CreateButton(Transform parent, string name, NativeUiTheme theme, string label, int fontSize, Color tint, Action onClick, float hoverScale = 1.04f, bool addOutline = true)
        {
            GameObject go = CreateRectObject(name, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            Image img = go.AddComponent<Image>();
            if (theme.ButtonSprite != null)
            {
                img.sprite = theme.ButtonSprite;
                img.type = theme.ButtonImageType;
            }
            img.color = tint;
            img.raycastTarget = true;

            if (addOutline)
            {
                Outline ol = go.AddComponent<Outline>();
                ol.effectColor = new Color(0f, 0f, 0f, 0.55f);
                ol.effectDistance = new Vector2(1f, -1f);
            }

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            ColorBlock cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.12f, 1.10f, 1.04f, 1f);
            cb.pressedColor = new Color(0.84f, 0.82f, 0.78f, 1f);
            cb.disabledColor = new Color(0.62f, 0.60f, 0.58f, 0.65f);
            cb.fadeDuration = 0.08f;
            btn.colors = cb;

            Navigation nav = new Navigation();
            nav.mode = Navigation.Mode.None;
            btn.navigation = nav;

            if (onClick != null)
            {
                btn.onClick.AddListener(() => onClick());
            }

            Text txt = CreateText(go.transform, "Text", theme, label, fontSize, TextAnchor.MiddleCenter, theme.TextPrimary, FontStyle.Bold, addShadow: true);
            Stretch(txt.rectTransform, 6f, 2f, 6f, 2f);
            txt.horizontalOverflow = HorizontalWrapMode.Wrap;
            txt.verticalOverflow = VerticalWrapMode.Overflow;

            NativeHoverFeedback hover = go.AddComponent<NativeHoverFeedback>();
            hover.HoverScale = hoverScale;
            hover.PlayClickSound = true;

            return new NativeButton
            {
                GameObject = go,
                Rect = rt,
                Button = btn,
                Image = img,
                Label = txt,
                Hover = hover
            };
        }

        public static InputField CreateInputField(Transform parent, string name, NativeUiTheme theme, string placeholder, int charLimit, int fontSize, Action<string> onValueChanged, Action<string> onSubmit = null)
        {
            GameObject go = CreateRectObject(name, parent);
            Image bg = go.AddComponent<Image>();
            if (theme.InputSprite != null)
            {
                bg.sprite = theme.InputSprite;
                bg.type = theme.InputImageType;
            }
            bg.color = theme.InputBg;
            bg.raycastTarget = true;

            Outline ol = go.AddComponent<Outline>();
            ol.effectColor = new Color(0.55f, 0.46f, 0.25f, 0.65f);
            ol.effectDistance = new Vector2(1f, -1f);

            InputField field = go.AddComponent<InputField>();
            field.targetGraphic = bg;
            field.characterLimit = charLimit;
            field.lineType = InputField.LineType.SingleLine;
            field.caretColor = theme.TextGold;
            field.customCaretColor = true;
            field.selectionColor = new Color(0.28f, 0.52f, 0.85f, 0.45f);

            Navigation nav = new Navigation();
            nav.mode = Navigation.Mode.None;
            field.navigation = nav;

            Text textComp = CreateText(go.transform, "Text", theme, "", fontSize, TextAnchor.MiddleLeft, theme.TextPrimary);
            Stretch(textComp.rectTransform, 8f, 2f, 8f, 2f);
            textComp.horizontalOverflow = HorizontalWrapMode.Overflow;
            textComp.verticalOverflow = VerticalWrapMode.Truncate;

            Text phComp = CreateText(go.transform, "Placeholder", theme, placeholder, fontSize, TextAnchor.MiddleLeft, new Color(0.62f, 0.59f, 0.52f, 0.72f), FontStyle.Italic);
            Stretch(phComp.rectTransform, 8f, 2f, 8f, 2f);
            phComp.horizontalOverflow = HorizontalWrapMode.Overflow;
            phComp.verticalOverflow = VerticalWrapMode.Truncate;

            field.textComponent = textComp;
            field.placeholder = phComp;

            if (onValueChanged != null)
            {
                field.onValueChanged.AddListener(val => onValueChanged(val));
            }
            if (onSubmit != null)
            {
                field.onEndEdit.AddListener(val =>
                {
                    if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKey(KeyCode.Return) || Input.GetKey(KeyCode.KeypadEnter))
                    {
                        onSubmit(val);
                    }
                });
            }

            return field;
        }

        public static Toggle CreateToggle(Transform parent, string name, NativeUiTheme theme, string label, bool initialValue, int fontSize, Action<bool> onChanged)
        {
            GameObject go = CreateRectObject(name, parent);
            AddHorizontalLayout(go, 0, 0, 0, 0, 8f, childForceExpandW: false, childForceExpandH: false, align: TextAnchor.MiddleLeft);

            GameObject boxGo = CreatePanel(go.transform, "Background", theme.InputSprite, theme.InputImageType, theme.InputBg, raycastTarget: true, outlineColor: theme.GoldBorder, outlineSize: 1f);
            AddLayoutElement(boxGo, prefW: 22f, prefH: 22f, minW: 22f, minH: 22f);

            GameObject checkGo = CreateRectObject("Checkmark", boxGo.transform);
            Image checkImg = checkGo.AddComponent<Image>();
            checkImg.color = theme.ColorHappyGreen;
            checkImg.raycastTarget = false;
            Stretch(checkImg.rectTransform, 4f, 4f, 4f, 4f);

            Text lbl = CreateText(go.transform, "Label", theme, label, fontSize, TextAnchor.MiddleLeft, theme.TextPrimary);
            AddLayoutElement(lbl.gameObject, flexW: 1f);

            Toggle toggle = go.AddComponent<Toggle>();
            toggle.targetGraphic = boxGo.GetComponent<Image>();
            toggle.graphic = checkImg;
            toggle.isOn = initialValue;

            Navigation nav = new Navigation();
            nav.mode = Navigation.Mode.None;
            toggle.navigation = nav;

            if (onChanged != null)
            {
                toggle.onValueChanged.AddListener(v => onChanged(v));
            }
            return toggle;
        }

        public static NativeScrollView CreateScrollView(Transform parent, string name, NativeUiTheme theme, bool isGrid, int gridColumns = 5, Vector2 cellSize = default, Vector2 spacing = default, int pad = 4)
        {
            GameObject root = CreateRectObject(name, parent);
            RectTransform rootRt = root.GetComponent<RectTransform>();
            Image bg = root.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.07f, 0.06f, 0.65f);
            bg.raycastTarget = true;

            ScrollRect sr = root.AddComponent<ScrollRect>();
            sr.horizontal = false;
            sr.vertical = true;
            sr.movementType = ScrollRect.MovementType.Clamped;
            sr.scrollSensitivity = 32f;

            // Viewport
            GameObject vpGo = CreateRectObject("Viewport", root.transform);
            RectTransform vpRt = vpGo.GetComponent<RectTransform>();
            Stretch(vpRt, 2f, 2f, 14f, 2f);
            Image vpImg = vpGo.AddComponent<Image>();
            vpImg.color = new Color(0f, 0f, 0f, 0.01f);
            vpImg.raycastTarget = true;
            vpGo.AddComponent<RectMask2D>();

            // Content
            GameObject contentGo = CreateRectObject("Content", vpGo.transform);
            RectTransform contentRt = contentGo.GetComponent<RectTransform>();
            contentRt.anchorMin = new Vector2(0f, 1f);
            contentRt.anchorMax = new Vector2(1f, 1f);
            contentRt.pivot = new Vector2(0.5f, 1f);
            contentRt.anchoredPosition = Vector2.zero;
            contentRt.sizeDelta = new Vector2(0f, 0f);

            if (isGrid)
            {
                GridLayoutGroup glg = contentGo.AddComponent<GridLayoutGroup>();
                glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
                glg.constraintCount = Mathf.Max(1, gridColumns);
                glg.cellSize = cellSize == default ? new Vector2(106f, 88f) : cellSize;
                glg.spacing = spacing == default ? new Vector2(6f, 6f) : spacing;
                glg.padding = new RectOffset(pad, pad, pad, pad);
                glg.childAlignment = TextAnchor.UpperCenter;
            }
            else
            {
                VerticalLayoutGroup vlg = AddVerticalLayout(contentGo, pad, pad, pad, pad, spacing.y > 0f ? spacing.y : 5f, childForceExpandW: true, childForceExpandH: false);
                vlg.childAlignment = TextAnchor.UpperLeft;
            }

            ContentSizeFitter csf = contentGo.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            // Vertical Scrollbar
            GameObject sbGo = CreateRectObject("ScrollbarVertical", root.transform);
            RectTransform sbRt = sbGo.GetComponent<RectTransform>();
            sbRt.anchorMin = new Vector2(1f, 0f);
            sbRt.anchorMax = new Vector2(1f, 1f);
            sbRt.pivot = new Vector2(1f, 0.5f);
            sbRt.offsetMin = new Vector2(-11f, 2f);
            sbRt.offsetMax = new Vector2(-2f, -2f);
            Image sbTrack = sbGo.AddComponent<Image>();
            sbTrack.color = new Color(0.05f, 0.05f, 0.04f, 0.72f);

            GameObject slideArea = CreateRectObject("SlidingArea", sbGo.transform);
            Stretch(slideArea.GetComponent<RectTransform>(), 0f, 0f, 0f, 0f);

            GameObject handleGo = CreateRectObject("Handle", slideArea.transform);
            RectTransform handleRt = handleGo.GetComponent<RectTransform>();
            Stretch(handleRt, 1f, 1f, 1f, 1f);
            Image handleImg = handleGo.AddComponent<Image>();
            if (theme.ScrollHandleSprite != null)
            {
                handleImg.sprite = theme.ScrollHandleSprite;
                handleImg.type = theme.ScrollHandleImageType;
            }
            handleImg.color = new Color(0.62f, 0.52f, 0.30f, 0.90f);

            Scrollbar sb = sbGo.AddComponent<Scrollbar>();
            sb.direction = Scrollbar.Direction.BottomToTop;
            sb.handleRect = handleRt;
            sb.targetGraphic = handleImg;

            sr.viewport = vpRt;
            sr.content = contentRt;
            sr.verticalScrollbar = sb;
            sr.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

            return new NativeScrollView
            {
                Root = root,
                RootRect = rootRt,
                ScrollRect = sr,
                Viewport = vpRt,
                Content = contentRt,
                VerticalScrollbar = sb
            };
        }
    }
}
