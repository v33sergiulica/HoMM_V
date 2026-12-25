using System.Collections.Generic;
using UnityEngine;

namespace HommClone.Creatures
{
    /// <summary>
    /// The parts of a troop that move on their own. All others are fixed to Root or, above the waist, to Upper.
    /// </summary>
    public enum TroopBone
    {
        Root, Upper, Neck, Head, Jaw, ArmL, ArmR, ForearmL, ForearmR, WingL, WingR, Bow, StringTop, StringBottom, Arrow, Weapon, Tail, TailBase, LegL, LegR, ShinL, ShinR, HindLegL, HindLegR, HindShinL, HindShinR, Glow, Glow2,
        Extra // The first bone of the other heads of a beast, see TroopRig.ExtraBone
    }

    /// <summary>
    /// How a troop gets across the battlefield.
    /// </summary>
    public enum Gait
    {
        Walk, Shuffle, Gallop, Crawl, Fly, Glide
    }

    /// <summary>
    /// How a troop attacks. Troops with the same style share a motion and a sound.
    /// </summary>
    public enum AttackStyle
    {
        None, Sword, TwinSwords, Daggers, Whirl, Axe, Hammer, Scythe, Spear, Punch, Claw, Slam, Bite, Gore, Staff, Butt, Whip, Bow, Gun, Cast, Hurl, Breath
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
            public bool isReach;  // Brings the hand of this arm to a place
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

        /// <summary>
        /// Brings the right hand to these places, counted from the shoulder in lengths of the arm.
        /// </summary>
        private TroopMotion ReachRight(params float[] keys)
        {
            _tracks.Add(new Track { bone = TroopBone.ArmR, isReach = true, keys = keys });
            return this;
        }

        /// <summary>
        /// Like ReachRight for the left hand, in a mirror.
        /// </summary>
        private TroopMotion ReachLeft(params float[] keys)
        {
            for (int i = 0; i < keys.Length; i += 4) keys[i + 1] = -keys[i + 1];
            _tracks.Add(new Track { bone = TroopBone.ArmL, isReach = true, keys = keys });
            return this;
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
        /// Leaps in with a quick stab of the right dagger and a second one of the left.
        /// </summary>
        private static readonly TroopMotion Daggers = new TroopMotion(0.9f, 0.32f, 0.20f)
            .Shift(TroopBone.Root, 0.18f, 0f, 0f, -0.07f, 0.32f, 0f, 0f, 0.26f, 0.48f, 0f, 0f, 0.31f, 0.58f, 0f, 0f, 0.29f)
            .Turn(TroopBone.Upper, 0.18f, 6f, 32f, 0f, 0.32f, 16f, -30f, 0f, 0.36f, 16f, -30f, 0f, 0.48f, 18f, 30f, 0f, 0.58f, 18f, 32f, 0f)
            .Turn(TroopBone.Head, 0.18f, -4f, -26f, 0f, 0.32f, -10f, 24f, 0f, 0.36f, -10f, 24f, 0f, 0.48f, -12f, -24f, 0f, 0.58f, -12f, -26f, 0f)
            .ReachRight(0.18f, 0.35f, -0.20f, -0.25f, 0.32f, -0.20f, 0.02f, 1f, 0.36f, -0.20f, 0.02f, 0.98f, 0.48f, 0.25f, -0.40f, 0.10f, 0.58f, 0.25f, -0.45f, 0.10f)
            .ReachLeft(0.18f, 0.05f, -0.05f, 0.60f, 0.34f, 0.35f, -0.20f, -0.25f, 0.48f, -0.20f, 0.02f, 1f, 0.58f, -0.22f, 0f, 0.98f);

        /// <summary>
        /// Spins once around with both blades stretched out, so that each cuts the target in turn.
        /// </summary>
        private static readonly TroopMotion Whirl = new TroopMotion(1.0f, 0.36f, 0.24f)
            .Shift(TroopBone.Root, 0.18f, 0f, 0f, -0.06f, 0.36f, 0f, 0f, 0.20f, 0.64f, 0f, 0f, 0.24f)
            .Turn(TroopBone.Root, 0.18f, 0f, 38f, 0f, 0.64f, 0f, -360f, 0f, 0.6401f, 0f, 0f, 0f) // A whole turn, so it ends as it began
            .Turn(TroopBone.Upper, 0.18f, 6f, 16f, 0f, 0.36f, 8f, -10f, 0f, 0.62f, 6f, -10f, 0f)
            .TurnBoth(TroopBone.ArmL, TroopBone.ArmR, 0.18f, -10f, 0f, 30f, 0.30f, 0f, 0f, 66f, 0.56f, 0f, 0f, 66f)
            .TurnBoth(TroopBone.ForearmL, TroopBone.ForearmR, 0.30f, 46f, 0f, 0f, 0.56f, 46f, 0f, 0f);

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
        /// Jabs with the left fist while the right one draws back, then puts the whole body behind the right.
        /// </summary>
        private static readonly TroopMotion Punch = new TroopMotion(1.0f, 0.44f, 0.32f)
            .Shift(TroopBone.Root, 0.20f, 0f, 0f, 0.05f, 0.30f, 0f, 0f, 0.02f, 0.44f, 0f, 0f, 0.26f, 0.58f, 0f, 0f, 0.24f)
            .Turn(TroopBone.Upper, 0.20f, 2f, 30f, 0f, 0.30f, -3f, 34f, 0f, 0.44f, 12f, -30f, 0f, 0.58f, 13f, -34f, 0f)
            .Turn(TroopBone.Head, 0.20f, 0f, -24f, 0f, 0.30f, 2f, -28f, 0f, 0.44f, -8f, 24f, 0f, 0.58f, -8f, 28f, 0f)
            .ReachLeft(0.20f, -0.10f, 0f, 0.95f, 0.44f, 0.05f, -0.40f, 0.30f, 0.58f, 0.05f, -0.40f, 0.30f)
            .ReachRight(0.28f, 0.30f, -0.35f, -0.25f, 0.44f, -0.22f, 0f, 1f, 0.58f, -0.26f, -0.04f, 0.98f)
            .TurnBoth(TroopBone.WingL, TroopBone.WingR, 0.28f, 0f, -10f, 26f, 0.46f, 0f, 14f, -18f, 0.7f, 0f, 8f, -8f);

        /// <summary>
        /// Rakes across the target with the right claw and then with the left one.
        /// </summary>
        private static readonly TroopMotion Claw = new TroopMotion(1.05f, 0.36f, 0.24f)
            .Shift(TroopBone.Root, 0.20f, 0f, 0f, -0.06f, 0.36f, 0f, 0f, 0.22f, 0.62f, 0f, 0f, 0.28f)
            .Turn(TroopBone.Upper, 0.20f, -10f, 26f, 0f, 0.36f, 12f, -12f, 0f, 0.44f, 14f, -26f, 0f, 0.54f, 14f, 12f, 0f, 0.64f, 16f, 26f, 0f)
            .Turn(TroopBone.Head, 0.20f, 6f, -20f, 0f, 0.36f, -8f, 8f, 0f, 0.44f, -8f, 20f, 0f, 0.54f, -8f, -8f, 0f, 0.64f, -8f, -20f, 0f)
            .ReachRight(0.20f, 0.50f, 0.70f, 0.05f, 0.36f, -0.10f, 0.05f, 0.95f, 0.46f, -0.60f, -0.50f, 0.55f, 0.64f, 0.10f, -0.60f, 0.20f)
            .ReachLeft(0.20f, 0.30f, -0.20f, 0.45f, 0.38f, 0.50f, 0.70f, 0.05f, 0.54f, -0.10f, 0.05f, 0.95f, 0.64f, -0.60f, -0.50f, 0.55f)
            .TurnBoth(TroopBone.WingL, TroopBone.WingR, 0.20f, 0f, -10f, 26f, 0.38f, 0f, 14f, -18f, 0.62f, 0f, 8f, -8f);

        /// <summary>
        /// Raises both fists over the head and brings them down together, with a small rebound.
        /// </summary>
        private static readonly TroopMotion Slam = new TroopMotion(1.3f, 0.56f, 0.44f)
            .Shift(TroopBone.Root, 0.38f, 0f, 0f, -0.08f, 0.56f, 0f, 0f, 0.24f, 0.78f, 0f, 0f, 0.23f)
            .Turn(TroopBone.Upper, 0.38f, -16f, 0f, 0f, 0.56f, 26f, 0f, 0f, 0.64f, 22f, 0f, 0f, 0.78f, 25f, 0f, 0f)
            .Turn(TroopBone.Head, 0.38f, 10f, 0f, 0f, 0.56f, -14f, 0f, 0f, 0.78f, -14f, 0f, 0f)
            .ReachRight(0.38f, -0.05f, 0.95f, -0.10f, 0.56f, -0.22f, -0.40f, 0.88f, 0.64f, -0.22f, -0.30f, 0.90f, 0.78f, -0.22f, -0.42f, 0.86f)
            .ReachLeft(0.38f, -0.05f, 0.95f, -0.10f, 0.56f, -0.22f, -0.40f, 0.88f, 0.64f, -0.22f, -0.30f, 0.90f, 0.78f, -0.22f, -0.42f, 0.86f);

        /// <summary>
        /// Crouches back with open jaws, lunges and snaps. A sting comes down over the back at the same time.
        /// </summary>
        private static readonly TroopMotion Bite = new TroopMotion(1.0f, 0.42f, 0.30f)
            .Shift(TroopBone.Root, 0.24f, 0f, 0f, -0.12f, 0.42f, 0f, 0f, 0.34f, 0.56f, 0f, 0f, 0.32f)
            .Turn(TroopBone.Root, 0.24f, -8f, 0f, 0f, 0.42f, 5f, 0f, 0f, 0.56f, 4f, 0f, 0f)
            .Turn(TroopBone.Neck, 0.24f, -24f, 0f, 0f, 0.42f, 38f, 0f, 0f, 0.50f, 36f, 6f, 0f, 0.58f, 34f, -6f, 0f)
            .Turn(TroopBone.Head, 0.24f, -4f, 0f, 0f, 0.42f, -26f, 0f, 0f, 0.58f, -22f, 0f, 0f)
            .Turn(TroopBone.Jaw, 0.24f, 22f, 0f, 0f, 0.38f, 28f, 0f, 0f, 0.43f, -4f, 0f, 0f, 0.60f, -4f, 0f, 0f)
            .Turn(TroopBone.Tail, 0.24f, -14f, 0f, 0f, 0.42f, 34f, 0f, 0f, 0.56f, 28f, 0f, 0f)
            .TurnBoth(TroopBone.WingL, TroopBone.WingR, 0.24f, 0f, -12f, 26f, 0.44f, 0f, 12f, -18f, 0.68f, 0f, 6f, -8f);

        /// <summary>
        /// Rears up, lowers the horns and rams them in, then tosses the head.
        /// </summary>
        private static readonly TroopMotion Gore = new TroopMotion(1.15f, 0.50f, 0.38f)
            .Shift(TroopBone.Root, 0.28f, 0f, 0f, -0.16f, 0.50f, 0f, 0f, 0.36f, 0.68f, 0f, 0f, 0.30f)
            .Turn(TroopBone.Root, 0.26f, -14f, 0f, 0f, 0.50f, 6f, 0f, 0f, 0.68f, -4f, 0f, 0f)
            .Turn(TroopBone.Neck, 0.24f, 4f, 0f, 0f, 0.46f, 34f, 0f, 0f, 0.52f, 34f, 0f, 0f, 0.68f, -14f, 0f, 0f)
            .Turn(TroopBone.Head, 0.24f, 18f, 0f, 0f, 0.46f, 14f, 0f, 0f, 0.52f, 14f, 0f, 0f, 0.68f, -16f, 0f, 0f);

        /// <summary>
        /// Strikes with a crossbow or a tube, shorter than with an axe.
        /// </summary>
        private static readonly TroopMotion Butt = new TroopMotion(0.95f, 0.40f, 0.28f)
            .Shift(TroopBone.Root, 0.24f, 0f, 0f, -0.07f, 0.40f, 0f, 0f, 0.24f, 0.56f, 0f, 0f, 0.22f)
            .Turn(TroopBone.Upper, 0.24f, -10f, 26f, 0f, 0.40f, 14f, -20f, 0f, 0.56f, 15f, -24f, 0f)
            .Turn(TroopBone.Head, 0.24f, 8f, -20f, 0f, 0.40f, -10f, 16f, 0f, 0.56f, -10f, 18f, 0f)
            .Turn(TroopBone.ArmR, 0.24f, -70f, 0f, -8f, 0.40f, -22f, -4f, 4f, 0.56f, -16f, -6f, 6f)
            .Turn(TroopBone.ForearmR, 0.24f, -24f, 0f, 0f, 0.40f, 16f, 0f, 0f, 0.56f, 20f, 0f, 0f)
            .Turn(TroopBone.ArmL, 0.24f, -14f, 0f, 6f, 0.40f, 16f, 0f, -6f, 0.56f, 16f, 0f, -6f);

        /// <summary>
        /// Jerks back from a blow.
        /// </summary>
        public static readonly TroopMotion Flinch = new TroopMotion(0.5f, 0f, 0f)
            .Shift(TroopBone.Root, 0.08f, 0f, 0f, -0.13f, 0.17f, 0f, 0f, -0.14f)
            .Turn(TroopBone.Root, 0.08f, -5f, 0f, 0f, 0.17f, -4f, 0f, 0f)
            .Turn(TroopBone.Upper, 0.08f, -13f, 12f, 0f, 0.17f, -11f, 9f, 0f)
            .Turn(TroopBone.Neck, 0.08f, -16f, 9f, 0f, 0.19f, -12f, 6f, 0f)
            .Turn(TroopBone.Head, 0.10f, -12f, -8f, 0f, 0.21f, 6f, -6f, 0f)
            .Turn(TroopBone.Jaw, 0.10f, 16f, 0f, 0f, 0.22f, 10f, 0f, 0f)
            .TurnBoth(TroopBone.ArmL, TroopBone.ArmR, 0.10f, -16f, 0f, 18f, 0.20f, -10f, 0f, 14f)
            .TurnBoth(TroopBone.ForearmL, TroopBone.ForearmR, 0.10f, -18f, 0f, 0f, 0.20f, -10f, 0f, 0f)
            .TurnBoth(TroopBone.WingL, TroopBone.WingR, 0.10f, 0f, -8f, 18f, 0.22f, 0f, -4f, 10f);

        private const float Forever = 99f;

        /// <summary>
        /// What the rest of the body does while it falls over. It stays like that.
        /// </summary>
        public static readonly TroopMotion Limp = new TroopMotion(Forever + 1f, 0f, 0f)
            .Turn(TroopBone.Upper, 0.20f, 10f, 8f, 0f, 0.55f, -3f, 0f, 0f, Forever, -3f, 0f, 0f)
            .Turn(TroopBone.Head, 0.25f, 16f, 0f, 0f, 0.60f, -10f, 24f, 0f, Forever, -10f, 24f, 0f)
            .Turn(TroopBone.Neck, 0.25f, -14f, 0f, 0f, 0.60f, 20f, 0f, 10f, Forever, 20f, 0f, 10f)
            .Turn(TroopBone.Jaw, 0.25f, 20f, 0f, 0f, 0.60f, 12f, 0f, 0f, Forever, 12f, 0f, 0f)
            .Turn(TroopBone.Tail, 0.60f, 24f, 0f, 0f, Forever, 24f, 0f, 0f)
            .TurnBoth(TroopBone.ArmL, TroopBone.ArmR, 0.25f, -34f, 0f, 24f, 0.60f, -12f, 0f, 58f, Forever, -12f, 0f, 58f)
            .TurnBoth(TroopBone.ForearmL, TroopBone.ForearmR, 0.60f, 34f, 0f, 0f, Forever, 34f, 0f, 0f)
            .TurnBoth(TroopBone.WingL, TroopBone.WingR, 0.25f, 0f, -10f, 24f, 0.60f, 0f, 10f, -22f, Forever, 0f, 10f, -22f);

        /// <summary>
        /// Gathers magic at the hips and pushes it forward with both hands. The magic leaves at `hit`.
        /// </summary>
        private static readonly TroopMotion Hurl = new TroopMotion(1.25f, 0.56f, 0.26f)
            .Shift(TroopBone.Root, 0.38f, 0f, 0f, -0.06f, 0.56f, 0f, 0f, 0.16f, 0.78f, 0f, 0f, 0.14f)
            .Turn(TroopBone.Upper, 0.38f, -9f, 0f, 0f, 0.56f, 13f, 0f, 0f, 0.78f, 11f, 0f, 0f)
            .Turn(TroopBone.Head, 0.38f, 7f, 0f, 0f, 0.56f, -9f, 0f, 0f, 0.78f, -8f, 0f, 0f)
            .ReachRight(0.38f, 0.20f, -0.40f, -0.05f, 0.56f, -0.16f, 0.05f, 1f, 0.78f, -0.16f, 0.02f, 0.98f)
            .ReachLeft(0.38f, 0.20f, -0.40f, -0.05f, 0.56f, -0.16f, 0.05f, 1f, 0.78f, -0.16f, 0.02f, 0.98f)
            .TurnBoth(TroopBone.WingL, TroopBone.WingR, 0.38f, 0f, -10f, 26f, 0.58f, 0f, 14f, -18f, 0.8f, 0f, 8f, -8f);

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
            AttackStyle.Daggers => Daggers,
            AttackStyle.Whirl => Whirl,
            AttackStyle.Staff => Axe,
            AttackStyle.Butt => Butt,
            AttackStyle.Whip => Sword,
            AttackStyle.Hurl => Hurl,
            AttackStyle.Punch => Punch,
            AttackStyle.Claw => Claw,
            AttackStyle.Slam => Slam,
            AttackStyle.Bite => Bite,
            AttackStyle.Gore => Gore,
            AttackStyle.Breath => Breath,
            _ => null
        };

        public void Apply(float time, Transform[] bones, Vector3[] restPositions, float neckBend)
        {
            foreach (Track track in _tracks)
            {
                Transform bone = bones[(int)track.bone];
                if (bone == null || track.isReach) continue;
                Vector3 value = Sample(track.keys, time);
                if (track.isShift) bone.localPosition = restPositions[(int)track.bone] + value;
                else bone.localRotation = Quaternion.Euler(track.bone == TroopBone.Neck || track.bone == TroopBone.Head ? value * neckBend : value);
            }
        }

        /// <summary>
        /// Turns another head or arm like the one that this motion is for.
        /// </summary>
        public void ApplyTo(Transform bone, TroopBone like, float time)
        {
            foreach (Track track in _tracks)
            {
                if (track.bone == like && !track.isShift && !track.isReach) bone.localRotation = Quaternion.Euler(Sample(track.keys, time));
            }
        }

        /// <summary>
        /// Where a hand should be, from its shoulder in lengths of the arm. `rest` is where it is without this motion.
        /// Returns false if the motion leaves the hand alone.
        /// </summary>
        public bool TryGetHand(bool isLeft, float time, Vector3 rest, out Vector3 place)
        {
            foreach (Track track in _tracks)
            {
                if (!track.isReach || isLeft != (track.bone == TroopBone.ArmL)) continue;
                place = Sample(track.keys, time, rest);
                return true;
            }
            place = rest;
            return false;
        }

        private Vector3 Sample(float[] keys, float time, Vector3 rest = default)
        {
            float fromTime = 0f;
            Vector3 from = rest;
            for (int i = 0; i < keys.Length; i += 4)
            {
                var to = new Vector3(keys[i + 1], keys[i + 2], keys[i + 3]);
                if (time < keys[i]) return Vector3.Lerp(from, to, Mathf.SmoothStep(0f, 1f, (time - fromTime) / (keys[i] - fromTime)));
                fromTime = keys[i];
                from = to;
            }
            return Vector3.Lerp(from, rest, Mathf.SmoothStep(0f, 1f, (time - fromTime) / (length - fromTime)));
        }
    }
}
