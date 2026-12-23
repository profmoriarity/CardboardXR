using UnityEngine;

namespace CardboardXR.UI
{
    // Something two hands can resize: pinch with both and pull them apart or together (TwoHandZoom, in
    // the hands assembly, finds it under the gaze or in the hand). On a panel with an M3Fade the zoom
    // goes through the fade, which owns the panel's scale; anything else is scaled directly. The zoom
    // is kept while the object lives, so a panel reopened is the size it was left.
    [DisallowMultipleComponent]
    public class PinchZoomTarget : MonoBehaviour
    {
        [Tooltip("The smallest and largest it can be made, as multiples of its own size.")]
        [SerializeField] float m_Min = 0.5f;
        [SerializeField] float m_Max = 3f;

        float m_Zoom = 1f;
        Vector3 m_BaseScale;
        bool m_HasBase;

        public float Zoom
        {
            get => m_Zoom;
            set
            {
                var zoom = Clamp(value, m_Min, m_Max);
                if (TryGetComponent<M3Fade>(out var fade))
                {
                    fade.Zoom = zoom;
                }
                else
                {
                    if (!m_HasBase)
                    {
                        m_BaseScale = transform.localScale / m_Zoom;
                        m_HasBase = true;
                    }
                    transform.localScale = m_BaseScale * zoom;
                }
                m_Zoom = zoom;
            }
        }

        public void SetRange(float min, float max)
        {
            m_Min = min;
            m_Max = max;
        }

        // Pure, for testing. A zoom that isn't a number (hands that were never apart) leaves it alone.
        public static float Clamp(float zoom, float min, float max) =>
            float.IsNaN(zoom) || float.IsInfinity(zoom) ? Mathf.Clamp(1f, min, max) : Mathf.Clamp(zoom, min, max);
    }
}
