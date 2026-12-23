using CardboardXR.Hands;
using NUnit.Framework;
using UnityEngine;

namespace CardboardXR.Tests
{
    public class HandPoseTests
    {
        // A hand held up, palm forward: knuckles in a row, each finger either straight up or folded
        // back down toward the palm.
        static Vector3[] Hand(bool index, bool middle, bool ring, bool little, Vector3 thumbTip)
        {
            var joints = new Vector3[21];
            joints[1] = new Vector3(0.02f, 0.02f, 0f);
            joints[2] = new Vector3(0.035f, 0.04f, 0f);
            joints[3] = Vector3.Lerp(joints[2], thumbTip, 0.5f);
            joints[4] = thumbTip;
            var straight = new[] { index, middle, ring, little };
            for (var finger = 0; finger < 4; finger++)
            {
                var knuckle = 5 + finger * 4;
                var root = new Vector3(0.03f - finger * 0.02f, 0.09f, 0f);
                joints[knuckle] = root;
                joints[knuckle + 1] = root + new Vector3(0f, 0.04f, 0f);
                joints[knuckle + 2] = straight[finger] ? root + new Vector3(0f, 0.065f, 0f) : root + new Vector3(0f, 0.04f, 0.025f);
                joints[knuckle + 3] = straight[finger] ? root + new Vector3(0f, 0.085f, 0f) : root + new Vector3(0f, 0.015f, 0.025f);
            }
            return joints;
        }

        static readonly Vector3 k_ThumbIn = new(0.02f, 0.085f, 0.02f);
        static readonly Vector3 k_ThumbUp = new(0.04f, 0.13f, 0f);

        [Test]
        public void ShapesAreToldApart()
        {
            Assert.AreEqual(HandPose.Open, HandPoses.Classify(Hand(true, true, true, true, k_ThumbUp), Vector3.up));
            Assert.AreEqual(HandPose.Point, HandPoses.Classify(Hand(true, false, false, false, k_ThumbIn), Vector3.up));
            Assert.AreEqual(HandPose.Peace, HandPoses.Classify(Hand(true, true, false, false, k_ThumbIn), Vector3.up));
            Assert.AreEqual(HandPose.Fist, HandPoses.Classify(Hand(false, false, false, false, k_ThumbIn), Vector3.up));
            Assert.AreEqual(HandPose.ThumbsUp, HandPoses.Classify(Hand(false, false, false, false, k_ThumbUp), Vector3.up));
            Assert.AreEqual(HandPose.None, HandPoses.Classify(Hand(false, true, false, true, k_ThumbIn), Vector3.up));
        }

        [Test]
        public void APoseHasToHold()
        {
            var state = new HandPoseState();
            Assert.IsFalse(state.Update(HandPose.Fist, 0.1f));
            Assert.IsFalse(state.Update(HandPose.Open, 0.1f));
            Assert.IsFalse(state.Update(HandPose.Open, 0.05f));
            Assert.IsTrue(state.Update(HandPose.Open, 0.1f));
            Assert.AreEqual(HandPose.Open, state.Pose);
        }
    }
}
