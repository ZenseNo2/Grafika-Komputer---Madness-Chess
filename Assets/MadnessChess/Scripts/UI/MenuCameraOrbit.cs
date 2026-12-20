using UnityEngine;

namespace MadnessChess
{
    /// <summary>Main menu camera: circles slowly around the pieces, with a little bob and breathing.</summary>
    [RequireComponent(typeof(Camera))]
    public class MenuCameraOrbit : MonoBehaviour
    {
        public Vector3 Target = new Vector3(0f, 1.3f, 0f);
        public float Radius = 9.5f;
        public float Height = 3.4f;
        [Tooltip("Orbit speed. Negative = the other way.")]
        public float DegreesPerSecond = 3.5f;
        public float StartAngle = 210f;
        public float Bob = 0.15f;
        public float FovBreathing = 1.5f;

        private float angle;
        private float baseFov;
        private Camera cam;

        private void Start()
        {
            angle = StartAngle;
            cam = GetComponent<Camera>();
            baseFov = cam.fieldOfView;
        }

        private void LateUpdate()
        {
            angle += DegreesPerSecond * Time.deltaTime;
            float a = angle * Mathf.Deg2Rad;
            Vector3 p = Target + new Vector3(Mathf.Sin(a) * Radius, Height + Mathf.Sin(Time.time * 0.4f) * Bob, Mathf.Cos(a) * Radius);
            transform.position = p;
            transform.rotation = Quaternion.LookRotation(Target - p);
            cam.fieldOfView = baseFov + Mathf.Sin(Time.time * 0.3f) * FovBreathing;
        }
    }
}
