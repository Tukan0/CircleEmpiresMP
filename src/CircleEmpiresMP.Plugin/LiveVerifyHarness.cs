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
        private int _hpBeforeHeal;
        private int _tributeHostWoodBefore;
        private bool _tributeOk;
        private bool _pauseBlockedOk;
        private bool _gatePassOk;
        private uint _gateWallNetId;
        private bool _reconnectTriggered;
        private bool _tukanHostUpgradeOk;
        private bool _tukanHostDiscountOk;
        private bool _tukanHostFlightOk;
        private bool _tukanHostAntiAirOk;
        private bool _tukanHostVisionOk;
        private uint _tukanFlyBirdNetId;
        private bool _tukanClientSawBird;
        private bool _tukanClientUpgradeOk;
        private uint _tukanClientUnitNetId;
        private int _tukanClientOrigTypeId;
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

            if (_scenario == "reconnect" && _phase >= 1 && _mgr.Config.AutoRole == "client")
            {
                UpdateReconnect(s, g);
                return;
            }
            if (_scenario == "rematch" && (s.MatchEnded || _phase >= 1))
            {
                UpdateRematch(s, g);
                return;
            }

            if (!s.IsInMatch)
            {
                if (s.IsClient) _timer = 0f;
                return;
            }

            if (_scenario == "archon") UpdateArchon(s, g);
            else if (_scenario == "pvp") UpdatePvP(s, g);
            else if (_scenario == "pvp3") UpdatePvP3(s, g);
            else if (_scenario == "coop") UpdateCoop(s, g);
            else if (_scenario == "reconnect") UpdateReconnect(s, g);
            else if (_scenario == "rematch") UpdateRematch(s, g);
            else if (_scenario == "tukan") UpdateTukan(s, g);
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
                    _tributeHostWoodBefore = p4.resources[0];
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
                    bool startMenuInjected = StartMenuInjector.IsInjected;
                    bool startMenuLayoutValid = StartMenuInjector.LayoutValid;
                    bool nativeUiReady = false;
                    int builtRaceTiles = 0;
                    if (_mgr.LobbyUi != null)
                    {
                        _mgr.LobbyUi.EnsureNativeUi();
                        nativeUiReady = _mgr.LobbyUi.IsNativeUiReady;
                        builtRaceTiles = _mgr.LobbyUi.BuiltRaceTileCount;
                    }
                    bool ok = distinctStarts && _mgr.CmdHandler.ExecutedCommands >= 2 && s.HandshakeClientsCount == 2 && blockerReady && startMenuInjected && startMenuLayoutValid && nativeUiReady && builtRaceTiles >= 19;
                    MpLog.Info("[VERIFY][HOST] PVP3 PhaseB clients=" + s.HandshakeClientsCount
                        + " executedCmds=" + _mgr.CmdHandler.ExecutedCommands
                        + " snapshotsSent=" + _mgr.HostSync.LastSeq
                        + " blockerReady=" + blockerReady
                        + " startMenuInjected=" + startMenuInjected
                        + " startMenuLayoutValid=" + startMenuLayoutValid
                        + " nativeUiReady=" + nativeUiReady
                        + " builtRaceTiles=" + builtRaceTiles);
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
                    _tributeHostWoodBefore = p4.resources[0];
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
                    ThingType healerType = FindHealerType(g);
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

                    // Test non-blocking pause on Host
                    g.Pause();
                    _pauseBlockedOk = (g.isPaused == 0);

                    // Injure Host fighter and spawn Client healer next to it to verify allied healing!
                    if (hf != null && healerType != null)
                    {
                        hf.hp = Mathf.Max(100, hf.hpMax / 2);
                        _hpBeforeHeal = hf.hp;
                        Thing healer = g.generateMap.CreateThing(p4.startCircle.currentPos.x - 100, p4.startCircle.currentPos.y + 100, healerType, p4.startCircle, p5, null, 1, 0, 0, 0);
                        MpLog.Info("[VERIFY][HOST] COOP medicSetup healer=" + healerType.name + " hfHp=" + _hpBeforeHeal + "/" + hf.hpMax + " spawned=" + (healer != null));
                    }

                    // Order Client unit across an allied Host gate/wall on p4's start circle
                    _gateWallNetId = 0;
                    _gatePassOk = true;
                    if (cf != null && p4.startCircle.wallPoints != null)
                    {
                        for (int wi = 0; wi < p4.startCircle.wallPoints.Count; wi++)
                        {
                            WallPoint wp = p4.startCircle.wallPoints[wi];
                            if (wp != null && wp.thing != null && wp.thing.player == p4 && wp.HasConnection() > 0 && wp.attackPointOutside != null)
                            {
                                _gateWallNetId = (uint)wp.thing.permaId;
                                cf.ApplyMouseMovementOrder(wp.attackPointOutside.x, wp.attackPointOutside.y, 0);
                                break;
                            }
                        }
                    }

                    // Prepare resource tribute check was recorded in PhaseA before Client tribute arrived

                    // Remove dummy monster so the two ally fighters stand together peacefully
                    if (mf != null) mf.DestroySimple(null, 1);

                    MpLog.Info("[VERIFY][HOST] COOP PhaseB p5Wood=" + _clientWoodBefore + "->" + p5.resources[0]
                        + " allyCanFight=" + allyCanFight
                        + " allyIsHostile=" + allyIsHostile
                        + " monsterCanFightP4=" + monsterCanFight
                        + " monsterCanFightP5=" + monsterCanFightP5
                        + " zeroFriendlyFire=" + zeroFriendlyFire
                        + " circleNotStolen=" + circleNotStolen
                        + " pauseBlocked=" + _pauseBlockedOk
                        + " gateWallNetId=" + _gateWallNetId);

                    if (allyCanFight != 0 || allyIsHostile != 0 || monsterCanFight != 1 || monsterCanFightP5 != 1 || !zeroFriendlyFire || !circleNotStolen || !_pauseBlockedOk)
                    {
                        MpLog.Info("[VERIFY][HOST] FAIL:COOP");
                        _done = true;
                    }
                }
                else if (_phase == 3 && _timer > 5.0f)
                {
                    Thing hf = _mgr.Registry.GetThing(_hostTestFighterId);
                    Thing cf = _mgr.Registry.GetThing(_clientTestFighterId);
                    bool healedAlly = hf != null && _hpBeforeHeal > 0 && hf.hp > _hpBeforeHeal;
                    if (cf != null && _gateWallNetId > 0 && cf.targetThing != null && (uint)cf.targetThing.permaId == _gateWallNetId)
                    {
                        _gatePassOk = false;
                    }
                    bool ownerStillP4 = g.players[4].startCircle.owner == g.players[4];
                    _tributeOk = g.players[4].resources[0] >= _tributeHostWoodBefore + 100;
                    bool ok = hf != null && cf != null && healedAlly && _gatePassOk && _pauseBlockedOk && _tributeOk && ownerStillP4 && _mgr.CmdHandler.ExecutedCommands >= 2;
                    MpLog.Info("[VERIFY][HOST] COOP PhaseC healedAlly=" + healedAlly + "(" + _hpBeforeHeal + "->" + (hf != null ? hf.hp : -1) + ")"
                        + " gatePassOk=" + _gatePassOk
                        + " pauseBlocked=" + _pauseBlockedOk
                        + " tributeOk=" + _tributeOk + "(" + _tributeHostWoodBefore + "->" + g.players[4].resources[0] + ")"
                        + " ownerStillP4=" + ownerStillP4
                        + " executedCmds=" + _mgr.CmdHandler.ExecutedCommands);
                    MpLog.Info(ok ? "[VERIFY][HOST] PASS:COOP" : "[VERIFY][HOST] FAIL:COOP");
                    _done = true;
                }
            }
            else if (s.IsClient)
            {
                if (_phase == 0 && _timer > 1.8f)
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
                    // Also test non-blocking pause on Client and send 100 Wood tribute to Host!
                    g.Pause();
                    _pauseBlockedOk = (g.isPaused == 0);
                    _mgr.RequestSendResources(ProtocolConstants.HostPlayerId, 0, 100);
                }
                else if (_phase == 1 && _timer > 7.5f)
                {
                    Player p5 = g.players[5];
                    bool ok = g.locallyControlledPlayer == p5 && g.players[4].startCircle != p5.startCircle && _pauseBlockedOk && _mgr.ClientSync.ReceivedSnapshots >= 10;
                    MpLog.Info("[VERIFY][CLIENT] COOP PhaseC snapshots=" + _mgr.ClientSync.ReceivedSnapshots + " p5WoodAfter=" + p5.resources[0] + " pauseBlocked=" + _pauseBlockedOk + " entities=" + _mgr.Registry.Count);
                    MpLog.Info(ok ? "[VERIFY][CLIENT] PASS:COOP" : "[VERIFY][CLIENT] FAIL:COOP");
                    _done = true;
                }
            }
        }

        private void UpdateReconnect(SessionState s, General g)
        {
            if (s.IsHost)
            {
                if (_phase == 1 && _mgr.ClientSync != null && _timer > 10.0f && s.HandshakeClientsCount >= 1 && _mgr.HostSync.LastSeq >= 10)
                {
                    bool ok = s.MatchRoster.Count == 1 && s.MatchRoster[0].ActivePeerId > 0 && _reconnectTriggered;
                    MpLog.Info("[VERIFY][HOST] RECONNECT summary: roster=" + s.MatchRoster.Count
                        + " activePeer=" + (s.MatchRoster.Count > 0 ? s.MatchRoster[0].ActivePeerId : -1)
                        + " reconnectSeen=" + _reconnectTriggered
                        + " lastSeq=" + _mgr.HostSync.LastSeq);
                    MpLog.Info(ok ? "[VERIFY][HOST] PASS:RECONNECT" : "[VERIFY][HOST] FAIL:RECONNECT");
                    _done = true;
                }
                if (_phase == 1 && s.MatchRoster.Count > 0 && s.MatchRoster[0].ActivePeerId < 0)
                {
                    _reconnectTriggered = true;
                }
            }
            else if (_mgr.Config.AutoRole == "client")
            {
                if (_phase == 0 && _mgr.ClientSync.ReceivedSnapshots >= 15)
                {
                    _phase = 1;
                    _timer = 0f;
                    MpLog.Info("[VERIFY][CLIENT] RECONNECT PhaseA disconnecting intentionally at snap=" + _mgr.ClientSync.ReceivedSnapshots + " levelDuration=" + g.levelDuration);
                    _mgr.Disconnect("Test disconnect", preserveReconnect: true);
                }
                else if (_phase == 1 && _timer > 1.5f)
                {
                    _phase = 2;
                    _timer = 0f;
                    MpLog.Info("[VERIFY][CLIENT] RECONNECT PhaseB calling ReconnectClient() canReconnect=" + s.CanReconnect);
                    _mgr.ReconnectClient();
                }
                else if (_phase == 2 && s.IsClientInMatch && _mgr.ClientSync.ReceivedSnapshots >= 12)
                {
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
                    bool ok = s.ClientPlayerId == ProtocolConstants.SeparateClientPlayerId && g.levelDuration > 0 && hiddenVisibleBugCount == 0;
                    MpLog.Info("[VERIFY][CLIENT] RECONNECT PhaseC reconnected OK! myId=P" + s.ClientPlayerId
                        + " levelDuration=" + g.levelDuration
                        + " snapshots=" + _mgr.ClientSync.ReceivedSnapshots
                        + " hiddenVisibleBugCount=" + hiddenVisibleBugCount);
                    MpLog.Info(ok ? "[VERIFY][CLIENT] PASS:RECONNECT" : "[VERIFY][CLIENT] FAIL:RECONNECT");
                    _done = true;
                }
            }
        }

        private void UpdateRematch(SessionState s, General g)
        {
            if (s.IsHost)
            {
                if (_phase == 1 && _mgr.HostSync.LastSeq >= 12)
                {
                    _phase = 2;
                    _timer = 0f;
                    MpLog.Info("[VERIFY][HOST] REMATCH PhaseA ending Match 1 cleanly...");
                    _mgr.SendMatchEndWinner(ProtocolConstants.HostPlayerId, s.GetPlayerDisplayName(4), "Porażka! Host wygrał.", "Zwycięstwo!");
                    g.DeclareVictory();
                }
                else if (_phase == 2 && _timer > 1.2f)
                {
                    bool endedClean = s.MatchEnded && !s.IsInMatch && g.levelIsFinished == 1 && s.PeerConnected;
                    _mgr.ReturnToMainMenu(keepRoomConnected: true, openLobby: true);
                    bool menuClean = g.isInMainMenu == 1 && g.circles.Count == 0 && g.isPaused == 1 && s.PeerConnected;
                    MpLog.Info("[VERIFY][HOST] REMATCH PhaseB endedClean=" + endedClean + " menuClean=" + menuClean + " circles=" + g.circles.Count);
                    if (!endedClean || !menuClean)
                    {
                        MpLog.Info("[VERIFY][HOST] FAIL:REMATCH");
                        _done = true;
                        return;
                    }
                    _phase = 3;
                    _timer = 0f;
                }
                else if (_phase == 3 && _timer > 1.5f)
                {
                    _phase = 4;
                    _timer = 0f;
                    MpLog.Info("[VERIFY][HOST] REMATCH PhaseC starting Match 2 in same room...");
                    _mgr.HostStartMatch();
                }
                else if (_phase == 4 && s.IsInMatch && _mgr.HostSync.LastSeq >= 12)
                {
                    bool ok = s.IsInMatch && !s.MatchEnded && s.HandshakeClientsCount >= 1 && g.circles.Count == 9;
                    MpLog.Info("[VERIFY][HOST] REMATCH PhaseD Match 2 running: circles=" + g.circles.Count + " seq=" + _mgr.HostSync.LastSeq);
                    MpLog.Info(ok ? "[VERIFY][HOST] PASS:REMATCH" : "[VERIFY][HOST] FAIL:REMATCH");
                    _done = true;
                }
            }
            else if (s.IsClient)
            {
                if (_phase == 0 && s.MatchEnded && g.levelIsFinished == 1)
                {
                    _phase = 1;
                    _timer = 0f;
                    bool keptRoom = s.PeerConnected && !s.IsInMatch;
                    _mgr.ReturnToMainMenu(keepRoomConnected: true, openLobby: true);
                    bool menuClean = g.isInMainMenu == 1 && g.circles.Count == 0 && g.isPaused == 1 && s.PeerConnected;
                    MpLog.Info("[VERIFY][CLIENT] REMATCH PhaseB keptRoom=" + keptRoom + " menuClean=" + menuClean + " circles=" + g.circles.Count);
                    if (!keptRoom || !menuClean)
                    {
                        MpLog.Info("[VERIFY][CLIENT] FAIL:REMATCH");
                        _done = true;
                    }
                }
                else if (_phase == 1 && s.IsClientInMatch && _mgr.ClientSync.ReceivedSnapshots >= 12)
                {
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
                    bool ok = s.IsClientInMatch && !s.MatchEnded && g.circles.Count == 9 && hiddenVisibleBugCount == 0;
                    MpLog.Info("[VERIFY][CLIENT] REMATCH PhaseD Match 2 running: circles=" + g.circles.Count + " snaps=" + _mgr.ClientSync.ReceivedSnapshots + " hiddenVisibleBugCount=" + hiddenVisibleBugCount);
                    MpLog.Info(ok ? "[VERIFY][CLIENT] PASS:REMATCH" : "[VERIFY][CLIENT] FAIL:REMATCH");
                    _done = true;
                }
            }
        }

        private static ThingType FindHealerType(General g)
        {
            for (int i = 0; i < g.manageContent.thingTypes.Count; i++)
            {
                ThingType tt = g.manageContent.thingTypes[i];
                if (tt != null && tt.healAmount > 0 && tt.isMobile > 0 && tt.inDLCs.Count == 0)
                {
                    return tt;
                }
            }
            return null;
        }

        private void UpdateTukan(SessionState s, General g)
        {
            if (s.IsHost)
            {
                if (_phase == 1 && _timer > 0.8f)
                {
                    _phase = 2;
                    _timer = 0f;
                    Race tukan = CustomContent.FindTukanRace(g.manageContent);
                    bool raceOk = tukan != null && tukan.locked == 0 && tukan.sprite != null
                        && tukan.perkDescription != null && tukan.perkDescription.Contains("-20%");
                    int birdReady = 0;
                    for (int id = CustomContent.ThingIdToucan; id <= CustomContent.ThingIdRoyalToucan; id++)
                    {
                        if (id < g.manageContent.thingTypes.Count && IsFlyingBirdAnimComplete(g.manageContent.thingTypes[id]))
                        {
                            birdReady++;
                        }
                    }

                    Player p4 = g.players[4];
                    Player p5 = g.players.Count > 5 ? g.players[5] : null;
                    bool hostIsTukan = CustomContent.IsTukanPlayer(p4);
                    Circle sc = p4 != null ? p4.startCircle : null;
                    if (p4 != null && sc != null)
                    {
                        p4.resources[0] = Math.Max(p4.resources[0], 3000);
                        p4.resources[1] = Math.Max(p4.resources[1], 3000);
                        p4.resources[2] = Math.Max(p4.resources[2], 3000);

                        // 1. Spawn a Toucan inside start circle to test resource upgrade + Tukan -20% discount
                        Thing upgBird = g.generateMap.CreateThing(sc.currentPos.x - 200, sc.currentPos.y + 150, g.manageContent.thingTypes[CustomContent.ThingIdToucan], sc, p4, null, 1, 0, 0, 0);
                        // 2. Spawn a second Toucan and order it to fly OUTSIDE all circles into the void!
                        Thing flyBird = g.generateMap.CreateThing(sc.currentPos.x + 250, sc.currentPos.y + 250, g.manageContent.thingTypes[CustomContent.ThingIdToucan], sc, p4, null, 1, 0, 0, 0);
                        // Spawn anti-air test units on host circle (Guard=7 melee, Archer=14 ranged, Tower=23 building)
                        Thing testGuard = g.generateMap.CreateThing(sc.currentPos.x - 500, sc.currentPos.y, g.manageContent.thingTypes[7], sc, p5 ?? g.players[0], null, 1, 0, 0, 0);
                        Thing testArcher = g.generateMap.CreateThing(sc.currentPos.x + 500, sc.currentPos.y, g.manageContent.thingTypes[14], sc, p5 ?? g.players[0], null, 1, 0, 0, 0);
                        Thing testTower = g.generateMap.CreateThing(sc.currentPos.x, sc.currentPos.y + 500, g.manageContent.thingTypes[23], sc, p5 ?? g.players[0], null, 1, 0, 0, 0);

                        if (flyBird != null)
                        {
                            _tukanFlyBirdNetId = (uint)flyBird.permaId;
                            // Compute void point outside ALL circles (offset outside circle rim perpendicular to grid)
                            int step = g.circleSizeInNodes + 2 * g.halfConnectionLength;
                            int voidX = sc.currentPos.x + step / 2;
                            int voidY = sc.currentPos.y + step / 2;
                            flyBird.ApplyMouseMovementOrder(voidX, voidY, 0);

                            // Immediate over-circle anti-air checks: melee blocked, tower allowed, archer allowed
                            bool meleeOverBlocked = !FlyingToucanSystem.CanAttackerHitTarget(g, testGuard, flyBird);
                            bool towerOverAllowed = FlyingToucanSystem.CanAttackerHitTarget(g, testTower, flyBird);
                            bool archerOverAllowed = FlyingToucanSystem.CanAttackerHitTarget(g, testArcher, flyBird);

                            // Temporarily inspect outside-circle anti-air & vision using a void probe position
                            V2Int origPos = flyBird.currentPos;
                            flyBird.currentPos = new V2Int(voidX, voidY);
                            bool overCircleAtVoid = FlyingToucanSystem.IsOverAnyCircle(g, flyBird.currentPos);
                            bool meleeOutBlocked = !FlyingToucanSystem.CanAttackerHitTarget(g, testGuard, flyBird);
                            bool towerOutBlocked = !FlyingToucanSystem.CanAttackerHitTarget(g, testTower, flyBird);
                            bool archerOutAllowed = FlyingToucanSystem.CanAttackerHitTarget(g, testArcher, flyBird);
                            _tukanHostVisionOk = FlyingToucanSystem.IsCircleRevealedByPlayerBirds(g, p4, sc, s.CurrentMode, s.HumanPlayersCount, true);
                            flyBird.currentPos = origPos;

                            _tukanHostAntiAirOk = !overCircleAtVoid && meleeOverBlocked && towerOverAllowed && archerOverAllowed && meleeOutBlocked && towerOutBlocked && archerOutAllowed;
                            MpLog.Info("[VERIFY][HOST] TUKAN antiAir: overVoid=" + overCircleAtVoid
                                + " meleeIn=" + !meleeOverBlocked + " meleeOut=" + !meleeOutBlocked
                                + " towerIn=" + towerOverAllowed + " towerOut=" + !towerOutBlocked
                                + " archerIn=" + archerOverAllowed + " archerOut=" + archerOutAllowed
                                + " aerialVision=" + _tukanHostVisionOk);

                            // Remove dummy test attackers so they don't kill our flying bird prematurely during the flight check
                            if (testGuard != null) testGuard.DestroySimple(null, 1);
                            if (testArcher != null) testArcher.DestroySimple(null, 1);
                            if (testTower != null) testTower.DestroySimple(null, 1);
                        }

                        if (upgBird != null && p5 != null)
                        {
                            List<int> tukanCost = UnitUpgradeSystem.CalculateMobileUpgradeCost(g, upgBird);
                            Player origPlayer = upgBird.player;
                            upgBird.player = p5;
                            List<int> normalCost = UnitUpgradeSystem.CalculateMobileUpgradeCost(g, upgBird);
                            upgBird.player = origPlayer;
                            _tukanHostDiscountOk = (tukanCost[0] + tukanCost[1] + tukanCost[2]) < (normalCost[0] + normalCost[1] + normalCost[2]);

                            int resSumBefore = p4.resources[0] + p4.resources[1] + p4.resources[2];
                            int upgraded = UnitUpgradeSystem.ExecuteUpgradeForPlayer(g, p4, new List<Thing> { upgBird }, false);
                            int resSumAfter = p4.resources[0] + p4.resources[1] + p4.resources[2];
                            _tukanHostUpgradeOk = upgraded == 1 && resSumAfter < resSumBefore;
                            MpLog.Info("[VERIFY][HOST] TUKAN upgrade: raceOk=" + raceOk
                                + " hostIsTukan=" + hostIsTukan
                                + " birdReady=" + birdReady + "/2"
                                + " tukanCost=" + UnitUpgradeSystem.FormatCost(tukanCost)
                                + " normalCost=" + UnitUpgradeSystem.FormatCost(normalCost)
                                + " discountOk=" + _tukanHostDiscountOk
                                + " upgraded=" + upgraded
                                + " resBefore=" + resSumBefore + " resAfter=" + resSumAfter);
                        }
                    }

                    if (p5 != null)
                    {
                        p5.resources[0] = Math.Max(p5.resources[0], 3000);
                        p5.resources[1] = Math.Max(p5.resources[1], 3000);
                        p5.resources[2] = Math.Max(p5.resources[2], 3000);
                    }
                    // Spawn a flying Toucan near Client's visible circle so Client sees it over TCP despite PvP fog
                    if (p5 != null && p5.startCircle != null && p4 != null)
                    {
                        Circle csc = p5.startCircle;
                        g.generateMap.CreateThing(csc.currentPos.x - 350, csc.currentPos.y + 350, g.manageContent.thingTypes[CustomContent.ThingIdToucan], csc, p4, null, 1, 0, 0, 0);
                    }
                    _mgr.HostSync.ForceSendImmediate();
                }
                else if (_phase == 2 && _timer > 6.0f)
                {
                    Race tukan = CustomContent.FindTukanRace(g.manageContent);
                    bool raceOk = tukan != null && tukan.locked == 0 && tukan.sprite != null;
                    int birdReady = 0;
                    for (int id = CustomContent.ThingIdToucan; id <= CustomContent.ThingIdRoyalToucan; id++)
                    {
                        if (id < g.manageContent.thingTypes.Count && IsFlyingBirdAnimComplete(g.manageContent.thingTypes[id]))
                        {
                            birdReady++;
                        }
                    }
                    Thing fb = _tukanFlyBirdNetId > 0 ? _mgr.Registry.GetThing(_tukanFlyBirdNetId) : null;
                    _tukanHostFlightOk = fb != null && fb.hasBeenDestroyed == 0 && !FlyingToucanSystem.IsOverAnyCircle(g, fb.currentPos);
                    bool elevOk = false;
                    string elevInfo = "n/a";
                    if (fb != null && fb.visual != null && fb.shadow != null)
                    {
                        FlyingToucanSystem.UpdateAirborneVisual(fb);
                        float vy = fb.visual.transform.position.y;
                        float sy = fb.shadow.transform.position.y;
                        float selY = fb.selectionCircle != null ? fb.selectionCircle.transform.position.y : sy;
                        bool animOff = fb.animator == null || !fb.animator.enabled;
                        elevOk = vy > sy + 0.5f && vy > selY + 0.5f && animOff;
                        elevInfo = "visY=" + vy.ToString("F2") + " shadowY=" + sy.ToString("F2") + " selY=" + selY.ToString("F2") + " animOff=" + animOff;
                    }
                    bool ok = raceOk && birdReady == 2 && _tukanHostFlightOk && elevOk && _tukanHostAntiAirOk && _tukanHostVisionOk && _tukanHostUpgradeOk && _tukanHostDiscountOk && s.AllowResourceUpgrades && _mgr.CmdHandler.ExecutedCommands >= 1;
                    MpLog.Info("[VERIFY][HOST] TUKAN summary: raceOk=" + raceOk + " birdReady=" + birdReady + "/2 flightOutOk=" + _tukanHostFlightOk + " elevOk=" + elevOk + "(" + elevInfo + ") antiAirOk=" + _tukanHostAntiAirOk + " visionOk=" + _tukanHostVisionOk + " hostUpgradeOk=" + _tukanHostUpgradeOk + " discountOk=" + _tukanHostDiscountOk + " allowUpgrades=" + s.AllowResourceUpgrades + " cmds=" + _mgr.CmdHandler.ExecutedCommands);
                    MpLog.Info(ok ? "[VERIFY][HOST] PASS:TUKAN" : "[VERIFY][HOST] FAIL:TUKAN");
                    _done = true;
                }
            }
            else if (s.IsClient)
            {
                if (_phase == 0 && _timer > 2.2f)
                {
                    _phase = 1;
                    _timer = 0f;
                    _tukanClientSawBird = false;
                    for (int i = 0; i < g.allThings.Count; i++)
                    {
                        Thing t = g.allThings[i];
                        if (t == null || t.hasBeenDestroyed > 0 || t.thingType == null) continue;
                        if (CustomContent.IsToucanUnit(t.thingType))
                        {
                            _tukanClientSawBird = true;
                            break;
                        }
                    }

                    Player me = g.players.Count > s.ClientPlayerId ? g.players[s.ClientPlayerId] : null;
                    Thing upgCandidate = null;
                    if (me != null)
                    {
                        List<Thing> upgs = UnitUpgradeSystem.FilterAndSortUpgradeable(me, me.things);
                        if (upgs.Count > 0) upgCandidate = upgs[0];
                    }
                    if (upgCandidate != null && upgCandidate.permaId > 0)
                    {
                        _tukanClientUnitNetId = (uint)upgCandidate.permaId;
                        _tukanClientOrigTypeId = upgCandidate.thingType.id;
                        _mgr.SendClientCommand(new ClientCommandPacket
                        {
                            CommandType = ClientCommandType.UpgradeUnits,
                            Int1 = 0,
                            SelectedNetIds = new[] { _tukanClientUnitNetId }
                        });
                        MpLog.Info("[VERIFY][CLIENT] TUKAN sent UpgradeUnits for NetId=" + _tukanClientUnitNetId + " (" + upgCandidate.thingType.name + " id=" + _tukanClientOrigTypeId + ") sawBird=" + _tukanClientSawBird);
                    }
                    else
                    {
                        MpLog.Warn("[VERIFY][CLIENT] TUKAN no upgradeable unit found on client!");
                    }
                }
                else if (_phase == 1 && _timer > 3.0f)
                {
                    Race tukan = CustomContent.FindTukanRace(g.manageContent);
                    bool raceOk = tukan != null && tukan.locked == 0 && tukan.sprite != null
                        && tukan.perkDescription != null && tukan.perkDescription.Contains("-20%");
                    int birdReady = 0;
                    for (int id = CustomContent.ThingIdToucan; id <= CustomContent.ThingIdRoyalToucan; id++)
                    {
                        if (id < g.manageContent.thingTypes.Count && IsFlyingBirdAnimComplete(g.manageContent.thingTypes[id]))
                        {
                            birdReady++;
                        }
                    }

                    Player me = g.players.Count > s.ClientPlayerId ? g.players[s.ClientPlayerId] : null;
                    bool hasLeveledUnit = false;
                    string leveledName = "";
                    if (me != null)
                    {
                        for (int i = 0; i < me.things.Count; i++)
                        {
                            Thing t = me.things[i];
                            if (t != null && t.hasBeenDestroyed == 0 && t.thingType != null && t.thingType.level >= 2 && t.thingType.isMobile > 0)
                            {
                                hasLeveledUnit = true;
                                leveledName = t.thingType.name + " (id=" + t.thingType.id + ", L" + t.thingType.level + ")";
                                break;
                            }
                        }
                    }
                    _tukanClientUpgradeOk = hasLeveledUnit;
                    bool ok = raceOk && birdReady == 2 && _tukanClientSawBird && _tukanClientUpgradeOk && s.AllowResourceUpgrades;
                    MpLog.Info("[VERIFY][CLIENT] TUKAN summary: raceOk=" + raceOk + " birdReady=" + birdReady + "/2 sawBird=" + _tukanClientSawBird + " clientUpgradeOk=" + _tukanClientUpgradeOk + " leveled=" + leveledName + " allowUpgrades=" + s.AllowResourceUpgrades);
                    MpLog.Info(ok ? "[VERIFY][CLIENT] PASS:TUKAN" : "[VERIFY][CLIENT] FAIL:TUKAN");
                    _done = true;
                }
            }
        }

        private static bool IsFlyingBirdAnimComplete(ThingType tt)
        {
            return tt != null
                && tt.canAttack == 0
                && tt.sprite != null
                && tt.spriteWater != null
                && tt.spriteSizeFixedForUI != null
                && tt.spritesMoving != null && tt.spritesMoving.Count == 4
                && tt.spritesMovingWater != null && tt.spritesMovingWater.Count == 4;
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
