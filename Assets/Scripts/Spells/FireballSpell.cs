using UnityEngine;
using System.Collections.Generic;
using HommClone.Creatures;
using HommClone.Turns;

namespace HommClone.Spells
{
    [CreateAssetMenu(fileName = "FireballSpell", menuName = "HOMM/Spells/Fireball")]
    public class FireballSpell : Spell
    {
        public override bool IsAreaOfEffect => true;
        public override int AreaRadius => 1;
        public override SpellEffectKind EffectKind => SpellEffectKind.Damage;
        public override SpellElement Element => SpellElement.Fire;

        public override float GetMagnitude(SpellMastery mastery)
        {
            switch (mastery)
            {
                case SpellMastery.Intermediate: return 20f;
                case SpellMastery.Advanced: return 25f;
                case SpellMastery.Expert: return 35f;
                default: return 15f;
            }
        }

        public override void ApplyEffect(ITimelineParticipant caster, CreatureStack target, SpellMastery mastery)
        {
            if (caster == null || target == null) return;
            ApplyEffectAtTile(caster, target.GridPosition, mastery);
        }

        public override void ApplyEffectAtTile(ITimelineParticipant caster, Vector2Int centerTile, SpellMastery mastery)
        {
            if (caster == null) return;

            var gridManager = FindFirstObjectByType<Grid.GridManager>();
            if (gridManager == null) return;

            Grid.Tile centerTileObj = gridManager.GetTileAt(centerTile);
            if (centerTileObj == null) return;

            int radius = Mathf.Max(0, AreaRadius);

            // Collect unique living stacks (BOTH allies and enemies -- full friendly fire!)
            // Deduplicating before damage ensures 2x2 Large creatures overlapping multiple blast tiles are hit exactly once.
            List<CreatureStack> orderedVictims = new List<CreatureStack>();
            List<CreatureStack> immuneStacks = new List<CreatureStack>();
            HashSet<CreatureStack> seenVictims = new HashSet<CreatureStack>();

            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                {
                    Vector2Int pos = new Vector2Int(centerTile.x + dx, centerTile.y + dy);
                    if (gridManager.GetTileAt(pos) == null) continue;

                    CreatureStack occupant = gridManager.GetCreatureAt(pos);
                    if (occupant != null && !occupant.IsDead && !occupant.IsHero && seenVictims.Add(occupant))
                    {
                        if (!CanAffect(occupant))
                        {
                            immuneStacks.Add(occupant);
                        }
                        else
                        {
                            orderedVictims.Add(occupant);
                        }
                    }
                }
            }

            Vector3 burstWorldPos = centerTileObj.transform.position + Vector3.up * 0.45f;
            SpawnBlastVfx(burstWorldPos);

            // The blast hits everyone at once, so an aura still protects its neighbours when its own stack dies to it
            orderedVictims.RemoveAll(victim => victim.ResistsSpell(this));
            List<int> damages = orderedVictims.ConvertAll(victim => GetDamage(caster, victim, mastery));

            Debug.Log($"[Spell Cast] {caster.Name} casts Fireball at ({centerTile.x}, {centerTile.y}). Unique stacks hit: {orderedVictims.Count}. Mastery: {mastery}, Damage: {string.Join(", ", damages)}");

            var uiManager = FindFirstObjectByType<UI.BattleUIManager>();
            int totalKills = 0;
            int totalDamage = 0;
            int friendlyHits = 0;

            for (int i = 0; i < orderedVictims.Count; i++)
            {
                CreatureStack victim = orderedVictims[i];
                if (victim == null || victim.IsDead) continue;

                bool isFriendlyFire = (victim.PlayerIndex == caster.PlayerIndex);
                if (isFriendlyFire) friendlyHits++;

                int countBefore = victim.Count;
                victim.TakeDamage(damages[i]);
                totalDamage += damages[i];
                totalKills += Mathf.Max(0, countBefore - victim.Count);

                if (uiManager != null)
                {
                    string tag = isFriendlyFire ? "Fireball (Ally)" : "Fireball";
                    uiManager.SpawnDamageText(
                        victim.transform.position + Vector3.up * 1.8f,
                        $"-{damages[i]}\n<color=#ff6600><size=75%>{tag}</size></color>",
                        new Color(1f, 0.4f, 0f)
                    );
                }
            }

            for (int i = 0; i < immuneStacks.Count; i++)
            {
                CreatureStack immune = immuneStacks[i];
                if (immune == null || immune.IsDead) continue;
                if (uiManager != null)
                {
                    uiManager.SpawnDamageText(
                        immune.transform.position + Vector3.up * 1.8f,
                        "Immune!",
                        new Color(0.75f, 0.85f, 1f)
                    );
                }
            }

            if (orderedVictims.Count > 0)
            {
                string targetPlural = orderedVictims.Count == 1 ? "target" : "targets";
                string killSuffix = totalKills > 0 ? $", {totalKills} slain" : "";
                string ffSuffix = friendlyHits > 0 ? $" ({friendlyHits} friendly)" : "";
                UI.BattleUIManager.LogCombatEvent(
                    $"{UI.BattleUIManager.FormatParticipantTag(caster.Name, caster.PlayerIndex)} casts <color=#FF7733>Fireball</color> ({orderedVictims.Count} {targetPlural}{ffSuffix}, <b>{totalDamage}</b> total dmg{killSuffix}).");
            }
            else
            {
                if (uiManager != null)
                {
                    uiManager.SpawnDamageText(
                        burstWorldPos + Vector3.up * 0.9f,
                        "<color=#ff7733><size=80%>Fireball</size></color>",
                        new Color(1f, 0.45f, 0.1f)
                    );
                }
                UI.BattleUIManager.LogCombatEvent(
                    $"{UI.BattleUIManager.FormatParticipantTag(caster.Name, caster.PlayerIndex)} casts <color=#FF7733>Fireball</color> at ({centerTile.x}, {centerTile.y}) (no units caught in blast).");
            }
        }

        private static void SpawnBlastVfx(Vector3 worldPos)
        {
            GameObject vfxRoot = new GameObject("FireballBlastVFX");
            vfxRoot.transform.position = worldPos;
            var burst = vfxRoot.AddComponent<FireballBlastVfx>();
            burst.Initialize();
        }

        private sealed class FireballBlastVfx : MonoBehaviour
        {
            private const float Duration = 0.55f;
            private float _elapsed;
            private Transform _coreSphere;
            private Transform _outerRing;
            private Material _coreMat;
            private Material _ringMat;

            public void Initialize()
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
                if (shader == null) shader = Shader.Find("Unlit/Color");
                if (shader == null) shader = Shader.Find("Sprites/Default");

                GameObject core = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                core.name = "BlastCore";
                core.transform.SetParent(transform, false);
                core.transform.localScale = Vector3.one * 0.4f;
                if (core.TryGetComponent<Collider>(out Collider coreCol)) Destroy(coreCol);
                _coreSphere = core.transform;

                if (shader != null && core.TryGetComponent<Renderer>(out Renderer coreRend))
                {
                    _coreMat = new Material(shader);
                    SetColor(_coreMat, new Color(1f, 0.65f, 0.12f, 1f));
                    coreRend.sharedMaterial = _coreMat;
                    coreRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    coreRend.receiveShadows = false;
                }

                GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                ring.name = "BlastRing";
                ring.transform.SetParent(transform, false);
                ring.transform.localPosition = new Vector3(0f, -0.25f, 0f);
                ring.transform.localScale = new Vector3(0.6f, 0.04f, 0.6f);
                if (ring.TryGetComponent<Collider>(out Collider ringCol)) Destroy(ringCol);
                _outerRing = ring.transform;

                if (shader != null && ring.TryGetComponent<Renderer>(out Renderer ringRend))
                {
                    _ringMat = new Material(shader);
                    SetColor(_ringMat, new Color(1f, 0.30f, 0.05f, 1f));
                    ringRend.sharedMaterial = _ringMat;
                    ringRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    ringRend.receiveShadows = false;
                }
            }

            private void Update()
            {
                _elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(_elapsed / Duration);

                if (_coreSphere != null)
                {
                    float s = (t < 0.45f)
                        ? Mathf.Lerp(0.45f, 2.25f, t / 0.45f)
                        : Mathf.Lerp(2.25f, 0.15f, (t - 0.45f) / 0.55f);
                    _coreSphere.localScale = Vector3.one * s;
                }

                if (_outerRing != null)
                {
                    float r = Mathf.Lerp(0.6f, 3.1f, t);
                    float h = Mathf.Lerp(0.06f, 0.005f, t);
                    _outerRing.localScale = new Vector3(r, h, r);
                }

                if (_coreMat != null)
                {
                    Color c = Color.Lerp(new Color(1f, 0.85f, 0.25f, 1f), new Color(0.85f, 0.18f, 0.02f, 1f), t);
                    SetColor(_coreMat, c);
                }

                if (_elapsed >= Duration)
                {
                    Destroy(gameObject);
                }
            }

            private void OnDestroy()
            {
                if (_coreMat != null) Destroy(_coreMat);
                if (_ringMat != null) Destroy(_ringMat);
            }

            private static void SetColor(Material mat, Color col)
            {
                if (mat == null) return;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
            }
        }
    }
}
