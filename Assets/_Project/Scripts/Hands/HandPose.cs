using UnityEngine;

namespace CardboardXR.Hands
{
    // A hand shape recognized from the 21 joints.
    public enum HandPose
    {
        None,
        Open,
        Fist,
        Point,
        Peace,
        ThumbsUp,
    }

    // Reads a hand's shape from its joints (the hand model's order: wrist 0, then four joints each
    // for the thumb, index, middle, ring and little fingers, knuckle to tip), in any space measured
    // in one unit. Each finger is straight, curled or in between, from the angle between its first
    // bone and its last; the shape follows from which are which. Pure, for testing.
    public static class HandPoses
    {
        public const int k_Wrist = 0;
        public const int k_ThumbBase = 2;
        public const int k_ThumbTip = 4;
        public const int k_Index = 5;
        public const int k_Middle = 9;
        public const int k_Ring = 13;
        public const int k_Little = 17;
        public const int k_MiddleTip = 12;

        // The cosine between a finger's first and last bones: above k_Straight it's extended, below
        // k_Curled it's folded into the palm. A relaxed, half-bent finger is neither.
        public const float k_Straight = 0.65f;
        public const float k_Curled = 0.05f;
        // The thumb is out when its tip is this many palm widths from the index knuckle.
        public const float k_ThumbOut = 0.75f;
        // And up when it points within about 50 degrees of straight up.
        public const float k_ThumbUp = 0.64f;

        // 1 for a finger held straight, -1 for one folded back on itself. knuckle is the finger's
        // first joint.
        public static float Straightness(Vector3[] joints, int knuckle)
        {
            var first = joints[knuckle + 1] - joints[knuckle];
            var last = joints[knuckle + 3] - joints[knuckle + 2];
            var lengths = first.magnitude * last.magnitude;
            return lengths < 1e-9f ? 0f : Vector3.Dot(first, last) / lengths;
        }

        public static HandPose Classify(Vector3[] joints, Vector3 up)
        {
            if (joints == null || joints.Length < 21)
                return HandPose.None;
            var index = Straightness(joints, k_Index);
            var middle = Straightness(joints, k_Middle);
            var ring = Straightness(joints, k_Ring);
            var little = Straightness(joints, k_Little);

            if (index > k_Straight && middle > k_Straight && ring > k_Straight && little > k_Straight)
                return HandPose.Open;
            if (index > k_Straight && middle > k_Straight && ring < k_Curled && little < k_Curled)
                return HandPose.Peace;
            if (index > k_Straight && middle < k_Curled && ring < k_Curled && little < k_Curled)
                return HandPose.Point;
            if (index < k_Curled && middle < k_Curled && ring < k_Curled && little < k_Curled)
            {
                var palmWidth = Vector3.Distance(joints[k_Index], joints[k_Little]);
                var thumb = joints[k_ThumbTip] - joints[k_ThumbBase];
                var thumbOut = Vector3.Distance(joints[k_ThumbTip], joints[k_Index]) > k_ThumbOut * palmWidth;
                if (thumbOut && thumb.sqrMagnitude > 1e-9f && Vector3.Dot(thumb.normalized, up) > k_ThumbUp)
                    return HandPose.ThumbsUp;
                return HandPose.Fist;
            }
            return HandPose.None;
        }
    }

    // Steadies a stream of pose readings: a pose counts once it has been read for k_HoldSeconds, so a
    // hand passing through a shape on its way to another doesn't set it off.
    public class HandPoseState
    {
        public const float k_HoldSeconds = 0.2f;

        HandPose m_Candidate;
        float m_For;

        public HandPose Pose { get; private set; }

        // Returns whether the steady pose changed.
        public bool Update(HandPose reading, float deltaTime)
        {
            if (reading == Pose)
            {
                m_Candidate = reading;
                m_For = 0f;
                return false;
            }
            if (reading != m_Candidate)
            {
                m_Candidate = reading;
                m_For = 0f;
            }
            m_For += deltaTime;
            if (m_For < k_HoldSeconds)
                return false;
            Pose = reading;
            m_For = 0f;
            return true;
        }

        public void Reset()
        {
            Pose = m_Candidate = HandPose.None;
            m_For = 0f;
        }
    }
}
