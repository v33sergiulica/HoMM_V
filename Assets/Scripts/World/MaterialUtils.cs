using System.Collections.Generic;
using UnityEngine;

namespace HommClone.World
{
    public static class MaterialUtils
    {
        private static readonly Dictionary<string, Material> _materialPalette = new Dictionary<string, Material>();
        private static readonly Dictionary<WorldTileType, Material> _terrainMaterials = new Dictionary<WorldTileType, Material>();
        private static Material _templateMaterial;
        private static Material _unexploredFogMaterial;

        public static Material GetUnexploredFogMaterial()
        {
            if (_unexploredFogMaterial != null) return _unexploredFogMaterial;

            Shader unlitShader = Shader.Find("Universal Render Pipeline/Unlit")
                              ?? Shader.Find("Unlit/Color")
                              ?? Shader.Find("Sprites/Default");

            _unexploredFogMaterial = unlitShader != null
                ? new Material(unlitShader)
                : new Material(GetTemplateMaterial());

            _unexploredFogMaterial.name = "Mat_FogOfWar_Unexplored";
            Color shroudColor = new Color(0.03f, 0.03f, 0.05f, 1f);

            if (_unexploredFogMaterial.HasProperty("_BaseMap")) _unexploredFogMaterial.SetTexture("_BaseMap", null);
            if (_unexploredFogMaterial.HasProperty("_MainTex")) _unexploredFogMaterial.SetTexture("_MainTex", null);
            if (_unexploredFogMaterial.HasProperty("_BaseColor")) _unexploredFogMaterial.SetColor("_BaseColor", shroudColor);
            if (_unexploredFogMaterial.HasProperty("_Color")) _unexploredFogMaterial.SetColor("_Color", shroudColor);
            _unexploredFogMaterial.color = shroudColor;

            return _unexploredFogMaterial;
        }

        private static Material GetTemplateMaterial()
        {
            if (_templateMaterial != null) return _templateMaterial;

            // Search for existing materials in project (Grass, DirtMaterial, etc.)
            var allMats = Resources.FindObjectsOfTypeAll<Material>();
            foreach (var m in allMats)
            {
                if (m != null && m.shader != null && !m.shader.name.Contains("Error") && !m.name.Contains("Palette"))
                {
                    if (m.name == "Grass" || m.name == "DirtMaterial" || m.name.Contains("Lit"))
                    {
                        _templateMaterial = m;
                        return _templateMaterial;
                    }
                }
            }

            // Fallback to finding from any active renderer
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
            {
                if (r != null && r.sharedMaterial != null && r.sharedMaterial.shader != null && !r.sharedMaterial.shader.name.Contains("Error") && !r.sharedMaterial.name.Contains("Palette"))
                {
                    _templateMaterial = r.sharedMaterial;
                    return _templateMaterial;
                }
            }

            return null;
        }

        public static Material GetTerrainMaterial(WorldTileType type)
        {
            if (_terrainMaterials.TryGetValue(type, out Material cached) && cached != null)
            {
                return cached;
            }

            Material baseMat = null;

            switch (type)
            {
                case WorldTileType.Grass:
                    baseMat = Resources.Load<Material>("Materials/Grass");
#if UNITY_EDITOR
                    if (baseMat == null) baseMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Grass.mat");
#endif
                    break;
                case WorldTileType.Dirt:
                    baseMat = Resources.Load<Material>("Materials/DirtMaterial");
#if UNITY_EDITOR
                    if (baseMat == null) baseMat = UnityEditor.AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/DirtMaterial.mat");
#endif
                    break;
                case WorldTileType.Road:
                    Material templateR = GetTemplateMaterial();
                    if (templateR != null)
                    {
                        baseMat = new Material(templateR);
                        baseMat.name = "Mat_Terrain_Road";
                        Texture2D roadTex = Resources.Load<Texture2D>("Textures/seamless_tileable_road_texture");
#if UNITY_EDITOR
                        if (roadTex == null) roadTex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/Textures/seamless_tileable_road_texture.jpg");
#endif
                        if (roadTex != null)
                        {
                            if (baseMat.HasProperty("_BaseMap")) baseMat.SetTexture("_BaseMap", roadTex);
                            if (baseMat.HasProperty("_MainTex")) baseMat.SetTexture("_MainTex", roadTex);
                        }
                        Color roadTone = new Color(0.92f, 0.88f, 0.82f, 1f);
                        if (baseMat.HasProperty("_BaseColor")) baseMat.SetColor("_BaseColor", roadTone);
                        if (baseMat.HasProperty("_Color")) baseMat.SetColor("_Color", roadTone);
                    }
                    break;
                case WorldTileType.Water:
                    Material templateW = GetTemplateMaterial();
                    if (templateW != null)
                    {
                        baseMat = new Material(templateW);
                        baseMat.name = "Mat_Terrain_Water";
                        Texture2D waterTex = Resources.Load<Texture2D>("Textures/seamless_tileable_water_texture");
#if UNITY_EDITOR
                        if (waterTex == null) waterTex = UnityEditor.AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/UI/Textures/seamless_tileable_water_texture.jpg");
#endif
                        if (waterTex != null)
                        {
                            if (baseMat.HasProperty("_BaseMap")) baseMat.SetTexture("_BaseMap", waterTex);
                            if (baseMat.HasProperty("_MainTex")) baseMat.SetTexture("_MainTex", waterTex);
                        }
                        Color waterTone = new Color(0.4f, 0.8f, 1f, 1f);
                        if (baseMat.HasProperty("_BaseColor")) baseMat.SetColor("_BaseColor", waterTone);
                        if (baseMat.HasProperty("_Color")) baseMat.SetColor("_Color", waterTone);
                    }
                    break;
                case WorldTileType.Mountain:
                    Material templateM = GetTemplateMaterial();
                    if (templateM != null)
                    {
                        baseMat = new Material(templateM);
                        baseMat.name = "Mat_Terrain_Mountain";
                        Texture2D dirtTex = Resources.Load<Texture2D>("Textures/seamless_tileable_dirt_texture-fullview");
                        if (dirtTex != null)
                        {
                            if (baseMat.HasProperty("_BaseMap")) baseMat.SetTexture("_BaseMap", dirtTex);
                            if (baseMat.HasProperty("_MainTex")) baseMat.SetTexture("_MainTex", dirtTex);
                        }
                        else
                        {
                            if (baseMat.HasProperty("_BaseMap")) baseMat.SetTexture("_BaseMap", null);
                            if (baseMat.HasProperty("_MainTex")) baseMat.SetTexture("_MainTex", null);
                        }
                        Color mountTone = new Color(0.26f, 0.25f, 0.28f, 1f);
                        if (baseMat.HasProperty("_BaseColor")) baseMat.SetColor("_BaseColor", mountTone);
                        if (baseMat.HasProperty("_Color")) baseMat.SetColor("_Color", mountTone);
                        if (baseMat.HasProperty("_Smoothness")) baseMat.SetFloat("_Smoothness", 0.1f);
                        if (baseMat.HasProperty("_Glossiness")) baseMat.SetFloat("_Glossiness", 0.1f);
                    }
                    break;
            }

            if (baseMat == null)
            {
                Color fallbackColor = (type == WorldTileType.Grass) ? new Color(0.28f, 0.58f, 0.22f) :
                                      (type == WorldTileType.Dirt) ? new Color(0.55f, 0.4f, 0.25f) :
                                      (type == WorldTileType.Road) ? new Color(0.7f, 0.65f, 0.48f) :
                                      (type == WorldTileType.Water) ? new Color(0.15f, 0.4f, 0.75f) : new Color(0.45f, 0.45f, 0.48f);
                baseMat = GetOrCreatePaletteMaterial(fallbackColor);
            }

            _terrainMaterials[type] = baseMat;
            return baseMat;
        }

        public static Material GetOrCreatePaletteMaterial(Color color)
        {
            string hexKey = ColorUtility.ToHtmlStringRGBA(color);
            if (_materialPalette.TryGetValue(hexKey, out Material cachedMat) && cachedMat != null)
            {
                return cachedMat;
            }

            Material template = GetTemplateMaterial();
            Material mat;

            if (template != null)
            {
                mat = new Material(template);
                mat.mainTexture = null;
            }
            else
            {
                Shader shader = Shader.Find("Universal Render Pipeline/Lit")
                             ?? Shader.Find("Standard")
                             ?? Shader.Find("Universal Render Pipeline/Unlit")
                             ?? Shader.Find("Sprites/Default");
                mat = new Material(shader);
            }

            mat.name = $"Mat_Palette_{hexKey}";

            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            mat.color = color;

            _materialPalette[hexKey] = mat;
            return mat;
        }

        public static void SetRendererColor(Renderer renderer, Color color)
        {
            if (renderer == null) return;

            Material paletteMat = GetOrCreatePaletteMaterial(color);
            renderer.sharedMaterial = paletteMat;

            MaterialPropertyBlock block = new MaterialPropertyBlock();
            renderer.GetPropertyBlock(block);
            block.SetColor("_BaseColor", color);
            block.SetColor("_Color", color);
            renderer.SetPropertyBlock(block);
        }
    }
}
