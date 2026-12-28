using UnityEngine;

namespace HommClone.UI
{
    /// <summary>
    /// The parchment page behind the windows, after Heroes of Might and Magic V: torn edges, a green ornamented band
    /// between bronze lines, and rolled corners. The middle of every side repeats, so a page can have any size.
    /// </summary>
    internal static class ParchmentArt
    {
        /// <summary>
        /// How far the page reaches past the window it belongs to, so that its band never covers the contents.
        /// </summary>
        public const float Overhang = 30f;

        // Everything below is in interface units; the picture has two pixels for each
        private const int PixelsPerUnit = 2;
        private const float Half = 176f;
        private const float Corner = 80f;
        private const float Repeat = 2f * (Half - Corner);
        private const float EdgeInset = 7f;
        private const float BandOuter = 19f;
        private const float BandInner = 37f;
        private const float BandMiddle = (BandOuter + BandInner) * 0.5f;

        private static readonly Color Paper = new Color(0.88f, 0.68f, 0.43f);
        private static readonly Color PaperLight = new Color(0.95f, 0.79f, 0.55f);
        private static readonly Color PaperDark = new Color(0.60f, 0.36f, 0.17f);
        private static readonly Color Ink = new Color(0.20f, 0.10f, 0.05f);
        private static readonly Color Bronze = new Color(0.72f, 0.45f, 0.20f);
        private static readonly Color BandDark = new Color(0.13f, 0.18f, 0.12f);
        private static readonly Color BandLight = new Color(0.44f, 0.47f, 0.27f);

        public static Sprite CreatePage()
        {
            var painter = new ShapePainter((int)(Half * 2f) * PixelsPerUnit);
            DrawPage(painter);
            return painter.ToSprite(PixelsPerUnit, Vector4.one * (Corner * PixelsPerUnit));
        }

        // --- Ribbon and card ---

        /// <summary>
        /// Share of the ribbon's height that carries the title.
        /// </summary>
        public const float RibbonBand = 0.80f;
        private const int RibbonSize = 256;

        public static Sprite BlueRibbon => MedievalUITheme.GetOrCreateSprite("Panel_RibbonBlue", () => CreateRibbon(new Color(0.10f, 0.27f, 0.62f)));
        public static Sprite RedRibbon => MedievalUITheme.GetOrCreateSprite("Panel_RibbonRed", () => CreateRibbon(new Color(0.58f, 0.10f, 0.10f)));
        public static Sprite Card => MedievalUITheme.GetOrCreateSprite("Panel_ReportCard", CreateCard);

        public static Sprite Section => MedievalUITheme.GetOrCreateSprite("Panel_BookSection", CreateSection);
        public static Sprite Leather => MedievalUITheme.GetOrCreateSprite("Panel_Leather", () => CreateFilling(PaintLeather, 0f));

        /// <summary>
        /// Paper without an edge that fades out towards its sides. It hides where the tiles of a page meet its border.
        /// </summary>
        public static Sprite PlainPaper => MedievalUITheme.GetOrCreateSprite("Panel_PlainPaper", () => CreateFilling(PaintPlainPaper, 0.1f));

        public const float SectionEdge = 5.5f;
        public const float FillingSize = 512f;
        public const float PaperInset = BandInner + 3f;

        /// <summary>
        /// Scales the ends of a ribbon to its height; only the middle stretches.
        /// </summary>
        public static void FitRibbon(UnityEngine.UI.Image image, float height)
        {
            image.type = UnityEngine.UI.Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = RibbonSize / height;
        }

        private static Sprite CreateRibbon(Color cloth)
        {
            var painter = new ShapePainter(RibbonSize);
            // The ends hang behind the band and are cut in a notch
            float Tail(Vector2 p)
            {
                float x = Mathf.Abs(p.x);
                float notch = x - 0.97f + 0.26f * (1f - Mathf.Clamp01(Mathf.Abs(p.y + 0.24f) / 0.66f));
                return Mathf.Max(Mathf.Max(0.52f - x, notch), Mathf.Abs(p.y + 0.24f) - 0.66f);
            }
            float Fold(Vector2 p)
            {
                float x = Mathf.Abs(p.x);
                return Mathf.Max(Mathf.Max(0.52f - x, x - 0.66f), Mathf.Max(p.y + 0.55f, (x - 0.52f) * 1.9f - (p.y + 0.90f)));
            }
            float Band(Vector2 p) => Mathf.Max(Mathf.Abs(p.x) - 0.66f, Mathf.Abs(p.y - 0.16f) - RibbonBand);
            Color Cloth(Vector2 p)
            {
                float fold = 0.10f * Mathf.Sin(p.x * 9f) + 0.16f * (p.y - 0.1f);
                return ShapePainter.Shade(cloth, fold + 0.10f * (ShapePainter.Noise(p.x * 3f + 20f, p.y * 40f + 60f) - 0.5f));
            }
            var gold = new Color(0.86f, 0.66f, 0.28f);

            painter.Fill(p => Mathf.Min(Tail(p + new Vector2(0f, 0.05f)), Band(p + new Vector2(0f, 0.05f))), new Color(0f, 0f, 0f, 0.6f), 0f, 0.12f);
            painter.Fill(Tail, p => ShapePainter.Shade(Cloth(p), -0.32f), 0.03f);
            painter.Fill(p => Mathf.Max(Mathf.Abs(Mathf.Abs(p.y + 0.24f) - 0.54f) - 0.025f, Tail(p) + 0.02f), ShapePainter.Shade(gold, -0.35f));
            painter.Fill(Fold, ShapePainter.Shade(cloth, -0.68f));
            painter.Fill(Band, Cloth, 0.03f);
            painter.Fill(p => Mathf.Max(Mathf.Abs(Mathf.Abs(p.y - 0.16f) - RibbonBand + 0.10f) - 0.032f, Band(p)), gold, 0.02f);
            return painter.ToSprite(1f, new Vector4(RibbonSize * 0.3f, 0f, RibbonSize * 0.3f, 0f));
        }

        private static Sprite CreateCard()
        {
            const float half = 32f;
            var painter = new ShapePainter((int)half * 2 * PixelsPerUnit);
            void Paint(float inset, ShapePainter.Paint paint, float bevel = 0f) =>
                painter.Fill(p => (ShapePainter.Box(p * half, 0f, 0f, half - inset, half - inset, 2f)) / half, p => paint(p * half), bevel / half);
            Paint(0.5f, _ => new Color(0.05f, 0.04f, 0.04f, 0.95f));
            Paint(2f, _ => new Color(0.24f, 0.21f, 0.19f), 2.5f);
            Paint(6.5f, _ => new Color(0.10f, 0.08f, 0.07f));
            Paint(7.5f, _ => new Color(0.78f, 0.52f, 0.24f), 1f);
            Paint(9.2f, _ => new Color(0.12f, 0.09f, 0.08f));
            Paint(10f, _ => new Color(0.34f, 0.30f, 0.27f, 0.98f));
            return painter.ToSprite(PixelsPerUnit, Vector4.one * (12f * PixelsPerUnit));
        }

        /// <summary>
        /// Thin bronze lines around a part of a page; its dark leather lies in the middle.
        /// </summary>
        private static Sprite CreateSection()
        {
            const float half = 16f;
            var painter = new ShapePainter((int)(half * 2f) * PixelsPerUnit);
            void Paint(float inset, ShapePainter.Paint paint, float bevel = 0f) =>
                painter.Fill(p => ShapePainter.Box(p * half, 0f, 0f, half - inset, half - inset) / half, p => paint(p * half), bevel / half);
            Paint(0.5f, _ => new Color(Ink.r, Ink.g, Ink.b, 0.8f));
            Paint(1.5f, _ => Bronze, 1.5f);
            Paint(4.5f, _ => new Color(0.24f, 0.17f, 0.12f));
            return painter.ToSprite(PixelsPerUnit, Vector4.one * (half * 0.5f * PixelsPerUnit));
        }

        private static Color PaintLeather(Vector2 p)
        {
            float stains = RepeatingNoise(p.x, p.y, 48f) * 0.6f + RepeatingNoise(p.x + 9f, p.y + 31f, 12f) * 0.4f;
            float grain = RepeatingNoise(p.x, p.y, 2f) - 0.5f;
            return ShapePainter.Shade(new Color(0.385f, 0.335f, 0.29f), 0.26f * (stains - 0.55f) + 0.07f * grain);
        }

        /// <param name="fade">Width of the see-through edge, as a share of half the picture.</param>
        private static Sprite CreateFilling(ShapePainter.Paint paint, float fade)
        {
            var painter = new ShapePainter((int)FillingSize);
            painter.Fill(_ => -1f, p =>
            {
                Color color = paint(p * FillingSize * 0.5f);
                if (fade > 0f) color.a = Mathf.Clamp01((1f - Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y))) / fade);
                return color;
            });
            return painter.ToSprite();
        }

        private static void Fill(ShapePainter painter, ShapePainter.Shape shape, ShapePainter.Paint paint, float bevel = 0f, float softness = 0f) =>
            painter.Fill(p => shape(p * Half) / Half, p => paint(p * Half), bevel / Half, softness / Half);

        private static void DrawPage(ShapePainter painter)
        {
            Fill(painter, p => GetSheet(p + new Vector2(-2f, 4f)), _ => new Color(0f, 0f, 0f, 0.55f), 0f, 11f);
            Fill(painter, GetSheet, PaintPaper, 2.4f);
            Fill(painter, p => Mathf.Abs(GetSheet(p) + 0.6f) - 0.6f, _ => new Color(Ink.r, Ink.g, Ink.b, 0.75f));

            Fill(painter, p => Mathf.Abs(GetEdge(p) - BandMiddle) - (BandInner - BandOuter) * 0.5f, PaintBand);
            Fill(painter, GetBars, _ => Bronze, 1.6f);
            Fill(painter, p => Mathf.Min(Mathf.Abs(GetEdge(p) - BandOuter), Mathf.Abs(GetEdge(p) - BandInner)) - 1.3f, _ => Bronze, 1.3f);
            Fill(painter, p => Mathf.Min(Mathf.Abs(GetEdge(p) - BandOuter + 2.1f), Mathf.Abs(GetEdge(p) - BandInner - 2.1f)) - 0.5f, _ => new Color(Ink.r, Ink.g, Ink.b, 0.6f));
            DrawCornerPiece(painter, 1f, 1f);
            DrawCornerPiece(painter, -1f, 1f);
            DrawCornerPiece(painter, 1f, -1f);
            DrawCornerPiece(painter, -1f, -1f);

            DrawRoll(painter, new Vector2(-1f, 1f), 27f, 6.5f);
            DrawRoll(painter, new Vector2(1f, -1f), 34f, 8.5f);
            DrawRoll(painter, new Vector2(-1f, -1f), 23f, 5.5f);
        }

        // --- Sheet ---

        /// <summary>
        /// Distance from the nearest side of the picture, inwards.
        /// </summary>
        private static float GetEdge(Vector2 p) => Half - Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y));

        private static float GetSheet(Vector2 p)
        {
            float sides = Mathf.Max(
                Mathf.Max(p.x - Half + EdgeInset + GetTear(p.y, 1), -p.x - Half + EdgeInset + GetTear(p.y, 2)),
                Mathf.Max(p.y - Half + EdgeInset + GetTear(p.x, 3), -p.y - Half + EdgeInset + GetTear(p.x, 4)));
            // The rolled corners are missing from the sheet
            sides = Mathf.Max(sides, GetCut(p, new Vector2(-1f, 1f), 27f));
            sides = Mathf.Max(sides, GetCut(p, new Vector2(1f, -1f), 34f));
            return Mathf.Max(sides, GetCut(p, new Vector2(-1f, -1f), 23f));
        }

        private static float GetCut(Vector2 p, Vector2 corner, float depth) =>
            (p.x * corner.x + p.y * corner.y - 2f * Half + EdgeInset * 2f) * 0.7071068f + depth;

        /// <summary>
        /// How much of a side is worn away at a place along it.
        /// </summary>
        private static float GetTear(float along, int side)
        {
            float waves = 3.2f * RepeatingNoise(along, side * 37f, 24f) + 2.0f * RepeatingNoise(along, side * 71f, 8f) - 2.2f;
            // Some short cracks
            float crack = Mathf.Max(0f, RepeatingNoise(along, side * 113f, 6f) - 0.86f) * 34f;
            return waves + crack;
        }

        private static Color PaintPlainPaper(Vector2 p) => PaintPaper(p, GetClouds(p));

        private static float GetClouds(Vector2 p) => RepeatingNoise(p.x, p.y, 32f) * 0.6f + RepeatingNoise(p.x + 11f, p.y + 5f, 12f) * 0.4f;

        private static Color PaintPaper(Vector2 p, float cloud)
        {
            float grain = RepeatingNoise(p.x, p.y * 3f, 3f) - 0.5f;
            return ShapePainter.Shade(Color.Lerp(Paper, PaperLight, Mathf.Clamp01(cloud * 1.2f - 0.1f)), grain * 0.07f);
        }

        private static Color PaintPaper(Vector2 p)
        {
            float cloud = GetClouds(p);
            Color color = PaintPaper(p, cloud);
            float edge = GetEdge(p);
            float wear = Mathf.Clamp01(1f - (edge - EdgeInset) / 13f);
            color = Color.Lerp(color, PaperDark, wear * (0.35f + 0.5f * cloud));
            // The page darkens a little towards the band
            return Color.Lerp(color, PaperDark, 0.22f * Mathf.Clamp01(1f - (edge - BandInner) / 22f) * (edge > BandInner ? 1f : 0f));
        }

        // --- Band ---

        /// <summary>
        /// Place along the band (from the middle of a side) and across it (-1 to 1).
        /// </summary>
        private static Vector2 GetBandPlace(Vector2 p)
        {
            bool isUpright = Mathf.Abs(p.x) > Mathf.Abs(p.y);
            float across = (GetEdge(p) - BandMiddle) / ((BandInner - BandOuter) * 0.5f);
            return new Vector2(isUpright ? p.y : p.x, across);
        }

        private static Color PaintBand(Vector2 p)
        {
            Vector2 place = GetBandPlace(p);
            const float field = Repeat / 2f;
            float along = Mathf.Repeat(place.x, field) - field * 0.5f;
            bool isKnot = Mathf.Repeat(Mathf.Floor(place.x / field), 2f) < 1f;
            float shape = isKnot ? GetKnot(along, place.y) : GetVine(along, place.y, field);

            float worn = RepeatingNoise(p.x, p.y, 8f);
            Color light = Color.Lerp(BandLight, new Color(0.52f, 0.30f, 0.16f), Mathf.Clamp01(RepeatingNoise(p.x + 40f, p.y, 24f) * 2.2f - 1.1f));
            Color color = Color.Lerp(light, BandDark, Mathf.Clamp01(shape / 0.9f + 0.5f));
            color = ShapePainter.Shade(color, 0.30f * (worn - 0.5f));
            return ShapePainter.Shade(color, -0.45f * Mathf.Clamp01((Mathf.Abs(place.y) - 0.72f) / 0.28f));
        }

        /// <summary>
        /// Two waves with curls that grow out of them.
        /// </summary>
        private static float GetVine(float along, float across, float field)
        {
            const float half = 9f;
            float y = across * half;
            float phase = along / field * 4f * Mathf.PI;
            float stem = Mathf.Abs(y - 4.2f * Mathf.Sin(phase)) * 0.80f - 0.95f;
            float quarter = field / 4f;
            float cell = Mathf.Repeat(along, quarter) - quarter * 0.5f;
            float side = Mathf.Repeat(Mathf.Floor(along / quarter), 2f) < 1f ? -1f : 1f;
            float curl = Mathf.Abs(ShapePainter.Circle(new Vector2(cell, y), 0f, side * 3.4f, 2.7f)) - 0.75f;
            float seed = ShapePainter.Circle(new Vector2(cell, y), 0f, side * 3.4f, 1.0f);
            return Mathf.Min(stem, Mathf.Min(curl, seed));
        }

        private static float GetKnot(float along, float across)
        {
            const float half = 9f;
            float y = across * half;
            float x = Mathf.Abs(along);
            float middle = Mathf.Abs((x + Mathf.Abs(y) - 6.4f) * 0.7071f) - 0.85f;
            float centre = (x + Mathf.Abs(y) - 2.4f) * 0.7071f;
            float chevrons = Mathf.Abs((Mathf.Repeat(x - Mathf.Abs(y) * 0.9f + 3f, 9f) - 4.5f) * 0.72f) - 0.8f;
            return x < 9f ? Mathf.Min(middle, centre) : x < 38f ? chevrons : 1f;
        }

        private static float GetBars(Vector2 p)
        {
            Vector2 place = GetBandPlace(p);
            const float field = Repeat / 2f;
            float bar = Mathf.Abs(Mathf.Repeat(place.x + field * 0.5f, field) - field * 0.5f) - 1.5f;
            return Mathf.Max(bar, Mathf.Abs(GetEdge(p) - BandMiddle) - (BandInner - BandOuter) * 0.5f);
        }

        private static void DrawCornerPiece(ShapePainter painter, float sideX, float sideY)
        {
            float x = sideX * (Half - BandMiddle);
            float y = sideY * (Half - BandMiddle);
            const float size = (BandInner - BandOuter) * 0.5f + 1.5f;
            Fill(painter, p => ShapePainter.Box(p, x, y, size, size), p => ShapePainter.Shade(PaintPaper(p), -0.22f));
            Fill(painter, p => Mathf.Abs(ShapePainter.Box(p, x, y, size, size)) - 1.3f, _ => Bronze, 1.3f);
            Fill(painter, p => Mathf.Abs(Mathf.Abs(p.x - x) + Mathf.Abs(p.y - y) - 6.4f) * 0.7071f - 1f, _ => BandDark);
            Fill(painter, p => (Mathf.Abs(p.x - x) + Mathf.Abs(p.y - y) - 2.6f) * 0.7071f, _ => new Color(0.42f, 0.20f, 0.10f));
        }

        // --- Rolled corners ---

        /// <param name="depth">How far the corner is rolled in.</param>
        private static void DrawRoll(ShapePainter painter, Vector2 corner, float depth, float radius)
        {
            Vector2 outwards = corner * 0.7071068f;
            var along = new Vector2(-outwards.y, outwards.x);
            Vector2 middle = corner * (Half - EdgeInset) - outwards * (depth + radius * 0.35f);
            float length = depth + 1.5f;

            float Roll(Vector2 p)
            {
                Vector2 place = p - middle;
                float across = Vector2.Dot(place, outwards);
                float side = Vector2.Dot(place, along);
                // Slightly thicker at one end, with rounded ends
                float thickness = radius * (1f + 0.16f * side / length);
                float end = Mathf.Abs(side) - length + 0.10f * across * across / radius;
                return Mathf.Max(Mathf.Abs(across) - thickness, end);
            }

            Fill(painter, p => Mathf.Max(Roll(p + outwards * 4f), GetSheet(p)), _ => new Color(0.10f, 0.04f, 0.01f, 0.62f), 0f, 11f);
            Fill(painter, Roll, p =>
            {
                Vector2 place = p - middle;
                float across = Vector2.Dot(place, outwards) / radius;
                float side = Vector2.Dot(place, along);
                // Light falls on the roll from above
                float light = Mathf.Cos((across - (outwards.y >= 0f ? 0.25f : -0.35f)) * 1.45f);
                Color color = Color.Lerp(PaperDark, PaperLight, Mathf.Clamp01(light * 1.15f - 0.10f));
                color = ShapePainter.Shade(color, 0.20f * (ShapePainter.Noise(side * 0.22f + 60f, across * 2.5f + 90f) - 0.5f));
                return color;
            });
            Fill(painter, p => Mathf.Abs(Roll(p) + 0.6f) - 0.6f, _ => new Color(Ink.r, Ink.g, Ink.b, 0.8f));
            // The open end shows the turns of the paper
            float endSide = corner.x * corner.y < 0f ? 1f : -1f;
            Vector2 mouth = middle + along * (endSide * (length - 1.5f));
            float Mouth(Vector2 p)
            {
                Vector2 place = p - mouth;
                return new Vector2(Vector2.Dot(place, along) * 2.1f, Vector2.Dot(place, outwards)).magnitude - radius * 0.96f;
            }
            Fill(painter, Mouth, _ => PaperDark, 1f);
            Fill(painter, p => Mathf.Abs(Mathf.Repeat(Mouth(p) + radius, 2.6f) - 1.3f) + (Mouth(p) > 0f ? 9f : 0f) - 0.45f, _ => Ink);
        }

        // --- Noise ---

        /// <summary>
        /// Smooth random pattern that starts over after the length of the repeated middle.
        /// </summary>
        private static float RepeatingNoise(float x, float y, float cell)
        {
            int cells = Mathf.Max(1, Mathf.RoundToInt(Repeat / cell));
            x = Mathf.Repeat(x, Repeat) / Repeat * cells;
            y = Mathf.Repeat(y, Repeat) / Repeat * cells;
            int cellX = Mathf.FloorToInt(x);
            int cellY = Mathf.FloorToInt(y);
            float u = Smooth(x - cellX);
            float v = Smooth(y - cellY);
            int nextX = (cellX + 1) % cells;
            int nextY = (cellY + 1) % cells;
            float seed = cells * 13f;
            return Mathf.Lerp(
                Mathf.Lerp(ShapePainter.Noise(cellX + seed, cellY), ShapePainter.Noise(nextX + seed, cellY), u),
                Mathf.Lerp(ShapePainter.Noise(cellX + seed, nextY), ShapePainter.Noise(nextX + seed, nextY), u), v);
        }

        private static float Smooth(float t) => t * t * (3f - 2f * t);
    }
}
