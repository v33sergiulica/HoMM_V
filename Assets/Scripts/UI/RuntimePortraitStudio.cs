using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.Rendering;
using TMPro;
using HommClone.Creatures;
using HommClone.World;

namespace HommClone.UI
{
    /// <summary>
    /// Offscreen URP 3D headshot portrait studio that renders and caches 256x256 Sprite
    /// portraits of each creature's or hero's actual 3D model (custom prefab or procedural
    /// Haven/Necropolis silhouette) whenever no manual custom Sprite icon/portrait is assigned.
    /// Isolated on Layer 30 at Y = -650f with zero idle rendering cost.
    /// </summary>
    public static class RuntimePortraitStudio
    {
        private const int PortraitSize = 256;
        private const int PortraitStudioLayer = 30;
        private const float PortraitFieldOfView = 26f;
        private static readonly Vector3 StudioOrigin = new Vector3(250f, -650f, 250f);

        private static readonly Dictionary<string, Sprite> _portraitCache = new Dictionary<string, Sprite>();
        private static readonly List<Material> _tempFixupMaterials = new List<Material>();
        private static readonly List<Light> _disabledSceneLights = new List<Light>();

        private static GameObject _studioRoot;
        private static Camera _studioCamera;
        private static RenderTexture _renderTexture;
        private static Light _keyLight;
        private static Light _fillLight;
        private static Light _rimLight;
        private static GameObject _backdropQuad;
        private static MeshRenderer _backdropRenderer;
        private static Material _backdropMaterial;
        private static Texture2D _backdropGradientTex;
        private static MaterialPropertyBlock _backdropPropBlock;
        private static bool _isRendering = false;

        /// <summary>
        /// Returns the creature's manual Icon if assigned; otherwise renders and caches a 256x256
        /// 3/4 headshot Sprite of the creature's actual 3D model (Prefab or procedural visual).
        /// </summary>
        public static Sprite GetOrRenderCreaturePortrait(CreatureData creature)
        {
            if (creature == null) return null;
            if (creature.Icon != null) return creature.Icon;
            if (!Application.isPlaying) return null;

            string assetName = (creature.name ?? "").Trim();
            if (string.Equals(assetName, "DefaultTroop", StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            int prefabId = creature.Prefab != null ? creature.Prefab.GetInstanceID() : 0;
            string cacheKey = $"C_{creature.GetInstanceID()}_{creature.FactionType}_T{creature.Tier}_R{creature.UpgradeRank}_{prefabId}";
            if (_portraitCache.TryGetValue(cacheKey, out Sprite cached) && cached != null)
            {
                return cached;
            }

            if (_isRendering) return null;

            GameObject tempSubject = BuildCreatureSubject(creature);
            if (tempSubject == null) return null;

            Sprite rendered = RenderSubjectToSprite(
                tempSubject,
                creature,
                creature.FactionType,
                isHero: false,
                spriteName: "Portrait_" + (string.IsNullOrEmpty(creature.CreatureName) ? assetName : creature.CreatureName));

            if (rendered != null)
            {
                _portraitCache[cacheKey] = rendered;
            }
            return rendered;
        }

        /// <summary>
        /// Returns the hero's manual heroPortrait if assigned; otherwise resolves the hero's
        /// 3D model via WorldHero.ResolveHeroModelPrefab, renders and caches a 256x256 3/4 headshot Sprite.
        /// </summary>
        public static Sprite GetOrRenderHeroPortrait(HeroData hero, GameObject explicitPrefabOverride = null)
        {
            if (hero != null && hero.heroPortrait != null) return hero.heroPortrait;
            if (!Application.isPlaying) return null;

            GameObject resolvedPrefab = WorldHero.ResolveHeroModelPrefab(hero, explicitPrefabOverride);
            if (resolvedPrefab == null) return null;

            Faction faction = hero != null ? hero.faction : Faction.Haven;
            string cacheKey = $"H_{resolvedPrefab.GetInstanceID()}_{faction}";
            if (_portraitCache.TryGetValue(cacheKey, out Sprite cached) && cached != null)
            {
                return cached;
            }

            if (_isRendering) return null;

            GameObject tempSubject = BuildPrefabSubject(resolvedPrefab, "PortraitHeroSubject");
            if (tempSubject == null) return null;

            string hName = (hero != null && !string.IsNullOrEmpty(hero.heroName)) ? hero.heroName : resolvedPrefab.name;
            Sprite rendered = RenderSubjectToSprite(
                tempSubject,
                null,
                faction,
                isHero: true,
                spriteName: "PortraitHero_" + hName);

            if (rendered != null)
            {
                _portraitCache[cacheKey] = rendered;
            }
            return rendered;
        }

        private static GameObject BuildCreatureSubject(CreatureData creature)
        {
            if (creature.Prefab != null)
            {
                return BuildPrefabSubject(creature.Prefab, "PortraitCreaturePrefabSubject");
            }

            GameObject procRoot = new GameObject("PortraitCreatureProcSubject");
            procRoot.transform.position = StudioOrigin;
            procRoot.transform.rotation = Quaternion.identity;
            procRoot.transform.localScale = Vector3.one;

            if (!ProceduralCreatureVisualBuilder.TryBuildVisual(creature, procRoot.transform, out _))
            {
                procRoot.SetActive(false);
                UnityEngine.Object.Destroy(procRoot);
                return null;
            }

            return procRoot;
        }

        private static GameObject BuildPrefabSubject(GameObject sourcePrefab, string subjectName)
        {
            if (sourcePrefab == null) return null;

            GameObject clone = UnityEngine.Object.Instantiate(sourcePrefab, StudioOrigin, Quaternion.identity);
            clone.name = subjectName;
            clone.transform.localScale = Vector3.one;

            SanitizeSubject(clone);
            FixSubjectMaterialsForUrp(clone);
            return clone;
        }

        private static void EnsureStudioRigCreated()
        {
            if (_renderTexture == null)
            {
                _renderTexture = new RenderTexture(
                    PortraitSize,
                    PortraitSize,
                    24,
                    RenderTextureFormat.ARGB32,
                    RenderTextureReadWrite.sRGB);
                _renderTexture.name = "RuntimePortraitStudio_RT";
                _renderTexture.wrapMode = TextureWrapMode.Clamp;
                _renderTexture.filterMode = FilterMode.Bilinear;
                _renderTexture.Create();
            }

            if (_studioRoot == null)
            {
                _studioRoot = new GameObject("RuntimePortraitStudio_Offscreen");
                _studioRoot.transform.position = StudioOrigin;
                _studioRoot.transform.rotation = Quaternion.identity;
                _studioRoot.layer = PortraitStudioLayer;
                UnityEngine.Object.DontDestroyOnLoad(_studioRoot);

                // Dedicated offscreen portrait camera (kept disabled except during synchronous Render())
                GameObject camObj = new GameObject("StudioCamera", typeof(Camera));
                camObj.layer = PortraitStudioLayer;
                camObj.transform.SetParent(_studioRoot.transform, false);

                _studioCamera = camObj.GetComponent<Camera>();
                _studioCamera.enabled = false;
                _studioCamera.cullingMask = 1 << PortraitStudioLayer;
                _studioCamera.clearFlags = CameraClearFlags.SolidColor;
                _studioCamera.backgroundColor = new Color(0.10f, 0.14f, 0.22f, 1f);
                _studioCamera.allowHDR = false;
                _studioCamera.allowMSAA = false;
                _studioCamera.fieldOfView = PortraitFieldOfView;
                _studioCamera.nearClipPlane = 0.05f;
                _studioCamera.farClipPlane = 20f;
                _studioCamera.targetTexture = _renderTexture;
                ConfigureUrpStudioCamera(_studioCamera);

                // 3-point local studio lighting (kept disabled except during synchronous Render())
                _keyLight = CreateStudioPointLight("StudioKeyLight", new Color(1.00f, 0.94f, 0.85f), 3.6f, 12f);
                _fillLight = CreateStudioPointLight("StudioFillLight", new Color(0.76f, 0.85f, 1.00f), 1.9f, 12f);
                _rimLight = CreateStudioPointLight("StudioRimLight", new Color(1.00f, 0.82f, 0.48f), 2.5f, 12f);

                CreateStudioBackdropQuad();
            }
        }

        private static Light CreateStudioPointLight(string lightName, Color color, float intensity, float range)
        {
            GameObject obj = new GameObject(lightName, typeof(Light));
            obj.layer = PortraitStudioLayer;
            obj.transform.SetParent(_studioRoot.transform, false);

            Light l = obj.GetComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = intensity;
            l.range = range;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << PortraitStudioLayer;
            l.enabled = false;
            return l;
        }

        private static void CreateStudioBackdropQuad()
        {
            if (_backdropGradientTex == null)
            {
                const int texSize = 64;
                _backdropGradientTex = new Texture2D(texSize, texSize, TextureFormat.RGBA32, false, false);
                _backdropGradientTex.name = "StudioRadialGlow_Tex";
                _backdropGradientTex.wrapMode = TextureWrapMode.Clamp;
                _backdropGradientTex.filterMode = FilterMode.Bilinear;

                Color[] pixels = new Color[texSize * texSize];
                for (int y = 0; y < texSize; y++)
                {
                    float ny = ((y + 0.5f) / texSize) * 2f - 1f;
                    for (int x = 0; x < texSize; x++)
                    {
                        float nx = ((x + 0.5f) / texSize) * 2f - 1f;
                        float dist = Mathf.Sqrt(nx * nx + ny * ny);
                        float glow = Mathf.Clamp01(1f - dist);
                        glow = glow * glow;
                        pixels[y * texSize + x] = new Color(1f, 1f, 1f, glow * 0.58f);
                    }
                }
                _backdropGradientTex.SetPixels(pixels);
                _backdropGradientTex.Apply(false, true);
            }

            if (_backdropMaterial == null)
            {
                _backdropMaterial = MaterialUtils.CreateURPTransparentUnlitMaterial(
                    "Mat_StudioBackdropGlow",
                    Color.white,
                    _backdropGradientTex,
                    renderQueue: 2990);
            }

            if (_backdropPropBlock == null)
            {
                _backdropPropBlock = new MaterialPropertyBlock();
            }

            _backdropQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            _backdropQuad.name = "StudioBackdropQuad";
            _backdropQuad.layer = PortraitStudioLayer;
            _backdropQuad.transform.SetParent(_studioRoot.transform, false);

            Collider col = _backdropQuad.GetComponent<Collider>();
            if (col != null) UnityEngine.Object.Destroy(col);

            _backdropRenderer = _backdropQuad.GetComponent<MeshRenderer>();
            if (_backdropRenderer != null)
            {
                _backdropRenderer.sharedMaterial = _backdropMaterial;
                _backdropRenderer.shadowCastingMode = ShadowCastingMode.Off;
                _backdropRenderer.receiveShadows = false;
            }
            _backdropQuad.SetActive(false);
        }

        private static void ConfigureUrpStudioCamera(Camera cam)
        {
            if (cam == null) return;
            Type urpDataType = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (urpDataType == null) return;

            Component urpData = cam.GetComponent(urpDataType) ?? cam.gameObject.AddComponent(urpDataType);
            if (urpData == null) return;

            SetBoolProperty(urpDataType, urpData, "renderPostProcessing", false);
            SetBoolProperty(urpDataType, urpData, "renderShadows", false);
        }

        private static void SetBoolProperty(Type type, Component target, string propName, bool value)
        {
            PropertyInfo prop = type.GetProperty(propName, BindingFlags.Public | BindingFlags.Instance);
            if (prop != null && prop.CanWrite && prop.PropertyType == typeof(bool))
            {
                prop.SetValue(target, value);
            }
        }

        private static Sprite RenderSubjectToSprite(
            GameObject tempSubject,
            CreatureData creature,
            Faction faction,
            bool isHero,
            string spriteName)
        {
            _isRendering = true;

            bool prevFog = RenderSettings.fog;
            AmbientMode prevAmbientMode = RenderSettings.ambientMode;
            Color prevAmbientLight = RenderSettings.ambientLight;
            RenderTexture prevActiveRT = RenderTexture.active;
            _disabledSceneLights.Clear();

            try
            {
                EnsureStudioRigCreated();
                if (_studioCamera == null || _renderTexture == null) return null;

                SetLayerRecursively(tempSubject, PortraitStudioLayer);
                PrepareSkinnedRenderers(tempSubject);

                if (!ComputeBustFraming(tempSubject, creature, isHero, out Vector3 focusPoint, out float bustSpan))
                {
                    return null;
                }

                // Heroic 3/4 front angle (+24 deg off +Z forward, +7 deg above eye level)
                Vector3 camOffsetDir = (Quaternion.Euler(-7f, 24f, 0f) * Vector3.forward).normalized;
                float halfFovRad = PortraitFieldOfView * 0.5f * Mathf.Deg2Rad;
                float camDist = Mathf.Clamp((bustSpan * 0.5f) / Mathf.Tan(halfFovRad), 0.65f, 6.5f);

                Vector3 camPos = focusPoint + camOffsetDir * camDist;
                _studioCamera.transform.position = camPos;
                _studioCamera.transform.LookAt(focusPoint, Vector3.up);
                _studioCamera.nearClipPlane = Mathf.Max(0.03f, camDist * 0.08f);
                _studioCamera.farClipPlane = Mathf.Max(12f, camDist * 4.5f + 4f);

                GetFactionStudioPalette(faction, out Color bgColor, out Color haloColor, out Color rimColor);
                _studioCamera.backgroundColor = bgColor;

                // Position subtle unlit radial halo backdrop cleanly behind subject
                if (_backdropQuad != null && _backdropRenderer != null)
                {
                    float backdropDist = camDist * 1.45f + 1.4f;
                    _backdropQuad.transform.position = focusPoint - camOffsetDir * backdropDist;
                    // Unity Quad front normal points along -transform.forward, so align +forward away from camera
                    _backdropQuad.transform.rotation = Quaternion.LookRotation(-camOffsetDir, Vector3.up);
                    float quadSpan = bustSpan * 4.2f;
                    _backdropQuad.transform.localScale = new Vector3(quadSpan, quadSpan, 1f);
                    _backdropPropBlock.Clear();
                    _backdropPropBlock.SetColor("_BaseColor", haloColor);
                    _backdropPropBlock.SetColor("_Color", haloColor);
                    _backdropRenderer.SetPropertyBlock(_backdropPropBlock);
                    _backdropQuad.SetActive(true);
                }

                // Position 3-point studio lights relative to camera basis with URP distance-compensated exposure
                Vector3 camRight = _studioCamera.transform.right;
                Vector3 camUp = _studioCamera.transform.up;
                float lightDist = Mathf.Clamp(camDist * 1.15f, 1.35f, 4.2f);
                float invSqScale = lightDist * lightDist;

                if (_keyLight != null)
                {
                    _keyLight.transform.position = focusPoint + (-camRight * 0.68f + camUp * 0.56f + camOffsetDir * 0.92f).normalized * lightDist;
                    _keyLight.intensity = invSqScale * 1.15f;
                    _keyLight.range = Mathf.Max(8f, lightDist * 4.5f);
                    _keyLight.enabled = true;
                }
                if (_fillLight != null)
                {
                    _fillLight.transform.position = focusPoint + (camRight * 0.80f + camUp * 0.20f + camOffsetDir * 0.72f).normalized * lightDist;
                    _fillLight.intensity = invSqScale * 0.58f;
                    _fillLight.range = Mathf.Max(8f, lightDist * 4.5f);
                    _fillLight.enabled = true;
                }
                if (_rimLight != null)
                {
                    _rimLight.color = rimColor;
                    _rimLight.transform.position = focusPoint + (camRight * 0.35f + camUp * 0.65f - camOffsetDir * 0.85f).normalized * lightDist;
                    _rimLight.intensity = invSqScale * 0.82f;
                    _rimLight.range = Mathf.Max(8f, lightDist * 4.5f);
                    _rimLight.enabled = true;
                }

                // Isolate from active scene directional lights, fog, and ambient overrides
                Light[] sceneLights = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None);
                for (int i = 0; i < sceneLights.Length; i++)
                {
                    Light sl = sceneLights[i];
                    if (sl == null || !sl.enabled) continue;
                    if (sl == _keyLight || sl == _fillLight || sl == _rimLight) continue;
                    if (sl.type == LightType.Directional)
                    {
                        sl.enabled = false;
                        _disabledSceneLights.Add(sl);
                    }
                }

                RenderSettings.fog = false;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.28f, 0.29f, 0.32f, 1f);

                _studioCamera.targetTexture = _renderTexture;
                _studioCamera.Render();

                RenderTexture.active = _renderTexture;
                Texture2D snapshot = new Texture2D(PortraitSize, PortraitSize, TextureFormat.RGBA32, false, false);
                snapshot.name = spriteName + "_Tex";
                snapshot.wrapMode = TextureWrapMode.Clamp;
                snapshot.filterMode = FilterMode.Bilinear;
                snapshot.ReadPixels(new Rect(0f, 0f, PortraitSize, PortraitSize), 0, 0, false);
                snapshot.Apply(false, true);

                Sprite sprite = Sprite.Create(
                    snapshot,
                    new Rect(0f, 0f, PortraitSize, PortraitSize),
                    new Vector2(0.5f, 0.5f),
                    100f,
                    0,
                    SpriteMeshType.FullRect);
                sprite.name = spriteName;
                return sprite;
            }
            catch (Exception ex)
            {
                Debug.LogWarning($"[RuntimePortraitStudio] Failed to render portrait '{spriteName}': {ex.Message}");
                return null;
            }
            finally
            {
                RenderTexture.active = prevActiveRT;
                RenderSettings.fog = prevFog;
                RenderSettings.ambientMode = prevAmbientMode;
                RenderSettings.ambientLight = prevAmbientLight;

                for (int i = 0; i < _disabledSceneLights.Count; i++)
                {
                    if (_disabledSceneLights[i] != null)
                    {
                        _disabledSceneLights[i].enabled = true;
                    }
                }
                _disabledSceneLights.Clear();

                if (_keyLight != null) _keyLight.enabled = false;
                if (_fillLight != null) _fillLight.enabled = false;
                if (_rimLight != null) _rimLight.enabled = false;
                if (_backdropQuad != null) _backdropQuad.SetActive(false);

                // Deactivate immediately before Destroy so batch renders in the same frame never photobomb
                if (tempSubject != null)
                {
                    tempSubject.SetActive(false);
                    UnityEngine.Object.Destroy(tempSubject);
                }

                for (int i = 0; i < _tempFixupMaterials.Count; i++)
                {
                    if (_tempFixupMaterials[i] != null)
                    {
                        UnityEngine.Object.Destroy(_tempFixupMaterials[i]);
                    }
                }
                _tempFixupMaterials.Clear();

                _isRendering = false;
            }
        }

        private static void GetFactionStudioPalette(Faction faction, out Color bgColor, out Color haloColor, out Color rimColor)
        {
            switch (faction)
            {
                case Faction.Haven:
                    bgColor = new Color(0.09f, 0.13f, 0.23f, 1f);
                    haloColor = new Color(0.76f, 0.62f, 0.30f, 1f);
                    rimColor = new Color(1.00f, 0.84f, 0.46f, 1f);
                    break;
                case Faction.Necropolis:
                    bgColor = new Color(0.06f, 0.12f, 0.11f, 1f);
                    haloColor = new Color(0.18f, 0.64f, 0.46f, 1f);
                    rimColor = new Color(0.42f, 0.96f, 0.72f, 1f);
                    break;
                case Faction.Inferno:
                    bgColor = new Color(0.18f, 0.06f, 0.05f, 1f);
                    haloColor = new Color(0.84f, 0.32f, 0.14f, 1f);
                    rimColor = new Color(1.00f, 0.56f, 0.24f, 1f);
                    break;
                case Faction.Sylvan:
                    bgColor = new Color(0.07f, 0.16f, 0.09f, 1f);
                    haloColor = new Color(0.42f, 0.72f, 0.30f, 1f);
                    rimColor = new Color(0.76f, 0.96f, 0.54f, 1f);
                    break;
                case Faction.Academy:
                    bgColor = new Color(0.13f, 0.09f, 0.22f, 1f);
                    haloColor = new Color(0.60f, 0.46f, 0.84f, 1f);
                    rimColor = new Color(0.82f, 0.72f, 1.00f, 1f);
                    break;
                case Faction.Dungeon:
                    bgColor = new Color(0.10f, 0.06f, 0.16f, 1f);
                    haloColor = new Color(0.52f, 0.24f, 0.66f, 1f);
                    rimColor = new Color(0.78f, 0.48f, 0.96f, 1f);
                    break;
                case Faction.Fortress:
                    bgColor = new Color(0.14f, 0.09f, 0.07f, 1f);
                    haloColor = new Color(0.84f, 0.44f, 0.16f, 1f);
                    rimColor = new Color(1.00f, 0.68f, 0.30f, 1f);
                    break;
                default:
                    bgColor = new Color(0.11f, 0.11f, 0.13f, 1f);
                    haloColor = new Color(0.58f, 0.52f, 0.42f, 1f);
                    rimColor = new Color(0.92f, 0.84f, 0.68f, 1f);
                    break;
            }
        }

        private static bool ComputeBustFraming(
            GameObject subjectRoot,
            CreatureData creature,
            bool isHero,
            out Vector3 focusPoint,
            out float bustSpan)
        {
            focusPoint = StudioOrigin;
            bustSpan = 1.0f;

            Renderer[] renderers = subjectRoot.GetComponentsInChildren<Renderer>(false);
            if (renderers == null || renderers.Length == 0) return false;

            if (!TryGetCombinedBounds(renderers, out Bounds totalBounds)) return false;

            bool isProceduralUnit = !isHero && creature != null && creature.Prefab == null;
            if (isProceduralUnit)
            {
                // 1. Bone / Spectral / Ghost Dragon (2x2): frame horned dragon skull, jaw, and upper neck
                if (TryGetBoundsByNames(renderers, out Bounds dragonHead, "DragonSkull", "DragonJaw", "DragonHornL", "DragonHornR", "EyeL", "EyeR", "Neck2"))
                {
                    focusPoint = dragonHead.center + new Vector3(0f, -0.04f, 0.02f);
                    bustSpan = Mathf.Clamp(Mathf.Max(dragonHead.size.y * 1.42f, dragonHead.size.x * 1.30f), 0.70f, 1.05f);
                    return true;
                }

                // 2. Mounted riders (Cavalier, Dark Raider, Bear Rider, etc.): frame armored rider + mount head bust
                if (TryGetBoundsByNames(renderers, out _, "RiderHelm") &&
                    TryGetBoundsByNames(renderers, out Bounds riderBust, "RiderHelm", "RiderPlume", "RiderTorso", "RiderPauldronL", "RiderPauldronR", "HorseHead", "HorseCrest", "MountHead", "MountFrill", "ChampHornL", "ChampHornR"))
                {
                    focusPoint = riderBust.center + new Vector3(0f, 0.02f, 0.04f);
                    bustSpan = Mathf.Clamp(Mathf.Max(riderBust.size.y * 1.18f, riderBust.size.x * 1.15f), 0.80f, 1.15f);
                    return true;
                }

                // 3. Griffin / Imperial Griffin / Battle Griffin (2x2): frame eagle head, beak, crest, and chest
                if (TryGetBoundsByNames(renderers, out Bounds griffinBeak, "Beak") &&
                    TryGetBoundsByNames(renderers, out Bounds griffinBust, "Head", "Beak", "EarL", "EarR", "CrownCrest", "HelmCrest", "Neck"))
                {
                    focusPoint = Vector3.Lerp(griffinBust.center, griffinBeak.center, 0.18f) + new Vector3(0f, -0.06f, -0.02f);
                    bustSpan = Mathf.Clamp(Mathf.Max(griffinBust.size.y * 1.38f, griffinBust.size.z * 1.25f), 0.62f, 0.92f);
                    return true;
                }

                // 3b. Steeds / Mounts (Hell Charger, Nightmare, Unicorn, etc.): frame mount head, horns, and mane crest
                if (TryGetBoundsByNames(renderers, out Bounds mountHeadOnly, "MountHead") &&
                    TryGetBoundsByNames(renderers, out Bounds mountBust, "MountHead", "EyeL", "EyeR", "EarL", "EarR", "SteedHornBaseL", "SteedHornBaseR", "SteedHornTipL", "SteedHornTipR", "UnicornHorn", "ManeCrest", "EmberMane"))
                {
                    focusPoint = Vector3.Lerp(mountBust.center, mountHeadOnly.center, 0.35f) + new Vector3(0f, -0.03f, 0.02f);
                    bustSpan = Mathf.Clamp(Mathf.Max(mountBust.size.y * 1.30f, Mathf.Max(mountBust.size.x, mountBust.size.z) * 1.15f), 0.64f, 1.05f);
                    return true;
                }

                // 4. Procedural humanoids / angels / liches / wights / vampires / ghosts / skeletons / zombies
                if (TryGetPrimaryHeadBounds(renderers, out Bounds headBounds))
                {
                    float maxLateralRadius = (creature.IsLarge) ? 0.62f : 0.44f;
                    float lowerCutoffY = headBounds.min.y - Mathf.Max(0.24f, headBounds.size.y * 1.05f);
                    Bounds upperBust = headBounds;

                    for (int i = 0; i < renderers.Length; i++)
                    {
                        Renderer r = renderers[i];
                        if (r == null || r is ParticleSystemRenderer) continue;
                        string n = r.gameObject.name;
                        if (n.IndexOf("Wing", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Lance", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Staff", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Sword", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Spear", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Scythe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Axe", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Whip", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Scimitar", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Lightning", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Tube", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Crossbow", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Dagger", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Hammer", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Harpoon", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("ScorpTail", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Venom", StringComparison.OrdinalIgnoreCase) >= 0 ||
                            n.IndexOf("Dais", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            continue;
                        }

                        Bounds rb = r.bounds;
                        if (rb.max.y < lowerCutoffY) continue;
                        float dx = Mathf.Abs(rb.center.x - headBounds.center.x);
                        float dz = Mathf.Abs(rb.center.z - headBounds.center.z);
                        if (dx > maxLateralRadius || dz > maxLateralRadius) continue;

                        upperBust.Encapsulate(rb);
                    }

                    focusPoint = new Vector3(
                        headBounds.center.x,
                        Mathf.Lerp(upperBust.center.y, headBounds.center.y, 0.45f) - headBounds.size.y * 0.12f,
                        headBounds.center.z);
                    float maxBustSpan = (creature.IsLarge) ? 1.18f : 0.98f;
                    bustSpan = Mathf.Clamp(Mathf.Max(upperBust.size.y * 1.14f, headBounds.size.y * 2.55f), 0.54f, maxBustSpan);
                    return true;
                }
            }

            // 5. Generic .glb / custom prefab framing (HeroSerge, PeasantMesh, or any custom model)
            float totalH = Mathf.Max(totalBounds.size.y, 0.25f);
            focusPoint = new Vector3(totalBounds.center.x, totalBounds.min.y + totalH * 0.77f, totalBounds.center.z);
            bustSpan = Mathf.Clamp(totalH * 0.50f, 0.42f, 2.50f);
            return true;
        }

        private static bool TryGetPrimaryHeadBounds(Renderer[] renderers, out Bounds headBounds)
        {
            headBounds = new Bounds();
            bool found = false;

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r is ParticleSystemRenderer) continue;
                string n = r.gameObject.name;
                if (string.Equals(n, "StaffSkull", StringComparison.OrdinalIgnoreCase)) continue;

                if (string.Equals(n, "Head", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(n, "MountHead", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(n, "Skull", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(n, "ShadowFace", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(n, "VoidFace", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(n, "GreatHelm", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(n, "KettleHelm", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(n, "Helm", StringComparison.OrdinalIgnoreCase))
                {
                    if (!found)
                    {
                        headBounds = r.bounds;
                        found = true;
                    }
                    else
                    {
                        headBounds.Encapsulate(r.bounds);
                    }
                }
            }

            return found;
        }

        private static bool TryGetBoundsByNames(Renderer[] renderers, out Bounds result, params string[] names)
        {
            result = new Bounds();
            bool found = false;

            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r is ParticleSystemRenderer) continue;
                string n = r.gameObject.name;

                for (int k = 0; k < names.Length; k++)
                {
                    if (string.Equals(n, names[k], StringComparison.OrdinalIgnoreCase))
                    {
                        if (!found)
                        {
                            result = r.bounds;
                            found = true;
                        }
                        else
                        {
                            result.Encapsulate(r.bounds);
                        }
                        break;
                    }
                }
            }

            return found;
        }

        private static bool TryGetCombinedBounds(Renderer[] renderers, out Bounds combined)
        {
            combined = new Bounds();
            bool hasBounds = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r is ParticleSystemRenderer) continue;
                if (!hasBounds)
                {
                    combined = r.bounds;
                    hasBounds = true;
                }
                else
                {
                    combined.Encapsulate(r.bounds);
                }
            }
            return hasBounds;
        }

        private static void PrepareSkinnedRenderers(GameObject root)
        {
            SkinnedMeshRenderer[] skinned = root.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            for (int i = 0; i < skinned.Length; i++)
            {
                if (skinned[i] != null)
                {
                    skinned[i].updateWhenOffscreen = true;
                }
            }
        }

        private static void SetLayerRecursively(GameObject root, int layer)
        {
            if (root == null) return;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null) all[i].gameObject.layer = layer;
            }
        }

        private static void SanitizeSubject(GameObject cloneRoot)
        {
            if (cloneRoot == null) return;

            Canvas[] canvases = cloneRoot.GetComponentsInChildren<Canvas>(true);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] == null) continue;
                canvases[i].enabled = false;
                if (canvases[i].gameObject != cloneRoot) canvases[i].gameObject.SetActive(false);
            }

            TMP_Text[] tmpTexts = cloneRoot.GetComponentsInChildren<TMP_Text>(true);
            for (int i = 0; i < tmpTexts.Length; i++)
            {
                if (tmpTexts[i] == null) continue;
                tmpTexts[i].enabled = false;
                if (tmpTexts[i].gameObject != cloneRoot) tmpTexts[i].gameObject.SetActive(false);
            }

            TextMesh[] legacyTexts = cloneRoot.GetComponentsInChildren<TextMesh>(true);
            for (int i = 0; i < legacyTexts.Length; i++)
            {
                if (legacyTexts[i] == null) continue;
                if (legacyTexts[i].gameObject != cloneRoot) legacyTexts[i].gameObject.SetActive(false);
            }

            MonoBehaviour[] scripts = cloneRoot.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < scripts.Length; i++)
            {
                if (scripts[i] != null) scripts[i].enabled = false;
            }

            Collider[] cols = cloneRoot.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] != null) cols[i].enabled = false;
            }

            AudioSource[] audios = cloneRoot.GetComponentsInChildren<AudioSource>(true);
            for (int i = 0; i < audios.Length; i++)
            {
                if (audios[i] != null) audios[i].enabled = false;
            }

            ParticleSystem[] particles = cloneRoot.GetComponentsInChildren<ParticleSystem>(true);
            for (int i = 0; i < particles.Length; i++)
            {
                if (particles[i] != null) particles[i].Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        private static void FixSubjectMaterialsForUrp(GameObject cloneRoot)
        {
            if (cloneRoot == null) return;

            Renderer[] renderers = cloneRoot.GetComponentsInChildren<Renderer>(false);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r is ParticleSystemRenderer) continue;

                Material[] mats = r.sharedMaterials;
                if (mats == null || mats.Length == 0) continue;

                bool modified = false;
                Material[] replaced = null;

                for (int j = 0; j < mats.Length; j++)
                {
                    Material src = mats[j];
                    bool needsFix = src == null || src.shader == null;
                    if (!needsFix)
                    {
                        string shaderName = src.shader.name ?? "";
                        if (shaderName == "Hidden/InternalErrorShader" ||
                            shaderName == "Standard" ||
                            shaderName.StartsWith("Legacy Shaders/", StringComparison.OrdinalIgnoreCase) ||
                            shaderName.StartsWith("Mobile/", StringComparison.OrdinalIgnoreCase) ||
                            (!shaderName.StartsWith("Universal Render Pipeline/", StringComparison.OrdinalIgnoreCase) &&
                             !shaderName.Contains("URP") &&
                             !shaderName.StartsWith("Shader Graphs/", StringComparison.OrdinalIgnoreCase)))
                        {
                            needsFix = true;
                        }
                    }

                    if (!needsFix) continue;

                    if (replaced == null)
                    {
                        replaced = new Material[mats.Length];
                        Array.Copy(mats, replaced, mats.Length);
                    }

                    Texture mainTex = null;
                    Color baseCol = new Color(0.76f, 0.72f, 0.64f, 1f);
                    if (src != null)
                    {
                        if (src.HasProperty("_BaseMap")) mainTex = src.GetTexture("_BaseMap");
                        else if (src.HasProperty("_MainTex")) mainTex = src.GetTexture("_MainTex");

                        if (src.HasProperty("_BaseColor")) baseCol = src.GetColor("_BaseColor");
                        else if (src.HasProperty("_Color")) baseCol = src.GetColor("_Color");
                    }

                    Material fixedMat = MaterialUtils.CreateURPLitMaterial("PortraitFixup_URP", baseCol, mainTex, 0.20f, 0.05f);
                    replaced[j] = fixedMat;
                    _tempFixupMaterials.Add(fixedMat);
                    modified = true;
                }

                if (modified && replaced != null)
                {
                    r.sharedMaterials = replaced;
                }
            }
        }
    }
}
