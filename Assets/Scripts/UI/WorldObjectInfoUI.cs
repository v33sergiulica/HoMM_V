using UnityEngine;
using UnityEngine.UI;
using TMPro;

namespace HommClone.UI
{
    /// <summary>
    /// Right-Click Info Tooltip Modal UI for World Map objects.
    /// Displays rich descriptions, titles, icons, and attributes when right-clicking on map objects.
    /// </summary>
    public class WorldObjectInfoUI : MonoBehaviour
    {
        public static WorldObjectInfoUI Instance { get; private set; }

        private GameObject _canvasObj;
        private GameObject _panel;
        private RectTransform _panelRect;
        private Image _panelBg;
        private Outline _panelOutline;
        private TextMeshProUGUI _titleText;
        private TextMeshProUGUI _descText;
        private Image _iconImg;
        private Outline _iconOutline;
        private GameObject _iconFrameObj;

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

        public static WorldObjectInfoUI GetOrCreateInstance()
        {
            if (Instance == null)
            {
                var existing = FindFirstObjectByType<WorldObjectInfoUI>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject obj = new GameObject("WorldObjectInfoUI_Manager");
                    Instance = obj.AddComponent<WorldObjectInfoUI>();
                }
            }
            return Instance;
        }

        public bool IsShowing => _panel != null && _panel.activeSelf;

        public void ShowInfo(string title, string description, Sprite icon = null, Color? accentColor = null)
        {
            if (_panel == null) BuildUI();

            Color accent = accentColor.HasValue ? accentColor.Value : new Color(1f, 0.85f, 0.3f);
            _titleText.text = $"<b><color=#{ColorUtility.ToHtmlStringRGB(accent)}>{title.ToUpper()}</color></b>";
            _descText.text = description;

            _panelOutline.effectColor = accent * 0.85f;
            _iconOutline.effectColor = accent;

            if (icon != null)
            {
                _iconFrameObj.SetActive(true);
                _iconImg.sprite = icon;
                _iconImg.color = Color.white;

                // Adjust text margin for left icon
                RectTransform descRect = _descText.GetComponent<RectTransform>();
                descRect.offsetMin = new Vector2(74f, 25f);
            }
            else
            {
                _iconFrameObj.SetActive(false);
                RectTransform descRect = _descText.GetComponent<RectTransform>();
                descRect.offsetMin = new Vector2(16f, 25f);
            }

            // Position panel centered in the lower-middle of the screen (or follow mouse)
            _panelRect.anchoredPosition = new Vector2(0f, 60f);
            _panel.SetActive(true);
        }

        public void HideInfo()
        {
            if (_panel != null)
            {
                _panel.SetActive(false);
            }
        }

        private void BuildUI()
        {
            if (_canvasObj != null) return;

            _canvasObj = new GameObject("WorldObjectInfo_Canvas");
            _canvasObj.transform.SetParent(transform, false);

            Canvas canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 110; // Renders on top of all HUD elements
            _canvasObj.AddComponent<CanvasScaler>();
            _canvasObj.AddComponent<GraphicRaycaster>();

            // Tooltip Modal Panel
            _panel = new GameObject("InfoPanel");
            _panel.transform.SetParent(_canvasObj.transform, false);

            _panelRect = _panel.AddComponent<RectTransform>();
            _panelRect.anchorMin = new Vector2(0.5f, 0.5f);
            _panelRect.anchorMax = new Vector2(0.5f, 0.5f);
            _panelRect.pivot = new Vector2(0.5f, 0.5f);
            _panelRect.anchoredPosition = new Vector2(0f, 0f);
            _panelRect.sizeDelta = new Vector2(400f, 200f);

            _panelBg = _panel.AddComponent<Image>();
            _panelBg.color = new Color(0.08f, 0.08f, 0.12f, 0.96f); // Dark obsidian

            _panelOutline = _panel.AddComponent<Outline>();
            _panelOutline.effectColor = new Color(0.9f, 0.75f, 0.3f, 0.9f);
            _panelOutline.effectDistance = new Vector2(2.5f, 2.5f);

            // Title Header
            GameObject titleObj = new GameObject("TitleText");
            titleObj.transform.SetParent(_panel.transform, false);
            RectTransform titleRect = titleObj.AddComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0f, 1f);
            titleRect.anchorMax = new Vector2(1f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -12f);
            titleRect.sizeDelta = new Vector2(-24f, 32f);

            _titleText = titleObj.AddComponent<TextMeshProUGUI>();
            _titleText.fontSize = 15;
            _titleText.alignment = TextAlignmentOptions.Center;
            _titleText.color = new Color(1f, 0.85f, 0.3f);

            // Left Icon Frame
            _iconFrameObj = new GameObject("IconFrame");
            _iconFrameObj.transform.SetParent(_panel.transform, false);
            RectTransform iconFrameRect = _iconFrameObj.AddComponent<RectTransform>();
            iconFrameRect.anchorMin = new Vector2(0f, 0.5f);
            iconFrameRect.anchorMax = new Vector2(0f, 0.5f);
            iconFrameRect.pivot = new Vector2(0f, 0.5f);
            iconFrameRect.anchoredPosition = new Vector2(14f, 0f);
            iconFrameRect.sizeDelta = new Vector2(50f, 50f);

            Image iconFrameBg = _iconFrameObj.AddComponent<Image>();
            iconFrameBg.color = new Color(0.05f, 0.05f, 0.08f, 1f);

            _iconOutline = _iconFrameObj.AddComponent<Outline>();
            _iconOutline.effectColor = new Color(1f, 0.85f, 0.3f);
            _iconOutline.effectDistance = new Vector2(1.5f, 1.5f);

            GameObject iconObj = new GameObject("Icon");
            iconObj.transform.SetParent(_iconFrameObj.transform, false);
            RectTransform iconRect = iconObj.AddComponent<RectTransform>();
            iconRect.anchorMin = Vector2.zero;
            iconRect.anchorMax = Vector2.one;
            iconRect.sizeDelta = Vector2.zero;

            _iconImg = iconObj.AddComponent<Image>();

            // Body Description Text
            GameObject descObj = new GameObject("DescText");
            descObj.transform.SetParent(_panel.transform, false);
            RectTransform descRect = descObj.AddComponent<RectTransform>();
            descRect.anchorMin = Vector2.zero;
            descRect.anchorMax = Vector2.one;
            descRect.offsetMin = new Vector2(74f, 25f);
            descRect.offsetMax = new Vector2(-16f, -44f);

            _descText = descObj.AddComponent<TextMeshProUGUI>();
            _descText.fontSize = 12.5f;
            _descText.alignment = TextAlignmentOptions.TopLeft;
            _descText.color = new Color(0.92f, 0.92f, 0.92f);
            _descText.textWrappingMode = TextWrappingModes.Normal;

            // Footer Hint
            GameObject footerObj = new GameObject("FooterText");
            footerObj.transform.SetParent(_panel.transform, false);
            RectTransform footerRect = footerObj.AddComponent<RectTransform>();
            footerRect.anchorMin = new Vector2(0f, 0f);
            footerRect.anchorMax = new Vector2(1f, 0f);
            footerRect.pivot = new Vector2(0.5f, 0f);
            footerRect.anchoredPosition = new Vector2(0f, 6f);
            footerRect.sizeDelta = new Vector2(0f, 18f);

            TextMeshProUGUI footerTxt = footerObj.AddComponent<TextMeshProUGUI>();
            footerTxt.fontSize = 10;
            footerTxt.alignment = TextAlignmentOptions.Center;
            footerTxt.color = new Color(0.6f, 0.6f, 0.6f);
            footerTxt.text = "<i>[ Click / Right-Click to dismiss ]</i>";

            _panel.SetActive(false);
        }
    }
}
