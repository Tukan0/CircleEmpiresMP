using System.Collections.Generic;
using CircleEmpiresMP.Protocol;
using UnityEngine;

namespace CircleEmpiresMP.Plugin
{
    public class HostWorldSync
    {
        private struct ThingCache
        {
            public int X, Y;
            public int Hp, HpMax;
            public int Xp, XpMax;
            public byte PlayerId;
            public short CircleIdx;
            public sbyte FacingDir;
            public byte AnimId;
            public byte StatusFlags;
            public int CarryTypeId;
            public int CarryAmount;
            public short ExtraLives;
            public int ResourceAmountTotal;
        }

        private struct CircleCache
        {
            public int OwnerId;
            public bool Visible;
            public bool EverDiscovered;
        }

        private struct TickThingEntry
        {
            public Thing Thing;
            public uint NetId;
            public int CircleIdx;
            public ThingCache Cache;
        }

        private sealed class PeerSyncSession
        {
            public int PeerId;
            public int PlayerId;
            public HostFogTracker FogTracker = new HostFogTracker();
            public readonly Dictionary<uint, ThingCache> ThingCache = new Dictionary<uint, ThingCache>();
            public CircleCache[] CircleCache = new CircleCache[0];
            public PlayerEconomyData EcoCache;
            public readonly List<ArrowVisualEvent> PendingArrows = new List<ArrowVisualEvent>();
            public readonly List<AttackVisualEvent> PendingAttacks = new List<AttackVisualEvent>();
            public readonly HashSet<int> NewlyRevealedCircles = new HashSet<int>();
            public uint Seq;
            public bool Initialized;
        }

        private readonly MultiplayerManager _mgr;
        private readonly Dictionary<int, PeerSyncSession> _peers = new Dictionary<int, PeerSyncSession>();
        private readonly Dictionary<Circle, int> _circleToIdx = new Dictionary<Circle, int>();
        private readonly List<TickThingEntry> _tickThings = new List<TickThingEntry>(512);
        private readonly HashSet<uint> _seenThisTick = new HashSet<uint>();
        private readonly List<uint> _removedIds = new List<uint>();

        private float _snapshotAccum;
        private float _timeSinceLastSend;

        public uint LastSeq
        {
            get
            {
                uint max = 0;
                foreach (PeerSyncSession ps in _peers.Values)
                {
                    if (ps.Seq > max) max = ps.Seq;
                }
                return max;
            }
        }

        public HostWorldSync(MultiplayerManager mgr)
        {
            _mgr = mgr;
        }

        public void Reset()
        {
            _peers.Clear();
            _circleToIdx.Clear();
            _tickThings.Clear();
            _seenThisTick.Clear();
            _removedIds.Clear();
            _snapshotAccum = 0f;
            _timeSinceLastSend = 0f;
        }

        public void RemovePeer(int peerId)
        {
            _peers.Remove(peerId);
        }

        public void PrimePeerFromStartSnapshot(int peerId, int playerId, General g, MatchStartSnapshotPacket startSnap, HostFogTracker initialFog)
        {
            int cCount = g.circles.Count;
            if (_circleToIdx.Count != cCount)
            {
                _circleToIdx.Clear();
                for (int i = 0; i < cCount; i++)
                {
                    if (g.circles[i] != null) _circleToIdx[g.circles[i]] = i;
                }
            }

            PeerSyncSession ps = new PeerSyncSession
            {
                PeerId = peerId,
                PlayerId = playerId,
                FogTracker = initialFog ?? new HostFogTracker(),
                CircleCache = new CircleCache[cCount],
                EcoCache = CloneEco(startSnap.ClientEconomy),
                Initialized = true
            };

            for (int i = 0; i < startSnap.Circles.Count && i < cCount; i++)
            {
                CircleInitData ci = startSnap.Circles[i];
                ps.CircleCache[i] = new CircleCache
                {
                    OwnerId = ci.OwnerId,
                    Visible = ci.VisibleToClient,
                    EverDiscovered = ci.EverDiscoveredByClient
                };
            }

            for (int i = 0; i < startSnap.InitialThings.Count; i++)
            {
                ThingSpawnData ts = startSnap.InitialThings[i];
                ps.ThingCache[ts.NetId] = new ThingCache
                {
                    X = ts.X,
                    Y = ts.Y,
                    Hp = ts.Hp,
                    HpMax = ts.HpMax,
                    Xp = ts.Xp,
                    XpMax = ts.XpMax,
                    PlayerId = (byte)ts.PlayerId,
                    CircleIdx = (short)ts.CircleIdx,
                    FacingDir = ts.FacingDir,
                    AnimId = ts.AnimId,
                    StatusFlags = ts.StatusFlags,
                    CarryTypeId = ts.CarryTypeId,
                    CarryAmount = ts.CarryAmount,
                    ExtraLives = (short)ts.ExtraLives,
                    ResourceAmountTotal = ts.ResourceAmountTotal
                };
            }

            _peers[peerId] = ps;
        }

        public void QueueArrowEvent(ThingType tt, V2Int startPos, V2Int endPos, Circle startCircle = null, Circle endCircle = null)
        {
            if (_peers.Count == 0 || tt == null || startPos == null || endPos == null) return;
            int sIdx = GetCircleIndex(startCircle);
            int eIdx = GetCircleIndex(endCircle);
            ArrowVisualEvent ev = new ArrowVisualEvent
            {
                ThingTypeId = tt.id,
                StartX = startPos.x,
                StartY = startPos.y,
                EndX = endPos.x,
                EndY = endPos.y
            };
            foreach (PeerSyncSession ps in _peers.Values)
            {
                if (!ps.Initialized || ps.PendingArrows.Count >= 50) continue;
                if (sIdx >= 0 && !ps.FogTracker.IsVisible(sIdx) && (eIdx < 0 || !ps.FogTracker.IsVisible(eIdx)))
                {
                    continue;
                }
                ps.PendingArrows.Add(ev);
            }
        }

        public void QueueAttackEvent(Thing attacker, Thing target)
        {
            if (_peers.Count == 0 || attacker == null || attacker.permaId <= 0) return;
            int cIdx = GetCircleIndex(attacker.circle);
            int tIdx = target != null ? GetCircleIndex(target.circle) : -1;
            AttackVisualEvent ev = new AttackVisualEvent
            {
                AttackerNetId = (uint)attacker.permaId,
                TargetNetId = (target != null && target.permaId > 0) ? (uint)target.permaId : 0u
            };
            foreach (PeerSyncSession ps in _peers.Values)
            {
                if (!ps.Initialized || ps.PendingAttacks.Count >= 60) continue;
                if (cIdx >= 0 && !ps.FogTracker.IsVisible(cIdx) && (tIdx < 0 || !ps.FogTracker.IsVisible(tIdx))) continue;
                ps.PendingAttacks.Add(ev);
            }
        }

        public void ForceSendImmediate()
        {
            if (_timeSinceLastSend >= 0.016f)
            {
                _snapshotAccum = ProtocolConstants.SnapshotIntervalSeconds;
            }
        }

        private int GetCircleIndex(Circle c)
        {
            if (c == null) return -1;
            int idx;
            if (_circleToIdx.TryGetValue(c, out idx)) return idx;
            General g = _mgr.GeneralRef;
            if (g != null && g.circles != null)
            {
                idx = g.circles.IndexOf(c);
                if (idx >= 0) _circleToIdx[c] = idx;
                return idx;
            }
            return -1;
        }

        public void Update(float unscaledDt)
        {
            if (_peers.Count == 0 || !_mgr.Session.IsHostInMatch || !_mgr.Session.PeerConnected) return;
            General g = _mgr.GeneralRef;
            if (g == null) return;

            _snapshotAccum += unscaledDt;
            _timeSinceLastSend += unscaledDt;
            if (_snapshotAccum < ProtocolConstants.SnapshotIntervalSeconds) return;

            int deltaMs = Mathf.RoundToInt(_timeSinceLastSend * 1000f);
            _snapshotAccum = 0f;
            _timeSinceLastSend = 0f;

            // Shared circle index table
            if (_circleToIdx.Count != g.circles.Count)
            {
                _circleToIdx.Clear();
                for (int i = 0; i < g.circles.Count; i++)
                {
                    if (g.circles[i] != null) _circleToIdx[g.circles[i]] = i;
                }
            }

            // Single shared scan of allThings for all connected clients
            _tickThings.Clear();
            _seenThisTick.Clear();
            for (int i = 0; i < g.allThings.Count; i++)
            {
                Thing t = g.allThings[i];
                if (t == null || t.hasBeenDestroyed > 0 || t.permaId <= 0) continue;
                uint netId = (uint)t.permaId;
                _seenThisTick.Add(netId);

                int cIdx = GetCircleIndex(t.circle);
                if (cIdx < 0 && t.currentPos != null)
                {
                    Circle fallback = g.CircleWithPoint(t.currentPos.x, t.currentPos.y, 0) ?? g.ClosestCircleToPoint(t.currentPos.x, t.currentPos.y);
                    if (fallback != null) cIdx = GetCircleIndex(fallback);
                }
                _tickThings.Add(new TickThingEntry
                {
                    Thing = t,
                    NetId = netId,
                    CircleIdx = cIdx,
                    Cache = BuildThingCache(g, t, cIdx)
                });
            }

            MpMode mode = _mgr.Session.CurrentMode;
            foreach (PeerSyncSession ps in _peers.Values)
            {
                if (!ps.Initialized) continue;

                // Per-peer backpressure so one slow/stalled VPN client never blocks the others
                if (_mgr.Transport != null && _mgr.Transport.GetPeerOutgoingQueueCount(ps.PeerId) >= 6)
                {
                    continue;
                }

                SendDeltaToPeer(g, mode, ps, deltaMs);
            }
        }

        private void SendDeltaToPeer(General g, MpMode mode, PeerSyncSession ps, int deltaMs)
        {
            bool spectating = _mgr.Session.IsPlayerEliminated(ps.PlayerId);
            ps.FogTracker.Update(g, mode, ps.PlayerId, deltaMs, spectating);

            uint seq = ++ps.Seq;
            WorldDeltaSnapshotPacket pkt = new WorldDeltaSnapshotPacket
            {
                Seq = seq,
                LevelDuration = g.levelDuration,
                IsPaused = g.isPaused > 0,
                LastProcessedCmdSeq = _mgr.CmdHandler.GetLastProcessedCmdSeq(ps.PeerId)
            };

            // 1. Circles
            ps.NewlyRevealedCircles.Clear();
            int visCircleCount = 0;
            if (ps.CircleCache.Length != g.circles.Count)
            {
                ps.CircleCache = new CircleCache[g.circles.Count];
            }
            for (int i = 0; i < g.circles.Count; i++)
            {
                Circle c = g.circles[i];
                if (c == null) continue;
                int ownerId = c.owner != null ? c.owner.id : 0;
                bool vis = ps.FogTracker.IsVisible(i);
                if (vis) visCircleCount++;
                bool ever = ps.FogTracker.IsEverDiscovered(i);
                if (vis && !ps.CircleCache[i].Visible)
                {
                    ps.NewlyRevealedCircles.Add(i);
                }
                if (ownerId != ps.CircleCache[i].OwnerId || vis != ps.CircleCache[i].Visible || ever != ps.CircleCache[i].EverDiscovered)
                {
                    ps.CircleCache[i] = new CircleCache { OwnerId = ownerId, Visible = vis, EverDiscovered = ever };
                    pkt.CircleDeltas.Add(new CircleDeltaData
                    {
                        CircleIdx = i,
                        OwnerId = ownerId,
                        VisibleToClient = vis,
                        EverDiscoveredByClient = ever
                    });
                }
            }

            // 2. Entities tailored to this peer's Fog of War
            for (int i = 0; i < _tickThings.Count; i++)
            {
                TickThingEntry entry = _tickThings[i];
                uint netId = entry.NetId;
                int cIdx = entry.CircleIdx;
                ThingCache cur = entry.Cache;
                ThingCache prev;
                if (!ps.ThingCache.TryGetValue(netId, out prev))
                {
                    ps.ThingCache[netId] = cur;
                    pkt.SpawnedThings.Add(BuildSpawnData(g, entry.Thing, cur, netId));
                }
                else
                {
                    bool isVisible = cIdx >= 0 && ps.FogTracker.IsVisible(cIdx);
                    if (!isVisible && FlyingToucanSystem.IsFlyingToucan(entry.Thing))
                    {
                        isVisible = FlyingToucanSystem.IsEnemyBirdVisibleToViewer(g, entry.Thing, ps.FogTracker.IsVisible);
                    }
                    bool justRevealed = cIdx >= 0 && ps.NewlyRevealedCircles.Contains(cIdx);

                    ushort mask = 0;
                    if (cur.PlayerId != prev.PlayerId) mask |= ThingDirtyFlags.PlayerId;
                    if (cur.CircleIdx != prev.CircleIdx) mask |= ThingDirtyFlags.CircleIdx;

                    if (justRevealed)
                    {
                        mask |= ThingDirtyFlags.Pos | ThingDirtyFlags.FacingAnim | ThingDirtyFlags.Hp | ThingDirtyFlags.Xp | ThingDirtyFlags.Status | ThingDirtyFlags.Carry | ThingDirtyFlags.Extra;
                    }
                    else if (isVisible)
                    {
                        if (Mathf.Abs(cur.X - prev.X) >= 8 || Mathf.Abs(cur.Y - prev.Y) >= 8 || cur.AnimId != prev.AnimId)
                        {
                            if (cur.X != prev.X || cur.Y != prev.Y) mask |= ThingDirtyFlags.Pos;
                        }
                        if (cur.FacingDir != prev.FacingDir || cur.AnimId != prev.AnimId) mask |= ThingDirtyFlags.FacingAnim;
                        if (cur.Hp != prev.Hp || cur.HpMax != prev.HpMax) mask |= ThingDirtyFlags.Hp;
                        if (cur.Xp != prev.Xp || cur.XpMax != prev.XpMax) mask |= ThingDirtyFlags.Xp;
                        if (cur.StatusFlags != prev.StatusFlags) mask |= ThingDirtyFlags.Status;
                        if (cur.CarryTypeId != prev.CarryTypeId || cur.CarryAmount != prev.CarryAmount) mask |= ThingDirtyFlags.Carry;
                        if (cur.ExtraLives != prev.ExtraLives || cur.ResourceAmountTotal != prev.ResourceAmountTotal) mask |= ThingDirtyFlags.Extra;
                    }

                    if (mask != 0)
                    {
                        if ((mask & ThingDirtyFlags.Pos) != 0) { prev.X = cur.X; prev.Y = cur.Y; }
                        if ((mask & ThingDirtyFlags.FacingAnim) != 0) { prev.FacingDir = cur.FacingDir; prev.AnimId = cur.AnimId; }
                        if ((mask & ThingDirtyFlags.Hp) != 0) { prev.Hp = cur.Hp; prev.HpMax = cur.HpMax; }
                        if ((mask & ThingDirtyFlags.Xp) != 0) { prev.Xp = cur.Xp; prev.XpMax = cur.XpMax; }
                        if ((mask & ThingDirtyFlags.PlayerId) != 0) { prev.PlayerId = cur.PlayerId; }
                        if ((mask & ThingDirtyFlags.CircleIdx) != 0) { prev.CircleIdx = cur.CircleIdx; }
                        if ((mask & ThingDirtyFlags.Status) != 0) { prev.StatusFlags = cur.StatusFlags; }
                        if ((mask & ThingDirtyFlags.Carry) != 0) { prev.CarryTypeId = cur.CarryTypeId; prev.CarryAmount = cur.CarryAmount; }
                        if ((mask & ThingDirtyFlags.Extra) != 0) { prev.ExtraLives = cur.ExtraLives; prev.ResourceAmountTotal = cur.ResourceAmountTotal; }
                        ps.ThingCache[netId] = prev;

                        pkt.UpdatedThings.Add(new ThingDeltaData
                        {
                            NetId = netId,
                            Mask = mask,
                            X = cur.X,
                            Y = cur.Y,
                            Hp = cur.Hp,
                            HpMax = cur.HpMax,
                            Xp = cur.Xp,
                            XpMax = cur.XpMax,
                            PlayerId = cur.PlayerId,
                            CircleIdx = cur.CircleIdx,
                            FacingDir = cur.FacingDir,
                            AnimId = cur.AnimId,
                            StatusFlags = cur.StatusFlags,
                            CarryTypeId = cur.CarryTypeId,
                            CarryAmount = cur.CarryAmount,
                            ExtraLives = cur.ExtraLives,
                            ResourceAmountTotal = cur.ResourceAmountTotal
                        });
                    }
                }
            }

            _removedIds.Clear();
            foreach (uint cachedId in ps.ThingCache.Keys)
            {
                if (!_seenThisTick.Contains(cachedId)) _removedIds.Add(cachedId);
            }
            for (int i = 0; i < _removedIds.Count; i++)
            {
                ps.ThingCache.Remove(_removedIds[i]);
                pkt.DestroyedNetIds.Add(_removedIds[i]);
            }

            // 3. Economy for this peer's player ID
            int cid = ps.PlayerId;
            if (cid >= 0 && cid < g.players.Count && g.players[cid] != null)
            {
                PlayerEconomyData curEco = BuildEconomyData(g.players[cid]);
                if (!EcoEqual(ps.EcoCache, curEco))
                {
                    pkt.ClientEconomy = BuildEconomyDelta(ps.EcoCache, curEco);
                    ps.EcoCache = CloneEco(curEco);
                }
            }

            // 4. Visual Events
            if (ps.PendingArrows.Count > 0)
            {
                pkt.Arrows.AddRange(ps.PendingArrows);
                ps.PendingArrows.Clear();
            }
            if (ps.PendingAttacks.Count > 0)
            {
                pkt.Attacks.AddRange(ps.PendingAttacks);
                ps.PendingAttacks.Clear();
            }

            byte[] payload = pkt.ToBytes();
            _mgr.Transport.SendTo(ps.PeerId, PacketType.WorldDeltaSnapshot, payload);
            if (_mgr.Stats != null)
            {
                _mgr.Stats.RecordHostSnapshot(payload.Length, pkt.UpdatedThings.Count, pkt.SpawnedThings.Count, pkt.DestroyedNetIds.Count, visCircleCount, g.circles.Count, pkt.Arrows.Count, pkt.Attacks.Count);
            }
        }

        private static ThingCache BuildThingCache(General g, Thing t, int circleIdx)
        {
            byte status = 0;
            if (t.poisonDuration > 0) status |= ThingStatusFlags.Poisoned;
            if (t.burnDuration > 0) status |= ThingStatusFlags.Burning;
            if (t.freezeDuration > 0) status |= ThingStatusFlags.Frozen;
            if (t.stunDuration > 0) status |= ThingStatusFlags.Stunned;
            if (t.sleepingUntil > g.levelDuration) status |= ThingStatusFlags.Sleeping;
            if (t.isBoss > 0) status |= ThingStatusFlags.Boss;

            int carryId = t.carringResourceThingType != null ? t.carringResourceThingType.id : -1;
            sbyte facing = (sbyte)(t.spriteRenderer != null && t.spriteRenderer.flipX ? -1 : 1);
            byte anim = ThingAnimIds.FromString(t.manualAnimation);
            if (anim == ThingAnimIds.Static && (t.hspeed != 0 || t.vspeed != 0)) anim = ThingAnimIds.Walking;

            return new ThingCache
            {
                X = t.currentPos != null ? t.currentPos.x : 0,
                Y = t.currentPos != null ? t.currentPos.y : 0,
                Hp = t.hp,
                HpMax = t.hpMax,
                Xp = t.xp,
                XpMax = t.xpMax,
                PlayerId = (byte)(t.player != null ? t.player.id : 0),
                CircleIdx = (short)circleIdx,
                FacingDir = facing,
                AnimId = anim,
                StatusFlags = status,
                CarryTypeId = carryId,
                CarryAmount = t.carringResourceAmount,
                ExtraLives = (short)Mathf.Clamp(t.extraLives, -32768, 32767),
                ResourceAmountTotal = t.resourceAmountTotal
            };
        }

        public static ThingSpawnData BuildSpawnData(General g, Thing t)
        {
            int cIdx = t.circle != null ? g.circles.IndexOf(t.circle) : -1;
            if (cIdx < 0 && t.currentPos != null)
            {
                Circle fallback = g.CircleWithPoint(t.currentPos.x, t.currentPos.y, 0) ?? g.ClosestCircleToPoint(t.currentPos.x, t.currentPos.y);
                if (fallback != null) cIdx = g.circles.IndexOf(fallback);
            }
            ThingCache c = BuildThingCache(g, t, cIdx);
            return BuildSpawnData(g, t, c, (uint)t.permaId);
        }

        private static ThingSpawnData BuildSpawnData(General g, Thing t, ThingCache c, uint netId)
        {
            return new ThingSpawnData
            {
                NetId = netId,
                ThingTypeId = t.thingType != null ? t.thingType.id : 0,
                PlayerId = c.PlayerId,
                CircleIdx = c.CircleIdx,
                X = c.X,
                Y = c.Y,
                Hp = c.Hp,
                HpMax = c.HpMax,
                Xp = c.Xp,
                XpMax = c.XpMax,
                FacingDir = c.FacingDir,
                AnimId = c.AnimId,
                StatusFlags = c.StatusFlags,
                CarryTypeId = c.CarryTypeId,
                CarryAmount = c.CarryAmount,
                ExtraLives = c.ExtraLives,
                ResourceAmountTotal = c.ResourceAmountTotal,
                WallArea = t.wallPoint != null ? (sbyte)t.wallPoint.circleAreaToSplit : (sbyte)-1
            };
        }

        public static PlayerEconomyData BuildEconomyData(Player p)
        {
            return new PlayerEconomyData
            {
                PlayerId = p.id,
                Resources = p.resources != null ? p.resources.ToArray() : new int[0],
                ResourcesHarvestedEver = p.resourcesHarvestedEver != null ? p.resourcesHarvestedEver.ToArray() : new int[0],
                TechResearched = p.techTypeIsResearched != null ? p.techTypeIsResearched.ToArray() : new int[0],
                TechLocked = p.techTypeIsLocked != null ? p.techTypeIsLocked.ToArray() : new int[0],
                ThingLocked = p.thingTypeIsLocked != null ? p.thingTypeIsLocked.ToArray() : new int[0],
                ThingBuilt = p.thingTypeHasBeenBuilt != null ? p.thingTypeHasBeenBuilt.ToArray() : new int[0]
            };
        }

        private static PlayerEconomyData CloneEco(PlayerEconomyData src)
        {
            if (src == null) return null;
            return new PlayerEconomyData
            {
                PlayerId = src.PlayerId,
                Resources = (int[])src.Resources.Clone(),
                ResourcesHarvestedEver = (int[])src.ResourcesHarvestedEver.Clone(),
                TechResearched = (int[])src.TechResearched.Clone(),
                TechLocked = (int[])src.TechLocked.Clone(),
                ThingLocked = (int[])src.ThingLocked.Clone(),
                ThingBuilt = (int[])src.ThingBuilt.Clone()
            };
        }

        private static PlayerEconomyData BuildEconomyDelta(PlayerEconomyData prev, PlayerEconomyData cur)
        {
            if (prev == null) return cur;
            return new PlayerEconomyData
            {
                PlayerId = cur.PlayerId,
                Resources = cur.Resources,
                ResourcesHarvestedEver = cur.ResourcesHarvestedEver,
                TechResearched = ArraysEqual(prev.TechResearched, cur.TechResearched) ? new int[0] : cur.TechResearched,
                TechLocked = ArraysEqual(prev.TechLocked, cur.TechLocked) ? new int[0] : cur.TechLocked,
                ThingLocked = ArraysEqual(prev.ThingLocked, cur.ThingLocked) ? new int[0] : cur.ThingLocked,
                ThingBuilt = ArraysEqual(prev.ThingBuilt, cur.ThingBuilt) ? new int[0] : cur.ThingBuilt
            };
        }

        private static bool EcoEqual(PlayerEconomyData a, PlayerEconomyData b)
        {
            if (a == null || b == null) return false;
            return ArraysEqual(a.Resources, b.Resources)
                && ArraysEqual(a.ResourcesHarvestedEver, b.ResourcesHarvestedEver)
                && ArraysEqual(a.TechResearched, b.TechResearched)
                && ArraysEqual(a.TechLocked, b.TechLocked)
                && ArraysEqual(a.ThingLocked, b.ThingLocked)
                && ArraysEqual(a.ThingBuilt, b.ThingBuilt);
        }

        private static bool ArraysEqual(int[] a, int[] b)
        {
            if (a == b) return true;
            if (a == null || b == null || a.Length != b.Length) return false;
            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i]) return false;
            }
            return true;
        }
    }
}
