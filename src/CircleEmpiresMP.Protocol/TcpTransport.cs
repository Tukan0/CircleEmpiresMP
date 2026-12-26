using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Threading;

namespace CircleEmpiresMP.Protocol
{
    public class TcpTransport : IDisposable
    {
        private readonly object _inLock = new object();
        private readonly Queue<RawPacket> _incoming = new Queue<RawPacket>();

        private readonly object _outLock = new object();
        private readonly Queue<RawPacket> _outgoing = new Queue<RawPacket>();
        private readonly AutoResetEvent _sendSignal = new AutoResetEvent(false);

        private readonly object _eventLock = new object();
        private readonly Queue<string> _disconnectEvents = new Queue<string>();
        private readonly Queue<string> _connectEvents = new Queue<string>();

        private volatile bool _running;
        private volatile bool _peerConnected;
        private volatile bool _disposed;

        private TcpListener _listener;
        private TcpClient _client;
        private NetworkStream _stream;

        private Thread _acceptThread;
        private Thread _readThread;
        private Thread _writeThread;

        private long _bytesSent;
        private long _bytesReceived;
        private long _packetsSent;
        private long _packetsReceived;

        private readonly Action<string> _log;

        public MpRole Role { get; private set; }
        public bool IsRunning => _running;
        public bool IsPeerConnected => _peerConnected;
        public long TotalBytesSent => Interlocked.Read(ref _bytesSent);
        public long TotalBytesReceived => Interlocked.Read(ref _bytesReceived);
        public long TotalPacketsSent => Interlocked.Read(ref _packetsSent);
        public long TotalPacketsReceived => Interlocked.Read(ref _packetsReceived);
        public int OutgoingQueueCount { get { lock (_outLock) return _outgoing.Count; } }
        public int IncomingQueueCount { get { lock (_inLock) return _incoming.Count; } }

        public TcpTransport(Action<string> log = null)
        {
            _log = log;
        }

        private void Log(string msg)
        {
            if (_log != null) _log(msg);
        }

        public void StartHost(int port)
        {
            Stop();
            Role = MpRole.Host;
            _running = true;
            _listener = new TcpListener(IPAddress.Any, port);
            _listener.Start();
            Log("[TCP] Hosting on 0.0.0.0:" + port);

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
                    if (_peerConnected)
                    {
                        Log("[TCP] Rejecting extra client connection (slot full).");
                        try { incoming.Close(); } catch { }
                        continue;
                    }
                    AttachPeer(incoming);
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
                AttachPeer(client);
            }
            catch (Exception ex)
            {
                if (_running)
                {
                    Log("[TCP] Connect failed: " + ex.Message);
                    EnqueueDisconnect("Connection failed: " + ex.Message);
                }
            }
        }

        private void AttachPeer(TcpClient tcp)
        {
            lock (_outLock)
            {
                _outgoing.Clear();
            }
            Interlocked.Exchange(ref _bytesSent, 0);
            Interlocked.Exchange(ref _bytesReceived, 0);
            Interlocked.Exchange(ref _packetsSent, 0);
            Interlocked.Exchange(ref _packetsReceived, 0);
            _client = tcp;
            _stream = tcp.GetStream();
            _peerConnected = true;
            lock (_eventLock)
            {
                _connectEvents.Enqueue(tcp.Client.RemoteEndPoint != null ? tcp.Client.RemoteEndPoint.ToString() : "peer");
            }
            Log("[TCP] Peer connected.");

            _readThread = new Thread(ReadLoop) { IsBackground = true, Name = "CEMP-Read" };
            _writeThread = new Thread(WriteLoop) { IsBackground = true, Name = "CEMP-Write" };
            _readThread.Start();
            _writeThread.Start();
        }

        private void ReadLoop()
        {
            string reason = "Peer disconnected";
            try
            {
                while (_running && _peerConnected)
                {
                    RawPacket pkt;
                    if (!PacketFraming.TryReadFrame(_stream, out pkt))
                    {
                        reason = "Remote closed connection";
                        break;
                    }
                    Interlocked.Add(ref _bytesReceived, 5 + (pkt.Payload != null ? pkt.Payload.Length : 0));
                    Interlocked.Increment(ref _packetsReceived);
                    lock (_inLock)
                    {
                        _incoming.Enqueue(pkt);
                    }
                }
            }
            catch (Exception ex)
            {
                reason = ex.Message;
            }
            finally
            {
                ClosePeer(reason);
            }
        }

        private void WriteLoop()
        {
            try
            {
                while (_running && _peerConnected)
                {
                    RawPacket? next = null;
                    lock (_outLock)
                    {
                        if (_outgoing.Count > 0)
                        {
                            next = _outgoing.Dequeue();
                        }
                    }
                    if (next.HasValue)
                    {
                        NetworkStream s = _stream;
                        if (s == null) break;
                        PacketFraming.WriteFrame(s, next.Value.Type, next.Value.Payload);
                        Interlocked.Add(ref _bytesSent, 5 + (next.Value.Payload != null ? next.Value.Payload.Length : 0));
                        Interlocked.Increment(ref _packetsSent);
                    }
                    else
                    {
                        _sendSignal.WaitOne(25);
                    }
                }
            }
            catch (Exception ex)
            {
                ClosePeer("Send failed: " + ex.Message);
            }
        }

        private void SignalSend()
        {
            if (_disposed) return;
            try
            {
                _sendSignal.Set();
            }
            catch (ObjectDisposedException)
            {
            }
        }

        private void ClosePeer(string reason)
        {
            bool wasConnected = _peerConnected;
            _peerConnected = false;
            SignalSend();

            NetworkStream s = _stream;
            _stream = null;
            if (s != null) { try { s.Close(); } catch { } }

            TcpClient c = _client;
            _client = null;
            if (c != null) { try { c.Close(); } catch { } }

            if (wasConnected && _running)
            {
                Log("[TCP] Peer disconnected: " + reason);
                EnqueueDisconnect(reason);
            }
        }

        private void EnqueueDisconnect(string reason)
        {
            lock (_eventLock)
            {
                _disconnectEvents.Enqueue(reason ?? "Disconnected");
            }
        }

        public void Send(PacketType type, byte[] payload)
        {
            if (!_peerConnected) return;
            lock (_outLock)
            {
                _outgoing.Enqueue(new RawPacket(type, payload));
            }
            SignalSend();
        }

        public void Poll(Action<string> onPeerConnected, Action<string> onPeerDisconnected, Action<RawPacket> onPacket)
        {
            while (true)
            {
                string ep = null;
                lock (_eventLock)
                {
                    if (_connectEvents.Count > 0) ep = _connectEvents.Dequeue();
                }
                if (ep == null) break;
                if (onPeerConnected != null) onPeerConnected(ep);
            }

            while (true)
            {
                RawPacket pkt;
                bool has = false;
                lock (_inLock)
                {
                    if (_incoming.Count > 0)
                    {
                        pkt = _incoming.Dequeue();
                        has = true;
                    }
                    else
                    {
                        pkt = default(RawPacket);
                    }
                }
                if (!has) break;
                if (onPacket != null) onPacket(pkt);
            }

            while (true)
            {
                string reason = null;
                lock (_eventLock)
                {
                    if (_disconnectEvents.Count > 0) reason = _disconnectEvents.Dequeue();
                }
                if (reason == null) break;
                if (onPeerDisconnected != null) onPeerDisconnected(reason);
            }
        }

        public void Stop()
        {
            _running = false;
            _peerConnected = false;
            SignalSend();

            if (_listener != null)
            {
                try { _listener.Stop(); } catch { }
                _listener = null;
            }
            ClosePeer("Stopped");

            Thread r = _readThread;
            Thread w = _writeThread;
            Thread a = _acceptThread;
            _readThread = null;
            _writeThread = null;
            _acceptThread = null;
            if (a != null && a != Thread.CurrentThread) { try { a.Join(200); } catch { } }
            if (r != null && r != Thread.CurrentThread) { try { r.Join(200); } catch { } }
            if (w != null && w != Thread.CurrentThread) { try { w.Join(200); } catch { } }

            lock (_inLock) { _incoming.Clear(); }
            lock (_outLock) { _outgoing.Clear(); }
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
            _sendSignal.Close();
        }
    }
}
