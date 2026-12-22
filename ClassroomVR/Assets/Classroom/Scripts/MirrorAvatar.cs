using UnityEngine;

namespace ClassroomVR
{
    /// The participant's body, seen only in the hallway mirror. It follows the head, and the hands when a headset is used.
    public class MirrorAvatar : MonoBehaviour
    {
        public PlayerRig rig;
        public Transform headBone;
        public Transform[] upperArms = new Transform[2], forearms = new Transform[2], hands = new Transform[2]; // left, right
        public Vector3 eyes;          // eye position in this object's space, standing
        Quaternion headRest; readonly Quaternion[] upRest = new Quaternion[2], foreRest = new Quaternion[2]; float yaw; bool ready;

        void Awake() { headRest = Quaternion.Inverse(transform.rotation) * headBone.rotation; for (int i = 0; i < 2; i++) { upRest[i] = upperArms[i].localRotation; foreRest[i] = forearms[i].localRotation; } }
        void OnEnable() => ready = false;

        void LateUpdate()
        {
            var h = rig.head; float hy = h.eulerAngles.y;
            if (!ready) { yaw = hy; ready = true; }
            float off = Mathf.DeltaAngle(yaw, hy); yaw += off * (1 - Mathf.Exp(-3f * Time.deltaTime)); if (Mathf.Abs(off) > 60) yaw = hy - Mathf.Sign(off) * 60; // the body turns after the head
            float scale = Mathf.Clamp((h.position.y - rig.transform.position.y) / eyes.y, 0.6f, 1.25f); var body = Quaternion.Euler(0, yaw, 0);
            transform.localScale = Vector3.one * scale; Vector3 at = h.position - body * (eyes * scale); at.y = rig.transform.position.y; transform.SetPositionAndRotation(at, body);
            headBone.rotation = h.rotation * headRest;
            for (int i = 0; i < 2; i++)
            {
                upperArms[i].localRotation = upRest[i]; forearms[i].localRotation = foreRest[i];
                if (rig.UsingHeadset) Reach(upperArms[i], forearms[i], hands[i], (i == 0 ? rig.leftHand : rig.rightHand).position, body * new Vector3(i == 0 ? -0.4f : 0.4f, -1, -0.5f));
            }
        }

        /// Two-bone reach: bends the elbow so the wrist lands on the controller.
        static void Reach(Transform a, Transform b, Transform c, Vector3 target, Vector3 elbowHint)
        {
            float ab = Vector3.Distance(a.position, b.position), bc = Vector3.Distance(b.position, c.position); Vector3 to = target - a.position; float d = Mathf.Clamp(to.magnitude, Mathf.Abs(ab - bc) + 0.01f, ab + bc - 0.005f); to.Normalize();
            float along = (ab * ab - bc * bc + d * d) / (2 * d), side = Mathf.Sqrt(Mathf.Max(0, ab * ab - along * along)); Vector3 pole = Vector3.ProjectOnPlane(elbowHint, to).normalized;
            Vector3 elbow = a.position + to * along + pole * side, wrist = a.position + to * d;
            a.rotation = Quaternion.FromToRotation(b.position - a.position, elbow - a.position) * a.rotation;
            b.rotation = Quaternion.FromToRotation(c.position - b.position, wrist - b.position) * b.rotation;
        }
    }
}
