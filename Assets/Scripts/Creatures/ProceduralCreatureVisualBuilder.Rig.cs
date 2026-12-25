using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HommClone.Creatures
{
    /// <summary>
    /// Where the bones of a troop are, and what its attack needs to know about its shape. Shared by all stacks of the same creature.
    /// </summary>
    public sealed class TroopRig
    {
        public struct Joint
        {
            public TroopBone bone;
            public TroopBone parent;
            public Vector3 pivot;
        }

        public AttackStyle style;     // In melee
        public AttackStyle shotStyle; // At a distance, None if it has no animation for that
        public BreathKind breath;
        public BodyKind body;
        public Gait gait;
        public bool isHovering;       // Its feet are off the ground even at rest
        public HommClone.Audio.CombatSound step;
        public bool fallsApart;       // Its parts come loose when it dies
        public bool fallsSideways;    // Beasts and riders, others fall on their back
        public Vector3 fallShift;     // Puts the fallen body on the ground of its tile
        public float height;
        public float neckBend = 1f; // Beasts with a short neck lower their head less
        public readonly List<Joint> joints = new List<Joint>();
        public readonly List<Vector3> mouths = new List<Vector3>(); // At rest, like everything else here
        public readonly List<string> extraHeads = new List<string>(); // What the names of their parts have in common
        public bool hasSecondArms; // Four arms, of which the lower ones follow the upper ones
        public Vector3 handL, handR;
        public Vector3 bowTop, bowBottom;
        public readonly List<string> glows = new List<string>(); // Parts that magic shots leave from
        public Material shotMaterial;
        public Vector3 weaponAlong;   // From the hand to the tip of a spear or to the target of a crossbow
        public Vector3 frontGrip, muzzle; // Of a crossbow, from the right hand
        public float weaponLength;
        public bool holdsWithBoth;    // The left hand is on the weapon of the right one
        public bool isMounted;
        public Material arrowMaterial, tipMaterial;

        public void Add(TroopBone bone, TroopBone parent, Vector3 pivot) => joints.Add(new Joint { bone = bone, parent = Has(parent) ? parent : TroopBone.Root, pivot = pivot });
        /// <summary>
        /// The neck (0), head (1) or jaw (2) of one of the other heads of a beast.
        /// </summary>
        public static TroopBone ExtraBone(int head, int part) => TroopBone.Extra + head * 3 + part;
        public const int BoneCount = (int)TroopBone.Extra + 5 * 3;

        public Quaternion Lying => fallsSideways ? Quaternion.Euler(0f, 0f, 84f) : Quaternion.Euler(-86f, 0f, 0f);

        public int IndexOf(TroopBone bone) => joints.FindIndex(joint => joint.bone == bone);
        public bool Has(TroopBone bone) => IndexOf(bone) >= 0;
        public Vector3 PivotOf(TroopBone bone) => joints[IndexOf(bone)].pivot;
    }

    /// <summary>
    /// What a troop is made of, for how it sounds and falls. In the same order as the sounds of hits and falls.
    /// </summary>
    public enum BodyKind
    {
        Flesh, Armor, Bone, Stone, Wood, Spirit
    }

    public enum BreathKind
    {
        Fire, Acid, Prismatic
    }

    /// <summary>
    /// Turns the many parts of a finished creature into one mesh for battles, with bones where its attack needs them.
    /// </summary>
    public static partial class ProceduralCreatureVisualBuilder
    {
        private sealed class BattleModel
        {
            public Mesh mesh;
            public Material[] materials;
            public TroopRig rig; // Null for creatures without an animation yet
        }

        private static readonly Dictionary<string, BattleModel> _battleModels = new Dictionary<string, BattleModel>();

        /// <summary>
        /// Turns all parts of a finished creature into a single mesh, which is much quicker to draw. Only for models whose parts nobody looks for.
        /// </summary>
        public static void MergeParts(CreatureData data, Transform model)
        {
            if (data.Traits.IsObject()) return;
            string key = $"{data.FactionType}_{data.Tier}_{data.UpgradeRank}_{data.CreatureName}";
            if (!_battleModels.TryGetValue(key, out BattleModel merged) || merged.mesh == null || System.Array.Exists(merged.materials, m => m == null))
            {
                TroopRig rig = BuildRig(data, model);
                if (rig != null)
                {
                    rig.body = GetBody(data, model);
                    AddLegBones(rig, model);
                    AddTailBone(rig, model);
                    rig.gait = GetGait(data, rig, model);
                    rig.fallsApart = rig.body == BodyKind.Bone || rig.body == BodyKind.Stone || data.Traits.Has(CreatureTrait.Mechanical);
                    rig.fallsSideways = rig.isMounted || rig.Has(TroopBone.Neck);
                }
                merged = Merge(key, model, rig);
                _battleModels[key] = merged;
            }
            for (int i = model.childCount - 1; i >= 0; i--)
            {
                GameObject part = model.GetChild(i).gameObject;
                part.transform.SetParent(null, false);
                part.SetActive(false);
                if (Application.isPlaying) Object.Destroy(part);
                else Object.DestroyImmediate(part);
            }
            var body = new GameObject("Body");
            body.transform.SetParent(model, false);
            if (merged.rig == null)
            {
                body.AddComponent<MeshFilter>().sharedMesh = merged.mesh;
                body.AddComponent<MeshRenderer>().sharedMaterials = merged.materials;
                return;
            }

            Transform[] bones = AddBones(merged.rig, model);
            var skin = body.AddComponent<SkinnedMeshRenderer>();
            skin.sharedMesh = merged.mesh;
            skin.sharedMaterials = merged.materials;
            skin.quality = SkinQuality.Bone1;
            skin.bones = bones;
            skin.rootBone = model;
            Bounds bounds = merged.mesh.bounds;
            bounds.Expand(1.2f); // Raised weapons leave the bounds of the troop at rest
            skin.localBounds = bounds;
            model.gameObject.AddComponent<TroopAnimator>().Bind(merged.rig, bones);
        }

        private static Transform[] AddBones(TroopRig rig, Transform model)
        {
            var bones = new Transform[rig.joints.Count];
            for (int i = 0; i < bones.Length; i++)
            {
                TroopRig.Joint joint = rig.joints[i];
                bones[i] = new GameObject("Bone" + joint.bone).transform;
                bool isRoot = joint.bone == TroopBone.Root;
                bones[i].SetParent(isRoot ? model : bones[rig.IndexOf(joint.parent)], false);
                bones[i].localPosition = isRoot ? joint.pivot : joint.pivot - rig.PivotOf(joint.parent);
            }
            return bones;
        }

        private static BattleModel Merge(string key, Transform model, TroopRig rig)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var shades = new List<Vector2>();
            var weights = new List<BoneWeight>();
            var materials = new List<Material>();
            var triangles = new List<List<int>>();
            foreach (MeshFilter part in model.GetComponentsInChildren<MeshFilter>())
            {
                Mesh mesh = part.sharedMesh;
                Material material = GetMaterial(part.transform);
                int group = materials.IndexOf(material);
                if (group < 0)
                {
                    group = materials.Count;
                    materials.Add(material);
                    triangles.Add(new List<int>());
                }
                Matrix4x4 matrix = model.worldToLocalMatrix * part.transform.localToWorldMatrix;
                Matrix4x4 normalMatrix = matrix.inverse.transpose; // Parts are stretched, so their normals turn differently
                int first = vertices.Count;
                foreach (Vector3 vertex in mesh.vertices) vertices.Add(matrix.MultiplyPoint3x4(vertex));
                foreach (Vector3 normal in mesh.normals) normals.Add(normalMatrix.MultiplyVector(normal).normalized);
                shades.AddRange(mesh.uv);
                foreach (int index in mesh.triangles) triangles[group].Add(first + index);
                if (rig == null) continue;
                TroopBone bone = FindBone(rig, part.transform);
                var weight = new BoneWeight { boneIndex0 = Mathf.Max(0, rig.IndexOf(bone)), weight0 = 1f };
                TroopBone shin = ShinOf(bone);
                bool bends = shin != bone && rig.Has(shin) && IsLimb(part.name); // Legs in one piece have their knee in the middle
                var lowerWeight = new BoneWeight { boneIndex0 = bends ? rig.IndexOf(shin) : 0, weight0 = 1f };
                foreach (Vector3 vertex in mesh.vertices) weights.Add(bends && vertex.y < KneeShare ? lowerWeight : weight);
            }
            var result = new Mesh { name = "Mesh_ProcUnit_Merged_" + key, indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            result.SetVertices(vertices);
            result.SetNormals(normals);
            result.SetUVs(0, shades);
            if (rig != null)
            {
                result.boneWeights = weights.ToArray();
                result.bindposes = rig.joints.ConvertAll(joint => Matrix4x4.Translate(-joint.pivot)).ToArray();
            }
            result.subMeshCount = triangles.Count;
            for (int i = 0; i < triangles.Count; i++) result.SetTriangles(triangles[i], i);
            result.RecalculateBounds();
            result.Optimize();
            if (rig != null)
            {
                rig.height = result.bounds.max.y;
                rig.isHovering = rig.gait == Gait.Glide || rig.gait == Gait.Fly && (rig.body == BodyKind.Spirit || result.bounds.min.y > 0.04f);
                rig.step = GetStepSound(rig, model);
                rig.fallShift = GetFallShift(rig, vertices);
            }
            return new BattleModel { mesh = result, materials = materials.ToArray(), rig = rig };
        }

        // --- Bones ---

        private static TroopRig BuildRig(CreatureData data, Transform p)
        {
            const CombatAbility breaths = CombatAbility.FireBreath | CombatAbility.PrismaticBreath | CombatAbility.LiquidFlame;
            if ((data.CombatAbilities & breaths) != 0)
            {
                TroopRig rig = BuildBeastRig(p, AttackStyle.Breath);
                if (rig != null) rig.breath = GetBreathKind(data);
                return rig;
            }
            foreach ((string part, AttackStyle style) in _fighters)
            {
                Transform weapon = p.Find(part);
                if (weapon != null) return style == AttackStyle.Bite || style == AttackStyle.Gore ? BuildBeastRig(p, style) : BuildArmedRig(p, weapon, style);
            }
            return null;
        }

        private static readonly string[] _armorParts = { "Cuirass", "ChestPlate", "ChestArmor", "MailSkirt", "BardingChest", "BardingBack", "HelmDome", "HelmCap", "Helm", "GreaveL", "PauldronL", "RiderHelm" };
        private static readonly string[] _spiritParts = { "ShroudBody", "CloakBase", "FlameDraft" };

        private static BodyKind GetBody(CreatureData data, Transform p)
        {
            if (p.Find("TorsoBoulder") != null || p.Find("StonePlinth") != null || p.Find("MoltenBelly") != null) return BodyKind.Stone;
            if (data.Traits.Has(CreatureTrait.Incorporeal) || data.Traits.Has(CreatureTrait.Elemental) || FindPart(p, _spiritParts) != null) return BodyKind.Spirit;
            if (p.Find("TrunkUpper") != null) return BodyKind.Wood;
            if (p.Find("Skull") != null || p.Find("SpineBody") != null || p.Find("Spine") != null) return BodyKind.Bone;
            return data.Traits.Has(CreatureTrait.Armoured | CreatureTrait.Mechanical) || FindPart(p, _armorParts) != null ? BodyKind.Armor : BodyKind.Flesh;
        }

        /// <summary>
        /// How far a body has to move when it falls over to lie on the ground of its own tile.
        /// </summary>
        private static Vector3 GetFallShift(TroopRig rig, List<Vector3> vertices)
        {
            Quaternion lying = rig.Lying;
            Vector3 pivot = rig.PivotOf(TroopBone.Root);
            List<float> heights = vertices.ConvertAll(vertex => (lying * (vertex - pivot) + pivot).y);
            heights.Sort();
            float ground = heights[heights.Count / 20]; // The few points below are weapons and spikes, which may stick in the ground
            return (rig.fallsSideways ? Vector3.right : Vector3.forward) * (rig.height * 0.4f) + Vector3.down * ground;
        }

        /// <summary>
        /// The part that tells how a troop fights. The first one found counts, so weapons come before claws and teeth.
        /// </summary>
        private static readonly (string part, AttackStyle style)[] _fighters =
        {
            ("BowUpper", AttackStyle.Bow), ("XbowStock", AttackStyle.Gun), ("CrossbowStock", AttackStyle.Gun), ("TubeStock", AttackStyle.Gun),
            ("SwordBlade", AttackStyle.Sword), ("HowlBladeL", AttackStyle.TwinSwords), ("ScimitarL", AttackStyle.TwinSwords),
            ("CurvedBladeL", AttackStyle.Whirl), ("DaggerL", AttackStyle.Daggers),
            ("DefenderAxeShaft", AttackStyle.Axe), ("MinotaurAxeShaft", AttackStyle.Axe), ("DevilAxeShaft", AttackStyle.Axe),
            ("AxeShaft", AttackStyle.Axe), ("ClubShaft", AttackStyle.Axe), ("ScytheShaft", AttackStyle.Scythe),
            ("MaulShaft", AttackStyle.Hammer), ("BearRiderHammerShaft", AttackStyle.Hammer), ("ThaneHammerShaft", AttackStyle.Hammer),
            ("SpearShaft", AttackStyle.Spear), ("LanceShaft", AttackStyle.Spear), ("ForkShaft", AttackStyle.Spear),
            ("StaffShaft", AttackStyle.Staff), ("MageStaffShaft", AttackStyle.Staff), ("DruidStaffShaft", AttackStyle.Staff),
            ("RuneStaffShaft", AttackStyle.Staff), ("WhipHandle", AttackStyle.Whip),
            ("DaggerPunchL", AttackStyle.Punch), ("ArcaneHandL", AttackStyle.Punch), ("RamHornBaseL", AttackStyle.Punch),
            ("PecHarness", AttackStyle.Punch), ("CannonArmL", AttackStyle.Punch),
            ("UpperArmL", AttackStyle.Slam), ("RockArmL", AttackStyle.Slam), ("BranchArmL", AttackStyle.Slam),
            ("ClawL", AttackStyle.Claw), ("SideWispL", AttackStyle.Claw), ("Shard1", AttackStyle.Claw), ("WrapChest1", AttackStyle.Claw),
            ("WindArmL", AttackStyle.Claw), ("PetalSkirt", AttackStyle.Claw), ("FireOrbL", AttackStyle.Claw),
            ("DragonSkull", AttackStyle.Bite), ("Head_Snout", AttackStyle.Bite), ("BushyTail", AttackStyle.Bite), ("Beak", AttackStyle.Bite),
            ("VenomStinger", AttackStyle.Bite), ("SerpentJaw", AttackStyle.Bite),
            ("SteedHornBaseL", AttackStyle.Gore), ("UnicornHorn", AttackStyle.Gore)
        };

        /// <summary>
        /// The parts that magic shots leave from. Those on a staff are swung with it, the others are pushed forward with both hands.
        /// </summary>
        private static readonly string[] _glowParts =
        {
            "StaffSun", "CenserFlame", "CrosierOrb", "StaffOrb", "MageStaffOrb", "DruidStaffOrb", "RuneStaffCore",
            "ArcaneOrb", "PalmChargeL", "PalmChargeR", "FireOrbL", "FireOrbR", "CannonCoreL", "CannonCoreR"
        };

        private static readonly string[] _weaponParts =
        {
            "Sword", "BladeCore", "SpawnSwordEdge", "HowlBlade", "DefenderAxe", "MinotaurAxe", "DevilAxe", "Axe", "Club", "Cleaver", "LeftHook",
            "Scythe", "Maul", "BearRiderHammer", "ThaneHammer", "Spear", "Harpoon", "Lance", "Fork", "BladeHilt", "CurvedBlade", "Dagger", "Scimitar",
            "Staff", "Censer", "Crosier", "MageStaff", "DruidStaff", "RuneStaff", "Xbow", "Crossbow", "Tube"
        };

        /// <summary>
        /// A troop with two arms, a waist and perhaps wings or a mount.
        /// </summary>
        private static TroopRig BuildArmedRig(Transform p, Transform weapon, AttackStyle style)
        {
            Transform torso = FindPart(p, "RiderTorso", "Torso", "Cuirass", "ChestPlate", "Spine", "ShroudBody", "TrunkUpper", "TorsoBoulder", "StormChest", "LichTorso");
            Transform head = FindPart(p, "Head", "Skull", "RiderHelm", "VoidFace", "ShadowFace");
            if (torso == null || head == null) return null;

            Transform hindLeg = torso.name == "RiderTorso" ? p.Find("LegBL") : null;
            var rig = new TroopRig { style = style, isMounted = hindLeg != null };
            rig.Add(TroopBone.Root, TroopBone.Root, rig.isMounted ? new Vector3(0f, 0f, hindLeg.localPosition.z) : Vector3.zero); // Mounts rear up on their hind legs
            rig.Add(TroopBone.Upper, TroopBone.Root, torso.localPosition - Vector3.up * (torso.localScale.y * 0.5f));
            rig.Add(TroopBone.Head, TroopBone.Upper, head.localPosition - Vector3.up * (head.localScale.y * 0.5f));
            if (!AddArmBones(rig, p, "L", TroopBone.ArmL, TroopBone.ForearmL, out rig.handL) || !AddArmBones(rig, p, "R", TroopBone.ArmR, TroopBone.ForearmR, out rig.handR)) return null;
            if (p.Find("SecondArmL") != null)
            {
                rig.hasSecondArms = true;
                AddElbowBones(rig, p.Find("SecondArmL"), TroopRig.ExtraBone(0, 0), TroopRig.ExtraBone(0, 1));
                AddElbowBones(rig, p.Find("SecondArmR"), TroopRig.ExtraBone(1, 0), TroopRig.ExtraBone(1, 1));
            }
            if (!rig.Has(TroopBone.ForearmR))
            {
                if (style == AttackStyle.Scythe) rig.style = AttackStyle.Axe; // Ghosts have no elbows to swing it level
            }
            else
            {
                Vector3 toLeftHand = rig.handL - weapon.localPosition;
                rig.holdsWithBoth = weapon.name.EndsWith("Shaft") && Vector3.ProjectOnPlane(toLeftHand, weapon.localRotation * Vector3.up).magnitude < 0.02f;
            }
            AddWingBones(rig, p, TroopBone.Upper, "WingUpper", "BatCloak", "DevilWing", "Wing");

            if (style == AttackStyle.Bow)
            {
                Transform upperLimb = p.Find("BowUpper"), lowerLimb = p.Find("BowLower"), arrow = p.Find("Arrow");
                rig.style = AttackStyle.Punch; // With the bow in one hand and the arrow in the other
                rig.shotStyle = AttackStyle.Bow;
                rig.bowTop = EndOf(upperLimb, 0.5f);
                rig.bowBottom = EndOf(lowerLimb, -0.5f);
                rig.arrowMaterial = rig.tipMaterial = GetMaterial(arrow);
                rig.Add(TroopBone.Bow, TroopBone.Root, (upperLimb.localPosition + lowerLimb.localPosition) * 0.5f);
                rig.Add(TroopBone.StringTop, TroopBone.Bow, rig.bowTop);
                rig.Add(TroopBone.StringBottom, TroopBone.Bow, rig.bowBottom);
                rig.Add(TroopBone.Arrow, TroopBone.Root, arrow.localPosition);
            }
            else if (style == AttackStyle.Spear)
            {
                Transform tip = FindPart(p, "SpearTip", "SpearBlade", "LanceTip", "LanceBlade", "ForkHead");
                rig.shotStyle = AttackStyle.Spear;
                rig.weaponAlong = weapon.localRotation * Vector3.up;
                rig.weaponLength = weapon.localScale.y;
                rig.arrowMaterial = GetMaterial(weapon);
                rig.tipMaterial = tip != null ? GetMaterial(tip) : rig.arrowMaterial;
                rig.Add(TroopBone.Weapon, TroopBone.Root, rig.handR);
            }
            else if (style == AttackStyle.Gun)
            {
                rig.style = AttackStyle.Butt;
                rig.shotStyle = AttackStyle.Gun;
                Transform bolt = FindPart(p, "XbowBolt", "CrossbowBolt"), barrel = p.Find("TubeBarrel"), front = FindPart(p, "TubeBarrel", "XbowTrim");
                rig.weaponAlong = barrel != null ? barrel.localRotation * Vector3.up : weapon.localRotation * Vector3.forward;
                rig.frontGrip = (front != null ? front.localPosition : weapon.localPosition + rig.weaponAlong * 0.08f) - rig.handR;
                rig.muzzle = (bolt != null ? bolt : p.Find("TubeMuzzle")).localPosition - rig.handR;
                rig.Add(TroopBone.Weapon, TroopBone.Root, rig.handR);
                if (bolt != null)
                {
                    rig.arrowMaterial = rig.tipMaterial = GetMaterial(bolt);
                    rig.Add(TroopBone.Arrow, TroopBone.Weapon, bolt.localPosition);
                }
            }
            else if (style == AttackStyle.Staff)
            {
                rig.weaponAlong = weapon.localRotation * Vector3.up;
                rig.Add(TroopBone.Weapon, TroopBone.Root, rig.handR);
            }
            else
            {
                foreach (Transform part in p)
                {
                    if (part.name == "SwordGuard" && part.localPosition.x < 0f) rig.style = AttackStyle.TwinSwords;
                }
            }

            foreach (string name in _glowParts)
            {
                Transform glow = p.Find(name);
                if (glow == null) continue;
                TroopBone holder = FindBone(rig, glow);
                rig.Add(TroopBone.Glow + rig.glows.Count, holder, glow.localPosition);
                rig.glows.Add(name);
                rig.shotMaterial = GetMaterial(glow);
                rig.shotStyle = style == AttackStyle.Staff ? AttackStyle.Cast : AttackStyle.Hurl;
            }
            return rig;
        }

        /// <summary>
        /// A beast that bites, gores or breathes fire: its necks, heads, jaws, wings and sting move.
        /// </summary>
        private static TroopRig BuildBeastRig(Transform p, AttackStyle style)
        {
            Transform neck = FindPart(p, "Neck1", "Neck", "Coil3");
            Transform skull = FindPart(p, "DragonSkull", "Head", "MountHead");
            Transform jaw = FindPart(p, "DragonJaw", "Head_Jaw", "SerpentJaw");
            if (neck == null || skull == null) return null;

            bool isDragon = skull.name == "DragonSkull";
            var rig = new TroopRig { style = style, neckBend = isDragon || style == AttackStyle.Gore ? 1f : style == AttackStyle.Breath ? 0.4f : 0.7f };
            Transform hindLeg = style != AttackStyle.Breath ? FindPart(p, "LegBL", "HindLegL") : null;
            rig.Add(TroopBone.Root, TroopBone.Root, hindLeg != null ? new Vector3(0f, 0f, hindLeg.localPosition.z) : Vector3.zero);
            Vector3 end = EndOf(neck, 0.5f), start = EndOf(neck, -0.5f);
            rig.Add(TroopBone.Neck, TroopBone.Root, start.z < end.z || neck.name == "Coil3" ? start : end);
            rig.Add(TroopBone.Head, TroopBone.Neck, BackOf(skull));
            if (jaw != null) rig.Add(TroopBone.Jaw, TroopBone.Head, BackOf(jaw));
            AddWingBones(rig, p, TroopBone.Root, "DragonWing", "Wing", "WingInner");
            if (style == AttackStyle.Bite)
            {
                Transform sting = p.Find("ScorpTail1");
                if (sting != null) rig.Add(TroopBone.Tail, TroopBone.Root, EndOf(sting, -0.5f));
                AddExtraHead(rig, "Left", p.Find("NeckSideL"), p.Find("HeadLeft"), p.Find("HeadLeft_Jaw"));
                AddExtraHead(rig, "Right", p.Find("NeckSideR"), p.Find("HeadRight"), p.Find("HeadRight_Jaw"));
                foreach (string tag in new[] { "_L1", "_R1", "_L2", "_R2", "_TopBack" })
                {
                    AddExtraHead(rig, tag, p.Find("HydraNeck1" + tag), p.Find("HydraSkull" + tag), p.Find("HydraJaw" + tag));
                }
            }

            foreach (Transform part in p)
            {
                if (part == skull && isDragon || part.name.EndsWith("_Snout")) rig.mouths.Add(part.localPosition + part.localRotation * new Vector3(0f, -part.localScale.y * 0.4f, part.localScale.z * 0.5f));
            }
            return rig;
        }

        private static void AddExtraHead(TroopRig rig, string tag, Transform neck, Transform skull, Transform jaw)
        {
            if (neck == null || skull == null || jaw == null) return;
            int index = rig.extraHeads.Count;
            rig.extraHeads.Add(tag);
            rig.Add(TroopRig.ExtraBone(index, 0), TroopBone.Root, EndOf(neck, -0.5f));
            rig.Add(TroopRig.ExtraBone(index, 1), TroopRig.ExtraBone(index, 0), BackOf(skull));
            rig.Add(TroopRig.ExtraBone(index, 2), TroopRig.ExtraBone(index, 1), BackOf(jaw));
        }

        private static BreathKind GetBreathKind(CreatureData data)
        {
            if (data.CombatAbilities.Has(CombatAbility.PrismaticBreath)) return BreathKind.Prismatic;
            return data.Abilities.Exists(ability => ability != null && ability.AbilityName.Contains("Acid")) ? BreathKind.Acid : BreathKind.Fire;
        }

        /// <summary>
        /// Adds the joints of an arm: shoulder and elbow, or only a shoulder if the arm is in one piece. Returns false if there is none.
        /// </summary>
        private static bool AddArmBones(TroopRig rig, Transform p, string tag, TroopBone upper, TroopBone lower, out Vector3 handPlace)
        {
            handPlace = Vector3.zero;
            Transform arm = FindPart(p, "CannonArm" + tag, "BranchArm" + tag, "RockArm" + tag, "WindArm" + tag, "UpperArm" + tag, "Arm" + tag);
            Transform hand = FindPart(p, "Hand" + tag, "Fist" + tag);
            if (arm == null) return false;
            if (hand == null)
            {
                Vector3 top = EndOf(arm, 0.5f), bottom = EndOf(arm, -0.5f);
                bool startsAtTop = top.z - top.y < bottom.z - bottom.y; // Arms point down or forward
                rig.Add(upper, TroopBone.Upper, startsAtTop ? top : bottom);
                handPlace = startsAtTop ? bottom : top;
                return true;
            }
            handPlace = hand.localPosition;
            AddElbowBones(rig, arm, upper, lower);
            return true;
        }

        private static void AddElbowBones(TroopRig rig, Transform arm, TroopBone upper, TroopBone lower)
        {
            // PlaceLimb makes a limb a bit longer than the way between its joints
            float half = (arm.localScale.y - arm.localScale.x * 0.35f) * 0.5f;
            Vector3 along = arm.localRotation * Vector3.up * half;
            rig.Add(upper, TroopBone.Upper, arm.localPosition + along);
            rig.Add(lower, upper, arm.localPosition - along);
        }

        private static void AddWingBones(TroopRig rig, Transform p, TroopBone parent, params string[] names)
        {
            foreach (string name in names)
            {
                Transform left = p.Find(name + "L"), right = p.Find(name + "R");
                if (left == null || right == null) continue;
                rig.Add(TroopBone.WingL, parent, left.localPosition);
                rig.Add(TroopBone.WingR, parent, right.localPosition);
                return;
            }
        }

        private static Vector3 EndOf(Transform part, float share) => part.localPosition + part.localRotation * Vector3.up * (part.localScale.y * share);
        private static Vector3 BackOf(Transform part) => part.localPosition - part.localRotation * Vector3.forward * (part.localScale.z * 0.4f);

        /// <summary>
        /// The bone that a part moves with.
        /// </summary>
        private static TroopBone FindBone(TroopRig rig, Transform part)
        {
            string name = part.name;
            Vector3 place = part.localPosition;
            if (rig.glows.Contains(name)) return TroopBone.Glow + rig.glows.IndexOf(name);
            if (rig.Has(TroopBone.TailBase) && System.Array.Exists(_tailParts, name.StartsWith)) return TroopBone.TailBase;
            if (rig.Has(TroopBone.LegL) && TryFindLegBone(rig, name, place, out TroopBone leg)) return leg;
            if (rig.Has(TroopBone.WingL) && (name.Contains("Wing") || name.StartsWith("BatCloak"))) return name.EndsWith("L") ? TroopBone.WingL : TroopBone.WingR;
            return rig.Has(TroopBone.Neck) ? FindBeastBone(rig, name, place) : FindArmedBone(rig, name, place);
        }

        // --- Legs and tails ---

        private const float KneeShare = -0.035f; // Between two rings of the shape of a limb

        private static readonly string[] _tailParts = { "Tail", "HorseTail", "LizardTail", "BushyTail", "HydraTail", "DrakeTail", "CrystalTail", "BlackTail" };
        private static readonly string[] _legParts = { "BoneLeg", "LegRock", "Leg", "Thigh", "HindLeg", "HindThigh", "ForeLeg", "RootF", "RootB" };
        private static readonly string[] _shinParts = { "Foot", "Boot", "Hoof", "Knee", "Calf", "HindShin", "Greave", "WrapLeg" };

        private static void AddLegBones(TroopRig rig, Transform p)
        {
            bool hasHindLegs = FindPart(p, "LegBL", "HindLegL", "RootBL") != null;
            foreach (string tag in new[] { "L", "R" })
            {
                int side = tag == "L" ? 0 : 1;
                Transform leg = FindPart(p, "LegF" + tag, "ForeLeg" + tag, "RootF" + tag, "Leg" + tag, "BoneLeg" + tag, "LegRock" + tag, "Thigh" + tag, "HindThigh" + tag, "Greave" + tag);
                if (leg == null && hasHindLegs) leg = p.Find("ForeClaw" + tag); // Of dragons
                AddLeg(rig, leg, FindPart(p, "Calf" + tag, "HindShin" + tag), TroopBone.LegL + side);
                if (hasHindLegs) AddLeg(rig, FindPart(p, "LegB" + tag, "HindLeg" + tag, "RootB" + tag), null, TroopBone.HindLegL + side);
            }
        }

        private static void AddLeg(TroopRig rig, Transform leg, Transform shin, TroopBone bone)
        {
            if (leg == null) return;
            rig.Add(bone, TroopBone.Root, HigherEndOf(leg, 0.4f));
            if (shin != null) rig.Add(ShinOf(bone), bone, HigherEndOf(shin, 0.45f));
            else if (IsLimb(leg.name)) rig.Add(ShinOf(bone), bone, EndOf(leg, KneeShare));
        }

        private static void AddTailBone(TroopRig rig, Transform p)
        {
            Transform tail = rig.Has(TroopBone.Tail) ? null : FindPart(p, "Tail1", "Tail", "HorseTail", "HydraTail1", "DrakeTail1", "TailPlumeC");
            if (tail == null) return;
            Vector3 one = EndOf(tail, 0.5f), other = EndOf(tail, tail.name == "HorseTail" ? 0f : -0.5f);
            rig.Add(TroopBone.TailBase, TroopBone.Root, one.z > other.z ? one : other);
        }

        private static Vector3 HigherEndOf(Transform part, float share)
        {
            Vector3 one = EndOf(part, share), other = EndOf(part, -share);
            return one.y > other.y ? one : other;
        }

        private static TroopBone ShinOf(TroopBone leg) => leg switch
        {
            TroopBone.LegL => TroopBone.ShinL,
            TroopBone.LegR => TroopBone.ShinR,
            TroopBone.HindLegL => TroopBone.HindShinL,
            TroopBone.HindLegR => TroopBone.HindShinR,
            _ => leg
        };

        private static bool TryFindLegBone(TroopRig rig, string name, Vector3 place, out TroopBone bone)
        {
            bone = TroopBone.Root;
            bool isDragonClaw = rig.Has(TroopBone.HindLegL) && name.StartsWith("ForeClaw");
            bool isLeg = isDragonClaw || System.Array.Exists(_legParts, name.StartsWith) && !name.StartsWith("LegRider");
            bool isShin = !isLeg && System.Array.Exists(_shinParts, name.StartsWith);
            if (!isLeg && !isShin) return false;
            bool isHind = rig.Has(TroopBone.HindLegL) && place.z < (rig.PivotOf(TroopBone.LegL).z + rig.PivotOf(TroopBone.HindLegL).z) * 0.5f;
            bone = (isHind ? TroopBone.HindLegL : TroopBone.LegL) + (place.x < 0f ? 0 : 1);
            if (isShin && rig.Has(ShinOf(bone))) bone = ShinOf(bone);
            return true;
        }

        private static Gait GetGait(CreatureData data, TroopRig rig, Transform p)
        {
            if (data.IsFlying) return rig.Has(TroopBone.WingL) ? Gait.Fly : Gait.Glide;
            if (!rig.Has(TroopBone.LegL)) return rig.body == BodyKind.Spirit || p.Find("DaisBase") != null ? Gait.Glide : Gait.Shuffle;
            if (!rig.Has(TroopBone.HindLegL)) return Gait.Walk;
            return p.Find("RootFL") != null || p.Find("HydraTail1") != null ? Gait.Crawl : Gait.Gallop;
        }

        private static HommClone.Audio.CombatSound GetStepSound(TroopRig rig, Transform p)
        {
            switch (rig.gait)
            {
                case Gait.Fly: return HommClone.Audio.CombatSound.WingFlap;
                case Gait.Glide: return HommClone.Audio.CombatSound.Glide;
                case Gait.Shuffle: return HommClone.Audio.CombatSound.StepRobe;
                case Gait.Gallop: return FindPart(p, "HorseHead", "SteedHornBaseL", "UnicornHorn", "HorseChestArmor") != null ? HommClone.Audio.CombatSound.Hooves : HommClone.Audio.CombatSound.Paws;
            }
            if (rig.body == BodyKind.Wood) return HommClone.Audio.CombatSound.StepWood;
            if (rig.gait == Gait.Crawl || rig.body == BodyKind.Stone || rig.fallsApart && rig.body == BodyKind.Armor || rig.height > 1.6f) return HommClone.Audio.CombatSound.StepHeavy;
            return rig.body == BodyKind.Bone ? HommClone.Audio.CombatSound.StepBone : rig.body == BodyKind.Armor ? HommClone.Audio.CombatSound.StepArmor : HommClone.Audio.CombatSound.StepSoft;
        }

        private static readonly string[] _beastHeadParts = { "Beak", "Ear", "Crown", "HelmCrest", "WolfSnout", "WolfNose", "Fang", "FierceBrow", "MantiHorn", "MountHead", "SteedHorn", "UnicornHorn", "HornRing" };

        private static TroopBone FindBeastBone(TroopRig rig, string name, Vector3 place)
        {
            for (int i = 0; i < rig.extraHeads.Count; i++)
            {
                string tag = rig.extraHeads[i];
                if (name == "NeckSide" + tag[0] || name.StartsWith("HydraNeck") && name.EndsWith(tag)) return TroopRig.ExtraBone(i, 0);
                if (name == "Head" + tag + "_Jaw" || name == "HydraJaw" + tag) return TroopRig.ExtraBone(i, 2);
                if (name.StartsWith("Head" + tag) || name.StartsWith("Hydra") && name.EndsWith(tag)) return TroopRig.ExtraBone(i, 1);
            }
            if (rig.Has(TroopBone.Jaw) && (name == "DragonJaw" || name == "Head_Jaw" || name == "SerpentJaw")) return TroopBone.Jaw;
            if (rig.Has(TroopBone.Tail) && (name.StartsWith("ScorpTail") || name.StartsWith("Venom"))) return TroopBone.Tail;
            if (name.StartsWith("Chest")) return TroopBone.Root;
            if (name.Contains("Mane") || name == "Coil3" || name == "Coil4") return TroopBone.Neck;
            if (System.Array.Exists(_beastHeadParts, name.StartsWith)) return TroopBone.Head;
            if (name.StartsWith("Neck") || name.Contains("Collar") || name.EndsWith("DragonGlow")) return TroopBone.Neck;
            if (name.StartsWith("Dragon") && (name.Contains("Skull") || name.Contains("Horn"))) return TroopBone.Head;
            if (name.StartsWith("Head") || name.StartsWith("Eye") || name.Contains("Frill") || name.Contains("Ruff")) return TroopBone.Head;
            bool isRidge = name.StartsWith("Dorsal") || name.StartsWith("CrystalSpire");
            return isRidge && place.y > rig.PivotOf(TroopBone.Neck).y + 0.2f ? TroopBone.Neck : TroopBone.Root;
        }

        private static readonly string[] _armParts = { "UpperArm", "BranchArm", "WoodClaw", "RockArm", "RockFist", "WindArm", "Cannon" };
        private static readonly string[] _forearmParts =
        {
            "ArmLower", "Forearm", "Elbow", "Hand", "Fist", "Claw", "Gauntlet", "Bracer", "Whip", "ChainWhip", "ShadowWhip", "ArcaneHand", "PalmCharge", "FireOrb", "BandageStrip", "DaggerPunch",
            "Tome", "Grimoire", "Scroll", "ArcaneOrb"
        };
        private static readonly string[] _riderParts = { "Rider", "Eye", "Beard", "Champ", "Visor", "Pauldron" };

        private static TroopBone FindArmedBone(TroopRig rig, string name, Vector3 place)
        {
            switch (name)
            {
                case "BowUpper": case "BowLower": return TroopBone.Bow;
                case "BowStringTop": return TroopBone.StringTop;
                case "BowStringBottom": return TroopBone.StringBottom;
                case "Arrow": case "ArcaneArrowGlow": case "XbowBolt": case "CrossbowBolt": return TroopBone.Arrow;
                case "ArmL": return TroopBone.ArmL;
                case "ArmR": return TroopBone.ArmR;
            }
            bool isLeftSide = place.x < 0f;
            if (rig.hasSecondArms && name.StartsWith("Second")) return TroopRig.ExtraBone(isLeftSide ? 0 : 1, name.StartsWith("SecondArm") && !name.StartsWith("SecondArmLower") ? 0 : 1);
            TroopBone upperArm = isLeftSide ? TroopBone.ArmL : TroopBone.ArmR, forearm = isLeftSide ? TroopBone.ForearmL : TroopBone.ForearmR;
            if (!rig.Has(forearm)) forearm = upperArm;
            if (System.Array.Exists(_armParts, name.StartsWith)) return upperArm;
            if (System.Array.Exists(_forearmParts, name.StartsWith)) return forearm;
            bool isWeapon = name != "SpearQuiver" && System.Array.Exists(_weaponParts, name.StartsWith);
            if (isWeapon && rig.Has(TroopBone.Weapon)) return TroopBone.Weapon;
            if (isWeapon || name.Contains("Shield") || name.StartsWith("Buckler")) return forearm;
            if (rig.isMounted && !System.Array.Exists(_riderParts, name.StartsWith)) return TroopBone.Root;
            if (name == "CloakBase" || name == "CloakTrail") return TroopBone.Root; // A robe down to the ground
            if (name.Contains("Cape") || name.Contains("Cloak")) return TroopBone.Upper; // Hangs from the shoulders
            if (place.y < rig.PivotOf(TroopBone.Upper).y) return TroopBone.Root;
            if (name.StartsWith("Beard") || name.StartsWith("Nemes")) return TroopBone.Head;
            if (name.StartsWith("Canopy") || name.StartsWith("AncientBough") || name.StartsWith("Thorn")) return TroopBone.Upper; // Grow out of the trunk

            Vector3 neck = rig.PivotOf(TroopBone.Head);
            bool isWorn = name.Contains("Collar") || name.Contains("Pauldron") || name.Contains("Shoulder") || name.Contains("Quiver") || name.Contains("Fletch")
                          || name.Contains("Back") || name.Contains("Fume") || name.StartsWith("Neck") || name.StartsWith("Spare") || name == "Hunch"
                          || name.StartsWith("FlameLordL") || name.StartsWith("FlameLordR") || name.StartsWith("StormArc")
                          || name.StartsWith("OverseerSh") || name.StartsWith("MagArc") || name.StartsWith("BoulderPeak")
                          || name.Contains("Mantle") || name.Contains("Stole") || name.StartsWith("Wrench") || name == "PowderKeg" || name == "FuseSpark" || name.StartsWith("SoulCrystal");
            return !isWorn && place.y > neck.y - 0.03f && Mathf.Abs(place.x) < 0.5f ? TroopBone.Head : TroopBone.Upper;
        }

        // --- Breath ---

        private static Material[] _fireBreath, _acidBreath, _prismaticBreath;

        /// <summary>
        /// The colors of a breath, from the mouth to where it fades.
        /// </summary>
        public static Material[] GetBreathMaterials(BreathKind kind) => kind switch
        {
            BreathKind.Acid => GetBreath(ref _acidBreath, "Acid", new Color(0.70f, 1f, 0.20f), new Color(0.34f, 0.80f, 0.06f), new Color(0.10f, 0.36f, 0.05f)),
            BreathKind.Prismatic => GetBreath(ref _prismaticBreath, "Prismatic", new Color(0.60f, 1f, 0.95f), new Color(0.22f, 0.55f, 1f), new Color(0.66f, 0.20f, 0.95f)),
            _ => GetBreath(ref _fireBreath, "Fire", new Color(1f, 0.60f, 0.10f), new Color(1f, 0.30f, 0.03f), new Color(0.50f, 0.07f, 0.02f))
        };

        private static Material[] GetBreath(ref Material[] cache, string name, params Color[] colors)
        {
            if (cache == null || cache[0] == null)
            {
                cache = new Material[colors.Length];
                for (int i = 0; i < colors.Length; i++) cache[i] = GetEmissive($"Breath{name}{i}", colors[i] * 0.3f, colors[i] * 0.9f, 0.1f, 0f);
            }
            return cache;
        }

        public static Mesh PuffMesh => GetLowSphere();
        public static Mesh ArrowShaftMesh => GetCyl6();
        public static Mesh ArrowTipMesh => GetCone6();
        public static Mesh BoxMesh => GetBox();
        public static Mesh ShardMesh => GetOcta();
        public static Mesh RingMesh => GetRing();
        public static Material RopeMaterial => GetLit("Rope", new Color(0.90f, 0.74f, 0.46f), 0.1f, 0f);
    }
}
