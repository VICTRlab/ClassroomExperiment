using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;
using UXF;

namespace ClassroomVR
{
    /// Runs one participant: menu, hallway, sitting down, lesson with distractions, end. Recorded as a UXF session.
    public class LessonSession : MonoBehaviour
    {
        public enum Phase { Menu, Walking, Seated, Starting, Lesson, Finished }

        public string experimentName = "virtual_classroom";
        public Session session;
        public LessonTracker tracker;
        public PlayerRig rig;
        public ParameterMenu menu;
        public VideoPlayer lesson;
        public ScreenView screen, laptopScreen;
        public Classmate[] classmates;      // cue files refer to students by this order, starting at 0
        public GazeTarget[] targets;
        public Transform hallwayStart, seat;
        public GameObject arrow, mirror;
        public GameObject[] avatars;        // None, Man, Woman
        public float sitDistance = 1.3f, startDelay = 3f;
        public Canvas messageCanvas;
        public TextMeshProUGUI message;
        public Button actionButton;
        public bool quitWhenFinished = true;
        [Tooltip("Included videos and cue files, in StreamingAssets/Classroom.")]
        public string[] includedVideos, includedCues;
        public TextAsset[] includedCueTexts;

        public Phase CurrentPhase { get; private set; }
        public LessonSettings Settings { get; private set; }
        public GazeTarget Gazed { get; private set; }
        public double VideoTime => CurrentPhase == Phase.Lesson ? lesson.time : 0;
        public IReadOnlyList<DistractionCue> Plan => plan;
        public int CuesPlayed { get; private set; }

        List<DistractionCue> plan = new List<DistractionCue>(); UXFDataTable events; float beganAt, lessonBeganAt, nextSample, stall; int nextCue; bool lessonEnded; string videoError;
        readonly Dictionary<string, string> videoPaths = new Dictionary<string, string>(), cueTexts = new Dictionary<string, string>();
        BrowserZipSaver zip; TextMeshProUGUI actionText;

        void Awake()
        {
            // UXF 3.0.0 reads persistentDataPath on its worker thread, which Unity forbids, so resolve it here.
            bool web = Application.platform == RuntimePlatform.WebGLPlayer;
            foreach (var h in session.dataHandlers)
            {
                if (h is LocalFileDataHander f) { f.dataSaveLocation = DataSaveLocation.Fixed; f.StoragePath = Application.persistentDataPath; f.active = !web; }
                if (h is BrowserZipSaver z) { zip = z; z.active = web; }
            }
            actionText = actionButton.GetComponentInChildren<TextMeshProUGUI>(true);
        }

        void Start()
        {
            Settings = LessonSettings.Load(Application.absoluteURL); FindFiles(); Blank();
            lesson.errorReceived += (_, m) => { videoError = m; Debug.LogError("Lesson video: " + m); }; lesson.loopPointReached += _ => lessonEnded = true;
            rig.SelectPressed += OnSelect; actionButton.onClick.AddListener(OnSelect);
            foreach (var a in avatars) if (a) a.SetActive(false);
            arrow.SetActive(false); messageCanvas.gameObject.SetActive(false);
            if (Settings.autostart) { StartCoroutine(AutoStart()); return; }
            StartCoroutine(OpenMenu());
        }
        void OnDestroy() { if (rig) rig.SelectPressed -= OnSelect; }

        IEnumerator AutoStart() { for (int i = 0; i < 20; i++) yield return null; menu.Close(); BeginSession(); }

        IEnumerator OpenMenu()
        {
            CurrentPhase = Phase.Menu; for (int i = 0; i < 20; i++) yield return null; // let head tracking settle
            rig.PlaceAt(seat.position, screen.Center - seat.position, true); FloatCanvases();
            rig.Menu = menu.canvas; menu.Open(Settings, videoPaths.Keys.ToList(), cueTexts.Keys.ToList(), BeginSession); FloatInFront(menu.canvas, 1.5f, 0.05f);
        }

        /// A lit, empty projector picture until the lesson starts.
        void Blank() { var t = new Texture2D(1, 1); t.SetPixel(0, 0, new Color(0.60f, 0.64f, 0.69f)); t.Apply(); Graphics.Blit(t, lesson.targetTexture); Destroy(t); }

        /// Videos and cue files: the included ones, plus any the researcher copied into the app's "videos" and "cues" folders.
        void FindFiles()
        {
            foreach (var v in includedVideos) videoPaths[v] = Path.Combine(Application.streamingAssetsPath, "Classroom", v).Replace('\\', '/').Replace(" ", Application.platform == RuntimePlatform.WebGLPlayer ? "%20" : " ");
            for (int i = 0; i < includedCues.Length; i++) cueTexts[includedCues[i]] = includedCueTexts[i].text;
            if (Application.platform == RuntimePlatform.WebGLPlayer) return;
            try
            {
                foreach (var f in Directory.CreateDirectory(Path.Combine(Application.persistentDataPath, "videos")).GetFiles("*.mp4").OrderBy(f => f.Name)) videoPaths[f.Name] = f.FullName;
                foreach (var f in Directory.CreateDirectory(Path.Combine(Application.persistentDataPath, "cues")).GetFiles("*.txt").OrderBy(f => f.Name)) cueTexts[f.Name] = File.ReadAllText(f.FullName);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Debug.LogException(e); }
        }

        public void BeginSession()
        {
            var s = Settings; s.Clamp(); menu.Close(); rig.Menu = null;
            if (videoPaths.Count > 0 && !videoPaths.ContainsKey(s.video)) s.video = videoPaths.Keys.First();
            if (cueTexts.Count > 0 && !cueTexts.ContainsKey(s.cueFile)) s.cueFile = cueTexts.Keys.First();
            string ppid = $"P{s.participant:000}"; int number = 1;
            while (Application.platform != RuntimePlatform.WebGLPlayer && session.CheckSessionExists(Application.persistentDataPath, experimentName, ppid, number)) number++;
            var settings = s.ToDictionary(); settings["app_version"] = Application.version; settings["device"] = SystemInfo.deviceModel; settings["platform"] = Application.platform.ToString(); settings["headset"] = rig.UsingHeadset;
            session.Begin(experimentName, ppid, number, new Dictionary<string, object> { { "ppid", ppid }, { "started_at", DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture) } }, new UXF.Settings(settings));
            session.CreateBlock(1); session.BeginNextTrial();
            events = new UXFDataTable("session_time", "video_time", "event", "student", "marker_code", "seconds");
            beganAt = Time.time; nextSample = 0; CuesPlayed = nextCue = 0; lessonEnded = false; videoError = null; foreach (var t in targets) { t.seconds = 0; t.looks = 0; }
            Log("session_start", "", "RR");

            foreach (var c in classmates) c.gameObject.SetActive(s.classmates);
            if (videoPaths.Count > 0) { lesson.source = VideoSource.Url; lesson.url = videoPaths[s.video]; lesson.SetDirectAudioVolume(0, s.lessonVolume / 100f); lesson.Prepare(); }
            if (s.start == StartPlace.Seated) Sit();
            else
            {
                CurrentPhase = Phase.Walking; rig.CanMove = true; arrow.SetActive(true); mirror.SetActive(true); rig.PlaceAt(hallwayStart.position, hallwayStart.forward, false); FloatCanvases();
                if (avatars[(int)s.avatar]) avatars[(int)s.avatar].SetActive(true);
                Say(rig.UsingHeadset ? "Look in the mirror, then go into the classroom.\nMove: push a thumbstick forward, aim, let go. Turn: push it sideways.\nGo to the seat under the arrow." : "Look in the mirror, then walk to the seat under the arrow.\n" + (Application.isMobilePlatform ? "Drag on the left to walk, on the right to look." : "Drag to look. Walk with W A S D or the arrow keys."), null);
            }
        }

        bool NearSeat { get { Vector3 d = rig.head.position - seat.position; d.y = 0; return d.magnitude < sitDistance; } }

        void OnSelect()
        {
            if (CurrentPhase == Phase.Walking && NearSeat) Sit();
            else if (CurrentPhase == Phase.Seated) StartCoroutine(StartLesson());
            else if (CurrentPhase == Phase.Finished && zip && zip.active) zip.Download();
        }

        public void Sit()
        {
            Log("sat_down", "", ""); rig.CanMove = false; arrow.SetActive(false); mirror.SetActive(false); foreach (var a in avatars) if (a) a.SetActive(false);
            rig.PlaceAt(seat.position, screen.Center - seat.position, true); CurrentPhase = Phase.Seated; FloatCanvases();
            Say(rig.UsingHeadset ? "Please watch the lesson.\nPull the trigger when you are ready." : "Please watch the lesson.", "Start the lesson");
        }

        public IEnumerator StartLesson()
        {
            if (CurrentPhase != Phase.Seated) yield break;
            CurrentPhase = Phase.Starting; Log("lesson_starting", "", "05"); Say("The lesson is starting…", null); float t0 = Time.time;
            while (!lesson.isPrepared && videoError == null && Time.time - t0 < 30) yield return null; // slow connections
            if (!lesson.isPrepared) { Log("video_error", videoError ?? "timed out", ""); Say("The video could not be played.\n" + videoError, null); yield return new WaitForSeconds(4); End("video_error"); yield break; }
            while (Time.time - t0 < startDelay) yield return null;
            double length = lesson.length; if (Settings.lessonSeconds > 0) length = Math.Min(length, Settings.lessonSeconds);
            PlanDistractions(length); lesson.Play(); lessonBeganAt = Time.time; CurrentPhase = Phase.Lesson; messageCanvas.gameObject.SetActive(false); Log("lesson_start", "", "");
        }

        void PlanDistractions(double length)
        {
            var s = Settings; plan = new List<DistractionCue>(); if (!s.classmates || s.distractions == DistractionMode.None) return;
            var on = new List<Distraction>(); if (s.cough) on.Add(Distraction.Cough); if (s.stretch) on.Add(Distraction.Stretch); if (s.phone) on.Add(Distraction.Phone); if (s.laptop) on.Add(Distraction.Laptop);
            if (s.distractions == DistractionMode.Random) plan = DistractionPlan.Generate(length, s.minGap, s.maxGap, s.seed, on, classmates.Length);
            else if (cueTexts.TryGetValue(s.cueFile, out var text))
            {
                var bad = new List<string>(); plan = DistractionPlan.Parse(text, bad).Where(c => on.Contains(c.kind) && c.time < length).ToList();
                foreach (var b in bad) { Debug.LogWarning("Cue not understood: " + b); Log("cue_not_understood: " + b, "", ""); }
            }
            int owner = Array.FindIndex(classmates, c => c.HasLaptop); // laptop cues always go to the student who has one
            for (int i = 0; i < plan.Count; i++) { var c = plan[i]; c.agent = c.kind == Distraction.Laptop ? owner : c.agent % classmates.Length; plan[i] = c; }
        }

        void Update()
        {
            if (CurrentPhase == Phase.Menu || CurrentPhase == Phase.Finished || events == null) return;
            UpdateGaze(Time.deltaTime);
            if (CurrentPhase == Phase.Walking) { bool near = NearSeat; if (near != actionButton.gameObject.activeSelf || (near && actionText.text != "Sit down")) Say(near ? (rig.UsingHeadset ? "Pull the trigger to sit down." : "This is your seat.") : message.text, near ? "Sit down" : null); }
            if (CurrentPhase == Phase.Lesson)
            {
                double t = lesson.time;
                while (nextCue < plan.Count && t >= plan[nextCue].time)
                {
                    var c = plan[nextCue++]; float sec = classmates[c.agent].Play(c.kind, Settings.distractionVolume / 100f); CuesPlayed++;
                    Log(c.kind.ToString().ToLowerInvariant(), classmates[c.agent].name, DistractionPlan.Marker(c.kind), sec); StartCoroutine(EndMarker(sec));
                }
                stall = lesson.isPlaying ? 0 : stall + Time.deltaTime;
                if (lessonEnded || (Settings.lessonSeconds > 0 && t >= Settings.lessonSeconds)) End("completed");
                else if (videoError != null || stall > 20) End("video_error");
            }
            if (tracker.Recording && (Settings.trackingHz == 0 || Time.time - beganAt >= nextSample)) { tracker.RecordRow(); if (Settings.trackingHz > 0) { nextSample += 1f / Settings.trackingHz; if (nextSample < Time.time - beganAt - 0.5f) nextSample = Time.time - beganAt; } }
        }

        IEnumerator EndMarker(float after) { if (after <= 0) yield break; yield return new WaitForSeconds(after); if (CurrentPhase == Phase.Lesson) Log("distraction_end", "", "00"); }

        void UpdateGaze(float dt)
        {
            GazeTarget now = null; float best = 100; var ray = new Ray(rig.head.position, rig.head.forward);
            foreach (var t in targets) if (t.isActiveAndEnabled && t.area.Raycast(ray, out var hit, 100) && hit.distance - t.priority < best) { best = hit.distance - t.priority; now = t; }
            if (now != Gazed) { if (now) now.looks++; if (CurrentPhase == Phase.Lesson) Log(now ? "look_at_" + now.id : "look_away", "", ""); Gazed = now; }
            if (now && CurrentPhase == Phase.Lesson) now.seconds += dt;
        }

        void Log(string what, string student, string marker, float seconds = 0) => events.AddCompleteRow(new UXFDataRow { ("session_time", F(Time.time - beganAt)), ("video_time", F((float)VideoTime)), ("event", what.Replace(',', ';')), ("student", student), ("marker_code", marker), ("seconds", F(seconds)) });
        static string F(float v) => v.ToString("F3", CultureInfo.InvariantCulture);

        public void End(string outcome)
        {
            if (CurrentPhase == Phase.Finished || CurrentPhase == Phase.Menu) return;
            Log("lesson_end", outcome, "RR"); float watched = CurrentPhase == Phase.Lesson ? Time.time - lessonBeganAt : 0; double at = VideoTime;
            var r = session.CurrentTrial.result; r["outcome"] = outcome; r["video"] = Settings.video; r["distraction_mode"] = Settings.distractions.ToString(); r["lesson_seconds"] = F(watched); r["video_time_at_end"] = F((float)at);
            r["distractions_played"] = CuesPlayed; r["distractions_planned"] = plan.Count; r["teleports"] = rig.Teleports;
            foreach (var t in targets) { r["look_seconds_" + t.id] = F(t.seconds); r["looks_" + t.id] = t.looks; }
            session.CurrentTrial.SaveDataTable(events, "events");
            CurrentPhase = Phase.Finished; lesson.Stop(); Blank(); foreach (var c in classmates) c.Silence(); rig.CanMove = false;
            // UXF saves trackers on a background thread and waits for it. Web pages have no threads, so that wait would never end: save them here instead.
            var trackers = session.trackedObjects;
            if (zip && zip.active)
            {
                foreach (var t in trackers) { t.StopRecording(); session.CurrentTrial.SaveDataTable(t.Data, t.DataName, dataType: UXFDataType.Trackers); }
                session.trackedObjects = new List<Tracker>();
            }
            session.End(); session.trackedObjects = trackers;
            Settings.participant++; Settings.Save();
            bool web = zip && zip.active; FloatCanvases();
            Say(web ? "The lesson is finished. Thank you!\nNothing was sent over the internet." : "The lesson is finished. Thank you!\nPlease take off the headset and let the researcher know.", web ? "Download the data" : null);
            if (!web && quitWhenFinished) StartCoroutine(Quit());
        }
        IEnumerator Quit() { yield return new WaitForSeconds(8); rig.FadeOut(); yield return new WaitForSeconds(2.5f); Application.Quit(); }
        void OnApplicationQuit() { if (events != null && CurrentPhase != Phase.Finished && CurrentPhase != Phase.Menu) End("quit_early"); }

        void Say(string text, string action)
        {
            messageCanvas.gameObject.SetActive(true); message.text = text; var panel = (RectTransform)message.transform.parent; panel.offsetMax = new Vector2(panel.offsetMax.x, action != null ? 310 : 210); message.rectTransform.offsetMin = new Vector2(30, action != null ? 104 : 16); actionButton.gameObject.SetActive(action != null); if (action != null) actionText.text = action;
        }

        /// Headset: canvases float in the room. Phone and computer: they lie over the picture.
        void FloatCanvases()
        {
            foreach (var c in new[] { menu.canvas, messageCanvas })
            {
                if (!rig.UsingHeadset) { c.renderMode = RenderMode.ScreenSpaceOverlay; continue; }
                c.renderMode = RenderMode.WorldSpace; c.worldCamera = rig.head.GetComponent<Camera>();
            }
            FloatInFront(messageCanvas, 1.7f, -0.05f);
        }
        void FloatInFront(Canvas c, float distance, float up)
        {
            if (!rig.UsingHeadset) return;
            var r = (RectTransform)c.transform; r.sizeDelta = c == messageCanvas ? new Vector2(1000, 330) : new Vector2(1240, 800); r.localScale = Vector3.one * (c == messageCanvas ? 0.0011f : 0.00125f);
            Vector3 f = rig.head.forward; f.y = 0; if (f.sqrMagnitude < 0.01f) f = rig.transform.forward; f.Normalize();
            r.SetPositionAndRotation(rig.head.position + f * distance + Vector3.up * up, Quaternion.LookRotation(f));
        }
    }
}
