using UnityEngine;
using HommClone.Audio;

namespace HommClone.Creatures
{
    /// <summary>
    /// Moves the bones of a troop built in code when it attacks. Troops with an Animator of their own don't have one.
    /// </summary>
    public partial class TroopAnimator : MonoBehaviour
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
        private readonly Transform[] _bones = new Transform[TroopRig.BoneCount];
        private readonly Vector3[] _rest = new Vector3[TroopRig.BoneCount];
        private float _time = -1f; // Negative while at rest
        private float _speed = 1f;
        private float _pitch = 1f;
        private bool _hasSounded;
        private bool _hasDrawn;
        private bool _isShot;
        private bool _hasShot;
        private Vector3 _aim;

        public bool IsPlaying => _time >= 0f;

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
            _idleTime = Random.Range(0f, 20f); // So that troops don't breathe in step
        }

        /// <summary>
        /// Starts the attack of this troop. `aim` is where a shot flies to, in the world. Returns false if it has no animation for this
        /// kind of attack, otherwise `hitDelay` is the time until the blow or the arrow lands.
        /// </summary>
        public bool TryAttack(bool isShot, Vector3 aim, out float hitDelay)
        {
            hitDelay = 0f;
            if (_rig == null || !isActiveAndEnabled || _act == Act.Death || !CanPlay(isShot)) return false;
            Begin(Act.Attack);
            _hasSounded = _hasDrawn = false;
            _hasShot = false;
            _aim = aim;
            _isShot = isShot;
            float distance = isShot ? Vector3.Distance(transform.position, aim) : 0f;
            hitDelay = Style switch
            {
                AttackStyle.Bow => BowShot / _speed + distance / ArrowSpeed,
                AttackStyle.Gun => GunShot / _speed + distance / BoltSpeed,
                AttackStyle.Cast => MagicReleased / _speed + distance / MagicSpeed,
                AttackStyle.Hurl => MagicReleased / _speed + distance / MagicSpeed,
                AttackStyle.Spear => isShot ? ThrowReleased / _speed + distance / SpearSpeed : SpearHit / _speed,
                _ => TroopMotion.Of(Style).hit / _speed
            };
            return true;
        }

        private AttackStyle Style => _isShot ? _rig.shotStyle : _rig.style;

        private bool CanPlay(bool isShot) => (isShot ? _rig.shotStyle : _rig.style) != AttackStyle.None;

        private float Length => _act != Act.Attack ? _act == Act.Flinch ? LengthOf(TroopMotion.Flinch) : DeathEnd : Style switch
        {
            AttackStyle.Bow => BowEnd,
            AttackStyle.Gun => GunEnd,
            AttackStyle.Cast => CastEnd,
            AttackStyle.Spear => _isShot ? ThrowEnd : SpearEnd,
            _ => LengthOf(TroopMotion.Of(Style))
        };

        private float LengthOf(TroopMotion motion) => motion.length + (_rig.extraHeads.Count + (_rig.hasSecondArms ? 1 : 0)) * HeadDelay;

        private void OnDisable()
        {
            _isMoving = false;
            ResetPose();
        }

        private void Update()
        {
            if (_rig == null) return;
            ClearPose();
            if (!IsPlaying)
            {
                if (_isMoving) PoseMoving();
                else PoseIdle();
                Blend();
                return;
            }
            _time += Time.deltaTime * _speed;
            if (_act == Act.Death)
            {
                PoseDeath();
            }
            else if (_time >= Length)
            {
                _time = -1f;
                PoseIdle();
            }
            else if (_act == Act.Flinch)
            {
                Pose(TroopMotion.Flinch);
            }
            else if (Style == AttackStyle.Bow)
            {
                PoseBow();
                if (!_hasDrawn && _time >= BowRaised) Draw();
                if (!_hasSounded && _time >= BowShot) Loose();
            }
            else if (Style == AttackStyle.Gun)
            {
                PoseGun();
                if (!_hasShot && _time >= GunShot) Shoot();
            }
            else if (Style == AttackStyle.Cast)
            {
                PoseCast();
                Conjure();
            }
            else if (Style == AttackStyle.Spear && _isShot)
            {
                PoseThrow();
                if (!_hasSounded && _time >= ThrowReleased) Throw();
            }
            else if (Style == AttackStyle.Spear)
            {
                PoseThrust();
                if (!_hasSounded && _time >= SpearHit - ImpactInSound) Strike();
            }
            else
            {
                TroopMotion motion = TroopMotion.Of(Style);
                Pose(motion);
                if (Style == AttackStyle.Hurl) Conjure();
                else if (!_hasSounded && _time >= motion.sound) Strike();
            }
            Blend();
        }

        /// <summary>
        /// Puts the whole troop where a motion wants it now.
        /// </summary>
        private void Pose(TroopMotion motion)
        {
            motion.Apply(_time, _bones, _rest, _rig.neckBend);
            MoveHand(motion, true);
            MoveHand(motion, false);
            for (int i = 0; i < _rig.extraHeads.Count; i++)
            {
                float time = _time - (i + 1) * HeadDelay;
                motion.ApplyTo(Bone(TroopRig.ExtraBone(i, 0)), TroopBone.Neck, time);
                motion.ApplyTo(Bone(TroopRig.ExtraBone(i, 1)), TroopBone.Head, time);
                motion.ApplyTo(Bone(TroopRig.ExtraBone(i, 2)), TroopBone.Jaw, time);
            }
            if (_rig.hasSecondArms)
            {
                motion.ApplyTo(Bone(TroopRig.ExtraBone(0, 0)), TroopBone.ArmL, _time - HeadDelay);
                motion.ApplyTo(Bone(TroopRig.ExtraBone(0, 1)), TroopBone.ForearmL, _time - HeadDelay);
                motion.ApplyTo(Bone(TroopRig.ExtraBone(1, 0)), TroopBone.ArmR, _time - HeadDelay);
                motion.ApplyTo(Bone(TroopRig.ExtraBone(1, 1)), TroopBone.ForearmR, _time - HeadDelay);
            }
            if (_rig.isMounted && _act == Act.Attack) TroopMotion.Charge.Apply(_time / motion.hit, _bones, _rest, 1f);
            HoldWeapons();
        }

        /// <summary>
        /// Keeps everything that has a bone of its own in the hands, once the arms are where they should be.
        /// </summary>
        private void HoldWeapons()
        {
            if (_rig.holdsWithBoth) FollowWithLeftHand(Bone(TroopBone.ForearmR));
            FollowHand(TroopBone.Weapon, TroopBone.ForearmR);
            FollowHand(TroopBone.Bow, TroopBone.ForearmL);
            if (_rig.shotStyle == AttackStyle.Bow)
            {
                bool isInRightHand = Vector3.Distance(_rig.PivotOf(TroopBone.Arrow), _rig.handR) < 0.15f;
                FollowHand(TroopBone.Arrow, isInRightHand ? TroopBone.ForearmR : TroopBone.ForearmL);
            }
        }

        private void ResetPose()
        {
            _time = -1f;
            _blendTime = 1f;
            if (_rig != null) ClearPose();
        }

        private const float HeadDelay = 0.06f; // Several heads or pairs of arms strike one after the other

        /// <summary>
        /// Brings a hand to where the motion wants it, for motions that lead the hands to the target.
        /// </summary>
        private void MoveHand(TroopMotion motion, bool isLeft)
        {
            TroopBone upper = isLeft ? TroopBone.ArmL : TroopBone.ArmR, lower = isLeft ? TroopBone.ForearmL : TroopBone.ForearmR;
            if (Bone(upper) == null) return;
            Vector3 hand = isLeft ? _rig.handL : _rig.handR;
            float length = _rig.Has(lower) ? LengthOf(upper, lower) + Vector3.Distance(_rig.PivotOf(lower), hand) : Vector3.Distance(_rig.PivotOf(upper), hand);
            Vector3 rest = Quaternion.Inverse(transform.rotation) * Bone(TroopBone.Upper).rotation * (hand - _rig.PivotOf(upper)) / length;
            if (!motion.TryGetHand(isLeft, _time, rest, out Vector3 place)) return;

            Vector3 shoulder = PlaceOf(upper);
            if (_rig.Has(lower)) Reach(upper, lower, shoulder, hand, shoulder + place * length, new Vector3(isLeft ? -0.7f : 0.7f, -0.45f, -0.5f));
            else Bone(upper).rotation = transform.rotation * Quaternion.FromToRotation(hand - _rig.PivotOf(upper), place);
        }

        /// <summary>
        /// Keeps something that has a bone of its own in a hand while the arm swings.
        /// </summary>
        private void FollowHand(TroopBone held, TroopBone forearm)
        {
            if (Bone(held) == null) return;
            Bone(held).SetPositionAndRotation(Bone(forearm).TransformPoint(_rig.PivotOf(held) - _rig.PivotOf(forearm)), Bone(forearm).rotation);
        }

        /// <summary>
        /// Keeps the left hand where it holds the weapon, which moves with `holder` and the right hand.
        /// </summary>
        private void FollowWithLeftHand(Transform holder)
        {
            Vector3 pivot = holder == Bone(TroopBone.ForearmR) ? _rig.PivotOf(TroopBone.ForearmR) : _rig.handR;
            Vector3 grip = transform.InverseTransformPoint(holder.TransformPoint(_rig.handL - pivot));
            Reach(TroopBone.ArmL, TroopBone.ForearmL, PlaceOf(TroopBone.ArmL), _rig.handL, grip, new Vector3(-0.55f, -0.5f, -0.65f));
        }

        // --- Blows and breath ---

        private const float ImpactInSound = 0.12f; // The sounds of heavy weapons begin with the swing

        private void Strike()
        {
            _hasSounded = true;
            if (Style != AttackStyle.Breath)
            {
                Play(Style switch
                {
                    AttackStyle.Axe => CombatSound.Axe,
                    AttackStyle.Hammer => CombatSound.Hammer,
                    AttackStyle.Scythe => CombatSound.Scythe,
                    AttackStyle.Spear => CombatSound.Spear,
                    AttackStyle.Daggers => CombatSound.Daggers,
                    AttackStyle.Whirl => CombatSound.Whirl,
                    AttackStyle.Punch => CombatSound.Punch,
                    AttackStyle.Claw => CombatSound.Claw,
                    AttackStyle.Slam => CombatSound.Slam,
                    AttackStyle.Bite => CombatSound.Bite,
                    AttackStyle.Gore => CombatSound.Gore,
                    AttackStyle.Staff => CombatSound.Staff,
                    AttackStyle.Butt => CombatSound.Staff,
                    AttackStyle.Whip => CombatSound.Whip,
                    _ => CombatSound.Sword
                });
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
            FlyingArrow.Spawn(Bone(TroopBone.Arrow).position, _aim, ArrowSpeed, _rig.arrowMaterial, _rig.tipMaterial);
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
        /// Returns where the hand ends up.
        /// </summary>
        private Vector3 Reach(TroopBone upper, TroopBone lower, Vector3 shoulder, Vector3 handAtRest, Vector3 target, Vector3 elbowSide)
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
            return shoulder + direction * distance;
        }

        private Transform Bone(TroopBone bone) => _bones[(int)bone];
        private Vector3 PlaceOf(TroopBone bone) => transform.InverseTransformPoint(Bone(bone).position);
        private float LengthOf(TroopBone from, TroopBone to) => Vector3.Distance(_rig.PivotOf(from), _rig.PivotOf(to));
    }
}
