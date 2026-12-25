using UnityEngine;
using HommClone.Audio;

namespace HommClone.Creatures
{
    /// <summary>
    /// How a troop takes a blow and how it dies: it falls over, falls apart or fades, whatever suits its body.
    /// </summary>
    public partial class TroopAnimator
    {
        private enum Act
        {
            Attack, Flinch, Death
        }

        private const float FallEnd = 0.55f; // When the body hits the ground
        private const float SinkStart = 1.05f;
        private const float DeathEnd = 1.5f;
        private const float FadeEnd = 0.9f;
        private const float Gravity = 13f;

        /// <summary>
        /// Whether the troop is dying and its body has not come to rest yet.
        /// </summary>
        public bool IsFalling => _act == Act.Death && IsPlaying && _time < (_fades ? FadeEnd : FallEnd + 0.2f);

        private Act _act;
        private bool _fades;
        private readonly Vector3[] _loosePlace = new Vector3[TroopRig.BoneCount]; // Where each part was when it came loose, relative to the troop
        private readonly Quaternion[] _looseTurn = new Quaternion[TroopRig.BoneCount];
        private readonly Vector3[] _looseDrift = new Vector3[TroopRig.BoneCount];
        private readonly Quaternion[] _looseTilt = new Quaternion[TroopRig.BoneCount];

        private void Begin(Act act)
        {
            StartBlend(0.1f);
            _act = act;
            _time = 0f;
            _isMoving = false;
        }

        /// <summary>
        /// Jerks back from a blow, unless the troop is in the middle of its own attack. Returns false if it has no animation.
        /// </summary>
        public bool TryFlinch()
        {
            if (_rig == null || !isActiveAndEnabled) return false;
            Play(CombatSound.HitFlesh + (int)_rig.body);
            if (!_isMoving && (!IsPlaying || _act == Act.Flinch)) Begin(Act.Flinch);
            return true;
        }

        /// <summary>
        /// Lets the troop die, after `duration` nothing of it is left to see. Phantoms fade whatever they look like.
        /// </summary>
        public bool TryDie(bool isPhantom, out float duration)
        {
            duration = 0f;
            if (_rig == null || !isActiveAndEnabled) return false;
            _fades = isPhantom || _rig.body == BodyKind.Spirit;
            duration = (_fades ? FadeEnd : DeathEnd) / _speed;
            if (!isPhantom) Play(CombatSound.HitFlesh + (int)_rig.body);
            bool fallsApart = _rig.fallsApart && !_fades;
            if (fallsApart) RememberParts(); // Before the pose changes, so that they fall from where they are
            Begin(Act.Death);
            if (fallsApart || _fades) _blendTime = 1f;
            _hasSounded = false;
            _wisps = 0;
            return true;
        }

        private void PoseDeath()
        {
            float soundAt = _fades ? 0f : _rig.fallsApart ? 0.1f : FallEnd - ImpactInSound;
            if (!_hasSounded && _time >= soundAt)
            {
                _hasSounded = true;
                Play(_fades ? CombatSound.FallSpirit : CombatSound.FallFlesh + (int)_rig.body);
            }
            if (_fades) PoseFading();
            else if (_rig.fallsApart) PoseLoose();
            else PoseFalling();
        }

        private float Sunk => 0.6f * Mathf.Pow(Mathf.Clamp01((_time - SinkStart) / (DeathEnd - SinkStart)), 2f) * _rig.height;

        private void PoseFalling()
        {
            Pose(TroopMotion.Limp);
            float fall = Mathf.Pow(Mathf.Clamp01(_time / FallEnd), 2.4f);
            float bounce = _time < FallEnd ? 0f : 0.07f * Mathf.Exp((FallEnd - _time) * 9f) * Mathf.Abs(Mathf.Sin((_time - FallEnd) * 16f));
            Transform root = Bone(TroopBone.Root);
            root.localRotation = Quaternion.SlerpUnclamped(Quaternion.identity, _rig.Lying, fall - bounce);
            root.localPosition = _rest[(int)TroopBone.Root] + _rig.fallShift * fall + Vector3.down * Sunk;
        }

        private void RememberParts()
        {
            Quaternion toTroop = Quaternion.Inverse(transform.rotation);
            for (int i = 0; i < _bones.Length; i++)
            {
                if (_bones[i] == null) continue;
                _loosePlace[i] = PlaceOf((TroopBone)i);
                _looseTurn[i] = toTroop * _bones[i].rotation;
                float angle = Random.Range(0f, Mathf.PI * 2f);
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                _looseDrift[i] = direction * Random.Range(0.1f, 0.45f);
                _looseTilt[i] = Quaternion.AngleAxis(Random.Range(72f, 98f), Vector3.Cross(Vector3.up, direction));
            }
        }

        /// <summary>
        /// Drops every part on its own, the lowest ones first. The one with the legs or the belly falls over like a whole body.
        /// </summary>
        private void PoseLoose()
        {
            float fall = Mathf.Pow(Mathf.Clamp01(_time / FallEnd), 2.4f);
            foreach (TroopRig.Joint joint in _rig.joints)
            {
                int i = (int)joint.bone;
                if (joint.bone >= TroopBone.LegL && joint.bone <= TroopBone.HindShinR) continue; // Legs stay on the body
                if (joint.bone == TroopBone.Root)
                {
                    _bones[i].localRotation = Quaternion.Slerp(_looseTurn[i], _rig.Lying, fall);
                    _bones[i].localPosition = Vector3.Lerp(_loosePlace[i], _rest[i] + _rig.fallShift, fall) + Vector3.down * Sunk;
                    continue;
                }
                float ground = Mathf.Min(_loosePlace[i].y, 0.09f * _rig.height);
                float landing = Mathf.Sqrt(2f * (_loosePlace[i].y - ground) / Gravity) + 0.001f;
                float time = Mathf.Max(0f, _time - 0.1f * _loosePlace[i].y);
                float share = Mathf.Clamp01(time / landing);
                float hop = time < landing ? 0f : 0.1f * Mathf.Exp((landing - time) * 8f) * Mathf.Abs(Mathf.Sin((time - landing) * 14f));
                Vector3 place = _loosePlace[i] + _looseDrift[i] * Mathf.Min(time, landing * 1.4f);
                place.y = Mathf.Lerp(_loosePlace[i].y, ground, share * share) + hop - Sunk;
                Quaternion turn = Quaternion.Slerp(Quaternion.identity, _looseTilt[i], share * share) * _looseTurn[i];
                _bones[i].SetPositionAndRotation(transform.TransformPoint(place), transform.rotation * turn);
            }
        }

        /// <summary>
        /// Draws the troop out into a thin wisp that rises and is gone.
        /// </summary>
        private void PoseFading()
        {
            float share = Mathf.Clamp01(_time / FadeEnd);
            Transform root = Bone(TroopBone.Root);
            float width = 1f - Mathf.SmoothStep(0f, 1f, share);
            root.localScale = new Vector3(width, (1f + 0.7f * share) * Mathf.Clamp01((1f - share) * 6f), width);
            root.localPosition = _rest[(int)TroopBone.Root] + Vector3.up * (0.45f * share * share);
            root.localRotation = Quaternion.Euler(0f, 160f * share * share, 0f);
            for (int due = (int)(share * 8f); _wisps < due; _wisps++)
            {
                Vector3 place = transform.TransformPoint(new Vector3(0f, _rig.height * Random.Range(0.2f, 0.9f), 0f));
                MagicBolt.Burst(place, BodyMaterial, 0.05f * _rig.height, 5, Vector3.up * 0.9f);
            }
        }

        private int _wisps;
        private Material BodyMaterial => _rig.shotMaterial != null ? _rig.shotMaterial : GetComponentInChildren<Renderer>().sharedMaterial;
    }
}
