using UnityEngine;
using UnityEngine.EventSystems;

namespace CardboardXR.Demos.Desktop
{
    // The page's picture in a web window: a click on it goes to the page at the spot looked at.
    public class WebSurface : MonoBehaviour, IPointerClickHandler
    {
        WebWindow m_Window;

        public void Initialize(WebWindow window) => m_Window = window;

        public void OnPointerClick(PointerEventData eventData)
        {
            if (m_Window == null)
                return;
            var rect = (RectTransform)transform;
            var local = rect.InverseTransformPoint(eventData.pointerCurrentRaycast.worldPosition);
            m_Window.Click(Unit(local, rect.rect.size));
        }

        // Where a point of the picture (from its middle, up positive) is on the page: 0 to 1 from
        // its top left. Pure, for testing.
        public static Vector2 Unit(Vector2 local, Vector2 size) =>
            new(Mathf.Clamp01(local.x / size.x + 0.5f), Mathf.Clamp01(0.5f - local.y / size.y));
    }
}
