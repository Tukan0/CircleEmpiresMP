namespace CircleEmpiresMP.Protocol
{
    public static class AllianceRules
    {
        public static bool ArePlayersAllied(MpMode mode, int playerA, int playerB, int humanCount = 2)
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
                int humans = humanCount < 2 ? 2 : (humanCount > ProtocolConstants.MaxHumanPlayers ? ProtocolConstants.MaxHumanPlayers : humanCount);
                int first = ProtocolConstants.FirstActivePlayerId;
                int last = first + humans - 1;
                bool aHuman = playerA >= first && playerA <= last;
                bool bHuman = playerB >= first && playerB <= last;
                return aHuman && bHuman;
            }
            return false;
        }

        public static bool ArePlayersHostile(MpMode mode, int playerA, int playerB, int humanCount = 2)
        {
            if (playerA < 0 || playerB < 0)
            {
                return false;
            }
            return !ArePlayersAllied(mode, playerA, playerB, humanCount);
        }

        public static int GetClientPlayerId(MpMode mode)
        {
            return mode == MpMode.ArchonCoop
                ? ProtocolConstants.HostPlayerId
                : ProtocolConstants.SeparateClientPlayerId;
        }

        public static int GetPlayerIdForSlot(MpMode mode, int slotIndex)
        {
            if (slotIndex <= 0 || mode == MpMode.ArchonCoop)
            {
                return ProtocolConstants.HostPlayerId;
            }
            int pid = ProtocolConstants.FirstActivePlayerId + slotIndex;
            int maxPid = ProtocolConstants.FirstActivePlayerId + ProtocolConstants.MaxActivePlayers - 1;
            return pid > maxPid ? maxPid : pid;
        }

        public static int GetActivePlayersCount(MpMode mode, int aiCount, int humanCount = 2)
        {
            int humans;
            if (mode == MpMode.ArchonCoop)
            {
                humans = 1;
            }
            else
            {
                humans = humanCount < 1 ? 1 : (humanCount > ProtocolConstants.MaxActivePlayers ? ProtocolConstants.MaxActivePlayers : humanCount);
            }
            int total = humans + (aiCount < 0 ? 0 : aiCount);
            if (total > ProtocolConstants.MaxActivePlayers)
            {
                total = ProtocolConstants.MaxActivePlayers;
            }
            return total;
        }

        public static int GetMaxAiCount(MpMode mode, int humanCount)
        {
            if (mode == MpMode.ArchonCoop)
            {
                return ProtocolConstants.MaxActivePlayers - 1;
            }
            int humans = humanCount < 1 ? 1 : (humanCount > ProtocolConstants.MaxActivePlayers ? ProtocolConstants.MaxActivePlayers : humanCount);
            int remaining = ProtocolConstants.MaxActivePlayers - humans;
            return remaining < 0 ? 0 : remaining;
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
