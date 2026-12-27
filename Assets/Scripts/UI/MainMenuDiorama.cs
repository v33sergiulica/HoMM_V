using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Playables;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEngine.Video;
using HommClone.Creatures;
using HommClone.World;

namespace HommClone.UI
{
    /// <summary>
    /// Phase 3: fully code-driven 3D Main Menu diorama (no scene edits required).
    /// - Loads Resources/MenuHero/MenuHero directly onto a crisp-edged world-map grass slab
    /// - Procedural Haven citadel with banner on the back-right and sparse trees/rocks along the back edge
    /// - Dark void backdrop, URP 3-point hero light rig, and floating golden embers
    /// - Controller-free PlayableGraph + AnimationMixerPlayable idle loop with periodic taunt cross-fades
    /// - Gentle drag-to-rotate only when the pointer is not over any UI element
    /// If the hero prefab is missing, logs a warning and leaves the existing video/sunset backdrop untouched.
    /// Every diorama-owned object, asset and the PlayableGraph are released in OnDestroy.
    /// </summary>
    [DisallowMultipleComponent]
    public class MainMenuDiorama : MonoBehaviour
    {
        private const string HeroPrefabPath = "MenuHero/MenuHero";
        private const string IdleClipPath = "MenuHero/Happy Idle";
        private const string AltClipPath = "MenuHero/Standing Taunt Battlecry";
        private const string ClipFolderPath = "MenuHero";
        private const string PreviewClipToken = "__preview__";

        // Framing
        private const float CameraFov = 30f;
        private const float HeroViewportX = 0.66f;     // Horizontal screen position of the hero (0 = left, 1 = right)
        private const float VerticalFill = 0.80f;      // Fraction of screen height used by pedestal + hero
        private const float CameraPitchDeg = 6f;       // Slight high angle looking down at the hero
        private const float HeroBaseYaw = -158.8f;     // Faces the camera, tuned rest yaw for drag-to-rotate
        private const float CanonicalHeroHeight = 1.8f;
        private const float HeadroomFactor = 1.10f;    // Extra space above the head for raised-arm taunts

        // Animation cycling
        private const float CrossFadeSeconds = 0.65f;
        private const float MinAltInterval = 8f;
        private const float MaxAltInterval = 12f;

        // Drag-to-rotate
        private const float DragDegreesPerPixel = 0.25f;
        private const float MaxDragYaw = 90f;
        private const float DragReturnDelay = 1.5f;
        private const float DragReturnSharpness = 2.0f;

        private static readonly Color BackdropColor = new Color(0.052f, 0.024f, 0.026f, 1f);

        private bool _initialized;
        private float _time;

        // Scene objects
        private GameObject _root;
        private GameObject _hero;
        private Animator _heroAnimator;
        private Light _keyLight;
        private Light _infernoMagmaLight;
        private Light _infernoSpireLight;
        private float _scale = 1f;
        private float _heroHeight = CanonicalHeroHeight;

        // Camera state (restored on teardown)
        private Camera _cam;
        private bool _createdCamera;
        private bool _camCaptured;
        private Vector3 _camOrigPos;
        private Quaternion _camOrigRot;
        private CameraClearFlags _camOrigClear;
        private Color _camOrigBg;
        private bool _camOrigOrtho;
        private float _camOrigFov;
        private float _camOrigNear;
        private float _camOrigFar;
        private float _lastAspect = -1f;
        private Vector3 _baseCamPos;
        private Quaternion _baseCamRot = Quaternion.identity;

        // RenderSettings state (restored on teardown)
        private bool _rsCaptured;
        private bool _origFog;
        private FogMode _origFogMode;
        private Color _origFogColor;
        private float _origFogStart;
        private float _origFogEnd;
        private AmbientMode _origAmbientMode;
        private Color _origAmbientLight;
        private Color _origAmbientSky;
        private Color _origAmbientEquator;
        private Color _origAmbientGround;
        private float _origAmbientIntensity;
        private Light _origSun;

        // Main Menu UI backdrop overrides
        private bool _uiOverridden;
        private Image _bgImage;
        private bool _bgOrigEnabled;
        private GameObject _videoHolder;
        private bool _videoHolderOrigActive;
        private VideoPlayer _videoPlayer;
        private bool _videoPlayerOrigEnabled;
        private GameObject _leftShadeObj;

        // Runtime-generated assets (materials, textures, sprites)
        private readonly List<Object> _runtimeAssets = new List<Object>();

        // PlayableGraph animation
        private PlayableGraph _graph;
        private AnimationMixerPlayable _mixer;
        private AnimationClipPlayable _idlePlayable;
        private AnimationClipPlayable _altPlayable;
        private bool _hasAlt;
        private bool _altActive;
        private float _altLength;
        private float _nextAltTimer;

        // Drag state
        private bool _dragging;
        private float _dragYaw;
        private float _timeSinceDrag;

        #region Lifecycle
        private void Start()
        {
            GameObject heroPrefab = Resources.Load<GameObject>(HeroPrefabPath);
            if (heroPrefab == null)
            {
                Debug.LogWarning("[MainMenuDiorama] Resources/" + HeroPrefabPath + " not found. Keeping the default video/sunset backdrop.");
                enabled = false;
                return;
            }

            try
            {
                CaptureRenderSettings();
                SetupCamera();
                CreateRoot();
                SpawnHero(heroPrefab);
                BuildGrassMapSlab();
                PlaceHeroOnGround();
                BuildBackgroundTown();
                BuildBackEdgeProps();
                BuildLightRig();
                ApplyAtmosphere();
                BuildEmbers();
                BuildVolcanicAshWisps();
                SetupAnimationGraph();
                ApplyUiBackdropOverrides();

                _initialized = true;
                UpdateCameraFraming(true);
                ApplyHeroRotation();
            }
            catch (System.Exception ex)
            {
                Debug.LogWarning("[MainMenuDiorama] Diorama setup failed, reverting to the default backdrop: " + ex.Message);
                TearDown(true);
                enabled = false;
            }
        }

        private void Update()
        {
            if (!_initialized) return;

            float dt = Time.unscaledDeltaTime;
            _time += dt;

            UpdateDrag(dt);
            ApplyHeroRotation();
            UpdateAnimationCycle(dt);
            UpdateInfernoAtmosphere();
        }

        private void UpdateInfernoAtmosphere()
        {
            // Smooth multi-harmonic hellfire pulse for the Inferno citadel's magma underglow lights
            float slowWave = Mathf.Sin(_time * 1.85f) * 0.5f + 0.5f;
            float flickerWave = Mathf.Sin(_time * 4.30f + 1.1f) * 0.5f + 0.5f;
            float pulse = slowWave * 0.72f + flickerWave * 0.28f;

            if (_infernoMagmaLight != null)
            {
                _infernoMagmaLight.intensity = Mathf.Lerp(4.2f, 6.4f, pulse);
            }
            if (_infernoSpireLight != null)
            {
                _infernoSpireLight.intensity = Mathf.Lerp(2.1f, 3.3f, 1f - slowWave * 0.5f + flickerWave * 0.35f);
            }
        }

        private void LateUpdate()
        {
            if (!_initialized || _cam == null) return;
            UpdateCameraFraming(false);
        }

        private void OnDestroy()
        {
            TearDown(false);
        }
        #endregion

        #region Camera
        private void SetupCamera()
        {
            _cam = FindSceneCamera();
            if (_cam == null)
            {
                GameObject camObj = new GameObject("MainMenuDioramaCamera");
                _cam = camObj.AddComponent<Camera>();
                _createdCamera = true;
                if (FindFirstObjectByType<AudioListener>() == null)
                {
                    camObj.AddComponent<AudioListener>();
                }
            }
            else
            {
                _camOrigPos = _cam.transform.position;
                _camOrigRot = _cam.transform.rotation;
                _camOrigClear = _cam.clearFlags;
                _camOrigBg = _cam.backgroundColor;
                _camOrigOrtho = _cam.orthographic;
                _camOrigFov = _cam.fieldOfView;
                _camOrigNear = _cam.nearClipPlane;
                _camOrigFar = _cam.farClipPlane;
                _camCaptured = true;
            }

            _cam.clearFlags = CameraClearFlags.SolidColor;
            _cam.backgroundColor = BackdropColor;
            _cam.orthographic = false;
            _cam.fieldOfView = CameraFov;
            _cam.nearClipPlane = 0.05f;
            _cam.farClipPlane = 120f;
        }

        /// <summary>
        /// The MainMenuScene camera is not tagged MainCamera, so Camera.main may be null.
        /// Falls back to the first screen-rendering camera that lives in this scene.
        /// </summary>
        private Camera FindSceneCamera()
        {
            Camera main = Camera.main;
            if (main != null && main.targetTexture == null) return main;

            Camera[] cams = FindObjectsByType<Camera>(FindObjectsSortMode.None);
            Camera fallback = null;
            for (int i = 0; i < cams.Length; i++)
            {
                Camera c = cams[i];
                if (c == null || c.targetTexture != null) continue;
                if (c.gameObject.scene == gameObject.scene) return c;
                if (fallback == null) fallback = c;
            }
            return fallback;
        }

        private void UpdateCameraFraming(bool force)
        {
            if (_cam == null || _root == null) return;

            float aspect = _cam.aspect > 0.01f ? _cam.aspect : 16f / 9f;
            if (force || Mathf.Abs(aspect - _lastAspect) > 0.001f)
            {
                _lastAspect = aspect;
                ComputeBaseCameraPose(aspect);
            }

            // Slow sinusoidal breathing / sway around the framed base pose
            float s = _scale;
            Vector3 localSway = new Vector3(
                Mathf.Sin(_time * 0.23f) * 0.05f * s,
                Mathf.Sin(_time * 0.31f + 1.3f) * 0.025f * s,
                Mathf.Sin(_time * 0.17f + 0.6f) * 0.06f * s);
            Quaternion rotSway = Quaternion.Euler(
                Mathf.Sin(_time * 0.19f) * 0.25f,
                Mathf.Sin(_time * 0.13f + 0.8f) * 0.35f,
                0f);

            _cam.transform.SetPositionAndRotation(_baseCamPos + _baseCamRot * localSway, _baseCamRot * rotSway);
        }

        private void ComputeBaseCameraPose(float aspect)
        {
            Vector3 origin = _root.transform.position;
            float bottomY = origin.y - 0.14f * _scale;
            float topY = origin.y + _heroHeight * HeadroomFactor;
            float tanHalf = Mathf.Tan(CameraFov * 0.5f * Mathf.Deg2Rad);

            float frameHalfHeight = (topY - bottomY) * 0.5f / VerticalFill;
            float viewDist = frameHalfHeight / tanHalf;

            Vector3 lookTarget = new Vector3(origin.x, (topY + bottomY) * 0.5f, origin.z);
            float pitch = CameraPitchDeg * Mathf.Deg2Rad;
            Vector3 dirToCam = new Vector3(0f, Mathf.Sin(pitch), -Mathf.Cos(pitch));
            Vector3 camPos = lookTarget + dirToCam * viewDist;
            Quaternion rot = Quaternion.LookRotation(lookTarget - camPos, Vector3.up);

            // Slide the camera sideways so the hero lands at HeroViewportX, away from the left-docked menu
            float lateral = (HeroViewportX - 0.5f) * 2f * viewDist * tanHalf * aspect;
            camPos -= (rot * Vector3.right) * lateral;

            _baseCamPos = camPos;
            _baseCamRot = rot;
        }
        #endregion

        #region Hero & Pedestal
        private void CreateRoot()
        {
            _root = new GameObject("MainMenuDiorama_Root");
            if (gameObject.scene.IsValid() && _root.scene != gameObject.scene)
            {
                SceneManager.MoveGameObjectToScene(_root, gameObject.scene);
            }
            _root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        }

        private void SpawnHero(GameObject heroPrefab)
        {
            _hero = Instantiate(heroPrefab, _root.transform);
            _hero.name = "MenuHero_Diorama";
            _hero.transform.localPosition = Vector3.zero;
            _hero.transform.localRotation = Quaternion.identity;

            Bounds b;
            if (TryGetRendererBounds(_hero, out b) && b.size.y > 0.0001f)
            {
                float h = b.size.y;
                if (h < 0.5f || h > 5f)
                {
                    // Normalize unusual import scales to a human-sized hero so framing stays sane
                    _hero.transform.localScale *= CanonicalHeroHeight / h;
                    TryGetRendererBounds(_hero, out b);
                    h = b.size.y;
                }
                _heroHeight = h;
            }
            else
            {
                _heroHeight = CanonicalHeroHeight;
            }

            _scale = Mathf.Clamp(_heroHeight / CanonicalHeroHeight, 0.5f, 2f);

            Renderer[] renderers = _hero.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                renderers[i].shadowCastingMode = ShadowCastingMode.On;
                renderers[i].receiveShadows = true;
            }

            _heroAnimator = _hero.GetComponentInChildren<Animator>(true);
            if (_heroAnimator == null)
            {
                _heroAnimator = _hero.AddComponent<Animator>();
                Avatar[] avatars = Resources.LoadAll<Avatar>(IdleClipPath);
                if (avatars != null && avatars.Length > 0) _heroAnimator.avatar = avatars[0];
            }
            _heroAnimator.applyRootMotion = false;
            _heroAnimator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
        }

        private static bool TryGetRendererBounds(GameObject go, out Bounds bounds)
        {
            bounds = new Bounds();
            bool found = false;
            Renderer[] renderers = go.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r is ParticleSystemRenderer) continue;
                if (!found)
                {
                    bounds = r.bounds;
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(r.bounds);
                }
            }
            return found;
        }

        private void BuildGrassMapSlab()
        {
            Transform parent = _root.transform;

            // Rectangular floating world-map slab: spans 16:9 and ultrawide with a crisp void drop-off at z = +5.8
            const float slabWidth = 22.0f;
            const float slabDepth = 10.0f;
            const float slabThickness = 0.28f;
            const float centerX = -0.5f;
            const float centerZ = 0.8f;

            float minX = centerX - slabWidth * 0.5f;
            float maxX = centerX + slabWidth * 0.5f;
            float minZ = centerZ - slabDepth * 0.5f;
            float maxZ = centerZ + slabDepth * 0.5f;

            // 1. Crisp top grass surface at y = 0 with proportional world-space grain density for 22x10 bounds
            Texture2D grassTex = CreateWorldMapGrassTexture(704, 320, 16.5f, 7.5f);
            Material grassMat = CreateLitMaterial(null, Color.white, 0.12f, 0f, grassTex, Vector2.one);
            if (grassMat != null) grassMat.name = "Diorama_WorldGrass_Runtime";

            Mesh grassMesh = new Mesh { name = "Diorama_GrassSlabTop_Mesh" };
            grassMesh.vertices = new Vector3[]
            {
                new Vector3(minX, 0f, minZ),
                new Vector3(minX, 0f, maxZ),
                new Vector3(maxX, 0f, maxZ),
                new Vector3(maxX, 0f, minZ)
            };
            grassMesh.normals = new Vector3[]
            {
                Vector3.up, Vector3.up, Vector3.up, Vector3.up
            };
            grassMesh.uv = new Vector2[]
            {
                new Vector2(0f, 0f),
                new Vector2(0f, 1f),
                new Vector2(1f, 1f),
                new Vector2(1f, 0f)
            };
            grassMesh.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
            grassMesh.RecalculateBounds();
            _runtimeAssets.Add(grassMesh);

            GameObject grassTopObj = new GameObject("Diorama_GrassSlab_Top");
            grassTopObj.transform.SetParent(parent, false);
            grassTopObj.AddComponent<MeshFilter>().sharedMesh = grassMesh;
            MeshRenderer grassMr = grassTopObj.AddComponent<MeshRenderer>();
            grassMr.sharedMaterial = grassMat;
            grassMr.shadowCastingMode = ShadowCastingMode.Off;
            grassMr.receiveShadows = true;

            // 2. Thin dark earth/stone underside board edge recessed slightly below y = 0 to prevent z-fighting
            Texture2D earthTex = CreateStoneNoiseTexture(128);
            GameObject slabBaseObj = GameObject.CreatePrimitive(PrimitiveType.Cube);
            slabBaseObj.name = "Diorama_GrassSlab_EarthBase";
            Collider col = slabBaseObj.GetComponent<Collider>();
            if (col != null) Destroy(col);

            slabBaseObj.transform.SetParent(parent, false);
            slabBaseObj.transform.localPosition = new Vector3(centerX, -slabThickness * 0.5f - 0.002f, centerZ);
            slabBaseObj.transform.localRotation = Quaternion.identity;
            slabBaseObj.transform.localScale = new Vector3(slabWidth, slabThickness, slabDepth);

            MeshRenderer baseMr = slabBaseObj.GetComponent<MeshRenderer>();
            Material earthMat = CreateLitMaterial(baseMr.sharedMaterial, new Color(0.14f, 0.12f, 0.10f, 1f), 0.08f, 0f, earthTex, new Vector2(11f, 1f));
            if (earthMat != null) earthMat.name = "Diorama_EarthBoardEdge_Runtime";
            baseMr.sharedMaterial = earthMat;
            baseMr.shadowCastingMode = ShadowCastingMode.Off;
            baseMr.receiveShadows = false;
        }

        private void PlaceHeroOnGround()
        {
            if (_hero == null) return;
            _hero.transform.localPosition = new Vector3(-0.5f, 0.02f, -1.0f);
            _hero.transform.localScale = new Vector3(0.75f, 0.75f, 0.75f);
        }

        private void BuildBackgroundTown()
        {
            GameObject townAnchor = new GameObject("Diorama_BackRightTown");
            townAnchor.transform.SetParent(_root.transform, false);
            townAnchor.transform.localPosition = new Vector3(2.5f, 0f, 3.0f);
            townAnchor.transform.localRotation = Quaternion.Euler(0f, -10f, 0f);
            townAnchor.transform.localScale = new Vector3(2.0f, 2.0f, 2.0f);

            // Spawn the Inferno citadel at normalized plinth scale; do NOT register shared WorldPropVisuals assets in _runtimeAssets
            GameObject flagBannerObj;
            WorldPropVisuals.BuildTownVisual(townAnchor.transform, Faction.Inferno, out flagBannerObj, groundLocalY: 0f);
            if (flagBannerObj != null)
            {
                Renderer flagRenderer = flagBannerObj.GetComponentInChildren<Renderer>();
                if (flagRenderer != null)
                {
                    WorldPropVisuals.ApplyOwnerFlagColor(flagRenderer, 2); // Menacing Inferno crimson war banner
                }
            }

            // Fiery molten gatehouse glow aligned with BuildInfernoCitadel's -Z gate opening
            Mesh winMesh = BuildFrontQuadMesh("Diorama_InfernoGateGlow_Mesh");
            _runtimeAssets.Add(winMesh);

            Material lavaGlowMat = CreateLitMaterial(null, new Color(1.0f, 0.26f, 0.06f, 1f), 0.15f, 0f, null, Vector2.one);
            if (lavaGlowMat != null)
            {
                lavaGlowMat.name = "Diorama_InfernoGateGlow_Runtime";
                Color hellfire = new Color(1.0f, 0.24f, 0.05f) * 2.8f;
                SetColorIfPresent(lavaGlowMat, "_EmissionColor", hellfire);
                lavaGlowMat.EnableKeyword("_EMISSION");
            }

            AddTownWindow(townAnchor.transform, "Inferno_GateHellfire", winMesh, lavaGlowMat, new Vector3(0.00f, 0.31f, -0.862f), new Vector3(0.24f, 0.36f, 1f));

            // Pulsing volcanic magma/forge underglow light casting dramatic crimson highlights up obsidian walls & demon horns
            GameObject magmaLightObj = new GameObject("Diorama_InfernoMagmaUnderglow");
            magmaLightObj.transform.SetParent(townAnchor.transform, false);
            magmaLightObj.transform.localPosition = new Vector3(-0.35f, 0.55f, -1.25f);
            _infernoMagmaLight = magmaLightObj.AddComponent<Light>();
            _infernoMagmaLight.type = LightType.Point;
            _infernoMagmaLight.color = new Color(1.0f, 0.22f, 0.06f);
            _infernoMagmaLight.intensity = 5.2f;
            _infernoMagmaLight.range = 8.5f;
            _infernoMagmaLight.shadows = LightShadows.None;
            _infernoMagmaLight.renderMode = LightRenderMode.ForcePixel;

            // Secondary high volcanic spire glow bathing the central horn crown in fiery scarlet-orange light
            GameObject spireLightObj = new GameObject("Diorama_InfernoSpireGlow");
            spireLightObj.transform.SetParent(townAnchor.transform, false);
            spireLightObj.transform.localPosition = new Vector3(0.0f, 1.55f, -0.55f);
            _infernoSpireLight = spireLightObj.AddComponent<Light>();
            _infernoSpireLight.type = LightType.Point;
            _infernoSpireLight.color = new Color(1.0f, 0.36f, 0.08f);
            _infernoSpireLight.intensity = 2.6f;
            _infernoSpireLight.range = 6.5f;
            _infernoSpireLight.shadows = LightShadows.None;
            _infernoSpireLight.renderMode = LightRenderMode.ForcePixel;
        }

        private static void AddTownWindow(Transform parent, string name, Mesh mesh, Material mat, Vector3 localPos, Vector3 localScale)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.identity;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
        }

        private void BuildBackEdgeProps()
        {
            GameObject propsRoot = new GameObject("Diorama_BackEdgeProps");
            propsRoot.transform.SetParent(_root.transform, false);

            // Materials matching WorldTerrainVisuals low-poly tree & mossy boulder palette
            Material barkMat = CreateLitMaterial(null, new Color(0.28f, 0.19f, 0.12f, 1f), 0.10f, 0f, null, Vector2.one);
            Material[] pineMats =
            {
                CreateLitMaterial(null, new Color(0.13f, 0.26f, 0.12f, 1f), 0.14f, 0f, null, Vector2.one),
                CreateLitMaterial(null, new Color(0.18f, 0.33f, 0.14f, 1f), 0.14f, 0f, null, Vector2.one),
                CreateLitMaterial(null, new Color(0.22f, 0.36f, 0.15f, 1f), 0.14f, 0f, null, Vector2.one)
            };
            Material[] oakMats =
            {
                CreateLitMaterial(null, new Color(0.22f, 0.38f, 0.14f, 1f), 0.16f, 0f, null, Vector2.one),
                CreateLitMaterial(null, new Color(0.30f, 0.43f, 0.16f, 1f), 0.16f, 0f, null, Vector2.one)
            };
            Material[] rockMats =
            {
                CreateLitMaterial(null, new Color(0.36f, 0.38f, 0.36f, 1f), 0.16f, 0f, null, Vector2.one),
                CreateLitMaterial(null, new Color(0.31f, 0.36f, 0.29f, 1f), 0.14f, 0f, null, Vector2.one)
            };

            // Meshes (all diorama-owned and tracked in _runtimeAssets)
            Mesh trunkMesh = BuildTaperedCylinderMesh("Diorama_PropTrunk_Mesh", 0.095f, 0.055f, 0.42f, 6);
            Mesh pineMesh = BuildLayeredPineCanopyMesh("Diorama_PropPine_Mesh");
            Mesh oakMesh = BuildBroadleafCanopyMesh("Diorama_PropOak_Mesh");
            Mesh boulderMeshA = BuildFacetedBoulderMesh("Diorama_PropBoulderA_Mesh", 101);
            Mesh boulderMeshB = BuildFacetedBoulderMesh("Diorama_PropBoulderB_Mesh", 277);
            _runtimeAssets.Add(trunkMesh);
            _runtimeAssets.Add(pineMesh);
            _runtimeAssets.Add(oakMesh);
            _runtimeAssets.Add(boulderMeshA);
            _runtimeAssets.Add(boulderMeshB);

            // 19 smaller distant trees (12 pines, 7 broadleaf oaks) staggered across the full back edge (z = 3.6..5.35)
            // Left behind parchment menu -> center horizon -> town flanks
            SpawnProceduralTree(propsRoot.transform, "Prop_Pine_01", trunkMesh, barkMat, pineMesh, pineMats[0], new Vector3(-5.60f, -0.01f, 4.95f),  18f, new Vector3(0.68f, 0.76f, 0.68f));
            SpawnProceduralTree(propsRoot.transform, "Prop_Oak_01",  trunkMesh, barkMat, oakMesh,  oakMats[0],  new Vector3(-5.05f, -0.01f, 4.20f),  94f, new Vector3(0.66f, 0.62f, 0.66f));
            SpawnProceduralTree(propsRoot.transform, "Prop_Pine_02", trunkMesh, barkMat, pineMesh, pineMats[1], new Vector3(-4.55f, -0.01f, 5.25f), 142f, new Vector3(0.74f, 0.80f, 0.74f));
            SpawnProceduralTree(propsRoot.transform, "Prop_Pine_03", trunkMesh, barkMat, pineMesh, pineMats[2], new Vector3(-4.05f, -0.01f, 3.85f), 265f, new Vector3(0.58f, 0.64f, 0.58f));
            SpawnProceduralTree(propsRoot.transform, "Prop_Oak_02",  trunkMesh, barkMat, oakMesh,  oakMats[1],  new Vector3(-3.60f, -0.01f, 4.85f),  47f, new Vector3(0.70f, 0.66f, 0.70f));
            SpawnProceduralTree(propsRoot.transform, "Prop_Pine_04", trunkMesh, barkMat, pineMesh, pineMats[0], new Vector3(-3.12f, -0.01f, 5.30f), 192f, new Vector3(0.72f, 0.79f, 0.72f));
            SpawnProceduralTree(propsRoot.transform, "Prop_Pine_05", trunkMesh, barkMat, pineMesh, pineMats[1], new Vector3(-2.68f, -0.01f, 4.05f),  73f, new Vector3(0.60f, 0.67f, 0.60f));
            SpawnProceduralTree(propsRoot.transform, "Prop_Oak_03",  trunkMesh, barkMat, oakMesh,  oakMats[0],  new Vector3(-2.22f, -0.01f, 4.95f), 312f, new Vector3(0.68f, 0.63f, 0.68f));
            SpawnProceduralTree(propsRoot.transform, "Prop_Pine_06", trunkMesh, barkMat, pineMesh, pineMats[2], new Vector3(-1.78f, -0.01f, 5.35f), 128f, new Vector3(0.73f, 0.80f, 0.73f));
            SpawnProceduralTree(propsRoot.transform, "Prop_Pine_07", trunkMesh, barkMat, pineMesh, pineMats[0], new Vector3(-1.38f, -0.01f, 3.85f), 215f, new Vector3(0.56f, 0.62f, 0.56f));
            SpawnProceduralTree(propsRoot.transform, "Prop_Oak_04",  trunkMesh, barkMat, oakMesh,  oakMats[1],  new Vector3(-0.95f, -0.01f, 4.75f),  59f, new Vector3(0.64f, 0.60f, 0.64f));
            SpawnProceduralTree(propsRoot.transform, "Prop_Pine_08", trunkMesh, barkMat, pineMesh, pineMats[1], new Vector3(-0.55f, -0.01f, 5.25f), 288f, new Vector3(0.70f, 0.76f, 0.70f));
            SpawnProceduralTree(propsRoot.transform, "Prop_Oak_05",  trunkMesh, barkMat, oakMesh,  oakMats[0],  new Vector3(-0.12f, -0.01f, 4.15f), 164f, new Vector3(0.59f, 0.56f, 0.59f));
            SpawnProceduralTree(propsRoot.transform, "Prop_Pine_09", trunkMesh, barkMat, pineMesh, pineMats[2], new Vector3( 0.25f, -0.01f, 5.10f),  36f, new Vector3(0.68f, 0.75f, 0.68f));
            SpawnProceduralTree(propsRoot.transform, "Prop_Pine_10", trunkMesh, barkMat, pineMesh, pineMats[0], new Vector3( 0.55f, -0.01f, 4.35f), 241f, new Vector3(0.58f, 0.64f, 0.58f));
            SpawnProceduralTree(propsRoot.transform, "Prop_Oak_06",  trunkMesh, barkMat, oakMesh,  oakMats[1],  new Vector3(-4.72f, -0.01f, 3.65f), 177f, new Vector3(0.56f, 0.55f, 0.56f));

            // Subtle trees tucked along the back-left and back-right flanks of Diorama_BackRightTown
            SpawnProceduralTree(propsRoot.transform, "Prop_Pine_11", trunkMesh, barkMat, pineMesh, pineMats[1], new Vector3( 0.68f, -0.01f, 5.30f),  89f, new Vector3(0.66f, 0.73f, 0.66f));
            SpawnProceduralTree(propsRoot.transform, "Prop_Pine_12", trunkMesh, barkMat, pineMesh, pineMats[0], new Vector3( 4.45f, -0.01f, 4.70f), 152f, new Vector3(0.70f, 0.78f, 0.70f));
            SpawnProceduralTree(propsRoot.transform, "Prop_Oak_07",  trunkMesh, barkMat, oakMesh,  oakMats[0],  new Vector3( 5.10f, -0.01f, 5.20f), 296f, new Vector3(0.65f, 0.62f, 0.65f));

            // 7 mossy faceted boulders scattered near the distant tree bases
            SpawnProceduralRock(propsRoot.transform, "Prop_Rock_01", boulderMeshA, rockMats[0], new Vector3(-4.85f, -0.01f, 3.95f),  35f, 0.62f);
            SpawnProceduralRock(propsRoot.transform, "Prop_Rock_02", boulderMeshB, rockMats[1], new Vector3(-3.75f, -0.01f, 3.65f), 124f, 0.54f);
            SpawnProceduralRock(propsRoot.transform, "Prop_Rock_03", boulderMeshA, rockMats[1], new Vector3(-2.45f, -0.01f, 3.72f), 210f, 0.66f);
            SpawnProceduralRock(propsRoot.transform, "Prop_Rock_04", boulderMeshB, rockMats[0], new Vector3(-1.55f, -0.01f, 4.35f),  68f, 0.52f);
            SpawnProceduralRock(propsRoot.transform, "Prop_Rock_05", boulderMeshA, rockMats[0], new Vector3(-0.35f, -0.01f, 3.62f), 185f, 0.48f);
            SpawnProceduralRock(propsRoot.transform, "Prop_Rock_06", boulderMeshB, rockMats[1], new Vector3( 0.45f, -0.01f, 3.88f), 295f, 0.56f);
            SpawnProceduralRock(propsRoot.transform, "Prop_Rock_07", boulderMeshA, rockMats[0], new Vector3( 4.58f, -0.01f, 4.05f),  52f, 0.64f);
        }

        private static void SpawnProceduralTree(Transform parent, string name, Mesh trunkMesh, Material barkMat, Mesh canopyMesh, Material canopyMat, Vector3 localPos, float yawDeg, Vector3 localScale)
        {
            GameObject root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.localPosition = localPos;
            root.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            root.transform.localScale = localScale;

            GameObject trunk = new GameObject("Trunk");
            trunk.transform.SetParent(root.transform, false);
            trunk.AddComponent<MeshFilter>().sharedMesh = trunkMesh;
            MeshRenderer trunkMr = trunk.AddComponent<MeshRenderer>();
            trunkMr.sharedMaterial = barkMat;
            trunkMr.shadowCastingMode = ShadowCastingMode.On;
            trunkMr.receiveShadows = true;

            GameObject canopy = new GameObject("Canopy");
            canopy.transform.SetParent(root.transform, false);
            canopy.AddComponent<MeshFilter>().sharedMesh = canopyMesh;
            MeshRenderer canopyMr = canopy.AddComponent<MeshRenderer>();
            canopyMr.sharedMaterial = canopyMat;
            canopyMr.shadowCastingMode = ShadowCastingMode.On;
            canopyMr.receiveShadows = true;
        }

        private static void SpawnProceduralRock(Transform parent, string name, Mesh boulderMesh, Material rockMat, Vector3 localPos, float yawDeg, float scale)
        {
            GameObject rock = new GameObject(name);
            rock.transform.SetParent(parent, false);
            rock.transform.localPosition = localPos;
            rock.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            rock.transform.localScale = new Vector3(scale, scale * 0.78f, scale * 0.92f);
            rock.AddComponent<MeshFilter>().sharedMesh = boulderMesh;
            MeshRenderer mr = rock.AddComponent<MeshRenderer>();
            mr.sharedMaterial = rockMat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
        }

        private void ApplyHeroRotation()
        {
            if (_hero == null) return;
            float turntable = Mathf.Sin(_time * 0.12f) * 4f;
            _hero.transform.localRotation = Quaternion.Euler(0f, HeroBaseYaw + turntable + _dragYaw, 0f);
        }
        #endregion

        #region Lighting & Atmosphere
        private void BuildLightRig()
        {
            float s = _scale;
            Vector3 origin = _root.transform.position;
            Vector3 heroCenter = origin + Vector3.up * (_heroHeight * 0.55f);

            // Key: warm golden-amber directional from camera-left, above (keeps hero crisp against volcanic scene)
            _keyLight = CreateLight("Diorama_KeyLight", LightType.Directional, new Color(1.0f, 0.76f, 0.48f), 1.55f,
                heroCenter + new Vector3(-1.2f, 1.6f, -1.1f) * s, heroCenter);
            _keyLight.shadows = LightShadows.Soft;
            _keyLight.shadowStrength = 0.82f;

            // Fill: subtle smoky slate directional from camera-right, low, no shadows
            Light fill = CreateLight("Diorama_FillLight", LightType.Directional, new Color(0.72f, 0.60f, 0.62f), 0.32f,
                heroCenter + new Vector3(1.3f, 0.3f, -1.0f) * s, heroCenter);
            fill.shadows = LightShadows.None;

            // Rim: fiery volcanic crimson-orange spot from the Inferno citadel direction to carve a dramatic edge highlight
            Vector3 rimAim = heroCenter + Vector3.up * (_heroHeight * 0.15f);
            Light rim = CreateLight("Diorama_RimLight", LightType.Spot, new Color(1.00f, 0.28f, 0.12f), 10.5f,
                origin + new Vector3(1.1f * s, _heroHeight * 1.25f, 1.9f * s), rimAim);
            rim.range = 9.5f * s;
            rim.spotAngle = 56f;
            rim.innerSpotAngle = 32f;
            rim.shadows = LightShadows.None;

            RenderSettings.sun = _keyLight;
        }

        private Light CreateLight(string name, LightType type, Color color, float intensity, Vector3 position, Vector3 aimAt)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(_root.transform, false);
            go.transform.position = position;
            Vector3 dir = aimAt - position;
            if (dir.sqrMagnitude > 0.0001f) go.transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);

            Light l = go.AddComponent<Light>();
            l.type = type;
            l.color = color;
            l.intensity = intensity;
            l.renderMode = LightRenderMode.ForcePixel;
            return l;
        }

        private void CaptureRenderSettings()
        {
            _origFog = RenderSettings.fog;
            _origFogMode = RenderSettings.fogMode;
            _origFogColor = RenderSettings.fogColor;
            _origFogStart = RenderSettings.fogStartDistance;
            _origFogEnd = RenderSettings.fogEndDistance;
            _origAmbientMode = RenderSettings.ambientMode;
            _origAmbientLight = RenderSettings.ambientLight;
            _origAmbientSky = RenderSettings.ambientSkyColor;
            _origAmbientEquator = RenderSettings.ambientEquatorColor;
            _origAmbientGround = RenderSettings.ambientGroundColor;
            _origAmbientIntensity = RenderSettings.ambientIntensity;
            _origSun = RenderSettings.sun;
            _rsCaptured = true;
        }

        private void ApplyAtmosphere()
        {
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.18f, 0.12f, 0.14f);
            RenderSettings.ambientEquatorColor = new Color(0.22f, 0.085f, 0.075f);
            RenderSettings.ambientGroundColor = new Color(0.06f, 0.030f, 0.028f);
            RenderSettings.ambientIntensity = 1f;

            // Keep fog off so the grass slab back edge, Inferno citadel, and volcanic silhouettes stay crisp
            RenderSettings.fog = false;
        }

        private void RestoreRenderSettings()
        {
            if (!_rsCaptured) return;
            _rsCaptured = false;

            // RenderSettings belong to the active scene; never write menu values into a newly loaded scene
            if (SceneManager.GetActiveScene() != gameObject.scene) return;

            RenderSettings.fog = _origFog;
            RenderSettings.fogMode = _origFogMode;
            RenderSettings.fogColor = _origFogColor;
            RenderSettings.fogStartDistance = _origFogStart;
            RenderSettings.fogEndDistance = _origFogEnd;
            RenderSettings.ambientMode = _origAmbientMode;
            RenderSettings.ambientLight = _origAmbientLight;
            RenderSettings.ambientSkyColor = _origAmbientSky;
            RenderSettings.ambientEquatorColor = _origAmbientEquator;
            RenderSettings.ambientGroundColor = _origAmbientGround;
            RenderSettings.ambientIntensity = _origAmbientIntensity;
            RenderSettings.sun = _origSun;
        }

        private void BuildEmbers()
        {
            Material mat = CreateParticleMaterial(CreateSoftDotTexture(32));
            if (mat == null)
            {
                Debug.LogWarning("[MainMenuDiorama] No URP-compatible particle shader found; skipping ember particles.");
                return;
            }

            float s = _scale;
            GameObject psObj = new GameObject("Diorama_Embers");
            psObj.SetActive(false); // Configure fully before playOnAwake can fire
            psObj.transform.SetParent(_root.transform, false);
            psObj.transform.localPosition = new Vector3(0.9f, _heroHeight * 0.45f, 1.1f * s);

            ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.duration = 9f;
            main.prewarm = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.5f, 8.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.08f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.018f * s, 0.064f * s);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.00f, 0.14f, 0.06f, 0.98f),  // Vivid scarlet-crimson ember core
                new Color(1.00f, 0.38f, 0.08f, 0.92f)); // Fiery red-orange spark
            main.maxParticles = 220;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.useUnscaledTime = true;
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 24f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(6.8f * s, _heroHeight * 1.6f, 5.2f * s);
            shape.randomDirectionAmount = 0.85f;

            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.06f * s, 0.04f * s);
            vel.y = new ParticleSystem.MinMaxCurve(0.10f * s, 0.28f * s);
            vel.z = new ParticleSystem.MinMaxCurve(-0.04f * s, 0.04f * s);

            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.18f * s;
            noise.frequency = 0.45f;
            noise.scrollSpeed = 0.22f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient fieryFade = new Gradient();
            fieryFade.SetKeys(
                new[]
                {
                    new GradientColorKey(new Color(1.00f, 0.42f, 0.12f), 0.0f),
                    new GradientColorKey(new Color(1.00f, 0.15f, 0.05f), 0.38f),
                    new GradientColorKey(new Color(0.76f, 0.06f, 0.04f), 0.78f),
                    new GradientColorKey(new Color(0.32f, 0.03f, 0.02f), 1.0f)
                },
                new[]
                {
                    new GradientAlphaKey(0f, 0f),
                    new GradientAlphaKey(1f, 0.14f),
                    new GradientAlphaKey(0.92f, 0.65f),
                    new GradientAlphaKey(0f, 1f)
                });
            col.color = new ParticleSystem.MinMaxGradient(fieryFade);

            ParticleSystemRenderer psr = psObj.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = mat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;

            psObj.SetActive(true);
        }

        private void BuildVolcanicAshWisps()
        {
            Material mat = CreateAlphaParticleMaterial(CreateSoftDotTexture(32));
            if (mat == null) return;

            float s = _scale;
            GameObject ashObj = new GameObject("Diorama_VolcanicAshWisps");
            ashObj.SetActive(false);
            ashObj.transform.SetParent(_root.transform, false);
            ashObj.transform.localPosition = new Vector3(2.45f, 1.35f, 3.0f);

            ParticleSystem ps = ashObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.duration = 12f;
            main.prewarm = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6.5f, 10.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.85f * s, 1.65f * s);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(0.12f, 0.05f, 0.05f, 0.34f),  // Dark volcanic ash smoke
                new Color(0.24f, 0.07f, 0.05f, 0.26f)); // Faint smoldering crimson heat-haze
            main.maxParticles = 44;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.useUnscaledTime = true;
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 5.5f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(3.1f * s, 0.9f * s, 2.6f * s);
            shape.randomDirectionAmount = 0.35f;

            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.08f * s, -0.01f * s);
            vel.y = new ParticleSystem.MinMaxCurve(0.16f * s, 0.32f * s);
            vel.z = new ParticleSystem.MinMaxCurve(-0.03f * s, 0.03f * s);

            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.14f * s;
            noise.frequency = 0.22f;
            noise.scrollSpeed = 0.10f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient smokeFade = new Gradient();
            smokeFade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.55f, 0.45f, 0.45f), 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.85f, 0.25f), new GradientAlphaKey(0.55f, 0.70f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(smokeFade);

            ParticleSystem.SizeOverLifetimeModule sizeMod = ps.sizeOverLifetime;
            sizeMod.enabled = true;
            sizeMod.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.65f, 1f, 1.55f));

            ParticleSystemRenderer psr = ashObj.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = mat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;

            ashObj.SetActive(true);
        }
        #endregion

        #region Animation (PlayableGraph)
        private void SetupAnimationGraph()
        {
            if (_heroAnimator == null)
            {
                Debug.LogWarning("[MainMenuDiorama] MenuHero has no Animator; hero will stay in its bind pose.");
                return;
            }

            AnimationClip idle = LoadFirstClip(IdleClipPath);
            AnimationClip alt = LoadFirstClip(AltClipPath);

            if (idle == null)
            {
                // Fallback: scan the folder and prefer a looping clip as the idle
                List<AnimationClip> all = LoadClipsFiltered(ClipFolderPath);
                for (int i = 0; i < all.Count && idle == null; i++)
                {
                    if (all[i].isLooping) idle = all[i];
                }
                if (idle == null && all.Count > 0) idle = all[0];
            }

            if (idle == null)
            {
                Debug.LogWarning("[MainMenuDiorama] No AnimationClips found under Resources/" + ClipFolderPath + "; hero will stay in its bind pose.");
                return;
            }

            _hasAlt = alt != null && alt != idle;

            _graph = PlayableGraph.Create("MainMenuDioramaGraph");
            _graph.SetTimeUpdateMode(DirectorUpdateMode.UnscaledGameTime);

            AnimationPlayableOutput output = AnimationPlayableOutput.Create(_graph, "MenuHeroAnimation", _heroAnimator);
            _mixer = AnimationMixerPlayable.Create(_graph, _hasAlt ? 2 : 1);
            output.SetSourcePlayable(_mixer);

            _idlePlayable = AnimationClipPlayable.Create(_graph, idle);
            _graph.Connect(_idlePlayable, 0, _mixer, 0);
            _mixer.SetInputWeight(0, 1f);

            if (_hasAlt)
            {
                _altPlayable = AnimationClipPlayable.Create(_graph, alt);
                _graph.Connect(_altPlayable, 0, _mixer, 1);
                _mixer.SetInputWeight(1, 0f);
                _altPlayable.Pause();
                _altLength = Mathf.Max(0.1f, alt.length);
            }

            _graph.Play();
            _nextAltTimer = Random.Range(MinAltInterval, MaxAltInterval);
        }

        private void UpdateAnimationCycle(float dt)
        {
            if (!_hasAlt || !_graph.IsValid()) return;

            if (!_altActive)
            {
                _nextAltTimer -= dt;
                if (_nextAltTimer <= 0f)
                {
                    _altPlayable.SetTime(0.0);
                    _altPlayable.Play();
                    _altActive = true;
                }
                return;
            }

            float t = (float)_altPlayable.GetTime();
            float fade = Mathf.Min(CrossFadeSeconds, _altLength * 0.5f);
            float w;
            bool finished = t >= _altLength;

            if (finished) w = 0f;
            else if (t < fade) w = Mathf.SmoothStep(0f, 1f, t / fade);
            else if (t > _altLength - fade) w = Mathf.SmoothStep(0f, 1f, (_altLength - t) / fade);
            else w = 1f;

            _mixer.SetInputWeight(0, 1f - w);
            _mixer.SetInputWeight(1, w);

            if (finished)
            {
                _altPlayable.Pause();
                _altActive = false;
                _nextAltTimer = Random.Range(MinAltInterval, MaxAltInterval);
            }
        }

        internal static AnimationClip LoadIdleClip() => LoadFirstClip(IdleClipPath);

        private static AnimationClip LoadFirstClip(string resourcePath)
        {
            List<AnimationClip> clips = LoadClipsFiltered(resourcePath);
            return clips.Count > 0 ? clips[0] : null;
        }

        private static List<AnimationClip> LoadClipsFiltered(string resourcePath)
        {
            List<AnimationClip> result = new List<AnimationClip>();
            AnimationClip[] clips = Resources.LoadAll<AnimationClip>(resourcePath);
            if (clips == null) return result;
            for (int i = 0; i < clips.Length; i++)
            {
                AnimationClip c = clips[i];
                if (c == null || c.name.Contains(PreviewClipToken)) continue;
                result.Add(c);
            }
            return result;
        }
        #endregion

        #region Drag-to-Rotate
        private void UpdateDrag(float dt)
        {
            Mouse mouse = Mouse.current;
            if (mouse == null)
            {
                _dragging = false;
            }
            else
            {
                if (mouse.leftButton.wasPressedThisFrame)
                {
                    // Only start a drag over empty 3D space so button clicks are never hijacked
                    _dragging = !IsPointerOverUi();
                }
                else if (!mouse.leftButton.isPressed)
                {
                    _dragging = false;
                }

                if (_dragging)
                {
                    float dx = mouse.delta.ReadValue().x;
                    _dragYaw = Mathf.Clamp(_dragYaw - dx * DragDegreesPerPixel, -MaxDragYaw, MaxDragYaw);
                    _timeSinceDrag = 0f;
                }
            }

            if (!_dragging)
            {
                _timeSinceDrag += dt;
                if (_timeSinceDrag > DragReturnDelay)
                {
                    _dragYaw = Mathf.Lerp(_dragYaw, 0f, 1f - Mathf.Exp(-DragReturnSharpness * dt));
                }
            }
        }

        private static bool IsPointerOverUi()
        {
            EventSystem es = EventSystem.current;
            return es != null && es.IsPointerOverGameObject();
        }
        #endregion

        #region Main Menu UI Backdrop
        private void ApplyUiBackdropOverrides()
        {
            Canvas rootCanvas = GetComponentInParent<Canvas>();
            Transform canvasTransform = rootCanvas != null ? rootCanvas.transform : transform;

            // 1. Hide the opaque full-screen sunset fallback so the 3D diorama shows through
            Transform bgTrans = canvasTransform.Find("Background");
            if (bgTrans != null)
            {
                _bgImage = bgTrans.GetComponent<Image>();
                if (_bgImage != null)
                {
                    _bgOrigEnabled = _bgImage.enabled;
                    _bgImage.enabled = false;
                }
            }

            // 2. Stop, disable and hide the video backdrop so it never decodes invisibly
            Transform videoTrans = canvasTransform.Find("MainMenuVideoHolder");
            if (videoTrans != null)
            {
                _videoHolder = videoTrans.gameObject;
                _videoHolderOrigActive = _videoHolder.activeSelf;
                _videoPlayer = _videoHolder.GetComponent<VideoPlayer>();
                if (_videoPlayer != null)
                {
                    _videoPlayerOrigEnabled = _videoPlayer.enabled;
                    _videoPlayer.Stop();
                    _videoPlayer.enabled = false;
                }
                _videoHolder.SetActive(false);
            }

            // 3. Keep the vignette but guarantee it never blocks pointer raycasts
            int insertIndex = bgTrans != null ? bgTrans.GetSiblingIndex() + 1 : 0;
            Transform vigTrans = canvasTransform.Find("VignetteOverlay");
            if (vigTrans != null)
            {
                Image vigImg = vigTrans.GetComponent<Image>();
                if (vigImg != null) vigImg.raycastTarget = false;
                insertIndex = vigTrans.GetSiblingIndex() + 1;
            }

            // 4. Soft left-side shade behind the title crest and parchment scroll for readability
            _leftShadeObj = new GameObject("DioramaLeftShade", typeof(RectTransform), typeof(Image));
            _leftShadeObj.transform.SetParent(canvasTransform, false);
            _leftShadeObj.transform.SetSiblingIndex(insertIndex);

            RectTransform rt = _leftShadeObj.GetComponent<RectTransform>();
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = new Vector2(0.55f, 1f);
            rt.pivot = new Vector2(0f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;

            Image shadeImg = _leftShadeObj.GetComponent<Image>();
            shadeImg.sprite = CreateHorizontalFadeSprite();
            shadeImg.type = Image.Type.Simple;
            shadeImg.color = new Color(0.022f, 0.011f, 0.012f, 0.85f);
            shadeImg.raycastTarget = false;

            _uiOverridden = true;
        }

        private void RestoreUiBackdrop()
        {
            if (!_uiOverridden) return;
            _uiOverridden = false;

            if (_bgImage != null) _bgImage.enabled = _bgOrigEnabled;
            if (_videoPlayer != null) _videoPlayer.enabled = _videoPlayerOrigEnabled;
            if (_videoHolder != null) _videoHolder.SetActive(_videoHolderOrigActive);
            if (_videoPlayer != null && _videoPlayer.enabled && _videoHolder != null && _videoHolder.activeInHierarchy && !string.IsNullOrEmpty(_videoPlayer.url))
            {
                // MainMenuUI's prepareCompleted handler starts playback once ready
                _videoPlayer.Prepare();
            }
        }
        #endregion

        #region Procedural Assets
        private Material CreateLitMaterial(Material template, Color color, float smoothness, float metallic, Texture tex, Vector2 tiling)
        {
            Shader lit = Shader.Find("Universal Render Pipeline/Lit");
            Material m = null;
            if (lit != null && lit.isSupported) m = new Material(lit);
            else if (template != null) m = new Material(template);
            if (m == null) return null;

            m.name = "Diorama_Stone_Runtime";
            SetColorIfPresent(m, "_BaseColor", color);
            SetColorIfPresent(m, "_Color", color);
            SetFloatIfPresent(m, "_Smoothness", smoothness);
            SetFloatIfPresent(m, "_Glossiness", smoothness);
            SetFloatIfPresent(m, "_Metallic", metallic);
            if (tex != null)
            {
                if (m.HasProperty("_BaseMap"))
                {
                    m.SetTexture("_BaseMap", tex);
                    m.SetTextureScale("_BaseMap", tiling);
                }
                if (m.HasProperty("_MainTex"))
                {
                    m.SetTexture("_MainTex", tex);
                    m.SetTextureScale("_MainTex", tiling);
                }
            }
            _runtimeAssets.Add(m);
            return m;
        }

        private Material CreateParticleMaterial(Texture2D dotTex)
        {
            string[] shaderNames =
            {
                "Universal Render Pipeline/Particles/Unlit",
                "Universal Render Pipeline/Particles/Simple Lit",
                "Sprites/Default"
            };

            for (int i = 0; i < shaderNames.Length; i++)
            {
                Shader sh = Shader.Find(shaderNames[i]);
                if (sh == null || !sh.isSupported) continue;

                Material m = new Material(sh);
                m.name = "Diorama_Embers_Runtime";
                bool isUrpParticle = shaderNames[i].StartsWith("Universal Render Pipeline");
                if (isUrpParticle)
                {
                    // Transparent + additive blending for glowing embers
                    SetFloatIfPresent(m, "_Surface", 1f);
                    SetFloatIfPresent(m, "_Blend", 2f);
                    SetFloatIfPresent(m, "_SrcBlend", (float)BlendMode.SrcAlpha);
                    SetFloatIfPresent(m, "_DstBlend", (float)BlendMode.One);
                    SetFloatIfPresent(m, "_SrcBlendAlpha", (float)BlendMode.One);
                    SetFloatIfPresent(m, "_DstBlendAlpha", (float)BlendMode.One);
                    SetFloatIfPresent(m, "_ZWrite", 0f);
                    m.SetOverrideTag("RenderType", "Transparent");
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    m.DisableKeyword("_ALPHAMODULATE_ON");
                    m.renderQueue = (int)RenderQueue.Transparent;
                    if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", dotTex);
                    SetColorIfPresent(m, "_BaseColor", Color.white);
                }
                else
                {
                    m.mainTexture = dotTex;
                }
                _runtimeAssets.Add(m);
                return m;
            }
            return null;
        }

        private Material CreateAlphaParticleMaterial(Texture2D dotTex)
        {
            string[] shaderNames =
            {
                "Universal Render Pipeline/Particles/Unlit",
                "Universal Render Pipeline/Particles/Simple Lit",
                "Sprites/Default"
            };

            for (int i = 0; i < shaderNames.Length; i++)
            {
                Shader sh = Shader.Find(shaderNames[i]);
                if (sh == null || !sh.isSupported) continue;

                Material m = new Material(sh);
                m.name = "Diorama_VolcanicAsh_Runtime";
                bool isUrpParticle = shaderNames[i].StartsWith("Universal Render Pipeline");
                if (isUrpParticle)
                {
                    // Soft alpha blending for dark volcanic ash & heat-haze wisps
                    SetFloatIfPresent(m, "_Surface", 1f);
                    SetFloatIfPresent(m, "_Blend", 0f);
                    SetFloatIfPresent(m, "_SrcBlend", (float)BlendMode.SrcAlpha);
                    SetFloatIfPresent(m, "_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
                    SetFloatIfPresent(m, "_SrcBlendAlpha", (float)BlendMode.One);
                    SetFloatIfPresent(m, "_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
                    SetFloatIfPresent(m, "_ZWrite", 0f);
                    m.SetOverrideTag("RenderType", "Transparent");
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.DisableKeyword("_ALPHAPREMULTIPLY_ON");
                    m.DisableKeyword("_ALPHAMODULATE_ON");
                    m.renderQueue = (int)RenderQueue.Transparent - 1;
                    if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", dotTex);
                    SetColorIfPresent(m, "_BaseColor", Color.white);
                }
                else
                {
                    m.mainTexture = dotTex;
                }
                _runtimeAssets.Add(m);
                return m;
            }
            return null;
        }

        private Texture2D CreateWorldMapGrassTexture(int width, int height, float tilesX, float tilesZ)
        {
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, true)
            {
                name = "Diorama_WorldGrassTex_Runtime",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp,
                anisoLevel = 8
            };

            Color32[] pixels = new Color32[width * height];

            // Exact earthy linear-friendly grass anchors from WorldTerrainVisuals
            const float gDeepR = 0.16f, gDeepG = 0.27f, gDeepB = 0.11f;
            const float gOliveR = 0.27f, gOliveG = 0.39f, gOliveB = 0.15f;
            const float gSunR = 0.40f, gSunG = 0.46f, gSunB = 0.19f;

            const float s1 = 23.7f, s2 = 51.3f, s3 = 83.1f, s4 = 29.9f;

            for (int py = 0; py < height; py++)
            {
                float gy = ((py + 0.5f) / height) * tilesZ;
                int rowOffset = py * width;

                for (int px = 0; px < width; px++)
                {
                    float gx = ((px + 0.5f) / width) * tilesX;

                    float nLow = Mathf.PerlinNoise(gx * 0.28f + s1, gy * 0.28f + s2);
                    float nMid = Mathf.PerlinNoise(gx * 0.85f + s3, gy * 0.85f + s4);
                    float nFine = Mathf.PerlinNoise(gx * 3.1f + s2, gy * 3.1f + s1);

                    int hash = (px * 374761393) ^ (py * 668265263) ^ 4219;
                    hash = (hash ^ (hash >> 13)) * 1274126177;
                    float microGrain = (((hash ^ (hash >> 16)) & 255) * (1f / 255f) - 0.5f) * 0.075f;

                    float blend1 = Mathf.Clamp01(nLow * 0.72f + nMid * 0.28f);
                    float sunT = Mathf.Clamp01((nLow * 0.65f + nMid * 0.35f - 0.56f) / 0.30f);
                    float sunMask = sunT * sunT * (3f - 2f * sunT);

                    float r = Mathf.Lerp(gDeepR, gOliveR, blend1);
                    float g = Mathf.Lerp(gDeepG, gOliveG, blend1);
                    float b = Mathf.Lerp(gDeepB, gOliveB, blend1);

                    r = Mathf.Clamp01(Mathf.Lerp(r, gSunR, sunMask * 0.65f) + (nFine - 0.5f) * 0.06f + microGrain);
                    g = Mathf.Clamp01(Mathf.Lerp(g, gSunG, sunMask * 0.65f) + (nFine - 0.5f) * 0.07f + microGrain * 0.95f);
                    b = Mathf.Clamp01(Mathf.Lerp(b, gSunB, sunMask * 0.65f) + (nFine - 0.5f) * 0.04f + microGrain * 0.85f);

                    pixels[rowOffset + px] = new Color32((byte)(r * 255f), (byte)(g * 255f), (byte)(b * 255f), 255);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(true, true);
            _runtimeAssets.Add(tex);
            return tex;
        }

        private static Mesh BuildFrontQuadMesh(string meshName)
        {
            Mesh mesh = new Mesh { name = meshName };
            mesh.vertices = new Vector3[]
            {
                new Vector3(-0.5f, -0.5f, 0f),
                new Vector3(-0.5f,  0.5f, 0f),
                new Vector3( 0.5f,  0.5f, 0f),
                new Vector3( 0.5f, -0.5f, 0f)
            };
            mesh.normals = new Vector3[]
            {
                Vector3.back, Vector3.back, Vector3.back, Vector3.back
            };
            mesh.uv = new Vector2[]
            {
                new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(1f, 0f)
            };
            mesh.triangles = new int[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildTaperedCylinderMesh(string meshName, float bottomRadius, float topRadius, float height, int sides)
        {
            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();
            float step = Mathf.PI * 2f / sides;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * step;
                float a1 = (i + 1) * step;
                Vector3 b0 = new Vector3(Mathf.Cos(a0) * bottomRadius, 0f, Mathf.Sin(a0) * bottomRadius);
                Vector3 b1 = new Vector3(Mathf.Cos(a1) * bottomRadius, 0f, Mathf.Sin(a1) * bottomRadius);
                Vector3 t0 = new Vector3(Mathf.Cos(a0) * topRadius, height, Mathf.Sin(a0) * topRadius);
                Vector3 t1 = new Vector3(Mathf.Cos(a1) * topRadius, height, Mathf.Sin(a1) * topRadius);
                AddFlatTri(verts, tris, b0, t0, t1);
                AddFlatTri(verts, tris, b0, t1, b1);
            }
            return FinalizeFlatMesh(meshName, verts, tris);
        }

        private static Mesh BuildLayeredPineCanopyMesh(string meshName)
        {
            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();
            AppendConeTier(verts, tris, 0.28f, 0.82f, 0.42f, 7, 0.0f);
            AppendConeTier(verts, tris, 0.56f, 1.06f, 0.33f, 7, 0.35f);
            AppendConeTier(verts, tris, 0.82f, 1.26f, 0.22f, 6, 0.72f);
            return FinalizeFlatMesh(meshName, verts, tris);
        }

        private static void AppendConeTier(List<Vector3> verts, List<int> tris, float baseY, float tipY, float radius, int sides, float angleOffset)
        {
            Vector3 tip = new Vector3(0f, tipY, 0f);
            Vector3 baseCenter = new Vector3(0f, baseY, 0f);
            float step = Mathf.PI * 2f / sides;
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * step + angleOffset;
                float a1 = (i + 1) * step + angleOffset;
                Vector3 v0 = new Vector3(Mathf.Cos(a0) * radius, baseY, Mathf.Sin(a0) * radius);
                Vector3 v1 = new Vector3(Mathf.Cos(a1) * radius, baseY, Mathf.Sin(a1) * radius);
                AddFlatTri(verts, tris, v0, tip, v1);
                AddFlatTri(verts, tris, baseCenter, v0, v1);
            }
        }

        private static Mesh BuildBroadleafCanopyMesh(string meshName)
        {
            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();
            AppendFacetedBlob(verts, tris, new Vector3(0f, 0.74f, 0f), new Vector3(0.42f, 0.34f, 0.42f), 11);
            AppendFacetedBlob(verts, tris, new Vector3(0.19f, 0.62f, 0.12f), new Vector3(0.28f, 0.24f, 0.28f), 29);
            AppendFacetedBlob(verts, tris, new Vector3(-0.18f, 0.64f, -0.10f), new Vector3(0.29f, 0.25f, 0.27f), 53);
            return FinalizeFlatMesh(meshName, verts, tris);
        }

        private static Mesh BuildFacetedBoulderMesh(string meshName, int seed)
        {
            List<Vector3> verts = new List<Vector3>();
            List<int> tris = new List<int>();
            AppendFacetedBlob(verts, tris, new Vector3(0f, 0.20f, 0f), new Vector3(0.36f, 0.26f, 0.32f), seed, 0.0f);
            AppendFacetedBlob(verts, tris, new Vector3(0.24f, 0.10f, 0.14f), new Vector3(0.16f, 0.13f, 0.15f), seed + 17, 0.0f);
            return FinalizeFlatMesh(meshName, verts, tris);
        }

        private static void AppendFacetedBlob(List<Vector3> verts, List<int> tris, Vector3 center, Vector3 scale, int seed, float? flattenBottomY = null)
        {
            float t = (1f + Mathf.Sqrt(5f)) * 0.5f;
            Vector3[] raw = new Vector3[]
            {
                new Vector3(-1,  t,  0), new Vector3( 1,  t,  0), new Vector3(-1, -t,  0), new Vector3( 1, -t,  0),
                new Vector3( 0, -1,  t), new Vector3( 0,  1,  t), new Vector3( 0, -1, -t), new Vector3( 0,  1, -t),
                new Vector3( t,  0, -1), new Vector3( t,  0,  1), new Vector3(-t,  0, -1), new Vector3(-t,  0,  1)
            };

            System.Random rng = new System.Random(seed);
            Vector3[] displaced = new Vector3[raw.Length];
            for (int i = 0; i < raw.Length; i++)
            {
                Vector3 n = raw[i].normalized;
                float jitter = 0.84f + (float)rng.NextDouble() * 0.32f;
                Vector3 p = center + Vector3.Scale(n * jitter, scale);
                if (flattenBottomY.HasValue && p.y < flattenBottomY.Value) p.y = flattenBottomY.Value;
                displaced[i] = p;
            }

            int[] faces = new int[]
            {
                0,11,5,  0,5,1,   0,1,7,   0,7,10,  0,10,11,
                1,5,9,   5,11,4,  11,10,2, 10,7,6,  7,1,8,
                3,9,4,   3,4,2,   3,2,6,   3,6,8,   3,8,9,
                4,9,5,   2,4,11,  6,2,10,  8,6,7,   9,8,1
            };

            for (int i = 0; i < faces.Length; i += 3)
            {
                Vector3 a = displaced[faces[i]];
                Vector3 b = displaced[faces[i + 1]];
                Vector3 c = displaced[faces[i + 2]];
                Vector3 faceCenter = (a + b + c) * (1f / 3f) - center;
                if (Vector3.Dot(Vector3.Cross(b - a, c - a), faceCenter) < 0f)
                {
                    AddFlatTri(verts, tris, a, c, b);
                }
                else
                {
                    AddFlatTri(verts, tris, a, b, c);
                }
            }
        }

        private static void AddFlatTri(List<Vector3> verts, List<int> tris, Vector3 a, Vector3 b, Vector3 c)
        {
            int idx = verts.Count;
            verts.Add(a);
            verts.Add(b);
            verts.Add(c);
            tris.Add(idx);
            tris.Add(idx + 1);
            tris.Add(idx + 2);
        }

        private static Mesh FinalizeFlatMesh(string meshName, List<Vector3> verts, List<int> tris)
        {
            Mesh mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private Texture2D CreateStoneNoiseTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
            tex.name = "Diorama_StoneNoise_Runtime";
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.filterMode = FilterMode.Bilinear;

            Color32[] px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float n = TileableNoise(x, y, size, 0.06f) * 0.6f
                            + TileableNoise(x, y, size, 0.17f) * 0.3f
                            + TileableNoise(x, y, size, 0.41f) * 0.1f;
                    float v = Mathf.Clamp01(0.70f + 0.30f * n);
                    byte b = (byte)(v * 255f);
                    px[y * size + x] = new Color32(b, b, b, 255);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(true, true);
            _runtimeAssets.Add(tex);
            return tex;
        }

        private static float TileableNoise(int x, int y, int size, float freq)
        {
            const float offset = 137.31f;
            float u = (float)x / size;
            float v = (float)y / size;
            float a = Mathf.PerlinNoise(offset + x * freq, offset + y * freq);
            float b = Mathf.PerlinNoise(offset + (x + size) * freq, offset + y * freq);
            float c = Mathf.PerlinNoise(offset + x * freq, offset + (y + size) * freq);
            float d = Mathf.PerlinNoise(offset + (x + size) * freq, offset + (y + size) * freq);
            // Blend toward the wrapped samples so the texture repeats without visible seams
            return Mathf.Lerp(Mathf.Lerp(b, a, u), Mathf.Lerp(d, c, u), 1f - v);
        }

        private Texture2D CreateSoftDotTexture(int size)
        {
            Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "Diorama_EmberDot_Runtime";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color32[] px = new Color32[size * size];
            float half = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x - half) / half;
                    float dy = (y - half) / half;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    a = a * a * (3f - 2f * a);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _runtimeAssets.Add(tex);
            return tex;
        }

        private Sprite CreateHorizontalFadeSprite()
        {
            const int width = 256;
            const int height = 4;
            Texture2D tex = new Texture2D(width, height, TextureFormat.RGBA32, false);
            tex.name = "Diorama_LeftShade_Runtime";
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color32[] px = new Color32[width * height];
            for (int x = 0; x < width; x++)
            {
                float u = (float)x / (width - 1);
                float a = 1f - Mathf.SmoothStep(0f, 1f, u);
                a = Mathf.Pow(a, 1.4f);
                byte ab = (byte)(a * 255f);
                for (int y = 0; y < height; y++)
                {
                    px[y * width + x] = new Color32(255, 255, 255, ab);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            _runtimeAssets.Add(tex);

            Sprite sprite = Sprite.Create(tex, new Rect(0f, 0f, width, height), new Vector2(0.5f, 0.5f), 100f);
            sprite.name = "Diorama_LeftShade_Sprite";
            _runtimeAssets.Add(sprite);
            return sprite;
        }

        private static void SetColorIfPresent(Material m, string prop, Color c)
        {
            if (m != null && m.HasProperty(prop)) m.SetColor(prop, c);
        }

        private static void SetFloatIfPresent(Material m, string prop, float v)
        {
            if (m != null && m.HasProperty(prop)) m.SetFloat(prop, v);
        }
        #endregion

        #region Teardown
        /// <summary>
        /// Releases the PlayableGraph, all spawned objects and runtime assets.
        /// restoreUi is only true on a failed setup; during normal scene unload the menu UI is being destroyed anyway.
        /// </summary>
        private void TearDown(bool restoreUi)
        {
            _initialized = false;

            if (_graph.IsValid())
            {
                _graph.Destroy();
            }
            _hasAlt = false;
            _altActive = false;

            if (_root != null)
            {
                Destroy(_root);
                _root = null;
            }
            _hero = null;
            _heroAnimator = null;
            _keyLight = null;
            _infernoMagmaLight = null;
            _infernoSpireLight = null;

            if (_leftShadeObj != null)
            {
                Destroy(_leftShadeObj);
                _leftShadeObj = null;
            }

            if (restoreUi)
            {
                RestoreUiBackdrop();
            }

            RestoreRenderSettings();

            if (_createdCamera)
            {
                if (_cam != null) Destroy(_cam.gameObject);
                _createdCamera = false;
            }
            else if (_camCaptured && _cam != null)
            {
                _cam.transform.SetPositionAndRotation(_camOrigPos, _camOrigRot);
                _cam.clearFlags = _camOrigClear;
                _cam.backgroundColor = _camOrigBg;
                _cam.orthographic = _camOrigOrtho;
                _cam.fieldOfView = _camOrigFov;
                _cam.nearClipPlane = _camOrigNear;
                _cam.farClipPlane = _camOrigFar;
            }
            _camCaptured = false;
            _cam = null;

            for (int i = 0; i < _runtimeAssets.Count; i++)
            {
                if (_runtimeAssets[i] != null) Destroy(_runtimeAssets[i]);
            }
            _runtimeAssets.Clear();
        }
        #endregion
    }
}
