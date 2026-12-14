using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using HommClone.World;
using HommClone.Network;

namespace HommClone.UI
{
    /// <summary>
    /// In-game adventure map HUD MENU badge (tucked cleanly beside the ornate bottom-right radial wheel)
    /// and themed Dark-Iron & Tarnished-Bronze Pause/Save/Load/Settings modal.
    /// </summary>
    public class WorldInGameMenuUI : MonoBehaviour
    {
        public static WorldInGameMenuUI Instance { get; private set; }

        private GameObject _canvasObj;
        private GameObject _menuButtonObj;
        private GameObject _modalPanelObj;
        private GameObject _customSaveModalObj;
        private TMP_InputField _saveNameInputField;
        private GameObject _saveMapModalObj;
        private TMP_InputField _mapNameInputField;
        private GameObject _savesSubPanelObj;
        private Transform _saveListContent;
        private TextMeshProUGUI _noSavesText;

        private bool _isMenuOpen = false;
        private bool _hudVisible = true;

        public bool IsMenuOpen =>
            _isMenuOpen ||
            (_modalPanelObj != null && _modalPanelObj.activeSelf) ||
            (_customSaveModalObj != null && _customSaveModalObj.activeSelf) ||
            (_saveMapModalObj != null && _saveMapModalObj.activeSelf) ||
            (_savesSubPanelObj != null && _savesSubPanelObj.activeSelf);

        public void SetHudVisible(bool visible)
        {
            _hudVisible = visible;
            if (!visible)
            {
                CloseMenu();
            }
            if (_menuButtonObj != null)
            {
                _menuButtonObj.SetActive(visible);
            }
        }

        public static WorldInGameMenuUI GetOrCreateInstance()
        {
            if (Instance == null)
            {
                Instance = FindFirstObjectByType<WorldInGameMenuUI>();
                if (Instance == null)
                {
                    GameObject go = new GameObject("WorldInGameMenuUI");
                    Instance = go.AddComponent<WorldInGameMenuUI>();
                }
            }
            return Instance;
        }

        private void Awake()
        {
            if (Instance == null) Instance = this;
            else if (Instance != this) { Destroy(gameObject); return; }
        }

        private void Start()
        {
            CreateMenuUI();
        }

        private void Update()
        {
            if (!_hudVisible || (Towns.UI.TownScreenUI.Instance != null && Towns.UI.TownScreenUI.Instance.IsOpen))
            {
                return;
            }

            // Guard #2: Never trigger World Pause Menu on the same frame Escape closes a Hero / Skill / Equipment / Chest / Level-Up modal
            if (MedievalUITheme.WasEscapeConsumedThisFrame ||
                (HeroCharacterSheetUI.Instance != null && HeroCharacterSheetUI.Instance.IsOpen) ||
                (AdventureSkillTreeUI.Instance != null && AdventureSkillTreeUI.Instance.IsOpen) ||
                (HeroSkillsAbilitiesUI.Instance != null && HeroSkillsAbilitiesUI.Instance.IsOpen) ||
                (HeroEquipmentUI.Instance != null && HeroEquipmentUI.Instance.IsOpen) ||
                (TreasureChestUI.Instance != null && TreasureChestUI.Instance.IsOpen) ||
                (HeroLevelUpUI.Instance != null && HeroLevelUpUI.Instance.IsOpen))
            {
                return;
            }

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (_customSaveModalObj != null && _customSaveModalObj.activeSelf)
                {
                    _customSaveModalObj.SetActive(false);
                    if (_modalPanelObj != null) _modalPanelObj.SetActive(true);
                }
                else if (_saveMapModalObj != null && _saveMapModalObj.activeSelf)
                {
                    _saveMapModalObj.SetActive(false);
                    if (_modalPanelObj != null) _modalPanelObj.SetActive(true);
                }
                else if (_savesSubPanelObj != null && _savesSubPanelObj.activeSelf)
                {
                    _savesSubPanelObj.SetActive(false);
                    if (_modalPanelObj != null) _modalPanelObj.SetActive(true);
                }
                else
                {
                    ToggleMenu();
                }
            }
        }

        public void ToggleMenu()
        {
            _isMenuOpen = !_isMenuOpen;
            if (_modalPanelObj != null) _modalPanelObj.SetActive(_isMenuOpen);
            if (_customSaveModalObj != null) _customSaveModalObj.SetActive(false);
            if (_saveMapModalObj != null) _saveMapModalObj.SetActive(false);
            if (_savesSubPanelObj != null) _savesSubPanelObj.SetActive(false);
        }

        public void CloseMenu()
        {
            _isMenuOpen = false;
            if (_modalPanelObj != null) _modalPanelObj.SetActive(false);
            if (_customSaveModalObj != null) _customSaveModalObj.SetActive(false);
            if (_saveMapModalObj != null) _saveMapModalObj.SetActive(false);
            if (_savesSubPanelObj != null) _savesSubPanelObj.SetActive(false);
        }

        #region UI Construction
        private void CreateMenuUI()
        {
            if (_canvasObj != null) return;

            _canvasObj = new GameObject("InGameMenu_Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Canvas canvas = _canvasObj.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            MedievalUITheme.ConfigureCanvasScaler(_canvasObj.GetComponent<CanvasScaler>());

            // 1. Compact Dark-Iron/Bronze MENU Badge tucked neatly to the LEFT of the bottom-right radial wheel
            // Radial wheel spans X [-360..-10]; docking MENU (126x40) at X -385 leaves ~25px clean gap with zero overlap.
            _menuButtonObj = CreateUIElement("Btn_OpenMenuHUD", _canvasObj.transform);
            var btnRect = _menuButtonObj.GetComponent<RectTransform>();
            btnRect.anchorMin = new Vector2(1f, 0f);
            btnRect.anchorMax = new Vector2(1f, 0f);
            btnRect.pivot = new Vector2(1f, 0f);
            btnRect.anchoredPosition = new Vector2(-385f, 18f);
            btnRect.sizeDelta = new Vector2(126f, 40f);

            _menuButtonObj.AddComponent<Image>();
            var hudBtn = _menuButtonObj.AddComponent<Button>();
            hudBtn.onClick.AddListener(ToggleMenu);

            var sh = _menuButtonObj.AddComponent<Shadow>();
            sh.effectColor = new Color(0f, 0f, 0f, 0.72f);
            sh.effectDistance = new Vector2(2f, -3f);

            var btnText = CreateText("Label", _menuButtonObj.transform, "<b>MENU</b>", 15.5f, Vector2.zero, btnRect.sizeDelta);
            btnText.alignment = TextAlignmentOptions.Center;

            MedievalUITheme.ApplyIronButton(hudBtn, btnText);
            MedievalUITheme.AttachButtonLeftIcon(hudBtn, MedievalUITheme.IconMenu, 20f, 12f);
            _menuButtonObj.SetActive(_hudVisible);

            // 2. Main In-Game Menu Modal (Dim backdrop + Dark-Iron & Bronze Center Card)
            _modalPanelObj = CreateUIElement("InGameMenuModal", _canvasObj.transform);
            var modalRect = _modalPanelObj.GetComponent<RectTransform>();
            modalRect.anchorMin = Vector2.zero;
            modalRect.anchorMax = Vector2.one;
            modalRect.sizeDelta = Vector2.zero;

            var backdropImg = _modalPanelObj.AddComponent<Image>();
            backdropImg.color = new Color(0.03f, 0.02f, 0.02f, 0.76f);

            GameObject cardObj = CreateUIElement("Card", _modalPanelObj.transform);
            var cardRect = cardObj.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.sizeDelta = new Vector2(460f, 622f);
            MedievalUITheme.ApplyIronPanel(cardObj.AddComponent<Image>());

            var vLayout = cardObj.AddComponent<VerticalLayoutGroup>();
            vLayout.padding = new RectOffset(34, 34, 28, 28);
            vLayout.spacing = 10f;
            vLayout.childAlignment = TextAnchor.MiddleCenter;
            vLayout.childControlHeight = true;
            vLayout.childControlWidth = true;
            vLayout.childForceExpandHeight = false;
            vLayout.childForceExpandWidth = true;

            var title = CreateText("Title", cardObj.transform, $"<b><color={MedievalUITheme.HexGold}>GAME MENU</color></b>", 26f, Vector2.zero, new Vector2(380f, 40f));
            title.alignment = TextAlignmentOptions.Center;
            var titleLayout = title.gameObject.AddComponent<LayoutElement>();
            titleLayout.minHeight = 40f;
            titleLayout.preferredHeight = 40f;

            MedievalUITheme.CreateOrnateDivider(cardObj.transform, 10f);

            CreateModalButton(cardObj.transform, "SAVE CAMPAIGN", OpenCustomSaveDialog, primary: true);
            CreateModalButton(cardObj.transform, "SAVE MAP", OpenSaveMapDialog);
            CreateModalButton(cardObj.transform, "QUICK SAVE (F5)", OnQuickSaveClicked);
            CreateModalButton(cardObj.transform, "LOAD SAVED GAME", OnOpenLoadBrowserClicked);
            CreateModalButton(cardObj.transform, "SETTINGS", OnSettingsClicked);
            CreateModalButton(cardObj.transform, "QUIT TO MAIN MENU", OnQuitToMainMenuClicked, destructive: true);
            CreateModalButton(cardObj.transform, "RESUME GAME", CloseMenu);

            // 3. Custom Save Name Modal
            CreateCustomSaveModal();

            // 3b. Save Clean Map Blueprint Modal
            CreateSaveMapModal();

            // 4. Saves Sub-Panel (Load & Delete Browser)
            CreateSavesSubPanel();

            _modalPanelObj.SetActive(false);
        }

        private void CreateCustomSaveModal()
        {
            _customSaveModalObj = CreateUIElement("CustomSaveModal", _canvasObj.transform);
            var rect = _customSaveModalObj.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;

            var bg = _customSaveModalObj.AddComponent<Image>();
            bg.color = new Color(0.03f, 0.02f, 0.02f, 0.80f);

            GameObject card = CreateUIElement("SaveCard", _customSaveModalObj.transform);
            var cRect = card.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(0.5f, 0.5f);
            cRect.anchorMax = new Vector2(0.5f, 0.5f);
            cRect.sizeDelta = new Vector2(540f, 350f);
            MedievalUITheme.ApplyIronPanel(card.AddComponent<Image>());

            var vLayout = card.AddComponent<VerticalLayoutGroup>();
            vLayout.padding = new RectOffset(34, 34, 28, 28);
            vLayout.spacing = 14f;
            vLayout.childAlignment = TextAnchor.MiddleCenter;
            vLayout.childControlHeight = false;
            vLayout.childControlWidth = true;

            var title = CreateText("Title", card.transform, $"<b><color={MedievalUITheme.HexGold}>SAVE CAMPAIGN</color></b>", 25f, Vector2.zero, new Vector2(460f, 38f));
            title.alignment = TextAlignmentOptions.Center;

            MedievalUITheme.CreateOrnateDivider(card.transform, 8f);

            var desc = CreateText("Desc", card.transform, $"<color={MedievalUITheme.HexMuted}>Enter a name for your saved chronicle:</color>", 15.5f, Vector2.zero, new Vector2(460f, 26f));
            desc.alignment = TextAlignmentOptions.Center;

            GameObject inputObj = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
            inputObj.name = "SaveNameInputField";
            inputObj.transform.SetParent(card.transform, false);
            var iRect = inputObj.GetComponent<RectTransform>();
            iRect.sizeDelta = new Vector2(460f, 48f);

            _saveNameInputField = inputObj.GetComponent<TMP_InputField>();
            _saveNameInputField.text = "Campaign_Save_1";
            _saveNameInputField.textComponent.fontSize = 18f;
            _saveNameInputField.textComponent.alignment = TextAlignmentOptions.MidlineLeft;
            MedievalUITheme.StyleInputField(_saveNameInputField);

            GameObject btnRow = CreateUIElement("BtnRow", card.transform);
            var rRect = btnRow.GetComponent<RectTransform>();
            rRect.sizeDelta = new Vector2(460f, 50f);
            var hLayout = btnRow.AddComponent<HorizontalLayoutGroup>();
            hLayout.spacing = 14f;
            hLayout.childAlignment = TextAnchor.MiddleCenter;
            hLayout.childControlWidth = true;
            hLayout.childControlHeight = true;
            hLayout.childForceExpandWidth = true;
            hLayout.childForceExpandHeight = true;

            // Save Confirm Button
            GameObject saveBtnObj = CreateUIElement("Btn_SaveConfirm", btnRow.transform);
            saveBtnObj.AddComponent<Image>();
            var sBtn = saveBtnObj.AddComponent<Button>();
            sBtn.onClick.AddListener(OnConfirmCustomSave);
            var sTxt = CreateText("Label", saveBtnObj.transform, "<b>SAVE NOW</b>", 17f, Vector2.zero, new Vector2(220f, 48f));
            sTxt.alignment = TextAlignmentOptions.Center;
            MedievalUITheme.ApplyIronButton(sBtn, sTxt, primaryAccent: true);

            // Cancel Button (clean ASCII "< CANCEL", zero missing-glyph boxes)
            GameObject cancelBtnObj = CreateUIElement("Btn_SaveCancel", btnRow.transform);
            cancelBtnObj.AddComponent<Image>();
            var cBtn = cancelBtnObj.AddComponent<Button>();
            cBtn.onClick.AddListener(() =>
            {
                _customSaveModalObj.SetActive(false);
                if (_modalPanelObj != null) _modalPanelObj.SetActive(true);
            });
            var cTxt = CreateText("Label", cancelBtnObj.transform, "<b>< CANCEL</b>", 17f, Vector2.zero, new Vector2(220f, 48f));
            cTxt.alignment = TextAlignmentOptions.Center;
            MedievalUITheme.ApplyIronButton(cBtn, cTxt);

            _customSaveModalObj.SetActive(false);
        }

        private void CreateSaveMapModal()
        {
            _saveMapModalObj = CreateUIElement("SaveMapModal", _canvasObj.transform);
            var rect = _saveMapModalObj.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;

            var bg = _saveMapModalObj.AddComponent<Image>();
            bg.color = new Color(0.03f, 0.02f, 0.02f, 0.80f);

            GameObject card = CreateUIElement("SaveMapCard", _saveMapModalObj.transform);
            var cRect = card.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(0.5f, 0.5f);
            cRect.anchorMax = new Vector2(0.5f, 0.5f);
            cRect.sizeDelta = new Vector2(540f, 360f);
            MedievalUITheme.ApplyIronPanel(card.AddComponent<Image>());

            var vLayout = card.AddComponent<VerticalLayoutGroup>();
            vLayout.padding = new RectOffset(34, 34, 28, 28);
            vLayout.spacing = 14f;
            vLayout.childAlignment = TextAnchor.MiddleCenter;
            vLayout.childControlHeight = false;
            vLayout.childControlWidth = true;

            var title = CreateText("Title", card.transform, $"<b><color={MedievalUITheme.HexGold}>SAVE MAP TO LIBRARY</color></b>", 24f, Vector2.zero, new Vector2(460f, 38f));
            title.alignment = TextAlignmentOptions.Center;

            MedievalUITheme.CreateOrnateDivider(card.transform, 8f);

            var desc = CreateText("Desc", card.transform, $"<color={MedievalUITheme.HexMuted}>Saves the clean initial map layout for replay from Main Menu:</color>", 15f, Vector2.zero, new Vector2(460f, 34f));
            desc.alignment = TextAlignmentOptions.Center;

            GameObject inputObj = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
            inputObj.name = "MapNameInputField";
            inputObj.transform.SetParent(card.transform, false);
            var iRect = inputObj.GetComponent<RectTransform>();
            iRect.sizeDelta = new Vector2(460f, 48f);

            _mapNameInputField = inputObj.GetComponent<TMP_InputField>();
            _mapNameInputField.text = "My_Realm_Map";
            _mapNameInputField.textComponent.fontSize = 18f;
            _mapNameInputField.textComponent.alignment = TextAlignmentOptions.MidlineLeft;
            MedievalUITheme.StyleInputField(_mapNameInputField);

            GameObject btnRow = CreateUIElement("BtnRow", card.transform);
            var rRect = btnRow.GetComponent<RectTransform>();
            rRect.sizeDelta = new Vector2(460f, 50f);
            var hLayout = btnRow.AddComponent<HorizontalLayoutGroup>();
            hLayout.spacing = 14f;
            hLayout.childAlignment = TextAnchor.MiddleCenter;
            hLayout.childControlWidth = true;
            hLayout.childControlHeight = true;
            hLayout.childForceExpandWidth = true;
            hLayout.childForceExpandHeight = true;

            GameObject saveBtnObj = CreateUIElement("Btn_SaveMapConfirm", btnRow.transform);
            saveBtnObj.GetComponent<RectTransform>().sizeDelta = new Vector2(220f, 48f);
            saveBtnObj.AddComponent<Image>();
            var sBtn = saveBtnObj.AddComponent<Button>();
            sBtn.onClick.AddListener(OnConfirmSaveMap);
            var sTxt = CreateText("Label", saveBtnObj.transform, "<b>SAVE MAP</b>", 17f, Vector2.zero, new Vector2(220f, 48f));
            sTxt.alignment = TextAlignmentOptions.Center;
            MedievalUITheme.ApplyIronButton(sBtn, sTxt, primaryAccent: true);

            GameObject cancelBtnObj = CreateUIElement("Btn_SaveMapCancel", btnRow.transform);
            cancelBtnObj.GetComponent<RectTransform>().sizeDelta = new Vector2(220f, 48f);
            cancelBtnObj.AddComponent<Image>();
            var cBtn = cancelBtnObj.AddComponent<Button>();
            cBtn.onClick.AddListener(() =>
            {
                _saveMapModalObj.SetActive(false);
                if (_modalPanelObj != null) _modalPanelObj.SetActive(true);
            });
            var cTxt = CreateText("Label", cancelBtnObj.transform, "<b>< CANCEL</b>", 17f, Vector2.zero, new Vector2(220f, 48f));
            cTxt.alignment = TextAlignmentOptions.Center;
            MedievalUITheme.ApplyIronButton(cBtn, cTxt);

            _saveMapModalObj.SetActive(false);
        }

        private void CreateSavesSubPanel()
        {
            _savesSubPanelObj = CreateUIElement("SavesSubPanel", _canvasObj.transform);
            var rect = _savesSubPanelObj.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;

            var bg = _savesSubPanelObj.AddComponent<Image>();
            bg.color = new Color(0.03f, 0.02f, 0.02f, 0.80f);

            GameObject card = CreateUIElement("LoadCard", _savesSubPanelObj.transform);
            var cRect = card.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(0.5f, 0.5f);
            cRect.anchorMax = new Vector2(0.5f, 0.5f);
            cRect.sizeDelta = new Vector2(720f, 580f);
            MedievalUITheme.ApplyIronPanel(card.AddComponent<Image>());

            var title = CreateText("Title", card.transform, $"<b><color={MedievalUITheme.HexGold}>LOAD SAVED CHRONICLE</color></b>", 25f, new Vector2(0f, 244f), new Vector2(620f, 42f));
            title.alignment = TextAlignmentOptions.Center;

            // Scrollable Inner Well Container with RectMask2D
            GameObject scrollWellObj = CreateUIElement("ScrollWell", card.transform);
            var swRect = scrollWellObj.GetComponent<RectTransform>();
            swRect.anchoredPosition = new Vector2(0f, 12f);
            swRect.sizeDelta = new Vector2(648f, 386f);
            MedievalUITheme.ApplyInnerWell(scrollWellObj.AddComponent<Image>());
            var scrollRect = scrollWellObj.AddComponent<ScrollRect>();
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Clamped;

            GameObject vpObj = CreateUIElement("Viewport", scrollWellObj.transform);
            var vpRect = vpObj.GetComponent<RectTransform>();
            vpRect.anchorMin = Vector2.zero;
            vpRect.anchorMax = Vector2.one;
            vpRect.offsetMin = new Vector2(6f, 6f);
            vpRect.offsetMax = new Vector2(-6f, -6f);
            vpObj.AddComponent<RectMask2D>();
            scrollRect.viewport = vpRect;

            GameObject contentObj = CreateUIElement("Content", vpObj.transform);
            var ctRect = contentObj.GetComponent<RectTransform>();
            ctRect.anchorMin = new Vector2(0f, 1f);
            ctRect.anchorMax = new Vector2(1f, 1f);
            ctRect.pivot = new Vector2(0.5f, 1f);
            ctRect.anchoredPosition = Vector2.zero;
            ctRect.sizeDelta = Vector2.zero;

            var vList = contentObj.AddComponent<VerticalLayoutGroup>();
            vList.padding = new RectOffset(6, 6, 6, 6);
            vList.spacing = 8f;
            vList.childAlignment = TextAnchor.UpperCenter;
            vList.childControlHeight = false;
            vList.childControlWidth = true;
            vList.childForceExpandWidth = true;

            var fitter = contentObj.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.content = ctRect;
            _saveListContent = contentObj.transform;

            _noSavesText = CreateText("NoSavesText", contentObj.transform, "No saved chronicles found.", 18f, Vector2.zero, new Vector2(500f, 45f));
            _noSavesText.alignment = TextAlignmentOptions.Center;
            _noSavesText.color = MedievalUITheme.IvoryMuted;

            var btnBack = CreateModalButton(card.transform, "< BACK TO MENU", () =>
            {
                if (_savesSubPanelObj != null) _savesSubPanelObj.SetActive(false);
                if (_modalPanelObj != null) _modalPanelObj.SetActive(true);
            });
            var bRect = btnBack.GetComponent<RectTransform>();
            bRect.anchoredPosition = new Vector2(0f, -236f);
            bRect.sizeDelta = new Vector2(260f, 48f);

            _savesSubPanelObj.SetActive(false);
        }

        private Button CreateModalButton(Transform parent, string label, UnityEngine.Events.UnityAction onClick, bool primary = false, bool destructive = false)
        {
            GameObject go = CreateUIElement($"Btn_{label.Replace(" ", "")}", parent);
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(390f, 50f);

            var layout = go.AddComponent<LayoutElement>();
            layout.minHeight = 50f;
            layout.preferredHeight = 50f;
            layout.flexibleHeight = 0f;

            go.AddComponent<Image>();
            var btn = go.AddComponent<Button>();
            btn.onClick.AddListener(onClick);

            var txt = CreateText("Label", go.transform, $"<b>{label}</b>", 17f, Vector2.zero, rect.sizeDelta);
            txt.alignment = TextAlignmentOptions.Center;

            MedievalUITheme.ApplyIronButton(btn, txt, primaryAccent: primary, destructiveAccent: destructive);
            return btn;
        }

        private static GameObject CreateUIElement(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            return go;
        }

        private static TextMeshProUGUI CreateText(string name, Transform parent, string content, float size, Vector2 pos, Vector2 dimensions)
        {
            GameObject go = CreateUIElement(name, parent);
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = pos;
            rect.sizeDelta = dimensions;
            var txt = go.AddComponent<TextMeshProUGUI>();
            txt.text = content;
            txt.fontSize = size;
            txt.color = MedievalUITheme.IvoryLight;
            txt.alignment = TextAlignmentOptions.MidlineLeft;
            txt.raycastTarget = false;
            return txt;
        }
        #endregion

        #region Actions
        private void OpenCustomSaveDialog()
        {
            if (_modalPanelObj != null) _modalPanelObj.SetActive(false);
            if (_customSaveModalObj == null) return;

            var gdm = GameDataManager.GetOrCreateInstance();
            int day = gdm != null ? gdm.currentDay : 1;
            string faction = gdm != null && gdm.player1Hero != null ? gdm.player1Hero.faction.ToString() : "Haven";

            if (_saveNameInputField != null)
            {
                _saveNameInputField.text = $"Campaign_Day{day}_{faction}";
            }

            _customSaveModalObj.SetActive(true);
        }

        private void OnConfirmCustomSave()
        {
            string saveName = _saveNameInputField != null ? _saveNameInputField.text.Trim() : "";
            if (string.IsNullOrEmpty(saveName))
            {
                saveName = "Campaign_Save";
            }

            foreach (char c in Path.GetInvalidFileNameChars())
            {
                saveName = saveName.Replace(c, '_');
            }

            bool saved = SaveSystem.SaveGame(saveName);
            if (saved)
            {
                WorldNotificationUI.ShowNotification("GAME SAVED", $"Campaign <b>'{saveName}'</b> saved successfully!", accentColor: MedievalUITheme.BronzeBright);
            }

            CloseMenu();
        }

        private void OpenSaveMapDialog()
        {
            if (_modalPanelObj != null) _modalPanelObj.SetActive(false);
            if (_saveMapModalObj == null) return;

            var gdm = GameDataManager.GetOrCreateInstance();
            WorldMapBlueprint bp = gdm != null ? gdm.cachedMapBlueprint : null;
            if (_mapNameInputField != null)
            {
                if (bp != null)
                {
                    string tierStr = WorldZoneGraphGenerator.GetSizeTierShortLabel(bp.sizeTier).Split(' ')[0];
                    string tplStr = bp.templateType == WorldMapTemplateType.FreeRoam ? "FreeRoam" : "Bordered";
                    _mapNameInputField.text = $"Realm_{tierStr}_{tplStr}_{bp.seed}";
                }
                else
                {
                    _mapNameInputField.text = "Saved_Realm_Map";
                }
            }

            _saveMapModalObj.SetActive(true);
        }

        private void OnConfirmSaveMap()
        {
            var gdm = GameDataManager.GetOrCreateInstance();
            WorldMapBlueprint bp = gdm != null ? gdm.cachedMapBlueprint : null;
            if (bp == null)
            {
                WorldNotificationUI.ShowNotification("SAVE MAP FAILED", "No active generated map blueprint found.", accentColor: new Color(0.95f, 0.35f, 0.35f));
                CloseMenu();
                return;
            }

            string mapName = _mapNameInputField != null ? _mapNameInputField.text.Trim() : "";
            bool ok = SavedMapLibrary.SaveMap(bp, mapName, out string savedId);
            if (ok)
            {
                string safeName = SavedMapLibrary.SanitizeDisplayName(mapName, savedId);
                WorldNotificationUI.ShowNotification(
                    "MAP SAVED TO LIBRARY",
                    $"<b>{safeName}</b> ({bp.width}x{bp.height} {WorldZoneGraphGenerator.GetTemplateDisplayName(bp.templateType)}) saved!",
                    accentColor: MedievalUITheme.BronzeBright
                );
            }
            else
            {
                WorldNotificationUI.ShowNotification("SAVE MAP FAILED", "Could not write map file to SavedMaps folder.", accentColor: new Color(0.95f, 0.35f, 0.35f));
            }

            CloseMenu();
        }

        private void OnQuickSaveClicked()
        {
            bool saved = SaveSystem.SaveGame("QuickSave");
            if (saved)
            {
                WorldNotificationUI.ShowNotification("QUICK SAVE CREATED", "<b>QuickSave</b> created! (Auto-clears when ending turn)", accentColor: MedievalUITheme.EmeraldBright);
            }
            CloseMenu();
        }

        private void OnOpenLoadBrowserClicked()
        {
            if (_modalPanelObj != null) _modalPanelObj.SetActive(false);
            if (_savesSubPanelObj == null) return;
            _savesSubPanelObj.SetActive(true);
            RefreshSaveList();
        }

        private void RefreshSaveList()
        {
            if (_saveListContent == null) return;

            var toRemove = new List<GameObject>();
            foreach (Transform child in _saveListContent)
            {
                if (_noSavesText != null && child.gameObject == _noSavesText.gameObject) continue;
                toRemove.Add(child.gameObject);
            }
            for (int i = 0; i < toRemove.Count; i++) Destroy(toRemove[i]);

            var saves = SaveSystem.GetAvailableSaves();
            if (saves.Count == 0)
            {
                if (_noSavesText != null) _noSavesText.gameObject.SetActive(true);
            }
            else
            {
                if (_noSavesText != null) _noSavesText.gameObject.SetActive(false);
                foreach (var s in saves)
                {
                    GameObject item = CreateUIElement($"SaveEntry_{s.saveName}", _saveListContent);
                    var iRect = item.GetComponent<RectTransform>();
                    iRect.sizeDelta = new Vector2(616f, 58f);

                    var iLayout = item.AddComponent<LayoutElement>();
                    iLayout.minHeight = 58f;
                    iLayout.preferredHeight = 58f;

                    MedievalUITheme.ApplyIronPanel(item.AddComponent<Image>());

                    bool isQuick = (s.saveName == "QuickSave" || s.fileName == "QuickSave");
                    string quickBadge = isQuick ? $" <color={MedievalUITheme.HexEmerald}>[QUICK SAVE]</color>" : "";

                    string safeName = MedievalUITheme.SanitizeAscii(s.saveName);
                    string safeP1 = MedievalUITheme.SanitizeAscii(s.p1HeroName);
                    string safeP2 = MedievalUITheme.SanitizeAscii(s.p2HeroName);
                    string safeTime = MedievalUITheme.SanitizeAscii(s.timestamp);

                    var label = CreateText(
                        "Info",
                        item.transform,
                        $"<color={MedievalUITheme.HexGold}><b>{safeName}</b></color>{quickBadge}\n<size=78%><color={MedievalUITheme.HexMuted}>Day {s.day} (W{s.week}/M{s.month}) | {safeP1} vs {safeP2} | {safeTime}</color></size>",
                        15f,
                        Vector2.zero,
                        Vector2.zero
                    );
                    var lblRect = label.GetComponent<RectTransform>();
                    lblRect.anchorMin = new Vector2(0f, 0f);
                    lblRect.anchorMax = new Vector2(1f, 1f);
                    lblRect.offsetMin = new Vector2(16f, 4f);
                    lblRect.offsetMax = new Vector2(-175f, -4f);
                    label.alignment = TextAlignmentOptions.MidlineLeft;

                    string sName = s.saveName;

                    // Load Button
                    GameObject loadBtnObj = CreateUIElement("Btn_LoadItem", item.transform);
                    var lRect = loadBtnObj.GetComponent<RectTransform>();
                    lRect.anchorMin = new Vector2(1f, 0.5f);
                    lRect.anchorMax = new Vector2(1f, 0.5f);
                    lRect.pivot = new Vector2(1f, 0.5f);
                    lRect.anchoredPosition = new Vector2(-72f, 0f);
                    lRect.sizeDelta = new Vector2(92f, 38f);
                    loadBtnObj.AddComponent<Image>();
                    var lBtn = loadBtnObj.AddComponent<Button>();
                    lBtn.onClick.AddListener(() =>
                    {
                        GameNetManager.Instance?.SetModeHotseat();
                        WorldNotificationUI.ShowNotification("LOADING...", $"Loading <b>{MedievalUITheme.SanitizeAscii(sName)}</b>...", accentColor: MedievalUITheme.GoldHighlight);
                        CloseMenu();
                        SaveSystem.LoadGame(sName);
                    });
                    var lTxt = CreateText("Label", loadBtnObj.transform, "<b>LOAD</b>", 14.5f, Vector2.zero, lRect.sizeDelta);
                    lTxt.alignment = TextAlignmentOptions.Center;
                    MedievalUITheme.ApplyIronButton(lBtn, lTxt, primaryAccent: true);

                    // Delete Button
                    GameObject delBtnObj = CreateUIElement("Btn_DeleteItem", item.transform);
                    var dRect = delBtnObj.GetComponent<RectTransform>();
                    dRect.anchorMin = new Vector2(1f, 0.5f);
                    dRect.anchorMax = new Vector2(1f, 0.5f);
                    dRect.pivot = new Vector2(1f, 0.5f);
                    dRect.anchoredPosition = new Vector2(-14f, 0f);
                    dRect.sizeDelta = new Vector2(50f, 38f);
                    delBtnObj.AddComponent<Image>();
                    var dBtn = delBtnObj.AddComponent<Button>();
                    dBtn.onClick.AddListener(() =>
                    {
                        SaveSystem.DeleteSave(sName);
                        RefreshSaveList();
                    });
                    var dTxt = CreateText("Label", delBtnObj.transform, "<b>DEL</b>", 13.5f, Vector2.zero, dRect.sizeDelta);
                    dTxt.alignment = TextAlignmentOptions.Center;
                    MedievalUITheme.ApplyIronButton(dBtn, dTxt, destructiveAccent: true);
                }
            }
        }

        private void OnSettingsClicked()
        {
            WorldNotificationUI.ShowNotification("SETTINGS", "Master Volume: 100% | Fullscreen: Enabled", accentColor: MedievalUITheme.BronzeBright);
        }

        private void OnQuitToMainMenuClicked()
        {
            Debug.Log("[WorldInGameMenuUI] Returning to MainMenuScene...");
            GameNetManager.Instance?.SetModeHotseat();
            SceneManager.LoadScene(0);
        }
        #endregion
    }
}
