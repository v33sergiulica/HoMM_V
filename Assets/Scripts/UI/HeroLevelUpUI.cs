using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using HommClone.Heroes;
using HommClone.World;

namespace HommClone.UI
{
    /// <summary>
    /// Authentic HoMM V Style Level Up UI Modal.
    /// Displays Hero Portrait, Primary Stat +1 Banner, and a 2x2 Grid with:
    /// - Left Column: Primary Skills (Basic/Advanced/Expert upgrades)
    /// - Right Column: Sub-Abilities / Perks (DAG Skill Tree perks)
    /// Includes bottom-right OK button confirmation.
    /// </summary>
    public class HeroLevelUpUI : MonoBehaviour
    {
        public static HeroLevelUpUI Instance { get; private set; }

        private GameObject _canvasObj;
        private GameObject _panel;
        private Image _portraitImg;
        private TextMeshProUGUI _headerTitleText;
        private TextMeshProUGUI _primaryStatText;
        private Transform _skillsColumnContainer;
        private Transform _abilitiesColumnContainer;
        private Button _okButton;

        private HeroData _targetHero;
        private Action _onCloseCallback;
        private LevelUpChoice _selectedChoice;
        private List<GameObject> _choiceCardObjects = new List<GameObject>();

        public class LevelUpChoice
        {
            public bool isPrimarySkill;
            public SecondarySkillSlot skillSlot;
            public HeroPerk perk;

            public string Name => isPrimarySkill ? skillSlot.GetDisplayName() : perk.PerkName;
            public string Description => isPrimarySkill ? skillSlot.GetDescription() : perk.Description;
            public Sprite Icon => isPrimarySkill ? null : perk.Icon;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            BuildUI();
        }

        public static HeroLevelUpUI GetOrCreateInstance()
        {
            if (Instance == null)
            {
                var existing = FindFirstObjectByType<HeroLevelUpUI>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject obj = new GameObject("HeroLevelUpUI_Manager");
                    Instance = obj.AddComponent<HeroLevelUpUI>();
                }
            }
            return Instance;
        }

        public void ShowLevelUp(HeroData hero, string primaryStatGained, Action onClose = null)
        {
            ShowLevelUp(hero, new LevelUpInfo(hero.level, primaryStatGained), onClose);
        }

        public void ShowLevelUp(HeroData hero, LevelUpInfo levelUpInfo, Action onClose = null)
        {
            if (_panel == null) BuildUI();

            _targetHero = hero;
            _onCloseCallback = onClose;
            _selectedChoice = null;
            if (_okButton != null) _okButton.interactable = false;

            // 1. Header Information
            if (_portraitImg != null)
            {
                if (hero.heroPortrait != null)
                {
                    _portraitImg.sprite = hero.heroPortrait;
                    _portraitImg.color = Color.white;
                }
                else
                {
                    _portraitImg.sprite = null;
                    _portraitImg.color = new Color(0.8f, 0.65f, 0.3f, 1f);
                }
            }

            _headerTitleText.text = $"<i><b>{hero.heroName} is now a level {levelUpInfo.levelReached} Hero</b></i>\n<size=75%><color=#D4B886>Hero is eligible for skill improvement and gaining new abilities</color></size>";
            _primaryStatText.text = $"<b>{levelUpInfo.statGained}</b>";

            // 2. Generate Choices (Strictly 2 Primary Skills + 2 Perks for 2x2 Grid)
            List<LevelUpChoice> skillChoices = GeneratePrimarySkillChoices(hero, 2);
            List<LevelUpChoice> perkChoices = GeneratePerkChoices(hero, 2);

            PopulateChoiceGrid(skillChoices, perkChoices);
            _panel.SetActive(true);
        }

        private List<LevelUpChoice> GeneratePrimarySkillChoices(HeroData hero, int count)
        {
            List<LevelUpChoice> choices = new List<LevelUpChoice>();
            Array allSkillTypes = Enum.GetValues(typeof(SecondarySkillType));
            List<SecondarySkillType> availableTypes = new List<SecondarySkillType>();

            foreach (SecondarySkillType t in allSkillTypes)
            {
                var existing = hero.secondarySkills.Find(s => s != null && s.type == t);
                if (existing == null || existing.rank < SkillRank.Expert)
                {
                    availableTypes.Add(t);
                }
            }

            // Shuffle available types
            for (int i = 0; i < availableTypes.Count; i++)
            {
                int rnd = UnityEngine.Random.Range(i, availableTypes.Count);
                var temp = availableTypes[i];
                availableTypes[i] = availableTypes[rnd];
                availableTypes[rnd] = temp;
            }

            int limit = Mathf.Min(count, availableTypes.Count);
            for (int i = 0; i < limit; i++)
            {
                SecondarySkillType type = availableTypes[i];
                var existing = hero.secondarySkills.Find(s => s != null && s.type == type);
                SkillRank nextRank = existing == null ? SkillRank.Basic : (SkillRank)((int)existing.rank + 1);

                choices.Add(new LevelUpChoice
                {
                    isPrimarySkill = true,
                    skillSlot = new SecondarySkillSlot(type, nextRank)
                });
            }

            return choices;
        }

        private List<LevelUpChoice> GeneratePerkChoices(HeroData hero, int count)
        {
            List<LevelUpChoice> choices = new List<LevelUpChoice>();
            HeroPerkDatabase.EnsureInitialized();
            List<HeroPerk> allPerks = HeroPerkDatabase.GetAllPerks();

            List<HeroPerk> eligiblePerks = new List<HeroPerk>();
            foreach (var perk in allPerks)
            {
                if (HeroPerkDatabase.CanHeroUnlockPerk(hero, perk))
                {
                    eligiblePerks.Add(perk);
                }
            }

            // Shuffle eligible perks
            for (int i = 0; i < eligiblePerks.Count; i++)
            {
                int rnd = UnityEngine.Random.Range(i, eligiblePerks.Count);
                var temp = eligiblePerks[i];
                eligiblePerks[i] = eligiblePerks[rnd];
                eligiblePerks[rnd] = temp;
            }

            int limit = Mathf.Min(count, eligiblePerks.Count);
            for (int i = 0; i < limit; i++)
            {
                choices.Add(new LevelUpChoice
                {
                    isPrimarySkill = false,
                    perk = eligiblePerks[i]
                });
            }

            return choices;
        }

        private void PopulateChoiceGrid(List<LevelUpChoice> skillChoices, List<LevelUpChoice> perkChoices)
        {
            foreach (var card in _choiceCardObjects)
            {
                if (card != null) Destroy(card);
            }
            _choiceCardObjects.Clear();

            // Populate Left Column (Skills)
            for (int i = 0; i < skillChoices.Count; i++)
            {
                CreateCard(skillChoices[i], _skillsColumnContainer);
            }

            // Populate Right Column (Abilities)
            for (int i = 0; i < perkChoices.Count; i++)
            {
                CreateCard(perkChoices[i], _abilitiesColumnContainer);
            }
        }

        private void CreateCard(LevelUpChoice choice, Transform parentContainer)
        {
            GameObject cardObj = new GameObject($"Card_{choice.Name}");
            cardObj.transform.SetParent(parentContainer, false);
            _choiceCardObjects.Add(cardObj);

            LayoutElement layoutElem = cardObj.AddComponent<LayoutElement>();
            layoutElem.minHeight = 72f;
            layoutElem.preferredHeight = 85f;
            layoutElem.flexibleHeight = 1f;

            Image cardBg = cardObj.AddComponent<Image>();
            cardBg.color = new Color(0.12f, 0.10f, 0.08f, 0.95f);

            Outline border = cardObj.AddComponent<Outline>();
            border.effectColor = new Color(0.7f, 0.55f, 0.25f, 0.8f);
            border.effectDistance = new Vector2(2f, 2f);

            Button btn = cardObj.AddComponent<Button>();

            // Icon Frame (Left)
            GameObject iconFrameObj = new GameObject("IconFrame");
            iconFrameObj.transform.SetParent(cardObj.transform, false);
            RectTransform iconFrameRect = iconFrameObj.AddComponent<RectTransform>();
            iconFrameRect.anchorMin = new Vector2(0f, 0.5f);
            iconFrameRect.anchorMax = new Vector2(0f, 0.5f);
            iconFrameRect.pivot = new Vector2(0f, 0.5f);
            iconFrameRect.anchoredPosition = new Vector2(8f, 0f);
            iconFrameRect.sizeDelta = new Vector2(52f, 52f);

            Image iconFrameBg = iconFrameObj.AddComponent<Image>();
            iconFrameBg.color = new Color(0.06f, 0.05f, 0.04f, 1f);

            Outline iconBorder = iconFrameObj.AddComponent<Outline>();
            iconBorder.effectColor = new Color(0.85f, 0.70f, 0.3f);
            iconBorder.effectDistance = new Vector2(1f, 1f);

            GameObject iconImgObj = new GameObject("Icon");
            iconImgObj.transform.SetParent(iconFrameObj.transform, false);
            RectTransform iconImgRect = iconImgObj.AddComponent<RectTransform>();
            iconImgRect.anchorMin = Vector2.zero;
            iconImgRect.anchorMax = Vector2.one;
            iconImgRect.sizeDelta = Vector2.zero;

            Image iconImg = iconImgObj.AddComponent<Image>();
            if (choice.Icon != null)
            {
                iconImg.sprite = choice.Icon;
                iconImg.color = Color.white;
            }
            else
            {
                iconImg.color = choice.isPrimarySkill ? new Color(0.85f, 0.70f, 0.3f, 0.7f) : new Color(0.85f, 0.35f, 0.3f, 0.7f);

                GameObject initObj = new GameObject("Initials");
                initObj.transform.SetParent(iconImgObj.transform, false);
                TextMeshProUGUI initTxt = initObj.AddComponent<TextMeshProUGUI>();
                initTxt.alignment = TextAlignmentOptions.Center;
                initTxt.fontSize = 15;
                initTxt.color = Color.white;
                string initials = choice.Name.Length >= 2 ? choice.Name.Substring(0, 2).ToUpper() : "SK";
                initTxt.text = $"<b>{initials}</b>";

                RectTransform initRect = initObj.GetComponent<RectTransform>();
                initRect.anchorMin = Vector2.zero;
                initRect.anchorMax = Vector2.one;
                initRect.sizeDelta = Vector2.zero;
            }

            // Text Label (Right side)
            GameObject textObj = new GameObject("TextLabel");
            textObj.transform.SetParent(cardObj.transform, false);
            RectTransform textRect = textObj.AddComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(68f, 4f);
            textRect.offsetMax = new Vector2(-6f, -4f);

            TextMeshProUGUI txt = textObj.AddComponent<TextMeshProUGUI>();
            txt.fontSize = 11.5f;
            txt.alignment = TextAlignmentOptions.Left;
            txt.color = Color.white;
            txt.textWrappingMode = TextWrappingModes.Normal;

            string headerHex = choice.isPrimarySkill ? "#FFE082" : "#FFB74D";
            txt.text = $"<b><color={headerHex}>{choice.Name}</color></b>\n<size=80%><color=#DDDDDD>{choice.Description}</color></size>";

            // Click & Double-Click Handler
            btn.onClick.AddListener(() =>
            {
                float now = Time.unscaledTime;
                if (_lastClickedChoice == choice && (now - _lastClickTime) <= DOUBLE_CLICK_THRESHOLD)
                {
                    SelectChoice(choice, cardBg, border);
                    ConfirmSelection();
                }
                else
                {
                    _lastClickTime = now;
                    _lastClickedChoice = choice;
                    SelectChoice(choice, cardBg, border);
                }
            });
        }

        private float _lastClickTime = 0f;
        private LevelUpChoice _lastClickedChoice = null;
        private const float DOUBLE_CLICK_THRESHOLD = 0.35f;

        private void SelectChoice(LevelUpChoice choice, Image cardBg, Outline border)
        {
            _selectedChoice = choice;

            // Reset borders on all cards
            foreach (var card in _choiceCardObjects)
            {
                if (card != null)
                {
                    Image bg = card.GetComponent<Image>();
                    Outline outl = card.GetComponent<Outline>();
                    if (bg != null) bg.color = new Color(0.12f, 0.10f, 0.08f, 0.95f);
                    if (outl != null)
                    {
                        outl.effectColor = new Color(0.7f, 0.55f, 0.25f, 0.8f);
                        outl.effectDistance = new Vector2(2f, 2f);
                    }
                }
            }

            // Highlight selected card
            cardBg.color = new Color(0.24f, 0.19f, 0.12f, 1f);
            border.effectColor = new Color(1f, 0.85f, 0.2f, 1f);
            border.effectDistance = new Vector2(3f, 3f);

            if (_okButton != null) _okButton.interactable = true;
        }

        private void ConfirmSelection()
        {
            if (_selectedChoice == null || _targetHero == null) return;

            if (_selectedChoice.isPrimarySkill)
            {
                var skillSlot = _selectedChoice.skillSlot;
                var existing = _targetHero.secondarySkills.Find(s => s != null && s.type == skillSlot.type);
                if (existing != null)
                {
                    existing.rank = skillSlot.rank;
                }
                else
                {
                    _targetHero.secondarySkills.Add(skillSlot);
                }

                // If Logistics upgraded, adjust movement points
                if (skillSlot.type == SecondarySkillType.Logistics)
                {
                    float mpMultiplier = 1f + ((int)skillSlot.rank * 0.10f);
                    _targetHero.maxMovementPoints = 15f * mpMultiplier;
                    _targetHero.currentMovementPoints = Mathf.Min(_targetHero.currentMovementPoints * mpMultiplier, _targetHero.maxMovementPoints);
                }

                Debug.Log($"[HeroLevelUpUI] Hero {_targetHero.heroName} upgraded Primary Skill to {skillSlot.GetDisplayName()}!");
            }
            else
            {
                var perk = _selectedChoice.perk;
                if (_targetHero.unlockedPerks == null) _targetHero.unlockedPerks = new List<string>();
                if (!_targetHero.unlockedPerks.Contains(perk.PerkId))
                {
                    _targetHero.unlockedPerks.Add(perk.PerkId);
                }

                Debug.Log($"[HeroLevelUpUI] Hero {_targetHero.heroName} unlocked Sub-Ability Perk '{perk.PerkName}'!");
            }

            _panel.SetActive(false);

            if (_targetHero != null && _targetHero.pendingLevelUpInfos.Count > 0)
            {
                LevelUpInfo nextInfo = _targetHero.pendingLevelUpInfos[0];
                _targetHero.pendingLevelUpInfos.RemoveAt(0);
                ShowLevelUp(_targetHero, nextInfo, _onCloseCallback);
            }
            else
            {
                _onCloseCallback?.Invoke();
            }
        }

        private void BuildUI()
        {
            if (_canvasObj != null) return;

            _canvasObj = new GameObject("HeroLevelUp_Canvas");
            _canvasObj.transform.SetParent(transform, false);

            Canvas canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 90;
            _canvasObj.AddComponent<CanvasScaler>();
            _canvasObj.AddComponent<GraphicRaycaster>();

            // Main Background Panel (HoMM V Parchment Box)
            _panel = new GameObject("HeroLevelUpPanel");
            _panel.transform.SetParent(_canvasObj.transform, false);

            RectTransform panelRect = _panel.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(740f, 620f);

            Image panelBg = _panel.AddComponent<Image>();
            panelBg.color = new Color(0.18f, 0.14f, 0.10f, 0.98f); // Rich parchment brown

            Outline panelOutline = _panel.AddComponent<Outline>();
            panelOutline.effectColor = new Color(0.85f, 0.70f, 0.3f, 0.95f);
            panelOutline.effectDistance = new Vector2(3f, 3f);

            // 1. Header Section (Top 120px)
            GameObject headerFrame = new GameObject("HeaderFrame");
            headerFrame.transform.SetParent(_panel.transform, false);
            RectTransform headerRect = headerFrame.AddComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.anchoredPosition = new Vector2(0f, -16f);
            headerRect.sizeDelta = new Vector2(-28f, 110f);

            Image headerBg = headerFrame.AddComponent<Image>();
            headerBg.color = new Color(0.12f, 0.10f, 0.07f, 0.9f);

            Outline headerBorder = headerFrame.AddComponent<Outline>();
            headerBorder.effectColor = new Color(0.6f, 0.48f, 0.22f, 0.8f);

            // Hero Portrait Frame (Top Left)
            GameObject portraitFrame = new GameObject("PortraitFrame");
            portraitFrame.transform.SetParent(headerFrame.transform, false);
            RectTransform portraitFrameRect = portraitFrame.AddComponent<RectTransform>();
            portraitFrameRect.anchorMin = new Vector2(0f, 0.5f);
            portraitFrameRect.anchorMax = new Vector2(0f, 0.5f);
            portraitFrameRect.pivot = new Vector2(0f, 0.5f);
            portraitFrameRect.anchoredPosition = new Vector2(12f, 0f);
            portraitFrameRect.sizeDelta = new Vector2(90f, 90f);

            Image portraitFrameBg = portraitFrame.AddComponent<Image>();
            portraitFrameBg.color = new Color(0.06f, 0.05f, 0.04f, 1f);

            Outline portraitBorder = portraitFrame.AddComponent<Outline>();
            portraitBorder.effectColor = new Color(0.85f, 0.70f, 0.3f);
            portraitBorder.effectDistance = new Vector2(1.5f, 1.5f);

            GameObject portraitObj = new GameObject("HeroPortrait");
            portraitObj.transform.SetParent(portraitFrame.transform, false);
            RectTransform portraitRect = portraitObj.AddComponent<RectTransform>();
            portraitRect.anchorMin = Vector2.zero;
            portraitRect.anchorMax = Vector2.one;
            portraitRect.sizeDelta = Vector2.zero;

            _portraitImg = portraitObj.AddComponent<Image>();

            // Header Title Text
            GameObject headerTextObj = new GameObject("HeaderText");
            headerTextObj.transform.SetParent(headerFrame.transform, false);
            RectTransform headerTextRect = headerTextObj.AddComponent<RectTransform>();
            headerTextRect.anchorMin = Vector2.zero;
            headerTextRect.anchorMax = Vector2.one;
            headerTextRect.offsetMin = new Vector2(115f, 10f);
            headerTextRect.offsetMax = new Vector2(-12f, -10f);

            _headerTitleText = headerTextObj.AddComponent<TextMeshProUGUI>();
            _headerTitleText.fontSize = 17;
            _headerTitleText.alignment = TextAlignmentOptions.MidlineLeft;
            _headerTitleText.color = new Color(1f, 0.85f, 0.35f);
            _headerTitleText.textWrappingMode = TextWrappingModes.Normal;

            // 2. Primary Stat Gained Banner (Middle 44px)
            GameObject statBanner = new GameObject("PrimaryStatBanner");
            statBanner.transform.SetParent(_panel.transform, false);
            RectTransform statBannerRect = statBanner.AddComponent<RectTransform>();
            statBannerRect.anchorMin = new Vector2(0f, 1f);
            statBannerRect.anchorMax = new Vector2(1f, 1f);
            statBannerRect.pivot = new Vector2(0.5f, 1f);
            statBannerRect.anchoredPosition = new Vector2(0f, -138f);
            statBannerRect.sizeDelta = new Vector2(-28f, 44f);

            Image statBannerBg = statBanner.AddComponent<Image>();
            statBannerBg.color = new Color(0.14f, 0.11f, 0.08f, 0.95f);

            Outline statBorder = statBanner.AddComponent<Outline>();
            statBorder.effectColor = new Color(0.75f, 0.60f, 0.25f, 0.9f);

            GameObject statTextObj = new GameObject("StatText");
            statTextObj.transform.SetParent(statBanner.transform, false);
            RectTransform statTextRect = statTextObj.AddComponent<RectTransform>();
            statTextRect.anchorMin = Vector2.zero;
            statTextRect.anchorMax = Vector2.one;

            _primaryStatText = statTextObj.AddComponent<TextMeshProUGUI>();
            _primaryStatText.fontSize = 15;
            _primaryStatText.alignment = TextAlignmentOptions.Center;
            _primaryStatText.color = new Color(0.45f, 0.9f, 1f);

            // 3. 2x2 Choice Grid Section (Bottom 350px)
            GameObject gridContainer = new GameObject("ChoiceGridContainer");
            gridContainer.transform.SetParent(_panel.transform, false);
            RectTransform gridRect = gridContainer.AddComponent<RectTransform>();
            gridRect.anchorMin = new Vector2(0f, 0f);
            gridRect.anchorMax = new Vector2(1f, 1f);
            gridRect.offsetMin = new Vector2(20f, 75f);
            gridRect.offsetMax = new Vector2(-20f, -195f);

            // Left Column: Skills
            GameObject skillsColObj = new GameObject("SkillsColumn");
            skillsColObj.transform.SetParent(gridContainer.transform, false);
            RectTransform skillsColRect = skillsColObj.AddComponent<RectTransform>();
            skillsColRect.anchorMin = new Vector2(0f, 0f);
            skillsColRect.anchorMax = new Vector2(0.49f, 1f);
            skillsColRect.sizeDelta = Vector2.zero;

            GameObject skillsHeaderObj = new GameObject("SkillsHeader");
            skillsHeaderObj.transform.SetParent(skillsColObj.transform, false);
            RectTransform skillsHeaderRect = skillsHeaderObj.AddComponent<RectTransform>();
            skillsHeaderRect.anchorMin = new Vector2(0f, 1f);
            skillsHeaderRect.anchorMax = new Vector2(1f, 1f);
            skillsHeaderRect.pivot = new Vector2(0.5f, 1f);
            skillsHeaderRect.sizeDelta = new Vector2(0f, 22f);

            TextMeshProUGUI skillsHeaderTxt = skillsHeaderObj.AddComponent<TextMeshProUGUI>();
            skillsHeaderTxt.fontSize = 14;
            skillsHeaderTxt.alignment = TextAlignmentOptions.Center;
            skillsHeaderTxt.color = new Color(1f, 0.85f, 0.35f);
            skillsHeaderTxt.text = "<i><b>Skills</b></i>";

            GameObject skillsGrid = new GameObject("SkillsGridContainer");
            skillsGrid.transform.SetParent(skillsColObj.transform, false);
            RectTransform skillsGridRect = skillsGrid.AddComponent<RectTransform>();
            skillsGridRect.anchorMin = Vector2.zero;
            skillsGridRect.anchorMax = Vector2.one;
            skillsGridRect.offsetMax = new Vector2(0f, -24f);

            VerticalLayoutGroup skillsLayout = skillsGrid.AddComponent<VerticalLayoutGroup>();
            skillsLayout.spacing = 10f;
            skillsLayout.childControlWidth = true;
            skillsLayout.childControlHeight = true;
            _skillsColumnContainer = skillsGrid.transform;

            // Right Column: Abilities
            GameObject abilitiesColObj = new GameObject("AbilitiesColumn");
            abilitiesColObj.transform.SetParent(gridContainer.transform, false);
            RectTransform abilitiesColRect = abilitiesColObj.AddComponent<RectTransform>();
            abilitiesColRect.anchorMin = new Vector2(0.51f, 0f);
            abilitiesColRect.anchorMax = new Vector2(1f, 1f);
            abilitiesColRect.sizeDelta = Vector2.zero;

            GameObject abilitiesHeaderObj = new GameObject("AbilitiesHeader");
            abilitiesHeaderObj.transform.SetParent(abilitiesColObj.transform, false);
            RectTransform abilitiesHeaderRect = abilitiesHeaderObj.AddComponent<RectTransform>();
            abilitiesHeaderRect.anchorMin = new Vector2(0f, 1f);
            abilitiesHeaderRect.anchorMax = new Vector2(1f, 1f);
            abilitiesHeaderRect.pivot = new Vector2(0.5f, 1f);
            abilitiesHeaderRect.sizeDelta = new Vector2(0f, 22f);

            TextMeshProUGUI abilitiesHeaderTxt = abilitiesHeaderObj.AddComponent<TextMeshProUGUI>();
            abilitiesHeaderTxt.fontSize = 14;
            abilitiesHeaderTxt.alignment = TextAlignmentOptions.Center;
            abilitiesHeaderTxt.color = new Color(1f, 0.85f, 0.35f);
            abilitiesHeaderTxt.text = "<i><b>Abilities</b></i>";

            GameObject abilitiesGrid = new GameObject("AbilitiesGridContainer");
            abilitiesGrid.transform.SetParent(abilitiesColObj.transform, false);
            RectTransform abilitiesGridRect = abilitiesGrid.AddComponent<RectTransform>();
            abilitiesGridRect.anchorMin = Vector2.zero;
            abilitiesGridRect.anchorMax = Vector2.one;
            abilitiesGridRect.offsetMax = new Vector2(0f, -24f);

            VerticalLayoutGroup abilitiesLayout = abilitiesGrid.AddComponent<VerticalLayoutGroup>();
            abilitiesLayout.spacing = 10f;
            abilitiesLayout.childControlWidth = true;
            abilitiesLayout.childControlHeight = true;
            _abilitiesColumnContainer = abilitiesGrid.transform;

            // 4. Bottom Right OK Button
            GameObject okBtnObj = new GameObject("OKButton");
            okBtnObj.transform.SetParent(_panel.transform, false);
            RectTransform okBtnRect = okBtnObj.AddComponent<RectTransform>();
            okBtnRect.anchorMin = new Vector2(1f, 0f);
            okBtnRect.anchorMax = new Vector2(1f, 0f);
            okBtnRect.pivot = new Vector2(1f, 0f);
            okBtnRect.anchoredPosition = new Vector2(-20f, 15f);
            okBtnRect.sizeDelta = new Vector2(110f, 38f);

            Image okBg = okBtnObj.AddComponent<Image>();
            okBg.color = new Color(0.12f, 0.10f, 0.07f, 1f);

            Outline okBorder = okBtnObj.AddComponent<Outline>();
            okBorder.effectColor = new Color(0.9f, 0.75f, 0.2f);
            okBorder.effectDistance = new Vector2(2f, 2f);

            _okButton = okBtnObj.AddComponent<Button>();
            ColorBlock cb = _okButton.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.2f, 1.2f, 1.2f);
            cb.pressedColor = new Color(0.8f, 0.8f, 0.8f);
            cb.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.5f);
            _okButton.colors = cb;

            GameObject okTxtObj = new GameObject("OKText");
            okTxtObj.transform.SetParent(okBtnObj.transform, false);
            RectTransform okTxtRect = okTxtObj.AddComponent<RectTransform>();
            okTxtRect.anchorMin = Vector2.zero;
            okTxtRect.anchorMax = Vector2.one;

            TextMeshProUGUI okTxt = okTxtObj.AddComponent<TextMeshProUGUI>();
            okTxt.fontSize = 16;
            okTxt.alignment = TextAlignmentOptions.Center;
            okTxt.color = new Color(1f, 0.85f, 0.2f);
            okTxt.text = "<b>OK</b>";

            _okButton.onClick.AddListener(ConfirmSelection);
            _panel.SetActive(false);
        }
    }
}
