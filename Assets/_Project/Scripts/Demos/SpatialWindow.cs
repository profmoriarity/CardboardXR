using System;
using CardboardXR.Hands;
using CardboardXR.UI;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos
{
    // A window floating in the room, in the manner of visionOS: a glass panel to fill with anything,
    // and under it a grab bar and a round close button. Look at the bar, pinch and hold, and move the
    // hand: the window goes where the hand goes, further than the hand does, and nearer or away as
    // the hand comes in or reaches out, until the fingers open. It stays where it's put: nothing
    // moves it but a drag. It always turns to face the user. Two hands resize it (PinchZoomTarget, which WorldUi.Panel adds).
    // Make one with Create and fill Content; Closed fires when its close button is pressed.
    public class SpatialWindow : MonoBehaviour
    {
        // The bar's target, and the pill drawn in it, in dp.
        const float k_BarWidth = 320f;
        const float k_BarHeight = 60f;
        const float k_PillWidth = 170f;
        const float k_PillHeight = 14f;
        const float k_CloseSize = 40f;
        // How far under the window the bar's middle is, in dp.
        const float k_BarOffset = 40f;
        // Most of the way to where it's dragged in this long, in seconds: the head is never quite still.
        const float k_FollowSeconds = 0.12f;
        // How near and far a window can be brought, in meters.
        public const float k_MinDistance = 0.45f;
        public const float k_MaxDistance = 4f;
        // The hand's reach is short, so its movement toward or away counts for more than itself.
        const float k_ReachPower = 1.6f;
        // How much further around the head the window swings than the hand does.
        const float k_Swing = 1.5f;

        RectTransform m_Content;
        Transform m_Head;
        HandTracker m_Hand;
        bool m_Dragging;
        PinchSource m_Source;
        Vector3 m_LocalPosition;
        bool m_ByHand;
        Vector3 m_StartOffset;
        Vector3 m_StartHand;
        Vector3 m_LastHand;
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

        // The grab bar was pinched. With the hand tracked, the window goes where the hand goes from
        // here; without (a pinch seen by the plain camera in 3DoF), it keeps its place in the head's view.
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
            m_ByHand = source == PinchSource.Hand && m_Hand != null && m_Hand.IsTracking;
            m_LocalPosition = m_Head.InverseTransformPoint(transform.position);
            m_StartOffset = transform.position - m_Head.position;
            if (m_ByHand)
            {
                m_StartHand = m_Hand.PinchPoint - m_Head.position;
                m_LastHand = m_StartHand;
            }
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

        // Where a window that was at offset from the head goes when the pinching hand, which was at
        // startHand from the head, is now at hand: it swings around the head as the hand does, a
        // little further (k_Swing) so a short reach covers the room, and comes nearer or goes away
        // as the hand does, by more than the hand moves (k_ReachPower). All in the room's directions,
        // so turning the head alone moves nothing. Pure, for testing.
        public static Vector3 Dragged(Vector3 offset, Vector3 startHand, Vector3 hand)
        {
            var distance = offset.magnitude;
            var startReach = startHand.magnitude;
            var reach = hand.magnitude;
            if (distance < 1e-4f || startReach < 0.05f || reach < 0.05f)
                return offset;
            var swing = Quaternion.SlerpUnclamped(Quaternion.identity, Quaternion.FromToRotation(startHand, hand), k_Swing);
            var scaled = Mathf.Clamp(distance * Mathf.Pow(reach / startReach, k_ReachPower), k_MinDistance, k_MaxDistance);
            return swing * (offset / distance) * scaled;
        }

        void LateUpdate()
        {
            if (!m_Dragging || m_Head == null)
                return;
            Vector3 wanted;
            if (m_ByHand)
            {
                // A hand out of sight for a moment leaves the window where it was.
                if (m_Hand != null && m_Hand.IsTracking)
                    m_LastHand = m_Hand.PinchPoint - m_Head.position;
                wanted = m_Head.position + Dragged(m_StartOffset, m_StartHand, m_LastHand);
            }
            else
            {
                wanted = m_Head.TransformPoint(m_LocalPosition);
            }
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
