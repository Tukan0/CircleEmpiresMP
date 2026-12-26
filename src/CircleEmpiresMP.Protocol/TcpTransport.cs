using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace CircleEmpiresMP.Protocol
{
    public class TcpTransport : IDisposable
    {
        private const int MaxAcceptPeers = 6; // 3 active + 3 transient slots for graceful HelloAck("full")

        private struct PeerEvent
        {
            public int PeerId;
            public string Text;
        }

        private struct IncomingPacketEvent
        {
            public int PeerId;
            public RawPacket Packet;
        }

        private sealed class PeerConn
        {
            public int PeerId;
            public TcpClient Client;
            public NetworkStream Stream;
            public string Endpoint;
            public readonly object OutLock = new object();
            public readonly Queue<RawPacket> Outgoing = new Queue<RawPacket>();
            public readonly AutoResetEvent SendSignal = new AutoResetEvent(false);
            public Thread ReadThread;
            public Thread WriteThread;
            public volatile bool Connected;
            public volatile bool Closing;
            public int SignalDisposed;

            public void Signal()
            {
                if (Interlocked.CompareExchange(ref SignalDisposed, 0, 0) != 0) return;
                try { SendSignal.Set(); } catch (ObjectDisposedException) { }
            }

            public void DisposeSignal()
            {
                if (Interlocked.Exchange(ref SignalDisposed, 1) == 0)
                {
                    try { SendSignal.Close(); } catch { }
                }
            }
        }

        private readonly object _peersLock = new object();
        private readonly Dictionary<int, PeerConn> _peers = new Dictionary<int, PeerConn>();
        private int _nextPeerId = 1;

        private readonly object _inLock = new object();
        private readonly Queue<IncomingPacketEvent> _incoming = new Queue<IncomingPacketEvent>();

        private readonly object _eventLock = new object();
        private readonly Queue<PeerEvent> _connectEvents = new Queue<PeerEvent>();
        private readonly Queue<PeerEvent> _disconnectEvents = new Queue<PeerEvent>();

        private volatile bool _running;
        private volatile bool _disposed;

        private TcpListener _listener;
        private Thread _acceptThread;

        private long _bytesSent;
        private long _bytesReceived;
        private long _packetsSent;
        private long _packetsReceived;

        private readonly Action<string> _log;

        public MpRole Role { get; private set; }
        public bool IsRunning => _running;
        public int ConnectedPeerCount { get { lock (_peersLock) return _peers.Count; } }
        public bool IsPeerConnected => ConnectedPeerCount > 0;
        public long TotalBytesSent => Interlocked.Read(ref _bytesSent);
        public long TotalBytesReceived => Interlocked.Read(ref _bytesReceived);
        public long TotalPacketsSent => Interlocked.Read(ref _packetsSent);
        public long TotalPacketsReceived => Interlocked.Read(ref _packetsReceived);

        public int OutgoingQueueCount
        {
            get
            {
                int max = 0;
                lock (_peersLock)
                {
                    foreach (PeerConn p in _peers.Values)
                    {
                        int c;
                        lock (p.OutLock) c = p.Outgoing.Count;
                        if (c > max) max = c;
                    }
                }
                return max;
            }
        }

        public int GetPeerOutgoingQueueCount(int peerId)
        {
            PeerConn p = GetPeer(peerId);
            if (p == null) return 0;
            lock (p.OutLock) return p.Outgoing.Count;
        }

        public int IncomingQueueCount { get { lock (_inLock) return _incoming.Count; } }

        public TcpTransport(Action<string> log = null)
        {
            _log = log;
        }

        private void Log(string msg)
        {
            if (_log != null) _log(msg);
        }

        private PeerConn GetPeer(int peerId)
        {
            lock (_peersLock)
            {
                PeerConn p;
                if (_peers.TryGetValue(peerId, out p)) return p;
                return null;
            }
        }

        public void StartHost(int port)
        {
            Stop();
            Role = MpRole.Host;
            _running = true;
            _nextPeerId = 1;
            _listener = new TcpListener(IPAddress.Any, port);
            _listener.Start();
            Log("[TCP] Hosting on 0.0.0.0:" + port + " (max " + ProtocolConstants.MaxHumanPlayers + " players)");

            _acceptThread = new Thread(AcceptLoop)
            {
                IsBackground = true,
                Name = "CEMP-Accept"
            };
            _acceptThread.Start();
        }

        public void StartClient(string host, int port)
        {
            Stop();
            Role = MpRole.Client;
            _running = true;
            Log("[TCP] Connecting to " + host + ":" + port + " ...");

            _acceptThread = new Thread(() => ConnectLoop(host, port))
            {
                IsBackground = true,
                Name = "CEMP-Connect"
            };
            _acceptThread.Start();
        }

        private void AcceptLoop()
        {
            try
            {
                while (_running)
                {
                    TcpClient incoming = _listener.AcceptTcpClient();
                    incoming.NoDelay = true;
                    incoming.SendBufferSize = 65536;
                    incoming.ReceiveBufferSize = 65536;
                    incoming.SendTimeout = 5000;

                    int currentCount;
                    lock (_peersLock) currentCount = _peers.Count;
                    if (currentCount >= MaxAcceptPeers)
                    {
                        Log("[TCP] Rejecting extra connection (accept buffer full).");
                        try { incoming.Close(); } catch { }
                        continue;
                    }

                    int peerId;
                    lock (_peersLock)
                    {
                        peerId = _nextPeerId++;
                        if (_nextPeerId <= 0) _nextPeerId = 1;
                    }
                    AttachPeer(peerId, incoming);
                }
            }
            catch (SocketException)
            {
                // Listener stopped.
            }
            catch (ObjectDisposedException)
            {
            }
            catch (Exception ex)
            {
                if (_running) Log("[TCP] AcceptLoop error: " + ex.Message);
            }
        }

        private void ConnectLoop(string host, int port)
        {
            try
            {
                TcpClient client = new TcpClient();
                client.NoDelay = true;
                client.SendBufferSize = 65536;
                client.ReceiveBufferSize = 65536;
                client.SendTimeout = 5000;
                client.Connect(host, port);
                if (!_running)
                {
                    client.Close();
                    return;
                }
                AttachPeer(0, client);
            }
            catch (Exception ex)
            {
                if (_running)
                {
                    Log("[TCP] Connect failed: " + ex.Message);
                    EnqueueDisconnect(0, "Connection failed: " + ex.Message);
                }
            }
        }

        private void AttachPeer(int peerId, TcpClient tcp)
        {
            string ep = tcp.Client.RemoteEndPoint != null ? tcp.Client.RemoteEndPoint.ToString() : ("peer#" + peerId);
            PeerConn conn = new PeerConn
            {
                PeerId = peerId,
                Client = tcp,
                Stream = tcp.GetStream(),
                Endpoint = ep,
                Connected = true
            };

            lock (_peersLock)
            {
                if (!_running)
                {
                    try { tcp.Close(); } catch { }
                    conn.DisposeSignal();
                    return;
                }
                if (_peers.Count == 0 && Role == MpRole.Client)
                {
                    Interlocked.Exchange(ref _bytesSent, 0);
                    Interlocked.Exchange(ref _bytesReceived, 0);
                    Interlocked.Exchange(ref _packetsSent, 0);
                    Interlocked.Exchange(ref _packetsReceived, 0);
                }
                _peers[peerId] = conn;
            }

            lock (_eventLock)
            {
                _connectEvents.Enqueue(new PeerEvent { PeerId = peerId, Text = ep });
            }
            Log("[TCP] Peer #" + peerId + " connected (" + ep + ").");

            conn.ReadThread = new Thread(() => ReadLoop(conn)) { IsBackground = true, Name = "CEMP-Read-" + peerId };
            conn.WriteThread = new Thread(() => WriteLoop(conn)) { IsBackground = true, Name = "CEMP-Write-" + peerId };
            conn.ReadThread.Start();
            conn.WriteThread.Start();
        }

        private void ReadLoop(PeerConn conn)
        {
            string reason = "Peer disconnected";
            try
            {
                while (_running && conn.Connected && !conn.Closing)
                {
                    NetworkStream s = conn.Stream;
                    if (s == null) break;
                    RawPacket pkt;
                    if (!PacketFraming.TryReadFrame(s, out pkt))
                    {
                        reason = "Remote closed connection";
                        break;
                    }
                    Interlocked.Add(ref _bytesReceived, 5 + (pkt.Payload != null ? pkt.Payload.Length : 0));
                    Interlocked.Increment(ref _packetsReceived);
                    lock (_inLock)
                    {
                        _incoming.Enqueue(new IncomingPacketEvent { PeerId = conn.PeerId, Packet = pkt });
                    }
                }
            }
            catch (Exception ex)
            {
                reason = ex.Message;
            }
            finally
            {
                ClosePeer(conn, reason, true);
            }
        }

        private void WriteLoop(PeerConn conn)
        {
            try
            {
                while (_running && conn.Connected)
                {
                    RawPacket? next = null;
                    lock (conn.OutLock)
                    {
                        if (conn.Outgoing.Count > 0)
                        {
                            next = conn.Outgoing.Dequeue();
                        }
                    }
                    if (next.HasValue)
                    {
                        NetworkStream s = conn.Stream;
                        if (s == null) break;
                        PacketFraming.WriteFrame(s, next.Value.Type, next.Value.Payload);
                        Interlocked.Add(ref _bytesSent, 5 + (next.Value.Payload != null ? next.Value.Payload.Length : 0));
                        Interlocked.Increment(ref _packetsSent);
                    }
                    else
                    {
                        if (conn.Closing) break;
                        conn.SendSignal.WaitOne(25);
                    }
                }
            }
            catch (Exception ex)
            {
                ClosePeer(conn, "Send failed: " + ex.Message, true);
            }
        }

        private void ClosePeer(PeerConn conn, string reason, bool emitEvent)
        {
            if (conn == null) return;
            bool wasConnected = conn.Connected;
            conn.Connected = false;
            conn.Closing = true;
            conn.Signal();

            lock (_peersLock)
            {
                PeerConn existing;
                if (_peers.TryGetValue(conn.PeerId, out existing) && existing == conn)
                {
                    _peers.Remove(conn.PeerId);
                }
            }

            NetworkStream s = conn.Stream;
            conn.Stream = null;
            if (s != null) { try { s.Close(); } catch { } }

            TcpClient c = conn.Client;
            conn.Client = null;
            if (c != null) { try { c.Close(); } catch { } }

            if (wasConnected && emitEvent && _running)
            {
                Log("[TCP] Peer #" + conn.PeerId + " disconnected: " + reason);
                EnqueueDisconnect(conn.PeerId, reason);
            }
        }

        private void EnqueueDisconnect(int peerId, string reason)
        {
            lock (_eventLock)
            {
                _disconnectEvents.Enqueue(new PeerEvent { PeerId = peerId, Text = reason ?? "Disconnected" });
            }
        }

        public void SendTo(int peerId, PacketType type, byte[] payload)
        {
            PeerConn conn = GetPeer(peerId);
            if (conn == null || !conn.Connected || conn.Closing) return;
            lock (conn.OutLock)
            {
                conn.Outgoing.Enqueue(new RawPacket(type, payload));
            }
            conn.Signal();
        }

        public void Broadcast(PacketType type, byte[] payload, int excludePeerId = -1)
        {
            List<PeerConn> targets = new List<PeerConn>();
            lock (_peersLock)
            {
                foreach (PeerConn conn in _peers.Values)
                {
                    if (conn.PeerId == excludePeerId || !conn.Connected || conn.Closing) continue;
                    targets.Add(conn);
                }
            }
            for (int i = 0; i < targets.Count; i++)
            {
                PeerConn conn = targets[i];
                lock (conn.OutLock)
                {
                    conn.Outgoing.Enqueue(new RawPacket(type, payload));
                }
                conn.Signal();
            }
        }

        public void Send(PacketType type, byte[] payload)
        {
            if (Role == MpRole.Client)
            {
                SendTo(0, type, payload);
            }
            else
            {
                Broadcast(type, payload, -1);
            }
        }

        public void DisconnectPeer(int peerId, string reason)
        {
            PeerConn conn = GetPeer(peerId);
            if (conn == null) return;
            conn.Closing = true;
            conn.Signal();

            // Give the write thread a short window to flush e.g. HelloAck(false) before closing the socket.
            Thread closer = new Thread(() =>
            {
                for (int i = 0; i < 8; i++)
                {
                    int remaining;
                    lock (conn.OutLock) remaining = conn.Outgoing.Count;
                    if (remaining == 0 || !conn.Connected) break;
                    Thread.Sleep(10);
                }
                ClosePeer(conn, reason ?? "Disconnected by host", false);
                Thread.Sleep(30);
                conn.DisposeSignal();
            })
            {
                IsBackground = true,
                Name = "CEMP-Close-" + peerId
            };
            closer.Start();
        }

        public void Poll(Action<int, string> onPeerConnected, Action<int, string> onPeerDisconnected, Action<int, RawPacket> onPacket)
        {
            while (true)
            {
                PeerEvent ev;
                bool has = false;
                lock (_eventLock)
                {
                    if (_connectEvents.Count > 0) { ev = _connectEvents.Dequeue(); has = true; }
                    else ev = default(PeerEvent);
                }
                if (!has) break;
                if (onPeerConnected != null) onPeerConnected(ev.PeerId, ev.Text);
            }

            while (true)
            {
                IncomingPacketEvent ev;
                bool has = false;
                lock (_inLock)
                {
                    if (_incoming.Count > 0) { ev = _incoming.Dequeue(); has = true; }
                    else ev = default(IncomingPacketEvent);
                }
                if (!has) break;
                if (onPacket != null) onPacket(ev.PeerId, ev.Packet);
            }

            while (true)
            {
                PeerEvent ev;
                bool has = false;
                lock (_eventLock)
                {
                    if (_disconnectEvents.Count > 0) { ev = _disconnectEvents.Dequeue(); has = true; }
                    else ev = default(PeerEvent);
                }
                if (!has) break;
                if (onPeerDisconnected != null) onPeerDisconnected(ev.PeerId, ev.Text);
            }
        }

        public void Stop()
        {
            _running = false;

            if (_listener != null)
            {
                try { _listener.Stop(); } catch { }
                _listener = null;
            }

            List<PeerConn> snapshot = new List<PeerConn>();
            lock (_peersLock)
            {
                snapshot.AddRange(_peers.Values);
                _peers.Clear();
            }

            for (int i = 0; i < snapshot.Count; i++)
            {
                ClosePeer(snapshot[i], "Stopped", false);
            }

            Thread a = _acceptThread;
            _acceptThread = null;
            if (a != null && a != Thread.CurrentThread) { try { a.Join(200); } catch { } }

            for (int i = 0; i < snapshot.Count; i++)
            {
                PeerConn conn = snapshot[i];
                if (conn.ReadThread != null && conn.ReadThread != Thread.CurrentThread) { try { conn.ReadThread.Join(150); } catch { } }
                if (conn.WriteThread != null && conn.WriteThread != Thread.CurrentThread) { try { conn.WriteThread.Join(150); } catch { } }
                conn.DisposeSignal();
                lock (conn.OutLock) { conn.Outgoing.Clear(); }
            }

            lock (_inLock) { _incoming.Clear(); }
            lock (_eventLock) { _connectEvents.Clear(); _disconnectEvents.Clear(); }
            Interlocked.Exchange(ref _bytesSent, 0);
            Interlocked.Exchange(ref _bytesReceived, 0);
            Interlocked.Exchange(ref _packetsSent, 0);
            Interlocked.Exchange(ref _packetsReceived, 0);
            Role = MpRole.None;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            Stop();
        }
    }
}
