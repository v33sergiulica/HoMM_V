using UnityEngine;
using HommClone.Creatures;
using HommClone.Spells;

namespace HommClone.UI
{
    /// <summary>
    /// Painted spellbook emblems of the spells that have no icon.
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
        private static readonly Vector2[] Blade =
        {
            new Vector2(0f, 0.74f), new Vector2(-0.10f, 0.56f), new Vector2(-0.10f, -0.22f), new Vector2(0.10f, -0.22f), new Vector2(0.10f, 0.56f)
        };
        private static readonly Vector2[] Shield =
        {
            new Vector2(-0.50f, 0.52f), new Vector2(-0.46f, -0.08f), new Vector2(-0.26f, -0.46f), new Vector2(0f, -0.66f),
            new Vector2(0.26f, -0.46f), new Vector2(0.46f, -0.08f), new Vector2(0.50f, 0.52f), new Vector2(0f, 0.62f)
        };
        private static readonly Vector2[] Drop =
        {
            new Vector2(0f, 0.66f), new Vector2(-0.20f, 0.20f), new Vector2(-0.34f, -0.14f), new Vector2(-0.30f, -0.42f), new Vector2(0f, -0.60f),
            new Vector2(0.30f, -0.42f), new Vector2(0.34f, -0.14f), new Vector2(0.20f, 0.20f)
        };
        private static readonly Vector2[] Crystal =
        {
            new Vector2(0f, 0.74f), new Vector2(-0.30f, 0.30f), new Vector2(-0.24f, -0.44f), new Vector2(0f, -0.62f), new Vector2(0.24f, -0.44f), new Vector2(0.30f, 0.30f)
        };
        private static readonly Vector2[] Wing =
        {
            new Vector2(0.06f, -0.10f), new Vector2(0.34f, 0.44f), new Vector2(0.76f, 0.56f), new Vector2(0.66f, 0.22f), new Vector2(0.52f, 0.12f),
            new Vector2(0.46f, -0.10f), new Vector2(0.30f, -0.12f), new Vector2(0.10f, -0.32f)
        };
        private static readonly Vector2[] Shard = { new Vector2(0f, 0.30f), new Vector2(-0.10f, 0f), new Vector2(0f, -0.20f), new Vector2(0.10f, 0f) };

        public static Sprite Get(SpellId id) => MedievalUITheme.GetOrCreateSprite($"SpellEmblem_{id}", () => Draw(id).ToSprite());

        internal static ShapePainter Draw(SpellId id)
        {
            Color light = GetColor(id);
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

                case SpellId.DivineStrength: // A sword in a halo
                    painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, 0f, 0.10f, 0.48f)) - 0.03f, light.WithAlpha(0.8f), 0.02f);
                    DrawSword(painter, 0f, 1f, bright);
                    break;

                case SpellId.RighteousMight: // Crossed swords
                    DrawSword(painter, 38f, 0.98f, bright);
                    DrawSword(painter, -38f, 0.98f, bright);
                    break;

                case SpellId.Endurance:
                    DrawShield(painter, 0f, 0f, 1f, light, bright);
                    DrawCross(painter, 0f, 0.02f, 0.30f, bright);
                    break;

                case SpellId.DeflectMissile: // An arrow stopped by a shield
                    DrawShield(painter, -0.16f, -0.08f, 0.92f, light, bright);
                    painter.Fill(p => ShapePainter.Polygon(ShapePainter.Turn(p - new Vector2(0.28f, 0.28f), -135f) / 0.72f, Arrow) * 0.72f, new Color(0.80f, 0.30f, 0.20f), 0.05f);
                    break;

                case SpellId.Cleansing: // A drop of clear water
                    painter.Fill(p => ShapePainter.Polygon(p, Drop) - 0.03f, new Color(0.45f, 0.80f, 1f), 0.16f);
                    painter.Fill(p => ShapePainter.Circle(p, -0.12f, -0.20f, 0.07f), new Color(1f, 1f, 1f, 0.85f), 0f, 0.06f);
                    DrawSparkle(painter, 0.48f, 0.40f, 0.26f, bright);
                    DrawSparkle(painter, -0.50f, 0.14f, 0.18f, bright);
                    break;

                case SpellId.Regeneration:
                    painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, 0f, 0f, 0.58f)) - 0.05f, light, 0.05f);
                    DrawCross(painter, 0f, 0f, 0.36f, new Color(0.42f, 0.90f, 0.42f));
                    break;

                case SpellId.MagicalImmunity: // A star that nothing reaches
                    for (int i = 0; i < 3; i++)
                    {
                        float radius = 0.38f + i * 0.17f;
                        painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, 0f, 0f, radius)) - 0.018f, light.WithAlpha(0.9f - i * 0.25f));
                    }
                    DrawSparkle(painter, 0f, 0f, 0.36f, bright);
                    break;

                case SpellId.Teleportation: // From one ring of light to another
                    DrawRing(painter, -0.36f, -0.42f, light);
                    DrawRing(painter, 0.36f, 0.26f, light);
                    painter.Fill(p => ShapePainter.Polygon(ShapePainter.Turn(p, 45f) / 0.55f, Arrow) * 0.55f, bright, 0.05f);
                    break;

                case SpellId.DivineVengeance:
                    DrawBolt(painter, 0f, 0.14f, 0.80f, light, bright);
                    painter.Fill(p => Mathf.Abs(ShapePainter.Box(p, 0f, -0.56f, 0.40f, 0.05f)) - 0.02f, light);
                    DrawSparkle(painter, -0.44f, 0.34f, 0.22f, bright);
                    DrawSparkle(painter, 0.46f, 0.02f, 0.22f, bright);
                    break;

                case SpellId.WordOfLight: // A rising sun
                    for (int i = 0; i < 12; i++)
                    {
                        float angle = i * 30f;
                        float length = i % 2 == 0 ? 0.42f : 0.28f;
                        painter.Fill(p => ShapePainter.Polygon((ShapePainter.Turn(p, angle) - new Vector2(0f, 0.32f)) / length, Spike) * length, light, 0.03f);
                    }
                    painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, 0.27f), p => Color.Lerp(Color.white, light, p.magnitude * 3.4f), 0.05f);
                    break;

                case SpellId.Resurrection: // An ankh
                    painter.Fill(p => ShapePainter.Circle(p, 0f, 0.10f, 0.72f), light.WithAlpha(0.18f), 0f, 0.35f);
                    painter.Fill(p =>
                    {
                        float loop = Mathf.Abs(ShapePainter.Circle(new Vector2(p.x * 1.25f, p.y), 0f, 0.36f, 0.24f)) - 0.075f;
                        float bars = Mathf.Min(ShapePainter.Box(p, 0f, -0.28f, 0.085f, 0.38f, 0.02f), ShapePainter.Box(p, 0f, 0.02f, 0.38f, 0.08f, 0.02f));
                        return Mathf.Min(loop, bars);
                    }, bright, 0.05f);
                    break;

                case SpellId.CurseOfTheNetherworld: // A skull in a ring of fire
                    for (int i = 0; i < 8; i++)
                    {
                        float angle = i * 45f;
                        painter.Fill(p => ShapePainter.Polygon((ShapePainter.Turn(p, angle) - new Vector2(0f, 0.44f)) / 0.38f, Flame) * 0.38f, light, 0.05f);
                    }
                    DrawSkull(painter, 0f, 0f, 0.62f, bright);
                    break;

                case SpellId.Weakness: // A sword too heavy to lift
                    DrawSword(painter, 180f, 0.95f, bright);
                    DrawChevron(painter, -0.48f, 0.10f, light);
                    DrawChevron(painter, 0.48f, 0.10f, light);
                    break;

                case SpellId.Suffering: // A broken sword
                    painter.Fill(p => Mathf.Max(ShapePainter.Polygon(p - new Vector2(0.10f, -0.04f), Blade), p.y - 0.10f + 0.5f * p.x), bright, 0.06f);
                    painter.Fill(p => ShapePainter.Box(p, 0.10f, -0.50f, 0.045f, 0.18f, 0.02f), new Color(0.45f, 0.26f, 0.12f), 0.04f);
                    painter.Fill(p => ShapePainter.Box(p, 0.10f, -0.30f, 0.24f, 0.045f, 0.03f), new Color(0.88f, 0.66f, 0.24f), 0.04f);
                    painter.Fill(p =>
                    {
                        Vector2 tip = ShapePainter.Turn(p - new Vector2(-0.16f, 0.34f), -38f) + new Vector2(0f, 0.44f);
                        return Mathf.Max(ShapePainter.Polygon(tip, Blade), 0.12f - tip.y);
                    }, bright, 0.06f);
                    break;

                case SpellId.Sorrow: // Tears
                    painter.Fill(p => ShapePainter.Polygon((p - new Vector2(-0.22f, 0.10f)) / 0.72f, Drop) * 0.72f - 0.02f, light, 0.12f);
                    painter.Fill(p => ShapePainter.Polygon((p - new Vector2(0.28f, -0.20f)) / 0.52f, Drop) * 0.52f - 0.02f, bright, 0.10f);
                    break;

                case SpellId.Vulnerability: // A cracked shield
                    DrawShield(painter, 0f, 0f, 1f, light, bright);
                    painter.Fill(p => ShapePainter.Polygon(p * new Vector2(1.7f, 1.15f), Bolt) * 0.7f, new Color(0.06f, 0.02f, 0.10f));
                    break;

                case SpellId.Decay: // Rotting drops
                    var rot = new Color(0.56f, 0.72f, 0.26f);
                    DrawSkull(painter, 0f, 0.20f, 0.60f, rot);
                    for (int i = 0; i < 3; i++)
                    {
                        float x = (i - 1) * 0.30f;
                        float y = i == 1 ? -0.56f : -0.44f;
                        painter.Fill(p => ShapePainter.Polygon((p - new Vector2(x, y)) / 0.26f, Drop) * 0.26f, rot, 0.05f);
                    }
                    break;

                case SpellId.Confusion: // A spiral
                    painter.Fill(p =>
                    {
                        const float step = 0.22f;
                        float turn = Mathf.Atan2(p.y, p.x) / (2f * Mathf.PI) * step;
                        float ring = Mathf.Repeat(p.magnitude - turn + step * 0.5f, step) - step * 0.5f;
                        return Mathf.Max(Mathf.Abs(ring) - 0.045f, p.magnitude - 0.66f);
                    }, bright, 0.04f);
                    break;

                case SpellId.Frenzy: // Claw marks
                    for (int i = 0; i < 3; i++)
                    {
                        float x = (i - 1) * 0.32f;
                        painter.Fill(p =>
                        {
                            Vector2 mark = ShapePainter.Turn(p, -24f) - new Vector2(x, 0f);
                            return Mathf.Abs(mark.x + 0.10f * mark.y * mark.y) - 0.10f * (1f - Mathf.Abs(mark.y) / 0.66f);
                        }, new Color(0.92f, 0.16f, 0.14f), 0.06f);
                    }
                    break;

                case SpellId.Blindness: // An eye crossed out
                    painter.Fill(Eye, bright, 0.05f);
                    painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, 0.21f), light * 0.6f + Color.black, 0.06f);
                    painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, 0.09f), Color.black);
                    painter.Fill(p => ShapePainter.Box(ShapePainter.Turn(p, 40f), 0f, 0f, 0.10f, 0.76f, 0.03f), new Color(0.06f, 0.02f, 0.10f));
                    painter.Fill(p => ShapePainter.Box(ShapePainter.Turn(p, 40f), 0f, 0f, 0.055f, 0.72f, 0.03f), new Color(0.88f, 0.20f, 0.20f), 0.04f);
                    break;

                case SpellId.PuppetMaster: // A puppet on its strings
                    for (int i = 0; i < 3; i++)
                    {
                        float x = (i - 1) * 0.36f;
                        float end = i == 1 ? 0.14f : -0.14f;
                        painter.Fill(p => ShapePainter.Box(p, x, (0.58f + end) * 0.5f, 0.012f, (0.58f - end) * 0.5f), light);
                    }
                    painter.Fill(p => ShapePainter.Box(p, 0f, 0.58f, 0.48f, 0.055f, 0.03f), new Color(0.62f, 0.40f, 0.20f), 0.04f);
                    painter.Fill(p => ShapePainter.Circle(p, 0f, 0.06f, 0.13f), bright, 0.06f);
                    painter.Fill(p =>
                    {
                        float arms = ShapePainter.Box(p, 0f, -0.16f, 0.38f, 0.045f, 0.03f);
                        float body = ShapePainter.Box(p, 0f, -0.27f, 0.10f, 0.17f, 0.04f);
                        float legs = ShapePainter.Box(new Vector2(Mathf.Abs(p.x), p.y), 0.10f, -0.55f, 0.045f, 0.16f, 0.03f);
                        return Mathf.Min(Mathf.Min(arms, body), legs);
                    }, bright, 0.05f);
                    break;

                case SpellId.Vampirism: // Fangs
                    painter.Fill(p => ShapePainter.Box(p, 0f, 0.34f, 0.56f, 0.13f, 0.08f), new Color(0.62f, 0.10f, 0.16f), 0.08f);
                    for (int i = -1; i <= 1; i += 2)
                    {
                        float x = i * 0.32f;
                        painter.Fill(p => ShapePainter.Polygon(new Vector2(p.x - x, (0.28f - p.y) / 0.62f), Spike) * 0.7f, bright, 0.07f);
                        painter.Fill(p => ShapePainter.Polygon((p - new Vector2(x, -0.54f)) / 0.22f, Drop) * 0.22f, new Color(0.85f, 0.08f, 0.12f), 0.05f);
                    }
                    painter.Fill(p => ShapePainter.Box(new Vector2(Mathf.Abs(p.x), p.y), 0.09f, 0.17f, 0.075f, 0.10f, 0.03f), bright, 0.05f);
                    break;

                case SpellId.FistOfWrath:
                    painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, 0.72f), light.WithAlpha(0.25f), 0f, 0.3f);
                    painter.Fill(p => ShapePainter.Box(p, 0f, -0.52f, 0.24f, 0.20f, 0.05f), new Color(0.45f, 0.26f, 0.12f), 0.06f);
                    painter.Fill(p => ShapePainter.Box(p, 0f, -0.08f, 0.44f, 0.30f, 0.12f), Color.Lerp(light, Color.grey, 0.4f), 0.10f);
                    for (int i = 0; i < 4; i++)
                    {
                        float x = (i - 1.5f) * 0.23f;
                        painter.Fill(p => ShapePainter.Box(p, x, 0.22f, 0.10f, 0.24f, 0.08f), bright, 0.09f);
                    }
                    painter.Fill(p => ShapePainter.Box(ShapePainter.Turn(p - new Vector2(-0.10f, -0.10f), 70f), 0f, 0f, 0.09f, 0.32f, 0.08f), bright, 0.08f);
                    break;

                case SpellId.WaspSwarm:
                    DrawWasp(painter, 0.10f, 0.32f, 0.62f);
                    DrawWasp(painter, -0.34f, -0.10f, 0.48f);
                    DrawWasp(painter, 0.30f, -0.42f, 0.42f);
                    break;

                case SpellId.RaiseDead: // A skull that rises from its grave
                    for (int i = -1; i <= 1; i += 2)
                    {
                        float x = i * 0.54f;
                        painter.Fill(p => ShapePainter.Polygon((p - new Vector2(x, 0.02f)) / 0.62f, Arrow) * 0.62f, light, 0.05f);
                    }
                    DrawSkull(painter, 0f, 0.12f, 0.66f, bright);
                    painter.Fill(p => ShapePainter.Circle(new Vector2(p.x * 0.42f, p.y + 0.66f), 0f, 0f, 0.28f), new Color(0.34f, 0.24f, 0.14f), 0.08f);
                    break;

                case SpellId.FireTrap: // A mine under a flame
                    DrawFlame(painter, 0f, -0.16f, 0.84f);
                    for (int i = -1; i <= 1; i++)
                    {
                        float angle = i * 52f;
                        painter.Fill(p => ShapePainter.Box(ShapePainter.Turn(p - new Vector2(0f, -0.36f), angle), 0f, 0.32f, 0.05f, 0.10f, 0.03f), new Color(0.62f, 0.62f, 0.66f), 0.04f);
                    }
                    painter.Fill(p => Mathf.Max(ShapePainter.Circle(p, 0f, -0.36f, 0.32f), -0.48f - p.y), new Color(0.30f, 0.30f, 0.34f), 0.12f);
                    painter.Fill(p => ShapePainter.Circle(p, 0f, -0.30f, 0.08f), new Color(1f, 0.45f, 0.12f), 0.04f);
                    break;

                case SpellId.ArcaneCrystal:
                    painter.Fill(p => ShapePainter.Polygon(p, Crystal) - 0.08f, light.WithAlpha(0.4f), 0f, 0.3f);
                    painter.Fill(p => ShapePainter.Polygon(p, Crystal), p => p.x + 0.25f * p.y < 0f ? bright : light, 0.05f);
                    painter.Fill(p => Mathf.Max(ShapePainter.Polygon(p, Crystal), Mathf.Abs(p.y - 0.30f + 0.3f * Mathf.Abs(p.x)) - 0.015f), Color.white.WithAlpha(0.8f));
                    DrawSparkle(painter, 0.46f, 0.48f, 0.22f, Color.white);
                    DrawSparkle(painter, -0.48f, -0.30f, 0.16f, Color.white);
                    break;

                case SpellId.PhantomForces: // A shield and its fading copy
                    painter.Fill(p => ShapePainter.Polygon((p - new Vector2(0.24f, 0.10f)) / 0.80f, Shield) * 0.80f, light.WithAlpha(0.35f), 0f, 0.12f);
                    DrawShield(painter, -0.18f, -0.06f, 0.80f, light, bright);
                    DrawCross(painter, -0.18f, -0.04f, 0.22f, bright);
                    break;

                case SpellId.BladeBarrier:
                    for (int i = 0; i < 3; i++)
                    {
                        float x = (i - 1) * 0.44f;
                        painter.Fill(p => ShapePainter.Polygon(new Vector2(p.x - x, (p.y + 0.10f) * 0.85f), Blade), bright, 0.06f);
                    }
                    painter.Fill(p => ShapePainter.Box(p, 0f, -0.42f, 0.70f, 0.08f, 0.04f), light * 0.55f + Color.black, 0.05f);
                    break;

                case SpellId.SummonElementals: // One of each element
                    DrawFlame(painter, -0.32f, 0.08f, 0.52f);
                    painter.Fill(p => ShapePainter.Polygon((p - new Vector2(0.32f, 0.34f)) / 0.46f, Drop) * 0.46f, new Color(0.27f, 0.72f, 1f), 0.08f);
                    painter.Fill(p => ShapePainter.Polygon((p - new Vector2(-0.32f, -0.60f)) / 0.52f, Spike) * 0.5f, new Color(0.72f, 0.52f, 0.30f), 0.08f);
                    painter.Fill(p => ShapePainter.Polygon((p - new Vector2(0.32f, -0.34f)) / 0.42f, Bolt) * 0.42f, new Color(1f, 0.88f, 0.4f), 0.05f);
                    break;

                case SpellId.SummonHive:
                    for (int i = 0; i < 4; i++)
                    {
                        float y = -0.42f + i * 0.26f;
                        float width = i == 0 ? 0.42f : i == 1 ? 0.50f : i == 2 ? 0.40f : 0.22f;
                        painter.Fill(p => ShapePainter.Box(p, 0f, y, width, 0.14f, 0.13f), new Color(0.90f, 0.66f, 0.22f), 0.10f);
                    }
                    painter.Fill(p => ShapePainter.Circle(p, 0f, -0.28f, 0.13f), new Color(0.16f, 0.08f, 0.02f));
                    DrawWasp(painter, 0.52f, 0.40f, 0.34f);
                    break;

                case SpellId.ArcaneArmor: // A shield in a sphere of energy
                    painter.Fill(p => ShapePainter.Circle(p, 0f, 0f, 0.74f), light.WithAlpha(0.22f), 0f, 0.1f);
                    painter.Fill(p => Mathf.Abs(ShapePainter.Circle(p, 0f, 0f, 0.72f)) - 0.025f, bright);
                    DrawShield(painter, 0f, 0f, 0.78f, light, bright);
                    DrawSparkle(painter, 0f, 0.04f, 0.30f, Color.white);
                    break;

                case SpellId.ConjurePhoenix:
                    painter.Fill(p => ShapePainter.Polygon(new Vector2(Mathf.Abs(p.x), p.y - 0.06f), Wing), new Color(0.95f, 0.36f, 0.08f), 0.08f);
                    painter.Fill(p => ShapePainter.Polygon(new Vector2(p.x, (-0.10f - p.y) / 0.6f), Flame) * 0.6f, new Color(1f, 0.55f, 0.12f), 0.05f);
                    painter.Fill(p => ShapePainter.Box(p, 0f, 0.02f, 0.10f, 0.24f, 0.09f), new Color(1f, 0.80f, 0.28f), 0.06f);
                    painter.Fill(p => ShapePainter.Circle(p, 0f, 0.36f, 0.12f), new Color(1f, 0.88f, 0.45f), 0.05f);
                    painter.Fill(p => ShapePainter.Polygon((p - new Vector2(0f, 0.44f)) / 0.26f, Spike) * 0.26f, new Color(1f, 0.45f, 0.10f), 0.03f);
                    break;
            }
            return painter;
        }

        private static void DrawSword(ShapePainter painter, float angle, float size, Color bright)
        {
            painter.Fill(p => ShapePainter.Polygon(ShapePainter.Turn(p, angle) / size, Blade) * size, bright, 0.06f);
            painter.Fill(p => ShapePainter.Box(ShapePainter.Turn(p, angle) / size, 0f, -0.45f, 0.045f, 0.18f, 0.02f) * size, new Color(0.45f, 0.26f, 0.12f), 0.04f);
            painter.Fill(p => ShapePainter.Box(ShapePainter.Turn(p, angle) / size, 0f, -0.26f, 0.24f, 0.045f, 0.03f) * size, new Color(0.88f, 0.66f, 0.24f), 0.04f);
        }

        private static void DrawShield(ShapePainter painter, float x, float y, float size, Color light, Color bright)
        {
            painter.Fill(p => ShapePainter.Polygon((p - new Vector2(x, y)) / size, Shield) * size, bright, 0.06f);
            painter.Fill(p => ShapePainter.Polygon((p - new Vector2(x, y)) / size, Shield) * size + 0.08f, light * 0.55f + Color.black, 0.10f);
        }

        private static void DrawSkull(ShapePainter painter, float x, float y, float size, Color color)
        {
            Vector2 centre = new Vector2(x, y);
            painter.Fill(p =>
            {
                Vector2 q = (p - centre) / size;
                return Mathf.Min(ShapePainter.Circle(q, 0f, 0.14f, 0.50f), ShapePainter.Box(q, 0f, -0.38f, 0.26f, 0.20f, 0.06f)) * size;
            }, color, 0.08f);
            painter.Fill(p =>
            {
                Vector2 q = (p - centre) / size;
                q.x = Mathf.Abs(q.x);
                float teeth = Mathf.Min(ShapePainter.Box(q, 0f, -0.50f, 0.02f, 0.10f), ShapePainter.Box(q, 0.13f, -0.50f, 0.02f, 0.10f));
                return Mathf.Min(Mathf.Min(ShapePainter.Circle(q, 0.20f, 0.06f, 0.14f), ShapePainter.Box(q, 0f, -0.16f, 0.04f, 0.06f)), teeth) * size;
            }, new Color(0.06f, 0.02f, 0.10f));
        }

        /// <summary>
        /// A striped wasp that flies to the upper left.
        /// </summary>
        private static void DrawWasp(ShapePainter painter, float x, float y, float size)
        {
            Vector2 Local(Vector2 p) => ShapePainter.Turn(p - new Vector2(x, y), -50f) / size;
            for (int side = -1; side <= 1; side += 2)
            {
                float angle = side * 62f;
                painter.Fill(p =>
                {
                    Vector2 wing = ShapePainter.Turn(Local(p) - new Vector2(0f, 0.12f), angle);
                    return ShapePainter.Circle(new Vector2(wing.x * 2.2f, wing.y - 0.30f), 0f, 0f, 0.30f) * size;
                }, new Color(1f, 1f, 1f, 0.55f));
            }
            painter.Fill(p =>
            {
                Vector2 body = Local(p);
                return ShapePainter.Circle(new Vector2(body.x * 1.9f, body.y + 0.14f), 0f, 0f, 0.42f) * size;
            }, p => Mathf.Repeat(Local(p).y, 0.24f) < 0.12f ? new Color(0.98f, 0.78f, 0.16f) : new Color(0.14f, 0.10f, 0.05f), 0.04f);
            painter.Fill(p => ShapePainter.Circle(Local(p), 0f, 0.36f, 0.15f) * size, new Color(0.20f, 0.14f, 0.06f), 0.04f);
        }

        private static void DrawChevron(ShapePainter painter, float x, float y, Color color)
        {
            painter.Fill(p =>
            {
                float dx = Mathf.Abs(p.x - x);
                return Mathf.Max(Mathf.Abs(p.y - y - dx) * 0.7f - 0.05f, dx - 0.17f);
            }, color, 0.03f);
        }

        /// <summary>
        /// Outline of an open eye: where two large circles overlap.
        /// </summary>
        private static float Eye(Vector2 p) => Mathf.Max(ShapePainter.Circle(p, 0f, -0.42f, 0.78f), ShapePainter.Circle(p, 0f, 0.42f, 0.78f));

        private static void DrawCross(ShapePainter painter, float x, float y, float size, Color color)
        {
            float width = size * 0.32f;
            painter.Fill(p => Mathf.Min(ShapePainter.Box(p, x, y, width, size, 0.02f), ShapePainter.Box(p, x, y, size, width, 0.02f)), color, 0.05f);
        }

        private static void DrawSparkle(ShapePainter painter, float x, float y, float size, Color color)
        {
            painter.Fill(p =>
            {
                float dx = Mathf.Abs(p.x - x) / size;
                float dy = Mathf.Abs(p.y - y) / size;
                return (Mathf.Sqrt(dx) + Mathf.Sqrt(dy) - 1f) * size * 0.5f;
            }, color, 0f, 0.03f);
        }

        private static void DrawRing(ShapePainter painter, float x, float y, Color color)
        {
            painter.Fill(p => Mathf.Abs(ShapePainter.Circle(new Vector2(p.x - x, (p.y - y) * 2.2f), 0f, 0f, 0.28f)) - 0.05f, color, 0.03f);
        }

        /// <summary>
        /// Colour of the element of Destructive spells, and of the school of all others.
        /// </summary>
        private static Color GetColor(SpellId id)
        {
            DamageSpellData spell = CombatRules.GetDamageSpell(id);
            if (spell != null && spell.school == MagicSchool.Destructive) return SpellBurstVfx.GetColor(spell.element);
            return SpellBurstVfx.GetColor(CombatRules.IsSummoningSpell(id) ? MagicSchool.Summoning
                : spell != null ? spell.school : CombatRules.IsLightSpell(id) ? MagicSchool.Light : MagicSchool.Dark);
        }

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
