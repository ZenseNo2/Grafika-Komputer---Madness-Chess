using System;
using System.Collections.Generic;
using MadnessChess.Core;
using UnityEngine;

namespace MadnessChess
{
    /// <summary>How the first-person camera behaves at one sanity tier.</summary>
    [Serializable]
    public class MadnessCameraTier
    {
        public string Name = "Tier";
        [Tooltip("Field of view at this tier (degrees). Wider feels more unhinged.")]
        [Range(30f, 120f)] public float FieldOfView = 70f;
        [Tooltip("Metres added to the eye height while walking (negative = lower, more oppressive).")]
        public float EyeHeightOffset;
        [Tooltip("Fixed sideways tilt (Dutch angle), degrees.")]
        public float DutchTilt;
        [Tooltip("Slow drifting roll, degrees.")]
        public float Roll;
        [Tooltip("Slow drifting yaw/pitch sway, degrees.")]
        public float Sway;
        [Tooltip("FOV 'breathing' in and out, degrees.")]
        public float FovBreathing;
        [Tooltip("Constant camera shake, 0-1.")]
        [Range(0f, 1f)] public float Shake;

        public static MadnessCameraTier Lerp(MadnessCameraTier a, MadnessCameraTier b, float t)
        {
            return new MadnessCameraTier
            {
                Name = t < 0.5f ? a.Name : b.Name,
                FieldOfView = Mathf.Lerp(a.FieldOfView, b.FieldOfView, t),
                EyeHeightOffset = Mathf.Lerp(a.EyeHeightOffset, b.EyeHeightOffset, t),
                DutchTilt = Mathf.Lerp(a.DutchTilt, b.DutchTilt, t),
                Roll = Mathf.Lerp(a.Roll, b.Roll, t),
                Sway = Mathf.Lerp(a.Sway, b.Sway, t),
                FovBreathing = Mathf.Lerp(a.FovBreathing, b.FovBreathing, t),
                Shake = Mathf.Lerp(a.Shake, b.Shake, t)
            };
        }
    }

    /// <summary>
    /// Camera direction for madness:
    ///  - Tiers: one camera setup per sanity tier (Lucid ... MADNESS), blended smoothly.
    ///  - Event shots: when a madness event fires, the camera flies to a dramatic view of it.
    ///    Each event has a "Shot" object under "Madness Camera Shots" in the Hierarchy:
    ///    Auto Frame = the camera frames the affected squares by itself;
    ///    Use This Object = the camera flies exactly to where you placed that object
    ///    (tip: frame the view in the Scene window, select the shot, then GameObject > Align With View).
    /// </summary>
    public class MadnessCameraDirector : MonoBehaviour
    {
        [Header("Camera per sanity tier (Lucid, Uneasy, Disturbed, Unhinged, MADNESS)")]
        public MadnessCameraTier[] Tiers = DefaultTiers();
        [Tooltip("Blend smoothly between tiers as the meter moves (off = jump at each tier).")]
        public bool BlendTiers = true;

        [Header("Event shots")]
        public bool EventShotsEnabled = true;
        [Tooltip("Seconds to fly to a shot (and back).")]
        public float FlySeconds = 0.6f;
        [Tooltip("Auto Frame: height of the camera above the affected squares (metres).")]
        public float AutoFrameHeight = 8f;
        [Tooltip("Auto Frame: horizontal distance from the affected squares (metres).")]
        public float AutoFrameDistance = 8f;
        [Tooltip("Parent of the shot objects (filled by Tools > Madness Chess > Build Camera Shots).")]
        public Transform ShotsRoot;

        [Header("References (auto-filled)")]
        public FirstPersonRig Rig;
        public BoardView View;

        private MadnessCameraShot activeShot;

        public static MadnessCameraTier[] DefaultTiers()
        {
            return new[]
            {
                new MadnessCameraTier { Name = "Lucid", FieldOfView = 70f },
                new MadnessCameraTier { Name = "Uneasy", FieldOfView = 72f, EyeHeightOffset = -0.05f, Roll = 1.5f, Sway = 0.4f, FovBreathing = 1.5f },
                new MadnessCameraTier { Name = "Disturbed", FieldOfView = 75f, EyeHeightOffset = -0.15f, DutchTilt = 2f, Roll = 3f, Sway = 0.8f, FovBreathing = 3f, Shake = 0.04f },
                new MadnessCameraTier { Name = "Unhinged", FieldOfView = 80f, EyeHeightOffset = -0.3f, DutchTilt = 4f, Roll = 5f, Sway = 1.2f, FovBreathing = 5f, Shake = 0.1f },
                new MadnessCameraTier { Name = "MADNESS", FieldOfView = 88f, EyeHeightOffset = -0.5f, DutchTilt = 7f, Roll = 8f, Sway = 2f, FovBreathing = 8f, Shake = 0.22f }
            };
        }

        /// <summary>Camera setup for a madness level 0..1.</summary>
        public MadnessCameraTier Evaluate(float madness01)
        {
            if (Tiers == null || Tiers.Length == 0) return new MadnessCameraTier();
            int n = Tiers.Length;
            float m = Mathf.Clamp01(madness01);
            if (!BlendTiers || n == 1) return Tiers[Mathf.Clamp(Mathf.FloorToInt(m * n), 0, n - 1)];
            float x = m * (n - 1);
            int i = Mathf.Min(Mathf.FloorToInt(x), n - 2);
            return MadnessCameraTier.Lerp(Tiers[i], Tiers[i + 1], x - i);
        }

        public MadnessCameraShot FindShot(string eventId)
        {
            if (ShotsRoot == null) return null;
            foreach (var s in ShotsRoot.GetComponentsInChildren<MadnessCameraShot>(true))
                if (s.EventId == eventId) return s;
            return null;
        }

        /// <summary>Starts flying to the shot for this event. Returns false if the event has no shot.</summary>
        public bool BeginShot(MadnessOutcome o, out float holdSeconds)
        {
            holdSeconds = 0f;
            if (!EventShotsEnabled || Rig == null || o == null) return false;
            MadnessCameraShot shot = FindShot(o.EventId);
            ShotMode mode = shot != null ? shot.Mode : (o.ChangesBoard ? ShotMode.AutoFrame : ShotMode.Off);
            if (mode == ShotMode.Off) return false;

            Vector3 pos;
            Quaternion rot;
            if (mode == ShotMode.UseThisObject && shot != null)
            {
                pos = shot.transform.position;
                rot = shot.transform.rotation;
            }
            else AutoFrame(o, out pos, out rot);

            float fov = shot != null ? shot.FieldOfView : 60f;
            holdSeconds = shot != null ? shot.HoldSeconds : 1.2f;
            activeShot = shot;
            Rig.BeginCinematic(pos, rot, fov, FlySeconds);
            return true;
        }

        public void EndShot()
        {
            activeShot = null;
            if (Rig != null) Rig.EndCinematic(FlySeconds);
        }

        private void AutoFrame(MadnessOutcome o, out Vector3 pos, out Quaternion rot)
        {
            Vector3 center = View != null ? View.transform.position : Vector3.zero;
            float spread = 0f;
            if (View != null && o.Squares.Count > 0)
            {
                Vector3 sum = Vector3.zero;
                foreach (int s in o.Squares) sum += View.SquareToWorld(s);
                center = sum / o.Squares.Count;
                foreach (int s in o.Squares) spread = Mathf.Max(spread, Vector3.Distance(center, View.SquareToWorld(s)));
            }
            else spread = View != null ? View.HalfExtent : 8f;

            // Look at the action from roughly where the player already is, so it doesn't disorient.
            Vector3 from = Rig.Cam != null ? Rig.Cam.transform.position : center + Vector3.back * 10f;
            Vector3 dir = center - from;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) dir = Vector3.forward;
            dir.Normalize();

            float scale = View != null ? View.Scale : 1f;
            float dist = AutoFrameDistance * scale + spread * 0.8f;
            float height = AutoFrameHeight * scale + spread * 0.5f;
            pos = center - dir * dist + Vector3.up * height;
            rot = Quaternion.LookRotation(center + Vector3.up * 0.8f * scale - pos);
        }
    }
}
