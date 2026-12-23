using System;
using UnityEngine;

namespace CardboardXR.Hands
{
    // Gestures beyond the index pinch, from the first hand's joints: its shape (HandPose: open, fist,
    // point, peace, thumbs up), steadied, and a pinch of the thumb and middle finger, which is a
    // second button (web windows go back on it). Anything can read Pose or listen through Instance.
    // Runs only while full hand tracking does. Logs [Gestures].
    public class HandGestures : MonoBehaviour
    {
        // The middle pinch closes nearer than the index pinch does, being the easier one to make by
        // accident, and only with the index finger clearly out of the way.
        const float k_MiddleClose = 0.022f;
        const float k_MiddleOpen = 0.05f;
        const float k_IndexClear = 0.05f;
        const float k_MiddleCooldown = 0.5f;

        [SerializeField] HandTracker m_Tracker;

        readonly HandPoseState m_State = new();
        readonly PinchDetector m_Middle = new(k_MiddleClose, k_MiddleOpen);
        int m_LastResult = -1;
        float m_LastTime;
        float m_NextMiddle;

        public static HandGestures Instance { get; private set; }

        public HandPose Pose => m_State.Pose;

        public bool IsMiddlePinched => m_Middle.IsPinched;

        public event Action<HandPose> PoseChanged;
        public event Action MiddlePinched;

        void OnEnable() => Instance = this;

        void OnDisable()
        {
            if (Instance == this)
                Instance = null;
        }

        void Update()
        {
            if (m_Tracker == null || !m_Tracker.isActiveAndEnabled || !m_Tracker.IsTracking)
            {
                if (m_State.Pose != HandPose.None)
                {
                    m_State.Reset();
                    PoseChanged?.Invoke(HandPose.None);
                }
                m_Middle.Reset();
                m_LastResult = -1;
                return;
            }
            if (m_Tracker.ResultCount == m_LastResult)
                return;
            var now = Time.unscaledTime;
            var elapsed = m_LastResult < 0 ? 0f : Mathf.Min(now - m_LastTime, 0.1f);
            m_LastResult = m_Tracker.ResultCount;
            m_LastTime = now;
            // A collapsed hand shape says nothing about the fingers.
            if (!m_Tracker.ShapeFits)
                return;

            var joints = m_Tracker.Joints;
            if (m_State.Update(HandPoses.Classify(joints, Vector3.up), elapsed))
            {
                Debug.Log($"[Gestures] {m_State.Pose}");
                PoseChanged?.Invoke(m_State.Pose);
            }

            var wasPinched = m_Middle.IsPinched;
            var gap = Vector3.Distance(joints[HandPoses.k_ThumbTip], joints[HandPoses.k_MiddleTip]);
            var indexClear = m_Tracker.PinchDistance > k_IndexClear && m_State.Pose != HandPose.Fist;
            if (wasPinched || indexClear)
                m_Middle.Update(gap);
            if (m_Middle.IsPinched && !wasPinched && now >= m_NextMiddle)
            {
                m_NextMiddle = now + k_MiddleCooldown;
                Debug.Log($"[Gestures] Middle pinch ({gap * 100f:F1} cm)");
                MiddlePinched?.Invoke();
            }
        }
    }
}
