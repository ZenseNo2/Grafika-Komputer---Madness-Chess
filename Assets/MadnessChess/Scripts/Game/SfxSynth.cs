using System.Collections.Generic;
using MadnessChess.Core;
using UnityEngine;

namespace MadnessChess
{
    /// <summary>
    /// Sound effects and ambience. Empty slots are filled from Audio/Resources/MadnessChess Audio
    /// (files named Move 1, Move 2..., Capture 1..., Footstep 0..., Madness, Game Over, Ambient, Select,
    /// UI Hover, UI Click, Item Found, Item Use, Check, Whisper). Anything still missing is generated in code.
    /// Drag a clip into a slot here to override it.
    /// </summary>
    public class SfxSynth : MonoBehaviour
    {
        [Header("Optional clips (empty = generated placeholder)")]
        public AudioClip MoveClip;
        public AudioClip CaptureClip;
        public AudioClip CheckClip;
        public AudioClip SelectClip;
        public AudioClip MadnessClip;
        public AudioClip WhisperClip;
        public AudioClip GameOverClip;
        public AudioClip AmbientLoop;
        public AudioClip UIHoverClip;
        public AudioClip UIClickClip;
        public AudioClip ItemFoundClip;
        public AudioClip ItemUseClip;
        [Tooltip("Played one at a time, at random, while you walk (empty = files named 'Footstep ...').")]
        public AudioClip[] FootstepClips;

        [Header("Sound files")]
        [Tooltip("Folder inside a Resources folder whose files fill the empty slots above.")]
        public string SoundFolder = "MadnessChess Audio";

        [Header("Mix")]
        [Range(0f, 1f)] public float SfxVolume = 0.8f;
        [Range(0f, 1f)] public float AmbientVolume = 0.35f;
        [Range(0f, 1f)] public float MadnessVolume = 0.7f;
        [Range(0f, 1f)] public float FootstepVolume = 0.3f;
        [Tooltip("Metres walked between footsteps (at 2 m squares).")]
        public float StepDistance = 1.7f;

        [Header("References (auto-filled by GameBootstrap)")]
        public MadnessDirector Director;

        /// <summary>The active sound player (used by UI buttons).</summary>
        public static SfxSynth Instance { get; private set; }

        private AudioSource oneShot;
        private AudioSource ambient;
        private const int Rate = 44100;
        private readonly Dictionary<string, List<AudioClip>> files = new Dictionary<string, List<AudioClip>>();
        private AudioClip[] moveClips, captureClips;
        private FirstPersonRig rig;
        private bool rigSearched;
        private Vector3 lastStepPos;
        private float walked;
        private int lastStep = -1;

        public void Init()
        {
            Instance = this;
            oneShot = gameObject.AddComponent<AudioSource>();
            oneShot.playOnAwake = false;
            oneShot.spatialBlend = 0f;

            ambient = gameObject.AddComponent<AudioSource>();
            ambient.playOnAwake = false;
            ambient.loop = true;
            ambient.spatialBlend = 0f;

            LoadFiles();
            if (MoveClip == null) moveClips = Files("Move");
            if (CaptureClip == null) captureClips = Files("Capture");
            if (FootstepClips == null || FootstepClips.Length == 0) FootstepClips = Files("Footstep");
            if (MoveClip == null) MoveClip = First(moveClips) ?? Thock("mc_move", 170f, 0.14f, 0.35f);
            if (CaptureClip == null) CaptureClip = First(captureClips) ?? Thock("mc_capture", 85f, 0.4f, 0.8f);
            if (SelectClip == null) SelectClip = File("Select") ?? Tone("mc_select", new[] { 880f }, 0.06f, 30f, 0.25f);
            if (CheckClip == null) CheckClip = File("Check") ?? Tone("mc_check", new[] { 196f, 293.7f, 415.3f }, 1.4f, 2.5f, 0.5f);
            if (MadnessClip == null) MadnessClip = File("Madness") ?? Swell("mc_madness", 1.8f);
            if (WhisperClip == null) WhisperClip = File("Whisper") ?? WhisperNoise("mc_whisper", 1.6f);
            if (GameOverClip == null) GameOverClip = File("Game Over") ?? Tone("mc_gameover", new[] { 110f, 116.5f, 164.8f, 220f }, 3f, 1.2f, 0.6f);
            if (AmbientLoop == null) AmbientLoop = File("Ambient") ?? Drone("mc_ambient", 8f);
            if (UIHoverClip == null) UIHoverClip = File("UI Hover") ?? Tone("mc_ui_hover", new[] { 1318.5f }, 0.05f, 60f, 0.12f);
            if (UIClickClip == null) UIClickClip = File("UI Click") ?? Thock("mc_ui_click", 420f, 0.08f, 0.5f);
            if (ItemFoundClip == null) ItemFoundClip = File("Item Found") ?? Tone("mc_item_found", new[] { 659.3f, 987.8f, 1318.5f }, 1.2f, 3.5f, 0.35f);
            if (ItemUseClip == null) ItemUseClip = File("Item Use") ?? Swell("mc_item_use", 1.1f);

            GameSettings.Load();
            ambient.clip = AmbientLoop;
            ambient.volume = AmbientVolume * GameSettings.AmbienceVolume;
            ambient.Play();
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        // ------------------------------------------------------------------ sound files

        private void LoadFiles()
        {
            files.Clear();
            if (string.IsNullOrEmpty(SoundFolder)) return;
            foreach (var clip in Resources.LoadAll<AudioClip>(SoundFolder))
            {
                // "Move 2" -> "Move"; "Game Over" stays "Game Over"
                string key = clip.name.Trim();
                int sp = key.LastIndexOf(' ');
                if (sp > 0 && int.TryParse(key.Substring(sp + 1), out _)) key = key.Substring(0, sp);
                List<AudioClip> list;
                if (!files.TryGetValue(key, out list)) files[key] = list = new List<AudioClip>();
                list.Add(clip);
            }
            foreach (var list in files.Values) list.Sort((a, b) => string.CompareOrdinal(a.name, b.name));
        }

        private AudioClip[] Files(string key)
        {
            List<AudioClip> list;
            return files.TryGetValue(key, out list) ? list.ToArray() : new AudioClip[0];
        }

        private AudioClip File(string key)
        {
            List<AudioClip> list;
            return files.TryGetValue(key, out list) && list.Count > 0 ? list[0] : null;
        }

        private static AudioClip First(AudioClip[] clips) { return clips != null && clips.Length > 0 ? clips[0] : null; }

        private static AudioClip Any(AudioClip[] clips, AudioClip fallback)
        {
            return clips != null && clips.Length > 0 ? clips[Random.Range(0, clips.Length)] : fallback;
        }

        // ------------------------------------------------------------------ per frame

        private void Update()
        {
            UpdateFootsteps();
            if (ambient == null) return;
            float m = Director != null && Director.MadnessEnabled ? Director.Madness01 : 0f;
            ambient.volume = AmbientVolume * GameSettings.AmbienceVolume * (0.5f + 0.8f * m);
            ambient.pitch = 1f - 0.22f * m + Mathf.Sin(Time.time * 0.3f) * 0.02f * m;
        }

        private void Play(AudioClip clip, float volume = 1f, float pitch = 1f)
        {
            if (clip == null || oneShot == null) return;
            oneShot.pitch = pitch;
            oneShot.PlayOneShot(clip, volume * SfxVolume * GameSettings.EffectsVolume);
        }

        public void PlayMove() { Play(Any(moveClips, MoveClip), 1f, Random.Range(0.92f, 1.08f)); }
        public void PlayCapture() { Play(Any(captureClips, CaptureClip), 1f, Random.Range(0.9f, 1.05f)); }
        public void PlayCheck() { Play(CheckClip, 0.9f); }
        public void PlaySelect() { Play(SelectClip, 0.5f, Random.Range(0.95f, 1.05f)); }
        public void PlayGameOver() { Play(GameOverClip, 1f); }
        public void PlayUIHover() { Play(UIHoverClip, 0.35f, Random.Range(0.97f, 1.03f)); }
        public void PlayUIClick() { Play(UIClickClip, 0.7f); }
        public void PlayItemFound() { Play(ItemFoundClip, 0.8f, Random.Range(0.97f, 1.03f)); }
        public void PlayItemUse() { Play(ItemUseClip, 0.9f, 1.25f); }

        public void PlayMadness(MadnessCue cue)
        {
            Play(MadnessClip, MadnessVolume, Random.Range(0.9f, 1.05f));
            if (cue == MadnessCue.Whispers || cue == MadnessCue.Hallucination) Play(WhisperClip, 0.9f);
        }

        /// <summary>Footsteps while walking the board in first person.</summary>
        private void UpdateFootsteps()
        {
            if (FootstepClips == null || FootstepClips.Length == 0 || oneShot == null) return;
            if (rig == null)
            {
                if (rigSearched) return;
                rigSearched = true;
                rig = Object.FindAnyObjectByType<FirstPersonRig>();
                if (rig == null) return;
            }
            Transform body = rig.Pivot != null ? rig.Pivot : rig.transform;
            Vector3 p = body.position;
            p.y = 0f;
            float d = Vector3.Distance(p, lastStepPos);
            lastStepPos = p;
            bool walking = rig.CurrentMode == FirstPersonRig.Mode.Roam && rig.InputEnabled && !rig.InCinematic;
            if (!walking || d > 3f || d < 0.0005f)
            {
                if (!walking || d > 3f) walked = 0f;
                return;
            }
            walked += d;
            if (walked < StepDistance) return;
            walked = 0f;
            int i = Random.Range(0, FootstepClips.Length);
            if (i == lastStep && FootstepClips.Length > 1) i = (i + 1) % FootstepClips.Length;
            lastStep = i;
            oneShot.PlayOneShot(FootstepClips[i], FootstepVolume * SfxVolume * GameSettings.EffectsVolume);
        }

        // ------------------------------------------------------------------ synthesis

        private static AudioClip Make(string name, float[] data)
        {
            var clip = AudioClip.Create(name, data.Length, 1, Rate, false);
            clip.SetData(data, 0);
            return clip;
        }

        /// <summary>Wooden knock: decaying low sine plus a short noise click.</summary>
        private static AudioClip Thock(string name, float freq, float seconds, float noiseAmount)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var d = new float[n];
            var rng = new System.Random(name.GetHashCode());
            float lp = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Exp(-t * 28f / seconds * 0.15f);
                float body = Mathf.Sin(2f * Mathf.PI * freq * t * (1f - t * 0.8f)) * env;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.25f;
                float click = lp * Mathf.Exp(-t * 90f) * noiseAmount;
                d[i] = (body * 0.8f + click) * 0.9f;
            }
            return Make(name, d);
        }

        /// <summary>Bell-like tone made of several partials.</summary>
        private static AudioClip Tone(string name, float[] freqs, float seconds, float decay, float gain)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var d = new float[n];
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float env = Mathf.Exp(-t * decay) * Mathf.Clamp01(t * 200f);
                float s = 0f;
                for (int k = 0; k < freqs.Length; k++) s += Mathf.Sin(2f * Mathf.PI * freqs[k] * t) / (k + 1);
                d[i] = s * env * gain / freqs.Length * 2f;
            }
            return Make(name, d);
        }

        /// <summary>Rising, detuned swell for madness events.</summary>
        private static AudioClip Swell(string name, float seconds)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var d = new float[n];
            float p1 = 0f, p2 = 0f, p3 = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float x = t / seconds;
                float f = Mathf.Lerp(70f, 140f, x * x);
                p1 += 2f * Mathf.PI * f / Rate;
                p2 += 2f * Mathf.PI * f * 1.013f / Rate;
                p3 += 2f * Mathf.PI * f * 1.5f / Rate;
                float env = Mathf.Sin(Mathf.Clamp01(x) * Mathf.PI) * (0.6f + 0.4f * Mathf.Sin(t * 30f));
                float s = Mathf.Sin(p1) + 0.8f * Mathf.Sin(p2) + 0.3f * Mathf.Sin(p3);
                d[i] = s * env * 0.28f;
            }
            return Make(name, d);
        }

        /// <summary>Breathy filtered noise with syllable-like bumps.</summary>
        private static AudioClip WhisperNoise(string name, float seconds)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var d = new float[n];
            var rng = new System.Random(1337);
            float lp = 0f, hp = 0f, prev = 0f;
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float noise = (float)(rng.NextDouble() * 2.0 - 1.0);
                lp += (noise - lp) * 0.35f;
                hp = 0.95f * (hp + lp - prev);
                prev = lp;
                float syll = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 2f * Mathf.PI * 4.3f + Mathf.Sin(t * 3f) * 2f)), 2f);
                float env = Mathf.Sin(Mathf.Clamp01(t / seconds) * Mathf.PI);
                d[i] = hp * syll * env * 0.5f;
            }
            return Make(name, d);
        }

        /// <summary>Seamless low drone loop (all frequencies fit a whole number of cycles in the loop).</summary>
        private static AudioClip Drone(string name, float seconds)
        {
            int n = Mathf.CeilToInt(seconds * Rate);
            var d = new float[n];
            float[] freqs = { 55f, 55.5f, 82.5f, 110.25f };
            float[] amps = { 0.5f, 0.45f, 0.25f, 0.1f };
            for (int i = 0; i < n; i++)
            {
                float t = (float)i / Rate;
                float s = 0f;
                for (int k = 0; k < freqs.Length; k++) s += Mathf.Sin(2f * Mathf.PI * freqs[k] * t) * amps[k];
                float slow = 0.75f + 0.25f * Mathf.Sin(2f * Mathf.PI * t / seconds);
                d[i] = s * slow * 0.35f;
            }
            return Make(name, d);
        }
    }
}
