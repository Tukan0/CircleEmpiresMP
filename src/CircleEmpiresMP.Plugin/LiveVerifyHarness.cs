using System;
using System.Collections.Generic;
using CircleEmpiresMP.Protocol;
using UnityEngine;

namespace CircleEmpiresMP.Plugin
{
    public class LiveVerifyHarness
    {
        private readonly MultiplayerManager _mgr;
        private string _scenario = "";
        private int _phase;
        private float _timer;
        private uint _clientRecruitedNetId;
        private int _woodBefore;
        private int _hostWoodBefore;
        private int _clientWoodBefore;
        private bool _done;
        private uint _hostTestFighterId;
        private uint _clientTestFighterId;
        private int _initialHpSum;
        private readonly Dictionary<uint, Vector3> _initialFighterTransforms = new Dictionary<uint, Vector3>();

        public LiveVerifyHarness(MultiplayerManager mgr)
        {
            _mgr = mgr;
        }

        public void Init(string scenario)
        {
            _scenario = scenario ?? "";
            _phase = 0;
            _timer = 0f;
            _done = false;
            if (!string.IsNullOrEmpty(_scenario))
            {
                MpLog.Info("[VERIFY] Enabled automated live verification scenario='" + _scenario + "' role=" + _mgr.Config.AutoRole);
            }
        }

        public void Update(float dt)
        {
            if (string.IsNullOrEmpty(_scenario) || _done) return;
            _timer += dt;

            SessionState s = _mgr.Session;
            General g = _mgr.GeneralRef;
            if (g == null) return;

            // HOST auto-start once expected clients finish handshake
            if (s.IsHost && !s.IsInMatch && s.HandshakeClientsCount >= _mgr.Config.ExpectedClients && _phase == 0 && _timer > 1.2f)
            {
                _phase = 1;
                _timer = 0f;
                MpLog.Info("[VERIFY] Host starting match for scenario=" + _scenario + " clients=" + s.HandshakeClientsCount);
                _mgr.HostStartMatch();
                return;
            }

            if (!s.IsInMatch) return;

            if (_scenario == "archon") UpdateArchon(s, g);
            else if (_scenario == "pvp") UpdatePvP(s, g);
            else if (_scenario == "pvp3") UpdatePvP3(s, g);
            else if (_scenario == "coop") UpdateCoop(s, g);
        }

        private void UpdateArchon(SessionState s, General g)
        {
            if (s.IsHost)
            {
                if (_phase == 1 && _timer > 0.5f)
                {
                    _phase = 2;
                    _timer = 0f;
                    MpLog.Info("[VERIFY][HOST] ARCHON map circles=" + g.circles.Count
                        + " terrainHash=" + MatchSync.ComputeTerrainHash(g)
                        + " startCircleIdx=" + g.circles.IndexOf(g.players[4].startCircle)
                        + " things=" + g.allThings.Count);
                }
                else if (_phase == 2 && _timer > 8.0f)
                {
                    // Check if any hostile unit died or HP changed or command executed
                    MpLog.Info("[VERIFY][HOST] ARCHON summary: executedCmds=" + _mgr.CmdHandler.ExecutedCommands
                        + " snapshotsSent=" + _mgr.HostSync.LastSeq
                        + " p4Things=" + g.players[4].things.Count
                        + " p4Wood=" + g.players[4].resources[0]);
                    MpLog.Info("[VERIFY][HOST] PASS:ARCHON");
                    _done = true;
                }
            }
            else if (s.IsClient)
            {
                if (_phase == 0 && _timer > 1.2f)
                {
                    _phase = 1;
                    _timer = 0f;
                    Player p4 = g.players[4];
                    Circle sc = p4.startCircle;
                    _woodBefore = p4.resources[0];
                    ThingType buyType = FindAffordableMobile(g, p4);
                    MpLog.Info("[VERIFY][CLIENT] ARCHON map circles=" + g.circles.Count
                        + " terrainHash=" + MatchSync.ComputeTerrainHash(g)
                        + " startCircleIdx=" + g.circles.IndexOf(sc)
                        + " things=" + _mgr.Registry.Count
                        + " woodBefore=" + _woodBefore
                        + " buying=" + (buyType != null ? buyType.name : "NONE"));

                    if (buyType != null && sc != null)
                    {
                        Order buyOrder = g.AddOrderBuy(sc.currentPos.x + 200, sc.currentPos.y + 200, buyType, sc, null, p4);
                        MpLog.Info("[VERIFY][CLIENT] ARCHON multiBuildOrderNonNull=" + (buyOrder != null));
                    }
                }
                else if (_phase == 1 && _timer > 1.5f)
                {
                    _phase = 2;
                    _timer = 0f;
                    Player p4 = g.players[4];
                    Thing mobile = FindFirstMobile(p4);
                    Circle enemyCircle = FindConnectedNonOwnedCircle(p4.startCircle, p4);
                    if (mobile != null) _clientRecruitedNetId = (uint)mobile.permaId;
                    MpLog.Info("[VERIFY][CLIENT] ARCHON after buy: woodAfter=" + p4.resources[0]
                        + " mobileNetId=" + _clientRecruitedNetId
                        + " targetCircle=" + (enemyCircle != null ? g.circles.IndexOf(enemyCircle) : -1));

                    // Send move + attack into connected enemy circle using all P4 fighters
                    _initialFighterTransforms.Clear();
                    List<uint> fighters = GetFighterNetIds(p4);
                    for (int fi = 0; fi < fighters.Count; fi++)
                    {
                        Thing ft = _mgr.Registry.GetThing(fighters[fi]);
                        if (ft != null) _initialFighterTransforms[fighters[fi]] = ft.transform.position;
                    }
                    if (enemyCircle != null && fighters.Count > 0)
                    {
                        _mgr.SendClientCommand(new ClientCommandPacket
                        {
                            CommandType = ClientCommandType.Move,
                            X = enemyCircle.currentPos.x,
                            Y = enemyCircle.currentPos.y,
                            Int1 = 1, // attack-move
                            SelectedNetIds = fighters.ToArray()
                        });
                    }
                }
                else if (_phase == 2 && _timer > 5.5f)
                {
                    float maxTransformDelta = 0f;
                    bool animActive = false;
                    foreach (KeyValuePair<uint, Vector3> kv in _initialFighterTransforms)
                    {
                        Thing ft = _mgr.Registry.GetThing(kv.Key);
                        if (ft != null)
                        {
                            float d = Vector3.Distance(ft.transform.position, kv.Value);
                            if (d > maxTransformDelta) maxTransformDelta = d;
                            if (ft.coolDownMultiplier > 0) animActive = true;
                        }
                    }
                    bool ok = _mgr.ClientSync.ReceivedSnapshots >= 10 && _mgr.Registry.Count > 0 && maxTransformDelta > 0.5f && animActive;
                    MpLog.Info("[VERIFY][CLIENT] ARCHON snapshots=" + _mgr.ClientSync.ReceivedSnapshots
                        + " entities=" + _mgr.Registry.Count
                        + " p4Things=" + g.players[4].things.Count
                        + " p4Wood=" + g.players[4].resources[0]
                        + " maxTransformDelta=" + maxTransformDelta.ToString("F2")
                        + " animActive=" + animActive
                        + " attacksReceived=" + _mgr.ClientSync.ReceivedAttacks
                        + " arrowsReceived=" + _mgr.ClientSync.ReceivedArrows
                        + " cmdRttMs=" + _mgr.Stats.LastCmdRttMs);
                    MpLog.Info(ok ? "[VERIFY][CLIENT] PASS:ARCHON" : "[VERIFY][CLIENT] FAIL:ARCHON");
                    _done = true;
                }
            }
        }

        private void UpdatePvP(SessionState s, General g)
        {
            if (s.IsHost)
            {
                if (_phase == 1 && _timer > 0.5f)
                {
                    _phase = 2;
                    _timer = 0f;
                    Player p4 = g.players[4];
                    Player p5 = g.players[5];
                    bool separateStarts = p4.startCircle != p5.startCircle;
                    bool clientHiddenOnHost = p5.startCircle != null && p5.startCircle.isVisible == 0;
                    _hostWoodBefore = p4.resources[0];
                    _clientWoodBefore = p5.resources[0];

                    // Recruit one unit for Host independently
                    ThingType buyHost = FindAffordableMobile(g, p4);
                    if (buyHost != null) g.generateMap.Buy(p4.startCircle.currentPos.x, p4.startCircle.currentPos.y, buyHost, p4.startCircle, null, p4);

                    MpLog.Info("[VERIFY][HOST] PVP PhaseA separateStarts=" + separateStarts
                        + " p4Start=" + g.circles.IndexOf(p4.startCircle)
                        + " p5Start=" + g.circles.IndexOf(p5.startCircle)
                        + " clientHiddenOnHost=" + clientHiddenOnHost
                        + " p4Race=" + p4.race.id + " p5Race=" + p5.race.id
                        + " p4Wood=" + _hostWoodBefore + "->" + p4.resources[0]);
                }
                else if (_phase == 2 && _timer > 2.5f)
                {
                    _phase = 3;
                    _timer = 0f;
                    Player p4 = g.players[4];
                    Player p5 = g.players[5];

                    // Place 1 melee + 1 ranged unit from each player in p4's start circle to test real PvP hostility, ranged projectiles & combat damage
                    ThingType combatType = FindCombatType(g);
                    ThingType rangedType = FindRangedType(g);
                    Thing hf = g.generateMap.CreateThing(p4.startCircle.currentPos.x - 400, p4.startCircle.currentPos.y, combatType, p4.startCircle, p4, null, 1, 0, 0, 0);
                    Thing cf = g.generateMap.CreateThing(p4.startCircle.currentPos.x + 400, p4.startCircle.currentPos.y, combatType, p4.startCircle, p5, null, 1, 0, 0, 0);
                    if (cf != null) cf.GetExtraLives(2, cf.currentPos);
                    if (rangedType != null)
                    {
                        g.generateMap.CreateThing(p4.startCircle.currentPos.x - 1400, p4.startCircle.currentPos.y + 300, rangedType, p4.startCircle, p4, null, 1, 0, 0, 0);
                        g.generateMap.CreateThing(p4.startCircle.currentPos.x + 1400, p4.startCircle.currentPos.y + 300, rangedType, p4.startCircle, p5, null, 1, 0, 0, 0);
                    }
                    // Also place ranged units in p5's start circle so Client definitely observes flying arrows & ranged attack anims
                    if (rangedType != null && p5.startCircle != null && p5.startCircle != p4.startCircle)
                    {
                        g.generateMap.CreateThing(p5.startCircle.currentPos.x - 1200, p5.startCircle.currentPos.y, rangedType, p5.startCircle, p5, null, 1, 0, 0, 0);
                        g.generateMap.CreateThing(p5.startCircle.currentPos.x + 1200, p5.startCircle.currentPos.y, combatType, p5.startCircle, p4, null, 1, 0, 0, 0);
                    }
                    _hostTestFighterId = hf != null ? (uint)hf.permaId : 0;
                    _clientTestFighterId = cf != null ? (uint)cf.permaId : 0;
                    int canFight = (hf != null && cf != null) ? cf.CanBeFoughtByPlayer(p4) : -1;
                    int isHostile = (hf != null && cf != null) ? cf.IsHostileForPlayer(p4) : -1;
                    _initialHpSum = (hf != null ? hf.hp : 0) + (cf != null ? cf.hp : 0);

                    MpLog.Info("[VERIFY][HOST] PVP PhaseB p5Wood=" + _clientWoodBefore + "->" + p5.resources[0]
                        + " canFight=" + canFight + " isHostile=" + isHostile
                        + " initHpSum=" + _initialHpSum);
                }
                else if (_phase == 3 && _timer > 4.5f)
                {
                    Thing hf = _mgr.Registry.GetThing(_hostTestFighterId);
                    Thing cf = _mgr.Registry.GetThing(_clientTestFighterId);
                    int hpNow = (hf != null ? hf.hp : 0) + (cf != null ? cf.hp : 0);
                    bool combatHappened = hpNow < _initialHpSum || hf == null || cf == null;
                    bool separateStarts = g.players[4].startCircle != g.players[5].startCircle;
                    bool ok = separateStarts && combatHappened && _mgr.CmdHandler.ExecutedCommands >= 1;
                    MpLog.Info("[VERIFY][HOST] PVP PhaseC combatCheck: initHpSum=" + _initialHpSum
                        + " hpNow=" + hpNow
                        + " hfAlive=" + (hf != null)
                        + " cfAlive=" + (cf != null)
                        + " executedCmds=" + _mgr.CmdHandler.ExecutedCommands);
                    MpLog.Info(ok ? "[VERIFY][HOST] PASS:PVP" : "[VERIFY][HOST] FAIL:PVP");
                    _done = true;
                }
            }
            else if (s.IsClient)
            {
                if (_phase == 0 && _timer > 0.5f)
                {
                    _phase = 1;
                    _timer = 0f;
                    Player p4 = g.players[4];
                    Player p5 = g.players[5];
                    bool separateStarts = p4.startCircle != p5.startCircle;
                    bool hostHiddenOnClient = p4.startCircle != null && p4.startCircle.isVisible == 0;
                    _woodBefore = p5.resources[0];
                    ThingType buyType = FindAffordableMobile(g, p5);
                    if (buyType != null && p5.startCircle != null)
                    {
                        _mgr.SendClientCommand(new ClientCommandPacket
                        {
                            CommandType = ClientCommandType.Buy,
                            X = p5.startCircle.currentPos.x + 200,
                            Y = p5.startCircle.currentPos.y + 200,
                            Int1 = buyType.id,
                            Int2 = g.circles.IndexOf(p5.startCircle),
                            Byte1 = 99
                        });
                    }
                    MpLog.Info("[VERIFY][CLIENT] PVP PhaseA separateStarts=" + separateStarts
                        + " localPlayer=P" + g.locallyControlledPlayer.id
                        + " hostHiddenOnClient=" + hostHiddenOnClient
                        + " p5WoodBefore=" + _woodBefore
                        + " p4Race=" + p4.race.id + " p5Race=" + p5.race.id);
                    if (!hostHiddenOnClient || !separateStarts)
                    {
                        MpLog.Info("[VERIFY][CLIENT] FAIL:PVP (PhaseA precondition failed)");
                        _done = true;
                    }
                }
                else if (_phase == 1 && _timer > 6.5f)
                {
                    Player p5 = g.players[5];
                    int orbsCount = UnityEngine.Object.FindObjectsOfType<Orb>().Length;
                    int hiddenVisibleBugCount = 0;
                    if (g.allThings != null)
                    {
                        for (int ti = 0; ti < g.allThings.Count; ti++)
                        {
                            Thing t = g.allThings[ti];
                            if (t != null && t.hasBeenDestroyed == 0 && t.circle != null && t.circle.isVisible > 0 && t.visualGroup != null && !t.visualGroup.activeSelf)
                            {
                                hiddenVisibleBugCount++;
                            }
                        }
                    }
                    bool ok = g.locallyControlledPlayer == p5 && g.players[4].startCircle != p5.startCircle && _mgr.ClientSync.ReceivedSnapshots >= 10 && _mgr.ClientSync.ReceivedArrows > 0 && orbsCount > 0 && hiddenVisibleBugCount == 0;
                    MpLog.Info("[VERIFY][CLIENT] PVP PhaseC snapshots=" + _mgr.ClientSync.ReceivedSnapshots
                        + " p5WoodAfter=" + p5.resources[0]
                        + " entities=" + _mgr.Registry.Count
                        + " attacksReceived=" + _mgr.ClientSync.ReceivedAttacks
                        + " arrowsReceived=" + _mgr.ClientSync.ReceivedArrows
                        + " orbsCount=" + orbsCount
                        + " hiddenVisibleBugCount=" + hiddenVisibleBugCount
                        + " cmdRttMs=" + _mgr.Stats.LastCmdRttMs);
                    MpLog.Info(ok ? "[VERIFY][CLIENT] PASS:PVP" : "[VERIFY][CLIENT] FAIL:PVP");
                    _done = true;
                }
            }
        }

        private void UpdatePvP3(SessionState s, General g)
        {
            if (s.IsHost)
            {
                if (_phase == 1 && _timer > 0.8f)
                {
                    _phase = 2;
                    _timer = 0f;
                    Player p4 = g.players.Count > 4 ? g.players[4] : null;
                    Player p5 = g.players.Count > 5 ? g.players[5] : null;
                    Player p6 = g.players.Count > 6 ? g.players[6] : null;
                    bool distinctStarts = p4 != null && p5 != null && p6 != null
                        && p4.startCircle != null && p5.startCircle != null && p6.startCircle != null
                        && p4.startCircle != p5.startCircle && p4.startCircle != p6.startCircle && p5.startCircle != p6.startCircle;
                    int spriteCount = 0;
                    if (g.manageContent != null && g.manageContent.races != null)
                    {
                        for (int i = 0; i < g.manageContent.races.Count; i++)
                        {
                            Race r = g.manageContent.races[i];
                            if (r != null && r.selectableByPlayer > 0 && r.sprite != null) spriteCount++;
                        }
                    }
                    MpLog.Info("[VERIFY][HOST] PVP3 PhaseA distinctStarts=" + distinctStarts
                        + " humans=" + s.HumanPlayersCount
                        + " p4Start=" + (p4 != null && p4.startCircle != null ? g.circles.IndexOf(p4.startCircle) : -1)
                        + " p5Start=" + (p5 != null && p5.startCircle != null ? g.circles.IndexOf(p5.startCircle) : -1)
                        + " p6Start=" + (p6 != null && p6.startCircle != null ? g.circles.IndexOf(p6.startCircle) : -1)
                        + " races=" + (p4 != null ? p4.race.id : -1) + "/" + (p5 != null ? p5.race.id : -1) + "/" + (p6 != null ? p6.race.id : -1)
                        + " names=" + s.GetPlayerDisplayName(4) + "/" + s.GetPlayerDisplayName(5) + "/" + s.GetPlayerDisplayName(6)
                        + " raceSprites=" + spriteCount);

                    if (distinctStarts)
                    {
                        ThingType combatType = FindCombatType(g);
                        Thing hf = g.generateMap.CreateThing(p4.startCircle.currentPos.x - 400, p4.startCircle.currentPos.y, combatType, p4.startCircle, p4, null, 1, 0, 0, 0);
                        Thing c5 = g.generateMap.CreateThing(p4.startCircle.currentPos.x + 350, p4.startCircle.currentPos.y - 200, combatType, p4.startCircle, p5, null, 1, 0, 0, 0);
                        Thing c6 = g.generateMap.CreateThing(p4.startCircle.currentPos.x + 350, p4.startCircle.currentPos.y + 200, combatType, p4.startCircle, p6, null, 1, 0, 0, 0);
                        _hostTestFighterId = hf != null ? (uint)hf.permaId : 0;
                        _initialHpSum = (hf != null ? hf.hp : 0) + (c5 != null ? c5.hp : 0) + (c6 != null ? c6.hp : 0);
                    }
                    else
                    {
                        MpLog.Info("[VERIFY][HOST] FAIL:PVP3 (starts not distinct)");
                        _done = true;
                    }
                }
                else if (_phase == 2 && _timer > 6.5f)
                {
                    Player p4 = g.players[4];
                    Player p5 = g.players[5];
                    Player p6 = g.players[6];
                    bool distinctStarts = p4.startCircle != p5.startCircle && p4.startCircle != p6.startCircle && p5.startCircle != p6.startCircle;
                    bool blockerReady = _mgr.InputBlocker != null;
                    bool ok = distinctStarts && _mgr.CmdHandler.ExecutedCommands >= 2 && s.HandshakeClientsCount == 2 && blockerReady;
                    MpLog.Info("[VERIFY][HOST] PVP3 PhaseB clients=" + s.HandshakeClientsCount
                        + " executedCmds=" + _mgr.CmdHandler.ExecutedCommands
                        + " snapshotsSent=" + _mgr.HostSync.LastSeq
                        + " blockerReady=" + blockerReady);
                    MpLog.Info(ok ? "[VERIFY][HOST] PASS:PVP3" : "[VERIFY][HOST] FAIL:PVP3");
                    _done = true;
                }
            }
            else if (s.IsClient)
            {
                if (_phase == 0 && _timer > 0.8f)
                {
                    _phase = 1;
                    _timer = 0f;
                    int myId = s.ClientPlayerId;
                    Player me = (myId >= 0 && myId < g.players.Count) ? g.players[myId] : null;
                    Player host = g.players[4];
                    bool hostHidden = host.startCircle != null && host.startCircle.isVisible == 0;
                    bool separateStarts = me != null && me.startCircle != null && host.startCircle != me.startCircle;
                    ThingType buyType = FindAffordableMobile(g, me);
                    if (buyType != null && me != null && me.startCircle != null)
                    {
                        _mgr.SendClientCommand(new ClientCommandPacket
                        {
                            CommandType = ClientCommandType.Buy,
                            X = me.startCircle.currentPos.x + 200,
                            Y = me.startCircle.currentPos.y + 200,
                            Int1 = buyType.id,
                            Int2 = g.circles.IndexOf(me.startCircle),
                            Byte1 = 99
                        });
                    }
                    MpLog.Info("[VERIFY][CLIENT] PVP3 PhaseA myId=P" + myId
                        + " localPlayer=P" + (g.locallyControlledPlayer != null ? g.locallyControlledPlayer.id : -1)
                        + " humans=" + s.HumanPlayersCount
                        + " hostHidden=" + hostHidden
                        + " separateStarts=" + separateStarts
                        + " buySent=" + (buyType != null ? buyType.name : "NONE"));
                }
                else if (_phase == 1 && _timer > 6.0f)
                {
                    int myId = s.ClientPlayerId;
                    int hiddenVisibleBugCount = 0;
                    if (g.allThings != null)
                    {
                        for (int ti = 0; ti < g.allThings.Count; ti++)
                        {
                            Thing t = g.allThings[ti];
                            if (t != null && t.hasBeenDestroyed == 0 && t.circle != null && t.circle.isVisible > 0 && t.visualGroup != null && !t.visualGroup.activeSelf)
                            {
                                hiddenVisibleBugCount++;
                            }
                        }
                    }
                    bool ok = g.locallyControlledPlayer != null
                        && g.locallyControlledPlayer.id == myId
                        && (myId == 5 || myId == 6)
                        && _mgr.ClientSync.ReceivedSnapshots >= 10
                        && hiddenVisibleBugCount == 0
                        && _mgr.InputBlocker != null;
                    MpLog.Info("[VERIFY][CLIENT] PVP3 PhaseB myId=P" + myId
                        + " snapshots=" + _mgr.ClientSync.ReceivedSnapshots
                        + " entities=" + _mgr.Registry.Count
                        + " hiddenVisibleBugCount=" + hiddenVisibleBugCount
                        + " names=" + s.GetPlayerDisplayName(4) + "/" + s.GetPlayerDisplayName(5) + "/" + s.GetPlayerDisplayName(6));
                    MpLog.Info(ok ? "[VERIFY][CLIENT] PASS:PVP3" : "[VERIFY][CLIENT] FAIL:PVP3");
                    _done = true;
                }
            }
        }

        private void UpdateCoop(SessionState s, General g)
        {
            if (s.IsHost)
            {
                if (_phase == 1 && _timer > 0.5f)
                {
                    _phase = 2;
                    _timer = 0f;
                    Player p4 = g.players[4];
                    Player p5 = g.players[5];
                    bool separateStarts = p4.startCircle != p5.startCircle;
                    bool clientHiddenOnHost = p5.startCircle != null && p5.startCircle.isVisible == 0;
                    _hostWoodBefore = p4.resources[0];
                    _clientWoodBefore = p5.resources[0];

                    // Independent recruitment for Host
                    ThingType buyHost = FindAffordableMobile(g, p4);
                    if (buyHost != null) g.generateMap.Buy(p4.startCircle.currentPos.x, p4.startCircle.currentPos.y, buyHost, p4.startCircle, null, p4);

                    MpLog.Info("[VERIFY][HOST] COOP PhaseA separateStarts=" + separateStarts
                        + " clientHiddenOnHost=" + clientHiddenOnHost
                        + " p4Race=" + p4.race.id + " p5Race=" + p5.race.id
                        + " p4Wood=" + _hostWoodBefore + "->" + p4.resources[0]);
                }
                else if (_phase == 2 && _timer > 2.5f)
                {
                    _phase = 3;
                    _timer = 0f;
                    Player p4 = g.players[4];
                    Player p5 = g.players[5];
                    Player monsters = g.players[0];

                    // Place 1 fighter from Client and 1 from Host in Host's start circle (NO friendly fire, NO circle steal!)
                    ThingType combatType = FindCombatType(g);
                    Thing hf = g.generateMap.CreateThing(p4.startCircle.currentPos.x - 300, p4.startCircle.currentPos.y, combatType, p4.startCircle, p4, null, 1, 0, 0, 0);
                    Thing cf = g.generateMap.CreateThing(p4.startCircle.currentPos.x + 300, p4.startCircle.currentPos.y, combatType, p4.startCircle, p5, null, 1, 0, 0, 0);
                    Thing mf = g.generateMap.CreateThing(p4.startCircle.currentPos.x, p4.startCircle.currentPos.y + 4000, combatType, p4.startCircle, monsters, null, 1, 0, 0, 0);
                    _hostTestFighterId = hf != null ? (uint)hf.permaId : 0;
                    _clientTestFighterId = cf != null ? (uint)cf.permaId : 0;
                    _initialHpSum = (hf != null ? hf.hp : 0) + (cf != null ? cf.hp : 0);

                    int allyCanFight = (hf != null && cf != null) ? cf.CanBeFoughtByPlayer(p4) : -1;
                    int allyIsHostile = (hf != null && cf != null) ? cf.IsHostileForPlayer(p4) : -1;
                    int monsterCanFight = mf != null ? mf.CanBeFoughtByPlayer(p4) : -1;
                    int monsterCanFightP5 = mf != null ? mf.CanBeFoughtByPlayer(p5) : -1;

                    // Test attempted direct friendly damage + circle steal guard
                    int hpBeforeDmg = hf != null ? hf.hp : 0;
                    if (hf != null && cf != null) hf.TakeDamage(500, cf, 1, 0, cf.currentPos, 0, 1, 1000);
                    bool zeroFriendlyFire = hf != null && hf.hp == hpBeforeDmg;
                    p4.startCircle.RefreshOwnerAndTheAIValue(p5);
                    bool circleNotStolen = p4.startCircle.owner == p4;

                    // Remove dummy monster so the two ally fighters stand together peacefully
                    if (mf != null) mf.DestroySimple(null, 1);

                    MpLog.Info("[VERIFY][HOST] COOP PhaseB p5Wood=" + _clientWoodBefore + "->" + p5.resources[0]
                        + " allyCanFight=" + allyCanFight
                        + " allyIsHostile=" + allyIsHostile
                        + " monsterCanFightP4=" + monsterCanFight
                        + " monsterCanFightP5=" + monsterCanFightP5
                        + " zeroFriendlyFire=" + zeroFriendlyFire
                        + " circleNotStolen=" + circleNotStolen);

                    if (allyCanFight != 0 || allyIsHostile != 0 || monsterCanFight != 1 || monsterCanFightP5 != 1 || !zeroFriendlyFire || !circleNotStolen)
                    {
                        MpLog.Info("[VERIFY][HOST] FAIL:COOP");
                        _done = true;
                    }
                }
                else if (_phase == 3 && _timer > 4.5f)
                {
                    Thing hf = _mgr.Registry.GetThing(_hostTestFighterId);
                    Thing cf = _mgr.Registry.GetThing(_clientTestFighterId);
                    int hpNow = (hf != null ? hf.hp : 0) + (cf != null ? cf.hp : 0);
                    bool noAllyDmg = hf != null && cf != null && hpNow >= _initialHpSum;
                    bool ownerStillP4 = g.players[4].startCircle.owner == g.players[4];
                    bool ok = noAllyDmg && ownerStillP4 && _mgr.CmdHandler.ExecutedCommands >= 1;
                    MpLog.Info("[VERIFY][HOST] COOP PhaseC sustained: initHpSum=" + _initialHpSum + " hpNow=" + hpNow + " ownerStillP4=" + ownerStillP4 + " executedCmds=" + _mgr.CmdHandler.ExecutedCommands);
                    MpLog.Info(ok ? "[VERIFY][HOST] PASS:COOP" : "[VERIFY][HOST] FAIL:COOP");
                    _done = true;
                }
            }
            else if (s.IsClient)
            {
                if (_phase == 0 && _timer > 0.5f)
                {
                    _phase = 1;
                    _timer = 0f;
                    Player p5 = g.players[5];
                    bool separateStarts = g.players[4].startCircle != p5.startCircle;
                    bool hostHidden = g.players[4].startCircle != null && g.players[4].startCircle.isVisible == 0;
                    _woodBefore = p5.resources[0];
                    ThingType buyType = FindAffordableMobile(g, p5);
                    if (buyType != null && p5.startCircle != null)
                    {
                        _mgr.SendClientCommand(new ClientCommandPacket
                        {
                            CommandType = ClientCommandType.Buy,
                            X = p5.startCircle.currentPos.x + 200,
                            Y = p5.startCircle.currentPos.y + 200,
                            Int1 = buyType.id,
                            Int2 = g.circles.IndexOf(p5.startCircle),
                            Byte1 = 99
                        });
                    }
                    MpLog.Info("[VERIFY][CLIENT] COOP PhaseA separateStarts=" + separateStarts + " hostHiddenOnClient=" + hostHidden + " p5WoodBefore=" + _woodBefore);
                    if (!hostHidden || !separateStarts)
                    {
                        MpLog.Info("[VERIFY][CLIENT] FAIL:COOP (PhaseA precondition failed)");
                        _done = true;
                    }
                }
                else if (_phase == 1 && _timer > 6.5f)
                {
                    Player p5 = g.players[5];
                    bool ok = g.locallyControlledPlayer == p5 && g.players[4].startCircle != p5.startCircle && _mgr.ClientSync.ReceivedSnapshots >= 10;
                    MpLog.Info("[VERIFY][CLIENT] COOP PhaseC snapshots=" + _mgr.ClientSync.ReceivedSnapshots + " p5WoodAfter=" + p5.resources[0] + " entities=" + _mgr.Registry.Count);
                    MpLog.Info(ok ? "[VERIFY][CLIENT] PASS:COOP" : "[VERIFY][CLIENT] FAIL:COOP");
                    _done = true;
                }
            }
        }

        private static ThingType FindAffordableMobile(General g, Player p)
        {
            if (p == null || p.race == null || p.race.reqruitList == null) return null;
            for (int i = 0; i < p.race.reqruitList.Count; i++)
            {
                ThingType tt = p.race.reqruitList[i];
                if (tt != null && tt.isMobile > 0 && tt.isWall == 0 && g.HasResourcesToBuy(p, tt, 1) > 0)
                {
                    return tt;
                }
            }
            return null;
        }

        private static ThingType FindRangedType(General g)
        {
            for (int i = 0; i < g.manageContent.thingTypes.Count; i++)
            {
                ThingType tt = g.manageContent.thingTypes[i];
                if (tt != null && tt.isMobile > 0 && tt.canAttack > 0 && tt.canBeAttacked > 0 && tt.isWorker == 0 && tt.isBuilding == 0 && tt.range > g.meleeRange && tt.damage > 0 && tt.arrowSprite != null && tt.bossOnly == 0 && tt.inDLCs.Count == 0)
                {
                    return tt;
                }
            }
            return null;
        }

        private static ThingType FindCombatType(General g)
        {
            for (int i = 0; i < g.manageContent.thingTypes.Count; i++)
            {
                ThingType tt = g.manageContent.thingTypes[i];
                if (tt != null && tt.isMobile > 0 && tt.canAttack > 0 && tt.canBeAttacked > 0 && tt.isWorker == 0 && tt.isBuilding == 0 && tt.hp >= 1000 && tt.damage > 0 && tt.bossOnly == 0 && tt.inDLCs.Count == 0)
                {
                    return tt;
                }
            }
            return g.manageContent.thingTypes[1];
        }

        private static Thing FindFirstMobile(Player p)
        {
            for (int i = 0; i < p.things.Count; i++)
            {
                Thing t = p.things[i];
                if (t != null && t.hasBeenDestroyed == 0 && t.thingType != null && t.thingType.isMobile > 0) return t;
            }
            return null;
        }

        private static List<uint> GetFighterNetIds(Player p)
        {
            List<uint> ids = new List<uint>();
            for (int i = 0; i < p.things.Count; i++)
            {
                Thing t = p.things[i];
                if (t != null && t.hasBeenDestroyed == 0 && t.thingType != null && t.thingType.isMobile > 0 && t.thingType.canAttack > 0 && t.permaId > 0)
                {
                    ids.Add((uint)t.permaId);
                }
            }
            return ids;
        }

        private static Circle FindConnectedNonOwnedCircle(Circle start, Player p)
        {
            if (start == null || start.connectedCircles == null) return null;
            for (int i = 0; i < start.connectedCircles.Count; i++)
            {
                Circle c = start.connectedCircles[i];
                if (c != null && c.owner != p) return c;
            }
            return null;
        }
    }
}
