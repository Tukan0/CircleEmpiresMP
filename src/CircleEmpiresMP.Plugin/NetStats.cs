using System.Collections.Generic;
using System.Diagnostics;
using CircleEmpiresMP.Protocol;
using UnityEngine;

namespace CircleEmpiresMP.Plugin
{
    public class NetStats
    {
        private readonly MultiplayerManager _mgr;
        private readonly Dictionary<uint, long> _sentCmdTimestamps = new Dictionary<uint, long>();
        private readonly Queue<uint> _sentCmdOrder = new Queue<uint>();

        private float _windowSec;
        private int _frameCount;
        private long _prevBytesSent;
        private long _prevBytesRecv;
        private long _prevPktsSent;
        private long _prevPktsRecv;

        // Host window accumulators
        private int _hostSnapCount;
        private long _hostSnapBytesSum;
        private int _hostSnapBytesMax;
        private int _hostUpdSum;
        private int _hostSpawnSum;
        private int _hostDestroySum;
        private int _hostArrowSum;
        private int _hostAttackSum;
        private int _hostLastVisCircles;
        private int _hostLastTotalCircles;

        // Client window accumulators
        private float _lastSnapArrival = -1f;
        private float _snapIntSumMs;
        private int _snapIntCount;
        private float _maxSnapGapMs;
        private float _emaSnapIntSec = ProtocolConstants.SnapshotIntervalSeconds;
        private float _emaJitterSec;
        private float _applySumMs;
        private int _applyCount;
        private float _maxApplyMs;
        private uint _lastAckedCmdSeq;
        private float _lastSpikeWarnTime = -10f;

        // Live exposed properties for HUD & adaptive interpolation
        public float TxKBps { get; private set; }
        public float RxKBps { get; private set; }
        public int Fps { get; private set; }
        public int AvgSnapBytes { get; private set; }
        public int AvgUpdatedPerTick { get; private set; }
        public int JitterMs { get; private set; }
        public int LastCmdRttMs { get; private set; }
        public int MaxCmdRttMs { get; private set; }
        public float LastApplyMs { get; private set; }
        public float MaxApplyMs { get; private set; }
        public float AvgSnapIntervalSec => _emaSnapIntSec;
        public float JitterSec => _emaJitterSec;
        public int InterpDurationMs { get; set; } = 65;

        public NetStats(MultiplayerManager mgr)
        {
            _mgr = mgr;
        }

        public void Reset()
        {
            _sentCmdTimestamps.Clear();
            _sentCmdOrder.Clear();
            _windowSec = 0f;
            _frameCount = 0;
            TcpTransport t = _mgr.Transport;
            _prevBytesSent = t != null ? t.TotalBytesSent : 0;
            _prevBytesRecv = t != null ? t.TotalBytesReceived : 0;
            _prevPktsSent = t != null ? t.TotalPacketsSent : 0;
            _prevPktsRecv = t != null ? t.TotalPacketsReceived : 0;

            _hostSnapCount = 0;
            _hostSnapBytesSum = 0;
            _hostSnapBytesMax = 0;
            _hostUpdSum = 0;
            _hostSpawnSum = 0;
            _hostDestroySum = 0;
            _hostArrowSum = 0;
            _hostAttackSum = 0;
            _hostLastVisCircles = 0;
            _hostLastTotalCircles = 0;

            _lastSnapArrival = -1f;
            _snapIntSumMs = 0f;
            _snapIntCount = 0;
            _maxSnapGapMs = 0f;
            _emaSnapIntSec = ProtocolConstants.SnapshotIntervalSeconds;
            _emaJitterSec = 0f;
            _applySumMs = 0f;
            _applyCount = 0;
            _maxApplyMs = 0f;
            _lastAckedCmdSeq = 0;
            _lastSpikeWarnTime = -10f;

            TxKBps = 0f;
            RxKBps = 0f;
            Fps = 0;
            AvgSnapBytes = 0;
            AvgUpdatedPerTick = 0;
            JitterMs = 0;
            LastCmdRttMs = 0;
            MaxCmdRttMs = 0;
            LastApplyMs = 0f;
            MaxApplyMs = 0f;
            InterpDurationMs = 65;
        }

        public void RecordClientCommandSent(uint cmdSeq)
        {
            if (cmdSeq == 0) return;
            _sentCmdTimestamps[cmdSeq] = Stopwatch.GetTimestamp();
            _sentCmdOrder.Enqueue(cmdSeq);
            while (_sentCmdOrder.Count > 64)
            {
                uint old = _sentCmdOrder.Dequeue();
                _sentCmdTimestamps.Remove(old);
            }
        }

        public void RecordHostSnapshot(int bytes, int updatedThings, int spawned, int destroyed, int visCircles, int totalCircles, int arrows, int attacks)
        {
            _hostSnapCount++;
            _hostSnapBytesSum += bytes;
            if (bytes > _hostSnapBytesMax) _hostSnapBytesMax = bytes;
            _hostUpdSum += updatedThings;
            _hostSpawnSum += spawned;
            _hostDestroySum += destroyed;
            _hostArrowSum += arrows;
            _hostAttackSum += attacks;
            _hostLastVisCircles = visCircles;
            _hostLastTotalCircles = totalCircles;

            int outQ = _mgr.Transport != null ? _mgr.Transport.OutgoingQueueCount : 0;
            if (outQ > 4)
            {
                TryWarnSpike("host outQ=" + outQ + " snapBytes=" + bytes);
            }
        }

        public void RecordClientSnapshotFrame(float unscaledNow, int payloadBytes, float applyMs, uint lastProcessedCmdSeq)
        {
            if (_lastSnapArrival >= 0f)
            {
                float gapSec = unscaledNow - _lastSnapArrival;
                if (gapSec > 0f && gapSec < 10f)
                {
                    float gapMs = gapSec * 1000f;
                    _snapIntSumMs += gapMs;
                    _snapIntCount++;
                    if (gapMs > _maxSnapGapMs) _maxSnapGapMs = gapMs;

                    float diff = Mathf.Abs(gapSec - _emaSnapIntSec);
                    _emaSnapIntSec = Mathf.Lerp(_emaSnapIntSec, Mathf.Clamp(gapSec, 0.03f, 0.25f), 0.15f);
                    _emaJitterSec = Mathf.Lerp(_emaJitterSec, Mathf.Min(diff, 0.15f), 0.15f);
                    JitterMs = Mathf.RoundToInt(_emaJitterSec * 1000f);

                    if (gapMs > 200f)
                    {
                        TryWarnSpike("client snapGap=" + gapMs.ToString("F0") + "ms payload=" + payloadBytes + "B");
                    }
                }
            }
            _lastSnapArrival = unscaledNow;

            LastApplyMs = applyMs;
            _applySumMs += applyMs;
            _applyCount++;
            if (applyMs > _maxApplyMs) _maxApplyMs = applyMs;
            if (applyMs > MaxApplyMs) MaxApplyMs = applyMs;
            if (applyMs > 12f)
            {
                TryWarnSpike("client applyMs=" + applyMs.ToString("F1") + "ms payload=" + payloadBytes + "B");
            }

            if (lastProcessedCmdSeq > _lastAckedCmdSeq)
            {
                long nowTicks = Stopwatch.GetTimestamp();
                while (_sentCmdOrder.Count > 0 && _sentCmdOrder.Peek() <= lastProcessedCmdSeq)
                {
                    uint seq = _sentCmdOrder.Dequeue();
                    long sentTicks;
                    if (_sentCmdTimestamps.TryGetValue(seq, out sentTicks))
                    {
                        _sentCmdTimestamps.Remove(seq);
                        int rttMs = Mathf.Clamp(Mathf.RoundToInt((float)((nowTicks - sentTicks) * 1000.0 / Stopwatch.Frequency)), 0, 9999);
                        LastCmdRttMs = rttMs;
                        if (rttMs > MaxCmdRttMs) MaxCmdRttMs = rttMs;
                    }
                }
                _lastAckedCmdSeq = lastProcessedCmdSeq;
            }
        }

        private void TryWarnSpike(string detail)
        {
            float now = Time.unscaledTime;
            if (now - _lastSpikeWarnTime < 2.0f) return;
            _lastSpikeWarnTime = now;
            MpLog.Warn("[NET-SPIKE] " + detail);
        }

        public void Update(float unscaledDt)
        {
            if (!_mgr.Session.IsInMatch || _mgr.Transport == null) return;

            _windowSec += unscaledDt;
            _frameCount++;
            if (_windowSec < 5.0f) return;

            float dt = _windowSec;
            Fps = Mathf.RoundToInt(_frameCount / dt);

            long bs = _mgr.Transport.TotalBytesSent;
            long br = _mgr.Transport.TotalBytesReceived;
            long ps = _mgr.Transport.TotalPacketsSent;
            long pr = _mgr.Transport.TotalPacketsReceived;

            TxKBps = (bs - _prevBytesSent) / 1024f / dt;
            RxKBps = (br - _prevBytesRecv) / 1024f / dt;
            float txPps = (ps - _prevPktsSent) / dt;
            float rxPps = (pr - _prevPktsRecv) / dt;

            _prevBytesSent = bs;
            _prevBytesRecv = br;
            _prevPktsSent = ps;
            _prevPktsRecv = pr;

            if (_mgr.Session.IsHostInMatch)
            {
                int avgBytes = _hostSnapCount > 0 ? (int)(_hostSnapBytesSum / _hostSnapCount) : 0;
                int avgUpd = _hostSnapCount > 0 ? (_hostUpdSum / _hostSnapCount) : 0;
                AvgSnapBytes = avgBytes;
                AvgUpdatedPerTick = avgUpd;

                MpLog.Info("[NET-STAT HOST] ping=" + _mgr.Session.PingMs + "ms"
                    + " | tx=" + TxKBps.ToString("F1") + "KB/s (" + txPps.ToString("F0") + "pkt/s)"
                    + " | rx=" + RxKBps.ToString("F1") + "KB/s"
                    + " | snap=" + avgBytes + "B(max " + _hostSnapBytesMax + "B)"
                    + " | upd=" + avgUpd + " sp=" + _hostSpawnSum + " del=" + _hostDestroySum
                    + " vis=" + _hostLastVisCircles + "/" + _hostLastTotalCircles
                    + " | atk=" + _hostAttackSum + " arr=" + _hostArrowSum
                    + " | outQ=" + _mgr.Transport.OutgoingQueueCount
                    + " | fps=" + Fps);

                _hostSnapCount = 0;
                _hostSnapBytesSum = 0;
                _hostSnapBytesMax = 0;
                _hostUpdSum = 0;
                _hostSpawnSum = 0;
                _hostDestroySum = 0;
                _hostArrowSum = 0;
                _hostAttackSum = 0;
            }
            else if (_mgr.Session.IsClientInMatch)
            {
                float avgGapMs = _snapIntCount > 0 ? (_snapIntSumMs / _snapIntCount) : 0f;
                float avgApplyMs = _applyCount > 0 ? (_applySumMs / _applyCount) : 0f;

                MpLog.Info("[NET-STAT CLIENT] ping=" + _mgr.Session.PingMs + "ms"
                    + " | cmdRtt=" + LastCmdRttMs + "ms(max " + MaxCmdRttMs + "ms)"
                    + " | snapInt=" + avgGapMs.ToString("F0") + "ms(jit=" + JitterMs + "ms max=" + _maxSnapGapMs.ToString("F0") + "ms)"
                    + " | interp=" + InterpDurationMs + "ms"
                    + " | rx=" + RxKBps.ToString("F1") + "KB/s(" + rxPps.ToString("F0") + "pkt/s)"
                    + " | apply=" + avgApplyMs.ToString("F2") + "ms(max " + _maxApplyMs.ToString("F1") + "ms)"
                    + " | inQ=" + _mgr.Transport.IncomingQueueCount
                    + " | fps=" + Fps);

                _snapIntSumMs = 0f;
                _snapIntCount = 0;
                _maxSnapGapMs = 0f;
                _applySumMs = 0f;
                _applyCount = 0;
                _maxApplyMs = 0f;
            }

            _windowSec = 0f;
            _frameCount = 0;
        }
    }
}
