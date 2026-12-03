using UnityEngine;
using UnityEngine.EventSystems;
using VirtualLife.Input;

namespace VirtualLife.UI
{
    /// <summary>On-screen movement stick. Tracks one pointer id so other fingers never interfere.
    /// Input is measured from the background's visual center (rect.center), NOT its pivot, so the
    /// pivot setting on the RectTransform cannot offset the stick.</summary>
    public sealed class VirtualJoystick : MonoBehaviour, IInitializePotentialDragHandler, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private const int NoPointer = int.MinValue;

        [SerializeField] private RectTransform background;
        [SerializeField] private RectTransform handle;
        [SerializeField, Range(0f, 0.5f)] private float deadZone = 0.12f;
        [SerializeField, Range(0.2f, 1f)] private float handleTravel = 0.8f;
        [Tooltip("Development only: logs touch conversion (throttled).")]
        [SerializeField] private bool debugLog;

        private IVirtualInputSink sink;
        private int pointerId = NoPointer;
        private float nextLog;

        public void Bind(IVirtualInputSink target) => sink = target;

        public void OnInitializePotentialDrag(PointerEventData e) => e.useDragThreshold = false;

        public void OnPointerDown(PointerEventData e)
        {
            if (pointerId != NoPointer || background == null) return;
            if (!TryGetNormalized(e, out Vector2 v)) return;
            if (v.magnitude > 1.05f) return; // corner of the square outside the round stick
            pointerId = e.pointerId;
            UpdateStick(e);
        }

        public void OnDrag(PointerEventData e)
        {
            if (e.pointerId == pointerId) UpdateStick(e);
        }

        public void OnPointerUp(PointerEventData e)
        {
            if (e.pointerId == pointerId) ResetStick();
        }

        private void OnDisable() => ResetStick();

        private Camera EventCamera(PointerEventData e)
        {
            Canvas canvas = background.GetComponentInParent<Canvas>();
            if (canvas != null) canvas = canvas.rootCanvas;
            if (canvas == null || canvas.renderMode == RenderMode.ScreenSpaceOverlay) return null;
            return canvas.worldCamera != null ? canvas.worldCamera : e.pressEventCamera;
        }

        /// <summary>Touch position as -1..1 relative to the stick's center (not clamped).</summary>
        private bool TryGetNormalized(PointerEventData e, out Vector2 v)
        {
            v = Vector2.zero;
            if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(background, e.position, EventCamera(e), out Vector2 local)) return false;
            Rect r = background.rect;
            float radius = Mathf.Min(r.width, r.height) * 0.5f;
            if (radius <= 0.001f) return false;
            v = (local - r.center) / radius; // r.center accounts for any pivot
            return true;
        }

        private void UpdateStick(PointerEventData e)
        {
            if (!TryGetNormalized(e, out Vector2 raw)) return;
            Vector2 v = Vector2.ClampMagnitude(raw, 1f);
            Rect r = background.rect;
            float radius = Mathf.Min(r.width, r.height) * 0.5f;
            if (handle != null) handle.anchoredPosition = v * (radius * handleTravel);

            float mag = v.magnitude;
            Vector2 output = mag < deadZone ? Vector2.zero : v.normalized * Mathf.InverseLerp(deadZone, 1f, mag);
            sink?.SetMove(output);

            if (debugLog && Time.unscaledTime >= nextLog)
            {
                nextLog = Time.unscaledTime + 0.2f;
                Canvas c = background.GetComponentInParent<Canvas>()?.rootCanvas;
                Debug.Log($"[Joystick] id {pointerId} screen {e.position} fromCenter {raw} out {output} " +
                          $"canvas {(c != null ? c.renderMode.ToString() : "none")} cam {(EventCamera(e) != null ? EventCamera(e).name : "null")}");
            }
        }

        private void ResetStick()
        {
            pointerId = NoPointer;
            if (handle != null) handle.anchoredPosition = Vector2.zero;
            sink?.SetMove(Vector2.zero);
        }
    }
}
