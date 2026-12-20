using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace MadnessChess
{
    /// <summary>
    /// The Options screen (from the main menu and the pause menu): difficulty, madness on/off, camera motion,
    /// and the master, ambience and effects volumes. Choices are saved (see GameSettings) and kept for the next
    /// session. In the pause menu (In Game on) difficulty and madness also change the match being played.
    /// Built by Tools > Madness Chess > Build UI and Build Main Menu; restyle it in the Hierarchy.
    /// </summary>
    public class OptionsPanel : MonoBehaviour
    {
        [Tooltip("Back button. The menu that owns the Options screen wires it.")]
        public Button CloseButton;
        [Tooltip("On in the pause menu: difficulty and madness apply to the running match straight away.")]
        public bool InGame;

        [Header("Game")]
        public Button DifficultyButton;
        public TMP_Text DifficultyValue;
        public Button MadnessButton;
        public TMP_Text MadnessValue;
        public Button CameraButton;
        public TMP_Text CameraValue;

        [Header("Audio")]
        public Slider MasterSlider;
        public TMP_Text MasterValue;
        public Slider AmbienceSlider;
        public TMP_Text AmbienceValue;
        public Slider EffectsSlider;
        public TMP_Text EffectsValue;

        private bool wired;

        public void Open()
        {
            gameObject.SetActive(true);
            GameSettings.Load();
            if (InGame)
            {
                // Show what the running match actually uses.
                var gc = Object.FindAnyObjectByType<GameController>();
                if (gc != null) GameSettings.Difficulty = GameSettings.DifficultyFromDepth(gc.AIDepth);
                var md = Object.FindAnyObjectByType<MadnessDirector>();
                if (md != null) GameSettings.Madness = md.MadnessEnabled;
            }
            Wire();
            Refresh();
        }

        private void Wire()
        {
            if (wired) return;
            wired = true;
            if (DifficultyButton != null) DifficultyButton.onClick.AddListener(() =>
            {
                GameSettings.Difficulty = (GameSettings.Difficulty + 1) % GameSettings.DifficultyNames.Length;
                Apply();
            });
            if (MadnessButton != null) MadnessButton.onClick.AddListener(() => { GameSettings.Madness = !GameSettings.Madness; Apply(); });
            if (CameraButton != null) CameraButton.onClick.AddListener(() =>
            {
                GameSettings.CameraMotion = (GameSettings.CameraMotion + 1) % GameSettings.CameraMotionNames.Length;
                Apply();
            });
            WireSlider(MasterSlider, v => GameSettings.MasterVolume = v);
            WireSlider(AmbienceSlider, v => GameSettings.AmbienceVolume = v);
            WireSlider(EffectsSlider, v => GameSettings.EffectsVolume = v);
        }

        private void WireSlider(Slider s, System.Action<float> set)
        {
            if (s == null) return;
            s.minValue = 0f;
            s.maxValue = 1f;
            s.onValueChanged.AddListener(v => { set(v); Apply(false); });
        }

        private void Apply(bool writeToDisk = true)
        {
            GameSettings.Save(writeToDisk);
            if (InGame)
            {
                var gc = Object.FindAnyObjectByType<GameController>();
                if (gc != null) gc.AIDepth = GameSettings.AIDepth;
                var md = Object.FindAnyObjectByType<MadnessDirector>();
                if (md != null) md.MadnessEnabled = GameSettings.Madness;
            }
            Refresh();
        }

        private void OnDisable()
        {
            if (wired) PlayerPrefs.Save();
        }

        private void Refresh()
        {
            if (DifficultyValue != null) DifficultyValue.text = GameSettings.DifficultyName;
            if (MadnessValue != null) MadnessValue.text = GameSettings.Madness ? "On" : "Off";
            if (CameraValue != null) CameraValue.text = GameSettings.CameraMotionName;
            SetSlider(MasterSlider, MasterValue, GameSettings.MasterVolume);
            SetSlider(AmbienceSlider, AmbienceValue, GameSettings.AmbienceVolume);
            SetSlider(EffectsSlider, EffectsValue, GameSettings.EffectsVolume);
        }

        private static void SetSlider(Slider s, TMP_Text label, float v)
        {
            if (s != null) s.SetValueWithoutNotify(v);
            if (label != null) label.text = Mathf.RoundToInt(v * 100f) + "%";
        }
    }
}
