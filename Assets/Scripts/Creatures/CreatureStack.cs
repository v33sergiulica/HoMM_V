using UnityEngine;
using UnityEngine.Rendering;
using System.Collections.Generic;
using HommClone.Grid;
using HommClone.World;
using TMPro;
using HommClone.Spells;
using HommClone.Combat.Sync;

namespace HommClone.Creatures
{
    /// <summary>
    /// Represents a dynamic stack of similar creatures standing on a grid coordinate.
    /// Manages combat states, health pools, movement paths, and action animations.
    /// </summary>
    public partial class CreatureStack : MonoBehaviour, Turns.ITimelineParticipant
    {
        [Header("Creature Configuration")]
        [SerializeField] private CreatureData creatureData;
        
        [Header("Stack Dynamic Stats")]
        [SerializeField] private int count = 1;
        [SerializeField] private int currentHealth; // Health of the top-most (injured) creature in the stack
        [SerializeField] private int currentAmmo;
        [SerializeField] private int currentMana;
        [SerializeField] private float atb = 0f;
        [SerializeField] private Vector2Int gridPosition;
        [SerializeField] private int playerIndex = 1; // 1 for Player 1, 2 for Player 2
        [SerializeField] private int baseMorale = 0;
        [SerializeField] private int baseLuck = 0;

        private bool _useCinematicCameraForCurrentAttack = false;
        private bool _hasRolledCameraThisAction = false;
        private int _moraleModifier = 0;
        private int _luckModifier = 0;

        private float _initiativeModifier = 0f;

        private const int IgnoreRaycastLayer = 2;
        private static Material _sharedTeamRingMatP1;
        private static Material _sharedTeamRingMatP2;
        private static Material _sharedBadgeBgMatP1;
        private static Material _sharedBadgeBgMatP2;
        private static readonly List<CreatureStack> _allBattleStacks = new List<CreatureStack>();
        private static Texture2D _sharedBadgePillTexP1;
        private static Texture2D _sharedBadgePillTexP2;
        private static Material _sharedBadgeTextSourceMat;
        private static Material _sharedBadgeTextMat;

        private Transform _stackBadgeBgTransform;
        private float _badgeGroundLocalY = -0.50f;
        private Transform _visualModelTransform;
        private Vector3 _visualBaseLocalPos = Vector3.zero;
        private Renderer[] _cachedVisualRenderers;
        private UnitAnimationDriver _animationDriver;
        private MaterialPropertyBlock _hitFlashBlock;
        private Coroutine _hitFeedbackCoroutine;
        private Coroutine _deathHideCoroutine;
        private float _bodyGoneAt;
        private int _activeAnimationCount = 0;

        public bool IsAnimating { get; private set; }
        public UnitAnimationDriver AnimationDriver => _animationDriver;

        private void OnEnable()
        {
            if (!_allBattleStacks.Contains(this))
            {
                _allBattleStacks.Add(this);
            }
        }

        private void OnDisable()
        {
            _allBattleStacks.Remove(this);
        }

        private UnitAnimationDriver EnsureAnimationDriver()
        {
            if (_animationDriver == null)
            {
                if (!TryGetComponent<UnitAnimationDriver>(out _animationDriver))
                {
                    _animationDriver = gameObject.AddComponent<UnitAnimationDriver>();
                }
            }
            return _animationDriver;
        }

        [Header("Visual Components")]
        [SerializeField] private TextMeshPro stackSizeText;

        // ITimelineParticipant implementations
        public string Name => creatureData != null ? creatureData.CreatureName : gameObject.name;
        public Sprite Icon => creatureData != null ? creatureData.Icon : null;
        public float ATB { get => atb; set => atb = value; }
        public float Initiative => GetInitiativeFrom(InitiativeBeforeControl);

        /// <summary>
        /// What Morale and a Puppet Master make of an Initiative that all other effects are already part of.
        /// </summary>
        public float GetInitiativeFrom(float initiative)
        {
            ActiveStatusEffect control = activeEffects.Count > 0 ? FindEffect(ControlEffect) : null;
            initiative = AddSteadyMorale(initiative);
            return control == null ? initiative : CombatRules.GetControlledInitiative(initiative, control.amount);
        }

        /// <summary>
        /// Morale is part of the Initiative in balanced battles only. In others it is a chance.
        /// </summary>
        public float AddSteadyMorale(float initiative) => IsBalancedBattle ? CombatRules.AddSteadyMorale(initiative, Morale) : initiative;

        /// <summary>
        /// Initiative the stack would have without its Morale and a Puppet Master, which other effects are measured by.
        /// </summary>
        public float InitiativeBeforeControl => Mathf.Max(1f, UnlimitedInitiative);

        /// <summary>
        /// Initiative before its lower limit of 1, so that effects can be taken off again.
        /// </summary>
        public float UnlimitedInitiative => (creatureData != null ? creatureData.Initiative : 10f) + _initiativeModifier;
        public void AddInitiativeModifier(float amount) => _initiativeModifier += amount;
        public bool IsHero => false;

        /// <summary>
        /// Initiative the stack would have without an effect it may be under.
        /// </summary>
        public float GetInitiativeWithout(string effectName)
        {
            ActiveStatusEffect effect = FindEffect(effectName);
            if (effect == null) return InitiativeBeforeControl;
            return Mathf.Max(1f, UnlimitedInitiative - effect.initiativeChange);
        }

        // Getters & Setters
        public CreatureData Data => creatureData;
        public int Count => count;
        public int CurrentHealth => currentHealth;
        public int CurrentAmmo => currentAmmo;
        public int CurrentMana => currentMana;
        public Vector2Int GridPosition => gridPosition;
        public int PlayerIndex => playerIndex;
        public bool IsDead => count <= 0;

        private static readonly List<Spell> EmptySpellList = new List<Spell>(0);
        private readonly List<CreatureSpellEntry> _resolvedCasterEntries = new List<CreatureSpellEntry>();
        private readonly List<Spell> _resolvedCasterSpells = new List<Spell>();
        private CreatureData _cachedSpellSourceData;

        public int MaxMana => creatureData != null && !IsPhantom ? creatureData.MaxMana : 0;

        public List<Spell> Spells
        {
            get
            {
                EnsureCasterSpellsResolved();
                return _resolvedCasterSpells.Count > 0 ? _resolvedCasterSpells : EmptySpellList;
            }
        }

        public bool IsSpellCaster => MaxMana > 0 && Spells.Count > 0;

        public bool KnowsSpell(Spell spell)
        {
            return SpellCatalog.ContainsSameSpell(Spells, spell);
        }

        public SpellMastery GetMasteryForSpell(Spell spell)
        {
            if (spell == null) return SpellMastery.None;
            EnsureCasterSpellsResolved();
            for (int i = 0; i < _resolvedCasterEntries.Count; i++)
            {
                if (SpellCatalog.SameSpell(_resolvedCasterEntries[i].spell, spell))
                {
                    return _resolvedCasterEntries[i].mastery;
                }
            }

            CasterAbility casterAbility = GetAbility<CasterAbility>();
            return casterAbility != null ? casterAbility.Mastery : SpellCatalog.DefaultCreatureMastery;
        }

        private void EnsureCasterSpellsResolved()
        {
            if (ReferenceEquals(_cachedSpellSourceData, creatureData) &&
                (_resolvedCasterEntries.Count > 0 || creatureData == null || (creatureData.MaxMana <= 0 && !HasAbility<CasterAbility>())))
            {
                return;
            }

            _cachedSpellSourceData = creatureData;
            _resolvedCasterEntries.Clear();
            _resolvedCasterSpells.Clear();

            if (creatureData == null) return;

            bool hasInnate = false;
            var innate = creatureData.InnateSpells;
            if (innate != null && innate.Count > 0)
            {
                for (int i = 0; i < innate.Count; i++)
                {
                    Spell raw = innate[i].spell;
                    if (raw == null) continue;
                    Spell canonical = SpellCatalog.Canonicalize(raw);
                    if (canonical != null && !SpellCatalog.ContainsSameSpell(_resolvedCasterSpells, canonical))
                    {
                        _resolvedCasterEntries.Add(new CreatureSpellEntry(canonical, innate[i].mastery));
                        _resolvedCasterSpells.Add(canonical);
                        hasInnate = true;
                    }
                }
            }

            if (!hasInnate && (creatureData.MaxMana > 0 || HasAbility<CasterAbility>()))
            {
                List<CreatureSpellEntry> fallbacks = SpellCatalog.GetFallbackCreatureCasterSpells(creatureData);
                for (int i = 0; i < fallbacks.Count; i++)
                {
                    Spell canonical = SpellCatalog.Canonicalize(fallbacks[i].spell);
                    if (canonical != null && !SpellCatalog.ContainsSameSpell(_resolvedCasterSpells, canonical))
                    {
                        _resolvedCasterEntries.Add(new CreatureSpellEntry(canonical, fallbacks[i].mastery));
                        _resolvedCasterSpells.Add(canonical);
                    }
                }
            }
        }

        /// <summary>
        /// Initializer for instantiating or assigning stack parameters.
        /// </summary>
        public void Initialize(CreatureData data, int initialCount, int pIndex, Vector2Int position)
        {
            creatureData = data;
            count = initialCount;
            playerIndex = pIndex;
            gridPosition = position;
            _startingCount = initialCount;

            ResetSummoningState();
            if (creatureData != null)
            {
                currentHealth = creatureData.MaxHealth;
                currentAmmo = creatureData.MaxAmmo;
                currentMana = creatureData.MaxMana;
            }
            _cachedSpellSourceData = null;
            _resolvedCasterEntries.Clear();
            _resolvedCasterSpells.Clear();

            _attackBonus = 0;
            _defenseBonus = 0;
            _speedModifier = 0;
            _moraleModifier = 0;
            _luckModifier = 0;
            _hasDefendedBonus = false;
            _hasMoved = false;
            _hasRaidedMana = false;
            _bonusHealth = 0;
            _retaliationsSinceTurn = 0;
            _returnPath = null;
            _entanglers.Clear();
            ResetAbilityState();
            ResetSpellState();
            // Agility starts the battle as if the stack had just walked as far as it can
            _tilesWalked = CombatAbilities.Has(CombatAbility.Agility) ? Speed : 0;
            activeEffects.Clear();

            ApplyHeroModifiers();

            SnapToGridPosition();
            UpdateVisualLabels();
            CreateDynamicModel();
        }

        public void ApplyHeroModifiers(HeroData overrideHero = null)
        {
            _attackBonus = 0;
            _defenseBonus = 0;
            _moraleModifier = 0;
            _luckModifier = 0;
            if (IsObject) return;

            var manager = GameDataManager.Instance;
            HeroData hero = overrideHero;
            if (hero == null && manager != null)
            {
                if (manager.isPvPBattle)
                {
                    hero = (playerIndex == 1) ? manager.player1Hero : manager.player2Hero;
                }
                else
                {
                    hero = (playerIndex == 1) ? manager.GetActiveHero() : null;
                }
            }

            if (hero != null)
            {
                var mods = Heroes.HeroBattleModifiers.FromHero(hero);
                _attackBonus += mods.attackBonus;
                _defenseBonus += mods.defenseBonus;
                _moraleModifier += mods.moraleBonus;
                _luckModifier += mods.luckBonus;

                Debug.Log($"[HeroBattleModifiers] Applied Hero Mods from '{hero.heroName}' to {gameObject.name} (P{playerIndex}): +{mods.attackBonus} Att, +{mods.defenseBonus} Def, +{mods.moraleBonus} Morale, +{mods.luckBonus} Luck");
            }
        }

        public void CreateDynamicModel()
        {
            if (creatureData == null) return;

            if (_hitFeedbackCoroutine != null)
            {
                StopCoroutine(_hitFeedbackCoroutine);
                _hitFeedbackCoroutine = null;
                ClearHitFlashPropertyBlocks();
            }

            float expectedRootY = GetExpectedStackWorldY();
            float localGroundY = Tile.ArenaGroundSurfaceY - expectedRootY;
            _badgeGroundLocalY = localGroundY;

            // Remove old player base if it exists
            Transform oldBase = transform.Find("PlayerBase");
            if (oldBase != null)
            {
                oldBase.name = "PlayerBase_Old";
                oldBase.gameObject.SetActive(false);
                if (Application.isPlaying)
                {
                    Destroy(oldBase.gameObject);
                }
                else
                {
                    DestroyImmediate(oldBase.gameObject);
                }
            }

            // Spawn a collider-free hollow team identification ring grounded cleanly at Y = +0.516f
            GameObject baseObj = new GameObject("PlayerBase");
            baseObj.layer = IgnoreRaycastLayer;
            baseObj.transform.SetParent(transform, false);
            baseObj.transform.localPosition = new Vector3(0f, localGroundY + 0.016f, 0f);
            baseObj.transform.localRotation = Quaternion.identity;

            float ringScaleXZ = IsLarge ? 1.36f : 0.66f;
            baseObj.transform.localScale = new Vector3(ringScaleXZ, 1f, ringScaleXZ);

            MeshFilter baseFilter = baseObj.AddComponent<MeshFilter>();
            baseFilter.sharedMesh = WorldHero.GetSharedHollowTeamRingMesh();

            MeshRenderer baseRenderer = baseObj.AddComponent<MeshRenderer>();
            baseRenderer.sharedMaterial = GetSharedTeamRingMaterial(playerIndex);
            baseRenderer.shadowCastingMode = ShadowCastingMode.Off;
            baseRenderer.receiveShadows = false;
            baseObj.SetActive(!IsDead);

            // Remove old visual child if it exists
            Transform oldVisual = transform.Find("VisualModel");
            if (oldVisual != null)
            {
                oldVisual.name = "VisualModel_Old";
                oldVisual.gameObject.SetActive(false);
                if (Application.isPlaying)
                {
                    Destroy(oldVisual.gameObject);
                }
                else
                {
                    DestroyImmediate(oldVisual.gameObject);
                }
            }

            // Disable base MeshRenderer (e.g. the default placeholder cube on the prefab root)
            var rootRenderer = GetComponent<MeshRenderer>();
            if (rootRenderer != null)
            {
                rootRenderer.enabled = false;
            }

            GameObject visualObj = null;
            float visualHeight = 1.10f;
            _visualBaseLocalPos = Vector3.zero;

            // 1. Custom visual prefab always takes priority (e.g. PeasantMesh.prefab)
            if (creatureData.Prefab != null)
            {
                visualObj = Instantiate(creatureData.Prefab, transform);
                visualObj.name = "VisualModel";
                visualObj.transform.localPosition = Vector3.zero;
                visualObj.transform.localRotation = Quaternion.identity;

                // Adjust scale if needed, e.g. based on tier (safe up to Tier 8)
                float scaleMod = 1f + (Mathf.Clamp(creatureData.Tier, 1, 8) - 1) * 0.1f;
                visualObj.transform.localScale = Vector3.one * scaleMod;

                // Strip nested colliders so only root BoxCollider receives hover/click raycasts
                Collider[] nestedCols = visualObj.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < nestedCols.Length; i++)
                {
                    if (nestedCols[i] == null) continue;
                    nestedCols[i].enabled = false;
                    if (Application.isPlaying) Destroy(nestedCols[i]);
                    else DestroyImmediate(nestedCols[i]);
                }

                visualHeight = MeasureVisualHeightAboveGround(visualObj, localGroundY, 1.05f);
            }
            else
            {
                // 2. Procedural Haven & Necropolis low-poly silhouette builder (fallback when Prefab == null)
                GameObject visualModelRoot = new GameObject("VisualModel");
                visualModelRoot.transform.SetParent(transform, false);
                visualModelRoot.transform.localPosition = new Vector3(0f, localGroundY, 0f);
                visualModelRoot.transform.localRotation = Quaternion.identity;
                visualModelRoot.transform.localScale = Vector3.one;

                if (ProceduralCreatureVisualBuilder.TryBuildVisual(creatureData, visualModelRoot.transform, out float proceduralHeight))
                {
                    ProceduralCreatureVisualBuilder.MergeParts(creatureData, visualModelRoot.transform);
                    visualObj = visualModelRoot;
                    _visualBaseLocalPos = new Vector3(0f, localGroundY, 0f);
                    visualHeight = proceduralHeight;
                }
                else
                {
                    // 3. Generic primitive fallback for non-Haven / non-Necropolis factions without custom prefabs
                    visualModelRoot.name = "VisualModel_Unused";
                    visualModelRoot.SetActive(false);
                    if (Application.isPlaying) Destroy(visualModelRoot);
                    else DestroyImmediate(visualModelRoot);

                    PrimitiveType primitive = PrimitiveType.Cube;
                    Vector3 modelScale = Vector3.one;

                    switch (creatureData.Tier)
                    {
                        case 1:
                            primitive = PrimitiveType.Cube;
                            modelScale = new Vector3(0.6f, 0.6f, 0.6f);
                            break;
                        case 2:
                            primitive = PrimitiveType.Cylinder;
                            modelScale = new Vector3(0.6f, 0.4f, 0.6f);
                            break;
                        case 3:
                            primitive = PrimitiveType.Capsule;
                            modelScale = new Vector3(0.6f, 0.5f, 0.6f);
                            break;
                        case 4:
                            primitive = PrimitiveType.Sphere;
                            modelScale = new Vector3(0.7f, 0.7f, 0.7f);
                            break;
                        case 5:
                            primitive = PrimitiveType.Cube;
                            modelScale = new Vector3(0.8f, 0.8f, 0.8f);
                            break;
                        case 6:
                            primitive = PrimitiveType.Cylinder;
                            modelScale = new Vector3(0.8f, 0.7f, 0.8f);
                            break;
                        case 7:
                        default:
                            primitive = PrimitiveType.Capsule;
                            modelScale = new Vector3(1.0f, 0.8f, 1.0f);
                            break;
                    }

                    visualObj = GameObject.CreatePrimitive(primitive);
                    visualObj.name = "VisualModel";
                    visualObj.transform.SetParent(transform, false);

                    // Destroy the collider of the primitive child so it doesn't block raycasting of the main collider
                    var primitiveCollider = visualObj.GetComponent<Collider>();
                    if (primitiveCollider != null)
                    {
                        if (Application.isPlaying)
                        {
                            Destroy(primitiveCollider);
                        }
                        else
                        {
                            DestroyImmediate(primitiveCollider);
                        }
                    }

                    float primHeight = (primitive == PrimitiveType.Cylinder || primitive == PrimitiveType.Capsule)
                        ? modelScale.y * 2f
                        : modelScale.y;
                    _visualBaseLocalPos = new Vector3(0f, localGroundY + primHeight * 0.5f, 0f);
                    visualObj.transform.localPosition = _visualBaseLocalPos;
                    visualObj.transform.localScale = modelScale;
                    visualHeight = primHeight;

                    // Set color based on faction
                    Color factionColor = Color.white;
                    switch (creatureData.FactionType)
                    {
                        case Faction.Haven:
                            factionColor = new Color(0.95f, 0.9f, 0.7f); // Pale Gold / White
                            break;
                        case Faction.Inferno:
                            factionColor = new Color(0.85f, 0.15f, 0.05f); // Fiery Red
                            break;
                        case Faction.Necropolis:
                            factionColor = new Color(0.35f, 0.35f, 0.35f); // Grave Grey / Greenish
                            break;
                        case Faction.Academy:
                            factionColor = new Color(0.6f, 0.2f, 0.8f); // Violet Purple
                            break;
                        case Faction.Sylvan:
                            factionColor = new Color(0.1f, 0.7f, 0.2f); // Forest Green
                            break;
                        case Faction.Dungeon:
                            factionColor = new Color(0.15f, 0.05f, 0.25f); // Indigo Black
                            break;
                        case Faction.Fortress:
                            factionColor = new Color(0.55f, 0.3f, 0.2f); // Brick Red / Bronze
                            break;
                        case Faction.Stronghold:
                            factionColor = new Color(0.8f, 0.55f, 0.25f); // Desert Sandy Gold
                            break;
                        case Faction.Neutrals:
                            factionColor = new Color(0.5f, 0.55f, 0.6f); // Steel Blue Grey
                            break;
                    }

                    var renderer = visualObj.GetComponent<MeshRenderer>();
                    if (renderer != null)
                    {
                        MaterialUtils.SetRendererColor(renderer, factionColor);
                    }
                }
            }

            _visualModelTransform = (visualObj != null) ? visualObj.transform : null;
            _cachedVisualRenderers = (visualObj != null) ? visualObj.GetComponentsInChildren<Renderer>(true) : null;
            if (visualObj != null)
            {
                visualObj.SetActive(!IsDead);
            }
            EnsureAnimationDriver().RefreshAnimator(_visualModelTransform);

            // Fit root BoxCollider cleanly to 1x1 vs 2x2 footprint and visual height
            BoxCollider boxCol = GetComponent<BoxCollider>();
            if (boxCol != null)
            {
                float footprintXZ = IsLarge ? 1.74f : 0.84f;
                float colliderH = Mathf.Clamp(visualHeight, 0.75f, 2.25f);
                boxCol.size = new Vector3(footprintXZ, colliderH, footprintXZ);
                boxCol.center = new Vector3(0f, localGroundY + colliderH * 0.5f, 0f);
            }

            // Position and style stackSizeText cleanly directly over the unit's bottom team ring rim
            if (stackSizeText != null)
            {
                stackSizeText.color = Color.white;
                stackSizeText.fontStyle = FontStyles.Bold;
                stackSizeText.fontSize = 3.65f;
                stackSizeText.extraPadding = true;
                stackSizeText.alignment = TextAlignmentOptions.Center;
                stackSizeText.textWrappingMode = TextWrappingModes.NoWrap;
                stackSizeText.overflowMode = TextOverflowModes.Overflow;
                stackSizeText.transform.localPosition = new Vector3(0f, _badgeGroundLocalY + 0.24f, 0f);
                stackSizeText.gameObject.SetActive(!IsDead);

                ConfigureStackBadgeTextMaterial();
                EnsureStackBadgeBackground();
                UpdateVisualLabels();

                Camera cam = Camera.main;
                if (cam != null)
                {
                    UpdateStackBadgeBillboard(cam);
                }
            }
        }

        private void ConfigureStackBadgeTextMaterial()
        {
            if (stackSizeText == null) return;

            Material baseMat = stackSizeText.fontSharedMaterial;
            if (baseMat != null && baseMat != _sharedBadgeTextMat)
            {
                if (_sharedBadgeTextMat == null || _sharedBadgeTextSourceMat != baseMat)
                {
                    _sharedBadgeTextSourceMat = baseMat;
                    _sharedBadgeTextMat = new Material(baseMat)
                    {
                        name = "Mat_StackBadgeTMP_CrispWhite",
                        renderQueue = 3085
                    };

                    if (_sharedBadgeTextMat.HasProperty(ShaderUtilities.ID_FaceColor))
                    {
                        _sharedBadgeTextMat.SetColor(ShaderUtilities.ID_FaceColor, Color.white);
                    }
                    if (_sharedBadgeTextMat.HasProperty(ShaderUtilities.ID_OutlineWidth))
                    {
                        _sharedBadgeTextMat.EnableKeyword("OUTLINE_ON");
                        _sharedBadgeTextMat.SetFloat(ShaderUtilities.ID_OutlineWidth, 0.28f);
                    }
                    if (_sharedBadgeTextMat.HasProperty(ShaderUtilities.ID_OutlineColor))
                    {
                        _sharedBadgeTextMat.SetColor(ShaderUtilities.ID_OutlineColor, new Color32(8, 10, 14, 255));
                    }
                    if (_sharedBadgeTextMat.HasProperty(ShaderUtilities.ID_UnderlayColor))
                    {
                        _sharedBadgeTextMat.EnableKeyword("UNDERLAY_ON");
                        _sharedBadgeTextMat.SetColor(ShaderUtilities.ID_UnderlayColor, new Color(0f, 0f, 0f, 0.85f));
                        if (_sharedBadgeTextMat.HasProperty(ShaderUtilities.ID_UnderlayOffsetX))
                            _sharedBadgeTextMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetX, 0.4f);
                        if (_sharedBadgeTextMat.HasProperty(ShaderUtilities.ID_UnderlayOffsetY))
                            _sharedBadgeTextMat.SetFloat(ShaderUtilities.ID_UnderlayOffsetY, -0.5f);
                        if (_sharedBadgeTextMat.HasProperty(ShaderUtilities.ID_UnderlaySoftness))
                            _sharedBadgeTextMat.SetFloat(ShaderUtilities.ID_UnderlaySoftness, 0.22f);
                    }
                }

                stackSizeText.fontSharedMaterial = _sharedBadgeTextMat;
            }

            stackSizeText.sortingOrder = 10;
        }

        private void EnsureStackBadgeBackground()
        {
            if (stackSizeText == null) return;

            Transform existingBg = stackSizeText.transform.Find("StackBadgeBg");
            GameObject bgObj;
            MeshRenderer bgRenderer;

            if (existingBg == null)
            {
                bgObj = GameObject.CreatePrimitive(PrimitiveType.Quad);
                bgObj.name = "StackBadgeBg";
                bgObj.layer = IgnoreRaycastLayer;
                bgObj.transform.SetParent(stackSizeText.transform, false);

                Collider col = bgObj.GetComponent<Collider>();
                if (col != null)
                {
                    col.enabled = false;
                    if (Application.isPlaying) Destroy(col);
                    else DestroyImmediate(col);
                }

                bgRenderer = bgObj.GetComponent<MeshRenderer>();
            }
            else
            {
                bgObj = existingBg.gameObject;
                bgObj.layer = IgnoreRaycastLayer;
                bgRenderer = bgObj.GetComponent<MeshRenderer>();
            }

            // Offset +0.02m along local +Z (strictly behind TMP glyphs toward away-from-camera direction)
            bgObj.transform.localPosition = new Vector3(0f, 0f, 0.02f);
            bgObj.transform.localRotation = Quaternion.identity;
            _stackBadgeBgTransform = bgObj.transform;

            if (bgRenderer != null)
            {
                bgRenderer.sharedMaterial = GetSharedBadgeBgMaterial(playerIndex);
                bgRenderer.shadowCastingMode = ShadowCastingMode.Off;
                bgRenderer.receiveShadows = false;
                bgRenderer.sortingOrder = 5;
            }
        }

        private void ResizeStackBadgeBackground()
        {
            if (_stackBadgeBgTransform == null && stackSizeText != null)
            {
                _stackBadgeBgTransform = stackSizeText.transform.Find("StackBadgeBg");
            }
            if (_stackBadgeBgTransform == null) return;

            int digits = (count > 0) ? Mathf.Max(1, count.ToString().Length) : 4;
            float pillWidth = 0.30f + digits * 0.19f;
            _stackBadgeBgTransform.localScale = new Vector3(pillWidth, 0.38f, 1f);
        }

        private static Material GetSharedBadgeBgMaterial(int pIndex)
        {
            if (pIndex == 2)
            {
                if (_sharedBadgeBgMatP2 == null)
                {
                    if (_sharedBadgePillTexP2 == null)
                    {
                        _sharedBadgePillTexP2 = BuildBadgePillTexture(
                            "Tex_StackBadgePill_P2",
                            fillColor: new Color(0.20f, 0.04f, 0.05f, 0.95f),
                            borderColor: new Color(1.00f, 0.34f, 0.28f, 1.00f));
                    }
                    _sharedBadgeBgMatP2 = MaterialUtils.CreateURPTransparentUnlitMaterial(
                        "Mat_StackBadgeBg_P2",
                        Color.white,
                        mainTex: _sharedBadgePillTexP2,
                        renderQueue: 3080);
                }
                return _sharedBadgeBgMatP2;
            }

            if (_sharedBadgeBgMatP1 == null)
            {
                if (_sharedBadgePillTexP1 == null)
                {
                    _sharedBadgePillTexP1 = BuildBadgePillTexture(
                        "Tex_StackBadgePill_P1",
                        fillColor: new Color(0.04f, 0.09f, 0.22f, 0.95f),
                        borderColor: new Color(0.34f, 0.70f, 1.00f, 1.00f));
                }
                _sharedBadgeBgMatP1 = MaterialUtils.CreateURPTransparentUnlitMaterial(
                    "Mat_StackBadgeBg_P1",
                    Color.white,
                    mainTex: _sharedBadgePillTexP1,
                    renderQueue: 3080);
            }
            return _sharedBadgeBgMatP1;
        }

        private static Texture2D BuildBadgePillTexture(string texName, Color fillColor, Color borderColor)
        {
            const int w = 128;
            const int h = 64;
            Texture2D tex = new Texture2D(w, h, TextureFormat.RGBA32, false, false);
            tex.name = texName;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.filterMode = FilterMode.Bilinear;

            Color[] pixels = new Color[w * h];
            float cornerR = 18f;
            float borderW = 5.5f;

            for (int y = 0; y < h; y++)
            {
                float dy = Mathf.Max(0f, Mathf.Abs((y + 0.5f) - h * 0.5f) - (h * 0.5f - cornerR));
                for (int x = 0; x < w; x++)
                {
                    float dx = Mathf.Max(0f, Mathf.Abs((x + 0.5f) - w * 0.5f) - (w * 0.5f - cornerR));
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    if (dist > cornerR)
                    {
                        pixels[y * w + x] = Color.clear;
                    }
                    else if (dist > cornerR - borderW)
                    {
                        pixels[y * w + x] = borderColor;
                    }
                    else
                    {
                        pixels[y * w + x] = fillColor;
                    }
                }
            }

            tex.SetPixels(pixels);
            tex.Apply(false, true);
            return tex;
        }

        private float GetExpectedStackWorldY()
        {
            var gm = FindFirstObjectByType<Grid.GridManager>();
            if (gm != null)
            {
                var tile = gm.GetTileAt(gridPosition);
                if (tile != null)
                {
                    return tile.transform.position.y + heightOffset;
                }
            }
            return heightOffset;
        }

        private static Material GetSharedTeamRingMaterial(int pIndex)
        {
            if (pIndex == 2)
            {
                if (_sharedTeamRingMatP2 == null)
                {
                    _sharedTeamRingMatP2 = MaterialUtils.CreateURPTransparentUnlitMaterial(
                        "Mat_CreatureTeamRing_P2",
                        new Color(0.95f, 0.18f, 0.16f, 0.94f),
                        mainTex: null,
                        renderQueue: 3065);
                }
                return _sharedTeamRingMatP2;
            }

            if (_sharedTeamRingMatP1 == null)
            {
                _sharedTeamRingMatP1 = MaterialUtils.CreateURPTransparentUnlitMaterial(
                    "Mat_CreatureTeamRing_P1",
                    new Color(0.14f, 0.50f, 0.98f, 0.94f),
                    mainTex: null,
                    renderQueue: 3065);
            }
            return _sharedTeamRingMatP1;
        }

        private float MeasureVisualHeightAboveGround(GameObject visualObj, float localGroundY, float fallbackHeight)
        {
            if (visualObj == null) return fallbackHeight;
            Renderer[] renderers = visualObj.GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0) return fallbackHeight;

            float maxWorldY = float.NegativeInfinity;
            bool found = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || r is ParticleSystemRenderer) continue;
                if (r.bounds.max.y > maxWorldY)
                {
                    maxWorldY = r.bounds.max.y;
                    found = true;
                }
            }

            if (!found) return fallbackHeight;
            float groundWorldY = transform.position.y + localGroundY;
            float measured = maxWorldY - groundWorldY;
            return (measured > 0.35f) ? Mathf.Clamp(measured, 0.70f, 2.30f) : fallbackHeight;
        }

        private void BeginAnimation()
        {
            _activeAnimationCount++;
            IsAnimating = true;
        }

        private void EndAnimation()
        {
            _activeAnimationCount = Mathf.Max(0, _activeAnimationCount - 1);
            IsAnimating = _activeAnimationCount > 0;
        }

        private void TriggerHitFeedback()
        {
            if (!Application.isPlaying || !isActiveAndEnabled || IsDead) return;
            bool animatedHit = _animationDriver != null && _animationDriver.PlayHit();
            PlayBodySound(HommClone.Audio.CombatSound.HitFlesh, HommClone.Audio.CombatSound.HitStone);
            if (_hitFeedbackCoroutine != null)
            {
                StopCoroutine(_hitFeedbackCoroutine);
                ClearHitFlashPropertyBlocks();
                if (_visualModelTransform != null)
                {
                    _visualModelTransform.localPosition = _visualBaseLocalPos;
                }
            }
            _hitFeedbackCoroutine = StartCoroutine(PlayHitFeedbackCoroutine(skipPositionRecoil: animatedHit));
        }

        /// <summary>
        /// Plays the sound of a hit or a fall for troops with a model of their own and for objects, which have no body kind.
        /// </summary>
        private void PlayBodySound(HommClone.Audio.CombatSound ofTroop, HommClone.Audio.CombatSound ofObject)
        {
            if (HommClone.Audio.AudioManager.Instance == null || _animationDriver != null && _animationDriver.HasBodySound) return;
            HommClone.Audio.AudioManager.Instance.PlayCombatSound(IsObject ? ofObject : ofTroop, Random.Range(0.95f, 1.05f));
        }

        private System.Collections.IEnumerator PlayHitFeedbackCoroutine(bool skipPositionRecoil = false)
        {
            if (_hitFlashBlock == null) _hitFlashBlock = new MaterialPropertyBlock();

            Color flashColor = new Color(1.0f, 0.52f, 0.44f, 1.0f);
            Color flashEmission = new Color(0.75f, 0.22f, 0.16f, 1.0f);
            _hitFlashBlock.Clear();
            _hitFlashBlock.SetColor("_BaseColor", flashColor);
            _hitFlashBlock.SetColor("_Color", flashColor);
            _hitFlashBlock.SetColor("_EmissionColor", flashEmission);

            try
            {
                ApplyHitFlashPropertyBlocks(_hitFlashBlock);

                float flinchDur = 0.07f;
                float recoverDur = 0.13f;
                Vector3 recoilOffset = -Vector3.forward * 0.14f;

                float t = 0f;
                while (t < flinchDur)
                {
                    t += Time.deltaTime;
                    if (!skipPositionRecoil && _visualModelTransform != null)
                    {
                        _visualModelTransform.localPosition = Vector3.Lerp(_visualBaseLocalPos, _visualBaseLocalPos + recoilOffset, t / flinchDur);
                    }
                    yield return null;
                }

                ClearHitFlashPropertyBlocks();

                t = 0f;
                while (t < recoverDur)
                {
                    t += Time.deltaTime;
                    if (!skipPositionRecoil && _visualModelTransform != null)
                    {
                        _visualModelTransform.localPosition = Vector3.Lerp(_visualBaseLocalPos + recoilOffset, _visualBaseLocalPos, t / recoverDur);
                    }
                    yield return null;
                }
            }
            finally
            {
                ClearHitFlashPropertyBlocks();
                if (!skipPositionRecoil && _visualModelTransform != null)
                {
                    _visualModelTransform.localPosition = _visualBaseLocalPos;
                }
                _hitFeedbackCoroutine = null;
            }
        }

        private void ApplyHitFlashPropertyBlocks(MaterialPropertyBlock block)
        {
            if (_cachedVisualRenderers == null) return;
            for (int i = 0; i < _cachedVisualRenderers.Length; i++)
            {
                Renderer r = _cachedVisualRenderers[i];
                if (r != null)
                {
                    r.SetPropertyBlock(block);
                }
            }
        }

        private void ClearHitFlashPropertyBlocks()
        {
            if (_cachedVisualRenderers == null) return;
            for (int i = 0; i < _cachedVisualRenderers.Length; i++)
            {
                Renderer r = _cachedVisualRenderers[i];
                if (r != null)
                {
                    r.SetPropertyBlock(null);
                }
            }
        }

        private System.Collections.IEnumerator PlayVisualLungeCoroutine(float forwardDist, float totalDuration)
        {
            if (_visualModelTransform == null || !isActiveAndEnabled) yield break;
            float outDur = totalDuration * 0.42f;
            float backDur = totalDuration * 0.58f;
            Vector3 targetLocal = _visualBaseLocalPos + Vector3.forward * forwardDist;

            try
            {
                float t = 0f;
                while (t < outDur)
                {
                    t += Time.deltaTime;
                    if (_visualModelTransform != null)
                    {
                        _visualModelTransform.localPosition = Vector3.Lerp(_visualBaseLocalPos, targetLocal, t / outDur);
                    }
                    yield return null;
                }

                t = 0f;
                while (t < backDur)
                {
                    t += Time.deltaTime;
                    if (_visualModelTransform != null)
                    {
                        _visualModelTransform.localPosition = Vector3.Lerp(targetLocal, _visualBaseLocalPos, t / backDur);
                    }
                    yield return null;
                }
            }
            finally
            {
                if (_visualModelTransform != null)
                {
                    _visualModelTransform.localPosition = _visualBaseLocalPos;
                }
            }
        }

        private System.Collections.IEnumerator PlayRetaliateLungeCoroutine()
        {
            BeginAnimation();
            try
            {
                yield return PlayVisualLungeCoroutine(0.24f, 0.22f);
            }
            finally
            {
                EndAnimation();
            }
        }

        public void SetGridPosition(Vector2Int newPosition)
        {
            gridPosition = newPosition;
        }

        public void SetATB(float value)
        {
            atb = value;
        }

        public void UpdateATB(float amount)
        {
            atb += amount;
        }

        public int MinDamage
        {
            get
            {
                int baseMin = (creatureData != null ? creatureData.MinDamage : 1);
                if (HasHeroSpecialPerk("frenzy")) baseMin += 1;
                return baseMin;
            }
        }

        public int MaxDamage
        {
            get
            {
                int baseMax = (creatureData != null ? creatureData.MaxDamage : 2);
                if (HasHeroSpecialPerk("frenzy")) baseMax += 1;
                return baseMax;
            }
        }

        public bool HasHeroSpecialPerk(string perkId)
        {
            var manager = GameDataManager.Instance;
            if (manager == null) return false;
            HeroData hero = manager.isPvPBattle ? (HomePlayer == 1 ? manager.player1Hero : manager.player2Hero) : (HomePlayer == 1 ? manager.GetActiveHero() : null);
            return hero != null && hero.HasUnlockedPerk(perkId);
        }

        private static bool IsBalancedBattle => GameDataManager.Instance != null && GameDataManager.Instance.IsBalancedBattle;

        /// <summary>
        /// Range of raw damage for a preview, before Good or Bad Luck. A balanced battle leaves only the average.
        /// </summary>
        private void GetRollRange(out int lowest, out int highest)
        {
            lowest = GetMinimumRoll();
            highest = GetMaximumRoll();
            if (IsBalancedBattle) lowest = highest = CombatRules.GetAverageRoll(lowest, highest);
        }

        public int CalculateRawDamage(bool isMaximum = false)
        {
            if (creatureData == null || count <= 0) return 0;

            // No dice in a balanced battle: Luck is part of the damage rules there
            if (IsBalancedBattle) return isMaximum ? GetMaximumRoll() : CombatRules.GetAverageRoll(GetMinimumRoll(), GetMaximumRoll());

            // Roll a single random value for the entire stack
            int raw = isMaximum ? GetMaximumRoll() : BattleRng.Shared.NextInt(GetMinimumRoll(), GetMaximumRoll() + 1);

            int luckScore = Luck;
            if (luckScore > 0)
            {
                float luckChance = Mathf.Clamp(luckScore * 0.1f, 0f, 1f);
                if (BattleRng.Shared.NextFloat() < luckChance)
                {
                    raw *= 2;
                    Debug.Log($"[Good Luck] {gameObject.name} rolls Good Luck! Damage doubled: {raw}");
                    var uiManager = FindFirstObjectByType<UI.BattleUIManager>();
                    if (uiManager != null)
                    {
                        uiManager.SpawnDamageText(transform.position + Vector3.up * 2.2f, "Good Luck!", new Color(0.2f, 0.9f, 1f));
                    }
                    UI.BattleUIManager.LogCombatEvent(
                        $"{UI.BattleUIManager.FormatParticipantTag(Name, playerIndex)} rolls <color={UI.MedievalUITheme.HexGold}>Good Luck</color>! (2x damage)");
                }
            }
            else if (luckScore < 0)
            {
                float badLuckChance = Mathf.Clamp(-luckScore * 0.1f, 0f, 1f);
                if (BattleRng.Shared.NextFloat() < badLuckChance)
                {
                    raw = Mathf.Max(1, raw / 2);
                    Debug.Log($"[Bad Luck] {gameObject.name} rolls Bad Luck! Damage halved: {raw}");
                    var uiManager = FindFirstObjectByType<UI.BattleUIManager>();
                    if (uiManager != null)
                    {
                        uiManager.SpawnDamageText(transform.position + Vector3.up * 2.2f, "Bad Luck!", new Color(0.8f, 0.3f, 0.1f));
                    }
                    UI.BattleUIManager.LogCombatEvent(
                        $"{UI.BattleUIManager.FormatParticipantTag(Name, playerIndex)} suffers <color={UI.MedievalUITheme.HexCrimson}>Bad Luck</color>! (0.5x damage)");
                }
            }

            return raw;
        }

        private int _attackBonus = 0;
        private int _defenseBonus = 0;
        private int _speedModifier = 0;
        private bool _hasDefendedBonus = false;

        private Heroes.Hero _heroOwner;
        public Heroes.Hero HeroOwner
        {
            get
            {
                if (_heroOwner == null)
                {
                    var heroes = FindObjectsByType<Heroes.Hero>(FindObjectsSortMode.None);
                    _heroOwner = System.Array.Find(heroes, h => h != null && h.PlayerIndex == HomePlayer);
                }
                return _heroOwner;
            }
            set => _heroOwner = value;
        }

        public enum StackLastActionType { None, Move, Attack, Defend, Retaliate }
        private StackLastActionType _lastAction = StackLastActionType.None;
        public StackLastActionType LastAction { get => _lastAction; set => _lastAction = value; }

        private int _rallyingDefenseBonus = 0;
        private int _ferventAttackBonus = 0;
        private int _momentumSpeedBonus = 0;

        private int _ferventTurnsRemaining = 0;
        private int _momentumTurnsRemaining = 0;

        public void AddRallyingDefenseBonus(int amount)
        {
            _rallyingDefenseBonus += amount;
            AddDefenseBonus(amount);
        }

        public void AddFerventAttackBonus(int amount, int turns = 2)
        {
            _ferventAttackBonus += amount;
            _ferventTurnsRemaining = turns;
            AddAttackBonus(amount);
        }

        public void AddMomentumSpeedBonus(int amount, int turns = 2)
        {
            _momentumSpeedBonus += amount;
            _momentumTurnsRemaining = turns;
            AddSpeedModifier(amount);
        }

        public int GetFearMoralePenalty()
        {
            if (HasOpposingHeroSpecialPerk("fear"))
            {
                int baseVal = baseMorale + _moraleModifier;
                if (baseVal > 0)
                {
                    return Mathf.Max(1, Mathf.CeilToInt(baseVal * 0.20f));
                }
                return 1;
            }
            return 0;
        }

        public bool HasOpposingHeroSpecialPerk(string perkId)
        {
            var manager = GameDataManager.Instance;
            if (manager == null) return false;
            int opposingPlayerIndex = (HomePlayer == 1) ? 2 : 1;
            HeroData hero = manager.isPvPBattle ? (opposingPlayerIndex == 1 ? manager.player1Hero : manager.player2Hero) : (opposingPlayerIndex == 1 ? manager.GetActiveHero() : null);
            return hero != null && hero.HasUnlockedPerk(perkId);
        }

        public CreatureTrait Traits
        {
            get
            {
                CreatureTrait traits = creatureData != null ? creatureData.Traits : CreatureTrait.None;
                if (IsPhantom) traits |= CreatureTrait.Incorporeal;
                return activeEffects.Count > 0 && FindEffect(VampirismEffect) != null ? traits | CombatRules.VampireTraits : traits;
            }
        }

        public CombatAbility CombatAbilities
        {
            get
            {
                CombatAbility abilities = creatureData != null ? creatureData.CombatAbilities : CombatAbility.None;
                return _isForestRaging ? abilities & ~CombatAbility.EntanglingRoots : abilities;
            }
        }

        private bool _hasMoved = false;
        private bool _hasRaidedMana = false;
        private int _tilesWalked = 0;
        private int _startingCount = 0;
        private int _bonusHealth = 0;
        private int _retaliationsSinceTurn = 0;
        private List<Vector2Int> _returnPath;
        private readonly List<CreatureStack> _entanglers = new List<CreatureStack>();

        /// <summary>
        /// Tiles walked since this stack's last turn started.
        /// </summary>
        public int TilesWalked => _tilesWalked;

        /// <summary>
        /// Stack size at the start of the battle, which healing never exceeds.
        /// </summary>
        public int StartingCount => Mathf.Max(_startingCount, count);
        public float StartingPower => (float)StartingCount * (creatureData != null ? creatureData.AIValue : 0);

        /// <summary>
        /// Temporary health from Bear Roar, lost before any real health.
        /// </summary>
        public int BonusHealth => _bonusHealth;
        public int TotalHealth => count <= 0 || creatureData == null ? 0 : (count - 1) * MaxHealth + currentHealth;
        public int RetaliationsSinceTurn => _retaliationsSinceTurn;
        public int CrippledSpeedLoss { get; private set; }

        public const string AsleepEffect = "Asleep";
        public const string PoisonEffect = "Poisoned";
        public const string CrippledEffect = "Crippled";
        public const string FireMarkEffect = "Mark of Fire";
        public const string RageEffect = "Battle Rage";
        public const string RoarEffect = "Bear Roar";

        public bool IsAsleep => FindEffect(AsleepEffect) != null;
        public float FireMark => FindEffect(FireMarkEffect) != null ? 1f : 0f;

        public ActiveStatusEffect FindEffect(string effectName) => activeEffects.Find(e => e.effectName == effectName);

        private void RemoveEffect(string effectName)
        {
            ActiveStatusEffect effect = FindEffect(effectName);
            if (effect == null) return;
            activeEffects.Remove(effect);
            effect.onRemove?.Invoke(this);
        }

        /// <summary>
        /// True once the stack has left its starting tile, by its own move or by fleeing. Ends Defensive Stance and Hold Ground.
        /// </summary>
        public bool HasMoved => _hasMoved;

        /// <summary>
        /// True until the first turn of a Mana Destroyer or Mana Stealer stack.
        /// </summary>
        public bool HasPendingManaRaid => !_hasRaidedMana && Traits.Has(CreatureTrait.ManaDestroyer | CreatureTrait.ManaStealer);

        /// <summary>
        /// Held in place by the roots of an enemy treant that still touches it.
        /// </summary>
        public bool IsEntangled => _entanglers.Count > 0 && _entanglers.Exists(IsHeldBy);
        public bool IsHeldBy(CreatureStack treant) => treant != null && !treant.IsDead && treant.playerIndex != playerIndex && !treant._isForestRaging && _entanglers.Contains(treant) && IsAdjacentTo(treant);

        /// <summary>
        /// Whether this treant's roots hold an enemy, which anchors the treant itself too.
        /// </summary>
        public bool IsHoldingSomebody => _allBattleStacks.Exists(other => other != null && !other.IsDead && other.IsHeldBy(this));

        /// <summary>
        /// Forgets the roots this stack has got away from, so that they do not grip again when it comes back.
        /// </summary>
        public void ShedBrokenRoots()
        {
            if (_entanglers.Count > 0) _entanglers.RemoveAll(treant => !IsHeldBy(treant));
        }

        public bool IsAdjacentTo(CreatureStack other)
        {
            return CombatRules.GetFootprintDistance(gridPosition, IsLarge, other.gridPosition, other.IsLarge) <= 1;
        }

        /// <summary>
        /// Combined traits of the living stacks touching this one, for the auras they carry.
        /// </summary>
        public void GetNeighbourTraits(out CreatureTrait allies, out CreatureTrait enemies)
        {
            allies = CreatureTrait.None;
            enemies = CreatureTrait.None;
            foreach (CreatureStack other in _allBattleStacks)
            {
                if (other == null || other == this || other.IsDead || !IsAdjacentTo(other)) continue;
                if (other.playerIndex == playerIndex) allies |= other.Traits;
                else enemies |= other.Traits;
            }
        }

        public static List<CreatureStack> FindLiving(System.Predicate<CreatureStack> condition)
        {
            return _allBattleStacks.FindAll(stack => stack != null && !stack.IsDead && condition(stack));
        }

        public static bool HasLivingStackWith(int player, CreatureTrait trait)
        {
            return _allBattleStacks.Exists(s => s != null && !s.IsDead && s.playerIndex == player && s.Traits.Has(trait));
        }

        private Combatant ToCombatant()
        {
            GetNeighbourTraits(out CreatureTrait allies, out CreatureTrait enemies);
            return new Combatant(Traits, CombatAbilities, allies, enemies, creatureData != null && creatureData.IsRanged,
                AttackBeforeAuras, DefenseBeforeAuras, _hasMoved, _tilesWalked, count, MaxHealth,
                FindEffect(ArmourBurnEffect) != null ? 1f : 0f, Frostbite, GetEffectAmount(DeflectionEffect), IsBalancedBattle ? Luck : 0);
        }

        /// <summary>
        /// Rolls whether an attack passes through this Incorporeal stack, and shows it.
        /// </summary>
        public bool DodgesAttack(CreatureTrait attackerTraits)
        {
            if (!CombatRules.CanMiss(attackerTraits, Traits)) return false;
            var turnManager = FindFirstObjectByType<Turns.TurnManager>();
            if (turnManager == null || !turnManager.RollIncorporealMiss()) return false;

            var uiManager = FindFirstObjectByType<UI.BattleUIManager>();
            if (uiManager != null)
            {
                uiManager.SpawnDamageText(transform.position + Vector3.up * 1.8f, "Miss!", new Color(0.75f, 0.85f, 1f));
            }
            return true;
        }

        public bool CanResistSpell(Spell spell)
        {
            GetNeighbourTraits(out CreatureTrait allies, out _);
            return CombatRules.CanResistSpell(spell.EffectKind, spell.Element, Traits, allies);
        }

        private bool CanResistMagic()
        {
            GetNeighbourTraits(out CreatureTrait allies, out _);
            return CombatRules.CanResistMagic(Traits, allies);
        }

        /// <summary>
        /// Rolls whether an Aura of Magic Resistance shrugs off the whole spell, and shows it.
        /// </summary>
        public bool ResistsSpell(Spell spell) => CanResistSpell(spell) && ResistsMagic(spell.SpellName);

        private bool ResistsMagic(string source)
        {
            if (!CanResistMagic() || BattleRng.Shared.NextFloat() >= CombatRules.SpellResistChance) return false;

            var uiManager = FindFirstObjectByType<UI.BattleUIManager>();
            if (uiManager != null)
            {
                uiManager.SpawnDamageText(transform.position + Vector3.up * 1.8f, "Resisted!", new Color(0.55f, 0.8f, 1f));
            }
            UI.BattleUIManager.LogCombatEvent(
                $"{UI.BattleUIManager.FormatParticipantTag(Name, playerIndex)} <color={UI.MedievalUITheme.HexAzure}>resists</color> {source}!");
            return true;
        }

        /// <summary>
        /// Combat log text for an attack; no damage means it missed.
        /// </summary>
        public static string FormatAttackOutcome(int damage, int kills)
        {
            if (damage <= 0) return " but misses";
            return $" for <b>{damage}</b> dmg" + (kills > 0 ? $" ({kills} slain)" : "");
        }

        /// <summary>
        /// Takes the fire damage of every adjacent enemy Searing Aura, at the start of this stack's turn.
        /// </summary>
        public void SufferSearingAuras()
        {
            GetNeighbourTraits(out CreatureTrait allies, out CreatureTrait enemies);
            if (!enemies.Has(CreatureTrait.SearingAura)) return;

            foreach (CreatureStack other in _allBattleStacks.ToArray())
            {
                if (IsDead) return;
                if (other == null || other.IsDead || other.playerIndex == playerIndex || !other.Traits.Has(CreatureTrait.SearingAura) || !IsAdjacentTo(other)) continue;

                int damage = CombatRules.GetSearingDamage(other.count, Traits, allies, enemies, FireMark);
                SufferEffectDamage(damage, $"is scorched by the <color=#FF7733>Searing Aura</color> of {UI.BattleUIManager.FormatParticipantTag(other.Name, other.playerIndex)}", other);
            }
        }

        /// <summary>
        /// Takes the damage of the burning ground this stack ends its turn on, or of a Firewall it walks into. Only the
        /// Firewall is a spell that can be resisted.
        /// </summary>
        public void SufferFlame(FireGround.Flame flame)
        {
            if (IsDead || flame.damage <= 0) return;
            GetNeighbourTraits(out CreatureTrait allies, out CreatureTrait enemies);
            int damage = CombatRules.GetSpellDamage(flame.damage, SpellElement.Fire, Traits, allies, enemies, FireMark);
            bool isImmune = flame.isWall && CombatRules.GetDamageSpell(SpellId.Firewall).level <= SpellImmunity;
            if (damage <= 0 || isImmune || (flame.isWall && ResistsMagic("the Firewall"))) return;
            SufferEffectDamage(damage, flame.isWall ? "burns in the <color=#FF7733>Firewall</color>" : "burns in the <color=#FF7733>liquid flame</color>");
            if (flame.meltTurns > 0) SufferSpellRider(SpellRider.Burn, flame.meltTurns, flame.casterLevel);
        }

        /// <summary>
        /// Uses up the once-per-battle mana raid and returns how much enemy hero mana it removes.
        /// </summary>
        public int TakeManaRaid()
        {
            if (!HasPendingManaRaid) return 0;
            _hasRaidedMana = true;
            return CombatRules.GetManaRaid(count);
        }

        public bool IsNeutral => creatureData != null && creatureData.FactionType == Faction.Neutrals;
        public bool IsUndead => Traits.Has(CreatureTrait.Undead);
        public bool IsImmuneToMagic => creatureData != null && creatureData.IsImmuneToMagic;
        public bool IsImmuneToMindMagic => Traits.Has(CreatureTrait.ImmuneToMind);
        public bool HasUnlimitedRetaliation => (creatureData != null && creatureData.HasUnlimitedRetaliation) || IsRooted;
        public bool IsRooted => _hasDefendedBonus && CombatAbilities.Has(CombatAbility.TakeRoots);
        public bool HasNoEnemyRetaliation => creatureData != null && creatureData.HasNoEnemyRetaliation;

        /// <summary>
        /// Whether the stack would strike back at an attacker that walks `tilesWalked` tiles before it strikes.
        /// </summary>
        public bool CanRetaliateAgainst(CreatureStack attacker, int tilesWalked)
        {
            if (IsDead || IsObject || attacker == null || attacker.IsDead || IsAsleep || IsControlled || Confusion >= 100) return false;
            if (GetEffectAmount(BlindnessEffect) > 0) return false; // Blinded by an expert, it cannot answer the attack that wakes it
            if (CombatRules.PreventsRetaliation(attacker.CombatAbilities, tilesWalked)) return false;
            if (attacker.HasNoEnemyRetaliation || attacker._deniesRetaliation || attacker.IsInvisible) return false;
            return HasUnlimitedRetaliation || !hasRetaliatedThisRound;
        }

        public int GetDeathStareMoralePenalty()
        {
            int maxAuraPenalty = 0;
            for (int i = _allBattleStacks.Count - 1; i >= 0; i--)
            {
                CreatureStack other = _allBattleStacks[i];
                if (other == null)
                {
                    _allBattleStacks.RemoveAt(i);
                    continue;
                }
                if (other == this || other.IsDead || other.PlayerIndex == this.PlayerIndex) continue;

                int auraPenalty = other.Data != null ? other.Data.GetDeathStareMoralePenalty() : 0;
                if (auraPenalty > maxAuraPenalty)
                {
                    maxAuraPenalty = auraPenalty;
                }
            }
            return maxAuraPenalty;
        }

        /// <summary>
        /// Attack and Defense without adjacent auras and Defensive Stance, which the AI simulates itself.
        /// </summary>
        public int AttackBeforeAuras => (creatureData != null ? creatureData.Attack : 0) + _attackBonus;
        public int DefenseBeforeAuras => (creatureData != null ? creatureData.Defense : 0) + _defenseBonus;
        public int Attack => ToCombatant().attack;
        public int Defense => ToCombatant().defense;
        public int Speed => IsEntangled ? 0 : SpeedBeforeRoots;
        public int SpeedBeforeRoots => IsObject ? 0 : Mathf.Max(1, (creatureData != null ? creatureData.Speed : 0) + _speedModifier);
        /// <summary>
        /// Morale before every aura and ability, all of which the AI simulates itself.
        /// </summary>
        public int MoraleBeforeAura => baseMorale + _moraleModifier - GetFearMoralePenalty();
        public int Morale
        {
            get
            {
                GetNeighbourTraits(out CreatureTrait allies, out CreatureTrait enemies);
                return CombatRules.GetMorale(MoraleBeforeAura - GetDeathStareMoralePenalty(), Traits, allies, enemies);
            }
        }
        public int Luck => baseLuck + _luckModifier;

        /// <summary>
        /// True while the stack is playing a turn granted by Good Morale. TurnManager clears it when that
        /// turn ends, so one Good Morale roll can never chain into another.
        /// </summary>
        public bool HasHadGoodMoraleExtraTurn { get; set; } = false;

        /// <summary>
        /// Portion of the current Defense that expires when this stack's next turn starts (Defend, Rallying Defense).
        /// </summary>
        public int ExpiringDefenseBonus => (_hasDefendedBonus ? _defendBonusAmount : 0) + _rallyingDefenseBonus;

        public List<ActiveStatusEffect> ActiveEffects => activeEffects;

        public void AddAttackBonus(int amount) => _attackBonus += amount;
        public void AddDefenseBonus(int amount) => _defenseBonus += amount;
        public void AddSpeedModifier(int amount) => _speedModifier += amount;
        public void AddMoraleModifier(int amount) => _moraleModifier += amount;
        public void AddLuckModifier(int amount) => _luckModifier += amount;
        public void ClearStatModifiers()
        {
            _attackBonus = 0;
            _defenseBonus = 0;
            _speedModifier = 0;
            _moraleModifier = 0;
            _luckModifier = 0;
            _initiativeModifier = 0f;
            _hasDefendedBonus = false;
            _rallyingDefenseBonus = 0;
            _ferventAttackBonus = 0;
            _momentumSpeedBonus = 0;
        }

        private int _defendBonusAmount = 0;

        /// <summary>
        /// Applies the defense bonus from a Defend action.
        /// </summary>
        public void ApplyDefendBonus(int amount)
        {
            if (!_hasDefendedBonus)
            {
                amount = CombatRules.GetDefendBonus(amount, DefenseBeforeAuras, CombatAbilities, HasHeroSpecialPerk("stand_your_ground"));
                _hasDefendedBonus = true;
                _defendBonusAmount = amount;
                AddDefenseBonus(amount);
                Debug.Log($"[CreatureStack] {gameObject.name} defends. Added +{amount} defense (Total: {Defense}).");
                UI.BattleUIManager.LogCombatEvent(
                    $"{UI.BattleUIManager.FormatParticipantTag(Name, playerIndex)} defends (+{amount} Defense).");
            }
        }

        public bool IsLarge => HasAbility<LargeCreatureAbility>();

        public List<Vector2Int> GetOccupiedTiles()
        {
            List<Vector2Int> occupied = new List<Vector2Int>();
            occupied.Add(gridPosition);
            if (IsLarge)
            {
                occupied.Add(new Vector2Int(gridPosition.x + 1, gridPosition.y));
                occupied.Add(new Vector2Int(gridPosition.x, gridPosition.y + 1));
                occupied.Add(new Vector2Int(gridPosition.x + 1, gridPosition.y + 1));
            }
            return occupied;
        }

        public bool OccupiesTile(Vector2Int position)
        {
            if (gridPosition == position) return true;
            if (IsLarge)
            {
                if (position.x == gridPosition.x + 1 && position.y == gridPosition.y) return true;
                if (position.x == gridPosition.x && position.y == gridPosition.y + 1) return true;
                if (position.x == gridPosition.x + 1 && position.y == gridPosition.y + 1) return true;
            }
            return false;
        }

        /// <summary>
        /// Checks if this stack has a specific type of ability in its data sheet.
        /// </summary>
        public bool HasAbility<T>() where T : CreatureAbility
        {
            if (creatureData == null || creatureData.Abilities == null) return false;
            foreach (var ability in creatureData.Abilities)
            {
                if (ability is T) return true;
            }
            return false;
        }

        private List<ActiveStatusEffect> activeEffects = new List<ActiveStatusEffect>();

        /// <summary>
        /// Gets a specific ability instance if this creature stack possesses it.
        /// </summary>
        public T GetAbility<T>() where T : CreatureAbility
        {
            if (creatureData == null || creatureData.Abilities == null) return null;
            foreach (var ability in creatureData.Abilities)
            {
                if (ability is T specificAbility) return specificAbility;
            }
            return null;
        }

        /// <summary>
        /// Spell Power of the stack, from its current size and weekly growth. A hive has that of its summoner.
        /// </summary>
        public int SpellPower
        {
            get
            {
                if (IsHive && _summoner != null) return _summoner.SpellPower;
                return creatureData == null || count <= 0 ? 1 : CombatRules.GetCreatureSpellPower(count, creatureData.WeeklyGrowth);
            }
        }

        /// <summary>
        /// Returns the total power of this stack on the battlefield (used by AI or army evaluation).
        /// </summary>
        public int TroopPower => (creatureData != null) ? (creatureData.AIValue * count) : 0;

        /// <summary>
        /// Registers a new active turn-based buff/debuff. Overwrites duplicate effects by name.
        /// </summary>
        public void AddStatusEffect(ActiveStatusEffect effect)
        {
            if (effect == null) return;
            
            // Re-apply logic: if the same effect already exists, we clean it and remove it
            ActiveStatusEffect existing = activeEffects.Find(e => e.effectName == effect.effectName);
            if (existing != null)
            {
                existing.onRemove?.Invoke(this);
                activeEffects.Remove(existing);
            }
            
            activeEffects.Add(effect);
            Debug.Log($"[Status Effect] Applied {effect.effectName} to {gameObject.name} for {effect.duration} rounds.");
        }

        /// <summary>
        /// Deducts a specified amount of mana from the stack's current mana pool.
        /// </summary>
        public void ConsumeMana(int amount)
        {
            currentMana = Mathf.Max(0, currentMana - amount);
        }

        /// <summary>
        /// Executed at the start of this stack's turn. Ticks down status effects.
        /// </summary>
        public void OnTurnStart()
        {
            // Reset retaliation status
            ResetRetaliation();
            _tilesWalked = 0;
            _returnPath = null;
            _wasIntercepted = false;

            // Clear defend and Leadership perk bonuses
            if (_hasDefendedBonus)
            {
                _hasDefendedBonus = false;
                AddDefenseBonus(-_defendBonusAmount);
            }
            if (_rallyingDefenseBonus > 0)
            {
                AddDefenseBonus(-_rallyingDefenseBonus);
                _rallyingDefenseBonus = 0;
            }
            if (_ferventAttackBonus > 0)
            {
                _ferventTurnsRemaining--;
                if (_ferventTurnsRemaining <= 0)
                {
                    AddAttackBonus(-_ferventAttackBonus);
                    _ferventAttackBonus = 0;
                }
            }
            if (_momentumSpeedBonus > 0)
            {
                _momentumTurnsRemaining--;
                if (_momentumTurnsRemaining <= 0)
                {
                    AddSpeedModifier(-_momentumSpeedBonus);
                    _momentumSpeedBonus = 0;
                }
            }
            
            // Tick down status effects
            for (int i = activeEffects.Count - 1; i >= 0; i--)
            {
                var effect = activeEffects[i];
                if (effect.hasOwnClock) continue;
                effect.duration--;
                Debug.Log($"[Status Effect] {effect.effectName} on {gameObject.name} ticked down. Remaining: {effect.duration} rounds.");
                
                if (effect.duration <= 0)
                {
                    effect.onRemove?.Invoke(this);
                    activeEffects.RemoveAt(i);
                }
            }
        }

        /// <summary>
        /// Casts a spell from the stack's own mana, with its animation.
        /// </summary>
        public System.Collections.IEnumerator CastSpellCoroutine(Spell spell, SpellAim aim, System.Action onComplete)
        {
            if (spell == null || IsDead || currentMana < spell.ManaCost || !spell.CanCastAt(this, aim))
            {
                onComplete?.Invoke();
                yield break;
            }

            BeginAnimation();
            bool animEnded = false;
            try
            {
                // 1. Consume mana
                ConsumeMana(spell.ManaCost);
                if (spell.EffectKind == SpellEffectKind.Damage) Reveal();
                SpellMastery mastery = GetMasteryForSpell(spell);
                Debug.Log($"[Spell Cast] {gameObject.name} casts {spell.SpellName} ({mastery}). Mana remaining: {currentMana}/{MaxMana}");

                // 2. Face the target or the chosen tile
                CreatureStack target = spell.IsAreaOfEffect ? null : aim.target;
                var gridManager = target == null ? FindFirstObjectByType<GridManager>() : null;
                Tile centre = gridManager != null ? gridManager.GetTileAt(aim.tile) : null;
                if (target != null) FaceTarget(target.transform.position);
                else if (centre != null) FaceTarget(centre.transform.position);

                // 2b. Play animated cast windup when Animator supports "Cast"
                if (_animationDriver != null && _animationDriver.PlayCast(0.4f))
                {
                    yield return new WaitForSeconds(_animationDriver.LastCastDelay);
                }
                yield return new WaitForSeconds(SpellBurstVfx.Announce(spell, GetChestPosition() + transform.forward * 0.4f + Vector3.up * 0.3f, aim));
                if (this == null || IsDead || !spell.CanCastAt(this, aim))
                {
                    EndAnimation();
                    animEnded = true;
                    onComplete?.Invoke();
                    yield break;
                }

                // 3. Apply the spell effect (hostile target faces caster for hit/death reaction)
                if (spell.Type != SpellType.Buff && target != null) target.FaceTarget(transform.position);
                spell.Apply(this, aim, mastery);

                // 4. Wait briefly for floating numbers to rise
                yield return WaitForAnimationsCoroutine(1.5f, this, target);

                // 5. Restore default facing directions if they still exist
                if (this != null) FaceDefaultDirection();
                if (target != null && !target.IsDead) target.FaceDefaultDirection();

                EndAnimation();
                animEnded = true;
                onComplete?.Invoke();
            }
            finally
            {
                if (!animEnded) EndAnimation();
            }
        }

        private int GetShotDamage(int rawDamage, CreatureStack target)
        {
            return GetShotDamage(rawDamage, target, GetRangedDistance(target));
        }

        private int GetRangedDistance(CreatureStack target)
        {
            return Mathf.Max(Mathf.Abs(gridPosition.x - target.gridPosition.x), Mathf.Abs(gridPosition.y - target.gridPosition.y));
        }

        private int GetShotDamage(int rawDamage, CreatureStack target, int distance)
        {
            int footprintDistance = CombatRules.GetFootprintDistance(gridPosition, IsLarge, target.GridPosition, target.IsLarge);
            rawDamage = CombatRules.ScaleRawDamage(rawDamage, GetShotShare());
            return CombatRules.GetShotDamage(rawDamage, ToCombatant(), target.ToCombatant(), distance, footprintDistance);
        }

        /// <summary>
        /// Calculates the damage range and casualties of attacking a target stack, if the attack does not miss.
        /// Double Attack and Double Shot count both strikes. Auras count from `attackFrom`, the tile a melee attacker
        /// would strike from (its current one by default) after walking `tilesWalked` tiles (a straight walk by default).
        /// </summary>
        public void GetDamageEstimation(CreatureStack target, bool isMelee, out int minDamage, out int maxDamage, out int minKills, out int maxKills, Vector2Int? attackFrom = null, int? tilesWalked = null)
        {
            minDamage = 0;
            maxDamage = 0;
            minKills = 0;
            maxKills = 0;

            if (target == null || target.Data == null || creatureData == null) return;

            // 1. Stand on the attack tile while measuring, so both sides feel the right auras
            Vector2Int realPosition = gridPosition;
            bool hadMoved = _hasMoved;
            gridPosition = attackFrom ?? realPosition;
            _hasMoved |= gridPosition != realPosition;

            // 2. Min and Max raw damage rolls based on stack count
            GetRollRange(out int minRaw, out int maxRaw);
            if (DealsMaximumDamageTo(target)) minRaw = maxRaw = GetMaximumRoll();

            // 3. Apply penalties, abilities, Attack and Defense
            if (isMelee)
            {
                Combatant attacker = ToCombatant();
                Combatant defender = target.ToCombatant();
                int tiles = tilesWalked ?? Mathf.Abs(gridPosition.x - realPosition.x) + Mathf.Abs(gridPosition.y - realPosition.y);
                minDamage = CombatRules.GetMeleeDamage(minRaw, attacker, defender, tiles);
                maxDamage = CombatRules.GetMeleeDamage(maxRaw, attacker, defender, tiles);
            }
            else
            {
                minDamage = GetShotDamage(minRaw, target);
                maxDamage = GetShotDamage(maxRaw, target);
            }
            gridPosition = realPosition;
            _hasMoved = hadMoved;
            if (CombatAbilities.Has(isMelee ? CombatAbility.DoubleAttack : CombatAbility.DoubleShot))
            {
                minDamage *= 2;
                maxDamage *= 2;
            }

            // 4. Calculate casualties
            minKills = CalculateCasualties(target, minDamage);
            maxKills = CalculateCasualties(target, maxDamage);
        }

        public int CalculateCasualties(CreatureStack target, int damageDealt)
        {
            if (target == null || target.Data == null) return 0;

            if (target.IsPhantom) return damageDealt > 0 ? target.count : 0;
            damageDealt = Mathf.Max(0, damageDealt - target.GetAbsorbedDamage(damageDealt) - target._bonusHealth);
            int totalHealthBefore = (target.Count - 1) * target.MaxHealth + target.CurrentHealth;
            if (damageDealt >= totalHealthBefore)
            {
                return target.Count;
            }

            int kills = damageDealt / target.MaxHealth;
            int remainingDamage = damageDealt % target.MaxHealth;

            // If the remaining damage of the roll exceeds the current health of the top-most unit, it dies
            if (target.CurrentHealth <= remainingDamage)
            {
                kills += 1;
            }

            return Mathf.Min(kills, target.Count);
        }

        /// <summary>
        /// Applies damage to the stack, killing individual creatures sequentially. A hit wakes a stack that sleeps or is blind.
        /// </summary>
        public void TakeDamage(int damageDealt, bool isHit = true)
        {
            if (damageDealt <= 0 || creatureData == null || count <= 0) return;

            if (isHit)
            {
                RemoveEffect(AsleepEffect);
                RemoveEffect(BlindnessEffect);
            }
            if (IsPhantom)
            {
                Vanish();
                return;
            }
            damageDealt = DamageArcaneArmor(damageDealt);
            if (_bonusHealth > 0)
            {
                int absorbed = Mathf.Min(_bonusHealth, damageDealt);
                _bonusHealth -= absorbed;
                damageDealt -= absorbed;
                if (damageDealt == 0)
                {
                    NotifyUIDamage(absorbed, 0);
                    TriggerHitFeedback();
                    StartBattleRage();
                    return;
                }
            }

            int initialCount = count;

            // Total HP remaining in the stack
            int totalHealthBefore = (count - 1) * MaxHealth + currentHealth;

            if (damageDealt >= totalHealthBefore)
            {
                count = 0;
                currentHealth = 0;
                UpdateVisualLabels();

                int casualties = initialCount;
                NotifyUIDamage(damageDealt, casualties);

                Die();
                return;
            }

            int troopsTaken = damageDealt / MaxHealth;
            int remainingHealthDamage = damageDealt % MaxHealth;

            count -= troopsTaken;

            if (currentHealth > remainingHealthDamage)
            {
                currentHealth -= remainingHealthDamage;
            }
            else
            {
                count -= 1;
                currentHealth = currentHealth + MaxHealth - remainingHealthDamage;
            }

            if (count <= 0)
            {
                count = 0;
                currentHealth = 0;

                int casualties = initialCount;
                NotifyUIDamage(damageDealt, casualties);

                Die();
            }
            else
            {
                UpdateVisualLabels();

                int casualties = initialCount - count;
                _temporaryCount = Mathf.Max(0, _temporaryCount - casualties);
                NotifyUIDamage(damageDealt, casualties);
                TriggerHitFeedback();
                StartBattleRage();
            }
        }

        private void NotifyUIDamage(int damageDealt, int casualties)
        {
            var uiManager = FindFirstObjectByType<UI.BattleUIManager>();
            if (uiManager != null)
            {
                string text = $"-{damageDealt}";
                if (casualties > 0)
                {
                    // Rich text formatting: smaller and gray for casualties
                    text += $"\n<color=#cccccc><size=75%>-{casualties} Dead</size></color>";
                }

                // Spawn well above the unit
                uiManager.SpawnDamageText(transform.position + Vector3.up * 1.8f, text, Color.red);
            }
        }

        /// <summary>
        /// Updates the overlay text display.
        /// </summary>
        public void UpdateVisualLabels()
        {
            if (stackSizeText != null)
            {
                if (count > 0)
                {
                    stackSizeText.text = count.ToString();
                }
                else
                {
                    stackSizeText.text = "Dead";
                }
                ResizeStackBadgeBackground();
            }
        }

        private bool hasRetaliatedThisRound = false;
        private bool hasHadVanguardRetaliationThisRound = false;
        public bool HasRetaliatedThisRound => hasRetaliatedThisRound;

        /// <summary>
        /// Resets the retaliation flag so this stack can strike back again.
        /// </summary>
        public void ResetRetaliation()
        {
            hasRetaliatedThisRound = false;
            hasHadVanguardRetaliationThisRound = false;
            _retaliationsSinceTurn = 0;
            Debug.Log($"[CreatureStack] Retaliation reset for {gameObject.name}");
        }

        /// <summary>
        /// A shooter unit is blocked if at least one active enemy stack touches any tile of its footprint
        /// (8-way adjacency, full 2x2 footprint for Large creatures on either side).
        /// </summary>
        public bool IsBlocked()
        {
            var turnManager = FindFirstObjectByType<Turns.TurnManager>();
            if (turnManager == null) return false;

            int selfSpan = IsLarge ? 1 : 0;
            foreach (var other in turnManager.ActiveStacks)
            {
                if (other == null || other.IsDead || other.IsInvisible || other.IsObject || other.PlayerIndex == this.playerIndex) continue;

                int otherSpan = other.IsLarge ? 1 : 0;
                Vector2Int otherPos = other.GridPosition;
                bool touchesX = otherPos.x <= gridPosition.x + selfSpan + 1 && otherPos.x + otherSpan >= gridPosition.x - 1;
                bool touchesY = otherPos.y <= gridPosition.y + selfSpan + 1 && otherPos.y + otherSpan >= gridPosition.y - 1;
                if (touchesX && touchesY) return true;
            }
            return false;
        }

        /// <summary>
        /// Returns true if the stack is a ranged unit, has ammo left, and is not currently blocked by adjacent enemies.
        /// </summary>
        public bool CanShoot()
        {
            if (creatureData == null) return false;
            return creatureData.IsRanged && currentAmmo > 0 && Confusion < 100 && !IsBlocked();
        }

        /// <summary>
        /// Instantly rotates the stack to face its default opposing direction
        /// (+Z/-Z on 10x12 vertical grids, +X/-X on horizontal grids).
        /// </summary>
        public void FaceDefaultDirection()
        {
            var gridManager = FindFirstObjectByType<Grid.GridManager>();
            bool isVerticalLayout = gridManager != null && gridManager.Width < gridManager.Height;
            Vector3 facing;
            if (isVerticalLayout)
            {
                facing = (playerIndex == 1) ? Vector3.forward : Vector3.back;
            }
            else
            {
                facing = (playerIndex == 1) ? Vector3.right : Vector3.left;
            }
            transform.rotation = Quaternion.LookRotation(facing);
        }

        /// <summary>
        /// Rotates the stack to face a target's world position.
        /// </summary>
        public void FaceTarget(Vector3 targetPos)
        {
            Vector3 dir = targetPos - transform.position;
            dir.y = 0f;
            if (dir.sqrMagnitude > 0.0001f)
            {
                transform.rotation = Quaternion.LookRotation(dir.normalized);
            }
        }

        /// <summary>
        /// Performs a melee attack against a target stack.
        /// Deals damage, waits, and triggers retaliation.
        /// </summary>
        public System.Collections.IEnumerator MeleeAttackCoroutine(CreatureStack target, System.Action onComplete)
        {
            // Running into an invisible enemy on the way already used up the attack
            if (target == null || target.IsDead || this.IsDead || _wasIntercepted)
            {
                onComplete?.Invoke();
                yield break;
            }

            BeginAnimation();
            bool animEnded = false;
            try
            {
                // Roll camera chance if we didn't move (already adjacent)
                if (!_hasRolledCameraThisAction)
                {
                    _useCinematicCameraForCurrentAttack = (UnityEngine.Random.value < 0.5f);
                    _hasRolledCameraThisAction = true;
                }

                // Trigger cinematic camera strike
                var camController = FindFirstObjectByType<HommClone.CameraControl.BattleCameraController>();
                if (camController != null && _useCinematicCameraForCurrentAttack)
                {
                    camController.StartCinematicStrike(transform.position, target.transform.position);
                }

                yield return FightInMeleeCoroutine(target);

                // Restore default facing directions for both if they still exist
                if (this != null)
                {
                    FaceDefaultDirection();
                }
                if (target != null && !target.IsDead)
                {
                    target.FaceDefaultDirection();
                }

                // Exit cinematic camera strike and wait for transition
                if (camController != null && _useCinematicCameraForCurrentAttack)
                {
                    camController.StopCinematicStrike();
                    yield return new WaitForSeconds(0.8f);
                }

                if (CanReturnToOrigin())
                {
                    yield return MoveAlongPathCoroutine(_returnPath, null);
                }

                _hasRolledCameraThisAction = false;
                EndAnimation();
                animEnded = true;
                onComplete?.Invoke();
            }
            finally
            {
                if (!animEnded) EndAnimation();
            }
        }

        /// <summary>
        /// Exchanges the blows of a melee attack: Wheeling Attack on the way in, strike, Cleave, helpers, Acid Blood,
        /// Fear, retaliation and the second strike.
        /// </summary>
        private System.Collections.IEnumerator FightInMeleeCoroutine(CreatureStack target)
        {
            FaceTarget(target.transform.position);

            // Wait a short moment for the camera to zoom in before applying damage
            yield return new WaitForSeconds(0.5f);
            if (target == null || target.IsDead) yield break;

            int tilesWalked = _tilesWalked;
            bool canRetaliate = target.CanRetaliateAgainst(this, tilesWalked);
            Reveal();

            List<CreatureStack> passed = FindStacksAlongRoute(target, _returnPath);
            if (passed.Count > 0)
            {
                yield return PlaySwingCoroutine();
                StrikeInPassing(passed, tilesWalked);
                yield return WaitForAnimationsCoroutine(0.9f, this);
                if (IsDead) yield break;
            }

            yield return PlaySwingCoroutine();
            if (target == null || target.IsDead) yield break;

            if (RoarAtEnemies(target)) canRetaliate = false;
            // A target put to sleep stays unable to answer this attack, even if a helper wakes it
            if (StrikeInMelee(target, tilesWalked, out int kills) || target.IsAsleep) canRetaliate = false;

            if (kills > 0 && !IsDead && !target.IsDead && CombatAbilities.Has(CombatAbility.Cleave))
            {
                yield return WaitForAnimationsCoroutine(0.9f, this);
                yield return PlaySwingCoroutine();
                StrikeInMelee(target, tilesWalked, out _);
            }

            yield return CallHelpersCoroutine(target);
            target.SplashAcid(this);

            if (kills >= 0 && TriggersFear(target))
            {
                canRetaliate = false;
                List<Vector2Int> fleePath = FindFearFleePath(target, this);
                if (fleePath != null && fleePath.Count > 1)
                {
                    yield return new WaitForSeconds(0.25f);
                    yield return target.MoveAlongPathCoroutine(fleePath, null);
                }
            }

            if (canRetaliate && !IsDead && target.CanRetaliateAgainst(this, tilesWalked) && IsAdjacentTo(target))
            {
                yield return WaitForAnimationsCoroutine(1.2f, this, target);
                yield return target.RetaliateCoroutine(this);
                yield return WaitForAnimationsCoroutine(1.3f, this, target);
            }
            else
            {
                yield return WaitForAnimationsCoroutine(1.2f, this, target);
            }

            if (StrikesAgain(target))
            {
                FaceTarget(target.transform.position);
                yield return PlaySwingCoroutine();
                StrikeInMelee(target, tilesWalked, out _);
                yield return WaitForAnimationsCoroutine(1.2f, this, target);
            }
        }

        /// <summary>
        /// Waits at least this long, and until these stacks have finished what they are doing, so that nothing cuts off an animation.
        /// </summary>
        private static System.Collections.IEnumerator WaitForAnimationsCoroutine(float seconds, params CreatureStack[] stacks)
        {
            if (seconds > 0f) yield return new WaitForSeconds(seconds);
            float latest = Time.time + 4f; // An Animator that got stuck must not stop the battle
            while (Time.time < latest && System.Array.Exists(stacks, stack => stack != null && stack._animationDriver != null && (stack.IsDead ? stack._animationDriver.IsFalling : stack._animationDriver.IsBusy)))
            {
                yield return null;
            }
        }

        /// <summary>
        /// Plays the attack animation up to the moment the blow lands.
        /// </summary>
        private System.Collections.IEnumerator PlaySwingCoroutine()
        {
            yield return WaitForAnimationsCoroutine(0f, this);
            if (_animationDriver != null && _animationDriver.PlayAttack(0.35f))
            {
                yield return new WaitForSeconds(_animationDriver.LastAttackHitDelay);
            }
            else if (isActiveAndEnabled)
            {
                StartCoroutine(PlayVisualLungeCoroutine(0.28f, 0.24f));
            }

            if (HommClone.Audio.AudioManager.Instance != null && !HasOwnAttackSound)
            {
                HommClone.Audio.AudioManager.Instance.PlayMeleeSound();
            }
        }

        /// <summary>
        /// Lands one blow of this stack's own melee attack. `kills` is -1 when it misses.
        /// Returns true if the target is stunned and cannot strike back.
        /// </summary>
        private bool StrikeInMelee(CreatureStack target, int tilesWalked, out int kills)
        {
            float chance = GetTriggerChance(target);
            int rawDamage = CalculateRawDamage(DealsMaximumDamageTo(target));
            List<SideHit> sideHits = MeasureSideHits(target, true, tilesWalked, rawDamage);
            int damage = target.DodgesAttack(Traits) ? 0 : CombatRules.GetMeleeDamage(rawDamage, ToCombatant(), target.ToCombatant(), tilesWalked);
            if (damage > 0 && CombatAbilities.Has(CombatAbility.DeadlyStrike) && Triggers(CombatRules.DeadlyStrikeChance))
            {
                damage = CombatRules.GetDeadlyStrikeDamage(damage, target.count, target.MaxHealth);
                ShowEffect("Deadly Strike!", UI.MedievalUITheme.HexCrimson, "lands a", "Deadly Strike");
            }
            if (CombatAbilities.Has(CombatAbility.LiquidFlame)) IgniteGroundUnder(target);

            bool isStunned = false;
            int dealt = Hit(target, damage, "strikes", out kills);
            if (dealt > 0)
            {
                ApplyLastingEffects(target, dealt, chance);
                DrainMana(target);
                Entangle(target);
                isStunned = ApplyMeleeControl(target, chance, tilesWalked) | CastAttackSpells(target, chance, isMelee: true);
                SufferFireShield(target, dealt);
                SufferBlades(target, dealt);
            }
            if (CombatAbilities.Has(CombatAbility.StormStrike)) ShowStorm(target, sideHits);
            LandSideHits(sideHits, true, "also hits");
            return isStunned;
        }

        /// <summary>
        /// Deals the damage of one blow and logs it. Returns the health the target really lost, 0 for a miss.
        /// </summary>
        private int Hit(CreatureStack target, int damage, string verb, out int kills)
        {
            // Turn target toward attacker so Hit / Die animations face the incoming strike
            target.FaceTarget(transform.position);
            int countBefore = target.count;
            int healthBefore = target.TotalHealth + target._bonusHealth;
            target.TakeDamage(damage);
            kills = damage > 0 ? countBefore - target.count : -1;
            CountFrags(target, kills);
            UI.BattleUIManager.LogCombatEvent(
                $"{UI.BattleUIManager.FormatParticipantTag(Name, playerIndex)} {verb} {UI.BattleUIManager.FormatParticipantTag(target.Name, target.PlayerIndex)}{FormatAttackOutcome(damage, kills)}.");
            return Mathf.Min(Mathf.Max(0, damage), healthBefore - target.TotalHealth - target._bonusHealth); // A phantom loses more than it is dealt
        }

        // --- Attacks that hit several stacks ---

        /// <summary>
        /// Somebody other than the target whom an attack hits.
        /// </summary>
        public struct SideHit
        {
            public CreatureStack stack;
            public float share;
            public float chance;
            public int minDamage;
            public int maxDamage;
        }

        /// <summary>
        /// This attack as the area rules see it, with nothing rolled yet.
        /// </summary>
        private AttackArea GetAttackArea(CreatureStack target, bool isMelee, int tilesWalked)
        {
            return new AttackArea
            {
                traits = Traits,
                abilities = CombatAbilities,
                isMelee = isMelee,
                attacker = gridPosition,
                isAttackerLarge = IsLarge,
                target = target.gridPosition,
                isTargetLarge = target.IsLarge,
                tilesWalked = tilesWalked,
                luck = Luck,
                flamewaveChance = GetTriggerChance(target),
                breathSide = AttackArea.AnySide
            };
        }

        private List<SideHit> FindSideHits(in AttackArea area, CreatureStack target)
        {
            var hits = new List<SideHit>();
            var stacks = new AreaStack[_allBattleStacks.Count];
            for (int i = 0; i < stacks.Length; i++)
            {
                CreatureStack stack = _allBattleStacks[i];
                if (stack == null) continue;
                stacks[i] = new AreaStack
                {
                    position = stack.gridPosition,
                    isLarge = stack.IsLarge,
                    isAlive = !stack.IsDead && !stack._isDiving,
                    isFriendly = !IsHostileTo(stack),
                    traits = stack.Traits
                };
            }
            CombatRules.FindVictims(area, stacks, stacks.Length, _allBattleStacks.IndexOf(this), _allBattleStacks.IndexOf(target));
            for (int i = 0; i < stacks.Length; i++)
            {
                if (stacks[i].share > 0f) hits.Add(new SideHit { stack = _allBattleStacks[i], share = stacks[i].share, chance = stacks[i].chance });
            }
            return hits;
        }

        /// <summary>
        /// Rolls the random parts of the attack's area and measures everyone in it, before anybody gets hurt or moves.
        /// </summary>
        private List<SideHit> MeasureSideHits(CreatureStack target, bool isMelee, int tilesWalked, int rawDamage)
        {
            if (!CombatRules.HasArea(CombatAbilities, Traits, isMelee)) return null;

            AttackArea area = GetAttackArea(target, isMelee, tilesWalked);
            if (CombatAbilities.Has(CombatAbility.Flamewave))
            {
                bool isWave = Triggers(area.flamewaveChance);
                area.flamewaveChance = isWave ? 1f : 0f;
                if (isWave) ShowEffect("Flamewave!", "#ff7733", "unleashes a", "Flamewave");
            }
            if (CombatAbilities.Has(CombatAbility.PrismaticBreath))
            {
                area.breathSide = BattleRng.Shared.NextInt(-1, 2);
                area.breathTiles = CombatRules.GetPrismaticTiles(BattleRng.Shared.NextInt(1, 11), area.luck);
            }

            int distance = GetRangedDistance(target);
            List<SideHit> hits = FindSideHits(area, target);
            for (int i = 0; i < hits.Count; i++)
            {
                SideHit hit = hits[i];
                hit.maxDamage = hit.stack.DodgesAttack(Traits) ? 0 : GetSideDamage(hit, rawDamage, isMelee, tilesWalked, distance);
                hits[i] = hit;
            }
            return hits;
        }

        private int GetSideDamage(in SideHit hit, int rawDamage, bool isMelee, int tilesWalked, int distance)
        {
            int raw = CombatRules.GetPartialDamage(rawDamage, hit.share);
            return isMelee
                ? CombatRules.GetMeleeDamage(raw, ToCombatant(), hit.stack.ToCombatant(), tilesWalked)
                : GetShotDamage(raw, hit.stack, distance);
        }

        /// <summary>
        /// Shows how the lightning of a Storm Strike jumps from the target to everybody else it hits.
        /// </summary>
        private void ShowStorm(CreatureStack target, List<SideHit> hits)
        {
            SpellBurstVfx.StrikeLightning(target);
            if (hits != null) SpellBurstVfx.Spread(target, hits.ConvertAll(hit => hit.stack), 0.14f);
        }

        private void LandSideHits(List<SideHit> hits, bool isMelee, string verb)
        {
            if (hits == null) return;
            foreach (SideHit hit in hits)
            {
                if (!isMelee && ShowDampening(hit.stack)) continue;
                float chance = GetTriggerChance(hit.stack);
                int dealt = Hit(hit.stack, hit.maxDamage, verb, out _);
                if (dealt == 0) continue;
                ApplyLastingEffects(hit.stack, dealt, chance);
                if (!isMelee) continue;
                SufferFireShield(hit.stack, dealt);
                SufferBlades(hit.stack, dealt);
            }
        }

        /// <summary>
        /// Shows that Dampen Magic absorbed this stack's shot. Returns false if it did not.
        /// </summary>
        private bool ShowDampening(CreatureStack target)
        {
            if (!CombatRules.IsDampened(Traits, target.ToCombatant())) return false;
            target.ShowEffect("Protected!", "#88ccff", "is protected by", "Dampen Magic");
            return true;
        }

        /// <summary>
        /// Who else an attack would hit, for the previews. `route` is the walk to the attack tile, and `tiles` receives
        /// every tile the attack can reach besides the target's.
        /// </summary>
        public List<SideHit> PreviewSideHits(CreatureStack target, bool isMelee, Vector2Int attackFrom, int tilesWalked, List<Vector2Int> route, HashSet<Vector2Int> tiles)
        {
            Vector2Int realPosition = gridPosition;
            bool hadMoved = _hasMoved;
            gridPosition = attackFrom;
            _hasMoved |= attackFrom != realPosition;

            var hits = new List<SideHit>();
            if (CombatRules.HasArea(CombatAbilities, Traits, isMelee))
            {
                AttackArea area = GetAttackArea(target, isMelee, tilesWalked);
                hits = FindSideHits(area, target);
                var gridManager = FindFirstObjectByType<GridManager>();
                for (int x = 0; gridManager != null && x < gridManager.Width; x++)
                {
                    for (int y = 0; y < gridManager.Height; y++)
                    {
                        if (CombatRules.IsTileInArea(area, new Vector2Int(x, y))) tiles.Add(new Vector2Int(x, y));
                    }
                }
            }
            if (isMelee)
            {
                foreach (CreatureStack passed in FindStacksAlongRoute(target, route))
                {
                    hits.Add(new SideHit { stack = passed, share = CombatRules.WheelingShare, chance = 1f });
                }
            }

            int distance = GetRangedDistance(target);
            GetRollRange(out int lowestRoll, out int highestRoll);
            for (int i = 0; i < hits.Count; i++)
            {
                SideHit hit = hits[i];
                hit.minDamage = GetSideDamage(hit, lowestRoll, isMelee, tilesWalked, distance);
                hit.maxDamage = GetSideDamage(hit, highestRoll, isMelee, tilesWalked, distance);
                hits[i] = hit;
            }

            gridPosition = realPosition;
            _hasMoved = hadMoved;
            hits.RemoveAll(hit => hit.stack.IsHiddenFrom(playerIndex));
            return hits;
        }

        /// <summary>
        /// Enemies a Wheeling Attack hits on its way to the target.
        /// </summary>
        private List<CreatureStack> FindStacksAlongRoute(CreatureStack target, List<Vector2Int> route)
        {
            var passed = new List<CreatureStack>();
            if (route == null || !CombatAbilities.Has(CombatAbility.WheelingAttack)) return passed;
            foreach (CreatureStack other in _allBattleStacks)
            {
                if (other == null || other == target || other.IsDead || !IsHostileTo(other)) continue;
                if (route.Exists(tile => CombatRules.GetFootprintDistance(tile, IsLarge, other.gridPosition, other.IsLarge) <= 1)) passed.Add(other);
            }
            return passed;
        }

        private void StrikeInPassing(List<CreatureStack> passed, int tilesWalked)
        {
            int rawDamage = CalculateRawDamage();
            var hits = new List<SideHit>();
            foreach (CreatureStack stack in passed)
            {
                var hit = new SideHit { stack = stack, share = CombatRules.WheelingShare };
                hit.maxDamage = stack.DodgesAttack(Traits) ? 0 : GetSideDamage(hit, rawDamage, true, tilesWalked, 0);
                hits.Add(hit);
            }
            LandSideHits(hits, true, "strikes in passing");
        }

        /// <summary>
        /// Friendly stacks that join an attack on an enemy beside them: Pack Hunter and Lizard Bite.
        /// </summary>
        private List<CreatureStack> FindHelpers(CreatureStack target)
        {
            if (target.playerIndex == playerIndex) return new List<CreatureStack>(); // Nobody joins an attack on a friend
            return _allBattleStacks.FindAll(stack => stack != null && stack != this && !stack.IsDead && !stack.MissesTurn &&
                stack.playerIndex == playerIndex && GetAssistShare(stack) > 0f && stack.IsAdjacentTo(target));
        }

        private float GetAssistShare(CreatureStack helper) => CombatRules.GetAssistShare(helper.CombatAbilities, helper.creatureData == creatureData);

        private System.Collections.IEnumerator CallHelpersCoroutine(CreatureStack target)
        {
            if (target.IsDead) yield break;
            foreach (CreatureStack helper in FindHelpers(target))
            {
                if (target.IsDead) yield break;
                helper.FaceTarget(target.transform.position);
                yield return new WaitForSeconds(0.5f);
                yield return helper.PlaySwingCoroutine();
                helper.JoinAttack(target, GetAssistShare(helper));
                yield return WaitForAnimationsCoroutine(0.6f, helper);
                helper.FaceDefaultDirection();
            }
        }

        private void JoinAttack(CreatureStack target, float share)
        {
            float chance = GetTriggerChance(target);
            int rawDamage = CombatRules.GetPartialDamage(CalculateRawDamage(), share);
            int damage = target.DodgesAttack(Traits) ? 0 : CombatRules.GetMeleeDamage(rawDamage, ToCombatant(), target.ToCombatant(), 0);
            int dealt = Hit(target, damage, share < 1f ? "bites" : "joins the attack on", out _);
            if (dealt > 0) ApplyLastingEffects(target, dealt, chance);
        }

        /// <summary>
        /// Acid Blood: a surviving stack that was attacked splashes the enemies on the attacker's side.
        /// </summary>
        private void SplashAcid(CreatureStack attacker)
        {
            if (IsDead || !CombatAbilities.Has(CombatAbility.AcidBlood)) return;
            List<CreatureStack> victims = FindAcidVictims(attacker);
            if (victims.Count == 0) return;

            int rawDamage = CombatRules.GetPartialDamage(CalculateRawDamage(), CombatRules.AcidBloodShare);
            int[] damage = new int[victims.Count];
            for (int i = 0; i < damage.Length; i++)
            {
                damage[i] = victims[i].DodgesAttack(Traits) ? 0 : CombatRules.GetRetaliationDamage(rawDamage, ToCombatant(), victims[i].ToCombatant(), 0);
            }
            for (int i = 0; i < damage.Length; i++) Hit(victims[i], damage[i], "splashes acid on", out _);
        }

        private List<CreatureStack> FindAcidVictims(CreatureStack attacker)
        {
            return _allBattleStacks.FindAll(stack => stack != null && !stack.IsDead && stack.playerIndex != playerIndex &&
                CombatRules.IsInAcidSplash(gridPosition, IsLarge, attacker.gridPosition, attacker.IsLarge, stack.gridPosition, stack.IsLarge));
        }

        private void IgniteGroundUnder(CreatureStack target)
        {
            var turnManager = FindFirstObjectByType<Turns.TurnManager>();
            if (turnManager == null) return;
            turnManager.IgniteGround(target.gridPosition, target.IsLarge, CombatRules.GetGroundFireDamage(count), CombatRules.GetGroundFireTicks(Initiative));
            target.ShowEffect("Liquid Flame!", "#ff7733", "stands in", "liquid flame");
        }

        /// <summary>
        /// Entangling Roots hold whoever this stack hits in melee until the two are apart.
        /// </summary>
        private void Entangle(CreatureStack target)
        {
            if (target.IsDead || target.IsObject || target.playerIndex == playerIndex || !CombatAbilities.Has(CombatAbility.EntanglingRoots) || target.IsHeldBy(this)) return;
            if (!target._entanglers.Contains(this)) target._entanglers.Add(this);
            target.ShowEffect("Entangled!", "#66aa44", "is held by", "Entangling Roots");
        }

        /// <summary>
        /// Rolls Fear Attack after a strike that did not miss. A panicking target loses its ATB and flees.
        /// </summary>
        private bool TriggersFear(CreatureStack target)
        {
            if (target.IsDead || creatureData == null || !creatureData.HasFearAttack || target.IsImmuneToMindMagic || target.IsObject) return false;
            if (!Triggers(creatureData.GetFearAttackTriggerChance())) return false;

            target.SetATB(0f);
            target.ShowEffect("Fear!\n<size=75%>ATB Reset</size>", "#c080ff", "panics in", "fear");
            return true;
        }

        /// <summary>
        /// Whether Double Attack or a lucky Assault grants another strike once the target has retaliated.
        /// </summary>
        private bool StrikesAgain(CreatureStack target)
        {
            if (IsDead || target.IsDead || !IsAdjacentTo(target)) return false;
            if (CombatAbilities.Has(CombatAbility.DoubleAttack)) return true;
            return CombatAbilities.Has(CombatAbility.Assault) && Triggers(GetTriggerChance(target));
        }

        private bool CanReturnToOrigin()
        {
            return !IsDead && _returnPath != null && CombatAbilities.Has(CombatAbility.StrikeAndReturn) && IsFree(_returnPath[_returnPath.Count - 1]);
        }

        private bool IsFree(Vector2Int position)
        {
            var gridManager = FindFirstObjectByType<GridManager>();
            if (gridManager == null) return false;
            if (IsLarge) return gridManager.IsAreaClearForLarge(position, this);
            Tile tile = gridManager.GetTileAt(position);
            CreatureStack occupant = gridManager.GetCreatureAt(position);
            return tile != null && !tile.IsObstacle && (occupant == null || occupant == this);
        }

        /// <summary>
        /// What to expect of an attack beyond its damage, one line per ability, for the attack tooltips.
        /// </summary>
        public string DescribeAttackEffects(CreatureStack target, bool isMelee, int tilesWalked)
        {
            CombatAbility abilities = CombatAbilities;
            if (target.IsObject) // Nothing else works on crystals, barriers and hives
            {
                abilities &= CombatAbility.LiquidFlame | CombatAbility.DoubleAttack | CombatAbility.DoubleShot | CombatAbility.Cleave |
                             CombatAbility.Assault | CombatAbility.DeadlyStrike;
            }
            float chance = GetTriggerChance(target);
            var notes = new System.Text.StringBuilder();
            if (CombatRules.CanMiss(Traits, target.Traits)) notes.Append($"\nChance to miss: {CombatRules.IncorporealMissChance:P0}");
            if (LifeDrain > 0f) notes.Append($"\nDrains life: {LifeDrain:P0} of the damage");
            if (!isMelee && Confusion > 0) notes.Append($"\nConfused: -{Confusion}% damage");
            if (isMelee && target.Confusion > 0 && target.Confusion < 100) notes.Append($"\nConfused: -{target.Confusion}% retaliation damage");
            if (target.IsBlind) notes.Append("\nEnds its Blindness");
            if (abilities.Has(CombatAbility.CripplingWound)) notes.Append($"\nCrippling Wound: {chance:P0}");
            if (abilities.Has(CombatAbility.MarkOfFire)) notes.Append($"\nMark of Fire: {chance:P0}");
            notes.Append(DescribeHitSpells(target, chance, isMelee));
            if (abilities.Has(CombatAbility.Flamewave)) notes.Append($"\nFlamewave: {chance:P0}");
            if (target.CombatAbilities.Has(CombatAbility.AcidBlood)) notes.Append("\nSplashes Acid Blood when attacked");
            foreach (CreatureStack helper in FindHelpers(target)) notes.Append($"\nJoined by: {helper.Name}");

            if (!isMelee)
            {
                if (CombatRules.IsDampened(Traits, target.ToCombatant())) notes.Append("\nProtected by Dampen Magic");
                if (abilities.Has(CombatAbility.DoubleShot)) notes.Append("\nShoots twice");
                if (abilities.Has(CombatAbility.WardingArrows)) notes.Append($"\nWarding Arrows: {chance:P0}");
                if (abilities.Has(CombatAbility.ForceArrow)) notes.Append($"\nForce Arrow: {chance:P0}");
                return notes.ToString();
            }

            if (abilities.Has(CombatAbility.EntanglingRoots)) notes.Append("\nEntangles the target");
            if (abilities.Has(CombatAbility.LiquidFlame)) notes.Append($"\nSets the ground on fire ({CombatRules.GetGroundFireDamage(count)} damage)");
            if (abilities.Has(CombatAbility.DoubleAttack)) notes.Append("\nStrikes twice");
            if (abilities.Has(CombatAbility.Cleave)) notes.Append("\nStrikes again after a kill");
            if (abilities.Has(CombatAbility.Assault)) notes.Append($"\nSecond strike: {chance:P0}");
            if (abilities.Has(CombatAbility.DeadlyStrike)) notes.Append($"\nDeadly Strike: {CombatRules.DeadlyStrikeChance:P0}");
            if (abilities.Has(CombatAbility.Bash) && !CombatRules.IsImmuneToHitEffect(CombatAbility.Bash, target.Traits)) notes.Append($"\nBash: {chance:P0}");
            if (abilities.Has(CombatAbility.PawStrike)) notes.Append($"\nPaw Strike: {CombatRules.GetPawStrikeChance(chance, tilesWalked):P0}");
            if (abilities.Has(CombatAbility.BearRoar)) notes.Append($"\nBear Roar: {CombatRules.GetRoarChance(chance, target.IsLarge):P0}");
            if (abilities.Has(CombatAbility.Torpor) && !CombatRules.IsImmuneToHitEffect(CombatAbility.Torpor, target.Traits)) notes.Append($"\nTorpor: {chance:P0}");
            if (target.CombatAbilities.Has(CombatAbility.FireShield | CombatAbility.MagmaShield) &&
                !CombatRules.IsImmuneToSpell(Traits, SpellEffectKind.Damage, SpellElement.Fire))
            {
                notes.Append("\nBurned by its Fire Shield");
            }
            if (target.Traits.Has(CreatureTrait.BladeBarrier)) notes.Append("\nTakes as much damage as it deals");
            return notes.ToString();
        }

        // --- On-hit abilities ---

        /// <summary>
        /// Chance of this stack's on-hit abilities to trigger against the target.
        /// </summary>
        public float GetTriggerChance(CreatureStack target) => CombatRules.GetTriggerChance(TotalHealth, target.TotalHealth);

        private static bool Triggers(float chance) => chance >= 1f || BattleRng.Shared.NextFloat() < chance;

        private bool RollsEffect(CombatAbility ability, CreatureStack target, float chance)
        {
            return CombatAbilities.Has(ability) && !CombatRules.IsImmuneToHitEffect(ability, target.Traits) && Triggers(chance);
        }

        /// <summary>
        /// Vampires deal their maximum damage to sleeping stacks.
        /// </summary>
        private bool DealsMaximumDamageTo(CreatureStack target) => target.IsAsleep && CombatAbilities.Has(CombatAbility.LifeDrain);

        /// <summary>
        /// Shows an effect on this stack as floating text and in the combat log.
        /// </summary>
        private void ShowEffect(string floatingText, string hexColor, string logText, string logHighlight)
        {
            var uiManager = FindFirstObjectByType<UI.BattleUIManager>();
            if (uiManager != null)
            {
                uiManager.SpawnDamageText(transform.position + Vector3.up * 2.2f, $"<color={hexColor}>{floatingText}</color>", Color.white);
            }
            UI.BattleUIManager.LogCombatEvent($"{UI.BattleUIManager.FormatParticipantTag(Name, playerIndex)} {logText} <color={hexColor}>{logHighlight}</color>.");
        }

        /// <summary>
        /// Effects of every hit, whether from an attack, a shot or a retaliation.
        /// </summary>
        private void ApplyLastingEffects(CreatureStack target, int dealt, float chance)
        {
            CombatAbility abilities = CombatAbilities;
            float lifeDrain = LifeDrain;
            if (lifeDrain > 0f) Heal(Mathf.RoundToInt(dealt * lifeDrain));
            if (target.IsDead || target.IsObject) return;

            if (abilities.Has(CombatAbility.WeakeningStrike))
            {
                target.AddAttackBonus(-CombatRules.GetWeakening(target.AttackBeforeAuras));
                if (!target.Traits.Has(CreatureTrait.Armoured))
                {
                    target.AddDefenseBonus(-CombatRules.GetWeakening(target.DefenseBeforeAuras - target.ExpiringDefenseBonus));
                }
                target.ShowEffect("Weakened!", "#c0a060", "is", "weakened");
            }
            if (abilities.Has(CombatAbility.Poison | CombatAbility.StrongPoison) && !CombatRules.IsImmuneToHitEffect(CombatAbility.Poison, target.Traits))
            {
                target.TakePoison(CombatRules.GetPoisonDamage(abilities, count, out int turns), turns);
            }
            if (RollsEffect(CombatAbility.CripplingWound, target, chance)) target.SufferCripplingWound();
            if (RollsEffect(CombatAbility.MarkOfFire, target, chance)) target.SufferFireMark();
            CastHitSpells(target, chance, onEveryHit: true, isMelee: false);
        }

        private void SufferFireMark()
        {
            AddStatusEffect(new ActiveStatusEffect { effectName = FireMarkEffect, duration = CombatRules.EffectTurns });
            ShowEffect("Mark of Fire!", "#ff7733", "bears a", "Mark of Fire");
        }

        /// <summary>
        /// Bash, Paw Strike and Torpor. Returns true if the target is stunned and cannot strike back.
        /// </summary>
        private bool ApplyMeleeControl(CreatureStack target, float chance, int tilesWalked)
        {
            if (target.IsDead) return false;
            bool isStunned = false;
            if (RollsEffect(CombatAbility.Bash, target, chance))
            {
                isStunned = true;
                target.SetATB(0f);
                target.ShowEffect("Bashed!", "#ffcc66", "is", "stunned");
            }
            if (RollsEffect(CombatAbility.PawStrike, target, CombatRules.GetPawStrikeChance(chance, tilesWalked)))
            {
                target.SetATB(0f);
                target.PushAwayFrom(this);
                target.ShowEffect("Paw Strike!", "#ffcc66", "is thrown back by a", "Paw Strike");
            }
            if (RollsEffect(CombatAbility.Torpor, target, chance))
            {
                target.AddStatusEffect(new ActiveStatusEffect { effectName = AsleepEffect, duration = CombatRules.EffectTurns });
                target.ShowEffect("Asleep!", "#9999ff", "falls", "asleep");
            }
            return isStunned;
        }

        /// <summary>
        /// Warding Arrows and Force Arrow. Returns true if the target is stunned and cannot shoot back.
        /// </summary>
        private bool ApplyShotControl(CreatureStack target, float chance)
        {
            if (target.IsDead) return false;
            if (RollsEffect(CombatAbility.WardingArrows, target, chance))
            {
                target.SetATB(Mathf.Max(0f, target.ATB - CombatRules.WardingAtbLoss));
                target.ShowEffect("Delayed!", "#ffcc66", "is delayed by", "Warding Arrows");
            }
            if (!RollsEffect(CombatAbility.ForceArrow, target, chance)) return false;
            target.SetATB(0f);
            target.PushAwayFrom(this);
            target.ShowEffect("Stunned!", "#ffcc66", "is stunned by a", "Force Arrow");
            return true;
        }

        /// <summary>
        /// Bear Roar: every enemy in front may lose its ATB. If any does, nobody strikes back and the bear is emboldened.
        /// </summary>
        private bool RoarAtEnemies(CreatureStack target)
        {
            if (!CombatAbilities.Has(CombatAbility.BearRoar)) return false;

            bool hasFrightened = false;
            foreach (CreatureStack other in _allBattleStacks)
            {
                if (other == null || other.IsDead || other.IsObject || !IsHostileTo(other)) continue;
                if (!CombatRules.IsInFront(gridPosition, IsLarge, target.gridPosition, target.IsLarge, other.gridPosition, other.IsLarge)) continue;
                if (!Triggers(CombatRules.GetRoarChance(GetTriggerChance(other), other.IsLarge))) continue;
                hasFrightened = true;
                other.SetATB(0f);
                other.ShowEffect("Frightened!", "#c080ff", "is frightened by the", "Bear Roar");
            }
            if (!hasFrightened) return false;

            AddStatusEffect(new ActiveStatusEffect
            {
                effectName = RoarEffect,
                duration = CombatRules.EffectTurns,
                onRemove = stack =>
                {
                    stack.AddMoraleModifier(-1);
                    stack._bonusHealth = 0;
                }
            });
            AddMoraleModifier(1);
            _bonusHealth = Mathf.RoundToInt(TotalHealth * CombatRules.RoarHealthBonus);
            return true;
        }

        private void DrainMana(CreatureStack target)
        {
            if (!CombatAbilities.Has(CombatAbility.ManaDrain)) return;
            int drained = Mathf.Min(count, target.currentMana);
            if (drained <= 0) return;
            target.ConsumeMana(drained);
            UI.BattleUIManager.LogCombatEvent(
                $"{UI.BattleUIManager.FormatParticipantTag(Name, playerIndex)} drains <b>{drained}</b> mana from {UI.BattleUIManager.FormatParticipantTag(target.Name, target.PlayerIndex)}.");
            Heal(drained * CombatRules.HealthPerDrainedMana);
        }

        /// <summary>
        /// Burns this stack for striking a Fire Shield or Magma Shield in melee.
        /// </summary>
        private void SufferFireShield(CreatureStack target, int dealt)
        {
            if (!target.CombatAbilities.Has(CombatAbility.FireShield | CombatAbility.MagmaShield)) return;
            GetNeighbourTraits(out CreatureTrait allies, out CreatureTrait enemies);
            int damage = CombatRules.GetFireShieldDamage(dealt, target.CombatAbilities, Traits, allies, enemies, FireMark);
            SufferEffectDamage(damage, $"is burned by the <color=#FF7733>Fire Shield</color> of {UI.BattleUIManager.FormatParticipantTag(target.Name, target.PlayerIndex)}", target);
        }

        /// <summary>
        /// Damage from an effect instead of a hit, so it does not wake the stack.
        /// </summary>
        /// <param name="source">Stack that answers for the kills, if any.</param>
        private void SufferEffectDamage(int damage, string logText, CreatureStack source = null)
        {
            if (damage <= 0) return;
            int countBefore = count;
            TakeDamage(damage, isHit: false);
            UI.BattleUIManager.LogCombatEvent(
                $"{UI.BattleUIManager.FormatParticipantTag(Name, playerIndex)} {logText}{FormatAttackOutcome(damage, countBefore - count)}.");
            if (source != null) source.CountFrags(this, countBefore - count);
        }

        /// <summary>
        /// Restores health and revives fallen creatures, up to the starting stack size.
        /// </summary>
        private void Heal(int amount)
        {
            if (IsDead || creatureData == null) return;
            int healthBefore = TotalHealth;
            int countBefore = count;
            CombatRules.Heal(ref count, ref currentHealth, MaxHealth, StartingCount, amount);
            int healed = TotalHealth - healthBefore;
            if (healed <= 0) return;

            UpdateVisualLabels();
            string revived = count > countBefore ? $" ({count - countBefore} revived)" : "";
            ShowEffect($"+{healed}", UI.MedievalUITheme.HexEmerald, "recovers", $"{healed} health{revived}");
        }

        /// <summary>
        /// The Regeneration ability heals the wounded top creature at the start of the stack's turn, but revives nobody.
        /// The spell of that name does both.
        /// </summary>
        public void Regenerate()
        {
            if (CombatAbilities.Has(CombatAbility.Regeneration) && currentHealth < MaxHealth)
            {
                int amount = BattleRng.Shared.NextInt(CombatRules.MinRegeneration, CombatRules.MaxRegeneration + 1);
                Heal(Mathf.Min(amount, MaxHealth - currentHealth));
            }
            HealFromBlessing();
        }

        private void TakePoison(int damage, int turns)
        {
            ActiveStatusEffect current = FindEffect(PoisonEffect);
            if (current != null && !CombatRules.ReplacesPoison(damage, turns, current.damagePerTurn, current.duration)) return;
            AddStatusEffect(new ActiveStatusEffect { effectName = PoisonEffect, duration = turns, damagePerTurn = damage, hasOwnClock = true });
            ShowEffect("Poisoned!", "#88cc44", "is", "poisoned");
        }

        /// <summary>
        /// Takes one dose of poison at the start of the stack's turn.
        /// </summary>
        public void SufferPoison()
        {
            ActiveStatusEffect poison = FindEffect(PoisonEffect);
            if (poison == null) return;
            if (--poison.duration <= 0) activeEffects.Remove(poison);
            SufferEffectDamage(poison.damagePerTurn, "suffers from <color=#88cc44>poison</color>");
        }

        private void SufferCripplingWound()
        {
            RemoveEffect(CrippledEffect);
            int speedLoss = CombatRules.GetCripplingSpeedLoss(SpeedBeforeRoots);
            CrippledSpeedLoss = speedLoss;
            float initiativeLoss = InitiativeBeforeControl * CombatRules.CripplingInitiativeLoss;
            AddSpeedModifier(-speedLoss);
            AddInitiativeModifier(-initiativeLoss);
            AddStatusEffect(new ActiveStatusEffect
            {
                effectName = CrippledEffect,
                duration = CombatRules.EffectTurns,
                initiativeChange = -initiativeLoss,
                onRemove = stack =>
                {
                    stack.AddSpeedModifier(speedLoss);
                    stack.AddInitiativeModifier(initiativeLoss);
                }
            });
            ShowEffect("Crippled!", "#cc6666", "suffers a", "Crippling Wound");
        }

        /// <summary>
        /// Battle Rage starts, or starts over, whenever the stack survives damage. It never adds up.
        /// </summary>
        private void StartBattleRage()
        {
            if (!CombatAbilities.Has(CombatAbility.BattleRage)) return;
            RemoveEffect(RageEffect);
            AddAttackBonus(CombatRules.BattleRageAttack);
            AddInitiativeModifier(CombatRules.BattleRageInitiative);
            AddStatusEffect(new ActiveStatusEffect
            {
                effectName = RageEffect,
                duration = CombatRules.EffectTurns,
                initiativeChange = CombatRules.BattleRageInitiative,
                onRemove = stack =>
                {
                    stack.AddAttackBonus(-CombatRules.BattleRageAttack);
                    stack.AddInitiativeModifier(-CombatRules.BattleRageInitiative);
                }
            });
        }

        /// <summary>
        /// Gives every friendly Enraged stack its Attack for the death of this one.
        /// </summary>
        private void EnrageAllies()
        {
            foreach (CreatureStack ally in _allBattleStacks)
            {
                if (ally == null || ally == this || ally.IsDead || ally.playerIndex != playerIndex || !ally.CombatAbilities.Has(CombatAbility.Enraged)) continue;
                int bonus = CombatRules.GetEnragedBonus(StartingPower, ally.StartingPower);
                ally.AddAttackBonus(bonus);
                ally.ShowEffect($"Enraged! +{bonus} Attack", UI.MedievalUITheme.HexCrimson, "is", $"enraged (+{bonus} Attack)");
            }
        }

        /// <summary>
        /// Knocks the stack back one tile, unless something is in the way, it holds its ground or its roots hold an enemy.
        /// </summary>
        private void PushAwayFrom(CreatureStack attacker)
        {
            if (IsAnchored) return;
            Vector2Int destination = gridPosition + CombatRules.GetPushStep(attacker.gridPosition, attacker.IsLarge, gridPosition, IsLarge);
            if (destination != gridPosition && IsFree(destination)) PutAt(destination);
        }

        private System.Collections.IEnumerator SlideToGridPositionCoroutine(float duration)
        {
            Vector3 start = transform.position;
            Vector3 end = GetWorldPositionForGrid(gridPosition);
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.deltaTime)
            {
                transform.position = Vector3.Lerp(start, end, Mathf.SmoothStep(0f, 1f, elapsed / duration));
                yield return null;
            }
            SnapToGridPosition();
        }

        /// <summary>
        /// Performs a ranged attack against a target stack: one shot, or two with Double Shot, for one unit of ammo.
        /// Only creatures with Ranged Retaliation answer it.
        /// </summary>
        public System.Collections.IEnumerator RangedAttackCoroutine(CreatureStack target, System.Action onComplete)
        {
            if (target == null || target.IsDead || this.IsDead || !CanShoot())
            {
                onComplete?.Invoke();
                yield break;
            }

            BeginAnimation();
            bool animEnded = false;
            try
            {
                // Roll camera chance (ranged attack starts directly)
                _useCinematicCameraForCurrentAttack = (UnityEngine.Random.value < 0.5f);

                // Trigger cinematic camera strike
                var camController = FindFirstObjectByType<HommClone.CameraControl.BattleCameraController>();
                if (camController != null && _useCinematicCameraForCurrentAttack)
                {
                    camController.StartCinematicStrike(transform.position, target.transform.position);
                }

                // 1. Face target immediately before camera zoom and shot animation
                FaceTarget(target.transform.position);

                // Wait a short moment (0.5s) for the camera to zoom in before starting the shot
                yield return new WaitForSeconds(0.5f);

                if (target == null || target.IsDead || this == null || !CanShoot())
                {
                    if (camController != null && _useCinematicCameraForCurrentAttack) camController.StopCinematicStrike();
                    EndAnimation();
                    animEnded = true;
                    onComplete?.Invoke();
                    yield break;
                }

                bool canRetaliate = target.CanShootBackAt(this);
                Debug.Log($"[Ranged Attack] {gameObject.name} attacks {target.gameObject.name}. Ammo remaining: {currentAmmo - 1}/{creatureData.MaxAmmo}");
                currentAmmo--;
                Reveal();
                for (int shots = CombatAbilities.Has(CombatAbility.DoubleShot) ? 2 : 1; shots > 0 && !target.IsDead; shots--)
                {
                    FaceTarget(target.transform.position);
                    yield return PlayShotCoroutine(this, target);
                    if (target == null || target.IsDead) break;
                    if (Shoot(target, "shoots")) canRetaliate = false;
                    yield return WaitForAnimationsCoroutine(shots > 1 ? 0.7f : 1.8f, this, target);
                }

                yield return CallHelpersCoroutine(target);
                target.SplashAcid(this);

                if (canRetaliate && target != null && target.CanShootBackAt(this))
                {
                    target.FaceTarget(transform.position);
                    yield return PlayShotCoroutine(target, this);
                    target.ShootBack(this);
                    yield return WaitForAnimationsCoroutine(1.8f, this, target);
                }

                // 5. Restore default facing directions if they still exist
                if (this != null)
                {
                    FaceDefaultDirection();
                }
                if (target != null && !target.IsDead)
                {
                    target.FaceDefaultDirection();
                }

                // Exit cinematic camera strike and wait for transition
                if (camController != null && _useCinematicCameraForCurrentAttack)
                {
                    camController.StopCinematicStrike();
                    yield return new WaitForSeconds(0.8f);
                }

                EndAnimation();
                animEnded = true;
                onComplete?.Invoke();
            }
            finally
            {
                if (!animEnded) EndAnimation();
            }
        }

        /// <summary>
        /// Plays the shooting animation up to the moment the shot lands. Without a target it flies straight ahead.
        /// </summary>
        private static System.Collections.IEnumerator PlayShotCoroutine(CreatureStack shooter, CreatureStack target)
        {
            yield return WaitForAnimationsCoroutine(0f, shooter);
            Vector3 aim = target != null ? target.GetChestPosition() : shooter.GetChestPosition() + shooter.transform.forward * 6f;
            bool isAnimated = shooter._animationDriver != null && shooter._animationDriver.PlayAttack(0.30f, aim);
            if (HommClone.Audio.AudioManager.Instance != null && !shooter.HasOwnAttackSound)
            {
                HommClone.Audio.AudioManager.Instance.PlayRangedSound();
            }
            if (isAnimated)
            {
                yield return new WaitForSeconds(shooter._animationDriver.LastAttackHitDelay);
            }
            else if (shooter.isActiveAndEnabled)
            {
                shooter.StartCoroutine(shooter.PlayVisualLungeCoroutine(-0.10f, 0.20f));
            }
        }

        private bool HasOwnAttackSound => _animationDriver != null && _animationDriver.HasAttackSound;

        public Vector3 FeetPosition => _visualModelTransform != null ? _visualModelTransform.position : transform.position;

        public Vector3 GetChestPosition()
        {
            return FeetPosition + Vector3.up * (IsLarge ? 0.95f : 0.65f);
        }

        /// <summary>
        /// Lands one shot. Only a stack's own attacks spread to others, not its answers to somebody else's.
        /// Returns true if the target is stunned and cannot shoot back.
        /// </summary>
        private bool Shoot(CreatureStack target, string verb, bool isAnswer = false)
        {
            float chance = GetTriggerChance(target);
            int rawDamage = CalculateRawDamage();
            List<SideHit> sideHits = isAnswer ? null : MeasureSideHits(target, false, 0, rawDamage);
            int damage = target.DodgesAttack(Traits) ? 0 : GetShotDamage(rawDamage, target);

            bool isStunned = false;
            int dealt = ShowDampening(target) ? 0 : Hit(target, damage, verb, out _);
            if (dealt > 0)
            {
                ApplyLastingEffects(target, dealt, chance);
                isStunned = ApplyShotControl(target, chance) | (!isAnswer && CastAttackSpells(target, chance, isMelee: false));
            }
            LandSideHits(sideHits, false, "also hits");
            return isStunned;
        }

        /// <summary>
        /// Whether Ranged Retaliation lets this stack answer a shot.
        /// </summary>
        public bool CanShootBackAt(CreatureStack attacker)
        {
            return CombatAbilities.Has(CombatAbility.RangedRetaliation) && CanRetaliateAgainst(attacker, 0) && CanShoot();
        }

        private void ShootBack(CreatureStack attacker)
        {
            SpendRetaliation();
            currentAmmo--;
            Shoot(attacker, "shoots back at", isAnswer: true);
        }

        private void SpendRetaliation()
        {
            if (!HasUnlimitedRetaliation) hasRetaliatedThisRound = true;
            _retaliationsSinceTurn++;
            _lastAction = StackLastActionType.Retaliate;
        }

        private static List<Vector2Int> FindFearFleePath(CreatureStack fleeingStack, CreatureStack attacker)
        {
            if (fleeingStack == null || attacker == null || fleeingStack.IsDead) return null;
            if (fleeingStack.Traits.Has(CreatureTrait.HoldGround) && !fleeingStack._hasMoved) return null;

            var gridManager = FindFirstObjectByType<Grid.GridManager>();
            if (gridManager == null) return null;

            Dictionary<Vector2Int, List<Vector2Int>> reachable = gridManager.GetReachableTiles(
                fleeingStack.GridPosition,
                fleeingStack.Speed,
                fleeingStack.Data != null && fleeingStack.Data.IsFlying,
                fleeingStack.IsLarge);

            if (reachable == null || reachable.Count == 0) return null;

            Vector2 attackerCenter = new Vector2(
                attacker.GridPosition.x + (attacker.IsLarge ? 0.5f : 0f),
                attacker.GridPosition.y + (attacker.IsLarge ? 0.5f : 0f));

            int maxValidX = gridManager.Width - (fleeingStack.IsLarge ? 2 : 1);
            int maxValidY = gridManager.Height - (fleeingStack.IsLarge ? 2 : 1);

            List<Vector2Int> bestPath = null;
            float bestScore = float.NegativeInfinity;

            foreach (var kvp in reachable)
            {
                Vector2Int pos = kvp.Key;
                List<Vector2Int> path = kvp.Value;
                if (pos == fleeingStack.GridPosition || path == null || path.Count <= 1) continue;

                Vector2 candCenter = new Vector2(
                    pos.x + (fleeingStack.IsLarge ? 0.5f : 0f),
                    pos.y + (fleeingStack.IsLarge ? 0.5f : 0f));

                float distFromAttacker = Vector2.Distance(candCenter, attackerCenter);
                bool isArenaEdge = (pos.x == 0 || pos.x >= maxValidX || pos.y == 0 || pos.y >= maxValidY);
                int distToNearestEdge = Mathf.Min(
                    Mathf.Min(pos.x, Mathf.Max(0, maxValidX - pos.x)),
                    Mathf.Min(pos.y, Mathf.Max(0, maxValidY - pos.y)));

                // Maximize distance from attacker while preferring arena edge tiles
                float score = distFromAttacker + (isArenaEdge ? 0.75f : 0f) - distToNearestEdge * 0.05f;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestPath = path;
                }
            }

            return bestPath;
        }

        /// <summary>
        /// Performs a retaliation strike back against an attacker.
        /// </summary>
        private System.Collections.IEnumerator RetaliateCoroutine(CreatureStack attacker)
        {
            if (attacker == null || attacker.IsDead || this.IsDead) yield break;

            int earlierRetaliations = _retaliationsSinceTurn;
            SpendRetaliation();

            // Face attacker BEFORE starting the retaliation swing animation
            FaceTarget(attacker.transform.position);
            yield return WaitForAnimationsCoroutine(0f, this);

            bool animatedRetaliate = _animationDriver != null && _animationDriver.PlayAttack(0.35f);
            if (!animatedRetaliate && isActiveAndEnabled)
            {
                StartCoroutine(PlayRetaliateLungeCoroutine());
            }

            if (HommClone.Audio.AudioManager.Instance != null && !HasOwnAttackSound)
            {
                HommClone.Audio.AudioManager.Instance.PlayRetaliationSound();
            }

            if (animatedRetaliate)
            {
                yield return new WaitForSeconds(_animationDriver.LastAttackHitDelay);
                if (attacker == null || attacker.IsDead || IsDead) yield break;
            }

            float chance = GetTriggerChance(attacker);
            int rawDamage = CombatRules.ScaleRawDamage(CalculateRawDamage(), CombatRules.GetClearShare(Confusion));
            int damage = attacker.DodgesAttack(Traits) ? 0 : CombatRules.GetRetaliationDamage(rawDamage, ToCombatant(), attacker.ToCombatant(), earlierRetaliations);
            if (attacker._isLeaping) damage = Mathf.RoundToInt(damage * CombatRules.LeapRetaliation);
            int dealt = Hit(attacker, damage, "retaliates against", out _);
            if (dealt > 0)
            {
                ApplyLastingEffects(attacker, dealt, chance);
                Entangle(attacker);
            }

            // Vanguard Valor Perk: Troops gain positive morale bonus on retaliation (+33 ATB)
            if (Morale > 0 && !IsBalancedBattle && HasHeroSpecialPerk("vanguard_valor") && !hasHadVanguardRetaliationThisRound)
            {
                float moraleChance = Mathf.Clamp(Morale * 0.1f, 0f, 1f);
                float roll = BattleRng.Shared.NextFloat();
                Debug.Log($"[Vanguard Valor Check] {gameObject.name} (Morale: {Morale}) - Roll: {roll:F2} vs Chance: {moraleChance:F2}");

                if (roll < moraleChance)
                {
                    hasHadVanguardRetaliationThisRound = true;
                    this.atb += 33f;
                    Debug.Log($"[Vanguard Valor] {gameObject.name} got Good Morale on Retaliation! ATB increased by +33 (Current ATB: {this.atb}).");

                    string vText = "Vanguard Valor!\n<color=#44ff88><size=75%>+33 ATB</size></color>";
                    string vLogNote = "";
                    if (HasHeroSpecialPerk("fervent_strike"))
                    {
                        AddFerventAttackBonus(3);
                        vText += "\n<color=#ffaa33><size=75%>+3 Attack (Fervent Strike)</size></color>";
                        vLogNote = ", +3 Atk";
                        Debug.Log($"[Vanguard Valor + Fervent Strike] {gameObject.name} gained +3 Attack on Retaliation Morale!");
                    }

                    var uiManager = FindFirstObjectByType<UI.BattleUIManager>();
                    if (uiManager != null)
                    {
                        uiManager.SpawnDamageText(transform.position + Vector3.up * 2.2f, vText, new Color(0.2f, 1f, 0.4f));
                    }
                    UI.BattleUIManager.LogCombatEvent(
                        $"{UI.BattleUIManager.FormatParticipantTag(Name, playerIndex)} triggers <color={UI.MedievalUITheme.HexEmerald}>Vanguard Valor</color>! (+33 ATB{vLogNote})");
                }
            }

            // Do NOT snap back to FaceDefaultDirection() on the same frame; MeleeAttackCoroutine
            // holds facing through the retaliation swing window and restores default facing afterward.
        }

        /// <summary>
        /// Moves the stack smoothly along the given path of grid coordinates.
        /// <summary>
        /// Calculates the centered 3D world position for a grid coordinate, properly handling 2x2 large creatures.
        /// </summary>
        public Vector3 GetWorldPositionForGrid(Vector2Int pos)
        {
            var gm = FindFirstObjectByType<Grid.GridManager>();
            if (gm != null)
            {
                var tile = gm.GetTileAt(pos);
                if (tile != null)
                {
                    Vector3 tilePos = tile.transform.position;
                    if (IsLarge)
                    {
                        var diagonalTile = gm.GetTileAt(new Vector2Int(pos.x + 1, pos.y + 1));
                        if (diagonalTile != null)
                        {
                            Vector3 diagPos = diagonalTile.transform.position;
                            return new Vector3((tilePos.x + diagPos.x) / 2f, (tilePos.y + diagPos.y) / 2f + heightOffset, (tilePos.z + diagPos.z) / 2f);
                        }
                        return new Vector3(tilePos.x + 0.5f, tilePos.y + heightOffset, tilePos.z + 0.5f);
                    }
                    return new Vector3(tilePos.x, tilePos.y + heightOffset, tilePos.z);
                }
            }
            return transform.position;
        }

        public const float WalkingSpeed = 3.7f; // Tiles per second
        private const float FlyingSpeed = 4.6f;

        /// <summary>
        /// Moves the stack smoothly along a 2D tile grid path.
        /// Optional attackTarget triggers the cinematic camera on the final step.
        /// </summary>
        public System.Collections.IEnumerator MoveAlongPathCoroutine(System.Collections.Generic.List<Vector2Int> path, System.Action onComplete, CreatureStack attackTarget = null)
        {
            var gridManager = FindFirstObjectByType<Grid.GridManager>();
            if (gridManager == null)
            {
                onComplete?.Invoke();
                yield break;
            }

            BeginAnimation();
            bool animEnded = false;
            try
            {
                // Roll cinematic camera chance for this move-and-attack sequence
                if (attackTarget != null)
                {
                    _useCinematicCameraForCurrentAttack = (UnityEngine.Random.value < 0.5f);
                    _hasRolledCameraThisAction = true;
                }
                else
                {
                    _useCinematicCameraForCurrentAttack = false;
                    _hasRolledCameraThisAction = false;
                }

                int startIndex = (path.Count > 0 && path[0] == gridPosition) ? 1 : 0;
                if (attackTarget != null && startIndex < path.Count)
                {
                    _returnPath = new List<Vector2Int>(path);
                    _returnPath.Reverse();
                    if (startIndex == 0) _returnPath.Add(gridPosition);
                }

                if (startIndex < path.Count)
                {
                    bool hasOwnSounds = _animationDriver != null && _animationDriver.SetMoving(true);
                    if (!hasOwnSounds && HommClone.Audio.AudioManager.Instance != null)
                    {
                        HommClone.Audio.AudioManager.Instance.PlayMoveSound();
                    }
                }

                FireGround fire = GetTurnManager()?.FireGround;
                bool isBurnt = false;          // A walk leads through a Firewall only once
                CreatureStack ambusher = null; // Invisible enemy in the way, which nobody saw when the path was chosen
                for (int i = startIndex; i < path.Count && ambusher == null && !IsDead; i++)
                {
                    Vector2Int node = path[i];
                    ambusher = FindHiddenEnemyAt(node);
                    if (ambusher != null)
                    {
                        if (!creatureData.IsFlying) break;
                        node = FindLandingBeside(ambusher);
                    }
                    Tile tile = gridManager.GetTileAt(node);
                    if (tile != null)
                    {
                        Vector3 targetPos = GetWorldPositionForGrid(node);
                        Vector3 startPos = transform.position;
                        float elapsed = 0f;
                        // A flight is a single step however far it goes
                        float distance = Vector3.Distance(startPos, targetPos);
                        float duration = creatureData.IsFlying ? Mathf.Clamp(distance / FlyingSpeed, 0.6f, 2f) : distance / WalkingSpeed;
                        float height = creatureData.IsFlying ? Mathf.Min(0.7f, 0.12f * distance) : 0f;

                        // Rotate to face travel direction
                        Vector3 dir = targetPos - startPos;
                        dir.y = 0f;
                        if (dir.sqrMagnitude > 0.0001f)
                        {
                            transform.rotation = Quaternion.LookRotation(dir.normalized);
                        }

                        // Trigger cinematic camera slightly earlier (just as we start the final step towards attack target)
                        if (i == path.Count - 1 && attackTarget != null && _useCinematicCameraForCurrentAttack)
                        {
                            var camController = FindFirstObjectByType<HommClone.CameraControl.BattleCameraController>();
                            if (camController != null)
                            {
                                camController.StartCinematicStrike(targetPos, attackTarget.transform.position);
                            }
                        }

                        while (elapsed < duration)
                        {
                            float share = elapsed / duration;
                            if (creatureData.IsFlying) share = Mathf.SmoothStep(0f, 1f, share);
                            transform.position = Vector3.Lerp(startPos, targetPos, share) + Vector3.up * (4f * height * share * (1f - share));
                            elapsed += Time.deltaTime;
                            yield return null;
                        }
                        transform.position = targetPos;
                        _hasMoved |= gridPosition != node;
                        _tilesWalked += Mathf.Abs(node.x - gridPosition.x) + Mathf.Abs(node.y - gridPosition.y);
                        FireGround.Flame wall = fire != null && !isBurnt ? fire.GetWallAhead(gridPosition, node, IsLarge) : default;
                        gridPosition = node;
                        isBurnt |= wall.damage > 0;
                        SufferFlame(wall);
                        TriggerMines();
                    }
                }

                if (_animationDriver != null) _animationDriver.SetMoving(false);

                if (HommClone.Audio.AudioManager.Instance != null)
                {
                    HommClone.Audio.AudioManager.Instance.StopMoveSound();
                }

                if (IsDead) attackTarget = null;
                else if (ambusher != null) yield return FightAmbusherCoroutine(ambusher);
                else if (attackTarget == null) RevealBesideEnemy();

                if (attackTarget != null && !attackTarget.IsDead && ambusher == null)
                {
                    FaceTarget(attackTarget.transform.position);
                }
                else
                {
                    FaceDefaultDirection();
                }
                EndAnimation();
                animEnded = true;
                onComplete?.Invoke();
            }
            finally
            {
                if (_animationDriver != null) _animationDriver.SetMoving(false);
                if (!animEnded) EndAnimation();
            }
        }

        private void Die()
        {
            Debug.Log($"[CreatureStack] {gameObject.name} (Player {playerIndex}) has been set to dead state (hidden).");
            if (!IsSummoned) EnrageAllies();
            ExplodeCrystal();

            if (_hitFeedbackCoroutine != null)
            {
                StopCoroutine(_hitFeedbackCoroutine);
                _hitFeedbackCoroutine = null;
                ClearHitFlashPropertyBlocks();
            }

            // Disable collider so it can't be hovered or hit
            var col = GetComponent<Collider>();
            if (col != null) col.enabled = false;

            // Hide the team identification base ring so dead units leave no orphaned rings
            Transform playerBase = transform.Find("PlayerBase");
            if (playerBase != null) playerBase.gameObject.SetActive(false);

            // Also hide root renderer just in case
            var rootRenderer = GetComponent<MeshRenderer>();
            if (rootRenderer != null) rootRenderer.enabled = false;

            // Hide the text label
            if (stackSizeText != null) stackSizeText.gameObject.SetActive(false);

            // Play the death animation if there is one, let other troops fall over and hide objects at once
            Transform visual = transform.Find("VisualModel");
            bool playedAnimatedDeath = Application.isPlaying && isActiveAndEnabled && _animationDriver != null && _animationDriver.PlayDeath(IsPhantom);
            if (Application.isPlaying) PlayBodySound(HommClone.Audio.CombatSound.FallFlesh, HommClone.Audio.CombatSound.FallStone);
            if (playedAnimatedDeath)
            {
                HideBodyAfter(_animationDriver.LastDeathDuration);
            }
            else if (visual != null && Application.isPlaying && isActiveAndEnabled && !IsObject)
            {
                visual.gameObject.AddComponent<FallingBody>();
                HideBodyAfter(FallingBody.Duration);
            }
            else if (visual != null)
            {
                visual.gameObject.SetActive(false);
            }
        }

        /// <summary>
        /// Lets the body finish its death on the battlefield after the stack itself is gone.
        /// </summary>
        public void LeaveBody()
        {
            Transform visual = transform.Find("VisualModel");
            float timeLeft = _bodyGoneAt - Time.time;
            if (visual == null || !visual.gameObject.activeSelf || timeLeft <= 0f) return;
            visual.SetParent(null, true);
            Destroy(visual.gameObject, timeLeft);
        }

        private void HideBodyAfter(float seconds)
        {
            _bodyGoneAt = Time.time + seconds;
            if (_deathHideCoroutine != null) StopCoroutine(_deathHideCoroutine);
            _deathHideCoroutine = StartCoroutine(HideVisualAfterDeathCoroutine(transform.Find("VisualModel"), seconds));
        }

        private System.Collections.IEnumerator HideVisualAfterDeathCoroutine(Transform visual, float delaySeconds)
        {
            yield return new WaitForSeconds(delaySeconds);
            if (visual != null && IsDead)
            {
                visual.gameObject.SetActive(false);
            }
            _deathHideCoroutine = null;
        }

        [Header("Grid Snapping")]
        [SerializeField] private float heightOffset = 1f;

        /// <summary>
        /// Snaps the physical 3D GameObject position to match its 2D grid coordinates on the battlefield.
        /// </summary>
        [ContextMenu("Snap to Grid Position")]
        public void SnapToGridPosition()
        {
            transform.position = GetWorldPositionForGrid(gridPosition);
        }

        private void Start()
        {
            if (creatureData != null && currentHealth == 0)
            {
                Initialize(creatureData, count, playerIndex, gridPosition);
            }
            else
            {
                UpdateVisualLabels();
                CreateDynamicModel();
            }

            SnapToGridPosition();
            FaceDefaultDirection();
        }

        private void LateUpdate()
        {
            if (stackSizeText == null || !stackSizeText.gameObject.activeInHierarchy) return;
            Camera cam = Camera.main;
            if (cam != null)
            {
                UpdateStackBadgeBillboard(cam);
            }
        }

        private void UpdateStackBadgeBillboard(Camera cam)
        {
            Vector3 flatRight = Vector3.ProjectOnPlane(cam.transform.right, Vector3.up);
            flatRight = flatRight.sqrMagnitude > 0.0001f ? flatRight.normalized : Vector3.right;

            Vector3 flatForward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
            flatForward = flatForward.sqrMagnitude > 0.0001f ? flatForward.normalized : Vector3.forward;

            float rimRadius = IsLarge ? 0.74f : 0.36f;
            float lateral = rimRadius * 0.74f;
            float forwardPull = rimRadius * 0.67f;
            float sideSign = (PlayerIndex == 2) ? 1f : -1f;

            Vector3 ringRimPoint = transform.position
                + Vector3.up * (_badgeGroundLocalY + 0.028f)
                + flatRight * (sideSign * lateral)
                - flatForward * forwardPull;

            float pullTowardCam = Mathf.Clamp(
                (0.24f - 0.028f) / Mathf.Max(0.35f, -cam.transform.forward.y),
                0.22f,
                0.55f);

            stackSizeText.transform.position = ringRimPoint - cam.transform.forward * pullTowardCam;
            stackSizeText.transform.rotation = cam.transform.rotation;
        }
    }

    /// <summary>
    /// Represents a dynamic combat status buff or debuff with a turn-based duration.
    /// </summary>
    [System.Serializable]
    public class ActiveStatusEffect
    {
        public string effectName;
        public int duration; // Remaining duration in rounds
        public float initiativeChange; // Initiative added (or removed, if negative) while active
        public int damagePerTurn; // Damage taken at the start of each of the stack's turns
        public int amount; // Strength of Frostbite and of most blessings
        public EffectNature nature; // Whether other magic can remove it
        public int casterLevel; // Of who cast it, which makes it harder to remove
        public float turnsLeft; // Of an effect that lasts for a time and may end in the middle of a turn
        public int shield; // Damage that Arcane Armor can still absorb
        public bool hasOwnClock; // Does not run down at the start of the stack's turns, but wherever the effect works
        public Turns.ITimelineParticipant caster; // Of Puppet Master, who can only control one stack at a time
        public System.Action<CreatureStack> onRemove;

        public const float TimeTolerance = 0.0005f;

        /// <summary>
        /// How strong an effect is that several casts add up to, or that damage wears down; empty for all others.
        /// </summary>
        public string DescribeStrength() => effectName == CreatureStack.VulnerabilityEffect ? $" -{amount}" : shield > 0 ? $" {amount}%" : "";

        public string TimeLeft => shield > 0 ? $"{shield} left" : turnsLeft > 0f ? turnsLeft.ToString("0.0#") : duration.ToString();
    }
}
