using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace ClassroomVR
{
    /// Rebuilds Assets/Classroom/Scenes/Classroom.unity from the lab's original scene. Edit this code, not the generated scene.
    public static partial class ClassroomBuilder
    {
        public const string Source = "Assets/Original/Scenes/ClassroomVideo.unity", Target = "Assets/Classroom/Scenes/Classroom.unity";
        const string Gen = "Assets/Classroom/Generated", Mats = "Assets/Classroom/Materials", Old = "Assets/Original/School Classroom/";
        static readonly Bounds Hall = new Bounds(new Vector3(-1.4f, 1.95f, 7.95f), new Vector3(15.4f, 3.7f, 4.4f)), Room = new Bounds(new Vector3(11.35f, 1.95f, 11.25f), new Vector3(9.9f, 3.75f, 11.9f));

        [MenuItem("Classroom/Rebuild scene")]
        public static void Build()
        {
            foreach (var d in new[] { "Assets/Classroom/Scenes", Gen, Mats }) Directory.CreateDirectory(d); AssetDatabase.Refresh();
            PlayerSettings.colorSpace = ColorSpace.Linear; SurfaceTextures.Make(); ImportSettings(); AssetDatabase.CopyAsset(Source, Target);
            var scene = EditorSceneManager.OpenScene(Target); Clean();
            var world = MergeRoom(); Extras(world); Lights(world);
            People(); Rig();
            EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); AssetDatabase.SaveAssets(); Debug.Log("[BUILD] scene saved");
        }

        // ---------- textures ----------
        static void ImportSettings()
        {
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var g in AssetDatabase.FindAssets("t:Texture2D", new[] { "Assets/Original", SurfaceTextures.Dir }))
                {
                    string p = AssetDatabase.GUIDToAssetPath(g); if (!(AssetImporter.GetAtPath(p) is TextureImporter t) || p.Contains("/Scenes/")) continue;
                    bool person = p.Contains("/Character/"), normal = t.textureType == TextureImporterType.NormalMap, big = p.EndsWith("Tiles.png") || p.EndsWith("Tiles N.png") || p.EndsWith("/Sky.png");
                    int max = big ? 2048 : person ? (p.Contains("Skin_Head_Diffuse") || p.Contains("Hoodie_Diffuse") || p.Contains("Dress_Diffuse") || p.Contains("Hair") ? 1024 : 512) : 1024;
                    t.mipmapEnabled = true; t.streamingMipmaps = false; t.anisoLevel = person ? 2 : 8; t.filterMode = FilterMode.Trilinear; t.maxTextureSize = max; t.isReadable = false; t.npotScale = TextureImporterNPOTScale.ToNearest;
                    if (person && p.EndsWith("Diffuse.png")) t.alphaIsTransparency = t.DoesSourceTextureHaveAlpha();
                    foreach (var plat in new[] { "Android", "WebGL" })
                    {
                        var s = t.GetPlatformTextureSettings(plat); s.overridden = plat == "Android"; s.maxTextureSize = max; s.format = normal ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6; s.compressionQuality = 60; t.SetPlatformTextureSettings(s);
                    }
                    AssetDatabase.WriteImportSettingsIfDirty(p); t.SaveAndReimport();
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
        }

        static Texture2D Tex(string p) { var t = AssetDatabase.LoadAssetAtPath<Texture2D>(p); if (!t) Debug.LogWarning("[BUILD] no texture " + p); return t; }
        static Material Mat(string n, string shader = "Standard")
        {
            string p = $"{Mats}/{n}.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (!m) { m = new Material(Shader.Find(shader)); AssetDatabase.CreateAsset(m, p); } m.shader = Shader.Find(shader); return m;
        }
        static Material Std(string n, Color c, float smooth, Texture map = null, Texture normal = null, float bump = 1, float metal = 0)
        {
            var m = Mat(n); m.color = c; m.mainTexture = map; m.SetFloat("_Glossiness", smooth); m.SetFloat("_Metallic", metal); m.SetTexture("_BumpMap", normal); m.SetFloat("_BumpScale", bump);
            if (normal) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP"); m.mainTextureScale = Vector2.one; m.enableInstancing = true; EditorUtility.SetDirty(m); return m;
        }
        static Material Glow(string n, Color c, float power, bool bake)
        {
            var m = Std(n, Color.black, 0); m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c * power); m.globalIlluminationFlags = bake ? MaterialGlobalIlluminationFlags.BakedEmissive : MaterialGlobalIlluminationFlags.EmissiveIsBlack; return m;
        }

        // ---------- cleaning ----------
        static void Kill(string n) { foreach (var t in Resources.FindObjectsOfTypeAll<Transform>().Where(t => t && t.gameObject.scene.IsValid() && t.name == n).ToArray()) if (t) Object.DestroyImmediate(t.gameObject); }
        static void Clean()
        {
            foreach (var g in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (g && PrefabUtility.IsOutermostPrefabInstanceRoot(g)) PrefabUtility.UnpackPrefabInstance(g, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            foreach (var g in Object.FindObjectsByType<GameObject>(FindObjectsInactive.Include, FindObjectsSortMode.None)) GameObjectUtility.RemoveMonoBehavioursWithMissingScript(g);
            // Seats of the classmates are remembered before the originals are replaced.
            foreach (var n in new[] { "RandomSceneFolder", "Player", "UICanvas", "FadeCanvas", "Experiment", "EventSystem", "OVRCameraRig", "VRCounterweight", "SceneControllerManager", "MoviePlayerProjector", "CollisionFolder", "Distractors", "MirrorTrigger", "MirrorReflection" }) Kill(n);
            foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(l.gameObject);
            foreach (var l in Object.FindObjectsByType<ReflectionProbe>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(l.gameObject);
            foreach (var a in Object.FindObjectsByType<Animator>(FindObjectsInactive.Include, FindObjectsSortMode.None)) Object.DestroyImmediate(a);
        }

        // ---------- room geometry ----------
        class Look { public Material mat; public float metres; /* >0: texture repeats every so many metres, whatever the model's own mapping */ }
        static Dictionary<string, Look> looks;
        static Look L(Material m, float metres = 0) => new Look { mat = m, metres = metres };

        static void MakeLooks()
        {
            string T = Old + "Textures/"; var plaster = Tex(SurfaceTextures.Dir + "/Plaster_N.png");
            looks = new Dictionary<string, Look>
            {
                ["Tiles"] = L(Std("Floor", new Color(0.78f, 0.80f, 0.82f), 0.62f, Tex(T + "Tiles.png"), Tex(T + "Tiles N.png"), 0.55f), 1.13f),
                ["Wall material 1"] = L(Std("Wall white", new Color(0.86f, 0.85f, 0.82f), 0.22f, null, plaster, 0.5f), 1.2f),
                ["wall material 2"] = L(Std("Wall blue", new Color(0.60f, 0.70f, 0.73f), 0.34f, null, plaster, 0.5f), 1.2f),
                ["ceiling 1"] = L(Std("Ceiling", new Color(0.92f, 0.92f, 0.91f), 0.08f, Tex(SurfaceTextures.Dir + "/CeilingTile.png"), Tex(SurfaceTextures.Dir + "/CeilingTile_N.png")), 0.6f),
                ["ceiling metallic"] = L(Std("Ceiling frame", new Color(0.82f, 0.82f, 0.82f), 0.45f)),
                ["light 1"] = L(Glow("Light panel", new Color(1f, 0.99f, 0.97f), 3.2f, true)),
                ["molding"] = L(Std("Skirting", new Color(0.23f, 0.25f, 0.27f), 0.4f)),
                ["door wood"] = L(Std("Door", new Color(0.62f, 0.45f, 0.30f), 0.42f, Tex(T + "wood 1.png"), Tex(T + "wood 1 N.png"), 0.4f), 1.6f),
                ["door metallic"] = L(Std("Door metal", new Color(0.55f, 0.56f, 0.58f), 0.6f, null, null, 1, 0.8f)),
                ["wood 1"] = L(Std("Desk wood", new Color(0.86f, 0.85f, 0.84f), 0.46f, Tex(T + "wood 1.png"), Tex(T + "wood 1 N.png"), 0.5f)),
                ["wood 2"] = L(Std("Dark wood", new Color(0.9f, 0.86f, 0.82f), 0.42f, Tex(T + "wood 2.png"), Tex(T + "wood 2 N.png"), 0.6f)),
                ["radiator material"] = L(Std("Radiator", new Color(0.86f, 0.86f, 0.84f), 0.55f)),
                ["wall painted"] = L(Std("Outside wall", new Color(0.80f, 0.74f, 0.66f), 0.1f, Tex(T + "wall painted.png"), Tex(T + "wall painted N.png")), 2.5f),
                ["metallic 3"] = L(Std("Dark metal", new Color(0.12f, 0.12f, 0.13f), 0.5f, null, null, 1, 0.6f)),
                ["metallic"] = L(Std("Steel", new Color(0.72f, 0.73f, 0.74f), 0.66f, null, null, 1, 0.85f)),
                ["metallic chair"] = L(Std("Chrome", new Color(0.78f, 0.79f, 0.80f), 0.74f, null, null, 1, 0.9f)),
                ["black plastic"] = L(Std("Black plastic", new Color(0.04f, 0.04f, 0.045f), 0.45f)),
                ["Switch material"] = L(Std("Switch", new Color(0.9f, 0.9f, 0.88f), 0.5f)),
                ["Metal"] = L(Std("Steel", new Color(0.72f, 0.73f, 0.74f), 0.66f, null, null, 1, 0.85f)),
                ["Projector_Screen"] = L(Std("Projection screen", new Color(0.93f, 0.93f, 0.93f), 0.1f)),
            };
            var glass = Mat("Glass", "Legacy Shaders/Transparent/VertexLit"); glass.shader = Shader.Find("Standard"); glass.color = new Color(0.80f, 0.90f, 0.95f, 0.10f); glass.SetFloat("_Glossiness", 0.95f); glass.SetFloat("_Mode", 3); glass.SetOverrideTag("RenderType", "Transparent");
            glass.SetInt("_SrcBlend", (int)BlendMode.One); glass.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha); glass.SetInt("_ZWrite", 0); glass.EnableKeyword("_ALPHAPREMULTIPLY_ON"); glass.renderQueue = 3000; EditorUtility.SetDirty(glass); looks["glass"] = L(glass);
        }

        static Look LookFor(Material m)
        {
            if (!m) return looks["Switch material"]; if (looks.TryGetValue(m.name, out var l)) return l;
            // Everything else keeps its texture, in a cleaned-up Standard material.
            Texture Get(string p) => m.HasProperty(p) ? m.GetTexture(p) : null; Color c = m.HasProperty("_Color") ? m.color : Color.white; c.a = 1;
            return looks[m.name] = L(Std("Prop " + m.name.Replace("/", "_"), c, Mathf.Min(0.5f, m.HasProperty("_Glossiness") ? m.GetFloat("_Glossiness") : 0.4f), Get("_MainTex"), Get("_BumpMap"), 0.8f, m.HasProperty("_Metallic") ? m.GetFloat("_Metallic") : 0));
        }

        class Bucket { public Material mat; public float metres; public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<int> t = new List<int>(); }

        static readonly HashSet<string> Keep = new HashSet<string> { "Screen", "LaptopScreen", "Shaft", "Side1", "Side2" };

        static Transform MergeRoom()
        {
            MakeLooks(); var world = new GameObject("Classroom").transform; var buckets = new Dictionary<string, Bucket>(); var used = new List<GameObject>();
            foreach (var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (Keep.Contains(r.name) || !r.enabled) continue; var mf = r.GetComponent<MeshFilter>(); if (!mf || !mf.sharedMesh) continue;
                var mesh = mf.sharedMesh; var l2w = r.transform.localToWorldMatrix; bool flip = l2w.determinant < 0; var nm = l2w.inverse.transpose; var vs = mesh.vertices; var ns = mesh.normals; var us = mesh.uv;
                for (int s = 0; s < mesh.subMeshCount; s++)
                {
                    var src = r.sharedMaterials[Mathf.Min(s, r.sharedMaterials.Length - 1)]; var look = LookFor(src); var c = r.bounds.center; string zone = c.x > 17 ? "Outside" : c.x < 6.2f && r.name != "Structure" ? "Hall" : "Room";
                    bool hallCeiling = r.name == "Structure"; if (hallCeiling) { look = looks["ceiling 1"]; zone = "Hall"; }
                    string key = zone + " " + look.mat.name; if (!buckets.TryGetValue(key, out var b)) buckets[key] = b = new Bucket { mat = look.mat, metres = look.metres };
                    var map = new Dictionary<int, int>(); var tri = mesh.GetTriangles(s); Vector2 tile = src && look.metres == 0 && src.HasProperty("_MainTex") ? src.mainTextureScale : Vector2.one;
                    for (int i = 0; i < tri.Length; i += 3)
                    {
                        Vector3 a = l2w.MultiplyPoint3x4(vs[tri[i]]), d = l2w.MultiplyPoint3x4(vs[tri[i + 1]]), e = l2w.MultiplyPoint3x4(vs[tri[i + 2]]); Vector3 fn = Vector3.Cross(d - a, e - a); if (flip) fn = -fn; if (fn.sqrMagnitude < 1e-14f) continue; fn.Normalize();
                        if (hallCeiling && (fn.y > -0.5f)) continue; // only the underside is ever seen
                        int axis = Mathf.Abs(fn.x) > Mathf.Abs(fn.y) ? (Mathf.Abs(fn.x) > Mathf.Abs(fn.z) ? 0 : 2) : (Mathf.Abs(fn.y) > Mathf.Abs(fn.z) ? 1 : 2);
                        for (int k = 0; k < 3; k++)
                        {
                            int j = tri[i + (flip ? 2 - k : k)], id = look.metres > 0 ? j * 3 + axis : j;
                            if (!map.TryGetValue(id, out int o))
                            {
                                map[id] = o = b.v.Count; Vector3 p = l2w.MultiplyPoint3x4(vs[j]); b.v.Add(p); b.n.Add(ns.Length > 0 ? nm.MultiplyVector(ns[j]).normalized : fn);
                                b.uv.Add(look.metres > 0 ? (axis == 0 ? new Vector2(p.z, p.y) : axis == 1 ? new Vector2(p.x, p.z) : new Vector2(p.x, p.y)) / look.metres : us.Length > 0 ? Vector2.Scale(us[j], tile) : Vector2.zero);
                            }
                            b.t.Add(o);
                        }
                    }
                }
                used.Add(r.gameObject);
            }
            foreach (var kv in buckets.OrderBy(k => k.Key))
            {
                var b = kv.Value; if (b.t.Count == 0) continue; var m = new Mesh { name = kv.Key, indexFormat = b.v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(b.v); m.SetNormals(b.n); m.SetUVs(0, b.uv); m.SetTriangles(b.t, 0); if (b.mat.IsKeywordEnabled("_NORMALMAP")) m.RecalculateTangents();
                bool glass = b.mat.name == "Glass"; if (!glass) { UnwrapParam.SetDefaults(out var up); up.packMargin = 0.004f; Unwrapping.GenerateSecondaryUVSet(m, up); } MeshUtility.Optimize(m); AssetDatabase.CreateAsset(m, $"{Gen}/{kv.Key}.asset");
                Show(kv.Key, world, m, b.mat, !glass);
            }
            // Colliders stay on the original objects, which are otherwise invisible.
            foreach (var g in used) { Object.DestroyImmediate(g.GetComponent<MeshRenderer>()); Object.DestroyImmediate(g.GetComponent<MeshFilter>()); }
            Debug.Log($"[BUILD] merged {used.Count} objects into {world.childCount}"); return world;
        }

        static MeshRenderer Show(string n, Transform p, Mesh m, Material mat, bool lightmapped)
        {
            var g = new GameObject(n); g.transform.SetParent(p, false); g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = lightmapped ? ShadowCastingMode.On : ShadowCastingMode.Off;
            GameObjectUtility.SetStaticEditorFlags(g, lightmapped ? StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.OccludeeStatic | StaticEditorFlags.OccluderStatic : StaticEditorFlags.OccludeeStatic | StaticEditorFlags.ReflectionProbeStatic);
            if (lightmapped) { r.receiveGI = ReceiveGI.Lightmaps; r.scaleInLightmap = n.StartsWith("Outside") ? 0.15f : n.Contains("Chrome") || n.Contains("chair material") ? 0.45f : n.Contains("Desk wood") || n.Contains("Floor") || n.Contains("chair wood") ? 1.3f : 1; var so = new SerializedObject(r); so.FindProperty("m_StitchLightmapSeams").boolValue = true; so.ApplyModifiedPropertiesWithoutUndo(); }
            return r;
        }

        static GameObject Prim(PrimitiveType t, string n, Transform p, Vector3 pos, Vector3 scale, Material m, bool lit = false)
        {
            var g = GameObject.CreatePrimitive(t); g.name = n; Object.DestroyImmediate(g.GetComponent<Collider>()); g.transform.SetParent(p, false); g.transform.localPosition = pos; g.transform.localScale = scale; var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off;
            if (lit) { GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.ContributeGI | StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic); r.receiveGI = ReceiveGI.Lightmaps; } return g;
        }

        static void Extras(Transform world)
        {
            // Hallway light fixtures, set just under the ceiling.
            var frame = Std("Ceiling frame", new Color(0.82f, 0.82f, 0.82f), 0.45f); var panel = Glow("Hall light panel", new Color(1f, 0.99f, 0.97f), 4.2f, true);
            foreach (float x in new[] { -7f, -3.6f, -0.2f, 3.2f }) { Prim(PrimitiveType.Cube, "Hall fixture", world, new Vector3(x, 3.785f, 7.95f), new Vector3(1.26f, 0.03f, 0.66f), frame, true); Prim(PrimitiveType.Cube, "Hall light", world, new Vector3(x, 3.765f, 7.95f), new Vector3(1.18f, 0.02f, 0.58f), panel, true); }
            var grass = Std("Grass", Color.white, 0.05f, Tex(SurfaceTextures.Dir + "/Grass.png")); grass.mainTextureScale = new Vector2(24, 24);
            var lawn = Prim(PrimitiveType.Plane, "Lawn", world, new Vector3(56.5f, -0.05f, 12f), new Vector3(8, 1, 12), grass, true); lawn.GetComponent<MeshRenderer>().scaleInLightmap = 0.02f;
            var sky = Mat("Sky", "Skybox/Panoramic"); sky.SetTexture("_MainTex", Tex(SurfaceTextures.Dir + "/Sky.png")); sky.SetFloat("_Exposure", 1.0f); sky.SetFloat("_Rotation", 60); EditorUtility.SetDirty(sky); RenderSettings.skybox = sky;
        }

        // ---------- light ----------
        static void Lights(Transform world)
        {
            var sun = new GameObject("Sun (baked)").AddComponent<Light>(); sun.type = LightType.Directional; sun.lightmapBakeType = LightmapBakeType.Baked; sun.color = new Color(1, 0.955f, 0.88f); sun.intensity = 2.6f; sun.shadows = LightShadows.Soft; sun.shadowAngle = 1.2f; sun.transform.rotation = Quaternion.LookRotation(new Vector3(-0.62f, -0.70f, -0.34f)); sun.transform.SetParent(world);
            RenderSettings.ambientMode = AmbientMode.Skybox; RenderSettings.ambientIntensity = 1.1f; RenderSettings.sun = sun; RenderSettings.fog = false; RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox; RenderSettings.reflectionIntensity = 1;
            void Probe(string n, Bounds b, Vector3 at, int imp) { var p = new GameObject(n).AddComponent<ReflectionProbe>(); p.transform.SetParent(world); p.transform.position = at; p.center = b.center - at; p.size = b.size; p.boxProjection = true; p.resolution = 128; p.hdr = true; p.importance = imp; p.mode = ReflectionProbeMode.Baked; p.nearClipPlane = 0.05f; p.farClipPlane = 60; }
            Probe("Room reflections", Room, new Vector3(11.3f, 1.7f, 10.6f), 2); Probe("Hall reflections", Hall, new Vector3(-1.5f, 1.7f, 7.95f), 1);
            var lp = new GameObject("Light probes").AddComponent<LightProbeGroup>(); lp.transform.SetParent(world); var pts = new List<Vector3>();
            foreach (float y in new[] { 0.3f, 1.1f, 1.8f, 3.2f }) { for (float x = 7.2f; x < 16; x += 1.4f) for (float z = 6.2f; z < 16.8f; z += 1.5f) pts.Add(new Vector3(x, y, z)); for (float x = -8.4f; x < 5.6f; x += 2) for (float z = 6.8f; z < 9.8f; z += 1.2f) pts.Add(new Vector3(x, y, z)); } lp.probePositions = pts.ToArray();
            var ls = new LightingSettings { name = "Classroom lighting", bakedGI = true, realtimeGI = false, lightmapper = LightingSettings.Lightmapper.ProgressiveGPU, mixedBakeMode = MixedLightingMode.IndirectOnly, directionalityMode = LightmapsMode.CombinedDirectional, lightmapResolution = 26, lightmapPadding = 4, lightmapMaxSize = 2048, ao = true, aoMaxDistance = 0.5f, aoExponentIndirect = 1.1f, aoExponentDirect = 0.3f, directSampleCount = 64, indirectSampleCount = 768, environmentSampleCount = 512, maxBounces = 4, lightmapCompression = LightmapCompression.HighQuality, filteringMode = LightingSettings.FilterMode.Auto };
            AssetDatabase.CreateAsset(ls, Gen + "/Classroom lighting.lighting"); Lightmapping.lightingSettings = ls;
        }

        [MenuItem("Classroom/Bake light")]
        public static void Bake()
        {
            EditorSceneManager.OpenScene(Target); foreach (var x in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (x.name == "Bake proxies") { x.gameObject.SetActive(true); x.tag = "EditorOnly"; }
            LightmapEncoding();
            var t = System.Diagnostics.Stopwatch.StartNew(); bool ok = Lightmapping.Bake(); var px = GameObject.Find("Bake proxies"); if (px) px.SetActive(false); EditorSceneManager.SaveOpenScenes(); Debug.Log($"[BAKE] ok={ok} {t.Elapsed.TotalSeconds:F0}s maps={LightmapSettings.lightmaps.Length} {string.Join(" ", LightmapSettings.lightmaps.Select(l => l.lightmapColor ? l.lightmapColor.width + "x" + l.lightmapColor.height : "-"))}");
        }

        /// "Normal" quality keeps bright window light on phones and headsets; the mobile default clips it.
        static void LightmapEncoding()
        {
            var ps = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/ProjectSettings.asset")[0]); var list = ps.FindProperty("m_BuildTargetGroupLightmapEncodingQuality");
            foreach (var g in new[] { "Android", "WebGL" })
            {
                int at = -1; for (int i = 0; i < list.arraySize; i++) if (list.GetArrayElementAtIndex(i).FindPropertyRelative("m_BuildTarget").stringValue == g) at = i;
                if (at < 0) { at = list.arraySize; list.InsertArrayElementAtIndex(at); } var e = list.GetArrayElementAtIndex(at); e.FindPropertyRelative("m_BuildTarget").stringValue = g; e.FindPropertyRelative("m_EncodingQuality").intValue = 1;
            }
            ps.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void BuildAndBake() { Build(); Bake(); }
        /// Command line: rebuild, bake and take pictures in one start of Unity.
        public static void BuildBakeReport() { Build(); Bake(); ClassroomReport.Run(); }
    }
}
