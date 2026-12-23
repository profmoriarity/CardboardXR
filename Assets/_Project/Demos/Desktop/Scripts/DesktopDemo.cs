using System.Collections.Generic;
using CardboardXR.UI;
using UnityEngine;

namespace CardboardXR.Demos.Desktop
{
    // Windows in the room: a dock in front of you opens web windows (YouTube, a browser, or the link
    // on the phone's clipboard), each a SpatialWindow to drag by its bar, resize with two hands and
    // close. Up to k_MaxWindows at once, since each is a whole web view; opening another closes the
    // oldest. Works in any mode: in the room in passthrough, or in the dark. Logs [Desktop].
    public class DesktopDemo : Demo
    {
        const float k_DockDistance = 1.1f;
        const float k_DockPitch = -26f;
        const float k_WindowDistance = 1.5f;
        const int k_MaxWindows = 3;
        // Where the first, second and third windows open, in degrees from straight ahead.
        static readonly float[] k_Yaws = { 0f, -52f, 52f };

        // What the opening window searches YouTube for, and the search filter that lists only playlists.
        static readonly string[] k_VrSearches =
        {
            "VR 360 video 4K", "VR180 3D video", "360 VR travel", "VR roller coaster 360", "360 VR nature relaxing", "VR space 360",
        };
        const string k_PlaylistsOnly = "&sp=EgIQAw%3D%3D";

        CoreServices m_Core;
        RectTransform m_Dock;
        readonly List<WebWindow> m_Windows = new();
        int m_Opened;

        public override void OnDemoEnter(CoreServices core)
        {
            m_Core = core;
            BuildDock();
            // Something to watch straight away: a playlist of VR videos, a different one each time.
            var search = k_VrSearches[Random.Range(0, k_VrSearches.Length)];
            Open("YouTube", "https://www.youtube.com/results?search_query=" + System.Uri.EscapeDataString(search) + k_PlaylistsOnly,
                pickPlaylist: true);
            Debug.Log($"[Desktop] Ready, opening a playlist for \"{search}\"");
        }

        public override void OnDemoExit(CoreServices core)
        {
            // A copy: closing a window takes it off the list.
            var open = m_Windows.ToArray();
            m_Windows.Clear();
            foreach (var window in open)
            {
                if (window != null)
                    window.Window.Close();
            }
        }

        void BuildDock()
        {
            var size = new Vector2(612f, 88f);
            m_Dock = WorldUi.Panel("Dock", transform, size, k_DockDistance, radius: M3Theme.k_ShapeFull);
            const float width = 156f;
            const float gap = 8f;
            var x = -size.x / 2f + 16f + width / 2f;
            M3.Button("YouTube", m_Dock, "YouTube", M3Button.Variant.Tonal, new Vector2(x, 0f),
                () => Open("YouTube", "https://www.youtube.com/"), "smart_display", width);
            x += width + gap;
            M3.Button("Browser", m_Dock, "Browser", M3Button.Variant.Tonal, new Vector2(x, 0f),
                () => Open("Browser", "https://www.google.com/"), "public", width);
            x += width + gap;
            M3.Button("Paste Link", m_Dock, "Paste link", M3Button.Variant.Tonal, new Vector2(x, 0f), OpenClipboard, "add", width);
            M3.IconButton("Recenter", m_Dock, "my_location", M3Button.Variant.Text, new Vector2(size.x / 2f - 16f - 28f, 0f), Recenter);
            WorldUi.PlaceInFront(m_Dock, m_Core.Head, k_DockDistance, k_DockPitch);
        }

        void OpenClipboard()
        {
            var url = WebActions.Address(GUIUtility.systemCopyBuffer, "");
            if (url == null)
            {
                Debug.Log("[Desktop] Nothing on the clipboard to open");
                return;
            }
            Open("Link", url);
        }

        void Open(string name, string url, bool pickPlaylist = false)
        {
            m_Windows.RemoveAll(window => window == null);
            while (m_Windows.Count >= k_MaxWindows)
            {
                var oldest = m_Windows[0];
                m_Windows.RemoveAt(0);
                oldest.Window.Close();
            }
            var yaw = k_Yaws[m_Opened % k_Yaws.Length];
            m_Opened++;
            var opened = WebWindow.Open(name, url, transform, m_Core, k_WindowDistance, yaw, pickPlaylist);
            m_Windows.Add(opened);
            opened.Window.Closed += () => m_Windows.Remove(opened);
        }

        // Brings the dock back in front of where the head faces now.
        void Recenter() => WorldUi.PlaceInFront(m_Dock, m_Core.Head, k_DockDistance, k_DockPitch);
    }
}
