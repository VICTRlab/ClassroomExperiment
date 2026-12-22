using System.Collections.Generic;
using UXF;

namespace ClassroomVR
{
    /// One row per sample: head pose, screen measures and what is being looked at.
    public class LessonTracker : Tracker
    {
        public LessonSession lesson;
        public override string MeasurementDescriptor => "lesson";
        public override IEnumerable<string> CustomHeader => new[] { "phase", "video_time", "pos_x", "pos_y", "pos_z", "rot_x", "rot_y", "rot_z",
            "screen_angle_vertical", "screen_angle_horizontal", "screen_percent_visible", "laptop_percent_visible", "gaze_target" };

        protected override UXFDataRow GetCurrentValues()
        {
            var h = lesson.rig.head; var p = h.position; var r = h.eulerAngles; var a = lesson.screen.LookAngles(h);
            return new UXFDataRow {
                ("phase", lesson.CurrentPhase.ToString()), ("video_time", lesson.VideoTime.ToString("F3", System.Globalization.CultureInfo.InvariantCulture)),
                ("pos_x", p.x), ("pos_y", p.y), ("pos_z", p.z), ("rot_x", r.x), ("rot_y", r.y), ("rot_z", r.z),
                ("screen_angle_vertical", a.x), ("screen_angle_horizontal", a.y),
                ("screen_percent_visible", lesson.screen.PercentVisible(h, 90, 90)), ("laptop_percent_visible", lesson.laptopScreen.PercentVisible(h, 90, 90)),
                ("gaze_target", lesson.Gazed ? lesson.Gazed.id : "") };
        }
    }
}
