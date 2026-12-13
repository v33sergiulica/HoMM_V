using UnityEngine;
using UnityEngine.Rendering;

namespace HommClone.Heroes
{
    /// <summary>
    /// Visual 3D component attached to sideline Hero models.
    /// Dynamically reuses the World Map hero 3D model resolver (per-hero prefab override with World Map default fallback),
    /// grounds the model cleanly on the arena surface with a team identification ring, and handles strike/cast animations.
    /// </summary>
    public class Hero3DView : MonoBehaviour
    {
        private const float TargetCombatHeroHeight = 1.90f;
        private const float TeamRingLocalY = 0.025f;
        private const int IgnoreRaycastLayer = 2;

        [Header("Hero 3D Model Prefab")]
        [SerializeField] private GameObject customHeroPrefab;

        [Header("Facing Direction")]
        [SerializeField] private bool faceRight = true;

        private Vector3 _targetFacingDir = Vector3.right;
        private int _playerIndex = 1;
        private bool _isConfigured = false;
        private Material _runtimeRingMaterial;

        private void Start()
        {
            if (!_isConfigured)
            {
                Hero ownerHero = GetComponent<Hero>();
                int pIndex = ownerHero != null ? ownerHero.PlayerIndex : (faceRight ? 1 : 2);
                Vector3 defaultDir = faceRight ? Vector3.right : Vector3.left;
                ConfigureCombatHeroVisual(null, pIndex, defaultDir);
            }
        }

        private void OnDestroy()
        {
            DisposeRuntimeRingMaterial();
        }

        public void SetupHeroVisual(GameObject customPrefab = null, bool lookRight = true)
        {
            faceRight = lookRight;
            if (customPrefab != null)
            {
                customHeroPrefab = customPrefab;
            }

            Hero ownerHero = GetComponent<Hero>();
            int pIndex = ownerHero != null ? ownerHero.PlayerIndex : (faceRight ? 1 : 2);
            Vector3 defaultDir = faceRight ? Vector3.right : Vector3.left;
            ConfigureCombatHeroVisual(null, pIndex, defaultDir);
        }

        /// <summary>
        /// Configures this combat hero's 3D visual dynamically from World Map HeroData,
        /// grounds it flush on transform.position.y, adds a team base ring, and faces worldFacingDir.
        /// </summary>
        public void ConfigureCombatHeroVisual(World.HeroData heroData, int playerIndex, Vector3 worldFacingDir)
        {
            _isConfigured = true;
            _playerIndex = (playerIndex == 2) ? 2 : 1;
            faceRight = (_playerIndex == 1);

            SetFacingDirection(worldFacingDir);

            // Clear any prior visual children before rebuilding cleanly
            for (int i = transform.childCount - 1; i >= 0; i--)
            {
                Transform child = transform.GetChild(i);
                if (child == null) continue;
                if (Application.isPlaying) Destroy(child.gameObject);
                else DestroyImmediate(child.gameObject);
            }

            // Resolve dynamically using exact World Map resolution order (customHeroPrefab -> heroData.heroPrefab -> default)
            GameObject resolvedPrefab = World.WorldHero.ResolveHeroModelPrefab(heroData, customHeroPrefab);
            if (resolvedPrefab != null)
            {
                GameObject instantiated = Instantiate(resolvedPrefab, transform, false);
                instantiated.name = "HeroVisualModel";
                instantiated.transform.localPosition = Vector3.zero;
                instantiated.transform.localRotation = Quaternion.identity; // Exact forward-facing parity with WorldHero
                instantiated.transform.localScale = Vector3.one;

                // Strip nested colliders so only the root Hero CapsuleCollider handles hover/right-click raycasts
                Collider[] nestedColliders = instantiated.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < nestedColliders.Length; i++)
                {
                    if (nestedColliders[i] == null) continue;
                    nestedColliders[i].enabled = false;
                    if (Application.isPlaying) Destroy(nestedColliders[i]);
                    else DestroyImmediate(nestedColliders[i]);
                }

                // Remove any duplicate Hero component on prefab children to prevent double turns or stat conflicts
                Hero[] childHeroes = instantiated.GetComponentsInChildren<Hero>(true);
                for (int i = 0; i < childHeroes.Length; i++)
                {
                    if (childHeroes[i] == null) continue;
                    if (Application.isPlaying) Destroy(childHeroes[i]);
                    else DestroyImmediate(childHeroes[i]);
                }

                NormalizeAndGroundModel(instantiated);
            }
            else
            {
                CreateFallbackHeroVisual();
            }

            EnsureTeamBaseRing();
        }

        public void SetFacingDirection(Vector3 worldFacingDir)
        {
            worldFacingDir.y = 0f;
            if (worldFacingDir.sqrMagnitude > 0.0001f)
            {
                _targetFacingDir = worldFacingDir.normalized;
            }
            else
            {
                _targetFacingDir = faceRight ? Vector3.right : Vector3.left;
            }
            transform.rotation = Quaternion.LookRotation(_targetFacingDir, Vector3.up);
        }

        private void NormalizeAndGroundModel(GameObject modelObj)
        {
            if (modelObj == null) return;

            Renderer[] renderers = modelObj.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return;

            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] == null) continue;
                renderers[i].shadowCastingMode = ShadowCastingMode.On;
                renderers[i].receiveShadows = true;
            }

            if (!TryComputeRendererBounds(renderers, out Bounds rawBounds)) return;

            float rawHeight = rawBounds.size.y;
            if (rawHeight > 0.001f)
            {
                float uniformScale = TargetCombatHeroHeight / rawHeight;
                modelObj.transform.localScale = Vector3.one * uniformScale;

                if (TryComputeRendererBounds(renderers, out Bounds scaledBounds))
                {
                    float deltaX = transform.position.x - scaledBounds.center.x;
                    float deltaY = transform.position.y - scaledBounds.min.y;
                    float deltaZ = transform.position.z - scaledBounds.center.z;
                    modelObj.transform.position += new Vector3(deltaX, deltaY, deltaZ);
                }
            }
        }

        private static bool TryComputeRendererBounds(Renderer[] renderers, out Bounds combined)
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

        private void EnsureTeamBaseRing()
        {
            DisposeRuntimeRingMaterial();

            GameObject teamRing = new GameObject("HeroTeamRing", typeof(MeshFilter), typeof(MeshRenderer));
            teamRing.layer = IgnoreRaycastLayer;
            teamRing.transform.SetParent(transform, false);
            teamRing.transform.localPosition = new Vector3(0f, TeamRingLocalY, 0f);
            teamRing.transform.localRotation = Quaternion.identity;
            teamRing.transform.localScale = new Vector3(1.15f, 1.0f, 1.15f);

            MeshFilter mf = teamRing.GetComponent<MeshFilter>();
            mf.sharedMesh = World.WorldHero.GetSharedHollowTeamRingMesh();

            MeshRenderer ringRenderer = teamRing.GetComponent<MeshRenderer>();
            ringRenderer.shadowCastingMode = ShadowCastingMode.Off;
            ringRenderer.receiveShadows = false;

            Color teamColor = (_playerIndex == 1)
                ? new Color(0.20f, 0.60f, 1.00f, 1f)  // Royal Blue (Player 1)
                : new Color(0.96f, 0.24f, 0.24f, 1f); // Bright Crimson (Player 2)

            Shader unlitShader =
                Shader.Find("Universal Render Pipeline/Unlit") ??
                Shader.Find("Unlit/Color") ??
                Shader.Find("Sprites/Default");

            if (unlitShader != null)
            {
                _runtimeRingMaterial = new Material(unlitShader)
                {
                    name = "Mat_CombatHeroTeamRing_Runtime"
                };
                _runtimeRingMaterial.color = teamColor;
                if (_runtimeRingMaterial.HasProperty("_BaseColor")) _runtimeRingMaterial.SetColor("_BaseColor", teamColor);
                if (_runtimeRingMaterial.HasProperty("_Color")) _runtimeRingMaterial.SetColor("_Color", teamColor);
                ringRenderer.sharedMaterial = _runtimeRingMaterial;
            }
            else
            {
                World.MaterialUtils.SetRendererColor(ringRenderer, teamColor);
            }
        }

        private void DisposeRuntimeRingMaterial()
        {
            if (_runtimeRingMaterial == null) return;
            if (Application.isPlaying) Destroy(_runtimeRingMaterial);
            else DestroyImmediate(_runtimeRingMaterial);
            _runtimeRingMaterial = null;
        }

        public void PlayAttackAnimation()
        {
            // Visual lunge animation along hero's facing direction toward the battlefield
            StartCoroutine(AnimateStrikeSequence());
        }

        public void PlayCastAnimation()
        {
            // Magic levitation animation for Spell Cast
            StartCoroutine(AnimateCastSequence());
        }

        private System.Collections.IEnumerator AnimateStrikeSequence()
        {
            Vector3 startPos = transform.position;
            Vector3 forward = (_targetFacingDir.sqrMagnitude > 0.0001f) ? _targetFacingDir : transform.forward;
            forward.y = 0f;
            if (forward.sqrMagnitude > 0.0001f) forward.Normalize();
            Vector3 stepForward = startPos + forward * 0.75f;

            float timer = 0f;
            while (timer < 0.2f)
            {
                timer += Time.deltaTime;
                transform.position = Vector3.Lerp(startPos, stepForward, timer / 0.2f);
                yield return null;
            }

            timer = 0f;
            while (timer < 0.3f)
            {
                timer += Time.deltaTime;
                transform.position = Vector3.Lerp(stepForward, startPos, timer / 0.3f);
                yield return null;
            }

            transform.position = startPos;
        }

        private System.Collections.IEnumerator AnimateCastSequence()
        {
            Vector3 startPos = transform.position;
            Vector3 liftPos = startPos + Vector3.up * 0.5f;

            float timer = 0f;
            while (timer < 0.3f)
            {
                timer += Time.deltaTime;
                transform.position = Vector3.Lerp(startPos, liftPos, timer / 0.3f);
                yield return null;
            }

            yield return new WaitForSeconds(0.4f);

            timer = 0f;
            while (timer < 0.3f)
            {
                timer += Time.deltaTime;
                transform.position = Vector3.Lerp(liftPos, startPos, timer / 0.3f);
                yield return null;
            }

            transform.position = startPos;
        }

        private void CreateFallbackHeroVisual()
        {
            bool isP1 = (_playerIndex == 1);

            // Pedestal Base
            GameObject pedestal = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            pedestal.name = "HeroPedestal";
            StripCollider(pedestal);
            pedestal.transform.SetParent(transform, false);
            pedestal.transform.localPosition = new Vector3(0f, 0.1f, 0f);
            pedestal.transform.localScale = new Vector3(1.2f, 0.1f, 1.2f);

            var pedRen = pedestal.GetComponent<Renderer>();
            if (pedRen != null)
            {
                World.MaterialUtils.SetRendererColor(pedRen, isP1 ? new Color(0.85f, 0.7f, 0.2f) : new Color(0.75f, 0.2f, 0.2f));
            }

            // Hero Figure Capsule Body
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "HeroBody";
            StripCollider(body);
            body.transform.SetParent(transform, false);
            body.transform.localPosition = new Vector3(0f, 1.1f, 0f);
            body.transform.localScale = new Vector3(0.75f, 1.0f, 0.75f);

            var bodyRen = body.GetComponent<Renderer>();
            if (bodyRen != null)
            {
                World.MaterialUtils.SetRendererColor(bodyRen, isP1 ? new Color(0.2f, 0.5f, 0.9f) : new Color(0.8f, 0.3f, 0.3f));
            }

            // Hero Crown / Helm
            GameObject helm = GameObject.CreatePrimitive(PrimitiveType.Cube);
            helm.name = "HeroHelm";
            StripCollider(helm);
            helm.transform.SetParent(body.transform, false);
            helm.transform.localPosition = new Vector3(0f, 0.9f, 0f);
            helm.transform.localScale = new Vector3(0.65f, 0.35f, 0.65f);

            var helmRen = helm.GetComponent<Renderer>();
            if (helmRen != null)
            {
                World.MaterialUtils.SetRendererColor(helmRen, Color.gold);
            }
        }

        private static void StripCollider(GameObject go)
        {
            if (go == null) return;
            Collider col = go.GetComponent<Collider>();
            if (col == null) return;
            col.enabled = false;
            if (Application.isPlaying) Destroy(col);
            else DestroyImmediate(col);
        }
    }
}
