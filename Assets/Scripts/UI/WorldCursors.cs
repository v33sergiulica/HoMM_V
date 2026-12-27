using System.Collections.Generic;
using UnityEngine;

namespace HommClone.UI
{
    public enum WorldCursor { Default, Walk, Attack, PickUp, Enter, Blocked }

    /// <summary>
    /// The pointers of the adventure map: each one tells what a click would do.
    /// </summary>
    internal static class WorldCursors
    {
        private const int Size = 32;

        private static readonly Color Gold = new Color(0.98f, 0.80f, 0.32f);
        private static readonly Color Steel = new Color(0.88f, 0.92f, 0.98f);
        private static readonly Color Outline = new Color(0.05f, 0.03f, 0.02f, 0.95f);

        private static readonly Dictionary<WorldCursor, Texture2D> Textures = new Dictionary<WorldCursor, Texture2D>();
        private static WorldCursor _shown = WorldCursor.Default;

        public static WorldCursor Shown => _shown;

        public static void Show(WorldCursor cursor)
        {
            if (_shown == cursor) return;
            _shown = cursor;
            if (cursor == WorldCursor.Default) Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
            else Cursor.SetCursor(GetTexture(cursor), GetHotspot(cursor), CursorMode.Auto);
        }

        /// <summary>
        /// The pixel that points, counted from the top left.
        /// </summary>
        private static Vector2 GetHotspot(WorldCursor cursor) => cursor switch
        {
            WorldCursor.Attack => new Vector2(3f, 3f),
            WorldCursor.PickUp => new Vector2(12f, 3f),
            _ => new Vector2(16f, 16f)
        };

        public static Texture2D GetTexture(WorldCursor cursor)
        {
            if (Textures.TryGetValue(cursor, out Texture2D texture) && texture != null) return texture;
            var painter = new ShapePainter(Size);
            switch (cursor)
            {
                case WorldCursor.Walk: DrawBoot(painter); break;
                case WorldCursor.Attack: DrawSword(painter); break;
                case WorldCursor.PickUp: DrawHand(painter); break;
                case WorldCursor.Enter: DrawGate(painter); break;
                default: DrawBlocked(painter); break;
            }
            return Textures[cursor] = painter.ToCursor();
        }

        /// <summary>
        /// Every pointer has a dark rim, so it stays visible on any ground.
        /// </summary>
        private static void Fill(ShapePainter painter, ShapePainter.Shape shape, Color color, float bevel = 0.12f) =>
            painter.Fill(shape, color, bevel);

        private static void Rim(ShapePainter painter, ShapePainter.Shape shape) => painter.Fill(p => shape(p) - 0.085f, Outline);

        private static void DrawSword(ShapePainter painter)
        {
            // Upright in its own frame, turned so that the tip is at the top left
            Vector2 Own(Vector2 p) => ShapePainter.Turn(p, 45f);
            float Blade(Vector2 q) => Mathf.Max(Mathf.Abs(q.x) - 0.125f, Mathf.Max(-0.35f - q.y, (q.y - 1.12f + Mathf.Abs(q.x) * 1.6f) * 0.6f));
            float Hilt(Vector2 q) => Mathf.Min(ShapePainter.Box(q, 0f, -0.42f, 0.42f, 0.085f, 0.06f), ShapePainter.Circle(q, 0f, -1.02f, 0.13f));
            float Grip(Vector2 q) => ShapePainter.Box(q, 0f, -0.72f, 0.075f, 0.24f);
            Rim(painter, p => Mathf.Min(Blade(Own(p)), Mathf.Min(Hilt(Own(p)), Grip(Own(p)))));
            Fill(painter, p => Blade(Own(p)), Steel);
            Fill(painter, p => Mathf.Max(Blade(Own(p)), Own(p).x), new Color(0.62f, 0.68f, 0.78f), 0f);
            Fill(painter, p => Grip(Own(p)), new Color(0.55f, 0.14f, 0.10f));
            Fill(painter, p => Hilt(Own(p)), Gold);
        }

        private static readonly Vector2[] Boot =
        {
            new Vector2(-0.42f, 0.78f), new Vector2(0.16f, 0.78f), new Vector2(0.12f, 0.02f), new Vector2(0.46f, -0.18f),
            new Vector2(0.78f, -0.34f), new Vector2(0.80f, -0.60f), new Vector2(-0.52f, -0.60f), new Vector2(-0.40f, 0.05f)
        };

        private static void DrawBoot(ShapePainter painter)
        {
            float Shape(Vector2 p) => ShapePainter.Polygon(p, Boot) - 0.05f;
            float Sole(Vector2 p) => ShapePainter.Box(p, 0.14f, -0.70f, 0.70f, 0.085f, 0.05f);
            Rim(painter, p => Mathf.Min(Shape(p), Sole(p)));
            Fill(painter, Shape, new Color(0.74f, 0.45f, 0.20f), 0.22f);
            Fill(painter, Sole, new Color(0.36f, 0.19f, 0.09f));
            Fill(painter, p => ShapePainter.Box(p, -0.13f, 0.70f, 0.36f, 0.12f, 0.06f), Gold);
            Fill(painter, p => Mathf.Max(ShapePainter.Box(p, -0.12f, 0.02f, 0.32f, 0.06f), Shape(p)), Gold, 0.05f);
        }

        private static void DrawHand(ShapePainter painter)
        {
            float Finger(Vector2 p, float x, float top, float turn) => ShapePainter.Box(ShapePainter.Turn(p - new Vector2(x, -0.1f), turn), 0f, (top + 0.1f) * 0.5f, 0.105f, (top + 0.1f) * 0.5f, 0.10f);
            float Hand(Vector2 p)
            {
                float palm = ShapePainter.Box(p, 0f, -0.32f, 0.42f, 0.36f, 0.20f);
                float fingers = Mathf.Min(Mathf.Min(Finger(p, -0.30f, 0.62f, 8f), Finger(p, -0.08f, 0.84f, 2f)), Mathf.Min(Finger(p, 0.14f, 0.78f, -4f), Finger(p, 0.33f, 0.56f, -12f)));
                float thumb = ShapePainter.Box(ShapePainter.Turn(p - new Vector2(-0.34f, -0.42f), 52f), 0f, 0.26f, 0.115f, 0.30f, 0.11f);
                return Mathf.Min(palm, Mathf.Min(fingers, thumb));
            }
            float Cuff(Vector2 p) => ShapePainter.Box(p, 0f, -0.78f, 0.40f, 0.14f, 0.05f);
            Rim(painter, p => Mathf.Min(Hand(p), Cuff(p)));
            Fill(painter, Hand, new Color(0.96f, 0.78f, 0.60f), 0.09f);
            Fill(painter, Cuff, new Color(0.22f, 0.42f, 0.85f));
        }

        private static void DrawGate(ShapePainter painter)
        {
            float Arch(Vector2 p, float size) => Mathf.Min(ShapePainter.Box(p, 0f, -0.36f, size, 0.46f), ShapePainter.Circle(p, 0f, 0.08f, size));
            Rim(painter, p => Arch(p, 0.70f));
            Fill(painter, p => Arch(p, 0.70f), new Color(0.78f, 0.74f, 0.66f), 0.16f);
            Fill(painter, p => Arch(p, 0.46f), new Color(0.12f, 0.07f, 0.04f), 0f);
            Fill(painter, p => Mathf.Max(Arch(p, 0.40f), -p.x + 0.03f), new Color(0.62f, 0.36f, 0.16f), 0.06f);
            Fill(painter, p => Mathf.Max(Arch(p, 0.40f), p.x + 0.03f), new Color(0.62f, 0.36f, 0.16f), 0.06f);
            Fill(painter, p => ShapePainter.Circle(p, 0.13f, -0.24f, 0.07f), Gold, 0f);
            Fill(painter, p => ShapePainter.Circle(p, -0.13f, -0.24f, 0.07f), Gold, 0f);
        }

        private static void DrawBlocked(ShapePainter painter)
        {
            float Sign(Vector2 p) => Mathf.Min(Mathf.Abs(ShapePainter.Circle(p, 0f, 0f, 0.62f)) - 0.13f, Mathf.Max(ShapePainter.Box(ShapePainter.Turn(p, -45f), 0f, 0f, 0.6f, 0.12f), ShapePainter.Circle(p, 0f, 0f, 0.62f)));
            Rim(painter, Sign);
            Fill(painter, Sign, new Color(0.93f, 0.16f, 0.12f), 0.10f);
        }
    }
}
