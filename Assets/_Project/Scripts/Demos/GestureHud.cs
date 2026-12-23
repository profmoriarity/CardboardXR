using CardboardXR.Hands;
using CardboardXR.Stereo;
using CardboardXR.UI;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CardboardXR.Demos
{
    // Says what the app makes of the hands, in every scene, so a pinch is never a guess:
    //   - a small chip low in view, which follows the head: whether a hand is seen, and what a pinch
    //     did (clicked, is holding, grabbed, was ignored), "Moving window" during a drag and the
    //     size during a two-hand resize;
    //   - a tick of sound and a tap from the phone's haptic engine as a pinch closes, and a softer
    //     tick as it opens;
    //   - a Home button down and to the left while a demo runs, which goes back to the app library.
    //     It stays put in the room so the gaze can reach it, and comes along when the user turns
    //     away from it or walks off.
    // Makes itself when the app starts; nothing in a scene refers to it.
    public class GestureHud : MonoBehaviour
    {
        const float k_Distance = 1f;
        // Degrees below the middle of the view.
        const float k_ChipPitch = 19f;
        static readonly Vector2 k_ChipSize = new(300f, 40f);
        const float k_FollowRate = 10f;
        const float k_FlashSeconds = 0.9f;

        const float k_HomePitch = -34f;
        const float k_HomeYaw = -34f;
        const float k_HomeTurn = 50f;
        const float k_HomeWalk = 0.7f;

        static readonly Color k_Seen = new(0.30f, 0.85f, 0.45f);
        static readonly Color k_Unseen = new(0.6f, 0.6f, 0.65f);
        static readonly Color k_Active = new(0.04f, 0.52f, 1f);
        static readonly Color k_Refused = new(1f, 0.41f, 0.38f);

        CoreServices m_Core;
        RectTransform m_Hud;
        CanvasGroup m_Chip;
        Image m_Dot;
        TMP_Text m_Text;
        RectTransform m_Home;
        Vector3 m_HomeHead;
        Vector3 m_HomeForward;
        bool m_HomePlaced;
        AudioSource m_Audio;
        AudioClip m_Down;
        AudioClip m_Up;

        string m_Flash = "";
        Color m_FlashColor;
        float m_FlashUntil;
        bool m_Held;
        PinchSource m_HeldSource;
        string m_Shown;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            var root = new GameObject("Gesture HUD");
            DontDestroyOnLoad(root);
            root.AddComponent<GestureHud>();
        }

        void OnEnable()
        {
            PinchRouter.Began += OnPinch;
            PinchRouter.Ended += OnRelease;
        }

        void OnDisable()
        {
            PinchRouter.Began -= OnPinch;
            PinchRouter.Ended -= OnRelease;
        }

        void Build()
        {
            m_Hud = M3.Canvas("Chip Canvas", transform, k_ChipSize, k_Distance);
            var chip = M3.Group("Chip", m_Hud, Vector2.zero, k_ChipSize);
            m_Chip = chip.gameObject.AddComponent<CanvasGroup>();
            m_Chip.blocksRaycasts = false;
            m_Chip.interactable = false;
            m_Chip.alpha = 0f;
            M3.Surface("Back", chip, Vector2.zero, k_ChipSize, M3Theme.Surface, M3Theme.k_ShapeFull);
            m_Dot = M3.Surface("Dot", chip, new Vector2(-k_ChipSize.x / 2f + 22f, 0f), new Vector2(12f, 12f), k_Unseen, M3Theme.k_ShapeFull);
            m_Text = M3.Text("Text", chip, "", M3Theme.Type.LabelLarge, new Vector2(12f, 0f), new Vector2(k_ChipSize.x - 64f, 36f));
            m_Text.textWrappingMode = TextWrappingModes.NoWrap;

            m_Home = WorldUi.Panel("Home", transform, new Vector2(76f, 76f), k_Distance, radius: M3Theme.k_ShapeFull);
            var home = M3.IconButton("Home Button", m_Home, "home", M3Button.Variant.Tonal, Vector2.zero, GoHome, 60f);
            home.Button.navigation = new Navigation { mode = Navigation.Mode.None };
            m_Home.gameObject.SetActive(false);

            m_Audio = gameObject.AddComponent<AudioSource>();
            m_Audio.playOnAwake = false;
            m_Audio.spatialBlend = 0f;
            m_Down = Tick("Pinch Down", 1500f, 0.035f);
            m_Up = Tick("Pinch Up", 900f, 0.03f);
        }

        // A short, soft tick: a tone that dies away.
        static AudioClip Tick(string name, float hertz, float seconds)
        {
            const int rate = 44100;
            var samples = new float[Mathf.CeilToInt(rate * seconds)];
            for (var i = 0; i < samples.Length; i++)
            {
                var t = i / (float)rate;
                samples[i] = Mathf.Sin(2f * Mathf.PI * hertz * t) * Mathf.Exp(-t * 90f) * 0.6f;
            }
            var clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }

        void GoHome()
        {
            if (m_Core != null && m_Core.Demos != null)
                m_Core.Demos.ExitToLobby();
        }

        // What a pinch did, in a word or two. Pure, for testing.
        public static string Describe(PinchRoute route) => route switch
        {
            PinchRoute.Button or PinchRoute.Click => "Pinch: clicked",
            PinchRoute.Demo => "Pinch: holding",
            PinchRoute.Grab => "Pinch: grabbed",
            PinchRoute.Settings => "Pinch: settings",
            _ => "Pinch: nothing there",
        };

        void OnPinch(PinchSource source, PinchRoute route, GameObject target)
        {
            if (m_Core == null)
                return;
            m_Flash = Describe(route);
            m_FlashColor = route == PinchRoute.Ignored ? k_Refused : k_Active;
            m_FlashUntil = Time.unscaledTime + k_FlashSeconds;
            m_Held = route is PinchRoute.Demo or PinchRoute.Grab;
            m_HeldSource = source;
            if (m_Audio != null)
                m_Audio.PlayOneShot(m_Down, 0.5f);
            DeviceState.Haptic(m_Held ? 1 : 0);
        }

        void OnRelease()
        {
            if (m_Core == null)
                return;
            var wasHeld = m_Held;
            m_Held = false;
            if (!wasHeld)
                return;
            m_Flash = "Released";
            m_FlashColor = k_Seen;
            m_FlashUntil = Time.unscaledTime + 0.5f;
            if (m_Audio != null)
                m_Audio.PlayOneShot(m_Up, 0.4f);
        }

        void LateUpdate()
        {
            if (m_Core == null)
            {
                m_Core = CoreServices.Instance;
                if (m_Core == null)
                    return;
                Build();
            }
            var head = m_Core.Head;
            if (head == null)
                return;

            // The chip rides with the head, eased so it doesn't shake with it.
            var position = head.position + head.rotation * Quaternion.Euler(k_ChipPitch, 0f, 0f) * Vector3.forward * k_Distance;
            var rotation = Quaternion.LookRotation(position - head.position, head.up);
            var ease = 1f - Mathf.Exp(-Time.unscaledDeltaTime * k_FollowRate);
            m_Hud.SetPositionAndRotation(Vector3.Lerp(m_Hud.position, position, ease), Quaternion.Slerp(m_Hud.rotation, rotation, ease));

            UpdateChip();
            UpdateHome(head);
        }

        void UpdateChip()
        {
            var now = Time.unscaledTime;
            var hands = m_Core.State.Hands;
            var tracker = m_Core.HandTracker;
            var seen = hands && tracker != null && tracker.IsTracking;
            if (m_Held && m_HeldSource == PinchSource.Hand && m_Core.HandRig != null && !m_Core.HandRig.IsPinching)
                m_Held = false;

            string text;
            Color color;
            float alpha;
            var zoom = TwoHandZoom.Active;
            if (zoom != null)
            {
                text = $"Resizing: {Mathf.RoundToInt(zoom.Zoom * 100f)}%";
                color = k_Active;
                alpha = 1f;
            }
            else if (SpatialWindow.Dragging != null)
            {
                text = "Moving window: open fingers to drop";
                color = k_Active;
                alpha = 1f;
            }
            else if (now < m_FlashUntil)
            {
                text = m_Flash;
                color = m_FlashColor;
                alpha = 1f;
            }
            else if (m_Held)
            {
                text = "Holding";
                color = k_Active;
                alpha = 1f;
            }
            else if (hands)
            {
                text = seen ? "Hand seen" : "No hand in view";
                color = seen ? k_Seen : k_Unseen;
                alpha = seen ? 0.45f : 0.7f;
            }
            else
            {
                text = "";
                color = k_Unseen;
                alpha = 0f;
            }

            if (text != m_Shown && text.Length > 0)
            {
                m_Shown = text;
                m_Text.text = text;
            }
            m_Dot.color = color;
            m_Chip.alpha = Mathf.MoveTowards(m_Chip.alpha, alpha, Time.unscaledDeltaTime * 6f);
        }

        void UpdateHome(Transform head)
        {
            var inDemo = m_Core.Demos != null && m_Core.Demos.Current != null;
            if (m_Home.gameObject.activeSelf != inDemo)
            {
                m_Home.gameObject.SetActive(inDemo);
                m_HomePlaced = false;
            }
            if (!inDemo)
                return;
            var forward = Vector3.ProjectOnPlane(head.forward, Vector3.up);
            if (forward.sqrMagnitude < 1e-4f)
                return;
            forward.Normalize();
            if (m_HomePlaced && Vector3.Angle(forward, m_HomeForward) < k_HomeTurn &&
                Vector3.Distance(head.position, m_HomeHead) < k_HomeWalk)
                return;
            m_HomePlaced = true;
            m_HomeForward = forward;
            m_HomeHead = head.position;
            WorldUi.PlaceInFront(m_Home, head, k_Distance, k_HomePitch, k_HomeYaw);
        }
    }
}
