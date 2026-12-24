using System.Collections.Generic;
using UnityEngine;
using HommClone.Creatures;

namespace HommClone.Spells
{
    /// <summary>
    /// Short burst of light: a sphere that flares up over a ring that spreads out.
    /// </summary>
    public sealed class SpellBurstVfx : MonoBehaviour
    {
        private const float Duration = 0.55f;
        private float _elapsed;
        private float _size;
        private Color _color;
        private Transform _coreSphere;
        private Transform _outerRing;
        private Material _coreMat;
        private Material _ringMat;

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

        /// <summary>
        /// Shows a spell where it strikes: on every victim, over its whole area, or both.
        /// </summary>
        public static void Play(Spell spell, Vector2Int tile, bool isTurned, List<SpellHit> hits)
        {
            Color color = GetColor(spell.Element);
            var gridManager = FindFirstObjectByType<Grid.GridManager>();
            Grid.Tile centre = gridManager != null ? gridManager.GetTileAt(tile) : null;
            switch (spell.Shape)
            {
                case SpellShape.Cross:
                case SpellShape.Square3:
                case SpellShape.Ring:
                    if (centre != null) Spawn(centre.transform.position, color, 1f);
                    break;

                case SpellShape.Square5:
                    if (centre != null) Spawn(centre.transform.position, color, 1.7f);
                    break;

                case SpellShape.Wall:
                    for (int side = -1; side <= 1; side++)
                    {
                        Grid.Tile part = gridManager != null ? gridManager.GetTileAt(tile + (isTurned ? Vector2Int.up : Vector2Int.right) * side) : null;
                        if (part != null) Spawn(part.transform.position, color, 0.45f);
                    }
                    break;

                default:
                    foreach (SpellHit hit in hits) Spawn(hit.stack.transform.position, color, hit.rockDamage > 0 ? 1f : 0.6f);
                    break;
            }
        }

        public static void Play(CreatureStack stack, Color color) => Play(stack.transform.position, color);
        public static void Play(Vector3 position, Color color) => Spawn(position, color, 0.6f);

        private static void Spawn(Vector3 position, Color color, float size)
        {
            GameObject root = new GameObject("SpellBurstVFX");
            root.transform.position = position + Vector3.up * 0.45f;
            SpellBurstVfx burst = root.AddComponent<SpellBurstVfx>();
            burst._size = size;
            burst._color = color;
            burst.Build();
        }

        private void Build()
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null) shader = Shader.Find("Sprites/Default");

            _coreSphere = CreatePart(PrimitiveType.Sphere, "BlastCore", shader, Color.Lerp(_color, Color.white, 0.35f), out _coreMat);
            _coreSphere.localScale = Vector3.one * (0.4f * _size);
            _outerRing = CreatePart(PrimitiveType.Cylinder, "BlastRing", shader, _color, out _ringMat);
            _outerRing.localPosition = new Vector3(0f, -0.25f, 0f);
            _outerRing.localScale = new Vector3(0.6f * _size, 0.04f, 0.6f * _size);
        }

        private Transform CreatePart(PrimitiveType type, string partName, Shader shader, Color color, out Material material)
        {
            material = null;
            GameObject part = GameObject.CreatePrimitive(type);
            part.name = partName;
            part.transform.SetParent(transform, false);
            if (part.TryGetComponent(out Collider partCollider)) Destroy(partCollider);
            if (shader != null && part.TryGetComponent(out Renderer partRenderer))
            {
                material = new Material(shader);
                SetColor(material, color);
                partRenderer.sharedMaterial = material;
                partRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                partRenderer.receiveShadows = false;
            }
            return part.transform;
        }

        private void Update()
        {
            _elapsed += Time.deltaTime;
            float t = Mathf.Clamp01(_elapsed / Duration);

            float core = t < 0.45f ? Mathf.Lerp(0.45f, 2.25f, t / 0.45f) : Mathf.Lerp(2.25f, 0.15f, (t - 0.45f) / 0.55f);
            _coreSphere.localScale = Vector3.one * (core * _size);
            float ring = Mathf.Lerp(0.6f, 3.1f, t) * _size;
            _outerRing.localScale = new Vector3(ring, Mathf.Lerp(0.06f, 0.005f, t), ring);
            SetColor(_coreMat, Color.Lerp(Color.Lerp(_color, Color.white, 0.45f), _color * 0.8f, t));

            if (_elapsed >= Duration) Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (_coreMat != null) Destroy(_coreMat);
            if (_ringMat != null) Destroy(_ringMat);
        }

        private static void SetColor(Material material, Color color)
        {
            if (material == null) return;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (material.HasProperty("_Color")) material.SetColor("_Color", color);
        }
    }
}
