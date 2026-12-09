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
    /// Authentic HoMM V Style Level Up UI Modal (Weathered Parchment & Dark-Iron Edition).
    /// Displays Hero Portrait / Faction Crest, Primary Stat +1 Ribbon, and a perfectly centered 2-column choice grid:
    /// - Left Column: Primary Skills (excluding Logistics; Basic/Advanced/Expert upgrades)
    /// - Right Column: Sub-Abilities / Perks (with styled empty state when none are eligible yet)
    /// </summary>
    public class HeroLevelUpUI : MonoBehaviour
    {
        public static HeroLevelUpUI Instance { get; private set; }

        private GameObject _canvasObj;
        private GameObject _panel;
        private Image _portraitImg;
        private Image _primaryStatIconImg;
        private TextMeshProUGUI _headerTitleText;
        private TextMeshProUGUI _primaryStatText;
        private Transform _skillsColumnContainer;
        private Transform _abilitiesColumnContainer;
        private Button _okButton;
        private TextMeshProUGUI _okButtonLabel;

        private HeroData _targetHero;
        private Action _onCloseCallback;
        private LevelUpChoice _selectedChoice;
        private List<GameObject> _choiceCardObjects = new List<GameObject>();

        public bool IsOpen => _panel != null && _panel.activeSelf;

        public class LevelUpChoice
        {
            public bool isPrimarySkill;
            public SecondarySkillSlot skillSlot;
            public HeroPerk perk;

            public string Name => isPrimarySkill ? skillSlot.GetDisplayName() : perk.PerkName;
            public string Description => isPrimarySkill ? skillSlot.GetDescription() : perk.Description;
            public Sprite Icon => isPrimarySkill
                ? MedievalUITheme.GetSecondarySkillIcon(skillSlot.type)
                : MedievalUITheme.GetPerkIcon(perk);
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
            if (hero == null) return;

            _targetHero = hero;
            _onCloseCallback = onClose;
            _selectedChoice = null;
            UpdateOkButtonState(false);

            // 1. Header Portrait (real portrait or default HeroSergeIcon, fallback: Faction Crest)
            if (_portraitImg != null)
            {
                _portraitImg.sprite = MedievalUITheme.GetHeroPortraitOrDefault(hero.heroPortrait, hero.faction);
                _portraitImg.color = Color.white;
            }

            string safeHeroName = MedievalUITheme.SanitizeAscii(hero.heroName);
            _headerTitleText.text = $"<b>{safeHeroName} has reached Level {levelUpInfo.levelReached}</b>\n<size=72%><color={MedievalUITheme.HexMuted}>Choose one Primary Skill or Ability to master</color></size>";

            string statGainedClean = MedievalUITheme.SanitizeAscii(levelUpInfo.statGained);
            _primaryStatText.text = $"<color={MedievalUITheme.HexGold}><b>Primary Stat Gained:</b></color>  <color={MedievalUITheme.HexEmerald}><b>{statGainedClean}</b></color>";
            if (_primaryStatIconImg != null)
            {
                _primaryStatIconImg.sprite = ResolveStatIcon(statGainedClean);
            }

            // 2. Generate Choices (2 Primary Skills excluding Logistics + up to 2 Perks)
            List<LevelUpChoice> skillChoices = GeneratePrimarySkillChoices(hero, 2);
            List<LevelUpChoice> perkChoices = GeneratePerkChoices(hero, 2);

            PopulateChoiceGrid(skillChoices, perkChoices);
            _panel.SetActive(true);
        }

        private static Sprite ResolveStatIcon(string statText)
        {
            if (string.IsNullOrEmpty(statText)) return MedievalUITheme.IconStatAttack;
            string lower = statText.ToLowerInvariant();
            if (lower.Contains("defense") || lower.Contains("def")) return MedievalUITheme.IconStatDefense;
            if (lower.Contains("spell")) return MedievalUITheme.IconStatSpellPower;
            if (lower.Contains("know")) return MedievalUITheme.IconStatKnowledge;
            if (lower.Contains("morale")) return MedievalUITheme.IconStatMorale;
            if (lower.Contains("luck")) return MedievalUITheme.IconStatLuck;
            return MedievalUITheme.IconStatAttack;
        }

        private List<LevelUpChoice> GeneratePrimarySkillChoices(HeroData hero, int count)
        {
            List<LevelUpChoice> choices = new List<LevelUpChoice>();
            Array allSkillTypes = Enum.GetValues(typeof(SecondarySkillType));
            List<SecondarySkillType> availableTypes = new List<SecondarySkillType>();

            foreach (SecondarySkillType t in allSkillTypes)
            {
                // Strictly exclude Logistics (covered by Adventure Skill Tree)
                if (!SecondarySkillSlot.IsSelectableSkill(t)) continue;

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
                if (perk == null || !SecondarySkillSlot.IsSelectableSkill(perk.ParentSkill)) continue;
                if (HeroPerkDatabase.CanHeroUnlockPerk(hero, perk))
                {
                    eligiblePerks.Add(perk);
                }
            }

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

            // Left Column: Primary Skills
            if (skillChoices.Count > 0)
            {
                for (int i = 0; i < skillChoices.Count; i++)
                {
                    CreateCard(skillChoices[i], _skillsColumnContainer);
                }
            }
            else
            {
                CreateEmptyStateCard(_skillsColumnContainer, "All Primary Skills Mastered", "Every available skill has reached Expert rank.");
            }

            // Right Column: Abilities / Perks
            if (perkChoices.Count > 0)
            {
                for (int i = 0; i < perkChoices.Count; i++)
                {
                    CreateCard(perkChoices[i], _abilitiesColumnContainer);
                }
            }
            else
            {
                CreateEmptyStateCard(_abilitiesColumnContainer, "No New Abilities Available", "Learn or advance Primary Skills to unlock hero abilities at this tier.");
            }
        }

        private void CreateEmptyStateCard(Transform parentContainer, string headline, string detail)
        {
            GameObject emptyObj = new GameObject("EmptyChoiceNotice", typeof(RectTransform), typeof(LayoutElement), typeof(Image));
            emptyObj.transform.SetParent(parentContainer, false);
            _choiceCardObjects.Add(emptyObj);

            LayoutElement le = emptyObj.GetComponent<LayoutElement>();
            le.minHeight = 136f;
            le.preferredHeight = 152f;
            le.flexibleHeight = 0f;

            Image bg = emptyObj.GetComponent<Image>();
            MedievalUITheme.ApplyInnerWell(bg);
            bg.color = new Color(0.82f, 0.78f, 0.72f, 0.85f);

            GameObject lockIconObj = new GameObject("LockIcon", typeof(RectTransform), typeof(Image));
            lockIconObj.transform.SetParent(emptyObj.transform, false);
            RectTransform icRect = lockIconObj.GetComponent<RectTransform>();
            icRect.anchorMin = new Vector2(0.5f, 1f);
            icRect.anchorMax = new Vector2(0.5f, 1f);
            icRect.pivot = new Vector2(0.5f, 1f);
            icRect.anchoredPosition = new Vector2(0f, -18f);
            icRect.sizeDelta = new Vector2(36f, 36f);
            Image icImg = lockIconObj.GetComponent<Image>();
            icImg.sprite = MedievalUITheme.IconLock;
            icImg.preserveAspect = true;
            icImg.color = MedievalUITheme.BronzeMid;
            icImg.raycastTarget = false;

            GameObject txtObj = new GameObject("EmptyText", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(emptyObj.transform, false);
            RectTransform tRect = txtObj.GetComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            tRect.offsetMin = new Vector2(18f, 14f);
            tRect.offsetMax = new Vector2(-18f, -60f);

            var txt = txtObj.GetComponent<TextMeshProUGUI>();
            txt.alignment = TextAlignmentOptions.Center;
            txt.fontSize = 13.5f;
            txt.color = MedievalUITheme.IvoryMuted;
            txt.textWrappingMode = TextWrappingModes.Normal;
            txt.raycastTarget = false;
            txt.text = $"<color={MedievalUITheme.HexBronze}><b>{headline}</b></color>\n<size=11.5>{detail}</size>";
        }

        private void CreateCard(LevelUpChoice choice, Transform parentContainer)
        {
            GameObject cardObj = new GameObject($"Card_{choice.Name}", typeof(RectTransform), typeof(LayoutElement), typeof(Image), typeof(Button));
            cardObj.transform.SetParent(parentContainer, false);
            _choiceCardObjects.Add(cardObj);

            LayoutElement layoutElem = cardObj.GetComponent<LayoutElement>();
            layoutElem.minHeight = 116f;
            layoutElem.preferredHeight = 126f;
            layoutElem.flexibleHeight = 0f;

            Image cardBg = cardObj.GetComponent<Image>();
            MedievalUITheme.ApplyIronPanel(cardBg);

            Outline border = cardObj.AddComponent<Outline>();
            border.effectColor = new Color(0.55f, 0.42f, 0.20f, 0.0f); // Activated on selection
            border.effectDistance = new Vector2(3f, -3f);

            Button btn = cardObj.GetComponent<Button>();
            var cb = btn.colors;
            cb.normalColor = Color.white;
            cb.highlightedColor = new Color(1.12f, 1.08f, 0.96f, 1f);
            cb.pressedColor = new Color(0.90f, 0.85f, 0.78f, 1f);
            btn.colors = cb;

            // Left Icon Well (68x68)
            GameObject iconFrameObj = new GameObject("IconFrame", typeof(RectTransform), typeof(Image));
            iconFrameObj.transform.SetParent(cardObj.transform, false);
            RectTransform iconFrameRect = iconFrameObj.GetComponent<RectTransform>();
            iconFrameRect.anchorMin = new Vector2(0f, 0.5f);
            iconFrameRect.anchorMax = new Vector2(0f, 0.5f);
            iconFrameRect.pivot = new Vector2(0f, 0.5f);
            iconFrameRect.anchoredPosition = new Vector2(14f, 0f);
            iconFrameRect.sizeDelta = new Vector2(68f, 68f);
            MedievalUITheme.ApplyInnerWell(iconFrameObj.GetComponent<Image>());

            GameObject iconImgObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconImgObj.transform.SetParent(iconFrameObj.transform, false);
            RectTransform iconImgRect = iconImgObj.GetComponent<RectTransform>();
            iconImgRect.anchorMin = Vector2.zero;
            iconImgRect.anchorMax = Vector2.one;
            iconImgRect.offsetMin = new Vector2(5f, 5f);
            iconImgRect.offsetMax = new Vector2(-5f, -5f);

            Image iconImg = iconImgObj.GetComponent<Image>();
            iconImg.sprite = choice.Icon;
            iconImg.preserveAspect = true;
            iconImg.color = Color.white;
            iconImg.raycastTarget = false;

            // Right Text Block
            GameObject textObj = new GameObject("TextLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            textObj.transform.SetParent(cardObj.transform, false);
            RectTransform textRect = textObj.GetComponent<RectTransform>();
            textRect.anchorMin = Vector2.zero;
            textRect.anchorMax = Vector2.one;
            textRect.offsetMin = new Vector2(94f, 10f);
            textRect.offsetMax = new Vector2(-14f, -10f);

            TextMeshProUGUI txt = textObj.GetComponent<TextMeshProUGUI>();
            txt.fontSize = 14.5f;
            txt.alignment = TextAlignmentOptions.MidlineLeft;
            txt.color = MedievalUITheme.IvoryLight;
            txt.textWrappingMode = TextWrappingModes.Normal;
            txt.raycastTarget = false;

            string headerHex = choice.isPrimarySkill ? MedievalUITheme.HexGold : MedievalUITheme.HexAzure;
            string safeName = MedievalUITheme.SanitizeAscii(choice.Name);
            string safeDesc = MedievalUITheme.SanitizeAscii(choice.Description);
            txt.text = $"<b><color={headerHex}>{safeName}</color></b>\n<size=12><color={MedievalUITheme.HexIvory}>{safeDesc}</color></size>";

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

            foreach (var card in _choiceCardObjects)
            {
                if (card != null && card.GetComponent<Button>() != null)
                {
                    Image bg = card.GetComponent<Image>();
                    Outline outl = card.GetComponent<Outline>();
                    if (bg != null) bg.color = Color.white;
                    if (outl != null) outl.effectColor = new Color(0.55f, 0.42f, 0.20f, 0.0f);
                }
            }

            if (cardBg != null) cardBg.color = new Color(1.18f, 1.10f, 0.90f, 1f);
            if (border != null)
            {
                border.effectColor = MedievalUITheme.GoldHighlight;
                border.effectDistance = new Vector2(3f, -3f);
            }

            UpdateOkButtonState(true);
        }

        private void UpdateOkButtonState(bool interactable)
        {
            if (_okButton == null) return;
            _okButton.interactable = interactable;
            MedievalUITheme.ApplyIronButton(_okButton, _okButtonLabel, primaryAccent: true);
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

            _canvasObj = new GameObject("HeroLevelUp_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvasObj.transform.SetParent(transform, false);

            Canvas canvas = _canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 102;
            MedievalUITheme.ConfigureCanvasScaler(_canvasObj.GetComponent<CanvasScaler>());

            // Full-Screen Dim Backdrop Root (_panel preserves SetActive semantics cleanly)
            _panel = new GameObject("HeroLevelUpModalRoot", typeof(RectTransform), typeof(Image));
            _panel.transform.SetParent(_canvasObj.transform, false);
            RectTransform rootRect = _panel.GetComponent<RectTransform>();
            rootRect.anchorMin = Vector2.zero;
            rootRect.anchorMax = Vector2.one;
            rootRect.offsetMin = Vector2.zero;
            rootRect.offsetMax = Vector2.zero;
            _panel.GetComponent<Image>().color = new Color(0.03f, 0.02f, 0.02f, 0.74f);

            // Perfectly Centered HoMM V Weathered Parchment Dialog (860x620)
            GameObject dialogCard = new GameObject("HeroLevelUpDialog", typeof(RectTransform), typeof(Image), typeof(Shadow));
            dialogCard.transform.SetParent(_panel.transform, false);
            RectTransform panelRect = dialogCard.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;
            panelRect.sizeDelta = new Vector2(860f, 620f);

            MedievalUITheme.ApplyParchmentPanel(dialogCard.GetComponent<Image>(), rolledScroll: true);
            Shadow sh = dialogCard.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.82f);
            sh.effectDistance = new Vector2(6f, -8f);

            // 1. Dark-Iron Header Bar with Hero Portrait & Level Title
            GameObject headerFrame = new GameObject("HeaderFrame", typeof(RectTransform), typeof(Image));
            headerFrame.transform.SetParent(dialogCard.transform, false);
            RectTransform headerRect = headerFrame.GetComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.anchoredPosition = new Vector2(0f, -22f);
            headerRect.sizeDelta = new Vector2(-44f, 108f);
            MedievalUITheme.ApplyIronPanel(headerFrame.GetComponent<Image>());

            GameObject portraitFrame = new GameObject("PortraitFrame", typeof(RectTransform), typeof(Image));
            portraitFrame.transform.SetParent(headerFrame.transform, false);
            RectTransform portraitFrameRect = portraitFrame.GetComponent<RectTransform>();
            portraitFrameRect.anchorMin = new Vector2(0f, 0.5f);
            portraitFrameRect.anchorMax = new Vector2(0f, 0.5f);
            portraitFrameRect.pivot = new Vector2(0f, 0.5f);
            portraitFrameRect.anchoredPosition = new Vector2(14f, 0f);
            portraitFrameRect.sizeDelta = new Vector2(84f, 84f);
            MedievalUITheme.ApplyInnerWell(portraitFrame.GetComponent<Image>());

            GameObject portraitObj = new GameObject("HeroPortrait", typeof(RectTransform), typeof(Image));
            portraitObj.transform.SetParent(portraitFrame.transform, false);
            RectTransform portraitRect = portraitObj.GetComponent<RectTransform>();
            portraitRect.anchorMin = Vector2.zero;
            portraitRect.anchorMax = Vector2.one;
            portraitRect.offsetMin = new Vector2(4f, 4f);
            portraitRect.offsetMax = new Vector2(-4f, -4f);
            _portraitImg = portraitObj.GetComponent<Image>();
            _portraitImg.preserveAspect = true;
            _portraitImg.raycastTarget = false;

            GameObject headerTextObj = new GameObject("HeaderText", typeof(RectTransform), typeof(TextMeshProUGUI));
            headerTextObj.transform.SetParent(headerFrame.transform, false);
            RectTransform headerTextRect = headerTextObj.GetComponent<RectTransform>();
            headerTextRect.anchorMin = Vector2.zero;
            headerTextRect.anchorMax = Vector2.one;
            headerTextRect.offsetMin = new Vector2(114f, 10f);
            headerTextRect.offsetMax = new Vector2(-16f, -10f);

            _headerTitleText = headerTextObj.GetComponent<TextMeshProUGUI>();
            _headerTitleText.fontSize = 21f;
            _headerTitleText.alignment = TextAlignmentOptions.MidlineLeft;
            _headerTitleText.color = MedievalUITheme.GoldHighlight;
            _headerTitleText.textWrappingMode = TextWrappingModes.Normal;
            _headerTitleText.raycastTarget = false;

            // 2. Primary Stat Gained Ribbon (with procedural stat icon)
            GameObject statBanner = new GameObject("PrimaryStatBanner", typeof(RectTransform), typeof(Image));
            statBanner.transform.SetParent(dialogCard.transform, false);
            RectTransform statBannerRect = statBanner.GetComponent<RectTransform>();
            statBannerRect.anchorMin = new Vector2(0f, 1f);
            statBannerRect.anchorMax = new Vector2(1f, 1f);
            statBannerRect.pivot = new Vector2(0.5f, 1f);
            statBannerRect.anchoredPosition = new Vector2(0f, -140f);
            statBannerRect.sizeDelta = new Vector2(-44f, 44f);
            MedievalUITheme.ApplyIronPanel(statBanner.GetComponent<Image>());

            GameObject statContent = new GameObject("StatContent", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            statContent.transform.SetParent(statBanner.transform, false);
            RectTransform scRect = statContent.GetComponent<RectTransform>();
            scRect.anchorMin = Vector2.zero;
            scRect.anchorMax = Vector2.one;
            scRect.offsetMin = new Vector2(16f, 4f);
            scRect.offsetMax = new Vector2(-16f, -4f);
            var statHlg = statContent.GetComponent<HorizontalLayoutGroup>();
            statHlg.spacing = 10f;
            statHlg.childAlignment = TextAnchor.MiddleCenter;
            statHlg.childControlWidth = false;
            statHlg.childControlHeight = false;

            GameObject statIconObj = new GameObject("StatIcon", typeof(RectTransform), typeof(Image));
            statIconObj.transform.SetParent(statContent.transform, false);
            statIconObj.GetComponent<RectTransform>().sizeDelta = new Vector2(28f, 28f);
            _primaryStatIconImg = statIconObj.GetComponent<Image>();
            _primaryStatIconImg.sprite = MedievalUITheme.IconStatAttack;
            _primaryStatIconImg.preserveAspect = true;
            _primaryStatIconImg.raycastTarget = false;

            GameObject statTextObj = new GameObject("StatText", typeof(RectTransform), typeof(TextMeshProUGUI));
            statTextObj.transform.SetParent(statContent.transform, false);
            statTextObj.GetComponent<RectTransform>().sizeDelta = new Vector2(360f, 32f);
            _primaryStatText = statTextObj.GetComponent<TextMeshProUGUI>();
            _primaryStatText.fontSize = 15.5f;
            _primaryStatText.alignment = TextAlignmentOptions.MidlineLeft;
            _primaryStatText.color = MedievalUITheme.IvoryLight;
            _primaryStatText.raycastTarget = false;

            // 3. Perfectly Balanced 2-Column Choice Area (HorizontalLayoutGroup -> zero overflow!)
            GameObject gridContainer = new GameObject("ChoiceGridContainer", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            gridContainer.transform.SetParent(dialogCard.transform, false);
            RectTransform gridRect = gridContainer.GetComponent<RectTransform>();
            gridRect.anchorMin = Vector2.zero;
            gridRect.anchorMax = Vector2.one;
            gridRect.offsetMin = new Vector2(22f, 80f);
            gridRect.offsetMax = new Vector2(-22f, -194f);

            HorizontalLayoutGroup gridHlg = gridContainer.GetComponent<HorizontalLayoutGroup>();
            gridHlg.spacing = 16f;
            gridHlg.childControlWidth = true;
            gridHlg.childControlHeight = true;
            gridHlg.childForceExpandWidth = true;
            gridHlg.childForceExpandHeight = true;

            _skillsColumnContainer = CreateChoiceColumn(gridContainer.transform, "SkillsColumn", "PRIMARY SKILLS");
            _abilitiesColumnContainer = CreateChoiceColumn(gridContainer.transform, "AbilitiesColumn", "ABILITIES & PERKS");

            // 4. Centered Dark-Iron/Bronze Confirm Button
            GameObject okBtnObj = new GameObject("OKButton", typeof(RectTransform), typeof(Image), typeof(Button));
            okBtnObj.transform.SetParent(dialogCard.transform, false);
            RectTransform okBtnRect = okBtnObj.GetComponent<RectTransform>();
            okBtnRect.anchorMin = new Vector2(0.5f, 0f);
            okBtnRect.anchorMax = new Vector2(0.5f, 0f);
            okBtnRect.pivot = new Vector2(0.5f, 0f);
            okBtnRect.anchoredPosition = new Vector2(0f, 22f);
            okBtnRect.sizeDelta = new Vector2(210f, 46f);

            GameObject okTxtObj = new GameObject("OKText", typeof(RectTransform), typeof(TextMeshProUGUI));
            okTxtObj.transform.SetParent(okBtnObj.transform, false);
            RectTransform okTxtRect = okTxtObj.GetComponent<RectTransform>();
            okTxtRect.anchorMin = Vector2.zero;
            okTxtRect.anchorMax = Vector2.one;
            okTxtRect.offsetMin = Vector2.zero;
            okTxtRect.offsetMax = Vector2.zero;

            _okButtonLabel = okTxtObj.GetComponent<TextMeshProUGUI>();
            _okButtonLabel.fontSize = 16.5f;
            _okButtonLabel.alignment = TextAlignmentOptions.Center;
            _okButtonLabel.text = "<b>CONFIRM</b>";
            _okButtonLabel.raycastTarget = false;

            _okButton = okBtnObj.GetComponent<Button>();
            _okButton.onClick.AddListener(ConfirmSelection);
            UpdateOkButtonState(false);

            _panel.SetActive(false);
        }

        private static Transform CreateChoiceColumn(Transform parent, string name, string headerTitle)
        {
            GameObject colObj = new GameObject(name, typeof(RectTransform), typeof(Image));
            colObj.transform.SetParent(parent, false);
            MedievalUITheme.ApplyInnerWell(colObj.GetComponent<Image>());

            GameObject headerObj = new GameObject("Header", typeof(RectTransform), typeof(TextMeshProUGUI));
            headerObj.transform.SetParent(colObj.transform, false);
            RectTransform hRect = headerObj.GetComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0f, 1f);
            hRect.anchorMax = new Vector2(1f, 1f);
            hRect.pivot = new Vector2(0.5f, 1f);
            hRect.anchoredPosition = new Vector2(0f, -6f);
            hRect.sizeDelta = new Vector2(-16f, 26f);

            var hTxt = headerObj.GetComponent<TextMeshProUGUI>();
            hTxt.fontSize = 13.5f;
            hTxt.fontStyle = FontStyles.Bold;
            hTxt.alignment = TextAlignmentOptions.Center;
            hTxt.color = MedievalUITheme.BronzeBright;
            hTxt.text = headerTitle;
            hTxt.raycastTarget = false;

            GameObject listObj = new GameObject("CardsContainer", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(RectMask2D));
            listObj.transform.SetParent(colObj.transform, false);
            RectTransform lRect = listObj.GetComponent<RectTransform>();
            lRect.anchorMin = Vector2.zero;
            lRect.anchorMax = Vector2.one;
            lRect.offsetMin = new Vector2(10f, 10f);
            lRect.offsetMax = new Vector2(-10f, -34f);

            VerticalLayoutGroup vlg = listObj.GetComponent<VerticalLayoutGroup>();
            vlg.spacing = 12f;
            vlg.padding = new RectOffset(2, 2, 4, 4);
            vlg.childAlignment = TextAnchor.UpperCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = false;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;

            return listObj.transform;
        }
    }
}
