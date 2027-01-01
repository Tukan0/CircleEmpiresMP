using System.Collections.Generic;
using CircleEmpiresMP.Protocol;
using UnityEngine;

namespace CircleEmpiresMP.Plugin
{
    public static class MatchSync
    {
        public static MatchStartSnapshotPacket BuildStartSnapshot(MultiplayerManager mgr, General g, int clientPlayerId, out HostFogTracker fogTracker)
        {
            SessionState s = mgr.Session;
            fogTracker = new HostFogTracker();
            fogTracker.Reset(g.circles.Count);
            fogTracker.Update(g, s.CurrentMode, clientPlayerId, 0);

            int[] raceIds = new int[g.players.Count];
            int[] startCircleIdxs = new int[g.players.Count];
            string[] names = new string[8];
            for (int i = 0; i < 8; i++) names[i] = s.PlayerNames != null && i < s.PlayerNames.Length ? (s.PlayerNames[i] ?? "") : "";
            for (int i = 0; i < g.players.Count; i++)
            {
                Player p = g.players[i];
                raceIds[i] = (p != null && p.race != null) ? p.race.id : 0;
                startCircleIdxs[i] = (p != null && p.startCircle != null) ? g.circles.IndexOf(p.startCircle) : -1;
            }

            MatchStartSnapshotPacket snap = new MatchStartSnapshotPacket
            {
                Mode = s.CurrentMode,
                GameModeId = g.gameMode != null ? g.gameMode.id : 1,
                MapSize = g.mapSize,
                Difficulty = g.difficulty,
                ActivePlayersNr = g.activePlayersNr,
                AiDifficultyIndex = g.activeAIDifficultyIndex,
                VictoryCondition = g.victoryCondition,
                Seed = g.seed,
                ClientPlayerId = clientPlayerId,
                BossCircleIdx = g.bossCircle != null ? g.circles.IndexOf(g.bossCircle) : -1,
                HumanPlayersCount = s.HumanPlayersCount,
                LevelDuration = g.levelDuration,
                AllowResourceUpgrades = s.AllowResourceUpgrades,
                PlayerRaceIds = raceIds,
                PlayerStartCircleIdxs = startCircleIdxs,
                PlayerNames = names
            };

            for (int i = 0; i < g.circles.Count; i++)
            {
                Circle c = g.circles[i];
                snap.Circles.Add(new CircleInitData
                {
                    Id = c.id,
                    X = c.currentPos.x,
                    Y = c.currentPos.y,
                    TerrainTypeId = c.terrainType != null ? c.terrainType.id : 0,
                    Difficulty = c.difficulty,
                    Richness = c.richness,
                    OwnerId = c.owner != null ? c.owner.id : 0,
                    VisibleToClient = fogTracker.IsVisible(i),
                    EverDiscoveredByClient = fogTracker.IsEverDiscovered(i)
                });
            }

            for (int i = 0; i < g.connections.Count; i++)
            {
                Connection conn = g.connections[i];
                if (conn == null || conn.circle1 == null || conn.circle2 == null) continue;
                int c1 = g.circles.IndexOf(conn.circle1);
                int c2 = g.circles.IndexOf(conn.circle2);
                if (c1 >= 0 && c2 >= 0)
                {
                    snap.Connections.Add(new ConnectionInitData { Circle1Idx = c1, Circle2Idx = c2 });
                }
            }

            for (int i = 0; i < g.allThings.Count; i++)
            {
                Thing t = g.allThings[i];
                if (t == null || t.hasBeenDestroyed > 0 || t.permaId <= 0) continue;
                snap.InitialThings.Add(HostWorldSync.BuildSpawnData(g, t));
            }

            if (clientPlayerId >= 0 && clientPlayerId < g.players.Count && g.players[clientPlayerId] != null)
            {
                snap.ClientEconomy = HostWorldSync.BuildEconomyData(g.players[clientPlayerId]);
            }

            return snap;
        }

        public static void RebuildClientWorld(MultiplayerManager mgr, GenerateMap gm, General g, MatchStartSnapshotPacket snap)
        {
            gm.mapWidth = g.mapSize;
            gm.mapHeight = g.mapSize;
            gm.maxDistanceBetweenConnectedCircles = g.circleSizeInNodes + 2 * g.halfConnectionLength + 1;

            using (NetSyncGuard.Enter())
            {
                g.levelDuration = snap.LevelDuration;
                // 1. Circles
                for (int i = 0; i < snap.Circles.Count; i++)
                {
                    CircleInitData ci = snap.Circles[i];
                    TerrainType tt = (ci.TerrainTypeId >= 0 && ci.TerrainTypeId < g.manageContent.terrainTypes.Count)
                        ? g.manageContent.terrainTypes[ci.TerrainTypeId]
                        : g.manageContent.terrainTypes[0];
                    Circle c = gm.CreateCircle(ci.Id, ci.X, ci.Y, tt, ci.Difficulty, ci.Richness, 0);
                    c.owner = (ci.OwnerId >= 0 && ci.OwnerId < g.players.Count) ? g.players[ci.OwnerId] : g.players[0];
                    c.contentIsCreated = 1;
                    c.RefreshWithTerrainType();
                    if (c.flagFlag != null)
                    {
                        c.flagFlag.color = g.manageUI.playerColorsOpaque[c.owner.id];
                    }
                }

                // 2. Start circles & boss circle
                for (int i = 0; i < snap.PlayerStartCircleIdxs.Length && i < g.players.Count; i++)
                {
                    int idx = snap.PlayerStartCircleIdxs[i];
                    if (idx >= 0 && idx < g.circles.Count)
                    {
                        g.players[i].startCircle = g.circles[idx];
                        if (i < g.startPositions.Count)
                        {
                            g.startPositions[i] = g.circles[idx].currentPos;
                        }
                    }
                }
                g.bossCircle = (snap.BossCircleIdx >= 0 && snap.BossCircleIdx < g.circles.Count)
                    ? g.circles[snap.BossCircleIdx]
                    : null;

                // 3. Connections
                for (int i = 0; i < snap.Connections.Count; i++)
                {
                    ConnectionInitData cd = snap.Connections[i];
                    if (cd.Circle1Idx >= 0 && cd.Circle1Idx < g.circles.Count && cd.Circle2Idx >= 0 && cd.Circle2Idx < g.circles.Count)
                    {
                        gm.CreateConnection(g.circles[cd.Circle1Idx], g.circles[cd.Circle2Idx], null, null);
                    }
                }
                gm.ConfigureConnectionsForAllCircles();

                // 4. Initial Things (registered with exact Host NetId)
                for (int i = 0; i < snap.InitialThings.Count; i++)
                {
                    mgr.ClientSync.SpawnSyncedThing(g, snap.InitialThings[i]);
                }

                // 5. Props (visual only) & exact client visibility
                for (int i = 0; i < snap.Circles.Count && i < g.circles.Count; i++)
                {
                    Circle c = g.circles[i];
                    CircleInitData ci = snap.Circles[i];
                    if (ci.VisibleToClient && c.propsGroup != null && c.propsGroup.transform.childCount <= 1)
                    {
                        GameReflect.CreateCircleProps(c);
                    }
                    mgr.ClientSync.ApplyClientCircleVisibility(g, c, ci.VisibleToClient, ci.EverDiscoveredByClient);
                }

                // 6. Client economy
                if (snap.ClientEconomy != null)
                {
                    ClientWorldSync.ApplyEconomyData(g, snap.ClientEconomy);
                }

                g.RefreshPlayerCircles();
                g.aStar.Reset();
                if (g.locallyControlledPlayer != null && g.locallyControlledPlayer.startCircle != null)
                {
                    g.manageUI.CameraToCircle(g.locallyControlledPlayer.startCircle);
                }
            }

            MpLog.Info("[CLIENT] Rebuilt world: circles=" + g.circles.Count
                + " conns=" + g.connections.Count
                + " things=" + mgr.Registry.Count
                + " localPlayer=P" + (g.locallyControlledPlayer != null ? g.locallyControlledPlayer.id : -1)
                + " terrainHash=" + ComputeTerrainHash(g));
        }

        public static int ComputeTerrainHash(General g)
        {
            if (g == null || g.circles == null) return 0;
            unchecked
            {
                int hash = 17;
                for (int i = 0; i < g.circles.Count; i++)
                {
                    Circle c = g.circles[i];
                    hash = hash * 31 + (c != null && c.terrainType != null ? c.terrainType.id : -1);
                }
                return hash;
            }
        }
    }
}
