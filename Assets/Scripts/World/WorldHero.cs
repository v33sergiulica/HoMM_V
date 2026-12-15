using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using HommClone.UI;

namespace HommClone.World
{
    /// <summary>
    /// Represents the 3D Hero avatar moving across the World Map grid.
    /// Deducts Movement Points (MP) per tile step and manages world position.
    /// </summary>
    public class WorldHero : MonoBehaviour
    {
        [Header("Hero Attributes")]
        [SerializeField] private string heroName = "Knight";
        [SerializeField] private Sprite heroPortrait;
        [SerializeField] private int playerIndex = 1;
        [SerializeField] private Vector2Int gridPosition = new Vector2Int(2, 2);
        [SerializeField] private float heightOffset = 0.5f;

        private WorldGridManager _gridManager;
        private bool _isMoving = false;

        public string HeroName => heroName;
        public Sprite HeroPortrait => heroPortrait != null ? heroPortrait : MedievalUITheme.DefaultHeroPortrait;
        public int PlayerIndex => playerIndex;
        public Vector2Int GridPosition => gridPosition;
        public bool IsMoving => _isMoving;

        public HeroData Data
        {
            get
            {
                var manager = GameDataManager.GetOrCreateInstance();
                if (manager != null)
                {
                    var data = playerIndex == 1 ? manager.player1Hero : manager.player2Hero;
                    if (data != null)
                    {
                        if (heroPortrait != null) data.heroPortrait = heroPortrait;
                        else if (data.heroPortrait == null) data.heroPortrait = MedievalUITheme.DefaultHeroPortrait;
                    }
                    return data;
                }
                return null;
            }
        }

        private void OnEnable()
        {
            WorldEntityRegistry.Instance?.RegisterHero(this);
        }

        private void Start()
        {
            WorldEntityRegistry.GetOrCreateInstance()?.RegisterHero(this);
            _gridManager = FindFirstObjectByType<WorldGridManager>();
            if (Data != null && Data.worldPosition != Vector2Int.zero)
            {
                gridPosition = Data.worldPosition;
                if (heroPortrait != null) Data.heroPortrait = heroPortrait;
            }

            SnapToGridPosition(gridPosition);
            if (transform.childCount == 0)
            {
                CreateHeroVisuals();
            }
        }

        public void SetPlayerIndexAndPosition(int pIndex, Vector2Int pos)
        {
            playerIndex = pIndex;
            gridPosition = pos;
            if (Data != null)
            {
                Data.worldPosition = pos;
            }
            SnapToGridPosition(pos);
            CreateHeroVisuals();
        }

        public void SetGridPosition(Vector2Int pos) => SnapToGridPosition(pos);

        public void SnapToGridPosition(Vector2Int pos)
        {
            StopAllCoroutines();
            if (_isMoving)
            {
                _isMoving = false;
                StopWalkingAudio();
            }
            gridPosition = pos;
            if (Data != null)
            {
                Data.worldPosition = pos;
            }
            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            if (_gridManager != null)
            {
                Vector3 wPos = _gridManager.GridToWorldPosition(pos);
                wPos.y += heightOffset;
                transform.position = wPos;
            }
        }

        private void OnDisable()
        {
            WorldEntityRegistry.Instance?.UnregisterHero(this);
            if (_isMoving)
            {
                _isMoving = false;
                StopWalkingAudio();
            }
        }

        private void OnDestroy()
        {
            WorldEntityRegistry.Instance?.UnregisterHero(this);
            if (_isMoving)
            {
                _isMoving = false;
                StopWalkingAudio();
            }
        }

        private static Mesh _cachedHollowRingMesh;

        /// <summary>
        /// Dynamically resolves a hero's 3D model prefab using the World Map resolution order:
        /// 1) Explicit inspector/caller override, 2) HeroData.heroPrefab override, 3) World Map default hero model.
        /// </summary>
        public static GameObject ResolveHeroModelPrefab(HeroData data, GameObject explicitOverride = null)
        {
            if (explicitOverride != null) return explicitOverride;
            if (data != null && data.heroPrefab != null) return data.heroPrefab;
            return MedievalUITheme.LoadDefaultHeroModelPrefab();
        }

        /// <summary>
        /// Exposes the shared 36-segment hollow team ring mesh so World Map and Combat heroes
        /// share one cached ring geometry without duplicating mesh allocations.
        /// </summary>
        public static Mesh GetSharedHollowTeamRingMesh()
        {
            return GetOrCreateHollowRingMesh();
        }

        private void CreateHeroVisuals()
        {
            if (transform.Find("HeroDynamicModel") != null ||
                transform.Find("HeroPrefabModel") != null ||
                transform.Find("HeroSergeModel") != null)
            {
                EnsureTeamBaseRing();
                EnsureRootRaycastCollider();
                return;
            }

            // 1. If HeroData has a custom 3D Prefab, instantiate it!
            if (Data != null && Data.heroPrefab != null)
            {
                GameObject prefabInstance = Instantiate(Data.heroPrefab, transform);
                prefabInstance.name = "HeroPrefabModel";
                prefabInstance.transform.localPosition = Vector3.zero;
                prefabInstance.transform.localRotation = Quaternion.identity;
                foreach (Collider nestedCol in prefabInstance.GetComponentsInChildren<Collider>(true))
                {
                    Destroy(nestedCol);
                }
                EnsureTeamBaseRing();
                EnsureRootRaycastCollider();
                return;
            }

            // 2. Default Hero 3D Model: HeroSerge (Resources/Heroes/HeroSerge.glb with Editor fallback)
            GameObject defaultHeroPrefab = MedievalUITheme.LoadDefaultHeroModelPrefab();
            if (defaultHeroPrefab != null)
            {
                GameObject sergeInstance = Instantiate(defaultHeroPrefab, transform);
                sergeInstance.name = "HeroSergeModel";
                sergeInstance.transform.localPosition = Vector3.zero;
                sergeInstance.transform.localRotation = Quaternion.identity;
                sergeInstance.transform.localScale = Vector3.one;

                // Destroy nested colliders so WorldFogOfWarManager never re-enables them over root CapsuleCollider
                foreach (Collider nestedCol in sergeInstance.GetComponentsInChildren<Collider>(true))
                {
                    Destroy(nestedCol);
                }

                // Normalize model scale & align feet cleanly onto the top of passable tiles (tile top = worldY +0.10f)
                Renderer[] renderers = sergeInstance.GetComponentsInChildren<Renderer>(true);
                if (renderers != null && renderers.Length > 0)
                {
                    Bounds combined = renderers[0].bounds;
                    for (int i = 1; i < renderers.Length; i++)
                    {
                        combined.Encapsulate(renderers[i].bounds);
                    }

                    float rawHeight = combined.size.y;
                    if (rawHeight > 0.001f)
                    {
                        const float targetHeroHeight = 1.85f;
                        float uniformScale = targetHeroHeight / rawHeight;
                        sergeInstance.transform.localScale = Vector3.one * uniformScale;

                        Bounds scaledBounds = renderers[0].bounds;
                        for (int i = 1; i < renderers.Length; i++)
                        {
                            scaledBounds.Encapsulate(renderers[i].bounds);
                        }
                        // Tile cubes are centered at y=0 with height=0.2 (top surface at +0.10f)
                        float desiredMinWorldY = transform.position.y - heightOffset + 0.11f;
                        float deltaY = desiredMinWorldY - scaledBounds.min.y;
                        sergeInstance.transform.position += new Vector3(0f, deltaY, 0f);
                    }
                }

                EnsureTeamBaseRing();
                EnsureRootRaycastCollider();
                return;
            }

            // 3. Fallback: Low-Poly Hero Avatar model (Mounted Knight / Hero Figure)
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "HeroDynamicModel";
            body.transform.SetParent(transform, false);
            body.transform.localScale = new Vector3(0.7f, 0.7f, 0.7f);
            body.transform.localPosition = new Vector3(0f, 0.35f, 0f);
            Collider bodyCol = body.GetComponent<Collider>();
            if (bodyCol != null) Destroy(bodyCol);

            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "HeroHead";
            head.transform.SetParent(body.transform, false);
            head.transform.localScale = new Vector3(0.75f, 0.75f, 0.75f);
            head.transform.localPosition = new Vector3(0f, 1.2f, 0f);
            Collider headCol = head.GetComponent<Collider>();
            if (headCol != null) Destroy(headCol);

            EnsureTeamBaseRing();
            EnsureRootRaycastCollider();

            Renderer rBody = body.GetComponent<Renderer>();
            Renderer rHead = head.GetComponent<Renderer>();
            Color heroColor = playerIndex == 1 ? new Color(0.2f, 0.55f, 0.95f) : new Color(0.95f, 0.25f, 0.25f);
            if (rBody != null) MaterialUtils.SetRendererColor(rBody, heroColor);
            if (rHead != null) MaterialUtils.SetRendererColor(rHead, new Color(0.95f, 0.85f, 0.3f));
        }

        /// <summary>
        /// Ensures a crisp hollow P1/P2 team ring is firmly parented to the WorldHero root
        /// and elevated cleanly above all Grass/Dirt/Road tile surfaces (tile top = +0.10f, ring = +0.17f).
        /// </summary>
        private void EnsureTeamBaseRing()
        {
            Transform existing = transform.Find("HeroTeamRing");
            GameObject teamRing;
            MeshRenderer ringRenderer;

            if (existing == null)
            {
                teamRing = new GameObject("HeroTeamRing", typeof(MeshFilter), typeof(MeshRenderer));
                teamRing.transform.SetParent(transform, false);
                teamRing.GetComponent<MeshFilter>().sharedMesh = GetOrCreateHollowRingMesh();
                ringRenderer = teamRing.GetComponent<MeshRenderer>();
            }
            else
            {
                teamRing = existing.gameObject;
                Collider strayCol = teamRing.GetComponent<Collider>();
                if (strayCol != null) Destroy(strayCol);

                if (!teamRing.TryGetComponent(out MeshFilter mf))
                {
                    mf = teamRing.AddComponent<MeshFilter>();
                }
                mf.sharedMesh = GetOrCreateHollowRingMesh();
                if (!teamRing.TryGetComponent(out ringRenderer))
                {
                    ringRenderer = teamRing.AddComponent<MeshRenderer>();
                }
            }

            teamRing.SetActive(true);
            teamRing.transform.localRotation = Quaternion.identity;
            teamRing.transform.localScale = Vector3.one;
            // Tile top is at -heightOffset + 0.10f; lifting to +0.17f gives +0.07f clearance over every tile & road
            teamRing.transform.localPosition = new Vector3(0f, -heightOffset + 0.17f, 0f);

            ringRenderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ringRenderer.receiveShadows = false;

            Color teamColor = playerIndex == 1
                ? new Color(0.20f, 0.60f, 1.00f, 1f)  // Bright Royal Blue (Player 1)
                : new Color(0.96f, 0.24f, 0.24f, 1f); // Bright Crimson (Player 2)

            Shader unlitShader =
                Shader.Find("Universal Render Pipeline/Unlit") ??
                Shader.Find("Unlit/Color") ??
                Shader.Find("Sprites/Default");

            if (unlitShader != null)
            {
                Material mat = new Material(unlitShader);
                mat.color = teamColor;
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", teamColor);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", teamColor);
                ringRenderer.material = mat;
            }
            else
            {
                MaterialUtils.SetRendererColor(ringRenderer, teamColor);
            }
        }

        private static Mesh GetOrCreateHollowRingMesh()
        {
            if (_cachedHollowRingMesh != null) return _cachedHollowRingMesh;

            const int segments = 36;
            const float innerR = 0.46f;
            const float outerR = 0.63f;
            const float halfThick = 0.012f;

            // Top & outer/inner rim ribbon so the hollow ring reads crisply from elevated 55-deg camera
            Vector3[] verts = new Vector3[(segments + 1) * 4];
            Vector3[] norms = new Vector3[verts.Length];
            int[] tris = new int[segments * 18];

            for (int i = 0; i <= segments; i++)
            {
                float a = (i / (float)segments) * Mathf.PI * 2f;
                float c = Mathf.Cos(a);
                float s = Mathf.Sin(a);

                int baseIdx = i * 4;
                verts[baseIdx + 0] = new Vector3(c * innerR,  halfThick, s * innerR); // Top inner
                verts[baseIdx + 1] = new Vector3(c * outerR,  halfThick, s * outerR); // Top outer
                verts[baseIdx + 2] = new Vector3(c * outerR, -halfThick, s * outerR); // Bottom outer
                verts[baseIdx + 3] = new Vector3(c * innerR, -halfThick, s * innerR); // Bottom inner

                norms[baseIdx + 0] = Vector3.up;
                norms[baseIdx + 1] = Vector3.up;
                norms[baseIdx + 2] = new Vector3(c, 0.4f, s).normalized;
                norms[baseIdx + 3] = new Vector3(-c, 0.4f, -s).normalized;
            }

            int t = 0;
            for (int i = 0; i < segments; i++)
            {
                int a = i * 4;
                int b = (i + 1) * 4;

                // Top annulus face (upward normal)
                tris[t++] = a + 0; tris[t++] = b + 1; tris[t++] = a + 1;
                tris[t++] = a + 0; tris[t++] = b + 0; tris[t++] = b + 1;

                // Outer rim skirt
                tris[t++] = a + 1; tris[t++] = b + 2; tris[t++] = a + 2;
                tris[t++] = a + 1; tris[t++] = b + 1; tris[t++] = b + 2;

                // Inner rim skirt
                tris[t++] = a + 0; tris[t++] = a + 3; tris[t++] = b + 3;
                tris[t++] = a + 0; tris[t++] = b + 3; tris[t++] = b + 0;
            }

            _cachedHollowRingMesh = new Mesh { name = "HeroHollowTeamRingMesh" };
            _cachedHollowRingMesh.vertices = verts;
            _cachedHollowRingMesh.normals = norms;
            _cachedHollowRingMesh.triangles = tris;
            _cachedHollowRingMesh.RecalculateBounds();
            return _cachedHollowRingMesh;
        }

        private void EnsureRootRaycastCollider()
        {
            CapsuleCollider col = GetComponent<CapsuleCollider>();
            if (col == null)
            {
                col = gameObject.AddComponent<CapsuleCollider>();
            }
            col.center = new Vector3(0f, 0.65f, 0f);
            col.radius = 0.65f;
            col.height = 1.9f;
            col.enabled = true;
        }

        private bool _stopMovementRequested = false;
        public bool WasMovementInterrupted => _stopMovementRequested;

        public void FaceTile(Vector2Int targetTile)
        {
            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            if (_gridManager == null || targetTile == gridPosition) return;

            Vector3 targetWorld = _gridManager.GridToWorldPosition(targetTile);
            Vector3 dir = targetWorld - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(dir.normalized, Vector3.up);
            }
        }

        public void MoveTo(Vector2Int targetPos)
        {
            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            if (_gridManager == null) return;

            WorldMapManager mapManager = WorldMapManager.Instance;
            if (mapManager == null) mapManager = FindFirstObjectByType<WorldMapManager>();

            if (mapManager != null && mapManager.TryResolveMovePathForHero(this, targetPos, blockUnexploredFog: false,
                out List<Vector2Int> resolvedPath, out Vector2Int stopPos, out bool hasInteraction, out Vector2Int interactTile, out _))
            {
                if (resolvedPath != null && resolvedPath.Count > 1)
                {
                    StartCoroutine(MoveAlongPathCoroutine(resolvedPath, () =>
                    {
                        if (hasInteraction && !WasMovementInterrupted && gridPosition == stopPos)
                        {
                            FaceTile(interactTile);
                            mapManager.TriggerInteractionAtTile(interactTile);
                        }
                    }));
                }
                else if (hasInteraction && gridPosition == stopPos)
                {
                    FaceTile(interactTile);
                    mapManager.TriggerInteractionAtTile(interactTile);
                }
                return;
            }

            var path = _gridManager.FindPath(GridPosition, targetPos);
            if (path != null && path.Count > 1)
            {
                StartCoroutine(MoveAlongPathCoroutine(path, null));
            }
        }

        public void StopMovement()
        {
            if (_isMoving)
            {
                _stopMovementRequested = true;
            }
            StopWalkingAudio();
        }

        /// <summary>
        /// Immediately silences the looping hero walking/footstep audio.
        /// Safe to call from encounters, Town entry, or movement interruption.
        /// </summary>
        public void StopWalkingAudio()
        {
            if (HommClone.Audio.AudioManager.Instance != null)
            {
                HommClone.Audio.AudioManager.Instance.StopMoveSound();
            }
        }

        /// <summary>
        /// Replays an authoritative ordered tile path received from the active remote player
        /// without recomputing A* or revealing local Fog of War around the opponent's hero.
        /// </summary>
        public void ReplayRemotePath(List<Vector2Int> authoritativePath, float finalRemainingMp)
        {
            if (authoritativePath == null || authoritativePath.Count == 0) return;
            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();

            // Interrupt any in-progress lerp cleanly so consecutive moves or stop snaps are never dropped
            if (_isMoving)
            {
                StopAllCoroutines();
                _isMoving = false;
                if (HommClone.Audio.AudioManager.Instance != null)
                {
                    HommClone.Audio.AudioManager.Instance.StopMoveSound();
                }
            }

            if (authoritativePath.Count == 1 || _gridManager == null)
            {
                SnapToGridPosition(authoritativePath[authoritativePath.Count - 1]);
                if (Data != null)
                {
                    Data.currentMovementPoints = Mathf.Max(0f, finalRemainingMp);
                }
                WorldFogOfWarManager.Instance?.RefreshRemoteHeroVisibility(this);
                return;
            }

            if (gridPosition != authoritativePath[0])
            {
                SnapToGridPosition(authoritativePath[0]);
            }

            StartCoroutine(ReplayRemotePathCoroutine(authoritativePath, finalRemainingMp));
        }

        private IEnumerator ReplayRemotePathCoroutine(List<Vector2Int> authoritativePath, float finalRemainingMp)
        {
            _isMoving = true;
            _stopMovementRequested = false;
            HeroData data = Data;

            if (HommClone.Audio.AudioManager.Instance != null)
            {
                HommClone.Audio.AudioManager.Instance.PlayMoveSound();
            }

            WorldFogOfWarManager.Instance?.RefreshRemoteHeroVisibility(this);

            for (int i = 1; i < authoritativePath.Count; i++)
            {
                Vector2Int prevNode = gridPosition;
                Vector2Int node = authoritativePath[i];
                if (_gridManager != null && _gridManager.IsValidGridPosition(node) && data != null)
                {
                    bool isDiag = WorldGridManager.IsStepDiagonal(prevNode, node);
                    float stepCost = WorldGridManager.GetStepMovementCost(data, _gridManager.GetTileType(node), isDiag);
                    data.currentMovementPoints = Mathf.Max(0f, data.currentMovementPoints - stepCost);
                }

                Vector3 targetPos = _gridManager.GridToWorldPosition(node);
                targetPos.y += heightOffset;
                Vector3 startPos = transform.position;

                float elapsed = 0f;
                bool isDiagMove = WorldGridManager.IsStepDiagonal(prevNode, node);
                float duration = isDiagMove ? 0.19f : 0.14f;

                Vector3 dir = (targetPos - startPos).normalized;
                dir.y = 0f;
                if (dir != Vector3.zero)
                {
                    transform.rotation = Quaternion.LookRotation(dir);
                }

                while (elapsed < duration)
                {
                    transform.position = Vector3.Lerp(startPos, targetPos, elapsed / duration);
                    elapsed += Time.deltaTime;
                    yield return null;
                }

                transform.position = targetPos;
                gridPosition = node;
                if (data != null) data.worldPosition = node;

                // Only refresh remote hero visibility under local fog; never reveal fog for local player
                WorldFogOfWarManager.Instance?.RefreshRemoteHeroVisibility(this);
            }

            if (data != null)
            {
                data.currentMovementPoints = Mathf.Max(0f, finalRemainingMp);
            }

            if (HommClone.Audio.AudioManager.Instance != null)
            {
                HommClone.Audio.AudioManager.Instance.StopMoveSound();
            }

            _isMoving = false;
        }

        public IEnumerator MoveAlongPathCoroutine(List<Vector2Int> path, System.Action onComplete)
        {
            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();

            if (_isMoving || path == null || path.Count <= 1 || _gridManager == null)
            {
                onComplete?.Invoke();
                yield break;
            }

            _isMoving = true;
            _stopMovementRequested = false;
            HeroData data = Data;

            if (HommClone.Audio.AudioManager.Instance != null)
            {
                HommClone.Audio.AudioManager.Instance.PlayMoveSound();
            }

            int startIndex = (path[0] == gridPosition) ? 1 : 0;
            WorldMapManager cachedMapManager = WorldMapManager.Instance;
            if (cachedMapManager == null) cachedMapManager = FindFirstObjectByType<WorldMapManager>();

            for (int i = startIndex; i < path.Count; i++)
            {
                Vector2Int prevNode = gridPosition;
                Vector2Int node = path[i];
                if (!_gridManager.IsValidGridPosition(node) || !_gridManager.IsPassable(node)) break;
                if (cachedMapManager != null && cachedMapManager.IsSolidObjectTile(node))
                {
                    Debug.Log($"[WorldHero] Halted before solid object tile {node} to prevent pass-through.");
                    break;
                }

                float currentMP = data != null ? data.currentMovementPoints : 0f;
                bool isDiag = WorldGridManager.IsStepDiagonal(prevNode, node);
                float mpCost = WorldGridManager.GetStepMovementCost(data, _gridManager.GetTileType(node), isDiag);

                if (currentMP + 0.0001f < mpCost)
                {
                    Debug.Log($"[WorldHero] Stopped movement at tile {node}! Needed MP: {mpCost:F2}, Remaining MP: {currentMP:F2}");
                    break; // Strictly stop when Movement Points run out!
                }

                // Deduct Movement Points
                if (data != null)
                {
                    data.currentMovementPoints = Mathf.Max(0f, data.currentMovementPoints - mpCost);
                }

                Vector3 targetPos = _gridManager.GridToWorldPosition(node);
                targetPos.y += heightOffset;
                Vector3 startPos = transform.position;

                float elapsed = 0f;
                float duration = isDiag ? 0.19f : 0.14f; // Smooth HoMM V step travel speed

                Vector3 dir = (targetPos - startPos).normalized;
                dir.y = 0;
                if (dir != Vector3.zero)
                {
                    transform.rotation = Quaternion.LookRotation(dir);
                }

                while (elapsed < duration)
                {
                    transform.position = Vector3.Lerp(startPos, targetPos, elapsed / duration);
                    elapsed += Time.deltaTime;
                    yield return null;
                }

                transform.position = targetPos;
                gridPosition = node;
                if (data != null) data.worldPosition = node;

                var fog = WorldFogOfWarManager.Instance;
                if (fog != null) fog.RefreshFogOfWarIncremental(this);

                var net = Network.GameNetManager.Instance;
                bool isLocalTurn = net == null || net.IsMyTurn();
                bool isMyHero = net == null || net.LocalPlayerIndex == PlayerIndex;

                if (cachedMapManager == null) cachedMapManager = WorldMapManager.Instance;
                if (cachedMapManager == null) cachedMapManager = FindFirstObjectByType<WorldMapManager>();
                if (isLocalTurn && isMyHero && cachedMapManager != null && cachedMapManager.CheckTileEncounter(node))
                {
                    Debug.Log($"[WorldHero] Battle encounter triggered at step {node}! Stopping hero movement immediately.");
                    StopWalkingAudio();
                    _isMoving = false;
                    yield break;
                }

                if (Towns.UI.TownScreenUI.Instance != null && Towns.UI.TownScreenUI.Instance.IsOpen)
                {
                    StopWalkingAudio();
                    _isMoving = false;
                    yield break;
                }

                if (_stopMovementRequested)
                {
                    Debug.Log($"[WorldHero] Movement safely interrupted by player at tile {node}.");
                    StopWalkingAudio();
                    if (isLocalTurn && isMyHero && net != null && net.IsConnected && i < path.Count - 1)
                    {
                        float remainingMp = data != null ? data.currentMovementPoints : 0f;
                        net.BroadcastHeroMove(PlayerIndex, new List<Vector2Int> { gridPosition }, remainingMp);
                    }
                    break;
                }
            }

            StopWalkingAudio();

            _isMoving = false;
            onComplete?.Invoke();
        }
    }
}
