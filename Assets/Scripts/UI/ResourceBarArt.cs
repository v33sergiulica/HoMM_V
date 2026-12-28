using UnityEngine;

namespace HommClone.UI
{
    /// <summary>
    /// The frame of the resource bar: a dark strip between forged iron ends that run out in a point.
    /// </summary>
    internal static class ResourceBarArt
    {
        // In interface units. The picture is square, the strip lies in its middle; only the part between the ends stretches
        public const float Size = 160f;
        public const float EndWidth = 72f;
        public const float KnobX = 45f;
        private const float Half = Size * 0.5f;
        private const float Knob = Half - KnobX; // Distance from the middle of the picture
        private const float StripEnd = Half - EndWidth + 1f;
        private const float DarkEnd = StripEnd + 7f; // Past the part that stretches
        private const int PixelsPerUnit = 3;

        private static readonly Color Iron = new Color(0.40f, 0.41f, 0.42f);
        private static readonly Color IronDark = new Color(0.17f, 0.18f, 0.19f);
        private static readonly Color Edge = new Color(0.03f, 0.03f, 0.04f);

        public static Sprite Frame => MedievalUITheme.GetOrCreateSprite("ResourceBar_Frame", CreateFrame);
        public static Sprite Disc => MedievalUITheme.GetOrCreateSprite("ResourceBar_Disc", CreateDisc);

        private static readonly Vector2[] Tip =
        {
            new Vector2(StripEnd - 2f, 21f), new Vector2(StripEnd + 26f, 21f), new Vector2(StripEnd + 46f, 14f), new Vector2(StripEnd + 60f, 5f),
            new Vector2(StripEnd + 69f, 0f),
            new Vector2(StripEnd + 60f, -5f), new Vector2(StripEnd + 46f, -14f), new Vector2(StripEnd + 26f, -21f), new Vector2(StripEnd - 2f, -21f)
        };

        private static Sprite CreateFrame()
        {
            var painter = new ShapePainter((int)Size * PixelsPerUnit);
            // Both ends are alike, so everything is drawn for the right one
            void Paint(System.Func<Vector2, float> shape, Color color, float bevel = 0f, float softness = 0f) =>
                painter.Fill(p => shape(new Vector2(Mathf.Abs(p.x), p.y) * Half) / Half, p => ShapePainter.Shade(color, (ShapePainter.Noise(p.x * 40f, p.y * 40f) - 0.5f) * 0.12f), bevel / Half, softness / Half);
            float Outline(Vector2 p) => Mathf.Min(ShapePainter.Box(p, 0f, 0f, StripEnd, 20f), ShapePainter.Polygon(p, Tip));

            Paint(p => Outline(p) + 1f, new Color(0f, 0f, 0f, 0.55f), 0f, 3f);
            Paint(Outline, Edge);
            Paint(p => Outline(p) + 1.2f, Iron, 1.6f);
            Paint(p => Outline(p) + 3.6f, IronDark);

            // The dark strip for the numbers
            Paint(p => ShapePainter.Box(p, 0f, 0f, DarkEnd, 17f, 1f), Iron, 1.2f);
            Paint(p => ShapePainter.Box(p, 0f, 0f, DarkEnd - 1.5f, 15.2f, 1f), Edge);
            Paint(p => ShapePainter.Box(p, 0f, 0f, DarkEnd - 2.5f, 14.2f, 1f), new Color(0.075f, 0.065f, 0.06f));

            // A ring in each end, with leaves towards the strip and the point
            Paint(p => ShapePainter.Circle(p, Knob, 0f, 18f), Iron, 2f);
            Paint(p => ShapePainter.Circle(p, Knob, 0f, 14.5f), Edge);
            Paint(p => ShapePainter.Circle(p, Knob, 0f, 13.5f), new Color(0.12f, 0.12f, 0.13f));
            float Curl(Vector2 p, float x, float y, float radius) => Mathf.Abs(ShapePainter.Circle(p, x, y, radius)) - 1.1f;
            Paint(p => Curl(p, Knob + 25f, 0f, 3.4f), Iron, 1f);
            foreach (float side in new[] { 1f, -1f })
            {
                Paint(p => Curl(p, Knob - 21f, side * 12f, 3.2f), Iron, 1f);
                Paint(p => Curl(p, Knob, 0f, 7f - side * 3f), Iron, 1f); // Shows in the end that has no crest
            }
            return painter.ToSprite(PixelsPerUnit, new Vector4(EndWidth, 0f, EndWidth, 0f) * PixelsPerUnit);
        }

        private static Sprite CreateDisc()
        {
            var painter = new ShapePainter(96);
            painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, 0.96f), Color.white, 0.12f);
            return painter.ToSprite();
        }
    }
}
