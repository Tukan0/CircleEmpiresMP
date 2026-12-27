using System.Collections.Generic;
using CircleEmpiresMP.Protocol;
using HarmonyLib;
using UnityEngine;

namespace CircleEmpiresMP.Plugin.Patches
{
    internal static class SelectionHelper
    {
        public static uint[] CaptureOwnedSelection(MultiplayerManager mgr, Player p)
        {
            if (p == null) return new uint[0];
            General g = mgr != null ? mgr.GeneralRef : null;
            List<Thing> source = (g != null && g.manageUI != null && g.manageUI.selectedThings != null && g.manageUI.selectedThings.Count > 0)
                ? g.manageUI.selectedThings
                : p.netSelectedThings;

            if (source == null) return new uint[0];

            List<uint> ids = new List<uint>();
            if (g != null && g.manageUI != null && source == g.manageUI.selectedThings && p.netSelectedThings != null)
            {
                p.netSelectedThings.Clear();
            }

            for (int i = 0; i < source.Count; i++)
            {
                Thing t = source[i];
                if (t != null && t.hasBeenDestroyed == 0 && t.player == p && t.permaId > 0)
                {
                    ids.Add((uint)t.permaId);
                    if (g != null && g.manageUI != null && source == g.manageUI.selectedThings && p.netSelectedThings != null && !p.netSelectedThings.Contains(t))
                    {
                        p.netSelectedThings.Add(t);
                    }
                }
            }
            return ids.ToArray();
        }
    }

    [HarmonyPatch(typeof(General), "AddOrderSelect")]
    public static class AddOrderSelectPatch
    {
        private static bool Prefix(List<Thing> tthings, Player tplayer, int addToSelection, ref Order __result)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || NetSyncGuard.IsActive) return true;
            if (mgr.Session.IsInMatch && mgr.Session.IsLocalSpectator)
            {
                __result = null;
                return false;
            }
            if (!mgr.Session.IsClientInMatch) return true;

            if (tplayer != null)
            {
                if (addToSelection <= 0) tplayer.netSelectedThings.Clear();
                if (tthings != null)
                {
                    for (int i = 0; i < tthings.Count; i++)
                    {
                        Thing t = tthings[i];
                        if (t != null && t.hasBeenDestroyed == 0 && t.player == tplayer && !tplayer.netSelectedThings.Contains(t))
                        {
                            tplayer.netSelectedThings.Add(t);
                        }
                    }
                }
            }
            __result = null;
            return false;
        }
    }

    [HarmonyPatch(typeof(General), "AddOrderBuy")]
    public static class AddOrderBuyPatch
    {
        private static bool Prefix(General __instance, int xx, int yy, ThingType tthingType, Circle tcircle, WallPoint wallPoint, Player tplayer, ref Order __result)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || NetSyncGuard.IsActive) return true;
            if (mgr.Session.IsInMatch && mgr.Session.IsLocalSpectator)
            {
                __result = null;
                return false;
            }
            if (!mgr.Session.IsClientInMatch) return true;

            if (tthingType == null || tcircle == null || tplayer == null)
            {
                __result = null;
                return false;
            }

            // Only cancel placement mode if the player cannot afford the unit/building.
            if (__instance.HasResourcesToBuy(tplayer, tthingType, 1) <= 0)
            {
                __result = null;
                return false;
            }

            byte wallArea = wallPoint != null ? (byte)wallPoint.circleAreaToSplit : (byte)99;
            int circleIdx = __instance.circles.IndexOf(tcircle);
            mgr.SendClientCommand(new ClientCommandPacket
            {
                CommandType = ClientCommandType.Buy,
                X = xx,
                Y = yy,
                Int1 = tthingType.id,
                Int2 = circleIdx,
                Byte1 = wallArea
            });

            // Optimistic local resource deduction (reconciled by authoritative Host snapshot ~50ms later)
            if (tthingType.prices != null && tplayer.resources != null)
            {
                int n = Mathf.Min(tthingType.prices.Count, tplayer.resources.Count);
                for (int i = 0; i < n; i++)
                {
                    tplayer.resources[i] = Mathf.Max(0, tplayer.resources[i] - tthingType.prices[i]);
                }
                if (__instance.manageUI != null)
                {
                    __instance.manageUI.UpdateResourceShowing();
                }
            }

            // IMPORTANT: Return non-null Order so CreatingThing.Click() preserves multi-build & hold-click placement!
            __result = new Order(0, 0, 0, tthingType.id, circleIdx, wallArea, xx, yy, null);
            return false;
        }
    }

    [HarmonyPatch(typeof(General), "AddOrderMoveAllSelected")]
    public static class AddOrderMoveAllSelectedPatch
    {
        private static bool Prefix(int xx, int yy, Player tplayer, int attackMove, ref Order __result)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || NetSyncGuard.IsActive) return true;
            if (mgr.Session.IsInMatch && mgr.Session.IsLocalSpectator)
            {
                __result = null;
                return false;
            }
            if (!mgr.Session.IsClientInMatch) return true;

            mgr.SendClientCommand(new ClientCommandPacket
            {
                CommandType = ClientCommandType.Move,
                X = xx,
                Y = yy,
                Int1 = attackMove,
                SelectedNetIds = SelectionHelper.CaptureOwnedSelection(mgr, tplayer)
            });
            __result = null;
            return false;
        }
    }

    [HarmonyPatch(typeof(General), "AddOrderRightClickAThing")]
    public static class AddOrderRightClickAThingPatch
    {
        private static bool Prefix(Thing tthing, Player clickingPlayer, ref Order __result)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || NetSyncGuard.IsActive) return true;
            if (mgr.Session.IsInMatch && mgr.Session.IsLocalSpectator)
            {
                __result = null;
                return false;
            }
            if (!mgr.Session.IsClientInMatch) return true;

            if (tthing != null && tthing.permaId > 0)
            {
                mgr.SendClientCommand(new ClientCommandPacket
                {
                    CommandType = ClientCommandType.RightClickThing,
                    TargetNetId = (uint)tthing.permaId,
                    SelectedNetIds = SelectionHelper.CaptureOwnedSelection(mgr, clickingPlayer)
                });
            }
            __result = null;
            return false;
        }
    }

    [HarmonyPatch(typeof(General), "AddOrderActionButton")]
    public static class AddOrderActionButtonPatch
    {
        private static bool Prefix(int tbuttonType, int furtherType, Thing owningThing, Player owningPlayer, ref Order __result)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || NetSyncGuard.IsActive) return true;
            if (mgr.Session.IsInMatch && mgr.Session.IsLocalSpectator)
            {
                __result = null;
                return false;
            }
            if (!mgr.Session.IsClientInMatch) return true;

            mgr.SendClientCommand(new ClientCommandPacket
            {
                CommandType = ClientCommandType.ActionButton,
                Int1 = tbuttonType,
                Int2 = furtherType,
                TargetNetId = (owningThing != null && owningThing.permaId > 0) ? (uint)owningThing.permaId : 0u,
                SelectedNetIds = SelectionHelper.CaptureOwnedSelection(mgr, owningPlayer)
            });
            __result = null;
            return false;
        }
    }

    [HarmonyPatch(typeof(General), "Pause")]
    public static class GeneralPausePatch
    {
        private static bool Prefix(General __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || NetSyncGuard.IsActive) return true;
            if (mgr.Session.IsMultiplayerMatch && (__instance == null || __instance.levelIsFinished == 0))
            {
                // Never pause/freeze the multiplayer match for either player; menus can open without halting simulation.
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(General), "UnPause")]
    public static class GeneralUnPausePatch
    {
        private static bool Prefix()
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || NetSyncGuard.IsActive) return true;
            if (mgr.Session.IsClientInMatch)
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(ManageUI), "Update")]
    public static class ManageUiUpdateEscapePatch
    {
        private static bool Prefix(ManageUI __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch || __instance == null) return true;
            if (__instance.inGameMenu != null && __instance.inGameMenu.activeSelf
                && (__instance.statsMenu == null || !__instance.statsMenu.activeSelf)
                && Input.GetKeyDown(KeyCode.Escape))
            {
                __instance.inGameMenu.SetActive(false);
                if (__instance.menuBackDarken != null) __instance.menuBackDarken.SetActive(false);
                __instance.escapeRePressDelay = 0.25f;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(MainMenuButtons), "QuitAndShowFinish")]
    public static class MainMenuButtonsQuitAndShowFinishPatch
    {
        private static bool Prefix()
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch) return true;
            if (mgr.Session.IsClient)
            {
                // Disconnect locally without ending Host's or other players' game, preserving reconnect info.
                mgr.Disconnect("Opuszczono mecz — możesz wrócić przez Lobby [F8].", preserveReconnect: true);
            }
            else if (mgr.Session.IsHost)
            {
                mgr.Disconnect("Host opuścił mecz.");
            }
            return true;
        }
    }
}
