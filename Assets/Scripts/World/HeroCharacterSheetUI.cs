using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using HommClone.Creatures;
using HommClone.Heroes;
using HommClone.UI;

namespace HommClone.World
{
    /// <summary>
    /// HoMM V Dark-Iron & Weathered-Parchment Hero Character Sheet Modal.
    /// Displays Hero Portrait / Faction Crest, Primary Stats with procedural icons, XP & Movement bars,
    /// Artifacts / Skills / Skill Tree header actions, and 7 framed Army Slots.
    /// Opens when Right-Clicking the Hero avatar or clicking the Hero HUD portrait.
    /// </summary>
    public class HeroCharacterSheetUI : MonoBehaviour
    {
        public static HeroCharacterSheetUI Instance { get; private set; }

        private GameObject _sheetCanvasObj;
        private GameObject _panelObj;

        private Image _headerFactionCrest;
        private TextMeshProUGUI _heroNameText;
        private Image _heroPortraitImage;
        private TextMeshProUGUI _levelXpText;
        private Image _xpBarFill;
        private TextMeshProUGUI _atkValText;
        private TextMeshProUGUI _defValText;
        private TextMeshProUGUI _spValText;
        private TextMeshProUGUI _knwValText;
        private TextMeshProUGUI _moraleValText;
        private TextMeshProUGUI _luckValText;
        private TextMeshProUGUI _statsText;
        private TextMeshProUGUI _mpText;
        private Image _mpBarFill;
        private GameObject _skillTreeBtnObj;
        private GameObject _adventureSkillTreeBtnObj;
        private GameObject _equipmentBtnObj;

        private List<Image> _armySlotIcons = new List<Image>();
        private List<TextMeshProUGUI> _armySlotCountTexts = new List<TextMeshProUGUI>();
        private List<Image> _armySlotFrames = new List<Image>();
        private List<Image> _armySlotUpgradeBadges = new List<Image>();
        private List<Outline> _armySlotOutlines = new List<Outline>();
        private List<TextMeshProUGUI> _armySlotNameTexts = new List<TextMeshProUGUI>();

        private HeroData _cachedHeroData;

        public bool IsOpen => _sheetCanvasObj != null && _sheetCanvasObj.activeSelf;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            CreateUIWindow();
            HideWindow();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!IsOpen || Keyboard.current == null) return;
            if (Keyboard.current.escapeKey.wasPressedThisFrame && !MedievalUITheme.WasEscapeConsumedThisFrame)
            {
                // Yield Escape if a child modal (AdventureSkillTreeUI / HeroSkillsAbilitiesUI / HeroEquipmentUI) is currently open on top
                if ((AdventureSkillTreeUI.Instance != null && AdventureSkillTreeUI.Instance.IsOpen) ||
                    (HeroSkillsAbilitiesUI.Instance != null && HeroSkillsAbilitiesUI.Instance.IsOpen) ||
                    (HeroEquipmentUI.Instance != null && HeroEquipmentUI.Instance.IsOpen))
                {
                    return;
                }

                MedievalUITheme.ConsumeEscapeThisFrame();
                HideWindow();
            }
        }

        public static HeroCharacterSheetUI GetOrCreateInstance()
        {
            if (Instance == null)
            {
                var existing = FindFirstObjectByType<HeroCharacterSheetUI>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject obj = new GameObject("HeroCharacterSheetUI_Manager");
                    Instance = obj.AddComponent<HeroCharacterSheetUI>();
                }
            }
            return Instance;
        }

        public void ShowWindow(HeroData data)
        {
            if (_sheetCanvasObj == null) CreateUIWindow();
            if (_sheetCanvasObj != null)
            {
                _sheetCanvasObj.SetActive(true);
                RefreshData(data);
                Debug.Log($"[HeroCharacterSheetUI] Character Sheet Window Opened for {data?.heroName ?? "Hero"}!");
            }
        }

        public void HideWindow()
        {
            if (_sheetCanvasObj != null)
            {
                _sheetCanvasObj.SetActive(false);
            }
        }

        public void ToggleWindow(HeroData data)
        {
            if (_sheetCanvasObj != null && _sheetCanvasObj.activeSelf)
            {
                HideWindow();
            }
            else
            {
                ShowWindow(data);
            }
        }

        private void RefreshData(HeroData data)
        {
            if (data == null) return;
            _cachedHeroData = data;

            if (_headerFactionCrest != null)
            {
                _headerFactionCrest.sprite = MedievalUITheme.GetFactionIcon(data.faction);
            }

            string factionCol = data.faction switch
            {
                Faction.Necropolis => MedievalUITheme.HexEmerald,
                Faction.Academy    => MedievalUITheme.HexAzure,
                _                  => MedievalUITheme.HexGold
            };
            string safeHeroName = MedievalUITheme.SanitizeAscii(data.heroName);
            if (_heroNameText != null)
            {
                _heroNameText.text = $"<b>{safeHeroName}</b>  <size=72%><color={factionCol}>[{data.faction}]</color></size>";
            }

            // Portrait: real hero portrait if assigned, else default HeroSerge portrait (fallback: Faction Crest)
            if (_heroPortraitImage != null)
            {
                _heroPortraitImage.gameObject.SetActive(true);
                _heroPortraitImage.sprite = MedievalUITheme.GetHeroPortraitOrDefault(data.heroPortrait, data.faction);
                _heroPortraitImage.color = Color.white;
            }

            // Level & XP Progress Bar
            if (_levelXpText != null)
            {
                _levelXpText.text = $"<color={MedievalUITheme.HexGold}><b>LEVEL {data.level}</b></color>   <color={MedievalUITheme.HexMuted}>XP:</color> <b>{data.currentXP:N0} / {data.xpToNextLevel:N0}</b>";
            }
            if (_xpBarFill != null)
            {
                float xpFrac = data.xpToNextLevel > 0 ? Mathf.Clamp01((float)data.currentXP / data.xpToNextLevel) : 0f;
                _xpBarFill.fillAmount = xpFrac;
            }

            // Primary Stats Grid (procedural icons + clean numeric values)
            int totalAtk = data.GetTotalAttack();
            int totalDef = data.GetTotalDefense();
            int totalSp  = data.GetTotalSpellPower();
            int totalKnw = data.GetTotalKnowledge();
            int morale   = data.GetTotalMorale();
            int luck     = data.GetTotalLuck();

            if (_atkValText != null) _atkValText.text = FormatStatPair("Attack", totalAtk, data.attack);
            if (_defValText != null) _defValText.text = FormatStatPair("Defense", totalDef, data.defense);
            if (_spValText  != null) _spValText.text  = FormatStatPair("Spell Power", totalSp, data.spellPower);
            if (_knwValText != null) _knwValText.text = FormatStatPair("Knowledge", totalKnw, data.knowledge);

            string moraleCol = morale > 0 ? MedievalUITheme.HexEmerald : (morale < 0 ? MedievalUITheme.HexCrimson : MedievalUITheme.HexIvory);
            string luckCol   = luck   > 0 ? MedievalUITheme.HexGold    : (luck   < 0 ? MedievalUITheme.HexCrimson : MedievalUITheme.HexIvory);
            if (_moraleValText != null) _moraleValText.text = $"<color={MedievalUITheme.HexMuted}>Morale</color>\n<color={moraleCol}><b>{(morale >= 0 ? "+" : "")}{morale}</b></color>";
            if (_luckValText   != null) _luckValText.text   = $"<color={MedievalUITheme.HexMuted}>Luck</color>\n<color={luckCol}><b>{(luck >= 0 ? "+" : "")}{luck}</b></color>";

            // Secondary Skills Summary (excluding deprecated Logistics)
            if (_statsText != null)
            {
                List<string> skillList = new List<string>();
                if (data.secondarySkills != null)
                {
                    foreach (var s in data.secondarySkills)
                    {
                        if (s != null && SecondarySkillSlot.IsSelectableSkill(s.type))
                        {
                            skillList.Add(MedievalUITheme.SanitizeAscii(s.GetDisplayName()));
                        }
                    }
                }
                string secSkillsFormatted = skillList.Count > 0
                    ? string.Join(", ", skillList)
                    : $"<color={MedievalUITheme.HexMuted}>None learned yet</color>";
                _statsText.text = $"<color={MedievalUITheme.HexBronze}><b>Skills:</b></color> {secSkillsFormatted}";
            }

            if (_mpText != null)
            {
                _mpText.text = $"Movement: <b>{data.currentMovementPoints:F1} / {data.maxMovementPoints:F1} MP</b>";
            }

            if (_mpBarFill != null && data.maxMovementPoints > 0f)
            {
                _mpBarFill.fillAmount = Mathf.Clamp01(data.currentMovementPoints / data.maxMovementPoints);
            }

            if (data.army == null || data.army.Count == 0)
            {
                var gManager = GameDataManager.GetOrCreateInstance();
                if (gManager != null) gManager.InitializeStarterArmies();
            }

            // Enemy Hero Inspection (preserve Scouting, Stealth, and Vague Counts logic)
            var activeHeroData = GameDataManager.GetOrCreateInstance().GetActiveHero();
            bool isEnemyHero = (activeHeroData != null && data != null && (activeHeroData != data || activeHeroData.heroName != data.heroName));
            bool targetHasStealth = data != null && data.HasStealth();
            bool observerHasScouting = activeHeroData != null && activeHeroData.HasScouting();

            bool applyStealthDisguise = isEnemyHero && targetHasStealth && !observerHasScouting;
            bool applyVagueCounts = isEnemyHero && !observerHasScouting && !applyStealthDisguise;

            Debug.Log($"[HeroSheet] Inspecting: '{data?.heroName}' | Active: '{activeHeroData?.heroName}' | isEnemy: {isEnemyHero} | targetHasStealth: {targetHasStealth} | observerHasScouting: {observerHasScouting} | applyStealth: {applyStealthDisguise} | applyVague: {applyVagueCounts}");

            if (_skillTreeBtnObj != null) _skillTreeBtnObj.SetActive(!isEnemyHero);
            if (_adventureSkillTreeBtnObj != null) _adventureSkillTreeBtnObj.SetActive(!isEnemyHero);
            if (_equipmentBtnObj != null) _equipmentBtnObj.SetActive(!isEnemyHero);

            if (isEnemyHero && _heroNameText != null)
            {
                _heroNameText.text = $"<color={MedievalUITheme.HexCrimson}><b>[ENEMY] {safeHeroName}</b></color>  <size=72%><color={factionCol}>[{data.faction}]</color></size>";
            }

            CreatureData disguiseCreature = null;
            int disguiseCount = 1;

            if (applyStealthDisguise && data.army != null && data.army.Count > 0)
            {
                int minCount = int.MaxValue;
                float maxVal = -1f;

                foreach (var slot in data.army)
                {
                    if (slot != null && slot.creatureData != null && slot.count > 0)
                    {
                        if (slot.count < minCount) minCount = slot.count;
                        float val = slot.creatureData.AIValue > 0 ? slot.creatureData.AIValue : ((int)slot.creatureData.Tier + 1) * 100f;
                        if (val > maxVal)
                        {
                            maxVal = val;
                            disguiseCreature = slot.creatureData;
                        }
                    }
                }
                if (minCount != int.MaxValue) disguiseCount = minCount;
            }

            // Populate 7 Framed Army Slots
            for (int i = 0; i < 7; i++)
            {
                if (i >= _armySlotIcons.Count) break;

                bool occupied = data.army != null && i < data.army.Count &&
                                data.army[i] != null && data.army[i].creatureData != null && data.army[i].count > 0;

                if (i < _armySlotFrames.Count && _armySlotFrames[i] != null)
                {
                    if (occupied) MedievalUITheme.ApplyIronPanel(_armySlotFrames[i]);
                    else MedievalUITheme.ApplyInnerWell(_armySlotFrames[i]);
                }

                if (occupied)
                {
                    var slot = data.army[i];
                    _armySlotIcons[i].gameObject.SetActive(true);

                    CreatureData renderData = (applyStealthDisguise && disguiseCreature != null) ? disguiseCreature : slot.creatureData;
                    int upgRank = MedievalUITheme.GetUpgradeRank(renderData);

                    if (i < _armySlotFrames.Count && _armySlotFrames[i] != null)
                    {
                        _armySlotFrames[i].color = upgRank == 2
                            ? new Color(0.90f, 1.02f, 1.12f, 1f)
                            : (upgRank == 1 ? new Color(1.08f, 1.02f, 0.88f, 1f) : Color.white);
                    }

                    if (i < _armySlotOutlines.Count && _armySlotOutlines[i] != null)
                    {
                        _armySlotOutlines[i].enabled = upgRank > 0;
                        _armySlotOutlines[i].effectColor = upgRank == 2
                            ? new Color(0.56f, 0.86f, 1.00f, 0.96f)
                            : MedievalUITheme.GoldHighlight;
                    }

                    if (i < _armySlotUpgradeBadges.Count && _armySlotUpgradeBadges[i] != null)
                    {
                        _armySlotUpgradeBadges[i].gameObject.SetActive(upgRank > 0);
                        if (upgRank > 0)
                        {
                            _armySlotUpgradeBadges[i].sprite = upgRank == 2
                                ? MedievalUITheme.IconUpgradeBadgeB
                                : MedievalUITheme.IconUpgradeBadgeA;
                        }
                    }

                    string countText;
                    if (applyStealthDisguise) countText = $"<b>{disguiseCount}</b>";
                    else if (applyVagueCounts) countText = $"<b>{MonsterInspectionUI.GetVagueDescriptor(slot.count)}</b>";
                    else countText = $"<b>{slot.count}</b>";

                    Sprite realPort = MedievalUITheme.LoadRealCreaturePortrait(renderData);
                    _armySlotIcons[i].sprite = realPort != null
                        ? realPort
                        : MedievalUITheme.GetCreaturePlaceholderIcon(renderData.FactionType, renderData.Tier, upgRank > 0);
                    _armySlotIcons[i].color = Color.white;

                    if (i < _armySlotNameTexts.Count && _armySlotNameTexts[i] != null)
                    {
                        _armySlotNameTexts[i].gameObject.SetActive(true);
                        string cleanName = MedievalUITheme.SanitizeAscii(renderData.CreatureName);
                        string nameHex = upgRank == 2
                            ? MedievalUITheme.HexAzure
                            : (upgRank == 1 ? MedievalUITheme.HexGold : MedievalUITheme.HexIvory);
                        _armySlotNameTexts[i].text = $"<color={nameHex}><b>{cleanName}</b></color>";
                    }

                    if (_armySlotCountTexts[i] != null)
                    {
                        _armySlotCountTexts[i].text = countText;
                    }
                }
                else
                {
                    _armySlotIcons[i].gameObject.SetActive(false);
                    if (i < _armySlotFrames.Count && _armySlotFrames[i] != null) _armySlotFrames[i].color = Color.white;
                    if (i < _armySlotOutlines.Count && _armySlotOutlines[i] != null) _armySlotOutlines[i].enabled = false;
                    if (i < _armySlotUpgradeBadges.Count && _armySlotUpgradeBadges[i] != null) _armySlotUpgradeBadges[i].gameObject.SetActive(false);
                    if (i < _armySlotNameTexts.Count && _armySlotNameTexts[i] != null) _armySlotNameTexts[i].gameObject.SetActive(false);
                    if (_armySlotCountTexts[i] != null) _armySlotCountTexts[i].text = "<color=#5A5044>-</color>";
                }
            }
        }

        private static string FormatStatPair(string label, int total, int baseVal)
        {
            string valStr = total != baseVal
                ? $"<color={MedievalUITheme.HexGold}><b>{total}</b></color> <size=11><color={MedievalUITheme.HexMuted}>({baseVal})</color></size>"
                : $"<color={MedievalUITheme.HexIvory}><b>{baseVal}</b></color>";
            return $"<color={MedievalUITheme.HexMuted}>{label}</color>\n{valStr}";
        }

        private void CreateUIWindow()
        {
            if (_sheetCanvasObj != null) return;

            _sheetCanvasObj = new GameObject("HeroCharacterSheet_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _sheetCanvasObj.transform.SetParent(transform, false);

            Canvas canvas = _sheetCanvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 99;
            MedievalUITheme.ConfigureCanvasScaler(_sheetCanvasObj.GetComponent<CanvasScaler>());

            // Dark Backdrop Overlay (click outside to close)
            GameObject overlay = new GameObject("DarkOverlay", typeof(RectTransform), typeof(Image), typeof(Button));
            overlay.transform.SetParent(_sheetCanvasObj.transform, false);
            StretchFull(overlay.GetComponent<RectTransform>());
            overlay.GetComponent<Image>().color = new Color(0.03f, 0.02f, 0.02f, 0.72f);
            overlay.GetComponent<Button>().onClick.AddListener(HideWindow);

            // Centered HoMM V Dark-Iron & Bronze Main Sheet Panel (860x600)
            _panelObj = new GameObject("CharacterSheetPanel", typeof(RectTransform), typeof(Image), typeof(Shadow));
            _panelObj.transform.SetParent(_sheetCanvasObj.transform, false);
            RectTransform pRect = _panelObj.GetComponent<RectTransform>();
            pRect.anchorMin = new Vector2(0.5f, 0.5f);
            pRect.anchorMax = new Vector2(0.5f, 0.5f);
            pRect.pivot = new Vector2(0.5f, 0.5f);
            pRect.anchoredPosition = Vector2.zero;
            pRect.sizeDelta = new Vector2(860f, 600f);

            MedievalUITheme.ApplyIronPanel(_panelObj.GetComponent<Image>());
            Shadow sh = _panelObj.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.84f);
            sh.effectDistance = new Vector2(8f, -10f);

            // 1. TOP HEADER BAR (Hero Crest + Name | Artifacts | Skills | Skill Tree | Wax-Seal X)
            GameObject headerBar = new GameObject("HeaderBar", typeof(RectTransform), typeof(Image));
            headerBar.transform.SetParent(_panelObj.transform, false);
            RectTransform hbRect = headerBar.GetComponent<RectTransform>();
            hbRect.anchorMin = new Vector2(0f, 1f);
            hbRect.anchorMax = new Vector2(1f, 1f);
            hbRect.pivot = new Vector2(0.5f, 1f);
            hbRect.anchoredPosition = new Vector2(0f, -14f);
            hbRect.sizeDelta = new Vector2(-28f, 54f);
            MedievalUITheme.ApplyInnerWell(headerBar.GetComponent<Image>());

            GameObject crestObj = new GameObject("FactionCrest", typeof(RectTransform), typeof(Image));
            crestObj.transform.SetParent(headerBar.transform, false);
            RectTransform cRt = crestObj.GetComponent<RectTransform>();
            cRt.anchorMin = new Vector2(0f, 0.5f);
            cRt.anchorMax = new Vector2(0f, 0.5f);
            cRt.pivot = new Vector2(0f, 0.5f);
            cRt.anchoredPosition = new Vector2(12f, 0f);
            cRt.sizeDelta = new Vector2(34f, 34f);
            _headerFactionCrest = crestObj.GetComponent<Image>();
            _headerFactionCrest.preserveAspect = true;
            _headerFactionCrest.raycastTarget = false;

            GameObject titleObj = new GameObject("HeroTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(headerBar.transform, false);
            RectTransform titleRect = titleObj.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0f, 0f);
            titleRect.anchorMax = new Vector2(0.46f, 1f);
            titleRect.offsetMin = new Vector2(54f, 0f);
            titleRect.offsetMax = Vector2.zero;
            _heroNameText = titleObj.GetComponent<TextMeshProUGUI>();
            _heroNameText.fontSize = 20f;
            _heroNameText.fontStyle = FontStyles.Bold;
            _heroNameText.color = MedievalUITheme.GoldHighlight;
            _heroNameText.alignment = TextAlignmentOptions.MidlineLeft;
            _heroNameText.text = "<b>Hero Character Sheet</b>";
            _heroNameText.raycastTarget = false;

            // Header Buttons Row (Right-aligned)
            _equipmentBtnObj = CreateHeaderActionButton(
                headerBar.transform,
                "EquipmentBtn",
                "Artifacts",
                MedievalUITheme.IconArtifacts,
                new Vector2(-328f, 0f),
                new Vector2(114f, 36f),
                () =>
                {
                    if (_cachedHeroData != null)
                    {
                        HideWindow();
                        HeroEquipmentUI.GetOrCreateInstance().Show(_cachedHeroData, returnToHeroSheet: true);
                    }
                }
            );

            _skillTreeBtnObj = CreateHeaderActionButton(
                headerBar.transform,
                "SkillsBtn",
                "Skills",
                MedievalUITheme.IconSkills,
                new Vector2(-206f, 0f),
                new Vector2(102f, 36f),
                () =>
                {
                    if (_cachedHeroData != null)
                    {
                        HideWindow();
                        HeroSkillsAbilitiesUI.GetOrCreateInstance().Show(_cachedHeroData, returnToHeroSheet: true);
                    }
                }
            );

            _adventureSkillTreeBtnObj = CreateHeaderActionButton(
                headerBar.transform,
                "AdventureSkillTreeBtn",
                "Skill Tree",
                MedievalUITheme.IconSkillTree,
                new Vector2(-60f, 0f),
                new Vector2(138f, 36f),
                () =>
                {
                    if (_cachedHeroData != null)
                    {
                        HideWindow();
                        AdventureSkillTreeUI.GetOrCreateInstance().Show(_cachedHeroData, returnToHeroSheet: true);
                    }
                },
                primary: true
            );

            // Crimson Wax-Seal Close Button [X]
            GameObject closeBtnObj = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeBtnObj.transform.SetParent(headerBar.transform, false);
            RectTransform closeRect = closeBtnObj.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1f, 0.5f);
            closeRect.anchorMax = new Vector2(1f, 0.5f);
            closeRect.pivot = new Vector2(1f, 0.5f);
            closeRect.anchoredPosition = new Vector2(-12f, 0f);
            closeRect.sizeDelta = new Vector2(36f, 36f);

            Button closeBtn = closeBtnObj.GetComponent<Button>();
            MedievalUITheme.ApplyCloseButton(closeBtn);
            closeBtn.onClick.AddListener(HideWindow);

            // 2. MIDDLE SECTION: Left Portrait Frame (210x246) + Right Primary Stats & XP Panel
            GameObject portraitFrameObj = new GameObject("PortraitFrame", typeof(RectTransform), typeof(Image));
            portraitFrameObj.transform.SetParent(_panelObj.transform, false);
            RectTransform frameRect = portraitFrameObj.GetComponent<RectTransform>();
            frameRect.anchorMin = new Vector2(0f, 1f);
            frameRect.anchorMax = new Vector2(0f, 1f);
            frameRect.pivot = new Vector2(0f, 1f);
            frameRect.anchoredPosition = new Vector2(18f, -80f);
            frameRect.sizeDelta = new Vector2(210f, 256f);
            MedievalUITheme.ApplyParchmentPanel(portraitFrameObj.GetComponent<Image>(), rolledScroll: false);

            GameObject portInnerWell = new GameObject("PortraitWell", typeof(RectTransform), typeof(Image));
            portInnerWell.transform.SetParent(portraitFrameObj.transform, false);
            RectTransform piwRect = portInnerWell.GetComponent<RectTransform>();
            piwRect.anchorMin = Vector2.zero;
            piwRect.anchorMax = Vector2.one;
            piwRect.offsetMin = new Vector2(10f, 10f);
            piwRect.offsetMax = new Vector2(-10f, -10f);
            MedievalUITheme.ApplyInnerWell(portInnerWell.GetComponent<Image>());

            GameObject portraitObj = new GameObject("HeroPortraitImage", typeof(RectTransform), typeof(Image));
            portraitObj.transform.SetParent(portInnerWell.transform, false);
            _heroPortraitImage = portraitObj.GetComponent<Image>();
            _heroPortraitImage.preserveAspect = true;
            _heroPortraitImage.raycastTarget = false;
            RectTransform portRect = portraitObj.GetComponent<RectTransform>();
            portRect.anchorMin = Vector2.zero;
            portRect.anchorMax = Vector2.one;
            portRect.offsetMin = new Vector2(6f, 6f);
            portRect.offsetMax = new Vector2(-6f, -6f);

            // Right Stats & XP Panel (596x256)
            GameObject statsCardObj = new GameObject("StatsCard", typeof(RectTransform), typeof(Image));
            statsCardObj.transform.SetParent(_panelObj.transform, false);
            RectTransform statsCardRect = statsCardObj.GetComponent<RectTransform>();
            statsCardRect.anchorMin = new Vector2(0f, 1f);
            statsCardRect.anchorMax = new Vector2(1f, 1f);
            statsCardRect.pivot = new Vector2(0.5f, 1f);
            statsCardRect.offsetMin = new Vector2(242f, -336f);
            statsCardRect.offsetMax = new Vector2(-18f, -80f);
            MedievalUITheme.ApplyInnerWell(statsCardObj.GetComponent<Image>());

            // Level & XP Progress Strip inside Stats Card
            GameObject lvlRow = new GameObject("LevelXpRow", typeof(RectTransform));
            lvlRow.transform.SetParent(statsCardObj.transform, false);
            RectTransform lrRect = lvlRow.GetComponent<RectTransform>();
            lrRect.anchorMin = new Vector2(0f, 1f);
            lrRect.anchorMax = new Vector2(1f, 1f);
            lrRect.pivot = new Vector2(0.5f, 1f);
            lrRect.anchoredPosition = new Vector2(0f, -10f);
            lrRect.sizeDelta = new Vector2(-24f, 40f);

            GameObject lvlTxtObj = new GameObject("LevelXpText", typeof(RectTransform), typeof(TextMeshProUGUI));
            lvlTxtObj.transform.SetParent(lvlRow.transform, false);
            RectTransform ltRect = lvlTxtObj.GetComponent<RectTransform>();
            ltRect.anchorMin = new Vector2(0f, 0.45f);
            ltRect.anchorMax = new Vector2(1f, 1f);
            ltRect.offsetMin = Vector2.zero;
            ltRect.offsetMax = Vector2.zero;
            _levelXpText = lvlTxtObj.GetComponent<TextMeshProUGUI>();
            _levelXpText.fontSize = 14.5f;
            _levelXpText.color = MedievalUITheme.IvoryLight;
            _levelXpText.alignment = TextAlignmentOptions.MidlineLeft;
            _levelXpText.raycastTarget = false;

            GameObject xpBarBg = new GameObject("XPBarBg", typeof(RectTransform), typeof(Image));
            xpBarBg.transform.SetParent(lvlRow.transform, false);
            RectTransform xbRect = xpBarBg.GetComponent<RectTransform>();
            xbRect.anchorMin = new Vector2(0f, 0f);
            xbRect.anchorMax = new Vector2(1f, 0.36f);
            xbRect.offsetMin = Vector2.zero;
            xbRect.offsetMax = Vector2.zero;
            xpBarBg.GetComponent<Image>().color = new Color(0.06f, 0.05f, 0.04f, 1f);

            GameObject xpFillObj = new GameObject("XPBarFill", typeof(RectTransform), typeof(Image));
            xpFillObj.transform.SetParent(xpBarBg.transform, false);
            RectTransform xfRect = xpFillObj.GetComponent<RectTransform>();
            xfRect.anchorMin = Vector2.zero;
            xfRect.anchorMax = Vector2.one;
            xfRect.offsetMin = new Vector2(2f, 2f);
            xfRect.offsetMax = new Vector2(-2f, -2f);
            _xpBarFill = xpFillObj.GetComponent<Image>();
            _xpBarFill.color = MedievalUITheme.BronzeBright;
            _xpBarFill.type = Image.Type.Filled;
            _xpBarFill.fillMethod = Image.FillMethod.Horizontal;

            // 2x3 Primary Stats Grid (procedural icons for Attack, Defense, Spell Power, Knowledge, Morale, Luck)
            GameObject statGrid = new GameObject("PrimaryStatsGrid", typeof(RectTransform), typeof(GridLayoutGroup));
            statGrid.transform.SetParent(statsCardObj.transform, false);
            RectTransform sgRect = statGrid.GetComponent<RectTransform>();
            sgRect.anchorMin = new Vector2(0f, 0f);
            sgRect.anchorMax = new Vector2(1f, 1f);
            sgRect.offsetMin = new Vector2(12f, 44f);
            sgRect.offsetMax = new Vector2(-12f, -58f);

            GridLayoutGroup glg = statGrid.GetComponent<GridLayoutGroup>();
            glg.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            glg.constraintCount = 3;
            glg.cellSize = new Vector2(182f, 68f);
            glg.spacing = new Vector2(10f, 10f);
            glg.childAlignment = TextAnchor.MiddleCenter;

            _atkValText    = CreateStatCell(statGrid.transform, "Stat_Atk",    MedievalUITheme.IconStatAttack);
            _defValText    = CreateStatCell(statGrid.transform, "Stat_Def",    MedievalUITheme.IconStatDefense);
            _spValText     = CreateStatCell(statGrid.transform, "Stat_SP",     MedievalUITheme.IconStatSpellPower);
            _knwValText    = CreateStatCell(statGrid.transform, "Stat_Knw",    MedievalUITheme.IconStatKnowledge);
            _moraleValText = CreateStatCell(statGrid.transform, "Stat_Morale", MedievalUITheme.IconStatMorale);
            _luckValText   = CreateStatCell(statGrid.transform, "Stat_Luck",   MedievalUITheme.IconStatLuck);

            // Secondary Skills Footer Line inside Stats Card
            GameObject statsObj = new GameObject("SecondarySkillsSummary", typeof(RectTransform), typeof(TextMeshProUGUI));
            statsObj.transform.SetParent(statsCardObj.transform, false);
            RectTransform stRect = statsObj.GetComponent<RectTransform>();
            stRect.anchorMin = new Vector2(0f, 0f);
            stRect.anchorMax = new Vector2(1f, 0f);
            stRect.pivot = new Vector2(0.5f, 0f);
            stRect.anchoredPosition = new Vector2(0f, 8f);
            stRect.sizeDelta = new Vector2(-24f, 32f);
            _statsText = statsObj.GetComponent<TextMeshProUGUI>();
            _statsText.fontSize = 12.5f;
            _statsText.color = MedievalUITheme.IvoryLight;
            _statsText.alignment = TextAlignmentOptions.MidlineLeft;
            _statsText.textWrappingMode = TextWrappingModes.NoWrap;
            _statsText.overflowMode = TextOverflowModes.Ellipsis;
            _statsText.raycastTarget = false;

            // 3. BRONZE-FRAMED MOVEMENT POINTS BAR (Middle Strip)
            GameObject mpBgObj = new GameObject("MP_Bar_BG", typeof(RectTransform), typeof(Image));
            mpBgObj.transform.SetParent(_panelObj.transform, false);
            RectTransform mpBgRect = mpBgObj.GetComponent<RectTransform>();
            mpBgRect.anchorMin = new Vector2(0f, 1f);
            mpBgRect.anchorMax = new Vector2(1f, 1f);
            mpBgRect.pivot = new Vector2(0.5f, 1f);
            mpBgRect.anchoredPosition = new Vector2(0f, -350f);
            mpBgRect.sizeDelta = new Vector2(-36f, 36f);
            MedievalUITheme.ApplyInnerWell(mpBgObj.GetComponent<Image>());

            GameObject mpFillObj = new GameObject("MP_Bar_Fill", typeof(RectTransform), typeof(Image));
            mpFillObj.transform.SetParent(mpBgObj.transform, false);
            RectTransform mpFillRect = mpFillObj.GetComponent<RectTransform>();
            mpFillRect.anchorMin = Vector2.zero;
            mpFillRect.anchorMax = Vector2.one;
            mpFillRect.offsetMin = new Vector2(4f, 4f);
            mpFillRect.offsetMax = new Vector2(-4f, -4f);
            _mpBarFill = mpFillObj.GetComponent<Image>();
            _mpBarFill.color = new Color(0.24f, 0.50f, 0.25f, 0.95f); // Warm medieval forest-emerald fill
            _mpBarFill.type = Image.Type.Filled;
            _mpBarFill.fillMethod = Image.FillMethod.Horizontal;

            GameObject mpIconObj = new GameObject("MPIcon", typeof(RectTransform), typeof(Image));
            mpIconObj.transform.SetParent(mpBgObj.transform, false);
            RectTransform mpiRect = mpIconObj.GetComponent<RectTransform>();
            mpiRect.anchorMin = new Vector2(0f, 0.5f);
            mpiRect.anchorMax = new Vector2(0f, 0.5f);
            mpiRect.pivot = new Vector2(0f, 0.5f);
            mpiRect.anchoredPosition = new Vector2(10f, 0f);
            mpiRect.sizeDelta = new Vector2(24f, 24f);
            Image mpiImg = mpIconObj.GetComponent<Image>();
            mpiImg.sprite = MedievalUITheme.IconMovement;
            mpiImg.preserveAspect = true;
            mpiImg.raycastTarget = false;

            GameObject mpTxtObj = new GameObject("MPText", typeof(RectTransform), typeof(TextMeshProUGUI));
            mpTxtObj.transform.SetParent(mpBgObj.transform, false);
            StretchFull(mpTxtObj.GetComponent<RectTransform>());
            _mpText = mpTxtObj.GetComponent<TextMeshProUGUI>();
            _mpText.fontSize = 13.5f;
            _mpText.fontStyle = FontStyles.Bold;
            _mpText.color = MedievalUITheme.IvoryLight;
            _mpText.alignment = TextAlignmentOptions.Center;
            _mpText.raycastTarget = false;

            // 4. HERO ARMY STACKS HEADER + 7 FRAMED SLOTS (Matching Town Screen Style)
            GameObject armyHeader = new GameObject("ArmyHeader", typeof(RectTransform), typeof(TextMeshProUGUI));
            armyHeader.transform.SetParent(_panelObj.transform, false);
            RectTransform ahRect = armyHeader.GetComponent<RectTransform>();
            ahRect.anchorMin = new Vector2(0f, 0f);
            ahRect.anchorMax = new Vector2(1f, 0f);
            ahRect.pivot = new Vector2(0.5f, 0f);
            ahRect.anchoredPosition = new Vector2(0f, 166f);
            ahRect.sizeDelta = new Vector2(-36f, 24f);
            var ahTxt = armyHeader.GetComponent<TextMeshProUGUI>();
            ahTxt.text = $"<color={MedievalUITheme.HexBronze}><b>HERO ARMY STACKS</b></color>";
            ahTxt.fontSize = 13f;
            ahTxt.alignment = TextAlignmentOptions.Center;
            ahTxt.raycastTarget = false;

            GameObject gridContainer = new GameObject("ArmyGrid", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            gridContainer.transform.SetParent(_panelObj.transform, false);
            RectTransform gridRect = gridContainer.GetComponent<RectTransform>();
            gridRect.anchorMin = new Vector2(0f, 0f);
            gridRect.anchorMax = new Vector2(1f, 0f);
            gridRect.pivot = new Vector2(0.5f, 0f);
            gridRect.anchoredPosition = new Vector2(0f, 18f);
            gridRect.sizeDelta = new Vector2(-36f, 142f);

            var armyHlg = gridContainer.GetComponent<HorizontalLayoutGroup>();
            armyHlg.spacing = 8f;
            armyHlg.childControlWidth = true;
            armyHlg.childControlHeight = true;
            armyHlg.childForceExpandWidth = true;
            armyHlg.childForceExpandHeight = true;

            _armySlotIcons.Clear();
            _armySlotCountTexts.Clear();
            _armySlotFrames.Clear();
            _armySlotUpgradeBadges.Clear();
            _armySlotOutlines.Clear();
            _armySlotNameTexts.Clear();

            for (int i = 0; i < 7; i++)
            {
                GameObject slotObj = new GameObject($"ArmySlot_{i}", typeof(RectTransform), typeof(Image));
                slotObj.transform.SetParent(gridContainer.transform, false);
                Image slotBg = slotObj.GetComponent<Image>();
                MedievalUITheme.ApplyInnerWell(slotBg);
                _armySlotFrames.Add(slotBg);

                Outline upgOutline = slotObj.AddComponent<Outline>();
                upgOutline.effectDistance = new Vector2(2f, -2f);
                upgOutline.enabled = false;
                _armySlotOutlines.Add(upgOutline);

                GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
                iconObj.transform.SetParent(slotObj.transform, false);
                RectTransform iconRect = iconObj.GetComponent<RectTransform>();
                iconRect.anchorMin = new Vector2(0.08f, 0.36f);
                iconRect.anchorMax = new Vector2(0.92f, 0.92f);
                iconRect.offsetMin = Vector2.zero;
                iconRect.offsetMax = Vector2.zero;
                Image iconImg = iconObj.GetComponent<Image>();
                iconImg.preserveAspect = true;
                iconImg.raycastTarget = false;
                _armySlotIcons.Add(iconImg);

                GameObject badgeObj = new GameObject("UpgradeBadge", typeof(RectTransform), typeof(Image));
                badgeObj.transform.SetParent(slotObj.transform, false);
                RectTransform bRect = badgeObj.GetComponent<RectTransform>();
                bRect.anchorMin = new Vector2(1f, 1f);
                bRect.anchorMax = new Vector2(1f, 1f);
                bRect.pivot = new Vector2(1f, 1f);
                bRect.anchoredPosition = new Vector2(-5f, -5f);
                bRect.sizeDelta = new Vector2(22f, 22f);
                Image bImg = badgeObj.GetComponent<Image>();
                bImg.preserveAspect = true;
                bImg.raycastTarget = false;
                badgeObj.SetActive(false);
                _armySlotUpgradeBadges.Add(bImg);

                GameObject nameObj = new GameObject("UnitNameTag", typeof(RectTransform), typeof(TextMeshProUGUI));
                nameObj.transform.SetParent(slotObj.transform, false);
                RectTransform nRect = nameObj.GetComponent<RectTransform>();
                nRect.anchorMin = new Vector2(0f, 0.22f);
                nRect.anchorMax = new Vector2(1f, 0.36f);
                nRect.offsetMin = new Vector2(4f, 0f);
                nRect.offsetMax = new Vector2(-4f, 0f);
                var nTxt = nameObj.GetComponent<TextMeshProUGUI>();
                nTxt.fontSize = 10f;
                nTxt.alignment = TextAlignmentOptions.Center;
                nTxt.textWrappingMode = TextWrappingModes.NoWrap;
                nTxt.overflowMode = TextOverflowModes.Ellipsis;
                nTxt.raycastTarget = false;
                nameObj.SetActive(false);
                _armySlotNameTexts.Add(nTxt);

                GameObject countBgObj = new GameObject("CountBadge", typeof(RectTransform), typeof(Image));
                countBgObj.transform.SetParent(slotObj.transform, false);
                RectTransform countBgRect = countBgObj.GetComponent<RectTransform>();
                countBgRect.anchorMin = new Vector2(0f, 0f);
                countBgRect.anchorMax = new Vector2(1f, 0.22f);
                countBgRect.offsetMin = new Vector2(4f, 4f);
                countBgRect.offsetMax = new Vector2(-4f, 0f);
                countBgObj.GetComponent<Image>().color = new Color(0.07f, 0.06f, 0.05f, 0.94f);

                GameObject countObj = new GameObject("CountText", typeof(RectTransform), typeof(TextMeshProUGUI));
                countObj.transform.SetParent(countBgObj.transform, false);
                StretchFull(countObj.GetComponent<RectTransform>());
                var cTxt = countObj.GetComponent<TextMeshProUGUI>();
                cTxt.fontSize = 12f;
                cTxt.fontStyle = FontStyles.Bold;
                cTxt.color = MedievalUITheme.GoldHighlight;
                cTxt.alignment = TextAlignmentOptions.Center;
                cTxt.raycastTarget = false;
                _armySlotCountTexts.Add(cTxt);
            }
        }

        private static GameObject CreateHeaderActionButton(
            Transform parent,
            string objName,
            string label,
            Sprite iconSprite,
            Vector2 rightAnchoredPos,
            Vector2 size,
            System.Action onClick,
            bool primary = false)
        {
            GameObject btnObj = new GameObject(objName, typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);
            RectTransform rt = btnObj.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 0.5f);
            rt.anchorMax = new Vector2(1f, 0.5f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = rightAnchoredPos;
            rt.sizeDelta = size;

            GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(btnObj.transform, false);
            StretchFull(txtObj.GetComponent<RectTransform>());
            var txt = txtObj.GetComponent<TextMeshProUGUI>();
            txt.text = $"<b>{label}</b>";
            txt.fontSize = 13f;
            txt.alignment = TextAlignmentOptions.Center;
            txt.raycastTarget = false;

            Button btn = btnObj.GetComponent<Button>();
            MedievalUITheme.ApplyIronButton(btn, txt, primaryAccent: primary);
            MedievalUITheme.AttachButtonLeftIcon(btn, iconSprite, 18f, 10f);
            btn.onClick.AddListener(() => onClick?.Invoke());
            return btnObj;
        }

        private static TextMeshProUGUI CreateStatCell(Transform parent, string name, Sprite statIcon)
        {
            GameObject cell = new GameObject(name, typeof(RectTransform), typeof(Image));
            cell.transform.SetParent(parent, false);
            MedievalUITheme.ApplyIronPanel(cell.GetComponent<Image>());

            GameObject icObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            icObj.transform.SetParent(cell.transform, false);
            RectTransform icRect = icObj.GetComponent<RectTransform>();
            icRect.anchorMin = new Vector2(0f, 0.5f);
            icRect.anchorMax = new Vector2(0f, 0.5f);
            icRect.pivot = new Vector2(0f, 0.5f);
            icRect.anchoredPosition = new Vector2(10f, 0f);
            icRect.sizeDelta = new Vector2(40f, 40f);
            Image icImg = icObj.GetComponent<Image>();
            icImg.sprite = statIcon;
            icImg.preserveAspect = true;
            icImg.raycastTarget = false;

            GameObject txtObj = new GameObject("Value", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(cell.transform, false);
            RectTransform tRect = txtObj.GetComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            tRect.offsetMin = new Vector2(58f, 4f);
            tRect.offsetMax = new Vector2(-8f, -4f);

            var txt = txtObj.GetComponent<TextMeshProUGUI>();
            txt.fontSize = 13.5f;
            txt.color = MedievalUITheme.IvoryLight;
            txt.alignment = TextAlignmentOptions.MidlineLeft;
            txt.raycastTarget = false;
            return txt;
        }

        private static void StretchFull(RectTransform rect)
        {
            if (rect == null) return;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
        }
    }
}
