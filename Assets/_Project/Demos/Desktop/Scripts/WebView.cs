using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace CardboardXR.Demos.Desktop
{
    // A web page as a texture: the C# side of CardboardXRWebView.mm, which keeps a real web view out
    // of sight and snapshots it. Call Update every frame; the texture has its top row first, so draw
    // it flipped. Only on an iPhone: elsewhere it stays black and Supported is false.
    public sealed class WebView : IDisposable
    {
        // The page's size in CSS pixels, and the texture's in pixels.
        public const int k_PageWidth = 1024;
        public const int k_PageHeight = 576;
        public const int k_Width = 1280;
        public const int k_Height = 720;

        int m_Handle;
        int m_Frame;
        Texture2D m_Texture;

#if UNITY_IOS && !UNITY_EDITOR
        public static bool Supported => true;
#else
        public static bool Supported => false;
#endif

        public Texture Texture => m_Texture;

        public bool IsOpen => m_Handle != 0;

        public WebView()
        {
            m_Texture = new Texture2D(k_Width, k_Height, TextureFormat.RGBA32, false)
            {
                name = "Web Page",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear,
                hideFlags = HideFlags.DontSave,
            };
            var black = new Color32[k_Width * k_Height];
            for (var i = 0; i < black.Length; i++)
                black[i] = new Color32(0, 0, 0, 255);
            m_Texture.SetPixels32(black);
            m_Texture.Apply(false);
#if UNITY_IOS && !UNITY_EDITOR
            m_Handle = CXRWeb_Create(k_Width, k_Height, k_PageWidth, k_PageHeight);
            if (m_Handle == 0)
                Debug.LogWarning("[Desktop] Couldn't make a web view");
#endif
        }

        // Asks for the next snapshot and copies in the last one if it's new.
        public void Update()
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (m_Handle == 0)
                return;
            var frame = CXRWeb_Tick(m_Handle);
            if (frame == m_Frame)
                return;
            m_Frame = frame;
            var pixels = CXRWeb_Pixels(m_Handle);
            if (pixels == IntPtr.Zero)
                return;
            m_Texture.LoadRawTextureData(pixels, k_Width * k_Height * 4);
            m_Texture.Apply(false);
#endif
        }

        // How many snapshots have arrived, for the logs.
        public int Frames => m_Frame;

        public void Load(string url)
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (m_Handle != 0)
                CXRWeb_Load(m_Handle, url);
#endif
        }

        public void Run(string script)
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (m_Handle != 0)
                CXRWeb_Eval(m_Handle, script);
#endif
        }

        public void Back()
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (m_Handle != 0)
                CXRWeb_Back(m_Handle);
#endif
        }

        public void Forward()
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (m_Handle != 0)
                CXRWeb_Forward(m_Handle);
#endif
        }

        public void Reload()
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (m_Handle != 0)
                CXRWeb_Reload(m_Handle);
#endif
        }

        public string Url
        {
            get
            {
#if UNITY_IOS && !UNITY_EDITOR
                return m_Handle != 0 ? CXRWeb_Url(m_Handle) ?? "" : "";
#else
                return "";
#endif
            }
        }

        public string Title
        {
            get
            {
#if UNITY_IOS && !UNITY_EDITOR
                return m_Handle != 0 ? CXRWeb_Title(m_Handle) ?? "" : "";
#else
                return "";
#endif
            }
        }

        public void Dispose()
        {
#if UNITY_IOS && !UNITY_EDITOR
            if (m_Handle != 0)
                CXRWeb_Destroy(m_Handle);
#endif
            m_Handle = 0;
            if (m_Texture != null)
                UnityEngine.Object.Destroy(m_Texture);
            m_Texture = null;
        }

#if UNITY_IOS && !UNITY_EDITOR
        [DllImport("__Internal")] static extern int CXRWeb_Create(int width, int height, int pageWidth, int pageHeight);
        [DllImport("__Internal")] static extern void CXRWeb_Destroy(int handle);
        [DllImport("__Internal")] static extern void CXRWeb_Load(int handle, string url);
        [DllImport("__Internal")] static extern int CXRWeb_Tick(int handle);
        [DllImport("__Internal")] static extern IntPtr CXRWeb_Pixels(int handle);
        [DllImport("__Internal")] static extern void CXRWeb_Eval(int handle, string script);
        [DllImport("__Internal")] static extern void CXRWeb_Back(int handle);
        [DllImport("__Internal")] static extern void CXRWeb_Forward(int handle);
        [DllImport("__Internal")] static extern void CXRWeb_Reload(int handle);
        // The plugin hands over copies, which the runtime frees after making the strings.
        [DllImport("__Internal")] static extern string CXRWeb_Url(int handle);
        [DllImport("__Internal")] static extern string CXRWeb_Title(int handle);
#endif
    }
}
