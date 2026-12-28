using UnityEngine;
using UnityEngine.UI;

namespace HommClone.UI
{
    /// <summary>
    /// The ring around the middle button of a command wheel, with one light for every day of the week.
    /// </summary>
    public sealed class DayRing : MonoBehaviour
    {
        private const float LightFadeSeconds = 0.9f;
        private const float PulsesPerSecond = 0.45f;

        private readonly Image[] _days = new Image[CommandWheelArt.DaysInRing];
        private int _litDays;
        private float _litSince;

        public static DayRing Create(RectTransform wheel, float radius)
        {
            var ring = AddImage(wheel, "DayRing", radius, CommandWheelArt.DayRing).gameObject.AddComponent<DayRing>();
            for (int i = 0; i < ring._days.Length; i++)
            {
                ring._days[i] = AddImage(ring.transform, $"Day{i + 1}", radius, CommandWheelArt.DayLight);
                ring._days[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, -360f * i / ring._days.Length);
                ring._days[i].gameObject.SetActive(false);
            }
            return ring;
        }

        private static Image AddImage(Transform parent, string objectName, float radius, Sprite sprite)
        {
            var image = CommandWheel.CreateRect(parent, objectName, Vector2.zero, radius * 2f).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>
        /// Lights the days of the week up to and including today.
        /// </summary>
        public void SetDay(int dayOfWeek)
        {
            if (_litDays == dayOfWeek) return;
            _litDays = dayOfWeek;
            _litSince = Time.unscaledTime;
            for (int i = 0; i < _days.Length; i++)
            {
                _days[i].gameObject.SetActive(i < dayOfWeek);
                _days[i].color = new Color(0.80f, 0.84f, 0.95f, 0.95f);
            }
            RefreshToday();
        }

        private void Update() => RefreshToday();

        /// <summary>
        /// A new day flares up, then keeps breathing slowly.
        /// </summary>
        private void RefreshToday()
        {
            if (_litDays < 1 || _litDays > _days.Length) return;
            float age = Time.unscaledTime - _litSince;
            float wave = 0.5f + 0.5f * Mathf.Cos((age - LightFadeSeconds) * PulsesPerSecond * 2f * Mathf.PI);
            float light = age < LightFadeSeconds ? Mathf.SmoothStep(0f, 1f, age / LightFadeSeconds) : 0.78f + 0.22f * wave;
            _days[_litDays - 1].color = new Color(1f, 1f, 1f, light);
        }
    }
}
