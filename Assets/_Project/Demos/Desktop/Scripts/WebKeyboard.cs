using System;
using CardboardXR.UI;
using TMPro;
using UnityEngine;

namespace CardboardXR.Demos.Desktop
{
    // A keyboard to look at and pinch, under a web window: lowercase letters, digits and what an
    // address needs. Paste types the phone's clipboard.
    public class WebKeyboard : MonoBehaviour
    {
        const float k_Key = 52f;
        const float k_Gap = 4f;
        const float k_Row = 60f;
        public const float k_Width = 600f;
        public const float k_Height = 384f;

        static readonly string[] k_Rows = { "1234567890", "qwertyuiop", "asdfghjkl", "zxcvbnm" };

        TMP_Text m_Field;

        public event Action<string> Typed;
        public event Action Backspace;
        public event Action Enter;

        // What the line above the keys shows.
        public string Field
        {
            set => m_Field.text = value;
        }

        public static WebKeyboard Create(RectTransform parent, Vector2 position)
        {
            var surface = M3.Surface("Keyboard", parent, position, new Vector2(k_Width, k_Height), M3Theme.SurfaceContainer,
                M3Theme.k_ShapeDialog, raycastTarget: true);
            var keyboard = surface.gameObject.AddComponent<WebKeyboard>();
            keyboard.Build(surface.rectTransform);
            return keyboard;
        }

        void Build(RectTransform root)
        {
            var top = k_Height / 2f - 16f;
            M3.Surface("Field", root, new Vector2(0f, top - 24f), new Vector2(k_Width - 32f, 48f), M3Theme.SurfaceContainerHighest,
                M3Theme.k_ShapeSmall);
            m_Field = M3.Text("Field Text", root, "", M3Theme.Type.BodyLarge, new Vector2(0f, top - 24f), new Vector2(k_Width - 64f, 44f),
                alignment: TextAlignmentOptions.Left);

            var y = top - 48f - 12f - k_Row / 2f;
            foreach (var row in k_Rows)
            {
                var x = -(row.Length - 1) * (k_Key + k_Gap) / 2f;
                foreach (var c in row)
                {
                    var text = c.ToString();
                    Key(root, text, new Vector2(x, y), k_Key, () => Typed?.Invoke(text));
                    x += k_Key + k_Gap;
                }
                y -= k_Row;
            }

            // The last row, laid out from the left: widths in dp.
            var left = -(k_Width - 32f) / 2f;
            left = Place(root, "paste", 84f, left, y, () => Typed?.Invoke(GUIUtility.systemCopyBuffer ?? ""));
            foreach (var symbol in new[] { ".", "/", "-", "@" })
            {
                var text = symbol;
                left = Place(root, text, 44f, left, y, () => Typed?.Invoke(text));
            }
            left = Place(root, "space", 124f, left, y, () => Typed?.Invoke(" "));
            left = Place(root, "del", 72f, left, y, () => Backspace?.Invoke());
            var go = 84f;
            var button = M3.Button("go", root, "go", M3Button.Variant.Filled, new Vector2(left + go / 2f, y), () => Enter?.Invoke(), width: go);
            Widen(button, go);
        }

        float Place(RectTransform root, string label, float width, float left, float y, UnityEngine.Events.UnityAction action)
        {
            Key(root, label, new Vector2(left + width / 2f, y), width, action);
            return left + width + k_Gap;
        }

        static void Key(RectTransform root, string label, Vector2 position, float width, UnityEngine.Events.UnityAction action)
        {
            var button = M3.Button(label, root, label, M3Button.Variant.Tonal, position, action, width: width);
            Widen(button, width);
        }

        // A button's label leaves room for a pill's padding, which a key this narrow doesn't have.
        static void Widen(M3Button button, float width)
        {
            if (button.Label != null)
                button.Label.rectTransform.sizeDelta = new Vector2(width, M3.k_ButtonHeight);
        }
    }
}
