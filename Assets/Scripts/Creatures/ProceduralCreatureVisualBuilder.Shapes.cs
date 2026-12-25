using System.Collections.Generic;
using UnityEngine;

namespace HommClone.Creatures
{
    /// <summary>
    /// The shapes creatures are really built from: the builders ask for plain boxes and cylinders, and get rounded bodies, limbs,
    /// skulls and feathered wings of the same size instead.
    /// </summary>
    public static partial class ProceduralCreatureVisualBuilder
    {
        /// <summary>
        /// One cross-section of a body: its height, half its width and depth, and how far it is moved forward.
        /// </summary>
        private readonly struct Slice
        {
            public readonly float y, halfX, halfZ, z;

            public Slice(float y, float halfX, float halfZ, float z = 0f)
            {
                this.y = y;
                this.halfX = halfX;
                this.halfZ = halfZ;
                this.z = z;
            }
        }

        private static readonly Slice[] TorsoSlices =
        {
            new Slice(-0.50f, 0.38f, 0.40f), new Slice(-0.30f, 0.38f, 0.41f), new Slice(0.00f, 0.45f, 0.48f, 0.01f),
            new Slice(0.24f, 0.51f, 0.50f, 0.02f), new Slice(0.40f, 0.47f, 0.42f), new Slice(0.50f, 0.26f, 0.28f)
        };

        private static readonly Slice[] BarrelSlices = // From the haunches to the chest
        {
            new Slice(-0.50f, 0.30f, 0.32f), new Slice(-0.38f, 0.46f, 0.46f), new Slice(-0.10f, 0.45f, 0.43f),
            new Slice(0.22f, 0.49f, 0.49f), new Slice(0.40f, 0.44f, 0.47f), new Slice(0.50f, 0.28f, 0.32f)
        };

        private static readonly Slice[] SkullSlices = // From the neck to the nose
        {
            new Slice(-0.50f, 0.36f, 0.38f), new Slice(-0.30f, 0.50f, 0.50f), new Slice(-0.02f, 0.46f, 0.46f),
            new Slice(0.24f, 0.33f, 0.36f), new Slice(0.42f, 0.33f, 0.34f), new Slice(0.50f, 0.20f, 0.22f)
        };

        private static readonly Slice[] LimbSlices =
        {
            new Slice(-0.50f, 0.38f, 0.38f), new Slice(-0.42f, 0.42f, 0.42f), new Slice(-0.12f, 0.50f, 0.50f),
            new Slice(0.05f, 0.46f, 0.46f), new Slice(0.32f, 0.58f, 0.58f), new Slice(0.46f, 0.52f, 0.52f), new Slice(0.50f, 0.34f, 0.34f)
        };

        private static readonly Slice[] BlockSlices =
        {
            new Slice(-0.50f, 0.42f, 0.42f), new Slice(-0.42f, 0.50f, 0.50f), new Slice(0.42f, 0.50f, 0.50f), new Slice(0.50f, 0.42f, 0.42f)
        };

        private static readonly Slice[] HornSlices =
        {
            new Slice(0.00f, 0.44f, 0.44f), new Slice(0.06f, 0.50f, 0.50f), new Slice(0.50f, 0.29f, 0.29f), new Slice(0.90f, 0.08f, 0.08f), new Slice(1.00f, 0.005f, 0.005f)
        };

        private static Texture2D _shadeTexture;

        /// <summary>
        /// Darkens every part towards its underside, which gives the plain colors some depth.
        /// </summary>
        private static Texture2D GetShadeTexture()
        {
            if (_shadeTexture != null) return _shadeTexture;
            const int height = 32;
            _shadeTexture = new Texture2D(1, height, TextureFormat.RGB24, false) { name = "Tex_ProcUnit_Shade", wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < height; y++)
            {
                float light = Mathf.Lerp(0.66f, 1f, Mathf.SmoothStep(0f, 1f, y / (height - 1f) * 1.15f));
                _shadeTexture.SetPixel(0, y, new Color(light, light, Mathf.Lerp(light, 1f, 0.12f)));
            }
            _shadeTexture.Apply(false, true);
            return _shadeTexture;
        }

        /// <summary>
        /// The finer shape for a part that the builders describe with a plain one.
        /// </summary>
        private static Mesh Refine(string partName, Mesh plain, Vector3 scale)
        {
            string shape = plain.name.Substring(plain.name.LastIndexOf('_') + 1);
            switch (shape)
            {
                case "Box":
                    if (Mathf.Min(scale.x, scale.z) < 0.03f || partName.Contains("Blade")) return GetShaded(plain); // Blades stay sharp
                    if (partName.Contains("Skull") || partName.Contains("Head") && !partName.Contains("Hammer") || partName.Contains("Jaw")) return GetShape("Skull", SkullSlices, 12, 3f, true);
                    bool isLong = scale.z > scale.x * 1.15f && scale.z > scale.y;
                    if (isLong && (partName.EndsWith("Torso") || partName.EndsWith("Body"))) return GetShape("Barrel", BarrelSlices, 14, 2.4f, true);
                    if (partName.EndsWith("Torso") || partName == "Cuirass" || partName.EndsWith("Plate") && scale.y > 0.4f && scale.z > 0.2f) return GetShape("Torso", TorsoSlices, 14, 2.8f);
                    return GetShape("Block", BlockSlices, 16, 5f);
                case "Cyl6":
                    return IsLimb(partName) ? GetShape("Limb", LimbSlices, 10, 2f) : GetClosedCylinder("Cyl12", 12, 0.5f, 0.5f, -0.5f, 0.5f);
                case "Cyl8":
                    return GetClosedCylinder("Cyl20", 20, 0.5f, 0.5f, -0.5f, 0.5f);
                case "Cone6":
                    return GetShape("Horn", HornSlices, 10, 2f);
                case "Frustum6":
                    return GetRobe();
                case "LowSphere":
                    return partName.StartsWith("Hair") ? GetHair() : GetFineSphere();
                case "FeatherWingR":
                    return GetFeatheredWing("FeatheredWingR", false);
                case "FeatherWingL":
                    return GetFeatheredWing("FeatheredWingL", true);
                case "BatWingR":
                    return GetMembraneWing("MembraneWingR", false);
                case "BatWingL":
                    return GetMembraneWing("MembraneWingL", true);
                default:
                    return GetShaded(plain);
            }
        }

        /// <summary>
        /// The same shape, prepared for the shade texture.
        /// </summary>
        private static Mesh GetShaded(Mesh plain)
        {
            string key = "Shaded_" + plain.name;
            if (_meshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            return Store(key, new List<Vector3>(plain.vertices), new List<int>(plain.triangles), 25f);
        }

        private static bool IsLimb(string partName) => partName.StartsWith("Leg") || partName.StartsWith("BoneLeg") || partName.StartsWith("Arm") || partName.StartsWith("HindLeg") || partName.StartsWith("ForeClaw");

        /// <summary>
        /// A body with these slices. `along` lays it down, so that the slices run from back to front.
        /// </summary>
        private static Mesh GetShape(string key, Slice[] slices, int sides, float squareness, bool along = false)
        {
            if (_meshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            var v = new List<Vector3>();
            var t = new List<int>();
            Vector3 Point(Slice slice, int side)
            {
                float angle = Mathf.PI * 2f * (side + 0.5f) / sides;
                float cos = Mathf.Cos(angle), sin = Mathf.Sin(angle);
                float x = Mathf.Sign(cos) * Mathf.Pow(Mathf.Abs(cos), 2f / squareness) * slice.halfX;
                float z = Mathf.Sign(sin) * Mathf.Pow(Mathf.Abs(sin), 2f / squareness) * slice.halfZ + slice.z;
                return along ? new Vector3(x, -z, slice.y) : new Vector3(x, slice.y, z);
            }
            for (int side = 0; side < sides; side++)
            {
                for (int i = 0; i + 1 < slices.Length; i++)
                {
                    AddQuad(v, t, Point(slices[i], side), Point(slices[i + 1], side), Point(slices[i + 1], side + 1), Point(slices[i], side + 1));
                }
                Slice bottom = slices[0], top = slices[slices.Length - 1];
                Vector3 low = along ? new Vector3(0f, -bottom.z, bottom.y) : new Vector3(0f, bottom.y, bottom.z);
                Vector3 high = along ? new Vector3(0f, -top.z, top.y) : new Vector3(0f, top.y, top.z);
                AddTri(v, t, low, Point(bottom, side), Point(bottom, side + 1));
                AddTri(v, t, high, Point(top, side + 1), Point(top, side));
            }
            return Store(key, v, t, 50f);
        }

        /// <summary>
        /// A long skirt that falls in folds.
        /// </summary>
        private static Mesh GetRobe()
        {
            const string key = "Robe";
            if (_meshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            var v = new List<Vector3>();
            var t = new List<int>();
            const int sides = 36, rows = 6;
            Vector3 Point(int row, int side)
            {
                float height = (float)row / rows;
                float angle = Mathf.PI * 2f * side / sides;
                float radius = Mathf.Lerp(0.5f, 0.28f, Mathf.Pow(height, 0.8f));
                radius *= 1f - 0.09f * (1f - height) * (1f + Mathf.Cos(angle * 9f)) * 0.5f;
                return new Vector3(Mathf.Cos(angle) * radius, height, Mathf.Sin(angle) * radius);
            }
            for (int side = 0; side < sides; side++)
            {
                for (int row = 0; row < rows; row++) AddQuad(v, t, Point(row, side), Point(row + 1, side), Point(row + 1, side + 1), Point(row, side + 1));
                AddTri(v, t, Vector3.zero, Point(0, side), Point(0, side + 1));
                AddTri(v, t, Vector3.up, Point(rows, side + 1), Point(rows, side));
            }
            return Store(key, v, t, 50f);
        }

        private static Mesh GetFineSphere()
        {
            const string key = "FineSphere";
            if (_meshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            var v = new List<Vector3>();
            var t = new List<int>();
            const int stacks = 9, slices = 14;
            for (int st = 0; st < stacks; st++)
            {
                float phi0 = Mathf.PI * st / stacks, phi1 = Mathf.PI * (st + 1) / stacks;
                for (int sl = 0; sl < slices; sl++)
                {
                    float th0 = Mathf.PI * 2f * sl / slices, th1 = Mathf.PI * 2f * (sl + 1) / slices;
                    Vector3 p00 = SpherePoint(0.5f, phi0, th0), p10 = SpherePoint(0.5f, phi1, th0), p11 = SpherePoint(0.5f, phi1, th1), p01 = SpherePoint(0.5f, phi0, th1);
                    if (st > 0) AddTri(v, t, p00, p01, p11);
                    if (st < stacks - 1) AddTri(v, t, p00, p11, p10);
                }
            }
            return Store(key, v, t, 80f);
        }

        /// <summary>
        /// Combed hair that falls down to the shoulders at the back and leaves the face free.
        /// </summary>
        private static Mesh GetHair()
        {
            const string key = "Hair";
            if (_meshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            var v = new List<Vector3>();
            var t = new List<int>();
            const int sides = 28, rows = 8;
            Vector3 Point(int row, int side)
            {
                float angle = Mathf.PI * 2f * side / sides;
                float back = Mathf.Clamp01(0.5f - 0.75f * Mathf.Sin(angle)); // 1 at the back of the head, 0 over the face
                float down = (float)row / rows;
                float bottom = Mathf.Lerp(0.16f, -1.05f, Mathf.SmoothStep(0f, 1f, back));
                float y = Mathf.Lerp(0.56f, bottom, 1f - Mathf.Cos(down * Mathf.PI * 0.5f));
                float radius = 0.56f * Mathf.Sqrt(Mathf.Clamp01(1f - Mathf.Pow(Mathf.Max(0f, y) / 0.56f, 2f)));
                radius *= 1f + 0.05f * Mathf.Cos(angle * 7f) * down; // Strands
                if (y < 0f) radius *= 1f + 0.22f * y; // Narrower towards the ends
                return new Vector3(Mathf.Cos(angle) * radius, y, Mathf.Sin(angle) * radius);
            }
            for (int side = 0; side < sides; side++)
            {
                for (int row = 0; row < rows; row++)
                {
                    AddQuad(v, t, Point(row + 1, side), Point(row, side), Point(row, side + 1), Point(row + 1, side + 1));
                    AddQuad(v, t, Point(row + 1, side + 1) * 0.94f, Point(row, side + 1) * 0.94f, Point(row, side) * 0.94f, Point(row + 1, side) * 0.94f);
                }
            }
            return Store(key, v, t, 60f);
        }

        /// <summary>
        /// Two rows of feathers along the wing's arm, the outer ones the longest.
        /// </summary>
        private static Mesh GetFeatheredWing(string key, bool mirrorLeft)
        {
            if (_meshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            var v = new List<Vector3>();
            var t = new List<int>();
            Vector2 Arm(float along) => Vector2.Lerp(Vector2.Lerp(Vector2.zero, new Vector2(0.22f, 0.52f), along), Vector2.Lerp(new Vector2(0.22f, 0.52f), new Vector2(0.72f, 0.60f), along), along);
            for (int row = 0; row < 2; row++)
            {
                int feathers = row == 0 ? 10 : 8;
                for (int i = 0; i < feathers; i++)
                {
                    float along = (float)i / (feathers - 1);
                    float angle = Mathf.Lerp(-98f, 6f, Mathf.Pow(along, 1.5f)) * Mathf.Deg2Rad;
                    float length = (row == 0 ? Mathf.Lerp(0.30f, 0.52f, Mathf.Sin(along * Mathf.PI * 0.62f)) : Mathf.Lerp(0.18f, 0.24f, along)) * (i == feathers - 1 ? 0.62f : 1f);
                    float depth = row == 0 ? -0.02f + 0.004f * i : 0.03f + 0.004f * i;
                    AddFeather(v, t, Arm(along), new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)), length, row == 0 ? 0.075f : 0.065f, depth);
                }
            }
            for (int i = 0; i < 6; i++) AddTube(v, t, Arm(i / 6f), Arm((i + 1) / 6f), 0.055f - 0.005f * i, 0.050f - 0.005f * i);
            return StoreWing(key, v, t, mirrorLeft);
        }

        private static void AddFeather(List<Vector3> v, List<int> t, Vector2 root, Vector2 direction, float length, float halfWidth, float z)
        {
            Vector2 side = new Vector2(-direction.y, direction.x) * halfWidth;
            Vector2[] outline =
            {
                root, root + direction * length * 0.35f + side * 0.85f, root + direction * length * 0.78f + side, root + direction * length * 0.94f + side * 0.55f, root + direction * length,
                root + direction * length * 0.94f - side * 0.55f, root + direction * length * 0.78f - side, root + direction * length * 0.35f - side * 0.85f
            };
            Vector2 middle = root + direction * length * 0.55f;
            for (int i = 0; i < outline.Length; i++)
            {
                Vector2 a = outline[i], b = outline[(i + 1) % outline.Length];
                AddTri(v, t, At(middle, z + 0.022f), At(a, z), At(b, z)); // The quill stands out a little
                AddTri(v, t, At(middle, z - 0.022f), At(b, z), At(a, z));
            }
        }

        /// <summary>
        /// A leathery wing: skin stretched between the arm, four long fingers and the body.
        /// </summary>
        private static Mesh GetMembraneWing(string key, bool mirrorLeft)
        {
            if (_meshCache.TryGetValue(key, out Mesh cached) && cached != null) return cached;
            var v = new List<Vector3>();
            var t = new List<int>();
            Vector2 wrist = new Vector2(0.34f, 0.52f);
            Vector2[] tips = { new Vector2(1.02f, 0.62f), new Vector2(0.98f, 0.12f), new Vector2(0.70f, -0.24f), new Vector2(0.34f, -0.36f), new Vector2(0.02f, -0.30f) };
            const int steps = 6, rings = 4;
            for (int i = 0; i + 1 < tips.Length; i++)
            {
                Vector3 Skin(int step, int ring)
                {
                    float across = (float)step / steps, outward = (float)ring / rings;
                    Vector2 edge = Vector2.Lerp(tips[i], tips[i + 1], across);
                    edge = Vector2.Lerp(edge, wrist, 0.20f * Mathf.Sin(across * Mathf.PI)); // The edge hangs in arcs between the fingers
                    return At(Vector2.Lerp(wrist, edge, outward), -0.07f * Mathf.Sin(across * Mathf.PI) * outward);
                }
                for (int step = 0; step < steps; step++)
                {
                    for (int ring = 0; ring < rings; ring++) AddSheet(v, t, Skin(step, ring), Skin(step, ring + 1), Skin(step + 1, ring + 1), Skin(step + 1, ring));
                }
                AddTube(v, t, wrist, tips[i], 0.030f, 0.010f);
            }
            AddSheet(v, t, Vector3.zero, At(wrist, 0f), At(tips[4], 0f), At(tips[4], 0f)); // Between the arm and the body
            AddTube(v, t, Vector2.zero, wrist, 0.055f, 0.042f);
            AddTube(v, t, wrist, wrist + new Vector2(-0.02f, 0.16f), 0.035f, 0.004f); // Thumb claw
            return StoreWing(key, v, t, mirrorLeft);
        }

        private static Vector3 At(Vector2 point, float z) => new Vector3(point.x, point.y, z);

        /// <summary>
        /// A thin sheet that can be seen from both sides.
        /// </summary>
        private static void AddSheet(List<Vector3> v, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 half = new Vector3(0f, 0f, 0.006f);
            AddQuad(v, t, a + half, b + half, c + half, d + half);
            AddQuad(v, t, d - half, c - half, b - half, a - half);
        }

        private static void AddTube(List<Vector3> v, List<int> t, Vector2 from, Vector2 to, float fromRadius, float toRadius)
        {
            const int sides = 6;
            Vector2 direction = (to - from).normalized;
            Vector3 side = new Vector3(-direction.y, direction.x, 0f);
            Vector3 Around(int i)
            {
                float angle = Mathf.PI * 2f * i / sides;
                return side * Mathf.Cos(angle) + Vector3.forward * Mathf.Sin(angle);
            }
            for (int i = 0; i < sides; i++)
            {
                AddQuad(v, t, At(from, 0f) + Around(i) * fromRadius, At(from, 0f) + Around(i + 1) * fromRadius, At(to, 0f) + Around(i + 1) * toRadius, At(to, 0f) + Around(i) * toRadius);
            }
        }

        private static Mesh StoreWing(string key, List<Vector3> v, List<int> t, bool mirrorLeft)
        {
            if (mirrorLeft)
            {
                for (int i = 0; i < v.Count; i++) v[i] = new Vector3(-v[i].x, v[i].y, v[i].z);
                t.Reverse();
            }
            return Store(key, v, t, 40f);
        }

        /// <summary>
        /// Makes a mesh out of separate triangles: smooth where they meet at less than `smoothAngle`, with an edge elsewhere.
        /// </summary>
        private static Mesh Store(string key, List<Vector3> v, List<int> t, float smoothAngle)
        {
            var kept = new List<Vector3>(v.Count);
            for (int i = t.Count - 3; i >= 0; i -= 3)
            {
                // Where a shape comes to a point, some triangles have no surface
                if (Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]).sqrMagnitude < 1e-14f) t.RemoveRange(i, 3);
            }
            for (int i = 0; i < t.Count; i++)
            {
                kept.Add(v[t[i]]);
                t[i] = i;
            }
            v = kept;

            var faceNormals = new Vector3[v.Count];
            var corners = new Dictionary<Vector3Int, List<int>>();
            for (int i = 0; i < t.Count; i += 3)
            {
                Vector3 normal = Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]);
                for (int k = 0; k < 3; k++) faceNormals[t[i + k]] = normal;
            }
            float minY = float.MaxValue, maxY = float.MinValue;
            for (int i = 0; i < v.Count; i++)
            {
                Vector3Int corner = Vector3Int.RoundToInt(v[i] * 5000f);
                if (!corners.TryGetValue(corner, out List<int> shared)) corners[corner] = shared = new List<int>();
                shared.Add(i);
                minY = Mathf.Min(minY, v[i].y);
                maxY = Mathf.Max(maxY, v[i].y);
            }
            var normals = new Vector3[v.Count];
            var shades = new Vector2[v.Count];
            float smoothCos = Mathf.Cos(smoothAngle * Mathf.Deg2Rad);
            foreach (List<int> shared in corners.Values)
            {
                foreach (int i in shared)
                {
                    Vector3 sum = Vector3.zero;
                    foreach (int other in shared)
                    {
                        if (Vector3.Dot(faceNormals[i].normalized, faceNormals[other].normalized) >= smoothCos) sum += faceNormals[other];
                    }
                    normals[i] = sum.normalized;
                }
            }
            for (int i = 0; i < v.Count; i++) shades[i] = new Vector2(0.5f, (v[i].y - minY) / Mathf.Max(0.0001f, maxY - minY));

            Mesh mesh = new Mesh { name = "Mesh_ProcUnit_" + key };
            mesh.SetVertices(v);
            mesh.SetTriangles(t, 0);
            mesh.SetNormals(normals);
            mesh.SetUVs(0, shades);
            mesh.RecalculateBounds();
            _meshCache[key] = mesh;
            return mesh;
        }
    }
}
