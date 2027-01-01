using System;
using CircleEmpiresMP.Protocol;
using Xunit;

namespace CircleEmpiresMP.Tests
{
    public class ProtocolTests
    {
        [Fact]
        public void PacketFraming_RoundTrip_Works()
        {
            byte[] payload = new byte[] { 10, 20, 30, 40, 255 };
            using (var ms = new System.IO.MemoryStream())
            {
                PacketFraming.WriteFrame(ms, PacketType.ClientCommand, payload);
                ms.Position = 0;

                RawPacket outPkt;
                Assert.True(PacketFraming.TryReadFrame(ms, out outPkt));
                Assert.Equal(PacketType.ClientCommand, outPkt.Type);
                Assert.Equal(payload, outPkt.Payload);
            }
        }

        [Fact]
        public void PacketFraming_FragmentedOneByteReads_Works()
        {
            byte[] raw;
            using (var ms = new System.IO.MemoryStream())
            {
                PacketFraming.WriteFrame(ms, PacketType.Notice, new NoticePacket { Message = "Czesc!" }.ToBytes());
                raw = ms.ToArray();
            }

            using (var frag = new OneByteReadStream(raw))
            {
                RawPacket outPkt;
                Assert.True(PacketFraming.TryReadFrame(frag, out outPkt));
                Assert.Equal(PacketType.Notice, outPkt.Type);
                Assert.Equal("Czesc!", NoticePacket.FromBytes(outPkt.Payload).Message);
            }
        }

        [Fact]
        public void PacketFraming_OversizedLength_Throws()
        {
            byte[] bad = new byte[5];
            int huge = ProtocolConstants.MaxPacketSize + 10;
            bad[0] = (byte)(huge & 0xFF);
            bad[1] = (byte)((huge >> 8) & 0xFF);
            bad[2] = (byte)((huge >> 16) & 0xFF);
            bad[3] = (byte)((huge >> 24) & 0xFF);
            bad[4] = (byte)PacketType.Ping;

            using (var ms = new System.IO.MemoryStream(bad))
            {
                RawPacket p;
                Assert.Throws<System.IO.IOException>(() => PacketFraming.TryReadFrame(ms, out p));
            }
        }

        [Fact]
        public void PacketFraming_TruncatedEof_ReturnsFalse()
        {
            using (var ms = new System.IO.MemoryStream(new byte[] { 10, 0, 0 }))
            {
                RawPacket p;
                Assert.False(PacketFraming.TryReadFrame(ms, out p));
            }
        }

        [Fact]
        public void AllPackets_RoundTrip_PreservesFields()
        {
            var hello = HelloPacket.FromBytes(new HelloPacket { ProtocolVersion = 1, PlayerName = "Gracz" }.ToBytes());
            Assert.Equal(1, hello.ProtocolVersion);
            Assert.Equal("Gracz", hello.PlayerName);

            var ack = HelloAckPacket.FromBytes(new HelloAckPacket { Accepted = false, ProtocolVersion = 9, Message = "Bad version", AssignedPeerId = 2 }.ToBytes());
            Assert.False(ack.Accepted);
            Assert.Equal(9, ack.ProtocolVersion);
            Assert.Equal("Bad version", ack.Message);
            Assert.Equal(2, ack.AssignedPeerId);

            var lobbyIn = new LobbyStatePacket
            {
                Mode = MpMode.SeparateCoop,
                GameModeId = 2,
                MapSize = 4,
                Difficulty = 2200,
                AiCount = 1,
                AiDifficultyIndex = 2,
                Seed = 987654321u,
                HostRaceId = 1,
                ClientRaceId = 3,
                ClientReady = true,
                HostName = "HostPL",
                ClientName = "ClientPL",
                MatchStarting = true,
                MaxPlayers = 4,
                AllowResourceUpgrades = false
            };
            lobbyIn.Players.Add(new LobbyPlayerSlot { PeerId = 0, PlayerId = 4, Name = "HostPL", RaceId = 1, Ready = true, IsHost = true });
            lobbyIn.Players.Add(new LobbyPlayerSlot { PeerId = 1, PlayerId = 5, Name = "Gracz2", RaceId = 2, Ready = true, PingMs = 24 });
            lobbyIn.Players.Add(new LobbyPlayerSlot { PeerId = 2, PlayerId = 6, Name = "Gracz3", RaceId = 3, Ready = false, PingMs = 45 });
            var lobby = LobbyStatePacket.FromBytes(lobbyIn.ToBytes());
            Assert.Equal(MpMode.SeparateCoop, lobby.Mode);
            Assert.Equal(2, lobby.GameModeId);
            Assert.Equal(4, lobby.MapSize);
            Assert.Equal(2200, lobby.Difficulty);
            Assert.Equal(1, lobby.AiCount);
            Assert.Equal(987654321u, lobby.Seed);
            Assert.Equal(3, lobby.ClientRaceId);
            Assert.True(lobby.ClientReady);
            Assert.True(lobby.MatchStarting);
            Assert.Equal(4, lobby.MaxPlayers);
            Assert.Equal(3, lobby.Players.Count);
            Assert.Equal("Gracz3", lobby.Players[2].Name);
            Assert.Equal(6, lobby.Players[2].PlayerId);
            Assert.Equal(45, lobby.Players[2].PingMs);
            Assert.False(lobby.AllowResourceUpgrades);

            var clu = ClientLobbyUpdatePacket.FromBytes(new ClientLobbyUpdatePacket { ClientRaceId = 5, ClientReady = true, ClientName = "Bartek" }.ToBytes());
            Assert.Equal(5, clu.ClientRaceId);
            Assert.True(clu.ClientReady);
            Assert.Equal("Bartek", clu.ClientName);

            var start = new MatchStartSnapshotPacket
            {
                Mode = MpMode.SeparatePvP,
                GameModeId = 1,
                MapSize = 3,
                Difficulty = 1600,
                ActivePlayersNr = 2,
                AiDifficultyIndex = 1,
                VictoryCondition = 1,
                Seed = 42u,
                ClientPlayerId = 5,
                BossCircleIdx = -1,
                HumanPlayersCount = 3,
                LevelDuration = 12345,
                AllowResourceUpgrades = false,
                PlayerRaceIds = new[] { 0, 0, 0, 0, 1, 2, 3 },
                PlayerStartCircleIdxs = new[] { -1, -1, -1, -1, 0, 8, 2 },
                PlayerNames = new[] { "", "", "", "", "Host", "P2", "P3", "" }
            };
            start.Circles.Add(new CircleInitData { Id = 0, X = 0, Y = 0, TerrainTypeId = 1, Difficulty = 10, Richness = 1000, OwnerId = 4, VisibleToClient = false, EverDiscoveredByClient = false });
            start.Connections.Add(new ConnectionInitData { Circle1Idx = 0, Circle2Idx = 1 });
            start.InitialThings.Add(new ThingSpawnData { NetId = 2, ThingTypeId = 5, PlayerId = 4, CircleIdx = 0, X = 100, Y = 200, Hp = 500, HpMax = 500, WallArea = -1 });
            start.ClientEconomy = new PlayerEconomyData { PlayerId = 5, Resources = new[] { 100, 200, 300, 0 }, ResourcesHarvestedEver = new[] { 0, 0, 0, 0 }, TechResearched = new[] { 0, 1 }, TechLocked = new[] { 1, 0 }, ThingLocked = new[] { 0, 1 }, ThingBuilt = new[] { 1, 0 } };
            var startRt = MatchStartSnapshotPacket.FromBytes(start.ToBytes());
            Assert.Equal(MpMode.SeparatePvP, startRt.Mode);
            Assert.Equal(5, startRt.ClientPlayerId);
            Assert.Equal(3, startRt.HumanPlayersCount);
            Assert.Equal(12345, startRt.LevelDuration);
            Assert.Equal("P3", startRt.PlayerNames[6]);
            Assert.Single(startRt.Circles);
            Assert.Single(startRt.Connections);
            Assert.Single(startRt.InitialThings);
            Assert.Equal(200, startRt.ClientEconomy.Resources[1]);
            Assert.False(startRt.AllowResourceUpgrades);

            Assert.Equal(6, ProtocolConstants.ProtocolVersion);

            var delta = new WorldDeltaSnapshotPacket
            {
                Seq = 77,
                LevelDuration = 5432,
                IsPaused = true,
                LastProcessedCmdSeq = 19
            };
            delta.UpdatedThings.Add(new ThingDeltaData
            {
                NetId = 12,
                Mask = ThingDirtyFlags.Pos | ThingDirtyFlags.Hp | ThingDirtyFlags.Status,
                X = 555,
                Y = 666,
                Hp = 123,
                HpMax = 456,
                StatusFlags = ThingStatusFlags.Burning | ThingStatusFlags.Frozen
            });
            delta.DestroyedNetIds.Add(99);
            delta.CircleDeltas.Add(new CircleDeltaData { CircleIdx = 3, OwnerId = 5, VisibleToClient = true, EverDiscoveredByClient = true });
            delta.Arrows.Add(new ArrowVisualEvent { ThingTypeId = 10, StartX = 1, StartY = 2, EndX = 3, EndY = 4 });
            delta.Attacks.Add(new AttackVisualEvent { AttackerNetId = 42, TargetNetId = 99 });
            var deltaRt = WorldDeltaSnapshotPacket.FromBytes(delta.ToBytes());
            Assert.Equal(77u, deltaRt.Seq);
            Assert.True(deltaRt.IsPaused);
            Assert.Equal(19u, deltaRt.LastProcessedCmdSeq);
            Assert.Single(deltaRt.UpdatedThings);
            Assert.Equal(555, deltaRt.UpdatedThings[0].X);
            Assert.Equal(123, deltaRt.UpdatedThings[0].Hp);
            Assert.Equal(0, deltaRt.UpdatedThings[0].Xp);
            Assert.Equal(99u, deltaRt.DestroyedNetIds[0]);
            Assert.Equal(5, deltaRt.CircleDeltas[0].OwnerId);
            Assert.Equal(4, deltaRt.Arrows[0].EndY);
            Assert.Single(deltaRt.Attacks);
            Assert.Equal(42u, deltaRt.Attacks[0].AttackerNetId);
            Assert.Equal(99u, deltaRt.Attacks[0].TargetNetId);

            var cmd = ClientCommandPacket.FromBytes(new ClientCommandPacket
            {
                CommandType = ClientCommandType.SendResources,
                CmdSeq = 33,
                X = 250,
                Y = 5678,
                Int1 = 4,
                Int2 = 2,
                Byte1 = 99,
                TargetNetId = 55,
                SelectedNetIds = new uint[] { 10, 11, 12 }
            }.ToBytes());
            Assert.Equal(ClientCommandType.SendResources, cmd.CommandType);
            Assert.Equal(250, cmd.X);
            Assert.Equal(4, cmd.Int1);
            Assert.Equal(2, cmd.Int2);
            Assert.Equal(33u, cmd.CmdSeq);
            Assert.Equal(new uint[] { 10, 11, 12 }, cmd.SelectedNetIds);

            var upgCmd = ClientCommandPacket.FromBytes(new ClientCommandPacket
            {
                CommandType = ClientCommandType.UpgradeUnits,
                CmdSeq = 44,
                Int1 = 1,
                SelectedNetIds = new uint[] { 101, 102, 103 }
            }.ToBytes());
            Assert.Equal(ClientCommandType.UpgradeUnits, upgCmd.CommandType);
            Assert.Equal(44u, upgCmd.CmdSeq);
            Assert.Equal(1, upgCmd.Int1);
            Assert.Equal(new uint[] { 101, 102, 103 }, upgCmd.SelectedNetIds);

            var end = MatchEndPacket.FromBytes(new MatchEndPacket { Result = 1, Message = "GG" }.ToBytes());
            Assert.Equal(1, end.Result);
            Assert.Equal("GG", end.Message);

            var ping = PingPongPacket.FromBytes(new PingPongPacket { TimestampTicks = 123456789L }.ToBytes());
            Assert.Equal(123456789L, ping.TimestampTicks);
        }

        [Fact]
        public void TcpTransport_LoopbackHandshakeAndBurst_Works()
        {
            int port = 27991;
            using (var host = new TcpTransport())
            using (var client = new TcpTransport())
            {
                host.StartHost(port);
                client.StartClient("127.0.0.1", port);

                bool hostGotHello = false;
                bool clientGotAck = false;
                int hostGotCmds = 0;

                var sw = System.Diagnostics.Stopwatch.StartNew();
                while (sw.ElapsedMilliseconds < 4000 && !(hostGotHello && clientGotAck && hostGotCmds == 5))
                {
                    host.Poll(
                        (peerId, ep) => { },
                        (peerId, r) => { },
                        (peerId, pkt) =>
                        {
                            if (pkt.Type == PacketType.Hello)
                            {
                                var h = HelloPacket.FromBytes(pkt.Payload);
                                hostGotHello = h.ProtocolVersion == ProtocolConstants.ProtocolVersion;
                                host.SendTo(peerId, PacketType.HelloAck, new HelloAckPacket { Accepted = true, ProtocolVersion = ProtocolConstants.ProtocolVersion, Message = "OK", AssignedPeerId = peerId }.ToBytes());
                            }
                            else if (pkt.Type == PacketType.ClientCommand)
                            {
                                hostGotCmds++;
                            }
                        });

                    client.Poll(
                        (peerId, ep) => client.SendTo(0, PacketType.Hello, new HelloPacket { ProtocolVersion = ProtocolConstants.ProtocolVersion, PlayerName = "T" }.ToBytes()),
                        (peerId, r) => { },
                        (peerId, pkt) =>
                        {
                            if (pkt.Type == PacketType.HelloAck)
                            {
                                clientGotAck = HelloAckPacket.FromBytes(pkt.Payload).Accepted;
                                for (int i = 0; i < 5; i++)
                                {
                                    client.SendTo(0, PacketType.ClientCommand, new ClientCommandPacket { CommandType = ClientCommandType.TogglePause }.ToBytes());
                                }
                            }
                        });

                    System.Threading.Thread.Sleep(10);
                }

                Assert.True(hostGotHello);
                Assert.True(clientGotAck);
                Assert.Equal(5, hostGotCmds);
            }
        }

        [Fact]
        public void TcpTransport_MultiClient_HostAndThreeClients_Works()
        {
            int port = 27993;
            using (var host = new TcpTransport())
            using (var c1 = new TcpTransport())
            using (var c2 = new TcpTransport())
            using (var c3 = new TcpTransport())
            {
                host.StartHost(port);
                c1.StartClient("127.0.0.1", port);
                c2.StartClient("127.0.0.1", port);
                c3.StartClient("127.0.0.1", port);

                var hostHellos = new System.Collections.Generic.HashSet<int>();
                var assignedIds = new int[3];
                var gotBroadcast = new bool[3];
                var gotDirect = new bool[3];
                TcpTransport[] clients = { c1, c2, c3 };

                var sw = System.Diagnostics.Stopwatch.StartNew();
                bool sentBroadcast = false;
                while (sw.ElapsedMilliseconds < 4000)
                {
                    host.Poll(
                        (peerId, ep) => { },
                        (peerId, r) => { },
                        (peerId, pkt) =>
                        {
                            if (pkt.Type == PacketType.Hello)
                            {
                                hostHellos.Add(peerId);
                                host.SendTo(peerId, PacketType.HelloAck, new HelloAckPacket
                                {
                                    Accepted = true,
                                    ProtocolVersion = ProtocolConstants.ProtocolVersion,
                                    Message = "OK",
                                    AssignedPeerId = peerId
                                }.ToBytes());
                            }
                        });

                    for (int i = 0; i < 3; i++)
                    {
                        int idx = i;
                        clients[i].Poll(
                            (pid, ep) => clients[idx].SendTo(0, PacketType.Hello, new HelloPacket { ProtocolVersion = ProtocolConstants.ProtocolVersion, PlayerName = "C" + (idx + 1) }.ToBytes()),
                            (pid, r) => { },
                            (pid, pkt) =>
                            {
                                if (pkt.Type == PacketType.HelloAck)
                                {
                                    assignedIds[idx] = HelloAckPacket.FromBytes(pkt.Payload).AssignedPeerId;
                                }
                                else if (pkt.Type == PacketType.Notice)
                                {
                                    string msg = NoticePacket.FromBytes(pkt.Payload).Message;
                                    if (msg == "ALL") gotBroadcast[idx] = true;
                                    if (msg == "DIRECT:" + assignedIds[idx]) gotDirect[idx] = true;
                                }
                            });
                    }

                    if (!sentBroadcast && hostHellos.Count == 3 && assignedIds[0] > 0 && assignedIds[1] > 0 && assignedIds[2] > 0)
                    {
                        sentBroadcast = true;
                        host.Broadcast(PacketType.Notice, new NoticePacket { Message = "ALL" }.ToBytes());
                        for (int i = 0; i < 3; i++)
                        {
                            host.SendTo(assignedIds[i], PacketType.Notice, new NoticePacket { Message = "DIRECT:" + assignedIds[i] }.ToBytes());
                        }
                    }

                    if (gotBroadcast[0] && gotBroadcast[1] && gotBroadcast[2] && gotDirect[0] && gotDirect[1] && gotDirect[2])
                        break;
                    System.Threading.Thread.Sleep(10);
                }

                Assert.Equal(3, hostHellos.Count);
                Assert.True(assignedIds[0] != assignedIds[1] && assignedIds[1] != assignedIds[2] && assignedIds[0] != assignedIds[2]);
                Assert.All(gotBroadcast, Assert.True);
                Assert.All(gotDirect, Assert.True);

                // Disconnect middle client and verify other 2 stay connected
                host.DisconnectPeer(assignedIds[1], "test");
                System.Threading.Thread.Sleep(250);
                Assert.Equal(2, host.ConnectedPeerCount);
            }
        }

        [Fact]
        public void AllianceRules_FourPlayerMatrix_IsCorrect()
        {
            // 3 humans in SeparateCoop: P4, P5, P6 allied; P7 AI is hostile
            Assert.True(AllianceRules.ArePlayersAllied(MpMode.SeparateCoop, 4, 6, 3));
            Assert.True(AllianceRules.ArePlayersAllied(MpMode.SeparateCoop, 5, 6, 3));
            Assert.False(AllianceRules.ArePlayersAllied(MpMode.SeparateCoop, 4, 7, 3));
            Assert.False(AllianceRules.ArePlayersAllied(MpMode.SeparateCoop, 6, 7, 3));

            // 4 humans in SeparateCoop: P4..P7 all allied, hostile to passive 0..3
            Assert.True(AllianceRules.ArePlayersAllied(MpMode.SeparateCoop, 4, 7, 4));
            Assert.True(AllianceRules.ArePlayersAllied(MpMode.SeparateCoop, 6, 7, 4));
            Assert.False(AllianceRules.ArePlayersAllied(MpMode.SeparateCoop, 7, 0, 4));

            // SeparatePvP: all 4 mutually hostile
            Assert.False(AllianceRules.ArePlayersAllied(MpMode.SeparatePvP, 4, 6, 4));
            Assert.False(AllianceRules.ArePlayersAllied(MpMode.SeparatePvP, 5, 7, 4));
            Assert.True(AllianceRules.ArePlayersHostile(MpMode.SeparatePvP, 6, 7, 4));

            // Slot -> player ID mapping
            Assert.Equal(4, AllianceRules.GetPlayerIdForSlot(MpMode.ArchonCoop, 2));
            Assert.Equal(4, AllianceRules.GetPlayerIdForSlot(MpMode.SeparatePvP, 0));
            Assert.Equal(5, AllianceRules.GetPlayerIdForSlot(MpMode.SeparatePvP, 1));
            Assert.Equal(6, AllianceRules.GetPlayerIdForSlot(MpMode.SeparatePvP, 2));
            Assert.Equal(7, AllianceRules.GetPlayerIdForSlot(MpMode.SeparatePvP, 3));

            // Max AI counts
            Assert.Equal(3, AllianceRules.GetMaxAiCount(MpMode.ArchonCoop, 4));
            Assert.Equal(2, AllianceRules.GetMaxAiCount(MpMode.SeparatePvP, 2));
            Assert.Equal(1, AllianceRules.GetMaxAiCount(MpMode.SeparatePvP, 3));
            Assert.Equal(0, AllianceRules.GetMaxAiCount(MpMode.SeparateCoop, 4));
        }

        [Fact]
        public void LanDiscovery_HostBeaconAndBrowser_DiscoversGameOnLoopback()
        {
            int discPort = 27996;
            using (var hostDisc = new LanDiscovery())
            using (var browserDisc = new LanDiscovery())
            {
                hostDisc.StartHosting(() => new LanBeaconData
                {
                    ProtocolVersion = ProtocolConstants.ProtocolVersion,
                    TcpPort = 25565,
                    Mode = MpMode.SeparatePvP,
                    GameModeId = 1,
                    MapSize = 4,
                    Difficulty = 2200,
                    AiCount = 1,
                    PlayerCount = 1,
                    MaxPlayers = 2,
                    InMatch = false,
                    HostName = "TukanHost",
                    RoomName = "Testowy Pokoj"
                }, discPort);

                browserDisc.StartBrowsing(discPort);
                var sw = System.Diagnostics.Stopwatch.StartNew();
                System.Collections.Generic.List<DiscoveredGame> found = null;
                while (sw.ElapsedMilliseconds < 2500)
                {
                    browserDisc.SendProbe();
                    found = browserDisc.GetGames();
                    if (found.Count > 0) break;
                    System.Threading.Thread.Sleep(50);
                }

                Assert.NotNull(found);
                Assert.NotEmpty(found);
                DiscoveredGame g = found[0];
                Assert.Equal(ProtocolConstants.ProtocolVersion, g.ProtocolVersion);
                Assert.Equal(25565, g.TcpPort);
                Assert.Equal(MpMode.SeparatePvP, g.Mode);
                Assert.Equal(4, g.MapSize);
                Assert.Equal(2200, g.Difficulty);
                Assert.Equal(1, g.AiCount);
                Assert.Equal(1, g.PlayerCount);
                Assert.Equal("TukanHost", g.HostName);
                Assert.Equal("Testowy Pokoj", g.RoomName);
            }
        }

        [Fact]
        public void AllianceRules_TruthTable_CorrectForAllModes()
        {
            // Archon Co-op: only self is allied; client shares player 4
            Assert.Equal(4, AllianceRules.GetClientPlayerId(MpMode.ArchonCoop));
            Assert.True(AllianceRules.ArePlayersAllied(MpMode.ArchonCoop, 4, 4));
            Assert.False(AllianceRules.ArePlayersAllied(MpMode.ArchonCoop, 4, 5));
            Assert.False(AllianceRules.ArePlayersAllied(MpMode.ArchonCoop, 4, 0));

            // Separate PvP: players 4 and 5 are hostile to each other and to AI/monsters
            Assert.Equal(5, AllianceRules.GetClientPlayerId(MpMode.SeparatePvP));
            Assert.True(AllianceRules.ArePlayersAllied(MpMode.SeparatePvP, 4, 4));
            Assert.True(AllianceRules.ArePlayersAllied(MpMode.SeparatePvP, 5, 5));
            Assert.False(AllianceRules.ArePlayersAllied(MpMode.SeparatePvP, 4, 5));
            Assert.True(AllianceRules.ArePlayersHostile(MpMode.SeparatePvP, 4, 5));
            Assert.False(AllianceRules.ArePlayersAllied(MpMode.SeparatePvP, 4, 6));

            // Separate Co-op: players 4 and 5 are allied, both hostile to 0..3 and 6..7
            Assert.Equal(5, AllianceRules.GetClientPlayerId(MpMode.SeparateCoop));
            Assert.True(AllianceRules.ArePlayersAllied(MpMode.SeparateCoop, 4, 5));
            Assert.True(AllianceRules.ArePlayersAllied(MpMode.SeparateCoop, 5, 4));
            Assert.False(AllianceRules.ArePlayersHostile(MpMode.SeparateCoop, 4, 5));
            Assert.False(AllianceRules.ArePlayersAllied(MpMode.SeparateCoop, 4, 0));
            Assert.False(AllianceRules.ArePlayersAllied(MpMode.SeparateCoop, 5, 1));
            Assert.False(AllianceRules.ArePlayersAllied(MpMode.SeparateCoop, 4, 6));
            Assert.False(AllianceRules.ArePlayersAllied(MpMode.SeparateCoop, 5, 7));

            // Active player counts capped at 4
            Assert.Equal(1, AllianceRules.GetActivePlayersCount(MpMode.ArchonCoop, 0));
            Assert.Equal(4, AllianceRules.GetActivePlayersCount(MpMode.ArchonCoop, 5));
            Assert.Equal(2, AllianceRules.GetActivePlayersCount(MpMode.SeparatePvP, 0));
            Assert.Equal(4, AllianceRules.GetActivePlayersCount(MpMode.SeparateCoop, 2));
            Assert.Equal(4, AllianceRules.GetActivePlayersCount(MpMode.SeparateCoop, 5));
        }

        private sealed class OneByteReadStream : System.IO.MemoryStream
        {
            public OneByteReadStream(byte[] buf) : base(buf) { }

            public override int Read(byte[] buffer, int offset, int count)
            {
                return base.Read(buffer, offset, Math.Min(1, count));
            }
        }
    }
}
