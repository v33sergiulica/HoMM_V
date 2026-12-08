using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using TMPro;
using UnityEngine.SceneManagement;
using HommClone.World;
using HommClone.Audio;
using HommClone.Network;

namespace HommClone.UI
{
    /// <summary>
    /// Displays an impressive, high-end Victory or Defeat end-game screen
    /// when a player achieves total domination or loses all heroes and castles.
    /// </summary>
    public class MatchResultUI : MonoBehaviour
    {
        public static MatchResultUI Instance { get; private set; }

        private GameObject _canvasObj;
        private Canvas _canvas;
        private CanvasGroup _canvasGroup;
        private bool _isShowing = false;

        public bool IsShowing => _isShowing;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
        }

        public static MatchResultUI GetOrCreateInstance()
        {
            if (Instance == null)
            {
                var existing = FindFirstObjectByType<MatchResultUI>();
                if (existing != null)
                {
                    Instance = existing;
                }
                else
                {
                    GameObject obj = new GameObject("MatchResultUI");
                    Instance = obj.AddComponent<MatchResultUI>();
                }
            }
            return Instance;
        }

        public void ShowResult(bool isVictory, int winnerPlayerIndex, string reason = "")
        {
            if (_isShowing) return;
            _isShowing = true;

            Debug.Log($"[MatchResultUI] Showing Match Result: isVictory={isVictory}, winner=P{winnerPlayerIndex}, reason='{reason}'");

            if (AudioManager.Instance != null)
            {
                if (isVictory)
                {
                    AudioManager.Instance.PlayVictorySound();
                }
                else
                {
                    AudioManager.Instance.PlayDefeatSound();
                }
            }

            CreateUI(isVictory, winnerPlayerIndex, reason);
            StartCoroutine(FadeInCoroutine());
        }

        private void CreateUI(bool isVictory, int winnerPlayerIndex, string reason)
        {
            if (_canvasObj != null) Destroy(_canvasObj);

            _canvasObj = new GameObject("MatchResultCanvas");
            _canvasObj.transform.SetParent(transform, false);

            _canvas = _canvasObj.AddComponent<Canvas>();
            _canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            _canvas.sortingOrder = 9999;

            var scaler = _canvasObj.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080);
            scaler.matchWidthOrHeight = 0.5f;

            _canvasObj.AddComponent<GraphicRaycaster>();
            _canvasGroup = _canvasObj.AddComponent<CanvasGroup>();
            _canvasGroup.alpha = 0f;

            // Fullscreen Dark Blurred Background Overlay
            GameObject bgObj = new GameObject("DarkOverlay");
            bgObj.transform.SetParent(_canvasObj.transform, false);
            var bgImg = bgObj.AddComponent<Image>();
            bgImg.color = new Color(0.04f, 0.05f, 0.08f, 0.94f);
            var bgRect = bgObj.GetComponent<RectTransform>();
            bgRect.anchorMin = Vector2.zero;
            bgRect.anchorMax = Vector2.one;
            bgRect.sizeDelta = Vector2.zero;

            // Main Modal Card
            GameObject cardObj = new GameObject("ResultCard");
            cardObj.transform.SetParent(_canvasObj.transform, false);
            var cardImg = cardObj.AddComponent<Image>();
            cardImg.color = isVictory ? new Color(0.08f, 0.14f, 0.10f, 0.95f) : new Color(0.14f, 0.08f, 0.09f, 0.95f);
            var cardRect = cardObj.GetComponent<RectTransform>();
            cardRect.anchorMin = new Vector2(0.5f, 0.5f);
            cardRect.anchorMax = new Vector2(0.5f, 0.5f);
            cardRect.pivot = new Vector2(0.5f, 0.5f);
            cardRect.sizeDelta = new Vector2(680f, 520f);

            // Card Glow / Accent Border
            GameObject borderObj = new GameObject("CardBorder");
            borderObj.transform.SetParent(cardObj.transform, false);
            var borderImg = borderObj.AddComponent<Image>();
            borderImg.color = isVictory ? new Color(0.95f, 0.8f, 0.25f, 0.8f) : new Color(0.9f, 0.25f, 0.25f, 0.8f);
            var borderRect = borderObj.GetComponent<RectTransform>();
            borderRect.anchorMin = Vector2.zero;
            borderRect.anchorMax = Vector2.one;
            borderRect.sizeDelta = new Vector2(4f, 4f);
            borderObj.transform.SetAsFirstSibling();

            // Title Banner
            GameObject titleObj = new GameObject("TitleText");
            titleObj.transform.SetParent(cardObj.transform, false);
            var titleText = titleObj.AddComponent<TextMeshProUGUI>();
            titleText.fontSize = 44;
            titleText.alignment = TextAlignmentOptions.Center;
            titleText.color = isVictory ? new Color(1f, 0.9f, 0.3f) : new Color(1f, 0.35f, 0.35f);
            titleText.text = isVictory ? "<b>★ VICTORY! ★</b>" : "<b>☠ DEFEAT ☠</b>";

            var titleRect = titleObj.GetComponent<RectTransform>();
            titleRect.anchorMin = new Vector2(0.5f, 1f);
            titleRect.anchorMax = new Vector2(0.5f, 1f);
            titleRect.pivot = new Vector2(0.5f, 1f);
            titleRect.anchoredPosition = new Vector2(0f, -30f);
            titleRect.sizeDelta = new Vector2(600f, 60f);

            // Subtitle / Description
            GameObject subtitleObj = new GameObject("SubtitleText");
            subtitleObj.transform.SetParent(cardObj.transform, false);
            var subtitleText = subtitleObj.AddComponent<TextMeshProUGUI>();
            subtitleText.fontSize = 18;
            subtitleText.alignment = TextAlignmentOptions.Center;
            subtitleText.color = new Color(0.85f, 0.85f, 0.9f);
            if (string.IsNullOrEmpty(reason))
            {
                subtitleText.text = isVictory 
                    ? "Glorious triumph! You have vanquished the opposing forces and claimed dominion over the land."
                    : "Your reign has ended. All your champions have perished and your citadels were captured.";
            }
            else
            {
                subtitleText.text = reason;
            }

            var subRect = subtitleObj.GetComponent<RectTransform>();
            subRect.anchorMin = new Vector2(0.5f, 1f);
            subRect.anchorMax = new Vector2(0.5f, 1f);
            subRect.pivot = new Vector2(0.5f, 1f);
            subRect.anchoredPosition = new Vector2(0f, -100f);
            subRect.sizeDelta = new Vector2(580f, 60f);

            // Stats Summary Panel
            GameObject statsObj = new GameObject("StatsPanel");
            statsObj.transform.SetParent(cardObj.transform, false);
            var statsImg = statsObj.AddComponent<Image>();
            statsImg.color = new Color(0.04f, 0.05f, 0.07f, 0.8f);
            var statsRect = statsObj.GetComponent<RectTransform>();
            statsRect.anchorMin = new Vector2(0.5f, 0.5f);
            statsRect.anchorMax = new Vector2(0.5f, 0.5f);
            statsRect.pivot = new Vector2(0.5f, 0.5f);
            statsRect.anchoredPosition = new Vector2(0f, -15f);
            statsRect.sizeDelta = new Vector2(580f, 180f);

            var manager = GameDataManager.GetOrCreateInstance();
            int days = manager != null ? manager.currentDay : 1;
            int goldP1 = manager != null ? manager.GetPlayerGold(1) : 0;
            int goldP2 = manager != null ? manager.GetPlayerGold(2) : 0;

            GameObject statsTextObj = new GameObject("StatsContent");
            statsTextObj.transform.SetParent(statsObj.transform, false);
            var statsText = statsTextObj.AddComponent<TextMeshProUGUI>();
            statsText.fontSize = 16;
            statsText.lineSpacing = 1.3f;
            statsText.alignment = TextAlignmentOptions.Center;
            statsText.color = Color.white;
            statsText.text = $"<b>CAMPAIGN OVERVIEW</b>\n\n" +
                             $"<b>Days Elapsed:</b> {days} (Week {((days - 1) / 7) + 1})\n" +
                             $"<b>Victor:</b> <color={(winnerPlayerIndex == 1 ? "#00D2FF" : "#FF5555")}>Player {winnerPlayerIndex}</color>\n" +
                             $"<b>Player 1 Treasury:</b> {goldP1:N0} Gold  |  <b>Player 2 Treasury:</b> {goldP2:N0} Gold";

            var stRect = statsTextObj.GetComponent<RectTransform>();
            stRect.anchorMin = Vector2.zero;
            stRect.anchorMax = Vector2.one;
            stRect.sizeDelta = Vector2.zero;

            // Button Container
            GameObject btnContainer = new GameObject("Buttons");
            btnContainer.transform.SetParent(cardObj.transform, false);
            var btnRect = btnContainer.AddComponent<RectTransform>();
            btnRect.anchorMin = new Vector2(0.5f, 0f);
            btnRect.anchorMax = new Vector2(0.5f, 0f);
            btnRect.pivot = new Vector2(0.5f, 0f);
            btnRect.anchoredPosition = new Vector2(0f, 25f);
            btnRect.sizeDelta = new Vector2(580f, 55f);

            // Rematch / Play Again Button
            CreateActionButton(btnContainer.transform, "RematchButton", "PLAY AGAIN", new Vector2(-150f, 0f), isVictory ? new Color(0.18f, 0.55f, 0.22f) : new Color(0.35f, 0.35f, 0.4f), () =>
            {
                RestartMatch();
            });

            // Main Menu Button
            CreateActionButton(btnContainer.transform, "MenuButton", "MAIN MENU", new Vector2(150f, 0f), new Color(0.25f, 0.25f, 0.3f), () =>
            {
                ReturnToMainMenu();
            });
        }

        private void CreateActionButton(Transform parent, string name, string label, Vector2 pos, Color col, System.Action onClick)
        {
            GameObject btnObj = new GameObject(name);
            btnObj.transform.SetParent(parent, false);
            var img = btnObj.AddComponent<Image>();
            img.color = col;

            var btn = btnObj.AddComponent<Button>();
            btn.onClick.AddListener(() => onClick?.Invoke());

            var rect = btnObj.GetComponent<RectTransform>();
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = pos;
            rect.sizeDelta = new Vector2(220f, 50f);

            GameObject textObj = new GameObject("Label");
            textObj.transform.SetParent(btnObj.transform, false);
            var txt = textObj.AddComponent<TextMeshProUGUI>();
            txt.text = $"<b>{label}</b>";
            txt.fontSize = 16;
            txt.color = Color.white;
            txt.alignment = TextAlignmentOptions.Center;

            var txtRect = textObj.GetComponent<RectTransform>();
            txtRect.anchorMin = Vector2.zero;
            txtRect.anchorMax = Vector2.one;
            txtRect.sizeDelta = Vector2.zero;
        }

        private IEnumerator FadeInCoroutine()
        {
            float elapsed = 0f;
            float duration = 0.5f;
            while (elapsed < duration)
            {
                if (_canvasGroup != null)
                {
                    _canvasGroup.alpha = Mathf.Lerp(0f, 1f, elapsed / duration);
                }
                elapsed += Time.deltaTime;
                yield return null;
            }
            if (_canvasGroup != null) _canvasGroup.alpha = 1f;
        }

        private void RestartMatch()
        {
            _isShowing = false;
            if (_canvasObj != null) Destroy(_canvasObj);

            GameNetManager.Instance?.SetModeHotseat();

            var manager = GameDataManager.GetOrCreateInstance();
            if (manager != null)
            {
                manager.isReturningFromBattle = false;
                manager.isPvPBattle = false;
                manager.currentDay = 1;
                manager.activePlayerIndex = 1;
                if (manager.player1Hero != null) { manager.player1Hero.isDead = false; manager.player1Hero.army.Clear(); }
                if (manager.player2Hero != null) { manager.player2Hero.isDead = false; manager.player2Hero.army.Clear(); }
                manager.InitializeStarterArmies();
            }

            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private void ReturnToMainMenu()
        {
            _isShowing = false;
            if (_canvasObj != null) Destroy(_canvasObj);

            GameNetManager.Instance?.SetModeHotseat();

            var manager = GameDataManager.GetOrCreateInstance();
            if (manager != null)
            {
                manager.isReturningFromBattle = false;
                manager.isPvPBattle = false;
            }

            try
            {
                SceneManager.LoadScene("MainMenuScene");
            }
            catch
            {
                SceneManager.LoadScene(0);
            }
        }
    }
}
