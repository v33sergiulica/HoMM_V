using UnityEngine;
using HommClone.Audio;

namespace HommClone.Creatures
{
    /// <summary>
    /// How a troop gets across the battlefield, and how it stands there between its turns.
    /// </summary>
    public partial class TroopAnimator
    {
        private const float TilesPerSecond = CreatureStack.WalkingSpeed;

        private bool _isMoving;
        private float _moveTime;
        private float _phase; // In whole strides or beats of the wings
        private int _steps;
        private float _idleTime;

        // The pose that the current one grows out of
        private float _blendTime = 1f;
        private float _blendLength = 1f;
        private readonly Vector3[] _oldPlace = new Vector3[TroopRig.BoneCount];
        private readonly Quaternion[] _oldTurn = new Quaternion[TroopRig.BoneCount];

        /// <summary>
        /// Starts or ends the walk, gallop or flight of this troop, which has its own sounds. Returns false if it has no animation.
        /// </summary>
        public bool TryMove(bool isMoving)
        {
            if (_rig == null || !isActiveAndEnabled) return false;
            if (_isMoving == isMoving || IsPlaying && _act == Act.Death) return true;
            StartBlend(isMoving ? 0.1f : 0.22f);
            _isMoving = isMoving;
            _time = -1f;
            _moveTime = _phase = 0f;
            _steps = 0;
            return true;
        }

        private void StartBlend(float seconds)
        {
            for (int i = 0; i < _bones.Length; i++)
            {
                if (_bones[i] != null) _bones[i].GetLocalPositionAndRotation(out _oldPlace[i], out _oldTurn[i]);
            }
            _blendTime = 0f;
            _blendLength = seconds;
        }

        private void Blend()
        {
            if (_blendTime >= _blendLength) return;
            _blendTime += Time.deltaTime;
            float share = Mathf.SmoothStep(0f, 1f, _blendTime / _blendLength);
            for (int i = 0; i < _bones.Length; i++)
            {
                if (_bones[i] == null) continue;
                _bones[i].GetLocalPositionAndRotation(out Vector3 place, out Quaternion turn);
                _bones[i].SetLocalPositionAndRotation(Vector3.Lerp(_oldPlace[i], place, share), Quaternion.Slerp(_oldTurn[i], turn, share));
            }
        }

        private void ClearPose()
        {
            for (int i = 0; i < _bones.Length; i++)
            {
                if (_bones[i] == null) continue;
                _bones[i].SetLocalPositionAndRotation(_rest[i], Quaternion.identity);
                _bones[i].localScale = Vector3.one;
            }
        }

        private void Turn(TroopBone bone, float x, float y = 0f, float z = 0f)
        {
            if (Bone(bone) != null) Bone(bone).localRotation = Quaternion.Euler(x, y, z);
        }

        /// <summary>
        /// Turns a limb on the right and its counterpart on the left as in a mirror.
        /// </summary>
        private void TurnBoth(TroopBone left, TroopBone right, float x, float y = 0f, float z = 0f)
        {
            Turn(right, x, y, z);
            Turn(left, x, -y, -z);
        }

        private void MoveBody(float up, float pitch, float yaw = 0f, float roll = 0f)
        {
            Bone(TroopBone.Root).SetLocalPositionAndRotation(_rest[(int)TroopBone.Root] + Vector3.up * up, Quaternion.Euler(pitch, yaw, roll));
        }

        private static float Wave(float turns) => Mathf.Sin(turns * Mathf.PI * 2f);

        // --- Moving ---

        private float StridesPerSecond
        {
            get
            {
                switch (_rig.gait)
                {
                    case Gait.Walk: return Mathf.Clamp(TilesPerSecond / (2.6f * _rig.PivotOf(TroopBone.LegL).y), 1.6f, 3f); // Small troops hurry
                    case Gait.Shuffle: return 2.4f;
                    case Gait.Gallop: return 2.5f;
                    case Gait.Crawl: return 2.2f;
                    case Gait.Fly: return Mathf.Lerp(3.6f, 2f, Mathf.InverseLerp(0.9f, 1.8f, _rig.height));
                    default: return 1.2f;
                }
            }
        }

        private void PoseMoving()
        {
            _moveTime += Time.deltaTime;
            _phase += Time.deltaTime * StridesPerSecond;
            switch (_rig.gait)
            {
                case Gait.Walk: PoseWalk(); break;
                case Gait.Shuffle: PoseShuffle(); break;
                case Gait.Gallop: PoseGallop(); break;
                case Gait.Crawl: PoseCrawl(); break;
                case Gait.Fly: PoseFlight(); break;
                default: PoseGlide(); break;
            }
            HoldWeapons();
            bool isPerFoot = _rig.gait == Gait.Walk || _rig.gait == Gait.Shuffle || _rig.gait == Gait.Crawl;
            if (_phase * (isPerFoot ? 2f : 1f) < _steps + (isPerFoot ? 0.5f : 0f)) return;
            _steps++;
            Play(_rig.step);
        }

        /// <summary>
        /// Swings a leg from the hip and lifts its foot on the way forward. `turns` is where it is in its stride.
        /// </summary>
        private void Step(TroopBone leg, TroopBone shin, float turns, float reach, float lift)
        {
            Turn(leg, -reach * Wave(turns) - lift * 0.12f);
            Turn(shin, lift * (0.2f + Mathf.Max(0f, Wave(turns + 0.25f))));
        }

        /// <summary>
        /// Swings the arms against the legs. Hands with something heavy or something for both hands stay calmer.
        /// </summary>
        private void SwingArms(float swing)
        {
            bool isBusy = _rig.holdsWithBoth || _rig.isMounted || Bone(TroopBone.Weapon) != null || Bone(TroopBone.Bow) != null || _rig.glows.Count > 0;
            float reach = isBusy ? 6f : 24f, bend = isBusy ? -4f : -26f;
            Turn(TroopBone.ArmL, reach * swing);
            Turn(TroopBone.ArmR, -reach * swing);
            TurnBoth(TroopBone.ForearmL, TroopBone.ForearmR, bend);
            if (!_rig.hasSecondArms) return;
            Turn(TroopRig.ExtraBone(0, 0), -reach * 0.6f * swing);
            Turn(TroopRig.ExtraBone(1, 0), reach * 0.6f * swing);
        }

        private void PoseWalk()
        {
            float swing = Wave(_phase);
            Step(TroopBone.LegL, TroopBone.ShinL, _phase, 34f, 55f);
            Step(TroopBone.LegR, TroopBone.ShinR, _phase + 0.5f, 34f, 55f);
            MoveBody(_rig.PivotOf(TroopBone.LegL).y * (0.03f - 0.12f * swing * swing), 0f, 4f * swing);
            bool isBeast = Bone(TroopBone.Upper) == null;
            Turn(TroopBone.Upper, 9f, -11f * swing);
            Turn(TroopBone.Head, -6f, isBeast ? 0f : 7f * swing);
            Turn(TroopBone.Neck, 5f * Wave(_phase * 2f), -4f * swing);
            Turn(TroopBone.TailBase, -6f, 14f * swing);
            TurnBoth(TroopBone.WingL, TroopBone.WingR, 0f, 0f, 5f * swing * swing);
            SwingArms(swing);
        }

        private void PoseShuffle()
        {
            float swing = Wave(_phase);
            MoveBody(0.035f * _rig.height * swing * swing, 0f, 5f * swing, 3f * swing);
            Turn(TroopBone.Upper, 8f, -7f * swing);
            Turn(TroopBone.Head, -5f, 2f * swing);
            SwingArms(0.6f * swing);
        }

        private void PoseGallop()
        {
            Step(TroopBone.HindLegL, TroopBone.HindShinL, _phase, 36f, 50f);
            Step(TroopBone.HindLegR, TroopBone.HindShinR, _phase - 0.12f, 36f, 50f);
            Step(TroopBone.LegL, TroopBone.ShinL, _phase + 0.55f, 36f, 60f);
            Step(TroopBone.LegR, TroopBone.ShinR, _phase + 0.43f, 36f, 60f);
            float rock = Wave(_phase + 0.1f);
            MoveBody(0.05f * _rig.height * Mathf.Max(0f, Wave(_phase + 0.3f)), 5f * rock);
            Turn(TroopBone.Neck, 8f - 7f * rock);
            Turn(TroopBone.TailBase, -18f + 10f * Wave(_phase - 0.2f), 5f * Wave(_phase * 0.5f));
            Turn(TroopBone.Upper, 9f - 5f * rock); // The rider
            Turn(TroopBone.Head, _rig.isMounted ? -5f : -4f * rock);
            NodExtraHeads(rock);
            SwingArms(rock);
        }

        private void PoseCrawl()
        {
            float swing = Wave(_phase);
            Step(TroopBone.LegL, TroopBone.ShinL, _phase, 18f, 24f);
            Step(TroopBone.HindLegR, TroopBone.HindShinR, _phase, 18f, 24f);
            Step(TroopBone.LegR, TroopBone.ShinR, _phase + 0.5f, 18f, 24f);
            Step(TroopBone.HindLegL, TroopBone.HindShinL, _phase + 0.5f, 18f, 24f);
            MoveBody(0.02f * _rig.height * Mathf.Abs(Wave(_phase + 0.25f)), 0f, 4f * swing, 2.5f * swing);
            Turn(TroopBone.Upper, 5f, -6f * swing);
            Turn(TroopBone.Neck, 5f, -5f * swing);
            Turn(TroopBone.TailBase, 0f, -10f * swing);
            NodExtraHeads(swing);
            SwingArms(0.6f * swing);
        }

        private void PoseFlight()
        {
            float beat = Wave(_phase + 0.1f);
            float rise = Mathf.SmoothStep(0f, 1f, _moveTime / 0.18f);
            MoveBody((0.22f - 0.05f * beat) * rise, 11f * rise);
            TurnBoth(TroopBone.WingL, TroopBone.WingR, 0f, -8f * Wave(_phase - 0.15f), 8f + 34f * beat);
            TurnBoth(TroopBone.LegL, TroopBone.LegR, 32f + 3f * beat);
            TurnBoth(TroopBone.ShinL, TroopBone.ShinR, 26f);
            TurnBoth(TroopBone.HindLegL, TroopBone.HindLegR, 38f - 3f * beat);
            TurnBoth(TroopBone.HindShinL, TroopBone.HindShinR, 22f);
            Turn(TroopBone.Neck, 6f + 3f * beat);
            Turn(TroopBone.Upper, 5f);
            Turn(TroopBone.Head, -12f - 2f * beat);
            Turn(TroopBone.TailBase, -8f + 6f * Wave(_phase - 0.2f), 5f * Wave(_phase * 0.5f));
            SwingArms(0.3f * beat);
        }

        private void PoseGlide()
        {
            float sway = Wave(_phase);
            float rise = Mathf.SmoothStep(0f, 1f, _moveTime / 0.18f);
            MoveBody(0.05f * rise + 0.03f * Wave(_phase + 0.2f), 11f * rise, 4f * sway, 3f * sway);
            Turn(TroopBone.Upper, 5f, -3f * sway);
            Turn(TroopBone.Neck, 6f, -8f * sway);
            Turn(TroopBone.Head, -9f, 5f * sway);
            Turn(TroopBone.TailBase, -8f, -9f * sway);
            TurnBoth(TroopBone.LegL, TroopBone.LegR, 5f);
            SwingArms(0.4f * sway);
        }

        private void NodExtraHeads(float swing)
        {
            for (int i = 0; i < _rig.extraHeads.Count; i++) Turn(TroopRig.ExtraBone(i, 0), 4f * Mathf.Sin(_phase * 6.28f + i), 3f * swing);
        }

        // --- Standing ---

        /// <summary>
        /// Breathes and looks around a little. Troops that hover rise and sink with slow beats of their wings.
        /// </summary>
        private void PoseIdle()
        {
            _idleTime += Time.deltaTime * _speed;
            float breath = Wave(_idleTime * 0.32f), look = Wave(_idleTime * 0.11f), beat = Wave(_idleTime * 1.1f);
            if (_rig.isHovering)
            {
                MoveBody(0.03f * Wave(_idleTime * (_rig.gait == Gait.Fly ? 1.1f : 0.4f) - 0.3f), 0f, 0f, 1.5f * look);
                TurnBoth(TroopBone.LegL, TroopBone.LegR, 3f * breath);
                TurnBoth(TroopBone.HindLegL, TroopBone.HindLegR, 4f * breath);
            }
            TurnBoth(TroopBone.WingL, TroopBone.WingR, 0f, 0f, _rig.isHovering && _rig.gait == Gait.Fly ? 13f * beat : 2.5f * breath);
            Turn(TroopBone.Upper, -1.3f * breath, 1.5f * look);
            Turn(TroopBone.Neck, 2.5f * breath, 4f * look);
            Turn(TroopBone.Head, 1.6f * breath, 5f * look);
            Turn(TroopBone.TailBase, 2f * breath, 9f * Wave(_idleTime * 0.23f));
            Turn(TroopBone.Tail, 2f * breath);
            TurnBoth(TroopBone.ArmL, TroopBone.ArmR, 1.5f * breath, 0f, 1.5f + 1.5f * breath);
            for (int i = 0; i < _rig.extraHeads.Count; i++)
            {
                Turn(TroopRig.ExtraBone(i, 0), 3f * Wave(_idleTime * 0.3f + i * 0.3f), 5f * Wave(_idleTime * 0.13f + i * 0.2f));
                Turn(TroopRig.ExtraBone(i, 1), 2.5f * Wave(_idleTime * 0.26f + i * 0.4f), 4f * Wave(_idleTime * 0.17f + i * 0.3f));
            }
            if (_rig.hasSecondArms) TurnBoth(TroopRig.ExtraBone(0, 0), TroopRig.ExtraBone(1, 0), -1.5f * breath, 0f, 1.5f * breath);
            HoldWeapons();
        }
    }
}
