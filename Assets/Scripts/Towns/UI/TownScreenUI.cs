using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using HommClone.Creatures;
using HommClone.World;

namespace HommClone.Towns.UI
{
    /// <summary>
    /// Master Town Screen orchestrator in Heroes of Might and Magic V style.
    /// Manages the 3D cinematic viewport, Garrison & Visiting Hero army bars,
    /// and the Bottom-Right Action Wheel.
    /// </summary>
    public class TownScreenUI : MonoBehaviour
    {
        public static TownScreenUI Instance { get; private set; }

        private GameObject _canvasObj;
        private GameObject _mainPanelObj;

        private TextMeshProUGUI _townTitleText;
        private TextMeshProUGUI _townFactionText;
        private TextMeshProUGUI _resourcesText;

        // Bottom Army Bars
        private Transform _garrisonSlotsContainer;
        private Transform _heroSlotsContainer;
        private GameObject _heroArmyRowObj;
        private TextMeshProUGUI _heroNameLabel;
        private Image _heroPortraitImg;

        // Sub-interfaces
        private TownBuildingTreeUI _buildingTreeUI;
        private TownRecruitmentUI _recruitmentUI;

        private TownData _activeTown;
        private HeroData _visitingHero;
        private List<TownData> _allPlayerTowns = new List<TownData>();
        private int _currentTownIndex = 0;

        public bool IsOpen => _canvasObj != null && _canvasObj.activeSelf;
        public TownData ActiveTown => _activeTown;

        public static TownScreenUI GetOrCreateInstance()
        {
            if (Instance == null)
            {
                var existing = FindFirstObjectByType<TownScreenUI>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject obj = new GameObject("TownScreenUI_Manager");
                    Instance = obj.AddComponent<TownScreenUI>();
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
            BuildUI();
            CloseTownScreen();
        }

        private void BuildUI()
        {
            if (_canvasObj != null) return;

            // Fullscreen Canvas
            _canvasObj = new GameObject("TownScreenCanvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            _canvasObj.transform.SetParent(transform, false);

            Canvas canvas = _canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 95; // Above World Map and all World HUDs

            CanvasScaler scaler = _canvasObj.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            // Main Background Panel (Cinematic Viewport Placeholder)
            _mainPanelObj = new GameObject("TownBackdrop", typeof(RectTransform), typeof(Image));
            _mainPanelObj.transform.SetParent(_canvasObj.transform, false);
            RectTransform pRect = _mainPanelObj.GetComponent<RectTransform>();
            pRect.anchorMin = Vector2.zero;
            pRect.anchorMax = Vector2.one;
            pRect.offsetMin = Vector2.zero;
            pRect.offsetMax = Vector2.zero;

            Image pImg = _mainPanelObj.GetComponent<Image>();
            pImg.color = new Color(0.08f, 0.08f, 0.12f, 0.95f); // Deep town atmosphere backdrop

            // Top Header Bar
            BuildTopHeader();

            // Bottom Army Exchange Bar (Garrison + Visiting Hero)
            BuildBottomArmyBars();

            // Bottom-Right Circular Action Wheel (HoMM V Style)
            BuildBottomRightActionWheel();

            // Instantiate Sub-UIs attached to this Canvas
            _buildingTreeUI = TownBuildingTreeUI.GetOrCreateInstance(_canvasObj.transform);
            _recruitmentUI = TownRecruitmentUI.GetOrCreateInstance(_canvasObj.transform);

            BuildTooltip();
        }

        private GameObject _tooltipObj;
        private TextMeshProUGUI _tooltipText;

        private void BuildTooltip()
        {
            _tooltipObj = new GameObject("TownTooltipPanel", typeof(RectTransform), typeof(Image));
            _tooltipObj.transform.SetParent(_canvasObj.transform, false);
            RectTransform tRect = _tooltipObj.GetComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.zero;
            tRect.pivot = new Vector2(0f, 1f);
            tRect.sizeDelta = new Vector2(200f, 120f);

            Image bg = _tooltipObj.GetComponent<Image>();
            bg.color = new Color(0.1f, 0.1f, 0.1f, 0.95f);

            Outline border = _tooltipObj.AddComponent<Outline>();
            border.effectColor = new Color(0.6f, 0.5f, 0.2f, 0.9f);
            border.effectDistance = new Vector2(1.5f, -1.5f);

            GameObject txtObj = new GameObject("TooltipText", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(_tooltipObj.transform, false);
            RectTransform txtRect = txtObj.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.offsetMin = new Vector2(10f, 10f);
            txtRect.offsetMax = new Vector2(-10f, -10f);

            _tooltipText = txtObj.GetComponent<TextMeshProUGUI>();
            _tooltipText.fontSize = 12f;
            _tooltipText.color = Color.white;
            _tooltipText.alignment = TextAlignmentOptions.TopLeft;
            _tooltipText.richText = true;

            _tooltipObj.SetActive(false);
        }

        public void ShowTooltip(Vector2 position, string content)
        {
            if (_tooltipObj == null) return;
            _tooltipText.text = content;
            _tooltipObj.SetActive(true);
            _tooltipObj.GetComponent<RectTransform>().position = position + new Vector2(20f, -20f);
        }

        public void HideTooltip()
        {
            if (_tooltipObj != null) _tooltipObj.SetActive(false);
        }

        private void BuildTopHeader()
        {
            GameObject headerObj = new GameObject("HeaderBar", typeof(RectTransform), typeof(Image));
            headerObj.transform.SetParent(_mainPanelObj.transform, false);
            RectTransform hRect = headerObj.GetComponent<RectTransform>();
            hRect.anchorMin = new Vector2(0f, 1f);
            hRect.anchorMax = new Vector2(1f, 1f);
            hRect.pivot = new Vector2(0.5f, 1f);
            hRect.sizeDelta = new Vector2(0f, 75f);
            hRect.anchoredPosition = Vector2.zero;

            Image hImg = headerObj.GetComponent<Image>();
            hImg.color = new Color(0.12f, 0.09f, 0.06f, 0.95f); // Dark gold-leather header

            Outline hBorder = headerObj.AddComponent<Outline>();
            hBorder.effectColor = new Color(0.85f, 0.7f, 0.3f, 0.95f);
            hBorder.effectDistance = new Vector2(0f, -3f);

            // Town Title & Level (Top Left)
            GameObject titleObj = new GameObject("TownTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(headerObj.transform, false);
            RectTransform tRect = titleObj.GetComponent<RectTransform>();
            tRect.anchorMin = new Vector2(0f, 0f);
            tRect.anchorMax = new Vector2(0.45f, 1f);
            tRect.offsetMin = new Vector2(30f, 0f);

            _townTitleText = titleObj.GetComponent<TextMeshProUGUI>();
            _townTitleText.fontSize = 22;
            _townTitleText.fontStyle = FontStyles.Bold;
            _townTitleText.alignment = TextAlignmentOptions.MidlineLeft;
            _townTitleText.color = new Color(1f, 0.9f, 0.5f);
            _townTitleText.text = "Haven Citadel <size=70%><color=#88FF88>(Town Level: 1)</color></size>";

            // Player Resources Display (Top Right)
            GameObject resObj = new GameObject("ResourcesText", typeof(RectTransform), typeof(TextMeshProUGUI));
            resObj.transform.SetParent(headerObj.transform, false);
            RectTransform rRect = resObj.GetComponent<RectTransform>();
            rRect.anchorMin = new Vector2(0.45f, 0f);
            rRect.anchorMax = new Vector2(1f, 1f);
            rRect.offsetMax = new Vector2(-30f, 0f);

            _resourcesText = resObj.GetComponent<TextMeshProUGUI>();
            _resourcesText.fontSize = 15;
            _resourcesText.alignment = TextAlignmentOptions.MidlineRight;
            _resourcesText.text = "<color=#FFD700><b>Gold:</b> 1000</color>   <color=#D2691E><b>Wood:</b> 20</color>   <color=#A9A9A9><b>Ore:</b> 20</color>   <color=#00FFFF><b>Gems:</b> 5</color>";
        }

        private void BuildBottomArmyBars()
        {
            GameObject bottomPanel = new GameObject("BottomArmyPanel", typeof(RectTransform), typeof(Image));
            bottomPanel.transform.SetParent(_mainPanelObj.transform, false);
            RectTransform bpRect = bottomPanel.GetComponent<RectTransform>();
            bpRect.anchorMin = new Vector2(0.18f, 0f);
            bpRect.anchorMax = new Vector2(0.72f, 0f);
            bpRect.pivot = new Vector2(0.5f, 0f);
            bpRect.sizeDelta = new Vector2(0f, 210f);
            bpRect.anchoredPosition = new Vector2(0f, 15f);

            Image bpImg = bottomPanel.GetComponent<Image>();
            bpImg.color = new Color(0.1f, 0.08f, 0.06f, 0.92f);

            Outline bpBorder = bottomPanel.AddComponent<Outline>();
            bpBorder.effectColor = new Color(0.65f, 0.55f, 0.35f, 0.9f);
            bpBorder.effectDistance = new Vector2(2f, 2f);

            // 1. Garrison Row (Top)
            GameObject gLabelObj = new GameObject("GarrisonLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            gLabelObj.transform.SetParent(bottomPanel.transform, false);
            RectTransform glRect = gLabelObj.GetComponent<RectTransform>();
            glRect.anchorMin = new Vector2(0f, 0.85f);
            glRect.anchorMax = new Vector2(1f, 1f);
            glRect.offsetMin = new Vector2(15f, 0f);
            glRect.offsetMax = Vector2.zero;
            var glTxt = gLabelObj.GetComponent<TextMeshProUGUI>();
            glTxt.text = "<color=#FFD700><b>🏰 Town Garrison Army</b></color>";
            glTxt.fontSize = 14f;
            glTxt.alignment = TextAlignmentOptions.MidlineLeft;

            GameObject gContainer = new GameObject("GarrisonSlots", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            gContainer.transform.SetParent(bottomPanel.transform, false);
            RectTransform gcRect = gContainer.GetComponent<RectTransform>();
            gcRect.anchorMin = new Vector2(0f, 0.52f);
            gcRect.anchorMax = new Vector2(1f, 0.85f);
            gcRect.offsetMin = new Vector2(10f, 0f);
            gcRect.offsetMax = new Vector2(-10f, 0f);

            var glLayout = gContainer.GetComponent<HorizontalLayoutGroup>();
            glLayout.spacing = 8f;
            glLayout.childControlHeight = true;
            glLayout.childControlWidth = true;
            glLayout.childForceExpandWidth = true;
            _garrisonSlotsContainer = gContainer.transform;

            // 2. Visiting Hero Row (Bottom)
            _heroArmyRowObj = new GameObject("HeroArmyRow", typeof(RectTransform));
            _heroArmyRowObj.transform.SetParent(bottomPanel.transform, false);
            RectTransform hrRect = _heroArmyRowObj.GetComponent<RectTransform>();
            hrRect.anchorMin = Vector2.zero;
            hrRect.anchorMax = new Vector2(1f, 0.5f);
            hrRect.offsetMin = Vector2.zero;
            hrRect.offsetMax = Vector2.zero;

            GameObject portraitObj = new GameObject("HeroPortrait", typeof(RectTransform), typeof(Image));
            portraitObj.transform.SetParent(_heroArmyRowObj.transform, false);
            RectTransform prRect = portraitObj.GetComponent<RectTransform>();
            prRect.anchorMin = new Vector2(0f, 0f);
            prRect.anchorMax = new Vector2(0f, 1f);
            prRect.offsetMin = new Vector2(10f, 10f);
            prRect.offsetMax = new Vector2(80f, -10f);
            _heroPortraitImg = portraitObj.GetComponent<Image>();
            _heroPortraitImg.preserveAspect = true;
            _heroPortraitImg.gameObject.SetActive(false);

            GameObject hLabelObj = new GameObject("HeroLabel", typeof(RectTransform), typeof(TextMeshProUGUI));
            hLabelObj.transform.SetParent(_heroArmyRowObj.transform, false);
            RectTransform hlRect = hLabelObj.GetComponent<RectTransform>();
            hlRect.anchorMin = new Vector2(0f, 0.70f);
            hlRect.anchorMax = new Vector2(1f, 1f);
            hlRect.offsetMin = new Vector2(90f, 0f);
            hlRect.offsetMax = Vector2.zero;
            _heroNameLabel = hLabelObj.GetComponent<TextMeshProUGUI>();
            _heroNameLabel.text = "<color=#88CCFF><b>⚔️ Visiting Hero Army</b></color>";
            _heroNameLabel.fontSize = 14f;
            _heroNameLabel.alignment = TextAlignmentOptions.MidlineLeft;

            GameObject hContainer = new GameObject("HeroSlots", typeof(RectTransform), typeof(HorizontalLayoutGroup));
            hContainer.transform.SetParent(_heroArmyRowObj.transform, false);
            RectTransform hcRect = hContainer.GetComponent<RectTransform>();
            hcRect.anchorMin = new Vector2(0f, 0.05f);
            hcRect.anchorMax = new Vector2(1f, 0.70f);
            hcRect.offsetMin = new Vector2(90f, 0f);
            hcRect.offsetMax = new Vector2(-10f, 0f);

            var hlLayout = hContainer.GetComponent<HorizontalLayoutGroup>();
            hlLayout.spacing = 8f;
            hlLayout.childControlHeight = true;
            hlLayout.childControlWidth = true;
            hlLayout.childForceExpandWidth = true;
            _heroSlotsContainer = hContainer.transform;
        }

        private void BuildBottomRightActionWheel()
        {
            GameObject wheelPanel = new GameObject("ActionWheelPanel", typeof(RectTransform), typeof(Image));
            wheelPanel.transform.SetParent(_mainPanelObj.transform, false);
            RectTransform wRect = wheelPanel.GetComponent<RectTransform>();
            wRect.anchorMin = new Vector2(1f, 0f);
            wRect.anchorMax = new Vector2(1f, 0f);
            wRect.pivot = new Vector2(1f, 0f);
            wRect.sizeDelta = new Vector2(280f, 280f);
            wRect.anchoredPosition = new Vector2(-25f, 25f);

            Image wImg = wheelPanel.GetComponent<Image>();
            wImg.color = new Color(0.12f, 0.10f, 0.08f, 0.95f);

            Outline wBorder = wheelPanel.AddComponent<Outline>();
            wBorder.effectColor = new Color(0.85f, 0.7f, 0.3f, 0.95f);
            wBorder.effectDistance = new Vector2(3f, -3f);

            // Action Buttons around the circular control wheel
            CreateWheelButton(wheelPanel.transform, "🔨 Build", "Toggle Building Upgrade Tree", new Vector2(-75f, 75f), () =>
            {
                if (_buildingTreeUI != null && _activeTown != null) _buildingTreeUI.Toggle(_activeTown);
            });

            CreateWheelButton(wheelPanel.transform, "🛡️ Recruit", "Open Creature Recruitment", new Vector2(75f, 75f), () =>
            {
                if (_recruitmentUI != null && _activeTown != null) _recruitmentUI.Show(_activeTown, _visitingHero);
            });

            CreateWheelButton(wheelPanel.transform, "◀ Prev", "Switch to Previous Town", new Vector2(-90f, -15f), () =>
            {
                SwitchTown(-1);
            });

            CreateWheelButton(wheelPanel.transform, "Next ▶", "Switch to Next Town", new Vector2(90f, -15f), () =>
            {
                SwitchTown(1);
            });

            // Center / Bottom Exit Town Button
            CreateWheelButton(wheelPanel.transform, "🚪 Exit Town", "Return to World Map", new Vector2(0f, -85f), () =>
            {
                CloseTownScreen();
            }, new Color(0.7f, 0.2f, 0.2f, 0.95f), new Vector2(160f, 38f));
        }

        private GameObject CreateWheelButton(Transform parent, string label, string tooltip, Vector2 pos, System.Action onClick, Color? customColor = null, Vector2? customSize = null)
        {
            GameObject btnObj = new GameObject($"Btn_{label}", typeof(RectTransform), typeof(Image), typeof(Button));
            btnObj.transform.SetParent(parent, false);

            RectTransform bRect = btnObj.GetComponent<RectTransform>();
            bRect.sizeDelta = customSize ?? new Vector2(100f, 44f);
            bRect.anchoredPosition = pos;

            Image bImg = btnObj.GetComponent<Image>();
            bImg.color = customColor ?? new Color(0.24f, 0.20f, 0.16f, 0.95f);

            Outline border = btnObj.AddComponent<Outline>();
            border.effectColor = new Color(0.75f, 0.65f, 0.4f, 0.95f);
            border.effectDistance = new Vector2(1.5f, -1.5f);

            GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
            txtObj.transform.SetParent(btnObj.transform, false);
            RectTransform tRect = txtObj.GetComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            tRect.offsetMin = Vector2.zero;
            tRect.offsetMax = Vector2.zero;

            TextMeshProUGUI txt = txtObj.GetComponent<TextMeshProUGUI>();
            txt.text = $"<b>{label}</b>";
            txt.fontSize = 13;
            txt.alignment = TextAlignmentOptions.Center;
            txt.color = Color.white;
            txt.raycastTarget = false;

            Button btn = btnObj.GetComponent<Button>();
            btn.onClick.AddListener(() =>
            {
                if (HommClone.Audio.AudioManager.Instance != null)
                {
                    HommClone.Audio.AudioManager.Instance.PlayButtonClickSound();
                }
                onClick?.Invoke();
            });

            return btnObj;
        }

        public void OpenTownScreen(TownData town, HeroData visitingHero = null)
        {
            _activeTown = town;
            _visitingHero = visitingHero;

            // Discover all player owned towns for quick cycling
            var manager = GameDataManager.GetOrCreateInstance();
            _allPlayerTowns.Clear();
            if (manager != null && manager.worldTowns != null)
            {
                _allPlayerTowns.AddRange(manager.worldTowns.FindAll(t => t != null && t.ownerPlayerIndex == town.ownerPlayerIndex));
            }
            if (!_allPlayerTowns.Contains(town)) _allPlayerTowns.Add(town);
            _currentTownIndex = Mathf.Max(0, _allPlayerTowns.IndexOf(town));

            _canvasObj.SetActive(true);
            HommClone.UI.ResourceBarUI.Instance?.SetVisible(false);
            RefreshScreen();

            // Automatically open Building Tree on entrance as featured in HoMM V!
            if (_buildingTreeUI != null)
            {
                _buildingTreeUI.Show(_activeTown);
            }
        }

        public void CloseTownScreen()
        {
            if (_canvasObj != null) _canvasObj.SetActive(false);
            if (_buildingTreeUI != null) _buildingTreeUI.Hide();
            if (_recruitmentUI != null) _recruitmentUI.Hide();
            HommClone.UI.ResourceBarUI.Instance?.SetVisible(true);
        }

        public void SwitchTown(int direction)
        {
            if (_allPlayerTowns == null || _allPlayerTowns.Count <= 1) return;

            _currentTownIndex = (_currentTownIndex + direction + _allPlayerTowns.Count) % _allPlayerTowns.Count;
            _activeTown = _allPlayerTowns[_currentTownIndex];

            RefreshScreen();
            if (_buildingTreeUI != null && _buildingTreeUI.IsVisible)
            {
                _buildingTreeUI.Show(_activeTown);
            }
        }

        public void RefreshScreen()
        {
            if (_activeTown == null) return;

            int lvl = _activeTown.GetTownLevel();
            _townTitleText.text = $"🏰 <b>{_activeTown.townName}</b> <size=70%><color=#88FF88>(Town Level: {lvl})</color></size>";

            var gdm = GameDataManager.GetOrCreateInstance();
            int ownerIndex = (_visitingHero != null && gdm != null) ? (_visitingHero == gdm.player2Hero ? 2 : 1) : (_activeTown != null ? _activeTown.ownerPlayerIndex : 1);
            var res = gdm?.GetResourcesForPlayer(ownerIndex);
            if (res != null)
            {
                string ownerTag = ownerIndex == 2 ? "<color=#FF6666>[P2]</color> " : "<color=#66CCFF>[P1]</color> ";
                _resourcesText.text = $"{ownerTag}💰 <color=#FFD700><b>{res.gold}</b> Gold</color>   🌲 <color=#D2691E><b>{res.wood}</b> Wood</color>   ⛏️ <color=#A9A9A9><b>{res.ore}</b> Ore</color>   💎 <color=#00FFFF><b>{res.gems}</b> Gems</color>";
            }

            // Render Garrison Army Slots
            RenderArmySlots(_garrisonSlotsContainer, _activeTown.garrisonArmy, isGarrison: true);

            // Render Visiting Hero Army Slots
            if (_visitingHero != null)
            {
                _heroArmyRowObj.SetActive(true);
                _heroNameLabel.text = $"<color=#88CCFF><b>⚔️ Visiting Hero: {_visitingHero.heroName}</b></color>";
                if (_heroPortraitImg != null)
                {
                    if (_visitingHero.heroPortrait != null)
                    {
                        _heroPortraitImg.sprite = _visitingHero.heroPortrait;
                        _heroPortraitImg.gameObject.SetActive(true);
                    }
                    else
                    {
                        _heroPortraitImg.gameObject.SetActive(false);
                    }
                }
                RenderArmySlots(_heroSlotsContainer, _visitingHero.army, isGarrison: false);
            }
            else
            {
                _heroArmyRowObj.SetActive(false);
            }
        }

        private void RenderArmySlots(Transform container, List<ArmySlot> army, bool isGarrison)
        {
            foreach (Transform child in container) Destroy(child.gameObject);

            for (int i = 0; i < 7; i++)
            {
                ArmySlot slot = (army != null && i < army.Count) ? army[i] : null;

                GameObject slotObj = new GameObject($"Slot_{i}", typeof(RectTransform), typeof(Image), typeof(Button));
                slotObj.transform.SetParent(container, false);

                RectTransform sRect = slotObj.GetComponent<RectTransform>();
                sRect.sizeDelta = new Vector2(50f, 40f);

                Image sImg = slotObj.GetComponent<Image>();
                sImg.color = (slot != null && slot.creatureData != null && slot.count > 0) ? new Color(0.2f, 0.25f, 0.2f, 0.95f) : new Color(0.15f, 0.15f, 0.15f, 0.6f);

                Outline sBorder = slotObj.AddComponent<Outline>();
                sBorder.effectColor = new Color(0.5f, 0.45f, 0.35f, 0.8f);
                sBorder.effectDistance = new Vector2(1f, -1f);

                GameObject txtObj = new GameObject("Text", typeof(RectTransform), typeof(TextMeshProUGUI));
                txtObj.transform.SetParent(slotObj.transform, false);
                RectTransform tRect = txtObj.GetComponent<RectTransform>();
                tRect.anchorMin = Vector2.zero;
                tRect.anchorMax = Vector2.one;
                tRect.offsetMin = Vector2.zero;
                tRect.offsetMax = Vector2.zero;

                TextMeshProUGUI txt = txtObj.GetComponent<TextMeshProUGUI>();
                txt.fontSize = 10;
                txt.alignment = TextAlignmentOptions.Center;
                txt.raycastTarget = false;

                if (slot != null && slot.creatureData != null && slot.count > 0)
                {
                    string shortName = slot.creatureData.CreatureName.Length > 8 ? slot.creatureData.CreatureName.Substring(0, 6) + ".." : slot.creatureData.CreatureName;
                    txt.text = $"<b>{shortName}</b>\n<color=#FFD700>x{slot.count}</color>";
                }
                else
                {
                    txt.text = "<color=#666666><i>Empty</i></color>";
                }

                int slotIdx = i;
                Button slotBtn = slotObj.GetComponent<Button>();
                slotBtn.onClick.AddListener(() =>
                {
                    OnArmySlotClicked(slotIdx, isGarrison);
                });

                // Right Click Tooltip Trigger
                UnityEngine.EventSystems.EventTrigger trigger = slotObj.AddComponent<UnityEngine.EventSystems.EventTrigger>();

                UnityEngine.EventSystems.EventTrigger.Entry pointerClick = new UnityEngine.EventSystems.EventTrigger.Entry();
                pointerClick.eventID = UnityEngine.EventSystems.EventTriggerType.PointerClick;
                pointerClick.callback.AddListener((data) =>
                {
                    UnityEngine.EventSystems.PointerEventData pData = (UnityEngine.EventSystems.PointerEventData)data;
                    if (pData.button == UnityEngine.EventSystems.PointerEventData.InputButton.Right)
                    {
                        if (slot != null && slot.creatureData != null && slot.count > 0)
                        {
                            var c = slot.creatureData;
                            string abText = (c.Abilities != null && c.Abilities.Count > 0) 
                                ? string.Join(", ", c.Abilities.ConvertAll(a => a != null ? a.AbilityName : "")) 
                                : "None";

                            string info = $"<b><color=#FFD700>{c.CreatureName}</color></b> (x{slot.count})\n" +
                                          $"<size=11>Atk: <b>{c.Attack}</b> | Def: <b>{c.Defense}</b> | HP: <b>{c.MaxHealth}</b>\n" +
                                          $"Dmg: <b>{c.MinDamage}-{c.MaxDamage}</b> | Spd: <b>{c.Speed}</b> | Init: <b>{c.Initiative}</b>\n\n" +
                                          $"<b>Abilities:</b> <color=#88CCFF>{abText}</color></size>";
                            ShowTooltip(slotObj.GetComponent<RectTransform>().position, info);
                        }
                    }
                });
                trigger.triggers.Add(pointerClick);

                UnityEngine.EventSystems.EventTrigger.Entry pointerExit = new UnityEngine.EventSystems.EventTrigger.Entry();
                pointerExit.eventID = UnityEngine.EventSystems.EventTriggerType.PointerExit;
                pointerExit.callback.AddListener((data) => { HideTooltip(); });
                trigger.triggers.Add(pointerExit);

            }
        }

        private int _selectedTransferSlotIndex = -1;
        private bool _selectedIsGarrison = false;

        private void OnArmySlotClicked(int slotIndex, bool isGarrison)
        {
            if (_visitingHero == null) return; // Need both garrison and visiting hero to transfer!

            if (_selectedTransferSlotIndex == -1)
            {
                // First selection
                _selectedTransferSlotIndex = slotIndex;
                _selectedIsGarrison = isGarrison;
                Debug.Log($"[TownScreenUI] Selected {(isGarrison ? "Garrison" : "Hero")} Slot {slotIndex} for transfer!");
            }
            else
            {
                // Second selection -> Swap or Transfer!
                List<ArmySlot> sourceArmy = _selectedIsGarrison ? _activeTown.garrisonArmy : _visitingHero.army;
                List<ArmySlot> destArmy = isGarrison ? _activeTown.garrisonArmy : _visitingHero.army;

                if (sourceArmy != null && destArmy != null && _selectedTransferSlotIndex < sourceArmy.Count && slotIndex < destArmy.Count)
                {
                    ArmySlot temp = sourceArmy[_selectedTransferSlotIndex];
                    sourceArmy[_selectedTransferSlotIndex] = destArmy[slotIndex];
                    destArmy[slotIndex] = temp;

                    Debug.Log($"[TownScreenUI] Transferred troops between {(_selectedIsGarrison ? "Garrison" : "Hero")} Slot {_selectedTransferSlotIndex} and {(isGarrison ? "Garrison" : "Hero")} Slot {slotIndex}!");
                }

                _selectedTransferSlotIndex = -1;
                RefreshScreen();
            }
        }
    }
}
