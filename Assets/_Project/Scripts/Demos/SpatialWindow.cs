using System;
using CardboardXR.Hands;
using CardboardXR.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos
{
    // A window floating in the room, in the manner of visionOS: a glass panel to fill with anything,
    // and under it a grab bar and a round close button. Look at the bar, pinch and hold, and the
    // window follows the head, staying where it was in view, until the fingers open; in 6DoF, moving
    // the pinching hand toward or away from the face pulls the window nearer or pushes it away. It
    // always turns to face the user. Two hands resize it (PinchZoomTarget, which WorldUi.Panel adds).
    // Make one with Create and fill Content; Closed fires when its close button is pressed.
    public class SpatialWindow : MonoBehaviour
    {
        // The bar's target, and the pill drawn in it, in dp.
        const float k_BarWidth = 220f;
        const float k_BarHeight = 44f;
        const float k_PillWidth = 110f;
        const float k_PillHeight = 10f;
        const float k_CloseSize = 40f;
        // How far under the window the bar's middle is, in dp.
        const float k_BarOffset = 34f;
        // Most of the way to where it's dragged in this long, in seconds: the head is never quite still.
        const float k_FollowSeconds = 0.08f;
        // How near and far a window can be brought, in meters.
        public const float k_MinDistance = 0.45f;
        public const float k_MaxDistance = 4f;
        // The hand's reach is short, so its movement toward or away counts for more than itself.
        const float k_ReachPower = 1.6f;

        RectTransform m_Content;
        Transform m_Head;
        HandTracker m_Hand;
        bool m_Dragging;
        PinchSource m_Source;
        Vector3 m_LocalPosition;
        float m_StartHandDistance;
        bool m_Closing;
        Image m_Pill;

        // The window being moved now, or null: for feedback (GestureHud).
        public static SpatialWindow Dragging { get; private set; }

        public event Action Closed;

        // The window's panel, sized in dp: put the window's content in it.
        public RectTransform Content => m_Content;

        public bool IsDragging => m_Dragging;

        // A window sizeDp across at distance meters in front of the head, turned yawDegrees from
        // where it looks and pitchDegrees above the eyes.
        public static SpatialWindow Create(string title, Transform parent, Vector2 sizeDp, CoreServices core, float distance,
            float yawDegrees = 0f, float pitchDegrees = 0f)
        {
            var root = new GameObject($"Window {title}");
            root.transform.SetParent(parent, false);
            var window = root.AddComponent<SpatialWindow>();
            window.m_Head = core.Head;
            window.m_Hand = core.HandTracker;
            window.m_Content = WorldUi.Panel(title, root.transform, sizeDp, distance);

            var barY = -(sizeDp.y / 2f + k_BarOffset);
            var bar = M3.Surface("Grab Bar", window.m_Content, new Vector2(0f, barY), new Vector2(k_BarWidth, k_BarHeight), Color.clear,
                M3Theme.k_ShapeFull, raycastTarget: true);
            window.m_Pill = M3.Surface("Pill", bar.rectTransform, Vector2.zero, new Vector2(k_PillWidth, k_PillHeight), M3Theme.Outline,
                M3Theme.k_ShapeFull);
            // Brightens under the gaze, so it's clear the bar can be taken.
            var glow = M3.Surface("Glow", bar.rectTransform, Vector2.zero, new Vector2(k_PillWidth, k_PillHeight), Color.clear,
                M3Theme.k_ShapeFull);
            bar.gameObject.AddComponent<M3StateLayer>().Initialize(glow, null, Color.white);
            bar.gameObject.AddComponent<WindowGrabBar>().Initialize(window);

            var close = M3.IconButton("Close", window.m_Content, "close", M3Button.Variant.Tonal,
                new Vector2(-(k_BarWidth / 2f + 8f + k_CloseSize / 2f), barY), window.Close, k_CloseSize);
            close.Button.navigation = new Navigation { mode = Navigation.Mode.None };

            window.Place(distance, yawDegrees, pitchDegrees);
            return window;
        }

        // Puts the window ahead of the head, level with the horizon whichever way the head tilts.
        public void Place(float distance, float yawDegrees, float pitchDegrees)
        {
            var flat = Vector3.ProjectOnPlane(m_Head.forward, Vector3.up);
            var yaw = flat.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(flat.normalized) : Quaternion.identity;
            var position = m_Head.position + yaw * Quaternion.Euler(-pitchDegrees, yawDegrees, 0f) * Vector3.forward * distance;
            transform.SetPositionAndRotation(position, Facing(position));
        }

        Quaternion Facing(Vector3 position)
        {
            var away = position - m_Head.position;
            return away.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(away, Vector3.up) : transform.rotation;
        }

        // The grab bar was pinched: the window keeps its place in the head's view from here.
        public bool BeginDrag(PinchSource source)
        {
            if (m_Closing || m_Head == null)
                return false;
            m_Dragging = true;
            Dragging = this;
            // The bar turns solid white and widens while the window is held.
            if (m_Pill != null)
            {
                m_Pill.color = Color.white;
                m_Pill.rectTransform.sizeDelta = new Vector2(k_PillWidth * 1.35f, k_PillHeight * 1.4f);
            }
            m_Source = source;
            m_LocalPosition = m_Head.InverseTransformPoint(transform.position);
            m_StartHandDistance = source == PinchSource.Hand && m_Hand != null && m_Hand.IsTracking ? m_Hand.HandDistance : 0f;
            return true;
        }

        public void EndDrag()
        {
            m_Dragging = false;
            if (Dragging == this)
                Dragging = null;
            if (m_Pill != null)
            {
                m_Pill.color = M3Theme.Outline;
                m_Pill.rectTransform.sizeDelta = new Vector2(k_PillWidth, k_PillHeight);
            }
        }

        void OnDisable()
        {
            if (m_Dragging)
                EndDrag();
        }

        // Where a window dragged from local (in the head's space) goes when the hand that was
        // startHand meters from the face is now hand meters from it. Pure, for testing.
        public static Vector3 Dragged(Vector3 local, float startHand, float hand)
        {
            var distance = local.magnitude;
            if (distance < 1e-4f)
                return local;
            var reach = startHand > 0.05f && hand > 0.05f ? Mathf.Pow(hand / startHand, k_ReachPower) : 1f;
            return local / distance * Mathf.Clamp(distance * reach, k_MinDistance, k_MaxDistance);
        }

        void LateUpdate()
        {
            if (!m_Dragging || m_Head == null)
                return;
            var hand = m_Source == PinchSource.Hand && m_Hand != null && m_Hand.IsTracking ? m_Hand.HandDistance : 0f;
            var wanted = m_Head.TransformPoint(Dragged(m_LocalPosition, m_StartHandDistance, hand));
            var position = Vector3.Lerp(transform.position, wanted, 1f - Mathf.Exp(-Time.unscaledDeltaTime / k_FollowSeconds));
            transform.SetPositionAndRotation(position, Facing(position));
        }

        // Fades the window out and removes it.
        public void Close()
        {
            if (m_Closing)
                return;
            m_Closing = true;
            EndDrag();
            Closed?.Invoke();
            if (m_Content != null)
                M3Fade.Hide(m_Content.gameObject);
            Destroy(gameObject, M3Fade.k_OutSeconds + 0.1f);
        }
    }
}
