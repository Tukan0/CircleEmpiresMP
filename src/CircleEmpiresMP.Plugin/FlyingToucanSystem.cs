using System;
using System.Collections.Generic;
using CircleEmpiresMP.Protocol;
using HarmonyLib;
using UnityEngine;

namespace CircleEmpiresMP.Plugin
{
    public static class FlyingToucanSystem
    {
        internal static bool SuppressCircleCapture;

        public static bool IsFlyingToucan(Thing t)
        {
            return t != null && CustomContent.IsToucanUnit(t.thingType);
        }

        public static bool IsOverAnyCircle(General g, V2Int pos)
        {
            return g != null && pos != null && g.CircleWithPoint(pos.x, pos.y, 0) != null;
        }

        public static int GetAerialVisionRadius(General g, Thing bird)
        {
            if (g == null || bird == null || bird.thingType == null) return 0;
            int circleRadius = g.circleSizeInNodes / 2;
            if (bird.thingType.id == CustomContent.ThingIdRoyalToucan)
            {
                return circleRadius + Mathf.RoundToInt(circleRadius * 1.45f);
            }
            return circleRadius + Mathf.RoundToInt(circleRadius * 0.85f);
        }

        public static bool CanAttackerHitTarget(General g, Thing attacker, Thing target)
        {
            if (!IsFlyingToucan(target)) return true;
            if (g == null || attacker == null || attacker.thingType == null) return false;

            // Rule 1: Ground melee units cannot reach airborne Toucan anywhere
            if (attacker.thingType.isBuilding <= 0 && attacker.thingType.range <= g.meleeRange)
            {
                return false;
            }

            // Rule 2: Towers/Buildings ignore airborne Toucan outside circles, shoot over circles
            if (attacker.thingType.isBuilding > 0)
            {
                return attacker.thingType.range > g.meleeRange && IsOverAnyCircle(g, target.currentPos);
            }

            // Rule 3: Ranged non-building units (archers, wizards, etc.) can shoot anywhere in range
            return attacker.thingType.range > g.meleeRange;
        }

        public static bool IsCircleRevealedByPlayerBirds(General g, Player viewer, Circle c, MpMode mode, int humanCount, bool isMp)
        {
            if (g == null || viewer == null || c == null || c.currentPos == null || g.allThings == null) return false;

            for (int i = 0; i < g.allThings.Count; i++)
            {
                Thing t = g.allThings[i];
                if (t == null || t.hasBeenDestroyed > 0 || t.player == null || t.currentPos == null || !IsFlyingToucan(t)) continue;

                bool friendlyBird = t.player == viewer;
                if (!friendlyBird && isMp && mode == MpMode.SeparateCoop)
                {
                    friendlyBird = AllianceRules.ArePlayersAllied(mode, viewer.id, t.player.id, humanCount);
                }
                if (!friendlyBird) continue;

                int visRadius = GetAerialVisionRadius(g, t);
                if (V2Int.Distance(t.currentPos, c.currentPos) <= visRadius)
                {
                    return true;
                }
            }
            return false;
        }

        public static bool IsEnemyBirdVisibleToViewer(General g, Thing bird, Func<int, bool> isCircleVisible)
        {
            if (g == null || bird == null || bird.currentPos == null || !IsFlyingToucan(bird) || g.circles == null || isCircleVisible == null)
            {
                return false;
            }

            int detectRadius = (g.circleSizeInNodes / 2) + g.circleSizeInNodes;
            for (int i = 0; i < g.circles.Count; i++)
            {
                if (!isCircleVisible(i)) continue;
                Circle c = g.circles[i];
                if (c != null && c.currentPos != null && V2Int.Distance(bird.currentPos, c.currentPos) <= detectRadius)
                {
                    return true;
                }
            }
            return false;
        }

        public static void ClampToMapBounds(General g, ref int x, ref int y)
        {
            if (g == null || g.circles == null || g.circles.Count == 0) return;
            int minX = int.MaxValue, maxX = int.MinValue;
            int minY = int.MaxValue, maxY = int.MinValue;
            for (int i = 0; i < g.circles.Count; i++)
            {
                Circle c = g.circles[i];
                if (c == null || c.currentPos == null) continue;
                if (c.currentPos.x < minX) minX = c.currentPos.x;
                if (c.currentPos.x > maxX) maxX = c.currentPos.x;
                if (c.currentPos.y < minY) minY = c.currentPos.y;
                if (c.currentPos.y > maxY) maxY = c.currentPos.y;
            }
            if (minX > maxX) return;
            int margin = g.circleSizeInNodes;
            x = Mathf.Clamp(x, minX - margin, maxX + margin);
            y = Mathf.Clamp(y, minY - margin, maxY + margin);
        }

        public static void UpdateAllAirborneVisuals(General g)
        {
            if (g == null || g.allThings == null) return;
            for (int i = 0; i < g.allThings.Count; i++)
            {
                Thing t = g.allThings[i];
                if (t != null && t.hasBeenDestroyed == 0 && IsFlyingToucan(t))
                {
                    UpdateAirborneVisual(t);
                }
            }
        }

        public static void UpdateAirborneVisual(Thing t)
        {
            if (t == null || t.hasBeenDestroyed > 0 || !IsFlyingToucan(t)) return;
            if (t.spriteRenderer == null || t.thingType == null) return;

            // Disable vanilla Animator so its Idle clip never resets visual.transform.localPosition back to the ground!
            if (t.animator != null && t.animator.enabled)
            {
                t.animator.enabled = false;
            }

            bool moving = t.hspeed != 0 || t.vspeed != 0 || (t.movementList != null && t.movementList.Count > 0);
            if (!moving && MultiplayerManager.Instance != null && t.permaId > 0)
            {
                moving = MultiplayerManager.Instance.Registry.Interps.ContainsKey((uint)t.permaId);
            }

            // Continuous 4-frame wing-flap cycle (faster when flying, gentle flap while hovering)
            if (t.thingType.spritesMoving != null && t.thingType.spritesMoving.Count >= 4)
            {
                float period = moving ? 0.085f : 0.115f;
                int frame = Mathf.FloorToInt((Time.time + t.permaId * 0.17f) / period) % 4;
                if (frame < 0) frame += 4;
                Sprite desired = t.thingType.spritesMoving[frame];
                if (desired != null && t.spriteRenderer.sprite != desired)
                {
                    t.spriteRenderer.sprite = desired;
                }
            }

            // Anchor shadow & selection ring to the prefab's exact ground Y, then elevate the bird strictly ABOVE it
            float groundY = (t.selectionCircle != null) ? t.selectionCircle.transform.localPosition.y : 0f;
            float baseAlt = t.thingType.id == CustomContent.ThingIdRoyalToucan ? 1.25f : 1.05f;
            float bob = Mathf.Sin(Time.time * 7.5f + t.permaId * 0.7f) * 0.14f;
            if (t.visual != null)
            {
                t.visual.transform.localPosition = new Vector3(0f, groundY + baseAlt + bob, 0f);
            }
            if (t.spriteRenderer.sortingOrder < 5000)
            {
                t.spriteRenderer.sortingOrder = 5000 + (t.permaId % 200);
            }

            // Float HP/XP bars cleanly above the flying bird
            if (t.healthBarGroup != null)
            {
                Vector3 hpPos = t.healthBarGroup.transform.localPosition;
                t.healthBarGroup.transform.localPosition = new Vector3(hpPos.x, groundY + baseAlt + bob + 0.65f, hpPos.z);
            }
            if (t.xpBarGroup != null)
            {
                Vector3 xpPos = t.xpBarGroup.transform.localPosition;
                t.xpBarGroup.transform.localPosition = new Vector3(xpPos.x, groundY + baseAlt + bob + 0.50f, xpPos.z);
            }

            // Keep small ground shadow centered inside the white ground selection ring
            if (t.shadow != null)
            {
                bool overLand = t.general != null && IsOverAnyCircle(t.general, t.currentPos);
                t.shadow.SetActive(overLand);
                if (overLand)
                {
                    t.shadow.transform.localPosition = new Vector3(0f, groundY, 0f);
                    t.shadow.transform.localScale = new Vector3(0.70f, 0.55f, 1f);
                }
            }
        }

        public static void UpdateLocalAerialVision(General g)
        {
            if (g == null || g.circles == null || g.allThings == null || g.locallyControlledPlayer == null) return;
            MultiplayerManager mgr = MultiplayerManager.Instance;
            bool isMp = mgr != null && mgr.Session != null && mgr.Session.IsMultiplayerMatch;
            if (isMp && mgr.Session.IsClientInMatch)
            {
                // Client fog is authoritative from Host snapshots
                return;
            }

            Player viewer = g.locallyControlledPlayer;
            MpMode mode = isMp ? mgr.Session.CurrentMode : MpMode.ArchonCoop;
            int humans = isMp ? mgr.Session.HumanPlayersCount : 1;

            for (int i = 0; i < g.circles.Count; i++)
            {
                Circle c = g.circles[i];
                if (c == null) continue;
                if (IsCircleRevealedByPlayerBirds(g, viewer, c, mode, humans, isMp))
                {
                    if (c.isVisible == 0)
                    {
                        c.Discover(1);
                    }
                    else
                    {
                        c.reUnDiscoverTimer = g.timeBeforeCircleUnDiscoversItself;
                    }
                }
            }

            // Ensure enemy flying Toucans hovering outside visible circle borders are shown
            for (int i = 0; i < g.allThings.Count; i++)
            {
                Thing t = g.allThings[i];
                if (t == null || t.hasBeenDestroyed > 0 || !IsFlyingToucan(t)) continue;
                bool show = t.player == viewer || (isMp && mgr.Session.IsLocalSpectator);
                if (!show)
                {
                    show = IsEnemyBirdVisibleToViewer(g, t, idx => idx >= 0 && idx < g.circles.Count && g.circles[idx] != null && g.circles[idx].isVisible > 0);
                }
                if (show) t.ShowVisual();
                else t.HideVisual();
            }
        }

        internal static bool HasNonFlyingPresence(Circle c, Player p)
        {
            if (c == null || p == null || c.things == null) return false;
            for (int i = 0; i < c.things.Count; i++)
            {
                Thing t = c.things[i];
                if (t != null && t.hasBeenDestroyed == 0 && t.player == p && !IsFlyingToucan(t) && t.thingType != null && t.thingType.aiValue > 0)
                {
                    return true;
                }
            }
            return false;
        }

        internal static bool HasFlyingToucan(Circle c, Player p)
        {
            if (c == null || p == null || c.things == null) return false;
            for (int i = 0; i < c.things.Count; i++)
            {
                Thing t = c.things[i];
                if (t != null && t.hasBeenDestroyed == 0 && t.player == p && IsFlyingToucan(t))
                {
                    return true;
                }
            }
            return false;
        }

        internal static void ReattachToNearestCircle(Thing bird, Circle preferred)
        {
            General g = bird.general;
            if (g == null) return;
            Circle target = preferred ?? g.CircleWithPoint(bird.currentPos.x, bird.currentPos.y, 0) ?? g.ClosestCircleToPoint(bird.currentPos.x, bird.currentPos.y);
            if (target == null || target == bird.circle) return;

            bool prev = SuppressCircleCapture;
            SuppressCircleCapture = true;
            try
            {
                if (bird.circle != null) bird.circle.RemoveThing(bird);
                bird.circle = target;
                if (!target.things.Contains(bird))
                {
                    target.AddThing(bird);
                }
                bird.RefreshShadowAndSpriteFromTerrainType();
            }
            finally
            {
                SuppressCircleCapture = prev;
            }
        }

        internal static void StepFreeFlight(Thing t)
        {
            General g = t.general;
            if (g == null) return;

            if (t.speedingUpMultiplier < 1000)
            {
                t.speedingUpMultiplier = Mathf.Min(1000, t.speedingUpMultiplier + Mathf.Max(1, g.dTime * 5 * t.thingType.speedUpFactor / 1000));
            }
            int stepLen = t.realSpeed * g.dTime * 60 / 1000 * t.speedingUpMultiplier / 1000;
            if (stepLen < 1) stepLen = 1;

            if (t.movementList != null && t.movementList.Count > 0)
            {
                V2Int dest = t.movementList[0];
                int dist = V2Int.Distance(t.currentPos, dest);
                if (dist > stepLen * 1.35f)
                {
                    V2Int diff = V2Int.AMinusB(dest, t.currentPos);
                    int mag = Mathf.Max(1, diff.magnitude);
                    t.hspeed = stepLen * diff.x / mag;
                    t.vspeed = stepLen * diff.y / mag;
                    if (t.spriteRenderer != null)
                    {
                        if (t.hspeed > 0) t.spriteRenderer.flipX = false;
                        else if (t.hspeed < 0) t.spriteRenderer.flipX = true;
                    }
                }
                else
                {
                    t.movementList.RemoveAt(0);
                    t.hspeed = 0;
                    t.vspeed = 0;
                    t.ignoreTargetSeekingUntilStop = 0;
                }
            }
            else
            {
                t.hspeed = 0;
                t.vspeed = 0;
                t.speedingUpMultiplier = Mathf.Max(0, t.speedingUpMultiplier - Mathf.Max(1, g.dTime * 5));
            }

            if (t.transportedBy == null && t.stunDuration <= 0 && (t.hspeed != 0 || t.vspeed != 0))
            {
                int nx = t.currentPos.x + t.hspeed;
                int ny = t.currentPos.y + t.vspeed;
                ClampToMapBounds(g, ref nx, ref ny);
                t.currentPos = new V2Int(nx, ny);
                t.UpdateVisibilityToCamera();
                if (t.visibleToCamera > 0) t.UpdateTransformPosition();
                ReattachToNearestCircle(t, null);
                if (t.player == g.locallyControlledPlayer)
                {
                    UpdateLocalAerialVision(g);
                }
            }
        }
    }

    [HarmonyPatch(typeof(Thing), "UpdateAnimationWithSpeeds")]
    internal static class ThingUpdateAnimationFlyingPatch
    {
        private static void Postfix(Thing __instance)
        {
            if (FlyingToucanSystem.IsFlyingToucan(__instance))
            {
                FlyingToucanSystem.UpdateAirborneVisual(__instance);
            }
        }
    }

    [HarmonyPatch(typeof(Thing), "CanMoveToPoint")]
    internal static class ThingCanMoveToPointFlyingPatch
    {
        private static bool Prefix(Thing __instance, int xx, int yy, ref int __result)
        {
            if (!FlyingToucanSystem.IsFlyingToucan(__instance)) return true;
            __result = 1;
            return false;
        }
    }

    [HarmonyPatch(typeof(Thing), "ApplyMouseMovementOrder")]
    internal static class ThingApplyMouseMovementOrderFlyingPatch
    {
        private static bool Prefix(Thing __instance, int xx, int yy)
        {
            if (!FlyingToucanSystem.IsFlyingToucan(__instance)) return true;
            General g = __instance.general;
            FlyingToucanSystem.ClampToMapBounds(g, ref xx, ref yy);
            __instance.StopAllMovements();
            __instance.ResetTargetThing();
            __instance.ignoreTargetSeekingUntilStop = 1;
            __instance.attackMoveDestination = null;
            __instance.movementList.Add(new V2Int(xx, yy));
            return false;
        }
    }

    [HarmonyPatch(typeof(Thing), "MoveThePositions")]
    internal static class ThingMoveThePositionsFlyingPatch
    {
        private static bool Prefix(Thing __instance)
        {
            if (!FlyingToucanSystem.IsFlyingToucan(__instance)) return true;
            FlyingToucanSystem.StepFreeFlight(__instance);
            return false;
        }
    }

    [HarmonyPatch(typeof(Thing), "RefreshCircle")]
    internal static class ThingRefreshCircleFlyingPatch
    {
        private static bool Prefix(Thing __instance, Circle specificCircle)
        {
            if (!FlyingToucanSystem.IsFlyingToucan(__instance)) return true;
            FlyingToucanSystem.ReattachToNearestCircle(__instance, specificCircle);
            return false;
        }
    }

    [HarmonyPatch(typeof(Circle), "RefreshOwnerAndTheAIValue")]
    internal static class CircleRefreshOwnerFlyingGuardPatch
    {
        private static bool Prefix(Circle __instance, Player towner)
        {
            if (FlyingToucanSystem.SuppressCircleCapture) return false;
            if (__instance == null || towner == null || __instance.general == null) return true;
            if (__instance.general.levelDuration >= 500 && towner != __instance.owner)
            {
                if (FlyingToucanSystem.HasFlyingToucan(__instance, towner) && !FlyingToucanSystem.HasNonFlyingPresence(__instance, towner))
                {
                    return false;
                }
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Thing), "ThingCanTargetOtherThing")]
    internal static class ThingCanTargetOtherThingFlyingPatch
    {
        private static void Postfix(Thing myThing, Thing otherThing, ref int __result)
        {
            if (__result > 0 && myThing != null && otherThing != null)
            {
                if (!FlyingToucanSystem.CanAttackerHitTarget(myThing.general, myThing, otherThing))
                {
                    __result = 0;
                }
            }
        }
    }

    [HarmonyPatch(typeof(Thing), "ApplyRightClickingAction")]
    internal static class ThingApplyRightClickingActionFlyingPatch
    {
        private static bool Prefix(Thing __instance, Thing tthing)
        {
            if (tthing != null && FlyingToucanSystem.IsFlyingToucan(tthing))
            {
                if (!FlyingToucanSystem.CanAttackerHitTarget(__instance.general, __instance, tthing))
                {
                    return false;
                }
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Thing), "SeekFightTargetInCircle")]
    internal static class ThingSeekFightTargetInCircleFlyingPatch
    {
        private static void Postfix(Thing __instance, Circle tcircle, ref Thing __result)
        {
            if (__result == null || !FlyingToucanSystem.IsFlyingToucan(__result)) return;
            if (FlyingToucanSystem.CanAttackerHitTarget(__instance.general, __instance, __result)) return;

            // Find closest valid non-bird target in this circle instead of stalling on an unhittable bird
            __result = null;
            if (tcircle == null || __instance == null || __instance.player == null) return;
            if (tcircle.circlePlayerLists == null || __instance.player.id >= tcircle.circlePlayerLists.Count) return;
            List<Thing> fightables = tcircle.circlePlayerLists[__instance.player.id].fightableThings;
            int bestDist = int.MaxValue;
            for (int i = 0; i < fightables.Count; i++)
            {
                Thing cand = fightables[i];
                if (cand == null || cand.hasBeenDestroyed > 0 || cand.player == __instance.player) continue;
                if (cand.thingType == null || cand.thingType.isDummy > 0 || cand.sleepingUntil >= __instance.general.levelDuration) continue;
                if (!FlyingToucanSystem.CanAttackerHitTarget(__instance.general, __instance, cand)) continue;
                int d = V2Int.Distance(__instance.currentPos, cand.currentPos);
                if (d < bestDist)
                {
                    bestDist = d;
                    __result = cand;
                }
            }
        }
    }

    [HarmonyPatch(typeof(Thing), "TargetIsCloseEnough")]
    internal static class ThingTargetIsCloseEnoughFlyingPatch
    {
        private static bool Prefix(Thing __instance, ref int __result)
        {
            Thing target = __instance != null ? __instance.targetThing : null;
            if (target == null || !FlyingToucanSystem.IsFlyingToucan(target)) return true;

            General g = __instance.general;
            if (!FlyingToucanSystem.CanAttackerHitTarget(g, __instance, target))
            {
                __result = 0;
                return false;
            }
            if (__instance.thingType != null && __instance.thingType.isBuilding <= 0 && __instance.thingType.range > g.meleeRange)
            {
                int dist = V2Int.Distance(__instance.currentPos, target.currentPos);
                __result = dist <= __instance.thingType.range ? 1 : 0;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Thing), "FightAtTarget")]
    internal static class ThingFightAtTargetFlyingPatch
    {
        private static bool Prefix(Thing __instance)
        {
            Thing target = __instance != null ? __instance.targetThing : null;
            if (target != null && FlyingToucanSystem.IsFlyingToucan(target))
            {
                if (!FlyingToucanSystem.CanAttackerHitTarget(__instance.general, __instance, target))
                {
                    __instance.ResetTargetThing();
                    return false;
                }
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Thing), "MoveToThing")]
    internal static class ThingMoveToThingFlyingPatch
    {
        private static bool Prefix(Thing __instance, Thing tthing)
        {
            if (tthing == null || !FlyingToucanSystem.IsFlyingToucan(tthing)) return true;
            General g = __instance.general;
            if (FlyingToucanSystem.IsOverAnyCircle(g, tthing.currentPos)) return true;

            if (!FlyingToucanSystem.CanAttackerHitTarget(g, __instance, tthing))
            {
                __instance.ResetTargetThing();
                return false;
            }

            // Ranged attacker: move to the closest rim point inside our circle facing the hovering Toucan
            Circle c = __instance.circle;
            if (c != null && c.currentPos != null && tthing.currentPos != null)
            {
                V2Int dir = V2Int.AMinusB(tthing.currentPos, c.currentPos);
                int mag = Mathf.Max(1, dir.magnitude);
                int rimR = Mathf.Max(200, (g.circleSizeInNodes / 2) - 450);
                int rx = c.currentPos.x + dir.x * rimR / mag;
                int ry = c.currentPos.y + dir.y * rimR / mag;
                if (__instance.CanMoveToPoint(rx, ry, 0) == 1)
                {
                    __instance.MoveToPoint(rx, ry, c, c.AreaWithPoint(rx, ry, 1));
                }
            }
            return false;
        }
    }

    [HarmonyPatch(typeof(Thing), "TakeDamage")]
    internal static class ThingTakeDamageFlyingPatch
    {
        private static bool Prefix(Thing __instance, Thing dealingThing)
        {
            if (FlyingToucanSystem.IsFlyingToucan(__instance) && dealingThing != null)
            {
                if (!FlyingToucanSystem.CanAttackerHitTarget(__instance.general, dealingThing, __instance))
                {
                    return false;
                }
            }
            return true;
        }
    }
}
