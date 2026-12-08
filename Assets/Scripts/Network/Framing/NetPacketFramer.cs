using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace HommClone.Network.Framing
{
    public readonly struct NetFramedPacket
    {
        public byte PacketType { get; }
        public byte[] Payload { get; }

        public NetFramedPacket(byte packetType, byte[] payload)
        {
            PacketType = packetType;
            Payload = payload ?? Array.Empty<byte>();
        }
    }

    public static class NetPacketFramer
    {
        public const int HeaderSize = 5;
        public const int MaxPayloadBytes = 10 * 1024 * 1024;

        public static byte[] Encode(byte packetType, byte[] payload)
        {
            payload = payload ?? Array.Empty<byte>();
            if (payload.Length > MaxPayloadBytes)
            {
                throw new ArgumentOutOfRangeException(
                    nameof(payload),
                    $"Payload size {payload.Length} exceeds maximum allowed {MaxPayloadBytes} bytes.");
            }

            byte[] frame = new byte[HeaderSize + payload.Length];
            frame[0] = packetType;
            int length = payload.Length;
            frame[1] = (byte)(length & 0xFF);
            frame[2] = (byte)((length >> 8) & 0xFF);
            frame[3] = (byte)((length >> 16) & 0xFF);
            frame[4] = (byte)((length >> 24) & 0xFF);

            if (length > 0)
            {
                Buffer.BlockCopy(payload, 0, frame, HeaderSize, length);
            }

            return frame;
        }

        public static bool TryDecodeHeader(byte[] headerBuffer, out byte packetType, out int payloadLength)
        {
            packetType = 0;
            payloadLength = 0;

            if (headerBuffer == null || headerBuffer.Length < HeaderSize)
            {
                return false;
            }

            packetType = headerBuffer[0];
            payloadLength =
                headerBuffer[1] |
                (headerBuffer[2] << 8) |
                (headerBuffer[3] << 16) |
                (headerBuffer[4] << 24);

            return payloadLength >= 0 && payloadLength <= MaxPayloadBytes;
        }

        public static async Task<bool> ReadExactBytesAsync(
            Stream stream,
            byte[] buffer,
            int count,
            CancellationToken token)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            if (buffer == null) throw new ArgumentNullException(nameof(buffer));
            if (count < 0 || count > buffer.Length)
            {
                throw new ArgumentOutOfRangeException(nameof(count));
            }

            int totalRead = 0;
            while (totalRead < count)
            {
                int read = await stream.ReadAsync(buffer, totalRead, count - totalRead, token);
                if (read == 0)
                {
                    return false;
                }
                totalRead += read;
            }

            return true;
        }

        public static async Task<NetFramedPacket?> ReadPacketAsync(Stream stream, CancellationToken token)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));

            byte[] headerBuffer = new byte[HeaderSize];
            if (!await ReadExactBytesAsync(stream, headerBuffer, HeaderSize, token))
            {
                return null;
            }

            if (!TryDecodeHeader(headerBuffer, out byte packetType, out int payloadLength))
            {
                throw new InvalidDataException($"Invalid payload size received: {payloadLength}");
            }

            byte[] payload = payloadLength == 0 ? Array.Empty<byte>() : new byte[payloadLength];
            if (payloadLength > 0)
            {
                if (!await ReadExactBytesAsync(stream, payload, payloadLength, token))
                {
                    return null;
                }
            }

            return new NetFramedPacket(packetType, payload);
        }
    }
}
