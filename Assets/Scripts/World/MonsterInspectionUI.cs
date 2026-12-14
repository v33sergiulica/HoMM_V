using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using TMPro;
using HommClone.Creatures;
using HommClone.UI;

namespace HommClone.World
{
    /// <summary>
    /// Compact HoMM V square medieval card for right-click Monster Stack inspection on the World Map.
    /// Displays strictly 3 centered elements: Creature Portrait, Creature Name, and Quantity band.
    /// </summary>
    public class MonsterInspectionUI : MonoBehaviour
    {
        public static MonsterInspectionUI Instance { get; private set; }

        private GameObject _canvasObj;
        private GameObject _panelObj;
        private Image _monsterIconImage;
        private TextMeshProUGUI _monsterTitleText;
        private TextMeshProUGUI _monsterQuantityText;
        private WorldMonsterStack _inspectingMonster;

        public WorldMonsterStack InspectingMonster => _inspectingMonster;
        public bool IsOpen => _canvasObj != null && _canvasObj.activeSelf;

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
            if (Instance == this)
            {
                Instance = null;
            }
        }

        private void Update()
        {
            if (!IsOpen) return;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                HideWindow();
                MedievalUITheme.ConsumeEscapeThisFrame();
            }
        }

        public static MonsterInspectionUI GetOrCreateInstance()
        {
            if (Instance == null)
            {
                var existing = FindFirstObjectByType<MonsterInspectionUI>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject obj = new GameObject("MonsterInspectionUI_Manager");
                    Instance = obj.AddComponent<MonsterInspectionUI>();
                }
            }
            return Instance;
        }

        public void ShowWindow(WorldMonsterStack monster)
        {
            if (monster == null) return;

            var infoUI = WorldObjectInfoUI.Instance;
            if (infoUI != null && infoUI.IsShowing)
            {
                infoUI.HideInfo();
            }

            if (_canvasObj == null) CreateUIWindow();
            if (_canvasObj != null)
            {
                _canvasObj.SetActive(true);
                RefreshData(monster);
            }
        }

        public void HideWindow()
        {
            _inspectingMonster = null;
            if (_canvasObj != null)
            {
                _canvasObj.SetActive(false);
            }
        }

        public static string GetVagueDescriptor(int count)
        {
            if (count <= 4) return "Few (1-4)";
            if (count <= 9) return "Several (5-9)";
            if (count <= 19) return "Pack (10-19)";
            if (count <= 49) return "Lots (20-49)";
            if (count <= 99) return "Horde (50-99)";
            if (count <= 249) return "Throng (100-249)";
            if (count <= 499) return "Swarm (250-499)";
            if (count <= 999) return "Zounds (500-999)";
            return "Legion (1000+)";
        }

        private void RefreshData(WorldMonsterStack monster)
        {
            _inspectingMonster = monster;
            if (monster == null) return;

            CreatureData data = monster.CreatureData;
            string cName = data != null && !string.IsNullOrEmpty(data.CreatureName)
                ? MedievalUITheme.SanitizeAscii(data.CreatureName)
                : "Hostile Stack";

            int count = Mathf.Max(1, monster.Count);
            var gdm = GameDataManager.Instance;
            HeroData activeHero = gdm != null ? gdm.GetActiveHero() : null;
            bool hasScouting = activeHero != null && activeHero.HasScouting();
            string quantityDisplay = hasScouting
                ? $"{count} - {GetVagueDescriptor(count)}"
                : GetVagueDescriptor(count);

            // 1. Portrait (LoadRealCreaturePortrait falling back to CreatureData.Icon)
            if (_monsterIconImage != null)
            {
                Sprite creatureSprite = data != null ? MedievalUITheme.LoadRealCreaturePortrait(data) : null;
                if (creatureSprite == null && data != null)
                {
                    creatureSprite = data.Icon;
                }

                if (creatureSprite != null)
                {
                    _monsterIconImage.sprite = creatureSprite;
                    _monsterIconImage.color = Color.white;
                }
                else
                {
                    _monsterIconImage.sprite = MedievalUITheme.IconStatAttack;
                    _monsterIconImage.color = new Color(0.86f, 0.34f, 0.28f, 1f);
                }
            }

            // 2. Creature Name
            if (_monsterTitleText != null)
            {
                _monsterTitleText.text = $"<b>{cName}</b>";
            }

            // 3. Quantity
            if (_monsterQuantityText != null)
            {
                _monsterQuantityText.text = quantityDisplay;
            }
        }

        private void CreateUIWindow()
        {
            if (_canvasObj != null) return;

            _canvasObj = new GameObject("MonsterInspection_Canvas");
            _canvasObj.transform.SetParent(transform, false);

            Canvas canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 115;

            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            _canvasObj.AddComponent<GraphicRaycaster>();

            // Fullscreen click-outside dismiss overlay (left-click & right-click)
            GameObject overlay = new GameObject("DismissOverlay", typeof(RectTransform), typeof(Image));
            overlay.transform.SetParent(_canvasObj.transform, false);
            RectTransform overRect = overlay.GetComponent<RectTransform>();
            overRect.anchorMin = Vector2.zero;
            overRect.anchorMax = Vector2.one;
            overRect.offsetMin = Vector2.zero;
            overRect.offsetMax = Vector2.zero;
            overRect.localScale = Vector3.one;

            Image overImg = overlay.GetComponent<Image>();
            overImg.color = new Color(0f, 0f, 0f, 0.32f);
            overImg.raycastTarget = true;

            EventTrigger trigger = overlay.AddComponent<EventTrigger>();
            EventTrigger.Entry clickEntry = new EventTrigger.Entry { eventID = EventTriggerType.PointerDown };
            clickEntry.callback.AddListener(_ => HideWindow());
            trigger.triggers.Add(clickEntry);

            // Compact Square Medieval Card (260 x 260)
            _panelObj = new GameObject("InspectionPanel", typeof(RectTransform), typeof(Image));
            _panelObj.transform.SetParent(_canvasObj.transform, false);
            RectTransform pRect = _panelObj.GetComponent<RectTransform>();
            pRect.anchorMin = new Vector2(0.5f, 0.5f);
            pRect.anchorMax = new Vector2(0.5f, 0.5f);
            pRect.pivot = new Vector2(0.5f, 0.5f);
            pRect.anchoredPosition = Vector2.zero;
            pRect.sizeDelta = new Vector2(260f, 260f);
            pRect.localScale = Vector3.one;

            Image outerBg = _panelObj.GetComponent<Image>();
            MedievalUITheme.ApplyIronPanel(outerBg);
            outerBg.raycastTarget = true;

            Outline outerTrim = _panelObj.AddComponent<Outline>();
            outerTrim.effectColor = MedievalUITheme.GoldHighlight;
            outerTrim.effectDistance = new Vector2(1.8f, -1.8f);

            Shadow outerShadow = _panelObj.AddComponent<Shadow>();
            outerShadow.effectColor = new Color(0f, 0f, 0f, 0.72f);
            outerShadow.effectDistance = new Vector2(0f, -6f);

            // Recessed Dark Inner Well
            GameObject innerWell = new GameObject("InnerWell", typeof(RectTransform), typeof(Image));
            innerWell.transform.SetParent(_panelObj.transform, false);
            RectTransform inRect = innerWell.GetComponent<RectTransform>();
            inRect.anchorMin = Vector2.zero;
            inRect.anchorMax = Vector2.one;
            inRect.offsetMin = new Vector2(10f, 10f);
            inRect.offsetMax = new Vector2(-10f, -10f);
            inRect.localScale = Vector3.one;

            Image wellImg = innerWell.GetComponent<Image>();
            MedievalUITheme.ApplyInnerWell(wellImg);
            wellImg.raycastTarget = false;

            Outline innerTrim = innerWell.AddComponent<Outline>();
            innerTrim.effectColor = new Color(0.76f, 0.60f, 0.28f, 0.55f);
            innerTrim.effectDistance = new Vector2(1f, -1f);

            // 1. Centered Framed Portrait (124 x 124) at top
            GameObject portraitFrame = new GameObject("PortraitFrame", typeof(RectTransform), typeof(Image));
            portraitFrame.transform.SetParent(innerWell.transform, false);
            RectTransform pfRect = portraitFrame.GetComponent<RectTransform>();
            pfRect.anchorMin = new Vector2(0.5f, 1f);
            pfRect.anchorMax = new Vector2(0.5f, 1f);
            pfRect.pivot = new Vector2(0.5f, 1f);
            pfRect.anchoredPosition = new Vector2(0f, -18f);
            pfRect.sizeDelta = new Vector2(124f, 124f);
            pfRect.localScale = Vector3.one;

            Image pfBg = portraitFrame.GetComponent<Image>();
            pfBg.color = new Color(0.06f, 0.05f, 0.07f, 1f);
            pfBg.raycastTarget = false;

            Outline crimsonBorder = portraitFrame.AddComponent<Outline>();
            crimsonBorder.effectColor = new Color(0.76f, 0.24f, 0.20f, 1f);
            crimsonBorder.effectDistance = new Vector2(2.2f, -2.2f);

            GameObject goldRim = new GameObject("GoldRim", typeof(RectTransform), typeof(Image));
            goldRim.transform.SetParent(portraitFrame.transform, false);
            RectTransform grRect = goldRim.GetComponent<RectTransform>();
            grRect.anchorMin = Vector2.zero;
            grRect.anchorMax = Vector2.one;
            grRect.offsetMin = new Vector2(-2f, -2f);
            grRect.offsetMax = new Vector2(2f, 2f);
            grRect.localScale = Vector3.one;
            Image grImg = goldRim.GetComponent<Image>();
            MedievalUITheme.ApplyBronzeFrame(grImg);
            grImg.raycastTarget = false;

            GameObject iconObj = new GameObject("MonsterIcon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(portraitFrame.transform, false);
            RectTransform iconRect = iconObj.GetComponent<RectTransform>();
            iconRect.anchorMin = Vector2.zero;
            iconRect.anchorMax = Vector2.one;
            iconRect.offsetMin = new Vector2(4f, 4f);
            iconRect.offsetMax = new Vector2(-4f, -4f);
            iconRect.localScale = Vector3.one;

            _monsterIconImage = iconObj.GetComponent<Image>();
            _monsterIconImage.preserveAspect = true;
            _monsterIconImage.raycastTarget = false;

            // 2. Centered Creature Name (bold gold/ivory, fontSize = 18)
            GameObject titleObj = new GameObject("MonsterTitle", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(innerWell.transform, false);
            RectTransform titleRect = titleObj.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0.5f, 1f);
            titleRect.anchorMax = new Vector2(0.5f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -154f);
            titleRect.sizeDelta = new Vector2(224f, 30f);
            titleRect.localScale = Vector3.one;

            _monsterTitleText = titleObj.GetComponent<TextMeshProUGUI>();
            _monsterTitleText.fontSize = 18f;
            _monsterTitleText.color = MedievalUITheme.GoldHighlight;
            _monsterTitleText.alignment = TextAlignmentOptions.Center;
            _monsterTitleText.textWrappingMode = TextWrappingModes.NoWrap;
            _monsterTitleText.overflowMode = TextOverflowModes.Ellipsis;
            _monsterTitleText.raycastTarget = false;

            // 3. Centered Quantity Band (ivory, fontSize = 15)
            GameObject qtyObj = new GameObject("MonsterQuantity", typeof(RectTransform), typeof(TextMeshProUGUI));
            qtyObj.transform.SetParent(innerWell.transform, false);
            RectTransform qtyRect = qtyObj.GetComponent<RectTransform>();
            qtyRect.anchorMin = new Vector2(0.5f, 1f);
            qtyRect.anchorMax = new Vector2(0.5f, 1f);
            qtyRect.pivot = new Vector2(0.5f, 1f);
            qtyRect.anchoredPosition = new Vector2(0f, -190f);
            qtyRect.sizeDelta = new Vector2(224f, 26f);
            qtyRect.localScale = Vector3.one;

            _monsterQuantityText = qtyObj.GetComponent<TextMeshProUGUI>();
            _monsterQuantityText.fontSize = 15f;
            _monsterQuantityText.color = MedievalUITheme.IvoryLight;
            _monsterQuantityText.alignment = TextAlignmentOptions.Center;
            _monsterQuantityText.textWrappingMode = TextWrappingModes.NoWrap;
            _monsterQuantityText.overflowMode = TextOverflowModes.Ellipsis;
            _monsterQuantityText.raycastTarget = false;

            // Small Wax-Seal X Close Button (28 x 28) in top-right corner
            GameObject closeBtnObj = new GameObject("CloseBtn", typeof(RectTransform), typeof(Image), typeof(Button));
            closeBtnObj.transform.SetParent(_panelObj.transform, false);
            RectTransform closeRect = closeBtnObj.GetComponent<RectTransform>();
            closeRect.anchorMin = new Vector2(1f, 1f);
            closeRect.anchorMax = new Vector2(1f, 1f);
            closeRect.pivot = new Vector2(1f, 1f);
            closeRect.anchoredPosition = new Vector2(-6f, -6f);
            closeRect.sizeDelta = new Vector2(28f, 28f);
            closeRect.localScale = Vector3.one;

            Button closeBtn = closeBtnObj.GetComponent<Button>();
            closeBtn.onClick.AddListener(HideWindow);
            MedievalUITheme.ApplyCloseButton(closeBtn);
        }
    }
}
