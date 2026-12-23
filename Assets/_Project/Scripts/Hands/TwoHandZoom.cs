using CardboardXR.Interaction;
using CardboardXR.UI;
using UnityEngine;

namespace CardboardXR.Hands
{
    // Resizing with two hands: pinch with both, and pulling them apart makes what's held or looked at
    // bigger, pushing them together smaller, by the ratio of how far apart the pinches are to how far
    // they were when the second one closed. What it resizes is a PinchZoomTarget: the one the first
    // hand is holding (a cube it picked up), or else the one under the gaze (a panel).
    // The first hand is the one everything else uses, so its pinch still does what a pinch does: it
    // clicks a button it's on, or picks something up. To resize a panel, look at a part of it with no
    // button. The second hand (a second HandTracker) only takes part in this, so its pinch is read
    // here, from its landmarks in the camera image: the fingertips' gap over the palm's width, the
    // same measure and thresholds the 3DoF pinch sensor uses.
    // It ends when either hand opens or is lost; pinching again starts from the size it was left.
    // Put it on the XR Origin. It runs after HandInteractorRig, which reads the first hand's pinch.
    // Logs [Hands].
    [DefaultExecutionOrder(-100)]
    public class TwoHandZoom : MonoBehaviour
    {
        // The second hand's fingertip gap over its palm width: closer than this is a pinch, and it
        // lasts until they're farther apart than k_OpenRatio.
        public const float k_CloseRatio = 0.4f;
        public const float k_OpenRatio = 0.8f;
        // Pinches closer together than this, in meters, when the gesture starts aren't taken: the
        // ratio from so small a span would jump with every millimeter of tracking noise.
        public const float k_MinStartSpan = 0.06f;
        // Most of the way to a new size in this long, in seconds: the hands' positions jitter.
        const float k_EaseSeconds = 0.08f;

        [SerializeField] HandTracker m_First;
        [SerializeField] HandTracker m_Second;
        [SerializeField] HandInteractorRig m_Rig;
        [SerializeField] GazePointer m_Gaze;

        bool m_SecondPinched;
        // Whether this pair of pinches has already looked for something to resize.
        bool m_Tried;
        PinchZoomTarget m_Target;
        float m_StartSpan;
        float m_StartZoom;

        public bool IsZooming => m_Target != null;

        // Whether the second hand is pinching, given whether it was and its fingertip ratio now.
        public static bool NextPinched(bool wasPinched, float ratio) => wasPinched ? ratio <= k_OpenRatio : ratio < k_CloseRatio;

        // The zoom for hands now span apart that were startSpan apart at startZoom.
        public static float ZoomFor(float startZoom, float startSpan, float span) =>
            startSpan > 0f ? startZoom * span / startSpan : startZoom;

        void OnDisable()
        {
            m_SecondPinched = false;
            End();
        }

        void Update()
        {
            if (m_First == null || m_Second == null || !m_First.IsTracking || !m_Second.isActiveAndEnabled || !m_Second.IsTracking)
            {
                m_SecondPinched = false;
                End();
                return;
            }
            m_SecondPinched = NextPinched(m_SecondPinched, m_Second.PinchRatio);
            if (!m_SecondPinched || !m_Rig.IsPinching)
            {
                End();
                return;
            }

            var span = Vector3.Distance(m_First.PinchPoint, m_Second.PinchPoint);
            if (m_Target == null)
            {
                if (m_Tried)
                    return;
                m_Tried = true;
                if (span < k_MinStartSpan)
                    return;
                m_Target = FindTarget();
                if (m_Target == null)
                    return;
                m_StartSpan = span;
                m_StartZoom = m_Target.Zoom;
                Active = m_Target;
                Debug.Log($"[Hands] Two-hand zoom on {m_Target.name}, hands {span * 100f:F0} cm apart, from {m_StartZoom:F2}x");
                return;
            }

            var wanted = ZoomFor(m_StartZoom, m_StartSpan, span);
            m_Target.Zoom = Mathf.Lerp(m_Target.Zoom, wanted, 1f - Mathf.Exp(-Time.unscaledDeltaTime / k_EaseSeconds));
        }

        // What two hands are resizing now, or null: for feedback (GestureHud).
        public static PinchZoomTarget Active { get; private set; }

        void OnDisable() => End();

        PinchZoomTarget FindTarget()
        {
            var held = m_Rig.Held;
            if (held != null)
            {
                var inHand = held.GetComponentInParent<PinchZoomTarget>();
                if (inHand != null)
                    return inHand;
            }
            var looked = m_Gaze != null ? m_Gaze.Target : null;
            return looked != null ? looked.GetComponentInParent<PinchZoomTarget>() : null;
        }

        void End()
        {
            m_Tried = false;
            if (m_Target == null)
                return;
            Debug.Log($"[Hands] Two-hand zoom ended at {m_Target.Zoom:F2}x");
            m_Target = null;
            Active = null;
        }
    }
}
