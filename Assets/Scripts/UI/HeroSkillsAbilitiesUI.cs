using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using TMPro;
using HommClone.Heroes;
using HommClone.World;

namespace HommClone.UI
{
    /// <summary>
    /// HoMM V Weathered-Parchment & Dark-Iron Hero Skills & Abilities Sheet UI.
    /// Displays up to 5 learned Primary Skills (excluding deprecated Logistics) with procedural icons,
    /// bronze arrows, and 3 Sub-Ability / Perk slots per skill.
    /// </summary>
    public class HeroSkillsAbilitiesUI : MonoBehaviour
    {
        public static HeroSkillsAbilitiesUI Instance { get; private set; }

        private GameObject _canvasObj;
        private GameObject _panel;
        private TextMeshProUGUI _titleText;
        private Transform _rowsContainer;
        private GameObject _tooltipObj;
        private TextMeshProUGUI _tooltipText;

        private HeroData _currentHero;
        private bool _returnToHeroSheet = false;

        public bool IsOpen => _panel != null && _panel.activeSelf;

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
            Hide();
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
                MedievalUITheme.ConsumeEscapeThisFrame();
                Hide();
            }
        }

        public static HeroSkillsAbilitiesUI GetOrCreateInstance()
        {
            if (Instance == null)
            {
                var existing = FindFirstObjectByType<HeroSkillsAbilitiesUI>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject obj = new GameObject("HeroSkillsAbilitiesUI_Manager");
                    Instance = obj.AddComponent<HeroSkillsAbilitiesUI>();
                }
            }
            return Instance;
        }

        public void Show(HeroData hero, bool returnToHeroSheet = false)
        {
            if (_panel == null) BuildUI();
            _currentHero = hero;
            _returnToHeroSheet = returnToHeroSheet;

            if (_titleText != null && hero != null)
            {
                string safeHero = MedievalUITheme.SanitizeAscii(hero.heroName);
                _titleText.text = $"<b>{safeHero} - Skills & Abilities</b>";
            }

            RefreshRows();
            _panel.SetActive(true);
        }

        public void Hide()
        {
            bool shouldReturn = _returnToHeroSheet;
            _returnToHeroSheet = false;

            if (_panel != null) _panel.SetActive(false);
            HideTooltip();

            if (shouldReturn && _currentHero != null)
            {
                HeroCharacterSheetUI.GetOrCreateInstance().ShowWindow(_currentHero);
            }
        }

        public void Toggle(HeroData hero)
        {
            if (_panel != null && _panel.activeSelf) Hide();
            else Show(hero);
        }

        private void RefreshRows()
        {
            if (_rowsContainer == null || _currentHero == null) return;

            foreach (Transform child in _rowsContainer)
            {
                Destroy(child.gameObject);
            }

            HeroPerkDatabase.EnsureInitialized();
            List<SecondarySkillSlot> skills = new List<SecondarySkillSlot>();
            if (_currentHero.secondarySkills != null)
            {
                foreach (var s in _currentHero.secondarySkills)
                {
                    if (s != null && SecondarySkillSlot.IsSelectableSkill(s.type))
                    {
                        skills.Add(s);
                    }
                }
            }

            for (int r = 0; r < 5; r++)
            {
                SecondarySkillSlot skillSlot = (r < skills.Count) ? skills[r] : null;
                CreateSkillRow(skillSlot, r);
            }
        }

        private void CreateSkillRow(SecondarySkillSlot skillSlot, int rowIndex)
        {
            GameObject rowObj = new GameObject($"Row_{rowIndex}", typeof(RectTransform), typeof(LayoutElement), typeof(Image));
            rowObj.transform.SetParent(_rowsContainer, false);

            LayoutElement rowLayout = rowObj.GetComponent<LayoutElement>();
            rowLayout.minHeight = 76f;
            rowLayout.preferredHeight = 76f;
            MedievalUITheme.ApplyIronPanel(rowObj.GetComponent<Image>());

            // Left Side: Primary Skill Card (Icon + Formatted Name & Rank)
            GameObject skillFrameObj = new GameObject("PrimarySkillFrame", typeof(RectTransform), typeof(Image));
            skillFrameObj.transform.SetParent(rowObj.transform, false);
            RectTransform skillFrameRect = skillFrameObj.GetComponent<RectTransform>();
            skillFrameRect.anchorMin = new Vector2(0f, 0.5f);
            skillFrameRect.anchorMax = new Vector2(0f, 0.5f);
            skillFrameRect.pivot = new Vector2(0f, 0.5f);
            skillFrameRect.anchoredPosition = new Vector2(12f, 0f);
            skillFrameRect.sizeDelta = new Vector2(210f, 60f);
            MedievalUITheme.ApplyInnerWell(skillFrameObj.GetComponent<Image>());

            if (skillSlot != null)
            {
                GameObject iconObj = new GameObject("SkillIcon", typeof(RectTransform), typeof(Image));
                iconObj.transform.SetParent(skillFrameObj.transform, false);
                RectTransform icRect = iconObj.GetComponent<RectTransform>();
                icRect.anchorMin = new Vector2(0f, 0.5f);
                icRect.anchorMax = new Vector2(0f, 0.5f);
                icRect.pivot = new Vector2(0f, 0.5f);
                icRect.anchoredPosition = new Vector2(6f, 0f);
                icRect.sizeDelta = new Vector2(46f, 46f);
                Image icImg = iconObj.GetComponent<Image>();
                icImg.sprite = MedievalUITheme.GetSecondarySkillIcon(skillSlot.type);
                icImg.preserveAspect = true;
                icImg.raycastTarget = false;

                GameObject txtObj = new GameObject("SkillText", typeof(RectTransform), typeof(TextMeshProUGUI));
                txtObj.transform.SetParent(skillFrameObj.transform, false);
                RectTransform txtRect = txtObj.GetComponent<RectTransform>();
                txtRect.anchorMin = Vector2.zero;
                txtRect.anchorMax = Vector2.one;
                txtRect.offsetMin = new Vector2(58f, 4f);
                txtRect.offsetMax = new Vector2(-6f, -4f);

                TextMeshProUGUI txt = txtObj.GetComponent<TextMeshProUGUI>();
                txt.fontSize = 12.5f;
                txt.alignment = TextAlignmentOptions.MidlineLeft;
                txt.color = MedievalUITheme.IvoryLight;
                txt.raycastTarget = false;
                txt.text = $"<color={MedievalUITheme.HexGold}><b>{SecondarySkillSlot.FormatSkillType(skillSlot.type)}</b></color>\n<size=11><color={MedievalUITheme.HexEmerald}>{skillSlot.rank} Mastery</color></size>";

                Button skillBtn = skillFrameObj.AddComponent<Button>();
                skillBtn.onClick.AddListener(() =>
                {
                    ShowTooltip($"<color={MedievalUITheme.HexGold}><b>{skillSlot.GetDisplayName()}</b></color>: {MedievalUITheme.SanitizeAscii(skillSlot.GetDescription())}");
                });
            }
            else
            {
                GameObject emptyObj = new GameObject("EmptyLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
                emptyObj.transform.SetParent(skillFrameObj.transform, false);
                StretchFull(emptyObj.GetComponent<RectTransform>());
                TextMeshProUGUI emptyTxt = emptyObj.GetComponent<TextMeshProUGUI>();
                emptyTxt.fontSize = 12f;
                emptyTxt.alignment = TextAlignmentOptions.Center;
                emptyTxt.color = new Color(0.55f, 0.50f, 0.44f, 0.65f);
                emptyTxt.text = "<i>Open Skill Slot</i>";
                emptyTxt.raycastTarget = false;
            }

            // Procedural Bronze Arrow Indicator (zero Unicode glyphs)
            GameObject arrowObj = new GameObject("Arrow", typeof(RectTransform), typeof(Image));
            arrowObj.transform.SetParent(rowObj.transform, false);
            RectTransform arrowRect = arrowObj.GetComponent<RectTransform>();
            arrowRect.anchorMin = new Vector2(0f, 0.5f);
            arrowRect.anchorMax = new Vector2(0f, 0.5f);
            arrowRect.pivot = new Vector2(0.5f, 0.5f);
            arrowRect.anchoredPosition = new Vector2(244f, 0f);
            arrowRect.sizeDelta = new Vector2(28f, 22f);
            Image arrowImg = arrowObj.GetComponent<Image>();
            arrowImg.sprite = MedievalUITheme.ArrowRightSprite;
            arrowImg.preserveAspect = true;
            arrowImg.color = skillSlot != null ? Color.white : new Color(0.45f, 0.40f, 0.35f, 0.45f);
            arrowImg.raycastTarget = false;

            // Right Side: 3 Sub-Ability / Perk Slots
            List<HeroPerk> unlockedPerksForSkill = new List<HeroPerk>();
            if (skillSlot != null && _currentHero.unlockedPerks != null)
            {
                foreach (string pId in _currentHero.unlockedPerks)
                {
                    HeroPerk p = HeroPerkDatabase.GetPerk(pId);
                    if (p != null && p.ParentSkill == skillSlot.type)
                    {
                        unlockedPerksForSkill.Add(p);
                    }
                }
            }

            for (int pIndex = 0; pIndex < 3; pIndex++)
            {
                GameObject perkSlotObj = new GameObject($"PerkSlot_{pIndex}", typeof(RectTransform), typeof(Image));
                perkSlotObj.transform.SetParent(rowObj.transform, false);
                RectTransform perkSlotRect = perkSlotObj.GetComponent<RectTransform>();
                perkSlotRect.anchorMin = new Vector2(0f, 0.5f);
                perkSlotRect.anchorMax = new Vector2(0f, 0.5f);
                perkSlotRect.pivot = new Vector2(0f, 0.5f);
                perkSlotRect.anchoredPosition = new Vector2(268f + (pIndex * 144f), 0f);
                perkSlotRect.sizeDelta = new Vector2(134f, 58f);

                Image perkSlotBg = perkSlotObj.GetComponent<Image>();
                HeroPerk perk = (pIndex < unlockedPerksForSkill.Count) ? unlockedPerksForSkill[pIndex] : null;

                if (perk != null)
                {
                    MedievalUITheme.ApplyIronPanel(perkSlotBg);

                    GameObject pIcObj = new GameObject("PerkIcon", typeof(RectTransform), typeof(Image));
                    pIcObj.transform.SetParent(perkSlotObj.transform, false);
                    RectTransform piRect = pIcObj.GetComponent<RectTransform>();
                    piRect.anchorMin = new Vector2(0f, 0.5f);
                    piRect.anchorMax = new Vector2(0f, 0.5f);
                    piRect.pivot = new Vector2(0f, 0.5f);
                    piRect.anchoredPosition = new Vector2(6f, 0f);
                    piRect.sizeDelta = new Vector2(36f, 36f);
                    Image piImg = pIcObj.GetComponent<Image>();
                    piImg.sprite = MedievalUITheme.GetPerkIcon(perk);
                    piImg.preserveAspect = true;
                    piImg.raycastTarget = false;

                    GameObject pTxtObj = new GameObject("PerkText", typeof(RectTransform), typeof(TextMeshProUGUI));
                    pTxtObj.transform.SetParent(perkSlotObj.transform, false);
                    RectTransform pTxtRect = pTxtObj.GetComponent<RectTransform>();
                    pTxtRect.anchorMin = Vector2.zero;
                    pTxtRect.anchorMax = Vector2.one;
                    pTxtRect.offsetMin = new Vector2(46f, 4f);
                    pTxtRect.offsetMax = new Vector2(-6f, -4f);

                    TextMeshProUGUI pTxt = pTxtObj.GetComponent<TextMeshProUGUI>();
                    pTxt.fontSize = 11f;
                    pTxt.alignment = TextAlignmentOptions.MidlineLeft;
                    pTxt.color = MedievalUITheme.GoldHighlight;
                    pTxt.textWrappingMode = TextWrappingModes.Normal;
                    pTxt.raycastTarget = false;
                    pTxt.text = $"<b>{MedievalUITheme.SanitizeAscii(perk.PerkName)}</b>";

                    Button perkBtn = perkSlotObj.AddComponent<Button>();
                    var curPerk = perk;
                    perkBtn.onClick.AddListener(() =>
                    {
                        ShowTooltip($"<color={MedievalUITheme.HexGold}><b>{MedievalUITheme.SanitizeAscii(curPerk.PerkName)}</b></color> [{SecondarySkillSlot.FormatSkillType(skillSlot.type)}]: {MedievalUITheme.SanitizeAscii(curPerk.Description)}");
                    });
                }
                else
                {
                    bool isSlotUnlockedByRank = (skillSlot != null && (int)skillSlot.rank >= (pIndex + 1));
                    MedievalUITheme.ApplyInnerWell(perkSlotBg);
                    perkSlotBg.color = isSlotUnlockedByRank ? Color.white : new Color(0.68f, 0.64f, 0.60f, 0.65f);

                    if (isSlotUnlockedByRank)
                    {
                        GameObject qObj = new GameObject("AvailableSlot", typeof(RectTransform), typeof(TextMeshProUGUI));
                        qObj.transform.SetParent(perkSlotObj.transform, false);
                        StretchFull(qObj.GetComponent<RectTransform>());
                        TextMeshProUGUI qTxt = qObj.GetComponent<TextMeshProUGUI>();
                        qTxt.fontSize = 11f;
                        qTxt.alignment = TextAlignmentOptions.Center;
                        qTxt.color = MedievalUITheme.BronzeBright;
                        qTxt.text = "<b>? Open</b>";
                        qTxt.raycastTarget = false;
                    }
                    else
                    {
                        GameObject lockObj = new GameObject("LockedIcon", typeof(RectTransform), typeof(Image));
                        lockObj.transform.SetParent(perkSlotObj.transform, false);
                        RectTransform lr = lockObj.GetComponent<RectTransform>();
                        lr.anchorMin = new Vector2(0.5f, 0.5f);
                        lr.anchorMax = new Vector2(0.5f, 0.5f);
                        lr.sizeDelta = new Vector2(20f, 20f);
                        Image lImg = lockObj.GetComponent<Image>();
                        lImg.sprite = MedievalUITheme.IconLock;
                        lImg.preserveAspect = true;
                        lImg.color = new Color(0.65f, 0.60f, 0.52f, 0.55f);
                        lImg.raycastTarget = false;
                    }
                }
            }
        }

        private void ShowTooltip(string text)
        {
            if (_tooltipObj != null && _tooltipText != null)
            {
                _tooltipText.text = text;
                _tooltipObj.SetActive(true);
            }
        }

        private void HideTooltip()
        {
            if (_tooltipObj != null) _tooltipObj.SetActive(false);
        }

        private void BuildUI()
        {
            if (_canvasObj != null) return;

            _canvasObj = new GameObject("HeroSkillsAbilities_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvasObj.transform.SetParent(transform, false);

            Canvas canvas = _canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 101;
            MedievalUITheme.ConfigureCanvasScaler(_canvasObj.GetComponent<CanvasScaler>());

            // Full-Screen Dim Overlay (_panel keeps SetActive semantics)
            _panel = new GameObject("SkillsAbilitiesRoot", typeof(RectTransform), typeof(Image), typeof(Button));
            _panel.transform.SetParent(_canvasObj.transform, false);
            StretchFull(_panel.GetComponent<RectTransform>());
            _panel.GetComponent<Image>().color = new Color(0.03f, 0.02f, 0.02f, 0.74f);
            _panel.GetComponent<Button>().onClick.AddListener(Hide);

            // Centered Weathered Parchment Panel (760x576)
            GameObject dialogCard = new GameObject("SkillsAbilitiesPanel", typeof(RectTransform), typeof(Image), typeof(Shadow));
            dialogCard.transform.SetParent(_panel.transform, false);
            RectTransform panelRect = dialogCard.GetComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.anchoredPosition = Vector2.zero;
            panelRect.sizeDelta = new Vector2(760f, 576f);

            MedievalUITheme.ApplyParchmentPanel(dialogCard.GetComponent<Image>(), rolledScroll: true);
            Shadow sh = dialogCard.GetComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.84f);
            sh.effectDistance = new Vector2(6f, -8f);

            // Title & Crimson Wax-Seal Close Button
            GameObject titleObj = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(dialogCard.transform, false);
            RectTransform titleRect = titleObj.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -14f);
            titleRect.sizeDelta = new Vector2(-84f, 36f);

            _titleText = titleObj.GetComponent<TextMeshProUGUI>();
            _titleText.fontSize = 21f;
            _titleText.alignment = TextAlignmentOptions.MidlineLeft;
            _titleText.color = MedievalUITheme.InkDark;
            _titleText.raycastTarget = false;

            GameObject closeBtnObj = new GameObject("CloseButton", typeof(RectTransform), typeof(Image), typeof(Button));
            closeBtnObj.transform.SetParent(dialogCard.transform, false);
            RectTransform closeBtnRect = closeBtnObj.GetComponent<RectTransform>();
            closeBtnRect.anchorMin = new Vector2(1f, 1f);
            closeBtnRect.anchorMax = new Vector2(1f, 1f);
            closeBtnRect.pivot = new Vector2(1f, 1f);
            closeBtnRect.anchoredPosition = new Vector2(-20f, -14f);
            closeBtnRect.sizeDelta = new Vector2(36f, 36f);

            Button closeBtn = closeBtnObj.GetComponent<Button>();
            MedievalUITheme.ApplyCloseButton(closeBtn);
            closeBtn.onClick.AddListener(Hide);

            // Column Headers
            GameObject headerObj = new GameObject("HeadersRow", typeof(RectTransform));
            headerObj.transform.SetParent(dialogCard.transform, false);
            RectTransform headerRect = headerObj.GetComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.anchoredPosition = new Vector2(0f, -54f);
            headerRect.sizeDelta = new Vector2(-44f, 24f);

            GameObject skillsH = new GameObject("SkillsHeader", typeof(RectTransform), typeof(TextMeshProUGUI));
            skillsH.transform.SetParent(headerObj.transform, false);
            RectTransform skillsHRect = skillsH.GetComponent<RectTransform>();
            skillsHRect.anchorMin = new Vector2(0f, 0f);
            skillsHRect.anchorMax = new Vector2(0.35f, 1f);
            skillsHRect.offsetMin = new Vector2(14f, 0f);
            skillsHRect.offsetMax = Vector2.zero;
            var sTxt = skillsH.GetComponent<TextMeshProUGUI>();
            sTxt.fontSize = 13.5f;
            sTxt.alignment = TextAlignmentOptions.MidlineLeft;
            sTxt.color = MedievalUITheme.InkMuted;
            sTxt.text = "<b>PRIMARY SKILLS</b>";
            sTxt.raycastTarget = false;

            GameObject abilitiesH = new GameObject("AbilitiesHeader", typeof(RectTransform), typeof(TextMeshProUGUI));
            abilitiesH.transform.SetParent(headerObj.transform, false);
            RectTransform abilitiesHRect = abilitiesH.GetComponent<RectTransform>();
            abilitiesHRect.anchorMin = new Vector2(0.38f, 0f);
            abilitiesHRect.anchorMax = new Vector2(1f, 1f);
            abilitiesHRect.offsetMin = Vector2.zero;
            abilitiesHRect.offsetMax = Vector2.zero;
            var aTxt = abilitiesH.GetComponent<TextMeshProUGUI>();
            aTxt.fontSize = 13.5f;
            aTxt.alignment = TextAlignmentOptions.MidlineLeft;
            aTxt.color = MedievalUITheme.InkMuted;
            aTxt.text = "<b>UNLOCKED ABILITIES & PERKS</b>";
            aTxt.raycastTarget = false;

            // 5 Skill Rows Container inside Inner Well
            GameObject wellObj = new GameObject("RowsWell", typeof(RectTransform), typeof(Image));
            wellObj.transform.SetParent(dialogCard.transform, false);
            RectTransform wRect = wellObj.GetComponent<RectTransform>();
            wRect.anchorMin = Vector2.zero;
            wRect.anchorMax = Vector2.one;
            wRect.offsetMin = new Vector2(20f, 68f);
            wRect.offsetMax = new Vector2(-20f, -80f);
            MedievalUITheme.ApplyInnerWell(wellObj.GetComponent<Image>());

            GameObject containerObj = new GameObject("RowsContainer", typeof(RectTransform), typeof(VerticalLayoutGroup));
            containerObj.transform.SetParent(wellObj.transform, false);
            RectTransform containerRect = containerObj.GetComponent<RectTransform>();
            containerRect.anchorMin = Vector2.zero;
            containerRect.anchorMax = Vector2.one;
            containerRect.offsetMin = new Vector2(8f, 8f);
            containerRect.offsetMax = new Vector2(-8f, -8f);

            VerticalLayoutGroup vgroup = containerObj.GetComponent<VerticalLayoutGroup>();
            vgroup.spacing = 7f;
            vgroup.childControlWidth = true;
            vgroup.childControlHeight = true;
            vgroup.childForceExpandWidth = true;
            vgroup.childForceExpandHeight = true;
            _rowsContainer = containerObj.transform;

            // Bottom Tooltip Banner (Dark-Iron)
            _tooltipObj = new GameObject("TooltipBanner", typeof(RectTransform), typeof(Image));
            _tooltipObj.transform.SetParent(dialogCard.transform, false);
            RectTransform tooltipRect = _tooltipObj.GetComponent<RectTransform>();
            tooltipRect.anchorMin = new Vector2(0f, 0f);
            tooltipRect.anchorMax = new Vector2(1f, 0f);
            tooltipRect.pivot = new Vector2(0.5f, 0f);
            tooltipRect.anchoredPosition = new Vector2(0f, 16f);
            tooltipRect.sizeDelta = new Vector2(-40f, 44f);
            MedievalUITheme.ApplyIronPanel(_tooltipObj.GetComponent<Image>());

            GameObject tooltipTextObj = new GameObject("TooltipText", typeof(RectTransform), typeof(TextMeshProUGUI));
            tooltipTextObj.transform.SetParent(_tooltipObj.transform, false);
            RectTransform tooltipTextRect = tooltipTextObj.GetComponent<RectTransform>();
            tooltipTextRect.anchorMin = Vector2.zero;
            tooltipTextRect.anchorMax = Vector2.one;
            tooltipTextRect.offsetMin = new Vector2(14f, 4f);
            tooltipTextRect.offsetMax = new Vector2(-14f, -4f);

            _tooltipText = tooltipTextObj.GetComponent<TextMeshProUGUI>();
            _tooltipText.fontSize = 12f;
            _tooltipText.alignment = TextAlignmentOptions.MidlineLeft;
            _tooltipText.color = MedievalUITheme.IvoryLight;
            _tooltipText.textWrappingMode = TextWrappingModes.Normal;
            _tooltipText.raycastTarget = false;

            _tooltipObj.SetActive(false);
            _panel.SetActive(false);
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
