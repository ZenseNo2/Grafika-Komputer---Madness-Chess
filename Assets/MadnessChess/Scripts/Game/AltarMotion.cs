using UnityEngine;

namespace MadnessChess
{
    /// <summary>Slow spin, sway or bob for altar decorations (ritual circles, chains, obelisk fires). Visual only.</summary>
    public class AltarMotion : MonoBehaviour
    {
        [Tooltip("Degrees per second around local Y.")]
        public float Spin = 0f;
        [Tooltip("Swing in degrees around local X.")]
        public float Sway = 0f;
        public float SwaySpeed = 0.5f;
        [Tooltip("Up and down, in metres.")]
        public float Bob = 0f;
        public float BobSpeed = 1f;
        [Tooltip("How much faster everything moves at full madness.")]
        public float MadnessSpeedUp = 3f;

        [System.NonSerialized] public BoardView Board;

        private Vector3 restPos;
        private Quaternion restRot;
        private float phase, spinAngle, clock;

        private void Start()
        {
            restPos = transform.localPosition;
            restRot = transform.localRotation;
            phase = Random.value * 10f;
        }

        private void Update()
        {
            float m = Board != null ? Mathf.Clamp01(Board.MadnessLevel) : 0f;
            float speed = 1f + m * MadnessSpeedUp;
            clock += Time.deltaTime * speed;
            spinAngle += Spin * speed * Time.deltaTime;
            float sway = Mathf.Sin(clock * SwaySpeed * Mathf.PI * 2f + phase) * Sway;
            transform.localRotation = restRot * Quaternion.Euler(sway, spinAngle, 0f);
            transform.localPosition = restPos + Vector3.up * (Mathf.Sin(clock * BobSpeed * Mathf.PI * 2f + phase) * Bob);
        }
    }
}
