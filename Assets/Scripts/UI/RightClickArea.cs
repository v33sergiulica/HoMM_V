using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace HommClone.UI
{
    /// <summary>
    /// Answers a right click on something that may also be a button, which only knows left clicks.
    /// </summary>
    public sealed class RightClickArea : MonoBehaviour, IPointerClickHandler
    {
        private Action _clicked;

        public static void Add(GameObject target, Action clicked) => target.AddComponent<RightClickArea>()._clicked = clicked;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Right) _clicked();
        }
    }
}
