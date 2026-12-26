using System;
using System.Reflection;
using HarmonyLib;

namespace CircleEmpiresMP.Plugin
{
    internal static class GameReflect
    {
        private delegate void ThingVoidDelegate(Thing instance);
        private delegate void ThingIntDelegate(Thing instance, int arg);
        private delegate void ThingSetManualAnimDelegate(Thing instance, string anim, int frame);
        private delegate void ThingPlayHitSoundDelegate(Thing instance, ThingType tt, Thing target, int ranged);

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

        private static readonly MethodInfo MiUpdateSprite = AccessTools.Method(typeof(Thing), "UpdateSpriteRendererWithFreezeAndPoison");
        private static readonly MethodInfo MiDoubleClick = AccessTools.Method(typeof(Thing), "DoubleClicksOnThis");
        private static readonly MethodInfo MiMouseOver = AccessTools.Method(typeof(Thing), "MouseOverActions");
        private static readonly MethodInfo MiMouseMove = AccessTools.Method(typeof(Thing), "MouseMovement");
        private static readonly MethodInfo MiTweenVisuals = AccessTools.Method(typeof(Thing), "TweenVisuals");
        private static readonly MethodInfo MiHover = AccessTools.Method(typeof(Thing), "UpdateHoverStatus");
        private static readonly MethodInfo MiUpdateAttackSprite = AccessTools.Method(typeof(Thing), "UpdateSpriteWithAttackAnim", new[] { typeof(int) });
        private static readonly MethodInfo MiUpdateAnimator = AccessTools.Method(typeof(Thing), "UpdateAnimatorAnimationWithSpeeds");

        private static readonly ThingVoidDelegate ThingRefreshSortingOrderDel = BindVoid(ThingRefreshSortingOrder);
        private static readonly ThingVoidDelegate ThingFlashDamageDel = BindVoid(ThingFlashDamage);
        private static readonly ThingSetManualAnimDelegate ThingSetManualAnimDel = BindSetManualAnim(ThingSetManualAnim);
        private static readonly ThingVoidDelegate ThingHideCarryDel = BindVoid(ThingHideCarry);
        private static readonly ThingPlayHitSoundDelegate ThingPlayHitSoundDel = BindPlayHitSound(ThingPlayHitSound);
        private static readonly ThingIntDelegate ThingUpdateAttackSpriteDel = BindInt(MiUpdateAttackSprite);
        private static readonly ThingVoidDelegate ThingUpdateAnimatorDel = BindVoid(MiUpdateAnimator);
        private static readonly ThingVoidDelegate ThingUpdateSpriteFreezePoisonDel = BindVoid(MiUpdateSprite);
        private static readonly ThingVoidDelegate ThingDoubleClicksDel = BindVoid(MiDoubleClick);
        private static readonly ThingVoidDelegate ThingMouseOverDel = BindVoid(MiMouseOver);
        private static readonly ThingVoidDelegate ThingMouseMoveDel = BindVoid(MiMouseMove);
        private static readonly ThingVoidDelegate ThingTweenVisualsDel = BindVoid(MiTweenVisuals);
        private static readonly ThingVoidDelegate ThingUpdateHoverDel = BindVoid(MiHover);

        private static ThingVoidDelegate BindVoid(MethodInfo mi)
        {
            if (mi == null) return null;
            try { return (ThingVoidDelegate)Delegate.CreateDelegate(typeof(ThingVoidDelegate), null, mi); }
            catch { return null; }
        }

        private static ThingIntDelegate BindInt(MethodInfo mi)
        {
            if (mi == null) return null;
            try { return (ThingIntDelegate)Delegate.CreateDelegate(typeof(ThingIntDelegate), null, mi); }
            catch { return null; }
        }

        private static ThingSetManualAnimDelegate BindSetManualAnim(MethodInfo mi)
        {
            if (mi == null) return null;
            try { return (ThingSetManualAnimDelegate)Delegate.CreateDelegate(typeof(ThingSetManualAnimDelegate), null, mi); }
            catch { return null; }
        }

        private static ThingPlayHitSoundDelegate BindPlayHitSound(MethodInfo mi)
        {
            if (mi == null) return null;
            try { return (ThingPlayHitSoundDelegate)Delegate.CreateDelegate(typeof(ThingPlayHitSoundDelegate), null, mi); }
            catch { return null; }
        }

        public static void SetThingPos(Thing t, int x, int y)
        {
            if (t == null) return;
            if (t.currentPos != null)
            {
                t.currentPos.x = x;
                t.currentPos.y = y;
            }
            else
            {
                t.currentPos = new V2Int(x, y);
            }
            t.UpdateTransformPosition();
            if (ThingRefreshSortingOrderDel != null) ThingRefreshSortingOrderDel(t);
            else if (ThingRefreshSortingOrder != null) ThingRefreshSortingOrder.Invoke(t, null);
        }

        public static void SetThingPos(Thing t, V2Int pos)
        {
            if (t == null || pos == null) return;
            SetThingPos(t, pos.x, pos.y);
        }

        public static void FlashDamage(Thing t)
        {
            if (t == null) return;
            if (ThingFlashDamageDel != null) ThingFlashDamageDel(t);
            else if (ThingFlashDamage != null) ThingFlashDamage.Invoke(t, null);
        }

        public static void SetManualAnim(Thing t, string anim, int frame)
        {
            if (t == null) return;
            if (ThingSetManualAnimDel != null) ThingSetManualAnimDel(t, anim, frame);
            else if (ThingSetManualAnim != null) ThingSetManualAnim.Invoke(t, new object[] { anim, frame });
        }

        public static void HideCarry(Thing t)
        {
            if (t == null) return;
            if (ThingHideCarryDel != null) ThingHideCarryDel(t);
            else if (ThingHideCarry != null) ThingHideCarry.Invoke(t, null);
        }

        public static void UpdateAttackSprite(Thing t, int oldFrame)
        {
            if (t == null) return;
            if (ThingUpdateAttackSpriteDel != null) ThingUpdateAttackSpriteDel(t, oldFrame);
            else if (MiUpdateAttackSprite != null) MiUpdateAttackSprite.Invoke(t, new object[] { oldFrame });
        }

        public static void UpdateAnimator(Thing t)
        {
            if (t == null) return;
            if (ThingUpdateAnimatorDel != null) ThingUpdateAnimatorDel(t);
            else if (MiUpdateAnimator != null) MiUpdateAnimator.Invoke(t, null);
        }

        public static void UpdateSpriteFreezePoison(Thing t)
        {
            if (t == null) return;
            if (ThingUpdateSpriteFreezePoisonDel != null) ThingUpdateSpriteFreezePoisonDel(t);
            else if (MiUpdateSprite != null) MiUpdateSprite.Invoke(t, null);
        }

        public static void InvokeClientUiHooks(Thing t)
        {
            if (t == null) return;
            if (ThingDoubleClicksDel != null) ThingDoubleClicksDel(t);
            else if (MiDoubleClick != null) MiDoubleClick.Invoke(t, null);
            if (ThingMouseOverDel != null) ThingMouseOverDel(t);
            else if (MiMouseOver != null) MiMouseOver.Invoke(t, null);
            if (ThingMouseMoveDel != null) ThingMouseMoveDel(t);
            else if (MiMouseMove != null) MiMouseMove.Invoke(t, null);
            if (ThingTweenVisualsDel != null) ThingTweenVisualsDel(t);
            else if (MiTweenVisuals != null) MiTweenVisuals.Invoke(t, null);
            if (ThingUpdateHoverDel != null) ThingUpdateHoverDel(t);
            else if (MiHover != null) MiHover.Invoke(t, null);
        }

        public static void ApplyPoisonAndOthers(Thing attacker, Thing target)
        {
            if (attacker != null && target != null && ThingApplyEffects != null) ThingApplyEffects.Invoke(attacker, new object[] { target });
        }

        public static void PlayHitSound(Thing attacker, Thing target)
        {
            if (attacker == null || target == null || attacker.thingType == null) return;
            if (ThingPlayHitSoundDel != null) ThingPlayHitSoundDel(attacker, attacker.thingType, target, 0);
            else if (ThingPlayHitSound != null) ThingPlayHitSound.Invoke(attacker, new object[] { attacker.thingType, target, 0 });
        }

        public static void PlayRangedLaunchSound(Thing attacker)
        {
            if (attacker == null || attacker.thingType == null || attacker.manageSound == null) return;
            ManageSound ms = attacker.manageSound;
            switch (attacker.thingType.rangedWeaponType)
            {
                case 1: attacker.PlaySoundRandom(ms.magicLaunch); break;
                case 2: attacker.PlaySoundRandom(ms.magicLaunchNecro); break;
                case 3: attacker.PlaySoundRandom(ms.magicLaunchWizard); break;
                case 4: attacker.PlaySoundRandom(ms.magicLaunchDragon); break;
                case 5: attacker.PlaySoundRandom(ms.magicLaunchFrenzyMage); break;
                case 6: attacker.PlaySoundRandom(ms.magicLaunchFrog); break;
                case 7: attacker.PlaySoundRandom(ms.magicLaunchHealer); break;
                case 8: attacker.PlaySoundRandom(ms.magicLaunchDruid); break;
                default: attacker.PlaySoundRandom(ms.arrowFlySounds); break;
            }
        }

        public static bool IsTargetCloseEnough(Thing t)
        {
            if (t == null || ThingTargetIsCloseEnough == null) return false;
            return (int)ThingTargetIsCloseEnough.Invoke(t, null) > 0;
        }

        public static void SetArrowPos(Arrow a, int x, int y)
        {
            if (a == null) return;
            if (a.currentPos != null)
            {
                a.currentPos.x = x;
                a.currentPos.y = y;
            }
            else
            {
                a.currentPos = new V2Int(x, y);
            }
            a.CalculateVisualPos();
            a.UpdateTransformPosition();
        }

        public static void SetArrowPos(Arrow a, V2Int pos)
        {
            if (a == null || pos == null) return;
            SetArrowPos(a, pos.x, pos.y);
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