using UnityEngine;

namespace HommClone.UI
{
    /// <summary>
    /// The hexagonal panel of the adventure map: its plate, the ring of seven days and the pictures on its buttons.
    /// </summary>
    internal static partial class CommandWheelArt
    {
        public const int DaysInRing = 7;
        private const float DaySpan = 2f * Mathf.PI / DaysInRing;
        // Shares of the day ring, from its centre
        private const float DayInner = 0.74f;
        private const float DayOuter = 0.915f;
        private const float DayMiddle = (DayInner + DayOuter) * 0.5f;
        private const float DayHalfWidth = (DayOuter - DayInner) * 0.5f;

        private static readonly Color Brass = new Color(0.62f, 0.47f, 0.22f);

        public static Sprite HexPlate => Get("Wheel_HexPlate", RingSize, DrawHexPlate);
        public static Sprite DayRing => Get("Wheel_DayRing", 384, DrawDayRing);
        public static Sprite DayLight => Get("Wheel_DayLight", 384, DrawDayLight);

        /// <summary>
        /// The disc behind a number on the map; one unit wide.
        /// </summary>
        public static Sprite DayMarker => MedievalUITheme.GetOrCreateSprite("Map_DayMarker", () =>
        {
            const int size = 128;
            var painter = new ShapePainter(size);
            painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, 0.95f), new Color(0f, 0f, 0f, 0.6f), 0f, 0.1f);
            painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, 0.88f), Gold, 0.13f);
            painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, 0.70f), p => Color.Lerp(new Color(0.16f, 0.45f, 0.95f), new Color(0.03f, 0.10f, 0.42f), p.magnitude * 1.3f), 0f);
            return painter.ToSprite(size / 100f);
        });

        // --- Plate ---

        private static float GetHexagon(Vector2 point, float apothem)
        {
            float x = Mathf.Abs(point.x);
            float y = Mathf.Abs(point.y);
            return Mathf.Max(y, x * 0.8660254f + y * 0.5f) - apothem;
        }

        internal static void DrawHexPlate(ShapePainter painter)
        {
            const float unit = 1f / WorldCommandWheel.HalfSize;
            const float edge = WorldCommandWheel.PlateApothem * unit;
            const float day = WorldCommandWheel.DayRingRadius * unit;
            const float orbit = WorldCommandWheel.OrbitRadius * unit;
            const float button = WorldCommandWheel.SmallDiameter * 0.5f * unit;

            painter.Fill(p => GetHexagon(p + new Vector2(0f, 0.02f), edge), Shadow, 0f, 0.11f);
            painter.Fill(p => GetHexagon(p, edge), PaintMetal, 0.035f);

            // The band along the edge is engraved, the field inside it is sunk and smoother
            const float field = edge - 27f * unit;
            painter.Fill(p => Mathf.Abs(GetHexagon(p, edge - 5f * unit)) - 0.0045f, new Color(0.03f, 0.06f, 0.07f, 0.85f));
            painter.Fill(p => Mathf.Abs(GetHexagon(p, edge - 6.6f * unit)) - 0.0035f, new Color(0.60f, 0.73f, 0.70f, 0.40f));
            painter.Fill(p => GetHexagon(p, field), p => ShapePainter.Shade(PaintMetal(p * 0.7f), -0.10f + 0.10f * (p.x + p.y)), 0.022f);
            painter.Fill(p => Mathf.Abs(GetHexagon(p, field)) - 0.005f, new Color(0.03f, 0.06f, 0.07f, 0.9f), 0f, 0.012f);
            painter.Fill(p => Mathf.Abs(GetHexagon(p, field + 1.8f * unit)) - 0.0035f, new Color(0.62f, 0.75f, 0.72f, 0.45f));

            // Each engraved line has a lit lower edge
            var offset = new Vector2(-0.004f, 0.006f);
            painter.Fill(p => GetHexScrolls(p + offset, unit), new Color(0.66f, 0.79f, 0.76f, 0.55f));
            painter.Fill(p => GetHexScrolls(p, unit), new Color(0.02f, 0.05f, 0.06f, 0.85f));

            // The buttons and the day ring sit in the plate, not on it
            for (int i = 0; i < 6; i++)
            {
                float angle = i * Mathf.PI / 3f;
                float x = Mathf.Cos(angle) * orbit;
                float y = Mathf.Sin(angle) * orbit;
                painter.Fill(p => ShapePainter.Circle(p, x + 0.006f, y - 0.012f, button), new Color(0f, 0f, 0f, 0.75f), 0f, 0.09f);
                painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, x, y, button + 1.5f * unit)) - 0.010f, new Color(0.36f, 0.43f, 0.43f), 0.010f);
            }
            painter.Fill(p => ShapePainter.Circle(p, 0.004f, -0.010f, day), new Color(0f, 0f, 0f, 0.8f), 0f, 0.10f);
            painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, 0f, 0f, day + 3f * unit)) - 0.018f, new Color(0.40f, 0.47f, 0.46f), 0.018f);
        }

        /// <summary>
        /// The same pair of scrolls between every two buttons.
        /// </summary>
        private static float GetHexScrolls(Vector2 point, float unit)
        {
            float side = Mathf.Round((Mathf.Atan2(point.y, point.x) * Mathf.Rad2Deg - 90f) / 60f);
            Vector2 p = ShapePainter.Turn(point, side * 60f) / unit; // Now the middle of the side is straight up
            p.x = Mathf.Abs(p.x);

            float top = Mathf.Max(GetSpiral(p, new Vector2(8f, 97f), 6.6f, 1.6f), -1f);
            float stalk = Mathf.Max(Mathf.Abs(ShapePainter.Circle(p, 0f, 103.4f, 3.2f)) - 0.65f, p.y - 103.6f);
            float bottom = GetSpiral(p, new Vector2(10f, 74.5f), 7.6f, 1.8f);
            float leaf = Mathf.Max(Mathf.Abs(ShapePainter.Circle(p, 13f, 62f, 21f)) - 0.75f, Mathf.Max(p.x - 9f, 74f - p.y));
            return Mathf.Min(Mathf.Min(top, stalk), Mathf.Min(bottom, leaf)) * unit;
        }

        private static float GetSpiral(Vector2 point, Vector2 centre, float radius, float turns)
        {
            Vector2 p = point - centre;
            float distance = p.magnitude;
            float turn = Mathf.Repeat(Mathf.Atan2(p.y, p.x) / (2f * Mathf.PI) + 0.25f, 1f);
            float pitch = radius / (turns + 0.35f);
            float nearest = float.MaxValue;
            for (float t = turn; t <= turns; t += 1f) nearest = Mathf.Min(nearest, Mathf.Abs(distance - radius + pitch * t));
            return Mathf.Min(nearest - 0.75f, distance - 1.3f);
        }

        // --- Days ---

        private static void DrawDayRing(ShapePainter painter)
        {
            painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, 0.985f), new Color(0.05f, 0.05f, 0.05f));
            painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, 0.97f), Brass, 0.03f);
            painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, DayOuter + 0.012f), p =>
                Color.Lerp(new Color(0.012f, 0.014f, 0.02f), new Color(0.07f, 0.075f, 0.09f), Mathf.Clamp01((p.magnitude - DayInner) / (DayOuter - DayInner))));
            for (int i = 0; i < DaysInRing; i++)
            {
                float angle = i * 360f / DaysInRing;
                painter.Fill(p => ShapePainter.Box(ShapePainter.Turn(p, angle), 0f, DayMiddle, 0.016f, DayHalfWidth + 0.012f), Brass, 0.012f);
            }
            painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, DayInner - 0.005f), new Color(0.05f, 0.045f, 0.04f));
            painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, DayInner - 0.015f), Brass, 0.025f);
        }

        /// <summary>
        /// One lit day, the first one clockwise from the top.
        /// </summary>
        private static float GetDay(Vector2 point, float inset)
        {
            float radius = point.magnitude;
            float angle = Mathf.Repeat(Mathf.Atan2(point.x, point.y), 2f * Mathf.PI);
            float side = angle < Mathf.PI + DaySpan * 0.5f ? Mathf.Min(angle, DaySpan - angle) : angle - 2f * Mathf.PI;
            return Mathf.Max(Mathf.Abs(radius - DayMiddle) - DayHalfWidth, 0.030f - side * radius) + inset;
        }

        private static void DrawDayLight(ShapePainter painter)
        {
            painter.Fill(p => GetDay(p, 0f), new Color(0.10f, 0.40f, 1f, 0.70f), 0f, 0.13f);
            painter.Fill(p => GetDay(p, 0.004f), p =>
            {
                float across = (p.magnitude - DayMiddle) / DayHalfWidth;
                Color light = Color.Lerp(new Color(0.30f, 0.66f, 1f), new Color(0.03f, 0.16f, 0.88f), Mathf.Clamp01(Mathf.Abs(across + 0.15f) * 1.1f));
                return ShapePainter.Shade(light, 0.22f * (ShapePainter.Noise(p.x * 13f + 20f, p.y * 13f + 20f) - 0.5f));
            }, 0.02f);
        }

        // --- Icons ---

        private static void DrawHelmet(ShapePainter painter)
        {
            float Bowl(Vector2 p) => Mathf.Max(ShapePainter.Circle(new Vector2(p.x * 1.12f, p.y), 0f, 0.10f, 0.62f), -0.08f - p.y);
            float Cheeks(Vector2 p)
            {
                float x = Mathf.Abs(p.x);
                float width = 0.555f - 0.10f * Mathf.Clamp01((0.05f - p.y) / 0.75f);
                return Mathf.Max(Mathf.Max(x - width, p.y - 0.06f), -0.76f + 0.42f * (0.5f - x) - p.y);
            }
            float Helmet(Vector2 p) => Mathf.Min(Bowl(p), Cheeks(p));
            float Face(Vector2 p)
            {
                float x = Mathf.Abs(p.x);
                float eyes = ShapePainter.Box(ShapePainter.Turn(new Vector2(x, p.y), 10f), 0.21f, -0.10f, 0.19f, 0.085f, 0.07f);
                float mouth = Mathf.Max(x - 0.085f - 0.10f * Mathf.Clamp01(-0.15f - p.y), Mathf.Max(p.y + 0.12f, -0.80f - p.y));
                return Mathf.Min(eyes, mouth);
            }

            painter.Fill(p => Helmet(p + new Vector2(-0.03f, 0.05f)), Shadow, 0f, 0.12f);
            painter.Fill(Helmet, p => ShapePainter.Shade(Steel, -0.30f * Mathf.Clamp01(p.x + 0.35f) - 0.10f * Mathf.Clamp01(-p.y) + 0.12f * (ShapePainter.Noise(p.x * 13f + 9f, p.y * 13f + 9f) - 0.5f)), 0.13f);
            painter.Fill(Face, new Color(0.03f, 0.03f, 0.04f), 0f, 0.02f);
            painter.Fill(p => Mathf.Max(Mathf.Abs(Face(p)) - 0.022f, Helmet(p) + 0.03f), Gold, 0.02f);
            // The nose guard hangs over the opening, the ridge runs up from it
            painter.Fill(p => Mathf.Max(Mathf.Abs(p.x) - 0.052f, Mathf.Max(p.y - 0.74f, -0.36f - p.y)), Gold, 0.045f);
            painter.Fill(p => Mathf.Max(Mathf.Abs(p.y - 0.085f + 0.10f * p.x * p.x) - 0.055f, Helmet(p) + 0.01f), Gold, 0.045f);
            for (int i = -2; i <= 2; i++)
            {
                float x = i * 0.215f;
                painter.Fill(p => ShapePainter.Circle(p, x, 0.085f - 0.10f * x * x, 0.026f), new Color(0.45f, 0.28f, 0.10f), 0.02f);
            }
        }

        private static readonly Vector2[] Sheet =
        {
            new Vector2(-0.70f, 0.42f), new Vector2(-0.30f, 0.62f), new Vector2(0.12f, 0.50f), new Vector2(0.52f, 0.66f),
            new Vector2(0.70f, -0.38f), new Vector2(0.28f, -0.60f), new Vector2(-0.14f, -0.46f), new Vector2(-0.58f, -0.66f)
        };

        private static void DrawMap(ShapePainter painter)
        {
            float Paper(Vector2 p) => ShapePainter.Polygon(p, Sheet) - 0.02f;
            painter.Fill(p => Paper(p + new Vector2(-0.03f, 0.06f)), Shadow, 0f, 0.12f);
            painter.Fill(Paper, p =>
            {
                // Two folds
                float fold = Mathf.Sin((p.x + p.y * 0.12f + 0.16f) * 7.4f);
                Color paper = Color.Lerp(new Color(0.72f, 0.53f, 0.29f), new Color(0.94f, 0.80f, 0.54f), 0.55f + 0.35f * fold);
                return ShapePainter.Shade(paper, 0.26f * (ShapePainter.Noise(p.x * 8f + 30f, p.y * 8f + 70f) - 0.5f));
            }, 0.05f);
            painter.Fill(p => Mathf.Max(Mathf.Abs(p.y + 0.16f - 0.13f * Mathf.Sin(p.x * 6f)) - 0.022f, Mathf.Max(Mathf.Sin(p.x * 34f) * 0.02f, Mathf.Max(-0.52f - p.x, p.x - 0.05f))),
                new Color(0.45f, 0.20f, 0.10f));
            painter.Fill(p =>
            {
                Vector2 cross = ShapePainter.Turn(p - new Vector2(-0.38f, 0.22f), 45f);
                return Mathf.Min(ShapePainter.Box(cross, 0f, 0f, 0.13f, 0.030f), ShapePainter.Box(cross, 0f, 0f, 0.030f, 0.13f));
            }, new Color(0.70f, 0.12f, 0.08f));

            var lens = new Vector2(0.20f, 0.16f);
            float Handle(Vector2 p) => ShapePainter.Box(ShapePainter.Turn(p - lens, -40f), 0f, -0.66f, 0.065f, 0.25f, 0.05f);
            painter.Fill(p => Mathf.Min(ShapePainter.Circle(p + new Vector2(-0.03f, 0.06f), lens.x, lens.y, 0.42f), Handle(p + new Vector2(-0.03f, 0.06f))), Shadow, 0f, 0.12f);
            painter.Fill(Handle, new Color(0.42f, 0.22f, 0.10f), 0.05f);
            painter.Fill(p => ShapePainter.Circle(p, lens.x, lens.y, 0.35f), p =>
                Color.Lerp(new Color(0.80f, 0.94f, 1f, 0.62f), new Color(0.32f, 0.62f, 0.80f, 0.62f), Mathf.Clamp01(Vector2.Distance(p, lens + new Vector2(-0.12f, 0.14f)) * 2f)));
            painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, lens.x, lens.y, 0.37f)) - 0.055f, Gold, 0.05f);
            painter.Fill(p => ShapePainter.Circle(p, lens.x - 0.14f, lens.y + 0.15f, 0.07f), new Color(1f, 1f, 1f, 0.75f), 0f, 0.09f);
        }

        // A horse's head looking left, clockwise from the ear
        private static readonly Vector2[] HorseHead =
        {
            new Vector2(0.02f, 0.82f), new Vector2(0.13f, 0.58f), new Vector2(0.38f, 0.42f), new Vector2(0.58f, 0.10f),
            new Vector2(0.66f, -0.30f), new Vector2(0.66f, -0.74f), new Vector2(-0.20f, -0.74f), new Vector2(-0.12f, -0.46f),
            new Vector2(0.04f, -0.22f), new Vector2(0.02f, -0.04f), new Vector2(-0.20f, -0.10f), new Vector2(-0.38f, -0.26f),
            new Vector2(-0.52f, -0.38f), new Vector2(-0.68f, -0.34f), new Vector2(-0.72f, -0.16f), new Vector2(-0.60f, 0.06f),
            new Vector2(-0.42f, 0.32f), new Vector2(-0.24f, 0.52f), new Vector2(-0.08f, 0.62f)
        };

        private static void DrawHorse(ShapePainter painter)
        {
            float Head(Vector2 p) => ShapePainter.Polygon(p, HorseHead) - 0.035f;
            float Mane(Vector2 p)
            {
                // Locks along the back of the neck
                float along = Mathf.Atan2(p.y + 0.42f, p.x + 0.06f);
                float radius = (p - new Vector2(-0.06f, -0.42f)).magnitude;
                float locks = 0.86f + 0.05f * Mathf.Abs(Mathf.Sin(along * 7f)) - 0.06f * Mathf.Abs(along - 0.8f);
                return Mathf.Max(Mathf.Max(radius - locks, locks - 0.24f - radius) * 0.8f, Mathf.Max(-0.10f - along, along - 1.52f) * 0.7f);
            }
            float Strap(Vector2 p, Vector2 from, Vector2 to)
            {
                Vector2 side = to - from;
                float share = Mathf.Clamp01(Vector2.Dot(p - from, side) / side.sqrMagnitude);
                return Mathf.Max((p - from - side * share).magnitude - 0.032f, Head(p));
            }

            painter.Fill(p => Mathf.Min(Head(p + new Vector2(-0.03f, 0.05f)), Mane(p + new Vector2(-0.03f, 0.05f))), Shadow, 0f, 0.12f);
            painter.Fill(Head, p => ShapePainter.Shade(new Color(0.74f, 0.49f, 0.27f), 0.24f * (ShapePainter.Noise(p.x * 9f + 11f, p.y * 9f + 47f) - 0.5f) - 0.12f * Mathf.Clamp01(-p.y)), 0.12f);
            painter.Fill(Mane, p => ShapePainter.Shade(new Color(0.34f, 0.18f, 0.09f), 0.30f * Mathf.Sin(Mathf.Atan2(p.y + 0.42f, p.x + 0.06f) * 26f) * 0.5f), 0.05f);
            painter.Fill(p => Strap(p, new Vector2(-0.44f, 0.30f), new Vector2(-0.30f, -0.30f)), new Color(0.62f, 0.13f, 0.10f), 0.025f);
            painter.Fill(p => Strap(p, new Vector2(-0.36f, -0.02f), new Vector2(0.14f, 0.52f)), new Color(0.62f, 0.13f, 0.10f), 0.025f);
            painter.Fill(p => ShapePainter.Circle(p, -0.37f, -0.02f, 0.062f), Gold, 0.05f);
            painter.Fill(p => ShapePainter.Circle(new Vector2(p.x, p.y * 1.25f), -0.19f, 0.36f, 0.062f), new Color(0.06f, 0.03f, 0.02f), 0f, 0.02f);
            painter.Fill(p => ShapePainter.Circle(p, -0.21f, 0.305f, 0.018f), new Color(1f, 0.95f, 0.85f));
            painter.Fill(p => ShapePainter.Circle(new Vector2(p.x, p.y * 1.4f), -0.62f, -0.23f, 0.034f), new Color(0.16f, 0.08f, 0.05f), 0f, 0.02f);
        }

        private static void DrawCastle(ShapePainter painter)
        {
            float Merlons(Vector2 p, float centre, float halfWidth, float y, int count)
            {
                float x = p.x - centre;
                float pitch = halfWidth * 2f / (count * 2 - 1);
                float cell = Mathf.Abs(Mathf.Repeat(x + halfWidth + pitch * 0.5f, pitch * 2f) - pitch) - pitch * 0.5f;
                return Mathf.Max(cell, Mathf.Max(Mathf.Abs(x) - halfWidth, Mathf.Abs(p.y - y) - 0.075f));
            }
            float Tower(Vector2 p, float x) => Mathf.Min(ShapePainter.Box(p, x, -0.16f, 0.20f, 0.50f),
                Mathf.Min(ShapePainter.Box(p, x, 0.36f, 0.245f, 0.06f), Merlons(p, x, 0.245f, 0.47f, 3)));
            float Wall(Vector2 p) => Mathf.Min(ShapePainter.Box(p, 0f, -0.28f, 0.34f, 0.38f), Merlons(p, 0f, 0.30f, 0.15f, 3));
            float Whole(Vector2 p) => Mathf.Min(Wall(p), Mathf.Min(Tower(p, -0.45f), Tower(p, 0.45f)));
            Color Stone(Vector2 p)
            {
                // Rows of blocks, every second one shifted
                float row = Mathf.Floor(p.y / 0.13f);
                float x = Mathf.Repeat(p.x + (Mathf.Repeat(row, 2f) < 1f ? 0f : 0.09f), 0.18f);
                bool isJoint = Mathf.Repeat(p.y, 0.13f) < 0.018f || x < 0.018f;
                Color stone = ShapePainter.Shade(new Color(0.70f, 0.62f, 0.50f), 0.34f * (ShapePainter.Noise(p.x * 10f + 80f, p.y * 10f + 13f) - 0.5f) - 0.16f * Mathf.Clamp01(p.x));
                return isJoint ? ShapePainter.Shade(stone, -0.38f) : stone;
            }

            painter.Fill(p => Whole(p + new Vector2(-0.03f, 0.05f)), Shadow, 0f, 0.12f);
            painter.Fill(p => ShapePainter.Box(p, 0f, 0.50f, 0.022f, 0.34f), new Color(0.45f, 0.30f, 0.16f), 0.02f);
            painter.Fill(p => Mathf.Max(Mathf.Abs(p.y - 0.70f - 0.03f * Mathf.Sin(p.x * 16f)) - 0.13f + 0.18f * Mathf.Max(0f, p.x), Mathf.Max(-p.x, p.x - 0.36f)), new Color(0.16f, 0.42f, 0.85f), 0.03f);
            painter.Fill(Wall, p => ShapePainter.Shade(Stone(p), -0.14f), 0.03f);
            painter.Fill(p => Tower(p, -0.45f), Stone, 0.05f);
            painter.Fill(p => Tower(p, 0.45f), Stone, 0.05f);
            float Gate(Vector2 p) => Mathf.Min(ShapePainter.Box(p, 0f, -0.48f, 0.155f, 0.18f), ShapePainter.Circle(p, 0f, -0.30f, 0.155f));
            painter.Fill(p => Gate(p) - 0.035f, new Color(0.38f, 0.32f, 0.25f), 0.03f);
            painter.Fill(Gate, p => Mathf.Repeat(p.x + 0.02f, 0.085f) < 0.025f || Mathf.Repeat(p.y, 0.11f) < 0.022f ? new Color(0.42f, 0.32f, 0.18f) : new Color(0.05f, 0.035f, 0.03f));
            foreach (float x in new[] { -0.45f, 0.45f })
            {
                painter.Fill(p => ShapePainter.Box(p, x, 0.05f, 0.036f, 0.10f, 0.03f), new Color(1f, 0.78f, 0.30f), 0f, 0.02f);
            }
        }
    }
}
