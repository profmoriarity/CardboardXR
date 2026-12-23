using CardboardXR.Hands;
using UnityEngine;
using UnityEngine.EventSystems;

namespace CardboardXR.Demos.Desktop
{
    // The page's picture in a web window. A click goes to the page at the spot looked at. With the
    // hand tracked (6DoF), a pinch is held: move the hand up or down and the page scrolls with it, as
    // a finger drags a touch screen; let go without having moved and it's a click.
    public class WebSurface : MonoBehaviour, IPointerClickHandler, IPinchDrag
    {
        // The hand moves this far, in meters, before a pinch is a scroll and no longer a click.
        public const float k_ScrollStart = 0.02f;
        // Page pixels scrolled for each meter the hand moves.
        public const float k_PixelsPerMeter = 4500f;
        // A pinch held still longer than this isn't a click either.
        const float k_ClickSeconds = 0.8f;
        const int k_MinStep = 6;

        WebWindow m_Window;
        CoreServices m_Core;
        bool m_Held;
        bool m_Scrolling;
        Vector2 m_ClickAt;
        float m_StartTime;
        float m_StartHeight;
        float m_LastHeight;
        float m_Owed;

        public void Initialize(WebWindow window, CoreServices core)
        {
            m_Window = window;
            m_Core = core;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (m_Window == null)
                return;
            var rect = (RectTransform)transform;
            var local = rect.InverseTransformPoint(eventData.pointerCurrentRaycast.worldPosition);
            m_Window.Click(Unit(local, rect.rect.size));
        }

        public bool TryBeginPinch(GameObject gazeTarget, PinchSource source)
        {
            if (m_Window == null || m_Core == null || source != PinchSource.Hand)
                return false;
            var hand = m_Core.HandTracker;
            if (hand == null || !hand.IsTracking)
                return false;
            // Where the pointing ray meets the page, for the click this may turn out to be.
            var gaze = m_Core.Gaze;
            var ray = gaze.RayOverride ?? new Ray(gaze.transform.position, gaze.transform.forward);
            var rect = (RectTransform)transform;
            if (!new Plane(rect.forward, rect.position).Raycast(ray, out var distance))
                return false;
            m_ClickAt = Unit(rect.InverseTransformPoint(ray.GetPoint(distance)), rect.rect.size);
            m_Held = true;
            m_Scrolling = false;
            m_Owed = 0f;
            m_StartTime = Time.unscaledTime;
            m_StartHeight = m_LastHeight = HandHeight(hand);
            return true;
        }

        public void EndPinch()
        {
            if (!m_Held)
                return;
            m_Held = false;
            if (!m_Scrolling && Time.unscaledTime - m_StartTime <= k_ClickSeconds && m_Window != null)
                m_Window.Click(m_ClickAt);
        }

        // The pinch's height in the head's space, so turning the head doesn't scroll.
        float HandHeight(HandTracker hand) => m_Core.Head.InverseTransformPoint(hand.PinchPoint).y;

        void Update()
        {
            if (!m_Held || m_Core == null)
                return;
            var hand = m_Core.HandTracker;
            if (hand == null || !hand.IsTracking)
                return;
            var height = HandHeight(hand);
            if (!m_Scrolling && Mathf.Abs(height - m_StartHeight) >= k_ScrollStart)
            {
                m_Scrolling = true;
                m_LastHeight = height;
            }
            if (!m_Scrolling)
                return;
            // The hand going up pulls the page up, which is scrolling down it.
            m_Owed += Pixels(height - m_LastHeight);
            m_LastHeight = height;
            var step = (int)m_Owed;
            if (Mathf.Abs(step) < k_MinStep)
                return;
            m_Owed -= step;
            m_Window.ScrollBy(step);
        }

        void OnDisable() => m_Held = false;

        // Page pixels to scroll for the hand having moved up by meters. Pure, for testing.
        public static float Pixels(float metersUp) => metersUp * k_PixelsPerMeter;

        // Where a point of the picture (from its middle, up positive) is on the page: 0 to 1 from
        // its top left. Pure, for testing.
        public static Vector2 Unit(Vector2 local, Vector2 size) =>
            new(Mathf.Clamp01(local.x / size.x + 0.5f), Mathf.Clamp01(0.5f - local.y / size.y));
    }
}
