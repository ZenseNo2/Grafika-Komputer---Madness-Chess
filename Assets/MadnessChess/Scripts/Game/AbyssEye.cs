using UnityEngine;

namespace MadnessChess
{
    /// <summary>
    /// The giant eye at the bottom of the abyss. Its iris follows the player's camera, it blinks
    /// now and then, and it looks around nervously as madness rises. Visual only.
    /// </summary>
    public class AbyssEye : MonoBehaviour
    {
        [Tooltip("The iris quad (moves inside the eye).")]
        public Transform Iris;
        [Tooltip("How far the iris can move, as a fraction of the eye's size (x across, y up the eye).")]
        public Vector2 LookRange = new Vector2(0.17f, 0.06f);
        [Tooltip("Seconds between blinks (random in this range).")]
        public Vector2 BlinkEvery = new Vector2(5f, 13f);
        public float BlinkTime = 0.22f;
        [Tooltip("How fast the iris follows.")]
        public float Follow = 3f;

        [System.NonSerialized] public BoardView Board;

        private Vector3 irisRest, irisScale;
        private Vector3 baseScale;
        private float nextBlink, blinkStart = -10f;
        private Vector2 look;

        private void Start()
        {
            if (Iris != null) { irisRest = Iris.localPosition; irisScale = Iris.localScale; }
            baseScale = transform.localScale;
            nextBlink = Time.time + Random.Range(BlinkEvery.x, BlinkEvery.y);
        }

        private void Update()
        {
            float m = Board != null ? Mathf.Clamp01(Board.MadnessLevel) : 0f;
            Camera cam = Camera.main;

            // Look at the camera, with nervous darting at high madness.
            Vector2 target = Vector2.zero;
            if (cam != null)
            {
                Vector3 local = transform.InverseTransformPoint(cam.transform.position);
                var flat = new Vector2(local.x, local.z);
                float depth = Mathf.Max(1f, Mathf.Abs(local.y));
                target = flat / (depth * 0.35f);
                target = Vector2.ClampMagnitude(target, 1f);
            }
            if (m > 0.4f)
            {
                float t = Time.time * (2f + m * 6f);
                target += new Vector2(Mathf.PerlinNoise(t, 0.3f) - 0.5f, Mathf.PerlinNoise(0.7f, t) - 0.5f) * (m - 0.4f) * 1.6f;
            }
            look = Vector2.Lerp(look, Vector2.ClampMagnitude(target, 1f), 1f - Mathf.Exp(-Follow * Time.deltaTime));
            if (Iris != null)
            {
                Iris.localPosition = irisRest + new Vector3(look.x * LookRange.x, 0f, look.y * LookRange.y);
                float dilate = 1f + m * 0.25f;
                Iris.localScale = new Vector3(irisScale.x * dilate, irisScale.y, irisScale.z * dilate);
            }

            // Blink (faster and more often when mad).
            if (Time.time >= nextBlink)
            {
                blinkStart = Time.time;
                nextBlink = Time.time + Random.Range(BlinkEvery.x, BlinkEvery.y) * Mathf.Lerp(1f, 0.35f, m);
            }
            float bt = (Time.time - blinkStart) / Mathf.Max(0.05f, BlinkTime);
            float open = bt >= 1f ? 1f : Mathf.Abs(bt * 2f - 1f);
            transform.localScale = new Vector3(baseScale.x, baseScale.y, baseScale.z * Mathf.Max(0.03f, open));
        }
    }
}
