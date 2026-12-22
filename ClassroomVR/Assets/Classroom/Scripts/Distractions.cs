using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace ClassroomVR
{
    public enum Distraction { Cough, Stretch, Phone, Laptop }

    public struct DistractionCue { public double time; public int agent; public Distraction kind; }

    /// Builds the list of distractions for a lesson, from a cue file or from a seeded random generator.
    public static class DistractionPlan
    {
        /// Cue files keep the original format, one per line: "00:00:15 3 cough" (time, student, type).
        public static List<DistractionCue> Parse(string text, List<string> problems = null)
        {
            var list = new List<DistractionCue>();
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim().Trim('\uFEFF'); if (line.Length == 0 || line[0] == '#') continue;
                var c = line.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                if (c.Length == 3 && TimeSpan.TryParse(c[0], CultureInfo.InvariantCulture, out var t) && int.TryParse(c[1], out int agent) && agent >= 0
                    && Enum.TryParse(c[2], true, out Distraction kind) && Enum.IsDefined(typeof(Distraction), kind))
                    list.Add(new DistractionCue { time = t.TotalSeconds, agent = agent, kind = kind });
                else problems?.Add(line);
            }
            list.Sort((a, b) => a.time.CompareTo(b.time)); return list;
        }

        /// The same seed always gives the same distractions at the same times.
        public static List<DistractionCue> Generate(double length, float minGap, float maxGap, int seed, IList<Distraction> kinds, int agents)
        {
            var list = new List<DistractionCue>(); if (kinds.Count == 0 || agents == 0) return list;
            var r = new System.Random(seed); double Gap() => minGap + r.NextDouble() * (maxGap - minGap);
            for (double t = Gap(); t < length; t += Gap()) list.Add(new DistractionCue { time = t, agent = r.Next(agents), kind = kinds[r.Next(kinds.Count)] });
            return list;
        }

        /// Marker codes the lab's BIOPAC script used for each event.
        public static string Marker(Distraction d) => d switch { Distraction.Cough => "01", Distraction.Stretch => "02", Distraction.Phone => "03", _ => "04" };
    }
}
