using System.Reflection;
using HarmonyLib;

namespace CircleEmpiresMP.Plugin
{
    internal static class GameReflect
    {
        public static readonly MethodInfo ThingSetCurrentPos = AccessTools.Method(typeof(Thing), "SetCurrentPos", new[] { typeof(V2Int) });
        public static readonly MethodInfo ThingRefreshSortingOrder = AccessTools.Method(typeof(Thing), "RefreshSortingOrder");
        public static readonly MethodInfo ThingFlashDamage = AccessTools.Method(typeof(Thing), "FlashVisualsForDamage");
        public static readonly MethodInfo ThingSetManualAnim = AccessTools.Method(typeof(Thing), "SetManualAnimation", new[] { typeof(string), typeof(int) });
        public static readonly MethodInfo ThingHideCarry = AccessTools.Method(typeof(Thing), "HideCarringResource");
        public static readonly MethodInfo ThingApplyEffects = AccessTools.Method(typeof(Thing), "ApplyPoisonAndOthersToAThing", new[] { typeof(Thing) });
        public static readonly MethodInfo ThingPlayHitSound = AccessTools.Method(typeof(Thing), "PlayHitSound", new[] { typeof(ThingType), typeof(Thing), typeof(int) });
        public static readonly MethodInfo ThingTargetIsCloseEnough = AccessTools.Method(typeof(Thing), "TargetIsCloseEnough");
        public static readonly MethodInfo ArrowSetCurrentPos = AccessTools.Method(typeof(Arrow), "SetCurrentPos", new[] { typeof(V2Int) });
        public static readonly MethodInfo CircleCreateProps = AccessTools.Method(typeof(Circle), "CreateProps");
        public static readonly MethodInfo GeneralCheckPlayerDead = AccessTools.Method(typeof(General), "CheckIfPlayerIsDead", new[] { typeof(Player) });

        public static readonly FieldInfo GenMapGeneral = AccessTools.Field(typeof(GenerateMap), "general");
        public static readonly FieldInfo DeadThingGeneral = AccessTools.Field(typeof(DeadThing), "general");
        public static readonly FieldInfo CircleBadgeGeneral = AccessTools.Field(typeof(CircleBadge), "general");

        public static void SetThingPos(Thing t, V2Int pos)
        {
            if (t == null || pos == null) return;
            if (ThingSetCurrentPos != null) ThingSetCurrentPos.Invoke(t, new object[] { pos });
            else t.currentPos = pos;
            t.UpdateTransformPosition();
            if (ThingRefreshSortingOrder != null) ThingRefreshSortingOrder.Invoke(t, null);
        }

        public static void FlashDamage(Thing t)
        {
            if (t != null && ThingFlashDamage != null) ThingFlashDamage.Invoke(t, null);
        }

        public static void SetManualAnim(Thing t, string anim, int frame)
        {
            if (t != null && ThingSetManualAnim != null) ThingSetManualAnim.Invoke(t, new object[] { anim, frame });
        }

        public static void HideCarry(Thing t)
        {
            if (t != null && ThingHideCarry != null) ThingHideCarry.Invoke(t, null);
        }

        public static void ApplyPoisonAndOthers(Thing attacker, Thing target)
        {
            if (attacker != null && target != null && ThingApplyEffects != null) ThingApplyEffects.Invoke(attacker, new object[] { target });
        }

        public static void PlayHitSound(Thing attacker, Thing target)
        {
            if (attacker != null && target != null && attacker.thingType != null && ThingPlayHitSound != null)
            {
                ThingPlayHitSound.Invoke(attacker, new object[] { attacker.thingType, target, 0 });
            }
        }

        public static bool IsTargetCloseEnough(Thing t)
        {
            if (t == null || ThingTargetIsCloseEnough == null) return false;
            return (int)ThingTargetIsCloseEnough.Invoke(t, null) > 0;
        }

        public static void SetArrowPos(Arrow a, V2Int pos)
        {
            if (a == null || pos == null) return;
            if (ArrowSetCurrentPos != null) ArrowSetCurrentPos.Invoke(a, new object[] { pos });
            else a.currentPos = pos;
            a.CalculateVisualPos();
        }

        public static void CreateCircleProps(Circle c)
        {
            if (c != null && CircleCreateProps != null) CircleCreateProps.Invoke(c, null);
        }

        public static bool IsPlayerDead(General g, Player p)
        {
            if (g == null || p == null || GeneralCheckPlayerDead == null) return false;
            return (int)GeneralCheckPlayerDead.Invoke(g, new object[] { p }) > 0;
        }

        public static General GetGeneral(GenerateMap gm)
        {
            return gm != null && GenMapGeneral != null ? GenMapGeneral.GetValue(gm) as General : null;
        }

        public static General GetGeneral(DeadThing dt)
        {
            return dt != null && DeadThingGeneral != null ? DeadThingGeneral.GetValue(dt) as General : null;
        }

        public static General GetGeneral(CircleBadge cb)
        {
            return cb != null && CircleBadgeGeneral != null ? CircleBadgeGeneral.GetValue(cb) as General : null;
        }
    }
}
