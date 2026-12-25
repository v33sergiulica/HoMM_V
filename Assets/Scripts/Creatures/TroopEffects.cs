using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using HommClone.Audio;

namespace HommClone.Creatures
{
    /// <summary>
    /// An arrow or a thrown spear on its way to a target. Only for show: the shot lands on its own.
    /// </summary>
    public class FlyingArrow : MonoBehaviour
    {
        private Vector3 _from, _to;
        private float _time, _duration, _stuckTime;
        private Transform _target;

        public static FlyingArrow Spawn(Vector3 from, Vector3 to, float speed, Material shaft, Material tip, float length = 0.5f)
        {
            var arrow = new GameObject("FlyingArrow").AddComponent<FlyingArrow>();
            arrow._from = from;
            arrow._to = to;
            arrow._duration = Mathf.Max(0.05f, Vector3.Distance(from, to) / speed);
            AddPart(arrow.transform, ProceduralCreatureVisualBuilder.ArrowShaftMesh, shaft, Vector3.zero, new Vector3(0.035f, length, 0.035f));
            AddPart(arrow.transform, ProceduralCreatureVisualBuilder.ArrowTipMesh, tip, new Vector3(0f, 0f, length * 0.48f), new Vector3(0.09f, 0.08f + length * 0.12f, 0.09f));
            arrow.Move();
            return arrow;
        }

        /// <summary>
        /// Lets it stay in `target` for a while after it has hit.
        /// </summary>
        public void StickTo(Transform target, float seconds)
        {
            _target = target;
            _stuckTime = seconds;
        }

        private static void AddPart(Transform arrow, Mesh mesh, Material material, Vector3 place, Vector3 scale)
        {
            var part = new GameObject("Part");
            part.transform.SetParent(arrow, false);
            part.transform.localPosition = place;
            part.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            part.transform.localScale = scale;
            part.AddComponent<MeshFilter>().sharedMesh = mesh;
            part.AddComponent<MeshRenderer>().sharedMaterial = material;
        }

        private void Update()
        {
            _time += Time.deltaTime;
            if (_time < _duration)
            {
                Move();
                return;
            }
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCombatSound(CombatSound.ArrowHit, Random.Range(0.93f, 1.07f));
            if (_target != null) transform.SetParent(_target, true);
            Destroy(gameObject, _target != null ? _stuckTime : 0f);
            enabled = false;
        }

        private void Move()
        {
            float share = _time / _duration;
            float height = Vector3.Distance(_from, _to) * 0.07f;
            transform.position = Vector3.Lerp(_from, _to, share) + Vector3.up * (4f * height * share * (1f - share));
            Vector3 direction = _to - _from + Vector3.up * (4f * height * (1f - 2f * share));
            if (direction.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(direction);
        }
    }

    /// <summary>
    /// The rope between a thrower's hand and a harpoon. It gets taut when the harpoon hits, and is hauled in when that is gone.
    /// </summary>
    public class HarpoonRope : MonoBehaviour
    {
        private const int Points = 14;
        private const float HaulTime = 0.3f;
        private Transform _hand, _harpoon;
        private Vector3 _end;
        private LineRenderer _line;
        private float _slack = 0.45f, _hauled;

        public static void Spawn(Transform hand, Transform harpoon)
        {
            var rope = new GameObject("HarpoonRope").AddComponent<HarpoonRope>();
            rope._hand = hand;
            rope._harpoon = harpoon;
            rope._line = rope.gameObject.AddComponent<LineRenderer>();
            rope._line.sharedMaterial = ProceduralCreatureVisualBuilder.RopeMaterial;
            rope._line.positionCount = Points;
            rope._line.widthMultiplier = 0.075f;
            rope._line.shadowCastingMode = ShadowCastingMode.Off;
            rope.LateUpdate();
        }

        private void LateUpdate() // After the hand and the target have moved
        {
            if (_harpoon != null)
            {
                _end = _harpoon.position;
                if (_harpoon.parent != null) _slack = Mathf.MoveTowards(_slack, 0f, 4f * Time.deltaTime);
            }
            else _hauled += Time.deltaTime / HaulTime;
            if (_hand == null || _hauled >= 1f)
            {
                Destroy(gameObject);
                return;
            }

            Vector3 start = _hand.position;
            Vector3 end = Vector3.Lerp(_end, start, _hauled);
            for (int i = 0; i < Points; i++)
            {
                float share = i / (Points - 1f);
                _line.SetPosition(i, Vector3.Lerp(start, end, share) + Vector3.down * (4f * _slack * share * (1f - share)));
            }
        }
    }

    /// <summary>
    /// Lets a model that has no death animation of its own fall on its back.
    /// </summary>
    public class FallingBody : MonoBehaviour
    {
        public const float Duration = 1.25f;
        private const float FallEnd = 0.55f;
        private Quaternion _upright;
        private float _time;

        private void Awake() => _upright = transform.localRotation;

        private void Update()
        {
            _time += Time.deltaTime;
            transform.localRotation = _upright * Quaternion.Euler(-86f * Mathf.Pow(Mathf.Clamp01(_time / FallEnd), 2.4f), 0f, 0f);
        }
    }

    /// <summary>
    /// A ball of magic, or the shot of a tube, that leaves a trail and bursts at its target. Only for show, like an arrow.
    /// </summary>
    public class MagicBolt : MonoBehaviour
    {
        private const float TrailPerSecond = 60f;
        private const float SparkLife = 0.3f;
        private const int BurstSparks = 12;

        private struct Spark
        {
            public Transform body;
            public Vector3 velocity;
            public float age, size;
        }

        private readonly List<Spark> _sparks = new List<Spark>();
        private Vector3 _from, _to;
        private Material _material;
        private CombatSound? _hitSound;
        private Transform _core;
        private float _size, _time, _duration;
        private int _trail;

        public static void Spawn(Vector3 from, Vector3 to, float speed, Material material, float size, CombatSound? hitSound)
        {
            var bolt = new GameObject("MagicBolt").AddComponent<MagicBolt>();
            bolt._from = from;
            bolt._to = to;
            bolt._duration = Mathf.Max(0.05f, Vector3.Distance(from, to) / speed);
            bolt._material = material;
            bolt._size = size;
            bolt._hitSound = hitSound;
            bolt._core = bolt.AddBall(from, size);
            for (int i = 0; i < 5; i++) bolt.AddSpark(from, ((to - from).normalized + Random.insideUnitSphere) * 1.6f, size * 0.7f);
        }

        /// <summary>
        /// Only sparks, which drift apart and along `drift`.
        /// </summary>
        public static void Burst(Vector3 place, Material material, float size, int count, Vector3 drift)
        {
            var burst = new GameObject("Burst").AddComponent<MagicBolt>();
            burst._material = material;
            for (int i = 0; i < count; i++) burst.AddSpark(place + Random.insideUnitSphere * 0.2f, drift + Random.insideUnitSphere * 0.7f, size * Random.Range(0.6f, 1.2f));
        }

        private Transform AddBall(Vector3 place, float size)
        {
            var ball = new GameObject("Ball");
            ball.transform.SetParent(transform, false);
            ball.transform.SetPositionAndRotation(place, Random.rotation);
            ball.transform.localScale = Vector3.one * size;
            ball.AddComponent<MeshFilter>().sharedMesh = ProceduralCreatureVisualBuilder.PuffMesh;
            var ballRenderer = ball.AddComponent<MeshRenderer>();
            ballRenderer.sharedMaterial = _material;
            ballRenderer.shadowCastingMode = ShadowCastingMode.Off;
            return ball.transform;
        }

        private void AddSpark(Vector3 place, Vector3 velocity, float size)
        {
            _sparks.Add(new Spark { body = AddBall(place, size), velocity = velocity, size = size });
        }

        private void Update()
        {
            _time += Time.deltaTime;
            if (_core != null) Fly();
            for (int i = _sparks.Count - 1; i >= 0; i--)
            {
                Spark spark = _sparks[i];
                spark.age += Time.deltaTime / SparkLife;
                if (spark.age >= 1f)
                {
                    Destroy(spark.body.gameObject);
                    _sparks.RemoveAt(i);
                    continue;
                }
                spark.body.position += spark.velocity * Time.deltaTime;
                spark.body.localScale = Vector3.one * (spark.size * (1f - spark.age));
                _sparks[i] = spark;
            }
            if (_core == null && _sparks.Count == 0) Destroy(gameObject);
        }

        private void Fly()
        {
            for (int due = (int)(Mathf.Min(_time, _duration) * TrailPerSecond); _trail < due; _trail++)
            {
                AddSpark(PlaceAt((_trail + 1) / TrailPerSecond), Random.insideUnitSphere * 0.4f, _size * 0.75f);
            }
            _core.position = PlaceAt(_time);
            if (_time < _duration) return;

            Destroy(_core.gameObject);
            _core = null;
            for (int i = 0; i < BurstSparks; i++) AddSpark(_to, Random.onUnitSphere * Random.Range(1.4f, 3f), _size * Random.Range(0.6f, 1.1f));
            if (_hitSound.HasValue && AudioManager.Instance != null) AudioManager.Instance.PlayCombatSound(_hitSound.Value, Random.Range(0.93f, 1.07f));
        }

        private Vector3 PlaceAt(float time) => Vector3.Lerp(_from, _to, time / _duration);
    }

    /// <summary>
    /// Fire, acid or light that a beast breathes: puffs that leave its mouth, grow, change color and fade.
    /// </summary>
    public class BreathCloud : MonoBehaviour
    {
        private const float PuffsPerSecond = 96f;
        private const float PuffLife = 0.55f;
        private const float PuffSpeed = 6.2f;

        private struct Puff
        {
            public Transform body;
            public MeshRenderer renderer;
            public Vector3 velocity;
            public float age;
            public float size;
        }

        private Transform _head;
        private Transform _troop;
        private Vector3 _mouth; // Relative to the head
        private Material[] _materials;
        private Puff[] _puffs;
        private int _count;
        private float _time, _duration;

        public static void Spawn(Transform head, Vector3 mouth, Transform troop, BreathKind kind, float duration, int mouths)
        {
            var cloud = new GameObject("BreathCloud").AddComponent<BreathCloud>();
            cloud._head = head;
            cloud._mouth = mouth;
            cloud._troop = troop;
            cloud._materials = ProceduralCreatureVisualBuilder.GetBreathMaterials(kind);
            cloud._duration = duration;
            cloud._puffs = new Puff[Mathf.CeilToInt(PuffsPerSecond * duration / Mathf.Sqrt(mouths))];
        }

        private void Update()
        {
            float step = Time.deltaTime;
            _time += step;
            int due = _head == null ? _count : Mathf.Min(_puffs.Length, Mathf.CeilToInt(_puffs.Length * _time / _duration));
            while (_count < due) Emit();

            bool isDone = _count == _puffs.Length || _head == null;
            for (int i = 0; i < _count; i++)
            {
                Puff puff = _puffs[i];
                if (puff.body == null) continue;
                puff.age += step / PuffLife;
                if (puff.age >= 1f)
                {
                    Destroy(puff.body.gameObject);
                    puff.body = null;
                }
                else
                {
                    isDone = false;
                    puff.velocity *= Mathf.Exp(-2.2f * step);
                    puff.velocity += Vector3.up * (1.2f * step);
                    puff.body.position += puff.velocity * step;
                    puff.body.localScale = Vector3.one * (puff.size * Mathf.Lerp(0.25f, 1f, puff.age * 2f) * Mathf.Clamp01((1f - puff.age) * 2.5f));
                    puff.renderer.sharedMaterial = _materials[Mathf.Min(_materials.Length - 1, (int)(puff.age * _materials.Length))];
                }
                _puffs[i] = puff;
            }
            if (isDone) Destroy(gameObject);
        }

        private void Emit()
        {
            var body = new GameObject("Puff");
            body.transform.SetParent(transform, false);
            body.transform.position = _head.TransformPoint(_mouth);
            body.transform.rotation = Random.rotation;
            body.AddComponent<MeshFilter>().sharedMesh = ProceduralCreatureVisualBuilder.PuffMesh;
            var puffRenderer = body.AddComponent<MeshRenderer>();
            puffRenderer.shadowCastingMode = ShadowCastingMode.Off;
            Vector3 direction = Vector3.Slerp(_head.forward, _troop.forward, 0.6f) + Random.insideUnitSphere * 0.2f;
            body.transform.position += direction * Random.Range(0f, 0.12f);
            _puffs[_count++] = new Puff
            {
                body = body.transform,
                renderer = puffRenderer,
                velocity = direction * (PuffSpeed * Random.Range(0.75f, 1.1f)),
                age = 0f,
                size = Random.Range(0.30f, 0.58f)
            };
        }
    }
}
