using UnityEngine;
using UnityEngine.XR;

namespace ClassroomVR
{
    /// Hallway mirror. It draws only while the participant is near it and it is in view, and only the layers it needs,
    /// so it costs nothing during the lesson.
    public class HallMirror : MonoBehaviour
    {
        public Camera viewer;
        public Renderer surface;      // flat; a quad, whose transform.forward points into the wall
        public LayerMask layers;
        public float range = 5f;
        public int size = 1024;
        Camera cam; readonly RenderTexture[] rt = new RenderTexture[2]; MaterialPropertyBlock block;
        static readonly int L = Shader.PropertyToID("_LeftTex"), R = Shader.PropertyToID("_RightTex"), On = Shader.PropertyToID("_On");

        void Start()
        {
            block = new MaterialPropertyBlock(); cam = new GameObject("Mirror camera").AddComponent<Camera>(); cam.enabled = false; cam.transform.SetParent(transform, false);
            cam.stereoTargetEye = StereoTargetEyeMask.None; cam.allowHDR = false; cam.cullingMask = layers; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.gray; cam.useOcclusionCulling = false;
        }

        void LateUpdate()
        {
            Vector3 n = -surface.transform.forward, p = surface.transform.position, to = viewer.transform.position - p;
            bool show = Vector3.Dot(to, n) > 0.05f && to.magnitude < range && InView();
            block.SetFloat(On, show ? 1 : 0);
            if (show)
            {
                bool stereo = viewer.stereoEnabled && XRSettings.enabled;
                Draw(0, stereo ? viewer.GetStereoViewMatrix(Camera.StereoscopicEye.Left) : viewer.worldToCameraMatrix, stereo ? viewer.GetStereoProjectionMatrix(Camera.StereoscopicEye.Left) : viewer.projectionMatrix, n, p);
                if (stereo) Draw(1, viewer.GetStereoViewMatrix(Camera.StereoscopicEye.Right), viewer.GetStereoProjectionMatrix(Camera.StereoscopicEye.Right), n, p);
                block.SetTexture(L, rt[0]); block.SetTexture(R, stereo ? rt[1] : rt[0]);
            }
            surface.SetPropertyBlock(block);
        }

        readonly Plane[] planes = new Plane[6];
        bool InView() { GeometryUtility.CalculateFrustumPlanes(viewer, planes); return GeometryUtility.TestPlanesAABB(planes, surface.bounds); }

        void Draw(int eye, Matrix4x4 view, Matrix4x4 proj, Vector3 n, Vector3 p)
        {
            if (!rt[eye]) rt[eye] = new RenderTexture(size, size, 16) { antiAliasing = 2 };
            float d = -Vector3.Dot(n, p); var m = Matrix4x4.identity;
            m.m00 = 1 - 2 * n.x * n.x; m.m01 = -2 * n.x * n.y; m.m02 = -2 * n.x * n.z; m.m03 = -2 * d * n.x;
            m.m10 = -2 * n.y * n.x; m.m11 = 1 - 2 * n.y * n.y; m.m12 = -2 * n.y * n.z; m.m13 = -2 * d * n.y;
            m.m20 = -2 * n.z * n.x; m.m21 = -2 * n.z * n.y; m.m22 = 1 - 2 * n.z * n.z; m.m23 = -2 * d * n.z;
            cam.transform.position = m.MultiplyPoint3x4(view.inverse.GetColumn(3)); // reflections and lighting use this position
            var flip = Matrix4x4.Scale(new Vector3(-1, 1, 1)); // the picture is drawn left-right flipped and the shader flips it back, so face culling stays normal on every device
            cam.worldToCameraMatrix = flip * view * m; cam.projectionMatrix = flip * proj * flip;
            Vector3 cn = cam.worldToCameraMatrix.MultiplyVector(n).normalized, cp = cam.worldToCameraMatrix.MultiplyPoint(p + n * 0.01f);
            cam.projectionMatrix = cam.CalculateObliqueMatrix(new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn)));
            cam.targetTexture = rt[eye]; cam.Render();
        }

        void OnDestroy() { foreach (var t in rt) if (t) t.Release(); }
    }
}
