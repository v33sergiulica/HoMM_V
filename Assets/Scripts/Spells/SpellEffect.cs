using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using HommClone.World;

namespace HommClone.Spells
{
    /// <summary>
    /// A solid thing in a spell effect that moves, grows and shrinks on its own. Places are relative to the effect.
    /// </summary>
    public struct EffectPiece
    {
        public Mesh mesh;
        public Material material;
        public Vector3 from, to;
        public Vector3 scale;
        public Quaternion rotation;
        public float start, life;    // In seconds
        public float arc;            // How far its path rises above a straight line
        public float ease;           // Above 1 it speeds up on the way, below 1 it slows down
        public float grow, shrink;   // Shares of its life
        public float swirl;          // Degrees it circles the middle of the effect
        public float spin;           // Degrees per second it turns
        public float widen;          // How many times as wide it is in the end
        public bool fades;           // Whether it gets transparent instead of small

        public EffectPiece(Mesh mesh, Material material, Vector3 place, Vector3 scale, float start, float life)
        {
            this.mesh = mesh;
            this.material = material;
            this.scale = scale;
            this.start = start;
            this.life = life;
            from = to = place;
            rotation = Quaternion.identity;
            arc = swirl = spin = 0f;
            ease = widen = 1f;
            grow = 0.15f;
            shrink = 0.35f;
            fades = false;
        }
    }

    /// <summary>
    /// Plays the pieces, the lightning and the sounds of a spell. Only for show: spells do their work on their own.
    /// </summary>
    public sealed class SpellEffect : MonoBehaviour
    {
        private const float FlickerTime = 0.05f;
        private const int BoltPoints = 13;

        private struct Bolt
        {
            public LineRenderer glow, core;
            public Vector3 from, to;
            public float start, life, width, nextFlicker;
        }

        private readonly List<EffectPiece> _pieces = new List<EffectPiece>();
        private readonly List<Transform> _bodies = new List<Transform>();
        private readonly List<Bolt> _bolts = new List<Bolt>();
        private readonly List<(float time, Action action)> _cues = new List<(float, Action)>();
        private float _time;

        private static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        private static MaterialPropertyBlock _tint;

        public float Now => _time;

        public static SpellEffect Begin(Vector3 place)
        {
            var effect = new GameObject("SpellEffect").AddComponent<SpellEffect>();
            effect.transform.position = place;
            return effect;
        }

        public void Add(in EffectPiece piece)
        {
            _pieces.Add(piece);
            _bodies.Add(null);
        }

        public void At(float time, Action action) => _cues.Add((time, action));

        /// <summary>
        /// Lightning between two places in the world.
        /// </summary>
        public void AddBolt(Vector3 from, Vector3 to, Color color, float start, float life, float width)
        {
            _bolts.Add(new Bolt
            {
                glow = CreateLine(GetGlow(color, 0.45f)),
                core = CreateLine(GetGlow(Color.white, 1f)),
                from = from,
                to = to,
                start = start,
                life = life,
                width = width
            });
        }

        private LineRenderer CreateLine(Material material)
        {
            var line = new GameObject("Bolt").AddComponent<LineRenderer>();
            line.transform.SetParent(transform, false);
            line.sharedMaterial = material;
            line.positionCount = BoltPoints;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.enabled = false;
            return line;
        }

        // --- Playing ---

        private void Update()
        {
            _time += Time.deltaTime;
            bool isOver = true;
            for (int i = _cues.Count - 1; i >= 0; i--)
            {
                if (_cues[i].time > _time) continue;
                Action action = _cues[i].action;
                _cues.RemoveAt(i);
                action();
            }
            for (int i = 0; i < _pieces.Count; i++) isOver &= !MovePiece(i);
            for (int i = 0; i < _bolts.Count; i++) isOver &= !Flicker(i);
            if (isOver && _cues.Count == 0) Destroy(gameObject);
        }

        /// <summary>
        /// Returns false once the piece is gone.
        /// </summary>
        private bool MovePiece(int index)
        {
            EffectPiece piece = _pieces[index];
            float age = (_time - piece.start) / piece.life;
            if (age < 0f) return true;
            if (age >= 1f)
            {
                if (_bodies[index] != null) Destroy(_bodies[index].gameObject);
                _bodies[index] = null;
                return false;
            }
            if (_bodies[index] == null) _bodies[index] = CreateBody(piece);

            float way = Mathf.Pow(age, piece.ease);
            Vector3 place = Vector3.Lerp(piece.from, piece.to, way);
            if (piece.swirl != 0f) place = Quaternion.Euler(0f, piece.swirl * age, 0f) * place;
            place.y += 4f * piece.arc * way * (1f - way);

            float size = 1f;
            if (age < piece.grow) size = Mathf.Sin(age / piece.grow * Mathf.PI * 0.5f);
            else if (piece.fades) Fade(_bodies[index], piece.material, 1f - (age - piece.grow) / (1f - piece.grow));
            else if (age > 1f - piece.shrink) size = (1f - age) / piece.shrink;
            float width = Mathf.Lerp(1f, piece.widen, 1f - (1f - age) * (1f - age));
            Transform body = _bodies[index];
            body.localPosition = place;
            body.localRotation = piece.rotation * Quaternion.Euler(0f, piece.spin * (_time - piece.start), 0f);
            body.localScale = Vector3.Scale(piece.scale, new Vector3(width, 1f, width)) * size;
            return true;
        }

        private static void Fade(Transform body, Material material, float share)
        {
            Color color = material.color;
            color.a *= share;
            _tint ??= new MaterialPropertyBlock();
            _tint.SetColor(BaseColor, color);
            body.GetComponent<MeshRenderer>().SetPropertyBlock(_tint);
        }

        private Transform CreateBody(in EffectPiece piece)
        {
            var body = new GameObject("Piece");
            body.transform.SetParent(transform, false);
            body.AddComponent<MeshFilter>().sharedMesh = piece.mesh;
            var bodyRenderer = body.AddComponent<MeshRenderer>();
            bodyRenderer.sharedMaterial = piece.material;
            bodyRenderer.shadowCastingMode = ShadowCastingMode.Off;
            return body.transform;
        }

        private bool Flicker(int index)
        {
            Bolt bolt = _bolts[index];
            if (_time < bolt.start) return true;
            float left = 1f - (_time - bolt.start) / bolt.life;
            if (left <= 0f)
            {
                bolt.glow.enabled = bolt.core.enabled = false;
                return false;
            }
            float width = bolt.width * Mathf.Clamp01(left * 2.5f);
            bolt.glow.widthMultiplier = width;
            bolt.core.widthMultiplier = width * 0.3f;
            if (_time < bolt.nextFlicker) return true;

            bolt.nextFlicker = _time + FlickerTime;
            _bolts[index] = bolt;
            bolt.glow.enabled = bolt.core.enabled = true;
            float jump = Mathf.Min(0.28f, 0.09f * Vector3.Distance(bolt.from, bolt.to));
            for (int i = 0; i < BoltPoints; i++)
            {
                Vector3 place = Vector3.Lerp(bolt.from, bolt.to, i / (BoltPoints - 1f));
                if (i > 0 && i < BoltPoints - 1) place += UnityEngine.Random.insideUnitSphere * jump;
                bolt.glow.SetPosition(i, place);
                bolt.core.SetPosition(i, place);
            }
            return true;
        }

        // --- Materials ---

        private static readonly Dictionary<Color, Material> Glows = new Dictionary<Color, Material>();
        private static Material _rock, _ice, _steel;

        /// <summary>
        /// Colored light, which nothing casts a shadow on.
        /// </summary>
        public static Material GetGlow(Color color, float alpha)
        {
            color.a = alpha;
            if (!Glows.TryGetValue(color, out Material glow) || glow == null)
            {
                Glows[color] = glow = MaterialUtils.CreateURPTransparentUnlitMaterial("SpellGlow", color);
            }
            return glow;
        }

        public static Material Rock => _rock != null ? _rock : _rock = MaterialUtils.CreateURPLitMaterial("SpellRock", new Color(0.66f, 0.54f, 0.42f), null, 0.1f);
        public static Material Steel => _steel != null ? _steel : _steel = MaterialUtils.CreateURPLitMaterial("SpellSteel", new Color(0.72f, 0.80f, 0.95f), null, 0.5f);
        public static Material Ice => _ice != null ? _ice : _ice = MaterialUtils.CreateURPLitMaterial("SpellIce", new Color(0.62f, 0.90f, 1f), null, 0.85f);
    }
}
