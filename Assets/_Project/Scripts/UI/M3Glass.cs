using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.UI
{
    // A glass panel's bright edge: a thin light line around it, where real glass catches the light,
    // which sets a translucent panel off from the room behind it. M3.Canvas adds one to every panel
    // with a surface. The line is made when the panel first runs, not saved with it, so panels saved
    // in scenes get it too without their scenes being made again.
    [DisallowMultipleComponent]
    public class M3Glass : MonoBehaviour
    {
        [SerializeField] float m_Radius = M3Theme.k_ShapePanel;

        Image m_Rim;

        public void SetRadius(float radius) => m_Radius = radius;

        void Start()
        {
            if (m_Rim != null || !(transform is RectTransform panel))
                return;
            var rimObject = new GameObject("Glass Rim", typeof(RectTransform));
            var rect = (RectTransform)rimObject.transform;
            rect.SetParent(panel, false);
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;
            m_Rim = rimObject.AddComponent<Image>();
            m_Rim.color = M3Theme.GlassRim;
            m_Rim.raycastTarget = false;
            var size = panel.rect.size;
            if (size.x <= 0f || size.y <= 0f)
                size = panel.sizeDelta;
            M3Shapes.ApplyRing(m_Rim, m_Radius, size);
        }
    }
}
