using System.IO;
using UnityEngine;
using UnityEngine.Video;

namespace ClassroomVR
{
    /// A student who can cough, stretch, or have a phone or laptop that distracts.
    public class Classmate : MonoBehaviour
    {
        public Animator animator;
        public AudioSource source;
        public AudioClip coughSound, phoneSound;
        public float coughSeconds = 2f, stretchSeconds = 3f;
        public VideoPlayer laptop; // only one student has one; it is silent, as in the original
        public string laptopFile = "laptop.mp4";

        public bool HasLaptop => laptop;

        void Start()
        {
            if (!laptop) return;
            laptop.source = VideoSource.Url; laptop.url = Path.Combine(Application.streamingAssetsPath, "Classroom", laptopFile).Replace('\\', '/'); laptop.Prepare();
            laptop.prepareCompleted += Rest; laptop.loopPointReached += Rest;
        }
        static void Rest(VideoPlayer v) { v.time = 0; v.Play(); v.Pause(); } // shows the first picture

        /// Starts the distraction and returns how long it lasts, in seconds.
        public float Play(Distraction kind, float volume)
        {
            source.volume = volume;
            switch (kind)
            {
                case Distraction.Cough: source.PlayOneShot(coughSound); animator.Play("Cough", 0, 0f); return coughSeconds;
                case Distraction.Stretch: animator.Play("Stretch", 0, 0f); return stretchSeconds;
                case Distraction.Phone: source.PlayOneShot(phoneSound); return phoneSound.length;
                default:
                    if (!laptop) return 0;
                    laptop.time = 0; laptop.Play(); return (float)laptop.length;
            }
        }

        public void Silence() { source.Stop(); if (laptop && laptop.isPlaying) laptop.Pause(); }
    }
}
