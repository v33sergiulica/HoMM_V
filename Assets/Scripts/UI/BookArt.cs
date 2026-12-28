using UnityEngine;

namespace HommClone.UI
{
    /// <summary>
    /// Pictures of the hero and creature pages, drawn once and cached. A PNG with the same name in Resources/UI
    /// replaces any of them.
    /// </summary>
    internal static class BookArt
    {
        private static readonly Color Bronze = new Color(0.72f, 0.42f, 0.18f);
        private static readonly Color Iron = new Color(0.46f, 0.47f, 0.50f);
        private static readonly Color Ink = new Color(0.17f, 0.12f, 0.08f);

        public static Sprite Slot => MedievalUITheme.GetOrCreateSprite("Book_Slot", () => CreateSlot(Bronze, new Color(0.17f, 0.14f, 0.12f)));
        public static Sprite ClosedSlot => MedievalUITheme.GetOrCreateSprite("Book_SlotClosed", () => CreateSlot(Iron, new Color(0.21f, 0.20f, 0.20f)));
        public static Sprite FaintSlot => MedievalUITheme.GetOrCreateSprite("Book_SlotFaint", () => CreateSlot(new Color(0.60f, 0.38f, 0.22f), new Color(0.15f, 0.11f, 0.08f, 0.42f)));
        public static Sprite Tab => MedievalUITheme.GetOrCreateSprite("Book_Tab", CreateTab);
        public static Sprite Knight => MedievalUITheme.GetOrCreateSprite("Book_Knight", () => Draw(320, DrawKnight));
        public static Sprite Ballista => MedievalUITheme.GetOrCreateSprite("Book_Ballista", () => Draw(160, DrawBallista));
        public static Sprite Tent => MedievalUITheme.GetOrCreateSprite("Book_Tent", () => Draw(160, DrawTent));
        public static Sprite AmmoCart => MedievalUITheme.GetOrCreateSprite("Book_AmmoCart", () => Draw(160, DrawAmmoCart));
        public static Sprite Catapult => MedievalUITheme.GetOrCreateSprite("Book_Catapult", () => Draw(160, DrawCatapult));

        public static Sprite Heart => MedievalUITheme.GetOrCreateSprite("Book_Heart", () => Draw(96, DrawHeart));
        public static Sprite Arrows => MedievalUITheme.GetOrCreateSprite("Book_Arrows", () => Draw(96, DrawArrows));

        private static Sprite Draw(int size, System.Action<ShapePainter> draw)
        {
            var painter = new ShapePainter(size);
            draw(painter);
            return painter.ToSprite();
        }

        // --- Frames ---

        private static Sprite CreateSlot(Color frame, Color well)
        {
            const float half = 32f;
            const int pixels = 2;
            var painter = new ShapePainter((int)half * 2 * pixels);
            void Box(float inset, ShapePainter.Paint paint, float bevel = 0f, float softness = 0f) =>
                painter.Fill(p => ShapePainter.Box(p * half, 0f, 0f, half - inset, half - inset, 1f) / half, paint, bevel / half, softness / half);
            // The frame is a ring, so that a see-through well shows what is behind the slot
            void Ring(float outer, float inner, Color color, float bevel = 0f) =>
                painter.Fill(p => Mathf.Max(ShapePainter.Box(p * half, 0f, 0f, half - outer, half - outer, 1f), -ShapePainter.Box(p * half, 0f, 0f, half - inner, half - inner)) / half, _ => color, bevel / half);
            Ring(0.5f, 5f, new Color(0.07f, 0.045f, 0.03f));
            Ring(1.2f, 4f, frame, 1.2f);
            Box(5f, p => ShapePainter.Shade(well, -0.35f * Mathf.Clamp01(p.y * 0.6f + 0.2f)));
            return painter.ToSprite(pixels, Vector4.one * (9f * pixels));
        }

        /// <summary>
        /// A torn piece of parchment with a dark window; it peeks out from behind the page.
        /// </summary>
        private static Sprite CreateTab()
        {
            var painter = new ShapePainter(192);
            float Sheet(Vector2 p)
            {
                float tear = 0.045f * ShapePainter.Noise(p.x * 7f + 20f, p.y * 7f + 50f) + 0.03f * ShapePainter.Noise(p.x * 19f + 4f, p.y * 19f + 90f);
                return ShapePainter.Box(p, 0f, 0f, 0.95f, 0.93f, 0.04f) + tear;
            }
            painter.Fill(p => Sheet(p + new Vector2(-0.02f, 0.04f)), new Color(0f, 0f, 0f, 0.6f), 0f, 0.08f);
            painter.Fill(Sheet, p => ShapePainter.Shade(new Color(0.86f, 0.62f, 0.38f), 0.35f * (ShapePainter.Noise(p.x * 5f + 3f, p.y * 5f + 9f) - 0.6f)), 0.05f);
            painter.Fill(p => ShapePainter.Box(p, 0f, 0f, 0.74f, 0.74f), new Color(0.20f, 0.09f, 0.04f));
            painter.Fill(p => ShapePainter.Box(p, 0f, 0f, 0.71f, 0.71f), new Color(0.62f, 0.33f, 0.14f), 0.04f);
            painter.Fill(p => ShapePainter.Box(p, 0f, 0f, 0.63f, 0.63f), p => Color.Lerp(new Color(0.33f, 0.22f, 0.15f), new Color(0.13f, 0.08f, 0.06f), p.magnitude));
            return painter.ToSprite();
        }

        // --- Drawings ---

        private static float Limb(Vector2 p, float fromX, float fromY, float toX, float toY, float thickFrom, float thickTo)
        {
            var from = new Vector2(fromX, fromY);
            Vector2 side = new Vector2(toX, toY) - from;
            float share = Mathf.Clamp01(Vector2.Dot(p - from, side) / side.sqrMagnitude);
            return (p - from - side * share).magnitude - Mathf.Lerp(thickFrom, thickTo, share);
        }

        private static readonly Vector2[] Cloak =
        {
            new Vector2(-0.20f, 0.50f), new Vector2(0.20f, 0.52f), new Vector2(0.36f, 0.20f), new Vector2(0.44f, -0.22f),
            new Vector2(0.62f, -0.70f), new Vector2(0.30f, -0.62f), new Vector2(0.10f, -0.76f), new Vector2(-0.14f, -0.60f)
        };

        /// <summary>
        /// A faint knight behind the places for artifacts, shaded like a drawing in ink.
        /// </summary>
        private static void DrawKnight(ShapePainter painter)
        {
            void Ghost(ShapePainter.Shape shape, float strength)
            {
                painter.Fill(shape, new Color(Ink.r, Ink.g, Ink.b, 0.34f * strength), 0f, 0.02f);
                painter.Fill(p => Mathf.Abs(shape(p)) - 0.006f, new Color(Ink.r, Ink.g, Ink.b, 0.85f), 0f, 0.014f);
            }
            Ghost(p => ShapePainter.Polygon(p, Cloak) - 0.03f, 0.8f);
            Ghost(p => Limb(p, -0.10f, -0.08f, -0.20f, -0.50f, 0.095f, 0.065f), 1f);
            Ghost(p => Limb(p, 0.10f, -0.08f, 0.15f, -0.50f, 0.095f, 0.065f), 1f);
            Ghost(p => Mathf.Min(Limb(p, -0.20f, -0.50f, -0.23f, -0.86f, 0.065f, 0.05f), ShapePainter.Box(p, -0.27f, -0.90f, 0.09f, 0.035f, 0.03f)), 1f);
            Ghost(p => Mathf.Min(Limb(p, 0.15f, -0.50f, 0.17f, -0.86f, 0.065f, 0.05f), ShapePainter.Box(p, 0.21f, -0.90f, 0.09f, 0.035f, 0.03f)), 1f);
            Ghost(p => Mathf.Min(Limb(p, 0f, 0.42f, 0f, 0.05f, 0.19f, 0.13f), ShapePainter.Box(p, 0f, -0.06f, 0.17f, 0.12f, 0.04f)), 1.2f);
            Ghost(p => Limb(p, -0.21f, 0.42f, -0.36f, 0.12f, 0.085f, 0.055f), 1f);
            Ghost(p => Limb(p, -0.36f, 0.12f, -0.42f, -0.16f, 0.055f, 0.045f), 1f);
            Ghost(p => Limb(p, 0.21f, 0.42f, 0.36f, 0.14f, 0.085f, 0.055f), 1f);
            Ghost(p => Mathf.Max(ShapePainter.Circle(p, 0.20f, -0.02f, 0.33f), ShapePainter.Circle(p, 0.52f, -0.02f, 0.33f)) - 0.05f, 1.5f);
            Ghost(p => Mathf.Min(ShapePainter.Circle(p, 0f, 0.72f, 0.125f), ShapePainter.Box(p, 0f, 0.63f, 0.095f, 0.10f, 0.03f)), 1.4f);
            Ghost(p => ShapePainter.Box(p, 0f, 0.70f, 0.085f, 0.018f), 2f);
            Ghost(p => Limb(p, 0f, 0.84f, 0.16f, 0.90f, 0.03f, 0.05f), 1f);
            Ghost(p => Limb(p, -0.42f, -0.18f, -0.62f, -0.82f, 0.032f, 0.006f), 1.3f);
            Ghost(p => ShapePainter.Box(ShapePainter.Turn(p - new Vector2(-0.415f, -0.17f), -17f), 0f, 0f, 0.13f, 0.018f), 1.6f);
        }

        private static readonly Color Wood = new Color(0.60f, 0.42f, 0.25f);
        private static readonly Color Metal = new Color(0.72f, 0.74f, 0.78f);

        private static void Part(ShapePainter painter, ShapePainter.Shape shape, Color color)
        {
            painter.Fill(p => shape(p) - 0.03f, new Color(0.05f, 0.04f, 0.03f));
            painter.Fill(shape, p => ShapePainter.Shade(color, 0.3f * (ShapePainter.Noise(p.x * 11f + 8f, p.y * 11f + 8f) - 0.5f)), 0.05f);
        }

        private static void Wheel(ShapePainter painter, float x, float y, float radius)
        {
            Part(painter, p => Mathf.Abs(ShapePainter.Circle(p, x, y, radius)) - 0.045f, Wood);
            for (int i = 0; i < 3; i++)
            {
                float angle = i * 60f + 15f;
                Part(painter, p => ShapePainter.Box(ShapePainter.Turn(p - new Vector2(x, y), angle), 0f, 0f, radius - 0.05f, 0.022f), Wood);
            }
            Part(painter, p => ShapePainter.Circle(p, x, y, 0.06f), Metal);
        }

        private static void DrawBallista(ShapePainter painter)
        {
            Part(painter, p => Limb(p, -0.05f, -0.10f, -0.45f, -0.72f, 0.05f, 0.05f), Wood);
            Part(painter, p => Limb(p, -0.05f, -0.10f, 0.42f, -0.72f, 0.05f, 0.05f), Wood);
            Part(painter, p => Mathf.Max(Mathf.Abs(ShapePainter.Circle(p, -0.38f, -0.30f, 0.86f)) - 0.05f, -0.1f - p.x - p.y * 0.8f), Metal);
            Part(painter, p => Limb(p, -0.62f, -0.36f, 0.52f, 0.36f, 0.075f, 0.06f), Wood);
            Part(painter, p => Limb(p, -0.35f, -0.12f, 0.78f, 0.58f, 0.022f, 0.022f), Metal);
        }

        private static void DrawHeart(ShapePainter painter)
        {
            Part(painter, p =>
            {
                var side = new Vector2(Mathf.Abs(p.x), p.y - 0.18f);
                float lobe = ShapePainter.Circle(side, 0.36f, 0.12f, 0.38f);
                float tip = Mathf.Max((side.x + -side.y * 0.98f - 0.93f) * 0.71f, side.y - 0.12f);
                return Mathf.Min(lobe, tip);
            }, new Color(0.80f, 0.12f, 0.12f));
        }

        private static void DrawArrows(ShapePainter painter)
        {
            foreach (float turn in new[] { -52f, -24f })
            {
                Part(painter, p => Limb(ShapePainter.Turn(p, turn), 0f, -0.66f, 0f, 0.52f, 0.045f, 0.045f), Wood);
                Part(painter, p => ShapePainter.Polygon(ShapePainter.Turn(p, turn), Tip), Metal);
                Part(painter, p => ShapePainter.Box(ShapePainter.Turn(p, turn), 0f, -0.66f, 0.13f, 0.17f), new Color(0.85f, 0.82f, 0.74f));
            }
        }

        private static readonly Vector2[] Tip = { new Vector2(0f, 0.92f), new Vector2(0.17f, 0.48f), new Vector2(-0.17f, 0.48f) };

        private static readonly Vector2[] Cloth =
        {
            new Vector2(0f, 0.58f), new Vector2(0.30f, 0.12f), new Vector2(0.72f, -0.10f), new Vector2(0.60f, -0.70f),
            new Vector2(-0.60f, -0.70f), new Vector2(-0.72f, -0.10f), new Vector2(-0.30f, 0.12f)
        };

        private static void DrawTent(ShapePainter painter)
        {
            Part(painter, p => Limb(p, 0f, 0.50f, 0f, 0.86f, 0.025f, 0.02f), Wood);
            Part(painter, p => ShapePainter.Box(p, 0.16f, 0.76f, 0.15f, 0.075f), new Color(0.75f, 0.18f, 0.15f));
            Part(painter, p => ShapePainter.Polygon(p, Cloth), new Color(0.84f, 0.80f, 0.70f));
            for (int i = -2; i <= 2; i++)
            {
                float foot = i * 0.27f;
                painter.Fill(p => Limb(p, foot * 0.3f, 0.30f, foot, -0.66f, 0.008f, 0.018f), new Color(0.38f, 0.33f, 0.26f, 0.8f));
            }
            painter.Fill(p => Mathf.Max(Mathf.Abs(p.x) - 0.17f * Mathf.Clamp01((-0.05f - p.y) * 1.8f), -0.68f - p.y), new Color(0.12f, 0.09f, 0.07f));
            painter.Fill(p => Mathf.Min(ShapePainter.Box(p, 0.40f, -0.30f, 0.10f, 0.03f), ShapePainter.Box(p, 0.40f, -0.30f, 0.03f, 0.10f)), new Color(0.75f, 0.18f, 0.15f));
        }

        private static void DrawAmmoCart(ShapePainter painter)
        {
            for (int i = 0; i < 6; i++)
            {
                float x = -0.34f + i * 0.15f;
                float lean = (i - 2.5f) * 0.05f;
                Part(painter, p => Limb(p, x, 0f, x + lean, 0.62f, 0.018f, 0.018f), Wood);
                Part(painter, p => Mathf.Max(Mathf.Abs(p.x - x - lean) - 0.055f, Mathf.Abs(p.y - 0.62f) - 0.10f), new Color(0.85f, 0.82f, 0.74f));
            }
            Part(painter, p => ShapePainter.Box(p, 0f, -0.12f, 0.58f, 0.22f, 0.03f), Wood);
            painter.Fill(p => Mathf.Max(Mathf.Abs(Mathf.Repeat(p.y + 0.12f, 0.15f) - 0.075f) - 0.008f, ShapePainter.Box(p, 0f, -0.12f, 0.55f, 0.18f)), new Color(0.20f, 0.13f, 0.08f));
            Part(painter, p => Limb(p, 0.56f, -0.24f, 0.90f, -0.44f, 0.035f, 0.03f), Wood);
            Wheel(painter, -0.10f, -0.46f, 0.30f);
        }

        private static void DrawCatapult(ShapePainter painter)
        {
            Part(painter, p => Limb(p, -0.68f, -0.44f, 0.68f, -0.44f, 0.07f, 0.07f), Wood);
            Part(painter, p => Limb(p, 0.05f, -0.40f, 0.20f, 0.30f, 0.05f, 0.05f), Wood);
            Part(painter, p => Limb(p, 0.52f, -0.40f, 0.20f, 0.30f, 0.05f, 0.05f), Wood);
            Part(painter, p => Limb(p, 0.42f, -0.30f, -0.50f, 0.56f, 0.055f, 0.035f), Wood);
            Part(painter, p => Mathf.Max(ShapePainter.Circle(p, -0.56f, 0.62f, 0.17f), 0.35f * (p.x + 0.56f) + p.y - 0.66f), Metal);
            Part(painter, p => ShapePainter.Circle(p, -0.55f, 0.71f, 0.11f), new Color(0.52f, 0.50f, 0.47f));
            Wheel(painter, -0.48f, -0.58f, 0.20f);
            Wheel(painter, 0.48f, -0.58f, 0.20f);
        }
    }
}
