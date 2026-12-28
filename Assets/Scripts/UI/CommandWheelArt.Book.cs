using UnityEngine;

namespace HommClone.UI
{
    /// <summary>
    /// Pictures of the wheel beside the hero and creature pages.
    /// </summary>
    internal static partial class CommandWheelArt
    {
        public static Sprite RoundPlate => Get("Wheel_RoundPlate", RingSize, DrawRoundPlate);

        internal static void DrawRoundPlate(ShapePainter painter)
        {
            const float unit = 1f / BookWheel.HalfSize;
            const float edge = BookWheel.PlateRadius * unit;
            const float day = BookWheel.DayRingRadius * unit;
            const float button = BookWheel.SmallDiameter * 0.5f * unit;
            const float middle = 98f * unit;

            painter.Fill(p => ShapePainter.Circle(p, 0f, -0.02f, edge), Shadow, 0f, 0.11f);
            painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, edge), PaintMetal, 0.035f);
            painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, 0f, 0f, edge - 6f * unit)) - 0.005f, new Color(0.03f, 0.06f, 0.07f, 0.85f));
            painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, 0f, 0f, edge - 7.8f * unit)) - 0.0035f, new Color(0.60f, 0.73f, 0.70f, 0.40f));
            painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, 0f, 0f, middle - 19f * unit)) - 0.005f, new Color(0.03f, 0.06f, 0.07f, 0.85f));

            // Scrolls run around the plate; each engraved line has a lit lower edge
            float Scrolls(Vector2 p)
            {
                const float step = 24f;
                float side = Mathf.Round(Mathf.Atan2(p.x, p.y) * Mathf.Rad2Deg / step);
                Vector2 turned = ShapePainter.Turn(p, -side * step) / unit;
                bool isMirrored = Mathf.Repeat(side, 2f) < 1f;
                return GetSpiral(isMirrored ? turned : new Vector2(-turned.x, turned.y), new Vector2(0f, middle / unit), 11.5f, 1.9f) * unit;
            }
            painter.Fill(p => Scrolls(p + new Vector2(-0.004f, 0.006f)), new Color(0.66f, 0.79f, 0.76f, 0.55f));
            painter.Fill(Scrolls, new Color(0.02f, 0.05f, 0.06f, 0.85f));

            foreach (float degrees in new[] { BookWheel.ButtonDegrees, 180f - BookWheel.ButtonDegrees, 180f + BookWheel.ButtonDegrees, -BookWheel.ButtonDegrees })
            {
                float x = Mathf.Cos(degrees * Mathf.Deg2Rad) * BookWheel.OrbitRadius * unit;
                float y = Mathf.Sin(degrees * Mathf.Deg2Rad) * BookWheel.OrbitRadius * unit;
                painter.Fill(p => ShapePainter.Circle(p, x + 0.006f, y - 0.014f, button + 3f * unit), new Color(0f, 0f, 0f, 0.75f), 0f, 0.08f);
                painter.Fill(p => ShapePainter.Circle(p, x, y, button + 4f * unit), PaintMetal, 0.03f);
            }
            painter.Fill(p => ShapePainter.Circle(p, 0.004f, -0.010f, day), new Color(0f, 0f, 0f, 0.8f), 0f, 0.10f);
            painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, 0f, 0f, day + 3f * unit)) - 0.018f, new Color(0.40f, 0.47f, 0.46f), 0.018f);
        }

        /// <summary>
        /// An oak door with iron bands in an arch of pale stones.
        /// </summary>
        private static void DrawDoor(ShapePainter painter)
        {
            float Arch(Vector2 p, float halfWidth) => Mathf.Min(ShapePainter.Box(p, 0f, -0.26f, halfWidth, 0.44f), ShapePainter.Circle(p, 0f, 0.18f, halfWidth));
            painter.Fill(p => Arch(p + new Vector2(-0.03f, 0.05f), 0.56f), Shadow, 0f, 0.12f);
            painter.Fill(p => Mathf.Max(Arch(p, 0.56f), -0.70f - p.y), p =>
            {
                // Joints between the stones
                float along = p.y > 0.18f ? Mathf.Atan2(p.x, p.y - 0.18f) / (Mathf.PI / 7f) + 0.5f : p.y / 0.18f;
                float joint = Mathf.Abs(Mathf.Repeat(along, 1f) - 0.5f);
                float grain = 0.3f * (ShapePainter.Noise(p.x * 12f + 20f, p.y * 12f + 33f) - 0.5f);
                return ShapePainter.Shade(new Color(0.86f, 0.72f, 0.50f), grain - (joint > 0.45f ? 0.5f : 0f));
            }, 0.06f);
            painter.Fill(p => Arch(p, 0.375f), new Color(0.07f, 0.04f, 0.03f));
            painter.Fill(p => Arch(p, 0.335f), p =>
            {
                float plank = Mathf.Abs(Mathf.Repeat(p.x / 0.165f + 0.5f, 1f) - 0.5f);
                float grain = 0.4f * (ShapePainter.Noise(p.x * 26f + 5f, p.y * 5f + 40f) - 0.5f);
                return ShapePainter.Shade(new Color(0.56f, 0.31f, 0.15f), grain - (plank > 0.44f ? 0.55f : 0f));
            }, 0.03f);
            foreach (float y in new[] { 0.16f, -0.42f })
            {
                painter.Fill(p => ShapePainter.Box(p, -0.06f, y, 0.25f, 0.038f, 0.02f), new Color(0.30f, 0.28f, 0.27f), 0.03f);
            }
            painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, 0.19f, -0.15f, 0.062f)) - 0.018f, Gold, 0.02f);
            painter.Fill(p => ShapePainter.Box(p, 0f, -0.70f, 0.62f, 0.055f, 0.02f), new Color(0.62f, 0.52f, 0.38f), 0.04f);
        }

        private static readonly Vector2[] Arrow =
        {
            new Vector2(-0.70f, 0f), new Vector2(-0.10f, 0.56f), new Vector2(-0.10f, 0.24f), new Vector2(0.64f, 0.24f),
            new Vector2(0.64f, -0.24f), new Vector2(-0.10f, -0.24f), new Vector2(-0.10f, -0.56f)
        };

        private static void DrawArrow(ShapePainter painter, bool isLeft)
        {
            float Shape(Vector2 p) => ShapePainter.Polygon(isLeft ? p : new Vector2(-p.x, p.y), Arrow) - 0.03f;
            painter.Fill(p => Shape(p + new Vector2(-0.03f, 0.06f)), Shadow, 0f, 0.12f);
            painter.Fill(Shape, p => ShapePainter.Shade(Steel, 0.18f * (ShapePainter.Noise(p.x * 9f + 3f, p.y * 9f + 60f) - 0.5f) + 0.15f * p.y), 0.09f);
            painter.Fill(p => Mathf.Abs(Shape(p) + 0.10f) - 0.012f, new Color(0.25f, 0.28f, 0.32f, 0.7f));
        }
    }
}
