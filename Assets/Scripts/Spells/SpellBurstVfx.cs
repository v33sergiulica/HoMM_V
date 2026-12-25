using System.Collections.Generic;
using UnityEngine;
using HommClone.Audio;
using HommClone.Creatures;
using HommClone.Grid;

namespace HommClone.Spells
{
    /// <summary>
    /// What every spell looks like: first something is on its way, then it strikes. Only for show.
    /// </summary>
    public static class SpellBurstVfx
    {
        public static Color GetColor(SpellElement element)
        {
            switch (element)
            {
                case SpellElement.Fire: return new Color(1f, 0.4f, 0.05f);
                case SpellElement.Water: return new Color(0.27f, 0.8f, 1f);
                case SpellElement.Air: return new Color(1f, 0.88f, 0.4f);
                case SpellElement.Earth: return new Color(0.85f, 0.63f, 0.35f);
                case SpellElement.Holy: return new Color(1f, 0.92f, 0.55f);
                case SpellElement.Unholy: return new Color(0.72f, 0.38f, 1f);
                case SpellElement.Physical: return new Color(0.85f, 0.88f, 0.92f);
                case SpellElement.Insects: return new Color(0.85f, 0.85f, 0.25f);
                default: return new Color(0.8f, 0.55f, 1f);
            }
        }

        /// <summary>
        /// Colour of the spells of a school that have no element.
        /// </summary>
        public static Color GetColor(MagicSchool school)
        {
            switch (school)
            {
                case MagicSchool.Light: return GetColor(SpellElement.Holy);
                case MagicSchool.Dark: return GetColor(SpellElement.Unholy);
                case MagicSchool.Summoning: return new Color(0.40f, 0.90f, 0.52f);
                default: return GetColor(SpellElement.None);
            }
        }

        private static Color GetColor(Spell spell) => spell.Element != SpellElement.None ? GetColor(spell.Element) : GetColor(spell.School);

        // --- On its way ---

        /// <summary>
        /// Shows that a spell is being cast, up to the moment it strikes. Returns how many seconds that takes.
        /// </summary>
        /// <param name="from">Where the caster holds it.</param>
        public static float Announce(Spell spell, Vector3 from, in SpellAim aim)
        {
            Color color = GetColor(spell);
            var gridManager = Object.FindFirstObjectByType<GridManager>();
            Vector3 centre = FindGround(gridManager, spell.IsAreaOfEffect ? null : aim.target, aim.tile);
            Vector3 middle = gridManager != null ? FindMiddle(gridManager) : centre;
            Vector3 chest = aim.target != null && !spell.IsAreaOfEffect ? aim.target.GetChestPosition() : centre + Vector3.up * 0.6f;

            SpellEffect hands = SpellEffect.Begin(from);
            Gather(hands, color, 0f, 0.4f, 0.9f, 12);
            Sound(CombatSound.MagicShot, 1f);
            var uiManager = Object.FindFirstObjectByType<UI.BattleUIManager>();
            if (uiManager != null) uiManager.SpawnDamageText(from + Vector3.up * 0.9f, $"<size=80%>{spell.SpellName}</size>", color);

            switch (spell.Id)
            {
                case SpellId.StoneSpikes: return Rumble(centre);
                case SpellId.LightningBolt:
                case SpellId.ChainLightning: return GatherClouds(chest);
                case SpellId.CircleOfWinter: return SwirlSnow(centre, 1.5f, 0.75f);
                case SpellId.DeepFreeze: return SwirlSnow(centre, 1.1f, 0.8f);
                case SpellId.Fireball: return Hurl(from, chest, GetFire(0), 0.36f, 11f);
                case SpellId.Firewall: return Hurl(from, centre + Vector3.up * 0.2f, GetFire(1), 0.26f, 13f);
                case SpellId.MeteorShower: return RainMeteors(centre, 2f, 11, 1.25f, 0.7f);
                case SpellId.Armageddon: return RainMeteors(middle, 5f, 26, 1.6f, 0.95f);
                case SpellId.Implosion: return PullIn(chest);
                case SpellId.FistOfWrath: return DropFist(centre);
                case SpellId.WaspSwarm: return SendWasps(from, chest);
                case SpellId.DivineVengeance:
                    Halo(centre, color, 0.8f);
                    return 0.7f;
                case SpellId.WordOfLight:
                case SpellId.CurseOfTheNetherworld:
                    SpreadRing(middle, color, 4.5f, 1f);
                    return 0.75f;
            }

            if (spell.Element == SpellElement.Water) return HurlIce(from, chest);
            if (spell.EffectKind == SpellEffectKind.Damage) return Hurl(from, chest, SpellEffect.GetGlow(color, 1f), 0.24f, 13f);
            if (spell.Shape != SpellShape.Army) Halo(centre, color, 0.75f);
            return 0.6f;
        }

        private static float Hurl(Vector3 from, Vector3 to, Material material, float size, float speed)
        {
            float duration = Mathf.Clamp(Vector3.Distance(from, to) / speed, 0.35f, 1.1f);
            MagicBolt.Spawn(from, to, Vector3.Distance(from, to) / duration, material, size, null);
            return duration;
        }

        private static float HurlIce(Vector3 from, Vector3 to)
        {
            float duration = Hurl(from, to, SpellEffect.GetGlow(new Color(0.85f, 0.97f, 1f), 0.8f), 0.12f, 12f);
            SpellEffect effect = SpellEffect.Begin(from);
            Vector3 way = to - from;
            var shard = new EffectPiece(ProceduralCreatureVisualBuilder.ShardMesh, SpellEffect.Ice, Vector3.zero, new Vector3(0.24f, 1f, 0.24f), 0f, duration)
            {
                to = way,
                rotation = way.sqrMagnitude > 0.001f ? Quaternion.FromToRotation(Vector3.up, way) : Quaternion.identity,
                spin = 500f,
                shrink = 0.01f
            };
            effect.Add(shard);
            return duration;
        }

        private static float SendWasps(Vector3 from, Vector3 to)
        {
            SpellEffect effect = SpellEffect.Begin(from);
            float duration = Mathf.Clamp(Vector3.Distance(from, to) / 10f, 0.5f, 1.1f);
            for (int i = 0; i < 26; i++)
            {
                float late = Random.Range(0f, 0.25f);
                Wasp(effect, Random.insideUnitSphere * 0.3f, to - from + Random.insideUnitSphere * 0.5f, late, duration - late + 0.05f, Random.Range(-0.7f, 1.3f), 0f);
            }
            return duration;
        }

        private static void Wasp(SpellEffect effect, Vector3 from, Vector3 to, float start, float life, float arc, float swirl)
        {
            Material material = SpellEffect.GetGlow(Random.value < 0.5f ? new Color(1f, 0.82f, 0.12f) : new Color(0.16f, 0.12f, 0.05f), 1f);
            effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.PuffMesh, material, from, new Vector3(0.11f, 0.10f, 0.16f), start, life) { to = to, arc = arc, swirl = swirl });
        }

        private static float Rumble(Vector3 centre)
        {
            SpellEffect effect = SpellEffect.Begin(centre);
            foreach (Vector3 spot in Cross)
            {
                for (int i = 0; i < 6; i++)
                {
                    Vector3 place = spot + OnGround(0.35f);
                    Pebble(effect, place, place + OnGround(0.25f), Random.Range(0f, 0.35f), 0.35f, Random.Range(0.15f, 0.45f), 0.16f);
                }
            }
            Sound(CombatSound.HitStone, 0.7f);
            return 0.65f;
        }

        private static float GatherClouds(Vector3 chest)
        {
            SpellEffect effect = SpellEffect.Begin(chest);
            for (int i = 0; i < 16; i++)
            {
                Vector3 place = new Vector3(Random.Range(-0.9f, 0.9f), CloudHeight + Random.Range(-0.12f, 0.2f), Random.Range(-0.6f, 0.6f));
                Material material = SpellEffect.GetGlow(i % 3 == 0 ? new Color(0.36f, 0.38f, 0.48f) : new Color(0.22f, 0.23f, 0.32f), 0.92f);
                effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.PuffMesh, material, place * 1.5f - Vector3.up * CloudHeight * 0.5f, Vector3.one * Random.Range(0.5f, 0.85f), 0f, 1.6f)
                {
                    to = place,
                    ease = 0.4f,
                    grow = 0.25f,
                    shrink = 0.2f
                });
            }
            return 0.65f;
        }

        private static float SwirlSnow(Vector3 centre, float radius, float duration)
        {
            SpellEffect effect = SpellEffect.Begin(centre);
            for (int i = 0; i < 34; i++)
            {
                Vector3 place = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * new Vector3(radius * Random.Range(0.8f, 1.6f), Random.Range(0.5f, 1.6f), 0f);
                var flake = new EffectPiece(ProceduralCreatureVisualBuilder.ShardMesh, SpellEffect.GetGlow(new Color(0.85f, 0.97f, 1f), 0.9f), place, Vector3.one * Random.Range(0.07f, 0.15f), Random.Range(0f, 0.25f), duration - 0.1f)
                {
                    to = new Vector3(place.x * 0.7f, 0.1f, place.z * 0.7f),
                    swirl = 270f
                };
                effect.Add(flake);
            }
            Sound(CombatSound.Glide, 1.3f);
            return duration;
        }

        /// <summary>
        /// Rocks fall in turn all over a square. The last one lands when the spell strikes.
        /// </summary>
        private static float RainMeteors(Vector3 centre, float reach, int count, float duration, float size)
        {
            const float Fall = 0.6f;
            SpellEffect effect = SpellEffect.Begin(centre);
            for (int i = 0; i < count; i++)
            {
                bool isLast = i == count - 1;
                Vector3 end = isLast ? Vector3.zero : new Vector3(Random.Range(-reach, reach), 0f, Random.Range(-reach, reach));
                float start = (duration - Fall) * i / (count - 1f);
                float width = size * (isLast ? 1.8f : Random.Range(0.7f, 1.15f));
                Vector3 begin = end + new Vector3(-2.6f, 8f, 1.4f);
                effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.PuffMesh, SpellEffect.Rock, begin, Vector3.one * width, start, Fall)
                {
                    to = end,
                    ease = 1.3f,
                    shrink = 0.01f,
                    spin = 400f
                });
                for (int k = 0; k < 9; k++)
                {
                    float share = k / 9f;
                    Vector3 place = Vector3.Lerp(begin, end, Mathf.Pow(share, 1.3f)) + Random.insideUnitSphere * (0.2f * width);
                    effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.PuffMesh, GetFire(k % 3), place, Vector3.one * (width * (0.6f + 0.35f * Random.value)), start + share * Fall, 0.4f) { grow = 0.05f, shrink = 0.95f });
                }
                effect.At(start + Fall, () =>
                {
                    Scatter(effect, end, size * 0.35f, 7);
                    for (int k = 0; k < 5; k++) Flame(effect, end + OnGround(width * 0.5f), 0.4f + width, effect.Now, 0.45f);
                    Sound(CombatSound.FallStone, Random.Range(0.75f, 1f));
                });
            }
            return duration;
        }

        private static float PullIn(Vector3 chest)
        {
            const float Duration = 0.85f;
            SpellEffect effect = SpellEffect.Begin(chest);
            for (int i = 0; i < 28; i++)
            {
                Vector3 place = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * new Vector3(Random.Range(1.4f, 2.4f), Random.Range(-0.6f, 0.9f), 0f);
                effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.PuffMesh, SpellEffect.Rock, place, Vector3.one * Random.Range(0.08f, 0.2f), Random.Range(0f, 0.3f), 0.55f)
                {
                    to = Vector3.zero,
                    ease = 2f,
                    swirl = 200f,
                    shrink = 0.1f
                });
            }
            effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.PuffMesh, SpellEffect.GetGlow(new Color(0.12f, 0.04f, 0.2f), 0.6f), Vector3.zero, Vector3.one * 1.7f, 0f, Duration) { grow = 0.8f, shrink = 0.1f });
            Sound(CombatSound.Glide, 0.7f);
            return Duration;
        }

        private static float DropFist(Vector3 centre)
        {
            const float Fall = 0.6f;
            SpellEffect effect = SpellEffect.Begin(centre);
            void AddPart(Vector3 place, Vector3 scale)
            {
                effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.BoxMesh, SpellEffect.Steel, place + Vector3.up * 6f, scale, 0f, Fall) { to = place, ease = 2.4f, shrink = 0.001f });
                effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.BoxMesh, SpellEffect.Steel, place, scale, Fall, 0.6f) { grow = 0.001f, shrink = 0.5f });
            }
            AddPart(new Vector3(0f, 0.85f, 0f), new Vector3(0.95f, 0.6f, 0.8f));
            AddPart(new Vector3(0f, 1.5f, 0f), new Vector3(0.6f, 0.8f, 0.55f));
            for (int i = 0; i < 4; i++) AddPart(new Vector3(-0.36f + 0.24f * i, 0.45f, 0.08f), new Vector3(0.21f, 0.4f, 0.7f));
            AddPart(new Vector3(0.52f, 0.7f, 0.2f), new Vector3(0.2f, 0.5f, 0.3f));
            return Fall;
        }

        // --- Striking ---

        /// <summary>
        /// Shows a damaging spell where it strikes. The hits of a Chain Lightning come in the order it jumps.
        /// </summary>
        public static void Play(Spell spell, Vector2Int tile, bool isTurned, List<SpellHit> hits)
        {
            Color color = GetColor(spell);
            var gridManager = Object.FindFirstObjectByType<GridManager>();
            CreatureStack first = hits.Count > 0 ? hits[0].stack : null;
            Vector3 centre = FindGround(gridManager, spell.IsAreaOfEffect ? null : first, tile);
            switch (spell.Id)
            {
                case SpellId.StoneSpikes:
                    foreach (Vector3 spot in Cross) Spikes(centre + spot);
                    Sound(CombatSound.FallStone, 1.1f);
                    break;

                case SpellId.LightningBolt:
                    if (first != null) StrikeLightning(first);
                    break;

                case SpellId.ChainLightning:
                    if (first != null) StrikeLightning(first);
                    Chain(hits.ConvertAll(hit => hit.stack), 0.16f);
                    break;

                case SpellId.CircleOfWinter:
                    for (int i = 0; i < 9; i++)
                    {
                        if (i != 4) GrowIce(centre + new Vector3(i % 3 - 1, 0f, i / 3 - 1), 4, 0.24f, 1.05f);
                    }
                    Sound(CombatSound.PrismaticBreath, 1.3f);
                    break;

                case SpellId.DeepFreeze:
                    GrowIce(centre, 8, 0.55f, first != null && first.IsLarge ? 1.9f : 1.45f);
                    Sound(CombatSound.PrismaticBreath, 1.1f);
                    break;

                case SpellId.Fireball:
                    Explode(centre, 1.5f);
                    break;

                case SpellId.Firewall:
                    for (int side = -1; side <= 1; side++) Burn(centre + (isTurned ? Vector3.forward : Vector3.right) * side, 34, 1.3f);
                    Sound(CombatSound.FireBreath, 1f);
                    break;

                case SpellId.MeteorShower:
                    Shake(centre, 2.6f, color);
                    break;

                case SpellId.Armageddon:
                    if (gridManager != null) Shake(FindMiddle(gridManager), 7f, color);
                    foreach (SpellHit hit in hits) Burn(hit.stack.FeetPosition, 16, 0.9f);
                    Sound(CombatSound.FireBreath, 0.8f);
                    break;

                case SpellId.Implosion:
                case SpellId.FistOfWrath:
                    Shake(centre, 1.8f, color);
                    break;

                case SpellId.WaspSwarm:
                    SpellEffect swarm = SpellEffect.Begin(centre);
                    for (int i = 0; i < 26; i++)
                    {
                        Vector3 place = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * new Vector3(Random.Range(0.3f, 0.75f), Random.Range(0.2f, 1.2f), 0f);
                        Wasp(swarm, place, place + Vector3.up * Random.Range(-0.3f, 0.3f), 0f, Random.Range(0.8f, 1.3f), 0f, Random.Range(500f, 800f));
                    }
                    break;

                case SpellId.DivineVengeance:
                    LightPillar(centre, color, 0.75f);
                    break;

                case SpellId.WordOfLight:
                    foreach (SpellHit hit in hits) LightPillar(hit.stack.FeetPosition, color, 0.45f);
                    break;

                case SpellId.CurseOfTheNetherworld:
                    foreach (SpellHit hit in hits) Curse(hit.stack.FeetPosition, color);
                    break;

                default:
                    if (spell.Element == SpellElement.Water) GrowIce(centre, 5, 0.4f, 0.8f);
                    foreach (SpellHit hit in hits) Play(hit.stack.GetChestPosition(), color);
                    break;
            }
        }

        /// <summary>
        /// Shows a blessing, a curse or something summoned on a stack.
        /// </summary>
        public static void Play(CreatureStack stack, MagicSchool school)
        {
            Color color = GetColor(school);
            if (school == MagicSchool.Dark) Curse(stack.FeetPosition, color);
            else Bless(stack.FeetPosition, color, stack.IsLarge ? 1.5f : 1f, school == MagicSchool.Summoning);
        }

        /// <summary>
        /// An explosion of magic without a spell.
        /// </summary>
        public static void Play(Vector3 place, Color color)
        {
            SpellEffect effect = SpellEffect.Begin(place);
            Flash(effect, Vector3.zero, color, 1.1f);
            effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.RingMesh, SpellEffect.GetGlow(color, 0.6f), Vector3.zero, Vector3.one * 0.5f, 0f, 0.6f) { widen = 3.2f, fades = true });
            for (int i = 0; i < 16; i++) Spark(effect, Vector3.zero, Random.onUnitSphere * Random.Range(0.7f, 1.5f), color, Random.Range(0.45f, 0.8f), 0.13f);
            Sound(CombatSound.MagicHit, 1f);
        }

        // --- Lightning ---

        private const float CloudHeight = 3f;

        public static void StrikeLightning(CreatureStack stack)
        {
            Color color = GetColor(SpellElement.Air);
            Vector3 chest = stack.GetChestPosition();
            SpellEffect effect = SpellEffect.Begin(chest);
            for (int i = 0; i < 3; i++)
            {
                effect.AddBolt(chest + new Vector3(Random.Range(-0.4f, 0.4f), CloudHeight, 0f), chest, color, 0.17f * i, 0.4f, 0.34f);
            }
            Flash(effect, Vector3.zero, color, 0.9f);
            for (int i = 0; i < 12; i++) Spark(effect, Vector3.zero, Random.onUnitSphere, color, Random.Range(0.3f, 0.7f), 0.1f);
            Sound(CombatSound.MagicHit, 0.75f);
        }

        /// <summary>
        /// Lightning that jumps along the stacks, each time after `delay` seconds.
        /// </summary>
        public static void Chain(List<CreatureStack> stacks, float delay)
        {
            for (int i = 1; i < stacks.Count; i++) Arc(stacks[i - 1].GetChestPosition(), stacks[i].GetChestPosition(), delay * i);
        }

        /// <summary>
        /// Lightning from a stack to everybody next to it whom it strikes too, and on to those beside them.
        /// </summary>
        public static void Spread(CreatureStack source, List<CreatureStack> victims, float delay)
        {
            var reached = new List<(CreatureStack stack, int jumps)> { (source, 0) };
            var waiting = new List<CreatureStack>(victims);
            while (waiting.Count > 0)
            {
                int next = 0, origin = 0;
                float closest = float.MaxValue;
                for (int i = 0; i < waiting.Count; i++)
                {
                    for (int k = 0; k < reached.Count; k++)
                    {
                        float distance = Vector3.Distance(waiting[i].GetChestPosition(), reached[k].stack.GetChestPosition());
                        if (distance >= closest) continue;
                        closest = distance;
                        next = i;
                        origin = k;
                    }
                }
                CreatureStack victim = waiting[next];
                int jumps = reached[origin].jumps + 1;
                Arc(reached[origin].stack.GetChestPosition(), victim.GetChestPosition(), delay * (jumps - 1));
                reached.Add((victim, jumps));
                waiting.RemoveAt(next);
            }
        }

        private static void Arc(Vector3 from, Vector3 to, float start)
        {
            Color color = GetColor(SpellElement.Air);
            SpellEffect effect = SpellEffect.Begin(to);
            effect.AddBolt(from, to, color, start, 0.75f, 0.26f);
            effect.At(start, () =>
            {
                Flash(effect, Vector3.zero, color, 0.6f);
                for (int i = 0; i < 9; i++) Spark(effect, Vector3.zero, Random.onUnitSphere * 0.9f, color, Random.Range(0.3f, 0.6f), 0.09f);
                Sound(CombatSound.MagicHit, 1.25f);
            });
        }

        // --- Fire and earth ---

        private static Material GetFire(int shade) => ProceduralCreatureVisualBuilder.GetBreathMaterials(BreathKind.Fire)[shade];

        private static void Flame(SpellEffect effect, Vector3 place, float height, float start, float life)
        {
            effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.PuffMesh, GetFire(Random.Range(0, 3)), place, Vector3.one * Random.Range(0.28f, 0.58f), start, life)
            {
                to = place * 0.95f + Vector3.up * height,
                grow = 0.2f,
                shrink = 0.8f
            });
        }

        private static void Burn(Vector3 place, int flames, float duration)
        {
            SpellEffect effect = SpellEffect.Begin(place);
            for (int i = 0; i < flames; i++) Flame(effect, OnGround(0.42f), Random.Range(0.6f, 1.4f), duration * 0.55f * i / flames, duration * 0.45f);
        }

        private static void Explode(Vector3 place, float reach)
        {
            SpellEffect effect = SpellEffect.Begin(place);
            Flash(effect, Vector3.up * 0.4f, new Color(1f, 0.75f, 0.3f), reach * 1.2f);
            for (int i = 0; i < 46; i++)
            {
                Vector3 way = Random.onUnitSphere;
                way.y = Mathf.Abs(way.y) * 0.8f;
                effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.PuffMesh, GetFire(i % 3), Vector3.up * 0.3f, Vector3.one * Random.Range(0.3f, 0.65f), Random.Range(0f, 0.12f), Random.Range(0.6f, 1f))
                {
                    to = Vector3.up * 0.3f + way * reach * Random.Range(0.5f, 1.05f),
                    ease = 0.4f,
                    shrink = 0.7f
                });
            }
            effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.RingMesh, GetFire(1), Vector3.up * 0.08f, Vector3.one * 0.6f, 0f, 0.6f) { widen = reach * 2.4f, fades = true });
            Sound(CombatSound.FireBreath, 1.15f);
            Sound(CombatSound.MagicHit, 0.7f);
        }

        private static void Shake(Vector3 place, float reach, Color color)
        {
            SpellEffect effect = SpellEffect.Begin(place);
            Flash(effect, Vector3.up * 0.3f, color, 1.3f);
            effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.RingMesh, SpellEffect.GetGlow(color, 0.6f), Vector3.up * 0.08f, Vector3.one * 0.5f, 0f, 0.8f) { widen = reach * 3.2f, fades = true });
            Scatter(effect, Vector3.zero, 0.2f, 22);
            Sound(CombatSound.Slam, 0.8f);
        }

        private static void Spikes(Vector3 place)
        {
            SpellEffect effect = SpellEffect.Begin(place);
            for (int i = 0; i < 5; i++)
            {
                Vector3 spot = i == 0 ? Vector3.zero : Quaternion.Euler(0f, 90f * i + Random.Range(-25f, 25f), 0f) * new Vector3(0.27f, 0f, 0f);
                float height = i == 0 ? 1.35f : Random.Range(0.7f, 1.05f);
                effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.ArrowTipMesh, SpellEffect.Rock, spot, new Vector3(0.36f, height, 0.36f), Random.Range(0f, 0.08f), 1.15f)
                {
                    rotation = Quaternion.Euler(spot.z * 60f, 0f, -spot.x * 60f),
                    grow = 0.1f,
                    shrink = 0.3f
                });
            }
            Scatter(effect, Vector3.zero, 0.15f, 8);
        }

        private static void Scatter(SpellEffect effect, Vector3 place, float size, int count)
        {
            for (int i = 0; i < count; i++) Pebble(effect, place, place + OnGround(1.5f), effect.Now, Random.Range(0.4f, 0.75f), Random.Range(0.3f, 0.9f), size);
        }

        private static void Pebble(SpellEffect effect, Vector3 from, Vector3 to, float start, float life, float arc, float size = 0.1f)
        {
            effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.ShardMesh, SpellEffect.Rock, from, Vector3.one * (size * Random.Range(0.6f, 1.4f)), start, life)
            {
                to = to,
                arc = arc,
                rotation = Random.rotation,
                spin = 600f,
                grow = 0.05f
            });
        }

        // --- Ice ---

        private static void GrowIce(Vector3 place, int shards, float radius, float height)
        {
            SpellEffect effect = SpellEffect.Begin(place);
            for (int i = 0; i < shards; i++)
            {
                Vector3 spot = Quaternion.Euler(0f, 360f * i / shards + Random.Range(-15f, 15f), 0f) * new Vector3(radius, 0f, 0f);
                effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.ShardMesh, SpellEffect.Ice, spot, new Vector3(0.36f, height * 1.7f * Random.Range(0.75f, 1.1f), 0.26f), Random.Range(0f, 0.12f), 1.25f)
                {
                    rotation = Quaternion.Euler(spot.z * 35f, 0f, -spot.x * 35f),
                    grow = 0.12f,
                    shrink = 0.25f
                });
            }
            for (int i = 0; i < 8; i++) Spark(effect, Vector3.up * 0.3f, Random.onUnitSphere * 0.8f, new Color(0.85f, 0.97f, 1f), Random.Range(0.5f, 0.9f), 0.1f);
        }

        // --- Light and darkness ---

        /// <summary>
        /// Light that spirals up around a stack, or a circle that lets something out of the ground.
        /// </summary>
        private static void Bless(Vector3 feet, Color color, float size, bool isSummoned)
        {
            SpellEffect effect = SpellEffect.Begin(feet);
            effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.RingMesh, SpellEffect.GetGlow(color, 0.75f), Vector3.up * 0.06f, Vector3.one * size, 0f, 1.2f));
            if (isSummoned) effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.RingMesh, SpellEffect.GetGlow(color, 0.75f), Vector3.up * 0.06f, Vector3.one * size, 0f, 1.2f) { to = Vector3.up * 1.6f });
            effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.ArrowShaftMesh, SpellEffect.GetGlow(color, 0.22f), Vector3.up * 1.1f, new Vector3(0.95f * size, 2.2f, 0.95f * size), 0f, 1.1f) { fades = true });
            for (int i = 0; i < 24; i++)
            {
                Vector3 place = Quaternion.Euler(0f, 180f * i + 15f * i, 0f) * new Vector3(0.55f * size, 0.1f, 0f);
                effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.ShardMesh, SpellEffect.GetGlow(Color.Lerp(color, Color.white, i % 3 * 0.3f), 1f), place, new Vector3(0.09f, 0.16f, 0.09f), 0.02f * i, 0.8f)
                {
                    to = new Vector3(place.x * 0.6f, 1.7f * size, place.z * 0.6f),
                    swirl = 260f
                });
            }
            Sound(CombatSound.MagicHit, 1.35f);
        }

        /// <summary>
        /// Dark smoke that sinks around a stack and closes in on it.
        /// </summary>
        private static void Curse(Vector3 feet, Color color)
        {
            SpellEffect effect = SpellEffect.Begin(feet);
            Color dark = Color.Lerp(color, Color.black, 0.65f);
            effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.RingMesh, SpellEffect.GetGlow(color, 0.7f), Vector3.up * 0.06f, Vector3.one * 1.7f, 0f, 1.1f) { widen = 0.45f });
            for (int i = 0; i < 30; i++)
            {
                Vector3 place = Quaternion.Euler(0f, 137f * i, 0f) * new Vector3(0.85f, Random.Range(1.3f, 2f), 0f);
                bool isSpark = i % 3 == 0;
                effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.PuffMesh, isSpark ? SpellEffect.GetGlow(color, 1f) : SpellEffect.GetGlow(dark, 0.6f), place, Vector3.one * (isSpark ? 0.1f : Random.Range(0.25f, 0.42f)), 0.016f * i, 0.8f)
                {
                    to = new Vector3(place.x * 0.35f, 0.15f, place.z * 0.35f),
                    swirl = -240f,
                    shrink = 0.5f
                });
            }
            Sound(CombatSound.MagicHit, 0.6f);
        }

        private static void LightPillar(Vector3 feet, Color color, float width)
        {
            SpellEffect effect = SpellEffect.Begin(feet);
            for (int i = 0; i < 2; i++)
            {
                float share = i == 0 ? 1f : 0.45f;
                effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.ArrowShaftMesh, SpellEffect.GetGlow(i == 0 ? color : Color.white, i == 0 ? 0.4f : 0.75f), Vector3.up * 4f, new Vector3(width * share, 8f, width * share), 0f, 1.05f) { grow = 0.1f, widen = 1.4f, fades = true });
            }
            effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.RingMesh, SpellEffect.GetGlow(color, 0.7f), Vector3.up * 0.06f, Vector3.one * 0.6f, 0f, 0.8f) { widen = 3f, fades = true });
            for (int i = 0; i < 14; i++) Spark(effect, OnGround(0.4f), Vector3.up * Random.Range(0.8f, 2f), color, Random.Range(0.6f, 1.1f), 0.11f);
            Sound(CombatSound.MagicHit, 1.1f);
        }

        // --- Pieces ---

        private static readonly Vector3[] Cross = { Vector3.zero, Vector3.right, Vector3.left, Vector3.forward, Vector3.back };

        private static void Gather(SpellEffect effect, Color color, float start, float life, float radius, int count)
        {
            Material material = SpellEffect.GetGlow(color, 1f);
            for (int i = 0; i < count; i++)
            {
                effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.PuffMesh, material, Random.onUnitSphere * radius, Vector3.one * 0.1f, start + 0.012f * i, life) { to = Vector3.zero, ease = 1.6f, swirl = 150f });
            }
            effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.PuffMesh, SpellEffect.GetGlow(color, 0.5f), Vector3.zero, Vector3.one * 0.5f, start, life + 0.25f) { grow = 0.7f });
        }

        private static void Halo(Vector3 place, Color color, float life)
        {
            SpellEffect effect = SpellEffect.Begin(place);
            effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.RingMesh, SpellEffect.GetGlow(color, 0.7f), Vector3.up * 0.06f, Vector3.one, 0f, life) { grow = 0.6f, shrink = 0.1f });
            Gather(effect, color, 0f, life * 0.75f, 1f, 10);
        }

        private static void SpreadRing(Vector3 place, Color color, float reach, float life)
        {
            SpellEffect effect = SpellEffect.Begin(place);
            for (int i = 0; i < 3; i++)
            {
                effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.RingMesh, SpellEffect.GetGlow(color, 0.55f), Vector3.up * (0.08f + 0.05f * i), Vector3.one * 0.5f, 0.12f * i, life) { widen = reach * 3.2f, fades = true });
            }
            Flash(effect, Vector3.up * 0.5f, color, 1.6f);
        }

        private static void Flash(SpellEffect effect, Vector3 place, Color color, float size)
        {
            float start = effect.Now;
            effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.PuffMesh, SpellEffect.GetGlow(color, 0.45f), place, Vector3.one * size, start, 0.45f) { grow = 0.25f, fades = true });
            effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.PuffMesh, SpellEffect.GetGlow(Color.Lerp(color, Color.white, 0.7f), 0.8f), place, Vector3.one * (size * 0.55f), start, 0.35f) { grow = 0.2f, fades = true });
        }

        private static void Spark(SpellEffect effect, Vector3 place, Vector3 way, Color color, float life, float size)
        {
            effect.Add(new EffectPiece(ProceduralCreatureVisualBuilder.PuffMesh, SpellEffect.GetGlow(Color.Lerp(color, Color.white, 0.25f), 1f), place, Vector3.one * size, effect.Now, life) { to = place + way, ease = 0.5f, grow = 0.02f, shrink = 0.8f });
        }

        private static Vector3 OnGround(float reach)
        {
            Vector2 place = Random.insideUnitCircle * reach;
            return new Vector3(place.x, 0f, place.y);
        }

        private static Vector3 FindGround(GridManager gridManager, CreatureStack stack, Vector2Int tile)
        {
            if (stack != null) return stack.FeetPosition;
            Tile place = gridManager != null ? gridManager.GetTileAt(tile) : null;
            return place != null ? place.transform.position + Vector3.up * 0.05f : Vector3.zero;
        }

        private static Vector3 FindMiddle(GridManager gridManager)
        {
            Vector3 first = FindGround(gridManager, null, Vector2Int.zero);
            return (first + FindGround(gridManager, null, new Vector2Int(gridManager.Width - 1, gridManager.Height - 1))) * 0.5f;
        }

        private static void Sound(CombatSound sound, float pitch)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCombatSound(sound, pitch * Random.Range(0.96f, 1.04f));
        }
    }
}
