using System;
using System.Collections.Generic;
using System.Reflection;
using CircleEmpiresMP.Protocol;
using HarmonyLib;
using UnityEngine;

namespace CircleEmpiresMP.Plugin.Patches
{
    internal static class ThingPrivateMethods
    {
        public static void InvokeClientPresentation(Thing t, bool isPaused)
        {
            if (t.circle == null || t.circle.isVisible == 0) return;
            t.UpdateVisibilityToCamera();
            if (t.visibleToCamera == 0) return;
            GameReflect.UpdateSpriteFreezePoison(t);
            if (t.thingType != null && t.thingType.isWall > 0 && t.wallPoint != null && t.wallPoint.HasConnection() > 0 && t.circle != null && t.player != null)
            {
                MultiplayerManager mgr = MultiplayerManager.Instance;
                MpMode mode = (mgr != null) ? mgr.Session.CurrentMode : MpMode.ArchonCoop;
                int humanCount = (mgr != null) ? mgr.Session.HumanPlayersCount : 2;
                bool open = ThingQuickTimerAllyGatePatch.HasAlliedMobileInGateRect(t, t.circle, mode, humanCount);
                if (!open && t.circle.connectedCircles != null)
                {
                    for (int ci = 0; ci < t.circle.connectedCircles.Count; ci++)
                    {
                        if (ThingQuickTimerAllyGatePatch.HasAlliedMobileInGateRect(t, t.circle.connectedCircles[ci], mode, humanCount))
                        {
                            open = true;
                            break;
                        }
                    }
                }
                t.SetGateStatus(open ? 1 : 0);
            }
            if (isPaused) return;
            GameReflect.InvokeClientUiHooks(t);

            // Ensure animation timer multiplier is initialized on Client (vanilla CustomUpdate skips this line!)
            int freeze = t.freezeFactor > 0 ? t.freezeFactor : 1000;
            t.coolDownMultiplier = Mathf.Clamp(freeze, 100, 10000);

            if (t.manualAnimation == "attacking" && t.thingType != null && t.thingType.spritesAttacking != null && t.thingType.spritesAttacking.Count > 0)
            {
                int oldFrame = t.manualAnimationFrame;
                int dTimeMs = (t.general != null && t.general.dTime > 0) ? t.general.dTime : Mathf.Max(1, Mathf.RoundToInt(Time.deltaTime * 1000f));
                t.timeBeforeNextFrame -= dTimeMs * t.coolDownMultiplier / 1000;
                if (t.timeBeforeNextFrame <= 0)
                {
                    if (t.manualAnimationFrame + 1 < t.thingType.spritesAttacking.Count)
                    {
                        t.manualAnimationFrame++;
                        if (t.thingType.attackAnimationFrameDurations != null && t.manualAnimationFrame < t.thingType.attackAnimationFrameDurations.Count)
                        {
                            t.timeBeforeNextFrame = Mathf.Clamp(t.thingType.attackAnimationFrameDurations[t.manualAnimationFrame], 25, 220);
                        }
                        else
                        {
                            t.timeBeforeNextFrame = 60;
                        }
                    }
                    else
                    {
                        GameReflect.SetManualAnim(t, "static", 0);
                        t.UpdateAnimationWithSpeeds();
                        return;
                    }
                }
                GameReflect.UpdateAttackSprite(t, oldFrame);
                GameReflect.UpdateAnimator(t);
                return;
            }

            t.UpdateAnimationWithSpeeds();
        }
    }

    [HarmonyPatch(typeof(General), "CleanLastGameStuff")]
    public static class GeneralCleanLastGameStuffPatch
    {
        private static void Postfix()
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null) return;
            mgr.Registry.Clear();
            mgr.HostSync.Reset();
            mgr.ClientSync.Reset();
        }
    }

    [HarmonyPatch(typeof(General), "RefreshWorld")]
    public static class GeneralRefreshWorldPatch
    {
        private static void Prefix(General __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null) return;

            if (mgr.Session.IsClientInMatch)
            {
                // Suppress any stray local spawn/upgrade/destroy queues on Client
                if (__instance.createThingRequests != null && __instance.createThingRequests.Count > 0) __instance.createThingRequests.Clear();
                if (__instance.upgradeThings != null && __instance.upgradeThings.Count > 0) __instance.upgradeThings.Clear();
                if (__instance.destroyThings != null && __instance.destroyThings.Count > 0) __instance.destroyThings.Clear();
                return;
            }

            if (!mgr.Session.IsHostInMatch) return;

            // Prevent vanilla forward-loop RemoveAt skip bug by draining excess requests cleanly here
            if (__instance.createThingRequests != null && __instance.createThingRequests.Count > 1)
            {
                int safety = 500;
                while (__instance.createThingRequests.Count > 0 && safety-- > 0)
                {
                    CreateThingRequest req = __instance.createThingRequests[0];
                    __instance.createThingRequests.RemoveAt(0);
                    if (req != null)
                    {
                        __instance.generateMap.CreateThingFromRequest(req);
                    }
                }
            }
        }

        private static void Postfix(General __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsHostInMatch) return;

            if (__instance.upgradeThings != null && __instance.upgradeThings.Count > 0)
            {
                __instance.upgradeThings.Clear();
            }
            if (__instance.destroyThings != null && __instance.destroyThings.Count > 0)
            {
                __instance.destroyThings.Clear();
            }
        }
    }

    [HarmonyPatch(typeof(General), "CreateCreateThingRequest")]
    public static class GeneralCreateCreateThingRequestPatch
    {
        private static bool Prefix()
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr != null && mgr.Session.IsClientInMatch && !NetSyncGuard.IsActive) return false;
            return true;
        }
    }

    [HarmonyPatch(typeof(Circle), "CheckToCreateAutoSpawnThing")]
    public static class CircleCheckAutoSpawnPatch
    {
        private static bool Prefix()
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr != null && mgr.Session.IsClientInMatch && !NetSyncGuard.IsActive) return false;
            return true;
        }
    }

    [HarmonyPatch(typeof(General), "TakeMySinglePlayerOrders")]
    public static class GeneralTakeMySinglePlayerOrdersPatch
    {
        private static bool Prefix()
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr != null && mgr.Session.IsClientInMatch) return false;
            return true;
        }
    }

    [HarmonyPatch(typeof(General), "ApplyTurnsOrders")]
    public static class GeneralApplyTurnsOrdersPatch
    {
        private static bool Prefix()
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr != null && mgr.Session.IsClientInMatch) return false;
            return true;
        }
    }

    [HarmonyPatch(typeof(GenerateMap), "GenerationProcess")]
    public static class GenerateMapGenerationProcessPatch
    {
        private static bool Prefix(GenerateMap __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsClient || mgr.Session.PendingStartSnapshot == null)
            {
                return true;
            }
            MatchSync.RebuildClientWorld(mgr, __instance, GameReflect.GetGeneral(__instance), mgr.Session.PendingStartSnapshot);
            mgr.Session.PendingStartSnapshot = null;
            return false;
        }

        private static void Postfix(GenerateMap __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsHost) return;

            General g = GameReflect.GetGeneral(__instance);
            if (g != null && g.players != null && g.players.Count > ProtocolConstants.HostPlayerId)
            {
                Player p4 = g.players[ProtocolConstants.HostPlayerId];
                if (p4 != null && p4.startCircle != null && g.startPositions != null && g.startPositions.Count > ProtocolConstants.HostPlayerId)
                {
                    g.startPositions[ProtocolConstants.HostPlayerId] = p4.startCircle.currentPos;
                }
            }
        }
    }

    [HarmonyPatch(typeof(GenerateMap), "ValidatePathing")]
    public static class GenerateMapValidatePathingPatch
    {
        private static bool Prefix(ref int __result)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr != null && mgr.Session.IsClient && mgr.Session.ApplyingMatchStart)
            {
                __result = 1;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(GenerateMap), "CreateThing")]
    public static class GenerateMapCreateThingPatch
    {
        private static void Postfix(Thing __result)
        {
            if (__result == null) return;
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsHost) return;
            if (__result.permaId > 0)
            {
                mgr.Registry.Register((uint)__result.permaId, __result);
            }
        }
    }

    [HarmonyPatch(typeof(GenerateMap), "CreateArrow")]
    public static class GenerateMapCreateArrowPatch
    {
        private static void Postfix(Arrow __result, V2Int currentPos, ThingType thingType, Circle circle, Thing targetThing, int offX, int offY, V2Int customTargetPos)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsHostInMatch) return;
            if (thingType == null || currentPos == null) return;
            V2Int start = (__result != null && __result.startPos != null) ? __result.startPos : new V2Int(currentPos.x + offX, currentPos.y + offY);
            V2Int end = (__result != null && __result.targetPos != null) ? __result.targetPos : (customTargetPos ?? (targetThing != null ? targetThing.currentPos : start));
            Circle startCircle = (__result != null && __result.circle != null) ? __result.circle : circle;
            Circle endCircle = targetThing != null ? targetThing.circle : null;
            if (endCircle == null && mgr.GeneralRef != null && end != null)
            {
                endCircle = mgr.GeneralRef.CircleWithPoint(end.x, end.y, 0) ?? mgr.GeneralRef.ClosestCircleToPoint(end.x, end.y);
            }
            mgr.HostSync.QueueArrowEvent(thingType, start, end, startCircle, endCircle);
        }
    }

    [HarmonyPatch(typeof(Thing), "FightAtTarget")]
    public static class ThingFightAtTargetPatch
    {
        private static void Prefix(Thing __instance, out int __state)
        {
            __state = __instance != null ? __instance.coolDown : 1;
        }

        private static void Postfix(Thing __instance, int __state)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsHostInMatch) return;
            if (__instance != null && __state <= 0 && __instance.coolDown > 0 && __instance.permaId > 0)
            {
                mgr.HostSync.QueueAttackEvent(__instance, __instance.targetThing);
            }
        }
    }

    [HarmonyPatch(typeof(ManageUI), "GetThingsUnderMouse")]
    public static class ManageUiGetThingsUnderMousePatch
    {
        private static void Postfix(ManageUI __instance, ref List<Thing> __result)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsClientInMatch || __instance == null || __result == null) return;

            General g = mgr.GeneralRef;
            if (g == null || g.locallyControlledPlayer == null || __instance.currentMouseWorldPos == null) return;

            // Already found a fightable enemy under cursor? Done.
            for (int i = 0; i < __result.Count; i++)
            {
                Thing existing = __result[i];
                if (existing != null && existing.hasBeenDestroyed == 0 && existing.CanBeFoughtByPlayer(g.locallyControlledPlayer) > 0)
                {
                    return;
                }
            }

            // Expand hostile detection radius slightly (650 units) including connected circles so moving units are easy to attack
            Circle baseCircle = __instance.currentCircle ?? g.ClosestCircleToPoint(__instance.currentMouseWorldPos.x, __instance.currentMouseWorldPos.y);
            if (baseCircle == null) return;

            AddHostilesNear(baseCircle, __instance.currentMouseWorldPos, g.locallyControlledPlayer, __result);
            if (baseCircle.connectedCircles != null)
            {
                for (int c = 0; c < baseCircle.connectedCircles.Count; c++)
                {
                    AddHostilesNear(baseCircle.connectedCircles[c], __instance.currentMouseWorldPos, g.locallyControlledPlayer, __result);
                }
            }
        }

        private static void AddHostilesNear(Circle c, V2Int mousePos, Player localPlayer, List<Thing> outList)
        {
            if (c == null || c.isVisible == 0 || c.things == null) return;
            for (int i = 0; i < c.things.Count; i++)
            {
                Thing t = c.things[i];
                if (t == null || t.hasBeenDestroyed > 0 || t.currentPos == null) continue;
                if (t.CanBeFoughtByPlayer(localPlayer) <= 0) continue;
                if (V2Int.Distance(t.currentPos, mousePos) < 650 && !outList.Contains(t))
                {
                    outList.Add(t);
                }
            }
        }
    }

    [HarmonyPatch(typeof(ManageContent), "CheckThingTypeDLCRequirements")]
    public static class ManageContentDlcCheckPatch
    {
        private static bool Prefix(ref int __result)
        {
            if (NetSyncGuard.IsActive)
            {
                __result = 1;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(AI), "StartAIs")]
    public static class AiStartPatch
    {
        private static bool Prefix()
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr != null && mgr.Session.IsClient && (mgr.Session.IsInMatch || mgr.Session.ApplyingMatchStart))
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(AI), "CustomUpdate")]
    public static class AiCustomUpdatePatch
    {
        private static bool Prefix()
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr != null && mgr.Session.IsClientInMatch) return false;
            return true;
        }
    }

    [HarmonyPatch(typeof(Thing), "CustomFixedUpdate")]
    public static class ThingCustomFixedUpdatePatch
    {
        private static bool Prefix()
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr != null && mgr.Session.IsClientInMatch) return false;
            return true;
        }
    }

    [HarmonyPatch(typeof(Thing), "CustomUpdate")]
    public static class ThingCustomUpdatePatch
    {
        private static bool Prefix(Thing __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null) return true;
            if (mgr.Session.IsHostInMatch)
            {
                // Prevent idle human units from getting permanently stuck ignoring nearby enemies
                if (__instance != null && __instance.hasBeenDestroyed == 0
                    && __instance.player != null && __instance.player.isHumanPlayer > 0
                    && __instance.ignoreTargetSeekingUntilStop > 0
                    && __instance.hspeed == 0 && __instance.vspeed == 0
                    && (__instance.movementList == null || __instance.movementList.Count == 0))
                {
                    __instance.ignoreTargetSeekingUntilStop = 0;
                }
                return true;
            }
            if (!mgr.Session.IsClientInMatch) return true;
            if (__instance == null || __instance.hasBeenDestroyed > 0) return false;
            bool paused = __instance.general != null && __instance.general.isPaused != 0;
            ThingPrivateMethods.InvokeClientPresentation(__instance, paused);
            return false;
        }
    }

    [HarmonyPatch(typeof(Thing), "DiscoverMyCircle")]
    public static class ThingDiscoverMyCirclePatch
    {
        private static bool Prefix()
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr != null && mgr.Session.IsClient && (mgr.Session.IsInMatch || mgr.Session.ApplyingMatchStart))
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Thing), "LateInit")]
    public static class ThingLateInitPatch
    {
        private static bool Prefix()
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr != null && mgr.Session.IsClient && (mgr.Session.IsInMatch || mgr.Session.ApplyingMatchStart))
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Thing), "DestroyDetailed")]
    public static class ThingDestroyDetailedPatch
    {
        private static void Postfix(Thing __instance, Player fraggingPlayer, Thing killingThing)
        {
            if (__instance == null || __instance.hasBeenDestroyed <= 0) return;
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null) return;
            if (mgr.Session.IsHost)
            {
                mgr.Registry.Unregister(__instance);
                if (__instance.isBoss > 0 && mgr.Session.IsHostInMatch && !mgr.Session.MatchEnded
                    && __instance.general != null && __instance.general.gameMode != null && __instance.general.gameMode.id == 0)
                {
                    __instance.general.certainVictoryDelay = -999;
                    if (mgr.Session.CurrentMode == MpMode.ArchonCoop || mgr.Session.CurrentMode == MpMode.SeparateCoop)
                    {
                        mgr.SendMatchEndAll(1, "Boss defeated! Victory!");
                        __instance.general.DeclareVictory();
                    }
                    else if (mgr.Session.CurrentMode == MpMode.SeparatePvP)
                    {
                        Player killer = killingThing != null && killingThing.player != null ? killingThing.player : fraggingPlayer;
                        int lastHumanId = ProtocolConstants.HostPlayerId + UnityEngine.Mathf.Clamp(mgr.Session.HumanPlayersCount, 1, ProtocolConstants.MaxHumanPlayers) - 1;
                        int winnerId = (killer != null && killer.id >= ProtocolConstants.HostPlayerId && killer.id <= lastHumanId)
                            ? killer.id
                            : ProtocolConstants.HostPlayerId;
                        string winnerName = mgr.Session.GetPlayerDisplayName(winnerId);
                        if (winnerId == ProtocolConstants.HostPlayerId)
                        {
                            mgr.SendMatchEndWinner(winnerId, winnerName, "Porażka! " + winnerName + " pokonał Bossa!", "Zwycięstwo! Pokonałeś Bossa!");
                            __instance.general.DeclareVictory();
                        }
                        else
                        {
                            mgr.SendMatchEndWinner(winnerId, winnerName, "Porażka! " + winnerName + " pokonał Bossa!", "Zwycięstwo! Pokonałeś Bossa!");
                            MultiplayerManager.RevealAllCirclesLocally(__instance.general);
                            __instance.general.LoseLevel();
                        }
                    }
                }
            }
        }
    }

    [HarmonyPatch(typeof(Circle), "CustomUpdate")]
    public static class CircleCustomUpdatePatch
    {
        private static bool Prefix()
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr != null && mgr.Session.IsClientInMatch) return false;
            return true;
        }
    }

    [HarmonyPatch(typeof(Circle), "Discover")]
    public static class CircleDiscoverPatch
    {
        private static bool Prefix()
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr != null && mgr.Session.IsClient && (mgr.Session.IsInMatch || mgr.Session.ApplyingMatchStart) && !NetSyncGuard.IsActive)
            {
                return false;
            }
            return true;
        }

        private static void Postfix(Circle __instance, int becomesVisible)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr != null && mgr.Session.IsHostInMatch && becomesVisible == 0 && __instance.contentIsCreated > 0)
            {
                __instance.hasEverBeenDiscovered = 1;
            }
        }
    }

    [HarmonyPatch(typeof(DeadThing), "CustomUpdate")]
    public static class DeadThingCustomUpdatePatch
    {
        private static bool Prefix(DeadThing __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsClientInMatch) return true;
            if (__instance == null) return false;

            General dg = GameReflect.GetGeneral(__instance);
            SpriteRenderer sr = __instance.GetComponentInChildren<SpriteRenderer>();
            if (sr != null)
            {
                Color c = sr.color;
                c.a -= Time.deltaTime * 0.5f;
                sr.color = c;
                if (c.a <= 0.02f)
                {
                    if (dg != null) dg.deadThings.Remove(__instance);
                    UnityEngine.Object.Destroy(__instance.gameObject);
                }
            }
            else
            {
                if (dg != null) dg.deadThings.Remove(__instance);
                UnityEngine.Object.Destroy(__instance.gameObject);
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(Arrow), "CustomUpdate")]
    public static class ArrowCustomUpdatePatch
    {
        private static bool Prefix(Arrow __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr != null && mgr.Session.IsClientInMatch)
            {
                // Allow spinning axes & pulsing magic orbs while unpaused
                return __instance != null && __instance.general != null && __instance.general.isPaused == 0;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Arrow), "CustomFixedUpdate")]
    public static class ArrowCustomFixedUpdatePatch
    {
        private static bool Prefix(Arrow __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsClientInMatch) return true;
            if (__instance == null) return false;
            if (__instance.general != null && __instance.general.isPaused != 0) return false;

            // Cosmetic-only flight on Client — NEVER calls HitTargetPoint or deals damage
            if (__instance.targetPos == null || __instance.currentPos == null)
            {
                if (__instance.general != null) __instance.general.arrows.Remove(__instance);
                UnityEngine.Object.Destroy(__instance.gameObject);
                return false;
            }
            int speed = Mathf.Max(150, __instance.realSpeed > 0 ? __instance.realSpeed : 350);
            int dTimeMs = (__instance.general != null && __instance.general.dTime > 0) ? __instance.general.dTime : Mathf.Max(1, Mathf.RoundToInt(Time.deltaTime * 1000f));
            int step = Mathf.Max(20, speed * dTimeMs * 60 / 1000);
            int dist = V2Int.Distance(__instance.currentPos, __instance.targetPos);
            if (dist <= step)
            {
                Circle endCircle = __instance.circle;
                if (__instance.general != null)
                {
                    Circle lookup = __instance.general.CircleWithPoint(__instance.targetPos.x, __instance.targetPos.y, 0);
                    if (lookup != null) endCircle = lookup;
                }
                GameReflect.SetArrowPos(__instance, __instance.targetPos.x, __instance.targetPos.y);
                bool vis = endCircle != null && endCircle.isVisible > 0;
                if (vis && __instance.thingType != null && __instance.general != null)
                {
                    if (__instance.thingType.splashRadius > 0 && __instance.thingType.lineAttackRadius <= 0)
                    {
                        if (__instance.general.generateMap != null)
                        {
                            __instance.general.generateMap.CreateSplashEffect(__instance.targetPos.x, __instance.targetPos.y, __instance.thingType);
                        }
                        if (__instance.general.manageSound != null)
                        {
                            if (__instance.thingType.freezeDuration > 0)
                                __instance.general.manageSound.PlaySoundInWorldRandom(__instance.general.manageSound.magicHitFreeze, __instance.targetPos);
                            else
                                __instance.general.manageSound.PlaySoundInWorldRandom(__instance.general.manageSound.explosionSounds, __instance.targetPos);
                        }
                    }
                    else if (__instance.thingType.arrowSprite != null && __instance.general.generateMap != null && __instance.visual != null)
                    {
                        __instance.general.generateMap.CreateDeadArrow(__instance.currentPos.x, __instance.currentPos.y, __instance.visual.transform.rotation, endCircle, __instance.thingType);
                    }
                }
                if (__instance.droppableParticles != null && endCircle != null)
                {
                    __instance.droppableParticles.Drop(__instance.currentPos, endCircle);
                }
                if (__instance.general != null) __instance.general.arrows.Remove(__instance);
                UnityEngine.Object.Destroy(__instance.gameObject);
                return false;
            }
            int dx = __instance.targetPos.x - __instance.currentPos.x;
            int dy = __instance.targetPos.y - __instance.currentPos.y;
            int nx = __instance.currentPos.x + dx * step / dist;
            int ny = __instance.currentPos.y + dy * step / dist;
            GameReflect.SetArrowPos(__instance, nx, ny);
            if (__instance.general != null)
            {
                Circle curCircle = __instance.general.CircleWithPoint(nx, ny, 0);
                if (curCircle != null)
                {
                    __instance.circle = curCircle;
                    if (__instance.visual != null)
                    {
                        bool shouldShow = curCircle.isVisible > 0;
                        if (__instance.visual.activeSelf != shouldShow) __instance.visual.SetActive(shouldShow);
                    }
                }
            }
            if (__instance.visual != null && (__instance.thingType == null || __instance.thingType.arrowRotateSpeed == -1f))
            {
                float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                __instance.visual.transform.rotation = Quaternion.Euler(0f, 0f, ang);
            }
            return false;
        }
    }

    // ==================== OVERLAY CLICK-THROUGH BLOCKERS ====================

    [HarmonyPatch(typeof(MainMenuButtons), "Update")]
    public static class MainMenuButtonsUpdateBlockerPatch
    {
        private static bool Prefix(MainMenuButtons __instance)
        {
            if (UiInputBlocker.IsLobbyBlocking)
            {
                if (__instance != null)
                {
                    __instance.transform.localScale = Vector3.one;
                }
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(ManageUI), "ClickedOnUI")]
    public static class ManageUiClickedOnUiBlockerPatch
    {
        private static bool Prefix(ref int __result)
        {
            if (UiInputBlocker.IsPointerOverOverlay())
            {
                __result = 1;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(CameraMoves), "Update")]
    public static class CameraMovesUpdateBlockerPatch
    {
        private static bool Prefix()
        {
            if (UiInputBlocker.IsLobbyBlocking) return false;
            return true;
        }
    }

    // Prevent Steamworks InvalidOperationException spam on GOG / non-Steam builds when matches finish
    [HarmonyPatch(typeof(SteamGameContent), "UnlockAchievement")]
    public static class SteamUnlockAchievementGuardPatch
    {
        private static bool Prefix(SteamGameContent __instance)
        {
            if (__instance == null || __instance.general == null || __instance.general.steamEnabled <= 0)
            {
                return false;
            }
            return true;
        }
    }
}
