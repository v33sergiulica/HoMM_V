using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace HommClone.UI
{
    /// <summary>
    /// The ribbon that says whose turn begins: blue for player 1, red for player 2.
    /// </summary>
    public class TurnAnnouncementUI : MonoBehaviour
    {
        private const float RibbonWidth = 620f;
        private const float RibbonHeight = 84f;
        private const float FadeSeconds = 0.3f;
        private const float HoldSeconds = 1.5f;

        public static TurnAnnouncementUI Instance { get; private set; }

        private Image _ribbon;
        private TextMeshProUGUI _title;
        private CanvasGroup _canvasGroup;

        public bool IsShowing => _ribbon != null && _ribbon.gameObject.activeInHierarchy;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildUI();
        }

        private void BuildUI()
        {
            if (_ribbon != null) return;

            var canvasObject = new GameObject("TurnAnnouncement_Canvas", typeof(Canvas), typeof(CanvasScaler));
            canvasObject.transform.SetParent(transform, false);
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 80;
            MedievalUITheme.ConfigureCanvasScaler(canvasObject.GetComponent<CanvasScaler>());

            var ribbonObject = new GameObject("TurnRibbon", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            ribbonObject.transform.SetParent(canvasObject.transform, false);
            _ribbon = ribbonObject.GetComponent<Image>();
            _ribbon.raycastTarget = false;
            _ribbon.rectTransform.anchorMin = _ribbon.rectTransform.anchorMax = new Vector2(0.5f, 0.78f);
            _ribbon.rectTransform.sizeDelta = new Vector2(RibbonWidth, RibbonHeight);
            _canvasGroup = ribbonObject.GetComponent<CanvasGroup>();
            _canvasGroup.blocksRaycasts = false;

            _title = new GameObject("Title", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            _title.transform.SetParent(ribbonObject.transform, false);
            _title.rectTransform.anchorMin = new Vector2(0f, 1f - ParchmentArt.RibbonBand);
            _title.rectTransform.anchorMax = Vector2.one;
            _title.rectTransform.offsetMin = _title.rectTransform.offsetMax = Vector2.zero;
            _title.fontSize = 32f;
            _title.fontStyle = FontStyles.Bold;
            _title.alignment = TextAlignmentOptions.Center;
            _title.color = MedievalUITheme.GoldHighlight;
            _title.raycastTarget = false;

            ribbonObject.SetActive(false);
        }

        public void AnnounceTurn(int playerIndex, int day, Action onComplete = null)
        {
            BuildUI();
            _ribbon.sprite = playerIndex == 1 ? ParchmentArt.BlueRibbon : ParchmentArt.RedRibbon;
            ParchmentArt.FitRibbon(_ribbon, RibbonHeight);
            _title.text = $"Player {playerIndex}  -  Day {day}";

            StopAllCoroutines();
            StartCoroutine(ShowRibbon(onComplete));
        }

        private IEnumerator ShowRibbon(Action onComplete)
        {
            _ribbon.gameObject.SetActive(true);
            yield return Fade(0f, 1f);
            yield return new WaitForSeconds(HoldSeconds);
            yield return Fade(1f, 0f);
            _ribbon.gameObject.SetActive(false);
            onComplete?.Invoke();
        }

        private IEnumerator Fade(float from, float to)
        {
            for (float elapsed = 0f; elapsed < FadeSeconds; elapsed += Time.deltaTime)
            {
                _canvasGroup.alpha = Mathf.Lerp(from, to, elapsed / FadeSeconds);
                yield return null;
            }
            _canvasGroup.alpha = to;
        }
    }
}
