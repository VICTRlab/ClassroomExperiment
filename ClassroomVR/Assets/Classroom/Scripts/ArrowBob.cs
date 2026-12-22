using UnityEngine;

namespace ClassroomVR
{
    /// Slow up and down movement of the arrow above the seat, as in the original scene.
    public class ArrowBob : MonoBehaviour
    {
        public float period = 5, height = 0.25f; Vector3 rest;
        void Awake() => rest = transform.position;
        void Update() => transform.position = rest + Vector3.up * (height * Mathf.Sin(Time.time / period * Mathf.PI * 2));
    }
}
