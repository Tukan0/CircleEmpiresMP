using System;
using CircleEmpiresMP.Protocol;

namespace CircleEmpiresMP.Plugin
{
    public class CliConfig
    {
        public string AutoRole = ""; // "", "host", "client"
        public string Ip = "127.0.0.1";
        public int Port = ProtocolConstants.DefaultPort;
        public MpMode Mode = MpMode.ArchonCoop;
        public int RaceId = 1;
        public int MapSize = 3;
        public int AiCount = 0;
        public uint Seed = 0;
        public string LogPath = "";
        public string VerifyScenario = ""; // "", "archon", "pvp", "coop", "pvp3"
        public string Nick = "";
        public int ExpectedClients = 1;

        public static CliConfig Parse(string[] args)
        {
            CliConfig cfg = new CliConfig();
            if (args == null) return cfg;

            for (int i = 0; i < args.Length; i++)
            {
                string a = args[i];
                string next = (i + 1 < args.Length) ? args[i + 1] : null;
                switch (a)
                {
                    case "-mp-auto":
                        if (next != null) { cfg.AutoRole = next.ToLowerInvariant(); i++; }
                        break;
                    case "-mp-ip":
                        if (next != null) { cfg.Ip = next; i++; }
                        break;
                    case "-mp-port":
                        if (next != null) { int p; if (int.TryParse(next, out p) && p > 0 && p <= 65535) cfg.Port = p; i++; }
                        break;
                    case "-mp-mode":
                        if (next != null)
                        {
                            string m = next.ToLowerInvariant();
                            if (m == "pvp") cfg.Mode = MpMode.SeparatePvP;
                            else if (m == "coop") cfg.Mode = MpMode.SeparateCoop;
                            else cfg.Mode = MpMode.ArchonCoop;
                            i++;
                        }
                        break;
                    case "-mp-race":
                        if (next != null)
                        {
                            if (string.Equals(next, "tukan", StringComparison.OrdinalIgnoreCase)) cfg.RaceId = CustomContent.TukanCanonicalRaceId;
                            else { int r; if (int.TryParse(next, out r) && r >= 1) cfg.RaceId = r; }
                            i++;
                        }
                        break;
                    case "-mp-mapsize":
                        if (next != null) { int s; if (int.TryParse(next, out s) && s >= 2 && s <= 18) cfg.MapSize = s; i++; }
                        break;
                    case "-mp-ai":
                        if (next != null) { int ai; if (int.TryParse(next, out ai) && ai >= 0 && ai <= 3) cfg.AiCount = ai; i++; }
                        break;
                    case "-mp-seed":
                        if (next != null) { uint sd; if (uint.TryParse(next, out sd)) cfg.Seed = sd; i++; }
                        break;
                    case "-mp-log":
                        if (next != null) { cfg.LogPath = next; i++; }
                        break;
                    case "-mp-verify":
                        if (next != null) { cfg.VerifyScenario = next.ToLowerInvariant(); i++; }
                        break;
                    case "-mp-nick":
                        if (next != null) { cfg.Nick = next; i++; }
                        break;
                    case "-mp-expected-clients":
                        if (next != null) { int ec; if (int.TryParse(next, out ec) && ec >= 1 && ec <= 3) cfg.ExpectedClients = ec; i++; }
                        break;
                }
            }
            return cfg;
        }
    }
}
