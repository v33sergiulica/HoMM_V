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

        private void Start()
        {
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
                if (HommClone.Audio.AudioManager.Instance != null)
                {
                    HommClone.Audio.AudioManager.Instance.StopMoveSound();
                }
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
            if (_isMoving)
            {
                _isMoving = false;
                if (HommClone.Audio.AudioManager.Instance != null)
                {
                    HommClone.Audio.AudioManager.Instance.StopMoveSound();
                }
            }
        }

        private void OnDestroy()
        {
            if (_isMoving)
            {
                _isMoving = false;
                if (HommClone.Audio.AudioManager.Instance != null)
                {
                    HommClone.Audio.AudioManager.Instance.StopMoveSound();
                }
            }
        }

        private void CreateHeroVisuals()
        {
            if (transform.Find("HeroDynamicModel") != null ||
                transform.Find("HeroPrefabModel") != null ||
                transform.Find("HeroSergeModel") != null)
            {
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

                // Disable any nested colliders so raycasts cleanly hit the root WorldHero CapsuleCollider
                foreach (Collider nestedCol in sergeInstance.GetComponentsInChildren<Collider>(true))
                {
                    nestedCol.enabled = false;
                }

                // Normalize model scale & align feet onto the tile surface cleanly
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

                        // Re-measure after scaling so feet rest right on the ground tile
                        Bounds scaledBounds = renderers[0].bounds;
                        for (int i = 1; i < renderers.Length; i++)
                        {
                            scaledBounds.Encapsulate(renderers[i].bounds);
                        }
                        float desiredMinWorldY = transform.position.y - heightOffset + 0.04f;
                        float deltaY = desiredMinWorldY - scaledBounds.min.y;
                        sergeInstance.transform.position += new Vector3(0f, deltaY, 0f);
                    }
                }

                // Subtle player-colored ground ring so P1 (Blue) and P2 (Crimson) stay distinguishable
                GameObject teamRing = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                teamRing.name = "HeroTeamRing";
                teamRing.transform.SetParent(transform, false);
                teamRing.transform.localScale = new Vector3(1.12f, 0.03f, 1.12f);
                teamRing.transform.localPosition = new Vector3(0f, -heightOffset + 0.03f, 0f);
                Collider ringCol = teamRing.GetComponent<Collider>();
                if (ringCol != null) Destroy(ringCol);

                Renderer ringRenderer = teamRing.GetComponent<Renderer>();
                Color teamColor = playerIndex == 1 ? new Color(0.22f, 0.55f, 0.95f) : new Color(0.92f, 0.24f, 0.24f);
                if (ringRenderer != null) MaterialUtils.SetRendererColor(ringRenderer, teamColor);

                EnsureRootRaycastCollider();
                return;
            }

            // 3. Fallback: Low-Poly Hero Avatar model (Mounted Knight / Hero Figure)
            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            body.name = "HeroDynamicModel";
            body.transform.SetParent(transform, false);
            body.transform.localScale = new Vector3(0.7f, 0.7f, 0.7f);
            body.transform.localPosition = new Vector3(0f, 0.35f, 0f);

            // Add head / banner for hero distinction
            GameObject head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            head.name = "HeroHead";
            head.transform.SetParent(body.transform, false);
            head.transform.localScale = new Vector3(0.75f, 0.75f, 0.75f);
            head.transform.localPosition = new Vector3(0f, 1.2f, 0f);

            EnsureRootRaycastCollider();

            Renderer rBody = body.GetComponent<Renderer>();
            Renderer rHead = head.GetComponent<Renderer>();
            Color heroColor = playerIndex == 1 ? new Color(0.2f, 0.55f, 0.95f) : new Color(0.95f, 0.25f, 0.25f);
            if (rBody != null) MaterialUtils.SetRendererColor(rBody, heroColor);
            if (rHead != null) MaterialUtils.SetRendererColor(rHead, new Color(0.95f, 0.85f, 0.3f));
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

        public void MoveTo(Vector2Int targetPos)
        {
            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            if (_gridManager != null)
            {
                var path = _gridManager.FindPath(GridPosition, targetPos);
                if (path != null && path.Count > 1)
                {
                    StartCoroutine(MoveAlongPathCoroutine(path, null));
                }
            }
        }

        public void StopMovement()
        {
            if (_isMoving)
            {
                _stopMovementRequested = true;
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
                Vector2Int node = authoritativePath[i];
                WorldTile tile = _gridManager != null ? _gridManager.GetTileAt(node) : null;
                if (tile != null && data != null)
                {
                    data.currentMovementPoints = Mathf.Max(0f, data.currentMovementPoints - tile.MovementCost);
                }

                Vector3 targetPos = _gridManager.GridToWorldPosition(node);
                targetPos.y += heightOffset;
                Vector3 startPos = transform.position;

                float elapsed = 0f;
                const float duration = 0.25f;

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

            for (int i = startIndex; i < path.Count; i++)
            {
                Vector2Int node = path[i];
                WorldTile tile = _gridManager.GetTileAt(node);
                if (tile == null || !tile.IsPassable) break;

                float currentMP = data != null ? data.currentMovementPoints : 0f;
                float mpCost = tile.MovementCost;

                if (currentMP < mpCost)
                {
                    Debug.Log($"[WorldHero] Stopped movement at tile {node}! Needed MP: {mpCost:F1}, Remaining MP: {currentMP:F1}");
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
                float duration = 0.25f; // Step travel speed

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
                if (fog != null) fog.RefreshFogOfWar();

                var net = Network.GameNetManager.Instance;
                bool isLocalTurn = net == null || net.IsMyTurn();
                bool isMyHero = net == null || net.LocalPlayerIndex == PlayerIndex;

                var mapManager = FindFirstObjectByType<WorldMapManager>();
                if (isLocalTurn && isMyHero && mapManager != null && mapManager.CheckTileEncounter(node))
                {
                    Debug.Log($"[WorldHero] Battle encounter triggered at step {node}! Stopping hero movement immediately.");
                    if (HommClone.Audio.AudioManager.Instance != null)
                    {
                        HommClone.Audio.AudioManager.Instance.StopMoveSound();
                    }
                    _isMoving = false;
                    yield break;
                }

                if (_stopMovementRequested)
                {
                    Debug.Log($"[WorldHero] Movement safely interrupted by player at tile {node}.");
                    if (HommClone.Audio.AudioManager.Instance != null)
                    {
                        HommClone.Audio.AudioManager.Instance.StopMoveSound();
                    }
                    if (isLocalTurn && isMyHero && net != null && net.IsConnected && i < path.Count - 1)
                    {
                        float remainingMp = data != null ? data.currentMovementPoints : 0f;
                        net.BroadcastHeroMove(PlayerIndex, new List<Vector2Int> { gridPosition }, remainingMp);
                    }
                    break;
                }
            }

            if (HommClone.Audio.AudioManager.Instance != null)
            {
                HommClone.Audio.AudioManager.Instance.StopMoveSound();
            }

            _isMoving = false;
            onComplete?.Invoke();
        }
    }
}
