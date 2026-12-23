using CardboardXR.Hands;
using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos.Desktop
{
    // A web browser in a floating window: the page's picture (WebView), a row of buttons over it,
    // and a keyboard that opens under it. Look at the page and pinch to click. Search types an
    // address or a search; the keyboard button types into the page. Cinema makes the page's video
    // fill the window, moves the window back and makes it big, and darkens the room.
    public class WebWindow : MonoBehaviour
    {
        public static readonly Vector2 k_Size = new(832f, 556f);
        static readonly Vector2 k_Page = new(800f, 450f);
        const float k_Margin = 16f;
        const float k_Button = 48f;
        const float k_ButtonPitch = 54f;
        const int k_ScrollPixels = 360;
        const float k_CinemaDistance = 3f;
        const float k_CinemaZoom = 3.4f;

        enum Keys
        {
            Closed,
            Address,
            Page,
        }

        CoreServices m_Core;
        SpatialWindow m_Window;
        WebView m_View;
        TMP_Text m_Title;
        WebKeyboard m_Keyboard;
        M3Button m_CinemaButton;
        Keys m_Keys;
        string m_Typed = "";
        string m_Name;
        float m_Distance;
        bool m_Cinema;
        bool m_WasPassthrough;
        float m_NextPoll;
        float m_NextLog;

        public SpatialWindow Window => m_Window;

        public static WebWindow Open(string name, string url, Transform parent, CoreServices core, float distance, float yawDegrees)
        {
            var window = SpatialWindow.Create(name, parent, k_Size, core, distance, yawDegrees, 2f);
            var web = window.gameObject.AddComponent<WebWindow>();
            web.m_Core = core;
            web.m_Window = window;
            web.m_Name = name;
            web.m_Distance = distance;
            web.Build();
            web.m_View.Load(url);
            window.Closed += web.Shut;
            Debug.Log($"[Desktop] Opened {name}: {url}");
            return web;
        }

        void Build()
        {
            var content = m_Window.Content;
            if (content.TryGetComponent<PinchZoomTarget>(out var zoom))
                zoom.SetRange(0.4f, 4f);

            m_View = new WebView();
            var pageY = -k_Size.y / 2f + k_Margin + k_Page.y / 2f;
            var page = new GameObject("Page", typeof(RectTransform));
            var pageRect = (RectTransform)page.transform;
            pageRect.SetParent(content, false);
            pageRect.anchoredPosition = new Vector2(0f, pageY);
            pageRect.sizeDelta = k_Page;
            var image = page.AddComponent<RawImage>();
            image.texture = m_View.Texture;
            // The plugin's picture has its top row first.
            image.uvRect = new Rect(0f, 1f, 1f, -1f);
            image.raycastTarget = true;
            page.AddComponent<WebSurface>().Initialize(this, m_Core);
            if (!WebView.Supported)
                M3.Text("Unsupported", content, "Web windows work in the iPhone app.", M3Theme.Type.BodyLarge, new Vector2(0f, pageY),
                    new Vector2(k_Page.x - 64f, 48f));

            var barY = k_Size.y / 2f - (k_Size.y - k_Page.y - k_Margin) / 2f;
            var left = -k_Size.x / 2f + k_Margin + k_Button / 2f;
            Tool(content, "arrow_back", left, barY, () => m_View.Back());
            Tool(content, "arrow_forward", left + k_ButtonPitch, barY, () => m_View.Forward());
            Tool(content, "refresh", left + k_ButtonPitch * 2f, barY, () => m_View.Reload());
            var right = k_Size.x / 2f - k_Margin - k_Button / 2f;
            m_CinemaButton = Tool(content, "theaters", right, barY, ToggleCinema);
            Tool(content, "play_arrow", right - k_ButtonPitch, barY, () => m_View.Run(WebActions.TogglePlay));
            Tool(content, "keyboard", right - k_ButtonPitch * 2f, barY, () => ToggleKeys(Keys.Page));
            Tool(content, "search", right - k_ButtonPitch * 3f, barY, () => ToggleKeys(Keys.Address));
            Tool(content, "expand_more", right - k_ButtonPitch * 4f, barY, () => m_View.Run(WebActions.Scroll(k_ScrollPixels)));
            Tool(content, "expand_less", right - k_ButtonPitch * 5f, barY, () => m_View.Run(WebActions.Scroll(-k_ScrollPixels)));

            var titleLeft = left + k_ButtonPitch * 2f + k_Button / 2f + 12f;
            var titleRight = right - k_ButtonPitch * 5f - k_Button / 2f - 12f;
            // The title is a second handle: pinch and hold it to move the window, as with the bar below.
            var strip = M3.Surface("Title Bar", content, new Vector2((titleLeft + titleRight) / 2f, barY),
                new Vector2(titleRight - titleLeft, k_Button), Color.clear, 0f, raycastTarget: true);
            strip.gameObject.AddComponent<WindowGrabBar>().Initialize(m_Window);
            m_Title = M3.Text("Title", content, m_Name, M3Theme.Type.TitleMedium, new Vector2((titleLeft + titleRight) / 2f, barY),
                new Vector2(titleRight - titleLeft, 28f));
            m_Title.textWrappingMode = TextWrappingModes.NoWrap;

            // Under the window's grab bar.
            m_Keyboard = WebKeyboard.Create(content, new Vector2(0f, -k_Size.y / 2f - 68f - WebKeyboard.k_Height / 2f));
            m_Keyboard.Typed += OnTyped;
            m_Keyboard.Backspace += OnBackspace;
            m_Keyboard.Enter += OnEnter;
            m_Keyboard.gameObject.SetActive(false);
        }

        static M3Button Tool(RectTransform parent, string icon, float x, float y, UnityEngine.Events.UnityAction action)
        {
            var button = M3.IconButton(icon, parent, icon, M3Button.Variant.Tonal, new Vector2(x, y), action, k_Button);
            button.Button.navigation = new Navigation { mode = Navigation.Mode.None };
            return button;
        }

        void Update()
        {
            if (m_View == null)
                return;
            m_View.Update();
            if (Time.unscaledTime < m_NextPoll)
                return;
            m_NextPoll = Time.unscaledTime + 0.5f;
            var title = m_View.Title;
            m_Title.text = string.IsNullOrEmpty(title) ? m_Name : title;
            if (Time.unscaledTime >= m_NextLog)
            {
                // How fast the page's picture arrives is what decides whether video is watchable.
                m_NextLog = Time.unscaledTime + 10f;
                Debug.Log($"[Desktop] {m_Name}: {m_View.Frames} pictures so far, at {m_View.Url}");
            }
        }

        // unit: 0 to 1 across the page from its top left.
        public void Click(Vector2 unit)
        {
            if (m_View == null)
                return;
            var x = Mathf.RoundToInt(unit.x * (WebView.k_PageWidth - 1));
            var y = Mathf.RoundToInt(unit.y * (WebView.k_PageHeight - 1));
            m_View.Run(WebActions.Click(x, y));
        }

        // Scrolls the page by pixels at once, for a hand dragging it.
        public void ScrollBy(int pixels)
        {
            if (m_View != null)
                m_View.Run(WebActions.Scroll(pixels, smooth: false));
        }

        void OnEnable()
        {
            if (HandGestures.Instance != null)
                HandGestures.Instance.MiddlePinched += OnMiddlePinch;
        }

        void OnDisable()
        {
            if (HandGestures.Instance != null)
                HandGestures.Instance.MiddlePinched -= OnMiddlePinch;
        }

        // A pinch of the thumb and middle finger while looking at this window goes back a page.
        void OnMiddlePinch()
        {
            if (m_View == null || m_Core == null)
                return;
            var target = m_Core.Gaze.Target;
            if (target == null || !target.transform.IsChildOf(transform))
                return;
            Debug.Log($"[Desktop] {m_Name}: back, on a middle pinch");
            m_View.Back();
        }

        public void Navigate(string url)
        {
            if (string.IsNullOrEmpty(url) || m_View == null)
                return;
            Debug.Log($"[Desktop] {m_Name}: going to {url}");
            m_View.Load(url);
        }

        void ToggleKeys(Keys keys)
        {
            m_Keys = m_Keys == keys ? Keys.Closed : keys;
            m_Typed = "";
            m_Keyboard.gameObject.SetActive(m_Keys != Keys.Closed);
            ShowField();
        }

        void ShowField()
        {
            if (m_Keys == Keys.Address)
                m_Keyboard.Field = m_Typed.Length > 0 ? m_Typed : "Search or type an address";
            else if (m_Keys == Keys.Page)
                m_Keyboard.Field = "Typing into the page: pinch a text box on it first";
        }

        void OnTyped(string text)
        {
            if (string.IsNullOrEmpty(text))
                return;
            if (m_Keys == Keys.Address)
                m_Typed += text;
            else
                m_View.Run(WebActions.Type(text));
            ShowField();
        }

        void OnBackspace()
        {
            if (m_Keys == Keys.Address)
            {
                if (m_Typed.Length > 0)
                    m_Typed = m_Typed.Substring(0, m_Typed.Length - 1);
            }
            else
            {
                m_View.Run(WebActions.Backspace);
            }
            ShowField();
        }

        void OnEnter()
        {
            if (m_Keys == Keys.Address)
            {
                var url = WebActions.Address(m_Typed, m_View.Url);
                if (url != null)
                {
                    Navigate(url);
                    ToggleKeys(Keys.Address);
                }
            }
            else
            {
                m_View.Run(WebActions.Enter);
            }
        }

        void ToggleCinema()
        {
            m_Cinema = !m_Cinema;
            m_CinemaButton.Selected = m_Cinema;
            m_View.Run(WebActions.Cinema(m_Cinema));
            var zoom = m_Window.Content.GetComponent<PinchZoomTarget>();
            var passthrough = m_Core.Passthrough;
            if (m_Cinema)
            {
                if (m_Keys != Keys.Closed)
                    ToggleKeys(m_Keys);
                m_Window.Place(k_CinemaDistance, 0f, 6f);
                if (zoom != null)
                    zoom.Zoom = k_CinemaZoom;
                m_WasPassthrough = passthrough != null && passthrough.IsOn;
                if (m_WasPassthrough)
                    passthrough.Choose(false);
            }
            else
            {
                m_Window.Place(m_Distance, 0f, 2f);
                if (zoom != null)
                    zoom.Zoom = 1f;
                if (m_WasPassthrough && passthrough != null)
                    passthrough.Choose(true);
                m_WasPassthrough = false;
            }
            Debug.Log($"[Desktop] {m_Name}: cinema {(m_Cinema ? "on" : "off")}");
        }

        // The window is closing: stop the page now, sound included.
        void Shut()
        {
            if (m_Cinema && m_WasPassthrough && m_Core != null && m_Core.Passthrough != null)
                m_Core.Passthrough.Choose(true);
            m_Cinema = false;
            m_WasPassthrough = false;
            m_View?.Dispose();
            m_View = null;
        }

        void OnDestroy() => Shut();
    }
}
