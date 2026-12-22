using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Text;
using UnityEngine;

namespace ClassroomVR
{
    public enum DistractionMode { None, Scripted, Random }
    public enum StartPlace { Hallway, Seated }
    public enum AvatarChoice { None, Man, Woman }

    /// Everything the researcher can choose in the menu. Every public field can also be set in the web page's
    /// address, for example ?participant=12&distractions=Random&seed=4&autostart=true
    [Serializable]
    public class LessonSettings
    {
        const string Key = "lessonSettings";

        public int participant = 1;
        public string video = "";          // file name; empty = the first one available
        public int lessonSeconds = 0;      // 0 = play the whole video
        public StartPlace start = StartPlace.Hallway;
        public AvatarChoice avatar = AvatarChoice.Man;
        public DistractionMode distractions = DistractionMode.Scripted;
        public string cueFile = "";
        public bool cough = true, stretch = true, phone = true, laptop = true;
        public int minGap = 1, maxGap = 10; // seconds between random distractions, as in the original scene
        public int seed = 1;
        public int lessonVolume = 100, distractionVolume = 100;
        public bool classmates = true;
        public int trackingHz = 30;        // 0 = every frame
        [NonSerialized] public bool autostart;

        public static LessonSettings Load(string url)
        {
            var s = new LessonSettings();
            try { JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Key, "{}"), s); } catch (ArgumentException) { }
            s.ApplyUrl(url); s.Clamp(); return s;
        }

        public void Save() { PlayerPrefs.SetString(Key, JsonUtility.ToJson(this)); PlayerPrefs.Save(); }

        public void Clamp()
        {
            participant = Mathf.Clamp(participant, 1, 9999); lessonSeconds = Mathf.Clamp(lessonSeconds, 0, 3600);
            minGap = Mathf.Clamp(minGap, 1, 120); maxGap = Mathf.Clamp(maxGap, minGap, 240); seed = Mathf.Clamp(seed, 1, 9999);
            lessonVolume = Mathf.Clamp(lessonVolume, 0, 100); distractionVolume = Mathf.Clamp(distractionVolume, 0, 100);
            trackingHz = Mathf.Clamp(trackingHz, 0, 90);
        }

        static FieldInfo[] Fields => typeof(LessonSettings).GetFields(BindingFlags.Public | BindingFlags.Instance);

        public void ApplyUrl(string url)
        {
            int q = string.IsNullOrEmpty(url) ? -1 : url.IndexOf('?'); if (q < 0) return;
            foreach (var pair in url.Substring(q + 1).Split('#')[0].Split('&'))
            {
                int e = pair.IndexOf('='); if (e < 1) continue;
                string value = Uri.UnescapeDataString(pair.Substring(e + 1).Replace('+', ' '));
                foreach (var f in Fields)
                    if (string.Equals(f.Name, pair.Substring(0, e), StringComparison.OrdinalIgnoreCase)) TrySet(f, value);
            }
        }

        void TrySet(FieldInfo f, string v)
        {
            if (f.FieldType == typeof(string)) f.SetValue(this, v);
            else if (f.FieldType == typeof(int)) { if (int.TryParse(v, NumberStyles.Integer, CultureInfo.InvariantCulture, out int i)) f.SetValue(this, i); }
            else if (f.FieldType == typeof(bool)) f.SetValue(this, v == "1" || v.Equals("true", StringComparison.OrdinalIgnoreCase));
            else if (f.FieldType.IsEnum) { try { f.SetValue(this, Enum.Parse(f.FieldType, v, true)); } catch (ArgumentException) { } }
        }

        /// Address that opens the page with these settings. The participant number is left out on purpose.
        public string ToUrl(string pageUrl)
        {
            var b = new StringBuilder(pageUrl.Split('?', '#')[0]); char sep = '?';
            foreach (var f in Fields)
            {
                if (f.Name == nameof(participant) || f.Name == nameof(autostart)) continue;
                b.Append(sep).Append(f.Name).Append('=').Append(Uri.EscapeDataString(Convert.ToString(f.GetValue(this), CultureInfo.InvariantCulture))); sep = '&';
            }
            return b.ToString();
        }

        public Dictionary<string, object> ToDictionary()
        {
            var d = new Dictionary<string, object>();
            foreach (var f in Fields) { var v = f.GetValue(this); d[f.Name] = v is Enum ? v.ToString() : v; }
            return d;
        }
    }
}
