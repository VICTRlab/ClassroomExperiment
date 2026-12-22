using UnityEngine;

namespace ClassroomVR
{
    /// Something whose looking time is recorded: the lesson screen, a classmate or the laptop.
    public class GazeTarget : MonoBehaviour
    {
        public string id;
        public Collider area;
        [Tooltip("Metres subtracted from the distance, so a small object just behind a person's outline still counts.")]
        public float priority;
        [System.NonSerialized] public float seconds;
        [System.NonSerialized] public int looks;
    }
}
