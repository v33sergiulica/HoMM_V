using UnityEngine;
using HommClone.Audio;

namespace HommClone.Creatures
{
    /// <summary>
    /// Thrusts and throws of spears, pitchforks and lances. The hands follow the shaft, so these are placed in code like the bow.
    /// </summary>
    public partial class TroopAnimator
    {
        // Moments of a thrust
        private const float SpearLowered = 0.26f;
        private const float SpearHit = 0.42f;
        private const float SpearHeld = 0.56f;
        private const float SpearEnd = 1.0f;

        // Moments of a throw
        private const float ThrowRaised = 0.36f;
        private const float ThrowReleased = 0.52f;
        private const float ThrowHeld = 0.68f;
        private const float NextSpear = 0.95f;
        private const float ThrowEnd = 1.3f;
        private const float SpearSpeed = 17f;

        /// <summary>
        /// Lowers the spear to the target, pulls it back and drives it forward with a step. Riders let their mount rear up and charge.
        /// </summary>
        private void PoseThrust()
        {
            float back = 1f - Mathf.SmoothStep(0f, 1f, (_time - SpearHeld) / (SpearEnd - SpearHeld));
            float ready = Mathf.SmoothStep(0f, 1f, _time / SpearLowered) * back;
            float thrust = Mathf.Pow(Mathf.Clamp01((_time - SpearLowered) / (SpearHit - SpearLowered)), 1.6f) * back;
            float pull = ready * (1f - thrust);

            MoveRoot(_rig.isMounted ? 0.34f * thrust - 0.08f * pull : 0.26f * thrust - 0.06f * pull, _rig.isMounted ? 3f * thrust - 9f * pull : 0f);
            TurnWaist(9f * thrust - 4f * pull, _rig.isMounted ? 6f * pull - 10f * thrust : 26f * pull - 24f * thrust);

            Vector3 rest = InBody(_rig.handR);
            Vector3 drawn, stab;
            if (_rig.isMounted)
            {
                drawn = InBody(_rig.handR + new Vector3(0f, 0.04f, -0.14f));
                stab = InBody(_rig.handR + new Vector3(-0.04f, 0.02f, 0.18f));
            }
            else
            {
                Vector3 shoulder = PlaceOf(TroopBone.ArmR);
                drawn = shoulder + new Vector3(0.12f, -0.55f, -0.3f) * ArmLengthR;
                stab = shoulder + new Vector3(-0.15f, -0.25f, 0.92f) * ArmLengthR;
            }
            HoldWeapon(Vector3.Lerp(Vector3.Lerp(rest, drawn, ready), stab, thrust), new Vector3(0f, -0.06f, 1f), ready, new Vector3(0.55f, -0.5f, -0.65f));
        }

        /// <summary>
        /// Raises the spear over the shoulder, throws it and takes the next one.
        /// </summary>
        private void PoseThrow()
        {
            float back = 1f - Mathf.SmoothStep(0f, 1f, (_time - ThrowHeld) / (ThrowEnd - ThrowHeld));
            float ready = Mathf.SmoothStep(0f, 1f, _time / ThrowRaised) * back;
            float swing = Mathf.Pow(Mathf.Clamp01((_time - ThrowRaised) / (ThrowReleased - ThrowRaised)), 1.5f) * back;
            float follow = Mathf.SmoothStep(0f, 1f, (_time - ThrowReleased) / (ThrowHeld - ThrowReleased)) * back;
            float pull = ready * (1f - swing);

            MoveRoot(0.18f * swing - 0.08f * pull, 0f);
            TurnWaist(14f * swing - 10f * pull, 42f * pull - 30f * swing);

            Vector3 shoulder = PlaceOf(TroopBone.ArmR);
            Vector3 raised = shoulder + new Vector3(0.3f, 0.5f, -0.5f) * ArmLengthR;
            Vector3 thrown = shoulder + new Vector3(-0.05f, 0.4f, 0.85f) * ArmLengthR;
            Vector3 lowered = shoulder + new Vector3(-0.3f, -0.55f, 0.65f) * ArmLengthR;
            Vector3 hand = Vector3.Lerp(Vector3.Lerp(Vector3.Lerp(InBody(_rig.handR), raised, ready), thrown, swing), lowered, follow);
            HoldWeapon(hand, new Vector3(0f, 0.14f, 1f), ready, new Vector3(0.8f, -0.2f, -0.3f));

            float shown = _time < ThrowReleased ? 1f : Mathf.SmoothStep(0f, 1f, (_time - NextSpear) / 0.2f);
            Bone(TroopBone.Weapon).localScale = Vector3.one * shown;
        }

        public Transform RopeTarget { get; set; }

        private void Throw()
        {
            _hasSounded = true;
            Play(CombatSound.SpearThrow);
            Transform hand = Bone(TroopBone.Weapon);
            FlyingArrow spear = FlyingArrow.Spawn(hand.position, _aim, SpearSpeed, _rig.arrowMaterial, _rig.tipMaterial, _rig.weaponLength);
            if (RopeTarget == null) return;
            spear.StickTo(RopeTarget, 1.05f);
            HarpoonRope.Spawn(hand, spear.transform);
            RopeTarget = null;
        }

        /// <summary>
        /// Brings the right hand to a place with its weapon, turned by `share` from its rest to `direction`.
        /// </summary>
        private void HoldWeapon(Vector3 hand, Vector3 direction, float share, Vector3 elbowSide)
        {
            hand = Reach(TroopBone.ArmR, TroopBone.ForearmR, PlaceOf(TroopBone.ArmR), _rig.handR, hand, elbowSide);
            Transform weapon = Bone(TroopBone.Weapon);
            weapon.position = transform.TransformPoint(hand);
            weapon.rotation = transform.rotation * Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(_rig.weaponAlong, direction), share);
            if (_rig.holdsWithBoth) FollowWithLeftHand(weapon);
        }

        private void MoveRoot(float forward, float pitch)
        {
            Bone(TroopBone.Root).localPosition = _rest[(int)TroopBone.Root] + Vector3.forward * forward;
            Bone(TroopBone.Root).localRotation = Quaternion.Euler(pitch, 0f, 0f);
        }

        private void TurnWaist(float pitch, float yaw)
        {
            Bone(TroopBone.Upper).localRotation = Quaternion.Euler(pitch, yaw, 0f);
            Bone(TroopBone.Head).localRotation = Quaternion.Euler(-0.6f * pitch, -0.8f * yaw, 0f);
        }

        /// <summary>
        /// Where a place on the troop is once its body has moved, relative to the troop.
        /// </summary>
        private Vector3 InBody(Vector3 place) => transform.InverseTransformPoint(Bone(TroopBone.Root).TransformPoint(place - _rig.PivotOf(TroopBone.Root)));

        private float ArmLengthR => LengthOf(TroopBone.ArmR, TroopBone.ForearmR) + Vector3.Distance(_rig.PivotOf(TroopBone.ForearmR), _rig.handR);
    }
}
