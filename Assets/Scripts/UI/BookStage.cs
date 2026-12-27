using System.Collections.Generic;
using HommClone.Creatures;
using HommClone.World;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;
using UnityEngine.Rendering;

namespace HommClone.UI
{
    /// <summary>
    /// The meadow behind the hero and creature pages. It lies far below the map, has its own camera and lights, and is
    /// drawn into a picture while a page is open.
    /// </summary>
    public sealed class BookStage : MonoBehaviour
    {
        private const int Layer = 28;
        private static readonly Vector3 Origin = new Vector3(0f, -900f, 0f);

        private const float FieldOfView = 30f;
        private const float CameraHeight = 1.45f;
        private const float CameraDistance = 6.1f;
        private const float CameraPitch = 3.5f;
        private const float ModelPlace = 0.705f; // Across the picture, right of the page
        private const float ModelHeight = 2.0f;
        private const float ModelWidth = 2.5f;
        private const float RestYaw = 168f; // Turned a little towards the page
        private const float Sharpness = 1.35f;

        private static BookStage _instance;

        private Camera _camera;
        private RenderTexture _picture;
        private Transform _pivot;
        private GameObject _model;
        private Light _sun;
        private Light _rim;
        private Light _fill;
        private PlayableGraph _graph;
        private readonly List<Light> _otherLights = new List<Light>();
        private Camera _mapCamera;
        private int _mapLayers;
        private float _yaw;
        private float _breath;
        private bool _breathes;

        public Texture Picture => _picture;

        public static BookStage GetOrCreate()
        {
            if (_instance != null) return _instance;
            var stageObject = new GameObject("BookStage") { layer = Layer };
            stageObject.transform.position = Origin;
            _instance = stageObject.AddComponent<BookStage>();
            _instance.Build();
            return _instance;
        }

        private void Build()
        {
            BookLandscape.Build(transform);
            _pivot = new GameObject("Model").transform;
            _pivot.SetParent(transform, false);

            _sun = CreateLight("Sun", new Color(1f, 0.86f, 0.66f), 1.75f, Quaternion.Euler(28f, -34f, 0f));
            _sun.shadows = LightShadows.Soft;
            _sun.shadowStrength = 0.75f;
            _rim = CreateLight("Rim", new Color(0.62f, 0.70f, 1f), 0.65f, Quaternion.Euler(24f, 150f, 0f));

            _fill = CreateLight("Fill", new Color(1f, 0.90f, 0.80f), 0.7f, Quaternion.Euler(-18f, -14f, 0f)); // From below, for faces that look down

            _camera = new GameObject("Camera").AddComponent<Camera>();
            _camera.enabled = false;
            _camera.transform.SetParent(transform, false);
            _camera.cullingMask = 1 << Layer;
            _camera.fieldOfView = FieldOfView;
            _camera.nearClipPlane = 0.2f;
            _camera.farClipPlane = 130f;
            _camera.clearFlags = CameraClearFlags.SolidColor;
            _camera.backgroundColor = BookLandscape.Haze;
            BookLandscape.AddSky(_camera.transform);
            SetLayer(gameObject);
        }

        private Light CreateLight(string lightName, Color color, float intensity, Quaternion direction)
        {
            var light = new GameObject(lightName).AddComponent<Light>();
            light.transform.SetParent(transform, false);
            light.transform.localRotation = direction;
            light.type = LightType.Directional;
            light.color = color;
            light.intensity = intensity;
            light.cullingMask = 1 << Layer;
            light.enabled = false;
            return light;
        }

        private void OnDestroy()
        {
            RemoveModel();
            ShowMap();
            if (_picture != null) _picture.Release();
            if (_instance == this) _instance = null;
        }

        // --- Who stands there ---

        public void ShowHero(HeroData hero)
        {
            GameObject prefab = WorldHero.ResolveHeroModelPrefab(hero);
            Transform holder = CreateHolder();
            if (prefab != null)
            {
                GameObject body = Instantiate(prefab, holder);
                body.transform.localPosition = Vector3.zero;
                BestiaryUI.StripNonVisualComponents(body);
                PlayIdle(body.GetComponentInChildren<Animator>());
            }
            _breathes = !_graph.IsValid();
            Place(holder);
        }

        public void ShowCreature(CreatureData creature)
        {
            Transform holder = CreateHolder();
            if (BestiaryUI.IsRealCustomCreaturePrefab(creature.Prefab))
            {
                GameObject body = Instantiate(creature.Prefab, holder);
                body.transform.localPosition = Vector3.zero;
                body.transform.localRotation = Quaternion.identity;
                BestiaryUI.StripNonVisualComponents(body);
            }
            else
            {
                ProceduralCreatureVisualBuilder.TryBuildVisual(creature, holder, out _);
            }
            _breathes = false;
            Place(holder);
        }

        private Transform CreateHolder()
        {
            gameObject.SetActive(true);
            RemoveModel();
            _yaw = 0f;
            _pivot.localRotation = Quaternion.identity;
            _model = new GameObject("Holder");
            _model.transform.SetParent(_pivot, false);
            return _model.transform;
        }

        private void RemoveModel()
        {
            if (_graph.IsValid()) _graph.Destroy();
            if (_model == null) return;
            _model.SetActive(false);
            Destroy(_model);
            _model = null;
        }

        /// <summary>
        /// Scales the model to the free part of the picture and puts its feet on the ground.
        /// </summary>
        private void Place(Transform holder)
        {
            var bounds = new Bounds();
            bool hasBounds = false;
            foreach (Renderer part in holder.GetComponentsInChildren<Renderer>())
            {
                part.shadowCastingMode = ShadowCastingMode.On;
                part.receiveShadows = false; // Hair and hats would darken the face
                if (part is SkinnedMeshRenderer skinned) skinned.updateWhenOffscreen = true;
                if (part.bounds.size.sqrMagnitude < 0.00001f) continue;
                if (hasBounds) bounds.Encapsulate(part.bounds);
                else bounds = part.bounds;
                hasBounds = true;
            }
            SetLayer(holder.gameObject);
            if (!hasBounds) return;

            float scale = Mathf.Min(ModelHeight / Mathf.Max(0.1f, bounds.size.y), ModelWidth / Mathf.Max(0.1f, Mathf.Max(bounds.size.x, bounds.size.z)));
            Vector3 foot = transform.InverseTransformPoint(new Vector3(bounds.center.x, bounds.min.y, bounds.center.z));
            holder.localScale = Vector3.one * scale;
            holder.localPosition = -foot * scale;
        }

        private void PlayIdle(Animator animator)
        {
            if (animator == null || animator.avatar == null || !animator.avatar.isHuman) return;
            AnimationClip idle = MainMenuDiorama.LoadIdleClip();
            if (idle == null) return;
            AnimationPlayableUtilities.PlayClip(animator, idle, out _graph);
        }

        private static void SetLayer(GameObject root)
        {
            foreach (Transform part in root.GetComponentsInChildren<Transform>(true)) part.gameObject.layer = Layer;
        }

        /// <summary>
        /// Turns the model by hand.
        /// </summary>
        public void Turn(float degrees) => _yaw += degrees;

        public void Hide()
        {
            RemoveModel();
            ShowMap();
            gameObject.SetActive(false);
        }

        /// <summary>
        /// The page covers the map completely, so nothing of it needs to be drawn.
        /// </summary>
        private void HideMap()
        {
            if (_mapCamera != null || Camera.main == null) return;
            _mapCamera = Camera.main;
            _mapLayers = _mapCamera.cullingMask;
            _mapCamera.cullingMask = LayerMask.GetMask("UI");
        }

        private void ShowMap()
        {
            if (_mapCamera != null) _mapCamera.cullingMask = _mapLayers;
            _mapCamera = null;
        }

        // --- Drawing ---

        /// <summary>
        /// Draws the meadow in the size of the screen it is shown on.
        /// </summary>
        public void Draw(Vector2 screenSize)
        {
            if (screenSize.x < 16f || screenSize.y < 16f) return;
            HideMap();
            Resize(Mathf.RoundToInt(screenSize.x * Sharpness), Mathf.RoundToInt(screenSize.y * Sharpness));

            _breath += Time.unscaledDeltaTime;
            _pivot.localRotation = Quaternion.Euler(0f, RestYaw + _yaw + 2.5f * Mathf.Sin(_breath * 0.35f), 0f);
            _pivot.localScale = _breathes ? new Vector3(1f, 1f + 0.006f * Mathf.Sin(_breath * 1.7f), 1f) : Vector3.one;

            float halfWidth = Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad) * CameraDistance * screenSize.x / screenSize.y;
            _camera.transform.localPosition = new Vector3((0.5f - ModelPlace) * 2f * halfWidth, CameraHeight, -CameraDistance);
            _camera.transform.localRotation = Quaternion.Euler(CameraPitch, 0f, 0f);
            RenderAlone();
        }

        private void Resize(int width, int height)
        {
            if (_picture != null && _picture.width == width && _picture.height == height) return;
            if (_picture != null) _picture.Release();
            _picture = new RenderTexture(width, height, 24, RenderTextureFormat.ARGB32) { name = "BookStage" };
            _camera.targetTexture = _picture;
        }

        /// <summary>
        /// The lights and the air of the map stay out of this picture, and the other way round.
        /// </summary>
        private void RenderAlone()
        {
            AmbientMode ambientMode = RenderSettings.ambientMode;
            Color sky = RenderSettings.ambientSkyColor;
            Color equator = RenderSettings.ambientEquatorColor;
            Color ground = RenderSettings.ambientGroundColor;
            Light sun = RenderSettings.sun;
            bool hasFog = RenderSettings.fog;
            FogMode fogMode = RenderSettings.fogMode;
            Color fogColor = RenderSettings.fogColor;
            float fogStart = RenderSettings.fogStartDistance;
            float fogEnd = RenderSettings.fogEndDistance;

            _otherLights.Clear();
            foreach (Light light in FindObjectsByType<Light>(FindObjectsSortMode.None))
            {
                if (!light.enabled || light.transform.IsChildOf(transform)) continue;
                light.enabled = false;
                _otherLights.Add(light);
            }
            _sun.enabled = _rim.enabled = _fill.enabled = true;
            RenderSettings.sun = _sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.46f, 0.50f, 0.62f);
            RenderSettings.ambientEquatorColor = new Color(0.46f, 0.43f, 0.40f);
            RenderSettings.ambientGroundColor = new Color(0.20f, 0.22f, 0.14f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = BookLandscape.Haze;
            RenderSettings.fogStartDistance = 16f;
            RenderSettings.fogEndDistance = 95f;
            try
            {
                _camera.Render();
            }
            finally
            {
                _sun.enabled = _rim.enabled = _fill.enabled = false;
                foreach (Light light in _otherLights) light.enabled = true;
                RenderSettings.sun = sun;
                RenderSettings.ambientMode = ambientMode;
                RenderSettings.ambientSkyColor = sky;
                RenderSettings.ambientEquatorColor = equator;
                RenderSettings.ambientGroundColor = ground;
                RenderSettings.fog = hasFog;
                RenderSettings.fogMode = fogMode;
                RenderSettings.fogColor = fogColor;
                RenderSettings.fogStartDistance = fogStart;
                RenderSettings.fogEndDistance = fogEnd;
            }
        }
    }
}
