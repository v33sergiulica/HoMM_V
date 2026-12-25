using UnityEngine;
using HommClone.Audio;

namespace HommClone.Creatures
{
    /// <summary>
    /// Shots of crossbows and gremlin tubes, and magic from staffs, orbs and bare hands.
    /// </summary>
    public partial class TroopAnimator
    {
        // Moments of a shot with a crossbow or a tube
        private const float GunRaised = 0.26f;
        private const float GunShot = 0.50f;
        private const float GunHeld = 0.76f;
        private const float NextBolt = 0.92f;
        private const float GunEnd = 1.2f;
        private const float BoltSpeed = 28f;

        // Moments of a magic shot
        private const float StaffRaised = 0.36f;
        private const float MagicReleased = 0.56f; // Like the motion for bare hands
        private const float StaffHeld = 0.80f;
        private const float CastEnd = 1.3f;
        private const float MagicSpeed = 15f;
        private const float ChargeInSound = 0.30f; // The sound of magic begins while it gathers

        /// <summary>
        /// Plays the gesture of a magic shot for a spell, without the shot. Returns false if this troop has none.
        /// </summary>
        public bool TryCast(out float delay)
        {
            delay = 0f;
            if (_rig == null || _rig.shotStyle != AttackStyle.Cast && _rig.shotStyle != AttackStyle.Hurl) return false;
            if (!TryAttack(true, transform.position, out delay)) return false;
            _hasShot = true;
            return true;
        }

        /// <summary>
        /// Raises the weapon to the shoulder, aims, shoots with a kick and lowers it again.
        /// </summary>
        private void PoseGun()
        {
            float raise = Mathf.SmoothStep(0f, 1f, _time / GunRaised) * (1f - Mathf.SmoothStep(0f, 1f, (_time - GunHeld) / (GunEnd - GunHeld)));
            float kick = _time < GunShot ? 0f : Mathf.Exp((GunShot - _time) * 11f) * raise;

            MoveRoot(-0.05f * kick, 0f);
            TurnWaist(-6f * kick, 26f * raise);

            Vector3 aimed = PlaceOf(TroopBone.ArmR) + new Vector3(-0.3f, -0.08f, 0.45f) * ArmLengthR + new Vector3(0f, 0.03f, -0.1f) * kick;
            HoldWeapon(Vector3.Lerp(InBody(_rig.handR), aimed, raise), new Vector3(0f, 0.4f * kick, 1f), raise, new Vector3(0.8f, -0.5f, -0.3f));
            Vector3 grip = transform.InverseTransformPoint(Bone(TroopBone.Weapon).TransformPoint(_rig.frontGrip));
            Reach(TroopBone.ArmL, TroopBone.ForearmL, PlaceOf(TroopBone.ArmL), _rig.handL, Vector3.Lerp(InBody(_rig.handL), grip, raise), new Vector3(-0.5f, -0.8f, -0.2f));

            float shown = _time < GunShot ? 1f : Mathf.SmoothStep(0f, 1f, (_time - NextBolt) / 0.15f);
            if (Bone(TroopBone.Arrow) != null) Bone(TroopBone.Arrow).localScale = Vector3.one * shown;
        }

        private void Shoot()
        {
            _hasShot = true;
            Vector3 muzzle = Bone(TroopBone.Weapon).TransformPoint(_rig.muzzle);
            if (Bone(TroopBone.Arrow) != null)
            {
                Play(CombatSound.CrossbowShot);
                FlyingArrow.Spawn(muzzle, _aim, BoltSpeed, _rig.arrowMaterial, _rig.tipMaterial, 0.34f);
                return;
            }
            Play(CombatSound.TubeShot);
            MagicBolt.Spawn(muzzle, _aim, BoltSpeed, ProceduralCreatureVisualBuilder.GetBreathMaterials(BreathKind.Fire)[0], 0.12f, CombatSound.ArrowHit);
        }

        /// <summary>
        /// Raises the staff, then sweeps it down at the target.
        /// </summary>
        private void PoseCast()
        {
            float back = 1f - Mathf.SmoothStep(0f, 1f, (_time - StaffHeld) / (CastEnd - StaffHeld));
            float ready = Mathf.SmoothStep(0f, 1f, _time / StaffRaised) * back;
            float sweep = Mathf.Pow(Mathf.Clamp01((_time - StaffRaised) / (MagicReleased - StaffRaised)), 1.5f) * back;
            float pull = ready * (1f - sweep);

            MoveRoot(0.12f * sweep - 0.05f * pull, 0f);
            TurnWaist(9f * sweep - 7f * pull, 24f * pull - 18f * sweep);

            Vector3 shoulderR = PlaceOf(TroopBone.ArmR), shoulderL = PlaceOf(TroopBone.ArmL);
            Vector3 raised = shoulderR + new Vector3(0.25f, 0.3f, 0.45f) * ArmLengthR;
            Vector3 swept = shoulderR + new Vector3(-0.1f, -0.1f, 0.95f) * ArmLengthR;
            HoldWeapon(Vector3.Lerp(Vector3.Lerp(InBody(_rig.handR), raised, ready), swept, sweep), Vector3.Slerp(new Vector3(0.1f, 1f, -0.2f), new Vector3(0f, 0.6f, 0.8f), sweep), ready, new Vector3(0.7f, -0.6f, -0.3f));
            Vector3 open = shoulderL + new Vector3(-0.5f, -0.25f, 0.6f) * ArmLengthR;
            Reach(TroopBone.ArmL, TroopBone.ForearmL, shoulderL, _rig.handL, Vector3.Lerp(InBody(_rig.handL), open, ready), new Vector3(-0.55f, -0.7f, -0.45f));
        }

        /// <summary>
        /// Lets the magic in the hands of this troop grow and sends it to the target.
        /// </summary>
        private void Conjure()
        {
            float size = _time < MagicReleased ? Mathf.Lerp(1f, 1.9f, Mathf.Pow(_time / MagicReleased, 2f)) : Mathf.SmoothStep(0.3f, 1f, (_time - MagicReleased) / (Length - MagicReleased));
            for (int i = 0; i < _rig.glows.Count; i++) Bone(TroopBone.Glow + i).localScale = Vector3.one * size;
            if (!_hasSounded && _time >= MagicReleased - ChargeInSound)
            {
                _hasSounded = true;
                Play(CombatSound.MagicShot);
            }
            if (_hasShot || _time < MagicReleased) return;
            _hasShot = true;
            for (int i = 0; i < _rig.glows.Count; i++)
            {
                MagicBolt.Spawn(Bone(TroopBone.Glow + i).position, _aim, MagicSpeed, _rig.shotMaterial, _rig.glows.Count > 1 ? 0.19f : 0.24f, i == 0 ? CombatSound.MagicHit : null);
            }
        }
    }
}
