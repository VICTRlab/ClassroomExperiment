using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace ClassroomVR
{
    /// Researcher menu, built from a list of rows. The same menu floats in front of the headset and fills the
    /// screen on phones and computers. Every row uses - and + buttons, so no keyboard is needed.
    public class ParameterMenu : MonoBehaviour
    {
        public Canvas canvas;
        public RectTransform content;   // two columns (one on tall phone screens)
        public TMP_FontAsset font;
        public Sprite rounded;

        static readonly Color Ink = new Color(0.10f, 0.14f, 0.20f), Soft = new Color(0.40f, 0.45f, 0.52f), Paper = new Color(0.975f, 0.975f, 0.965f),
            RowColor = new Color(0.92f, 0.93f, 0.94f), Blue = new Color(0.07f, 0.27f, 0.47f), Gold = new Color(1f, 0.75f, 0f);

        class Row { public TextMeshProUGUI value; public Func<string> show; public Func<bool> enabled; public Button[] buttons; }
        readonly List<Row> rows = new List<Row>(); LessonSettings s; IReadOnlyList<string> videos, cues; Action onStart; RectTransform list; TextMeshProUGUI note; bool wide = true; Vector2 lastSize;

#if UNITY_WEBGL && !UNITY_EDITOR
        [DllImport("__Internal")] static extern void ClassroomCopy(string text);
#endif

        public void Open(LessonSettings settings, IReadOnlyList<string> videoNames, IReadOnlyList<string> cueNames, Action start)
        {
            s = settings; videos = videoNames; cues = cueNames; onStart = start; canvas.gameObject.SetActive(true); Rebuild();
        }
        public void Close() => canvas.gameObject.SetActive(false);

        void Update()
        {
            if (canvas.renderMode == RenderMode.WorldSpace || !canvas.isActiveAndEnabled || s == null) return;
            var size = new Vector2(Screen.width, Screen.height); if (size == lastSize) return;
            Rebuild();
        }

        static readonly int[] Lengths = { 0, 30, 60, 120, 180, 300, 600, 900, 1200, 1800 };
        static readonly int[] Rates = { 0, 10, 30, 60 };

        void Rebuild()
        {
            lastSize = new Vector2(Screen.width, Screen.height); bool flat = canvas.renderMode != RenderMode.WorldSpace; wide = !flat || Screen.width > Screen.height;
            for (int i = content.childCount - 1; i >= 0; i--) { var c = content.GetChild(i).gameObject; c.SetActive(false); Destroy(c); }
            rows.Clear();
            var scaler = canvas.GetComponent<CanvasScaler>(); if (flat && scaler) { scaler.referenceResolution = wide ? new Vector2(1240, 800) : new Vector2(660, 1300); scaler.matchWidthOrHeight = wide ? 1 : 0; if (wide && Screen.width < Screen.height * 1.55f) scaler.matchWidthOrHeight = 0; }

            var card = Box("Card", content, Paper); Stretch(card, 0);
            var title = Label("Title", card, "Virtual Classroom", 40, Ink, FontStyles.Bold); Place(title.rectTransform, 0, 1, 1, 1, 36, -76, -36, -18);
            var sub = Label("Subtitle", card, "Choose the session settings, then start.", 21, Soft); Place(sub.rectTransform, 0, 1, 1, 1, 36, -108, -36, -76);
            list = new GameObject("List", typeof(RectTransform)).GetComponent<RectTransform>(); list.SetParent(card, false); Place(list, 0, 0, 1, 1, 30, 100, -30, -116);

            Add("Participant", () => s.participant.ToString("000"), d => s.participant += d, true);
            Add("Lesson video", () => videos.Count == 0 ? "none found" : Pretty(videos[Index(videos, s.video)]), d => s.video = Step(videos, s.video, d));
            Add("Lesson length", () => s.lessonSeconds == 0 ? "Whole video" : Time(s.lessonSeconds), d => s.lessonSeconds = Step(Lengths, s.lessonSeconds, d));
            Add("Start", () => s.start == StartPlace.Hallway ? "Hallway mirror" : "At the desk", d => s.start = Cycle(s.start, d));
            Add("Mirror avatar", () => s.avatar.ToString(), d => s.avatar = Cycle(s.avatar, d), false, () => s.start == StartPlace.Hallway);
            Add("Classmates", () => s.classmates ? "Shown" : "Hidden", _ => s.classmates = !s.classmates);
            Add("Lesson volume", () => s.lessonVolume + "%", d => s.lessonVolume += 10 * d);
            Add("Tracking rate", () => s.trackingHz == 0 ? "Every frame" : s.trackingHz + " per second", d => s.trackingHz = Step(Rates, s.trackingHz, d));

            Func<bool> any = () => s.distractions != DistractionMode.None && s.classmates, random = () => any() && s.distractions == DistractionMode.Random;
            Add("Distractions", () => !s.classmates ? "None" : s.distractions == DistractionMode.Scripted ? "From cue file" : s.distractions.ToString(), d => s.distractions = Cycle(s.distractions, d), false, () => s.classmates);
            Add("Cue file", () => cues.Count == 0 ? "none found" : Pretty(cues[Index(cues, s.cueFile)]), d => s.cueFile = Step(cues, s.cueFile, d), false, () => any() && s.distractions == DistractionMode.Scripted);
            AddPair("Types", ("Cough", () => s.cough, () => s.cough = !s.cough), ("Stretch", () => s.stretch, () => s.stretch = !s.stretch), any);
            AddPair("", ("Phone", () => s.phone, () => s.phone = !s.phone), ("Laptop", () => s.laptop, () => s.laptop = !s.laptop), any);
            Add("Shortest gap", () => s.minGap + " s", d => { s.minGap = Mathf.Max(1, s.minGap + d); s.maxGap = Mathf.Max(s.maxGap, s.minGap); }, false, random);
            Add("Longest gap", () => s.maxGap + " s", d => { s.maxGap = Mathf.Max(1, s.maxGap + d); s.minGap = Mathf.Min(s.minGap, s.maxGap); }, true, random);
            Add("Random seed", () => s.seed.ToString(), d => s.seed += d, true, random);
            Add("Distraction volume", () => s.distractionVolume + "%", d => s.distractionVolume += 10 * d, false, any);
            Layout();

            var start = Button_("Start", card, "Start", Blue, Color.white, 30, () => { s.Clamp(); s.Save(); onStart(); }); Place((RectTransform)start.transform, 1, 0, 1, 0, -270, 24, -30, 88);
            var reset = Button_("Defaults", card, "Reset to defaults", RowColor, Ink, 21, () => { int p = s.participant; JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new LessonSettings()), s); s.participant = p; Refresh(); }); Place((RectTransform)reset.transform, 0, 0, 0, 0, 30, 24, 230, 88);
            note = Label("Note", card, "", 18, Soft); note.alignment = TextAlignmentOptions.Center; Place(note.rectTransform, 0, 0, 1, 0, wide ? 460 : 30, 88, wide ? -280 : -30, wide ? 24 : 100); if (wide) Place(note.rectTransform, 0, 0, 1, 0, 460, 24, -280, 88);
#if UNITY_WEBGL && !UNITY_EDITOR
            var share = Button_("Share", card, wide ? "Copy link to these settings" : "Copy link", RowColor, Ink, 21, () => { s.Clamp(); ClassroomCopy(s.ToUrl(Application.absoluteURL)); note.text = "Link copied"; }); Place((RectTransform)share.transform, 0, 0, 0, 0, 240, 24, wide ? 530 : 380, 88);
            if (wide) Place(note.rectTransform, 0, 0, 1, 0, 540, 24, -280, 88);
#endif
            Refresh();
        }

        void Layout()
        {
            int n = list.childCount, per = wide ? Mathf.CeilToInt(n / 2f) : n; float gap = 7;
            for (int i = 0; i < n; i++)
            {
                var r = (RectTransform)list.GetChild(i); int col = wide ? i / per : 0, row = i % per; float w = wide ? 0.5f : 1;
                r.anchorMin = new Vector2(col * w, 1 - (row + 1f) / per); r.anchorMax = new Vector2((col + 1) * w, 1 - row / (float)per);
                r.offsetMin = new Vector2(gap, gap * 0.5f); r.offsetMax = new Vector2(-gap, -gap * 0.5f);
            }
        }

        void Add(string label, Func<string> show, Action<int> change, bool tens = false, Func<bool> enabled = null)
        {
            var r = Box(label, list, RowColor); var l = Label("Label", r, label, 22, Ink); Place(l.rectTransform, 0, 0, 0.42f, 1, 16, 0, 0, 0);
            var row = new Row { show = show, enabled = enabled }; var bs = new List<Button>();
            void B(string t, int step, float right, float width) { var b = Button_(t, r, t, Color.white, Blue, t.Length > 1 ? 19 : 30, () => { change(step); s.Clamp(); Refresh(); }); Place((RectTransform)b.transform, 1, 0, 1, 1, right - width, 5, right, -5); bs.Add(b); }
            var v = Label("Value", r, "", 22, Ink, FontStyles.Bold); v.alignment = TextAlignmentOptions.Center; v.enableAutoSizing = true; v.fontSizeMin = 13; v.fontSizeMax = 22;
            if (tens) { B("+10", 10, -5, 52); B("+", 1, -61, 52); }
            else B("+", 1, -5, 52);
            // the minus buttons sit just left of the value
            float valueRight = tens ? -118 : -62; Place(v.rectTransform, 0.42f, 0, 1, 1, tens ? 114 : 58, 0, valueRight, 0);
            void Left(string t, int step, float x) { var b = Button_(t, r, t, Color.white, Blue, t.Length > 1 ? 19 : 30, () => { change(step); s.Clamp(); Refresh(); }); Place((RectTransform)b.transform, 0.42f, 0, 0.42f, 1, x, 5, x + 52, -5); bs.Add(b); }
            if (tens) { Left("-10", -10, 0); Left("-", -1, 56); } else Left("-", -1, 0);
            row.value = v; row.buttons = bs.ToArray(); rows.Add(row);
        }

        void AddPair(string label, (string name, Func<bool> get, Action toggle) a, (string name, Func<bool> get, Action toggle) b, Func<bool> enabled)
        {
            var r = Box(label.Length > 0 ? label : "Types 2", list, RowColor); var l = Label("Label", r, label, 22, Ink); Place(l.rectTransform, 0, 0, 0.42f, 1, 16, 0, 0, 0);
            void T((string name, Func<bool> get, Action toggle) t, float x0, float x1)
            {
                var btn = Button_(t.name, r, "", Color.white, Blue, 21, () => { t.toggle(); Refresh(); }); Place((RectTransform)btn.transform, x0, 0, x1, 1, 2, 5, -4, -5);
                rows.Add(new Row { value = btn.GetComponentInChildren<TextMeshProUGUI>(), show = () => t.name + (t.get() ? ": on" : ": off"), enabled = enabled, buttons = new[] { btn } });
            }
            T(a, 0.42f, 0.71f); T(b, 0.71f, 1f);
        }

        void Refresh()
        {
            foreach (var r in rows)
            {
                r.value.text = r.show(); bool on = r.enabled == null || r.enabled(); r.value.alpha = on ? 1 : 0.35f;
                foreach (var b in r.buttons) b.interactable = on;
            }
            if (note) note.text = "";
        }

        // ---------- small helpers ----------
        static int Index<T>(IReadOnlyList<T> l, T v) { for (int i = 0; i < l.Count; i++) if (EqualityComparer<T>.Default.Equals(l[i], v)) return i; return 0; }
        static T Step<T>(IReadOnlyList<T> l, T v, int d) => l.Count == 0 ? v : l[((Index(l, v) + d) % l.Count + l.Count) % l.Count];
        static T Cycle<T>(T v, int d) where T : Enum { var a = (T[])Enum.GetValues(typeof(T)); return Step(a, v, d); }
        static string Pretty(string f) => System.IO.Path.GetFileNameWithoutExtension(f);
        static string Time(int sec) => sec < 60 ? sec + " s" : sec / 60 + " min";

        RectTransform Box(string n, Transform parent, Color c)
        {
            var g = new GameObject(n, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)); g.layer = canvas.gameObject.layer; g.transform.SetParent(parent, false);
            var i = g.GetComponent<Image>(); i.color = c; i.sprite = rounded; i.type = Image.Type.Sliced; i.pixelsPerUnitMultiplier = 2f; return (RectTransform)g.transform;
        }
        TextMeshProUGUI Label(string n, Transform parent, string text, float size, Color c, FontStyles style = FontStyles.Normal)
        {
            var g = new GameObject(n, typeof(RectTransform)); g.layer = canvas.gameObject.layer; g.transform.SetParent(parent, false); var t = g.AddComponent<TextMeshProUGUI>();
            t.font = font; t.text = text; t.fontSize = size; t.color = c; t.fontStyle = style; t.alignment = TextAlignmentOptions.MidlineLeft; t.raycastTarget = false; t.textWrappingMode = TextWrappingModes.NoWrap; return t;
        }
        Button Button_(string n, Transform parent, string text, Color back, Color ink, float size, Action click)
        {
            var r = Box(n, parent, Color.white); var b = r.gameObject.AddComponent<Button>(); var c = b.colors; c.normalColor = c.selectedColor = back; c.highlightedColor = Gold; c.pressedColor = Color.Lerp(Gold, Color.black, 0.2f);
            c.disabledColor = new Color(back.r, back.g, back.b, 0.35f); c.fadeDuration = 0.05f; b.colors = c; var nav = b.navigation; nav.mode = Navigation.Mode.None; b.navigation = nav; b.onClick.AddListener(() => click());
            var t = Label("Text", r, text, size, ink, FontStyles.Bold); t.alignment = TextAlignmentOptions.Center; Stretch(t.rectTransform, 2); return b;
        }
        static void Stretch(RectTransform r, float m) => Place(r, 0, 0, 1, 1, m, m, -m, -m);
        static void Place(RectTransform r, float ax, float ay, float bx, float by, float l, float b, float rt, float t) { r.anchorMin = new Vector2(ax, ay); r.anchorMax = new Vector2(bx, by); r.offsetMin = new Vector2(l, Mathf.Min(b, t)); r.offsetMax = new Vector2(rt, Mathf.Max(b, t)); if (ay != by) { r.offsetMin = new Vector2(l, b); r.offsetMax = new Vector2(rt, t); } }
    }
}
