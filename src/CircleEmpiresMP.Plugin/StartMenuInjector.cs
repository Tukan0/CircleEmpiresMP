using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace CircleEmpiresMP.Plugin
{
    public static class StartMenuInjector
    {
        public const string ButtonObjectName = "CircleEmpiresMP_StartMenuButton";

        public static bool IsInjected { get; private set; }
        public static bool LayoutValid { get; private set; }
        public static string LastLayoutSummary { get; private set; } = "";

        public static void EnsureMultiplayerButton(ManageUI ui)
        {
            if (ui == null || ui.startMenu == null) return;

            Transform existing = FindDeepChild(ui.startMenu.transform, ButtonObjectName);
            if (existing != null)
            {
                IsInjected = true;
                return;
            }

            try
            {
                string vanillaMpInfo = ui.multiPlayerButton != null
                    ? (ui.multiPlayerButton.name + " parent=" + (ui.multiPlayerButton.transform.parent != null ? ui.multiPlayerButton.transform.parent.name : "null") + " activeSelf=" + ui.multiPlayerButton.activeSelf)
                    : "null";

                RectTransform startRt = ui.startMenu.GetComponent<RectTransform>();
                VerticalLayoutGroup startVlg = ui.startMenu.GetComponent<VerticalLayoutGroup>();
                ContentSizeFitter startCsf = ui.startMenu.GetComponent<ContentSizeFitter>();
                MpLog.Info("[UI] StartMenu diag: vanillaMultiPlayerButton=(" + vanillaMpInfo + ") startMenu size="
                    + (startRt != null ? startRt.sizeDelta.ToString() : "null")
                    + " pos=" + (startRt != null ? startRt.anchoredPosition.ToString() : "null")
                    + " pivot=" + (startRt != null ? startRt.pivot.ToString() : "null")
                    + " vlg=" + (startVlg != null) + " csf=" + (startCsf != null));

                // Log all direct children of StartMenu so exact structure is visible
                for (int i = 0; i < ui.startMenu.transform.childCount; i++)
                {
                    Transform ch = ui.startMenu.transform.GetChild(i);
                    RectTransform crt = ch.GetComponent<RectTransform>();
                    Button cb = ch.GetComponent<Button>();
                    Text ct = cb != null ? ch.GetComponentInChildren<Text>(true) : null;
                    Image ci = ch.GetComponent<Image>();
                    MpLog.Info("[UI] StartMenu child[" + i + "]: name=" + ch.name
                        + " active=" + ch.gameObject.activeSelf
                        + " hasBtn=" + (cb != null)
                        + " text='" + (ct != null ? ct.text : "") + "'"
                        + " anchor=" + (crt != null ? (crt.anchorMin.ToString() + "-" + crt.anchorMax.ToString()) : "?")
                        + " pos=" + (crt != null ? crt.anchoredPosition.ToString() : "?")
                        + " size=" + (crt != null ? crt.sizeDelta.ToString() : "?")
                        + " sprite=" + (ci != null && ci.sprite != null ? ci.sprite.name : "none")
                        + " color=" + (ci != null ? ci.color.ToString() : "?"));
                }

                // Prefer direct Button children of StartMenu (New Game, Load, Settings, Quit) — NOT SecondaryButtons!
                Transform btnParent = ui.startMenu.transform;
                List<Button> primaryBtns = new List<Button>();
                for (int i = 0; i < btnParent.childCount; i++)
                {
                    Transform ch = btnParent.GetChild(i);
                    if (ch.name == ButtonObjectName) continue;
                    Button b = ch.GetComponent<Button>();
                    if (b != null) primaryBtns.Add(b);
                }

                if (primaryBtns.Count < 2)
                {
                    // Fallback: search non-SecondaryButtons containers under startMenu
                    Button[] allBtns = ui.startMenu.GetComponentsInChildren<Button>(true);
                    Dictionary<Transform, List<Button>> byParent = new Dictionary<Transform, List<Button>>();
                    for (int i = 0; i < allBtns.Length; i++)
                    {
                        Button b = allBtns[i];
                        if (b == null || b.gameObject.name == ButtonObjectName) continue;
                        Transform p = b.transform.parent;
                        if (p == null || p.name.IndexOf("Secondary", StringComparison.OrdinalIgnoreCase) >= 0) continue;
                        List<Button> list;
                        if (!byParent.TryGetValue(p, out list))
                        {
                            list = new List<Button>();
                            byParent[p] = list;
                        }
                        list.Add(b);
                    }
                    foreach (KeyValuePair<Transform, List<Button>> kv in byParent)
                    {
                        if (kv.Value.Count > primaryBtns.Count)
                        {
                            btnParent = kv.Key;
                            primaryBtns = kv.Value;
                        }
                    }
                }

                if (primaryBtns.Count < 2)
                {
                    MpLog.Warn("[UI] StartMenuInjector: could not find primary buttons under StartMenu (found=" + primaryBtns.Count + ").");
                    return;
                }

                // Sort top-to-bottom by world Y (descending)
                primaryBtns.Sort((a, b) => GetWorldCenterY(b.GetComponent<RectTransform>()).CompareTo(GetWorldCenterY(a.GetComponent<RectTransform>())));

                Button newGameBtn = primaryBtns[0];
                Button loadBtn = primaryBtns[1];
                RectTransform newGameRt = newGameBtn.GetComponent<RectTransform>();
                RectTransform loadRt = loadBtn.GetComponent<RectTransform>();
                RectTransform btnParentRt = btnParent.GetComponent<RectTransform>();
                RectTransform frameRt = FindFrameRect(ui.startMenu, btnParentRt);
                VerticalLayoutGroup parentVlg = btnParent.GetComponent<VerticalLayoutGroup>();
                ContentSizeFitter frameCsf = frameRt != null ? frameRt.GetComponent<ContentSizeFitter>() : null;

                // Clone Load button for exact native sprite, borders, font, shadow, height, hover animation & click sound
                GameObject mpBtnGo = UnityEngine.Object.Instantiate(loadBtn.gameObject, btnParent, false);
                mpBtnGo.name = ButtonObjectName;
                mpBtnGo.SetActive(true);

                // Strip LocalizedText so vanilla localization never resets our label
                LocalizedText[] locs = mpBtnGo.GetComponentsInChildren<LocalizedText>(true);
                for (int i = 0; i < locs.Length; i++)
                {
                    if (locs[i] != null) UnityEngine.Object.DestroyImmediate(locs[i]);
                }

                // Set both main and shadow text layers
                Text[] texts = mpBtnGo.GetComponentsInChildren<Text>(true);
                for (int i = 0; i < texts.Length; i++)
                {
                    if (texts[i] != null) texts[i].text = "Multiplayer";
                }

                // Clean royal-blue tint so Multiplayer stands out harmoniously right below green New Game
                Image mpImg = mpBtnGo.GetComponent<Image>();
                if (mpImg != null)
                {
                    mpImg.color = new Color(0.68f, 0.86f, 1.00f, 1f);
                }

                // Reset MainMenuButtons fields so hover scale & click sound work without Load behavior
                MainMenuButtons mmb = mpBtnGo.GetComponent<MainMenuButtons>();
                if (mmb != null)
                {
                    mmb.disabled = 0;
                    mmb.tipText = "";
                    if (mmb.text != null) mmb.text.text = "Multiplayer";
                    if (mmb.textShadow != null) mmb.textShadow.text = "Multiplayer";
                }

                // Replace onClick with native Lobby opening
                Button mpBtn = mpBtnGo.GetComponent<Button>();
                if (mpBtn != null)
                {
                    mpBtn.onClick = new Button.ButtonClickedEvent();
                    mpBtn.onClick.AddListener(() =>
                    {
                        MultiplayerManager mgr = MultiplayerManager.Instance;
                        if (mgr != null && mgr.LobbyUi != null)
                        {
                            mgr.LobbyUi.OpenFromMainMenu();
                        }
                    });
                    mpBtn.interactable = true;
                    mpBtn.enabled = true;
                }

                RectTransform mpRt = mpBtnGo.GetComponent<RectTransform>();
                if (mpRt != null && loadRt != null)
                {
                    mpRt.anchorMin = loadRt.anchorMin;
                    mpRt.anchorMax = loadRt.anchorMax;
                    mpRt.pivot = loadRt.pivot;
                    mpRt.sizeDelta = loadRt.sizeDelta;
                    mpRt.localScale = Vector3.one;
                }

                if (parentVlg != null)
                {
                    // Case A: VerticalLayoutGroup handles spacing
                    mpBtnGo.transform.SetSiblingIndex(newGameBtn.transform.GetSiblingIndex() + 1);
                    float btnH = loadRt != null ? loadRt.rect.height : 50f;
                    float delta = btnH + parentVlg.spacing;
                    bool autoSized = frameCsf != null && frameCsf.verticalFit == ContentSizeFitter.FitMode.PreferredSize;
                    if (!autoSized && frameRt != null)
                    {
                        Vector3[] fcBefore = new Vector3[4];
                        frameRt.GetWorldCorners(fcBefore);
                        float topBefore = fcBefore[1].y;
                        frameRt.sizeDelta = new Vector2(frameRt.sizeDelta.x, frameRt.sizeDelta.y + delta);
                        Vector3[] fcAfter = new Vector3[4];
                        frameRt.GetWorldCorners(fcAfter);
                        frameRt.position = new Vector3(frameRt.position.x, frameRt.position.y + (topBefore - fcAfter[1].y), frameRt.position.z);
                    }
                    Canvas.ForceUpdateCanvases();
                    MpLog.Info("[UI] StartMenu injected via Case A (VerticalLayoutGroup, delta=" + delta.ToString("F1") + ").");
                }
                else
                {
                    // Case B: Anchor-proof world-coordinate layout preserving top edge of parchment frame
                    Canvas.ForceUpdateCanvases();

                    Vector3[] ngCorners = new Vector3[4];
                    Vector3[] ldCorners = new Vector3[4];
                    newGameRt.GetWorldCorners(ngCorners);
                    loadRt.GetWorldCorners(ldCorners);
                    float stepWorld = Mathf.Abs(GetWorldCenterY(newGameRt) - GetWorldCenterY(loadRt));
                    float stepLocal = Mathf.Abs(newGameRt.localPosition.y - loadRt.localPosition.y);
                    if (stepLocal < 10f) stepLocal = loadRt.rect.height + 10f;
                    if (stepWorld < 5f) stepWorld = Mathf.Abs(ngCorners[1].y - ngCorners[0].y) + 8f;

                    // Record original world positions of every direct child of btnParent (including SecondaryButtons!)
                    List<Transform> children = new List<Transform>();
                    List<Vector3> origWorldPos = new List<Vector3>();
                    float newGameWorldY = newGameRt.position.y;
                    Vector3 loadOrigWorldPos = loadRt.position;

                    for (int i = 0; i < btnParent.childCount; i++)
                    {
                        Transform ch = btnParent.GetChild(i);
                        if (ch == mpBtnGo.transform) continue;
                        children.Add(ch);
                        origWorldPos.Add(ch.position);
                    }

                    // Expand frame downward while pinning its exact top world Y
                    if (frameRt != null)
                    {
                        Vector3[] fcBefore = new Vector3[4];
                        frameRt.GetWorldCorners(fcBefore);
                        float origFrameTopY = fcBefore[1].y;

                        frameRt.sizeDelta = new Vector2(frameRt.sizeDelta.x, frameRt.sizeDelta.y + stepLocal);
                        Vector3[] fcAfter = new Vector3[4];
                        frameRt.GetWorldCorners(fcAfter);
                        float topDiff = origFrameTopY - fcAfter[1].y;
                        frameRt.position = new Vector3(frameRt.position.x, frameRt.position.y + topDiff, frameRt.position.z);
                    }

                    // Restore every child in world coordinates: New Game stays pinned; Load..Quit & SecondaryButtons shift down by stepWorld
                    for (int i = 0; i < children.Count; i++)
                    {
                        Transform ch = children[i];
                        Vector3 wp = origWorldPos[i];
                        if (wp.y < newGameWorldY - 2f)
                        {
                            wp.y -= stepWorld;
                        }
                        ch.position = wp;
                    }

                    // Place Multiplayer at Load's exact original position
                    if (mpRt != null)
                    {
                        mpRt.position = loadOrigWorldPos;
                    }

                    mpBtnGo.transform.SetSiblingIndex(newGameBtn.transform.GetSiblingIndex() + 1);
                    Canvas.ForceUpdateCanvases();
                    MpLog.Info("[UI] StartMenu injected via Case B (anchor-proof world layout, frame=" + (frameRt != null ? frameRt.name : "null")
                        + ", btnParent=" + btnParent.name + ", stepLocal=" + stepLocal.ToString("F1") + ", stepWorld=" + stepWorld.ToString("F1") + ").");
                }

                // Hide unused vanilla MultiPlayerButton (lives in NewGameGameMode)
                if (ui.multiPlayerButton != null && ui.multiPlayerButton != mpBtnGo && !IsDescendantOf(ui.multiPlayerButton.transform, ui.startMenu.transform))
                {
                    ui.multiPlayerButton.SetActive(false);
                }

                IsInjected = true;
                ValidateLayout(frameRt, ui.startMenu.transform, mpBtnGo);
            }
            catch (Exception ex)
            {
                MpLog.Error("[UI] StartMenuInjector failed: " + ex);
            }
        }

        private static RectTransform FindFrameRect(GameObject startMenu, RectTransform btnParentRt)
        {
            RectTransform startRt = startMenu.GetComponent<RectTransform>();
            Image startImg = startMenu.GetComponent<Image>();
            if (startImg != null && startImg.sprite != null && startRt != null)
            {
                return startRt;
            }
            if (btnParentRt != null)
            {
                Image pImg = btnParentRt.GetComponent<Image>();
                if (pImg != null && pImg.sprite != null) return btnParentRt;
            }
            return startRt ?? btnParentRt;
        }

        private static void ValidateLayout(RectTransform frameRt, Transform startMenuRoot, GameObject mpBtnGo)
        {
            try
            {
                // Check all active vertical buttons (direct buttons under StartMenu + wide buttons inside SecondaryButtons)
                Button[] allBtns = startMenuRoot.GetComponentsInChildren<Button>(true);
                List<RectTransform> verticalRts = new List<RectTransform>();
                for (int i = 0; i < allBtns.Length; i++)
                {
                    Button b = allBtns[i];
                    if (b == null || !b.gameObject.activeInHierarchy) continue;
                    RectTransform rt = b.GetComponent<RectTransform>();
                    if (rt == null) continue;
                    // Include direct StartMenu buttons and full-width secondary buttons (skip tiny side-by-side social icons)
                    if (b.transform.parent == startMenuRoot || rt.rect.width >= 120f)
                    {
                        verticalRts.Add(rt);
                    }
                }
                verticalRts.Sort((a, b) => GetWorldCenterY(b).CompareTo(GetWorldCenterY(a)));

                Vector3[] frameCorners = new Vector3[4];
                bool hasFrame = frameRt != null;
                float fMinY = float.MinValue, fMaxY = float.MaxValue;
                if (hasFrame)
                {
                    frameRt.GetWorldCorners(frameCorners);
                    fMinY = frameCorners[0].y;
                    fMaxY = frameCorners[1].y;
                    MpLog.Info("[UI] StartMenu frame corners: Y=[" + fMinY.ToString("F1") + " .. " + fMaxY.ToString("F1")
                        + "] H=" + (fMaxY - fMinY).ToString("F1"));
                }

                bool overlap = false;
                bool outside = false;
                float prevBottom = float.MaxValue;
                Vector3[] c = new Vector3[4];
                List<string> summary = new List<string>();
                for (int i = 0; i < verticalRts.Count; i++)
                {
                    verticalRts[i].GetWorldCorners(c);
                    float bY = c[0].y;
                    float tY = c[1].y;
                    if (i > 0 && tY > prevBottom + 1.5f) overlap = true;
                    if (hasFrame && (bY < fMinY - 2f || tY > fMaxY + 2f)) outside = true;
                    prevBottom = bY;

                    Text txt = verticalRts[i].GetComponentInChildren<Text>(true);
                    string label = txt != null ? txt.text : verticalRts[i].name;
                    summary.Add(label + "[" + bY.ToString("F0") + ".." + tY.ToString("F0") + "]");
                }

                bool mpActive = mpBtnGo != null && mpBtnGo.activeSelf;
                bool mpBelowNewGame = false;
                if (verticalRts.Count >= 2)
                {
                    Text t1 = verticalRts[1].GetComponentInChildren<Text>(true);
                    mpBelowNewGame = t1 != null && t1.text == "Multiplayer";
                }
                LayoutValid = mpActive && mpBelowNewGame && !overlap && !outside && verticalRts.Count >= 5;
                LastLayoutSummary = "count=" + verticalRts.Count + " mpBelowNewGame=" + mpBelowNewGame + " overlap=" + overlap + " outside=" + outside + " mpActive=" + mpActive + " | " + string.Join(", ", summary.ToArray());
                MpLog.Info("[UI] StartMenu layout check: valid=" + LayoutValid + " " + LastLayoutSummary);
            }
            catch (Exception ex)
            {
                MpLog.Warn("[UI] ValidateLayout error: " + ex.Message);
            }
        }

        private static float GetWorldCenterY(RectTransform rt)
        {
            Vector3[] c = new Vector3[4];
            rt.GetWorldCorners(c);
            return (c[0].y + c[1].y) * 0.5f;
        }

        private static Transform FindDeepChild(Transform parent, string name)
        {
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform ch = parent.GetChild(i);
                if (ch.name == name) return ch;
                Transform found = FindDeepChild(ch, name);
                if (found != null) return found;
            }
            return null;
        }

        private static bool IsDescendantOf(Transform t, Transform root)
        {
            while (t != null)
            {
                if (t == root) return true;
                t = t.parent;
            }
            return false;
        }
    }
}
