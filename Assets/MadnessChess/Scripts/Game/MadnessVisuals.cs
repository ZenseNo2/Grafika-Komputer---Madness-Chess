using System.Collections.Generic;
using MadnessChess.Core;
using UnityEngine;

namespace MadnessChess
{
    /// <summary>
    /// Turns the madness meter into things you see: camera sway/roll/FOV breathing, fog turning red,
    /// flickering lights, pieces turning to stare at you, a vignette, whispers on screen,
    /// plus the visual-only events (blackout, vertigo, hallucination, whispers).
    /// Works in URP and Built-in without post-processing. (Add a URP Volume later for extra polish.)
    /// </summary>
    [DefaultExecutionOrder(50)]
    public class MadnessVisuals : MonoBehaviour
    {
        [Header("References (auto-filled by GameBootstrap)")]
        public MadnessDirector Director;
        public FirstPersonRig Rig;
        public BoardView View;
        public GameController Controller;
        public Light Moon;
        public Light Lantern;
        public List<Light> Candles = new List<Light>();
        [Tooltip("Camera setup per sanity tier + event shots (on the game object, 'Madness Camera Director').")]
        public MadnessCameraDirector CameraDirector;

        [Header("Camera (per-tier values are on Madness Camera Director)")]
        [Tooltip("How much of the camera madness to keep in the Tab overview and event shots (0 = none).")]
        [Range(0f, 1f)] public float OverviewEffectScale = 0.25f;

        [Header("Atmosphere")]
        public Color CalmFog = new Color(0.05f, 0.05f, 0.08f);
        public Color MadFog = new Color(0.22f, 0.02f, 0.04f);
        public float CalmFogDensity = 0.012f;
        public float MadFogDensity = 0.04f;
        public Color CalmAmbient = new Color(0.22f, 0.22f, 0.28f);
        public Color MadAmbient = new Color(0.28f, 0.06f, 0.08f);

        [Header("Overlay (drawn by the Madness UI canvas when it exists)")]
        public bool ShowVignette = true;
        public bool ShowWhispers = true;
        public Color VignetteTint = new Color(0.08f, 0f, 0.02f, 1f);

        [Header("Stare")]
        [Tooltip("Madness level (0..1) at which pieces start turning to watch you.")]
        [Range(0f, 1f)] public float StareStartsAt = 0.6f;

        public static readonly string[] Phrases =
        {
            "the king knows", "you were always a pawn", "count the squares again", "it moved when you blinked",
            "don't look at the queen", "there were sixty-four", "who is playing whom?", "check... check... check...",
            "the board is breathing", "we remember every capture", "your move. always your move.",
            "the knight sees you", "there is no other side", "stop counting", "it's your turn to be taken"
        };

        private class Whisper
        {
            public string Text;
            public Vector2 Pos;
            public float Born, Life;
            public int Size;
        }

        private float smoothed;
        private float shake;
        private int blackoutPlies, vertigoPlies, hallucinationPlies;
        private float blackout, vertigo;
        private float moonBase = 0.6f;
        private readonly List<float> candleBase = new List<float>();
        private readonly List<Color> candleColor = new List<Color>();
        private Texture2D vignette;
        private readonly List<Whisper> whispers = new List<Whisper>();
        private float nextWhisper;
        private GUIStyle whisperStyle;
        private bool ready;
        private static MadnessCameraTier[] fallbackTiers;

        /// <summary>When true the Canvas UI draws the vignette/whispers and the old OnGUI overlay is off.</summary>
        public bool UseCanvasOverlay { get; set; }
        /// <summary>Raised for each whisper when UseCanvasOverlay is on: text, position (0..1, top-left origin), seconds, font size.</summary>
        public event System.Action<string, Vector2, float, int> WhisperSpawned;
        public float VignetteAlpha { get; private set; }
        public float HeartbeatAlpha { get; private set; }
        public float BlackoutAmount { get { return blackout; } }

        /// <summary>Raised when an item clears the curses (the Canvas UI removes its whispers).</summary>
        public event System.Action CursesCleared;

        /// <summary>Item "Holy Water": ends blackout, vertigo, hallucinations and whispers. True if any was active.</summary>
        public bool ClearCurses()
        {
            bool any = blackoutPlies > 0 || vertigoPlies > 0 || hallucinationPlies > 0 || whispers.Count > 0;
            blackoutPlies = vertigoPlies = hallucinationPlies = 0;
            whispers.Clear();
            nextWhisper = Time.time + 15f;
            if (View != null) View.ClearHallucination();
            if (CursesCleared != null) CursesCleared();
            return any;
        }

        /// <summary>Kick the camera (captures, impacts).</summary>
        public void AddShake(float amount) { shake = Mathf.Max(shake, amount); }

        public void Init()
        {
            if (Moon != null) moonBase = Moon.intensity;
            candleBase.Clear();
            candleColor.Clear();
            foreach (var c in Candles)
            {
                candleBase.Add(c != null ? c.intensity : 1f);
                candleColor.Add(c != null ? c.color : Color.white);
            }
            vignette = BuildVignette(256);
            if (View != null)
            {
                View.CaptureImpact -= AddShake;
                View.CaptureImpact += AddShake;
            }
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            ready = true;
            ResetEffects();
        }

        public void ResetEffects()
        {
            shake = 0f;
            blackoutPlies = vertigoPlies = hallucinationPlies = 0;
            blackout = vertigo = 0f;
            whispers.Clear();
            nextWhisper = Time.time + 20f;
            if (View != null) View.ClearHallucination();
        }

        /// <summary>Called after each move; counts down the per-turn effects.</summary>
        public void OnPly()
        {
            if (blackoutPlies > 0) blackoutPlies--;
            if (vertigoPlies > 0) vertigoPlies--;
            if (hallucinationPlies > 0 && --hallucinationPlies == 0 && View != null) View.ClearHallucination();
        }

        /// <summary>Effects last until the human player has made their next move.</summary>
        private int PliesForNextHumanTurn(ChessGame game)
        {
            if (Controller != null && Controller.Mode == MatchMode.HumanVsAI && game.SideToMove != Controller.HumanColor) return 2;
            return 1;
        }

        public void PlayCue(MadnessOutcome o, ChessGame game)
        {
            shake = Mathf.Max(shake, 0.8f);
            switch (o.Cue)
            {
                case MadnessCue.Blackout:
                    blackoutPlies = PliesForNextHumanTurn(game);
                    break;
                case MadnessCue.Vertigo:
                    vertigoPlies = PliesForNextHumanTurn(game);
                    break;
                case MadnessCue.Hallucination:
                    if (View != null)
                    {
                        PieceColor victims = Controller != null && Controller.Mode == MatchMode.HumanVsAI
                            ? Controller.HumanColor.Opponent()
                            : game.SideToMove.Opponent();
                        View.ClearHallucination();
                        View.StartHallucination(victims, 3, Director != null ? Director.Rng : new System.Random());
                        hallucinationPlies = PliesForNextHumanTurn(game);
                    }
                    break;
                case MadnessCue.Whispers:
                    for (int i = 0; i < 7; i++) SpawnWhisper(3f + i * 0.4f);
                    break;
                case MadnessCue.Sinkhole:
                case MadnessCue.Mirror:
                    shake = 1.6f;
                    break;
            }
        }

        private void SpawnWhisper(float life)
        {
            if (UseCanvasOverlay)
            {
                if (WhisperSpawned != null)
                    WhisperSpawned(Phrases[Random.Range(0, Phrases.Length)], new Vector2(Random.Range(0.12f, 0.88f), Random.Range(0.18f, 0.82f)), life, Random.Range(18, 34));
                return;
            }
            whispers.Add(new Whisper
            {
                Text = Phrases[Random.Range(0, Phrases.Length)],
                Pos = new Vector2(Random.Range(0.1f, 0.8f), Random.Range(0.15f, 0.8f)),
                Born = Time.time,
                Life = life,
                Size = Random.Range(18, 34)
            });
        }

        private void LateUpdate()
        {
            if (!ready || Rig == null || Rig.Cam == null) return;
            float dt = Time.deltaTime;
            float target = Director != null && Director.MadnessEnabled ? Director.Madness01 : 0f;
            smoothed = Mathf.MoveTowards(smoothed, target, dt * 0.25f);
            blackout = Mathf.MoveTowards(blackout, blackoutPlies > 0 ? 1f : 0f, dt * 1.5f);
            vertigo = Mathf.MoveTowards(vertigo, vertigoPlies > 0 ? 1f : 0f, dt * 0.8f);
            shake = Mathf.MoveTowards(shake, 0f, dt * 1.2f);

            float m = smoothed;
            float t = Time.time;
            float camScale = Rig.CurrentMode == FirstPersonRig.Mode.Overview ? OverviewEffectScale : 1f;

            // ---- camera (applied on the Camera, under the rig's pivot, so it never accumulates)
            //      The look of each sanity tier comes from MadnessCameraDirector.Tiers.
            if (Rig.InCinematic) camScale = Mathf.Lerp(camScale, OverviewEffectScale, Rig.CinematicBlend);
            camScale *= GameSettings.CameraMotionAmount; // Options > Camera motion
            MadnessCameraTier tier = CameraDirector != null ? CameraDirector.Evaluate(m) : FallbackTier(m);
            Transform cam = Rig.Cam.transform;
            float roll = (tier.DutchTilt + (Mathf.PerlinNoise(t * 0.23f, 1.3f) - 0.5f) * 2f * tier.Roll + vertigo * 12f * Mathf.Sin(t * 0.9f)) * camScale;
            float yawSway = (Mathf.PerlinNoise(t * 0.19f, 7.1f) - 0.5f) * 2f * tier.Sway * camScale;
            float pitchSway = (Mathf.PerlinNoise(t * 0.21f, 3.7f) - 0.5f) * 2f * tier.Sway * camScale;
            float shakeAmt = (shake + tier.Shake) * camScale;
            cam.localRotation = Quaternion.Euler(pitchSway + shakeAmt * Random.Range(-1f, 1f), yawSway + shakeAmt * Random.Range(-0.5f, 0.5f), roll);
            cam.localPosition = Random.insideUnitSphere * shakeAmt * 0.07f;
            Rig.EyeHeightOffset = tier.EyeHeightOffset;

            float heartbeat = Director != null && Director.Tier >= 3 ? Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 7.5f)), 12f) * 2.5f : 0f;
            float fov = tier.FieldOfView + (Mathf.Sin(t * 0.8f) * tier.FovBreathing + vertigo * 16f * Mathf.Sin(t * 0.6f) + heartbeat) * camScale;
            if (Rig.InCinematic) fov = Mathf.Lerp(fov, Rig.CinematicFov, Mathf.SmoothStep(0f, 1f, Rig.CinematicBlend));
            Rig.Cam.fieldOfView = Mathf.Clamp(fov, 20f, 140f);

            // ---- overlay values (read by the Canvas UI)
            VignetteAlpha = ShowVignette ? Mathf.Clamp01(0.25f + 0.6f * m + blackout * 0.5f) : 0f;
            HeartbeatAlpha = ShowVignette && Director != null && Director.Tier >= 3 ? Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 7.5f)), 12f) * 0.18f * m : 0f;
            if (View != null) View.MadnessLevel = m;

            // ---- atmosphere
            Color fog = Color.Lerp(CalmFog, MadFog, m);
            fog = Color.Lerp(fog, Color.black, blackout * 0.85f);
            RenderSettings.fogColor = fog;
            RenderSettings.fogDensity = Mathf.Lerp(CalmFogDensity, MadFogDensity, m) + blackout * 0.03f;
            RenderSettings.ambientLight = Color.Lerp(Color.Lerp(CalmAmbient, MadAmbient, m), Color.black, blackout * 0.92f);
            Rig.Cam.backgroundColor = fog;

            // ---- lights
            float flicker = 1f;
            if (m > 0.55f && Mathf.PerlinNoise(t * 9f, 0.5f) < (m - 0.55f) * 0.9f) flicker = 0.25f;
            if (Moon != null) Moon.intensity = moonBase * Mathf.Lerp(1f, 0.5f, m) * (1f - blackout * 0.97f) * flicker;
            for (int i = 0; i < Candles.Count; i++)
            {
                Light c = Candles[i];
                if (c == null || i >= candleBase.Count) continue;
                float n = 0.75f + 0.5f * Mathf.PerlinNoise(t * 5f + i * 13.7f, i);
                c.intensity = candleBase[i] * n * (1f - blackout * 0.9f) * flicker;
                c.color = Color.Lerp(candleColor[i], new Color(1f, 0.15f, 0.1f), m * 0.8f);
            }
            if (Lantern != null)
            {
                Lantern.enabled = blackout > 0.02f;
                Lantern.intensity = blackout * 4f;
            }

            // ---- pieces stare at you
            if (View != null)
            {
                float stare = StareStartsAt >= 1f ? 0f : Mathf.Clamp01((m - StareStartsAt) / (1f - StareStartsAt));
                View.SetStare(cam.position, stare);
            }

            // ---- ambient whispers at high madness
            if (ShowWhispers && m > 0.5f && t > nextWhisper)
            {
                SpawnWhisper(Random.Range(2.5f, 4.5f));
                nextWhisper = t + Random.Range(5f, 12f) * (1.6f - m);
            }
            for (int i = whispers.Count - 1; i >= 0; i--)
                if (t - whispers[i].Born > whispers[i].Life) whispers.RemoveAt(i);
        }

        private static MadnessCameraTier FallbackTier(float m)
        {
            if (fallbackTiers == null) fallbackTiers = MadnessCameraDirector.DefaultTiers();
            float x = Mathf.Clamp01(m) * (fallbackTiers.Length - 1);
            int i = Mathf.Min(Mathf.FloorToInt(x), fallbackTiers.Length - 2);
            return MadnessCameraTier.Lerp(fallbackTiers[i], fallbackTiers[i + 1], x - i);
        }

        private void OnGUI()
        {
            if (!ready || UseCanvasOverlay) return;
            float m = smoothed;
            Rect full = new Rect(0, 0, Screen.width, Screen.height);
            Color old = GUI.color;

            if (ShowVignette && vignette != null)
            {
                float a = Mathf.Clamp01(0.25f + 0.6f * m + blackout * 0.5f);
                GUI.color = new Color(VignetteTint.r, VignetteTint.g, VignetteTint.b, a);
                GUI.DrawTexture(full, vignette, ScaleMode.StretchToFill, true);
                if (Director != null && Director.Tier >= 3)
                {
                    float beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.time * 7.5f)), 12f);
                    GUI.color = new Color(0.6f, 0f, 0f, beat * 0.18f * m);
                    GUI.DrawTexture(full, Texture2D.whiteTexture);
                }
            }

            if (ShowWhispers && whispers.Count > 0)
            {
                if (whisperStyle == null)
                {
                    whisperStyle = new GUIStyle(GUI.skin.label);
                    whisperStyle.fontStyle = FontStyle.Italic;
                    whisperStyle.alignment = TextAnchor.MiddleCenter;
                }
                foreach (var w in whispers)
                {
                    float age = (Time.time - w.Born) / w.Life;
                    float alpha = Mathf.Sin(Mathf.Clamp01(age) * Mathf.PI) * 0.75f;
                    whisperStyle.fontSize = Mathf.RoundToInt(w.Size * Screen.height / 1080f);
                    GUI.color = new Color(0.9f, 0.75f, 0.75f, alpha);
                    var pos = new Vector2(w.Pos.x * Screen.width, w.Pos.y * Screen.height);
                    pos += new Vector2(Mathf.Sin(Time.time * 1.3f + w.Born) * 6f, -age * 20f);
                    GUI.Label(new Rect(pos.x - 300, pos.y - 30, 600, 60), w.Text, whisperStyle);
                }
            }
            GUI.color = old;
        }

        private static Texture2D BuildVignette(int size)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.wrapMode = TextureWrapMode.Clamp;
            var px = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy) / 1.414f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.35f, 1f, d));
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Pow(a, 1.3f) * 255f));
                }
            }
            tex.SetPixels32(px);
            tex.Apply();
            return tex;
        }

        private void OnDestroy()
        {
            if (vignette != null) Destroy(vignette);
        }
    }
}
