using CardboardXR.Hands;
using UnityEngine;

namespace CardboardXR.Demos
{
    // A window's grab bar: look at it, pinch and hold, and the window moves with the head until the
    // fingers open (SpatialWindow does the moving). It's what the gaze lands on, so PinchRouter finds
    // it there.
    public class WindowGrabBar : MonoBehaviour, IPinchDrag
    {
        SpatialWindow m_Window;

        public void Initialize(SpatialWindow window) => m_Window = window;

        public bool TryBeginPinch(GameObject gazeTarget, PinchSource source) => m_Window != null && m_Window.BeginDrag(source);

        public void EndPinch()
        {
            if (m_Window != null)
                m_Window.EndDrag();
        }
    }
}
