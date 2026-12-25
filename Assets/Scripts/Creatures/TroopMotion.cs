using System.Collections.Generic;
using UnityEngine;

namespace HommClone.Creatures
{
    /// <summary>
    /// The parts of a troop that move on their own. All others are fixed to Root or, above the waist, to Upper.
    /// </summary>
    public enum TroopBone
    {
        Root, Upper, Neck, Head, Jaw, ArmL, ArmR, ForearmL, ForearmR, WingL, WingR, Bow, StringTop, StringBottom, Arrow, Weapon
    }

    /// <summary>
    /// How a troop attacks. Troops with the same style share a motion and a sound.
    /// </summary>
    public enum AttackStyle
    {
        None, Sword, TwinSwords, Axe, Hammer, Scythe, Spear, Bow, Breath
    }

    /// <summary>
    /// How far each bone turns and moves over time, shared by all troops with the same style. Bones a troop lacks are skipped.
    /// Every bone starts and ends where it is at rest.
    /// </summary>
    public sealed class TroopMotion
    {
        private struct Track
        {
            public TroopBone bone;
            public bool isShift;  // Moves the bone instead of turning it
            public float[] keys;  // Time, x, y, z of each key
        }

        public readonly float length;
        public readonly float hit;     // When the blow lands
        public readonly float sound;   // When its sound starts
        private readonly List<Track> _tracks = new List<Track>();

        private TroopMotion(float length, float hit, float sound)
        {
            this.length = length;
            this.hit = hit;
            this.sound = sound;
        }

        private TroopMotion Turn(TroopBone bone, params float[] keys)
        {
            _tracks.Add(new Track { bone = bone, keys = keys });
            return this;
        }

        private TroopMotion Shift(TroopBone bone, params float[] keys)
        {
            _tracks.Add(new Track { bone = bone, isShift = true, keys = keys });
            return this;
        }

        /// <summary>
        /// Turns the right bone like this and the left one as in a mirror.
        /// </summary>
        private TroopMotion TurnBoth(TroopBone left, TroopBone right, params float[] keys)
        {
            var mirrored = (float[])keys.Clone();
            for (int i = 0; i < keys.Length; i += 4)
            {
                mirrored[i + 2] = -keys[i + 2];
                mirrored[i + 3] = -keys[i + 3];
            }
            return Turn(right, keys).Turn(left, mirrored);
        }

        // Turns are in degrees: +x leans forward or down, +y to the right, +z to the left

        /// <summary>
        /// Raises the sword over the right shoulder and brings it down across the body, with a step forward.
        /// </summary>
        private static readonly TroopMotion Sword = new TroopMotion(0.95f, 0.38f, 0.26f)
            .Shift(TroopBone.Root, 0.22f, 0f, 0f, -0.07f, 0.38f, 0f, 0f, 0.24f, 0.55f, 0f, 0f, 0.22f)
            .Turn(TroopBone.Upper, 0.22f, -7f, 28f, 0f, 0.38f, 13f, -26f, 0f, 0.55f, 15f, -32f, 0f)
            .Turn(TroopBone.Head, 0.22f, 4f, -22f, 0f, 0.38f, -8f, 20f, 0f, 0.55f, -8f, 24f, 0f)
            .Turn(TroopBone.ArmR, 0.22f, -82f, 0f, -18f, 0.38f, 22f, -8f, 10f, 0.55f, 46f, -14f, 20f)
            .Turn(TroopBone.ForearmR, 0.22f, -34f, 0f, 0f, 0.38f, 12f, 0f, 0f, 0.55f, 16f, 0f, 0f)
            .Turn(TroopBone.ArmL, 0.22f, -16f, 0f, 4f, 0.38f, 18f, 0f, -6f, 0.55f, 18f, 0f, -6f)
            .TurnBoth(TroopBone.WingL, TroopBone.WingR, 0.22f, 0f, -10f, 26f, 0.4f, 0f, 14f, -18f, 0.6f, 0f, 8f, -8f);

        /// <summary>
        /// Raises a sword in each hand and crosses them in front of the body.
        /// </summary>
        private static readonly TroopMotion TwinSwords = new TroopMotion(0.95f, 0.38f, 0.26f)
            .Shift(TroopBone.Root, 0.22f, 0f, 0f, -0.07f, 0.38f, 0f, 0f, 0.24f, 0.55f, 0f, 0f, 0.22f)
            .Turn(TroopBone.Upper, 0.22f, -12f, 0f, 0f, 0.38f, 16f, 0f, 0f, 0.55f, 18f, 0f, 0f)
            .Turn(TroopBone.Head, 0.22f, 8f, 0f, 0f, 0.38f, -10f, 0f, 0f, 0.55f, -10f, 0f, 0f)
            .TurnBoth(TroopBone.ArmL, TroopBone.ArmR, 0.22f, -82f, 0f, -24f, 0.38f, 20f, -14f, 16f, 0.55f, 42f, -24f, 26f)
            .TurnBoth(TroopBone.ForearmL, TroopBone.ForearmR, 0.22f, -34f, 0f, 0f, 0.38f, 12f, 0f, 0f, 0.55f, 16f, 0f, 0f)
            .TurnBoth(TroopBone.WingL, TroopBone.WingR, 0.22f, 0f, -10f, 26f, 0.4f, 0f, 14f, -18f, 0.6f, 0f, 8f, -8f);

        /// <summary>
        /// Heaves the axe over the head and chops straight down, with the weight of the body behind it.
        /// </summary>
        private static readonly TroopMotion Axe = new TroopMotion(1.1f, 0.46f, 0.34f)
            .Shift(TroopBone.Root, 0.28f, 0f, 0f, -0.08f, 0.46f, 0f, 0f, 0.26f, 0.64f, 0f, 0f, 0.24f)
            .Turn(TroopBone.Upper, 0.28f, -14f, 20f, 0f, 0.46f, 20f, -14f, 0f, 0.64f, 24f, -18f, 0f)
            .Turn(TroopBone.Head, 0.28f, 10f, -16f, 0f, 0.46f, -12f, 10f, 0f, 0.64f, -14f, 12f, 0f)
            .Turn(TroopBone.ArmR, 0.28f, -98f, 0f, -8f, 0.46f, 4f, -6f, 6f, 0.64f, 28f, -10f, 10f)
            .Turn(TroopBone.ForearmR, 0.28f, -36f, 0f, 0f, 0.46f, 24f, 0f, 0f, 0.64f, 30f, 0f, 0f)
            .Turn(TroopBone.ArmL, 0.28f, -18f, 0f, 6f, 0.46f, 20f, 0f, -6f, 0.64f, 22f, 0f, -6f)
            .TurnBoth(TroopBone.WingL, TroopBone.WingR, 0.28f, 0f, -10f, 26f, 0.48f, 0f, 14f, -18f, 0.7f, 0f, 8f, -8f);

        /// <summary>
        /// Lifts the hammer slowly and slams it down, deeper than an axe and with a small rebound.
        /// </summary>
        private static readonly TroopMotion Hammer = new TroopMotion(1.3f, 0.56f, 0.44f)
            .Shift(TroopBone.Root, 0.38f, 0f, 0f, -0.10f, 0.56f, 0f, 0f, 0.26f, 0.78f, 0f, 0f, 0.25f)
            .Turn(TroopBone.Upper, 0.38f, -18f, 16f, 0f, 0.56f, 30f, -10f, 0f, 0.64f, 26f, -10f, 0f, 0.78f, 29f, -12f, 0f)
            .Turn(TroopBone.Head, 0.38f, 14f, -12f, 0f, 0.56f, -18f, 8f, 0f, 0.78f, -18f, 10f, 0f)
            .Turn(TroopBone.ArmR, 0.38f, -108f, 0f, -4f, 0.56f, 8f, -6f, 6f, 0.64f, 0f, -6f, 6f, 0.78f, 8f, -8f, 8f)
            .Turn(TroopBone.ForearmR, 0.38f, -34f, 0f, 0f, 0.56f, 30f, 0f, 0f, 0.64f, 24f, 0f, 0f, 0.78f, 30f, 0f, 0f)
            .Turn(TroopBone.ArmL, 0.38f, -26f, 0f, 6f, 0.56f, 20f, 0f, -6f, 0.78f, 20f, 0f, -6f);

        /// <summary>
        /// Swings the scythe level from the right side to the left, with a turn of the whole body.
        /// </summary>
        private static readonly TroopMotion Scythe = new TroopMotion(1.15f, 0.48f, 0.34f)
            .Shift(TroopBone.Root, 0.30f, 0f, 0f, -0.06f, 0.48f, 0f, 0f, 0.20f, 0.66f, 0f, 0f, 0.18f)
            .Turn(TroopBone.Upper, 0.30f, 0f, 56f, 0f, 0.48f, 8f, -8f, 0f, 0.66f, 8f, -52f, 0f)
            .Turn(TroopBone.Head, 0.30f, 0f, -40f, 0f, 0.48f, -4f, 6f, 0f, 0.66f, -4f, 36f, 0f)
            .Turn(TroopBone.ArmR, 0.30f, -20f, 14f, 0f, 0.48f, -8f, -6f, 0f, 0.66f, -4f, -20f, 0f)
            .Turn(TroopBone.ForearmR, 0.30f, 58f, 0f, 0f, 0.48f, 62f, 0f, 0f, 0.66f, 56f, 0f, 0f);

        /// <summary>
        /// How a mount rears up and pushes forward under a rider who strikes. The blow lands at time 1.
        /// </summary>
        public static readonly TroopMotion Charge = new TroopMotion(2.2f, 1f, 1f)
            .Turn(TroopBone.Root, 0.6f, -10f, 0f, 0f, 1f, 3f, 0f, 0f, 1.4f, 2f, 0f, 0f);

        /// <summary>
        /// Rears back, then lowers the head with open jaws and sweeps it from side to side.
        /// </summary>
        private static readonly TroopMotion Breath = new TroopMotion(1.6f, 0.72f, BreathStart)
            .Shift(TroopBone.Root, 0.34f, 0f, 0f, -0.08f, 0.54f, 0f, 0f, 0.12f, 1.05f, 0f, 0f, 0.10f)
            .Turn(TroopBone.Neck, 0.34f, -24f, 0f, 0f, 0.54f, 46f, -7f, 0f, 0.80f, 48f, 7f, 0f, 1.05f, 44f, -3f, 0f)
            .Turn(TroopBone.Head, 0.34f, -8f, 0f, 0f, 0.54f, -38f, 0f, 0f, 1.05f, -36f, 0f, 0f)
            .Turn(TroopBone.Jaw, 0.30f, 4f, 0f, 0f, 0.50f, 24f, 0f, 0f, 1.02f, 22f, 0f, 0f, 1.2f, 0f, 0f, 0f)
            .TurnBoth(TroopBone.WingL, TroopBone.WingR, 0.34f, 0f, -12f, 24f, 0.56f, 0f, 10f, -14f, 1.05f, 0f, 6f, -10f);

        public const float BreathStart = 0.52f;
        public const float BreathDuration = 0.5f;

        /// <summary>
        /// The motion of a style, or null for Bow and Spear, whose hands have to meet the weapon and are placed by the animator.
        /// </summary>
        public static TroopMotion Of(AttackStyle style) => style switch
        {
            AttackStyle.Sword => Sword,
            AttackStyle.TwinSwords => TwinSwords,
            AttackStyle.Axe => Axe,
            AttackStyle.Hammer => Hammer,
            AttackStyle.Scythe => Scythe,
            AttackStyle.Breath => Breath,
            _ => null
        };

        public void Apply(float time, Transform[] bones, Vector3[] restPositions, float neckBend)
        {
            foreach (Track track in _tracks)
            {
                Transform bone = bones[(int)track.bone];
                if (bone == null) continue;
                Vector3 value = Sample(track.keys, time);
                if (track.isShift) bone.localPosition = restPositions[(int)track.bone] + value;
                else bone.localRotation = Quaternion.Euler(track.bone == TroopBone.Neck || track.bone == TroopBone.Head ? value * neckBend : value);
            }
        }

        private Vector3 Sample(float[] keys, float time)
        {
            float fromTime = 0f;
            Vector3 from = Vector3.zero;
            for (int i = 0; i < keys.Length; i += 4)
            {
                var to = new Vector3(keys[i + 1], keys[i + 2], keys[i + 3]);
                if (time < keys[i]) return Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, (time - fromTime) / (keys[i] - fromTime)));
                fromTime = keys[i];
                from = to;
            }
            return Vector3.Lerp(from, Vector3.zero, Mathf.SmoothStep(0f, 1f, (time - fromTime) / (length - fromTime)));
        }
    }
}
