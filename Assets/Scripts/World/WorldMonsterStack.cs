using System.Collections.Generic;
using UnityEngine;
using HommClone.Creatures;

namespace HommClone.World
{
    /// <summary>
    /// Represents a stack of wild/neutral monsters standing on a World Map tile.
    /// Triggers a battle encounter when the WorldHero approaches or collides with it.
    /// </summary>
    public class WorldMonsterStack : MonoBehaviour
    {
        [Header("Monster Stack Data")]
        [SerializeField] private CreatureData creatureData;
        [SerializeField] private int count = 12;
        [SerializeField] private Vector2Int gridPosition = new Vector2Int(10, 10);

        [Header("Visuals")]
        [SerializeField] private float heightOffset = 0.4f;

        private WorldGridManager _gridManager;
        private bool _hasBuiltVisual;
        private CreatureData _builtVisualCreature;

        public CreatureData CreatureData => creatureData;
        public int Count => count;
        public Vector2Int GridPosition => gridPosition;

        private void OnEnable()
        {
            if (WorldEntityRegistry.Instance != null)
            {
                WorldEntityRegistry.Instance.RegisterMonster(this);
            }
        }

        private void OnDisable()
        {
            if (WorldEntityRegistry.Instance != null)
            {
                WorldEntityRegistry.Instance.UnregisterMonster(this);
            }
        }

        private void OnDestroy()
        {
            if (WorldEntityRegistry.Instance != null)
            {
                WorldEntityRegistry.Instance.UnregisterMonster(this);
            }
        }

        private void Start()
        {
            var reg = WorldEntityRegistry.GetOrCreateInstance();
            if (reg != null) reg.RegisterMonster(this);

            var manager = GameDataManager.GetOrCreateInstance();
            if (manager != null && manager.IsMonsterDefeated(gridPosition))
            {
                gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }

            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            SnapToGridPosition(gridPosition);

            if (!_hasBuiltVisual || _builtVisualCreature != creatureData || transform.Find("MonsterVisualRoot") == null)
            {
                CreateMonsterVisuals();
            }
            else
            {
                SetupFloatingBanner(ResolveCurrentLabelY());
                if (WorldFogOfWarManager.Instance != null)
                {
                    WorldFogOfWarManager.Instance.RefreshEntityVisibility(gameObject, gridPosition);
                }
            }
        }

        public void Initialize(CreatureData data, int count, Vector2Int pos)
        {
            this.creatureData = data;
            this.count = count;
            this.gridPosition = pos;

            var manager = GameDataManager.GetOrCreateInstance();
            if (manager != null && manager.IsMonsterDefeated(pos))
            {
                gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }

            SnapToGridPosition(pos);
            CreateMonsterVisuals();
        }

        public void SnapToGridPosition(Vector2Int pos)
        {
            gridPosition = pos;
            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            if (_gridManager != null)
            {
                Vector3 wPos = _gridManager.GridToWorldPosition(pos);
                wPos.y += heightOffset;
                transform.position = wPos;
            }
        }

        [ContextMenu("Generate Monster Stack Visuals")]
        public void CreateMonsterVisuals()
        {
            // Clear old visual children (preserving floating banner so TMP component can be updated cleanly)
            List<GameObject> childrenToDestroy = new List<GameObject>(transform.childCount);
            for (int i = 0; i < transform.childCount; i++)
            {
                Transform child = transform.GetChild(i);
                if (child != null && child.name != "MonsterFloatingBanner")
                {
                    childrenToDestroy.Add(child.gameObject);
                }
            }
            for (int i = 0; i < childrenToDestroy.Count; i++)
            {
                GameObject oldObj = childrenToDestroy[i];
                if (oldObj == null) continue;
                oldObj.SetActive(false);
                oldObj.transform.SetParent(null, false);
                if (Application.isPlaying) Destroy(oldObj);
                else DestroyImmediate(oldObj);
            }

            // Build real 3D creature visual (Custom Prefab -> ProceduralCreatureVisualBuilder -> Styled Fallback)
            // Seated flush on WalkableGroundY (+0.10f) by compensating for root heightOffset.
            float groundLocalY = WorldPropVisuals.WalkableGroundY - heightOffset;
            float facingYaw = ResolveFacingYaw();

            WorldPropVisuals.BuildMonsterVisual(
                transform,
                creatureData,
                count,
                out Bounds localVisualBounds,
                groundLocalY: groundLocalY,
                facingYawDeg: facingYaw);

            // Size root BoxCollider cleanly to fitted creature bounds for crisp left-click & right-click picking
            if (!TryGetComponent(out BoxCollider rootBox))
            {
                rootBox = gameObject.AddComponent<BoxCollider>();
            }
            float colW = Mathf.Clamp(localVisualBounds.size.x, 0.78f, 1.08f);
            float colH = Mathf.Clamp(localVisualBounds.size.y, 0.85f, 1.35f);
            float colD = Mathf.Clamp(localVisualBounds.size.z, 0.78f, 1.08f);
            rootBox.size = new Vector3(colW, colH, colD);
            rootBox.center = new Vector3(0f, groundLocalY + colH * 0.5f, 0f);

            // Anchor floating label cleanly above the creature's actual top bound (+0.20f clearance)
            float labelY = localVisualBounds.max.y + 0.20f;
            SetupFloatingBanner(labelY);

            _hasBuiltVisual = true;
            _builtVisualCreature = creatureData;

            if (WorldFogOfWarManager.Instance != null)
            {
                WorldFogOfWarManager.Instance.RefreshEntityVisibility(gameObject, gridPosition);
            }
        }

        private float ResolveFacingYaw()
        {
            // Default heroic 3/4 South-West diagonal facing the elevated camera
            const float defaultSwYaw = 205f;
            if (_gridManager == null) _gridManager = FindFirstObjectByType<WorldGridManager>();
            if (_gridManager == null) return defaultSwYaw;

            bool openN = _gridManager.IsPassable(new Vector2Int(gridPosition.x, gridPosition.y + 1));
            bool openS = _gridManager.IsPassable(new Vector2Int(gridPosition.x, gridPosition.y - 1));
            bool openE = _gridManager.IsPassable(new Vector2Int(gridPosition.x + 1, gridPosition.y));
            bool openW = _gridManager.IsPassable(new Vector2Int(gridPosition.x - 1, gridPosition.y));

            // Alcove throat framed on East & West -> check 2 tiles out to distinguish back wall from open approach
            if (!openE && !openW)
            {
                bool approachS = openS && _gridManager.IsPassable(new Vector2Int(gridPosition.x, gridPosition.y - 2));
                bool approachN = openN && _gridManager.IsPassable(new Vector2Int(gridPosition.x, gridPosition.y + 2));
                if (approachS && !approachN) return 198f;
                if (approachN && !approachS) return 22f;
                return defaultSwYaw;
            }

            // Alcove throat framed on North & South -> check 2 tiles out to distinguish back wall from open approach
            if (!openN && !openS)
            {
                bool approachW = openW && _gridManager.IsPassable(new Vector2Int(gridPosition.x - 2, gridPosition.y));
                bool approachE = openE && _gridManager.IsPassable(new Vector2Int(gridPosition.x + 2, gridPosition.y));
                if (approachW && !approachE) return 252f;
                if (approachE && !approachW) return 112f;
                return defaultSwYaw;
            }

            return defaultSwYaw;
        }

        private float ResolveCurrentLabelY()
        {
            Transform bannerTrans = transform.Find("MonsterFloatingBanner");
            if (bannerTrans != null) return bannerTrans.localPosition.y;
            return (WorldPropVisuals.WalkableGroundY - heightOffset) + 1.15f;
        }

        private void SetupFloatingBanner(float labelLocalY)
        {
            Transform bannerTrans = transform.Find("MonsterFloatingBanner");
            TMPro.TextMeshPro text = null;
            if (bannerTrans == null)
            {
                GameObject bannerObj = new GameObject("MonsterFloatingBanner");
                bannerObj.transform.SetParent(transform, false);
                bannerObj.transform.localPosition = new Vector3(0f, labelLocalY, 0f);
                text = bannerObj.AddComponent<TMPro.TextMeshPro>();
                text.fontSize = 2.6f;
                text.alignment = TMPro.TextAlignmentOptions.Center;
                text.color = new Color(1.00f, 0.94f, 0.78f, 1f);
            }
            else
            {
                bannerTrans.localPosition = new Vector3(0f, labelLocalY, 0f);
                bannerTrans.TryGetComponent<TMPro.TextMeshPro>(out text);
            }

            if (text != null)
            {
                text.fontSize = 2.6f;
                text.alignment = TMPro.TextAlignmentOptions.Center;
                text.textWrappingMode = TMPro.TextWrappingModes.NoWrap;
                text.overflowMode = TMPro.TextOverflowModes.Overflow;
                text.color = new Color(1.00f, 0.94f, 0.78f, 1f);
                // Display creature name only over World Map monster stacks (troop count/band stays on right-click card)
                string mName = creatureData != null ? creatureData.CreatureName : "Neutral Guard";
                text.text = $"<b>{mName}</b>";
                WorldPropVisuals.ApplyHighContrastWorldLabelStyle(text, outlineWidth: 0.32f);
            }
        }
    }
}
