using MadnessChess.Core;
using UnityEngine;

namespace MadnessChess
{
    /// <summary>
    /// The on-board first-person camera.
    ///   Roam     - walk around the board at piece height (WASD + mouse, Shift to run).
    ///   Possess  - press F while looking at a piece to see through its eyes; you ride along when it moves.
    ///   Overview - press Tab for a high tactical view with a free mouse cursor.
    /// Hierarchy: Rig (position + yaw) -> Pivot (pitch) -> Camera (MadnessVisuals adds shake/roll here).
    /// Madness camera shots (MadnessCameraDirector) temporarily fly the rig to a cinematic view.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    public class FirstPersonRig : MonoBehaviour
    {
        public enum Mode { Roam, Possess, Overview }

        [Header("References (auto-filled by GameBootstrap)")]
        public Transform Pivot;
        public Camera Cam;

        [Header("Movement")]
        public float EyeHeight = 1.7f;
        public float MoveSpeed = 4.5f;
        public float SprintMultiplier = 2f;
        public float BodyRadius = 0.45f;
        [Tooltip("How far past the board edge you can walk (in squares). 1 = the frame.")]
        public float EdgeMarginSquares = 1f;

        [Header("Look")]
        public float LookSensitivity = 2f;
        public bool InvertY;
        public float MinPitch = -80f, MaxPitch = 85f;
        [Tooltip("Largest camera turn allowed in one frame (degrees). Stops jumps when the cursor gets locked.")]
        public float MaxLookPerFrame = 20f;

        [Header("Overview")]
        public float OverviewHeight = 16f;
        public float OverviewBack = 11f;
        public float TransitionSpeed = 6f;

        public Mode CurrentMode { get; private set; }
        public PieceView Possessed { get; private set; }
        /// <summary>False while menus are open.</summary>
        public bool InputEnabled { get; set; }
        public bool CursorLocked { get; private set; }
        /// <summary>Which side the player is looking from (affects start position and overview).</summary>
        public PieceColor ViewSide { get; private set; }
        /// <summary>Extra eye height while walking, set each frame from the madness camera tier.</summary>
        public float EyeHeightOffset { get; set; }
        /// <summary>True while a madness camera shot is playing (player input is ignored).</summary>
        public bool InCinematic { get; private set; }
        /// <summary>0 = normal view, 1 = fully on the cinematic shot.</summary>
        public float CinematicBlend { get; private set; }
        public float CinematicFov { get; private set; }

        private BoardView board;
        private float yaw, pitch;
        private Vector3 roamPosition;
        private Vector3 smoothPos;
        private Quaternion smoothRot;
        private float overviewYaw;
        private int ignoreLookFrames;
        private float ignoreLookUntil;
        private Vector3 cinePos;
        private Quaternion cineRot = Quaternion.identity;
        private float cineTarget, cineSeconds = 0.6f;

        /// <summary>Fly the camera to a fixed shot (position, rotation, field of view).</summary>
        public void BeginCinematic(Vector3 position, Quaternion rotation, float fov, float seconds)
        {
            cinePos = position;
            cineRot = rotation;
            CinematicFov = fov;
            cineSeconds = Mathf.Max(0.05f, seconds);
            cineTarget = 1f;
            InCinematic = true;
        }

        /// <summary>Fly back to the normal first-person view.</summary>
        public void EndCinematic(float seconds)
        {
            cineSeconds = Mathf.Max(0.05f, seconds);
            cineTarget = 0f;
        }

        private float CurrentEyeHeight()
        {
            float k = board != null ? board.Scale : 1f;
            return Mathf.Max(0.3f, EyeHeight + EyeHeightOffset) * k;
        }

        /// <summary>Blends the normal pose (already applied) toward the cinematic shot.</summary>
        private void ApplyCinematic(float dt)
        {
            if (!InCinematic) return;
            CinematicBlend = Mathf.MoveTowards(CinematicBlend, cineTarget, Time.unscaledDeltaTime / cineSeconds);
            if (CinematicBlend <= 0f && cineTarget <= 0f)
            {
                InCinematic = false;
                if (Possessed != null && CurrentMode == Mode.Possess) Possessed.SetHidden(true);
                IgnoreLookBriefly();
                return;
            }
            float e = Mathf.SmoothStep(0f, 1f, CinematicBlend);
            // Show the possessed piece while the camera is away from it.
            if (Possessed != null && CurrentMode == Mode.Possess)
            {
                bool hide = e < 0.25f;
                if (Possessed.Hidden != hide) Possessed.SetHidden(hide);
            }
            Vector3 normalPos = transform.position;
            Quaternion normalRot = transform.rotation * Pivot.localRotation;
            transform.position = Vector3.Lerp(normalPos, cinePos, e);
            transform.rotation = Quaternion.Slerp(normalRot, cineRot, e);
            Pivot.localRotation = Quaternion.identity;
        }

        public void Init(BoardView boardView, PieceColor side)
        {
            board = boardView;
            if (board != null) board.ViewRemoved -= OnViewRemoved;
            if (board != null) board.ViewRemoved += OnViewRemoved;
            InputEnabled = true;
            ResetToSide(side);
        }

        /// <summary>
        /// Stand on the frame at the middle of the board, between the two armies, looking across.
        /// Your own pieces are on your right. (Standing behind your back rank, the giant pieces block the view.)
        /// </summary>
        public void ResetToSide(PieceColor side)
        {
            ViewSide = side;
            Unpossess(false);
            CurrentMode = Mode.Roam;
            float x = board != null ? board.HalfExtent + board.SquareSize * 0.5f : 9f;
            float eye = CurrentEyeHeight();
            roamPosition = new Vector3(side == PieceColor.White ? -x : x, eye, 0f);
            if (board != null) roamPosition += board.transform.position;
            yaw = side == PieceColor.White ? 90f : 270f;
            overviewYaw = side == PieceColor.White ? 0f : 180f;
            pitch = 10f;
            IgnoreLookBriefly();
            smoothPos = roamPosition;
            smoothRot = Quaternion.Euler(0, yaw, 0);
            ApplyPose(smoothPos, yaw, pitch);
        }

        private void IgnoreLookBriefly()
        {
            ignoreLookFrames = 3;
            ignoreLookUntil = Time.unscaledTime + 0.25f;
        }

        public void SetCursorLocked(bool locked)
        {
            // Locking warps the mouse to the centre, which reads as a big mouse movement: skip a few frames.
            if (locked && !CursorLocked) IgnoreLookBriefly();
            CursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        public void Possess(PieceView view)
        {
            if (view == null) return;
            if (Possessed != null) Possessed.SetHidden(false);
            if (CurrentMode == Mode.Overview) SetCursorLocked(true);
            Possessed = view;
            Possessed.SetHidden(true);
            CurrentMode = Mode.Possess;
            yaw = view.transform.eulerAngles.y;
            pitch = 5f;
        }

        public void Unpossess(bool stepOut = true)
        {
            if (Possessed != null)
            {
                if (stepOut)
                {
                    // Step out just behind the piece.
                    Vector3 back = Quaternion.Euler(0, yaw, 0) * Vector3.back * (board != null ? board.SquareSize * 0.6f : 1.2f);
                    roamPosition = Possessed.transform.position + back;
                    roamPosition.y = (board != null ? board.transform.position.y : 0f) + CurrentEyeHeight();
                }
                Possessed.SetHidden(false);
            }
            Possessed = null;
            if (CurrentMode == Mode.Possess) CurrentMode = Mode.Roam;
        }

        public void ToggleOverview()
        {
            if (CurrentMode == Mode.Overview)
            {
                CurrentMode = Possessed != null ? Mode.Possess : Mode.Roam;
                if (Possessed != null) Possessed.SetHidden(true);
                SetCursorLocked(true);
            }
            else
            {
                if (Possessed != null) Possessed.SetHidden(false);
                CurrentMode = Mode.Overview;
                overviewYaw = ViewSide == PieceColor.White ? 0f : 180f;
                SetCursorLocked(false);
            }
        }

        private void OnViewRemoved(PieceView v)
        {
            if (v == Possessed)
            {
                Unpossess(true);
            }
        }

        private void Update()
        {
            if (Pivot == null) return;
            float dt = Time.deltaTime;
            bool control = InputEnabled && !InCinematic;

            if (ignoreLookFrames > 0 || Time.unscaledTime < ignoreLookUntil || InCinematic)
            {
                if (ignoreLookFrames > 0) ignoreLookFrames--;
                InputBridge.LookDelta(); // read and drop the jump
            }
            else if (control && CurrentMode != Mode.Overview && CursorLocked)
            {
                Vector2 look = Vector2.ClampMagnitude(InputBridge.LookDelta() * LookSensitivity, MaxLookPerFrame);
                yaw += look.x;
                pitch += InvertY ? look.y : -look.y;
                pitch = Mathf.Clamp(pitch, MinPitch, MaxPitch);
            }

            Vector3 targetPos;
            Quaternion targetRot;
            switch (CurrentMode)
            {
                case Mode.Possess:
                    if (Possessed == null) { CurrentMode = Mode.Roam; goto default; }
                    targetPos = Possessed.Eye.position;
                    targetRot = Quaternion.Euler(pitch, yaw, 0);
                    // Follow tightly so the camera rides along with move animations.
                    smoothPos = Vector3.Lerp(smoothPos, targetPos, 1f - Mathf.Exp(-18f * dt));
                    break;

                case Mode.Overview:
                    {
                        Vector3 c = board != null ? board.transform.position : Vector3.zero;
                        if (control)
                        {
                            if (InputBridge.Held(GameKey.Left)) overviewYaw += 60f * dt;
                            if (InputBridge.Held(GameKey.Right)) overviewYaw -= 60f * dt;
                        }
                        Quaternion orbit = Quaternion.Euler(0, overviewYaw, 0);
                        targetPos = c + orbit * new Vector3(0f, OverviewHeight, -OverviewBack);
                        targetRot = Quaternion.LookRotation(c - targetPos);
                        smoothPos = Vector3.Lerp(smoothPos, targetPos, 1f - Mathf.Exp(-TransitionSpeed * dt));
                        smoothRot = Quaternion.Slerp(smoothRot, targetRot, 1f - Mathf.Exp(-TransitionSpeed * dt));
                        transform.position = smoothPos;
                        transform.rotation = Quaternion.Euler(0, smoothRot.eulerAngles.y, 0);
                        Pivot.localRotation = Quaternion.Euler(smoothRot.eulerAngles.x, 0, 0);
                        ApplyCinematic(dt);
                        return;
                    }

                default:
                    if (control) MoveRoam(dt);
                    else roamPosition.y = (board != null ? board.transform.position.y : 0f) + CurrentEyeHeight();
                    targetPos = roamPosition;
                    targetRot = Quaternion.Euler(pitch, yaw, 0);
                    smoothPos = Vector3.Lerp(smoothPos, targetPos, 1f - Mathf.Exp(-TransitionSpeed * 2f * dt));
                    break;
            }

            smoothRot = targetRot;
            ApplyPose(smoothPos, yaw, pitch);
            ApplyCinematic(dt);
        }

        private void MoveRoam(float dt)
        {
            Vector2 input = InputBridge.MoveAxis();
            float speed = MoveSpeed * (InputBridge.Held(GameKey.Sprint) ? SprintMultiplier : 1f);
            if (board != null) speed *= board.Scale;
            Quaternion flatYaw = Quaternion.Euler(0, yaw, 0);
            Vector3 move = flatYaw * new Vector3(input.x, 0f, input.y) * speed * dt;
            Vector3 p = roamPosition + move;

            if (board != null)
            {
                // Stay on the board (plus the frame).
                Vector3 c = board.transform.position;
                float limit = board.HalfExtent + board.SquareSize * EdgeMarginSquares - BodyRadius;
                p.x = Mathf.Clamp(p.x, c.x - limit, c.x + limit);
                p.z = Mathf.Clamp(p.z, c.z - limit, c.z + limit);

                // Don't walk through pieces (simple circle push-out).
                float r = BodyRadius + 0.55f * board.Scale;
                for (int iter = 0; iter < 2; iter++)
                {
                    foreach (var v in board.Views)
                    {
                        if (v == null || v.Hidden) continue;
                        Vector3 d = p - v.transform.position;
                        d.y = 0f;
                        float dist = d.magnitude;
                        if (dist < r && dist > 0.0001f) p += d / dist * (r - dist);
                    }
                }
            }
            p.y = (board != null ? board.transform.position.y : 0f) + CurrentEyeHeight();
            roamPosition = p;
        }

        private void ApplyPose(Vector3 position, float yawDeg, float pitchDeg)
        {
            transform.position = position;
            transform.rotation = Quaternion.Euler(0, yawDeg, 0);
            if (Pivot != null) Pivot.localRotation = Quaternion.Euler(pitchDeg, 0, 0);
        }

        private void OnDestroy()
        {
            if (board != null) board.ViewRemoved -= OnViewRemoved;
        }
    }
}
