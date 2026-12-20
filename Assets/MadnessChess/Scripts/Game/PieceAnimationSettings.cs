using UnityEngine;

namespace MadnessChess
{
    public enum CaptureStyle
    {
        /// <summary>The captured piece is knocked into the air, spins and falls through the board.</summary>
        Launch,
        /// <summary>The captured piece tips over and sinks into the board.</summary>
        Topple
    }

    /// <summary>
    /// Every number that shapes how the chess pieces move. Lives on the "Board" object.
    /// Distances are in metres for the default 2 m squares (they scale with Square Size).
    /// Change values while in Play mode to see them live (remember: Play-mode changes are not saved,
    /// right-click the component > Copy Component, stop, then Paste Component Values).
    /// </summary>
    public class PieceAnimationSettings : MonoBehaviour
    {
        [Header("Sanity (pieces only come alive as the mind slips)")]
        [Tooltip("Madness level (0-1) where pieces start to breathe and sway on their own. Below it they stand still. 0.4 = the Disturbed tier.")]
        [Range(0f, 1f)] public float IdleFrom = 0.4f;
        [Tooltip("Madness level (0-1) where moves are fully bouncy (squash, stretch, lean, wobble).")]
        [Range(0f, 1f)] public float FullyBouncyAt = 0.8f;
        [Tooltip("How much bounce moves keep while sane (0 = clean, heavy moves; 1 = always bouncy).")]
        [Range(0f, 1f)] public float SaneBounce = 0.08f;
        [Tooltip("Capture style while sane. The Captures style below takes over once the pieces are fully bouncy.")]
        public CaptureStyle SaneCapture = CaptureStyle.Topple;

        [Header("Idle (pieces breathe while waiting)")]
        public bool IdleMotion = true;
        [Tooltip("Up/down bob in metres.")]
        public float IdleBob = 0.035f;
        [Tooltip("Bobs per second.")]
        public float IdleSpeed = 0.45f;
        [Tooltip("Gentle rocking in degrees.")]
        public float IdleSway = 1.2f;

        [Header("Hover and selection")]
        [Tooltip("How high a piece rises when you look at it (only pieces you can move).")]
        public float HoverLift = 0.25f;
        public float HoverScale = 1.05f;
        [Tooltip("How much the piece brightens when you look at it.")]
        [Range(0f, 1f)] public float HoverGlow = 0.2f;
        [Tooltip("How high the selected piece floats.")]
        public float SelectedLift = 0.6f;
        public float SelectedBob = 0.08f;
        public float SelectedBobSpeed = 1.4f;
        [Tooltip("How fast pieces react to hover/selection (higher = snappier).")]
        public float ResponseSpeed = 10f;

        [Header("Moving")]
        [Tooltip("Speed along the path over time (x = time 0..1, y = progress 0..1).")]
        public AnimationCurve MoveEase = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [Tooltip("Height of the hop over time (x = time 0..1, y = 0..1, multiplied by Hop Height).")]
        public AnimationCurve HopShape = new AnimationCurve(new Keyframe(0f, 0f, 0f, 3.5f), new Keyframe(0.5f, 1f, 0f, 0f), new Keyframe(1f, 0f, -3.5f, 0f));
        [Tooltip("Hop height for normal moves (metres).")]
        public float HopHeight = 0.35f;
        [Tooltip("Hop height for knights, which jump over pieces (metres).")]
        public float KnightHopHeight = 2.2f;
        [Tooltip("Crouch before jumping (seconds). 0 = no anticipation.")]
        public float AnticipationSeconds = 0.12f;
        [Tooltip("How much the piece squashes down before take-off and on landing.")]
        [Range(0f, 0.6f)] public float Squash = 0.2f;
        [Tooltip("How much the piece stretches up in the air.")]
        [Range(0f, 0.6f)] public float Stretch = 0.12f;
        [Tooltip("Forward lean while travelling (degrees).")]
        public float LeanIntoMove = 9f;
        [Tooltip("How much the piece wobbles after landing (0 = stops dead, 1 = jelly).")]
        [Range(0f, 1f)] public float LandingWobble = 0.65f;

        [Header("Captures")]
        public CaptureStyle Capture = CaptureStyle.Launch;
        [Tooltip("Launch: sideways speed the captured piece is knocked away with.")]
        public float LaunchSpeed = 5f;
        [Tooltip("Launch: upward speed.")]
        public float LaunchUpSpeed = 7f;
        [Tooltip("Launch: spin in degrees per second.")]
        public float LaunchSpin = 480f;
        [Tooltip("Launch: seconds before the piece disappears.")]
        public float LaunchSeconds = 1.3f;
        [Tooltip("Camera shake when something is captured (0 = none).")]
        [Range(0f, 2f)] public float CaptureShake = 0.45f;

        [Header("Check")]
        [Tooltip("The king in check trembles (degrees).")]
        public float CheckTremble = 3f;

        [Header("Madness")]
        [Tooltip("Madness level (0-1) where pieces start twitching on their own.")]
        [Range(0f, 1f)] public float TwitchFrom = 0.55f;
        [Tooltip("Twitches per second per piece at full madness.")]
        public float TwitchRate = 0.25f;
        [Tooltip("Size of a twitch (degrees).")]
        public float TwitchAngle = 14f;

        /// <summary>0 below IdleFrom, rising to 1 a little above it: how much idle breathing to show.</summary>
        public float IdleAmount(float madness)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(IdleFrom, Mathf.Min(1f, IdleFrom + 0.12f), madness));
        }

        /// <summary>How bouncy moves are at this madness level (SaneBounce .. 1).</summary>
        public float Bounce(float madness)
        {
            float t = Mathf.InverseLerp(IdleFrom, Mathf.Max(IdleFrom + 0.01f, FullyBouncyAt), madness);
            return Mathf.Lerp(SaneBounce, 1f, Mathf.SmoothStep(0f, 1f, t));
        }

        /// <summary>Capture style for this madness level.</summary>
        public CaptureStyle CaptureFor(float madness)
        {
            return Bounce(madness) > 0.6f ? Capture : SaneCapture;
        }

        /// <summary>Evaluates a curve, falling back to smoothstep if the curve is empty.</summary>
        public static float Eval(AnimationCurve c, float t, bool hop)
        {
            if (c != null && c.length > 0) return c.Evaluate(t);
            return hop ? Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) : Mathf.SmoothStep(0f, 1f, t);
        }
    }
}
