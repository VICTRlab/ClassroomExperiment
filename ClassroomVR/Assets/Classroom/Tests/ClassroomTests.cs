using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace ClassroomVR
{
    public class ClassroomTests
    {
        const string Scene = "Assets/Classroom/Scenes/Classroom.unity";
        string prefs; LessonSession s;

        [SetUp] public void Keep() { prefs = PlayerPrefs.GetString("lessonSettings", ""); PlayerPrefs.DeleteKey("lessonSettings"); }
        [TearDown] public void Restore() { if (prefs == "") PlayerPrefs.DeleteKey("lessonSettings"); else PlayerPrefs.SetString("lessonSettings", prefs); PlayerPrefs.Save(); }

        IEnumerator Open()
        {
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(Scene, new LoadSceneParameters(LoadSceneMode.Single)); yield return null;
            s = Object.FindAnyObjectByType<LessonSession>(); s.quitWhenFinished = false; float t = Time.realtimeSinceStartup; while (!s.menu.canvas.gameObject.activeSelf && Time.realtimeSinceStartup - t < 10) yield return null; yield return null;
            Assert.AreEqual(LessonSession.Phase.Menu, s.CurrentPhase); Assert.IsTrue(s.menu.canvas.gameObject.activeSelf);
        }
        static IEnumerator Until(System.Func<bool> done, float seconds, string what) { float t = Time.realtimeSinceStartup; while (!done()) { if (Time.realtimeSinceStartup - t > seconds) Assert.Fail("Timed out: " + what); yield return null; } }
        static string Folder(LessonSession s) => Path.Combine(Application.persistentDataPath, s.experimentName, s.session.ppid, $"S{s.session.number:000}");
        void Photo(string n)
        {
            string dir = System.Environment.GetEnvironmentVariable("CLASSROOM_SHOTS"); if (string.IsNullOrEmpty(dir)) return; var c = s.rig.head.GetComponent<Camera>(); var rt = new RenderTexture(1280, 720, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            var was = c.targetTexture; c.targetTexture = rt; c.Render(); RenderTexture.active = rt; var t = new Texture2D(1280, 720, TextureFormat.RGB24, false); t.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0); File.WriteAllBytes(Path.Combine(dir, n + ".png"), t.EncodeToPNG()); c.targetTexture = was; RenderTexture.active = null;
        }

        [Test] public void OriginalCueFileIsUnderstood()
        {
            var bad = new List<string>(); var p = DistractionPlan.Parse("00:00:03 0 laptop\n00:00:10.1 1 stretch\r\n00:00:15 3 cough\n00:00:20 2 phone\nnonsense\n00:00:05 1 9\n", bad);
            Assert.AreEqual(new[] { 3, 10.1, 15, 20 }, p.Select(c => c.time)); Assert.AreEqual(new[] { 0, 1, 3, 2 }, p.Select(c => c.agent));
            Assert.AreEqual(new[] { "04", "02", "01", "03" }, p.Select(c => DistractionPlan.Marker(c.kind))); Assert.AreEqual(2, bad.Count);
        }

        [Test] public void SameSeedGivesSameDistractions()
        {
            var kinds = new[] { Distraction.Cough, Distraction.Phone }; var a = DistractionPlan.Generate(300, 2, 9, 7, kinds, 4); var b = DistractionPlan.Generate(300, 2, 9, 7, kinds, 4); var c = DistractionPlan.Generate(300, 2, 9, 8, kinds, 4);
            Assert.AreEqual(a, b); Assert.AreNotEqual(a, c); double last = 0; foreach (var x in a) { Assert.That(x.time - last, Is.InRange(2, 9)); last = x.time; } Assert.That(a.Select(x => x.agent).Distinct().Count(), Is.EqualTo(4));
        }

        [Test] public void LinksCarrySettings()
        {
            var x = new LessonSettings { participant = 12, video = "Cybersecurity 101.mp4", distractions = DistractionMode.Random, seed = 9, start = StartPlace.Seated, phone = false }; string url = x.ToUrl("https://example.org/a/?old=1");
            Assert.That(url, Does.Not.Contain("participant")); var y = new LessonSettings(); y.ApplyUrl(url); y.participant = 12; Assert.AreEqual(x.ToDictionary(), y.ToDictionary());
            y.ApplyUrl("https://example.org/?minGap=50&maxGap=2&seed=abc&avatar=Dragon"); y.Clamp(); Assert.AreEqual(50, y.maxGap); Assert.AreEqual(9, y.seed); Assert.AreEqual(AvatarChoice.Man, y.avatar);
        }

        [UnityTest] public IEnumerator MenuChangesSettings()
        {
            yield return Open(); var names = s.menu.content.GetComponentsInChildren<Button>().Length; Assert.Greater(names, 30); Button Row(string row, string b) => s.menu.content.GetComponentsInChildren<Button>().First(x => x.name == b && x.transform.parent.name == row);
            int p = s.Settings.participant; Row("Participant", "+10").onClick.Invoke(); Row("Participant", "-").onClick.Invoke(); Assert.AreEqual(p + 9, s.Settings.participant);
            string v = s.Settings.video; Row("Lesson video", "+").onClick.Invoke(); Assert.AreNotEqual(v, s.Settings.video); Row("Start", "+").onClick.Invoke(); Assert.AreEqual(StartPlace.Seated, s.Settings.start); Assert.IsFalse(Row("Mirror avatar", "+").interactable);
            Assert.IsFalse(Row("Random seed", "+").interactable); Row("Distractions", "+").onClick.Invoke(); Assert.AreEqual(DistractionMode.Random, s.Settings.distractions); Assert.IsTrue(Row("Random seed", "+").interactable);
        }

        [UnityTest] public IEnumerator SeatCanBeReachedOnFoot()
        {
            yield return Open(); yield return new WaitForFixedUpdate(); const float step = 0.15f; var from = s.hallwayStart.position; var seen = new HashSet<Vector2Int> { Vector2Int.zero }; var q = new Queue<Vector2Int>(); q.Enqueue(Vector2Int.zero); bool ok = false; Assert.IsTrue(s.rig.CanStand(from));
            while (q.Count > 0 && !ok && seen.Count < 40000) { var c = q.Dequeue(); foreach (var d in new[] { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right }) { var n = c + d; if (!seen.Add(n)) continue; var p = from + new Vector3(n.x * step, 0, n.y * step); if (!s.rig.CanStand(p) || !Physics.Raycast(p + Vector3.up, Vector3.down, 1.5f, s.rig.floorMask)) continue; if ((p - s.seat.position).magnitude < s.sitDistance - 0.1f) ok = true; q.Enqueue(n); } }
            Assert.IsTrue(ok, "no path; explored " + seen.Count);
        }

        [UnityTest, Timeout(90000)] public IEnumerator WholeSessionIsRecorded()
        {
            yield return Open(); var x = s.Settings; x.participant = 9998; x.lessonSeconds = 22; x.start = StartPlace.Hallway; x.distractions = DistractionMode.Scripted; x.avatar = AvatarChoice.Man; x.lessonVolume = 0; x.distractionVolume = 10;
            s.BeginSession(); string dir = Folder(s); Assert.AreEqual(LessonSession.Phase.Walking, s.CurrentPhase); yield return new WaitForSeconds(0.6f); s.rig.LookAt(s.mirror.transform.position + new Vector3(0.1f, -0.45f, 0)); yield return null; yield return null; Photo("mirror_man"); var pic = s.mirror.GetComponent<MeshRenderer>(); var mb = new MaterialPropertyBlock(); pic.GetPropertyBlock(mb); Assert.AreEqual(1, mb.GetFloat("_On"), "mirror is off"); s.avatars[1].SetActive(false); s.avatars[2].SetActive(true); for (int i = 0; i < 5; i++) yield return null; Photo("mirror_woman");
            s.rig.LookAt(new Vector3(6.4f, 1.5f, 7.4f)); yield return null; Photo("hallway"); s.Sit(); Assert.AreEqual(LessonSession.Phase.Seated, s.CurrentPhase); yield return new WaitForSeconds(0.6f); Photo("seated"); s.actionButton.onClick.Invoke();
            yield return Until(() => s.CurrentPhase == LessonSession.Phase.Lesson, 20, "lesson start"); Assert.AreEqual(4, s.Plan.Count);
            yield return Until(() => s.CuesPlayed == 1, 20, "laptop"); Assert.IsTrue(s.classmates[0].laptop.isPlaying); yield return new WaitForSeconds(1); Photo("laptop"); Assert.AreEqual("lesson_screen", s.Gazed ? s.Gazed.id : ""); s.rig.LookAt(s.laptopScreen.Center); yield return new WaitForSeconds(1); Assert.AreEqual("laptop", s.Gazed ? s.Gazed.id : ""); Photo("laptop_close"); s.rig.LookAt(s.classmates[1].transform.position + Vector3.up);
            yield return Until(() => s.CuesPlayed == 2, 20, "stretch"); yield return new WaitForSeconds(3); Assert.IsTrue(s.classmates[1].animator.GetCurrentAnimatorStateInfo(0).IsName("Stretch")); Photo("stretch"); yield return Until(() => s.CuesPlayed == 3, 20, "cough"); Assert.IsTrue(s.classmates[3].source.isPlaying);
            yield return Until(() => s.CurrentPhase == LessonSession.Phase.Finished, 20, "end"); yield return Until(() => File.Exists(Path.Combine(dir, "trial_results.csv")), 10, "files"); yield return new WaitForSeconds(1);
            var files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories).Select(f => f.Substring(dir.Length + 1)).ToArray(); Debug.Log("[TEST] files " + string.Join(", ", files)); foreach (var f in files.Where(f => f.EndsWith(".csv"))) Debug.Log($"[TEST] {f} lines={File.ReadAllLines(Path.Combine(dir, f)).Length}\n" + string.Join("\n", File.ReadAllLines(Path.Combine(dir, f)).Take(f.Contains("events") ? 40 : 4)));
            var ev = File.ReadAllLines(Directory.GetFiles(dir, "*events*", SearchOption.AllDirectories).Single()); foreach (var w in new[] { "laptop,student1,04", "stretch,student2,02", "cough,student4,01", "phone,student3,03", "look_at_laptop" }) Assert.IsTrue(ev.Any(l => l.Contains(w)), w);
            int rows = File.ReadAllLines(Directory.GetFiles(dir, "participant_lesson*", SearchOption.AllDirectories).Single()).Length; Assert.Greater(rows, 22 * 25); Assert.IsTrue(s.Settings.participant == 9999); Directory.Delete(dir, true);
        }

        [UnityTest, Timeout(60000)] public IEnumerator SeatedRandomSessionWithoutClassmates()
        {
            yield return Open(); var x = s.Settings; x.participant = 9997; x.lessonSeconds = 3; x.start = StartPlace.Seated; x.classmates = false; x.distractions = DistractionMode.Random; x.video = "bird.mp4"; x.lessonVolume = 0; s.BeginSession(); string dir = Folder(s);
            Assert.AreEqual(LessonSession.Phase.Seated, s.CurrentPhase); Assert.IsFalse(s.classmates[0].gameObject.activeInHierarchy); s.actionButton.onClick.Invoke(); yield return Until(() => s.CurrentPhase == LessonSession.Phase.Finished, 30, "end"); Assert.AreEqual(0, s.Plan.Count); yield return Until(() => File.Exists(Path.Combine(dir, "trial_results.csv")), 10, "files"); yield return new WaitForSeconds(0.5f); Directory.Delete(dir, true);
        }

        [Test] public void ZipIsValid()
        {
            var zip = BrowserZipSaver.BuildZip(new List<(string, byte[])> { ("a/one.csv", System.Text.Encoding.UTF8.GetBytes("x,y\n1,2\n")), ("two é.txt", new byte[70000]) }); var z = new System.IO.Compression.ZipArchive(new MemoryStream(zip)); Assert.AreEqual(2, z.Entries.Count);
            using (var r = new StreamReader(z.GetEntry("a/one.csv").Open())) Assert.AreEqual("x,y\n1,2\n", r.ReadToEnd()); Assert.AreEqual(70000, z.GetEntry("two é.txt").Length);
        }
    }
}
