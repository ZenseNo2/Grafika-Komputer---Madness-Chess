using System.Collections.Generic;
using MadnessChess.Core;
using UnityEngine;

namespace MadnessChess
{
    /// <summary>
    /// The 3D object for one chess piece.
    ///   Piece (this)  - position on the board + facing
    ///   └ Anim        - procedural life: idle breathing, hover lift, squash &amp; stretch, check tremble, twitches
    ///     └ Model     - move/capture animations (scale, topple) and the mesh itself
    ///   └ Eye         - where the camera sits when you possess the piece (kept steady, not animated)
    /// Tune the motion on the Board object's PieceAnimationSettings component.
    /// </summary>
    public class PieceView : MonoBehaviour
    {
        public int PieceId;
        public PieceType Type;
        public PieceColor Side;
        public int Square = -1;

        /// <summary>Facing when not staring: white looks toward +Z (black's side).</summary>
        public float BaseYaw;
        /// <summary>0..1, set by MadnessVisuals: pieces slowly turn to watch the camera.</summary>
        [HideInInspector] public float StareWeight;
        [HideInInspector] public Vector3 StareTarget;

        // Set every frame by BoardView.
        [System.NonSerialized] public PieceAnimationSettings Anim;
        [System.NonSerialized] public bool AnimHover, AnimSelected, AnimCheck;
        [System.NonSerialized] public float AnimScale = 1f;
        [System.NonSerialized] public float MadnessLevel;

        public Transform Eye { get; private set; }
        public Transform AnimRoot { get; private set; }
        public Transform ModelRoot { get; private set; }
        public float Height { get; private set; }
        public bool Hidden { get; private set; }
        public bool Disguised { get { return disguise != null; } }

        private GameObject model;
        private GameObject disguise;
        private CapsuleCollider body;
        private readonly List<Material> materials = new List<Material>();
        private readonly List<Color> baseColors = new List<Color>();
        private Color tintColor = Color.white;
        private float tintAmount;
        private float flashAmount;
        private Color flashColor;
        private float glow, glowShown = -1f;

        // procedural animation state
        private float phase;
        private float lift, hoverScale = 1f;
        private float squash, squashVel, squashTarget;
        private bool squashDriven;
        private float lean, leanTarget;
        private Vector3 leanAxis = Vector3.right;
        private float twitchLeft;
        private Vector3 twitchAxis;
        private const float TwitchDuration = 0.16f;

        public void Setup(Piece piece, int square, GameObject newModel, float height, float eyeHeight, float radius)
        {
            PieceId = piece.Id;
            Side = piece.Color;
            Square = square;
            BaseYaw = piece.Color == PieceColor.White ? 0f : 180f;
            transform.rotation = Quaternion.Euler(0, BaseYaw, 0);
            phase = Random.value * 100f;

            AnimRoot = new GameObject("Anim").transform;
            AnimRoot.SetParent(transform, false);

            ModelRoot = new GameObject("Model").transform;
            ModelRoot.SetParent(AnimRoot, false);

            Eye = new GameObject("Eye").transform;
            Eye.SetParent(transform, false);

            body = gameObject.AddComponent<CapsuleCollider>();
            body.direction = 1;
            body.radius = radius;

            ReplaceModel(newModel, piece.Type, height, eyeHeight);
        }

        public void ReplaceModel(GameObject newModel, PieceType type, float height, float eyeHeight)
        {
            if (model != null) Destroy(model);
            model = newModel;
            Type = type;
            Height = height;
            model.transform.SetParent(ModelRoot, false);
            model.transform.localPosition = Vector3.zero;
            model.transform.localRotation = Quaternion.identity;
            Eye.localPosition = new Vector3(0, eyeHeight, 0.12f);
            body.height = Mathf.Max(height, body.radius * 2f);
            body.center = new Vector3(0, height * 0.5f, 0);
            name = Side.Name() + "_" + type + "_" + PieceId;
            CollectMaterials();
            SetHidden(Hidden);
        }

        /// <summary>Hallucination: show a fake model instead of the real one.</summary>
        public void ShowDisguise(GameObject fake)
        {
            ClearDisguise();
            disguise = fake;
            disguise.transform.SetParent(ModelRoot, false);
            disguise.transform.localPosition = Vector3.zero;
            disguise.transform.localRotation = Quaternion.identity;
            model.SetActive(false);
            if (Hidden) disguise.SetActive(false);
        }

        public void ClearDisguise()
        {
            if (disguise != null) Destroy(disguise);
            disguise = null;
            if (model != null) model.SetActive(!Hidden);
        }

        /// <summary>Hide the mesh (used while the camera is inside this piece).</summary>
        public void SetHidden(bool hidden)
        {
            Hidden = hidden;
            if (model != null) model.SetActive(!hidden && disguise == null);
            if (disguise != null) disguise.SetActive(!hidden);
        }

        public void SetTint(Color color, float amount)
        {
            tintColor = color;
            tintAmount = Mathf.Clamp01(amount);
            ApplyColors();
        }

        /// <summary>Short colour flash that fades out (used for madness events).</summary>
        public void Flash(Color color, float strength = 1f)
        {
            flashColor = color;
            flashAmount = Mathf.Clamp01(strength);
            ApplyColors();
        }

        // ------------------------------------------------------------------ animation hooks (used by BoardView)

        /// <summary>Hold the piece squashed (negative) or stretched (positive).</summary>
        public void DriveSquash(float amount)
        {
            squashDriven = true;
            squashTarget = amount;
        }

        /// <summary>Let go of the squash; it springs back to normal from <paramref name="kick"/>.</summary>
        public void ReleaseSquash(float kick)
        {
            squashDriven = false;
            squash = kick;
            squashVel = 0f;
        }

        /// <summary>Lean toward a world direction (degrees). 0 = upright.</summary>
        public void SetLean(float degrees, Vector3 worldDirection)
        {
            leanTarget = degrees;
            Vector3 axis = Vector3.Cross(Vector3.up, worldDirection);
            if (axis.sqrMagnitude > 0.0001f) leanAxis = transform.InverseTransformDirection(axis.normalized);
        }

        /// <summary>Puts the procedural layer back to rest (after Sync or a reset).</summary>
        public void ResetAnim()
        {
            squash = squashVel = squashTarget = 0f;
            squashDriven = false;
            lean = leanTarget = 0f;
            twitchLeft = 0f;
            if (AnimRoot != null)
            {
                AnimRoot.localPosition = Vector3.zero;
                AnimRoot.localRotation = Quaternion.identity;
                AnimRoot.localScale = Vector3.one;
            }
        }

        // ------------------------------------------------------------------ colours

        private void CollectMaterials()
        {
            foreach (var old in materials) if (old != null) Destroy(old);
            materials.Clear();
            baseColors.Clear();
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                // .materials creates per-piece copies so tinting one piece does not tint all of them.
                foreach (var m in r.materials)
                {
                    materials.Add(m);
                    baseColors.Add(MaterialFactory.GetColor(m));
                }
            }
            ApplyColors();
        }

        private void ApplyColors()
        {
            for (int i = 0; i < materials.Count; i++)
            {
                Color c = Color.Lerp(baseColors[i], tintColor, tintAmount);
                c = Color.Lerp(c, flashColor, flashAmount);
                c = Color.Lerp(c, Color.white, glow);
                MaterialFactory.SetColor(materials[i], c);
            }
            glowShown = glow;
        }

        // ------------------------------------------------------------------ per frame

        private void LateUpdate()
        {
            float dt = Time.deltaTime;
            bool recolor = false;
            if (flashAmount > 0f)
            {
                flashAmount = Mathf.Max(0f, flashAmount - dt * 1.5f);
                recolor = true;
            }

            AnimateLayer(dt, ref recolor);
            if (recolor) ApplyColors();

            Quaternion baseRot = Quaternion.Euler(0, BaseYaw, 0);
            Quaternion target = baseRot;
            if (StareWeight > 0.001f && !Hidden)
            {
                Vector3 d = StareTarget - transform.position;
                d.y = 0;
                if (d.sqrMagnitude > 0.01f) target = Quaternion.Slerp(baseRot, Quaternion.LookRotation(d), StareWeight);
            }
            transform.rotation = Quaternion.Slerp(transform.rotation, target, 1f - Mathf.Exp(-3f * dt));
        }

        private void AnimateLayer(float dt, ref bool recolor)
        {
            PieceAnimationSettings a = Anim;
            if (AnimRoot == null) return;
            if (a == null) { AnimRoot.localPosition = Vector3.zero; AnimRoot.localRotation = Quaternion.identity; AnimRoot.localScale = Vector3.one; return; }

            float k = 1f - Mathf.Exp(-Mathf.Max(0.1f, a.ResponseSpeed) * dt);
            float s = AnimScale;
            float t = Time.time + phase;

            // hover / selection
            float liftTarget = AnimSelected ? a.SelectedLift : (AnimHover ? a.HoverLift : 0f);
            lift = Mathf.Lerp(lift, liftTarget * s, k);
            hoverScale = Mathf.Lerp(hoverScale, AnimHover || AnimSelected ? a.HoverScale : 1f, k);
            float glowTarget = AnimHover || AnimSelected ? a.HoverGlow : 0f;
            glow = Mathf.Lerp(glow, glowTarget, k);
            if (Mathf.Abs(glow - glowShown) > 0.004f) recolor = true;

            // idle breathing: only once the mind starts to slip (see Sanity on PieceAnimationSettings)
            float bob = 0f;
            Quaternion sway = Quaternion.identity;
            float idle = a.IdleMotion ? a.IdleAmount(MadnessLevel) : 0f;
            float bounce = a.Bounce(MadnessLevel);
            if (idle > 0.001f)
            {
                float w = t * a.IdleSpeed * Mathf.PI * 2f;
                bob = (Mathf.Sin(w) * 0.5f + 0.5f) * a.IdleBob * s * idle;
                sway = Quaternion.Euler(Mathf.Sin(w * 0.73f) * a.IdleSway * idle, 0f, Mathf.Cos(w * 0.51f) * a.IdleSway * idle);
            }
            if (AnimSelected) bob += Mathf.Sin(Time.time * a.SelectedBobSpeed * Mathf.PI * 2f) * a.SelectedBob * s * bounce;

            // squash & stretch (spring when not driven)
            if (squashDriven) squash = Mathf.Lerp(squash, squashTarget, 1f - Mathf.Exp(-30f * dt));
            else
            {
                const float stiffness = 260f;
                float damping = 2f * Mathf.Sqrt(stiffness) * Mathf.Lerp(1f, 0.12f, a.LandingWobble * bounce);
                squashVel += (-stiffness * squash - damping * squashVel) * dt;
                squash += squashVel * dt;
            }
            squash = Mathf.Clamp(squash, -0.7f, 0.7f);
            float sy = 1f + squash;
            float sxz = 1f / Mathf.Sqrt(Mathf.Max(0.2f, sy));

            // lean while travelling
            lean = Mathf.Lerp(lean, leanTarget, 1f - Mathf.Exp(-14f * dt));
            Quaternion leanRot = Quaternion.AngleAxis(lean, leanAxis);

            // king in check trembles
            Quaternion tremble = Quaternion.identity;
            if (AnimCheck && a.CheckTremble > 0f)
            {
                float n1 = Mathf.PerlinNoise(Time.time * 18f, phase) - 0.5f;
                float n2 = Mathf.PerlinNoise(phase, Time.time * 18f) - 0.5f;
                tremble = Quaternion.Euler(n1 * 2f * a.CheckTremble, 0f, n2 * 2f * a.CheckTremble);
            }

            // madness twitches
            Quaternion twitch = Quaternion.identity;
            if (MadnessLevel > a.TwitchFrom && a.TwitchAngle > 0f && twitchLeft <= 0f && !Hidden)
            {
                float m = (MadnessLevel - a.TwitchFrom) / Mathf.Max(0.01f, 1f - a.TwitchFrom);
                if (Random.value < a.TwitchRate * m * dt)
                {
                    twitchLeft = TwitchDuration;
                    twitchAxis = new Vector3(Random.Range(-1f, 1f), Random.Range(-0.4f, 0.4f), Random.Range(-1f, 1f)).normalized;
                }
            }
            if (twitchLeft > 0f)
            {
                twitchLeft -= dt;
                float p = 1f - Mathf.Clamp01(twitchLeft / TwitchDuration);
                twitch = Quaternion.AngleAxis(Mathf.Sin(p * Mathf.PI) * a.TwitchAngle, twitchAxis);
            }

            AnimRoot.localPosition = Vector3.up * (lift + bob);
            AnimRoot.localRotation = leanRot * sway * tremble * twitch;
            AnimRoot.localScale = new Vector3(sxz, sy, sxz) * hoverScale;
        }

        private void OnDestroy()
        {
            foreach (var m in materials) if (m != null) Destroy(m);
        }
    }
}
