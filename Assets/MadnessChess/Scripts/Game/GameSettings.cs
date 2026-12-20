using System;
using UnityEngine;

namespace MadnessChess
{
    /// <summary>
    /// The player's options (the Options screen on the main menu and in the pause menu): difficulty, madness,
    /// camera motion and volumes. Saved between sessions in PlayerPrefs. Read them anywhere with GameSettings.X;
    /// after changing one, call Save() so it is stored and the game picks it up (SfxSynth listens to Changed).
    /// </summary>
    public static class GameSettings
    {
        public static readonly string[] DifficultyNames = { "Easy", "Normal", "Hard" };
        /// <summary>AI search depth for Easy, Normal, Hard.</summary>
        public static readonly int[] DifficultyDepth = { 2, 3, 4 };
        public static readonly string[] CameraMotionNames = { "Full", "Reduced", "Off" };
        /// <summary>How much of the madness camera tilt, sway, shake and FOV pulsing is kept, per Camera motion choice.</summary>
        public static readonly float[] CameraMotionScale = { 1f, 0.35f, 0f };

        public static int Difficulty = 1;
        public static bool Madness = true;
        public static int CameraMotion = 0;
        public static float MasterVolume = 1f;
        public static float AmbienceVolume = 1f;
        public static float EffectsVolume = 1f;

        /// <summary>Raised by Save().</summary>
        public static event Action Changed;

        private static bool loaded;

        public static int AIDepth { get { Load(); return DifficultyDepth[Mathf.Clamp(Difficulty, 0, DifficultyDepth.Length - 1)]; } }
        public static string DifficultyName { get { Load(); return DifficultyNames[Mathf.Clamp(Difficulty, 0, DifficultyNames.Length - 1)]; } }
        public static string CameraMotionName { get { Load(); return CameraMotionNames[Mathf.Clamp(CameraMotion, 0, CameraMotionNames.Length - 1)]; } }
        public static float CameraMotionAmount { get { Load(); return CameraMotionScale[Mathf.Clamp(CameraMotion, 0, CameraMotionScale.Length - 1)]; } }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ResetOnPlay()
        {
            loaded = false;
            Changed = null;
            Load();
        }

        public static void Load()
        {
            if (loaded) return;
            loaded = true;
            Difficulty = Mathf.Clamp(PlayerPrefs.GetInt("mc.difficulty", 1), 0, DifficultyNames.Length - 1);
            Madness = PlayerPrefs.GetInt("mc.madness", 1) != 0;
            CameraMotion = Mathf.Clamp(PlayerPrefs.GetInt("mc.cameraMotion", 0), 0, CameraMotionNames.Length - 1);
            MasterVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("mc.volume.master", 1f));
            AmbienceVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("mc.volume.ambience", 1f));
            EffectsVolume = Mathf.Clamp01(PlayerPrefs.GetFloat("mc.volume.effects", 1f));
            AudioListener.volume = MasterVolume;
        }

        /// <param name="writeToDisk">False while a slider is being dragged; the value is written when the screen closes.</param>
        public static void Save(bool writeToDisk = true)
        {
            loaded = true;
            PlayerPrefs.SetInt("mc.difficulty", Difficulty);
            PlayerPrefs.SetInt("mc.madness", Madness ? 1 : 0);
            PlayerPrefs.SetInt("mc.cameraMotion", CameraMotion);
            PlayerPrefs.SetFloat("mc.volume.master", MasterVolume);
            PlayerPrefs.SetFloat("mc.volume.ambience", AmbienceVolume);
            PlayerPrefs.SetFloat("mc.volume.effects", EffectsVolume);
            if (writeToDisk) PlayerPrefs.Save();
            AudioListener.volume = MasterVolume;
            if (Changed != null) Changed();
        }

        /// <summary>The difficulty whose AI depth is closest to <paramref name="depth"/>.</summary>
        public static int DifficultyFromDepth(int depth)
        {
            int best = 0;
            for (int i = 1; i < DifficultyDepth.Length; i++)
                if (Mathf.Abs(DifficultyDepth[i] - depth) < Mathf.Abs(DifficultyDepth[best] - depth)) best = i;
            return best;
        }
    }
}
