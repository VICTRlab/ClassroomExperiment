using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Rendering;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;
using UnityEngine.XR.OpenXR.Features.Interactions;
using UnityEngine.XR.OpenXR.Features.MetaQuestSupport;

namespace ClassroomVR
{
    /// Builds/VirtualClassroom_Quest3.apk and Builds/Web.
    public static class ClassroomBuild
    {
        const string Version = "2.0.0";

        [MenuItem("Classroom/Apply project settings")]
        public static void Configure()
        {
            var a = NamedBuildTarget.Android; var w = NamedBuildTarget.WebGL;
            PlayerSettings.companyName = "VICTR Lab"; PlayerSettings.productName = "Virtual Classroom"; PlayerSettings.bundleVersion = Version; PlayerSettings.Android.bundleVersionCode = 1; PlayerSettings.SetApplicationIdentifier(a, "com.victrlab.classroom");
            PlayerSettings.colorSpace = ColorSpace.Linear; PlayerSettings.gcIncremental = true; PlayerSettings.stripEngineCode = true; PlayerSettings.runInBackground = true;
            PlayerSettings.SetScriptingBackend(a, ScriptingImplementation.IL2CPP); PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64; PlayerSettings.Android.minSdkVersion = (AndroidSdkVersions)32; PlayerSettings.Android.targetSdkVersion = (AndroidSdkVersions)34;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.Android, false); PlayerSettings.SetGraphicsAPIs(BuildTarget.Android, new[] { GraphicsDeviceType.Vulkan }); PlayerSettings.SetMobileMTRendering(a, true); PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft; PlayerSettings.Android.forceInternetPermission = false;
            foreach (var target in new[] { a, w })
                for (var t = GraphicsTier.Tier1; t <= GraphicsTier.Tier3; t++)
                {
                    var ts = EditorGraphicsSettings.GetTierSettings(target, t); ts.reflectionProbeBoxProjection = true; ts.reflectionProbeBlending = false; ts.detailNormalMap = false; ts.hdr = false; ts.standardShaderQuality = ShaderQuality.Medium; ts.renderingPath = RenderingPath.Forward; ts.cascadedShadowMaps = false; ts.semitransparentShadows = false; ts.enableLPPV = false; EditorGraphicsSettings.SetTierSettings(target, t, ts);
                }
            var ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]); ps.FindProperty("activeInputHandler").intValue = 1; ps.ApplyModifiedPropertiesWithoutUndo(); // Input System only
            Quality(); AssetDatabase.SaveAssets(); Debug.Log("[BUILD] settings applied");
        }

        /// One quality level for headset, phones and computers: 4x smoothing, no realtime shadows or lights (all light is baked).
        static void Quality()
        {
            var q = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0]); var levels = q.FindProperty("m_QualitySettings"); int idx = -1;
            for (int i = 0; i < levels.arraySize; i++) if (levels.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == "Classroom") idx = i;
            if (idx < 0) { idx = levels.arraySize; levels.InsertArrayElementAtIndex(idx - 1); idx = levels.arraySize - 1; }
            var l = levels.GetArrayElementAtIndex(idx); l.FindPropertyRelative("name").stringValue = "Classroom"; void I(string n, int v) { var p = l.FindPropertyRelative(n); if (p != null) p.intValue = v; else Debug.LogWarning("[BUILD] no quality field " + n); }
            I("antiAliasing", 4); I("shadows", 0); I("pixelLightCount", 0); I("anisotropicTextures", 1); I("vSyncCount", 0); I("softParticles", 0); I("realtimeReflectionProbes", 0); I("globalTextureMipmapLimit", 0); I("skinWeights", 4);
            var per = q.FindProperty("m_PerPlatformDefaultQuality");
            foreach (var plat in new[] { "Android", "WebGL" }) { bool found = false; for (int i = 0; i < per.arraySize; i++) { var e = per.GetArrayElementAtIndex(i); if (e.FindPropertyRelative("first").stringValue == plat) { e.FindPropertyRelative("second").intValue = idx; found = true; } } if (!found) { per.InsertArrayElementAtIndex(0); var e = per.GetArrayElementAtIndex(0); e.FindPropertyRelative("first").stringValue = plat; e.FindPropertyRelative("second").intValue = idx; } }
            q.FindProperty("m_CurrentQuality").intValue = idx; q.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Xr()
        {
            var g = BuildTargetGroup.Android; EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.k_SettingsKey, out XRGeneralSettingsPerBuildTarget per);
            if (!per) { Directory.CreateDirectory("Assets/XR"); per = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>(); AssetDatabase.CreateAsset(per, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset"); EditorBuildSettings.AddConfigObject(XRGeneralSettings.k_SettingsKey, per, true); }
            if (!per.HasSettingsForBuildTarget(g)) per.CreateDefaultSettingsForBuildTarget(g); if (!per.HasManagerSettingsForBuildTarget(g)) per.CreateDefaultManagerSettingsForBuildTarget(g);
            var mgr = per.ManagerSettingsForBuildTarget(g); per.SettingsForBuildTarget(g).InitManagerOnStart = true; if (!mgr.activeLoaders.Any(x => x is OpenXRLoader)) Debug.Log("[BUILD] loader assigned: " + XRPackageMetadataStore.AssignLoader(mgr, typeof(OpenXRLoader).FullName, g));
            FeatureHelpers.RefreshFeatures(g); var ox = OpenXRSettings.GetSettingsForBuildTargetGroup(g); ox.renderMode = OpenXRSettings.RenderMode.SinglePassInstanced; ox.depthSubmissionMode = OpenXRSettings.DepthSubmissionMode.None;
            void On<T>() where T : OpenXRFeature { var f = ox.GetFeature<T>(); f.enabled = true; EditorUtility.SetDirty(f); Debug.Log("[BUILD] feature on: " + typeof(T).Name); } On<MetaQuestFeature>(); On<OculusTouchControllerProfile>(); On<MetaQuestTouchPlusControllerProfile>();
            var mq = new SerializedObject(ox.GetFeature<MetaQuestFeature>()); foreach (var n in new[] { "m_symmetricProjection", "m_optimizeBufferDiscards", "forceRemoveInternetPermission" }) { var p = mq.FindProperty(n); if (p != null) p.boolValue = true; else Debug.LogWarning("[BUILD] no field " + n); } var td = mq.FindProperty("targetDevices"); for (int i = 0; i < td.arraySize; i++) { var d = td.GetArrayElementAtIndex(i); if (d.FindPropertyRelative("manifestName").stringValue == "quest") d.FindPropertyRelative("enabled").boolValue = false; } // the 2019 Quest cannot use symmetric projection
            mq.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(ox); EditorUtility.SetDirty(per); EditorUtility.SetDirty(mgr); AssetDatabase.SaveAssets();
        }

        /// Everything except the player builds.
        public static void Prepare() { Configure(); Xr(); ClassroomBuilder.BuildAndBake(); }

        [MenuItem("Classroom/Build for Quest 3")]
        public static void Quest() { Configure(); EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC; Xr(); Directory.CreateDirectory("Builds"); Run($"Builds/VirtualClassroom_Quest3_v{Version}.apk", BuildTarget.Android, BuildTargetGroup.Android, BuildOptions.CompressWithLz4HC); }

        /// The page picks its texture file by device: ASTC for phones, DXT for computers. Everything else is shared.
        [MenuItem("Classroom/Build for browsers")]
        public static void Web()
        {
            Configure(); PlayerSettings.WebGL.template = "PROJECT:Classroom"; PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip; PlayerSettings.WebGL.decompressionFallback = true; PlayerSettings.WebGL.dataCaching = true; PlayerSettings.WebGL.nameFilesAsHashes = false; PlayerSettings.WebGL.exceptionSupport = WebGLExceptionSupport.ExplicitlyThrownExceptionsOnly;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, false); PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { GraphicsDeviceType.OpenGLES3 });
            EditorUserBuildSettings.webGLBuildSubtarget = WebGLTextureSubtarget.ASTC; Run("Builds/Phone", BuildTarget.WebGL, BuildTargetGroup.WebGL, BuildOptions.None);
            EditorUserBuildSettings.webGLBuildSubtarget = WebGLTextureSubtarget.DXT; Run("Builds/Web", BuildTarget.WebGL, BuildTargetGroup.WebGL, BuildOptions.None);
            var data = Directory.GetFiles("Builds/Phone/Build", "*.data*").Single(); File.Copy(data, "Builds/Web/Build/" + Path.GetFileName(data).Replace("Phone.", "Phone."), true);
            foreach (var f in Directory.GetFiles("Builds/Web", "*", SearchOption.AllDirectories)) Debug.Log($"[BUILD] {f} {new FileInfo(f).Length / 1048576f:F2} MB");
        }

        static void Run(string path, BuildTarget target, BuildTargetGroup group, BuildOptions options)
        {
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { ClassroomBuilder.Target }, locationPathName = path, target = target, targetGroup = group, options = options });
            Debug.Log($"[BUILD] {path} {r.summary.result} errors={r.summary.totalErrors} MB={r.summary.totalSize / 1048576f:F1} secs={r.summary.totalTime.TotalSeconds:F0}"); if (r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded) { if (Application.isBatchMode) EditorApplication.Exit(3); throw new System.Exception("Build failed"); }
        }
    }
}
