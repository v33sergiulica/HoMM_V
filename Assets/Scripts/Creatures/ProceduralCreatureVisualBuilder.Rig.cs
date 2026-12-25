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

        public AttackStyle style;
        public BreathKind breath;
        public float height;
        public float neckBend = 1f; // Beasts with a short neck lower their head less
        public readonly List<Joint> joints = new List<Joint>();
        public readonly List<Vector3> mouths = new List<Vector3>(); // At rest, like everything else here
        public Vector3 handL, handR;
        public Vector3 bowTop, bowBottom;
        public Vector3 weaponAlong;   // From the hand to the tip of a spear
        public float weaponLength;
        public bool holdsWithBoth;    // The left hand is on the weapon of the right one
        public bool isMounted;
        public Material arrowMaterial, tipMaterial;

        public void Add(TroopBone bone, TroopBone parent, Vector3 pivot) => joints.Add(new Joint { bone = bone, parent = Has(parent) ? parent : TroopBone.Root, pivot = pivot });
        public int IndexOf(TroopBone bone) => joints.FindIndex(joint => joint.bone == bone);
        public bool Has(TroopBone bone) => IndexOf(bone) >= 0;
        public Vector3 PivotOf(TroopBone bone) => joints[IndexOf(bone)].pivot;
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
                merged = Merge(key, model, BuildRig(data, model));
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
                var weight = new BoneWeight { boneIndex0 = Mathf.Max(0, rig.IndexOf(FindBone(rig, part.transform))), weight0 = 1f };
                for (int i = first; i < vertices.Count; i++) weights.Add(weight);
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
            if (rig != null) rig.height = result.bounds.max.y;
            return new BattleModel { mesh = result, materials = materials.ToArray(), rig = rig };
        }

        // --- Bones ---

        private static TroopRig BuildRig(CreatureData data, Transform p)
        {
            const CombatAbility breaths = CombatAbility.FireBreath | CombatAbility.PrismaticBreath | CombatAbility.LiquidFlame;
            if ((data.CombatAbilities & breaths) != 0) return BuildBeastRig(data, p);
            foreach ((string part, AttackStyle style) in _weapons)
            {
                Transform weapon = p.Find(part);
                if (weapon != null) return BuildArmedRig(p, weapon, style);
            }
            return null;
        }

        /// <summary>
        /// The part that tells what a troop fights with.
        /// </summary>
        private static readonly (string part, AttackStyle style)[] _weapons =
        {
            ("BowUpper", AttackStyle.Bow), ("SwordBlade", AttackStyle.Sword), ("HowlBladeL", AttackStyle.TwinSwords),
            ("DefenderAxeShaft", AttackStyle.Axe), ("MinotaurAxeShaft", AttackStyle.Axe), ("DevilAxeShaft", AttackStyle.Axe),
            ("AxeShaft", AttackStyle.Axe), ("ClubShaft", AttackStyle.Axe), ("ScytheShaft", AttackStyle.Scythe),
            ("MaulShaft", AttackStyle.Hammer), ("BearRiderHammerShaft", AttackStyle.Hammer), ("ThaneHammerShaft", AttackStyle.Hammer),
            ("SpearShaft", AttackStyle.Spear), ("LanceShaft", AttackStyle.Spear), ("ForkShaft", AttackStyle.Spear)
        };

        private static readonly string[] _weaponParts =
        {
            "Sword", "BladeCore", "SpawnSwordEdge", "HowlBlade", "DefenderAxe", "MinotaurAxe", "DevilAxe", "Axe", "Club", "Cleaver", "LeftHook",
            "Scythe", "Maul", "BearRiderHammer", "ThaneHammer", "Spear", "Harpoon", "Lance", "Fork"
        };

        /// <summary>
        /// A troop with two arms, a waist and perhaps wings or a mount.
        /// </summary>
        private static TroopRig BuildArmedRig(Transform p, Transform weapon, AttackStyle style)
        {
            Transform torso = FindPart(p, "RiderTorso", "Torso", "Cuirass", "ChestPlate", "Spine", "ShroudBody");
            Transform head = FindPart(p, "Head", "Skull", "RiderHelm", "VoidFace", "ShadowFace");
            Transform handL = p.Find("HandL"), handR = p.Find("HandR");
            bool isGhost = torso != null && torso.name == "ShroudBody"; // Its arms have neither elbows nor hands
            if (torso == null || head == null || !isGhost && (handL == null || handR == null)) return null;

            Transform hindLeg = torso.name == "RiderTorso" ? p.Find("LegBL") : null;
            var rig = new TroopRig { style = isGhost ? AttackStyle.Axe : style, isMounted = hindLeg != null };
            rig.Add(TroopBone.Root, TroopBone.Root, rig.isMounted ? new Vector3(0f, 0f, hindLeg.localPosition.z) : Vector3.zero); // Mounts rear up on their hind legs
            rig.Add(TroopBone.Upper, TroopBone.Root, torso.localPosition - Vector3.up * (torso.localScale.y * 0.5f));
            rig.Add(TroopBone.Head, TroopBone.Upper, head.localPosition - Vector3.up * (head.localScale.y * 0.5f));
            if (isGhost)
            {
                rig.Add(TroopBone.ArmL, TroopBone.Upper, EndOf(p.Find("ArmL"), -0.5f));
                rig.Add(TroopBone.ArmR, TroopBone.Upper, EndOf(p.Find("ArmR"), -0.5f));
            }
            else
            {
                rig.handL = handL.localPosition;
                rig.handR = handR.localPosition;
                AddArmBones(rig, p.Find("ArmL"), TroopBone.ArmL, TroopBone.ForearmL);
                AddArmBones(rig, p.Find("ArmR"), TroopBone.ArmR, TroopBone.ForearmR);
                Vector3 toLeftHand = rig.handL - weapon.localPosition;
                rig.holdsWithBoth = weapon.name.EndsWith("Shaft") && Vector3.ProjectOnPlane(toLeftHand, weapon.localRotation * Vector3.up).magnitude < 0.02f;
            }
            AddWingBones(rig, p, TroopBone.Upper, "WingUpper", "BatCloak", "DevilWing");

            if (style == AttackStyle.Bow)
            {
                Transform upperLimb = p.Find("BowUpper"), lowerLimb = p.Find("BowLower"), arrow = p.Find("Arrow");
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
                rig.weaponAlong = weapon.localRotation * Vector3.up;
                rig.weaponLength = weapon.localScale.y;
                rig.arrowMaterial = GetMaterial(weapon);
                rig.tipMaterial = tip != null ? GetMaterial(tip) : rig.arrowMaterial;
                rig.Add(TroopBone.Weapon, TroopBone.Root, rig.handR);
            }
            else
            {
                foreach (Transform part in p)
                {
                    if (part.name == "SwordGuard" && part.localPosition.x < 0f) rig.style = AttackStyle.TwinSwords;
                }
            }
            return rig;
        }

        /// <summary>
        /// A beast that breathes fire or acid: its neck, head, jaw and wings move.
        /// </summary>
        private static TroopRig BuildBeastRig(CreatureData data, Transform p)
        {
            Transform neck = FindPart(p, "Neck1", "Neck");
            Transform skull = FindPart(p, "DragonSkull", "Head");
            Transform jaw = p.Find("DragonJaw");
            if (neck == null || skull == null) return null;

            var rig = new TroopRig { style = AttackStyle.Breath, breath = GetBreathKind(data) };
            rig.Add(TroopBone.Root, TroopBone.Root, Vector3.zero);
            Vector3 end = EndOf(neck, 0.5f), start = EndOf(neck, -0.5f);
            rig.Add(TroopBone.Neck, TroopBone.Root, start.z < end.z ? start : end);
            rig.Add(TroopBone.Head, TroopBone.Neck, BackOf(skull));
            if (jaw == null) rig.neckBend = 0.4f;
            else rig.Add(TroopBone.Jaw, TroopBone.Head, BackOf(jaw));
            AddWingBones(rig, p, TroopBone.Root, "DragonWing");

            foreach (Transform part in p)
            {
                if (part == skull && jaw != null || part.name.EndsWith("_Snout")) rig.mouths.Add(part.localPosition + part.localRotation * new Vector3(0f, -part.localScale.y * 0.4f, part.localScale.z * 0.5f));
            }
            return rig;
        }

        private static BreathKind GetBreathKind(CreatureData data)
        {
            if (data.CombatAbilities.Has(CombatAbility.PrismaticBreath)) return BreathKind.Prismatic;
            return data.Abilities.Exists(ability => ability != null && ability.AbilityName.Contains("Acid")) ? BreathKind.Acid : BreathKind.Fire;
        }

        private static void AddArmBones(TroopRig rig, Transform arm, TroopBone upper, TroopBone lower)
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
            bool isLeft = name.EndsWith("L");
            if (rig.Has(TroopBone.WingL) && (name.Contains("Wing") || name.StartsWith("BatCloak"))) return isLeft ? TroopBone.WingL : TroopBone.WingR;
            return rig.Has(TroopBone.Neck) ? FindBeastBone(rig, name, place) : FindArmedBone(rig, name, place, isLeft);
        }

        private static TroopBone FindBeastBone(TroopRig rig, string name, Vector3 place)
        {
            if (name == "DragonJaw") return TroopBone.Jaw;
            if (name.StartsWith("Neck") || name.Contains("Collar") || name.EndsWith("DragonGlow")) return TroopBone.Neck;
            if (name.StartsWith("Dragon") && (name.Contains("Skull") || name.Contains("Horn"))) return TroopBone.Head;
            if (name.StartsWith("Head") || name.StartsWith("Eye") || name.Contains("Frill") || name.Contains("Ruff")) return TroopBone.Head;
            bool isRidge = name.StartsWith("Dorsal") || name.StartsWith("CrystalSpire");
            return isRidge && place.y > rig.PivotOf(TroopBone.Neck).y + 0.2f ? TroopBone.Neck : TroopBone.Root;
        }

        private static readonly string[] _riderParts = { "Rider", "Eye", "Beard", "Champ", "Visor", "Pauldron" };

        private static TroopBone FindArmedBone(TroopRig rig, string name, Vector3 place, bool isLeft)
        {
            switch (name)
            {
                case "BowUpper": case "BowLower": return TroopBone.Bow;
                case "BowStringTop": return TroopBone.StringTop;
                case "BowStringBottom": return TroopBone.StringBottom;
                case "Arrow": case "ArcaneArrowGlow": return TroopBone.Arrow;
                case "ArmL": return TroopBone.ArmL;
                case "ArmR": return TroopBone.ArmR;
            }
            if (name.StartsWith("ArmLower") || name.StartsWith("Hand") || name.StartsWith("Gauntlet") || name.StartsWith("Bracer") || name.StartsWith("Whip")) return isLeft ? TroopBone.ForearmL : TroopBone.ForearmR;
            bool isWeapon = name != "SpearQuiver" && System.Array.Exists(_weaponParts, name.StartsWith);
            if (isWeapon && rig.Has(TroopBone.Weapon)) return TroopBone.Weapon;
            if (isWeapon || name.Contains("Shield") || name.StartsWith("Buckler"))
            {
                if (!rig.Has(TroopBone.ForearmR)) return TroopBone.ArmR;
                return place.x < 0f ? TroopBone.ForearmL : TroopBone.ForearmR;
            }
            if (rig.isMounted && !System.Array.Exists(_riderParts, name.StartsWith)) return TroopBone.Root;
            if (name == "CloakBase" || name == "CloakTrail") return TroopBone.Root; // A robe down to the ground
            if (name.Contains("Cape") || name.Contains("Cloak")) return TroopBone.Upper; // Hangs from the shoulders
            if (place.y < rig.PivotOf(TroopBone.Upper).y) return TroopBone.Root;
            if (name.StartsWith("Beard")) return TroopBone.Head;

            Vector3 neck = rig.PivotOf(TroopBone.Head);
            bool isWorn = name.Contains("Collar") || name.Contains("Pauldron") || name.Contains("Shoulder") || name.Contains("Quiver") || name.Contains("Fletch")
                          || name.Contains("Back") || name.Contains("Fume") || name.StartsWith("Neck") || name.StartsWith("Spare") || name == "Hunch"
                          || name.StartsWith("FlameLordL") || name.StartsWith("FlameLordR") || name.StartsWith("StormArc");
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
    }
}
