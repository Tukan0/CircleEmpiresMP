using System.Collections.Generic;
using CircleEmpiresMP.Protocol;
using UnityEngine;

namespace CircleEmpiresMP.Plugin
{
    public class ClientWorldSync
    {
        private readonly MultiplayerManager _mgr;
        private readonly List<uint> _interpKeys = new List<uint>();
        private float _visSweepTimer;

        public int ReceivedSnapshots { get; private set; }
        public int ReceivedAttacks { get; private set; }
        public int ReceivedArrows { get; private set; }
        public uint LastAppliedSeq { get; private set; }

        public ClientWorldSync(MultiplayerManager mgr)
        {
            _mgr = mgr;
        }

        public void Reset()
        {
            ReceivedSnapshots = 0;
            ReceivedAttacks = 0;
            ReceivedArrows = 0;
            LastAppliedSeq = 0;
            _visSweepTimer = 0f;
        }

        public Thing SpawnSyncedThing(General g, ThingSpawnData s)
        {
            if (g == null || s == null) return null;
            if (s.ThingTypeId < 0 || s.ThingTypeId >= g.manageContent.thingTypes.Count) return null;
            ThingType tt = g.manageContent.thingTypes[s.ThingTypeId];
            if (tt == null) return null;
            Circle c = (s.CircleIdx >= 0 && s.CircleIdx < g.circles.Count) ? g.circles[s.CircleIdx] : null;
            if (c == null)
            {
                c = g.CircleWithPoint(s.X, s.Y, 0) ?? g.ClosestCircleToPoint(s.X, s.Y);
            }
            if (c == null) return null;
            if (s.PlayerId < 0 || s.PlayerId >= g.players.Count) return null;
            Player p = g.players[s.PlayerId];
            if (p == null) return null;

            Thing existing = _mgr.Registry.GetThing(s.NetId);
            if (existing != null)
            {
                return existing;
            }

            WallPoint wp = null;
            if (s.WallArea >= 0 && c.wallPoints != null && s.WallArea < c.wallPoints.Count)
            {
                wp = c.wallPoints[s.WallArea];
            }

            using (NetSyncGuard.Enter())
            {
                Thing t = g.generateMap.CreateThing(s.X, s.Y, tt, c, p, wp, 1, 0, 0, 0);
                if (t == null) return null;

                t.permaId = (int)s.NetId;
                t.hp = s.Hp;
                t.hpMax = s.HpMax;
                t.xp = s.Xp;
                t.xpMax = s.XpMax;
                t.resourceAmountTotal = s.ResourceAmountTotal;
                t.coolDownMultiplier = 1000;
                GameReflect.SetThingPos(t, s.X, s.Y);
                ApplyExtraLives(t, s.ExtraLives);
                ApplyFacingAnim(t, s.FacingDir, s.AnimId);
                ApplyStatusFlags(t, g, s.StatusFlags);
                ApplyCarry(t, g, s.CarryTypeId, s.CarryAmount);
                if ((s.StatusFlags & ThingStatusFlags.Boss) != 0 && t.isBoss == 0)
                {
                    t.MakeBoss();
                }
                t.RefreshOwnerSprite();
                t.UpdateHealthBar();
                t.UpdateXpBar();

                if (c.isVisible == 0)
                {
                    t.HideVisual();
                }
                else
                {
                    t.ShowVisual();
                }

                _mgr.Registry.Register(s.NetId, t);
                return t;
            }
        }

        public void ApplyWorldDelta(WorldDeltaSnapshotPacket pkt)
        {
            General g = _mgr.GeneralRef;
            if (g == null || pkt == null) return;

            ReceivedSnapshots++;
            LastAppliedSeq = pkt.Seq;

            using (NetSyncGuard.Enter())
            {
                g.levelDuration = pkt.LevelDuration;
                g.isPaused = (g.levelIsFinished != 0 && pkt.IsPaused) ? 1 : 0;

                // 1. Circle deltas first so newly spawned things inherit correct circle visibility
                bool circlesChanged = false;
                for (int i = 0; i < pkt.CircleDeltas.Count; i++)
                {
                    CircleDeltaData cd = pkt.CircleDeltas[i];
                    if (cd.CircleIdx < 0 || cd.CircleIdx >= g.circles.Count) continue;
                    Circle c = g.circles[cd.CircleIdx];
                    if (c == null) continue;
                    if (cd.OwnerId >= 0 && cd.OwnerId < g.players.Count && c.owner != g.players[cd.OwnerId])
                    {
                        c.owner = g.players[cd.OwnerId];
                        if (c.flagFlag != null)
                        {
                            c.flagFlag.color = g.manageUI.playerColorsOpaque[c.owner.id];
                        }
                        if (c.circleBadge != null)
                        {
                            c.circleBadge.RefreshInfo();
                        }
                        circlesChanged = true;
                    }
                    ApplyClientCircleVisibility(g, c, cd.VisibleToClient, cd.EverDiscoveredByClient);
                }

                // 2. Spawns
                for (int i = 0; i < pkt.SpawnedThings.Count; i++)
                {
                    SpawnSyncedThing(g, pkt.SpawnedThings[i]);
                }

                // Adaptive interpolation timing based on measured arrival interval & jitter
                float interpDuration = _mgr.Stats != null
                    ? Mathf.Clamp(_mgr.Stats.AvgSnapIntervalSec + _mgr.Stats.JitterSec * 1.5f, 0.055f, 0.16f)
                    : 0.065f;
                float movingGrace = Mathf.Clamp(interpDuration * 1.8f, 0.14f, 0.30f);
                if (_mgr.Stats != null)
                {
                    _mgr.Stats.InterpDurationMs = Mathf.RoundToInt(interpDuration * 1000f);
                }

                // 3. Updates
                for (int i = 0; i < pkt.UpdatedThings.Count; i++)
                {
                    ThingDeltaData d = pkt.UpdatedThings[i];
                    Thing t = _mgr.Registry.GetThing(d.NetId);
                    if (t == null) continue;

                    if ((d.Mask & ThingDirtyFlags.CircleIdx) != 0 && d.CircleIdx >= 0 && d.CircleIdx < g.circles.Count)
                    {
                        Circle newC = g.circles[d.CircleIdx];
                        if (newC != null && t.circle != newC)
                        {
                            MoveThingToCircle(t, newC);
                        }
                    }

                    if ((d.Mask & ThingDirtyFlags.PlayerId) != 0 && d.PlayerId < g.players.Count)
                    {
                        Player newP = g.players[d.PlayerId];
                        if (newP != null && t.player != newP)
                        {
                            if (t.circle != null) t.circle.RemoveThing(t);
                            if (t.player != null)
                            {
                                t.player.things.Remove(t);
                                if (t.thingType != null && t.thingType.id < t.player.thingsOfType.Count)
                                    t.player.thingsOfType[t.thingType.id] = Mathf.Max(0, t.player.thingsOfType[t.thingType.id] - 1);
                            }
                            t.player = newP;
                            if (!newP.things.Contains(t)) newP.things.Add(t);
                            if (t.thingType != null && t.thingType.id < newP.thingsOfType.Count)
                                newP.thingsOfType[t.thingType.id]++;
                            if (t.circle != null && !t.circle.things.Contains(t)) t.circle.AddThing(t);
                            t.RefreshOwnerSprite();
                            t.UpdateHealthBar();
                        }
                    }

                    if ((d.Mask & ThingDirtyFlags.Pos) != 0)
                    {
                        int curX = t.currentPos != null ? t.currentPos.x : d.X;
                        int curY = t.currentPos != null ? t.currentPos.y : d.Y;
                        int dist = V2Int.Distance(new V2Int(curX, curY), new V2Int(d.X, d.Y));
                        if (dist > 3000 || (t.thingType != null && t.thingType.isMobile <= 0) || (t.circle != null && t.circle.isVisible == 0))
                        {
                            _mgr.Registry.Interps.Remove(d.NetId);
                            GameReflect.SetThingPos(t, d.X, d.Y);
                        }
                        else if (dist > 0)
                        {
                            _mgr.Registry.Interps[d.NetId] = new InterpState
                            {
                                StartX = curX,
                                StartY = curY,
                                TargetX = d.X,
                                TargetY = d.Y,
                                Elapsed = 0f,
                                Duration = interpDuration,
                                MovingGrace = movingGrace
                            };
                        }
                    }

                    // Enforce authoritative visual visibility invariant strictly from Host circle state (+ nearby flying Toucans)
                    if (t.circle != null)
                    {
                        bool show = t.circle.isVisible > 0 || _mgr.Session.IsLocalSpectator;
                        if (!show && FlyingToucanSystem.IsFlyingToucan(t))
                        {
                            show = FlyingToucanSystem.IsEnemyBirdVisibleToViewer(g, t, idx => idx >= 0 && idx < g.circles.Count && g.circles[idx] != null && g.circles[idx].isVisible > 0);
                        }
                        if (show) t.ShowVisual();
                        else t.HideVisual();
                    }

                    if ((d.Mask & ThingDirtyFlags.Hp) != 0)
                    {
                        bool tookDmg = d.Hp < t.hp;
                        t.hp = d.Hp;
                        t.hpMax = d.HpMax;
                        t.UpdateHealthBar();
                        if (tookDmg && t.circle != null && t.circle.isVisible > 0)
                        {
                            GameReflect.FlashDamage(t);
                        }
                    }

                    if ((d.Mask & ThingDirtyFlags.Xp) != 0)
                    {
                        t.xp = d.Xp;
                        t.xpMax = d.XpMax;
                        t.UpdateXpBar();
                    }

                    if ((d.Mask & ThingDirtyFlags.FacingAnim) != 0)
                    {
                        // Don't interrupt an active local attack swing unless Host explicitly sets attacking
                        if (d.AnimId == ThingAnimIds.Attacking || t.manualAnimation != "attacking")
                        {
                            ApplyFacingAnim(t, d.FacingDir, d.AnimId);
                        }
                        else if (t.spriteRenderer != null)
                        {
                            t.spriteRenderer.flipX = d.FacingDir < 0;
                        }
                    }

                    if ((d.Mask & ThingDirtyFlags.Status) != 0)
                    {
                        ApplyStatusFlags(t, g, d.StatusFlags);
                    }

                    if ((d.Mask & ThingDirtyFlags.Carry) != 0)
                    {
                        ApplyCarry(t, g, d.CarryTypeId, d.CarryAmount);
                    }

                    if ((d.Mask & ThingDirtyFlags.Extra) != 0)
                    {
                        ApplyExtraLives(t, d.ExtraLives);
                        t.resourceAmountTotal = d.ResourceAmountTotal;
                    }
                }

                // 4. Destroyed entities
                for (int i = 0; i < pkt.DestroyedNetIds.Count; i++)
                {
                    DestroySyncedThing(g, pkt.DestroyedNetIds[i]);
                }

                // 5. Economy
                if (pkt.ClientEconomy != null)
                {
                    ApplyEconomyData(g, pkt.ClientEconomy);
                }

                if (circlesChanged)
                {
                    g.RefreshPlayerCircles();
                }

                // 6. Attack visual events (melee swings, ranged launches, hit/launch SFX)
                for (int i = 0; i < pkt.Attacks.Count; i++)
                {
                    AttackVisualEvent av = pkt.Attacks[i];
                    ReceivedAttacks++;
                    Thing attacker = _mgr.Registry.GetThing(av.AttackerNetId);
                    if (attacker == null) continue;
                    Thing target = av.TargetNetId > 0 ? _mgr.Registry.GetThing(av.TargetNetId) : null;

                    bool attackerVis = attacker.circle != null && attacker.circle.isVisible > 0;
                    bool targetVis = target != null && target.circle != null && target.circle.isVisible > 0;
                    if (!attackerVis && !targetVis) continue;

                    if (target != null && target.currentPos != null && attacker.currentPos != null && attacker.spriteRenderer != null)
                    {
                        int dx = target.currentPos.x - attacker.currentPos.x;
                        if (dx != 0) attacker.spriteRenderer.flipX = dx < 0;
                    }

                    attacker.coolDownMultiplier = 1000;
                    if (attacker.thingType != null && attacker.thingType.spritesAttacking != null && attacker.thingType.spritesAttacking.Count > 0)
                    {
                        int startFrame = Mathf.Clamp(attacker.thingType.actualAttackFrame, 0, attacker.thingType.spritesAttacking.Count - 1);
                        GameReflect.SetManualAnim(attacker, "attacking", startFrame);
                        attacker.timeBeforeNextFrame = Mathf.Clamp(attacker.timeBeforeNextFrame, 25, 250);
                    }

                    if (attacker.thingType != null)
                    {
                        if (attacker.thingType.range <= g.meleeRange && target != null)
                        {
                            GameReflect.PlayHitSound(attacker, target);
                        }
                        else if (attacker.thingType.range > g.meleeRange)
                        {
                            GameReflect.PlayRangedLaunchSound(attacker);
                        }
                    }
                }

                // 7. Cosmetic arrows & magic/dragon projectiles
                for (int i = 0; i < pkt.Arrows.Count; i++)
                {
                    ArrowVisualEvent av = pkt.Arrows[i];
                    if (av.ThingTypeId < 0 || av.ThingTypeId >= g.manageContent.thingTypes.Count) continue;
                    ThingType tt = g.manageContent.thingTypes[av.ThingTypeId];
                    if (tt == null || (tt.arrowSprite == null && tt.arrowParticles == 0)) continue;
                    Circle startC = g.CircleWithPoint(av.StartX, av.StartY, 0) ?? g.ClosestCircleToPoint(av.StartX, av.StartY);
                    Circle endC = g.CircleWithPoint(av.EndX, av.EndY, 0) ?? g.ClosestCircleToPoint(av.EndX, av.EndY);
                    if ((startC == null || startC.isVisible == 0) && (endC == null || endC.isVisible == 0)) continue;
                    Circle spawnC = startC ?? endC;
                    V2Int sp = new V2Int(av.StartX, av.StartY);
                    V2Int ep = new V2Int(av.EndX, av.EndY);
                    Arrow arrow = g.generateMap.CreateArrow(null, sp, tt, spawnC, g.locallyControlledPlayer, null, 0, 0, null, null, 0, ep);
                    if (arrow != null)
                    {
                        arrow.targetPos = ep;
                        if (arrow.visual != null) arrow.visual.SetActive(spawnC.isVisible > 0);
                        arrow.UpdateTransformPosition();
                        ReceivedArrows++;
                    }
                }
            }
        }

        private static void MoveThingToCircle(Thing t, Circle newC)
        {
            if (t == null || newC == null || t.circle == newC) return;
            if (t.circle != null) t.circle.RemoveThing(t);
            t.circle = newC;
            if (!newC.things.Contains(t)) newC.AddThing(t);
            if (newC.isVisible == 0) t.HideVisual();
            else t.ShowVisual();
        }

        public void UpdateInterpolation(float dt)
        {
            if (!_mgr.Session.IsClientInMatch) return;

            General g = _mgr.GeneralRef;
            if (g != null)
            {
                _visSweepTimer += dt;
                if (_visSweepTimer >= 1.0f)
                {
                    _visSweepTimer = 0f;
                    EnforceVisibilityInvariant(g);
                }
                // Continuously animate airborne flying Toucans at 60 FPS even while hovering
                if (g.allThings != null)
                {
                    for (int bi = 0; bi < g.allThings.Count; bi++)
                    {
                        Thing bt = g.allThings[bi];
                        if (bt != null && bt.hasBeenDestroyed == 0 && FlyingToucanSystem.IsFlyingToucan(bt))
                        {
                            FlyingToucanSystem.UpdateAirborneVisual(bt);
                        }
                    }
                }
            }

            if (_mgr.Registry.Interps.Count == 0) return;

            _interpKeys.Clear();
            foreach (uint id in _mgr.Registry.Interps.Keys)
            {
                _interpKeys.Add(id);
            }

            for (int i = 0; i < _interpKeys.Count; i++)
            {
                uint netId = _interpKeys[i];
                Thing t = _mgr.Registry.GetThing(netId);
                if (t == null || t.currentPos == null)
                {
                    _mgr.Registry.Interps.Remove(netId);
                    continue;
                }

                InterpState st = _mgr.Registry.Interps[netId];
                st.Elapsed += dt;
                float u = st.Duration > 0.001f ? Mathf.Clamp01(st.Elapsed / st.Duration) : 1f;
                int nx = st.StartX + Mathf.RoundToInt((st.TargetX - st.StartX) * u);
                int ny = st.StartY + Mathf.RoundToInt((st.TargetY - st.StartY) * u);
                int dx = st.TargetX - st.StartX;
                int dy = st.TargetY - st.StartY;

                GameReflect.SetThingPos(t, nx, ny);
                if (dx != 0 && t.spriteRenderer != null)
                {
                    t.spriteRenderer.flipX = dx < 0;
                }

                if (u < 1f)
                {
                    t.hspeed = dx;
                    t.vspeed = dy;
                    _mgr.Registry.Interps[netId] = st;
                }
                else
                {
                    st.MovingGrace -= dt;
                    if (st.MovingGrace > 0f)
                    {
                        // Keep walk animation active between snapshots to eliminate Idle/Walk flicker
                        t.hspeed = (dx != 0 || dy != 0) ? dx : 1;
                        t.vspeed = dy;
                        _mgr.Registry.Interps[netId] = st;
                    }
                    else
                    {
                        t.hspeed = 0;
                        t.vspeed = 0;
                        _mgr.Registry.Interps.Remove(netId);
                    }
                }
                // NOTE: Host is authoritative for CircleIdx; never hijack t.circle during client interpolation
                // (prevents units near circle borders from turning permanently invisible inside hidden circles).
            }
        }

        private void EnforceVisibilityInvariant(General g)
        {
            if (g == null || g.allThings == null) return;
            bool spectating = _mgr.Session.IsLocalSpectator;
            for (int i = 0; i < g.allThings.Count; i++)
            {
                Thing t = g.allThings[i];
                if (t == null || t.hasBeenDestroyed > 0 || t.circle == null) continue;
                bool shouldShow = spectating || t.circle.isVisible > 0;
                if (!shouldShow && FlyingToucanSystem.IsFlyingToucan(t))
                {
                    shouldShow = FlyingToucanSystem.IsEnemyBirdVisibleToViewer(g, t, idx => idx >= 0 && idx < g.circles.Count && g.circles[idx] != null && g.circles[idx].isVisible > 0);
                }
                if (shouldShow)
                {
                    if (t.visualGroup != null && !t.visualGroup.activeSelf) t.ShowVisual();
                }
                else
                {
                    if (t.visualGroup != null && t.visualGroup.activeSelf) t.HideVisual();
                }
            }
        }

        public void DestroySyncedThing(General g, uint netId)
        {
            Thing t = _mgr.Registry.GetThing(netId);
            _mgr.Registry.Unregister(netId);
            if (t == null) return;

            t.hasBeenDestroyed = 1;
            if (g.manageUI != null)
            {
                g.manageUI.selectedThings.Remove(t);
            }
            if (t.player != null)
            {
                t.player.netSelectedThings.Remove(t);
                t.player.things.Remove(t);
                if (t.thingType != null && t.thingType.id >= 0 && t.thingType.id < t.player.thingsOfType.Count)
                {
                    t.player.thingsOfType[t.thingType.id] = Mathf.Max(0, t.player.thingsOfType[t.thingType.id] - 1);
                }
            }
            if (t.wallPoint != null && t.wallPoint.thing == t)
            {
                t.wallPoint.thing = null;
            }
            if (t.circle != null)
            {
                t.circle.RemoveThing(t);
            }
            if (t.extraLives > 0)
            {
                t.LooseExtraLives(t.extraLives);
            }
            g.allThings.Remove(t);
            Object.Destroy(t.gameObject);
        }

        private static void ApplyExtraLives(Thing t, int targetLives)
        {
            if (t == null) return;
            if (targetLives < 0) targetLives = 0;
            int diff = targetLives - t.extraLives;
            if (diff > 0)
            {
                V2Int pos = t.currentPos ?? new V2Int(0, 0);
                t.GetExtraLives(diff, pos);
            }
            else if (diff < 0)
            {
                t.LooseExtraLives(-diff);
            }
        }

        public void ApplyClientCircleVisibility(General g, Circle c, bool visible, bool everDiscovered)
        {
            if (c == null) return;
            c.hasEverBeenDiscovered = everDiscovered ? 1 : 0;
            if (visible || _mgr.Session.IsLocalSpectator)
            {
                if (c.isVisible == 0)
                {
                    c.isVisible = 1;
                    c.ShowVisualsOfCirclesAndCircleThings();
                    if (c.circleBadge == null && g.manageUI != null)
                    {
                        c.circleBadge = g.manageUI.CreateCircleBadge(c);
                    }
                }
                else if (c.circleBadge != null)
                {
                    c.circleBadge.RefreshInfo();
                }
                if (c.things != null)
                {
                    for (int i = 0; i < c.things.Count; i++)
                    {
                        Thing ct = c.things[i];
                        if (ct != null && ct.hasBeenDestroyed == 0 && ct.visualGroup != null && !ct.visualGroup.activeSelf)
                        {
                            ct.ShowVisual();
                        }
                    }
                }
            }
            else
            {
                if (c.isVisible != 0)
                {
                    c.UnDiscover();
                }
                else
                {
                    if (c.visualCircle != null) c.visualCircle.SetActive(false);
                    if (c.visualBase != null) c.visualBase.SetActive(false);
                    if (c.visualCircleDetail != null) c.visualCircleDetail.SetActive(false);
                    if (c.visualConnectionRight != null) c.visualConnectionRight.SetActive(false);
                    if (c.visualConnectionUp != null) c.visualConnectionUp.SetActive(false);
                    if (c.visualConnectionLeft != null) c.visualConnectionLeft.SetActive(false);
                    if (c.visualConnectionDown != null) c.visualConnectionDown.SetActive(false);
                    if (c.notDiscoveredMark != null) c.notDiscoveredMark.SetActive(true);
                    if (c.cloudsGroup != null) c.cloudsGroup.SetActive(false);
                    if (c.flagGroup != null) c.flagGroup.SetActive(false);
                    if (c.propsGroup != null) c.propsGroup.SetActive(false);
                    for (int i = 0; i < c.things.Count; i++)
                    {
                        if (c.things[i] != null) c.things[i].HideVisual();
                    }
                }
            }
        }

        public static void ApplyEconomyData(General g, PlayerEconomyData eco)
        {
            if (g == null || eco == null) return;
            if (eco.PlayerId < 0 || eco.PlayerId >= g.players.Count) return;
            Player p = g.players[eco.PlayerId];
            if (p == null) return;

            CopyInto(p.resources, eco.Resources);
            CopyInto(p.resourcesHarvestedEver, eco.ResourcesHarvestedEver);
            bool unlocksChanged = CopyIntoDetectChange(p.techTypeIsResearched, eco.TechResearched);
            unlocksChanged |= CopyIntoDetectChange(p.techTypeIsLocked, eco.TechLocked);
            unlocksChanged |= CopyIntoDetectChange(p.thingTypeIsLocked, eco.ThingLocked);
            CopyInto(p.thingTypeHasBeenBuilt, eco.ThingBuilt);

            if (g.manageUI != null)
            {
                g.manageUI.UpdateResourceShowing();
                if (unlocksChanged && p == g.locallyControlledPlayer)
                {
                    g.manageUI.SwitchToButtonsGroup(g.manageUI.activeButtonsGroup, g.manageUI.activeButtonsGroupOwner);
                }
            }
        }

        private static void CopyInto(List<int> dst, int[] src)
        {
            if (dst == null || src == null) return;
            int n = Mathf.Min(dst.Count, src.Length);
            for (int i = 0; i < n; i++) dst[i] = src[i];
        }

        private static bool CopyIntoDetectChange(List<int> dst, int[] src)
        {
            if (dst == null || src == null) return false;
            bool changed = false;
            int n = Mathf.Min(dst.Count, src.Length);
            for (int i = 0; i < n; i++)
            {
                if (dst[i] != src[i])
                {
                    dst[i] = src[i];
                    changed = true;
                }
            }
            return changed;
        }

        private static void ApplyFacingAnim(Thing t, sbyte facing, byte anim)
        {
            if (t.spriteRenderer != null) t.spriteRenderer.flipX = facing < 0;
            string animStr = ThingAnimIds.ToString(anim);
            if (t.manualAnimation != animStr)
            {
                GameReflect.SetManualAnim(t, animStr, 0);
            }
        }

        private static void ApplyStatusFlags(Thing t, General g, byte flags)
        {
            bool poison = (flags & ThingStatusFlags.Poisoned) != 0;
            bool burn = (flags & ThingStatusFlags.Burning) != 0;
            bool freeze = (flags & ThingStatusFlags.Frozen) != 0;
            bool stun = (flags & ThingStatusFlags.Stunned) != 0;
            bool sleep = (flags & ThingStatusFlags.Sleeping) != 0;

            if (poison && t.poisonDuration <= 0) t.ApplyPoison(10000, 0, null);
            else if (!poison && t.poisonDuration > 0) t.RemovePoison();

            if (burn && t.burnDuration <= 0) t.ApplyBurn(10000, 0, null);
            else if (!burn && t.burnDuration > 0) t.RemoveBurn();

            if (freeze && t.freezeDuration <= 0) t.ApplyFreeze(10000, 1000, null);
            else if (!freeze && t.freezeDuration > 0) t.RemoveFreeze();

            if (stun && t.stunDuration <= 0) t.ApplyStun(10000, null);
            else if (!stun && t.stunDuration > 0) t.RemoveStun();

            t.sleepingUntil = sleep ? g.levelDuration + 99999 : -1;
        }

        private static void ApplyCarry(Thing t, General g, int carryTypeId, int carryAmount)
        {
            if (carryAmount > 0 && carryTypeId >= 0 && carryTypeId < g.manageContent.thingTypes.Count)
            {
                ThingType ctt = g.manageContent.thingTypes[carryTypeId];
                if (ctt != null)
                {
                    t.carringResourceThingType = ctt;
                    t.carringResourceType = ctt.resourceType;
                    t.carringResourceAmount = carryAmount;
                    t.ShowCarringResource(ctt.sprite);
                    return;
                }
            }
            if (t.carringResourceAmount > 0)
            {
                t.carringResourceAmount = 0;
                GameReflect.HideCarry(t);
            }
        }
    }
}
