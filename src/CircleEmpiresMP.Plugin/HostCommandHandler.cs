using System.Collections.Generic;
using CircleEmpiresMP.Protocol;

namespace CircleEmpiresMP.Plugin
{
    public class HostCommandHandler
    {
        private readonly MultiplayerManager _mgr;
        private readonly Dictionary<int, uint> _lastCmdSeqByPeer = new Dictionary<int, uint>();

        public int ExecutedCommands { get; private set; }
        public uint LastProcessedCmdSeq
        {
            get
            {
                uint max = 0;
                foreach (uint seq in _lastCmdSeqByPeer.Values)
                {
                    if (seq > max) max = seq;
                }
                return max;
            }
        }

        public HostCommandHandler(MultiplayerManager mgr)
        {
            _mgr = mgr;
        }

        public void Reset()
        {
            ExecutedCommands = 0;
            _lastCmdSeqByPeer.Clear();
        }

        public uint GetLastProcessedCmdSeq(int peerId)
        {
            uint seq;
            return _lastCmdSeqByPeer.TryGetValue(peerId, out seq) ? seq : 0u;
        }

        public void Handle(int peerId, ClientCommandPacket cmd)
        {
            if (!_mgr.Session.IsHostInMatch || cmd == null) return;
            General g = _mgr.GeneralRef;
            if (g == null) return;

            PeerSlotState peer;
            if (!_mgr.Session.Peers.TryGetValue(peerId, out peer) || peer == null || !peer.HandshakeComplete) return;
            if (_mgr.Session.IsPlayerEliminated(peer.PlayerId)) return;

            int cid = peer.PlayerId;
            if (cid < 0 || cid >= g.players.Count) return;
            Player clientPlayer = g.players[cid];
            if (clientPlayer == null) return;

            using (NetSyncGuard.Enter())
            {
                switch (cmd.CommandType)
                {
                    case ClientCommandType.Buy:
                        HandleBuy(g, clientPlayer, cmd);
                        break;

                    case ClientCommandType.Move:
                        HandleMove(g, clientPlayer, cmd);
                        break;

                    case ClientCommandType.RightClickThing:
                        HandleRightClickThing(g, clientPlayer, cmd);
                        break;

                    case ClientCommandType.ActionButton:
                        HandleActionButton(g, clientPlayer, cmd);
                        break;

                    case ClientCommandType.TogglePause:
                        // Non-blocking pause in MP: ignore client pause toggles
                        MpLog.Info("[HOST-CMD] Ignored TogglePause from peer#" + peerId + " (non-blocking MP pause).");
                        break;

                    case ClientCommandType.SendResources:
                        _mgr.TryTransferResources(cid, cmd.Int1, cmd.Int2, cmd.X);
                        break;

                    case ClientCommandType.UpgradeUnits:
                        HandleUpgradeUnits(g, clientPlayer, cmd);
                        break;
                }
            }

            ExecutedCommands++;
            uint prev = GetLastProcessedCmdSeq(peerId);
            if (cmd.CmdSeq > prev)
            {
                _lastCmdSeqByPeer[peerId] = cmd.CmdSeq;
                peer.LastProcessedCmdSeq = cmd.CmdSeq;
            }
            _mgr.HostSync.ForceSendImmediate();
        }

        private void HandleBuy(General g, Player p, ClientCommandPacket cmd)
        {
            if (cmd.Int1 < 0 || cmd.Int1 >= g.manageContent.thingTypes.Count) return;
            if (cmd.Int2 < 0 || cmd.Int2 >= g.circles.Count) return;
            ThingType tt = g.manageContent.thingTypes[cmd.Int1];
            Circle c = g.circles[cmd.Int2];
            if (tt == null || c == null) return;

            WallPoint wp = null;
            if (cmd.Byte1 != 99 && c.wallPoints != null && cmd.Byte1 < c.wallPoints.Count)
            {
                wp = c.wallPoints[cmd.Byte1];
            }

            Thing bought = g.generateMap.Buy(cmd.X, cmd.Y, tt, c, wp, p);
            MpLog.Info("[HOST-CMD] Buy " + tt.name + " for P" + p.id + " circle=" + cmd.Int2 + " -> " + (bought != null ? "NetId=" + bought.permaId : "FAILED"));
        }

        private void HandleMove(General g, Player p, ClientCommandPacket cmd)
        {
            List<Thing> owned = ResolveOwnedThings(p, cmd.SelectedNetIds);
            int moved = 0;
            for (int i = 0; i < owned.Count; i++)
            {
                owned[i].ApplyMouseMovementOrder(cmd.X, cmd.Y, cmd.Int1);
                moved++;
            }
            MpLog.Info("[HOST-CMD] Move " + moved + " units for P" + p.id + " -> (" + cmd.X + "," + cmd.Y + ") attackMove=" + cmd.Int1);
        }

        private void HandleRightClickThing(General g, Player p, ClientCommandPacket cmd)
        {
            Thing target = _mgr.Registry.GetThing(cmd.TargetNetId);
            if (target == null || target.hasBeenDestroyed > 0) return;

            List<Thing> owned = ResolveOwnedThings(p, cmd.SelectedNetIds);
            int ordered = 0;
            for (int i = 0; i < owned.Count; i++)
            {
                Thing u = owned[i];
                if (u != target)
                {
                    u.ignoreTargetSeekingUntilStop = 0;
                    u.moveAgainToTargetTimer = 0;
                    u.ApplyRightClickingAction(target);
                    if (u.targetThing == target && u.thingType != null && u.thingType.isMobile > 0 && !GameReflect.IsTargetCloseEnough(u))
                    {
                        u.MoveToThing(target);
                    }
                    ordered++;
                }
            }
            MpLog.Info("[HOST-CMD] RightClick target NetId=" + cmd.TargetNetId + " by " + ordered + " units of P" + p.id);
        }

        private void HandleActionButton(General g, Player p, ClientCommandPacket cmd)
        {
            int btnType = cmd.Int1;
            int furtherType = cmd.Int2;
            Thing owningThing = cmd.TargetNetId > 0 ? _mgr.Registry.GetThing(cmd.TargetNetId) : null;
            if (owningThing != null && owningThing.player != p)
            {
                MpLog.Warn("[HOST-CMD] Rejected ActionButton on non-owned Thing NetId=" + cmd.TargetNetId);
                return;
            }

            switch (btnType)
            {
                case 1: // Unload cargo
                    if (owningThing != null) owningThing.UnLoadTransportingThing(1);
                    break;

                case 4: // Deconstruct
                    if (owningThing != null && owningThing.hpMax > 0)
                    {
                        for (int r = 0; r < 3 && r < p.resources.Count && r < owningThing.thingType.prices.Count; r++)
                        {
                            int refund = owningThing.hp / owningThing.hpMax * owningThing.thingType.prices[r] * g.deconstructRefundFactor / 1000 / 10 * 10;
                            p.resources[r] += refund;
                        }
                        g.generateMap.CreateParticlesInWorld(owningThing.currentPos, 1);
                        owningThing.DestroyDetailed(null, null, 1, 0);
                    }
                    break;

                case 5: // Repair
                    if (owningThing != null && g.manageUI.CanRepair(owningThing) == 1)
                    {
                        g.SpendResourcesList(p, g.manageUI.GetPricesForActionButton(5, owningThing, furtherType));
                        owningThing.GainHealth(owningThing.hpMax - owningThing.hp, 0);
                    }
                    break;

                case 6: // Upgrade
                    if (owningThing != null && g.manageUI.CanUpgrade(owningThing, p) == 1)
                    {
                        g.upgradeThings.Add(owningThing);
                    }
                    break;

                case 7: // Research tech
                    if (furtherType >= 0 && furtherType < g.manageContent.techTypes.Count && g.manageUI.CanResearch(furtherType, p) == 1)
                    {
                        g.SpendResourcesList(p, g.manageUI.GetPricesForActionButton(7, owningThing, furtherType), p.race.techPriceFactor);
                        p.GainTech(furtherType);
                    }
                    break;
            }
            MpLog.Info("[HOST-CMD] ActionButton type=" + btnType + " further=" + furtherType + " for P" + p.id);
        }

        private void HandleUpgradeUnits(General g, Player p, ClientCommandPacket cmd)
        {
            if (!_mgr.Session.AllowResourceUpgrades)
            {
                MpLog.Info("[HOST-CMD] Ignored UpgradeUnits from P" + p.id + " (disabled by host).");
                return;
            }
            List<Thing> owned = ResolveOwnedThings(p, cmd.SelectedNetIds);
            bool upgradeAll = cmd.Int1 != 0;
            int upgraded = UnitUpgradeSystem.ExecuteUpgradeForPlayer(g, p, owned, upgradeAll);
            MpLog.Info("[HOST-CMD] UpgradeUnits P" + p.id + " candidates=" + owned.Count + " upgradeAll=" + upgradeAll + " upgraded=" + upgraded);
        }

        private List<Thing> ResolveOwnedThings(Player owner, uint[] netIds)
        {
            List<Thing> list = new List<Thing>();
            if (netIds == null) return list;
            for (int i = 0; i < netIds.Length; i++)
            {
                Thing t = _mgr.Registry.GetThing(netIds[i]);
                if (t != null && t.hasBeenDestroyed == 0 && t.player == owner)
                {
                    list.Add(t);
                }
            }
            return list;
        }
    }
}
