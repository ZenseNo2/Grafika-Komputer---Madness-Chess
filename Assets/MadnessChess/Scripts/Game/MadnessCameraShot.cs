using UnityEngine;

namespace MadnessChess
{
    public enum ShotMode
    {
        /// <summary>No camera move for this event.</summary>
        Off,
        /// <summary>The camera frames the squares the event changed (no setup needed).</summary>
        AutoFrame,
        /// <summary>The camera flies to this object's position and rotation.</summary>
        UseThisObject
    }

    /// <summary>
    /// One madness event's camera shot. Lives under "Madness Camera Shots" in the Hierarchy.
    /// To place it by eye: move the Scene view to the angle you want, select this object,
    /// then GameObject > Align With View, and set Mode to Use This Object.
    /// </summary>
    public class MadnessCameraShot : MonoBehaviour
    {
        [Tooltip("Which madness event this shot is for (e.g. teleport, swap, sinkhole).")]
        public string EventId = "";
        public ShotMode Mode = ShotMode.AutoFrame;
        [Range(20f, 110f)] public float FieldOfView = 60f;
        [Tooltip("Seconds the camera stays on the shot after the event animation.")]
        public float HoldSeconds = 1.2f;

        private void OnDrawGizmos()
        {
            Gizmos.color = Mode == ShotMode.UseThisObject ? new Color(1f, 0.3f, 0.4f, 0.9f) : new Color(1f, 1f, 1f, 0.25f);
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawFrustum(Vector3.zero, FieldOfView, 3f, 0.2f, 16f / 9f);
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
