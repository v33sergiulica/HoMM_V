using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;
using HommClone.Creatures;
using HommClone.World;

namespace HommClone.UI
{
    /// <summary>
    /// Complete Main Menu and Launcher UI Manager:
    /// - New Game Setup (Map Size, Factions, Seed, Difficulty)
    /// - Load Game (JSON saves browser with details and delete option)
    /// - Quick Duel Mode (Direct tactical combat with army presets)
    /// - Online / Hotseat Multiplayer Lobby
    /// - Audio / Display Settings
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        public static MainMenuUI Instance { get; private set; }

        [Header("Panels")]
        [SerializeField] private GameObject mainPanel;
        [SerializeField] private GameObject gameSetupPanel;
        [SerializeField] private GameObject loadGamePanel;
        [SerializeField] private GameObject duelSetupPanel;
        [SerializeField] private GameObject multiplayerPanel;
        [SerializeField] private GameObject settingsPanel;

        [Header("Game Setup Controls")]
        [SerializeField] private TMP_Dropdown mapSizeDropdown;
        [SerializeField] private TMP_Dropdown p1FactionDropdown;
        [SerializeField] private TMP_Dropdown p2FactionDropdown;
        [SerializeField] private TMP_InputField seedInputField;
        [SerializeField] private TMP_Dropdown difficultyDropdown;
        [SerializeField] private TextMeshProUGUI mapDetailsText;

        [Header("Load Game Controls")]
        [SerializeField] private Transform saveListContainer;
        [SerializeField] private GameObject saveEntryPrefab;
        [SerializeField] private TextMeshProUGUI noSavesText;
        [SerializeField] private TextMeshProUGUI selectedSaveDetailsText;
        [SerializeField] private Button loadSelectedSaveButton;
        [SerializeField] private Button deleteSelectedSaveButton;

        [Header("Quick Duel Controls")]
        [SerializeField] private TMP_Dropdown duelPresetDropdown;
        [SerializeField] private TextMeshProUGUI duelDetailsText;

        [Header("Main Navigation Buttons")]
        [SerializeField] private Button btnCampaign;
        [SerializeField] private Button btnMultiplayer;
        [SerializeField] private Button btnDuel;
        [SerializeField] private Button btnLoad;
        [SerializeField] private Button btnSettings;
        [SerializeField] private Button btnQuit;

        [Header("Sub-Panel Action Buttons")]
        [SerializeField] private Button btnStartGame;
        [SerializeField] private Button btnBackSetup;
        [SerializeField] private Button btnRndSeed;
        [SerializeField] private Button btnBackLoad;
        [SerializeField] private Button btnStartDuel;
        [SerializeField] private Button btnBackDuel;
        [SerializeField] private Button btnBackMulti;
        [SerializeField] private Button btnBackSet;

        [Header("Settings Controls")]
        [SerializeField] private Slider masterVolumeSlider;
        [SerializeField] private Slider musicVolumeSlider;
        [SerializeField] private Slider sfxVolumeSlider;
        [SerializeField] private Toggle fullscreenToggle;

        [Header("Multiplayer Controls")]
        [SerializeField] private Button btnHost;
        [SerializeField] private Button btnJoin;
        [SerializeField] private TMP_InputField inputJoinIp;

        private string _selectedSaveFileName = "";

        private void Awake()
        {
            Instance = this;
            EnsureEventSystem();
        }

        private void Start()
        {
            EnsureEventSystem();
            BindAllButtons();
            ShowMainPanel();
            InitializeGameSetupDefaults();
            InitializeDuelPresets();
            InitializeSettingsDefaults();
        }

        private void EnsureEventSystem()
        {
            var es = FindFirstObjectByType<UnityEngine.EventSystems.EventSystem>();
            if (es == null)
            {
                var esObj = new GameObject("EventSystem");
                es = esObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
            }

            var standalone = es.GetComponent<UnityEngine.EventSystems.StandaloneInputModule>();
            if (standalone != null)
            {
                Destroy(standalone);
            }

            var newModule = es.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            if (newModule == null)
            {
                es.gameObject.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            }
        }

        private void BindAllButtons()
        {
            if (btnCampaign != null) { btnCampaign.onClick.RemoveAllListeners(); btnCampaign.onClick.AddListener(ShowGameSetupPanel); }
            if (btnMultiplayer != null) { btnMultiplayer.onClick.RemoveAllListeners(); btnMultiplayer.onClick.AddListener(ShowMultiplayerPanel); }
            if (btnDuel != null) { btnDuel.onClick.RemoveAllListeners(); btnDuel.onClick.AddListener(ShowDuelSetupPanel); }
            if (btnLoad != null) { btnLoad.onClick.RemoveAllListeners(); btnLoad.onClick.AddListener(ShowLoadGamePanel); }
            if (btnSettings != null) { btnSettings.onClick.RemoveAllListeners(); btnSettings.onClick.AddListener(ShowSettingsPanel); }
            if (btnQuit != null) { btnQuit.onClick.RemoveAllListeners(); btnQuit.onClick.AddListener(QuitGame); }

            if (btnStartGame != null) { btnStartGame.onClick.RemoveAllListeners(); btnStartGame.onClick.AddListener(StartNewGame); }
            if (btnBackSetup != null) { btnBackSetup.onClick.RemoveAllListeners(); btnBackSetup.onClick.AddListener(ShowMainPanel); }
            if (btnRndSeed != null) { btnRndSeed.onClick.RemoveAllListeners(); btnRndSeed.onClick.AddListener(RandomizeSeed); }

            if (btnBackLoad != null) { btnBackLoad.onClick.RemoveAllListeners(); btnBackLoad.onClick.AddListener(ShowMainPanel); }
            if (loadSelectedSaveButton != null) { loadSelectedSaveButton.onClick.RemoveAllListeners(); loadSelectedSaveButton.onClick.AddListener(LoadSelectedSave); }
            if (deleteSelectedSaveButton != null) { deleteSelectedSaveButton.onClick.RemoveAllListeners(); deleteSelectedSaveButton.onClick.AddListener(DeleteSelectedSave); }

            if (btnStartDuel != null) { btnStartDuel.onClick.RemoveAllListeners(); btnStartDuel.onClick.AddListener(StartQuickDuel); }
            if (btnBackDuel != null) { btnBackDuel.onClick.RemoveAllListeners(); btnBackDuel.onClick.AddListener(ShowMainPanel); }

            // Auto-find multiplayer controls if unassigned
            if (multiplayerPanel != null)
            {
                var btns = multiplayerPanel.GetComponentsInChildren<Button>(true);
                if (btnHost == null) btnHost = System.Array.Find(btns, b => b != null && b.name.Contains("Host"));
                if (btnJoin == null) btnJoin = System.Array.Find(btns, b => b != null && b.name.Contains("Join"));
                if (inputJoinIp == null) inputJoinIp = multiplayerPanel.GetComponentInChildren<TMP_InputField>(true);
            }

            if (btnHost != null) { btnHost.onClick.RemoveAllListeners(); btnHost.onClick.AddListener(StartHostGame); }
            if (btnJoin != null) { btnJoin.onClick.RemoveAllListeners(); btnJoin.onClick.AddListener(StartJoinGame); }
            if (btnBackMulti != null) { btnBackMulti.onClick.RemoveAllListeners(); btnBackMulti.onClick.AddListener(ShowMainPanel); }
            if (btnBackSet != null) { btnBackSet.onClick.RemoveAllListeners(); btnBackSet.onClick.AddListener(ShowMainPanel); }
        }

        public void StartHostGame()
        {
            try
            {
                int sizeIdx = mapSizeDropdown != null ? mapSizeDropdown.value : 1;
                WorldMapPreset preset = sizeIdx == 0 ? WorldMapPreset.Small : (sizeIdx == 1 ? WorldMapPreset.Medium : WorldMapPreset.Large);

                Faction p1 = p1FactionDropdown != null ? (Faction)p1FactionDropdown.value : Faction.Haven;
                Faction p2 = p2FactionDropdown != null ? (Faction)p2FactionDropdown.value : Faction.Necropolis;

                int seed = 12345;
                if (seedInputField != null && int.TryParse(seedInputField.text, out int parsedSeed))
                {
                    seed = parsedSeed;
                }

                bool isHard = difficultyDropdown != null && difficultyDropdown.value == 1;

                var gdm = GameDataManager.GetOrCreateInstance();
                gdm.ResetToNewGame(preset, seed, p1, p2, GameDataManager.GameMode.OnlineLan, isHard);

                Network.GameNetManager.GetOrCreateInstance().StartHostMode(7777);
                Debug.Log($"[MainMenuUI] Starting Multiplayer HOST on port 7777 -> Loading WorldMapScene");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[MainMenuUI] Error launching Host: {ex.Message}");
            }

            SceneManager.LoadScene("WorldMapScene");
        }

        public void StartJoinGame()
        {
            try
            {
                int sizeIdx = mapSizeDropdown != null ? mapSizeDropdown.value : 1;
                WorldMapPreset preset = sizeIdx == 0 ? WorldMapPreset.Small : (sizeIdx == 1 ? WorldMapPreset.Medium : WorldMapPreset.Large);

                Faction p1 = p1FactionDropdown != null ? (Faction)p1FactionDropdown.value : Faction.Haven;
                Faction p2 = p2FactionDropdown != null ? (Faction)p2FactionDropdown.value : Faction.Necropolis;

                int seed = 12345;
                if (seedInputField != null && int.TryParse(seedInputField.text, out int parsedSeed))
                {
                    seed = parsedSeed;
                }

                bool isHard = difficultyDropdown != null && difficultyDropdown.value == 1;

                string ip = (inputJoinIp != null && !string.IsNullOrWhiteSpace(inputJoinIp.text)) 
                    ? inputJoinIp.text.Trim() 
                    : PlayerPrefs.GetString("LastMultiplayerIp", "127.0.0.1");
                if (string.IsNullOrWhiteSpace(ip)) ip = "127.0.0.1";

                var gdm = GameDataManager.GetOrCreateInstance();
                gdm.ResetToNewGame(preset, seed, p1, p2, GameDataManager.GameMode.OnlineLan, isHard);

                Network.GameNetManager.GetOrCreateInstance().StartClientMode(ip, 7777);
                Debug.Log($"[MainMenuUI] Starting Multiplayer CLIENT to {ip}:7777 -> Loading WorldMapScene");
            }
            catch (Exception ex)
            {
                Debug.LogError($"[MainMenuUI] Error launching Client: {ex.Message}");
            }

            SceneManager.LoadScene("WorldMapScene");
        }

        #region Navigation
        public void ShowMainPanel()
        {
            HideAllPanels();
            if (mainPanel != null) mainPanel.SetActive(true);
        }

        public void ShowGameSetupPanel()
        {
            HideAllPanels();
            if (gameSetupPanel != null) gameSetupPanel.SetActive(true);
            UpdateMapSetupPreview();
        }

        public void ShowLoadGamePanel()
        {
            HideAllPanels();
            if (loadGamePanel != null) loadGamePanel.SetActive(true);
            RefreshSaveList();
        }

        public void ShowDuelSetupPanel()
        {
            HideAllPanels();
            if (duelSetupPanel != null) duelSetupPanel.SetActive(true);
            UpdateDuelPreview();
        }

        public void ShowMultiplayerPanel()
        {
            HideAllPanels();
            if (multiplayerPanel != null)
            {
                multiplayerPanel.SetActive(true);
                EnsureMultiplayerUIElements();
            }
        }

        private void EnsureMultiplayerUIElements()
        {
            if (multiplayerPanel == null) return;

            var existingInput = multiplayerPanel.GetComponentInChildren<TMP_InputField>(true);
            if (existingInput != null)
            {
                inputJoinIp = existingInput;
                return;
            }

            // Create IP Input Field dynamically if not present
            GameObject ipContainer = new GameObject("DynamicIpContainer");
            ipContainer.transform.SetParent(multiplayerPanel.transform, false);
            var rect = ipContainer.AddComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = new Vector2(0f, 20f);
            rect.sizeDelta = new Vector2(520f, 48f);

            // Label
            GameObject lblObj = new GameObject("IpLabel");
            lblObj.transform.SetParent(ipContainer.transform, false);
            var lRect = lblObj.AddComponent<RectTransform>();
            lRect.anchorMin = new Vector2(0f, 0f);
            lRect.anchorMax = new Vector2(0.38f, 1f);
            lRect.sizeDelta = Vector2.zero;
            var lText = lblObj.AddComponent<TextMeshProUGUI>();
            lText.text = "Host IP Address:";
            lText.fontSize = 20;
            lText.alignment = TextAlignmentOptions.MidlineLeft;
            lText.color = Color.white;

            // Input Field Box with proper TextArea Viewport & Mask
            string savedIp = PlayerPrefs.GetString("LastMultiplayerIp", "127.0.0.1");

            GameObject inputObj = new GameObject("IpInputField");
            inputObj.transform.SetParent(ipContainer.transform, false);
            var iRect = inputObj.AddComponent<RectTransform>();
            iRect.anchorMin = new Vector2(0.38f, 0f);
            iRect.anchorMax = new Vector2(1f, 1f);
            iRect.sizeDelta = Vector2.zero;
            var iImg = inputObj.AddComponent<Image>();
            iImg.color = new Color(0.18f, 0.22f, 0.30f, 1f);

            GameObject textAreaObj = new GameObject("TextArea");
            textAreaObj.transform.SetParent(inputObj.transform, false);
            var textAreaRect = textAreaObj.AddComponent<RectTransform>();
            textAreaRect.anchorMin = Vector2.zero;
            textAreaRect.anchorMax = Vector2.one;
            textAreaRect.offsetMin = new Vector2(10, 4);
            textAreaRect.offsetMax = new Vector2(-10, -4);
            textAreaObj.AddComponent<RectMask2D>();

            GameObject placeholderObj = new GameObject("Placeholder");
            placeholderObj.transform.SetParent(textAreaObj.transform, false);
            var phRect = placeholderObj.AddComponent<RectTransform>();
            phRect.anchorMin = Vector2.zero;
            phRect.anchorMax = Vector2.one;
            phRect.sizeDelta = Vector2.zero;
            var phText = placeholderObj.AddComponent<TextMeshProUGUI>();
            phText.text = "e.g. 192.168.1.5";
            phText.fontSize = 18;
            phText.color = new Color(0.6f, 0.6f, 0.6f, 0.5f);
            phText.alignment = TextAlignmentOptions.MidlineLeft;

            GameObject textObj = new GameObject("Text");
            textObj.transform.SetParent(textAreaObj.transform, false);
            var tRect = textObj.AddComponent<RectTransform>();
            tRect.anchorMin = Vector2.zero;
            tRect.anchorMax = Vector2.one;
            tRect.sizeDelta = Vector2.zero;
            var tText = textObj.AddComponent<TextMeshProUGUI>();
            tText.fontSize = 18;
            tText.color = Color.white;
            tText.alignment = TextAlignmentOptions.MidlineLeft;

            var inputField = inputObj.AddComponent<TMP_InputField>();
            inputField.textViewport = textAreaRect;
            inputField.textComponent = tText;
            inputField.placeholder = phText;
            inputField.targetGraphic = iImg;
            inputField.text = savedIp;
            inputField.interactable = true;
            inputField.onValueChanged.AddListener((val) => {
                PlayerPrefs.SetString("LastMultiplayerIp", val.Trim());
            });

            inputJoinIp = inputField;

            // Display Local LAN IP Hint for host (Wi-Fi or Ethernet)
            string localIp = "127.0.0.1";
            try
            {
                foreach (var netInterface in System.Net.NetworkInformation.NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (netInterface.OperationalStatus == System.Net.NetworkInformation.OperationalStatus.Up &&
                        (netInterface.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Wireless80211 ||
                         netInterface.NetworkInterfaceType == System.Net.NetworkInformation.NetworkInterfaceType.Ethernet))
                    {
                        var ipProps = netInterface.GetIPProperties();
                        foreach (var addr in ipProps.UnicastAddresses)
                        {
                            if (addr.Address.AddressFamily == System.Net.Sockets.AddressFamily.InterNetwork &&
                                !addr.Address.ToString().StartsWith("127.") &&
                                !addr.Address.ToString().StartsWith("169.254."))
                            {
                                localIp = addr.Address.ToString();
                                break;
                            }
                        }
                        if (localIp != "127.0.0.1") break;
                    }
                }
            }
            catch {}

            GameObject hintObj = new GameObject("LanIpHint");
            hintObj.transform.SetParent(multiplayerPanel.transform, false);
            var hintRect = hintObj.AddComponent<RectTransform>();
            hintRect.anchorMin = new Vector2(0.5f, 0.5f);
            hintRect.anchorMax = new Vector2(0.5f, 0.5f);
            hintRect.anchoredPosition = new Vector2(0f, -20f);
            hintRect.sizeDelta = new Vector2(520f, 30f);
            var hintText = hintObj.AddComponent<TextMeshProUGUI>();
            hintText.text = $"<color=#00D2FF>Your LAN IP (if Host): <b>{localIp}</b></color>";
            hintText.fontSize = 15;
            hintText.alignment = TextAlignmentOptions.Center;

            // Adjust buttons positions
            if (btnHost != null)
            {
                var hRect = btnHost.GetComponent<RectTransform>();
                if (hRect != null) hRect.anchoredPosition = new Vector2(0f, 100f);
            }
            if (btnJoin != null)
            {
                var jRect = btnJoin.GetComponent<RectTransform>();
                if (jRect != null) jRect.anchoredPosition = new Vector2(0f, -75f);
            }
        }

        public void ShowSettingsPanel()
        {
            HideAllPanels();
            if (settingsPanel != null) settingsPanel.SetActive(true);
        }

        public void QuitGame()
        {
            Debug.Log("[MainMenuUI] Quitting application...");
            Application.Quit();
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#endif
        }

        private void HideAllPanels()
        {
            if (mainPanel != null) mainPanel.SetActive(false);
            if (gameSetupPanel != null) gameSetupPanel.SetActive(false);
            if (loadGamePanel != null) loadGamePanel.SetActive(false);
            if (duelSetupPanel != null) duelSetupPanel.SetActive(false);
            if (multiplayerPanel != null) multiplayerPanel.SetActive(false);
            if (settingsPanel != null) settingsPanel.SetActive(false);
        }
        #endregion

        #region Game Setup Logic
        private void InitializeGameSetupDefaults()
        {
            if (mapSizeDropdown != null)
            {
                mapSizeDropdown.ClearOptions();
                mapSizeDropdown.AddOptions(new List<string> { "Small (18x18) - Fast Duel", "Medium (26x26) - Standard", "Large (36x36) - Epic Campaign" });
                mapSizeDropdown.value = 1; // Default Medium
                mapSizeDropdown.onValueChanged.AddListener(_ => UpdateMapSetupPreview());
            }

            var factionOptions = new List<string>();
            foreach (Faction f in Enum.GetValues(typeof(Faction)))
            {
                factionOptions.Add(f.ToString());
            }

            if (p1FactionDropdown != null)
            {
                p1FactionDropdown.ClearOptions();
                p1FactionDropdown.AddOptions(factionOptions);
                p1FactionDropdown.value = 0; // Haven
            }

            if (p2FactionDropdown != null)
            {
                p2FactionDropdown.ClearOptions();
                p2FactionDropdown.AddOptions(factionOptions);
                p2FactionDropdown.value = 2; // Necropolis
            }

            if (seedInputField != null)
            {
                seedInputField.text = UnityEngine.Random.Range(10000, 999999).ToString();
            }

            if (difficultyDropdown != null)
            {
                difficultyDropdown.ClearOptions();
                difficultyDropdown.AddOptions(new List<string> { "Normal (2500g, 20 Res)", "Hard (1000g, 10 Res)" });
                difficultyDropdown.value = 0;
            }
        }

        public void RandomizeSeed()
        {
            if (seedInputField != null)
            {
                seedInputField.text = UnityEngine.Random.Range(10000, 999999).ToString();
            }
        }

        public void UpdateMapSetupPreview()
        {
            if (mapDetailsText == null) return;
            int sizeIdx = mapSizeDropdown != null ? mapSizeDropdown.value : 1;
            WorldMapPreset preset = sizeIdx == 0 ? WorldMapPreset.Small : (sizeIdx == 1 ? WorldMapPreset.Medium : WorldMapPreset.Large);
            int size = (int)preset;

            mapDetailsText.text = $"<b>Map Size:</b> {size}x{size} Tiles ({size * size} Total)\n" +
                                  $"<b>Guaranteed Features:</b> 2 Player Factions, 6 Resource Mines, 2 Troop Dwellings, Spell Shrines, 0 Tile Overlaps";
        }

        public void StartNewGame()
        {
            int sizeIdx = mapSizeDropdown != null ? mapSizeDropdown.value : 1;
            WorldMapPreset preset = sizeIdx == 0 ? WorldMapPreset.Small : (sizeIdx == 1 ? WorldMapPreset.Medium : WorldMapPreset.Large);

            Faction p1 = p1FactionDropdown != null ? (Faction)p1FactionDropdown.value : Faction.Haven;
            Faction p2 = p2FactionDropdown != null ? (Faction)p2FactionDropdown.value : Faction.Necropolis;

            int seed = 12345;
            if (seedInputField != null && int.TryParse(seedInputField.text, out int parsedSeed))
            {
                seed = parsedSeed;
            }

            bool isHard = difficultyDropdown != null && difficultyDropdown.value == 1;

            var gdm = GameDataManager.GetOrCreateInstance();
            gdm.ResetToNewGame(preset, seed, p1, p2, GameDataManager.GameMode.Hotseat, isHard);

            Debug.Log($"[MainMenuUI] Launching New Game: {preset} ({p1} vs {p2}) Seed: {seed}");
            SceneManager.LoadScene("WorldMapScene");
        }
        #endregion

        #region Load Game Logic
        public void RefreshSaveList()
        {
            _selectedSaveFileName = "";
            if (loadSelectedSaveButton != null) loadSelectedSaveButton.interactable = false;
            if (deleteSelectedSaveButton != null) deleteSelectedSaveButton.interactable = false;
            if (selectedSaveDetailsText != null) selectedSaveDetailsText.text = "Select a save file to view details.";

            if (saveListContainer == null) return;

            // Clear old UI entries
            foreach (Transform child in saveListContainer)
            {
                Destroy(child.gameObject);
            }

            var saves = SaveSystem.GetAvailableSaves();
            if (noSavesText != null)
            {
                noSavesText.gameObject.SetActive(saves.Count == 0);
            }

            // Ensure save list container has tight vertical spacing
            var vlg = saveListContainer.GetComponent<VerticalLayoutGroup>();
            if (vlg != null)
            {
                vlg.spacing = 6;
                vlg.padding = new RectOffset(8, 8, 8, 8);
                vlg.childControlHeight = false;
                vlg.childControlWidth = true;
                vlg.childForceExpandHeight = false;
                vlg.childForceExpandWidth = true;
            }

            foreach (var save in saves)
            {
                GameObject entry = null;
                if (saveEntryPrefab != null)
                {
                    entry = Instantiate(saveEntryPrefab, saveListContainer);
                }
                else
                {
                    // Clean compact fallback runtime button
                    entry = new GameObject($"Save_{save.fileName}");
                    entry.transform.SetParent(saveListContainer, false);
                    var eRect = entry.AddComponent<RectTransform>();
                    eRect.sizeDelta = new Vector2(540, 42);

                    var layout = entry.AddComponent<LayoutElement>();
                    layout.minHeight = 42;
                    layout.preferredHeight = 42;
                    layout.flexibleHeight = 0;

                    var img = entry.AddComponent<Image>();
                    img.color = new Color(0.14f, 0.18f, 0.25f, 0.95f);

                    var btn = entry.AddComponent<Button>();
                    var colors = btn.colors;
                    colors.highlightedColor = new Color(0.25f, 0.38f, 0.55f, 1f);
                    colors.selectedColor = new Color(0.20f, 0.50f, 0.85f, 1f);
                    colors.pressedColor = new Color(0.08f, 0.12f, 0.18f, 1f);
                    btn.colors = colors;

                    var textObj = new GameObject("Text");
                    textObj.transform.SetParent(entry.transform, false);
                    var tRect = textObj.AddComponent<RectTransform>();
                    tRect.anchorMin = Vector2.zero;
                    tRect.anchorMax = Vector2.one;
                    tRect.offsetMin = new Vector2(15f, 0f);
                    tRect.offsetMax = new Vector2(-15f, 0f);

                    var txt = textObj.AddComponent<TextMeshProUGUI>();
                    txt.fontSize = 16f;
                    txt.alignment = TextAlignmentOptions.MidlineLeft;
                    txt.raycastTarget = false;
                }

                bool isQuick = (save.saveName == "QuickSave" || save.fileName == "QuickSave");
                string quickTag = isQuick ? " <color=#44FF88>[QUICK SAVE]</color>" : "";

                var textComp = entry.GetComponentInChildren<TextMeshProUGUI>();
                if (textComp != null)
                {
                    textComp.text = $"<b>{save.saveName}</b>{quickTag}  <size=75%><color=#88DDFF>Day {save.day} (W{save.week}/M{save.month}) • {save.timestamp}</color></size>";
                }

                var buttonComp = entry.GetComponent<Button>();
                if (buttonComp != null)
                {
                    string fName = save.fileName;
                    var meta = save;
                    buttonComp.onClick.AddListener(() => SelectSave(fName, meta));
                }
            }
        }

        private void SelectSave(string fileName, SaveMetadata meta)
        {
            _selectedSaveFileName = fileName;
            if (loadSelectedSaveButton != null) loadSelectedSaveButton.interactable = true;
            if (deleteSelectedSaveButton != null) deleteSelectedSaveButton.interactable = true;

            if (selectedSaveDetailsText != null)
            {
                bool isQuick = (meta.saveName == "QuickSave" || meta.fileName == "QuickSave");
                string tag = isQuick ? " (Temporary Turn Save)" : " (Permanent)";

                selectedSaveDetailsText.text = $"<b>Save Name:</b> {meta.saveName}{tag}\n" +
                                               $"<b>Date Saved:</b> {meta.timestamp}\n" +
                                               $"<b>Game Mode:</b> {meta.gameMode}\n" +
                                               $"<b>Timeline:</b> Month {meta.month}, Week {meta.week}, Day {meta.day}\n" +
                                               $"<b>Player 1:</b> {meta.p1HeroName}\n" +
                                               $"<b>Player 2:</b> {meta.p2HeroName}\n" +
                                               $"<b>Map Size:</b> {meta.mapPreset}";
            }
        }

        public void LoadSelectedSave()
        {
            if (string.IsNullOrEmpty(_selectedSaveFileName)) return;
            SaveSystem.LoadGame(_selectedSaveFileName);
        }

        public void DeleteSelectedSave()
        {
            if (string.IsNullOrEmpty(_selectedSaveFileName)) return;
            SaveSystem.DeleteSave(_selectedSaveFileName);
            RefreshSaveList();
        }
        #endregion

        #region Quick Duel Mode
        private void InitializeDuelPresets()
        {
            if (duelPresetDropdown != null)
            {
                duelPresetDropdown.ClearOptions();
                duelPresetDropdown.AddOptions(new List<string>
                {
                    "Haven Crusaders vs Necropolis Undead (Mid Tier)",
                    "Academy Spellweavers vs Inferno Legion (Magic vs Brute)",
                    "Epic Showdown (Archangels & Champions vs Bone Dragons)"
                });
                duelPresetDropdown.value = 0;
                duelPresetDropdown.onValueChanged.AddListener(_ => UpdateDuelPreview());
            }
            UpdateDuelPreview();
        }

        public void UpdateDuelPreview()
        {
            if (duelDetailsText == null) return;
            int idx = duelPresetDropdown != null ? duelPresetDropdown.value : 0;

            if (idx == 0)
            {
                duelDetailsText.text = "<b>Player 1 (Haven):</b>\n• 25x Peasant, 15x Archer, 8x Footman, 4x Griffin\n\n" +
                                       "<b>Player 2 (Necropolis):</b>\n• 30x Skeleton, 18x Zombie, 6x Vampire, 3x Lich";
            }
            else if (idx == 1)
            {
                duelDetailsText.text = "<b>Player 1 (Academy):</b>\n• 20x Gremlin, 12x Gargoyle, 6x Iron Golem, 4x Mage\n\n" +
                                       "<b>Player 2 (Inferno):</b>\n• 25x Imp, 14x Horned Demon, 8x Hellhound, 3x Succubus";
            }
            else
            {
                duelDetailsText.text = "<b>Player 1 (Haven Heavy):</b>\n• 3x Archangel, 6x Cavalier, 15x Priest\n\n" +
                                       "<b>Player 2 (Necropolis Heavy):</b>\n• 4x Bone Dragon, 8x Wraith, 12x Archlich";
            }
        }

        public void StartQuickDuel()
        {
            int idx = duelPresetDropdown != null ? duelPresetDropdown.value : 0;
            var gdm = GameDataManager.GetOrCreateInstance();
            var allCreatures = SaveSystem.GetAllCreatures();

            gdm.gameMode = GameDataManager.GameMode.QuickDuel;
            gdm.isPvPBattle = true;
            gdm.isReturningFromBattle = false;
            gdm.battleWon = false;
            gdm.activePlayerIndex = 1;

            gdm.player1Hero = new HeroData { heroName = "Commander Christian", faction = idx == 1 ? Faction.Academy : Faction.Haven, attack = 4, defense = 4, spellPower = 3, knowledge = 3, level = 5 };
            gdm.player2Hero = new HeroData { heroName = "Arch-Lich Sandro", faction = idx == 1 ? Faction.Inferno : Faction.Necropolis, attack = 3, defense = 3, spellPower = 5, knowledge = 5, level = 5 };

            gdm.player1Hero.army.Clear();
            gdm.player2Hero.army.Clear();
            gdm.pendingBattleEnemyArmy.Clear();

            // Populate P1 and P2 armies according to selected duel preset
            if (idx == 0)
            {
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Peasant", 25, Faction.Haven, 1);
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Archer", 15, Faction.Haven, 2);
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Footman", 8, Faction.Haven, 3);
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Griffin", 4, Faction.Haven, 4);

                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Skeleton", 30, Faction.Necropolis, 1);
                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Zombie", 18, Faction.Necropolis, 2);
                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Vampire", 6, Faction.Necropolis, 4);
                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Lich", 3, Faction.Necropolis, 5);
            }
            else if (idx == 1)
            {
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Gremlin", 20, Faction.Academy, 1);
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Gargoyle", 12, Faction.Academy, 2);
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Golem", 6, Faction.Academy, 3);
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Mage", 4, Faction.Academy, 4);

                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Imp", 25, Faction.Inferno, 1);
                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Demon", 14, Faction.Inferno, 2);
                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Hellhound", 8, Faction.Inferno, 3);
                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Succubus", 3, Faction.Inferno, 4);
            }
            else
            {
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Archangel", 3, Faction.Haven, 7);
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Cavalier", 6, Faction.Haven, 6);
                AddArmyUnit(gdm.player1Hero.army, allCreatures, "Priest", 15, Faction.Haven, 5);

                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Bone Dragon", 4, Faction.Necropolis, 7);
                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Wraith", 8, Faction.Necropolis, 6);
                AddArmyUnit(gdm.pendingBattleEnemyArmy, allCreatures, "Archlich", 12, Faction.Necropolis, 5);
            }

            // Guarantee non-empty armies even if a preset's specific creature assets are not present
            EnsureFallbackArmy(gdm.player1Hero.army, allCreatures, gdm.player1Hero.faction, 20);
            EnsureFallbackArmy(gdm.pendingBattleEnemyArmy, allCreatures, gdm.player2Hero.faction, 20);

            foreach (var slot in gdm.pendingBattleEnemyArmy)
            {
                if (slot != null && slot.creatureData != null && slot.count > 0)
                {
                    gdm.player2Hero.army.Add(new ArmySlot(slot.creatureData, slot.count));
                }
            }

            Debug.Log($"[MainMenuUI] Starting Quick Duel (Preset {idx}: P1 {gdm.player1Hero.army.Count} stacks vs P2 {gdm.pendingBattleEnemyArmy.Count} stacks) -> Loading BattleScene (SampleScene)!");
            SceneManager.LoadScene("SampleScene");
        }

        private void AddArmyUnit(List<ArmySlot> armyList, List<CreatureData> allCreatures, string creatureName, int count, Faction fallbackFaction, int fallbackTier)
        {
            if (armyList == null || allCreatures == null || allCreatures.Count == 0) return;

            var cData = allCreatures.Find(c => c != null && c.CreatureName.IndexOf(creatureName, StringComparison.OrdinalIgnoreCase) >= 0)
                     ?? allCreatures.Find(c => c != null && c.FactionType == fallbackFaction && c.Tier == fallbackTier);

            if (cData != null && !armyList.Exists(s => s != null && s.creatureData == cData))
            {
                armyList.Add(new ArmySlot(cData, count));
            }
        }

        private void EnsureFallbackArmy(List<ArmySlot> armyList, List<CreatureData> allCreatures, Faction preferredFaction, int defaultCount)
        {
            if (armyList == null || armyList.Count > 0 || allCreatures == null || allCreatures.Count == 0) return;

            var factionUnits = allCreatures.FindAll(c => c != null && c.FactionType == preferredFaction);
            var pool = factionUnits.Count > 0 ? factionUnits : allCreatures;
            int added = 0;
            foreach (var c in pool)
            {
                if (c == null) continue;
                armyList.Add(new ArmySlot(c, Mathf.Max(4, defaultCount / Mathf.Max(1, c.Tier))));
                if (++added >= 3) break;
            }
        }
        #endregion

        #region Settings Logic
        private void InitializeSettingsDefaults()
        {
            if (masterVolumeSlider != null) masterVolumeSlider.value = AudioListener.volume;
            if (fullscreenToggle != null) fullscreenToggle.isOn = Screen.fullScreen;
        }

        public void OnMasterVolumeChanged(float val)
        {
            AudioListener.volume = val;
        }

        public void OnFullscreenToggled(bool isFull)
        {
            Screen.fullScreen = isFull;
        }
        #endregion
    }
}
