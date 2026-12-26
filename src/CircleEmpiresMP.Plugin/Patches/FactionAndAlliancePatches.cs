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
            int clientSepId = ProtocolConstants.SeparateClientPlayerId;

            if (s.CurrentMode == MpMode.ArchonCoop)
            {
                if (hostId < __instance.players.Count)
                {
                    Player p4 = __instance.players[hostId];
                    p4.isHumanPlayer = 1;
                    p4.canDiscover = 1;
                    p4.isVisible = 1;
                    if (p4.playerType != null) p4.playerType.name = s.DisplayHostName + " & " + s.DisplayClientName;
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
                if (hostId < __instance.players.Count)
                {
                    Player p4 = __instance.players[hostId];
                    p4.isHumanPlayer = 1;
                    p4.canDiscover = 1;
                    p4.isVisible = s.IsHost ? 1 : 0;
                    if (p4.playerType != null) p4.playerType.name = s.DisplayHostName;
                }
                if (clientSepId < __instance.players.Count)
                {
                    Player p5 = __instance.players[clientSepId];
                    p5.isHumanPlayer = 1;
                    p5.canDiscover = 1;
                    p5.isVisible = s.IsClient ? 1 : 0;
                    if (p5.playerType != null) p5.playerType.name = s.DisplayClientName;
                }
                for (int i = clientSepId + 1; i < __instance.players.Count; i++)
                {
                    __instance.players[i].isHumanPlayer = 0;
                    __instance.players[i].canDiscover = 1;
                    __instance.players[i].isVisible = 0;
                }
                int localId = s.LocalPlayerId;
                if (localId < __instance.players.Count)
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
                    if (rid > 0 && rid < __instance.manageContent.races.Count && __instance.manageContent.races[rid] != null)
                    {
                        __instance.players[i].race = __instance.manageContent.races[rid];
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
                        if (rid > 0 && rid < __instance.manageContent.races.Count && __instance.manageContent.races[rid] != null)
                        {
                            p.race = __instance.manageContent.races[rid];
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
            string label = __instance.circle.owner.playerType != null ? __instance.circle.owner.playerType.name : ("P" + oid);
            if (mgr.Session.CurrentMode == MpMode.ArchonCoop)
            {
                if (oid == ProtocolConstants.HostPlayerId) label = mgr.Session.DisplayHostName + " & " + mgr.Session.DisplayClientName;
            }
            else
            {
                if (oid == ProtocolConstants.HostPlayerId) label = mgr.Session.DisplayHostName;
                else if (oid == ProtocolConstants.SeparateClientPlayerId)
                {
                    label = mgr.Session.CurrentMode == MpMode.SeparateCoop
                        ? (mgr.Session.DisplayClientName + " (Sojusz)")
                        : mgr.Session.DisplayClientName;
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
            if (g != null && g.manageUI != null && oid >= 0 && oid < g.manageUI.playerColorsText.Count)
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
            if (AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, __instance.player.id, tplayer.id))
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
            if (AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, __instance.player.id, tplayer.id))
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
                if (AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, dealingThing.player.id, __instance.player.id))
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
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, dealingThing.player.id, __instance.player.id))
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
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, dealingThing.player.id, __instance.player.id))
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
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, dealingThing.player.id, __instance.player.id))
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
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, dealingThing.player.id, __instance.player.id))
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
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, __result.player.id, __instance.player.id))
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
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, __instance.targetThing.player.id, __instance.player.id))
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
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, __instance.targetThing.player.id, __instance.player.id))
            {
                __instance.ResetTargetThing();
            }
        }
    }

    [HarmonyPatch(typeof(Thing), "MoveThePositions")]
    public static class ThingMoveThePositionsWallGuardPatch
    {
        private static void Postfix(Thing __instance)
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr == null || !mgr.Session.IsMultiplayerMatch || mgr.Session.CurrentMode != MpMode.SeparateCoop) return;
            if (__instance.targetThing != null && __instance.targetThing.thingType != null && __instance.targetThing.thingType.isWall > 0
                && __instance.targetThing.player != null && __instance.player != null
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, __instance.targetThing.player.id, __instance.player.id))
            {
                __instance.ResetTargetThing();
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

            for (int i = 0; i < __instance.circle.things.Count; i++)
            {
                Thing other = __instance.circle.things[i];
                if (other == null || other.thingType == null || other.thingType.isMobile <= 0 || other.player == null) continue;
                if (AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, other.player.id, __instance.player.id)
                    && other.currentPos != null
                    && __instance.gateOpenRect.Contains(new UnityEngine.Vector2(other.currentPos.x, other.currentPos.y)))
                {
                    __instance.SetGateStatus(1);
                    break;
                }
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
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, __instance.owner.id, towner.id))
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
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, __result.player.id, myPlayer.id))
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
                && AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, __instance.targetThing.player.id, __instance.player.id))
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
                if (AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, t.player.id, __instance.player.id)) continue;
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
                    if (AllianceRules.ArePlayersAllied(mgr.Session.CurrentMode, t.player.id, __instance.player.id)) continue;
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
            Player p4 = __instance.players.Count > 4 ? __instance.players[4] : null;
            Player p5 = __instance.players.Count > 5 ? __instance.players[5] : null;

            if (s.CurrentMode == MpMode.ArchonCoop)
            {
                if (p4 != null && AllCirclesOwnedBy(__instance, p4, false))
                {
                    mgr.SendMatchEnd(1, "Victory! Your shared empire conquered the world!");
                    __instance.DeclareVictory();
                }
            }
            else if (s.CurrentMode == MpMode.SeparatePvP)
            {
                bool p4Dead = p4 != null && IsPlayerEffectivelyDead(__instance, p4);
                bool p5Dead = p5 != null && IsPlayerEffectivelyDead(__instance, p5);
                bool anyAiAlive = false;
                for (int i = 6; i < __instance.players.Count; i++)
                {
                    if (__instance.players[i] != null && !IsPlayerEffectivelyDead(__instance, __instance.players[i]))
                    {
                        anyAiAlive = true;
                        break;
                    }
                }

                if (p4Dead && !p5Dead && anyAiAlive)
                {
                    if (!s.HostEliminated) mgr.EnterHostSpectator(__instance, "Zostałeś wyeliminowany — obserwujesz walkę gracza " + s.DisplayClientName + " z AI.");
                }
                else if (p5Dead && !p4Dead && anyAiAlive)
                {
                    if (!s.ClientEliminated) mgr.SendClientSpectator("Zostałeś wyeliminowany — obserwujesz walkę gracza " + s.DisplayHostName + " z AI.");
                }
                else if (p5Dead && !p4Dead && !anyAiAlive)
                {
                    mgr.SendMatchEnd(0, "Porażka! " + s.DisplayHostName + " wygrał.");
                    __instance.DeclareVictory();
                }
                else if (p4Dead && !p5Dead && !anyAiAlive)
                {
                    mgr.SendMatchEnd(1, "Zwycięstwo! Pokonałeś gracza " + s.DisplayHostName + " i wszystkich rywali!");
                    MultiplayerManager.RevealAllCirclesLocally(__instance);
                    __instance.LoseLevel();
                }
                else if (p4Dead && p5Dead)
                {
                    mgr.SendMatchEnd(0, "Porażka! Oba imperia graczy upadły.");
                    MultiplayerManager.RevealAllCirclesLocally(__instance);
                    __instance.LoseLevel();
                }
                else if (p4 != null && AllCirclesOwnedBy(__instance, p4, false))
                {
                    mgr.SendMatchEnd(0, "Porażka! " + s.DisplayHostName + " podbił wszystkie koła.");
                    __instance.DeclareVictory();
                }
                else if (p5 != null && AllCirclesOwnedBy(__instance, p5, false))
                {
                    mgr.SendMatchEnd(1, "Zwycięstwo! " + s.DisplayClientName + " podbił wszystkie koła!");
                    MultiplayerManager.RevealAllCirclesLocally(__instance);
                    __instance.LoseLevel();
                }
            }
            else if (s.CurrentMode == MpMode.SeparateCoop)
            {
                bool p4Dead = p4 != null && IsPlayerEffectivelyDead(__instance, p4);
                bool p5Dead = p5 != null && IsPlayerEffectivelyDead(__instance, p5);
                if (p4Dead && !p5Dead && !s.HostEliminated)
                {
                    mgr.EnterHostSpectator(__instance, "Twoje imperium upadło — obserwujesz sojusznika.");
                }
                else if (p5Dead && !p4Dead && !s.ClientEliminated)
                {
                    mgr.SendClientSpectator("Twoje imperium upadło — obserwujesz sojusznika.");
                }
                if (p4 != null && AllCirclesOwnedBy(__instance, p4, true))
                {
                    mgr.SendMatchEnd(1, "Allied Victory! Your alliance conquered the world!");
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

        private static bool AllCirclesOwnedBy(General g, Player target, bool includeAllies)
        {
            if (g.circles == null || g.circles.Count == 0) return false;
            for (int i = 0; i < g.circles.Count; i++)
            {
                Circle c = g.circles[i];
                if (c == null || c.owner == null) return false;
                if (includeAllies)
                {
                    if (!AllianceRules.ArePlayersAllied(MpMode.SeparateCoop, c.owner.id, target.id)) return false;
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
            Player p4 = __instance.players.Count > 4 ? __instance.players[4] : null;
            Player p5 = __instance.players.Count > 5 ? __instance.players[5] : null;

            if (s.CurrentMode == MpMode.ArchonCoop)
            {
                if (p4 != null && GeneralCheckVictoryPatch.IsPlayerEffectivelyDead(__instance, p4))
                {
                    mgr.SendMatchEnd(0, "Defeat! Your shared empire fell.");
                    MultiplayerManager.RevealAllCirclesLocally(__instance);
                    __instance.LoseLevel();
                }
            }
            else if (s.CurrentMode == MpMode.SeparateCoop)
            {
                bool p4Dead = p4 != null && GeneralCheckVictoryPatch.IsPlayerEffectivelyDead(__instance, p4);
                bool p5Dead = p5 != null && GeneralCheckVictoryPatch.IsPlayerEffectivelyDead(__instance, p5);
                if (p4Dead && p5Dead)
                {
                    mgr.SendMatchEnd(0, "Defeat! Both allied empires fell.");
                    MultiplayerManager.RevealAllCirclesLocally(__instance);
                    __instance.LoseLevel();
                }
            }
            return false;
        }
    }
}
