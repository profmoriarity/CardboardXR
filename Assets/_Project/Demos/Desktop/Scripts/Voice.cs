using System.Runtime.InteropServices;

namespace CardboardXR.Demos.Desktop
{
    // Typing by voice: the phone's own speech recognizer, through the plugin (CardboardXRWebView.mm).
    // The first use asks, on the phone's screen, to allow the microphone and speech recognition.
    public static class Voice
    {
        public enum Status
        {
            Idle = 0,
            Listening = 1,
            NotAllowed = 3,
        }

#if UNITY_IOS && !UNITY_EDITOR
        public static bool Supported => true;
        public static void Start() => CXRVoice_Start();
        public static void Stop() => CXRVoice_Stop();
        public static Status State => (Status)CXRVoice_State();
        public static string Text => CXRVoice_Text() ?? "";

        [DllImport("__Internal")] static extern void CXRVoice_Start();
        [DllImport("__Internal")] static extern void CXRVoice_Stop();
        [DllImport("__Internal")] static extern int CXRVoice_State();
        [DllImport("__Internal")] static extern string CXRVoice_Text();
#else
        public static bool Supported => false;
        public static void Start() { }
        public static void Stop() { }
        public static Status State => Status.NotAllowed;
        public static string Text => "";
#endif
    }
}
