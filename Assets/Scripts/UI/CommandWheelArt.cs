using UnityEngine;

namespace HommClone.UI
{
    /// <summary>
    /// Pictures of the command wheels, drawn once and cached. A PNG with the same name in Resources/UI replaces any of them.
    /// </summary>
    internal static partial class CommandWheelArt
    {
        private const int RingSize = 512;
        private const int IconSize = 192;
        private const int LargeSize = 320;

        private static readonly Color Bronze = new Color(0.66f, 0.45f, 0.21f);
        private static readonly Color Gold = new Color(0.86f, 0.65f, 0.29f);
        private static readonly Color Steel = new Color(0.68f, 0.73f, 0.78f);
        private static readonly Color Shadow = new Color(0f, 0f, 0f, 0.55f);

        public static Sprite Ring => Get("Wheel_Ring", RingSize, DrawRing);
        public static Sprite Glow => Get("Wheel_Glow", IconSize, DrawGlow);
        public static Sprite Highlight => Get("Wheel_Highlight", IconSize, DrawHighlight);

        public static Sprite GetDisc(bool isLarge, bool isUsable)
        {
            return Get($"Wheel_Disc{(isLarge ? "Large" : "")}{(isUsable ? "" : "_Disabled")}", isLarge ? LargeSize : IconSize,
                painter => DrawDisc(painter, isLarge, isUsable));
        }

        public static Sprite GetIcon(CommandWheelIcon icon, bool isUsable)
        {
            int size = icon == CommandWheelIcon.Shield ? LargeSize : IconSize;
            string name = $"Wheel_Icon_{icon}";
            ShapePainter painter = null;
            Sprite usable = MedievalUITheme.GetOrCreateSprite(name, () => (painter = Draw(icon, size)).ToSprite());
            // Both are made at once, so that nothing has to be drawn in the middle of a fight
            Sprite disabled = MedievalUITheme.GetOrCreateSprite(name + "_Disabled", () => (painter ?? Draw(icon, size)).Dim().ToSprite());
            return isUsable ? usable : disabled;
        }

        private static ShapePainter Draw(CommandWheelIcon icon, int size)
        {
            var painter = new ShapePainter(size);
            DrawIcon(painter, icon);
            return painter;
        }

        private static Sprite Get(string name, int size, System.Action<ShapePainter> draw)
        {
            return MedievalUITheme.GetOrCreateSprite(name, () =>
            {
                var painter = new ShapePainter(size);
                draw(painter);
                return painter.ToSprite();
            });
        }

        // --- Frame ---

        /// <summary>
        /// Weathered blue-green metal, engraved with scrolls.
        /// </summary>
        internal static void DrawRing(ShapePainter painter)
        {
            const float outer = BattleCommandWheel.RingRadius / BattleCommandWheel.HalfSize;
            const float inner = outer * 0.60f;
            const float middle = (outer + inner) * 0.5f;
            const float halfWidth = (outer - inner) * 0.5f;

            painter.Fill(p => ShapePainter.Circle(p, 0f, -0.02f, outer), Shadow, 0f, 0.10f);
            painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, outer), PaintMetal, 0.035f);
            painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, 0f, 0f, outer - 0.045f)) - 0.006f, new Color(0.03f, 0.06f, 0.07f, 0.85f));
            painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, 0f, 0f, outer - 0.057f)) - 0.004f, new Color(0.55f, 0.68f, 0.66f, 0.45f));

            // Each engraved line has a lit lower edge
            var offset = new Vector2(-0.005f, 0.007f);
            painter.Fill(p => GetEngraving(p + offset, middle, halfWidth), new Color(0.60f, 0.73f, 0.70f, 0.42f));
            painter.Fill(p => GetEngraving(p, middle, halfWidth), new Color(0.03f, 0.07f, 0.08f, 0.80f));

            painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, inner), new Color(0.02f, 0.04f, 0.05f), 0f, 0.05f);
        }

        private static Color PaintMetal(Vector2 point)
        {
            float grain = 0.6f * ShapePainter.Noise(point.x * 9f + 40f, point.y * 9f + 40f) + 0.4f * ShapePainter.Noise(point.x * 34f + 90f, point.y * 34f + 90f);
            var metal = Color.Lerp(new Color(0.12f, 0.19f, 0.21f), new Color(0.29f, 0.39f, 0.39f), grain);
            float rust = Mathf.Clamp01((ShapePainter.Noise(point.x * 5f + 7f, point.y * 5f + 3f) - 0.62f) * 2.2f);
            metal = Color.Lerp(metal, new Color(0.30f, 0.23f, 0.15f), rust * 0.6f);
            return ShapePainter.Shade(metal, 0.16f * (point.y - point.x));
        }

        private static float GetEngraving(Vector2 point, float middle, float halfWidth)
        {
            const int scrolls = 18;
            float radius = Mathf.Sqrt(point.x * point.x + point.y * point.y);
            float turns = Mathf.Atan2(point.y, point.x) / (2f * Mathf.PI) * scrolls + scrolls;
            int index = Mathf.FloorToInt(turns);
            float cellWidth = 2f * Mathf.PI * middle / scrolls;
            var cell = new Vector2((turns - index - 0.5f) * cellWidth, (radius - middle) * (index % 2 == 0 ? 1f : -1f));

            float vine = Mathf.Abs(cell.y - 0.30f * halfWidth * Mathf.Cos(Mathf.PI * cell.x / cellWidth) + 0.12f * halfWidth) - 0.0065f;
            float curl = Mathf.Max(Mathf.Abs(ShapePainter.Circle(cell, 0.008f, -0.18f * halfWidth, 0.030f)) - 0.006f, -cell.x - 0.028f);
            float bud = ShapePainter.Circle(cell, -0.006f, -0.18f * halfWidth, 0.010f);
            return Mathf.Min(vine, Mathf.Min(curl, bud));
        }

        internal static void DrawDisc(ShapePainter painter, bool isLarge, bool isUsable)
        {
            float rim = isLarge ? 0.10f : 0.13f;
            float inner = 0.94f - rim;
            Color metal = isLarge ? new Color(0.60f, 0.42f, 0.20f) : new Color(0.42f, 0.32f, 0.20f);
            if (!isUsable) metal = new Color(0.20f, 0.19f, 0.18f);
            Color centre = isUsable ? new Color(0.07f, 0.42f, 0.50f) : new Color(0.12f, 0.125f, 0.13f);
            Color edge = isUsable ? new Color(0.015f, 0.12f, 0.17f) : new Color(0.03f, 0.03f, 0.035f);

            painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, 0.955f), new Color(0.02f, 0.02f, 0.02f, 0.9f), 0f, 0.07f);
            // A rounded rim: its outer edge faces the light on one side, its inner edge on the other
            painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, 0f, 0f, 0.94f - rim * 0.5f)) - rim * 0.5f,
                p => ShapePainter.Shade(metal, 0.18f * (ShapePainter.Noise(p.x * 14f + 50f, p.y * 14f + 50f) - 0.5f)), rim * 0.5f);
            painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, inner + 0.005f), p =>
            {
                float distance = Mathf.Clamp01(Mathf.Sqrt(p.x * p.x + (p.y + 0.10f) * (p.y + 0.10f)) / inner);
                Color color = Color.Lerp(centre, edge, distance * distance);
                return ShapePainter.Shade(color, 0.10f * (ShapePainter.Noise(p.x * 6f + 20f, p.y * 6f + 20f) - 0.5f));
            });
            painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, 0f, 0f, inner)) - 0.012f, new Color(0f, 0f, 0f, 0.75f), 0f, 0.045f);
        }

        private static void DrawGlow(ShapePainter painter)
        {
            painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, 0f, 0f, 0.80f)) - 0.02f, new Color(1f, 0.70f, 0.22f, 0.85f), 0f, 0.36f);
            painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, 0f, 0f, 0.80f)) - 0.028f, new Color(1f, 0.93f, 0.62f), 0f, 0.05f);
        }

        private static void DrawHighlight(ShapePainter painter)
        {
            painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, 0.92f), p => new Color(1f, 0.95f, 0.78f, 0.12f + 0.20f * Mathf.Clamp01(p.y)));
            painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, 0f, 0f, 0.88f)) - 0.035f, new Color(1f, 0.86f, 0.50f, 0.85f), 0f, 0.05f);
        }

        // --- Icons ---

        internal static void DrawIcon(ShapePainter painter, CommandWheelIcon icon)
        {
            switch (icon)
            {
                case CommandWheelIcon.Shield: DrawShield(painter); break;
                case CommandWheelIcon.Hourglass: DrawHourglass(painter); break;
                case CommandWheelIcon.Swords: DrawSwords(painter); break;
                case CommandWheelIcon.Gears: DrawGears(painter); break;
                case CommandWheelIcon.Flag: DrawFlag(painter); break;
                case CommandWheelIcon.Book: DrawBook(painter); break;
                case CommandWheelIcon.Ability: DrawAbility(painter); break;
                case CommandWheelIcon.Helmet: DrawHelmet(painter); break;
                case CommandWheelIcon.Map: DrawMap(painter); break;
                case CommandWheelIcon.Horse: DrawHorse(painter); break;
                case CommandWheelIcon.Castle: DrawCastle(painter); break;
                case CommandWheelIcon.Door: DrawDoor(painter); break;
                case CommandWheelIcon.ArrowLeft: DrawArrow(painter, true); break;
                case CommandWheelIcon.ArrowRight: DrawArrow(painter, false); break;
            }
        }

        private static float GetShield(Vector2 point, float inset)
        {
            Vector2 p = ShapePainter.Turn(point, -9f);
            const float halfWidth = 0.66f;
            const float curve = 1.12f;
            float y = Mathf.Min(p.y, 0.14f);
            float left = ShapePainter.Circle(new Vector2(p.x, y), curve - halfWidth, 0.14f, curve);
            float right = ShapePainter.Circle(new Vector2(p.x, y), halfWidth - curve, 0.14f, curve);
            float top = p.y - 0.70f - 0.20f * p.x * p.x;
            return Mathf.Max(top, Mathf.Max(left, right)) + inset;
        }

        private static void DrawShield(ShapePainter painter)
        {
            painter.Fill(p => GetShield(p + new Vector2(-0.04f, 0.06f), 0f), Shadow, 0f, 0.12f);
            painter.Fill(p => GetShield(p, 0f), Steel, 0.07f);
            painter.Fill(p => GetShield(p, 0.115f), new Color(0.20f, 0.12f, 0.06f));
            painter.Fill(p => GetShield(p, 0.135f), p =>
            {
                float share = Mathf.Clamp01(0.55f + 0.5f * (p.y - p.x));
                float grain = 0.12f * (ShapePainter.Noise(p.x * 16f + 30f, p.y * 16f + 30f) - 0.5f);
                return ShapePainter.Shade(Color.Lerp(new Color(0.42f, 0.23f, 0.09f), new Color(0.88f, 0.60f, 0.25f), share), grain);
            }, 0.10f);

            // Fleur-de-lis
            painter.Fill(p => GetFleur(p + new Vector2(-0.018f, 0.026f)), new Color(0.12f, 0.06f, 0.02f, 0.85f), 0f, 0.03f);
            painter.Fill(GetFleur, new Color(0.98f, 0.82f, 0.46f), 0.05f);
        }

        private static float GetFleur(Vector2 point)
        {
            Vector2 p = ShapePainter.Turn(point, -9f);
            p.x = Mathf.Abs(p.x);
            p.y -= 0.02f;
            float petal = Mathf.Max(ShapePainter.Circle(p, 0.25f, 0.16f, 0.36f), ShapePainter.Circle(p, -0.25f, 0.16f, 0.36f));
            float curl = Mathf.Max(Mathf.Abs(ShapePainter.Circle(p, 0.215f, 0.10f, 0.125f)) - 0.048f, -0.02f - p.y);
            float stem = Mathf.Max(Mathf.Max(ShapePainter.Circle(p, 0.25f, -0.22f, 0.31f), ShapePainter.Circle(p, -0.25f, -0.22f, 0.31f)), p.y);
            float foot = Mathf.Max(Mathf.Abs(ShapePainter.Circle(p, 0.17f, -0.16f, 0.105f)) - 0.032f, p.y + 0.14f);
            float band = ShapePainter.Box(p, 0f, -0.06f, 0.22f, 0.045f, 0.02f);
            return Mathf.Min(Mathf.Min(petal, curl), Mathf.Min(Mathf.Min(stem, foot), band));
        }

        private static void DrawHourglass(ShapePainter painter)
        {
            painter.Fill(p => ShapePainter.Box(p, 0.03f, -0.05f, 0.42f, 0.66f, 0.1f), Shadow, 0f, 0.20f);
            painter.Fill(p => Mathf.Min(ShapePainter.Box(p, -0.38f, 0f, 0.038f, 0.56f), ShapePainter.Box(p, 0.38f, 0f, 0.038f, 0.56f)), Bronze, 0.035f);
            painter.Fill(p => GetGlass(p, 0f), new Color(0.72f, 0.90f, 0.97f, 0.62f), 0.08f);
            painter.Fill(p => Mathf.Max(GetGlass(p, 0.055f), Mathf.Max(p.y - 0.26f, 0.02f - p.y)), new Color(0.16f, 0.58f, 0.95f), 0.05f);
            painter.Fill(p => Mathf.Max(GetGlass(p, 0.055f), p.y + 0.22f + 0.55f * Mathf.Abs(p.x)), new Color(0.12f, 0.48f, 0.90f), 0.05f);
            painter.Fill(p => ShapePainter.Box(p, 0f, -0.13f, 0.016f, 0.17f), new Color(0.35f, 0.75f, 1f));
            painter.Fill(p => ShapePainter.Box(p, -0.17f, 0.36f, 0.022f, 0.10f, 0.02f), new Color(1f, 1f, 1f, 0.75f), 0f, 0.03f);
            painter.Fill(p => Mathf.Min(ShapePainter.Box(p, 0f, 0.62f, 0.50f, 0.085f, 0.04f), ShapePainter.Box(p, 0f, -0.62f, 0.50f, 0.085f, 0.04f)), Gold, 0.06f);
        }

        private static float GetGlass(Vector2 point, float inset)
        {
            float height = Mathf.Abs(point.y);
            float share = 1f - Mathf.Clamp01(height / 0.50f);
            float halfWidth = 0.045f + 0.27f * Mathf.Sqrt(1f - share * share);
            return Mathf.Max((Mathf.Abs(point.x) - halfWidth) * 0.75f, height - 0.58f) + inset;
        }

        private static void DrawSwords(ShapePainter painter)
        {
            DrawSword(painter, 45f);
            DrawSword(painter, -45f);
        }

        private static void DrawSword(ShapePainter painter, float degrees)
        {
            Vector2 InFrame(Vector2 p) => ShapePainter.Turn(p, degrees) + new Vector2(0f, -0.02f);
            float Blade(Vector2 p)
            {
                p = InFrame(p);
                float side = Mathf.Abs(p.x);
                return Mathf.Max(Mathf.Max(side - 0.092f, (side * 1.8f + p.y - 0.80f) / 2.06f), -0.36f - p.y);
            }
            float Guard(Vector2 p) => ShapePainter.Box(InFrame(p), 0f, -0.38f, 0.24f, 0.052f, 0.04f);
            float Grip(Vector2 p) => ShapePainter.Box(InFrame(p), 0f, -0.54f, 0.048f, 0.14f);
            float Pommel(Vector2 p) => ShapePainter.Circle(InFrame(p), 0f, -0.71f, 0.082f);

            painter.Fill(p =>
            {
                p += new Vector2(-0.03f, 0.05f);
                return Mathf.Min(Blade(p), Mathf.Min(Guard(p), Pommel(p)));
            }, Shadow, 0f, 0.10f);
            painter.Fill(Grip, new Color(0.30f, 0.15f, 0.08f), 0.04f);
            painter.Fill(Blade, p => InFrame(p).x < 0f ? new Color(0.84f, 0.88f, 0.92f) : new Color(0.50f, 0.56f, 0.63f), 0.03f);
            painter.Fill(Guard, Gold, 0.05f);
            painter.Fill(Pommel, Gold, 0.07f);
        }

        private static void DrawGears(ShapePainter painter)
        {
            DrawGear(painter, 0.27f, 0.28f, 0.36f, 9, 0.35f, new Color(0.74f, 0.55f, 0.30f));
            DrawGear(painter, -0.17f, -0.16f, 0.50f, 11, 0f, new Color(0.88f, 0.68f, 0.36f));
        }

        private static void DrawGear(ShapePainter painter, float x, float y, float radius, int teeth, float phase, Color color)
        {
            float Gear(Vector2 p)
            {
                float dx = p.x - x;
                float dy = p.y - y;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                float tooth = Mathf.Clamp(Mathf.Cos(Mathf.Atan2(dy, dx) * teeth + phase) * 2.6f, -1f, 1f);
                return Mathf.Max((distance - radius * (0.88f + 0.12f * tooth)) * 0.8f, radius * 0.27f - distance);
            }

            painter.Fill(p => Gear(p + new Vector2(-0.03f, 0.05f)), Shadow, 0f, 0.09f);
            painter.Fill(Gear, color, 0.06f);
            painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, x, y, radius * 0.56f)) - radius * 0.05f, new Color(0.25f, 0.15f, 0.06f, 0.6f), 0f, 0.03f);
        }

        private static void DrawFlag(ShapePainter painter)
        {
            float Pole(Vector2 p) => ShapePainter.Box(ShapePainter.Turn(p, 8f), -0.44f, -0.02f, 0.036f, 0.72f, 0.03f);
            float Cloth(Vector2 p)
            {
                p = ShapePainter.Turn(p, 8f);
                float along = Mathf.Clamp01((p.x + 0.42f) / 1.02f);
                float wave = 0.085f * Mathf.Sin(along * 7.2f) * (0.35f + along);
                float halfHeight = 0.34f - 0.05f * along;
                float end = p.x - 0.58f - 0.05f * Mathf.Sin(p.y * 11f);
                return Mathf.Max((Mathf.Abs(p.y - 0.30f - wave) - halfHeight) * 0.85f, Mathf.Max(-0.42f - p.x, end * 0.85f));
            }

            painter.Fill(p => Mathf.Min(Cloth(p + new Vector2(-0.03f, 0.06f)), Pole(p + new Vector2(-0.03f, 0.05f))), Shadow, 0f, 0.10f);
            painter.Fill(Pole, new Color(0.55f, 0.38f, 0.20f), 0.035f);
            painter.Fill(p => ShapePainter.Circle(ShapePainter.Turn(p, 8f), -0.44f, 0.73f, 0.07f), Gold, 0.06f);
            painter.Fill(Cloth, p =>
            {
                float along = Mathf.Clamp01((ShapePainter.Turn(p, 8f).x + 0.42f) / 1.02f);
                return ShapePainter.Shade(new Color(0.91f, 0.92f, 0.93f), -0.20f + 0.20f * Mathf.Cos(along * 7.2f + 0.5f));
            }, 0.04f);
        }

        private static void DrawBook(ShapePainter painter)
        {
            Vector2 InFrame(Vector2 p) => ShapePainter.Turn(p, -10f);
            float Cover(Vector2 p) => ShapePainter.Box(InFrame(p), -0.03f, 0.05f, 0.50f, 0.60f, 0.05f);
            float Back(Vector2 p) => ShapePainter.Box(InFrame(p), 0.06f, -0.06f, 0.50f, 0.60f, 0.05f);
            float Pages(Vector2 p) => ShapePainter.Box(InFrame(p), 0.04f, -0.02f, 0.47f, 0.58f);

            painter.Fill(p => Back(p + new Vector2(-0.03f, 0.05f)), Shadow, 0f, 0.12f);
            painter.Fill(Back, new Color(0.30f, 0.09f, 0.07f), 0.05f);
            painter.Fill(Pages, p =>
            {
                Vector2 inFrame = InFrame(p);
                float stripe = Mathf.Sin((inFrame.x - inFrame.y) * 95f) * 0.06f;
                return ShapePainter.Shade(new Color(0.88f, 0.80f, 0.62f), stripe - 0.06f);
            }, 0.02f);
            painter.Fill(Cover, p => ShapePainter.Shade(new Color(0.55f, 0.15f, 0.11f), 0.22f * (ShapePainter.Noise(p.x * 11f + 60f, p.y * 11f + 60f) - 0.5f)), 0.06f);
            painter.Fill(p => ShapePainter.Box(InFrame(p), -0.43f, 0.05f, 0.035f, 0.58f), new Color(0f, 0f, 0f, 0.35f), 0f, 0.03f);
            painter.Fill(p =>
            {
                // Corner fittings and an inner border
                Vector2 inFrame = InFrame(p);
                float x = Mathf.Abs(inFrame.x - 0.03f);
                float y = Mathf.Abs(inFrame.y - 0.05f);
                return Mathf.Max((0.86f - x - y) * 0.7f, Mathf.Max(x - 0.41f, y - 0.57f));
            }, Gold, 0.035f);
            painter.Fill(p => Mathf.Abs(ShapePainter.Circle(InFrame(p), 0.03f, 0.05f, 0.215f)) - 0.032f, Gold, 0.03f);
            painter.Fill(p => ShapePainter.Polygon(InFrame(p) - new Vector2(0.03f, 0.05f), SmallStar), new Color(0.45f, 0.90f, 1f), 0.05f);
        }

        private static readonly Vector2[] SmallStar = CreateStar(4, 0.185f, 0.065f);
        private static readonly Vector2[] Burst = CreateStar(12, 0.74f, 0.44f);
        private static readonly Vector2[] Bolt =
        {
            new Vector2(0.16f, 0.72f), new Vector2(-0.32f, -0.06f), new Vector2(-0.05f, -0.06f),
            new Vector2(-0.20f, -0.72f), new Vector2(0.34f, 0.16f), new Vector2(0.06f, 0.16f)
        };

        private static Vector2[] CreateStar(int points, float outerRadius, float innerRadius)
        {
            var corners = new Vector2[points * 2];
            for (int i = 0; i < corners.Length; i++)
            {
                float angle = Mathf.PI * (0.5f + (float)i / points);
                float radius = i % 2 == 0 ? outerRadius : innerRadius;
                corners[i] = new Vector2(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius);
            }
            return corners;
        }

        private static void DrawAbility(ShapePainter painter)
        {
            painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, 0.42f), new Color(1f, 0.62f, 0.18f, 0.75f), 0f, 0.60f);
            painter.Fill(p => ShapePainter.Polygon(p, Burst), p =>
                Color.Lerp(new Color(1f, 0.72f, 0.26f), new Color(0.62f, 0.24f, 0.08f), Mathf.Clamp01(Mathf.Sqrt(p.x * p.x + p.y * p.y) * 1.25f)), 0.05f);
            painter.Fill(p => ShapePainter.Polygon(p, Bolt) - 0.045f, new Color(0.20f, 0.08f, 0.03f, 0.92f), 0f, 0.03f);
            painter.Fill(p => ShapePainter.Polygon(p, Bolt), new Color(1f, 0.95f, 0.72f), 0.05f);
        }
    }
}
