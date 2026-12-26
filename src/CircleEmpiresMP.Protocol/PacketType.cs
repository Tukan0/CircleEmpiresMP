namespace CircleEmpiresMP.Protocol
{
    public enum PacketType : byte
    {
        Hello = 1,
        HelloAck = 2,
        LobbyState = 3,
        ClientLobbyUpdate = 4,
        MatchStartSnapshot = 5,
        WorldDeltaSnapshot = 6,
        ClientCommand = 7,
        MatchEnd = 8,
        Ping = 9,
        Pong = 10,
        Notice = 11
    }
}
