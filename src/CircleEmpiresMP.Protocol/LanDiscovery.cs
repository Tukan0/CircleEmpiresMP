using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;

namespace CircleEmpiresMP.Protocol
{
    public class LanBeaconData
    {
        public ushort ProtocolVersion = ProtocolConstants.ProtocolVersion;
        public int TcpPort = ProtocolConstants.DefaultPort;
        public MpMode Mode = MpMode.ArchonCoop;
        public int GameModeId = 1;
        public int MapSize = 3;
        public int Difficulty = 1600;
        public int AiCount;
        public byte PlayerCount = 1;
        public byte MaxPlayers = 2;
        public bool InMatch;
        public string HostName = "Host";
        public string RoomName = "";
    }

    public class DiscoveredGame
    {
        public string HostIp;
        public int TcpPort;
        public ushort ProtocolVersion;
        public MpMode Mode;
        public int GameModeId;
        public int MapSize;
        public int Difficulty;
        public int AiCount;
        public byte PlayerCount;
        public byte MaxPlayers;
        public bool InMatch;
        public string HostName;
        public string RoomName;
        public DateTime LastSeenUtc;

        public string Key => HostIp + ":" + TcpPort;
    }

    public class LanDiscovery : IDisposable
    {
        private static readonly byte[] MagicBeacon = { (byte)'C', (byte)'E', (byte)'M', (byte)'P', 1 };
        private static readonly byte[] MagicProbe = { (byte)'C', (byte)'E', (byte)'M', (byte)'P', (byte)'?' };

        private readonly object _lock = new object();
        private readonly Dictionary<string, DiscoveredGame> _games = new Dictionary<string, DiscoveredGame>();
        private readonly Action<string> _log;

        private volatile bool _running;
        private volatile bool _isHosting;
        private volatile bool _disposed;
        private int _discoveryPort = ProtocolConstants.DiscoveryPort;
        private Func<LanBeaconData> _beaconProvider;
        private Socket _socket;
        private Thread _recvThread;
        private Thread _broadcastThread;

        public bool IsHosting => _running && _isHosting;
        public bool IsBrowsing => _running && !_isHosting;

        public LanDiscovery(Action<string> log = null)
        {
            _log = log;
        }

        private void Log(string msg)
        {
            if (_log != null) _log(msg);
        }

        public void StartHosting(Func<LanBeaconData> beaconProvider, int discoveryPort = ProtocolConstants.DiscoveryPort)
        {
            if (_disposed || beaconProvider == null) return;
            Stop();
            _beaconProvider = beaconProvider;
            _discoveryPort = discoveryPort;
            _isHosting = true;
            _running = true;

            if (!OpenSocket(discoveryPort))
            {
                _running = false;
                _isHosting = false;
                return;
            }

            _recvThread = new Thread(RecvLoop) { IsBackground = true, Name = "CEMP-DiscRecv" };
            _broadcastThread = new Thread(BroadcastLoop) { IsBackground = true, Name = "CEMP-DiscSend" };
            _recvThread.Start();
            _broadcastThread.Start();
            Log("[LAN] Hosting discovery beacon on UDP :" + discoveryPort);
        }

        public void StartBrowsing(int discoveryPort = ProtocolConstants.DiscoveryPort)
        {
            if (_disposed) return;
            Stop();
            _beaconProvider = null;
            _discoveryPort = discoveryPort;
            _isHosting = false;
            _running = true;

            if (!OpenSocket(discoveryPort))
            {
                _running = false;
                return;
            }

            _recvThread = new Thread(RecvLoop) { IsBackground = true, Name = "CEMP-DiscRecv" };
            _recvThread.Start();
            SendProbe();
            Log("[LAN] Browsing for games on UDP :" + discoveryPort);
        }

        private bool OpenSocket(int port)
        {
            try
            {
                Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp);
                s.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                s.EnableBroadcast = true;
                s.ReceiveTimeout = 500;
                s.Bind(new IPEndPoint(IPAddress.Any, port));
                _socket = s;
                return true;
            }
            catch (Exception ex)
            {
                Log("[LAN] Failed to open UDP discovery socket on :" + port + " — " + ex.Message);
                return false;
            }
        }

        private void BroadcastLoop()
        {
            while (_running && _isHosting)
            {
                try
                {
                    Func<LanBeaconData> provider = _beaconProvider;
                    if (provider != null)
                    {
                        LanBeaconData data = provider();
                        if (data != null)
                        {
                            byte[] bytes = SerializeBeacon(data);
                            SendToAllTargets(bytes, _discoveryPort);
                        }
                    }
                }
                catch
                {
                }

                for (int i = 0; i < 12 && _running && _isHosting; i++)
                {
                    Thread.Sleep(100);
                }
            }
        }

        private void RecvLoop()
        {
            byte[] buf = new byte[1024];
            EndPoint remote = new IPEndPoint(IPAddress.Any, 0);
            while (_running)
            {
                Socket s = _socket;
                if (s == null) break;
                try
                {
                    int n = s.ReceiveFrom(buf, ref remote);
                    if (n <= 0) continue;
                    IPEndPoint rep = remote as IPEndPoint;
                    if (rep == null) continue;

                    if (_isHosting)
                    {
                        if (IsProbe(buf, n))
                        {
                            Func<LanBeaconData> provider = _beaconProvider;
                            if (provider != null)
                            {
                                LanBeaconData data = provider();
                                if (data != null)
                                {
                                    byte[] bytes = SerializeBeacon(data);
                                    try { s.SendTo(bytes, rep); } catch { }
                                }
                            }
                        }
                    }
                    else
                    {
                        DiscoveredGame game;
                        if (TryParseBeacon(buf, n, rep.Address.ToString(), out game))
                        {
                            lock (_lock)
                            {
                                _games[game.Key] = game;
                            }
                        }
                    }
                }
                catch (SocketException)
                {
                    // Timeout or socket closed
                }
                catch (ObjectDisposedException)
                {
                    break;
                }
                catch
                {
                }
            }
        }

        public void SendProbe()
        {
            if (!_running || _isHosting) return;
            try
            {
                SendToAllTargets(MagicProbe, _discoveryPort);
            }
            catch
            {
            }
        }

        public List<DiscoveredGame> GetGames(double staleSeconds = 5.0)
        {
            DateTime cutoff = DateTime.UtcNow.AddSeconds(-staleSeconds);
            List<DiscoveredGame> list = new List<DiscoveredGame>();
            lock (_lock)
            {
                List<string> stale = null;
                foreach (KeyValuePair<string, DiscoveredGame> kv in _games)
                {
                    if (kv.Value.LastSeenUtc < cutoff)
                    {
                        if (stale == null) stale = new List<string>();
                        stale.Add(kv.Key);
                    }
                    else
                    {
                        list.Add(kv.Value);
                    }
                }
                if (stale != null)
                {
                    for (int i = 0; i < stale.Count; i++) _games.Remove(stale[i]);
                }
            }
            list.Sort((a, b) =>
            {
                int c = a.InMatch.CompareTo(b.InMatch);
                if (c != 0) return c;
                return string.Compare(a.RoomName ?? a.HostName, b.RoomName ?? b.HostName, StringComparison.OrdinalIgnoreCase);
            });
            return list;
        }

        public void ClearGames()
        {
            lock (_lock)
            {
                _games.Clear();
            }
        }

        private void SendToAllTargets(byte[] bytes, int port)
        {
            Socket s = _socket;
            if (s == null || bytes == null || bytes.Length == 0) return;

            HashSet<string> sent = new HashSet<string>();
            List<IPAddress> targets = GetBroadcastAddresses();
            targets.Add(IPAddress.Broadcast);
            targets.Add(IPAddress.Loopback);

            for (int i = 0; i < targets.Count; i++)
            {
                IPAddress ip = targets[i];
                if (ip == null) continue;
                string key = ip.ToString();
                if (!sent.Add(key)) continue;
                try
                {
                    s.SendTo(bytes, new IPEndPoint(ip, port));
                }
                catch
                {
                }
            }
        }

        private static List<IPAddress> GetBroadcastAddresses()
        {
            List<IPAddress> list = new List<IPAddress>();
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface nic = nics[i];
                    if (nic == null || nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    IPInterfaceProperties props = nic.GetIPProperties();
                    if (props == null) continue;
                    foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                    {
                        if (ua == null || ua.Address == null || ua.IPv4Mask == null) continue;
                        if (ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        byte[] ipBytes = ua.Address.GetAddressBytes();
                        byte[] maskBytes = ua.IPv4Mask.GetAddressBytes();
                        if (ipBytes.Length != 4 || maskBytes.Length != 4) continue;
                        byte[] bcast = new byte[4];
                        for (int k = 0; k < 4; k++) bcast[k] = (byte)(ipBytes[k] | (maskBytes[k] ^ 0xFF));
                        list.Add(new IPAddress(bcast));
                    }
                }
            }
            catch
            {
            }
            return list;
        }

        public static List<string> GetLocalIpv4Addresses()
        {
            List<string> vpn = new List<string>();
            List<string> lan = new List<string>();
            List<string> other = new List<string>();
            try
            {
                NetworkInterface[] nics = NetworkInterface.GetAllNetworkInterfaces();
                for (int i = 0; i < nics.Length; i++)
                {
                    NetworkInterface nic = nics[i];
                    if (nic == null || nic.OperationalStatus != OperationalStatus.Up) continue;
                    if (nic.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                    IPInterfaceProperties props = nic.GetIPProperties();
                    if (props == null) continue;
                    string desc = ((nic.Name ?? "") + " " + (nic.Description ?? "")).ToLowerInvariant();
                    bool isVpnName = desc.Contains("radmin") || desc.Contains("zerotier") || desc.Contains("hamachi") || desc.Contains("tailscale") || desc.Contains("vpn");
                    foreach (UnicastIPAddressInformation ua in props.UnicastAddresses)
                    {
                        if (ua == null || ua.Address == null || ua.Address.AddressFamily != AddressFamily.InterNetwork) continue;
                        string ip = ua.Address.ToString();
                        if (ip.StartsWith("127.") || ip.StartsWith("169.254.")) continue;
                        if (isVpnName || ip.StartsWith("26.") || ip.StartsWith("25."))
                        {
                            if (!vpn.Contains(ip)) vpn.Add(ip);
                        }
                        else if (ip.StartsWith("192.168.") || ip.StartsWith("10.") || ip.StartsWith("172."))
                        {
                            if (!lan.Contains(ip)) lan.Add(ip);
                        }
                        else
                        {
                            if (!other.Contains(ip)) other.Add(ip);
                        }
                    }
                }
            }
            catch
            {
            }
            List<string> result = new List<string>();
            result.AddRange(vpn);
            result.AddRange(lan);
            result.AddRange(other);
            return result;
        }

        public static byte[] SerializeBeacon(LanBeaconData d)
        {
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter bw = new BinaryWriter(ms))
            {
                bw.Write(MagicBeacon);
                bw.Write(d.ProtocolVersion);
                bw.Write(d.TcpPort);
                bw.Write((byte)d.Mode);
                bw.Write(d.GameModeId);
                bw.Write(d.MapSize);
                bw.Write(d.Difficulty);
                bw.Write(d.AiCount);
                bw.Write(d.PlayerCount);
                bw.Write(d.MaxPlayers);
                bw.Write(d.InMatch);
                bw.Write(d.HostName ?? "Host");
                bw.Write(d.RoomName ?? "");
                return ms.ToArray();
            }
        }

        public static bool IsProbe(byte[] buf, int length)
        {
            if (buf == null || length < MagicProbe.Length) return false;
            for (int i = 0; i < MagicProbe.Length; i++)
            {
                if (buf[i] != MagicProbe[i]) return false;
            }
            return true;
        }

        public static bool TryParseBeacon(byte[] buf, int length, string senderIp, out DiscoveredGame game)
        {
            game = null;
            if (buf == null || length < MagicBeacon.Length + 20) return false;
            for (int i = 0; i < MagicBeacon.Length; i++)
            {
                if (buf[i] != MagicBeacon[i]) return false;
            }
            try
            {
                using (MemoryStream ms = new MemoryStream(buf, MagicBeacon.Length, length - MagicBeacon.Length))
                using (BinaryReader br = new BinaryReader(ms))
                {
                    game = new DiscoveredGame
                    {
                        HostIp = senderIp ?? "127.0.0.1",
                        ProtocolVersion = br.ReadUInt16(),
                        TcpPort = br.ReadInt32(),
                        Mode = (MpMode)br.ReadByte(),
                        GameModeId = br.ReadInt32(),
                        MapSize = br.ReadInt32(),
                        Difficulty = br.ReadInt32(),
                        AiCount = br.ReadInt32(),
                        PlayerCount = br.ReadByte(),
                        MaxPlayers = br.ReadByte(),
                        InMatch = br.ReadBoolean(),
                        HostName = br.ReadString(),
                        RoomName = br.ReadString(),
                        LastSeenUtc = DateTime.UtcNow
                    };
                    if (game.TcpPort <= 0 || game.TcpPort > 65535) return false;
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        public void Stop()
        {
            _running = false;
            _isHosting = false;
            Socket s = _socket;
            _socket = null;
            if (s != null) { try { s.Close(); } catch { } }

            Thread r = _recvThread;
            Thread b = _broadcastThread;
            _recvThread = null;
            _broadcastThread = null;
            if (r != null && r != Thread.CurrentThread) { try { r.Join(250); } catch { } }
            if (b != null && b != Thread.CurrentThread) { try { b.Join(250); } catch { } }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Stop();
        }
    }
}
