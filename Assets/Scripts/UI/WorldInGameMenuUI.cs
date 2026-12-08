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
    /// In-game adventure map HUD menu button and Pause/Save/Load/Settings modal.
    /// Accessible via the bottom-right HUD button or ESC key.
    /// Supports multiple named save files, temporary QuickSave, and save file deletion.
    /// </summary>
    public class WorldInGameMenuUI : MonoBehaviour
    {
        public static WorldInGameMenuUI Instance { get; private set; }

        private GameObject _canvasObj;
        private GameObject _menuButtonObj;
        private GameObject _modalPanelObj;
        private GameObject _customSaveModalObj;
        private TMP_InputField _saveNameInputField;
        private GameObject _savesSubPanelObj;
        private Transform _saveListContent;
        private TextMeshProUGUI _noSavesText;

        private bool _isMenuOpen = false;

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
            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (_customSaveModalObj != null && _customSaveModalObj.activeSelf)
                {
                    _customSaveModalObj.SetActive(false);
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
            if (_savesSubPanelObj != null) _savesSubPanelObj.SetActive(false);
        }

        public void CloseMenu()
        {
            _isMenuOpen = false;
            if (_modalPanelObj != null) _modalPanelObj.SetActive(false);
            if (_customSaveModalObj != null) _customSaveModalObj.SetActive(false);
            if (_savesSubPanelObj != null) _savesSubPanelObj.SetActive(false);
        }

        #region UI Construction
        private void CreateMenuUI()
        {
            if (_canvasObj != null) return;

            _canvasObj = new GameObject("InGameMenu_Canvas");
            Canvas canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50; // Above standard world map UI

            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            _canvasObj.AddComponent<GraphicRaycaster>();

            // 1. Bottom-Right HUD Button [ ⚙ MENU ]
            _menuButtonObj = CreateUIElement("Btn_OpenMenuHUD", _canvasObj.transform);
            var btnRect = _menuButtonObj.GetComponent<RectTransform>();
            btnRect.anchorMin = new Vector2(1f, 0f);
            btnRect.anchorMax = new Vector2(1f, 0f);
            btnRect.pivot = new Vector2(1f, 0f);
            btnRect.anchoredPosition = new Vector2(-25f, 25f);
            btnRect.sizeDelta = new Vector2(160, 52);

            var btnImg = _menuButtonObj.AddComponent<Image>();
            btnImg.color = new Color(0.12f, 0.16f, 0.24f, 0.95f);

            var hudBtn = _menuButtonObj.AddComponent<Button>();
            var colors = hudBtn.colors;
            colors.highlightedColor = new Color(0.25f, 0.35f, 0.55f, 1f);
            colors.pressedColor = new Color(0.08f, 0.12f, 0.18f, 1f);
            hudBtn.colors = colors;
            hudBtn.onClick.AddListener(ToggleMenu);

            var btnText = CreateText("Label", _menuButtonObj.transform, "<b><color=#FFD700>[ ⚙ ]</color> MENU</b>", 20, Vector2.zero, btnRect.sizeDelta);
            btnText.text = "<b><color=#FFD700>[*]</color> MENU</b>";
            btnText.alignment = TextAlignmentOptions.Center;

            // 2. Main In-Game Menu Modal (Dim backdrop + Center Card)
            _modalPanelObj = CreateUIElement("InGameMenuModal", _canvasObj.transform);
            var modalRect = _modalPanelObj.GetComponent<RectTransform>();
            modalRect.anchorMin = Vector2.zero;
            modalRect.anchorMax = Vector2.one;
            modalRect.sizeDelta = Vector2.zero;

            var backdropImg = _modalPanelObj.AddComponent<Image>();
            backdropImg.color = new Color(0.04f, 0.05f, 0.08f, 0.75f); // Dim backdrop

            GameObject cardObj = CreateUIElement("Card", _modalPanelObj.transform);
            var cardRect = cardObj.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.sizeDelta = new Vector2(460, 580);
            var cardImg = cardObj.AddComponent<Image>();
            cardImg.color = new Color(0.10f, 0.13f, 0.19f, 0.98f);

            var vLayout = cardObj.AddComponent<VerticalLayoutGroup>();
            vLayout.padding = new RectOffset(35, 35, 35, 35);
            vLayout.spacing = 13;
            vLayout.childAlignment = TextAnchor.MiddleCenter;
            vLayout.childControlHeight = true;
            vLayout.childControlWidth = true;
            vLayout.childForceExpandHeight = false;
            vLayout.childForceExpandWidth = true;

            // Title
            var title = CreateText("Title", cardObj.transform, "<b><color=#FFD700>GAME MENU</color></b>", 28, Vector2.zero, new Vector2(380, 45));
            title.alignment = TextAlignmentOptions.Center;
            var titleLayout = title.gameObject.AddComponent<LayoutElement>();
            titleLayout.minHeight = 45;
            titleLayout.preferredHeight = 45;

            // Menu Buttons
            CreateModalButton(cardObj.transform, "SAVE GAME (CUSTOM NAME)", new Color(0.78f, 0.60f, 0.15f), OpenCustomSaveDialog);
            CreateModalButton(cardObj.transform, "QUICK SAVE (F5) [TEMP]", new Color(0.18f, 0.58f, 0.30f), OnQuickSaveClicked);
            CreateModalButton(cardObj.transform, "LOAD GAME", new Color(0.20f, 0.55f, 0.90f), OnOpenLoadBrowserClicked);
            CreateModalButton(cardObj.transform, "SETTINGS", new Color(0.35f, 0.40f, 0.45f), OnSettingsClicked);
            CreateModalButton(cardObj.transform, "QUIT TO MAIN MENU", new Color(0.70f, 0.22f, 0.22f), OnQuitToMainMenuClicked);
            CreateModalButton(cardObj.transform, "RESUME GAME", new Color(0.28f, 0.32f, 0.40f), CloseMenu);

            // 3. Custom Save Name Modal
            CreateCustomSaveModal();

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
            bg.color = new Color(0.04f, 0.05f, 0.08f, 0.80f);

            GameObject card = CreateUIElement("SaveCard", _customSaveModalObj.transform);
            var cRect = card.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(0.5f, 0.5f);
            cRect.anchorMax = new Vector2(0.5f, 0.5f);
            cRect.sizeDelta = new Vector2(540, 360);
            var cImg = card.AddComponent<Image>();
            cImg.color = new Color(0.10f, 0.13f, 0.19f, 0.98f);

            var vLayout = card.AddComponent<VerticalLayoutGroup>();
            vLayout.padding = new RectOffset(35, 35, 30, 30);
            vLayout.spacing = 16;
            vLayout.childAlignment = TextAnchor.MiddleCenter;
            vLayout.childControlHeight = false;
            vLayout.childControlWidth = true;

            var title = CreateText("Title", card.transform, "<b><color=#FFD700>SAVE CAMPAIGN</color></b>", 26, Vector2.zero, new Vector2(460, 40));
            title.alignment = TextAlignmentOptions.Center;

            var desc = CreateText("Desc", card.transform, "<color=#CCCCCC>Enter a custom name for your save file:</color>", 16, Vector2.zero, new Vector2(460, 30));
            desc.alignment = TextAlignmentOptions.Center;

            // Input Field container
            GameObject inputObj = TMP_DefaultControls.CreateInputField(new TMP_DefaultControls.Resources());
            inputObj.name = "SaveNameInputField";
            inputObj.transform.SetParent(card.transform, false);
            var iRect = inputObj.GetComponent<RectTransform>();
            iRect.sizeDelta = new Vector2(460, 50);

            _saveNameInputField = inputObj.GetComponent<TMP_InputField>();
            _saveNameInputField.text = "Campaign_Save_1";
            _saveNameInputField.textComponent.fontSize = 18;
            _saveNameInputField.textComponent.color = Color.white;
            _saveNameInputField.textComponent.alignment = TextAlignmentOptions.MidlineLeft;

            var inputBg = inputObj.GetComponent<Image>();
            if (inputBg != null) inputBg.color = new Color(0.06f, 0.08f, 0.12f, 1f);

            // Button Row
            GameObject btnRow = CreateUIElement("BtnRow", card.transform);
            var rRect = btnRow.GetComponent<RectTransform>();
            rRect.sizeDelta = new Vector2(460, 52);
            var hLayout = btnRow.AddComponent<HorizontalLayoutGroup>();
            hLayout.spacing = 15;
            hLayout.childAlignment = TextAnchor.MiddleCenter;
            hLayout.childControlWidth = true;
            hLayout.childControlHeight = true;
            hLayout.childForceExpandWidth = true;
            hLayout.childForceExpandHeight = true;

            // Save Confirm Button
            GameObject saveBtnObj = CreateUIElement("Btn_SaveConfirm", btnRow.transform);
            var sBtnImg = saveBtnObj.AddComponent<Image>();
            sBtnImg.color = new Color(0.78f, 0.60f, 0.15f);
            var sBtn = saveBtnObj.AddComponent<Button>();
            sBtn.onClick.AddListener(OnConfirmCustomSave);
            var sTxt = CreateText("Label", saveBtnObj.transform, "<b>SAVE NOW</b>", 18, Vector2.zero, new Vector2(220, 50));
            sTxt.alignment = TextAlignmentOptions.Center;
            sTxt.raycastTarget = false;

            // Cancel Button
            GameObject cancelBtnObj = CreateUIElement("Btn_SaveCancel", btnRow.transform);
            var cBtnImg = cancelBtnObj.AddComponent<Image>();
            cBtnImg.color = new Color(0.35f, 0.40f, 0.45f);
            var cBtn = cancelBtnObj.AddComponent<Button>();
            cBtn.onClick.AddListener(() =>
            {
                _customSaveModalObj.SetActive(false);
                if (_modalPanelObj != null) _modalPanelObj.SetActive(true);
            });
            var cTxt = CreateText("Label", cancelBtnObj.transform, "<b>◀ CANCEL</b>", 18, Vector2.zero, new Vector2(220, 50));
            cTxt.alignment = TextAlignmentOptions.Center;
            cTxt.raycastTarget = false;

            _customSaveModalObj.SetActive(false);
        }

        private void CreateSavesSubPanel()
        {
            _savesSubPanelObj = CreateUIElement("SavesSubPanel", _canvasObj.transform);
            var rect = _savesSubPanelObj.GetComponent<RectTransform>();
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;

            var bg = _savesSubPanelObj.AddComponent<Image>();
            bg.color = new Color(0.04f, 0.05f, 0.08f, 0.80f);

            GameObject card = CreateUIElement("LoadCard", _savesSubPanelObj.transform);
            var cRect = card.GetComponent<RectTransform>();
            cRect.anchorMin = new Vector2(0.5f, 0.5f);
            cRect.anchorMax = new Vector2(0.5f, 0.5f);
            cRect.sizeDelta = new Vector2(720, 580);
            var img = card.AddComponent<Image>();
            img.color = new Color(0.09f, 0.12f, 0.17f, 0.98f);

            var title = CreateText("Title", card.transform, "<b><color=#44AAFF>LOAD SAVED GAME</color></b>", 26, new Vector2(0f, 240f), new Vector2(620, 45));
            title.alignment = TextAlignmentOptions.Center;

            // Scroll container
            GameObject scrollObj = CreateUIElement("ScrollContainer", card.transform);
            var sRect = scrollObj.GetComponent<RectTransform>();
            sRect.anchoredPosition = new Vector2(0f, 15f);
            sRect.sizeDelta = new Vector2(640, 380);
            var sImg = scrollObj.AddComponent<Image>();
            sImg.color = new Color(0.05f, 0.07f, 0.10f, 0.9f);

            var vList = scrollObj.AddComponent<VerticalLayoutGroup>();
            vList.padding = new RectOffset(10, 10, 10, 10);
            vList.spacing = 8;
            vList.childAlignment = TextAnchor.UpperCenter;
            vList.childControlHeight = false;
            vList.childControlWidth = true;
            vList.childForceExpandWidth = true;
            _saveListContent = scrollObj.transform;

            _noSavesText = CreateText("NoSavesText", scrollObj.transform, "No save files found.", 20, Vector2.zero, new Vector2(500, 45));
            _noSavesText.alignment = TextAlignmentOptions.Center;
            _noSavesText.color = Color.gray;

            var btnBack = CreateModalButton(card.transform, "BACK TO MENU", new Color(0.35f, 0.40f, 0.45f), () =>
            {
                if (_savesSubPanelObj != null) _savesSubPanelObj.SetActive(false);
                if (_modalPanelObj != null) _modalPanelObj.SetActive(true);
            });
            var bRect = btnBack.GetComponent<RectTransform>();
            bRect.anchoredPosition = new Vector2(0f, -235f);
            bRect.sizeDelta = new Vector2(260, 48);

            _savesSubPanelObj.SetActive(false);
        }

        private Button CreateModalButton(Transform parent, string label, Color color, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = CreateUIElement($"Btn_{label.Replace(" ", "")}", parent);
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(390, 52);

            var layout = go.AddComponent<LayoutElement>();
            layout.minHeight = 52;
            layout.preferredHeight = 52;
            layout.flexibleHeight = 0;

            var img = go.AddComponent<Image>();
            img.color = color;
            var btn = go.AddComponent<Button>();

            var colors = btn.colors;
            colors.highlightedColor = color * 1.25f;
            colors.pressedColor = color * 0.75f;
            btn.colors = colors;
            btn.onClick.AddListener(onClick);

            var txt = CreateText("Label", go.transform, $"<b>{label}</b>", 18, Vector2.zero, rect.sizeDelta);
            txt.alignment = TextAlignmentOptions.Center;
            txt.raycastTarget = false;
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
            txt.color = Color.white;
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

            // Remove any invalid file characters
            foreach (char c in Path.GetInvalidFileNameChars())
            {
                saveName = saveName.Replace(c, '_');
            }

            bool saved = SaveSystem.SaveGame(saveName);
            if (saved)
            {
                WorldNotificationUI.ShowNotification("GAME SAVED", $"Campaign <b>'{saveName}'</b> saved successfully!", accentColor: new Color(0.78f, 0.60f, 0.15f));
            }

            CloseMenu();
        }

        private void OnQuickSaveClicked()
        {
            bool saved = SaveSystem.SaveGame("QuickSave");
            if (saved)
            {
                WorldNotificationUI.ShowNotification("QUICK SAVE CREATED", "<b>QuickSave</b> created! (Auto-clears when ending turn)", accentColor: new Color(0.2f, 0.9f, 0.4f));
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

            foreach (Transform child in _saveListContent)
            {
                if (child.gameObject != _noSavesText.gameObject) Destroy(child.gameObject);
            }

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
                    iRect.sizeDelta = new Vector2(610, 56);

                    var iLayout = item.AddComponent<LayoutElement>();
                    iLayout.minHeight = 56;
                    iLayout.preferredHeight = 56;

                    var iImg = item.AddComponent<Image>();
                    iImg.color = new Color(0.13f, 0.17f, 0.24f, 1f);

                    bool isQuick = (s.saveName == "QuickSave" || s.fileName == "QuickSave");
                    string quickBadge = isQuick ? " <color=#44FF88>[QUICK SAVE]</color>" : "";

                    var label = CreateText("Info", item.transform, $"<b>{s.saveName}</b>{quickBadge}\n<size=75%><color=#88DDFF>Day {s.day} (W{s.week}/M{s.month}) • {s.p1HeroName} vs {s.p2HeroName} • {s.timestamp}</color></size>", 16, new Vector2(15f, 0f), new Vector2(420, 50));
                    label.alignment = TextAlignmentOptions.MidlineLeft;
                    label.raycastTarget = false;

                    // Action buttons (Load & Delete)
                    string sName = s.saveName;

                    // Load Button
                    GameObject loadBtnObj = CreateUIElement("Btn_LoadItem", item.transform);
                    var lRect = loadBtnObj.GetComponent<RectTransform>();
                    lRect.anchorMin = new Vector2(1f, 0.5f);
                    lRect.anchorMax = new Vector2(1f, 0.5f);
                    lRect.pivot = new Vector2(1f, 0.5f);
                    lRect.anchoredPosition = new Vector2(-65f, 0f);
                    lRect.sizeDelta = new Vector2(90, 38);
                    var lImg = loadBtnObj.AddComponent<Image>();
                    lImg.color = new Color(0.20f, 0.55f, 0.90f);
                    var lBtn = loadBtnObj.AddComponent<Button>();
                    lBtn.onClick.AddListener(() =>
                    {
                        GameNetManager.Instance?.SetModeHotseat();
                        WorldNotificationUI.ShowNotification("LOADING...", $"Loading <b>{sName}</b>...", accentColor: new Color(0.2f, 0.7f, 1f));
                        CloseMenu();
                        SaveSystem.LoadGame(sName);
                    });
                    var lTxt = CreateText("Label", loadBtnObj.transform, "<b>LOAD</b>", 15, Vector2.zero, lRect.sizeDelta);
                    lTxt.alignment = TextAlignmentOptions.Center;
                    lTxt.raycastTarget = false;

                    // Delete Button
                    GameObject delBtnObj = CreateUIElement("Btn_DeleteItem", item.transform);
                    var dRect = delBtnObj.GetComponent<RectTransform>();
                    dRect.anchorMin = new Vector2(1f, 0.5f);
                    dRect.anchorMax = new Vector2(1f, 0.5f);
                    dRect.pivot = new Vector2(1f, 0.5f);
                    dRect.anchoredPosition = new Vector2(-10f, 0f);
                    dRect.sizeDelta = new Vector2(45, 38);
                    var dImg = delBtnObj.AddComponent<Image>();
                    dImg.color = new Color(0.75f, 0.22f, 0.22f);
                    var dBtn = delBtnObj.AddComponent<Button>();
                    dBtn.onClick.AddListener(() =>
                    {
                        SaveSystem.DeleteSave(sName);
                        RefreshSaveList();
                    });
                    var dTxt = CreateText("Label", delBtnObj.transform, "<b>DEL</b>", 14, Vector2.zero, dRect.sizeDelta);
                    dTxt.alignment = TextAlignmentOptions.Center;
                    dTxt.raycastTarget = false;
                }
            }
        }

        private void OnSettingsClicked()
        {
            WorldNotificationUI.ShowNotification("SETTINGS", "Master Volume: 100% | Fullscreen: Enabled", accentColor: new Color(0.8f, 0.8f, 0.8f));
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
