using System;
using System.Collections.Generic;
using System.IO;

namespace CircleEmpiresMP.Protocol
{
    public static class ThingDirtyFlags
    {
        public const ushort Pos = 1 << 0;
        public const ushort Hp = 1 << 1;
        public const ushort Xp = 1 << 2;
        public const ushort PlayerId = 1 << 3;
        public const ushort CircleIdx = 1 << 4;
        public const ushort FacingAnim = 1 << 5;
        public const ushort Status = 1 << 6;
        public const ushort Carry = 1 << 7;
        public const ushort Extra = 1 << 8;
    }

    public static class ThingStatusFlags
    {
        public const byte Poisoned = 1 << 0;
        public const byte Burning = 1 << 1;
        public const byte Frozen = 1 << 2;
        public const byte Stunned = 1 << 3;
        public const byte Sleeping = 1 << 4;
        public const byte Boss = 1 << 5;
    }

    public static class ThingAnimIds
    {
        public const byte Static = 0;
        public const byte Walking = 1;
        public const byte Attacking = 2;
        public const byte Working = 3;
        public const byte Other = 4;

        public static byte FromString(string anim)
        {
            if (string.IsNullOrEmpty(anim)) return Static;
            switch (anim)
            {
                case "static": return Static;
                case "moving": return Walking;
                case "attacking": return Attacking;
                case "working": return Working;
                default: return Other;
            }
        }

        public static string ToString(byte anim)
        {
            switch (anim)
            {
                case Static: return "static";
                case Walking: return "moving";
                case Attacking: return "attacking";
                case Working: return "working";
                default: return "static";
            }
        }
    }

    public class HelloPacket
    {
        public ushort ProtocolVersion;
        public string PlayerName;

        public byte[] ToBytes()
        {
            return PacketFraming.Serialize(bw =>
            {
                bw.Write(ProtocolVersion);
                bw.Write(PlayerName ?? "");
            });
        }

        public static HelloPacket FromBytes(byte[] data)
        {
            return PacketFraming.Deserialize(data, br => new HelloPacket
            {
                ProtocolVersion = br.ReadUInt16(),
                PlayerName = br.ReadString()
            });
        }
    }

    public class HelloAckPacket
    {
        public bool Accepted;
        public ushort ProtocolVersion;
        public string Message;
        public int AssignedPeerId;

        public byte[] ToBytes()
        {
            return PacketFraming.Serialize(bw =>
            {
                bw.Write(Accepted);
                bw.Write(ProtocolVersion);
                bw.Write(Message ?? "");
                bw.Write(AssignedPeerId);
            });
        }

        public static HelloAckPacket FromBytes(byte[] data)
        {
            return PacketFraming.Deserialize(data, br => new HelloAckPacket
            {
                Accepted = br.ReadBoolean(),
                ProtocolVersion = br.ReadUInt16(),
                Message = br.ReadString(),
                AssignedPeerId = br.ReadInt32()
            });
        }
    }

    public class LobbyPlayerSlot
    {
        public int PeerId;
        public int PlayerId;
        public string Name;
        public int RaceId;
        public bool Ready;
        public int PingMs;
        public bool IsHost;

        public void Write(BinaryWriter bw)
        {
            bw.Write(PeerId);
            bw.Write(PlayerId);
            bw.Write(Name ?? "");
            bw.Write(RaceId);
            bw.Write(Ready);
            bw.Write(PingMs);
            bw.Write(IsHost);
        }

        public static LobbyPlayerSlot Read(BinaryReader br)
        {
            return new LobbyPlayerSlot
            {
                PeerId = br.ReadInt32(),
                PlayerId = br.ReadInt32(),
                Name = br.ReadString(),
                RaceId = br.ReadInt32(),
                Ready = br.ReadBoolean(),
                PingMs = br.ReadInt32(),
                IsHost = br.ReadBoolean()
            };
        }
    }

    public class LobbyStatePacket
    {
        public MpMode Mode;
        public int GameModeId;
        public int MapSize;
        public int Difficulty;
        public int AiCount;
        public int AiDifficultyIndex;
        public uint Seed;
        public int HostRaceId;
        public int ClientRaceId;
        public bool ClientReady;
        public string HostName;
        public string ClientName;
        public bool MatchStarting;
        public int MaxPlayers = ProtocolConstants.MaxHumanPlayers;
        public List<LobbyPlayerSlot> Players = new List<LobbyPlayerSlot>();
        public bool AllowResourceUpgrades = true;

        public byte[] ToBytes()
        {
            return PacketFraming.Serialize(bw =>
            {
                bw.Write((byte)Mode);
                bw.Write(GameModeId);
                bw.Write(MapSize);
                bw.Write(Difficulty);
                bw.Write(AiCount);
                bw.Write(AiDifficultyIndex);
                bw.Write(Seed);
                bw.Write(HostRaceId);
                bw.Write(ClientRaceId);
                bw.Write(ClientReady);
                bw.Write(HostName ?? "");
                bw.Write(ClientName ?? "");
                bw.Write(MatchStarting);
                bw.Write(MaxPlayers);
                int count = Players != null ? Players.Count : 0;
                bw.Write(count);
                for (int i = 0; i < count; i++)
                {
                    Players[i].Write(bw);
                }
                bw.Write(AllowResourceUpgrades);
            });
        }

        public static LobbyStatePacket FromBytes(byte[] data)
        {
            return PacketFraming.Deserialize(data, br =>
            {
                LobbyStatePacket p = new LobbyStatePacket
                {
                    Mode = (MpMode)br.ReadByte(),
                    GameModeId = br.ReadInt32(),
                    MapSize = br.ReadInt32(),
                    Difficulty = br.ReadInt32(),
                    AiCount = br.ReadInt32(),
                    AiDifficultyIndex = br.ReadInt32(),
                    Seed = br.ReadUInt32(),
                    HostRaceId = br.ReadInt32(),
                    ClientRaceId = br.ReadInt32(),
                    ClientReady = br.ReadBoolean(),
                    HostName = br.ReadString(),
                    ClientName = br.ReadString(),
                    MatchStarting = br.ReadBoolean(),
                    MaxPlayers = br.ReadInt32()
                };
                int count = br.ReadInt32();
                p.Players = new List<LobbyPlayerSlot>(count);
                for (int i = 0; i < count; i++)
                {
                    p.Players.Add(LobbyPlayerSlot.Read(br));
                }
                p.AllowResourceUpgrades = br.ReadBoolean();
                return p;
            });
        }
    }

    public class ClientLobbyUpdatePacket
    {
        public int ClientRaceId;
        public bool ClientReady;
        public string ClientName;

        public byte[] ToBytes()
        {
            return PacketFraming.Serialize(bw =>
            {
                bw.Write(ClientRaceId);
                bw.Write(ClientReady);
                bw.Write(ClientName ?? "");
            });
        }

        public static ClientLobbyUpdatePacket FromBytes(byte[] data)
        {
            return PacketFraming.Deserialize(data, br => new ClientLobbyUpdatePacket
            {
                ClientRaceId = br.ReadInt32(),
                ClientReady = br.ReadBoolean(),
                ClientName = br.ReadString()
            });
        }
    }

    public class CircleInitData
    {
        public int Id;
        public int X;
        public int Y;
        public int TerrainTypeId;
        public int Difficulty;
        public int Richness;
        public int OwnerId;
        public bool VisibleToClient;
        public bool EverDiscoveredByClient;

        public void Write(BinaryWriter bw)
        {
            bw.Write(Id);
            bw.Write(X);
            bw.Write(Y);
            bw.Write(TerrainTypeId);
            bw.Write(Difficulty);
            bw.Write(Richness);
            bw.Write(OwnerId);
            bw.Write(VisibleToClient);
            bw.Write(EverDiscoveredByClient);
        }

        public static CircleInitData Read(BinaryReader br)
        {
            return new CircleInitData
            {
                Id = br.ReadInt32(),
                X = br.ReadInt32(),
                Y = br.ReadInt32(),
                TerrainTypeId = br.ReadInt32(),
                Difficulty = br.ReadInt32(),
                Richness = br.ReadInt32(),
                OwnerId = br.ReadInt32(),
                VisibleToClient = br.ReadBoolean(),
                EverDiscoveredByClient = br.ReadBoolean()
            };
        }
    }

    public class ConnectionInitData
    {
        public int Circle1Idx;
        public int Circle2Idx;

        public void Write(BinaryWriter bw)
        {
            bw.Write(Circle1Idx);
            bw.Write(Circle2Idx);
        }

        public static ConnectionInitData Read(BinaryReader br)
        {
            return new ConnectionInitData
            {
                Circle1Idx = br.ReadInt32(),
                Circle2Idx = br.ReadInt32()
            };
        }
    }

    public class CircleDeltaData
    {
        public int CircleIdx;
        public int OwnerId;
        public bool VisibleToClient;
        public bool EverDiscoveredByClient;

        public void Write(BinaryWriter bw)
        {
            bw.Write(CircleIdx);
            bw.Write(OwnerId);
            bw.Write(VisibleToClient);
            bw.Write(EverDiscoveredByClient);
        }

        public static CircleDeltaData Read(BinaryReader br)
        {
            return new CircleDeltaData
            {
                CircleIdx = br.ReadInt32(),
                OwnerId = br.ReadInt32(),
                VisibleToClient = br.ReadBoolean(),
                EverDiscoveredByClient = br.ReadBoolean()
            };
        }
    }

    public class ThingSpawnData
    {
        public uint NetId;
        public int ThingTypeId;
        public int PlayerId;
        public int CircleIdx;
        public int X;
        public int Y;
        public int Hp;
        public int HpMax;
        public int Xp;
        public int XpMax;
        public sbyte FacingDir;
        public byte AnimId;
        public byte StatusFlags;
        public int CarryTypeId;
        public int CarryAmount;
        public int ExtraLives;
        public int ResourceAmountTotal;
        public sbyte WallArea; // -1 if not wall

        public void Write(BinaryWriter bw)
        {
            bw.Write(NetId);
            bw.Write(ThingTypeId);
            bw.Write((byte)PlayerId);
            bw.Write((short)CircleIdx);
            bw.Write(X);
            bw.Write(Y);
            bw.Write(Hp);
            bw.Write(HpMax);
            bw.Write(Xp);
            bw.Write(XpMax);
            bw.Write(FacingDir);
            bw.Write(AnimId);
            bw.Write(StatusFlags);
            bw.Write(CarryTypeId);
            bw.Write(CarryAmount);
            bw.Write((short)ExtraLives);
            bw.Write(ResourceAmountTotal);
            bw.Write(WallArea);
        }

        public static ThingSpawnData Read(BinaryReader br)
        {
            return new ThingSpawnData
            {
                NetId = br.ReadUInt32(),
                ThingTypeId = br.ReadInt32(),
                PlayerId = br.ReadByte(),
                CircleIdx = br.ReadInt16(),
                X = br.ReadInt32(),
                Y = br.ReadInt32(),
                Hp = br.ReadInt32(),
                HpMax = br.ReadInt32(),
                Xp = br.ReadInt32(),
                XpMax = br.ReadInt32(),
                FacingDir = br.ReadSByte(),
                AnimId = br.ReadByte(),
                StatusFlags = br.ReadByte(),
                CarryTypeId = br.ReadInt32(),
                CarryAmount = br.ReadInt32(),
                ExtraLives = br.ReadInt16(),
                ResourceAmountTotal = br.ReadInt32(),
                WallArea = br.ReadSByte()
            };
        }
    }

    public class ThingDeltaData
    {
        public uint NetId;
        public ushort Mask;
        public int X;
        public int Y;
        public int Hp;
        public int HpMax;
        public int Xp;
        public int XpMax;
        public byte PlayerId;
        public short CircleIdx;
        public sbyte FacingDir;
        public byte AnimId;
        public byte StatusFlags;
        public int CarryTypeId;
        public int CarryAmount;
        public short ExtraLives;
        public int ResourceAmountTotal;

        public void Write(BinaryWriter bw)
        {
            bw.Write(NetId);
            bw.Write(Mask);
            if ((Mask & ThingDirtyFlags.Pos) != 0) { bw.Write(X); bw.Write(Y); }
            if ((Mask & ThingDirtyFlags.Hp) != 0) { bw.Write(Hp); bw.Write(HpMax); }
            if ((Mask & ThingDirtyFlags.Xp) != 0) { bw.Write(Xp); bw.Write(XpMax); }
            if ((Mask & ThingDirtyFlags.PlayerId) != 0) { bw.Write(PlayerId); }
            if ((Mask & ThingDirtyFlags.CircleIdx) != 0) { bw.Write(CircleIdx); }
            if ((Mask & ThingDirtyFlags.FacingAnim) != 0) { bw.Write(FacingDir); bw.Write(AnimId); }
            if ((Mask & ThingDirtyFlags.Status) != 0) { bw.Write(StatusFlags); }
            if ((Mask & ThingDirtyFlags.Carry) != 0) { bw.Write(CarryTypeId); bw.Write(CarryAmount); }
            if ((Mask & ThingDirtyFlags.Extra) != 0) { bw.Write(ExtraLives); bw.Write(ResourceAmountTotal); }
        }

        public static ThingDeltaData Read(BinaryReader br)
        {
            ThingDeltaData d = new ThingDeltaData
            {
                NetId = br.ReadUInt32(),
                Mask = br.ReadUInt16()
            };
            if ((d.Mask & ThingDirtyFlags.Pos) != 0) { d.X = br.ReadInt32(); d.Y = br.ReadInt32(); }
            if ((d.Mask & ThingDirtyFlags.Hp) != 0) { d.Hp = br.ReadInt32(); d.HpMax = br.ReadInt32(); }
            if ((d.Mask & ThingDirtyFlags.Xp) != 0) { d.Xp = br.ReadInt32(); d.XpMax = br.ReadInt32(); }
            if ((d.Mask & ThingDirtyFlags.PlayerId) != 0) { d.PlayerId = br.ReadByte(); }
            if ((d.Mask & ThingDirtyFlags.CircleIdx) != 0) { d.CircleIdx = br.ReadInt16(); }
            if ((d.Mask & ThingDirtyFlags.FacingAnim) != 0) { d.FacingDir = br.ReadSByte(); d.AnimId = br.ReadByte(); }
            if ((d.Mask & ThingDirtyFlags.Status) != 0) { d.StatusFlags = br.ReadByte(); }
            if ((d.Mask & ThingDirtyFlags.Carry) != 0) { d.CarryTypeId = br.ReadInt32(); d.CarryAmount = br.ReadInt32(); }
            if ((d.Mask & ThingDirtyFlags.Extra) != 0) { d.ExtraLives = br.ReadInt16(); d.ResourceAmountTotal = br.ReadInt32(); }
            return d;
        }
    }

    public class PlayerEconomyData
    {
        public int PlayerId;
        public int[] Resources = new int[0];
        public int[] ResourcesHarvestedEver = new int[0];
        public int[] TechResearched = new int[0];
        public int[] TechLocked = new int[0];
        public int[] ThingLocked = new int[0];
        public int[] ThingBuilt = new int[0];

        public void Write(BinaryWriter bw)
        {
            bw.Write(PlayerId);
            WriteIntArray(bw, Resources);
            WriteIntArray(bw, ResourcesHarvestedEver);
            WriteByteFlagArray(bw, TechResearched);
            WriteByteFlagArray(bw, TechLocked);
            WriteByteFlagArray(bw, ThingLocked);
            WriteByteFlagArray(bw, ThingBuilt);
        }

        public static PlayerEconomyData Read(BinaryReader br)
        {
            return new PlayerEconomyData
            {
                PlayerId = br.ReadInt32(),
                Resources = ReadIntArray(br),
                ResourcesHarvestedEver = ReadIntArray(br),
                TechResearched = ReadByteFlagArray(br),
                TechLocked = ReadByteFlagArray(br),
                ThingLocked = ReadByteFlagArray(br),
                ThingBuilt = ReadByteFlagArray(br)
            };
        }

        private static void WriteIntArray(BinaryWriter bw, int[] arr)
        {
            int len = arr != null ? arr.Length : 0;
            bw.Write(len);
            for (int i = 0; i < len; i++) bw.Write(arr[i]);
        }

        private static int[] ReadIntArray(BinaryReader br)
        {
            int len = br.ReadInt32();
            int[] arr = new int[len];
            for (int i = 0; i < len; i++) arr[i] = br.ReadInt32();
            return arr;
        }

        private static void WriteByteFlagArray(BinaryWriter bw, int[] arr)
        {
            int len = arr != null ? arr.Length : 0;
            bw.Write(len);
            for (int i = 0; i < len; i++) bw.Write((byte)(arr[i] > 0 ? 1 : 0));
        }

        private static int[] ReadByteFlagArray(BinaryReader br)
        {
            int len = br.ReadInt32();
            int[] arr = new int[len];
            for (int i = 0; i < len; i++) arr[i] = br.ReadByte();
            return arr;
        }
    }

    public class AttackVisualEvent
    {
        public uint AttackerNetId;
        public uint TargetNetId;

        public void Write(BinaryWriter bw)
        {
            bw.Write(AttackerNetId);
            bw.Write(TargetNetId);
        }

        public static AttackVisualEvent Read(BinaryReader br)
        {
            return new AttackVisualEvent
            {
                AttackerNetId = br.ReadUInt32(),
                TargetNetId = br.ReadUInt32()
            };
        }
    }

    public class ArrowVisualEvent
    {
        public int ThingTypeId;
        public int StartX;
        public int StartY;
        public int EndX;
        public int EndY;

        public void Write(BinaryWriter bw)
        {
            bw.Write(ThingTypeId);
            bw.Write(StartX);
            bw.Write(StartY);
            bw.Write(EndX);
            bw.Write(EndY);
        }

        public static ArrowVisualEvent Read(BinaryReader br)
        {
            return new ArrowVisualEvent
            {
                ThingTypeId = br.ReadInt32(),
                StartX = br.ReadInt32(),
                StartY = br.ReadInt32(),
                EndX = br.ReadInt32(),
                EndY = br.ReadInt32()
            };
        }
    }

    public class MatchStartSnapshotPacket
    {
        public MpMode Mode;
        public int GameModeId;
        public int MapSize;
        public int Difficulty;
        public int ActivePlayersNr;
        public int AiDifficultyIndex;
        public int VictoryCondition;
        public uint Seed;
        public int ClientPlayerId;
        public int BossCircleIdx;
        public int HumanPlayersCount = 2;
        public int LevelDuration;
        public bool AllowResourceUpgrades = true;
        public int[] PlayerRaceIds = new int[0];
        public int[] PlayerStartCircleIdxs = new int[0];
        public string[] PlayerNames = new string[0];
        public List<CircleInitData> Circles = new List<CircleInitData>();
        public List<ConnectionInitData> Connections = new List<ConnectionInitData>();
        public List<ThingSpawnData> InitialThings = new List<ThingSpawnData>();
        public PlayerEconomyData ClientEconomy;

        public byte[] ToBytes()
        {
            return PacketFraming.Serialize(bw =>
            {
                bw.Write((byte)Mode);
                bw.Write(GameModeId);
                bw.Write(MapSize);
                bw.Write(Difficulty);
                bw.Write(ActivePlayersNr);
                bw.Write(AiDifficultyIndex);
                bw.Write(VictoryCondition);
                bw.Write(Seed);
                bw.Write(ClientPlayerId);
                bw.Write(BossCircleIdx);
                bw.Write(HumanPlayersCount);
                bw.Write(LevelDuration);
                bw.Write(AllowResourceUpgrades);

                int pCount = PlayerRaceIds != null ? PlayerRaceIds.Length : 0;
                bw.Write(pCount);
                for (int i = 0; i < pCount; i++) bw.Write(PlayerRaceIds[i]);

                int sCount = PlayerStartCircleIdxs != null ? PlayerStartCircleIdxs.Length : 0;
                bw.Write(sCount);
                for (int i = 0; i < sCount; i++) bw.Write(PlayerStartCircleIdxs[i]);

                int nCount = PlayerNames != null ? PlayerNames.Length : 0;
                bw.Write(nCount);
                for (int i = 0; i < nCount; i++) bw.Write(PlayerNames[i] ?? "");

                bw.Write(Circles.Count);
                for (int i = 0; i < Circles.Count; i++) Circles[i].Write(bw);

                bw.Write(Connections.Count);
                for (int i = 0; i < Connections.Count; i++) Connections[i].Write(bw);

                bw.Write(InitialThings.Count);
                for (int i = 0; i < InitialThings.Count; i++) InitialThings[i].Write(bw);

                bool hasEco = ClientEconomy != null;
                bw.Write(hasEco);
                if (hasEco) ClientEconomy.Write(bw);
            });
        }

        public static MatchStartSnapshotPacket FromBytes(byte[] data)
        {
            return PacketFraming.Deserialize(data, br =>
            {
                MatchStartSnapshotPacket p = new MatchStartSnapshotPacket
                {
                    Mode = (MpMode)br.ReadByte(),
                    GameModeId = br.ReadInt32(),
                    MapSize = br.ReadInt32(),
                    Difficulty = br.ReadInt32(),
                    ActivePlayersNr = br.ReadInt32(),
                    AiDifficultyIndex = br.ReadInt32(),
                    VictoryCondition = br.ReadInt32(),
                    Seed = br.ReadUInt32(),
                    ClientPlayerId = br.ReadInt32(),
                    BossCircleIdx = br.ReadInt32(),
                    HumanPlayersCount = br.ReadInt32(),
                    LevelDuration = br.ReadInt32(),
                    AllowResourceUpgrades = br.ReadBoolean()
                };

                int pCount = br.ReadInt32();
                p.PlayerRaceIds = new int[pCount];
                for (int i = 0; i < pCount; i++) p.PlayerRaceIds[i] = br.ReadInt32();

                int sCount = br.ReadInt32();
                p.PlayerStartCircleIdxs = new int[sCount];
                for (int i = 0; i < sCount; i++) p.PlayerStartCircleIdxs[i] = br.ReadInt32();

                int nCount = br.ReadInt32();
                p.PlayerNames = new string[nCount];
                for (int i = 0; i < nCount; i++) p.PlayerNames[i] = br.ReadString();

                int cCount = br.ReadInt32();
                for (int i = 0; i < cCount; i++) p.Circles.Add(CircleInitData.Read(br));

                int connCount = br.ReadInt32();
                for (int i = 0; i < connCount; i++) p.Connections.Add(ConnectionInitData.Read(br));

                int tCount = br.ReadInt32();
                for (int i = 0; i < tCount; i++) p.InitialThings.Add(ThingSpawnData.Read(br));

                if (br.ReadBoolean()) p.ClientEconomy = PlayerEconomyData.Read(br);
                return p;
            });
        }
    }

    public class WorldDeltaSnapshotPacket
    {
        public uint Seq;
        public int LevelDuration;
        public bool IsPaused;
        public uint LastProcessedCmdSeq;
        public List<ThingSpawnData> SpawnedThings = new List<ThingSpawnData>();
        public List<ThingDeltaData> UpdatedThings = new List<ThingDeltaData>();
        public List<uint> DestroyedNetIds = new List<uint>();
        public List<CircleDeltaData> CircleDeltas = new List<CircleDeltaData>();
        public PlayerEconomyData ClientEconomy;
        public List<ArrowVisualEvent> Arrows = new List<ArrowVisualEvent>();
        public List<AttackVisualEvent> Attacks = new List<AttackVisualEvent>();

        public byte[] ToBytes()
        {
            return PacketFraming.Serialize(bw =>
            {
                bw.Write(Seq);
                bw.Write(LevelDuration);
                bw.Write(IsPaused);
                bw.Write(LastProcessedCmdSeq);

                bw.Write(SpawnedThings.Count);
                for (int i = 0; i < SpawnedThings.Count; i++) SpawnedThings[i].Write(bw);

                bw.Write(UpdatedThings.Count);
                for (int i = 0; i < UpdatedThings.Count; i++) UpdatedThings[i].Write(bw);

                bw.Write(DestroyedNetIds.Count);
                for (int i = 0; i < DestroyedNetIds.Count; i++) bw.Write(DestroyedNetIds[i]);

                bw.Write(CircleDeltas.Count);
                for (int i = 0; i < CircleDeltas.Count; i++) CircleDeltas[i].Write(bw);

                bool hasEco = ClientEconomy != null;
                bw.Write(hasEco);
                if (hasEco) ClientEconomy.Write(bw);

                bw.Write(Arrows.Count);
                for (int i = 0; i < Arrows.Count; i++) Arrows[i].Write(bw);

                bw.Write(Attacks.Count);
                for (int i = 0; i < Attacks.Count; i++) Attacks[i].Write(bw);
            });
        }

        public static WorldDeltaSnapshotPacket FromBytes(byte[] data)
        {
            return PacketFraming.Deserialize(data, br =>
            {
                WorldDeltaSnapshotPacket p = new WorldDeltaSnapshotPacket
                {
                    Seq = br.ReadUInt32(),
                    LevelDuration = br.ReadInt32(),
                    IsPaused = br.ReadBoolean(),
                    LastProcessedCmdSeq = br.ReadUInt32()
                };

                int sp = br.ReadInt32();
                for (int i = 0; i < sp; i++) p.SpawnedThings.Add(ThingSpawnData.Read(br));

                int up = br.ReadInt32();
                for (int i = 0; i < up; i++) p.UpdatedThings.Add(ThingDeltaData.Read(br));

                int de = br.ReadInt32();
                for (int i = 0; i < de; i++) p.DestroyedNetIds.Add(br.ReadUInt32());

                int cd = br.ReadInt32();
                for (int i = 0; i < cd; i++) p.CircleDeltas.Add(CircleDeltaData.Read(br));

                if (br.ReadBoolean()) p.ClientEconomy = PlayerEconomyData.Read(br);

                int ar = br.ReadInt32();
                for (int i = 0; i < ar; i++) p.Arrows.Add(ArrowVisualEvent.Read(br));

                int ak = br.ReadInt32();
                for (int i = 0; i < ak; i++) p.Attacks.Add(AttackVisualEvent.Read(br));

                return p;
            });
        }
    }

    public class ClientCommandPacket
    {
        public ClientCommandType CommandType;
        public uint CmdSeq;
        public int X;
        public int Y;
        public int Int1; // Buy: thingTypeId | Move: attackMove | Action: buttonType | Pause: desiredPaused
        public int Int2; // Buy: circleIdx   | Action: furtherType
        public byte Byte1; // Buy: wallArea (99 if null)
        public uint TargetNetId; // RightClickThing: target | Action: owningThing
        public uint[] SelectedNetIds = new uint[0];

        public byte[] ToBytes()
        {
            return PacketFraming.Serialize(bw =>
            {
                bw.Write((byte)CommandType);
                bw.Write(CmdSeq);
                bw.Write(X);
                bw.Write(Y);
                bw.Write(Int1);
                bw.Write(Int2);
                bw.Write(Byte1);
                bw.Write(TargetNetId);
                int len = SelectedNetIds != null ? SelectedNetIds.Length : 0;
                bw.Write(len);
                for (int i = 0; i < len; i++) bw.Write(SelectedNetIds[i]);
            });
        }

        public static ClientCommandPacket FromBytes(byte[] data)
        {
            return PacketFraming.Deserialize(data, br =>
            {
                ClientCommandPacket p = new ClientCommandPacket
                {
                    CommandType = (ClientCommandType)br.ReadByte(),
                    CmdSeq = br.ReadUInt32(),
                    X = br.ReadInt32(),
                    Y = br.ReadInt32(),
                    Int1 = br.ReadInt32(),
                    Int2 = br.ReadInt32(),
                    Byte1 = br.ReadByte(),
                    TargetNetId = br.ReadUInt32()
                };
                int len = br.ReadInt32();
                p.SelectedNetIds = new uint[len];
                for (int i = 0; i < len; i++) p.SelectedNetIds[i] = br.ReadUInt32();
                return p;
            });
        }
    }

    public class MatchEndPacket
    {
        public byte Result; // 0 = defeat, 1 = victory
        public string Message;

        public byte[] ToBytes()
        {
            return PacketFraming.Serialize(bw =>
            {
                bw.Write(Result);
                bw.Write(Message ?? "");
            });
        }

        public static MatchEndPacket FromBytes(byte[] data)
        {
            return PacketFraming.Deserialize(data, br => new MatchEndPacket
            {
                Result = br.ReadByte(),
                Message = br.ReadString()
            });
        }
    }

    public class PingPongPacket
    {
        public long TimestampTicks;

        public byte[] ToBytes()
        {
            return PacketFraming.Serialize(bw => bw.Write(TimestampTicks));
        }

        public static PingPongPacket FromBytes(byte[] data)
        {
            return PacketFraming.Deserialize(data, br => new PingPongPacket
            {
                TimestampTicks = br.ReadInt64()
            });
        }
    }

    public class NoticePacket
    {
        public string Message;

        public byte[] ToBytes()
        {
            return PacketFraming.Serialize(bw => bw.Write(Message ?? ""));
        }

        public static NoticePacket FromBytes(byte[] data)
        {
            return PacketFraming.Deserialize(data, br => new NoticePacket
            {
                Message = br.ReadString()
            });
        }
    }
}
