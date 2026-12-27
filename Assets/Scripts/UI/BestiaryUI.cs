using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.UI;
using TMPro;
using HommClone.Creatures;
using HommClone.Spells;

namespace HommClone.UI
{
    /// <summary>
    /// Lightweight, lag-free Main Menu Troop Gallery (Bestiary) with an isolated
    /// off-screen 3D turntable stage rendered strictly on demand.
    /// </summary>
    public class BestiaryUI : MonoBehaviour
    {
        public static BestiaryUI Instance { get; private set; }

        private const int BestiaryStageLayer = 31;
        private const int TurntableResolution = 512;
        private const float CameraFov = 30f;
        private const float DefaultYawDeg = 28f;
        private const float DefaultPitchDeg = 14f;
        private const float MinPitchDeg = -10f;
        private const float MaxPitchDeg = 45f;
        private const float AutoSpinSpeedDegPerSec = 26f;
        private static readonly Vector3 StageOrigin = new Vector3(0f, -500f, 0f);

        private enum ModelSourceKind
        {
            CustomPrefab,
            Procedural3D,
            FallbackModel
        }

        // Data catalog grouped by Faction
        private readonly List<Faction> _availableFactions = new List<Faction>();
        private readonly Dictionary<Faction, List<CreatureData>> _creaturesByFaction = new Dictionary<Faction, List<CreatureData>>();
        private bool _catalogLoaded;

        private Faction _selectedFaction = Faction.Haven;
        private CreatureData _selectedCreature;
        private Action _onClosedCallback;

        // UI hierarchy
        private GameObject _canvasObj;
        private Transform _factionTabStrip;
        private Transform _rosterListContent;
        private ScrollRect _rosterScrollRect;

        private TextMeshProUGUI _centerNameText;
        private TextMeshProUGUI _centerSubtitleText;
        private Image _modelSourceBadgeBg;
        private Outline _modelSourceBadgeOutline;
        private TextMeshProUGUI _modelSourceBadgeText;
        private RawImage _viewportRawImage;
        private Button _autoSpinButton;
        private TextMeshProUGUI _autoSpinLabel;
        private Button _resetViewButton;
        private Button _variantFlipButton;
        private TextMeshProUGUI _variantFlipLabel;

        private Image _dossierPortraitImg;
        private Image _dossierFactionCrestImg;
        private TextMeshProUGUI _dossierNameText;
        private TextMeshProUGUI _dossierMetaText;
        private TextMeshProUGUI _statAtkVal;
        private TextMeshProUGUI _statDefVal;
        private TextMeshProUGUI _statDmgVal;
        private TextMeshProUGUI _statHpVal;
        private TextMeshProUGUI _statSpdVal;
        private TextMeshProUGUI _statInitVal;
        private TextMeshProUGUI _statShotsVal;
        private TextMeshProUGUI _statManaVal;
        private TextMeshProUGUI _statCostVal;
        private TextMeshProUGUI _statPowerVal;
        private TextMeshProUGUI _dossierAbilitiesText;
        private Transform _dossierSpellsContainer;
        private ScrollRect _dossierScrollRect;

        private readonly Dictionary<Faction, Button> _factionTabButtons = new Dictionary<Faction, Button>();
        private readonly Dictionary<CreatureData, Image> _rosterRowBackgrounds = new Dictionary<CreatureData, Image>();
        private readonly Dictionary<CreatureData, Outline> _rosterRowOutlines = new Dictionary<CreatureData, Outline>();

        // Isolated 3D turntable stage (lazy-created on Open, disabled on Close, released on Destroy)
        private GameObject _stageRoot;
        private Transform _turntablePivot;
        private Transform _pedestalTransform;
        private Camera _stageCamera;
        private RenderTexture _turntableRT;
        private Light _keyLight;
        private Light _rimLight;
        private Material _pedestalStoneMat;
        private Material _pedestalRimMat;
        private readonly List<Material> _runtimeFallbackMaterials = new List<Material>();
        private readonly List<Light> _disabledSceneLights = new List<Light>();
        private GameObject _activeCreatureModel;

        // Orbit & on-demand render state
        private Vector3 _focusLocalPoint = new Vector3(0f, 0.75f, 0f);
        private float _defaultDistance = 3.6f;
        private float _orbitYawDeg = DefaultYawDeg;
        private float _orbitPitchDeg = DefaultPitchDeg;
        private float _orbitDistance = 3.6f;
        private bool _autoSpinEnabled = true;
        private bool _isDragging;
        private bool _renderDirty;

        public bool IsOpen => _canvasObj != null && _canvasObj.activeSelf;

        public static BestiaryUI GetOrCreateInstance()
        {
            if (Instance == null)
            {
                BestiaryUI existing = FindFirstObjectByType<BestiaryUI>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject obj = new GameObject("BestiaryUI_Manager");
                    Instance = obj.AddComponent<BestiaryUI>();
                }
            }
            return Instance;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            CleanupStageResources();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (!IsOpen) return;

            if (Keyboard.current != null &&
                Keyboard.current.escapeKey.wasPressedThisFrame &&
                !MedievalUITheme.WasEscapeConsumedThisFrame)
            {
                MedievalUITheme.ConsumeEscapeThisFrame();
                Close();
                return;
            }

            if (_autoSpinEnabled && !_isDragging && _activeCreatureModel != null)
            {
                _orbitYawDeg += AutoSpinSpeedDegPerSec * Time.unscaledDeltaTime;
                if (_orbitYawDeg >= 360f) _orbitYawDeg -= 360f;
                _renderDirty = true;
            }

            if (_renderDirty)
            {
                _renderDirty = false;
                RenderTurntableNow();
            }
        }

        public void Open(Action onClosed = null)
        {
            _onClosedCallback = onClosed;

            EnsureCatalogLoaded();
            EnsureStageCreated();
            EnsureUICreated();

            if (_stageRoot != null) _stageRoot.SetActive(true);
            if (_canvasObj != null) _canvasObj.SetActive(true);

            RebuildFactionTabs();

            if (_availableFactions.Count > 0)
            {
                if (!_creaturesByFaction.ContainsKey(_selectedFaction))
                {
                    _selectedFaction = _availableFactions[0];
                }
                SelectFaction(_selectedFaction, preserveSelectedCreature: _selectedCreature != null && _selectedCreature.FactionType == _selectedFaction);
            }

            _renderDirty = true;
            RenderTurntableNow();
        }

        public void Close()
        {
            _isDragging = false;
            _renderDirty = false;

            if (_keyLight != null) _keyLight.enabled = false;
            if (_rimLight != null) _rimLight.enabled = false;
            if (_stageRoot != null) _stageRoot.SetActive(false);
            if (_canvasObj != null) _canvasObj.SetActive(false);

            Action callback = _onClosedCallback;
            _onClosedCallback = null;
            if (callback != null)
            {
                callback.Invoke();
            }
        }

        // =====================================================================
        // CATALOG LOADING & FACTION / CREATURE SELECTION
        // =====================================================================
        private void EnsureCatalogLoaded()
        {
            if (_catalogLoaded) return;
            _catalogLoaded = true;

            _availableFactions.Clear();
            _creaturesByFaction.Clear();

            CreatureData[] allAssets = Resources.LoadAll<CreatureData>("");
            if (allAssets == null || allAssets.Length == 0)
            {
                allAssets = Resources.FindObjectsOfTypeAll<CreatureData>();
            }

            var seenByKey = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (allAssets != null)
            {
                for (int i = 0; i < allAssets.Length; i++)
                {
                    CreatureData c = allAssets[i];
                    if (c == null) continue;

                    string assetName = c.name != null ? c.name.Trim() : "";
                    if (string.Equals(assetName, "DefaultTroop", StringComparison.OrdinalIgnoreCase)) continue;

                    string dedupeKey = $"{c.FactionType}_{c.Tier}_{c.CreatureName}";
                    if (!seenByKey.Add(dedupeKey)) continue;

                    if (!_creaturesByFaction.TryGetValue(c.FactionType, out List<CreatureData> list))
                    {
                        list = new List<CreatureData>();
                        _creaturesByFaction[c.FactionType] = list;
                    }
                    list.Add(c);
                }
            }

            // Order factions: Haven & Necropolis first, then remaining factions, Neutrals last
            Faction[] preferredOrder =
            {
                Faction.Haven,
                Faction.Necropolis,
                Faction.Academy,
                Faction.Dungeon,
                Faction.Fortress,
                Faction.Inferno,
                Faction.Stronghold,
                Faction.Sylvan,
                Faction.Neutrals
            };

            for (int i = 0; i < preferredOrder.Length; i++)
            {
                Faction f = preferredOrder[i];
                if (_creaturesByFaction.TryGetValue(f, out List<CreatureData> list) && list.Count > 0)
                {
                    list.Sort(CompareCreatures);
                    _availableFactions.Add(f);
                }
            }

            foreach (var kvp in _creaturesByFaction)
            {
                if (kvp.Value.Count > 0 && !_availableFactions.Contains(kvp.Key))
                {
                    kvp.Value.Sort(CompareCreatures);
                    _availableFactions.Add(kvp.Key);
                }
            }
        }

        private static int CompareCreatures(CreatureData a, CreatureData b)
        {
            if (a == null && b == null) return 0;
            if (a == null) return 1;
            if (b == null) return -1;

            int tierCmp = a.Tier.CompareTo(b.Tier);
            if (tierCmp != 0) return tierCmp;

            int rankA = ResolveUpgradeRank(a);
            int rankB = ResolveUpgradeRank(b);
            int rankCmp = rankA.CompareTo(rankB);
            if (rankCmp != 0) return rankCmp;

            return string.Compare(a.CreatureName, b.CreatureName, StringComparison.OrdinalIgnoreCase);
        }

        private static int ResolveUpgradeRank(CreatureData data)
        {
            return ProceduralCreatureVisualBuilder.GetEffectiveUpgradeRank(data);
        }

        private void SelectFaction(Faction faction, bool preserveSelectedCreature = false)
        {
            _selectedFaction = faction;
            UpdateFactionTabHighlights();
            RebuildRosterList();

            if (!_creaturesByFaction.TryGetValue(faction, out List<CreatureData> list) || list.Count == 0)
            {
                return;
            }

            CreatureData target = (preserveSelectedCreature && _selectedCreature != null && list.Contains(_selectedCreature))
                ? _selectedCreature
                : list[0];

            SelectCreature(target);
            if (_rosterScrollRect != null)
            {
                _rosterScrollRect.verticalNormalizedPosition = 1f;
            }
        }

        private void SelectCreature(CreatureData creature)
        {
            if (creature == null) return;
            _selectedCreature = creature;

            UpdateRosterRowHighlights();
            SpawnCreatureOnTurntable(creature);
            RefreshDossierPanel(creature);
            RefreshVariantFlipButton(creature);

            _orbitYawDeg = DefaultYawDeg;
            _orbitPitchDeg = DefaultPitchDeg;
            _orbitDistance = _defaultDistance;
            _renderDirty = true;
            RenderTurntableNow();
        }

        private void FlipCreatureVariant()
        {
            if (_selectedCreature == null) return;
            List<CreatureData> family = GetTierFamilyCounterparts(_selectedCreature);
            if (family.Count <= 1) return;

            int idx = family.IndexOf(_selectedCreature);
            int nextIdx = (idx + 1) % family.Count;
            SelectCreature(family[nextIdx]);
        }

        private List<CreatureData> GetTierFamilyCounterparts(CreatureData creature)
        {
            var family = new List<CreatureData>();
            if (creature == null) return family;

            // Prefer explicit BaseCreature / UpgradeVariantA / UpgradeVariantB links when assigned
            CreatureData root = creature.BaseCreature != null ? creature.BaseCreature : creature;
            AddUnique(family, root);
            AddUnique(family, root.UpgradeVariantA);
            AddUnique(family, root.UpgradeVariantB);

            if (family.Count > 1 && family.Contains(creature))
            {
                family.Sort(CompareCreatures);
                return family;
            }

            // Fallback: creatures sharing the same Faction & Tier (skip Neutrals where same tier holds unrelated units)
            family.Clear();
            if (creature.FactionType != Faction.Neutrals &&
                _creaturesByFaction.TryGetValue(creature.FactionType, out List<CreatureData> factionList))
            {
                for (int i = 0; i < factionList.Count; i++)
                {
                    if (factionList[i] != null && factionList[i].Tier == creature.Tier)
                    {
                        AddUnique(family, factionList[i]);
                    }
                }
            }

            if (family.Count == 0) family.Add(creature);
            family.Sort(CompareCreatures);
            return family;
        }

        private static void AddUnique(List<CreatureData> list, CreatureData item)
        {
            if (item != null && !list.Contains(item))
            {
                list.Add(item);
            }
        }

        // =====================================================================
        // ISOLATED OFF-SCREEN 3D TURNTABLE STAGE (STRICT ON-DEMAND RENDERING)
        // =====================================================================
        private void EnsureStageCreated()
        {
            if (_turntableRT == null)
            {
                _turntableRT = new RenderTexture(TurntableResolution, TurntableResolution, 24, RenderTextureFormat.ARGB32);
                _turntableRT.name = "BestiaryTurntable_RT";
                _turntableRT.antiAliasing = 1;
                _turntableRT.wrapMode = TextureWrapMode.Clamp;
                _turntableRT.filterMode = FilterMode.Bilinear;
                _turntableRT.Create();
            }

            if (_stageRoot != null) return;

            _stageRoot = new GameObject("BestiaryTurntable_Stage");
            _stageRoot.transform.position = StageOrigin;
            _stageRoot.transform.rotation = Quaternion.identity;
            _stageRoot.transform.localScale = Vector3.one;
            _stageRoot.layer = BestiaryStageLayer;

            // Pivot centered on pedestal top (local Y = 0)
            GameObject pivotObj = new GameObject("TurntablePivot");
            pivotObj.layer = BestiaryStageLayer;
            pivotObj.transform.SetParent(_stageRoot.transform, false);
            pivotObj.transform.localPosition = Vector3.zero;
            pivotObj.transform.localRotation = Quaternion.identity;
            pivotObj.transform.localScale = Vector3.one;
            _turntablePivot = pivotObj.transform;

            BuildTurntablePedestal();

            // Single disabled off-screen camera (strict on-demand camera.Render())
            GameObject camObj = new GameObject("BestiaryCamera", typeof(Camera));
            camObj.layer = BestiaryStageLayer;
            camObj.transform.SetParent(_stageRoot.transform, false);

            _stageCamera = camObj.GetComponent<Camera>();
            _stageCamera.enabled = false;
            _stageCamera.cullingMask = 1 << BestiaryStageLayer;
            _stageCamera.clearFlags = CameraClearFlags.SolidColor;
            _stageCamera.backgroundColor = new Color(0.08f, 0.10f, 0.14f, 1f);
            _stageCamera.nearClipPlane = 0.1f;
            _stageCamera.farClipPlane = 15f;
            _stageCamera.fieldOfView = CameraFov;
            _stageCamera.allowHDR = false;
            _stageCamera.allowMSAA = false;
            _stageCamera.targetTexture = _turntableRT;
            ConfigureUrpCamera(_stageCamera);

            // Clean 2-point key + rim lighting rig (kept disabled except during synchronous Render())
            _keyLight = CreateStagePointLight("BestiaryKeyLight", new Color(1.00f, 0.94f, 0.86f));
            _rimLight = CreateStagePointLight("BestiaryRimLight", new Color(0.95f, 0.78f, 0.42f));

            _stageRoot.SetActive(false);
        }

        private void BuildTurntablePedestal()
        {
            GameObject pedRoot = new GameObject("StonePedestal");
            pedRoot.layer = BestiaryStageLayer;
            pedRoot.transform.SetParent(_stageRoot.transform, false);
            pedRoot.transform.localPosition = Vector3.zero;
            pedRoot.transform.localScale = Vector3.one;
            _pedestalTransform = pedRoot.transform;

            _pedestalStoneMat = CreateLitMaterial("Mat_BestiaryPedestalStone", new Color(0.18f, 0.17f, 0.19f, 1f), 0.24f, 0.12f);
            _pedestalRimMat = CreateLitMaterial("Mat_BestiaryPedestalRim", new Color(0.62f, 0.48f, 0.24f, 1f), 0.56f, 0.62f);

            // Top surface sits flush at local Y = 0
            GameObject disc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            disc.name = "PedestalDisc";
            disc.layer = BestiaryStageLayer;
            disc.transform.SetParent(pedRoot.transform, false);
            disc.transform.localPosition = new Vector3(0f, -0.055f, 0f);
            disc.transform.localScale = new Vector3(1.50f, 0.055f, 1.50f);
            if (disc.TryGetComponent<Collider>(out Collider discCol)) Destroy(discCol);
            if (disc.TryGetComponent<Renderer>(out Renderer discRend))
            {
                discRend.sharedMaterial = _pedestalStoneMat;
                discRend.shadowCastingMode = ShadowCastingMode.Off;
                discRend.receiveShadows = false;
            }

            // Subtle bronze/gold lower bezel ring
            GameObject rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            rim.name = "PedestalRim";
            rim.layer = BestiaryStageLayer;
            rim.transform.SetParent(pedRoot.transform, false);
            rim.transform.localPosition = new Vector3(0f, -0.075f, 0f);
            rim.transform.localScale = new Vector3(1.58f, 0.036f, 1.58f);
            if (rim.TryGetComponent<Collider>(out Collider rimCol)) Destroy(rimCol);
            if (rim.TryGetComponent<Renderer>(out Renderer rimRend))
            {
                rimRend.sharedMaterial = _pedestalRimMat;
                rimRend.shadowCastingMode = ShadowCastingMode.Off;
                rimRend.receiveShadows = false;
            }
        }

        private Light CreateStagePointLight(string lightName, Color color)
        {
            GameObject obj = new GameObject(lightName, typeof(Light));
            obj.layer = BestiaryStageLayer;
            obj.transform.SetParent(_stageRoot.transform, false);

            Light l = obj.GetComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.intensity = 10f;
            l.range = 14f;
            l.shadows = LightShadows.None;
            l.cullingMask = 1 << BestiaryStageLayer;
            l.enabled = false;
            return l;
        }

        private static void ConfigureUrpCamera(Camera cam)
        {
            if (cam == null) return;
            Type urpDataType = Type.GetType("UnityEngine.Rendering.Universal.UniversalAdditionalCameraData, Unity.RenderPipelines.Universal.Runtime");
            if (urpDataType == null) return;

            Component urpData = cam.GetComponent(urpDataType);
            if (urpData == null)
            {
                urpData = cam.gameObject.AddComponent(urpDataType);
            }
            if (urpData == null) return;

            SetBoolProperty(urpDataType, urpData, "renderPostProcessing", false);
            SetBoolProperty(urpDataType, urpData, "renderShadows", false);
        }

        private static void SetBoolProperty(Type type, Component target, string propName, bool value)
        {
            PropertyInfo prop = type.GetProperty(propName, BindingFlags.Public | BindingFlags.Instance);
            if (prop != null && prop.CanWrite && prop.PropertyType == typeof(bool))
            {
                prop.SetValue(target, value);
            }
        }

        private void SpawnCreatureOnTurntable(CreatureData creature)
        {
            if (_turntablePivot == null || creature == null) return;

            ClearRuntimeFallbackMaterials();

            if (_activeCreatureModel != null)
            {
                _activeCreatureModel.SetActive(false);
                Destroy(_activeCreatureModel);
                _activeCreatureModel = null;
            }

            GameObject container = new GameObject($"BestiaryModel_{creature.CreatureName}");
            container.layer = BestiaryStageLayer;
            container.transform.SetParent(_turntablePivot, false);
            container.transform.localPosition = Vector3.zero;
            container.transform.localRotation = Quaternion.identity;
            container.transform.localScale = Vector3.one;

            ModelSourceKind sourceKind;
            if (IsRealCustomCreaturePrefab(creature.Prefab))
            {
                GameObject inst = Instantiate(creature.Prefab, container.transform);
                inst.name = "CustomCreaturePrefab";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one;
                StripNonVisualComponents(inst);
                sourceKind = ModelSourceKind.CustomPrefab;
            }
            else if (ProceduralCreatureVisualBuilder.TryBuildVisual(creature, container.transform, out _))
            {
                sourceKind = ModelSourceKind.Procedural3D;
            }
            else
            {
                BuildStyledFallbackModel(container.transform, creature);
                sourceKind = ModelSourceKind.FallbackModel;
            }

            SetLayerRecursively(container, BestiaryStageLayer);
            ConfigureModelRenderers(container);

            // Measure exact world bounds at stage origin and ground flush on pedestal (min.y == StageOrigin.y)
            Bounds bounds = MeasureHierarchyBounds(container);
            Vector3 localBoundsCenter = bounds.center - StageOrigin;
            float localMinY = bounds.min.y - StageOrigin.y;
            container.transform.localPosition = new Vector3(-localBoundsCenter.x, -localMinY, -localBoundsCenter.z);

            Vector3 size = bounds.size;
            float clampedHeight = Mathf.Max(0.55f, size.y);
            float maxHoriz = Mathf.Max(0.45f, Mathf.Max(size.x, size.z));

            // Resize stone pedestal cleanly to frame small and 2x2 Large creatures alike
            if (_pedestalTransform != null)
            {
                float pedDiameter = Mathf.Clamp(maxHoriz * 1.38f, 1.15f, 2.85f);
                _pedestalTransform.localScale = new Vector3(pedDiameter / 1.50f, 1f, pedDiameter / 1.50f);
            }

            // Auto-frame camera so subject fills ~70% of the square 512x512 viewport
            _focusLocalPoint = new Vector3(0f, clampedHeight * 0.48f, 0f);
            float halfFovRad = CameraFov * 0.5f * Mathf.Deg2Rad;
            float tanHalf = Mathf.Tan(halfFovRad);
            float verticalFitDist = (clampedHeight * 0.5f) / (tanHalf * 0.70f);
            float horizontalFitDist = (maxHoriz * 0.56f) / (tanHalf * 0.70f);
            _defaultDistance = Mathf.Clamp(Mathf.Max(verticalFitDist, horizontalFitDist) + maxHoriz * 0.35f, 1.85f, 9.8f);

            _activeCreatureModel = container;

            // Update center header + model source badge + faction palette
            UpdateCenterHeader(creature, sourceKind);
        }

        private void RenderTurntableNow()
        {
            if (_stageCamera == null || _turntableRT == null || _stageRoot == null || !_stageRoot.activeInHierarchy)
            {
                return;
            }

            Faction paletteFaction = _selectedCreature != null ? _selectedCreature.FactionType : _selectedFaction;
            GetFactionStagePalette(paletteFaction, out Color bgCol, out Color keyCol, out Color rimCol);
            _stageCamera.backgroundColor = bgCol;

            // Position orbit camera around _focusLocalPoint
            Vector3 focusWorld = StageOrigin + _focusLocalPoint;
            Quaternion orbitRot = Quaternion.Euler(_orbitPitchDeg, _orbitYawDeg, 0f);
            Vector3 camDir = (orbitRot * Vector3.forward).normalized;
            float minDist = Mathf.Max(1.0f, _defaultDistance * 0.55f);
            float maxDist = Mathf.Min(11.5f, _defaultDistance * 1.85f);
            _orbitDistance = Mathf.Clamp(_orbitDistance, minDist, maxDist);

            _stageCamera.transform.position = focusWorld + camDir * _orbitDistance;
            _stageCamera.transform.LookAt(focusWorld, Vector3.up);
            _stageCamera.nearClipPlane = 0.1f;
            _stageCamera.farClipPlane = 15f;

            // Position 2-point Key + Faction Rim lights relative to camera basis
            Vector3 camRight = _stageCamera.transform.right;
            Vector3 camUp = _stageCamera.transform.up;
            float lightDist = Mathf.Clamp(_orbitDistance * 1.05f, 2.0f, 6.2f);
            float invSq = lightDist * lightDist;

            if (_keyLight != null)
            {
                _keyLight.color = keyCol;
                _keyLight.transform.position = focusWorld + (-camRight * 0.65f + camUp * 0.62f + camDir * 0.90f).normalized * lightDist;
                _keyLight.intensity = invSq * 1.35f;
                _keyLight.range = Mathf.Max(10f, lightDist * 3.5f);
            }

            if (_rimLight != null)
            {
                _rimLight.color = rimCol;
                _rimLight.transform.position = focusWorld + (camRight * 0.72f + camUp * 0.55f - camDir * 0.78f).normalized * lightDist;
                _rimLight.intensity = invSq * 1.05f;
                _rimLight.range = Mathf.Max(10f, lightDist * 3.5f);
            }

            bool prevFog = RenderSettings.fog;
            AmbientMode prevAmbientMode = RenderSettings.ambientMode;
            Color prevAmbientLight = RenderSettings.ambientLight;
            RenderTexture prevActiveRT = RenderTexture.active;
            _disabledSceneLights.Clear();

            try
            {
                Light[] allLights = FindObjectsByType<Light>(FindObjectsSortMode.None);
                for (int i = 0; i < allLights.Length; i++)
                {
                    Light sl = allLights[i];
                    if (sl == null || !sl.enabled) continue;
                    if (sl == _keyLight || sl == _rimLight) continue;
                    sl.enabled = false;
                    _disabledSceneLights.Add(sl);
                }

                if (_keyLight != null) _keyLight.enabled = true;
                if (_rimLight != null) _rimLight.enabled = true;

                RenderSettings.fog = false;
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.28f, 0.28f, 0.32f, 1f);

                _stageCamera.targetTexture = _turntableRT;
                _stageCamera.Render();
            }
            finally
            {
                if (_keyLight != null) _keyLight.enabled = false;
                if (_rimLight != null) _rimLight.enabled = false;

                for (int i = 0; i < _disabledSceneLights.Count; i++)
                {
                    if (_disabledSceneLights[i] != null)
                    {
                        _disabledSceneLights[i].enabled = true;
                    }
                }
                _disabledSceneLights.Clear();

                RenderSettings.fog = prevFog;
                RenderSettings.ambientMode = prevAmbientMode;
                RenderSettings.ambientLight = prevAmbientLight;
                RenderTexture.active = prevActiveRT;
            }
        }

        private void HandleViewportDrag(Vector2 delta)
        {
            _orbitYawDeg += delta.x * 0.55f;
            if (_orbitYawDeg >= 360f) _orbitYawDeg -= 360f;
            if (_orbitYawDeg < 0f) _orbitYawDeg += 360f;

            _orbitPitchDeg = Mathf.Clamp(_orbitPitchDeg - delta.y * 0.42f, MinPitchDeg, MaxPitchDeg);
            _renderDirty = true;
        }

        private void HandleViewportScroll(float scrollY)
        {
            if (Mathf.Abs(scrollY) < 0.001f) return;
            float minDist = Mathf.Max(1.0f, _defaultDistance * 0.55f);
            float maxDist = Mathf.Min(11.5f, _defaultDistance * 1.85f);
            _orbitDistance = Mathf.Clamp(_orbitDistance - scrollY * (_defaultDistance * 0.12f), minDist, maxDist);
            _renderDirty = true;
        }

        private void BuildStyledFallbackModel(Transform parent, CreatureData creature)
        {
            Color factionTint = GetFactionAccentColor(creature != null ? creature.FactionType : Faction.Neutrals);
            int tier = creature != null ? Mathf.Clamp(creature.Tier, 1, 7) : 1;
            int rank = ResolveUpgradeRank(creature);

            Material stoneMat = CreateLitMaterial("BestiaryFallback_Stone", new Color(0.28f, 0.27f, 0.30f, 1f), 0.28f, 0.18f);
            Material trimMat = CreateLitMaterial("BestiaryFallback_Trim", Color.Lerp(factionTint, MedievalUITheme.GoldHighlight, rank > 0 ? 0.45f : 0.15f), 0.55f, 0.55f);
            Material bannerMat = CreateLitMaterial("BestiaryFallback_Banner", factionTint, 0.25f, 0.10f);
            _runtimeFallbackMaterials.Add(stoneMat);
            _runtimeFallbackMaterials.Add(trimMat);
            _runtimeFallbackMaterials.Add(bannerMat);

            float hScale = 0.85f + tier * 0.08f;

            // Plinth base
            CreateFallbackPart(parent, PrimitiveType.Cylinder, "Plinth", new Vector3(0f, 0.08f, 0f), new Vector3(0.72f, 0.08f, 0.72f), Quaternion.identity, stoneMat);
            // Armored torso pillar
            CreateFallbackPart(parent, PrimitiveType.Capsule, "Torso", new Vector3(0f, 0.58f * hScale, 0f), new Vector3(0.42f, 0.44f * hScale, 0.34f), Quaternion.identity, stoneMat);
            // Pauldrons
            CreateFallbackPart(parent, PrimitiveType.Sphere, "ShoulderL", new Vector3(-0.28f, 0.82f * hScale, 0f), new Vector3(0.22f, 0.20f, 0.22f), Quaternion.identity, trimMat);
            CreateFallbackPart(parent, PrimitiveType.Sphere, "ShoulderR", new Vector3(0.28f, 0.82f * hScale, 0f), new Vector3(0.22f, 0.20f, 0.22f), Quaternion.identity, trimMat);
            // Helm / Crown
            CreateFallbackPart(parent, PrimitiveType.Sphere, "Helm", new Vector3(0f, 1.08f * hScale, 0.02f), new Vector3(0.26f, 0.28f, 0.26f), Quaternion.identity, trimMat);
            // Heraldic shield on front
            CreateFallbackPart(parent, PrimitiveType.Cube, "Shield", new Vector3(-0.24f, 0.62f * hScale, 0.22f), new Vector3(0.28f, 0.44f * hScale, 0.06f), Quaternion.Euler(0f, 18f, 0f), bannerMat);
            // War standard / spear
            CreateFallbackPart(parent, PrimitiveType.Cylinder, "StandardPole", new Vector3(0.32f, 0.82f * hScale, 0.05f), new Vector3(0.045f, 0.76f * hScale, 0.045f), Quaternion.identity, trimMat);
            CreateFallbackPart(parent, PrimitiveType.Cube, "StandardPennant", new Vector3(0.32f, 1.32f * hScale, -0.14f), new Vector3(0.03f, 0.36f, 0.30f), Quaternion.identity, bannerMat);
        }

        private static void CreateFallbackPart(Transform parent, PrimitiveType type, string partName, Vector3 localPos, Vector3 localScale, Quaternion localRot, Material mat)
        {
            GameObject obj = GameObject.CreatePrimitive(type);
            obj.name = partName;
            obj.layer = BestiaryStageLayer;
            obj.transform.SetParent(parent, false);
            obj.transform.localPosition = localPos;
            obj.transform.localRotation = localRot;
            obj.transform.localScale = localScale;
            if (obj.TryGetComponent<Collider>(out Collider col)) Destroy(col);
            if (obj.TryGetComponent<Renderer>(out Renderer rend))
            {
                rend.sharedMaterial = mat;
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }
        }

        internal static bool IsRealCustomCreaturePrefab(GameObject prefab)
        {
            if (prefab == null) return false;
            string pName = prefab.name != null ? prefab.name : "";
            if (string.Equals(pName, "TroopPrefab", StringComparison.OrdinalIgnoreCase) ||
                pName.IndexOf("Placeholder", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return false;
            }

            SkinnedMeshRenderer[] skinned = prefab.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (skinned != null && skinned.Length > 0) return true;

            MeshRenderer[] meshRenderers = prefab.GetComponentsInChildren<MeshRenderer>(true);
            if (meshRenderers == null || meshRenderers.Length == 0) return false;

            if (meshRenderers.Length == 1 && prefab.transform.childCount == 0)
            {
                if (prefab.TryGetComponent<CreatureStack>(out _)) return false;
                if (prefab.TryGetComponent<MeshFilter>(out MeshFilter mf) && mf.sharedMesh != null)
                {
                    string meshName = mf.sharedMesh.name != null ? mf.sharedMesh.name : "";
                    if (string.Equals(meshName, "Cube", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(meshName, "Capsule", StringComparison.OrdinalIgnoreCase) ||
                        string.Equals(meshName, "Sphere", StringComparison.OrdinalIgnoreCase))
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        internal static void StripNonVisualComponents(GameObject root)
        {
            if (root == null) return;

            Canvas[] canvases = root.GetComponentsInChildren<Canvas>(true);
            for (int i = 0; i < canvases.Length; i++)
            {
                if (canvases[i] == null) continue;
                canvases[i].enabled = false;
                if (canvases[i].gameObject != root)
                {
                    canvases[i].gameObject.SetActive(false);
                    Destroy(canvases[i].gameObject);
                }
                else
                {
                    Destroy(canvases[i]);
                }
            }

            MonoBehaviour[] scripts = root.GetComponentsInChildren<MonoBehaviour>(true);
            for (int i = 0; i < scripts.Length; i++)
            {
                if (scripts[i] == null) continue;
                scripts[i].enabled = false;
                Destroy(scripts[i]);
            }

            Collider[] cols = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < cols.Length; i++)
            {
                if (cols[i] == null) continue;
                cols[i].enabled = false;
                Destroy(cols[i]);
            }

            Rigidbody[] bodies = root.GetComponentsInChildren<Rigidbody>(true);
            for (int i = 0; i < bodies.Length; i++)
            {
                if (bodies[i] != null) Destroy(bodies[i]);
            }

            Camera[] cams = root.GetComponentsInChildren<Camera>(true);
            for (int i = 0; i < cams.Length; i++)
            {
                if (cams[i] != null) Destroy(cams[i]);
            }

            AudioListener[] listeners = root.GetComponentsInChildren<AudioListener>(true);
            for (int i = 0; i < listeners.Length; i++)
            {
                if (listeners[i] != null) Destroy(listeners[i]);
            }
        }

        private static void ConfigureModelRenderers(GameObject root)
        {
            if (root == null) return;
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null) continue;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                if (r is SkinnedMeshRenderer smr)
                {
                    smr.updateWhenOffscreen = true;
                }
            }
        }

        private static Bounds MeasureHierarchyBounds(GameObject root)
        {
            Bounds combined = new Bounds(StageOrigin + new Vector3(0f, 0.7f, 0f), new Vector3(0.8f, 1.4f, 0.8f));
            if (root == null) return combined;

            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            bool hasBounds = false;
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer r = renderers[i];
                if (r == null || !r.enabled || !r.gameObject.activeInHierarchy) continue;
                if (r.bounds.size.sqrMagnitude < 0.00001f) continue;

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
            return combined;
        }

        private static void SetLayerRecursively(GameObject root, int layer)
        {
            if (root == null) return;
            root.layer = layer;
            Transform t = root.transform;
            for (int i = 0; i < t.childCount; i++)
            {
                SetLayerRecursively(t.GetChild(i).gameObject, layer);
            }
        }

        private static Material CreateLitMaterial(string matName, Color baseColor, float smoothness, float metallic)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");

            Material mat = new Material(shader);
            mat.name = matName;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseColor);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", baseColor);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            return mat;
        }

        private void ClearRuntimeFallbackMaterials()
        {
            for (int i = 0; i < _runtimeFallbackMaterials.Count; i++)
            {
                if (_runtimeFallbackMaterials[i] != null)
                {
                    Destroy(_runtimeFallbackMaterials[i]);
                }
            }
            _runtimeFallbackMaterials.Clear();
        }

        private void CleanupStageResources()
        {
            ClearRuntimeFallbackMaterials();

            if (_viewportRawImage != null)
            {
                _viewportRawImage.texture = null;
            }

            if (_stageCamera != null)
            {
                _stageCamera.targetTexture = null;
            }

            if (_turntableRT != null)
            {
                if (RenderTexture.active == _turntableRT)
                {
                    RenderTexture.active = null;
                }
                _turntableRT.Release();
                Destroy(_turntableRT);
                _turntableRT = null;
            }

            if (_pedestalStoneMat != null)
            {
                Destroy(_pedestalStoneMat);
                _pedestalStoneMat = null;
            }

            if (_pedestalRimMat != null)
            {
                Destroy(_pedestalRimMat);
                _pedestalRimMat = null;
            }

            if (_stageRoot != null)
            {
                Destroy(_stageRoot);
                _stageRoot = null;
            }

            _activeCreatureModel = null;
            _stageCamera = null;
            _keyLight = null;
            _rimLight = null;
        }

        // =====================================================================
        // 3-COLUMN MEDIEVAL UI CONSTRUCTION (EXPLICIT sizeDelta & localScale=1)
        // =====================================================================
        private void EnsureUICreated()
        {
            if (_canvasObj != null) return;

            _canvasObj = new GameObject("BestiaryUI_Canvas");
            _canvasObj.transform.SetParent(transform, false);

            Canvas canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 120;

            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            _canvasObj.AddComponent<GraphicRaycaster>();

            // Dimmed fullscreen backdrop
            GameObject backdrop = CreateRect("Backdrop", _canvasObj.transform);
            StretchFull(backdrop.GetComponent<RectTransform>());
            Image bdImg = backdrop.AddComponent<Image>();
            bdImg.color = new Color(0.03f, 0.025f, 0.02f, 0.84f);
            bdImg.raycastTarget = true;

            // Main Beveled Dark-Iron Overlay Window (1780 x 980)
            GameObject window = CreateRect("BestiaryWindow", _canvasObj.transform);
            RectTransform winRect = window.GetComponent<RectTransform>();
            winRect.anchorMin = new Vector2(0.5f, 0.5f);
            winRect.anchorMax = new Vector2(0.5f, 0.5f);
            winRect.pivot = new Vector2(0.5f, 0.5f);
            winRect.anchoredPosition = Vector2.zero;
            winRect.sizeDelta = new Vector2(1780f, 980f);

            Image winBg = window.AddComponent<Image>();
            MedievalUITheme.ApplyIronPanel(winBg);
            winBg.raycastTarget = true;

            Outline winOutline = window.AddComponent<Outline>();
            winOutline.effectColor = MedievalUITheme.GoldHighlight;
            winOutline.effectDistance = new Vector2(2f, -2f);

            Shadow winShadow = window.AddComponent<Shadow>();
            winShadow.effectColor = new Color(0f, 0f, 0f, 0.82f);
            winShadow.effectDistance = new Vector2(0f, -10f);

            BuildTopHeaderBar(window.transform);
            BuildFactionTabStrip(window.transform);
            BuildThreeColumnBody(window.transform);

            _canvasObj.SetActive(false);
        }

        private void BuildTopHeaderBar(Transform windowParent)
        {
            GameObject header = CreateRect("HeaderBar", windowParent);
            RectTransform hRect = header.GetComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0f, 1f);
            hRect.anchorMax = new Vector2(1f, 1f);
            hRect.pivot = new Vector2(0.5f, 1f);
            hRect.anchoredPosition = new Vector2(0f, -12f);
            hRect.sizeDelta = new Vector2(-28f, 64f);

            Image hBg = header.AddComponent<Image>();
            hBg.color = new Color(0.05f, 0.05f, 0.07f, 0.72f);
            hBg.raycastTarget = false;

            TextMeshProUGUI titleTxt = CreateText("Title", header.transform, "<b>BESTIARY</b>", 30f, MedievalUITheme.GoldHighlight, TextAlignmentOptions.MidlineLeft);
            RectTransform tRect = titleTxt.GetComponent<RectTransform>();
            tRect.anchorMin = new Vector2(0f, 0f);
            tRect.anchorMax = new Vector2(0f, 1f);
            tRect.pivot = new Vector2(0f, 0.5f);
            tRect.anchoredPosition = new Vector2(22f, 0f);
            tRect.sizeDelta = new Vector2(260f, 0f);

            TextMeshProUGUI subTxt = CreateText("Subtitle", header.transform, "Troop Gallery & Interactive 3D Model Inspector", 15f, MedievalUITheme.BronzeBright, TextAlignmentOptions.MidlineLeft);
            RectTransform sRect = subTxt.GetComponent<RectTransform>();
            sRect.anchorMin = new Vector2(0f, 0f);
            sRect.anchorMax = new Vector2(0f, 1f);
            sRect.pivot = new Vector2(0f, 0.5f);
            sRect.anchoredPosition = new Vector2(265f, -2f);
            sRect.sizeDelta = new Vector2(540f, 0f);

            // Wax-seal Close Button (36 x 36)
            GameObject closeObj = CreateRect("CloseBtn", header.transform);
            RectTransform cRect = closeObj.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(1f, 0.5f);
            cRect.anchorMax = new Vector2(1f, 0.5f);
            cRect.pivot = new Vector2(1f, 0.5f);
            cRect.anchoredPosition = new Vector2(-14f, 0f);
            cRect.sizeDelta = new Vector2(36f, 36f);

            closeObj.AddComponent<Image>();
            Button closeBtn = closeObj.AddComponent<Button>();
            closeBtn.onClick.AddListener(Close);
            MedievalUITheme.ApplyCloseButton(closeBtn);
        }

        private void BuildFactionTabStrip(Transform windowParent)
        {
            GameObject strip = CreateRect("FactionTabStrip", windowParent);
            RectTransform sRect = strip.GetComponent<RectTransform>();
            sRect.anchorMin = new Vector2(0f, 1f);
            sRect.anchorMax = new Vector2(1f, 1f);
            sRect.pivot = new Vector2(0.5f, 1f);
            sRect.anchoredPosition = new Vector2(0f, -84f);
            sRect.sizeDelta = new Vector2(-28f, 44f);

            HorizontalLayoutGroup hlg = strip.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(2, 2, 2, 2);
            hlg.spacing = 6f;
            hlg.childAlignment = TextAnchor.MiddleLeft;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            _factionTabStrip = strip.transform;
        }

        private void BuildThreeColumnBody(Transform windowParent)
        {
            GameObject body = CreateRect("ThreeColumnBody", windowParent);
            RectTransform bRect = body.GetComponent<RectTransform>();
            bRect.anchorMin = new Vector2(0f, 0f);
            bRect.anchorMax = new Vector2(1f, 1f);
            bRect.offsetMin = new Vector2(16f, 16f);
            bRect.offsetMax = new Vector2(-16f, -138f);

            // Left Column: Scrollable Roster List (436 px)
            BuildLeftRosterColumn(body.transform);

            // Center Column: 3D Turntable Stage & Controls (650 px)
            BuildCenterTurntableColumn(body.transform);

            // Right Column: Unit Dossier (634 px)
            BuildRightDossierColumn(body.transform);
        }

        private void BuildLeftRosterColumn(Transform bodyParent)
        {
            GameObject col = CreateRect("LeftRosterColumn", bodyParent);
            RectTransform colRect = col.GetComponent<RectTransform>();
            colRect.anchorMin = new Vector2(0f, 0f);
            colRect.anchorMax = new Vector2(0f, 1f);
            colRect.pivot = new Vector2(0f, 0.5f);
            colRect.anchoredPosition = Vector2.zero;
            colRect.sizeDelta = new Vector2(436f, 0f);

            Image colBg = col.AddComponent<Image>();
            MedievalUITheme.ApplyInnerWell(colBg);
            colBg.raycastTarget = true;

            TextMeshProUGUI colHeader = CreateText("RosterHeader", col.transform, "<b>FACTION ROSTER (TIER 1 - 7)</b>", 13.5f, MedievalUITheme.BronzeBright, TextAlignmentOptions.MidlineLeft);
            RectTransform chRect = colHeader.GetComponent<RectTransform>();
            chRect.anchorMin = new Vector2(0f, 1f);
            chRect.anchorMax = new Vector2(1f, 1f);
            chRect.pivot = new Vector2(0.5f, 1f);
            chRect.anchoredPosition = new Vector2(0f, -8f);
            chRect.sizeDelta = new Vector2(-20f, 24f);

            // ScrollRect viewport
            GameObject scrollObj = CreateRect("RosterScroll", col.transform);
            RectTransform scRect = scrollObj.GetComponent<RectTransform>();
            scRect.anchorMin = Vector2.zero;
            scRect.anchorMax = Vector2.one;
            scRect.offsetMin = new Vector2(8f, 8f);
            scRect.offsetMax = new Vector2(-8f, -36f);

            scrollObj.AddComponent<RectMask2D>();
            _rosterScrollRect = scrollObj.AddComponent<ScrollRect>();
            _rosterScrollRect.horizontal = false;
            _rosterScrollRect.vertical = true;
            _rosterScrollRect.movementType = ScrollRect.MovementType.Clamped;
            _rosterScrollRect.scrollSensitivity = 36f;

            GameObject content = CreateRect("RosterContent", scrollObj.transform);
            RectTransform cRect = content.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(0f, 1f);
            cRect.anchorMax = new Vector2(1f, 1f);
            cRect.pivot = new Vector2(0.5f, 1f);
            cRect.anchoredPosition = Vector2.zero;
            cRect.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(2, 6, 2, 8);
            vlg.spacing = 6f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = content.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _rosterScrollRect.viewport = scRect;
            _rosterScrollRect.content = cRect;
            _rosterListContent = content.transform;
        }

        private void BuildCenterTurntableColumn(Transform bodyParent)
        {
            GameObject col = CreateRect("CenterTurntableColumn", bodyParent);
            RectTransform colRect = col.GetComponent<RectTransform>();
            colRect.anchorMin = new Vector2(0f, 0f);
            colRect.anchorMax = new Vector2(0f, 1f);
            colRect.pivot = new Vector2(0f, 0.5f);
            colRect.anchoredPosition = new Vector2(450f, 0f);
            colRect.sizeDelta = new Vector2(654f, 0f);

            Image colBg = col.AddComponent<Image>();
            MedievalUITheme.ApplyInnerWell(colBg);
            colBg.raycastTarget = false;

            // Top Unit Nameplate
            _centerNameText = CreateText("CenterCreatureName", col.transform, "<b>Creature</b>", 26f, MedievalUITheme.GoldHighlight, TextAlignmentOptions.Center);
            RectTransform cnRect = _centerNameText.GetComponent<RectTransform>();
            cnRect.anchorMin = new Vector2(0.5f, 1f);
            cnRect.anchorMax = new Vector2(0.5f, 1f);
            cnRect.pivot = new Vector2(0.5f, 1f);
            cnRect.anchoredPosition = new Vector2(0f, -12f);
            cnRect.sizeDelta = new Vector2(620f, 34f);

            _centerSubtitleText = CreateText("CenterCreatureSubtitle", col.transform, "Haven  |  Tier 1  |  Base Unit", 14.5f, MedievalUITheme.IvoryLight, TextAlignmentOptions.Center);
            RectTransform csRect = _centerSubtitleText.GetComponent<RectTransform>();
            csRect.anchorMin = new Vector2(0.5f, 1f);
            csRect.anchorMax = new Vector2(0.5f, 1f);
            csRect.pivot = new Vector2(0.5f, 1f);
            csRect.anchoredPosition = new Vector2(0f, -46f);
            csRect.sizeDelta = new Vector2(620f, 22f);

            // Framed 584 x 584 3D Turntable Viewport
            GameObject frame = CreateRect("ViewportFrame", col.transform);
            RectTransform fRect = frame.GetComponent<RectTransform>();
            fRect.anchorMin = new Vector2(0.5f, 1f);
            fRect.anchorMax = new Vector2(0.5f, 1f);
            fRect.pivot = new Vector2(0.5f, 1f);
            fRect.anchoredPosition = new Vector2(0f, -78f);
            fRect.sizeDelta = new Vector2(588f, 588f);

            Image fBg = frame.AddComponent<Image>();
            fBg.color = new Color(0.05f, 0.05f, 0.07f, 1f);
            fBg.raycastTarget = false;

            Outline fOut = frame.AddComponent<Outline>();
            fOut.effectColor = MedievalUITheme.GoldHighlight;
            fOut.effectDistance = new Vector2(1.8f, -1.8f);

            GameObject rawObj = CreateRect("TurntableRawImage", frame.transform);
            RectTransform rRect = rawObj.GetComponent<RectTransform>();
            rRect.anchorMin = Vector2.zero;
            rRect.anchorMax = Vector2.one;
            rRect.offsetMin = new Vector2(4f, 4f);
            rRect.offsetMax = new Vector2(-4f, -4f);

            _viewportRawImage = rawObj.AddComponent<RawImage>();
            _viewportRawImage.texture = _turntableRT;
            _viewportRawImage.color = Color.white;
            _viewportRawImage.raycastTarget = true;

            BestiaryViewportInput inputHandler = rawObj.AddComponent<BestiaryViewportInput>();
            inputHandler.Initialize(
                onDragStart: () => { _isDragging = true; },
                onDrag: HandleViewportDrag,
                onDragEnd: () => { _isDragging = false; },
                onScroll: HandleViewportScroll);

            // MODEL SOURCE Badge Pill overlaid cleanly at top-right of viewport
            GameObject badge = CreateRect("ModelSourceBadge", frame.transform);
            RectTransform bRect = badge.GetComponent<RectTransform>();
            bRect.anchorMin = new Vector2(1f, 1f);
            bRect.anchorMax = new Vector2(1f, 1f);
            bRect.pivot = new Vector2(1f, 1f);
            bRect.anchoredPosition = new Vector2(-12f, -12f);
            bRect.sizeDelta = new Vector2(154f, 28f);

            _modelSourceBadgeBg = badge.AddComponent<Image>();
            _modelSourceBadgeBg.color = new Color(0.10f, 0.24f, 0.34f, 0.92f);
            _modelSourceBadgeBg.raycastTarget = false;

            _modelSourceBadgeOutline = badge.AddComponent<Outline>();
            _modelSourceBadgeOutline.effectColor = new Color(0.40f, 0.78f, 1f, 0.85f);
            _modelSourceBadgeOutline.effectDistance = new Vector2(1.2f, -1.2f);

            _modelSourceBadgeText = CreateText("ModelSourceLabel", badge.transform, "<b>PROCEDURAL 3D</b>", 11.5f, MedievalUITheme.IvoryLight, TextAlignmentOptions.Center);
            StretchFull(_modelSourceBadgeText.GetComponent<RectTransform>());

            // Subtle Orbit/Zoom Hint Strip
            TextMeshProUGUI hintTxt = CreateText("ViewportHint", col.transform, "Left-Drag: Orbit  |  Mouse Wheel: Zoom", 12.5f, MedievalUITheme.BronzeBright, TextAlignmentOptions.Center);
            RectTransform htRect = hintTxt.GetComponent<RectTransform>();
            htRect.anchorMin = new Vector2(0.5f, 1f);
            htRect.anchorMax = new Vector2(0.5f, 1f);
            htRect.pivot = new Vector2(0.5f, 1f);
            htRect.anchoredPosition = new Vector2(0f, -672f);
            htRect.sizeDelta = new Vector2(588f, 22f);

            // Bottom Control Strip (AUTO-SPIN, RESET VIEW, BASE / UPGRADE)
            GameObject ctrlRow = CreateRect("ViewportControlsRow", col.transform);
            RectTransform crRect = ctrlRow.GetComponent<RectTransform>();
            crRect.anchorMin = new Vector2(0.5f, 0f);
            crRect.anchorMax = new Vector2(0.5f, 0f);
            crRect.pivot = new Vector2(0.5f, 0f);
            crRect.anchoredPosition = new Vector2(0f, 16f);
            crRect.sizeDelta = new Vector2(588f, 46f);

            HorizontalLayoutGroup hlg = ctrlRow.AddComponent<HorizontalLayoutGroup>();
            hlg.spacing = 10f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            _autoSpinButton = CreateControlButton(ctrlRow.transform, "AutoSpinBtn", "AUTO-SPIN: ON", primary: true, out _autoSpinLabel, () =>
            {
                _autoSpinEnabled = !_autoSpinEnabled;
                RefreshAutoSpinButtonVisual();
                if (_autoSpinEnabled) _renderDirty = true;
            });

            _resetViewButton = CreateControlButton(ctrlRow.transform, "ResetViewBtn", "RESET VIEW", primary: false, out _, () =>
            {
                _orbitYawDeg = DefaultYawDeg;
                _orbitPitchDeg = DefaultPitchDeg;
                _orbitDistance = _defaultDistance;
                _renderDirty = true;
            });

            _variantFlipButton = CreateControlButton(ctrlRow.transform, "VariantFlipBtn", "BASE / UPGRADE", primary: false, out _variantFlipLabel, FlipCreatureVariant);

            RefreshAutoSpinButtonVisual();
        }

        private void BuildRightDossierColumn(Transform bodyParent)
        {
            GameObject col = CreateRect("RightDossierColumn", bodyParent);
            RectTransform colRect = col.GetComponent<RectTransform>();
            colRect.anchorMin = new Vector2(0f, 0f);
            colRect.anchorMax = new Vector2(1f, 1f);
            colRect.offsetMin = new Vector2(1118f, 0f);
            colRect.offsetMax = Vector2.zero;

            Image colBg = col.AddComponent<Image>();
            MedievalUITheme.ApplyInnerWell(colBg);
            colBg.raycastTarget = true;

            // ScrollRect for full Unit Dossier
            GameObject scrollObj = CreateRect("DossierScroll", col.transform);
            RectTransform scRect = scrollObj.GetComponent<RectTransform>();
            scRect.anchorMin = Vector2.zero;
            scRect.anchorMax = Vector2.one;
            scRect.offsetMin = new Vector2(14f, 12f);
            scRect.offsetMax = new Vector2(-14f, -12f);

            scrollObj.AddComponent<RectMask2D>();
            _dossierScrollRect = scrollObj.AddComponent<ScrollRect>();
            _dossierScrollRect.horizontal = false;
            _dossierScrollRect.vertical = true;
            _dossierScrollRect.movementType = ScrollRect.MovementType.Clamped;
            _dossierScrollRect.scrollSensitivity = 32f;

            GameObject content = CreateRect("DossierContent", scrollObj.transform);
            RectTransform cRect = content.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(0f, 1f);
            cRect.anchorMax = new Vector2(1f, 1f);
            cRect.pivot = new Vector2(0.5f, 1f);
            cRect.anchoredPosition = Vector2.zero;
            cRect.sizeDelta = new Vector2(0f, 0f);

            VerticalLayoutGroup vlg = content.AddComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(4, 8, 4, 14);
            vlg.spacing = 12f;
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            ContentSizeFitter csf = content.AddComponent<ContentSizeFitter>();
            csf.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
            csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _dossierScrollRect.viewport = scRect;
            _dossierScrollRect.content = cRect;

            // 1. Identity Block (Portrait + Name + Meta)
            GameObject idRow = CreateRect("IdentityBlock", content.transform);
            LayoutElement idLe = idRow.AddComponent<LayoutElement>();
            idLe.minHeight = 92f;
            idLe.preferredHeight = 92f;

            GameObject portFrame = CreateRect("PortraitFrame", idRow.transform);
            RectTransform pfRect = portFrame.GetComponent<RectTransform>();
            pfRect.anchorMin = new Vector2(0f, 0.5f);
            pfRect.anchorMax = new Vector2(0f, 0.5f);
            pfRect.pivot = new Vector2(0f, 0.5f);
            pfRect.anchoredPosition = Vector2.zero;
            pfRect.sizeDelta = new Vector2(86f, 86f);
            Image pfBg = portFrame.AddComponent<Image>();
            pfBg.color = new Color(0.06f, 0.05f, 0.07f, 1f);
            pfBg.raycastTarget = false;
            Outline pfOut = portFrame.AddComponent<Outline>();
            pfOut.effectColor = MedievalUITheme.GoldHighlight;
            pfOut.effectDistance = new Vector2(1.5f, -1.5f);

            GameObject portImgObj = CreateRect("PortraitImg", portFrame.transform);
            RectTransform piRect = portImgObj.GetComponent<RectTransform>();
            piRect.anchorMin = Vector2.zero;
            piRect.anchorMax = Vector2.one;
            piRect.offsetMin = new Vector2(4f, 4f);
            piRect.offsetMax = new Vector2(-4f, -4f);
            _dossierPortraitImg = portImgObj.AddComponent<Image>();
            _dossierPortraitImg.preserveAspect = true;
            _dossierPortraitImg.raycastTarget = false;

            _dossierNameText = CreateText("DossierName", idRow.transform, "<b>Creature</b>", 22f, MedievalUITheme.GoldHighlight, TextAlignmentOptions.MidlineLeft);
            RectTransform dnRect = _dossierNameText.GetComponent<RectTransform>();
            dnRect.anchorMin = new Vector2(0f, 1f);
            dnRect.anchorMax = new Vector2(1f, 1f);
            dnRect.pivot = new Vector2(0f, 1f);
            dnRect.offsetMin = new Vector2(100f, -34f);

            // Top-Right Faction Crest Badge inside Dossier Identity Block
            GameObject crestObj = CreateRect("DossierFactionCrest", idRow.transform);
            RectTransform crRect = crestObj.GetComponent<RectTransform>();
            crRect.localScale = Vector3.one;
            crRect.anchorMin = new Vector2(1f, 1f);
            crRect.anchorMax = new Vector2(1f, 1f);
            crRect.pivot = new Vector2(1f, 1f);
            crRect.anchoredPosition = new Vector2(-2f, -2f);
            crRect.sizeDelta = new Vector2(34f, 34f);
            _dossierFactionCrestImg = crestObj.AddComponent<Image>();
            _dossierFactionCrestImg.preserveAspect = true;
            _dossierFactionCrestImg.raycastTarget = false;
            dnRect.offsetMax = new Vector2(0f, -4f);

            _dossierMetaText = CreateText("DossierMeta", idRow.transform, "", 14f, MedievalUITheme.IvoryLight, TextAlignmentOptions.TopLeft);
            _dossierMetaText.lineSpacing = 4f;
            RectTransform dmRect = _dossierMetaText.GetComponent<RectTransform>();
            dmRect.anchorMin = new Vector2(0f, 0f);
            dmRect.anchorMax = new Vector2(1f, 1f);
            dmRect.offsetMin = new Vector2(100f, 2f);
            dmRect.offsetMax = new Vector2(0f, -38f);

            // Divider
            AddDossierDivider(content.transform);

            // 2. Combat Attributes Grid (2 columns x 5 rows)
            AddSectionHeader(content.transform, "COMBAT ATTRIBUTES");
            GameObject gridObj = CreateRect("StatsGrid", content.transform);
            GridLayoutGroup grid = gridObj.AddComponent<GridLayoutGroup>();
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 2;
            grid.cellSize = new Vector2(282f, 36f);
            grid.spacing = new Vector2(10f, 6f);
            grid.childAlignment = TextAnchor.UpperCenter;
            LayoutElement gridLe = gridObj.AddComponent<LayoutElement>();
            gridLe.minHeight = 206f;
            gridLe.preferredHeight = 206f;

            _statAtkVal = CreateStatRow(gridObj.transform, "Attack", MedievalUITheme.IconStatAttack);
            _statDefVal = CreateStatRow(gridObj.transform, "Defense", MedievalUITheme.IconStatDefense);
            _statDmgVal = CreateStatRow(gridObj.transform, "Damage", MedievalUITheme.IconStatAttack);
            _statHpVal = CreateStatRow(gridObj.transform, "Health", MedievalUITheme.IconStatDefense);
            _statSpdVal = CreateStatRow(gridObj.transform, "Speed", MedievalUITheme.IconMovement);
            _statInitVal = CreateStatRow(gridObj.transform, "Initiative", MedievalUITheme.IconCalendar);
            _statShotsVal = CreateStatRow(gridObj.transform, "Shots", MedievalUITheme.IconStatAttack);
            _statManaVal = CreateStatRow(gridObj.transform, "Mana", MedievalUITheme.IconStatSpellPower);
            _statCostVal = CreateStatRow(gridObj.transform, "Gold Cost", MedievalUITheme.IconGold);
            _statPowerVal = CreateStatRow(gridObj.transform, "AI Value", MedievalUITheme.IconExpStar);

            AddDossierDivider(content.transform);

            // 3. Passive Abilities Section
            AddSectionHeader(content.transform, "ABILITIES & TRAITS");
            _dossierAbilitiesText = CreateText("AbilitiesBody", content.transform, "None", 14.5f, MedievalUITheme.IvoryLight, TextAlignmentOptions.TopLeft);
            _dossierAbilitiesText.textWrappingMode = TextWrappingModes.Normal;
            _dossierAbilitiesText.lineSpacing = 5f;

            AddDossierDivider(content.transform);

            // 4. Innate / Caster Spells Section
            AddSectionHeader(content.transform, "INNATE & CASTER SPELLS");
            GameObject spellsBox = CreateRect("SpellsList", content.transform);
            VerticalLayoutGroup spVlg = spellsBox.AddComponent<VerticalLayoutGroup>();
            spVlg.spacing = 6f;
            spVlg.childAlignment = TextAnchor.UpperLeft;
            spVlg.childControlWidth = true;
            spVlg.childControlHeight = false;
            spVlg.childForceExpandWidth = true;
            spVlg.childForceExpandHeight = false;
            _dossierSpellsContainer = spellsBox.transform;
        }

        // =====================================================================
        // DYNAMIC UI REFRESHERS
        // =====================================================================
        private void RebuildFactionTabs()
        {
            if (_factionTabStrip == null) return;
            for (int i = _factionTabStrip.childCount - 1; i >= 0; i--)
            {
                Destroy(_factionTabStrip.GetChild(i).gameObject);
            }
            _factionTabButtons.Clear();

            for (int i = 0; i < _availableFactions.Count; i++)
            {
                Faction faction = _availableFactions[i];
                int count = _creaturesByFaction.TryGetValue(faction, out List<CreatureData> list) ? list.Count : 0;
                string label = $"{faction} ({count})";

                GameObject tabObj = CreateRect($"Tab_{faction}", _factionTabStrip);
                tabObj.AddComponent<Image>();
                Button btn = tabObj.AddComponent<Button>();

                // Compact Faction Crest Icon on left side of each tab
                GameObject crestObj = CreateRect("CrestIcon", tabObj.transform);
                RectTransform crestRect = crestObj.GetComponent<RectTransform>();
                crestRect.localScale = Vector3.one;
                crestRect.anchorMin = new Vector2(0f, 0.5f);
                crestRect.anchorMax = new Vector2(0f, 0.5f);
                crestRect.pivot = new Vector2(0f, 0.5f);
                crestRect.anchoredPosition = new Vector2(7f, 0f);
                crestRect.sizeDelta = new Vector2(22f, 22f);
                Image crestImg = crestObj.AddComponent<Image>();
                crestImg.sprite = MedievalUITheme.GetFactionCrestIcon(faction);
                crestImg.preserveAspect = true;
                crestImg.raycastTarget = false;

                TextMeshProUGUI txt = CreateText("Label", tabObj.transform, label, 13f, MedievalUITheme.IvoryLight, TextAlignmentOptions.Center);
                RectTransform txtRect = txt.GetComponent<RectTransform>();
                txtRect.localScale = Vector3.one;
                txtRect.anchorMin = Vector2.zero;
                txtRect.anchorMax = Vector2.one;
                txtRect.offsetMin = new Vector2(30f, 0f);
                txtRect.offsetMax = new Vector2(-4f, 0f);
                txt.textWrappingMode = TextWrappingModes.NoWrap;
                txt.overflowMode = TextOverflowModes.Ellipsis;

                Faction captured = faction;
                btn.onClick.AddListener(() => SelectFaction(captured));
                MedievalUITheme.ApplyIronButton(btn, txt, primaryAccent: false);
                _factionTabButtons[faction] = btn;
            }

            UpdateFactionTabHighlights();
        }

        private void UpdateFactionTabHighlights()
        {
            foreach (var kvp in _factionTabButtons)
            {
                Button btn = kvp.Value;
                if (btn == null) continue;
                bool isActive = (kvp.Key == _selectedFaction);
                TextMeshProUGUI lbl = btn.GetComponentInChildren<TextMeshProUGUI>(true);
                MedievalUITheme.ApplyIronButton(btn, lbl, primaryAccent: isActive);
            }
        }

        private void RebuildRosterList()
        {
            if (_rosterListContent == null) return;
            for (int i = _rosterListContent.childCount - 1; i >= 0; i--)
            {
                Destroy(_rosterListContent.GetChild(i).gameObject);
            }
            _rosterRowBackgrounds.Clear();
            _rosterRowOutlines.Clear();

            if (!_creaturesByFaction.TryGetValue(_selectedFaction, out List<CreatureData> list) || list.Count == 0)
            {
                return;
            }

            int lastTier = -1;
            for (int i = 0; i < list.Count; i++)
            {
                CreatureData creature = list[i];
                if (creature == null) continue;

                if (creature.Tier != lastTier)
                {
                    lastTier = creature.Tier;
                    BuildTierGroupLabel(_rosterListContent, lastTier);
                }

                BuildRosterRow(_rosterListContent, creature);
            }

            UpdateRosterRowHighlights();
        }

        private static void BuildTierGroupLabel(Transform parent, int tier)
        {
            GameObject lblRow = CreateRect($"TierGroup_{tier}", parent);
            RectTransform rt = lblRow.GetComponent<RectTransform>();
            rt.sizeDelta = new Vector2(0f, 22f);

            LayoutElement le = lblRow.AddComponent<LayoutElement>();
            le.minHeight = 22f;
            le.preferredHeight = 22f;

            TextMeshProUGUI txt = CreateText("Text", lblRow.transform, $"<b>TIER {tier}</b>", 12f, MedievalUITheme.BronzeBright, TextAlignmentOptions.MidlineLeft);
            RectTransform tRect = txt.GetComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            tRect.offsetMin = new Vector2(6f, 0f);
            tRect.offsetMax = Vector2.zero;
        }

        private void BuildRosterRow(Transform parent, CreatureData creature)
        {
            int rank = ResolveUpgradeRank(creature);
            bool isUpgraded = rank > 0;

            GameObject row = CreateRect($"RosterRow_{creature.CreatureName}", parent);
            RectTransform rowRect = row.GetComponent<RectTransform>();
            rowRect.sizeDelta = new Vector2(0f, 58f);

            LayoutElement le = row.AddComponent<LayoutElement>();
            le.minHeight = 58f;
            le.preferredHeight = 58f;

            Image rowBg = row.AddComponent<Image>();
            rowBg.color = isUpgraded
                ? new Color(0.14f, 0.12f, 0.10f, 0.94f)
                : new Color(0.09f, 0.09f, 0.11f, 0.92f);
            rowBg.raycastTarget = true;

            Outline rowOutline = row.AddComponent<Outline>();
            rowOutline.effectColor = isUpgraded
                ? new Color(0.76f, 0.58f, 0.24f, 0.55f)
                : new Color(0.32f, 0.30f, 0.34f, 0.50f);
            rowOutline.effectDistance = new Vector2(1.2f, -1.2f);

            Button btn = row.AddComponent<Button>();
            btn.targetGraphic = rowBg;
            CreatureData captured = creature;
            btn.onClick.AddListener(() => SelectCreature(captured));

            // Small Framed Portrait (44 x 44)
            GameObject portFrame = CreateRect("PortraitFrame", row.transform);
            RectTransform pfRect = portFrame.GetComponent<RectTransform>();
            pfRect.anchorMin = new Vector2(0f, 0.5f);
            pfRect.anchorMax = new Vector2(0f, 0.5f);
            pfRect.pivot = new Vector2(0f, 0.5f);
            pfRect.anchoredPosition = new Vector2(isUpgraded ? 16f : 8f, 0f);
            pfRect.sizeDelta = new Vector2(44f, 44f);
            Image pfBg = portFrame.AddComponent<Image>();
            pfBg.color = new Color(0.05f, 0.05f, 0.07f, 1f);
            pfBg.raycastTarget = false;

            GameObject portObj = CreateRect("Portrait", portFrame.transform);
            RectTransform pRect = portObj.GetComponent<RectTransform>();
            pRect.anchorMin = Vector2.zero;
            pRect.anchorMax = Vector2.one;
            pRect.offsetMin = new Vector2(2f, 2f);
            pRect.offsetMax = new Vector2(-2f, -2f);
            Image pImg = portObj.AddComponent<Image>();
            Sprite portrait = MedievalUITheme.LoadRealCreaturePortrait(creature);
            pImg.sprite = portrait != null ? portrait : MedievalUITheme.GetFactionIcon(creature.FactionType);
            pImg.preserveAspect = true;
            pImg.color = Color.white;
            pImg.raycastTarget = false;

            // Creature Name
            float nameLeft = (isUpgraded ? 16f : 8f) + 52f;
            string safeName = MedievalUITheme.SanitizeAscii(creature.CreatureName);
            Color nameColor = isUpgraded ? MedievalUITheme.GoldHighlight : MedievalUITheme.IvoryLight;
            TextMeshProUGUI nameTxt = CreateText("Name", row.transform, $"<b>{safeName}</b>", 15f, nameColor, TextAlignmentOptions.MidlineLeft);
            nameTxt.textWrappingMode = TextWrappingModes.NoWrap;
            nameTxt.overflowMode = TextOverflowModes.Ellipsis;
            RectTransform nRect = nameTxt.GetComponent<RectTransform>();
            nRect.anchorMin = new Vector2(0f, 0.5f);
            nRect.anchorMax = new Vector2(1f, 0.5f);
            nRect.pivot = new Vector2(0f, 0.5f);
            nRect.offsetMin = new Vector2(nameLeft, -14f);
            nRect.offsetMax = new Vector2(-96f, 14f);

            // Right Badges: Tier Pill (T1..T7) + Optional UPG / UPG+ Tag
            GameObject tierPill = CreateRect("TierPill", row.transform);
            RectTransform tpRect = tierPill.GetComponent<RectTransform>();
            tpRect.anchorMin = new Vector2(1f, 0.5f);
            tpRect.anchorMax = new Vector2(1f, 0.5f);
            tpRect.pivot = new Vector2(1f, 0.5f);
            tpRect.anchoredPosition = new Vector2(-8f, 0f);
            tpRect.sizeDelta = new Vector2(34f, 22f);
            Image tpBg = tierPill.AddComponent<Image>();
            tpBg.color = new Color(0.16f, 0.14f, 0.12f, 0.96f);
            tpBg.raycastTarget = false;
            TextMeshProUGUI tpTxt = CreateText("TierText", tierPill.transform, $"<b>T{creature.Tier}</b>", 11.5f, MedievalUITheme.BronzeBright, TextAlignmentOptions.Center);
            StretchFull(tpTxt.GetComponent<RectTransform>());

            if (isUpgraded)
            {
                GameObject upgPill = CreateRect("UpgPill", row.transform);
                RectTransform upRect = upgPill.GetComponent<RectTransform>();
                upRect.anchorMin = new Vector2(1f, 0.5f);
                upRect.anchorMax = new Vector2(1f, 0.5f);
                upRect.pivot = new Vector2(1f, 0.5f);
                upRect.anchoredPosition = new Vector2(-46f, 0f);
                upRect.sizeDelta = new Vector2(44f, 22f);
                Image upBg = upgPill.AddComponent<Image>();
                upBg.color = rank == 2
                    ? new Color(0.32f, 0.16f, 0.24f, 0.95f)
                    : new Color(0.28f, 0.22f, 0.10f, 0.95f);
                upBg.raycastTarget = false;
                TextMeshProUGUI upTxt = CreateText("UpgText", upgPill.transform, rank == 2 ? "<b>UPG+</b>" : "<b>UPG</b>", 10.5f, MedievalUITheme.GoldHighlight, TextAlignmentOptions.Center);
                StretchFull(upTxt.GetComponent<RectTransform>());
            }

            _rosterRowBackgrounds[creature] = rowBg;
            _rosterRowOutlines[creature] = rowOutline;
        }

        private void UpdateRosterRowHighlights()
        {
            foreach (var kvp in _rosterRowBackgrounds)
            {
                CreatureData c = kvp.Key;
                Image bg = kvp.Value;
                if (bg == null) continue;

                bool isSelected = (c == _selectedCreature);
                bool isUpgraded = ResolveUpgradeRank(c) > 0;

                if (isSelected)
                {
                    bg.color = new Color(0.24f, 0.19f, 0.11f, 0.98f);
                }
                else
                {
                    bg.color = isUpgraded
                        ? new Color(0.14f, 0.12f, 0.10f, 0.94f)
                        : new Color(0.09f, 0.09f, 0.11f, 0.92f);
                }

                if (_rosterRowOutlines.TryGetValue(c, out Outline outline) && outline != null)
                {
                    outline.effectColor = isSelected
                        ? MedievalUITheme.GoldHighlight
                        : (isUpgraded ? new Color(0.76f, 0.58f, 0.24f, 0.55f) : new Color(0.32f, 0.30f, 0.34f, 0.50f));
                    outline.effectDistance = isSelected ? new Vector2(1.8f, -1.8f) : new Vector2(1.2f, -1.2f);
                }
            }
        }

        private void UpdateCenterHeader(CreatureData creature, ModelSourceKind sourceKind)
        {
            if (creature == null) return;

            int rank = ResolveUpgradeRank(creature);
            string rankLabel = rank == 0 ? "Base Unit" : (rank == 1 ? "Upgraded (Variant A)" : "Upgraded (Variant B)");
            string sizeLabel = creature.IsLarge ? "2x2 Large" : "1x1";

            if (_centerNameText != null)
            {
                _centerNameText.text = $"<b>{MedievalUITheme.SanitizeAscii(creature.CreatureName)}</b>";
            }

            if (_centerSubtitleText != null)
            {
                _centerSubtitleText.text = $"{creature.FactionType}  |  Tier {creature.Tier}  |  {rankLabel}  |  {sizeLabel}";
            }

            if (_modelSourceBadgeText != null && _modelSourceBadgeBg != null && _modelSourceBadgeOutline != null)
            {
                switch (sourceKind)
                {
                    case ModelSourceKind.CustomPrefab:
                        _modelSourceBadgeText.text = "<b>CUSTOM PREFAB</b>";
                        _modelSourceBadgeBg.color = new Color(0.09f, 0.26f, 0.16f, 0.94f);
                        _modelSourceBadgeOutline.effectColor = new Color(0.30f, 0.86f, 0.48f, 0.90f);
                        break;
                    case ModelSourceKind.Procedural3D:
                        _modelSourceBadgeText.text = "<b>PROCEDURAL 3D</b>";
                        _modelSourceBadgeBg.color = new Color(0.09f, 0.20f, 0.34f, 0.94f);
                        _modelSourceBadgeOutline.effectColor = new Color(0.42f, 0.78f, 1.00f, 0.90f);
                        break;
                    default:
                        _modelSourceBadgeText.text = "<b>FALLBACK MODEL</b>";
                        _modelSourceBadgeBg.color = new Color(0.28f, 0.20f, 0.08f, 0.94f);
                        _modelSourceBadgeOutline.effectColor = new Color(0.92f, 0.66f, 0.24f, 0.90f);
                        break;
                }
            }
        }

        private void RefreshAutoSpinButtonVisual()
        {
            if (_autoSpinButton == null || _autoSpinLabel == null) return;
            _autoSpinLabel.text = _autoSpinEnabled ? "AUTO-SPIN: ON" : "AUTO-SPIN: OFF";
            MedievalUITheme.ApplyIronButton(_autoSpinButton, _autoSpinLabel, primaryAccent: _autoSpinEnabled);
        }

        private void RefreshVariantFlipButton(CreatureData creature)
        {
            if (_variantFlipButton == null || _variantFlipLabel == null) return;
            List<CreatureData> family = GetTierFamilyCounterparts(creature);
            bool hasVariants = family.Count > 1;
            _variantFlipButton.interactable = hasVariants;

            if (hasVariants)
            {
                int idx = family.IndexOf(creature);
                CreatureData next = family[(idx + 1) % family.Count];
                int nextRank = ResolveUpgradeRank(next);
                string tag = nextRank == 0 ? "VIEW BASE" : (nextRank == 1 ? "VIEW UPGRADE" : "VIEW ALT UPG");
                _variantFlipLabel.text = tag;
            }
            else
            {
                _variantFlipLabel.text = "SINGLE VARIANT";
            }

            MedievalUITheme.ApplyIronButton(_variantFlipButton, _variantFlipLabel, primaryAccent: false);
        }

        private void RefreshDossierPanel(CreatureData creature)
        {
            if (creature == null) return;

            if (_dossierPortraitImg != null)
            {
                Sprite port = MedievalUITheme.LoadRealCreaturePortrait(creature);
                _dossierPortraitImg.sprite = port != null ? port : MedievalUITheme.GetFactionCrestIcon(creature.FactionType);
            }

            if (_dossierFactionCrestImg != null)
            {
                _dossierFactionCrestImg.sprite = MedievalUITheme.GetFactionCrestIcon(creature.FactionType);
            }

            if (_dossierNameText != null)
            {
                _dossierNameText.text = $"<b>{MedievalUITheme.SanitizeAscii(creature.CreatureName)}</b>";
            }

            if (_dossierMetaText != null)
            {
                int rank = ResolveUpgradeRank(creature);
                string rankTag = rank == 0 ? "Base" : (rank == 1 ? "Upgraded A" : "Upgraded B");
                string sizeTag = creature.IsLarge ? "2x2 Large" : "1x1 Standard";
                string extraCost = (!string.IsNullOrWhiteSpace(creature.SecondaryResourceType) && creature.SecondaryResourceCost > 0)
                    ? $", {creature.SecondaryResourceCost} {MedievalUITheme.SanitizeAscii(creature.SecondaryResourceType)}"
                    : "";
                _dossierMetaText.text =
                    $"Faction: <b>{creature.FactionType}</b>  |  Tier: <b>{creature.Tier}</b> ({rankTag})\n" +
                    $"Footprint: <b>{sizeTag}</b>  |  Growth: <b>{creature.WeeklyGrowth}/wk</b>\n" +
                    $"Recruit Cost: <b>{creature.GoldCost} Gold{extraCost}</b>";
            }

            if (_statAtkVal != null) _statAtkVal.text = creature.Attack.ToString();
            if (_statDefVal != null) _statDefVal.text = creature.Defense.ToString();
            if (_statDmgVal != null) _statDmgVal.text = $"{creature.MinDamage}-{creature.MaxDamage}";
            if (_statHpVal != null) _statHpVal.text = creature.MaxHealth.ToString();
            if (_statSpdVal != null) _statSpdVal.text = creature.IsFlying ? $"{creature.Speed} (Fly)" : creature.Speed.ToString();
            if (_statInitVal != null) _statInitVal.text = creature.Initiative.ToString();
            if (_statShotsVal != null) _statShotsVal.text = creature.IsRanged ? creature.MaxAmmo.ToString() : "--";
            if (_statManaVal != null) _statManaVal.text = creature.MaxMana > 0 ? creature.MaxMana.ToString() : "--";
            if (_statCostVal != null) _statCostVal.text = creature.GoldCost > 0 ? creature.GoldCost.ToString() : "--";
            if (_statPowerVal != null) _statPowerVal.text = creature.AIValue.ToString();

            // Abilities list
            if (_dossierAbilitiesText != null)
            {
                string text = DescribeAbilities(creature);
                _dossierAbilitiesText.text = text.Length > 0 ? text : "<color=#9A8E7A>No special passive abilities.</color>";
            }

            // Resolved Innate / Caster Spells
            RefreshDossierSpells(creature);

            if (_dossierScrollRect != null)
            {
                _dossierScrollRect.verticalNormalizedPosition = 1f;
            }
        }

        /// <summary>
        /// One line for each ability; empty if there is none.
        /// </summary>
        internal static string DescribeAbilities(CreatureData creature)
        {
            var lines = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (creature.IsRanged)
            {
                seen.Add("Shooter");
                lines.Add($"<color={MedievalUITheme.HexGold}><b>Shooter:</b></color> Attacks from afar ({creature.MaxAmmo} shots).");
            }
            if (creature.IsFlying)
            {
                seen.Add("Flying");
                lines.Add($"<color={MedievalUITheme.HexGold}><b>Flying:</b></color> Flies over obstacles and units.");
            }
            if (creature.IsLarge)
            {
                seen.Add("Large Creature");
                lines.Add($"<color={MedievalUITheme.HexGold}><b>Large Creature:</b></color> Occupies a 2x2 tile footprint.");
            }

            if (creature.Abilities != null)
            {
                for (int i = 0; i < creature.Abilities.Count; i++)
                {
                    CreatureAbility ab = creature.Abilities[i];
                    if (ab == null) continue;
                    string abName = !string.IsNullOrWhiteSpace(ab.AbilityName)
                        ? MedievalUITheme.SanitizeAscii(ab.AbilityName)
                        : ab.GetType().Name.Replace("Ability", "");
                    if (!seen.Add(abName)) continue;

                    string desc = MedievalUITheme.SanitizeAscii(ab.Description);
                    if (string.IsNullOrWhiteSpace(desc) || desc.StartsWith("Stub ability", StringComparison.OrdinalIgnoreCase))
                    {
                        desc = "Combat creature trait.";
                    }
                    lines.Add($"<color={MedievalUITheme.HexGold}><b>{abName}:</b></color> {desc}");
                }
            }
            return string.Join("\n", lines);
        }

        private void RefreshDossierSpells(CreatureData creature)
        {
            if (_dossierSpellsContainer == null) return;
            for (int i = _dossierSpellsContainer.childCount - 1; i >= 0; i--)
            {
                Destroy(_dossierSpellsContainer.GetChild(i).gameObject);
            }

            List<CreatureSpellEntry> resolvedSpells = ResolveCreatureSpellEntries(creature);
            if (resolvedSpells.Count == 0)
            {
                GameObject noneObj = CreateRect("NoSpellsNote", _dossierSpellsContainer);
                noneObj.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 24f);
                LayoutElement le = noneObj.AddComponent<LayoutElement>();
                le.minHeight = 24f;
                le.preferredHeight = 24f;

                TextMeshProUGUI txt = CreateText("Text", noneObj.transform, "<color=#9A8E7A>No combat spells.</color>", 14f, MedievalUITheme.IvoryLight, TextAlignmentOptions.MidlineLeft);
                StretchFull(txt.GetComponent<RectTransform>());
                return;
            }

            for (int i = 0; i < resolvedSpells.Count; i++)
            {
                CreatureSpellEntry entry = resolvedSpells[i];
                Spell sp = entry.spell;
                if (sp == null) continue;

                GameObject card = CreateRect($"SpellCard_{sp.SpellName}", _dossierSpellsContainer);
                card.GetComponent<RectTransform>().sizeDelta = new Vector2(0f, 48f);
                LayoutElement le = card.AddComponent<LayoutElement>();
                le.minHeight = 48f;
                le.preferredHeight = 48f;

                Image bg = card.AddComponent<Image>();
                bg.color = new Color(0.11f, 0.10f, 0.14f, 0.92f);
                bg.raycastTarget = false;

                Outline outl = card.AddComponent<Outline>();
                outl.effectColor = new Color(0.55f, 0.45f, 0.25f, 0.65f);
                outl.effectDistance = new Vector2(1f, -1f);

                // Spell Icon (36 x 36)
                GameObject iconObj = CreateRect("SpellIcon", card.transform);
                RectTransform iRect = iconObj.GetComponent<RectTransform>();
                iRect.anchorMin = new Vector2(0f, 0.5f);
                iRect.anchorMax = new Vector2(0f, 0.5f);
                iRect.pivot = new Vector2(0f, 0.5f);
                iRect.anchoredPosition = new Vector2(8f, 0f);
                iRect.sizeDelta = new Vector2(36f, 36f);

                Image iconImg = iconObj.AddComponent<Image>();
                Sprite spSprite = SpellCatalog.ResolveSpellIcon(sp);
                iconImg.sprite = spSprite != null ? spSprite : MedievalUITheme.IconStatSpellPower;
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;

                string safeSpellName = MedievalUITheme.SanitizeAscii(sp.SpellName);
                string details = $"<color={MedievalUITheme.HexGold}><b>{safeSpellName}</b></color>  <color={MedievalUITheme.HexAzure}>({sp.ManaCost} MP)</color>\n" +
                                 $"<size=88%><color=#C8BCA4>{sp.School} Magic  |  {entry.mastery} Mastery  |  Tier {sp.SpellLevel}</color></size>";

                TextMeshProUGUI txt = CreateText("SpellDetails", card.transform, details, 13.5f, MedievalUITheme.IvoryLight, TextAlignmentOptions.MidlineLeft);
                RectTransform tRect = txt.GetComponent<RectTransform>();
                tRect.anchorMin = Vector2.zero;
                tRect.anchorMax = Vector2.one;
                tRect.offsetMin = new Vector2(54f, 2f);
                tRect.offsetMax = new Vector2(-8f, -2f);
            }
        }

        internal static List<CreatureSpellEntry> ResolveCreatureSpellEntries(CreatureData creature)
        {
            var result = new List<CreatureSpellEntry>();
            if (creature == null) return result;

            bool hasInnate = false;
            var innate = creature.InnateSpells;
            if (innate != null && innate.Count > 0)
            {
                for (int i = 0; i < innate.Count; i++)
                {
                    if (innate[i].spell != null)
                    {
                        Spell canonical = SpellCatalog.Canonicalize(innate[i].spell);
                        result.Add(new CreatureSpellEntry(canonical != null ? canonical : innate[i].spell, innate[i].mastery));
                        hasInnate = true;
                    }
                }
            }

            if (!hasInnate)
            {
                bool hasCasterAbility = false;
                if (creature.Abilities != null)
                {
                    for (int i = 0; i < creature.Abilities.Count; i++)
                    {
                        if (creature.Abilities[i] is CasterAbility)
                        {
                            hasCasterAbility = true;
                            break;
                        }
                    }
                }

                if (creature.MaxMana > 0 || hasCasterAbility)
                {
                    List<CreatureSpellEntry> fallbacks = SpellCatalog.GetFallbackCreatureCasterSpells(creature);
                    for (int i = 0; i < fallbacks.Count; i++)
                    {
                        if (fallbacks[i].spell != null)
                        {
                            result.Add(fallbacks[i]);
                        }
                    }
                }
            }

            return result;
        }

        // =====================================================================
        // PALETTES & UI ELEMENT FACTORIES
        // =====================================================================
        private static void GetFactionStagePalette(Faction faction, out Color bgColor, out Color keyColor, out Color rimColor)
        {
            keyColor = new Color(1.00f, 0.94f, 0.86f, 1f);
            switch (faction)
            {
                case Faction.Haven:
                    bgColor = new Color(0.08f, 0.11f, 0.18f, 1f);
                    rimColor = new Color(1.00f, 0.84f, 0.42f, 1f);
                    break;
                case Faction.Necropolis:
                    bgColor = new Color(0.06f, 0.11f, 0.10f, 1f);
                    rimColor = new Color(0.32f, 0.92f, 0.56f, 1f);
                    break;
                case Faction.Inferno:
                    bgColor = new Color(0.15f, 0.06f, 0.05f, 1f);
                    rimColor = new Color(1.00f, 0.46f, 0.18f, 1f);
                    break;
                case Faction.Sylvan:
                    bgColor = new Color(0.06f, 0.13f, 0.08f, 1f);
                    rimColor = new Color(0.56f, 0.94f, 0.44f, 1f);
                    break;
                case Faction.Dungeon:
                    bgColor = new Color(0.10f, 0.06f, 0.14f, 1f);
                    rimColor = new Color(0.76f, 0.44f, 1.00f, 1f);
                    break;
                case Faction.Academy:
                    bgColor = new Color(0.11f, 0.10f, 0.16f, 1f);
                    rimColor = new Color(0.96f, 0.82f, 0.44f, 1f);
                    break;
                case Faction.Fortress:
                    bgColor = new Color(0.13f, 0.09f, 0.07f, 1f);
                    rimColor = new Color(1.00f, 0.62f, 0.28f, 1f);
                    break;
                case Faction.Stronghold:
                    bgColor = new Color(0.14f, 0.10f, 0.06f, 1f);
                    rimColor = new Color(0.95f, 0.68f, 0.34f, 1f);
                    break;
                default:
                    bgColor = new Color(0.09f, 0.09f, 0.11f, 1f);
                    rimColor = new Color(0.78f, 0.78f, 0.86f, 1f);
                    break;
            }
        }

        private static Color GetFactionAccentColor(Faction faction)
        {
            switch (faction)
            {
                case Faction.Haven: return new Color(0.24f, 0.46f, 0.82f, 1f);
                case Faction.Necropolis: return new Color(0.22f, 0.64f, 0.42f, 1f);
                case Faction.Inferno: return new Color(0.78f, 0.22f, 0.14f, 1f);
                case Faction.Sylvan: return new Color(0.24f, 0.62f, 0.26f, 1f);
                case Faction.Dungeon: return new Color(0.48f, 0.24f, 0.68f, 1f);
                case Faction.Academy: return new Color(0.78f, 0.64f, 0.24f, 1f);
                case Faction.Fortress: return new Color(0.72f, 0.38f, 0.18f, 1f);
                case Faction.Stronghold: return new Color(0.66f, 0.42f, 0.18f, 1f);
                default: return new Color(0.52f, 0.52f, 0.58f, 1f);
            }
        }

        private static GameObject CreateRect(string objName, Transform parent)
        {
            GameObject obj = new GameObject(objName, typeof(RectTransform));
            obj.transform.SetParent(parent, false);
            RectTransform rt = obj.GetComponent<RectTransform>();
            rt.localScale = Vector3.one;
            return obj;
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            rt.localScale = Vector3.one;
        }

        private static TextMeshProUGUI CreateText(string objName, Transform parent, string text, float fontSize, Color color, TextAlignmentOptions align)
        {
            GameObject obj = CreateRect(objName, parent);
            TextMeshProUGUI tmp = obj.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            tmp.fontSize = fontSize;
            tmp.color = color;
            tmp.alignment = align;
            tmp.raycastTarget = false;
            return tmp;
        }

        private static Button CreateControlButton(Transform parent, string objName, string label, bool primary, out TextMeshProUGUI labelOut, Action onClick)
        {
            GameObject obj = CreateRect(objName, parent);
            obj.AddComponent<Image>();
            Button btn = obj.AddComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                if (onClick != null) onClick.Invoke();
            });

            labelOut = CreateText("Label", obj.transform, label, 14f, MedievalUITheme.IvoryLight, TextAlignmentOptions.Center);
            StretchFull(labelOut.GetComponent<RectTransform>());
            MedievalUITheme.ApplyIronButton(btn, labelOut, primaryAccent: primary);
            return btn;
        }

        private static void AddSectionHeader(Transform parent, string title)
        {
            TextMeshProUGUI txt = CreateText($"Header_{title}", parent, $"<b>{title}</b>", 13.5f, MedievalUITheme.BronzeBright, TextAlignmentOptions.MidlineLeft);
            LayoutElement le = txt.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 20f;
            le.preferredHeight = 20f;
        }

        private static void AddDossierDivider(Transform parent)
        {
            GameObject div = MedievalUITheme.CreateOrnateDivider(parent, 10f);
            RectTransform rt = div.GetComponent<RectTransform>();
            rt.localScale = Vector3.one;
            LayoutElement le = div.GetComponent<LayoutElement>();
            if (le == null) le = div.AddComponent<LayoutElement>();
            le.minHeight = 10f;
            le.preferredHeight = 10f;
        }

        private static TextMeshProUGUI CreateStatRow(Transform gridParent, string statName, Sprite icon)
        {
            GameObject cell = CreateRect($"Stat_{statName}", gridParent);
            Image bg = cell.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.08f, 0.11f, 0.90f);
            bg.raycastTarget = false;

            if (icon != null)
            {
                GameObject icObj = CreateRect("Icon", cell.transform);
                RectTransform iRect = icObj.GetComponent<RectTransform>();
                iRect.anchorMin = new Vector2(0f, 0.5f);
                iRect.anchorMax = new Vector2(0f, 0.5f);
                iRect.pivot = new Vector2(0f, 0.5f);
                iRect.anchoredPosition = new Vector2(8f, 0f);
                iRect.sizeDelta = new Vector2(22f, 22f);
                Image icImg = icObj.AddComponent<Image>();
                icImg.sprite = icon;
                icImg.preserveAspect = true;
                icImg.raycastTarget = false;
            }

            TextMeshProUGUI lbl = CreateText("Label", cell.transform, statName, 14f, new Color(0.80f, 0.75f, 0.65f, 1f), TextAlignmentOptions.MidlineLeft);
            RectTransform lRect = lbl.GetComponent<RectTransform>();
            lRect.anchorMin = Vector2.zero;
            lRect.anchorMax = Vector2.one;
            lRect.offsetMin = new Vector2(36f, 0f);
            lRect.offsetMax = new Vector2(-94f, 0f);

            TextMeshProUGUI val = CreateText("Value", cell.transform, "0", 15f, MedievalUITheme.GoldHighlight, TextAlignmentOptions.MidlineRight);
            val.fontStyle = FontStyles.Bold;
            RectTransform vRect = val.GetComponent<RectTransform>();
            vRect.anchorMin = Vector2.zero;
            vRect.anchorMax = Vector2.one;
            vRect.offsetMin = new Vector2(120f, 0f);
            vRect.offsetMax = new Vector2(-10f, 0f);
            return val;
        }

        private sealed class BestiaryViewportInput : MonoBehaviour, IBeginDragHandler, IDragHandler, IEndDragHandler, IScrollHandler
        {
            private Action _onDragStart;
            private Action<Vector2> _onDrag;
            private Action _onDragEnd;
            private Action<float> _onScroll;

            public void Initialize(Action onDragStart, Action<Vector2> onDrag, Action onDragEnd, Action<float> onScroll)
            {
                _onDragStart = onDragStart;
                _onDrag = onDrag;
                _onDragEnd = onDragEnd;
                _onScroll = onScroll;
            }

            public void OnBeginDrag(PointerEventData eventData)
            {
                if (eventData.button == PointerEventData.InputButton.Left && _onDragStart != null)
                {
                    _onDragStart.Invoke();
                }
            }

            public void OnDrag(PointerEventData eventData)
            {
                if (eventData.button == PointerEventData.InputButton.Left && _onDrag != null)
                {
                    _onDrag.Invoke(eventData.delta);
                }
            }

            public void OnEndDrag(PointerEventData eventData)
            {
                if (_onDragEnd != null)
                {
                    _onDragEnd.Invoke();
                }
            }

            public void OnScroll(PointerEventData eventData)
            {
                if (_onScroll != null)
                {
                    _onScroll.Invoke(eventData.scrollDelta.y);
                }
            }
        }
    }
}
