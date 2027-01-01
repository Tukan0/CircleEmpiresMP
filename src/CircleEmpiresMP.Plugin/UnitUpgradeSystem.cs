using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace CircleEmpiresMP.Plugin
{
    public static class UnitUpgradeSystem
    {
        private static Dictionary<int, int[]> _basePricesById;
        private static int _cachedThingCount = -1;

        public static bool IsEnabledForCurrentGame()
        {
            MultiplayerManager mgr = MultiplayerManager.Instance;
            if (mgr != null && mgr.Session != null && mgr.Session.IsMultiplayerMatch)
            {
                return mgr.Session.AllowResourceUpgrades;
            }
            return ModSettings.AllowResourceUpgrades;
        }

        public static bool CanUpgradeMobileUnit(Thing t)
        {
            return t != null
                && t.hasBeenDestroyed == 0
                && t.thingType != null
                && t.thingType.isMobile > 0
                && t.thingType.nextLevelThingType != null
                && t.thingType.isBuilding == 0
                && t.thingType.isHarvestable == 0;
        }

        public static void InvalidateCache()
        {
            _basePricesById = null;
            _cachedThingCount = -1;
        }

        private static void EnsureBasePriceCache(ManageContent mg)
        {
            if (mg == null || mg.thingTypes == null) return;
            if (_basePricesById != null && _cachedThingCount == mg.thingTypes.Count) return;

            _basePricesById = new Dictionary<int, int[]>();
            _cachedThingCount = mg.thingTypes.Count;

            // Map child ThingType.id -> parent ThingType
            Dictionary<int, ThingType> parentOf = new Dictionary<int, ThingType>();
            for (int i = 0; i < mg.thingTypes.Count; i++)
            {
                ThingType tt = mg.thingTypes[i];
                if (tt == null || tt.nextLevelThingType == null) continue;
                int nextId = tt.nextLevelThingType.id;
                if (!parentOf.ContainsKey(nextId))
                {
                    parentOf[nextId] = tt;
                }
            }

            for (int i = 0; i < mg.thingTypes.Count; i++)
            {
                ThingType tt = mg.thingTypes[i];
                if (tt == null) continue;

                // Walk up chain to Level 1 root (with cycle guard)
                ThingType root = tt;
                int steps = 0;
                while (steps < 12)
                {
                    ThingType prev;
                    if (!parentOf.TryGetValue(root.id, out prev) || prev == null) break;
                    root = prev;
                    steps++;
                }

                int w = (root.prices != null && root.prices.Count > 0) ? root.prices[0] : 0;
                int f = (root.prices != null && root.prices.Count > 1) ? root.prices[1] : 0;
                int go = (root.prices != null && root.prices.Count > 2) ? root.prices[2] : 0;
                if (w <= 0 && f <= 0 && go <= 0)
                {
                    f = 150;
                    go = 50;
                }
                _basePricesById[tt.id] = new[] { w, f, go };
            }
        }

        public static List<int> CalculateMobileUpgradeCost(General g, Thing t)
        {
            int resCount = (g != null && g.manageContent != null && g.manageContent.resourceTypes != null)
                ? g.manageContent.resourceTypes.Count
                : 3;
            List<int> cost = new List<int>(resCount);
            for (int i = 0; i < resCount; i++) cost.Add(0);
            if (g == null || t == null || t.thingType == null) return cost;

            EnsureBasePriceCache(g.manageContent);
            int[] baseP;
            if (_basePricesById == null || !_basePricesById.TryGetValue(t.thingType.id, out baseP))
            {
                baseP = new[] { 0, 150, 50 };
            }

            int lvl = t.thingType.level;
            float lvlMult;
            int goldFloor;
            if (lvl <= 1) { lvlMult = 1.30f; goldFloor = 30; }
            else if (lvl == 2) { lvlMult = 2.10f; goldFloor = 120; }
            else { lvlMult = 3.20f; goldFloor = 300; }

            float w = baseP[0] * lvlMult;
            float f = baseP[1] * lvlMult;
            float go = baseP[2] * lvlMult;
            if (go <= 0f) go = goldFloor;

            float xpFrac = (t.xpMax > 0) ? Mathf.Clamp01((float)t.xp / (float)t.xpMax) : 0f;
            float xpDiscount = Mathf.Clamp(1f - 0.75f * xpFrac, 0.25f, 1.0f);
            float raceMult = CustomContent.IsTukanPlayer(t.player) ? 0.80f : 1.0f;
            float totalMult = xpDiscount * raceMult;

            if (resCount > 0) cost[0] = RoundCost(w * totalMult);
            if (resCount > 1) cost[1] = RoundCost(f * totalMult);
            if (resCount > 2) cost[2] = RoundCost(go * totalMult);
            return cost;
        }

        private static int RoundCost(float raw)
        {
            if (raw <= 0.01f) return 0;
            int rounded = Mathf.RoundToInt(raw / 10f) * 10;
            return rounded < 10 ? 10 : rounded;
        }

        public static string FormatCost(List<int> cost)
        {
            if (cost == null || cost.Count == 0) return "";
            List<string> parts = new List<string>(3);
            if (cost.Count > 0 && cost[0] > 0) parts.Add(cost[0] + "W");
            if (cost.Count > 1 && cost[1] > 0) parts.Add(cost[1] + "F");
            if (cost.Count > 2 && cost[2] > 0) parts.Add(cost[2] + "G");
            return string.Join(" ", parts.ToArray());
        }

        public static List<Thing> FilterAndSortUpgradeable(Player p, List<Thing> candidates)
        {
            List<Thing> list = new List<Thing>();
            if (p == null || candidates == null) return list;
            for (int i = 0; i < candidates.Count; i++)
            {
                Thing t = candidates[i];
                if (CanUpgradeMobileUnit(t) && t.player == p)
                {
                    list.Add(t);
                }
            }
            list.Sort((a, b) =>
            {
                float ra = a.xpMax > 0 ? (float)a.xp / a.xpMax : 0f;
                float rb = b.xpMax > 0 ? (float)b.xp / b.xpMax : 0f;
                return rb.CompareTo(ra); // Highest XP progress (cheapest) first
            });
            return list;
        }

        public static int ExecuteUpgradeForPlayer(General g, Player p, List<Thing> candidates, bool upgradeAll)
        {
            if (g == null || p == null || !IsEnabledForCurrentGame()) return 0;
            List<Thing> ordered = FilterAndSortUpgradeable(p, candidates);
            if (ordered.Count == 0) return 0;

            int upgraded = 0;
            for (int i = 0; i < ordered.Count; i++)
            {
                Thing t = ordered[i];
                if (t == null || t.hasBeenDestroyed > 0) continue;
                if (g.manageUI.CanUpgrade(t, p) == 1)
                {
                    t.ActualUpgrade();
                    upgraded++;
                    if (!upgradeAll) break;
                }
            }
            return upgraded;
        }
    }

    [HarmonyPatch(typeof(ManageUI), "GetPricesForActionButton")]
    internal static class ManageUIGetPricesForActionButtonPatch
    {
        private static void Postfix(ManageUI __instance, int type, Thing owningThing, ref List<int> __result)
        {
            if (type != 6 || __instance == null || !UnitUpgradeSystem.IsEnabledForCurrentGame()) return;
            if (!UnitUpgradeSystem.CanUpgradeMobileUnit(owningThing)) return;
            General g = __instance.general;
            if (g == null) return;
            __result = UnitUpgradeSystem.CalculateMobileUpgradeCost(g, owningThing);
        }
    }
}
