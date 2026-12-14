using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using HommClone.Audio;

namespace HommClone.UI
{
    /// <summary>
    /// Top-Center HoMM V Medieval Toast Notification Banner UI.
    /// Renders compact beveled dark-iron banners cleanly below the top Resource Bar
    /// with semantic gold/emerald/amber accent stripes, zero click blocking, smooth fade/slide
    /// transitions, and a clean non-overlapping multi-toast stack.
    /// </summary>
    public class WorldNotificationUI : MonoBehaviour
    {
        public static WorldNotificationUI Instance { get; private set; }

        [Header("Audio Settings")]
        [SerializeField] private AudioClip defaultNotificationSound;

        private const int MaxVisibleBanners = 3;
        private const float BannerWidth = 460f;
        private const float TopAnchorY = -58f; // Clears 46px ResourceBarUI cleanly with 12px breathing room
        private const float StackGap = 8f;
        private const float FadeInDuration = 0.22f;
        private const float FadeOutDuration = 0.30f;

        private sealed class NotificationItem
        {
            public string Title;
            public string Details;
            public Sprite Icon;
            public AudioClip Sound;
            public Color AccentColor;
        }

        private sealed class BannerSlot
        {
            public GameObject RootObj;
            public RectTransform Rect;
            public CanvasGroup Group;
            public Outline OuterOutline;
            public Image LeftStripe;
            public Image TopHairline;
            public GameObject IconFrameObj;
            public Image IconImg;
            public Outline IconOutline;
            public RectTransform TextContainerRect;
            public TextMeshProUGUI TitleText;
            public RectTransform TitleRect;
            public RectTransform RuleRect;
            public TextMeshProUGUI DetailsText;
            public RectTransform DetailsRect;

            public bool Active;
            public float Height;
            public float Age;
            public float HoldDuration;
            public float CurrentY;
            public float TargetY;
        }

        private GameObject _canvasObj;
        private readonly List<BannerSlot> _slots = new List<BannerSlot>(MaxVisibleBanners);
        private readonly List<BannerSlot> _activeOrder = new List<BannerSlot>(MaxVisibleBanners);
        private readonly Queue<NotificationItem> _pendingQueue = new Queue<NotificationItem>();

        private string _lastQueuedKey = "";
        private float _lastQueuedTime = -10f;

        private static readonly Color SemanticGold = new Color(0.95f, 0.80f, 0.36f, 1f);
        private static readonly Color SemanticEmerald = new Color(0.26f, 0.82f, 0.46f, 1f);
        private static readonly Color SemanticAmber = new Color(0.92f, 0.64f, 0.24f, 1f);
        private static readonly Color SemanticCrimson = new Color(0.88f, 0.30f, 0.26f, 1f);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            CreateBannerHUD();
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public static WorldNotificationUI GetOrCreateInstance()
        {
            if (Instance == null)
            {
                var existing = FindFirstObjectByType<WorldNotificationUI>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject obj = new GameObject("WorldNotificationUI_Manager");
                    Instance = obj.AddComponent<WorldNotificationUI>();
                }
            }
            return Instance;
        }

        /// <summary>
        /// Displays a top-center HoMM V medieval notification banner for world map events
        /// (resource pickups, landmarks, spells, chests, XP, captures, turn alerts).
        /// </summary>
        public static void ShowNotification(string title, string details, Sprite icon = null, AudioClip sound = null, Color? accentColor = null)
        {
            var manager = GetOrCreateInstance();
            if (manager == null) return;

            string safeTitle = MedievalUITheme.SanitizeAscii(title ?? "");
            string safeDetails = MedievalUITheme.SanitizeAscii(details ?? "");
            string dedupeKey = safeTitle + "|" + safeDetails;
            float now = Time.unscaledTime;
            if (dedupeKey == manager._lastQueuedKey && (now - manager._lastQueuedTime) < 0.35f)
            {
                return;
            }
            manager._lastQueuedKey = dedupeKey;
            manager._lastQueuedTime = now;

            Color resolvedAccent = ResolveSemanticAccent(safeTitle, safeDetails, accentColor);
            manager._pendingQueue.Enqueue(new NotificationItem
            {
                Title = safeTitle,
                Details = safeDetails,
                Icon = icon,
                Sound = sound,
                AccentColor = resolvedAccent
            });

            manager.TryPumpQueue();
        }

        private void Update()
        {
            if (_activeOrder.Count == 0 && _pendingQueue.Count == 0)
            {
                if (_canvasObj != null && _canvasObj.activeSelf)
                {
                    _canvasObj.SetActive(false);
                }
                return;
            }

            float dt = Time.unscaledDeltaTime;
            RecomputeStackTargets();

            bool removedAny = false;
            for (int i = _activeOrder.Count - 1; i >= 0; i--)
            {
                BannerSlot slot = _activeOrder[i];
                slot.Age += dt;

                float fadeOutStart = FadeInDuration + slot.HoldDuration;
                float totalDuration = fadeOutStart + FadeOutDuration;

                if (slot.Age >= totalDuration)
                {
                    slot.Active = false;
                    slot.Group.alpha = 0f;
                    slot.RootObj.SetActive(false);
                    _activeOrder.RemoveAt(i);
                    removedAny = true;
                    continue;
                }

                float alpha;
                float slideOffset = 0f;
                if (slot.Age < FadeInDuration)
                {
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(slot.Age / FadeInDuration));
                    alpha = t;
                    slideOffset = Mathf.Lerp(14f, 0f, t);
                }
                else if (slot.Age < fadeOutStart)
                {
                    alpha = 1f;
                }
                else
                {
                    float t = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((slot.Age - fadeOutStart) / FadeOutDuration));
                    alpha = 1f - t;
                    slideOffset = Mathf.Lerp(0f, 10f, t);
                }

                slot.CurrentY = Mathf.Lerp(slot.CurrentY, slot.TargetY, Mathf.Clamp01(dt * 14f));
                slot.Rect.anchoredPosition = new Vector2(0f, slot.CurrentY + slideOffset);
                slot.Group.alpha = alpha;
            }

            if (removedAny || _pendingQueue.Count > 0)
            {
                TryPumpQueue();
            }

            if (_activeOrder.Count == 0 && _pendingQueue.Count == 0 && _canvasObj != null && _canvasObj.activeSelf)
            {
                _canvasObj.SetActive(false);
            }
        }

        private void TryPumpQueue()
        {
            if (_canvasObj == null) CreateBannerHUD();

            // If all 3 slots are occupied and new items are waiting, gently accelerate the oldest toast
            if (_pendingQueue.Count > 0 && _activeOrder.Count >= MaxVisibleBanners)
            {
                BannerSlot oldest = _activeOrder[0];
                float fadeOutStart = FadeInDuration + oldest.HoldDuration;
                if (oldest.Age < fadeOutStart - 0.15f)
                {
                    oldest.HoldDuration = Mathf.Max(0.45f, oldest.Age - FadeInDuration + 0.12f);
                }
                return;
            }

            while (_pendingQueue.Count > 0 && _activeOrder.Count < MaxVisibleBanners)
            {
                BannerSlot freeSlot = FindFreeSlot();
                if (freeSlot == null) break;

                NotificationItem item = _pendingQueue.Dequeue();
                if (item == null) continue;

                ActivateSlot(freeSlot, item);
            }
        }

        private BannerSlot FindFreeSlot()
        {
            for (int i = 0; i < _slots.Count; i++)
            {
                if (!_slots[i].Active) return _slots[i];
            }
            return null;
        }

        private void ActivateSlot(BannerSlot slot, NotificationItem item)
        {
            if (_canvasObj != null && !_canvasObj.activeSelf)
            {
                _canvasObj.SetActive(true);
            }

            // Activate slot while transparent so TMP OnEnable/font metrics are ready before measuring
            slot.Group.alpha = 0f;
            slot.RootObj.SetActive(true);

            string titleDisplay = string.IsNullOrEmpty(item.Title) ? "NOTIFICATION" : item.Title.ToUpperInvariant();
            slot.TitleText.text = $"<b>{titleDisplay}</b>";
            slot.TitleText.color = Color.Lerp(MedievalUITheme.GoldHighlight, item.AccentColor, 0.45f);
            slot.DetailsText.text = item.Details;

            slot.LeftStripe.color = item.AccentColor;
            slot.TopHairline.color = new Color(item.AccentColor.r, item.AccentColor.g, item.AccentColor.b, 0.72f);
            slot.OuterOutline.effectColor = Color.Lerp(MedievalUITheme.GoldHighlight, item.AccentColor, 0.35f);

            bool hasIcon = item.Icon != null;
            slot.IconFrameObj.SetActive(hasIcon);
            if (hasIcon)
            {
                slot.IconImg.sprite = item.Icon;
                slot.IconImg.color = Color.white;
                slot.IconOutline.effectColor = item.AccentColor;
            }

            float leftInset = hasIcon ? 68f : 18f;
            float rightInset = 16f;
            float textWidth = BannerWidth - leftInset - rightInset;

            slot.TextContainerRect.offsetMin = new Vector2(leftInset, 8f);
            slot.TextContainerRect.offsetMax = new Vector2(-rightInset, -8f);

            slot.DetailsText.ForceMeshUpdate();
            Vector2 pref = slot.DetailsText.GetPreferredValues(item.Details, textWidth, 0f);
            float detailsH = Mathf.Clamp(Mathf.Ceil(pref.y + 4f), 20f, 64f);
            float bannerH = Mathf.Clamp(10f + 20f + 6f + detailsH + 10f, 66f, 114f);

            slot.Height = bannerH;
            slot.Rect.sizeDelta = new Vector2(BannerWidth, bannerH);
            slot.TitleRect.anchoredPosition = new Vector2(0f, -2f);
            slot.TitleRect.sizeDelta = new Vector2(0f, 20f);
            slot.RuleRect.anchoredPosition = new Vector2(0f, -23f);
            slot.RuleRect.sizeDelta = new Vector2(0f, 1.5f);
            slot.DetailsRect.anchoredPosition = new Vector2(0f, -28f);
            slot.DetailsRect.sizeDelta = new Vector2(0f, detailsH);

            slot.Active = true;
            slot.Age = 0f;
            slot.HoldDuration = (item.Details.Contains("\n") || item.Details.Length > 68) ? 2.9f : 2.3f;
            slot.Group.alpha = 0f;

            _activeOrder.Add(slot);
            RecomputeStackTargets();
            slot.CurrentY = slot.TargetY;
            slot.Rect.anchoredPosition = new Vector2(0f, slot.CurrentY + 14f);
            slot.RootObj.SetActive(true);

            if (AudioManager.Instance != null)
            {
                AudioManager.Instance.PlayNotificationSound(item.Sound != null ? item.Sound : defaultNotificationSound);
            }
        }

        private void RecomputeStackTargets()
        {
            float cursorY = TopAnchorY;
            for (int i = 0; i < _activeOrder.Count; i++)
            {
                BannerSlot slot = _activeOrder[i];
                slot.TargetY = cursorY;
                cursorY -= (slot.Height + StackGap);
            }
        }

        private static Color ResolveSemanticAccent(string title, string details, Color? requested)
        {
            string upperTitle = (title ?? "").ToUpperInvariant();
            string lowerDetails = (details ?? "").ToLowerInvariant();

            if (upperTitle.Contains("FAIL") || upperTitle.Contains("ERROR") || upperTitle.Contains("DEFEAT"))
            {
                return SemanticCrimson;
            }
            if (lowerDetails.Contains("already visited") || lowerDetails.Contains("already masters") ||
                upperTitle.Contains("EMPTY") || upperTitle.Contains("RETRY") || upperTitle.Contains("WARNING"))
            {
                return SemanticAmber;
            }
            if (upperTitle.Contains("CAPTURED") || upperTitle.Contains("RECRUIT") || upperTitle.Contains("CONNECTED") ||
                upperTitle.Contains("STABLES") || upperTitle.Contains("GARDEN") || upperTitle.Contains("QUICK SAVE"))
            {
                return SemanticEmerald;
            }
            if (upperTitle.Contains("CAMPFIRE") || upperTitle.Contains("GOLD") || upperTitle.Contains("RESOURCE") ||
                upperTitle.Contains("TREASURE") || upperTitle.Contains("LEARNING") || upperTitle.Contains("ARTIFACT"))
            {
                return requested.HasValue ? Color.Lerp(requested.Value, SemanticGold, 0.30f) : SemanticGold;
            }

            if (requested.HasValue)
            {
                return Color.Lerp(requested.Value, SemanticGold, 0.18f);
            }
            return SemanticGold;
        }

        private void CreateBannerHUD()
        {
            if (_canvasObj != null) return;

            _canvasObj = new GameObject("WorldNotification_Canvas");
            _canvasObj.transform.SetParent(transform, false);

            Canvas canvas = _canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 105; // Above top ResourceBarUI, below right-click modals

            CanvasScaler scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            // Non-blocking root CanvasGroup (no GraphicRaycaster so clicks always pass through to the World Map)
            CanvasGroup rootGroup = _canvasObj.AddComponent<CanvasGroup>();
            rootGroup.blocksRaycasts = false;
            rootGroup.interactable = false;

            _slots.Clear();
            for (int i = 0; i < MaxVisibleBanners; i++)
            {
                _slots.Add(BuildBannerSlot(i));
            }

            _canvasObj.SetActive(false);
        }

        private BannerSlot BuildBannerSlot(int index)
        {
            BannerSlot slot = new BannerSlot();

            GameObject panelObj = new GameObject($"NotificationBanner_{index}", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            panelObj.transform.SetParent(_canvasObj.transform, false);

            slot.RootObj = panelObj;
            slot.Rect = panelObj.GetComponent<RectTransform>();
            slot.Rect.anchorMin = new Vector2(0.5f, 1f);
            slot.Rect.anchorMax = new Vector2(0.5f, 1f);
            slot.Rect.pivot = new Vector2(0.5f, 1f);
            slot.Rect.anchoredPosition = new Vector2(0f, TopAnchorY);
            slot.Rect.sizeDelta = new Vector2(BannerWidth, 68f);
            slot.Rect.localScale = Vector3.one;

            slot.Group = panelObj.GetComponent<CanvasGroup>();
            slot.Group.alpha = 0f;
            slot.Group.blocksRaycasts = false;
            slot.Group.interactable = false;

            Image outerBg = panelObj.GetComponent<Image>();
            MedievalUITheme.ApplyIronPanel(outerBg);
            outerBg.raycastTarget = false;

            slot.OuterOutline = panelObj.AddComponent<Outline>();
            slot.OuterOutline.effectColor = MedievalUITheme.GoldHighlight;
            slot.OuterOutline.effectDistance = new Vector2(1.6f, -1.6f);

            Shadow shadow = panelObj.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.68f);
            shadow.effectDistance = new Vector2(0f, -5f);

            // Recessed Inner Well
            GameObject wellObj = new GameObject("InnerWell", typeof(RectTransform), typeof(Image));
            wellObj.transform.SetParent(panelObj.transform, false);
            RectTransform wellRect = wellObj.GetComponent<RectTransform>();
            wellRect.anchorMin = Vector2.zero;
            wellRect.anchorMax = Vector2.one;
            wellRect.offsetMin = new Vector2(5f, 5f);
            wellRect.offsetMax = new Vector2(-5f, -5f);
            wellRect.localScale = Vector3.one;

            Image wellImg = wellObj.GetComponent<Image>();
            MedievalUITheme.ApplyInnerWell(wellImg);
            wellImg.raycastTarget = false;

            // Left Semantic Accent Stripe (5 px)
            GameObject stripeObj = new GameObject("LeftAccentStripe", typeof(RectTransform), typeof(Image));
            stripeObj.transform.SetParent(panelObj.transform, false);
            RectTransform stripeRect = stripeObj.GetComponent<RectTransform>();
            stripeRect.anchorMin = new Vector2(0f, 0f);
            stripeRect.anchorMax = new Vector2(0f, 1f);
            stripeRect.pivot = new Vector2(0f, 0.5f);
            stripeRect.offsetMin = new Vector2(4f, 5f);
            stripeRect.offsetMax = new Vector2(9f, -5f);
            stripeRect.localScale = Vector3.one;

            slot.LeftStripe = stripeObj.GetComponent<Image>();
            slot.LeftStripe.color = SemanticGold;
            slot.LeftStripe.raycastTarget = false;

            // Subtle Top Accent Hairline (2 px)
            GameObject hairObj = new GameObject("TopAccentLine", typeof(RectTransform), typeof(Image));
            hairObj.transform.SetParent(panelObj.transform, false);
            RectTransform hairRect = hairObj.GetComponent<RectTransform>();
            hairRect.anchorMin = new Vector2(0f, 1f);
            hairRect.anchorMax = new Vector2(1f, 1f);
            hairRect.pivot = new Vector2(0.5f, 1f);
            hairRect.offsetMin = new Vector2(4f, -6f);
            hairRect.offsetMax = new Vector2(-4f, -4f);
            hairRect.localScale = Vector3.one;

            slot.TopHairline = hairObj.GetComponent<Image>();
            slot.TopHairline.color = SemanticGold;
            slot.TopHairline.raycastTarget = false;

            // Optional Framed Icon Box (hidden cleanly when icon == null)
            slot.IconFrameObj = new GameObject("IconFrame", typeof(RectTransform), typeof(Image));
            slot.IconFrameObj.transform.SetParent(panelObj.transform, false);
            RectTransform iconFrameRect = slot.IconFrameObj.GetComponent<RectTransform>();
            iconFrameRect.anchorMin = new Vector2(0f, 0.5f);
            iconFrameRect.anchorMax = new Vector2(0f, 0.5f);
            iconFrameRect.pivot = new Vector2(0f, 0.5f);
            iconFrameRect.anchoredPosition = new Vector2(16f, 0f);
            iconFrameRect.sizeDelta = new Vector2(42f, 42f);
            iconFrameRect.localScale = Vector3.one;

            Image iconFrameBg = slot.IconFrameObj.GetComponent<Image>();
            iconFrameBg.color = new Color(0.06f, 0.06f, 0.08f, 1f);
            iconFrameBg.raycastTarget = false;

            slot.IconOutline = slot.IconFrameObj.AddComponent<Outline>();
            slot.IconOutline.effectColor = SemanticGold;
            slot.IconOutline.effectDistance = new Vector2(1.4f, -1.4f);

            GameObject iconObj = new GameObject("Icon", typeof(RectTransform), typeof(Image));
            iconObj.transform.SetParent(slot.IconFrameObj.transform, false);
            RectTransform iconRect = iconObj.GetComponent<RectTransform>();
            iconRect.anchorMin = Vector2.zero;
            iconRect.anchorMax = Vector2.one;
            iconRect.offsetMin = new Vector2(3f, 3f);
            iconRect.offsetMax = new Vector2(-3f, -3f);
            iconRect.localScale = Vector3.one;

            slot.IconImg = iconObj.GetComponent<Image>();
            slot.IconImg.preserveAspect = true;
            slot.IconImg.raycastTarget = false;

            // Text Container
            GameObject textContainer = new GameObject("TextContainer", typeof(RectTransform));
            textContainer.transform.SetParent(panelObj.transform, false);
            slot.TextContainerRect = textContainer.GetComponent<RectTransform>();
            slot.TextContainerRect.anchorMin = Vector2.zero;
            slot.TextContainerRect.anchorMax = Vector2.one;
            slot.TextContainerRect.offsetMin = new Vector2(18f, 8f);
            slot.TextContainerRect.offsetMax = new Vector2(-16f, -8f);
            slot.TextContainerRect.localScale = Vector3.one;

            // Bold Gold/Accent Title
            GameObject titleObj = new GameObject("TitleText", typeof(RectTransform), typeof(TextMeshProUGUI));
            titleObj.transform.SetParent(textContainer.transform, false);
            slot.TitleRect = titleObj.GetComponent<RectTransform>();
            slot.TitleRect.anchorMin = new Vector2(0f, 1f);
            slot.TitleRect.anchorMax = new Vector2(1f, 1f);
            slot.TitleRect.pivot = new Vector2(0f, 1f);
            slot.TitleRect.anchoredPosition = new Vector2(0f, -2f);
            slot.TitleRect.sizeDelta = new Vector2(0f, 20f);
            slot.TitleRect.localScale = Vector3.one;

            slot.TitleText = titleObj.GetComponent<TextMeshProUGUI>();
            slot.TitleText.fontSize = 13.5f;
            slot.TitleText.alignment = TextAlignmentOptions.MidlineLeft;
            slot.TitleText.color = MedievalUITheme.GoldHighlight;
            slot.TitleText.textWrappingMode = TextWrappingModes.NoWrap;
            slot.TitleText.overflowMode = TextOverflowModes.Ellipsis;
            slot.TitleText.raycastTarget = false;

            // Subtle Thin Gold Divider Rule
            GameObject ruleObj = new GameObject("TitleRule", typeof(RectTransform), typeof(Image));
            ruleObj.transform.SetParent(textContainer.transform, false);
            slot.RuleRect = ruleObj.GetComponent<RectTransform>();
            slot.RuleRect.anchorMin = new Vector2(0f, 1f);
            slot.RuleRect.anchorMax = new Vector2(1f, 1f);
            slot.RuleRect.pivot = new Vector2(0f, 1f);
            slot.RuleRect.anchoredPosition = new Vector2(0f, -23f);
            slot.RuleRect.sizeDelta = new Vector2(0f, 1.5f);
            slot.RuleRect.localScale = Vector3.one;

            Image ruleImg = ruleObj.GetComponent<Image>();
            ruleImg.color = new Color(0.78f, 0.62f, 0.28f, 0.42f);
            ruleImg.raycastTarget = false;

            // Crisp Warm Ivory Details
            GameObject detailsObj = new GameObject("DetailsText", typeof(RectTransform), typeof(TextMeshProUGUI));
            detailsObj.transform.SetParent(textContainer.transform, false);
            slot.DetailsRect = detailsObj.GetComponent<RectTransform>();
            slot.DetailsRect.anchorMin = new Vector2(0f, 1f);
            slot.DetailsRect.anchorMax = new Vector2(1f, 1f);
            slot.DetailsRect.pivot = new Vector2(0f, 1f);
            slot.DetailsRect.anchoredPosition = new Vector2(0f, -28f);
            slot.DetailsRect.sizeDelta = new Vector2(0f, 24f);
            slot.DetailsRect.localScale = Vector3.one;

            slot.DetailsText = detailsObj.GetComponent<TextMeshProUGUI>();
            slot.DetailsText.fontSize = 13.5f;
            slot.DetailsText.lineSpacing = 3f;
            slot.DetailsText.alignment = TextAlignmentOptions.TopLeft;
            slot.DetailsText.color = MedievalUITheme.IvoryLight;
            slot.DetailsText.textWrappingMode = TextWrappingModes.Normal;
            slot.DetailsText.raycastTarget = false;

            panelObj.SetActive(false);
            return slot;
        }
    }
}
