using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace BridgeStunt
{
    /// <summary>
    /// Multi-touch safe UI hold button with visual pressed state feedback.
    /// </summary>
    public class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        public bool IsPressed { get; private set; }
        public Action<bool> OnStateChanged;

        public Graphic targetGraphic;
        public Color normalColor = new Color(1f, 1f, 1f, 0.24f);
        public Color pressedColor = new Color(1f, 0.72f, 0.16f, 0.85f);
        public float pressedScale = 0.92f;

        private Vector3 _baseScale = Vector3.one;

        private void Awake()
        {
            _baseScale = transform.localScale;
            if (targetGraphic == null) targetGraphic = GetComponent<Graphic>();
            ApplyVisual(false);
        }

        public void OnPointerDown(PointerEventData eventData)
        {
            SetPressed(true);
        }

        public void OnPointerUp(PointerEventData eventData)
        {
            SetPressed(false);
        }

        public void OnPointerExit(PointerEventData eventData)
        {
            SetPressed(false);
        }

        private void OnDisable()
        {
            SetPressed(false);
        }

        private void SetPressed(bool pressed)
        {
            if (IsPressed == pressed) return;
            IsPressed = pressed;
            ApplyVisual(pressed);
            OnStateChanged?.Invoke(pressed);
        }

        private void ApplyVisual(bool pressed)
        {
            if (targetGraphic != null)
            {
                targetGraphic.color = pressed ? pressedColor : normalColor;
            }
            transform.localScale = pressed ? _baseScale * pressedScale : _baseScale;
        }
    }
}
