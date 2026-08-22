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
    /// Authentic HoMM V Style Hero Skills & Abilities Sheet UI.
    /// Displays up to 5 Primary Skills owned by the Hero on the left, with arrows pointing to 3 Sub-Ability / Perk slots per skill.
    /// Shows unlocked perks in color, and available/locked perk slots with '?' boxes.
    /// Includes tooltips for full skill & perk descriptions.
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

        public void Show(HeroData hero)
        {
            if (_panel == null) BuildUI();
            _currentHero = hero;

            if (_titleText != null)
            {
                _titleText.text = $"<i><b>{hero.heroName}'s Skills & Abilities</b></i>";
            }

            RefreshRows();
            _panel.SetActive(true);
        }

        public void Hide()
        {
            if (_panel != null) _panel.SetActive(false);
            HideTooltip();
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
            List<SecondarySkillSlot> skills = _currentHero.secondarySkills != null ? _currentHero.secondarySkills : new List<SecondarySkillSlot>();

            // Up to 5 Primary Skill Rows
            for (int r = 0; r < 5; r++)
            {
                SecondarySkillSlot skillSlot = (r < skills.Count) ? skills[r] : null;
                CreateSkillRow(skillSlot, r);
            }
        }

        private void CreateSkillRow(SecondarySkillSlot skillSlot, int rowIndex)
        {
            GameObject rowObj = new GameObject($"Row_{rowIndex}");
            rowObj.transform.SetParent(_rowsContainer, false);

            LayoutElement rowLayout = rowObj.AddComponent<LayoutElement>();
            rowLayout.minHeight = 74f;
            rowLayout.preferredHeight = 74f;

            Image rowBg = rowObj.AddComponent<Image>();
            rowBg.color = new Color(0.12f, 0.10f, 0.08f, 0.9f);

            Outline rowOutline = rowObj.AddComponent<Outline>();
            rowOutline.effectColor = new Color(0.5f, 0.4f, 0.2f, 0.6f);

            // Left Side: Primary Skill Frame (62x62 px)
            GameObject skillFrameObj = new GameObject("PrimarySkillFrame");
            skillFrameObj.transform.SetParent(rowObj.transform, false);
            RectTransform skillFrameRect = skillFrameObj.AddComponent<RectTransform>();
            skillFrameRect.anchorMin = new Vector2(0f, 0.5f);
            skillFrameRect.anchorMax = new Vector2(0f, 0.5f);
            skillFrameRect.pivot = new Vector2(0f, 0.5f);
            skillFrameRect.anchoredPosition = new Vector2(16f, 0f);
            skillFrameRect.sizeDelta = new Vector2(62f, 62f);

            Image skillFrameBg = skillFrameObj.AddComponent<Image>();
            skillFrameBg.color = skillSlot != null ? new Color(0.2f, 0.16f, 0.1f, 1f) : new Color(0.08f, 0.07f, 0.06f, 0.8f);

            Outline skillBorder = skillFrameObj.AddComponent<Outline>();
            skillBorder.effectColor = skillSlot != null ? new Color(0.9f, 0.75f, 0.3f) : new Color(0.4f, 0.35f, 0.25f, 0.5f);
            skillBorder.effectDistance = new Vector2(1.5f, 1.5f);

            if (skillSlot != null)
            {
                // Initials / Rank badge
                GameObject txtObj = new GameObject("SkillText");
                txtObj.transform.SetParent(skillFrameObj.transform, false);
                RectTransform txtRect = txtObj.AddComponent<RectTransform>();
                txtRect.anchorMin = Vector2.zero;
                txtRect.anchorMax = Vector2.one;
                txtRect.sizeDelta = Vector2.zero;

                TextMeshProUGUI txt = txtObj.AddComponent<TextMeshProUGUI>();
                txt.fontSize = 11.5f;
                txt.alignment = TextAlignmentOptions.Center;
                txt.color = Color.white;
                txt.text = $"<b><color=#FFE082>{skillSlot.rank}</color></b>\n<size=80%>{skillSlot.type}</size>";

                // Hover Button for Tooltip
                Button skillBtn = skillFrameObj.AddComponent<Button>();
                skillBtn.onClick.AddListener(() =>
                {
                    ShowTooltip($"<b>{skillSlot.GetDisplayName()}</b>\n\n{skillSlot.GetDescription()}");
                });
            }
            else
            {
                GameObject emptyObj = new GameObject("EmptyLabel");
                emptyObj.transform.SetParent(skillFrameObj.transform, false);
                RectTransform emptyRect = emptyObj.AddComponent<RectTransform>();
                emptyRect.anchorMin = Vector2.zero;
                emptyRect.anchorMax = Vector2.one;

                TextMeshProUGUI emptyTxt = emptyObj.AddComponent<TextMeshProUGUI>();
                emptyTxt.fontSize = 18;
                emptyTxt.alignment = TextAlignmentOptions.Center;
                emptyTxt.color = new Color(0.4f, 0.35f, 0.3f, 0.5f);
                emptyTxt.text = "<b>+</b>";
            }

            // Middle: Arrow Indicator (->)
            GameObject arrowObj = new GameObject("Arrow");
            arrowObj.transform.SetParent(rowObj.transform, false);
            RectTransform arrowRect = arrowObj.AddComponent<RectTransform>();
            arrowRect.anchorMin = new Vector2(0f, 0.5f);
            arrowRect.anchorMax = new Vector2(0f, 0.5f);
            arrowRect.pivot = new Vector2(0.5f, 0.5f);
            arrowRect.anchoredPosition = new Vector2(105f, 0f);
            arrowRect.sizeDelta = new Vector2(30f, 30f);

            TextMeshProUGUI arrowTxt = arrowObj.AddComponent<TextMeshProUGUI>();
            arrowTxt.fontSize = 20;
            arrowTxt.alignment = TextAlignmentOptions.Center;
            arrowTxt.color = skillSlot != null ? new Color(0.85f, 0.70f, 0.3f) : new Color(0.35f, 0.3f, 0.25f);
            arrowTxt.text = "<b>➔</b>";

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
                GameObject perkSlotObj = new GameObject($"PerkSlot_{pIndex}");
                perkSlotObj.transform.SetParent(rowObj.transform, false);
                RectTransform perkSlotRect = perkSlotObj.AddComponent<RectTransform>();
                perkSlotRect.anchorMin = new Vector2(0f, 0.5f);
                perkSlotRect.anchorMax = new Vector2(0f, 0.5f);
                perkSlotRect.pivot = new Vector2(0f, 0.5f);
                perkSlotRect.anchoredPosition = new Vector2(140f + (pIndex * 85f), 0f);
                perkSlotRect.sizeDelta = new Vector2(75f, 58f);

                Image perkSlotBg = perkSlotObj.AddComponent<Image>();

                Outline perkBorder = perkSlotObj.AddComponent<Outline>();
                perkBorder.effectDistance = new Vector2(1.5f, 1.5f);

                HeroPerk perk = (pIndex < unlockedPerksForSkill.Count) ? unlockedPerksForSkill[pIndex] : null;

                if (perk != null)
                {
                    // Unlocked Perk!
                    perkSlotBg.color = new Color(0.24f, 0.18f, 0.1f, 1f);
                    perkBorder.effectColor = new Color(1f, 0.85f, 0.2f);

                    GameObject pTxtObj = new GameObject("PerkText");
                    pTxtObj.transform.SetParent(perkSlotObj.transform, false);
                    RectTransform pTxtRect = pTxtObj.AddComponent<RectTransform>();
                    pTxtRect.anchorMin = Vector2.zero;
                    pTxtRect.anchorMax = Vector2.one;
                    pTxtRect.sizeDelta = Vector2.zero;

                    TextMeshProUGUI pTxt = pTxtObj.AddComponent<TextMeshProUGUI>();
                    pTxt.fontSize = 11;
                    pTxt.alignment = TextAlignmentOptions.Center;
                    pTxt.color = Color.white;
                    pTxt.textWrappingMode = TextWrappingModes.Normal;
                    pTxt.text = $"<b><color=#FFD54F>{perk.PerkName}</color></b>";

                    Button perkBtn = perkSlotObj.AddComponent<Button>();
                    perkBtn.onClick.AddListener(() =>
                    {
                        ShowTooltip($"<b><color=#FFD54F>{perk.PerkName}</color></b> [{skillSlot.type} Perk]\n\n{perk.Description}");
                    });
                }
                else
                {
                    // Locked / Available slot ('?' box)
                    bool isSlotUnlockedByRank = (skillSlot != null && (int)skillSlot.rank >= (pIndex + 1));
                    perkSlotBg.color = isSlotUnlockedByRank ? new Color(0.1f, 0.08f, 0.06f, 0.9f) : new Color(0.06f, 0.05f, 0.04f, 0.6f);
                    perkBorder.effectColor = isSlotUnlockedByRank ? new Color(0.6f, 0.5f, 0.3f, 0.7f) : new Color(0.3f, 0.25f, 0.2f, 0.4f);

                    GameObject qObj = new GameObject("QuestionMark");
                    qObj.transform.SetParent(perkSlotObj.transform, false);
                    RectTransform qRect = qObj.AddComponent<RectTransform>();
                    qRect.anchorMin = Vector2.zero;
                    qRect.anchorMax = Vector2.one;

                    TextMeshProUGUI qTxt = qObj.AddComponent<TextMeshProUGUI>();
                    qTxt.fontSize = 20;
                    qTxt.alignment = TextAlignmentOptions.Center;
                    qTxt.color = isSlotUnlockedByRank ? new Color(0.85f, 0.70f, 0.3f, 0.7f) : new Color(0.4f, 0.35f, 0.3f, 0.4f);
                    qTxt.text = "<b>?</b>";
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

            _canvasObj = new GameObject("HeroSkillsAbilities_Canvas");
            _canvasObj.transform.SetParent(transform, false);

            Canvas canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 96;
            _canvasObj.AddComponent<CanvasScaler>();
            _canvasObj.AddComponent<GraphicRaycaster>();

            // Main Parchment Panel
            _panel = new GameObject("SkillsAbilitiesPanel");
            _panel.transform.SetParent(_canvasObj.transform, false);

            RectTransform panelRect = _panel.AddComponent<RectTransform>();
            panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            panelRect.pivot = new Vector2(0.5f, 0.5f);
            panelRect.sizeDelta = new Vector2(700f, 540f);

            Image panelBg = _panel.AddComponent<Image>();
            panelBg.color = new Color(0.16f, 0.13f, 0.10f, 0.98f);

            Outline panelBorder = _panel.AddComponent<Outline>();
            panelBorder.effectColor = new Color(0.85f, 0.70f, 0.3f);
            panelBorder.effectDistance = new Vector2(3f, 3f);

            // Title
            GameObject titleObj = new GameObject("TitleText");
            titleObj.transform.SetParent(_panel.transform, false);
            RectTransform titleRect = titleObj.AddComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -14f);
            titleRect.sizeDelta = new Vector2(0f, 32f);

            _titleText = titleObj.AddComponent<TextMeshProUGUI>();
            _titleText.fontSize = 20;
            _titleText.alignment = TextAlignmentOptions.Center;
            _titleText.color = new Color(1f, 0.85f, 0.35f);

            // Headers ("Skills" and "Abilities")
            GameObject headerObj = new GameObject("HeadersRow");
            headerObj.transform.SetParent(_panel.transform, false);
            RectTransform headerRect = headerObj.AddComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(0f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(0.5f, 1f);
            headerRect.anchoredPosition = new Vector2(0f, -50f);
            headerRect.sizeDelta = new Vector2(-40f, 26f);

            GameObject skillsH = new GameObject("SkillsHeader");
            skillsH.transform.SetParent(headerObj.transform, false);
            RectTransform skillsHRect = skillsH.AddComponent<RectTransform>();
            skillsHRect.anchorMin = new Vector2(0f, 0f);
            skillsHRect.anchorMax = new Vector2(0.2f, 1f);
            TextMeshProUGUI sTxt = skillsH.AddComponent<TextMeshProUGUI>();
            sTxt.fontSize = 15;
            sTxt.alignment = TextAlignmentOptions.Left;
            sTxt.color = new Color(1f, 0.85f, 0.35f);
            sTxt.text = "<i><b>Skills</b></i>";

            GameObject abilitiesH = new GameObject("AbilitiesHeader");
            abilitiesH.transform.SetParent(headerObj.transform, false);
            RectTransform abilitiesHRect = abilitiesH.AddComponent<RectTransform>();
            abilitiesHRect.anchorMin = new Vector2(0.25f, 0f);
            abilitiesHRect.anchorMax = new Vector2(1f, 1f);
            TextMeshProUGUI aTxt = abilitiesH.AddComponent<TextMeshProUGUI>();
            aTxt.fontSize = 15;
            aTxt.alignment = TextAlignmentOptions.Left;
            aTxt.color = new Color(1f, 0.85f, 0.35f);
            aTxt.text = "<i><b>Abilities</b></i>";

            // 5 Skill Rows Container
            GameObject containerObj = new GameObject("RowsContainer");
            containerObj.transform.SetParent(_panel.transform, false);
            RectTransform containerRect = containerObj.AddComponent<RectTransform>();
            containerRect.anchorMin = Vector2.zero;
            containerRect.anchorMax = Vector2.one;
            containerRect.offsetMin = new Vector2(20f, 50f);
            containerRect.offsetMax = new Vector2(-20f, -80f);

            VerticalLayoutGroup vgroup = containerObj.AddComponent<VerticalLayoutGroup>();
            vgroup.spacing = 8f;
            vgroup.childControlWidth = true;
            vgroup.childControlHeight = true;
            _rowsContainer = containerObj.transform;

            // Close Button (Top-Right)
            GameObject closeBtnObj = new GameObject("CloseButton");
            closeBtnObj.transform.SetParent(_panel.transform, false);
            RectTransform closeBtnRect = closeBtnObj.AddComponent<RectTransform>();
            closeBtnRect.anchorMin = new Vector2(1f, 1f);
            closeBtnRect.anchorMax = new Vector2(1f, 1f);
            closeBtnRect.pivot = new Vector2(1f, 1f);
            closeBtnRect.anchoredPosition = new Vector2(-12f, -12f);
            closeBtnRect.sizeDelta = new Vector2(30f, 30f);

            Image closeBg = closeBtnObj.AddComponent<Image>();
            closeBg.color = new Color(0.25f, 0.08f, 0.08f, 1f);

            Outline closeBorder = closeBtnObj.AddComponent<Outline>();
            closeBorder.effectColor = new Color(0.9f, 0.75f, 0.2f);
            closeBorder.effectDistance = new Vector2(1.5f, 1.5f);

            Button closeBtn = closeBtnObj.AddComponent<Button>();
            closeBtn.onClick.AddListener(Hide);

            GameObject closeTxtObj = new GameObject("CloseTxt");
            closeTxtObj.transform.SetParent(closeBtnObj.transform, false);
            RectTransform closeTxtRect = closeTxtObj.AddComponent<RectTransform>();
            closeTxtRect.anchorMin = Vector2.zero;
            closeTxtRect.anchorMax = Vector2.one;

            TextMeshProUGUI closeTxt = closeTxtObj.AddComponent<TextMeshProUGUI>();
            closeTxt.fontSize = 16;
            closeTxt.alignment = TextAlignmentOptions.Center;
            closeTxt.color = Color.white;
            closeTxt.text = "<b>X</b>";

            // Bottom Tooltip Banner
            _tooltipObj = new GameObject("TooltipBanner");
            _tooltipObj.transform.SetParent(_panel.transform, false);
            RectTransform tooltipRect = _tooltipObj.AddComponent<RectTransform>();
            tooltipRect.anchorMin = new Vector2(0f, 0f);
            tooltipRect.anchorMax = new Vector2(1f, 0f);
            tooltipRect.pivot = new Vector2(0.5f, 0f);
            tooltipRect.anchoredPosition = new Vector2(0f, 10f);
            tooltipRect.sizeDelta = new Vector2(-40f, 36f);

            Image tooltipBg = _tooltipObj.AddComponent<Image>();
            tooltipBg.color = new Color(0.08f, 0.07f, 0.05f, 0.95f);

            Outline tooltipBorder = _tooltipObj.AddComponent<Outline>();
            tooltipBorder.effectColor = new Color(0.6f, 0.5f, 0.2f, 0.8f);

            GameObject tooltipTextObj = new GameObject("TooltipText");
            tooltipTextObj.transform.SetParent(_tooltipObj.transform, false);
            RectTransform tooltipTextRect = tooltipTextObj.AddComponent<RectTransform>();
            tooltipTextRect.anchorMin = Vector2.zero;
            tooltipTextRect.anchorMax = Vector2.one;
            tooltipTextRect.offsetMin = new Vector2(10f, 2f);
            tooltipTextRect.offsetMax = new Vector2(-10f, -2f);

            _tooltipText = tooltipTextObj.AddComponent<TextMeshProUGUI>();
            _tooltipText.fontSize = 11.5f;
            _tooltipText.alignment = TextAlignmentOptions.MidlineLeft;
            _tooltipText.color = new Color(0.95f, 0.95f, 0.95f);
            _tooltipText.textWrappingMode = TextWrappingModes.Normal;

            _tooltipObj.SetActive(false);
            _panel.SetActive(false);
        }
    }
}
