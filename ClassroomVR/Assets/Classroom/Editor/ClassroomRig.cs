using System.Collections.Generic;
using System.Linq;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.XR;
using UnityEngine.Rendering;
using UnityEngine.UI;
using UnityEngine.Video;
using UXF;

namespace ClassroomVR
{
    /// Participant rig, screens, mirror, menus and the UXF session.
    public static partial class ClassroomBuilder
    {
        const int FloorLayer = 8, SolidLayer = 9, MirrorLayer = 10;

        static Transform Tracked(string n, Transform p, string pos, string rot)
        {
            var g = new GameObject(n); g.transform.SetParent(p, false); var d = g.AddComponent<TrackedPoseDriver>(); d.enabled = false; // switched on when a headset is found
            d.positionInput = new InputActionProperty(new InputAction(n + " position", InputActionType.Value, pos, expectedControlType: "Vector3")); d.rotationInput = new InputActionProperty(new InputAction(n + " rotation", InputActionType.Value, rot, expectedControlType: "Quaternion")); return g.transform;
        }
        static Material Flat(string n, Color c, string sh = "Unlit/Color") { var m = Mat(n, sh); m.color = c; EditorUtility.SetDirty(m); return m; }
        static Transform Named(string n) => Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(t => t.name == n && t.GetComponent<MeshRenderer>()) ?? throw new System.Exception("Not in the scene: " + n);

        static void Layers()
        {
            var tm = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]); var l = tm.FindProperty("layers"); l.GetArrayElementAtIndex(FloorLayer).stringValue = "Floor"; l.GetArrayElementAtIndex(SolidLayer).stringValue = "Solid"; l.GetArrayElementAtIndex(MirrorLayer).stringValue = "Mirror only"; tm.ApplyModifiedPropertiesWithoutUndo();
        }

        static RenderTexture Picture(string n, int w, int h) { string p = $"{Gen}/{n}.renderTexture"; AssetDatabase.DeleteAsset(p); var r = new RenderTexture(w, h, 0, UnityEngine.Experimental.Rendering.GraphicsFormat.R8G8B8A8_SRGB) { name = n, useMipMap = true, autoGenerateMips = true, anisoLevel = 4, filterMode = FilterMode.Trilinear }; AssetDatabase.CreateAsset(r, p); return r; }

        static void Rig()
        {
            Layers();
            // ---- floor and obstacles ----
            foreach (var c in Object.FindObjectsByType<Collider>(FindObjectsInactive.Include, FindObjectsSortMode.None)) { if (c.isTrigger) { Object.DestroyImmediate(c); continue; } c.gameObject.layer = SolidLayer; }
            void Ground(string n, float x0, float x1, float z0, float z1, float y) { var g = new GameObject(n) { layer = FloorLayer }; var b = g.AddComponent<BoxCollider>(); b.size = new Vector3(x1 - x0, 0.2f, z1 - z0); g.transform.position = new Vector3((x0 + x1) / 2, y - 0.1f + 0.002f, (z0 + z1) / 2); }
            Ground("Hall floor", -9, 6.5f, 5.6f, 10.4f, 0.133f); Ground("Room floor", 6.5f, 16.1f, 5.2f, 17.3f, 0.133f);
            var hallStart = new GameObject("Hallway start").transform; hallStart.position = new Vector3(-5.73f, 0.135f, 8.35f); // facing the mirror
            var seat = new GameObject("Seat").transform; seat.position = new Vector3(11.35f, 0.135f, 13.0f);

            // ---- participant ----
            var go = new GameObject("Participant"); go.transform.position = seat.position; var rig = go.AddComponent<PlayerRig>();
            var head = Tracked("Head", go.transform, "<XRHMD>/centerEyePosition", "<XRHMD>/centerEyeRotation"); head.localPosition = new Vector3(0, 1.6f, 0); head.tag = "MainCamera"; var cam = head.gameObject.AddComponent<Camera>(); cam.nearClipPlane = 0.08f; cam.farClipPlane = 120; cam.fieldOfView = 62; cam.allowHDR = false; cam.allowMSAA = true; cam.cullingMask = ~(1 << MirrorLayer); head.gameObject.AddComponent<AudioListener>();
            var hands = new Transform[2]; var ctl = Flat("Controller", new Color(0.12f, 0.13f, 0.15f)); for (int i = 0; i < 2; i++) { string h = i == 0 ? "LeftHand" : "RightHand"; hands[i] = Tracked(h, go.transform, $"<XRController>{{{h}}}/pointerPosition", $"<XRController>{{{h}}}/pointerRotation"); Prim(PrimitiveType.Cube, "Body", hands[i], new Vector3(0, -0.01f, -0.05f), new Vector3(0.035f, 0.03f, 0.12f), ctl); hands[i].gameObject.SetActive(false); }
            LineRenderer Line(string n, float w, Material m) { var l = new GameObject(n).AddComponent<LineRenderer>(); l.transform.SetParent(go.transform, false); l.useWorldSpace = true; l.widthMultiplier = w; l.sharedMaterial = m; l.shadowCastingMode = ShadowCastingMode.Off; l.numCapVertices = 2; l.enabled = false; return l; }
            var lineMat = Flat("Line", Color.white, "Sprites/Default"); rig.arc = Line("Teleport arc", 0.018f, lineMat); rig.pointer = Line("Pointer", 0.006f, lineMat); rig.pointer.positionCount = 2; rig.pointer.startColor = new Color(1, 1, 1, 0.9f); rig.pointer.endColor = new Color(1, 0.75f, 0, 0.9f);
            rig.reticle = Prim(PrimitiveType.Cylinder, "Teleport target", go.transform, Vector3.zero, new Vector3(0.45f, 0.003f, 0.45f), Flat("Reticle", new Color(0.35f, 0.8f, 1f))).transform; rig.reticle.gameObject.SetActive(false);
            var fm = Flat("Fade", new Color(0, 0, 0, 0), "Sprites/Default"); fm.renderQueue = 4000; rig.fade = Prim(PrimitiveType.Quad, "Fade", head, new Vector3(0, 0, 0.1f), new Vector3(0.9f, 0.9f, 1), fm).GetComponent<MeshRenderer>(); rig.fade.enabled = false;
            rig.head = head; rig.leftHand = hands[0]; rig.rightHand = hands[1]; rig.floorMask = 1 << FloorLayer; rig.solidMask = 1 << SolidLayer;
            foreach (var a in avatars) if (a) { a.GetComponent<MirrorAvatar>().rig = rig; a.SetActive(false); }

            // ---- screens ----
            ScreenView View(Transform t) { var m = t.GetComponent<MeshFilter>().sharedMesh; var b = m.bounds; var v = t.gameObject.AddComponent<ScreenView>(); Vector3 mn = b.min, mx = b.max, flat = b.size; int k = flat.x <= flat.y && flat.x <= flat.z ? 0 : flat.y <= flat.z ? 1 : 2; if (k == 2) { v.lowerLeft = mn; v.lowerRight = new Vector3(mx.x, mn.y, mn.z); v.upperLeft = new Vector3(mn.x, mx.y, mn.z); } else if (k == 1) { v.lowerLeft = mn; v.lowerRight = new Vector3(mx.x, mn.y, mn.z); v.upperLeft = new Vector3(mn.x, mn.y, mx.z); } else { v.lowerLeft = mn; v.lowerRight = new Vector3(mn.x, mn.y, mx.z); v.upperLeft = new Vector3(mn.x, mx.y, mn.z); } return v; }
            VideoPlayer Player(Transform t, string n, int w, int h, VideoAudioOutputMode audio)
            {
                var rt = Picture(n, w, h); var m = Mat(n, "Unlit/Texture"); m.mainTexture = rt; EditorUtility.SetDirty(m); t.GetComponent<MeshRenderer>().sharedMaterial = m; t.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off; GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0); foreach (var old in t.GetComponents<VideoPlayer>()) Object.DestroyImmediate(old); foreach (var old in t.GetComponents<AudioSource>()) Object.DestroyImmediate(old);
                var v = t.gameObject.AddComponent<VideoPlayer>(); v.playOnAwake = false; v.waitForFirstFrame = true; v.isLooping = false; v.skipOnDrop = true; v.renderMode = VideoRenderMode.RenderTexture; v.targetTexture = rt; v.aspectRatio = VideoAspectRatio.FitInside; v.audioOutputMode = audio; v.source = VideoSource.Url; return v;
            }
            Transform screen = Named("Screen"), laptop = Named("LaptopScreen"); foreach (var t in screen.parent.GetComponentsInParent<Transform>()) foreach (var old in t.GetComponents<VideoPlayer>()) Object.DestroyImmediate(old);
            var lesson = Player(screen, "Lesson picture", 1280, 720, VideoAudioOutputMode.Direct); var lap = Player(laptop, "Laptop picture", 960, 540, VideoAudioOutputMode.None); lap.aspectRatio = VideoAspectRatio.Stretch; mates[0].laptop = lap;

            // ---- what is being looked at ----
            var targets = new List<GazeTarget>(); void Gaze(string id, Transform parent, Vector3 c, Vector3 size) { var g = new GameObject("Gaze " + id); g.layer = 2; g.transform.position = c; g.transform.SetParent(parent, true); var b = g.AddComponent<BoxCollider>(); b.isTrigger = true; g.transform.localRotation = Quaternion.identity; g.transform.rotation = Quaternion.identity; var ls = g.transform.lossyScale; b.size = new Vector3(size.x / ls.x, size.y / ls.y, size.z / ls.z); var t = g.AddComponent<GazeTarget>(); t.id = id; t.area = b; targets.Add(t); }
            Gaze("lesson_screen", null, screen.GetComponent<Renderer>().bounds.center, screen.GetComponent<Renderer>().bounds.size + new Vector3(0, 0, 0.05f)); Gaze("laptop", null, laptop.GetComponent<Renderer>().bounds.center, laptop.GetComponent<Renderer>().bounds.size + new Vector3(0.06f, 0.06f, 0.06f));
            foreach (var m in mates) Gaze(m.name, m.transform, m.transform.position + new Vector3(0, 0.72f, -0.05f), new Vector3(0.5f, 1.4f, 0.55f)); targets[1].priority = 1;

            // ---- arrow, mirror ----
            var arrow = Named("Shaft").parent.gameObject; arrow.name = "Seat arrow"; var am = Std("Arrow", new Color(0.10f, 0.55f, 0.32f), 0.35f); am.EnableKeyword("_EMISSION"); am.SetColor("_EmissionColor", new Color(0.03f, 0.22f, 0.11f)); foreach (var r in arrow.GetComponentsInChildren<MeshRenderer>()) { r.sharedMaterial = am; r.shadowCastingMode = ShadowCastingMode.Off; GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0); } foreach (var c in arrow.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c); arrow.AddComponent<ArrowBob>();
            var glass = Prim(PrimitiveType.Quad, "Hall mirror", null, new Vector3(-5.73f, 2.32f, 10.126f), new Vector3(1.24f, 2.07f, 1), Mat("Hall mirror", "Classroom/Hall Mirror")); 
            var mir = glass.AddComponent<HallMirror>(); mir.viewer = cam; mir.surface = glass.GetComponent<MeshRenderer>(); mir.layers = ~((1 << 5) | (1 << 2));

            // ---- menu and messages ----
            var font = TMP_Settings.defaultFontAsset; var rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            Canvas Cv(string n, Vector2 reference, CanvasScaler.ScreenMatchMode mode) { var g = new GameObject(n, typeof(RectTransform)) { layer = 5 }; var c = g.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; var s = g.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = reference; s.screenMatchMode = mode; g.AddComponent<GraphicRaycaster>(); return c; }
            RectTransform Rect(string n, Transform p, Vector2 a, Vector2 b, Vector2 lo, Vector2 hi) { var r = new GameObject(n, typeof(RectTransform)) { layer = 5 }.GetComponent<RectTransform>(); r.SetParent(p, false); r.anchorMin = a; r.anchorMax = b; r.offsetMin = lo; r.offsetMax = hi; return r; }
            var mc = Cv("Menu", new Vector2(1240, 800), CanvasScaler.ScreenMatchMode.MatchWidthOrHeight); mc.sortingOrder = 2; var menu = mc.gameObject.AddComponent<ParameterMenu>(); menu.canvas = mc; menu.content = Rect("Content", mc.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); menu.font = font; menu.rounded = rounded;
            var ms = Cv("Messages", new Vector2(1000, 1000), CanvasScaler.ScreenMatchMode.Expand); ms.sortingOrder = 1; var box = Rect("Panel", ms.transform, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-480, 20), new Vector2(480, 310)); var bi = box.gameObject.AddComponent<Image>(); bi.sprite = rounded; bi.type = Image.Type.Sliced; bi.color = new Color(0.06f, 0.09f, 0.14f, 0.92f); bi.raycastTarget = false;
            TextMeshProUGUI Tx(string n, RectTransform p, Vector2 a, Vector2 b, Vector2 lo, Vector2 hi, float size, Color c) { var t = Rect(n, p, a, b, lo, hi).gameObject.AddComponent<TextMeshProUGUI>(); t.font = font; t.fontSize = size; t.enableAutoSizing = true; t.fontSizeMin = 18; t.fontSizeMax = size; t.color = c; t.alignment = TextAlignmentOptions.Center; t.raycastTarget = false; return t; }
            var msg = Tx("Text", box, Vector2.zero, Vector2.one, new Vector2(30, 104), new Vector2(-30, -16), 38, Color.white);
            var br = Rect("Action", box, new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-210, 18), new Vector2(210, 98)); var img = br.gameObject.AddComponent<Image>(); img.sprite = rounded; img.type = Image.Type.Sliced; img.color = new Color(1f, 0.75f, 0f); var button = br.gameObject.AddComponent<Button>(); var nav = button.navigation; nav.mode = Navigation.Mode.None; button.navigation = nav; Tx("Label", br, Vector2.zero, Vector2.one, new Vector2(10, 4), new Vector2(-10, -4), 36, new Color(0.08f, 0.10f, 0.14f)).fontStyle = FontStyles.Bold;
            var es = new GameObject("EventSystem"); es.AddComponent<EventSystem>(); es.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();

            // ---- UXF ----
            var u = new GameObject("UXF Session"); u.SetActive(false); var saver = u.AddComponent<FileSaver>(); saver.dataSaveLocation = DataSaveLocation.PersistentDataPath; saver.sortDataIntoFolders = true; var zip = u.AddComponent<BrowserZipSaver>();
            var ses = u.AddComponent<Session>(); ses.endAfterLastTrial = false; ses.endOnQuit = false; ses.endOnDestroy = false; ses.dataHandlers = new DataHandler[] { saver, zip }; u.AddComponent<SessionLogger>();
            var lesson_ = u.AddComponent<LessonSession>(); var tr = u.AddComponent<LessonTracker>(); tr.objectName = "participant"; tr.updateType = TrackerUpdateType.Manual; tr.lesson = lesson_; ses.trackedObjects = new List<Tracker> { tr };
            lesson_.session = ses; lesson_.tracker = tr; lesson_.rig = rig; lesson_.menu = menu; lesson_.lesson = lesson; lesson_.screen = View(screen); lesson_.laptopScreen = View(laptop); lesson_.classmates = mates; lesson_.targets = targets.ToArray(); lesson_.hallwayStart = hallStart; lesson_.seat = seat; lesson_.arrow = arrow; lesson_.mirror = glass; lesson_.avatars = avatars.ToArray(); lesson_.messageCanvas = ms; lesson_.message = msg; lesson_.actionButton = button;
            lesson_.includedVideos = new[] { "Cybersecurity 101.mp4", "bird.mp4" }; lesson_.includedCues = new[] { "bird-events.txt" }; lesson_.includedCueTexts = new[] { AssetDatabase.LoadAssetAtPath<TextAsset>("Assets/Classroom/Cues/bird-events.txt") };
            u.SetActive(true); ms.gameObject.SetActive(false); mc.gameObject.SetActive(false); EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Target, true) };
        }
    }
}
