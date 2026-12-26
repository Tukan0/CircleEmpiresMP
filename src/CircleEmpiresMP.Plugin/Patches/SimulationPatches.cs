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
        private static readonly MethodInfo MiUpdateSprite = AccessTools.Method(typeof(Thing), "UpdateSpriteRendererWithFreezeAndPoison");
        private static readonly MethodInfo MiDoubleClick = AccessTools.Method(typeof(Thing), "DoubleClicksOnThis");
        private static readonly MethodInfo MiMouseOver = AccessTools.Method(typeof(Thing), "MouseOverActions");
        private static readonly MethodInfo MiMouseMove = AccessTools.Method(typeof(Thing), "MouseMovement");
        private static readonly MethodInfo MiTweenVisuals = AccessTools.Method(typeof(Thing), "TweenVisuals");
        private static readonly MethodInfo MiHover = AccessTools.Method(typeof(Thing), "UpdateHoverStatus");
        private static readonly MethodInfo MiUpdateAttackSprite = AccessTools.Method(typeof(Thing), "UpdateSpriteWithAttackAnim", new[] { typeof(int) });

        public static void InvokeClientPresentation(Thing t, bool isPaused)
        {
            t.UpdateVisibilityToCamera();
            if (MiUpdateSprite != null) MiUpdateSprite.Invoke(t, null);
            if (isPaused) return;
            if (MiDoubleClick != null) MiDoubleClick.Invoke(t, null);
            if (MiMouseOver != null) MiMouseOver.Invoke(t, null);
            if (MiMouseMove != null) MiMouseMove.Invoke(t, null);
            if (MiTweenVisuals != null) MiTweenVisuals.Invoke(t, null);
            if (MiHover != null) MiHover.Invoke(t, null);

            // Ensure animation timer multiplier is initialized on Client (vanilla CustomUpdate skips this line!)
            int freeze = t.freezeFactor > 0 ? t.freezeFactor : 1000;
            t.coolDownMultiplier = Mathf.Clamp(freeze, 100, 10000);

            if (t.manualAnimation == "attacking" && t.thingType != null && t.thingType.spritesAttacking != null && t.thingType.spritesAttacking.Count > 0)
            {
                int oldFrame = t.manualAnimationFrame;
                int dTimeMs = (t.general != null && t.general.dTime > 0) ? t.general.dTime : Mathf.RoundToInt(Time.deltaTime * 1000f);
                t.timeBeforeNextFrame -= dTimeMs * t.coolDownMultiplier / 1000;
                if (t.timeBeforeNextFrame <= 0)
                {
                    if (t.manualAnimationFrame + 1 < t.thingType.spritesAttacking.Count)
                    {
                        t.manualAnimationFrame++;
                        if (t.thingType.attackAnimationFrameDurations != null && t.manualAnimationFrame < t.thingType.attackAnimationFrameDurations.Count)
                        {
                            t.timeBeforeNextFrame += Mathf.Max(20, t.thingType.attackAnimationFrameDurations[t.manualAnimationFrame]);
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
                if (MiUpdateAttackSprite != null) MiUpdateAttackSprite.Invoke(t, new object[] { oldFrame });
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
        private static void Postfix(V2Int currentPos, ThingType thingType, Thing targetThing, int offX, int offY, V2Int customTargetPos)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsHostInMatch) return;
            if (thingType == null || currentPos == null) return;
            V2Int start = new V2Int(currentPos.x + offX, currentPos.y + offY);
            V2Int end = customTargetPos ?? (targetThing != null ? targetThing.currentPos : start);
            mgr.HostSync.QueueArrowEvent(thingType, start, end);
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
            if (mgr == null || !mgr.Session.IsClientInMatch) return true;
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
        private static void Postfix(Thing __instance)
        {
            if (__instance == null || __instance.hasBeenDestroyed <= 0) return;
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null) return;
            if (mgr.Session.IsHost)
            {
                mgr.Registry.Unregister(__instance);
                if (__instance.isBoss > 0 && mgr.Session.IsHostInMatch && __instance.general != null && __instance.general.gameMode != null && __instance.general.gameMode.id == 0)
                {
                    if (mgr.Session.CurrentMode == MpMode.ArchonCoop || mgr.Session.CurrentMode == MpMode.SeparateCoop)
                    {
                        mgr.SendMatchEnd(1, "Boss defeated! Victory!");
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
        private static bool Prefix()
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr != null && mgr.Session.IsClientInMatch) return false;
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

            // Cosmetic-only flight on Client — NEVER calls HitTargetPoint or deals damage
            if (__instance.targetPos == null || __instance.currentPos == null)
            {
                if (__instance.general != null) __instance.general.arrows.Remove(__instance);
                UnityEngine.Object.Destroy(__instance.gameObject);
                return false;
            }
            int speed = Mathf.Max(200, __instance.realSpeed > 0 ? __instance.realSpeed : 350);
            int step = Mathf.Max(40, Mathf.RoundToInt(speed * Time.deltaTime * 60f));
            int dist = V2Int.Distance(__instance.currentPos, __instance.targetPos);
            if (dist <= step)
            {
                if (__instance.thingType != null && __instance.thingType.splashRadius > 0 && __instance.circle != null && __instance.circle.isVisible > 0 && __instance.general != null && __instance.general.generateMap != null)
                {
                    __instance.general.generateMap.CreateSplashEffect(__instance.targetPos.x, __instance.targetPos.y, __instance.thingType);
                }
                if (__instance.general != null) __instance.general.arrows.Remove(__instance);
                UnityEngine.Object.Destroy(__instance.gameObject);
                return false;
            }
            int nx = __instance.currentPos.x + (__instance.targetPos.x - __instance.currentPos.x) * step / dist;
            int ny = __instance.currentPos.y + (__instance.targetPos.y - __instance.currentPos.y) * step / dist;
            GameReflect.SetArrowPos(__instance, new V2Int(nx, ny));
            if (__instance.visual != null)
            {
                float ang = Mathf.Atan2(__instance.targetPos.y - __instance.currentPos.y, __instance.targetPos.x - __instance.currentPos.x) * Mathf.Rad2Deg;
                __instance.visual.transform.rotation = Quaternion.Euler(0f, 0f, ang);
            }
            return false;
        }
    }
}
