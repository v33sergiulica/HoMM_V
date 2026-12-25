using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace HommClone.Creatures
{
    /// <summary>
    /// What a finished creature still lacks: elbows, hands that hold its weapon, feet, a neck and a face.
    /// </summary>
    public static partial class ProceduralCreatureVisualBuilder
    {
        private static Material MatEyeDark => GetLit("Shared_EyeDark", new Color(0.07f, 0.06f, 0.07f), 0.55f, 0.0f);

        private static void AddDetails(Transform p)
        {
            Transform torso = FindPart(p, "Torso", "Cuirass", "ChestPlate", "RiderTorso");
            if (torso == null || torso.localScale.z > torso.localScale.x * 1.15f) return; // Beasts have no arms

            Transform head = FindPart(p, "Head");
            Material skin = head != null ? GetMaterial(head) : null;
            bool hasSkin = skin == MatSkin;

            AddArm(p, torso, -1f, hasSkin ? skin : null);
            AddArm(p, torso, 1f, hasSkin ? skin : null);

            if (p.Find("LegFL") == null)
            {
                AddFoot(p, p.Find("LegL"));
                AddFoot(p, p.Find("LegR"));
            }
            if (p.Find("RiderTorso") == torso) AddRiderLegs(p, torso);
            if (!hasSkin) return;

            Vector3 neck = head.localPosition + new Vector3(0f, -head.localScale.y * 0.55f, -0.01f);
            AddPart(p, "NeckSkin", GetCyl6(), neck, Vector3.zero, new Vector3(head.localScale.x * 0.5f, head.localScale.y * 0.5f, head.localScale.z * 0.5f), skin);
            Vector3 face = head.localPosition + new Vector3(0f, 0.01f, head.localScale.z * 0.44f);
            AddPart(p, "Nose", GetLowSphere(), face + new Vector3(0f, -0.015f, 0.012f), Vector3.zero, new Vector3(0.036f, 0.05f, 0.05f), skin);
            if (p.Find("EyeL") != null) return;
            AddPart(p, "PupilL", GetLowSphere(), face + new Vector3(-0.045f, 0.02f, -0.006f), Vector3.zero, new Vector3(0.036f, 0.045f, 0.03f), MatEyeDark);
            AddPart(p, "PupilR", GetLowSphere(), face + new Vector3(0.045f, 0.02f, -0.006f), Vector3.zero, new Vector3(0.036f, 0.045f, 0.03f), MatEyeDark);
        }

        /// <summary>
        /// Replaces a straight arm with an upper arm, a forearm and a hand, which closes around the nearest weapon in reach.
        /// </summary>
        private static void AddArm(Transform p, Transform torso, float side, Material skin)
        {
            string tag = side < 0f ? "L" : "R";
            Transform arm = p.Find("Arm" + tag);
            Vector3 shoulder;
            float length, thickness;
            Material sleeve;
            Vector3 rest;
            if (arm != null)
            {
                if (arm.localScale.y < arm.localScale.x) return;
                shoulder = torso.localPosition + torso.localRotation * new Vector3(0f, torso.localScale.y * 0.34f, 0f);
                shoulder.x = side * Mathf.Max(torso.localScale.x * 0.5f, Mathf.Abs(arm.localPosition.x) * 0.92f);
                Vector3 half = arm.localRotation * Vector3.up * (arm.localScale.y * 0.5f);
                if ((arm.localPosition + half - shoulder).sqrMagnitude < (arm.localPosition - half - shoulder).sqrMagnitude) half = -half;
                rest = arm.localPosition + half * 1.1f; // The end that is further from the shoulder
                length = arm.localScale.y * 1.1f;
                thickness = arm.localScale.x;
                sleeve = GetMaterial(arm);
            }
            else
            {
                Transform pauldron = FindPart(p, "Pauldron" + tag, "RiderPauldron" + tag, "Shoulder" + tag);
                if (pauldron == null) return;
                length = torso.localScale.y * 1.15f;
                thickness = Mathf.Max(0.09f, torso.localScale.x * 0.26f);
                shoulder = pauldron.localPosition + new Vector3(0f, -pauldron.localScale.y * 0.1f, 0f);
                rest = shoulder + new Vector3(side * 0.05f, -length * 0.75f, length * 0.4f);
                sleeve = GetMaterial(torso);
            }

            Transform bracer = p.Find("Bracer" + tag);
            Vector3 hand = bracer != null && Vector3.Distance(bracer.localPosition, shoulder) < length * 1.8f ? bracer.localPosition : FindGrip(p, shoulder, rest, length * 1.3f);
            Vector3 reach = hand - shoulder;
            float distance = Mathf.Max(0.02f, reach.magnitude);
            float bend = Mathf.Sqrt(Mathf.Max(0f, length * length - distance * distance)) * 0.5f;
            Vector3 outward = Vector3.ProjectOnPlane(new Vector3(side * 0.55f, -0.5f, -0.65f), reach / distance).normalized;
            Vector3 elbow = shoulder + reach * 0.5f + outward * bend;

            if (arm != null) PlaceLimb(arm, shoulder, elbow, thickness);
            else AddLimb(p, "Arm" + tag, shoulder, elbow, thickness, sleeve);
            AddLimb(p, "ArmLower" + tag, elbow, hand, thickness * 0.88f, sleeve);
            AddPart(p, "Hand" + tag, GetLowSphere(), hand, Vector3.zero, Vector3.one * (thickness * 1.12f), skin != null ? skin : sleeve);
        }

        private static void AddLimb(Transform p, string partName, Vector3 from, Vector3 to, float thickness, Material material)
        {
            AddPart(p, partName, GetCyl6(), from, Vector3.zero, Vector3.one, material);
            PlaceLimb(p.GetChild(p.childCount - 1), from, to, thickness);
        }

        private static void PlaceLimb(Transform limb, Vector3 from, Vector3 to, float thickness)
        {
            Vector3 along = from - to;
            limb.localPosition = (from + to) * 0.5f;
            limb.localRotation = Quaternion.FromToRotation(Vector3.up, along);
            limb.localScale = new Vector3(thickness, along.magnitude + thickness * 0.35f, thickness);
        }

        /// <summary>
        /// The point of a weapon that a hand can hold from this shoulder, or where the hand hangs if there is none.
        /// </summary>
        private static Vector3 FindGrip(Transform p, Vector3 shoulder, Vector3 rest, float reach)
        {
            Vector3 best = rest;
            float bestDistance = float.MaxValue;
            foreach (Transform part in p)
            {
                string name = part.name;
                bool isGuard = name == "SwordGuard";
                if (!isGuard && !name.EndsWith("Shaft") && !name.EndsWith("Handle") && !name.Contains("Hilt") && !name.EndsWith("Grip") && name != "Arrow") continue;
                Vector3 up = part.localRotation * Vector3.up;
                Vector3 from = part.localPosition, to = from;
                if (isGuard) from = to = from - up * 0.05f; // The hand sits below the guard
                else if (name == "LanceShaft") to = from + up * (part.localScale.y * 0.15f);
                else if (name != "Arrow")
                {
                    from -= up * (part.localScale.y * 0.42f);
                    to += up * (part.localScale.y * 0.42f);
                }
                Vector3 line = to - from;
                float share = line.sqrMagnitude < 0.0001f ? 0f : Mathf.Clamp01(Vector3.Dot(rest - from, line) / line.sqrMagnitude);
                Vector3 point = from + line * share;
                float distance = Vector3.Distance(point, rest);
                if (Vector3.Distance(point, shoulder) > reach || distance >= bestDistance) continue;
                bestDistance = distance;
                best = point;
            }
            return best;
        }

        private static void AddFoot(Transform p, Transform leg)
        {
            if (leg == null) return;
            string tag = leg.name.Substring(3);
            if (p.Find("Boot" + tag) != null || p.Find("Foot" + tag) != null || p.Find("Hoof" + tag) != null) return;
            float width = leg.localScale.x;
            float ground = leg.localPosition.y - leg.localScale.y * 0.5f;
            AddPart(p, "Foot" + tag, GetBox(), new Vector3(leg.localPosition.x, ground + width * 0.32f, leg.localPosition.z + width * 0.42f), Vector3.zero, new Vector3(width * 1.05f, width * 0.64f, width * 1.9f), GetMaterial(leg));
        }

        private static void AddRiderLegs(Transform p, Transform torso)
        {
            if (p.Find("RiderLegL") != null) return;
            Vector3 hip = torso.localPosition + new Vector3(0f, -torso.localScale.y * 0.5f, 0.02f);
            float width = torso.localScale.x;
            for (float side = -1f; side <= 1f; side += 2f)
            {
                string tag = side < 0f ? "L" : "R";
                Vector3 knee = hip + new Vector3(side * width * 0.86f, -width * 0.42f, width * 0.45f);
                Vector3 foot = knee + new Vector3(0f, -width * 0.85f, -width * 0.18f);
                AddLimb(p, "LegRider" + tag, hip + new Vector3(side * width * 0.3f, 0f, 0f), knee, width * 0.34f, GetMaterial(torso));
                AddLimb(p, "LegRiderLower" + tag, knee, foot, width * 0.28f, GetMaterial(torso));
                AddPart(p, "RiderFoot" + tag, GetBox(), foot + new Vector3(0f, 0f, width * 0.12f), Vector3.zero, new Vector3(width * 0.28f, width * 0.2f, width * 0.5f), GetMaterial(torso));
            }
        }

        private static readonly Dictionary<string, (Mesh mesh, Material[] materials)> _mergedCache = new Dictionary<string, (Mesh, Material[])>();

        /// <summary>
        /// Turns all parts of a finished creature into a single mesh, which is much quicker to draw. Only for models whose parts nobody looks for.
        /// </summary>
        public static void MergeParts(CreatureData data, Transform model)
        {
            if (data.Traits.IsObject()) return;
            string key = $"{data.FactionType}_{data.Tier}_{data.UpgradeRank}_{data.CreatureName}";
            if (!_mergedCache.TryGetValue(key, out var merged) || merged.mesh == null || System.Array.Exists(merged.materials, m => m == null))
            {
                merged = Merge(key, model);
                _mergedCache[key] = merged;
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
            body.AddComponent<MeshFilter>().sharedMesh = merged.mesh;
            body.AddComponent<MeshRenderer>().sharedMaterials = merged.materials;
        }

        private static (Mesh, Material[]) Merge(string key, Transform model)
        {
            var vertices = new List<Vector3>();
            var normals = new List<Vector3>();
            var shades = new List<Vector2>();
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
            }
            var result = new Mesh { name = "Mesh_ProcUnit_Merged_" + key, indexFormat = vertices.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
            result.SetVertices(vertices);
            result.SetNormals(normals);
            result.SetUVs(0, shades);
            result.subMeshCount = triangles.Count;
            for (int i = 0; i < triangles.Count; i++) result.SetTriangles(triangles[i], i);
            result.RecalculateBounds();
            result.Optimize();
            return (result, materials.ToArray());
        }

        private static Transform FindPart(Transform p, params string[] names)
        {
            foreach (string name in names)
            {
                Transform part = p.Find(name);
                if (part != null) return part;
            }
            return null;
        }

        private static Material GetMaterial(Transform part) => part.GetComponent<MeshRenderer>().sharedMaterial;
    }
}
