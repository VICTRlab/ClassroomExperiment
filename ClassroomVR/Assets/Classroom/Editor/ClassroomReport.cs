using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace ClassroomVR
{
    /// Renders fixed viewpoints of a scene to PNG and measures what each one costs to draw, so versions can be compared.
    /// -scene path -out folder -views "x,y,z>x,y,z;..."; a view may end in @Stretch:2.5 to pose the classmates, or @avatars to show the mirror avatars
    public static class ClassroomReport
    {
        public static string Arg(string n, string d) { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : d; }
        static Vector3 V(string s) { var p = s.Split(',').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray(); return new Vector3(p[0], p[1], p[2]); }

        public static void Run()
        {
            string scene = Arg("-scene", ""), dir = Arg("-out", "Captures"); Directory.CreateDirectory(dir); EditorSceneManager.OpenScene(scene); string tag = Path.GetFileNameWithoutExtension(scene) + Arg("-tag", "");
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsSortMode.None)) c.gameObject.SetActive(false);
            var cam = new GameObject("Report camera").AddComponent<Camera>(); cam.fieldOfView = 78; cam.nearClipPlane = 0.05f; cam.farClipPlane = 200; cam.allowHDR = false;
            var rt = new RenderTexture(1280, 800, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 }; cam.targetTexture = rt; int k = 0; var o = new StringBuilder();
            var copies = new System.Collections.Generic.List<GameObject>(); var all = Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None).Where(r => r.enabled && (r is MeshRenderer || r is SkinnedMeshRenderer)).ToArray();
            foreach (var v in Arg("-views", "").Split(';').Where(x => x.Contains((char)62)))
            {
                var vp = v.Split('@'); var ab = vp[0].Split('>'); foreach (var x in copies) Object.DestroyImmediate(x); copies.Clear(); foreach (var r in all) r.enabled = true;
                if (vp.Length > 1 && vp[1] == "avatars") foreach (var a in Object.FindObjectsByType<MirrorAvatar>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { a.gameObject.SetActive(true); a.transform.position = new Vector3(a.name.EndsWith("woman") ? -3.2f : -2.2f, 0.135f, 8); }
                else if (vp.Length > 1) { var cp = vp[1].Split(':'); foreach (var a in Object.FindObjectsByType<Animator>(FindObjectsSortMode.None)) foreach (var c in a.runtimeAnimatorController.animationClips.Where(c => c.name.EndsWith(cp[0]))) c.SampleAnimation(a.gameObject, float.Parse(cp[1], System.Globalization.CultureInfo.InvariantCulture));
                    // skinning runs once per editor frame, so pictures of poses use baked copies
                    foreach (var r in all.OfType<SkinnedMeshRenderer>()) { var m = new Mesh(); r.BakeMesh(m); var g = new GameObject("copy"); g.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation); g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterials = r.sharedMaterials; copies.Add(g); r.enabled = false; } } cam.transform.position = V(ab[0]); cam.transform.LookAt(V(ab[1])); cam.fieldOfView = ab.Length > 2 ? float.Parse(ab[2]) : 78; cam.Render(); cam.Render();
                RenderTexture.active = rt; var t = new Texture2D(1280, 800, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1280, 800), 0, 0); t.Apply(); File.WriteAllBytes($"{dir}/{tag}_{k}.png", t.EncodeToPNG());
                var planes = GeometryUtility.CalculateFrustumPlanes(cam); var seen = all.Where(r => GeometryUtility.TestPlanesAABB(planes, r.bounds)).ToArray();
                o.AppendLine($"[VIEW] {tag} {k} renderers={seen.Length} submeshes={seen.Sum(r => r.sharedMaterials.Length)} tris={seen.Sum(Tris)}"); k++;
            }
            var mats = all.SelectMany(r => r.sharedMaterials).Where(m => m).Distinct().ToArray(); var tex = mats.SelectMany(m => m.GetTexturePropertyNames().Select(n => m.GetTexture(n))).OfType<Texture2D>().Distinct().ToList();
            foreach (var l in LightmapSettings.lightmaps) { if (l.lightmapColor) tex.Add(l.lightmapColor); if (l.lightmapDir) tex.Add(l.lightmapDir); }
            o.AppendLine($"[TOTAL] {tag} renderers={all.Length} submeshes={all.Sum(r => r.sharedMaterials.Length)} tris={all.Sum(Tris)} skinnedTris={all.Where(r => r is SkinnedMeshRenderer).Sum(Tris)} materials={mats.Length} textures={tex.Count} textureMB={tex.Sum(Mb):F1} realtimeLights={Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Count(l => l.lightmapBakeType != LightmapBakeType.Baked)} lightmaps={LightmapSettings.lightmaps.Length} color={PlayerSettings.colorSpace}");
            foreach (var t in tex.OrderByDescending(Mb).Take(12)) o.AppendLine($"[TEX] {t.name} {t.width}x{t.height} {t.format} {Mb(t):F2}MB");
            foreach (var r in all.OrderByDescending(Tris).Take(12)) o.AppendLine($"[MESH] {r.name} root={r.transform.root.name} tris={Tris(r)} mats={string.Join("|", r.sharedMaterials.Select(m => m ? m.name + ":" + m.shader.name : "null"))}");
            if (Arg("-layout", "0") == "1")
            {
                foreach (var r in all) o.AppendLine($"[OBJ] {Full(r.transform)} c={r.bounds.center:F2} s={r.bounds.size:F2} static={r.gameObject.isStatic} mat={string.Join("|", r.sharedMaterials.Select(m => m ? m.name : "null"))}");
                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsSortMode.None)) o.AppendLine($"[LIGHT] {l.name} {l.type} {l.lightmapBakeType} I={l.intensity} range={l.range} col={l.color} pos={l.transform.position:F2} fwd={l.transform.forward:F2} shadows={l.shadows}");
                foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(t => t.GetComponent<Animator>() || t.GetComponent<ReflectionProbe>() || t.GetComponent<Collider>() || new[] { "Player", "Head", "ParticipantStart", "MirrorTrigger", "Screen", "LaptopScreen", "DoorHinge" }.Contains(t.name)))
                    o.AppendLine($"[KEY] {Full(t)} active={t.gameObject.activeInHierarchy} pos={t.position:F2} rot={t.eulerAngles:F0} scale={t.lossyScale:F2} {string.Join(",", t.GetComponents<Component>().Where(c => c && !(c is Transform)).Select(c => c.GetType().Name))}");
            }
            File.WriteAllText($"{dir}/{tag}.txt", o.ToString()); Debug.Log(o);
        }

        static string Full(Transform t) => t.parent ? Full(t.parent) + "/" + t.name : t.name;
        static long Tris(Renderer r)
        {
            Mesh m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>() ? r.GetComponent<MeshFilter>().sharedMesh : null; if (!m) return 0; long n = 0;
            for (int i = 0; i < m.subMeshCount; i++) n += m.GetIndexCount(i) / 3; return n;
        }
        static double Mb(Texture2D t) => t.width * (double)t.height * GraphicsFormatUtility.GetBlockSize(t.graphicsFormat) / (GraphicsFormatUtility.GetBlockWidth(t.graphicsFormat) * GraphicsFormatUtility.GetBlockHeight(t.graphicsFormat)) * (t.mipmapCount > 1 ? 4 / 3.0 : 1) / 1048576;
    }
}
