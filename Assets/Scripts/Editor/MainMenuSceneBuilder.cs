using System.IO;
using UnityEngine;
using UnityEditor;
using UnityEngine.UI;
using TMPro;
using UnityEditor.SceneManagement;
using UnityEngine.SceneManagement;
using HommClone.UI;

namespace HommClone.EditorTools
{
    public static class MainMenuSceneBuilder
    {
        [MenuItem("Tools/HoMM V/Build Complete Main Menu Scene")]
        public static void BuildMainMenuScene()
        {
            string scenePath = "Assets/Scenes/MainMenuScene.unity";
            var newScene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            // 1. Camera
            GameObject camObj = new GameObject("Main Camera");
            var cam = camObj.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = new Color(0.06f, 0.08f, 0.12f, 1f);
            camObj.AddComponent<AudioListener>();
            camObj.transform.position = new Vector3(0, 0, -10);

            // 2. EventSystem
            GameObject eventObj = new GameObject("EventSystem");
            var eventSys = eventObj.AddComponent<UnityEngine.EventSystems.EventSystem>();
            eventObj.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();

            // 3. Canvas
            GameObject canvasObj = new GameObject("MainMenuCanvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            CanvasScaler scaler = canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;
            canvasObj.AddComponent<GraphicRaycaster>();

            var uiManager = canvasObj.AddComponent<MainMenuUI>();

            // 4. Background (Non-raycasting)
            GameObject bgObj = CreateUIElement("Background", canvasObj.transform);
            var bgImg = bgObj.AddComponent<Image>();
            bgImg.color = new Color(0.06f, 0.08f, 0.12f, 1f);
            bgImg.raycastTarget = false;
            StretchFull(bgObj.GetComponent<RectTransform>());

            // 5. Title Header (Top-Right Corner)
            GameObject headerObj = CreateUIElement("HeaderTitle", canvasObj.transform);
            var headerRect = headerObj.GetComponent<RectTransform>();
            headerRect.anchorMin = new Vector2(1f, 1f);
            headerRect.anchorMax = new Vector2(1f, 1f);
            headerRect.pivot = new Vector2(1f, 1f);
            headerRect.anchoredPosition = new Vector2(-70f, -50f);
            headerRect.sizeDelta = new Vector2(950, 130);
            var headerText = headerObj.AddComponent<TextMeshProUGUI>();
            headerText.text = "<b><color=#FFD700>HEROES</color> <color=#EEEEEE>OF</color> <color=#FFD700>MIGHT & MAGIC V</color></b>\n<size=36%><color=#88DDFF>• T R I B E S   O F   T H E   E A S T   E X T E N S I O N •</color></size>";
            headerText.fontSize = 48f;
            headerText.alignment = TextAlignmentOptions.TopRight;
            headerText.raycastTarget = false;

            // 6. Panels
            // A. Main Navigation Panel (Bottom-Right Corner)
            GameObject mainPanel = CreatePanel("MainPanel", canvasObj.transform, new Vector2(460, 520), new Vector2(1f, 0f));
            var mpRect = mainPanel.GetComponent<RectTransform>();
            mpRect.pivot = new Vector2(1f, 0f);
            mpRect.anchoredPosition = new Vector2(-70f, 60f);

            var mpImg = mainPanel.GetComponent<Image>();
            mpImg.color = new Color(0.10f, 0.13f, 0.19f, 0.95f);

            var vLayout = mainPanel.AddComponent<VerticalLayoutGroup>();
            vLayout.padding = new RectOffset(30, 30, 30, 30);
            vLayout.spacing = 15;
            vLayout.childAlignment = TextAnchor.MiddleCenter;
            vLayout.childControlHeight = true;
            vLayout.childControlWidth = true;
            vLayout.childForceExpandHeight = false;
            vLayout.childForceExpandWidth = true;

            var btnCampaign = CreateButton("Btn_Hotseat", mainPanel.transform, "NEW CAMPAIGN (HOTSEAT)", new Color(0.2f, 0.55f, 0.9f), 58);
            var btnMultiplayer = CreateButton("Btn_Multiplayer", mainPanel.transform, "ONLINE MULTIPLAYER", new Color(0.18f, 0.6f, 0.5f), 58);
            var btnDuel = CreateButton("Btn_Duel", mainPanel.transform, "QUICK DUEL ARENA", new Color(0.85f, 0.45f, 0.15f), 58);
            var btnLoad = CreateButton("Btn_Load", mainPanel.transform, "LOAD SAVED GAME", new Color(0.45f, 0.35f, 0.7f), 58);
            var btnSettings = CreateButton("Btn_Settings", mainPanel.transform, "SETTINGS", new Color(0.35f, 0.4f, 0.45f), 58);
            var btnQuit = CreateButton("Btn_Quit", mainPanel.transform, "EXIT GAME", new Color(0.7f, 0.2f, 0.2f), 58);

            // B. Game Setup Panel (Spacious Center-Right Card)
            GameObject setupPanel = CreatePanel("GameSetupPanel", canvasObj.transform, new Vector2(1150, 720), new Vector2(0.5f, 0.5f));
            var spImg = setupPanel.GetComponent<Image>();
            spImg.color = new Color(0.10f, 0.13f, 0.19f, 0.98f);
            setupPanel.SetActive(false);

            var spTitle = CreateText("Title", setupPanel.transform, "<b>NEW GAME CONFIGURATION</b>", 32, new Vector2(0f, 300f), new Vector2(800, 50));
            spTitle.alignment = TextAlignmentOptions.Center;

            // Map Size
            CreateText("LblSize", setupPanel.transform, "Map Size:", 22, new Vector2(-400f, 210f), new Vector2(300, 45));
            var ddSize = CreateDropdown("DropdownMapSize", setupPanel.transform, new Vector2(60f, 210f), new Vector2(520, 45));

            // P1 Faction
            CreateText("LblP1", setupPanel.transform, "Player 1 (Human):", 22, new Vector2(-400f, 140f), new Vector2(300, 45));
            var ddP1 = CreateDropdown("DropdownP1Faction", setupPanel.transform, new Vector2(60f, 140f), new Vector2(520, 45));

            // P2 Faction
            CreateText("LblP2", setupPanel.transform, "Player 2 (Opponent):", 22, new Vector2(-400f, 70f), new Vector2(300, 45));
            var ddP2 = CreateDropdown("DropdownP2Faction", setupPanel.transform, new Vector2(60f, 70f), new Vector2(520, 45));

            // Seed Input
            CreateText("LblSeed", setupPanel.transform, "World Seed:", 22, new Vector2(-400f, 0f), new Vector2(300, 45));
            var inputSeed = CreateInputField("InputSeed", setupPanel.transform, new Vector2(0f, 0f), new Vector2(400, 45));
            var btnRndSeed = CreateButton("BtnRndSeed", setupPanel.transform, "RANDOM", new Color(0.3f, 0.5f, 0.8f), 45);
            var rndRect = btnRndSeed.GetComponent<RectTransform>();
            rndRect.anchoredPosition = new Vector2(275f, 0f);
            rndRect.sizeDelta = new Vector2(110, 45);

            // Difficulty
            CreateText("LblDiff", setupPanel.transform, "Starting Resources:", 22, new Vector2(-400f, -70f), new Vector2(300, 45));
            var ddDiff = CreateDropdown("DropdownDiff", setupPanel.transform, new Vector2(60f, -70f), new Vector2(520, 45));

            // Details preview
            var detailsText = CreateText("MapDetails", setupPanel.transform, "Map preview info...", 20, new Vector2(0f, -150f), new Vector2(850, 70));
            detailsText.alignment = TextAlignmentOptions.Center;
            detailsText.color = new Color(0.7f, 0.85f, 1f);

            // Action Buttons
            var btnStartGame = CreateButton("BtnStartGame", setupPanel.transform, "START GAME", new Color(0.15f, 0.7f, 0.3f), 60);
            var startRect = btnStartGame.GetComponent<RectTransform>();
            startRect.anchoredPosition = new Vector2(200f, -275f);
            startRect.sizeDelta = new Vector2(320, 60);

            var btnBackSetup = CreateButton("BtnBackSetup", setupPanel.transform, "BACK TO MENU", new Color(0.4f, 0.4f, 0.45f), 60);
            var backRect = btnBackSetup.GetComponent<RectTransform>();
            backRect.anchoredPosition = new Vector2(-200f, -275f);
            backRect.sizeDelta = new Vector2(260, 60);

            // C. Load Game Panel (Spacious 1200x720)
            GameObject loadPanel = CreatePanel("LoadGamePanel", canvasObj.transform, new Vector2(1200, 720), new Vector2(0.5f, 0.5f));
            loadPanel.GetComponent<Image>().color = new Color(0.10f, 0.13f, 0.19f, 0.98f);
            loadPanel.SetActive(false);

            var lpTitle = CreateText("Title", loadPanel.transform, "<b>SAVED GAMES BROWSER</b>", 32, new Vector2(0f, 300f), new Vector2(900, 50));
            lpTitle.alignment = TextAlignmentOptions.Center;

            // Scroll container for saves
            GameObject scrollObj = CreateUIElement("SaveListScroll", loadPanel.transform);
            var sRect = scrollObj.GetComponent<RectTransform>();
            sRect.anchoredPosition = new Vector2(-250f, 20f);
            sRect.sizeDelta = new Vector2(580, 450);
            var sImg = scrollObj.AddComponent<Image>();
            sImg.color = new Color(0.06f, 0.08f, 0.12f, 0.9f);
            var vList = scrollObj.AddComponent<VerticalLayoutGroup>();
            vList.padding = new RectOffset(10, 10, 10, 10);
            vList.spacing = 6;
            vList.childAlignment = TextAnchor.UpperCenter;
            vList.childControlHeight = false;
            vList.childControlWidth = true;

            var noSavesTxt = CreateText("NoSavesText", scrollObj.transform, "No saved games found.", 22, Vector2.zero, new Vector2(500, 50));
            noSavesTxt.alignment = TextAlignmentOptions.Center;
            noSavesTxt.color = Color.gray;

            // Details on right
            var saveDetailsTxt = CreateText("SaveDetails", loadPanel.transform, "Select a save file to view details.", 22, new Vector2(300f, 20f), new Vector2(460, 450));
            saveDetailsTxt.alignment = TextAlignmentOptions.TopLeft;

            var btnLoadSave = CreateButton("BtnLoadSave", loadPanel.transform, "LOAD SAVE", new Color(0.2f, 0.6f, 0.9f), 55);
            var lRect = btnLoadSave.GetComponent<RectTransform>();
            lRect.anchoredPosition = new Vector2(160f, -285f);
            lRect.sizeDelta = new Vector2(240, 55);

            var btnDelSave = CreateButton("BtnDeleteSave", loadPanel.transform, "DELETE", new Color(0.7f, 0.2f, 0.2f), 55);
            var dRect = btnDelSave.GetComponent<RectTransform>();
            dRect.anchoredPosition = new Vector2(410f, -285f);
            dRect.sizeDelta = new Vector2(180, 55);

            var btnBackLoad = CreateButton("BtnBackLoad", loadPanel.transform, "BACK TO MENU", new Color(0.4f, 0.4f, 0.45f), 55);
            var blRect = btnBackLoad.GetComponent<RectTransform>();
            blRect.anchoredPosition = new Vector2(-360f, -285f);
            blRect.sizeDelta = new Vector2(240, 55);

            // D. Duel Setup Panel (1100x650)
            GameObject duelPanel = CreatePanel("DuelSetupPanel", canvasObj.transform, new Vector2(1100, 650), new Vector2(0.5f, 0.5f));
            duelPanel.GetComponent<Image>().color = new Color(0.10f, 0.13f, 0.19f, 0.98f);
            duelPanel.SetActive(false);

            var dpTitle = CreateText("Title", duelPanel.transform, "<b>QUICK DUEL ARENA</b>", 32, new Vector2(0f, 260f), new Vector2(800, 50));
            dpTitle.alignment = TextAlignmentOptions.Center;

            CreateText("LblPreset", duelPanel.transform, "Army Matchup:", 22, new Vector2(-350f, 180f), new Vector2(250, 45));
            var ddDuel = CreateDropdown("DropdownDuelPreset", duelPanel.transform, new Vector2(60f, 180f), new Vector2(500, 45));

            var duelDetailsTxt = CreateText("DuelDetails", duelPanel.transform, "Matchup armies preview...", 20, new Vector2(0f, 0f), new Vector2(850, 240));
            duelDetailsTxt.alignment = TextAlignmentOptions.TopLeft;

            var btnStartDuel = CreateButton("BtnStartDuel", duelPanel.transform, "ENTER BATTLE", new Color(0.85f, 0.35f, 0.1f), 60);
            var sdRect = btnStartDuel.GetComponent<RectTransform>();
            sdRect.anchoredPosition = new Vector2(180f, -240f);
            sdRect.sizeDelta = new Vector2(300, 60);

            var btnBackDuel = CreateButton("BtnBackDuel", duelPanel.transform, "BACK TO MENU", new Color(0.4f, 0.4f, 0.45f), 60);
            var bdRect = btnBackDuel.GetComponent<RectTransform>();
            bdRect.anchoredPosition = new Vector2(-180f, -240f);
            bdRect.sizeDelta = new Vector2(240, 60);

            // E. Multiplayer Panel (800x550)
            GameObject multiPanel = CreatePanel("MultiplayerPanel", canvasObj.transform, new Vector2(800, 550), new Vector2(0.5f, 0.5f));
            multiPanel.GetComponent<Image>().color = new Color(0.10f, 0.13f, 0.19f, 0.98f);
            multiPanel.SetActive(false);

            var mpTitle = CreateText("Title", multiPanel.transform, "<b>ONLINE & LAN MULTIPLAYER</b>", 30, new Vector2(0f, 210f), new Vector2(700, 50));
            mpTitle.alignment = TextAlignmentOptions.Center;

            var btnHost = CreateButton("BtnHost", multiPanel.transform, "HOST GAME (AS PLAYER 1 - HAVEN)", new Color(0.18f, 0.58f, 0.35f), 60);
            var hRect = btnHost.GetComponent<RectTransform>();
            hRect.anchoredPosition = new Vector2(0f, 105f);
            hRect.sizeDelta = new Vector2(560, 60);

            CreateText("LblIp", multiPanel.transform, "Host IP Address:", 20, new Vector2(-150f, 25f), new Vector2(220, 45));
            var inputIp = CreateInputField("InputJoinIp", multiPanel.transform, new Vector2(100f, 25f), new Vector2(300, 45));
            inputIp.text = "127.0.0.1";

            var btnJoin = CreateButton("BtnJoin", multiPanel.transform, "JOIN GAME (AS PLAYER 2 - NECRO)", new Color(0.20f, 0.55f, 0.85f), 60);
            var jRect = btnJoin.GetComponent<RectTransform>();
            jRect.anchoredPosition = new Vector2(0f, -55f);
            jRect.sizeDelta = new Vector2(560, 60);

            var btnBackMulti = CreateButton("BtnBackMulti", multiPanel.transform, "BACK TO MENU", new Color(0.4f, 0.4f, 0.45f), 55);
            var bmRect = btnBackMulti.GetComponent<RectTransform>();
            bmRect.anchoredPosition = new Vector2(0f, -185f);
            bmRect.sizeDelta = new Vector2(260, 55);

            // F. Settings Panel (750x550)
            GameObject setPanel = CreatePanel("SettingsPanel", canvasObj.transform, new Vector2(750, 550), new Vector2(0.5f, 0.5f));
            setPanel.GetComponent<Image>().color = new Color(0.10f, 0.13f, 0.19f, 0.98f);
            setPanel.SetActive(false);

            var stTitle = CreateText("Title", setPanel.transform, "<b>SETTINGS</b>", 32, new Vector2(0f, 210f), new Vector2(600, 50));
            stTitle.alignment = TextAlignmentOptions.Center;

            CreateText("LblVol", setPanel.transform, "Master Volume:", 22, new Vector2(-160f, 80f), new Vector2(250, 45));
            var sliderVol = CreateSlider("SliderVol", setPanel.transform, new Vector2(120f, 80f), new Vector2(300, 30));

            var toggleObj = CreateUIElement("ToggleFullscreen", setPanel.transform);
            var togRect = toggleObj.GetComponent<RectTransform>();
            togRect.anchoredPosition = new Vector2(0f, -10f);
            togRect.sizeDelta = new Vector2(350, 45);
            var toggle = toggleObj.AddComponent<Toggle>();
            var togTxt = CreateText("TogText", toggleObj.transform, " Fullscreen Mode", 22, new Vector2(20f, 0f), new Vector2(300, 45));

            var btnBackSet = CreateButton("BtnBackSet", setPanel.transform, "BACK TO MENU", new Color(0.4f, 0.4f, 0.45f), 55);
            var bsRect = btnBackSet.GetComponent<RectTransform>();
            bsRect.anchoredPosition = new Vector2(0f, -190f);
            bsRect.sizeDelta = new Vector2(260, 55);

            // Wire Serialized Fields on MainMenuUI using SerializedObject
            SerializedObject so = new SerializedObject(uiManager);
            so.FindProperty("mainPanel").objectReferenceValue = mainPanel;
            so.FindProperty("gameSetupPanel").objectReferenceValue = setupPanel;
            so.FindProperty("loadGamePanel").objectReferenceValue = loadPanel;
            so.FindProperty("duelSetupPanel").objectReferenceValue = duelPanel;
            so.FindProperty("multiplayerPanel").objectReferenceValue = multiPanel;
            so.FindProperty("settingsPanel").objectReferenceValue = setPanel;

            // Navigation Buttons
            so.FindProperty("btnCampaign").objectReferenceValue = btnCampaign;
            so.FindProperty("btnMultiplayer").objectReferenceValue = btnMultiplayer;
            so.FindProperty("btnDuel").objectReferenceValue = btnDuel;
            so.FindProperty("btnLoad").objectReferenceValue = btnLoad;
            so.FindProperty("btnSettings").objectReferenceValue = btnSettings;
            so.FindProperty("btnQuit").objectReferenceValue = btnQuit;

            // Sub-Panel Buttons
            so.FindProperty("btnStartGame").objectReferenceValue = btnStartGame;
            so.FindProperty("btnBackSetup").objectReferenceValue = btnBackSetup;
            so.FindProperty("btnRndSeed").objectReferenceValue = btnRndSeed;
            so.FindProperty("btnBackLoad").objectReferenceValue = btnBackLoad;
            so.FindProperty("btnStartDuel").objectReferenceValue = btnStartDuel;
            so.FindProperty("btnBackDuel").objectReferenceValue = btnBackDuel;
            so.FindProperty("btnBackMulti").objectReferenceValue = btnBackMulti;
            so.FindProperty("btnBackSet").objectReferenceValue = btnBackSet;

            // Setup Controls
            so.FindProperty("mapSizeDropdown").objectReferenceValue = ddSize;
            so.FindProperty("p1FactionDropdown").objectReferenceValue = ddP1;
            so.FindProperty("p2FactionDropdown").objectReferenceValue = ddP2;
            so.FindProperty("seedInputField").objectReferenceValue = inputSeed;
            so.FindProperty("difficultyDropdown").objectReferenceValue = ddDiff;
            so.FindProperty("mapDetailsText").objectReferenceValue = detailsText;

            // Load Controls
            so.FindProperty("saveListContainer").objectReferenceValue = scrollObj.transform;
            so.FindProperty("noSavesText").objectReferenceValue = noSavesTxt;
            so.FindProperty("selectedSaveDetailsText").objectReferenceValue = saveDetailsTxt;
            so.FindProperty("loadSelectedSaveButton").objectReferenceValue = btnLoadSave;
            so.FindProperty("deleteSelectedSaveButton").objectReferenceValue = btnDelSave;

            // Duel Controls
            so.FindProperty("duelPresetDropdown").objectReferenceValue = ddDuel;
            so.FindProperty("duelDetailsText").objectReferenceValue = duelDetailsTxt;

            // Settings Controls
            so.FindProperty("masterVolumeSlider").objectReferenceValue = sliderVol;
            so.FindProperty("fullscreenToggle").objectReferenceValue = toggle;

            // Multiplayer Controls
            so.FindProperty("btnHost").objectReferenceValue = btnHost;
            so.FindProperty("btnJoin").objectReferenceValue = btnJoin;
            so.FindProperty("inputJoinIp").objectReferenceValue = inputIp;
            so.ApplyModifiedProperties();

            // Save Scene
            EditorSceneManager.SaveScene(newScene, scenePath);
            Debug.Log($"[MainMenuSceneBuilder] Successfully built and saved {scenePath} with bottom-left anchor layout!");

            // Update Build Settings
            UpdateBuildSettings(scenePath);
        }

        private static void UpdateBuildSettings(string mainScenePath)
        {
            var scenes = new EditorBuildSettingsScene[]
            {
                new EditorBuildSettingsScene(mainScenePath, true),
                new EditorBuildSettingsScene("Assets/Scenes/WorldMapScene.unity", true),
                new EditorBuildSettingsScene("Assets/Scenes/SampleScene.unity", true)
            };
            EditorBuildSettings.scenes = scenes;
            Debug.Log("[MainMenuSceneBuilder] Updated EditorBuildSettings with 0: MainMenuScene, 1: WorldMapScene, 2: SampleScene (Battle)");
        }

        #region Helpers
        private static GameObject CreateUIElement(string name, Transform parent)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<RectTransform>();
            return go;
        }

        private static GameObject CreatePanel(string name, Transform parent, Vector2 size, Vector2 anchor)
        {
            GameObject go = CreateUIElement(name, parent);
            var rect = go.GetComponent<RectTransform>();
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = new Color(0.1f, 0.12f, 0.18f, 0.95f);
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

        private static Button CreateButton(string name, Transform parent, string label, Color color, float height = 55)
        {
            GameObject go = CreateUIElement(name, parent);
            var rect = go.GetComponent<RectTransform>();
            rect.sizeDelta = new Vector2(400, height);

            var layout = go.AddComponent<LayoutElement>();
            layout.minHeight = height;
            layout.preferredHeight = height;
            layout.flexibleHeight = 0;
            layout.minWidth = 280;
            layout.preferredWidth = 400;

            var img = go.AddComponent<Image>();
            img.color = color;
            var btn = go.AddComponent<Button>();

            var colors = btn.colors;
            colors.highlightedColor = color * 1.25f;
            colors.pressedColor = color * 0.75f;
            btn.colors = colors;

            var txt = CreateText("Label", go.transform, $"<b>{label}</b>", 19, Vector2.zero, new Vector2(380, height));
            txt.alignment = TextAlignmentOptions.Center;
            txt.raycastTarget = false;
            return btn;
        }

        private static TMP_Dropdown CreateDropdown(string name, Transform parent, Vector2 pos, Vector2 size)
        {
            var res = new TMP_DefaultControls.Resources();
            GameObject go = TMP_DefaultControls.CreateDropdown(res);
            go.name = name;
            go.transform.SetParent(parent, false);

            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;

            var img = go.GetComponent<Image>();
            if (img != null) img.color = new Color(0.16f, 0.20f, 0.27f, 1f);

            var dd = go.GetComponent<TMP_Dropdown>();
            if (dd.captionText != null)
            {
                dd.captionText.fontSize = 20;
                dd.captionText.color = Color.white;
            }
            if (dd.itemText != null)
            {
                dd.itemText.fontSize = 18;
            }

            return dd;
        }

        private static TMP_InputField CreateInputField(string name, Transform parent, Vector2 pos, Vector2 size)
        {
            var res = new TMP_DefaultControls.Resources();
            GameObject go = TMP_DefaultControls.CreateInputField(res);
            go.name = name;
            go.transform.SetParent(parent, false);

            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;

            var img = go.GetComponent<Image>();
            if (img != null) img.color = new Color(0.16f, 0.20f, 0.27f, 1f);

            var input = go.GetComponent<TMP_InputField>();
            if (input.textComponent != null)
            {
                input.textComponent.fontSize = 20;
                input.textComponent.color = Color.white;
            }

            return input;
        }

        private static Slider CreateSlider(string name, Transform parent, Vector2 pos, Vector2 size)
        {
            GameObject go = CreateUIElement(name, parent);
            var rect = go.GetComponent<RectTransform>();
            rect.anchoredPosition = pos;
            rect.sizeDelta = size;
            var img = go.AddComponent<Image>();
            img.color = new Color(0.2f, 0.25f, 0.3f);
            var slider = go.AddComponent<Slider>();
            slider.minValue = 0f;
            slider.maxValue = 1f;
            slider.value = 1f;
            return slider;
        }

        private static void StretchFull(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;
        }
        #endregion
    }
}
