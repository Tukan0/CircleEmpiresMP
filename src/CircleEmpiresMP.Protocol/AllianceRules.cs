namespace CircleEmpiresMP.Protocol
{
    public static class AllianceRules
    {
        public static bool ArePlayersAllied(MpMode mode, int playerA, int playerB)
        {
            if (playerA < 0 || playerB < 0)
            {
                return false;
            }
            if (playerA == playerB)
            {
                return true;
            }
            if (mode == MpMode.SeparateCoop)
            {
                bool aHuman = playerA == ProtocolConstants.HostPlayerId || playerA == ProtocolConstants.SeparateClientPlayerId;
                bool bHuman = playerB == ProtocolConstants.HostPlayerId || playerB == ProtocolConstants.SeparateClientPlayerId;
                return aHuman && bHuman;
            }
            return false;
        }

        public static bool ArePlayersHostile(MpMode mode, int playerA, int playerB)
        {
            if (playerA < 0 || playerB < 0)
            {
                return false;
            }
            return !ArePlayersAllied(mode, playerA, playerB);
        }

        public static int GetClientPlayerId(MpMode mode)
        {
            return mode == MpMode.ArchonCoop
                ? ProtocolConstants.HostPlayerId
                : ProtocolConstants.SeparateClientPlayerId;
        }

        public static int GetActivePlayersCount(MpMode mode, int aiCount)
        {
            int humans = mode == MpMode.ArchonCoop ? 1 : 2;
            int total = humans + (aiCount < 0 ? 0 : aiCount);
            if (total > ProtocolConstants.MaxActivePlayers)
            {
                total = ProtocolConstants.MaxActivePlayers;
            }
            return total;
        }

        public static string GetModeDisplayName(MpMode mode)
        {
            switch (mode)
            {
                case MpMode.ArchonCoop: return "Archon Co-op";
                case MpMode.SeparatePvP: return "Separate Empires PvP";
                case MpMode.SeparateCoop: return "Separate Empires Co-op";
                default: return mode.ToString();
            }
        }
    }
}
