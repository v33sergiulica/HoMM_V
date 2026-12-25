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
        private float _time, _duration;

        public static void Spawn(Vector3 from, Vector3 to, float speed, Material shaft, Material tip, float length = 0.5f)
        {
            var arrow = new GameObject("FlyingArrow").AddComponent<FlyingArrow>();
            arrow._from = from;
            arrow._to = to;
            arrow._duration = Mathf.Max(0.05f, Vector3.Distance(from, to) / speed);
            AddPart(arrow.transform, ProceduralCreatureVisualBuilder.ArrowShaftMesh, shaft, Vector3.zero, new Vector3(0.035f, length, 0.035f));
            AddPart(arrow.transform, ProceduralCreatureVisualBuilder.ArrowTipMesh, tip, new Vector3(0f, 0f, length * 0.48f), new Vector3(0.09f, 0.08f + length * 0.12f, 0.09f));
            arrow.Move();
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
            Destroy(gameObject);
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
