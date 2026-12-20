using UnityEngine;

namespace MadnessChess
{
    /// <summary>Candle-style flicker for a light (menu scene). Intensity wanders around its starting value.</summary>
    [RequireComponent(typeof(Light))]
    public class LightFlicker : MonoBehaviour
    {
        [Range(0f, 1f)] public float Amount = 0.35f;
        public float Speed = 4f;
        [Tooltip("Chance per second of a short drop-out.")]
        public float DropoutChance = 0.15f;

        private Light lamp;
        private float baseIntensity;
        private float seed;
        private float dropUntil;

        private void Start()
        {
            lamp = GetComponent<Light>();
            baseIntensity = lamp.intensity;
            seed = Random.value * 100f;
        }

        private void Update()
        {
            if (Random.value < DropoutChance * Time.deltaTime) dropUntil = Time.time + Random.Range(0.05f, 0.18f);
            float n = Mathf.PerlinNoise(seed, Time.time * Speed) * 2f - 1f;
            float k = 1f + n * Amount;
            if (Time.time < dropUntil) k *= 0.2f;
            lamp.intensity = baseIntensity * Mathf.Max(0f, k);
        }
    }
}
