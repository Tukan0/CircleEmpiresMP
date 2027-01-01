using CircleEmpiresMP.Protocol;
using HarmonyLib;

namespace CircleEmpiresMP.Plugin.Patches
{
    [HarmonyPatch(typeof(General), "CreatePlayers")]
    public static class GeneralCreatePlayersPatch
    {
        private static void Postfix(General __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || mgr.Session.Role == MpRole.None || !mgr.Session.ApplyingMatchStart) return;

            SessionState s = mgr.Session;
            int hostId = ProtocolConstants.HostPlayerId;
            int humanCount = s.CurrentMode == MpMode.ArchonCoop ? 1 : UnityEngine.Mathf.Clamp(s.HumanPlayersCount, 1, ProtocolConstants.MaxHumanPlayers);
            int lastHumanId = hostId + humanCount - 1;

            if (s.CurrentMode == MpMode.ArchonCoop)
            {
                if (hostId < __instance.players.Count)
                {
                    Player p4 = __instance.players[hostId];
                    p4.isHumanPlayer = 1;
                    p4.canDiscover = 1;
                    p4.isVisible = 1;
                    if (p4.playerType != null) p4.playerType.name = s.GetArchonJoinedNames();
                    __instance.locallyControlledPlayer = p4;
                }
                for (int i = hostId + 1; i < __instance.players.Count; i++)
                {
                    __instance.players[i].isHumanPlayer = 0;
                    __instance.players[i].canDiscover = 1;
                    __instance.players[i].isVisible = 0;
                }
            }
            else
            {
                for (int i = hostId; i < __instance.players.Count; i++)
                {
                    Player p = __instance.players[i];
                    if (p == null) continue;
                    bool isHuman = i <= lastHumanId;
                    p.isHumanPlayer = isHuman ? 1 : 0;
                    p.canDiscover = 1;
                    p.isVisible = (i == s.LocalPlayerId) ? 1 : 0;
                    if (isHuman && p.playerType != null)
                    {
                        p.playerType.name = s.GetPlayerDisplayName(i);
                    }
                }
                int localId = s.LocalPlayerId;
                if (localId >= 0 && localId < __instance.players.Count)
                {
                    __instance.locallyControlledPlayer = __instance.players[localId];
                }
            }

            // Apply synced player races without touching passive factions 0..3
            if (s.MatchPlayerRaceIds != null)
            {
                for (int i = hostId; i < __instance.players.Count && i < s.MatchPlayerRaceIds.Length; i++)
                {
                    int rid = s.MatchPlayerRaceIds[i];
                    Race resolved = CustomContent.FindRaceByIdOrTukan(__instance.manageContent, rid);
                    if (resolved != null && rid > 0)
                    {
                        __instance.players[i].race = resolved;
                    }
                }
            }

            if (__instance.locallyControlledPlayer != null && __instance.locallyControlledPlayer.race != null)
            {
                __instance.selectedRace = __instance.locallyControlledPlayer.race;
            }
        }
    }

    [HarmonyPatch(typeof(General), "AssignRandomRacesToActiveAIPlayers")]
    public static class AssignRandomRacesPatch
    {
        private static void Postfix(General __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.ApplyingMatchStart) return;
            SessionState s = mgr.Session;

            // Ensure human players ALWAYS keep their exact chosen races before startResourceBonuses & GenerationProcess run!
            if (s.MatchPlayerRaceIds != null)
            {
                for (int i = ProtocolConstants.HostPlayerId; i < __instance.players.Count && i < s.MatchPlayerRaceIds.Length; i++)
                {
                    Player p = __instance.players[i];
                    if (p != null && p.isHumanPlayer > 0)
                    {
                        int rid = s.MatchPlayerRaceIds[i];
                        Race resolved = CustomContent.FindRaceByIdOrTukan(__instance.manageContent, rid);
                        if (resolved != null && rid > 0)
                        {
                            p.race = resolved;
                        }
                    }
                }
            }
            if (__instance.locallyControlledPlayer != null && __instance.locallyControlledPlayer.race != null)
            {
                __instance.selectedRace = __instance.locallyControlledPlayer.race;
            }
        }
    }

    [HarmonyPatch(typeof(CircleBadge), "RefreshInfo")]
    public static class CircleBadgeRefreshInfoPatch
    {
        private static bool Prefix(CircleBadge __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch) return true;
            if (__instance == null || __instance.circle == null || __instance.circle.owner == null) return true;

            int oid = __instance.circle.owner.id;
            SessionState s = mgr.Session;
            int lastHumanId = ProtocolConstants.HostPlayerId + (s.CurrentMode == MpMode.ArchonCoop ? 0 : (UnityEngine.Mathf.Clamp(s.HumanPlayersCount, 1, ProtocolConstants.MaxHumanPlayers) - 1));
            string label = __instance.circle.owner.playerType != null ? __instance.circle.owner.playerType.name : ("P" + oid);
            if (s.CurrentMode == MpMode.ArchonCoop)
            {
                if (oid == ProtocolConstants.HostPlayerId) label = s.GetArchonJoinedNames();
            }
            else if (oid >= ProtocolConstants.HostPlayerId && oid <= lastHumanId)
            {
                label = s.GetPlayerDisplayName(oid);
                if (s.CurrentMode == MpMode.SeparateCoop && oid != s.LocalPlayerId)
                {
                    label += " (Sojusz)";
                }
            }
            __instance.title.text = label;

            General g = GameReflect.GetGeneral(__instance);
            if (g != null && g.localizationManager != null)
            {
                if (__instance.circle.ownerCombinedAIValue != 0)
                {
                    __instance.text.text = g.localizationManager.dictionary["other_strength"] + ": " + UnityEngine.Mathf.Ceil(__instance.circle.ownerCombinedAIValue);
                }
                else
                {
                    __instance.text.text = g.localizationManager.dictionary["other_not_guarded"];
                }
            }
            __instance.image.sprite = __instance.circle.owner.icon;
            if (oid == 6)
            {
                // Vanilla playerColorsText[6] is gray #ACACAC; override to bright readable purple for P6
                __instance.title.color = new UnityEngine.Color(0.82f, 0.50f, 1f);
            }
            else if (g != null && g.manageUI != null && oid >= 0 && oid < g.manageUI.playerColorsText.Count)
            {
                __instance.title.color = g.manageUI.playerColorsText[oid];
            }
            return false;
        }
    }

    // ==================== ALLIANCE & HOSTILITY PATCHES ====================

    [HarmonyPatch(typeof(Thing), "CanBeFoughtByPlayer")]
    public static class ThingCanBeFoughtByPlayerPatch
    {
        private static bool Prefix(Thing __instance, Player tplayer, ref int __result)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch) return true;
            if (__instance.player == null || tplayer == null) return true;
            if (AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, __instance.player.id, tplayer.id, mgr.Session.HumanPlayersCount))
            {
                __result = 0;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Thing), "IsHostileForPlayer")]
    public static class ThingIsHostileForPlayerPatch
    {
        private static bool Prefix(Thing __instance, Player tplayer, ref int __result)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch) return true;
            if (__instance.player == null || tplayer == null) return true;
            if (AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, __instance.player.id, tplayer.id, mgr.Session.HumanPlayersCount))
            {
                __result = 0;
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Thing), "TakeDamage")]
    public static class ThingTakeDamagePatch
    {
        private static bool Prefix(Thing __instance, Thing dealingThing)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch) return true;
            if (mgr.Session.IsClientInMatch) return false;
            if (mgr.Session.CurrentMode == MpMode.SeparateCoop && dealingThing != null && dealingThing.player != null && __instance.player != null)
            {
                if (AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, dealingThing.player.id, __instance.player.id, mgr.Session.HumanPlayersCount))
                {
                    return false;
                }
            }
            return true;
        }

        private static void Postfix(Thing __instance, Thing dealingThing)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsHostInMatch) return;
            if (__instance == null || __instance.hasBeenDestroyed > 0 || dealingThing == null || dealingThing.hasBeenDestroyed > 0) return;
            if (__instance.player == null || __instance.player.isHumanPlayer <= 0) return;
            if (dealingThing.CanBeFoughtByPlayer(__instance.player) <= 0) return;

            General g = __instance.general;
            if (g == null) return;

            // Direct victim auto-retaliation (vanilla TakeDamage skipped human melee units!)
            bool victimIdle = __instance.hspeed == 0 && __instance.vspeed == 0 && (__instance.movementList == null || __instance.movementList.Count == 0);
            if (__instance.thingType != null && __instance.thingType.canAttack > 0
                && (__instance.thingType.isWorker == 0 || __instance.thingType.isHalfTimeWorker > 0)
                && __instance.targetThing == null
                && __instance.sleepingUntil < g.levelDuration
                && (victimIdle || __instance.ignoreTargetSeekingUntilStop == 0))
            {
                __instance.ignoreTargetSeekingUntilStop = 0;
                __instance.targetThing = dealingThing;
            }

            // Nearby idle friendly melee/ranged units defend attacked ally within 2200 units
            if (__instance.circle != null && __instance.circle.things != null && __instance.currentPos != null)
            {
                for (int i = 0; i < __instance.circle.things.Count; i++)
                {
                    Thing ally = __instance.circle.things[i];
                    if (ally == null || ally == __instance || ally.hasBeenDestroyed > 0 || ally.player != __instance.player) continue;
                    if (ally.targetThing != null || ally.thingType == null || ally.thingType.canAttack <= 0) continue;
                    if (ally.thingType.isWorker > 0 && ally.thingType.isHalfTimeWorker <= 0) continue;
                    if (ally.sleepingUntil >= g.levelDuration) continue;
                    bool allyIdle = ally.hspeed == 0 && ally.vspeed == 0 && (ally.movementList == null || ally.movementList.Count == 0);
                    if (!allyIdle) continue;
                    if (ally.currentPos != null && V2Int.Distance(ally.currentPos, __instance.currentPos) <= 2200)
                    {
                        ally.ignoreTargetSeekingUntilStop = 0;
                        ally.targetThing = dealingThing;
                    }
                }
            }
        }
    }

    [HarmonyPatch(typeof(Thing), "ApplyPoison")]
    public static class ThingApplyPoisonPatch
    {
        private static bool Prefix(Thing __instance, Thing dealingThing)
        {
            if (NetSyncGuard.IsActive) return true;
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch || mgr.Session.CurrentMode != MpMode.SeparateCoop) return true;
            if (dealingThing != null && dealingThing.player != null && __instance.player != null
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, dealingThing.player.id, __instance.player.id, mgr.Session.HumanPlayersCount))
                return false;
            return true;
        }
    }

    [HarmonyPatch(typeof(Thing), "ApplyBurn")]
    public static class ThingApplyBurnPatch
    {
        private static bool Prefix(Thing __instance, Thing dealingThing)
        {
            if (NetSyncGuard.IsActive) return true;
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch || mgr.Session.CurrentMode != MpMode.SeparateCoop) return true;
            if (dealingThing != null && dealingThing.player != null && __instance.player != null
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, dealingThing.player.id, __instance.player.id, mgr.Session.HumanPlayersCount))
                return false;
            return true;
        }
    }

    [HarmonyPatch(typeof(Thing), "ApplyFreeze")]
    public static class ThingApplyFreezePatch
    {
        private static bool Prefix(Thing __instance, Thing dealingThing)
        {
            if (NetSyncGuard.IsActive) return true;
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch || mgr.Session.CurrentMode != MpMode.SeparateCoop) return true;
            if (dealingThing != null && dealingThing.player != null && __instance.player != null
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, dealingThing.player.id, __instance.player.id, mgr.Session.HumanPlayersCount))
                return false;
            return true;
        }
    }

    [HarmonyPatch(typeof(Thing), "ApplyStun")]
    public static class ThingApplyStunPatch
    {
        private static bool Prefix(Thing __instance, Thing dealingThing)
        {
            if (NetSyncGuard.IsActive) return true;
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch || mgr.Session.CurrentMode != MpMode.SeparateCoop) return true;
            if (dealingThing != null && dealingThing.player != null && __instance.player != null
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, dealingThing.player.id, __instance.player.id, mgr.Session.HumanPlayersCount))
                return false;
            return true;
        }
    }

    [HarmonyPatch(typeof(Thing), "SeekFightTargetInCircle")]
    public static class ThingSeekFightTargetInCirclePatch
    {
        private static void Postfix(Thing __instance, ref Thing __result)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch || mgr.Session.CurrentMode != MpMode.SeparateCoop) return;
            if (__result != null && __result.player != null && __instance.player != null
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, __result.player.id, __instance.player.id, mgr.Session.HumanPlayersCount))
            {
                __result = null;
            }
        }
    }

    [HarmonyPatch(typeof(Thing), "SeekStealTarget")]
    public static class ThingSeekStealTargetPatch
    {
        private static void Postfix(Thing __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch || mgr.Session.CurrentMode != MpMode.SeparateCoop) return;
            if (__instance.targetThing != null && __instance.targetThing.player != null && __instance.player != null
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, __instance.targetThing.player.id, __instance.player.id, mgr.Session.HumanPlayersCount))
            {
                __instance.ResetTargetThing();
            }
        }
    }

    [HarmonyPatch(typeof(Thing), "SeekNecromancyTarget")]
    public static class ThingSeekNecromancyTargetPatch
    {
        private static void Postfix(Thing __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch || mgr.Session.CurrentMode != MpMode.SeparateCoop) return;
            if (__instance.targetThing != null && __instance.targetThing.player != null && __instance.player != null
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, __instance.targetThing.player.id, __instance.player.id, mgr.Session.HumanPlayersCount))
            {
                __instance.ResetTargetThing();
            }
        }
    }

    [HarmonyPatch(typeof(Thing), "MoveThePositions")]
    public static class ThingMoveThePositionsWallGuardPatch
    {
        private struct WallSwapState
        {
            public Thing Wall;
            public Player OrigOwner;
        }

        private static void Prefix(Thing __instance, out WallSwapState __state)
        {
            __state = default(WallSwapState);
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsHostInMatch || mgr.Session.CurrentMode != MpMode.SeparateCoop) return;
            if (__instance == null || __instance.player == null || __instance.circle == null || __instance.movementList == null || __instance.movementList.Count == 0) return;

            Circle moveCircle = __instance.general != null ? __instance.general.CircleWithPoint(__instance.movementList[0].x, __instance.movementList[0].y, 0) : __instance.circle;
            if (moveCircle != __instance.circle) return;

            WallPoint wp = __instance.circle.WallPointClosestToPoint(__instance.movementList[0].x, __instance.movementList[0].y);
            if (wp != null && wp.thing != null && wp.thing.player != null && wp.thing.player != __instance.player
                && AllianceRules.ArePlayersAllied(MpMode.SeparateCoop, wp.thing.player.id, __instance.player.id, mgr.Session.HumanPlayersCount))
            {
                __state = new WallSwapState { Wall = wp.thing, OrigOwner = wp.thing.player };
                // Temporarily match ownership so vanilla lets allied units walk straight through the gate without overwriting movementList
                wp.thing.player = __instance.player;
            }
        }

        private static void Postfix(Thing __instance, WallSwapState __state)
        {
            if (__state.Wall != null)
            {
                __state.Wall.player = __state.OrigOwner;
            }
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch || mgr.Session.CurrentMode != MpMode.SeparateCoop) return;
            if (__instance.targetThing != null && __instance.targetThing.thingType != null && __instance.targetThing.thingType.isWall > 0
                && __instance.targetThing.player != null && __instance.player != null
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, __instance.targetThing.player.id, __instance.player.id, mgr.Session.HumanPlayersCount))
            {
                __instance.ResetTargetThing();
            }
        }
    }

    [HarmonyPatch(typeof(AStar), "CostBetweenPoints")]
    public static class AStarCostBetweenPointsAllyPatch
    {
        private static void Postfix(APoint p1, APoint p2, Player tplayer, ref float __result)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsHostInMatch || mgr.Session.CurrentMode != MpMode.SeparateCoop) return;
            if (p1 == null || p2 == null || tplayer == null || p1.wallpoint == null || p1.wallpoint != p2.wallpoint) return;
            Thing wall = p1.wallpoint.thing;
            if (wall == null || wall.player == null || wall.player == tplayer || wall.thingType == null) return;
            if (AllianceRules.ArePlayersAllied(MpMode.SeparateCoop, wall.player.id, tplayer.id, mgr.Session.HumanPlayersCount))
            {
                float adj = __result - (float)wall.thingType.pathFindingPenalty;
                __result = adj < 1f ? 1f : adj;
            }
        }
    }

    [HarmonyPatch(typeof(AStar), "Heuristic")]
    public static class AStarHeuristicAllyPatch
    {
        private static void Postfix(APoint p, Player tplayer, ref float __result)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsHostInMatch || mgr.Session.CurrentMode != MpMode.SeparateCoop) return;
            if (p == null || p.circle == null || p.circle.owner == null || tplayer == null || tplayer.isHumanPlayer <= 0) return;
            if (p.circle.owner != tplayer && AllianceRules.ArePlayersAllied(MpMode.SeparateCoop, p.circle.owner.id, tplayer.id, mgr.Session.HumanPlayersCount))
            {
                float adj = __result - 10000f;
                __result = adj < 0f ? 0f : adj;
            }
        }
    }

    [HarmonyPatch(typeof(Thing), "QuickTimerUpdate")]
    public static class ThingQuickTimerAllyGatePatch
    {
        private static void Postfix(Thing __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch || mgr.Session.CurrentMode != MpMode.SeparateCoop) return;
            if (__instance.thingType == null || __instance.thingType.isWall <= 0 || __instance.wallPoint == null || __instance.wallPoint.HasConnection() <= 0) return;
            if (__instance.circle == null || __instance.player == null) return;

            if (HasAlliedMobileInGateRect(__instance, __instance.circle, mgr.Session.CurrentMode, mgr.Session.HumanPlayersCount))
            {
                __instance.SetGateStatus(1);
                return;
            }
            if (__instance.circle.connectedCircles != null)
            {
                for (int c = 0; c < __instance.circle.connectedCircles.Count; c++)
                {
                    if (HasAlliedMobileInGateRect(__instance, __instance.circle.connectedCircles[c], mgr.Session.CurrentMode, mgr.Session.HumanPlayersCount))
                    {
                        __instance.SetGateStatus(1);
                        return;
                    }
                }
            }
        }

        internal static bool HasAlliedMobileInGateRect(Thing gate, Circle c, MpMode mode, int humanCount)
        {
            if (c == null || c.things == null || gate == null || gate.player == null) return false;
            for (int i = 0; i < c.things.Count; i++)
            {
                Thing other = c.things[i];
                if (other == null || other.hasBeenDestroyed > 0 || other.thingType == null || other.thingType.isMobile <= 0 || other.player == null) continue;
                if (AllianceRules.ArePlayersAllied(mode, other.player.id, gate.player.id, humanCount)
                    && other.currentPos != null
                    && gate.gateOpenRect.Contains(new UnityEngine.Vector2(other.currentPos.x, other.currentPos.y)))
                {
                    return true;
                }
            }
            return false;
        }
    }

    // ==================== ALLIED MEDIC HEALING (SEPARATE CO-OP) ====================

    [HarmonyPatch(typeof(Thing), "SeekHealTarget")]
    public static class ThingSeekHealTargetAllyPatch
    {
        private static void Postfix(Thing __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsHostInMatch || mgr.Session.CurrentMode != MpMode.SeparateCoop) return;
            if (__instance == null || __instance.hasBeenDestroyed > 0 || __instance.targetThing != null) return;
            if (__instance.thingType == null || __instance.thingType.healAmount <= 0 || __instance.circle == null || __instance.player == null) return;
            if (__instance.circle.things == null) return;

            for (int i = 0; i < __instance.circle.things.Count; i++)
            {
                Thing item = __instance.circle.things[i];
                if (item == null || item.hasBeenDestroyed > 0 || item.thingType == null || item.player == null) continue;
                if (item.player == __instance.player) continue;
                if (!AllianceRules.ArePlayersAllied(MpMode.SeparateCoop, item.player.id, __instance.player.id, mgr.Session.HumanPlayersCount)) continue;
                if (item.thingType.canBeAttacked == 1 && item.thingType.canBeHealed > 0 && (item.hp < item.hpMax || item.poisonDuration > 1))
                {
                    __instance.targetThing = item;
                    if (item.currentPos != null && __instance.currentPos != null && V2Int.Distance(item.currentPos, __instance.currentPos) > __instance.thingType.range)
                    {
                        __instance.MoveToThing(item);
                    }
                    break;
                }
            }
        }
    }

    [HarmonyPatch(typeof(Thing), "HealAtTarget")]
    public static class ThingHealAtTargetAllyPatch
    {
        private struct HealSwapState
        {
            public Thing Target;
            public Player OrigOwner;
        }

        private static void Prefix(Thing __instance, out HealSwapState __state)
        {
            __state = default(HealSwapState);
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsHostInMatch || mgr.Session.CurrentMode != MpMode.SeparateCoop) return;
            if (__instance == null || __instance.targetThing == null || __instance.player == null || __instance.targetThing.player == null) return;
            if (__instance.targetThing.player == __instance.player) return;
            if (AllianceRules.ArePlayersAllied(MpMode.SeparateCoop, __instance.targetThing.player.id, __instance.player.id, mgr.Session.HumanPlayersCount))
            {
                // Save BOTH target Thing and OrigOwner because HealAtTarget() resets targetThing = null when healed to full!
                __state = new HealSwapState { Target = __instance.targetThing, OrigOwner = __instance.targetThing.player };
                __instance.targetThing.player = __instance.player;
            }
        }

        private static void Postfix(HealSwapState __state)
        {
            if (__state.Target != null)
            {
                __state.Target.player = __state.OrigOwner;
            }
        }
    }

    [HarmonyPatch(typeof(Thing), "ThingCanTargetOtherThing")]
    public static class ThingCanTargetOtherThingAllyHealPatch
    {
        private static void Postfix(Thing myThing, Thing otherThing, ref int __result)
        {
            if (__result != 0) return;
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch || mgr.Session.CurrentMode != MpMode.SeparateCoop) return;
            if (myThing == null || otherThing == null || myThing.thingType == null || otherThing.thingType == null) return;
            if (myThing.player == null || otherThing.player == null || myThing.player == otherThing.player) return;
            if (myThing.thingType.healAmount != 0 && otherThing.thingType.canBeHealed > 0 && otherThing.hp < otherThing.hpMax
                && AllianceRules.ArePlayersAllied(MpMode.SeparateCoop, myThing.player.id, otherThing.player.id, mgr.Session.HumanPlayersCount))
            {
                __result = 1;
            }
        }
    }

    [HarmonyPatch(typeof(Circle), "RefreshOwnerAndTheAIValue")]
    public static class CircleRefreshOwnerPatch
    {
        private static bool Prefix(Circle __instance, Player towner)
        {
            if (NetSyncGuard.IsActive) return true;
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch) return true;
            if (mgr.Session.IsClientInMatch) return false;
            if (mgr.Session.CurrentMode != MpMode.SeparateCoop) return true;
            if (__instance.owner != null && towner != null && __instance.owner != towner
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, __instance.owner.id, towner.id, mgr.Session.HumanPlayersCount))
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Circle), "HostileMobilesAndBuildingsNearConnection")]
    public static class CircleHostileNearConnPatch
    {
        private static void Postfix(Player myPlayer, ref Thing __result)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch || mgr.Session.CurrentMode != MpMode.SeparateCoop) return;
            if (__result != null && __result.player != null && myPlayer != null
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, __result.player.id, myPlayer.id, mgr.Session.HumanPlayersCount))
            {
                __result = null;
            }
        }
    }

    [HarmonyPatch(typeof(Arrow), "HitTargetPoint")]
    public static class ArrowHitTargetPointPatch
    {
        private static bool Prefix(Arrow __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch) return true;
            if (mgr.Session.IsClientInMatch) return false;
            if (mgr.Session.CurrentMode == MpMode.SeparateCoop
                && __instance.thingType != null && __instance.thingType.splashRadius <= 0
                && __instance.targetThing != null && __instance.targetThing.player != null && __instance.player != null
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, __instance.targetThing.player.id, __instance.player.id, mgr.Session.HumanPlayersCount))
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(Thing), "DealSplashDamage")]
    public static class ThingDealSplashDamagePatch
    {
        private static bool Prefix(Thing __instance, int amount, int tsplashRadius)
        {
            // Also fixes vanilla bug at Thing.cs:2475 where tsplashRadius > 0 damaged allies in connected circles!
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch || mgr.Session.CurrentMode != MpMode.SeparateCoop) return true;
            if (__instance.circle == null || __instance.player == null) return false;

            System.Collections.Generic.List<Thing> targetThings = new System.Collections.Generic.List<Thing>();
            System.Collections.Generic.List<int> targetDists = new System.Collections.Generic.List<int>();
            for (int i = 0; i < __instance.circle.things.Count; i++)
            {
                Thing t = __instance.circle.things[i];
                if (t == null || t.player == null) continue;
                if (AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, t.player.id, __instance.player.id, mgr.Session.HumanPlayersCount)) continue;
                if ((t.ValidForSplashDamage() == 1 || t == __instance.targetThing) && t.CanBeFoughtByPlayer(__instance.player) == 1)
                {
                    int dist = V2Int.Distance(__instance.currentPos, t.currentPos);
                    if (dist <= tsplashRadius) { targetThings.Add(t); targetDists.Add(dist); }
                }
            }
            foreach (Circle cc in __instance.circle.connectedCircles)
            {
                for (int j = 0; j < cc.things.Count; j++)
                {
                    Thing t = cc.things[j];
                    if (t == null || t.player == null) continue;
                    if (AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, t.player.id, __instance.player.id, mgr.Session.HumanPlayersCount)) continue;
                    if ((t.ValidForSplashDamage() == 1 || t == __instance.targetThing) && t.CanBeFoughtByPlayer(__instance.player) == 1)
                    {
                        int dist = V2Int.Distance(__instance.currentPos, t.currentPos);
                        if (dist <= tsplashRadius) { targetThings.Add(t); targetDists.Add(dist); }
                    }
                }
            }
            for (int k = 0; k < targetThings.Count; k++)
            {
                GameReflect.ApplyPoisonAndOthers(__instance, targetThings[k]);
                targetThings[k].TakeDamageAOE(amount, __instance.thing, 0, 0, __instance.currentPos, __instance.thingType.knockBackDistance, 0, 1000, __instance.thingType, targetDists[k], targetThings.Count, tsplashRadius);
            }
            return false;
        }
    }

    // ==================== VICTORY & LOSS PATCHES ====================

    [HarmonyPatch(typeof(Circle), "UnDiscover")]
    public static class CircleUnDiscoverPatch
    {
        private static bool Prefix()
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr != null && mgr.Session.IsInMatch && mgr.Session.IsLocalSpectator)
            {
                return false;
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(General), "DeclareVictoryWithDelay")]
    public static class GeneralDeclareVictoryWithDelayPatch
    {
        private static bool Prefix(General __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsHostInMatch) return true;
            if (mgr.Session.MatchEnded) return false;
            // Suppress silent host-only victory delay; ThingDestroyDetailedPatch & GeneralCheckVictoryPatch handle synced win/loss
            return false;
        }
    }

    [HarmonyPatch(typeof(General), "CheckVictoryCondition")]
    public static class GeneralCheckVictoryPatch
    {
        private static bool Prefix(General __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch) return true;
            if (mgr.Session.IsClientInMatch) return false;
            if (__instance.levelIsFinished != 0 || mgr.Session.MatchEnded) return false;

            SessionState s = mgr.Session;
            int hostId = ProtocolConstants.HostPlayerId;
            int humanCount = s.CurrentMode == MpMode.ArchonCoop ? 1 : UnityEngine.Mathf.Clamp(s.HumanPlayersCount, 1, ProtocolConstants.MaxHumanPlayers);
            int lastHumanId = hostId + humanCount - 1;

            if (s.CurrentMode == MpMode.ArchonCoop)
            {
                Player p4 = hostId < __instance.players.Count ? __instance.players[hostId] : null;
                if (p4 != null && AllCirclesOwnedBy(__instance, p4, false, humanCount))
                {
                    mgr.SendMatchEndAll(1, "Victory! Your shared empire conquered the world!");
                    __instance.DeclareVictory();
                }
            }
            else if (s.CurrentMode == MpMode.SeparatePvP)
            {
                System.Collections.Generic.List<int> aliveActive = new System.Collections.Generic.List<int>();
                int aliveHumans = 0;
                int circleWinnerId = -1;

                for (int i = hostId; i < __instance.players.Count; i++)
                {
                    Player p = __instance.players[i];
                    if (p == null) continue;
                    bool dead = IsPlayerEffectivelyDead(__instance, p);
                    if (!dead)
                    {
                        aliveActive.Add(i);
                        if (i <= lastHumanId) aliveHumans++;
                    }
                    if (circleWinnerId < 0 && AllCirclesOwnedBy(__instance, p, false, humanCount))
                    {
                        circleWinnerId = i;
                    }
                }

                // Enter Spectator Mode for any eliminated human while >= 2 opposing sides are still alive
                if (circleWinnerId < 0 && aliveActive.Count >= 2 && aliveHumans >= 1)
                {
                    for (int h = hostId; h <= lastHumanId && h < __instance.players.Count; h++)
                    {
                        Player hp = __instance.players[h];
                        if (hp != null && IsPlayerEffectivelyDead(__instance, hp) && !s.IsPlayerEliminated(h))
                        {
                            string specMsg = "Zostałeś wyeliminowany — obserwujesz dalszą walkę.";
                            if (h == hostId) mgr.EnterHostSpectator(__instance, specMsg);
                            else mgr.SendPeerSpectator(h, specMsg);
                        }
                    }
                    return false;
                }

                int winnerId = circleWinnerId >= 0 ? circleWinnerId : (aliveActive.Count == 1 ? aliveActive[0] : -1);
                if (winnerId >= hostId && winnerId <= lastHumanId)
                {
                    string wName = s.GetPlayerDisplayName(winnerId);
                    string winMsg = "Zwycięstwo! Pokonałeś wszystkich rywali!";
                    string loseMsg = "Porażka! " + wName + " wygrał mecz.";
                    mgr.SendMatchEndWinner(winnerId, wName, loseMsg, winMsg);
                    if (winnerId == hostId)
                    {
                        __instance.DeclareVictory();
                    }
                    else
                    {
                        MultiplayerManager.RevealAllCirclesLocally(__instance);
                        __instance.LoseLevel();
                    }
                }
                else if (aliveHumans == 0 || winnerId > lastHumanId)
                {
                    mgr.SendMatchEndAll(0, "Porażka! Wszystkie imperia graczy upadły.");
                    MultiplayerManager.RevealAllCirclesLocally(__instance);
                    __instance.LoseLevel();
                }
            }
            else if (s.CurrentMode == MpMode.SeparateCoop)
            {
                int aliveHumans = 0;
                for (int h = hostId; h <= lastHumanId && h < __instance.players.Count; h++)
                {
                    Player hp = __instance.players[h];
                    if (hp != null && !IsPlayerEffectivelyDead(__instance, hp)) aliveHumans++;
                }

                if (aliveHumans > 0)
                {
                    for (int h = hostId; h <= lastHumanId && h < __instance.players.Count; h++)
                    {
                        Player hp = __instance.players[h];
                        if (hp != null && IsPlayerEffectivelyDead(__instance, hp) && !s.IsPlayerEliminated(h))
                        {
                            string specMsg = "Twoje imperium upadło — obserwujesz sojuszników.";
                            if (h == hostId) mgr.EnterHostSpectator(__instance, specMsg);
                            else mgr.SendPeerSpectator(h, specMsg);
                        }
                    }
                }

                Player p4 = hostId < __instance.players.Count ? __instance.players[hostId] : null;
                if (p4 != null && AllCirclesOwnedBy(__instance, p4, true, humanCount))
                {
                    mgr.SendMatchEndAll(1, "Allied Victory! Your alliance conquered the world!");
                    __instance.DeclareVictory();
                }
            }
            return false;
        }

        internal static bool IsPlayerEffectivelyDead(General g, Player p)
        {
            if (g == null || p == null) return true;
            if (g.circles != null)
            {
                for (int i = 0; i < g.circles.Count; i++)
                {
                    Circle c = g.circles[i];
                    if (c != null && c.owner == p) return false;
                }
            }
            if (p.things != null)
            {
                for (int i = 0; i < p.things.Count; i++)
                {
                    Thing t = p.things[i];
                    if (t != null && t.hasBeenDestroyed == 0 && t.thingType != null && t.thingType.isMobile > 0
                        && (t.thingType.canAttack > 0 || t.thingType.isWorker > 0))
                    {
                        return false;
                    }
                }
            }
            return true;
        }

        private static bool AllCirclesOwnedBy(General g, Player target, bool includeAllies, int humanCount)
        {
            if (g.circles == null || g.circles.Count == 0) return false;
            for (int i = 0; i < g.circles.Count; i++)
            {
                Circle c = g.circles[i];
                if (c == null || c.owner == null) return false;
                if (includeAllies)
                {
                    if (!AllianceRules.ArePlayersAllied(MpMode.SeparateCoop, c.owner.id, target.id, humanCount)) return false;
                }
                else
                {
                    if (c.owner != target) return false;
                }
            }
            return true;
        }
    }

    [HarmonyPatch(typeof(General), "CheckLossCondition")]
    public static class GeneralCheckLossPatch
    {
        private static bool Prefix(General __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch) return true;
            if (mgr.Session.IsClientInMatch) return false;
            if (__instance.ignoreLossCondition > 0 || __instance.levelIsFinished != 0 || mgr.Session.MatchEnded) return false;

            SessionState s = mgr.Session;
            int hostId = ProtocolConstants.HostPlayerId;
            int humanCount = s.CurrentMode == MpMode.ArchonCoop ? 1 : UnityEngine.Mathf.Clamp(s.HumanPlayersCount, 1, ProtocolConstants.MaxHumanPlayers);
            int lastHumanId = hostId + humanCount - 1;

            if (s.CurrentMode == MpMode.ArchonCoop)
            {
                Player p4 = hostId < __instance.players.Count ? __instance.players[hostId] : null;
                if (p4 != null && GeneralCheckVictoryPatch.IsPlayerEffectivelyDead(__instance, p4))
                {
                    mgr.SendMatchEndAll(0, "Defeat! Your shared empire fell.");
                    MultiplayerManager.RevealAllCirclesLocally(__instance);
                    __instance.LoseLevel();
                }
            }
            else if (s.CurrentMode == MpMode.SeparateCoop)
            {
                bool anyAlive = false;
                for (int h = hostId; h <= lastHumanId && h < __instance.players.Count; h++)
                {
                    if (__instance.players[h] != null && !GeneralCheckVictoryPatch.IsPlayerEffectivelyDead(__instance, __instance.players[h]))
                    {
                        anyAlive = true;
                        break;
                    }
                }
                if (!anyAlive)
                {
                    mgr.SendMatchEndAll(0, "Defeat! All allied empires fell.");
                    MultiplayerManager.RevealAllCirclesLocally(__instance);
                    __instance.LoseLevel();
                }
            }
            return false;
        }
    }
}
