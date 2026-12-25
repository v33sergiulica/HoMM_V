using UnityEngine;
using HommClone.Audio;

namespace HommClone.Creatures
{
    /// <summary>
    /// Moves the bones of a troop built in code when it attacks. Troops with an Animator of their own don't have one.
    /// </summary>
    public class TroopAnimator : MonoBehaviour
    {
        // Moments of a bow shot
        private const float BowRaised = 0.26f;
        private const float BowDrawn = 0.62f;
        private const float BowShot = 0.72f;
        private const float BowLowered = 1.0f;
        private const float BowEnd = 1.35f;
        private const float DrawLength = 0.24f;
        private const float ArrowLength = 0.44f;
        private const float ArrowSpeed = 26f;

        private TroopRig _rig;
        private readonly Transform[] _bones = new Transform[System.Enum.GetValues(typeof(TroopBone)).Length];
        private readonly Vector3[] _rest = new Vector3[System.Enum.GetValues(typeof(TroopBone)).Length];
        private float _time = -1f; // Negative while at rest
        private float _speed = 1f;
        private float _pitch = 1f;
        private bool _hasSounded;
        private bool _hasDrawn;
        private Vector3 _aim;

        private bool IsPlaying => _time >= 0f;

        public void Bind(TroopRig rig, Transform[] bones)
        {
            _rig = rig;
            for (int i = 0; i < bones.Length; i++)
            {
                _bones[(int)rig.joints[i].bone] = bones[i];
                _rest[(int)rig.joints[i].bone] = bones[i].localPosition;
            }
            float size = Mathf.InverseLerp(1.1f, 2.1f, rig.height);
            _speed = Mathf.Lerp(1.05f, 0.85f, size); // Big troops are slower and sound deeper
            _pitch = Mathf.Lerp(1.08f, 0.8f, size);
        }

        /// <summary>
        /// Starts the attack of this troop. `aim` is where a shot flies to, in the world. Returns false if it has no animation for this
        /// kind of attack, otherwise `hitDelay` is the time until the blow or the arrow lands.
        /// </summary>
        public bool TryAttack(bool isShot, Vector3 aim, out float hitDelay)
        {
            hitDelay = 0f;
            if (_rig == null || !isActiveAndEnabled || isShot != (_rig.style == AttackStyle.Bow)) return false;
            ResetPose();
            _time = 0f;
            _hasSounded = _hasDrawn = false;
            _aim = aim;
            hitDelay = isShot ? BowShot / _speed + Vector3.Distance(transform.position, aim) / ArrowSpeed : TroopMotion.Of(_rig.style).hit / _speed;
            return true;
        }

        private void OnDisable()
        {
            if (IsPlaying) ResetPose();
        }

        private void Update()
        {
            if (!IsPlaying) return;
            _time += Time.deltaTime * _speed;
            TroopMotion motion = TroopMotion.Of(_rig.style);
            if (_time >= (motion != null ? motion.length : BowEnd))
            {
                ResetPose();
            }
            else if (motion != null)
            {
                motion.Apply(_time, _bones, _rest, _rig.neckBend);
                if (!_hasSounded && _time >= motion.sound) Strike();
            }
            else
            {
                PoseBow();
                if (!_hasDrawn && _time >= BowRaised) Draw();
                if (!_hasSounded && _time >= BowShot) Loose();
            }
        }

        private void ResetPose()
        {
            _time = -1f;
            if (_rig == null) return;
            for (int i = 0; i < _bones.Length; i++)
            {
                if (_bones[i] == null) continue;
                _bones[i].localPosition = _rest[i];
                _bones[i].localRotation = Quaternion.identity;
                _bones[i].localScale = Vector3.one;
            }
        }

        // --- Sword and breath ---

        private void Strike()
        {
            _hasSounded = true;
            if (_rig.style != AttackStyle.Breath)
            {
                Play(CombatSound.Sword);
                return;
            }
            Play(_rig.breath == BreathKind.Acid ? CombatSound.AcidBreath : _rig.breath == BreathKind.Prismatic ? CombatSound.PrismaticBreath : CombatSound.FireBreath);
            Vector3 pivot = _rig.PivotOf(TroopBone.Head);
            foreach (Vector3 mouth in _rig.mouths)
            {
                BreathCloud.Spawn(Bone(TroopBone.Head), mouth - pivot, transform, _rig.breath, TroopMotion.BreathDuration / _speed, _rig.mouths.Count);
            }
        }

        private void Play(CombatSound sound)
        {
            if (AudioManager.Instance != null) AudioManager.Instance.PlayCombatSound(sound, _pitch * Random.Range(0.95f, 1.05f));
        }

        // --- Bow ---

        private void Draw()
        {
            _hasDrawn = true;
            Play(CombatSound.BowDraw);
        }

        private void Loose()
        {
            _hasSounded = true;
            Play(CombatSound.BowShot);
            FlyingArrow.Spawn(Bone(TroopBone.Arrow).position, _aim, ArrowSpeed, _rig.arrowMaterial);
        }

        /// <summary>
        /// Turns the left shoulder to the target, raises the bow to it, draws the string to the chin and lets go.
        /// </summary>
        private void PoseBow()
        {
            float raise = Mathf.SmoothStep(0f, 1f, _time / BowRaised) * (1f - Mathf.SmoothStep(0f, 1f, (_time - BowLowered) / (BowEnd - BowLowered)));
            float draw = _time < BowShot ? Mathf.SmoothStep(0f, 1f, (_time - BowRaised) / (BowDrawn - BowRaised)) : 0f;
            bool isLoose = _time >= BowShot && _time < BowLowered;

            Bone(TroopBone.Upper).localRotation = Quaternion.Euler(-3f * raise, 52f * raise, 0f);
            Bone(TroopBone.Head).localRotation = Quaternion.Euler(3f * raise, -46f * raise, 0f);

            Vector3 shoulderL = PlaceOf(TroopBone.ArmL), shoulderR = PlaceOf(TroopBone.ArmR);
            Vector3 bowRest = _rig.PivotOf(TroopBone.Bow);
            Vector3 arrowRest = _rig.PivotOf(TroopBone.Arrow);
            float armLength = LengthOf(TroopBone.ArmL, TroopBone.ForearmL) + Vector3.Distance(_rig.PivotOf(TroopBone.ForearmL), _rig.handL);
            var bowAim = new Vector3(shoulderL.x * 0.75f, shoulderL.y + 0.07f, shoulderL.z + armLength * 0.93f);
            Vector3 bow = Vector3.Lerp(bowRest, bowAim, raise);
            Vector3 arrow = bow + arrowRest - bowRest + Vector3.back * (DrawLength * draw);
            Vector3 nock = arrow + Vector3.back * (ArrowLength * 0.5f);
            if (_time >= BowShot) nock += Vector3.back * DrawLength; // The hand stays at the chin after the shot

            Bone(TroopBone.Bow).localPosition = bow;
            Bone(TroopBone.Arrow).localPosition = arrow;
            Bone(TroopBone.Arrow).localScale = isLoose ? Vector3.zero : Vector3.one;

            Reach(TroopBone.ArmL, TroopBone.ForearmL, shoulderL, _rig.handL, Vector3.Lerp(_rig.handL, bow, raise), Vector3.Lerp(new Vector3(-0.55f, -0.5f, -0.65f), new Vector3(-0.4f, -0.9f, 0f), raise));
            Reach(TroopBone.ArmR, TroopBone.ForearmR, shoulderR, _rig.handR, Vector3.Lerp(_rig.handR, nock, raise), Vector3.Lerp(new Vector3(0.55f, -0.5f, -0.65f), new Vector3(0.8f, 0.15f, -0.7f), raise));

            // The string runs from the tips of the bow to the hand, or straight between them
            Vector3 offset = bow - bowRest;
            Vector3 middle = (_rig.bowTop + _rig.bowBottom) * 0.5f + offset;
            Vector3 held = Vector3.Lerp(middle, arrow + Vector3.back * (ArrowLength * 0.5f), isLoose ? 0f : raise);
            PullString(TroopBone.StringTop, _rig.bowTop + offset, held, middle - _rig.bowTop - offset);
            PullString(TroopBone.StringBottom, _rig.bowBottom + offset, held, middle - _rig.bowBottom - offset);
        }

        private void PullString(TroopBone bone, Vector3 tip, Vector3 hand, Vector3 atRest)
        {
            Vector3 along = hand - tip;
            Bone(bone).localRotation = Quaternion.FromToRotation(atRest, along);
            Bone(bone).localScale = new Vector3(1f, along.magnitude / atRest.magnitude, 1f);
        }

        /// <summary>
        /// Bends an arm so that its hand gets to `target`, or as close as it can. All places are relative to the troop.
        /// </summary>
        private void Reach(TroopBone upper, TroopBone lower, Vector3 shoulder, Vector3 handAtRest, Vector3 target, Vector3 elbowSide)
        {
            Vector3 upperRest = _rig.PivotOf(lower) - _rig.PivotOf(upper);
            Vector3 lowerRest = handAtRest - _rig.PivotOf(lower);
            float upperLength = upperRest.magnitude, lowerLength = lowerRest.magnitude;
            Vector3 way = target - shoulder;
            float distance = Mathf.Clamp(way.magnitude, Mathf.Abs(upperLength - lowerLength) + 0.01f, upperLength + lowerLength - 0.001f);
            Vector3 direction = way.normalized;
            float along = (upperLength * upperLength - lowerLength * lowerLength + distance * distance) / (2f * distance);
            float bend = Mathf.Sqrt(Mathf.Max(0f, upperLength * upperLength - along * along));
            Vector3 elbow = direction * along + Vector3.ProjectOnPlane(elbowSide, direction).normalized * bend;
            Bone(upper).rotation = transform.rotation * Quaternion.FromToRotation(upperRest, elbow);
            Bone(lower).rotation = transform.rotation * Quaternion.FromToRotation(lowerRest, direction * distance - elbow);
        }

        private Transform Bone(TroopBone bone) => _bones[(int)bone];
        private Vector3 PlaceOf(TroopBone bone) => transform.InverseTransformPoint(Bone(bone).position);
        private float LengthOf(TroopBone from, TroopBone to) => Vector3.Distance(_rig.PivotOf(from), _rig.PivotOf(to));
    }
}
