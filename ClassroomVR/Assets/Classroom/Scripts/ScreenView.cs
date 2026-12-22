using UnityEngine;

namespace ClassroomVR
{
    /// How directly the participant faces a screen and how much of it is in view. Same measures as the
    /// original PercentVisibleTracker, computed without allocating.
    public class ScreenView : MonoBehaviour
    {
        [Tooltip("Lower-left, lower-right and upper-left corners, in this object's space.")]
        public Vector3 lowerLeft = new Vector3(-0.5f, -0.5f, 0), lowerRight = new Vector3(0.5f, -0.5f, 0), upperLeft = new Vector3(-0.5f, 0.5f, 0);
        public int samples = 20;

        public Vector3 Center => transform.TransformPoint((lowerRight + upperLeft) * 0.5f);

        /// Degrees from the centre of view to the centre of the screen: x = up/down, y = left/right.
        public Vector2 LookAngles(Transform head)
        {
            Vector3 d = head.InverseTransformPoint(Center);
            return new Vector2(Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg, Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg);
        }

        /// Share (0-1) of the screen inside a fixed field of view, so headsets, phones and computers are comparable.
        public float PercentVisible(Transform head, float horizontalFov, float verticalFov)
        {
            Vector3 o = head.InverseTransformPoint(transform.TransformPoint(lowerLeft));
            Vector3 r = head.InverseTransformPoint(transform.TransformPoint(lowerRight)) - o, u = head.InverseTransformPoint(transform.TransformPoint(upperLeft)) - o;
            float tx = Mathf.Tan(horizontalFov * 0.5f * Mathf.Deg2Rad), ty = Mathf.Tan(verticalFov * 0.5f * Mathf.Deg2Rad); int seen = 0;
            for (int i = 0; i < samples; i++)
                for (int j = 0; j < samples; j++)
                {
                    Vector3 p = o + r * ((i + 0.5f) / samples) + u * ((j + 0.5f) / samples);
                    if (p.z > 0 && Mathf.Abs(p.x) <= p.z * tx && Mathf.Abs(p.y) <= p.z * ty) seen++;
                }
            return seen / (float)(samples * samples);
        }
    }
}
