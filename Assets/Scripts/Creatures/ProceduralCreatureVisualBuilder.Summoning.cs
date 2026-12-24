using UnityEngine;

namespace HommClone.Creatures
{
    /// <summary>
    /// Objects and mines of Summoning Magic, and the look of phantoms.
    /// </summary>
    public static partial class ProceduralCreatureVisualBuilder
    {
        private static Material MatConjStone => GetLit("Conj_Stone", new Color(0.36f, 0.38f, 0.40f), 0.14f, 0.04f);
        private static Material MatConjCrystal => GetEmissive("Conj_Crystal", new Color(0.36f, 0.86f, 0.80f), new Color(0.16f, 0.62f, 0.60f) * 1.2f, 0.80f, 0.10f);
        private static Material MatConjCrystalDeep => GetEmissive("Conj_CrystalDeep", new Color(0.36f, 0.42f, 0.92f), new Color(0.18f, 0.22f, 0.72f) * 1.1f, 0.80f, 0.10f);
        private static Material MatConjBlade => GetLit("Conj_Blade", new Color(0.78f, 0.84f, 0.88f), 0.72f, 0.74f);
        private static Material MatConjBladeEdge => GetEmissive("Conj_BladeEdge", new Color(0.42f, 0.94f, 0.60f), new Color(0.20f, 0.86f, 0.42f) * 1.2f, 0.60f, 0.10f);
        private static Material MatConjWax => GetLit("Conj_Wax", new Color(0.86f, 0.62f, 0.22f), 0.26f, 0.02f);
        private static Material MatConjWaxDark => GetLit("Conj_WaxDark", new Color(0.62f, 0.40f, 0.13f), 0.22f, 0.02f);
        private static Material MatConjHole => GetLit("Conj_Hole", new Color(0.08f, 0.05f, 0.03f), 0.05f, 0f);
        private static Material MatConjEmber => GetEmissive("Conj_Ember", new Color(1.00f, 0.40f, 0.10f), new Color(1.00f, 0.30f, 0.04f) * 1.6f, 0.40f, 0f);
        private static Material MatConjIron => GetLit("Conj_Iron", new Color(0.20f, 0.20f, 0.23f), 0.42f, 0.55f);
        private static Material MatPhantom => GetEmissive("Conj_Phantom", new Color(0.50f, 0.78f, 0.95f), new Color(0.16f, 0.42f, 0.62f) * 0.9f, 0.45f, 0f);

        private static float BuildConjuredObject(CreatureData data, Transform p)
        {
            if (data.Traits.Has(CreatureTrait.BladeBarrier)) return BuildBladeBarrier(p);
            return data.Initiative > 0 ? BuildHive(p) : BuildCrystal(p);
        }

        private static float BuildCrystal(Transform p)
        {
            AddPart(p, "Rock", GetFrustum6(), Vector3.zero, Vector3.zero, new Vector3(0.62f, 0.16f, 0.62f), MatConjStone);
            AddPart(p, "Core", GetOcta(), new Vector3(0f, 0.66f, 0f), Vector3.zero, new Vector3(0.42f, 1.10f, 0.42f), MatConjCrystal);
            for (int i = 0; i < 4; i++)
            {
                float angle = 45f + i * 90f;
                Vector3 side = Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0f, 0.20f);
                AddPart(p, "Shard" + i, GetOcta(), side + new Vector3(0f, 0.34f, 0f), new Vector3(24f, angle, 0f), new Vector3(0.17f, i % 2 == 0 ? 0.62f : 0.46f, 0.17f), MatConjCrystalDeep);
            }
            return 1.22f;
        }

        private static float BuildBladeBarrier(Transform p)
        {
            AddPart(p, "Base", GetBox(), new Vector3(0f, 0.07f, 0f), Vector3.zero, new Vector3(0.88f, 0.14f, 0.88f), MatConjStone);
            for (int i = 0; i < 9; i++)
            {
                int column = i % 3 - 1;
                int row = i / 3 - 1;
                bool isTall = (column + row) % 2 == 0;
                float height = isTall ? 0.98f : 0.74f;
                var place = new Vector3(column * 0.29f, 0.12f, row * 0.29f);
                var lean = new Vector3(row * 10f, column * row * 45f + 45f, -column * 10f);
                AddPart(p, "Blade" + i, GetCone6(), place, lean, new Vector3(0.17f, height, 0.05f), MatConjBlade);
                if (isTall) AddPart(p, "Rune" + i, GetOcta(), place + new Vector3(0f, 0.05f, 0f), lean, new Vector3(0.13f, 0.18f, 0.13f), MatConjBladeEdge);
            }
            return 1.18f;
        }

        private static float BuildHive(Transform p)
        {
            AddPart(p, "Stump", GetCyl8(), new Vector3(0f, 0.10f, 0f), Vector3.zero, new Vector3(0.52f, 0.20f, 0.52f), MatWood);
            float[] widths = { 0.66f, 0.80f, 0.74f, 0.56f, 0.32f };
            for (int i = 0; i < widths.Length; i++)
            {
                AddPart(p, "Comb" + i, GetLowSphere(), new Vector3(0f, 0.32f + i * 0.19f, 0f), new Vector3(0f, i * 20f, 0f),
                    new Vector3(widths[i], 0.28f, widths[i]), i % 2 == 0 ? MatConjWax : MatConjWaxDark);
            }
            AddPart(p, "Entrance", GetLowSphere(), new Vector3(0f, 0.44f, 0.36f), Vector3.zero, new Vector3(0.20f, 0.20f, 0.10f), MatConjHole);
            for (int i = 0; i < 4; i++)
            {
                Vector3 place = Quaternion.Euler(0f, 30f + i * 95f, 0f) * new Vector3(0f, 0.60f + i * 0.17f, 0.52f);
                AddPart(p, "Wasp" + i, GetLowSphere(), place, new Vector3(0f, 120f + i * 95f, 0f), new Vector3(0.07f, 0.07f, 0.14f), i % 2 == 0 ? MatGold : MatConjHole);
            }
            return 1.32f;
        }

        /// <summary>
        /// A mine half buried in the ground, about one unit wide.
        /// </summary>
        public static GameObject BuildMine(Transform parent)
        {
            var mine = new GameObject("FireTrap");
            mine.transform.SetParent(parent, false);
            Transform p = mine.transform;
            AddPart(p, "Plate", GetCyl8(), new Vector3(0f, 0.03f, 0f), Vector3.zero, new Vector3(0.66f, 0.06f, 0.66f), MatConjIron);
            AddPart(p, "Glow", GetLowSphere(), new Vector3(0f, 0.08f, 0f), Vector3.zero, new Vector3(0.36f, 0.18f, 0.36f), MatConjEmber);
            for (int i = 0; i < 4; i++)
            {
                float angle = i * 90f;
                AddPart(p, "Spike" + i, GetCone6(), Quaternion.Euler(0f, angle, 0f) * new Vector3(0f, 0.05f, 0.22f), new Vector3(35f, angle, 0f), new Vector3(0.09f, 0.20f, 0.09f), MatConjIron);
            }
            return mine;
        }

        /// <summary>
        /// Turns the model of a creature into the pale blue one of its phantom.
        /// </summary>
        public static void MakePhantom(Transform model)
        {
            foreach (Renderer part in model.GetComponentsInChildren<Renderer>(true))
            {
                var materials = new Material[part.sharedMaterials.Length];
                for (int i = 0; i < materials.Length; i++) materials[i] = MatPhantom;
                part.sharedMaterials = materials;
            }
        }
    }
}
