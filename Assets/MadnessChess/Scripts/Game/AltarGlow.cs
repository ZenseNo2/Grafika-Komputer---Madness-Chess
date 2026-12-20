using UnityEngine;

namespace MadnessChess
{
    /// <summary>
    /// Marks a glowing part of the altar (runes, flames, the eye, particles). The Board View makes
    /// it breathe, flicker and flare with the madness meter, and fade out during a blackout so the
    /// madness effects look exactly as before. It never changes the madness itself.
    /// </summary>
    [DisallowMultipleComponent]
    public class AltarGlow : MonoBehaviour
    {
        [Tooltip("How much this part breathes (x the board's Glow Pulse).")]
        public float Pulse = 1f;
        [Tooltip("Breathing speed.")]
        public float Speed = 1f;
        [Tooltip("Candle-like flicker, 0..1.")]
        [Range(0f, 1f)] public float Flicker = 0f;
        [Tooltip("How much it flares with madness (x the board's Madness Glow Boost).")]
        public float Madness = 1f;
        [Tooltip("How much of it stays visible in a blackout (0 = goes fully dark).")]
        [Range(0f, 1f)] public float BlackoutKeep = 0.05f;

        [Tooltip("Use Tint instead of the material's colour (lets parts share one material).")]
        public bool UseTint;
        public Color Tint = Color.white;
    }
}
