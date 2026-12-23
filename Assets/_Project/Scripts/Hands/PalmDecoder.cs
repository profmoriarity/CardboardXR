using UnityEngine;

namespace CardboardXR.Hands
{
    // A palm the detector found, in the detector input's normalized coordinates: 0 to 1 across and
    // down the square input.
    public struct Palm
    {
        public float score;
        public Vector2 center;
        public Vector2 size;
        public Vector2 wrist;
        public Vector2 middleKnuckle;
    }

    // Decodes MediaPipe's BlazePalm detector output. Each of 2016 SSD anchors over the 192-pixel
    // input has a score logit and 18 values: the box center and size, then seven keypoints, as
    // offsets in input pixels.
    public static class PalmDecoder
    {
        public const int InputSize = 192;
        public const int AnchorCount = 2016;
        public const int ValuesPerAnchor = 18;
        // Keypoint 0 is the wrist and keypoint 2 the middle finger's knuckle.
        const int k_WristOffset = 4;
        const int k_MiddleKnuckleOffset = 8;

        // MediaPipe's anchor layout for this model: a 24x24 grid (stride 8) with 2 anchors per cell,
        // then a 12x12 grid (stride 16) with 6, each anchor at its cell's center. Anchors all have
        // unit size, so offsets are only scaled by the input size.
        public static Vector2[] CreateAnchors()
        {
            var anchors = new Vector2[AnchorCount];
            var i = 0;
            foreach (var (grid, perCell) in new[] { (24, 2), (12, 6) })
            {
                for (var y = 0; y < grid; y++)
                {
                    for (var x = 0; x < grid; x++)
                    {
                        var center = new Vector2((x + 0.5f) / grid, (y + 0.5f) / grid);
                        for (var a = 0; a < perCell; a++)
                            anchors[i++] = center;
                    }
                }
            }
            return anchors;
        }

        // The highest-scoring palm, if its score reaches minScore. boxes holds AnchorCount *
        // ValuesPerAnchor values and scores AnchorCount logits.
        public static bool TryDecodeBest(float[] boxes, float[] scores, Vector2[] anchors, float minScore, out Palm palm) =>
            TryDecodeBest(boxes, scores, anchors, minScore, Vector2.zero, 0f, out palm);

        // The same, leaving out palms whose middle is within excludeRadius of excludeCenter, both in the
        // input's normalized coordinates: the hand another tracker already follows, so two trackers
        // take one hand each. A radius of 0 leaves nothing out.
        public static bool TryDecodeBest(float[] boxes, float[] scores, Vector2[] anchors, float minScore, Vector2 excludeCenter,
            float excludeRadius, out Palm palm)
        {
            palm = default;
            // The logit a score of minScore has, so most anchors are passed over with one comparison.
            var clamped = Mathf.Clamp(minScore, 1e-4f, 1f - 1e-4f);
            var minLogit = Mathf.Log(clamped / (1f - clamped));
            var best = -1;
            var radiusSquared = excludeRadius * excludeRadius;
            for (var i = 0; i < AnchorCount; i++)
            {
                if (scores[i] < minLogit || best >= 0 && scores[i] <= scores[best])
                    continue;
                if (excludeRadius > 0f)
                {
                    var center = anchors[i] + new Vector2(boxes[i * ValuesPerAnchor], boxes[i * ValuesPerAnchor + 1]) / InputSize;
                    if ((center - excludeCenter).sqrMagnitude < radiusSquared)
                        continue;
                }
                best = i;
            }
            if (best < 0)
                return false;

            var anchor = anchors[best];
            var o = best * ValuesPerAnchor;
            palm = new Palm
            {
                score = Sigmoid(scores[best]),
                center = anchor + new Vector2(boxes[o], boxes[o + 1]) / InputSize,
                size = new Vector2(boxes[o + 2], boxes[o + 3]) / InputSize,
                wrist = anchor + new Vector2(boxes[o + k_WristOffset], boxes[o + k_WristOffset + 1]) / InputSize,
                middleKnuckle = anchor + new Vector2(boxes[o + k_MiddleKnuckleOffset], boxes[o + k_MiddleKnuckleOffset + 1]) / InputSize,
            };
            return true;
        }

        public static float Sigmoid(float x) => 1f / (1f + Mathf.Exp(-x));
    }
}
