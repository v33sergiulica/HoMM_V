using System.Collections.Generic;
using UnityEngine;
using HommClone.Artifacts;

namespace HommClone.World
{
    /// <summary>
    /// Adventure-map Artifact pickup backed by ArtifactCatalog.
    /// Grants the artifact into the visiting hero's empty equipment slot (or backpack)
    /// and persists collection state in GameDataManager.collectedArtifacts.
    /// </summary>
    public class WorldArtifactPickable : MonoBehaviour
    {
        [Header("Artifact Configuration")]
        [SerializeField] private string artifactId = "amulet_life";
        [SerializeField] private Vector2Int gridPosition;

        private ArtifactData _resolvedData;
        private bool _hasBuiltVisual;

        public string ArtifactId => artifactId;
        public Vector2Int GridPosition => gridPosition;

        public ArtifactData ArtifactData
        {
            get
            {
                if (_resolvedData == null && !string.IsNullOrEmpty(artifactId))
                {
                    _resolvedData = ArtifactCatalog.GetArtifactById(artifactId);
                }
                return _resolvedData;
            }
        }

        private void OnEnable()
        {
            WorldEntityRegistry.Instance?.RegisterArtifact(this);
        }

        private void OnDisable()
        {
            WorldEntityRegistry.Instance?.UnregisterArtifact(this);
        }

        private void OnDestroy()
        {
            WorldEntityRegistry.Instance?.UnregisterArtifact(this);
        }

        private void Start()
        {
            WorldEntityRegistry.GetOrCreateInstance()?.RegisterArtifact(this);
            var gdm = GameDataManager.GetOrCreateInstance();
            if (gdm != null && gdm.IsArtifactCollected(gridPosition))
            {
                gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }

            var grid = FindFirstObjectByType<WorldGridManager>();
            if (grid != null)
            {
                transform.position = grid.GetTileWorldPosition(gridPosition);
            }

            SetupVisuals();
        }

        public void Initialize(string id, Vector2Int pos)
        {
            artifactId = string.IsNullOrEmpty(id) ? "amulet_life" : id;
            gridPosition = pos;
            _resolvedData = ArtifactCatalog.GetArtifactById(artifactId);

            var gdm = GameDataManager.GetOrCreateInstance();
            if (gdm != null && gdm.IsArtifactCollected(gridPosition))
            {
                gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(gameObject);
                else DestroyImmediate(gameObject);
                return;
            }

            var grid = FindFirstObjectByType<WorldGridManager>();
            if (grid != null)
            {
                transform.position = grid.GetTileWorldPosition(gridPosition);
            }

            SetupVisuals();
        }

        public void Collect(HeroData hero)
        {
            var gdm = GameDataManager.GetOrCreateInstance();
            if (gdm != null)
            {
                gdm.MarkArtifactCollected(gridPosition);
                if (hero == null) hero = gdm.GetActiveHero();
            }

            ArtifactData template = ArtifactData;
            if (template == null)
            {
                var all = ArtifactCatalog.GetAllArtifacts();
                if (all != null && all.Count > 0) template = all[0];
            }

            if (template != null && hero != null)
            {
                ArtifactData granted = template.Clone();
                bool autoEquipped = false;
                if (hero.GetEquippedInSlot(granted.slotType) == null)
                {
                    hero.EquipArtifact(granted);
                    autoEquipped = true;
                }
                else
                {
                    if (hero.backpack == null) hero.backpack = new List<ArtifactData>();
                    hero.backpack.Add(granted);
                }

                string actionStr = autoEquipped ? "equipped" : "stored in backpack";
                Color rarityColor = GetRarityColor(granted.rarity);

                if (HommClone.Audio.AudioManager.Instance != null)
                {
                    HommClone.Audio.AudioManager.Instance.PlayNotificationSound();
                }

                UI.WorldNotificationUI.ShowNotification(
                    "ARTIFACT CLAIMED!",
                    $"<b>{hero.heroName}</b> claimed <b>{granted.name}</b> ({granted.rarity}, {actionStr}).\n{granted.description}",
                    accentColor: rarityColor
                );
                Debug.Log($"[WorldArtifactPickable] Hero '{hero.heroName}' claimed artifact '{granted.id}' ({actionStr}) at {gridPosition}.");
            }

            WorldMapManager.Instance?.UpdateUI();

            gameObject.SetActive(false);
            Destroy(gameObject);
        }

        public static Color GetRarityColor(ArtifactRarity rarity)
        {
            switch (rarity)
            {
                case ArtifactRarity.Relic: return new Color(1.00f, 0.56f, 0.20f, 1f);
                case ArtifactRarity.Major: return new Color(0.76f, 0.48f, 1.00f, 1f);
                default: return new Color(0.36f, 0.84f, 1.00f, 1f);
            }
        }

        private void SetupVisuals()
        {
            if (GetComponent<Collider>() == null)
            {
                var box = gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.55f, 0f);
                box.size = new Vector3(0.95f, 1.10f, 0.95f);
            }

            if (_hasBuiltVisual && transform.Find("ArtifactVisualRoot") != null)
            {
                SetupFloatingBanner();
                return;
            }

            List<GameObject> oldVisuals = new List<GameObject>();
            foreach (Transform child in transform)
            {
                if (child != null && child.name != "ArtifactFloatingBanner")
                {
                    oldVisuals.Add(child.gameObject);
                }
            }
            for (int i = 0; i < oldVisuals.Count; i++)
            {
                oldVisuals[i].SetActive(false);
                if (Application.isPlaying) Destroy(oldVisuals[i]);
                else DestroyImmediate(oldVisuals[i]);
            }

            ArtifactRarity rarity = ArtifactData != null ? ArtifactData.rarity : ArtifactRarity.Common;
            WorldPropVisuals.BuildArtifactVisual(transform, rarity, groundLocalY: WorldPropVisuals.WalkableGroundY);
            _hasBuiltVisual = true;

            SetupFloatingBanner();
        }

        private void SetupFloatingBanner()
        {
            Transform bannerTrans = transform.Find("ArtifactFloatingBanner");
            TMPro.TextMeshPro text = null;
            if (bannerTrans == null)
            {
                GameObject bannerObj = new GameObject("ArtifactFloatingBanner");
                bannerObj.transform.SetParent(transform, false);
                bannerObj.transform.localPosition = new Vector3(0f, 1.25f, 0f);
                text = bannerObj.AddComponent<TMPro.TextMeshPro>();
                text.fontSize = 2.0f;
                text.alignment = TMPro.TextAlignmentOptions.Center;
                text.color = Color.white;
            }
            else
            {
                text = bannerTrans.GetComponent<TMPro.TextMeshPro>();
            }

            if (text != null)
            {
                ArtifactData data = ArtifactData;
                string aName = data != null ? data.name : "Ancient Artifact";
                string hex = data != null
                    ? (data.rarity == ArtifactRarity.Relic ? "#FF9944" : (data.rarity == ArtifactRarity.Major ? "#CC88FF" : "#66DDFF"))
                    : "#66DDFF";
                text.text = $"<b><color={hex}>{aName}</color></b>";
            }
        }
    }
}
