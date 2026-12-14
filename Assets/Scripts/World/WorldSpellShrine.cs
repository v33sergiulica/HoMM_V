using UnityEngine;
using HommClone.Spells;
using HommClone.Grid;

namespace HommClone.World
{
    /// <summary>
    /// Represents a World Map Shrine of Magic structure.
    /// When visited by a Hero, teaches the designated Spell asset assigned in the Unity Inspector.
    /// </summary>
    public class WorldSpellShrine : MonoBehaviour
    {
        [Header("Shrine Configuration")]
        [SerializeField] private string shrineName = "Shrine of Magic";
        [SerializeField] private Spell spellToTeach;
        [SerializeField] private Vector2Int gridPosition;

        [Header("Visual Model")]
        [SerializeField] private Color particleGlowColor = new Color(0.3f, 0.7f, 1f);

        public string ShrineName => shrineName;
        public Spell SpellToTeach => spellToTeach;
        public Vector2Int GridPosition => gridPosition;

        private void OnEnable()
        {
            WorldEntityRegistry.Instance?.RegisterShrine(this);
        }

        private void OnDisable()
        {
            WorldEntityRegistry.Instance?.UnregisterShrine(this);
        }

        private void OnDestroy()
        {
            WorldEntityRegistry.Instance?.UnregisterShrine(this);
        }

        private void Start()
        {
            WorldEntityRegistry.GetOrCreateInstance()?.RegisterShrine(this);
            var grid = FindFirstObjectByType<WorldGridManager>();
            if (grid != null)
            {
                transform.position = grid.GetTileWorldPosition(gridPosition);
            }
            SetupShrineVisuals();
        }

        public void Initialize(Spell spell, Vector2Int pos, string name = "Shrine of Magic")
        {
            spellToTeach = spell;
            gridPosition = pos;
            shrineName = name;

            var grid = FindFirstObjectByType<WorldGridManager>();
            if (grid != null)
            {
                transform.position = grid.GetTileWorldPosition(gridPosition);
            }
            SetupShrineVisuals();
        }

        public bool Interact(HeroData hero)
        {
            if (hero == null)
            {
                var manager = GameDataManager.GetOrCreateInstance();
                if (manager != null) hero = manager.GetActiveHero();
            }

            if (hero == null) return false;

            if (spellToTeach == null)
            {
                Debug.LogWarning($"[WorldSpellShrine] Shrine at {gridPosition} has no Spell assigned in Inspector!");
                return false;
            }

            bool learnedNew = hero.TeachSpell(spellToTeach);
            Sprite resolvedIcon = SpellCatalog.ResolveSpellIcon(spellToTeach);
            Color schoolColor = (spellToTeach.School == MagicSchool.Light) ? new Color(1f, 0.85f, 0.3f) :
                                (spellToTeach.School == MagicSchool.Dark) ? new Color(0.75f, 0.45f, 1f) : new Color(1f, 0.35f, 0.35f);

            if (learnedNew)
            {
                Debug.Log($"[WorldSpellShrine] Hero '{hero.heroName}' visited Shrine and learned '{spellToTeach.SpellName}' [{spellToTeach.School}]!");
                UI.WorldNotificationUI.ShowNotification(
                    "SPELL LEARNED!",
                    $"<b>{hero.heroName}</b> learned <b>{spellToTeach.SpellName}</b> [{spellToTeach.School}]!",
                    icon: resolvedIcon,
                    accentColor: schoolColor
                );
            }
            else
            {
                Debug.Log($"[WorldSpellShrine] Hero '{hero.heroName}' already masters '{spellToTeach.SpellName}'.");
                UI.WorldNotificationUI.ShowNotification(
                    "SHRINE VISITED",
                    $"<b>{hero.heroName}</b> already masters <b>{spellToTeach.SpellName}</b>.",
                    icon: resolvedIcon,
                    accentColor: schoolColor * 0.7f
                );
            }

            return learnedNew;
        }

        private void SetupShrineVisuals()
        {
            CreateFallbackShrineModel();
        }

        private void CreateFallbackShrineModel()
        {
            Color schoolGlow = (spellToTeach != null) ?
                (spellToTeach.School == MagicSchool.Light ? new Color(1f, 0.88f, 0.30f) :
                 spellToTeach.School == MagicSchool.Dark ? new Color(0.72f, 0.32f, 1f) : new Color(0.28f, 0.85f, 1f))
                : particleGlowColor;

            // Remove old placeholder visual children (preserving floating banner) so spell school tint updates cleanly
            var toDestroy = new System.Collections.Generic.List<GameObject>();
            foreach (Transform child in transform)
            {
                if (child != null && child.name != "ShrineFloatingBanner")
                {
                    toDestroy.Add(child.gameObject);
                }
            }
            for (int i = 0; i < toDestroy.Count; i++)
            {
                toDestroy[i].SetActive(false);
                if (Application.isPlaying) Destroy(toDestroy[i]);
                else DestroyImmediate(toDestroy[i]);
            }

            WorldPropVisuals.BuildSpellShrineVisual(transform, schoolGlow, groundLocalY: WorldPropVisuals.WalkableGroundY);

            // Add main collider on root object if missing
            if (GetComponent<Collider>() == null)
            {
                var box = gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.8f, 0f);
                box.size = new Vector3(1.2f, 1.6f, 1.2f);
            }

            SetupFloatingBanner();
        }

        private void SetupFloatingBanner()
        {
            Transform bannerTrans = transform.Find("ShrineFloatingBanner");
            TMPro.TextMeshPro text = null;
            if (bannerTrans == null)
            {
                GameObject bannerObj = new GameObject("ShrineFloatingBanner");
                bannerObj.transform.SetParent(transform, false);
                bannerObj.transform.localPosition = new Vector3(0f, 1.6f, 0f);
                text = bannerObj.AddComponent<TMPro.TextMeshPro>();
                text.fontSize = 2.2f;
                text.alignment = TMPro.TextAlignmentOptions.Center;
                text.color = Color.white;
            }
            else
            {
                text = bannerTrans.GetComponent<TMPro.TextMeshPro>();
            }

            if (text != null)
            {
                string sName = spellToTeach != null ? spellToTeach.SpellName : "Arcane Spell";
                text.text = $"<b><color=#BB88FF>{shrineName}</color></b>\n<size=70%><color=#E0D0FF>({sName})</color></size>";
            }
        }
    }
}
