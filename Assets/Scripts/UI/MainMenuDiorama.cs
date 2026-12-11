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

namespace HommClone.UI
{
    /// <summary>
    /// Phase 3: fully code-driven 3D Main Menu diorama (no scene edits required).
    /// - Loads Resources/MenuHero/MenuHero onto a procedural stone pedestal in the open right side of the screen
    /// - Cinematic twilight backdrop, linear fog and slow sinusoidal camera breathing/sway
    /// - Runtime URP 3-point light rig (warm key, steel-blue rim, soft fill) plus ember/dust particles
    /// - Controller-free PlayableGraph + AnimationMixerPlayable idle loop with periodic taunt cross-fades
    /// - Gentle drag-to-rotate only when the pointer is not over any UI element
    /// If the hero prefab is missing, logs a warning and leaves the existing video/sunset backdrop untouched.
    /// Every runtime object, asset and the PlayableGraph are released in OnDestroy.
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
        private const float HeroBaseYaw = 200f;        // Faces the camera, turned slightly toward the menu side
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

        private static readonly Color BackdropColor = new Color(0.055f, 0.065f, 0.095f, 1f);

        private bool _initialized;
        private float _time;

        // Scene objects
        private GameObject _root;
        private GameObject _hero;
        private Animator _heroAnimator;
        private Light _keyLight;
        private float _scale = 1f;
        private float _heroHeight = CanonicalHeroHeight;
        private float _pedestalTop;
        private float _heroFootOffset;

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
                BuildPedestalAndGround();
                PlaceHeroOnPedestal();
                BuildLightRig();
                ApplyAtmosphere();
                BuildEmbers();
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
            float bottomY = origin.y;
            float topY = origin.y + _pedestalTop + _heroHeight * HeadroomFactor;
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

            // Fog starts just behind the hero and fully swallows the ground disc edge
            RenderSettings.fogStartDistance = viewDist + 1.5f * _scale;
            RenderSettings.fogEndDistance = viewDist + 14f * _scale;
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
                _heroFootOffset = _hero.transform.position.y - b.min.y;
            }
            else
            {
                _heroHeight = CanonicalHeroHeight;
                _heroFootOffset = 0f;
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

        private void BuildPedestalAndGround()
        {
            float s = _scale;
            Transform parent = _root.transform;

            Texture2D stoneTex = CreateStoneNoiseTexture(128);

            GameObject ground = CreateDisc("Diorama_Ground", parent, 14f * s, 0.02f, -0.01f);
            Material template = ground.GetComponent<MeshRenderer>().sharedMaterial;

            Material groundMat = CreateLitMaterial(template, new Color(0.075f, 0.078f, 0.095f, 1f), 0.05f, 0f, stoneTex, new Vector2(10f, 10f));
            Material baseMat = CreateLitMaterial(template, new Color(0.30f, 0.29f, 0.28f, 1f), 0.12f, 0f, stoneTex, Vector2.one);
            Material midMat = CreateLitMaterial(template, new Color(0.36f, 0.35f, 0.33f, 1f), 0.14f, 0f, stoneTex, Vector2.one);
            Material topMat = CreateLitMaterial(template, new Color(0.42f, 0.40f, 0.37f, 1f), 0.18f, 0f, stoneTex, Vector2.one);
            Material bronzeMat = CreateLitMaterial(template, new Color(0.45f, 0.32f, 0.17f, 1f), 0.45f, 0.6f, null, Vector2.one);

            AssignMaterial(ground, groundMat);
            ground.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;

            // Three stacked stone tiers plus a protruding bronze band around the top slab
            AssignMaterial(CreateDisc("Pedestal_Base", parent, 0.95f * s, 0.14f * s, 0.07f * s), baseMat);
            AssignMaterial(CreateDisc("Pedestal_Mid", parent, 0.80f * s, 0.12f * s, 0.20f * s), midMat);
            AssignMaterial(CreateDisc("Pedestal_Top", parent, 0.68f * s, 0.10f * s, 0.31f * s), topMat);
            AssignMaterial(CreateDisc("Pedestal_BronzeBand", parent, 0.70f * s, 0.025f * s, 0.31f * s), bronzeMat);

            _pedestalTop = 0.36f * s;
        }

        private void PlaceHeroOnPedestal()
        {
            if (_hero == null) return;
            _hero.transform.localPosition = new Vector3(0f, _pedestalTop + _heroFootOffset, 0f);
        }

        private void ApplyHeroRotation()
        {
            if (_hero == null) return;
            float turntable = Mathf.Sin(_time * 0.12f) * 4f;
            _hero.transform.localRotation = Quaternion.Euler(0f, HeroBaseYaw + turntable + _dragYaw, 0f);
        }

        private static GameObject CreateDisc(string name, Transform parent, float radius, float height, float centerY)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            go.name = name;
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);

            go.transform.SetParent(parent, false);
            go.transform.localPosition = new Vector3(0f, centerY, 0f);
            go.transform.localRotation = Quaternion.identity;
            // Unity cylinder primitive: height 2, radius 0.5 at unit scale
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);

            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            return go;
        }

        private static void AssignMaterial(GameObject go, Material mat)
        {
            if (go == null || mat == null) return;
            MeshRenderer mr = go.GetComponent<MeshRenderer>();
            if (mr != null) mr.sharedMaterial = mat;
        }
        #endregion

        #region Lighting & Atmosphere
        private void BuildLightRig()
        {
            float s = _scale;
            Vector3 origin = _root.transform.position;
            Vector3 heroCenter = origin + Vector3.up * (_pedestalTop + _heroHeight * 0.55f);

            // Key: warm golden directional from camera-left, above (the side the hero faces)
            _keyLight = CreateLight("Diorama_KeyLight", LightType.Directional, new Color(1.0f, 0.80f, 0.52f), 1.5f,
                heroCenter + new Vector3(-1.2f, 1.6f, -1.1f) * s, heroCenter);
            _keyLight.shadows = LightShadows.Soft;
            _keyLight.shadowStrength = 0.8f;

            // Fill: soft neutral directional from camera-right, low, no shadows
            Light fill = CreateLight("Diorama_FillLight", LightType.Directional, new Color(0.78f, 0.76f, 0.82f), 0.35f,
                heroCenter + new Vector3(1.3f, 0.3f, -1.0f) * s, heroCenter);
            fill.shadows = LightShadows.None;

            // Rim: cool steel-blue spot from behind and above to separate the silhouette from the backdrop
            Vector3 rimAim = heroCenter + Vector3.up * (_heroHeight * 0.15f);
            Light rim = CreateLight("Diorama_RimLight", LightType.Spot, new Color(0.55f, 0.70f, 1.0f), 9f,
                origin + new Vector3(0.9f * s, _pedestalTop + _heroHeight * 1.25f, 1.8f * s), rimAim);
            rim.range = 8f * s;
            rim.spotAngle = 50f;
            rim.innerSpotAngle = 30f;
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
            RenderSettings.ambientSkyColor = new Color(0.20f, 0.22f, 0.30f);
            RenderSettings.ambientEquatorColor = new Color(0.13f, 0.12f, 0.13f);
            RenderSettings.ambientGroundColor = new Color(0.05f, 0.045f, 0.045f);
            RenderSettings.ambientIntensity = 1f;

            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = BackdropColor;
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
            psObj.transform.localPosition = new Vector3(0f, _pedestalTop + _heroHeight * 0.6f, 0.2f * s);

            ParticleSystem ps = psObj.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = ps.main;
            main.loop = true;
            main.duration = 10f;
            main.prewarm = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(6f, 10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.01f, 0.05f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f * s, 0.045f * s);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1.0f, 0.55f, 0.18f, 0.9f),   // Glowing ember
                new Color(0.95f, 0.86f, 0.66f, 0.45f)); // Pale dust mote
            main.maxParticles = 140;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.scalingMode = ParticleSystemScalingMode.Hierarchy;
            main.useUnscaledTime = true;
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule emission = ps.emission;
            emission.enabled = true;
            emission.rateOverTime = 12f;

            ParticleSystem.ShapeModule shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(4.5f * s, _heroHeight * 1.5f, 3f * s);
            shape.randomDirectionAmount = 1f;

            ParticleSystem.VelocityOverLifetimeModule vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.02f * s, 0.02f * s);
            vel.y = new ParticleSystem.MinMaxCurve(0.05f * s, 0.16f * s);
            vel.z = new ParticleSystem.MinMaxCurve(-0.02f * s, 0.02f * s);

            ParticleSystem.NoiseModule noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.12f * s;
            noise.frequency = 0.35f;
            noise.scrollSpeed = 0.15f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            ParticleSystem.ColorOverLifetimeModule col = ps.colorOverLifetime;
            col.enabled = true;
            Gradient fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0.85f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(fade);

            ParticleSystemRenderer psr = psObj.GetComponent<ParticleSystemRenderer>();
            psr.renderMode = ParticleSystemRenderMode.Billboard;
            psr.sharedMaterial = mat;
            psr.shadowCastingMode = ShadowCastingMode.Off;
            psr.receiveShadows = false;

            psObj.SetActive(true);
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
            shadeImg.color = new Color(0.02f, 0.016f, 0.012f, 0.82f);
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
