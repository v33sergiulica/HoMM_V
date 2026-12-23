using UnityEngine;
using HommClone.Spells;

namespace HommClone.UI
{
    /// <summary>
    /// Painted spellbook emblems of the damaging spells that have no icon.
    /// </summary>
    internal static class SpellEmblemArt
    {
        private const int Size = 128;

        private static readonly Vector2[] Arrow =
        {
            new Vector2(0f, 0.68f), new Vector2(-0.24f, 0.26f), new Vector2(-0.075f, 0.32f), new Vector2(-0.075f, -0.44f), new Vector2(-0.20f, -0.66f),
            new Vector2(0f, -0.54f), new Vector2(0.20f, -0.66f), new Vector2(0.075f, -0.44f), new Vector2(0.075f, 0.32f), new Vector2(0.24f, 0.26f)
        };
        private static readonly Vector2[] Spike = { new Vector2(0f, 1f), new Vector2(-0.24f, 0f), new Vector2(0.24f, 0f) };
        private static readonly Vector2[] Flame =
        {
            new Vector2(0.02f, 1f), new Vector2(-0.30f, 0.46f), new Vector2(-0.24f, 0.10f), new Vector2(0f, 0f),
            new Vector2(0.24f, 0.10f), new Vector2(0.30f, 0.40f), new Vector2(0.14f, 0.62f)
        };
        private static readonly Vector2[] Bolt =
        {
            new Vector2(0.18f, 0.74f), new Vector2(-0.32f, -0.08f), new Vector2(-0.04f, -0.08f),
            new Vector2(-0.20f, -0.74f), new Vector2(0.34f, 0.14f), new Vector2(0.06f, 0.14f)
        };
        private static readonly Vector2[] Shard = { new Vector2(0f, 0.30f), new Vector2(-0.10f, 0f), new Vector2(0f, -0.20f), new Vector2(0.10f, 0f) };

        public static Sprite Get(SpellId id) => MedievalUITheme.GetOrCreateSprite($"SpellEmblem_{id}", () => Draw(id).ToSprite());

        internal static ShapePainter Draw(SpellId id)
        {
            Color light = SpellBurstVfx.GetColor(GetElement(id));
            Color bright = Color.Lerp(light, Color.white, 0.55f);
            var painter = new ShapePainter(Size);
            painter.Fill(p => -1f, p => Color.Lerp(light * 0.42f, light * 0.10f, p.magnitude * 0.85f).WithAlpha(1f));
            painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, 0f, 0f, 0.84f)) - 0.014f, light.WithAlpha(0.5f));
            painter.Fill(p => 0.955f - Mathf.Max(Mathf.Abs(p.x), Mathf.Abs(p.y)), light.WithAlpha(0.7f));

            switch (id)
            {
                case SpellId.EldritchArrow:
                    painter.Fill(p => ShapePainter.Polygon(ShapePainter.Turn(p, 45f), Arrow) - 0.06f, light.WithAlpha(0.5f), 0f, 0.25f);
                    painter.Fill(p => ShapePainter.Polygon(ShapePainter.Turn(p, 45f), Arrow), bright, 0.06f);
                    break;

                case SpellId.StoneSpikes:
                    for (int i = 0; i < 5; i++)
                    {
                        float x = (i - 2) * 0.29f;
                        float height = i == 2 ? 1.15f : i % 2 == 1 ? 0.85f : 0.55f;
                        painter.Fill(p => ShapePainter.Polygon(new Vector2(p.x - x, (p.y + 0.55f) / height), Spike) * 0.7f,
                            Color.Lerp(light, Color.grey, 0.35f), 0.09f);
                    }
                    painter.Fill(p => ShapePainter.Box(p, 0f, -0.60f, 0.72f, 0.07f, 0.05f), light * 0.55f + Color.black, 0.05f);
                    break;

                case SpellId.LightningBolt:
                    DrawBolt(painter, 0f, 0f, 1f, light, bright);
                    break;

                case SpellId.CircleOfWinter:
                    for (int i = 0; i < 8; i++)
                    {
                        float angle = i * 45f;
                        painter.Fill(p => ShapePainter.Polygon(ShapePainter.Turn(p, angle) - new Vector2(0f, 0.48f), Shard), bright, 0.06f);
                    }
                    painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, 0f, 0f, 0.22f)) - 0.025f, light);
                    break;

                case SpellId.Firewall:
                    for (int i = 0; i < 3; i++) DrawFlame(painter, (i - 1) * 0.46f, -0.52f, i == 1 ? 1.15f : 0.9f);
                    painter.Fill(p => ShapePainter.Box(p, 0f, -0.58f, 0.74f, 0.06f, 0.04f), new Color(0.35f, 0.10f, 0.04f), 0.04f);
                    break;

                case SpellId.ChainLightning:
                    DrawBolt(painter, -0.40f, 0.10f, 0.85f, light, bright);
                    DrawBolt(painter, 0.10f, -0.02f, 0.62f, light, bright);
                    DrawBolt(painter, 0.48f, -0.12f, 0.44f, light, bright);
                    break;

                case SpellId.MeteorShower:
                    DrawMeteor(painter, 0.20f, 0.28f, 0.20f);
                    DrawMeteor(painter, -0.36f, 0.02f, 0.16f);
                    DrawMeteor(painter, 0.24f, -0.44f, 0.14f);
                    break;

                case SpellId.Implosion:
                    for (int i = 0; i < 8; i++)
                    {
                        float angle = i * 45f + 22.5f;
                        painter.Fill(p => ShapePainter.Polygon((ShapePainter.Turn(p, angle) - new Vector2(0f, 0.78f)) * new Vector2(2f, -1.9f), Spike) * 0.5f, light, 0.04f);
                    }
                    painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, 0.20f), p => Color.Lerp(Color.white, light, p.magnitude * 5f), 0.05f);
                    break;

                case SpellId.Armageddon:
                    for (int i = 0; i < 4; i++) DrawFlame(painter, (i - 1.5f) * 0.36f, -0.64f, 0.62f);
                    DrawMeteor(painter, -0.06f, 0.14f, 0.27f);
                    break;

                case SpellId.DeepFreeze:
                    for (int i = 0; i < 6; i++)
                    {
                        float angle = i * 60f;
                        painter.Fill(p =>
                        {
                            Vector2 arm = ShapePainter.Turn(p, angle);
                            float stem = ShapePainter.Box(arm, 0f, 0.34f, 0.045f, 0.34f);
                            float twig = Mathf.Max(Mathf.Abs(arm.y - Mathf.Abs(arm.x) - 0.36f) * 0.7f - 0.04f, Mathf.Abs(arm.x) - 0.20f);
                            return Mathf.Min(stem, twig);
                        }, bright, 0.03f);
                    }
                    break;
            }
            return painter;
        }

        private static SpellElement GetElement(SpellId id) => Creatures.CombatRules.GetDamageSpell(id).element;

        private static Color WithAlpha(this Color color, float alpha) => new Color(color.r, color.g, color.b, alpha);

        private static void DrawBolt(ShapePainter painter, float x, float y, float size, Color light, Color bright)
        {
            float Shape(Vector2 p) => ShapePainter.Polygon((p - new Vector2(x, y)) / size, Bolt) * size;
            painter.Fill(p => Shape(p) - 0.05f, light.WithAlpha(0.45f), 0f, 0.2f);
            painter.Fill(Shape, bright, 0.05f);
        }

        private static void DrawFlame(ShapePainter painter, float x, float y, float size)
        {
            painter.Fill(p => ShapePainter.Polygon((p - new Vector2(x, y)) / size, Flame) * size - 0.03f, new Color(0.90f, 0.24f, 0.05f), 0.08f);
            painter.Fill(p => ShapePainter.Polygon((p - new Vector2(x, y + 0.02f)) / (size * 0.6f), Flame) * size * 0.6f - 0.02f, new Color(1f, 0.80f, 0.28f), 0f, 0.05f);
        }

        /// <summary>
        /// A rock that falls from the top right with a burning tail.
        /// </summary>
        private static void DrawMeteor(ShapePainter painter, float x, float y, float radius)
        {
            painter.Fill(p =>
            {
                Vector2 tail = ShapePainter.Turn(p - new Vector2(x, y), 45f);
                return Mathf.Max(Mathf.Abs(tail.x) - radius * Mathf.Clamp01(1f - tail.y / (radius * 3.6f)), -tail.y);
            }, p => Color.Lerp(new Color(1f, 0.75f, 0.25f), new Color(0.85f, 0.18f, 0.04f), (p - new Vector2(x, y)).magnitude / (radius * 3f)), 0f, 0.05f);
            painter.Fill(p => ShapePainter.Circle(p, x, y, radius),
                p => ShapePainter.Shade(new Color(0.50f, 0.36f, 0.26f), 0.7f * (ShapePainter.Noise(p.x * 9f + 50f, p.y * 9f + 50f) - 0.5f)), radius * 0.6f);
        }
    }
}
