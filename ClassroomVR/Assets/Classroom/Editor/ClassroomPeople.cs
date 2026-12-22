using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Video;

namespace ClassroomVR
{
    /// Classmates and mirror avatars. Each original character (about 50,000 triangles in 10-16 materials) becomes one
    /// skinned mesh with two materials: hidden parts removed, the body and clothes simplified, all textures in one atlas.
    public static partial class ClassroomBuilder
    {
        const string Chars = "Assets/Original/Character/", Girl = Chars + "Distractors/caucasianfemale.fbx";
        const int BodyTriangles = 15000;
        static readonly string[] Drop = { "Teeth", "Tongue", "Cornea", "Toenail", "Bra", "Boxers", "Underwear" };
        static Classmate[] mates; static readonly List<GameObject> avatars = new List<GameObject>();

        class Part { public SkinnedMeshRenderer r; public int sub; public string name; public Material m; public bool hair, skin; public int size, x, y; public float smooth; }

        static void People()
        {
            var clips = AssetDatabase.LoadAllAssetsAtPath(Girl).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__")).ToDictionary(c => c.name);
            var cough = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Original/Audio/womancoughclipped.wav"); var ring = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Original/Audio/iOS 7 Default Ringtone.mp3");
            var root = new GameObject("Classmates").transform; mates = new Classmate[4];
            string[] files = { "student1.fbx", "caucasianfemale.fbx", "student3/student3_new.fbx", "student4/student4.fbx" };
            Vector3[] at = { new Vector3(9.81f, 0.19f, 11.04f), new Vector3(13.67f, 0.20f, 11.08f), new Vector3(13.59f, 0.14f, 14.77f), new Vector3(9.73f, 0.14f, 14.80f) };
            var proxies = new GameObject("Bake proxies").transform;
            for (int i = 0; i < 4; i++)
            {
                string n = "student" + (i + 1); var g = Person(Chars + "Distractors/" + files[i], n, false); g.transform.SetParent(root, false); g.transform.SetPositionAndRotation(at[i], Quaternion.Euler(0, 180, 0));
                var an = g.AddComponent<Animator>(); an.runtimeAnimatorController = Controller(n, g, clips); an.cullingMode = AnimatorCullingMode.CullUpdateTransforms; an.applyRootMotion = false;
                var a = g.AddComponent<AudioSource>(); a.playOnAwake = false; a.spatialBlend = 1; a.minDistance = 1; a.maxDistance = 60; a.dopplerLevel = 0;
                var c = g.AddComponent<Classmate>(); c.animator = an; c.source = a; c.coughSound = cough; c.phoneSound = ring; c.coughSeconds = clips["Cough"].length; c.stretchSeconds = clips["Stretch"].length; mates[i] = c;
                // A static copy exists only while light is baked, so classmates leave soft shadows on chairs and floor for free.
                var smr = g.GetComponentInChildren<SkinnedMeshRenderer>(); var shot = new Mesh { name = n + " proxy" }; smr.BakeMesh(shot); var bw = smr.sharedMesh.boneWeights; bool Arm(int v) { string b = smr.bones[bw[v].boneIndex0].name; return b.Contains("Forearm") || b.Contains("Hand") || b.Contains("Finger") || b.Contains("Thumb") || b.Contains("Index") || b.Contains("Mid") || b.Contains("Ring") || b.Contains("Pinky") || b.Contains("Elbow"); }
                for (int s = 0; s < shot.subMeshCount; s++) { var tr = shot.GetTriangles(s); var keep = new List<int>(); for (int k = 0; k < tr.Length; k += 3) if (!Arm(tr[k])) { keep.Add(tr[k]); keep.Add(tr[k + 1]); keep.Add(tr[k + 2]); } shot.SetTriangles(keep, s); } // arms move, so they leave no baked shadow
                AssetDatabase.CreateAsset(shot, $"{Gen}/{n} proxy.asset");
                var p = new GameObject(n + " proxy"); p.transform.SetParent(proxies, false); p.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation); p.AddComponent<MeshFilter>().sharedMesh = shot; var pr = p.AddComponent<MeshRenderer>(); pr.sharedMaterials = Enumerable.Repeat(Std("Proxy", new Color(0.35f, 0.3f, 0.28f), 0), shot.subMeshCount).ToArray();
                pr.receiveGI = ReceiveGI.LightProbes; GameObjectUtility.SetStaticEditorFlags(p, StaticEditorFlags.ContributeGI);
            }
            var lp = Object.FindAnyObjectByType<LightProbeGroup>(); lp.probePositions = lp.probePositions.Where(p => !at.Any(s => p.y < 1.7f && new Vector2(p.x - s.x, p.z - s.z + 0.15f).magnitude < 0.45f)).ToArray();

            avatars.Clear(); avatars.Add(null);
            avatars.Add(Avatar(Chars + "Sam_Avatar.fbx", "Avatar man")); avatars.Add(Avatar(Girl, "Avatar woman"));
        }

        static GameObject Avatar(string file, string n)
        {
            var g = Person(file, n, true); foreach (var t in g.GetComponentsInChildren<Transform>()) t.gameObject.layer = MirrorLayer; Transform B(string b) => g.GetComponentsInChildren<Transform>().First(t => t.name == "CC_Base_" + b);
            var a = g.AddComponent<MirrorAvatar>(); a.headBone = B("Head"); int i = 0;
            foreach (var s in new[] { "L_", "R_" })
            {
                Transform u = B(s + "Upperarm"), f = B(s + "Forearm"), h = B(s + "Hand"); float side = Mathf.Sign(u.position.x);
                u.rotation = Quaternion.FromToRotation(f.position - u.position, new Vector3(0.20f * side, -1, -0.02f)) * u.rotation; f.rotation = Quaternion.FromToRotation(h.position - f.position, new Vector3(0.06f * side, -1, 0.22f)) * f.rotation;
                a.upperArms[i] = u; a.forearms[i] = f; a.hands[i++] = h;
            }
            var e = g.GetComponentsInChildren<Transform>().Where(t => t.name.EndsWith("L_Eye") || t.name.EndsWith("R_Eye")).Select(t => t.position).ToArray(); a.eyes = e.Length == 2 ? (e[0] + e[1]) / 2 + Vector3.forward * 0.02f : a.headBone.position + new Vector3(0, 0.07f, 0.09f);
            Debug.Log($"[BUILD] {n} eyes at {a.eyes}"); return g;
        }

        // ---------- one character ----------
        static GameObject Person(string file, string n, bool standing)
        {
            var g = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(file)); g.name = n; g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var a in g.GetComponentsInChildren<Animator>()) Object.DestroyImmediate(a);
            var parts = new List<Part>(); int before = 0, mats = 0;
            foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>())
                for (int s = 0; s < r.sharedMesh.subMeshCount; s++)
                {
                    var m = r.sharedMaterials[s]; before += (int)r.sharedMesh.GetIndexCount(s) / 3; mats++; if (Drop.Any(d => m.name.Contains(d) || r.name.Contains(d))) continue;
                    var p = new Part { r = r, sub = s, name = m.name, m = m }; string k = (m.name + " " + r.name).ToLowerInvariant();
                    p.hair = r.name.ToLowerInvariant().Contains("hair") || k.Contains("eyelash"); p.skin = k.Contains("skin_body") || k.Contains("skin_arm") || k.Contains("skin_leg");
                    p.smooth = k.Contains("skin") ? 0.36f : k.Contains("eye") ? 0.88f : k.Contains("nail") ? 0.6f : k.Contains("heel") ? 0.55f : k.Contains("boot") || k.Contains("sneaker") || k.Contains("flip") ? 0.35f : 0.12f;
                    p.size = k.Contains("eyelash") || k.Contains("nail") ? 128 : k.Contains("eye") || k.Contains("scalp") || k.Contains("skullcap") || k.Contains("heel") || k.Contains("boot") || k.Contains("flip") || k.Contains("sneaker") ? 256 : p.hair ? 1024 : k.Contains("skin_head") || k.Contains("dress") || k.Contains("hoodie") || k.Contains("shirt") ? 1024 : 512;
                    if (k.Contains("lower") && p.hair) p.size = 512; parts.Add(p);
                }
            foreach (var p in parts.Where(p => p.hair && p.size == 1024).Skip(1)) p.size = 512;

            var clothes = parts.Where(p => !p.hair && !p.name.Contains("Skin") && !p.name.Contains("Eye") && !p.name.Contains("ail")).ToList(); var cols = new List<GameObject>(); foreach (var c in clothes) cols.Add(Cloth(c));
            Physics.SyncTransforms(); bool backs = Physics.queriesHitBackfaces; Physics.queriesHitBackfaces = true;
            var bones = new List<Transform>(); var binds = new List<Matrix4x4>();
            var body = Merge(g, parts.Where(p => !p.hair).ToList(), bones, binds, true); Physics.queriesHitBackfaces = backs; foreach (var c in cols) Object.DestroyImmediate(c);
            var hair = Merge(g, parts.Where(p => p.hair).ToList(), bones, binds, false);
            Texture2D albedo = Atlas(n + " body", parts.Where(p => !p.hair).ToList(), false, body, file), normal = Atlas(n + " body", parts.Where(p => !p.hair).ToList(), true, null, file), hairTex = Atlas(n + " hair", parts.Where(p => p.hair).ToList(), false, hair, file);
            int full = body.t.Count / 3; Simplify(body, BodyTriangles);

            var mesh = new Mesh { name = n, indexFormat = IndexFormat.UInt16 }; int nb = body.v.Count; if (nb + hair.v.Count > 65000) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertices(body.v.Concat(hair.v).ToList()); mesh.SetNormals(body.n.Concat(hair.n).ToList()); mesh.SetUVs(0, body.uv.Concat(hair.uv).ToList()); mesh.boneWeights = body.w.Concat(hair.w).ToArray(); mesh.bindposes = binds.ToArray();
            mesh.subMeshCount = 2; mesh.SetTriangles(body.t, 0); mesh.SetTriangles(hair.t.Select(i => i + nb).ToList(), 1); mesh.RecalculateTangents(); mesh.RecalculateBounds(); MeshUtility.Optimize(mesh); AssetDatabase.CreateAsset(mesh, $"{Gen}/{n}.asset");

            foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>()) Object.DestroyImmediate(r.gameObject);
            if (standing && !file.Contains("Sam_")) StandUp(g.transform, bones, binds); // Sam is imported standing
            var used = new HashSet<Transform>(); foreach (var b in bones) for (var t = b; t; t = t.parent) used.Add(t); foreach (var t in g.GetComponentsInChildren<Transform>()) if (t && !used.Contains(t) && !t.name.EndsWith("_Eye")) Object.DestroyImmediate(t.gameObject);
            var bm = Std("Person " + n, Color.white, 1, albedo, normal, 0.8f); bm.SetFloat("_GlossMapScale", 1); bm.SetFloat("_SmoothnessTextureChannel", 1); bm.EnableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
            var hm = Mat("Hair " + n, "Classroom/Hair"); hm.mainTexture = hairTex; hm.color = Color.white; EditorUtility.SetDirty(hm);
            var o = new GameObject("Body"); o.transform.SetParent(g.transform, false); var sr = o.AddComponent<SkinnedMeshRenderer>(); sr.sharedMesh = mesh; sr.bones = bones.ToArray(); sr.rootBone = bones.First(b => b.name.EndsWith("Hip") || b.name.EndsWith("Pelvis") || b.name.EndsWith("Waist")); sr.sharedMaterials = new[] { bm, hm };
            sr.quality = SkinQuality.Bone4; sr.shadowCastingMode = ShadowCastingMode.Off; sr.receiveShadows = false; sr.lightProbeUsage = LightProbeUsage.BlendProbes; sr.skinnedMotionVectors = false; sr.updateWhenOffscreen = false; sr.localBounds = new Bounds(Vector3.zero, Vector3.one * (standing ? 2.6f : 2.2f));
            Debug.Log($"[BUILD] {n}: {before} triangles in {mats} materials -> {mesh.triangles.Length / 3} in 2 (body {full} -> {body.t.Count / 3}, hair {hair.t.Count / 3}), {bones.Count} bones, atlas {albedo.width}x{albedo.height}, hair {hairTex.width}x{hairTex.height}");
            return g;
        }

        static GameObject Cloth(Part p)
        {
            var src = p.r.sharedMesh; var m = new Mesh { indexFormat = IndexFormat.UInt32, vertices = src.vertices }; m.triangles = src.GetTriangles(p.sub); var g = new GameObject("cloth " + p.name); g.transform.SetPositionAndRotation(p.r.transform.position + new Vector3(0, 100, 0), p.r.transform.rotation); g.transform.localScale = p.r.transform.lossyScale; g.AddComponent<MeshCollider>().sharedMesh = m; return g;
        }

        class Soup { public List<Vector3> v = new List<Vector3>(), n = new List<Vector3>(); public List<Vector2> uv = new List<Vector2>(); public List<BoneWeight> w = new List<BoneWeight>(); public List<int> t = new List<int>(), part = new List<int>(); }

        static Soup Merge(GameObject g, List<Part> parts, List<Transform> bones, List<Matrix4x4> binds, bool hide)
        {
            var o = new Soup(); int pi = 0, hidden = 0;
            foreach (var p in parts)
            {
                var m = p.r.sharedMesh; var toRoot = g.transform.worldToLocalMatrix * p.r.transform.localToWorldMatrix; var inv = toRoot.inverse; var bp = m.bindposes; var rb = p.r.bones; var remap = new int[rb.Length]; for (int i = 0; i < remap.Length; i++) remap[i] = -1;
                int Bone(int b)
                {
                    if (remap[b] >= 0) return remap[b]; var bind = bp[b] * inv;
                    for (int i = 0; i < bones.Count; i++) if (bones[i] == rb[b] && Same(binds[i], bind)) return remap[b] = i;
                    bones.Add(rb[b]); binds.Add(bind); return remap[b] = bones.Count - 1;
                }
                var v = m.vertices; var n = m.normals; var uv = m.uv; var w = m.boneWeights; var tri = m.GetTriangles(p.sub); var map = new Dictionary<int, int>(); var under = new Dictionary<int, bool>();
                bool Under(int i)
                {
                    if (under.TryGetValue(i, out bool u)) return u; Vector3 a = toRoot.MultiplyPoint3x4(v[i]) + new Vector3(0, 100, 0), d = toRoot.MultiplyVector(n[i]).normalized;
                    return under[i] = Physics.Raycast(a - d * 0.015f, d, 0.05f);
                }
                for (int t = 0; t < tri.Length; t += 3)
                {
                    if (hide && p.skin && Under(tri[t]) && Under(tri[t + 1]) && Under(tri[t + 2])) { hidden++; continue; } // skin under clothes
                    for (int k = 0; k < 3; k++)
                    {
                        int i = tri[t + k]; if (!map.TryGetValue(i, out int id))
                        {
                            map[i] = id = o.v.Count; o.v.Add(toRoot.MultiplyPoint3x4(v[i])); o.n.Add(toRoot.MultiplyVector(n[i]).normalized); o.uv.Add(uv[i]); o.part.Add(pi); var b = w[i];
                            b.boneIndex0 = Bone(b.boneIndex0); b.boneIndex1 = b.weight1 > 0 ? Bone(b.boneIndex1) : 0; b.boneIndex2 = b.weight2 > 0 ? Bone(b.boneIndex2) : 0; b.boneIndex3 = b.weight3 > 0 ? Bone(b.boneIndex3) : 0; o.w.Add(b);
                        }
                        o.t.Add(id);
                    }
                }
                pi++;
            }
            if (hide) Debug.Log($"[BUILD] {g.name}: {hidden} hidden skin triangles removed"); return o;
        }
        static bool Same(Matrix4x4 a, Matrix4x4 b) { for (int i = 0; i < 16; i++) if (Mathf.Abs(a[i] - b[i]) > 1e-4f) return false; return true; }

        static void Simplify(Soup s, int target)
        {
            if (s.t.Count / 3 <= target) return;
            var m = new Mesh { indexFormat = IndexFormat.UInt32 }; m.SetVertices(s.v); m.SetNormals(s.n); m.SetUVs(0, s.uv); m.SetTriangles(s.t, 0); MeshLodUtility.GenerateMeshLods(m, -1); List<int> best = null; string all = "";
            for (int l = 0; l < m.lodCount; l++) { var r = m.GetLod(0, l); all += " " + r.indexCount / 3; if (best == null || (r.indexCount / 3 >= target * 0.7f)) { best = m.GetIndices(0, l, true).ToList(); } }
            Debug.Log($"[BUILD]   levels{all}"); if (m.vertexCount != s.v.Count) { Debug.LogError("[BUILD] simplifier changed vertices"); return; }
            var map = new Dictionary<int, int>(); var o = new Soup(); foreach (int i in best) { if (!map.TryGetValue(i, out int id)) { map[i] = id = o.v.Count; o.v.Add(s.v[i]); o.n.Add(s.n[i]); o.uv.Add(s.uv[i]); o.w.Add(s.w[i]); } o.t.Add(id); }
            s.v = o.v; s.n = o.n; s.uv = o.uv; s.w = o.w; s.t = o.t;
        }

        /// Puts the skeleton back in the standing pose the character was modelled in.
        static void StandUp(Transform root, List<Transform> bones, List<Matrix4x4> binds)
        {
            var at = new Dictionary<Transform, Matrix4x4>(); for (int i = 0; i < bones.Count; i++) at[bones[i]] = root.localToWorldMatrix * binds[i].inverse;
            foreach (var t in root.GetComponentsInChildren<Transform>()) if (!at.ContainsKey(t)) foreach (Transform c in t) if (c.name == t.name + "Twist01" && at.TryGetValue(c, out var cm)) at[t] = cm; // arm bones that only their twist bones deform
            foreach (var t in root.GetComponentsInChildren<Transform>()) if (at.TryGetValue(t, out var m)) t.SetPositionAndRotation(m.GetColumn(3), m.rotation); // parents come first
        }

        // ---------- textures ----------
        static string Source_(Part p, string kind, string file)
        {
            if (file.Contains("Sam_")) { string b = Chars + "Sam_Avatar.fbm/" + p.name.Replace("_Diffuse", ""); string f = b + (kind == "Diffuse" ? "_Diffuse.jpg" : "_Opacity.jpg"); return kind == "Normal" || !File.Exists(f) ? null : f; }
            if (kind == "Normal") return p.m.HasProperty("_BumpMap") && p.m.GetTexture("_BumpMap") && AssetDatabase.GetAssetPath(p.m.GetTexture("_BumpMap")).Contains("_Normal") ? AssetDatabase.GetAssetPath(p.m.GetTexture("_BumpMap")) : null;
            string d = p.m.mainTexture ? AssetDatabase.GetAssetPath(p.m.mainTexture) : null; if (kind == "Diffuse" || d == null) return d; d = d.Replace("_Diffuse", "_Opacity"); return File.Exists(d) ? d : null;
        }

        /// Packs power-of-two squares, largest first, along a Z curve. That always fills without gaps.
        static Texture2D Atlas(string n, List<Part> parts, bool normal, Soup soup, string file)
        {
            const int cell = 128; int at = 0, w = 0, h = 0; foreach (var p in parts.OrderByDescending(p => p.size)) { int x = 0, y = 0; for (int b = 0; b < 12; b++) { x |= ((at >> (2 * b)) & 1) << b; y |= ((at >> (2 * b + 1)) & 1) << b; } p.x = x * cell; p.y = y * cell; at += p.size / cell * (p.size / cell); w = Mathf.Max(w, p.x + p.size); h = Mathf.Max(h, p.y + p.size); }
            w = Mathf.NextPowerOfTwo(w); h = Mathf.NextPowerOfTwo(h);
            if (soup != null) for (int i = 0; i < soup.uv.Count; i++) { var p = parts[soup.part[i]]; var u = soup.uv[i]; soup.uv[i] = new Vector2((p.x + Mathf.Clamp01(u.x) * p.size) / w, (p.y + Mathf.Clamp01(u.y) * p.size) / h); }
            int div = normal ? 2 : 1; string path = $"{Gen}/{n}{(normal ? "_N" : "")}.png"; var o = new Texture2D(w / div, h / div, TextureFormat.RGBA32, false, true); var fill = new Color32[o.width * o.height]; for (int i = 0; i < fill.Length; i++) fill[i] = normal ? new Color32(128, 128, 255, 255) : new Color32(90, 70, 60, 0); o.SetPixels32(fill);
            foreach (var p in parts)
            {
                int s = p.size / div; string src = Source_(p, normal ? "Normal" : "Diffuse", file); if (src == null && normal) continue; var px = src == null ? Enumerable.Repeat(new Color32(200, 200, 200, 255), s * s).ToArray() : Read(src, s); if (src == null) Debug.LogWarning($"[BUILD] {n}: no texture for {p.name}");
                if (!normal)
                {
                    string op = p.hair ? Source_(p, "Opacity", file) : null; var a = op != null ? Read(op, s) : null; Color c = p.m.color;
                    for (int i = 0; i < px.Length; i++) { px[i].r = (byte)(px[i].r * c.r); px[i].g = (byte)(px[i].g * c.g); px[i].b = (byte)(px[i].b * c.b); px[i].a = p.hair ? (a != null ? a[i].r : px[i].a) : (byte)(p.smooth * 255); }
                }
                else for (int i = 0; i < px.Length; i++) px[i].a = 255;
                o.SetPixels32(p.x / div, p.y / div, s, s, px);
            }
            File.WriteAllBytes(path, o.EncodeToPNG()); Object.DestroyImmediate(o); AssetDatabase.ImportAsset(path); var t = (TextureImporter)AssetImporter.GetAtPath(path); bool hair = n.EndsWith("hair");
            t.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; t.sRGBTexture = !normal; t.mipmapEnabled = true; t.mipMapsPreserveCoverage = hair; t.alphaTestReferenceValue = 0.4f; t.alphaIsTransparency = hair; t.anisoLevel = 2; t.filterMode = FilterMode.Trilinear; t.maxTextureSize = 2048; t.wrapMode = TextureWrapMode.Clamp;
            var ps = t.GetPlatformTextureSettings("Android"); ps.overridden = true; ps.maxTextureSize = 2048; ps.format = normal ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6; t.SetPlatformTextureSettings(ps); t.SaveAndReimport(); return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        static Color32[] Read(string file, int size)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, true, true) { filterMode = FilterMode.Trilinear }; t.LoadImage(File.ReadAllBytes(file)); var rt = RenderTexture.GetTemporary(size, size, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear); Graphics.Blit(t, rt); var was = RenderTexture.active; RenderTexture.active = rt;
            var o = new Texture2D(size, size, TextureFormat.RGBA32, false, true); o.ReadPixels(new Rect(0, 0, size, size), 0, 0); RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt); var px = o.GetPixels32(); Object.DestroyImmediate(o); Object.DestroyImmediate(t); return px;
        }

        // ---------- movement ----------
        /// The cough and stretch exist for one character. The others get the same movement added to their own sitting pose.
        static AnimatorController Controller(string n, GameObject g, Dictionary<string, AnimationClip> clips)
        {
            string path = $"{Gen}/{n}.controller"; AssetDatabase.DeleteAsset(path); var ac = AnimatorController.CreateAnimatorControllerAtPath(path); var sm = ac.layers[0].stateMachine; var idle = sm.AddState("Idle"); sm.defaultState = idle; bool own = n == "student2"; int matched = 0, total = 0;
            foreach (var name in new[] { "Stretch", "Cough" })
            {
                var src = clips[name]; var c = new AnimationClip { name = $"{n} {name}", frameRate = 30 };
                foreach (var grp in AnimationUtility.GetCurveBindings(src).Where(b => b.propertyName.StartsWith("m_LocalRotation")).GroupBy(b => b.path))
                {
                    var q = new AnimationCurve[4]; foreach (var b in grp) q["xyzw".IndexOf(b.propertyName.Last())] = AnimationUtility.GetEditorCurve(src, b); if (q.Any(x => x == null)) continue;
                    Quaternion At(float t) => new Quaternion(q[0].Evaluate(t), q[1].Evaluate(t), q[2].Evaluate(t), q[3].Evaluate(t)).normalized; var first = At(0); int frames = Mathf.CeilToInt(src.length * 30); float most = 0; for (int f = 0; f <= frames; f++) most = Mathf.Max(most, Quaternion.Angle(first, At(f / 30f))); if (most < 0.3f) continue;
                    total++; string to = own ? grp.Key : string.Join("/", grp.Key.Split('/').Select(s => s.Replace("CC_Base_", ""))); var bone = g.transform.Find(to); if (!bone) continue; matched++;
                    var rest = bone.localRotation; var k = new Keyframe[4][]; for (int j = 0; j < 4; j++) k[j] = new Keyframe[frames + 1]; var last = rest;
                    for (int f = 0; f <= frames; f++) { float t = Mathf.Min(f / 30f, src.length), ease = Mathf.SmoothStep(0, 1, Mathf.Min(1, (src.length - t) / 0.4f)); var r = rest * Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(first) * At(t), ease); if (Quaternion.Dot(last, r) < 0) r = new Quaternion(-r.x, -r.y, -r.z, -r.w); last = r; for (int j = 0; j < 4; j++) k[j][f] = new Keyframe(t, r[j]); }
                    for (int j = 0; j < 4; j++) { var cv = new AnimationCurve(k[j]); for (int f = 0; f <= frames; f++) cv.SmoothTangents(f, 0); AnimationUtility.SetEditorCurve(c, EditorCurveBinding.FloatCurve(to, typeof(Transform), "m_LocalRotation." + "xyzw"[j]), cv); }
                }
                AssetDatabase.CreateAsset(c, $"{Gen}/{n} {name}.anim"); var st = sm.AddState(name); st.motion = c; var tr = st.AddTransition(idle); tr.hasExitTime = true; tr.exitTime = 1; tr.duration = 0; tr.hasFixedDuration = true;
            }
            Debug.Log($"[BUILD] {n}: {matched}/{total} moving bones matched"); return ac;
        }
    }
}
