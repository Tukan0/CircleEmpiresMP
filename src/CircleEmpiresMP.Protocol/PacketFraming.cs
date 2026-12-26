using System;
using System.IO;

namespace CircleEmpiresMP.Protocol
{
    public struct RawPacket
    {
        public PacketType Type;
        public byte[] Payload;

        public RawPacket(PacketType type, byte[] payload)
        {
            Type = type;
            Payload = payload ?? new byte[0];
        }
    }

    public static class PacketFraming
    {
        // Frame layout: [int32 LE totalLen = 1 + payload.Length][byte packetType][payload bytes]
        public static void WriteFrame(Stream stream, PacketType type, byte[] payload)
        {
            if (stream == null) throw new ArgumentNullException("stream");
            int payloadLen = payload != null ? payload.Length : 0;
            int totalLen = 1 + payloadLen;
            if (totalLen <= 0 || totalLen > ProtocolConstants.MaxPacketSize)
            {
                throw new IOException("Packet size out of range: " + totalLen);
            }

            byte[] frame = new byte[5 + payloadLen];
            frame[0] = (byte)(totalLen & 0xFF);
            frame[1] = (byte)((totalLen >> 8) & 0xFF);
            frame[2] = (byte)((totalLen >> 16) & 0xFF);
            frame[3] = (byte)((totalLen >> 24) & 0xFF);
            frame[4] = (byte)type;
            if (payloadLen > 0)
            {
                Buffer.BlockCopy(payload, 0, frame, 5, payloadLen);
            }

            stream.Write(frame, 0, frame.Length);
            stream.Flush();
        }

        public static bool TryReadFrame(Stream stream, out RawPacket packet)
        {
            packet = default(RawPacket);
            if (stream == null) return false;

            byte[] lenBuf = new byte[4];
            if (!ReadExact(stream, lenBuf, 0, 4))
            {
                return false;
            }

            int totalLen = lenBuf[0] | (lenBuf[1] << 8) | (lenBuf[2] << 16) | (lenBuf[3] << 24);
            if (totalLen < 1 || totalLen > ProtocolConstants.MaxPacketSize)
            {
                throw new IOException("Invalid packet length: " + totalLen);
            }

            byte[] body = new byte[totalLen];
            if (!ReadExact(stream, body, 0, totalLen))
            {
                return false;
            }

            PacketType type = (PacketType)body[0];
            byte[] payload = new byte[totalLen - 1];
            if (payload.Length > 0)
            {
                Buffer.BlockCopy(body, 1, payload, 0, payload.Length);
            }

            packet = new RawPacket(type, payload);
            return true;
        }

        public static bool ReadExact(Stream stream, byte[] buffer, int offset, int count)
        {
            int readTotal = 0;
            while (readTotal < count)
            {
                int n = stream.Read(buffer, offset + readTotal, count - readTotal);
                if (n <= 0)
                {
                    return false;
                }
                readTotal += n;
            }
            return true;
        }

        public static byte[] Serialize(Action<BinaryWriter> writeAction)
        {
            using (MemoryStream ms = new MemoryStream())
            using (BinaryWriter bw = new BinaryWriter(ms))
            {
                writeAction(bw);
                return ms.ToArray();
            }
        }

        public static T Deserialize<T>(byte[] payload, Func<BinaryReader, T> readFunc)
        {
            using (MemoryStream ms = new MemoryStream(payload ?? new byte[0]))
            using (BinaryReader br = new BinaryReader(ms))
            {
                return readFunc(br);
            }
        }
    }
}
