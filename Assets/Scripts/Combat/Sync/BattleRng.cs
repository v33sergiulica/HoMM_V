using System;

namespace HommClone.Combat.Sync
{
    public sealed class BattleRng
    {
        private const int FloatMantissaRange = 1 << 24;
        private const double InvFloatMantissaRange = 1.0 / FloatMantissaRange;

        private Random _random;

        public static BattleRng Shared { get; } = new BattleRng(Environment.TickCount);

        public int CurrentSeed { get; private set; }
        public int RollCount { get; private set; }

        public BattleRng() : this(Environment.TickCount)
        {
        }

        public BattleRng(int seed)
        {
            Reseed(seed);
        }

        public static void InitializeShared(int seed)
        {
            Shared.Reseed(seed);
        }

        public void Reseed(int seed)
        {
            CurrentSeed = seed;
            _random = new Random(seed);
            RollCount = 0;
        }

        public void Reset()
        {
            Reseed(CurrentSeed);
        }

        public int NextInt(int maxExclusive)
        {
            RollCount++;
            if (maxExclusive <= 0)
            {
                _random.Next();
                return 0;
            }
            return _random.Next(maxExclusive);
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            RollCount++;
            if (minInclusive >= maxExclusive)
            {
                _random.Next();
                return minInclusive;
            }
            return _random.Next(minInclusive, maxExclusive);
        }

        public int Range(int minInclusive, int maxExclusive)
        {
            return NextInt(minInclusive, maxExclusive);
        }

        public float NextFloat()
        {
            RollCount++;
            int mantissa = _random.Next(0, FloatMantissaRange);
            return (float)(mantissa * InvFloatMantissaRange);
        }

        public float NextFloat(float minInclusive, float maxInclusive)
        {
            float t = NextFloat();
            if (minInclusive >= maxInclusive)
            {
                return minInclusive;
            }
            float value = minInclusive + (maxInclusive - minInclusive) * t;
            if (value < minInclusive) return minInclusive;
            if (value > maxInclusive) return maxInclusive;
            return value;
        }
    }
}
