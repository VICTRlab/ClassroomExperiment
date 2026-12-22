using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine.SceneManagement;
using UXF;

namespace ClassroomVR
{
    /// Browser builds save to a zip download, all others to files. Runs before UXF's own check of the scene being built.
    class PlatformSavers : IProcessSceneWithReport
    {
        public int callbackOrder => -10;
        public void OnProcessScene(Scene scene, BuildReport report)
        {
            if (report == null) return; bool web = report.summary.platform == BuildTarget.WebGL;
            foreach (var h in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<DataHandler>(true))) h.active = h is BrowserZipSaver ? web : !web;
        }
    }
}
