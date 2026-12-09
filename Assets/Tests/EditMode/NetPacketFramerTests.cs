using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using HommClone.Network.Framing;
using NUnit.Framework;

namespace HommClone.Tests.EditMode
{
    public class NetPacketFramerTests
    {
        [Test]
        public void EncodeAndTryDecodeHeader_RoundTripsTypeAndLength()
        {
            byte[] payload = Encoding.UTF8.GetBytes("{\"turn\":4}");
            byte[] frame = NetPacketFramer.Encode(7, payload);

            Assert.AreEqual(NetPacketFramer.HeaderSize + payload.Length, frame.Length);
            Assert.IsTrue(NetPacketFramer.TryDecodeHeader(frame, out byte type, out int length));
            Assert.AreEqual(7, type);
            Assert.AreEqual(payload.Length, length);
        }

        [Test]
        public void Encode_NullPayload_ProducesZeroLengthFrame()
        {
            byte[] frame = NetPacketFramer.Encode(3, null);

            Assert.AreEqual(NetPacketFramer.HeaderSize, frame.Length);
            Assert.IsTrue(NetPacketFramer.TryDecodeHeader(frame, out byte type, out int length));
            Assert.AreEqual(3, type);
            Assert.AreEqual(0, length);
        }

        [Test]
        public void ReadPacketAsync_MultiplePackets_PreservesFifoOrderAcrossChunkedStream()
        {
            byte[] p1 = NetPacketFramer.Encode(1, Encoding.UTF8.GetBytes("first"));
            byte[] p2 = NetPacketFramer.Encode(2, Array.Empty<byte>());
            byte[] p3 = NetPacketFramer.Encode(9, Encoding.UTF8.GetBytes("third-payload"));

            using var raw = new MemoryStream();
            raw.Write(p1, 0, p1.Length);
            raw.Write(p2, 0, p2.Length);
            raw.Write(p3, 0, p3.Length);
            raw.Position = 0;

            using var chunked = new ChunkedReadStream(raw, maxBytesPerRead: 2);

            NetFramedPacket? r1 = NetPacketFramer.ReadPacketAsync(chunked, CancellationToken.None).GetAwaiter().GetResult();
            NetFramedPacket? r2 = NetPacketFramer.ReadPacketAsync(chunked, CancellationToken.None).GetAwaiter().GetResult();
            NetFramedPacket? r3 = NetPacketFramer.ReadPacketAsync(chunked, CancellationToken.None).GetAwaiter().GetResult();
            NetFramedPacket? eof = NetPacketFramer.ReadPacketAsync(chunked, CancellationToken.None).GetAwaiter().GetResult();

            Assert.IsTrue(r1.HasValue);
            Assert.AreEqual(1, r1.Value.PacketType);
            Assert.AreEqual("first", Encoding.UTF8.GetString(r1.Value.Payload));

            Assert.IsTrue(r2.HasValue);
            Assert.AreEqual(2, r2.Value.PacketType);
            Assert.AreEqual(0, r2.Value.Payload.Length);

            Assert.IsTrue(r3.HasValue);
            Assert.AreEqual(9, r3.Value.PacketType);
            Assert.AreEqual("third-payload", Encoding.UTF8.GetString(r3.Value.Payload));

            Assert.IsFalse(eof.HasValue);
        }

        [Test]
        public void TryDecodeHeader_RejectsNegativeOrOversizedPayload()
        {
            byte[] negativeHeader = { 1, 0xFF, 0xFF, 0xFF, 0xFF }; // -1
            Assert.IsFalse(NetPacketFramer.TryDecodeHeader(negativeHeader, out _, out int negLen));
            Assert.Less(negLen, 0);

            int tooLarge = NetPacketFramer.MaxPayloadBytes + 1;
            byte[] oversizedHeader =
            {
                1,
                (byte)(tooLarge & 0xFF),
                (byte)((tooLarge >> 8) & 0xFF),
                (byte)((tooLarge >> 16) & 0xFF),
                (byte)((tooLarge >> 24) & 0xFF)
            };
            Assert.IsFalse(NetPacketFramer.TryDecodeHeader(oversizedHeader, out _, out int overLen));
            Assert.AreEqual(tooLarge, overLen);
        }

        [Test]
        public void ReadPacketAsync_OversizedHeader_ThrowsInvalidDataException()
        {
            int tooLarge = NetPacketFramer.MaxPayloadBytes + 1;
            byte[] oversizedHeader =
            {
                4,
                (byte)(tooLarge & 0xFF),
                (byte)((tooLarge >> 8) & 0xFF),
                (byte)((tooLarge >> 16) & 0xFF),
                (byte)((tooLarge >> 24) & 0xFF)
            };

            using var stream = new MemoryStream(oversizedHeader);
            Assert.Throws<InvalidDataException>(() =>
                NetPacketFramer.ReadPacketAsync(stream, CancellationToken.None).GetAwaiter().GetResult());
        }

        [Test]
        public void ReadPacketAsync_TruncatedPayload_ReturnsNull()
        {
            byte[] frame = NetPacketFramer.Encode(5, Encoding.UTF8.GetBytes("abcdef"));
            byte[] truncated = new byte[frame.Length - 2];
            Buffer.BlockCopy(frame, 0, truncated, 0, truncated.Length);

            using var stream = new MemoryStream(truncated);
            NetFramedPacket? result = NetPacketFramer.ReadPacketAsync(stream, CancellationToken.None).GetAwaiter().GetResult();
            Assert.IsFalse(result.HasValue);
        }

        private sealed class ChunkedReadStream : Stream
        {
            private readonly Stream _inner;
            private readonly int _maxBytesPerRead;

            public ChunkedReadStream(Stream inner, int maxBytesPerRead)
            {
                _inner = inner;
                _maxBytesPerRead = Math.Max(1, maxBytesPerRead);
            }

            public override bool CanRead => true;
            public override bool CanSeek => false;
            public override bool CanWrite => false;
            public override long Length => _inner.Length;
            public override long Position
            {
                get => _inner.Position;
                set => throw new NotSupportedException();
            }

            public override int Read(byte[] buffer, int offset, int count)
            {
                return _inner.Read(buffer, offset, Math.Min(count, _maxBytesPerRead));
            }

            public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
            {
                return _inner.ReadAsync(buffer, offset, Math.Min(count, _maxBytesPerRead), cancellationToken);
            }

            public override void Flush() => _inner.Flush();
            public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
            public override void SetLength(long value) => throw new NotSupportedException();
            public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();
        }
    }
}
