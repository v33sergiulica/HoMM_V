using System;
using System.Collections.Generic;
using System.IO;

namespace HommClone.Network.Sync
{
    public readonly struct GridStep : IEquatable<GridStep>
    {
        public readonly int X;
        public readonly int Y;

        public GridStep(int x, int y)
        {
            X = x;
            Y = y;
        }

        public bool Equals(GridStep other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is GridStep other && Equals(other);
        public override int GetHashCode() => unchecked((X * 397) ^ Y);
        public override string ToString() => $"({X}, {Y})";
    }

    public sealed class HeroMovePayload
    {
        public int PlayerIndex { get; }
        public float RemainingMovementPoints { get; }
        public IReadOnlyList<GridStep> Path { get; }

        public HeroMovePayload(int playerIndex, float remainingMovementPoints, IReadOnlyList<GridStep> path)
        {
            PlayerIndex = playerIndex;
            RemainingMovementPoints = remainingMovementPoints;
            Path = path;
        }
    }

    public static class HeroMoveCodec
    {
        public const int MaxPathSteps = 1024;
        private const int HeaderByteSize = 12; // playerIndex (4) + remainingMp (4) + stepCount (4)
        private const int StepByteSize = 8;    // x (4) + y (4)

        public static bool IsAuthorizedMover(int packetPlayerIndex, int localPlayerIndex, int activeTurnPlayerIndex)
        {
            if (packetPlayerIndex != 1 && packetPlayerIndex != 2) return false;
            if (packetPlayerIndex == localPlayerIndex) return false;
            return packetPlayerIndex == activeTurnPlayerIndex;
        }

        public static byte[] Encode(int playerIndex, float remainingMovementPoints, IReadOnlyList<GridStep> path)
        {
            if (playerIndex != 1 && playerIndex != 2)
                throw new ArgumentOutOfRangeException(nameof(playerIndex), "Player index must be 1 or 2.");
            if (path == null || path.Count < 1 || path.Count > MaxPathSteps)
                throw new ArgumentException($"Path must contain between 1 and {MaxPathSteps} steps.", nameof(path));
            if (float.IsNaN(remainingMovementPoints) || float.IsInfinity(remainingMovementPoints))
                throw new ArgumentOutOfRangeException(nameof(remainingMovementPoints), "Remaining MP must be finite.");

            float safeRemainingMp = remainingMovementPoints < 0f ? 0f : remainingMovementPoints;

            using (var ms = new MemoryStream(HeaderByteSize + path.Count * StepByteSize))
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(playerIndex);
                bw.Write(safeRemainingMp);
                bw.Write(path.Count);
                for (int i = 0; i < path.Count; i++)
                {
                    bw.Write(path[i].X);
                    bw.Write(path[i].Y);
                }
                return ms.ToArray();
            }
        }

        public static bool TryDecode(byte[] payload, out HeroMovePayload result)
        {
            result = null;
            if (payload == null || payload.Length < HeaderByteSize + StepByteSize)
            {
                return false;
            }

            try
            {
                using (var ms = new MemoryStream(payload, writable: false))
                using (var br = new BinaryReader(ms))
                {
                    int playerIndex = br.ReadInt32();
                    if (playerIndex != 1 && playerIndex != 2)
                    {
                        return false;
                    }

                    float remainingMp = br.ReadSingle();
                    if (float.IsNaN(remainingMp) || float.IsInfinity(remainingMp))
                    {
                        return false;
                    }
                    if (remainingMp < 0f)
                    {
                        remainingMp = 0f;
                    }

                    int stepCount = br.ReadInt32();
                    if (stepCount < 1 || stepCount > MaxPathSteps)
                    {
                        return false;
                    }

                    int expectedLength = HeaderByteSize + (stepCount * StepByteSize);
                    if (payload.Length != expectedLength)
                    {
                        return false;
                    }

                    var steps = new List<GridStep>(stepCount);
                    for (int i = 0; i < stepCount; i++)
                    {
                        int x = br.ReadInt32();
                        int y = br.ReadInt32();
                        steps.Add(new GridStep(x, y));
                    }

                    result = new HeroMovePayload(playerIndex, remainingMp, steps);
                    return true;
                }
            }
            catch
            {
                result = null;
                return false;
            }
        }
    }
}
