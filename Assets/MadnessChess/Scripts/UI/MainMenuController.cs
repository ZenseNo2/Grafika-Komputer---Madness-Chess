using System.Collections;
using MadnessChess.Core;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MadnessChess
{
    /// <summary>
    /// The main menu (scene "MainMenu", built by Tools > Madness Chess > Build Main Menu).
    /// Pick the match, then Play loads the game scene with those settings (through MatchSettings).
    /// Every element is a normal object under "Menu UI": move, recolour or re-word it in the Hierarchy.
    /// </summary>
    public class MainMenuController : MonoBehaviour
    {
        [Header("Scenes")]
        [Tooltip("The game scene's name (it must be in File > Build Profiles > Scene List).")]
        public string GameSceneName = "MadnessChess";

        [Header("Starting choices")]
        public MatchMode Mode = MatchMode.HumanVsAI;
        public PieceColor PlayAs = PieceColor.White;
        // Difficulty and madness live in the Options screen (saved in GameSettings).

        [Header("Look")]
        public float FadeSeconds = 0.8f;
        [Tooltip("Average seconds between whispers on the menu (0 = none).")]
        public float WhisperEvery = 5f;

        [Header("UI (filled by Build Main Menu)")]
        public CanvasGroup Fade;
        public GameObject MainButtons;
        public GameObject ControlsPanel;
        public Button PlayButton, ModeButton, SideButton, OptionsButton, ControlsButton, QuitButton, ControlsBackButton;
        public TMP_Text ModeLabel, SideLabel;
        [Tooltip("The Options screen (difficulty, madness, camera motion, volumes), opened by the Options button.")]
        public OptionsPanel Options;
        [Tooltip("The Index (controls, madness, items), opened by the Index button.")]
        public IndexPanel Index;
        public RectTransform WhisperRoot;
        public TMP_Text WhisperTemplate;
        public SfxSynth Sfx;

        private bool loading;
        private float nextWhisper;

        private void Start()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            // Coming back from a game: keep the last choices.
            if (MatchSettings.UseOverride)
            {
                Mode = MatchSettings.Mode;
                PlayAs = MatchSettings.HumanColor;
            }
            GameSettings.Load();

            if (Sfx != null) Sfx.Init();
            Wire(PlayButton, Play);
            Wire(ModeButton, () => { Mode = (MatchMode)(((int)Mode + 1) % 3); Refresh(); });
            Wire(SideButton, () => { PlayAs = PlayAs.Opponent(); Refresh(); });
            Wire(OptionsButton, () => ShowOptions(true));
            if (Options != null) Wire(Options.CloseButton, () => ShowOptions(false));
            Wire(ControlsButton, () => ShowControls(true));
            Wire(ControlsBackButton, () => ShowControls(false));
            Wire(QuitButton, Quit);
            ShowControls(false);
            ShowOptions(false);
            Refresh();
            if (WhisperTemplate != null) WhisperTemplate.gameObject.SetActive(false);
            nextWhisper = Time.time + 2f;

            if (Fade != null)
            {
                Fade.alpha = 1f;
                Fade.blocksRaycasts = false;
                StartCoroutine(UITween.Fade(Fade, 0f, FadeSeconds * 1.5f));
            }
        }

        private static void Wire(Button b, UnityEngine.Events.UnityAction a)
        {
            if (b != null) b.onClick.AddListener(a);
        }

        private void Refresh()
        {
            if (ModeLabel != null) ModeLabel.text = "Mode: " + (Mode == MatchMode.HumanVsAI ? "vs Computer" : Mode == MatchMode.HumanVsHuman ? "Two players" : "Watch AI vs AI");
            if (SideLabel != null) SideLabel.text = "Play as: " + PlayAs.Name();
            if (SideButton != null) SideButton.gameObject.SetActive(Mode == MatchMode.HumanVsAI);
        }

        private bool OptionsOpen { get { return Options != null && Options.gameObject.activeSelf; } }

        private void ShowOptions(bool show)
        {
            if (Options == null) return;
            if (show) Options.Open();
            else Options.gameObject.SetActive(false);
            if (MainButtons != null) MainButtons.SetActive(!show);
        }

        private void ShowControls(bool show)
        {
            if (ControlsPanel != null) ControlsPanel.SetActive(show);
            if (show && Index != null) Index.Open();
            if (MainButtons != null) MainButtons.SetActive(!show);
        }

        public void Play()
        {
            if (loading) return;
            loading = true;
            MatchSettings.Set(Mode, PlayAs, GameSettings.AIDepth, GameSettings.Madness);
            StartCoroutine(FadeAndLoad());
        }

        private IEnumerator FadeAndLoad()
        {
            if (Sfx != null) Sfx.PlayMadness(MadnessCue.Whispers);
            if (Fade != null)
            {
                Fade.blocksRaycasts = true;
                yield return UITween.Fade(Fade, 1f, FadeSeconds);
            }
            SceneManager.LoadScene(GameSceneName);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void Update()
        {
            if (InputBridge.Pressed(GameKey.Pause))
            {
                if (ControlsPanel != null && ControlsPanel.activeSelf) ShowControls(false);
                else if (OptionsOpen) ShowOptions(false);
            }
            bool indexOpen = (ControlsPanel != null && ControlsPanel.activeSelf) || OptionsOpen;
            if (WhisperEvery > 0f && !indexOpen && Time.time > nextWhisper && WhisperTemplate != null && WhisperRoot != null)
            {
                nextWhisper = Time.time + Random.Range(0.5f, 1.5f) * WhisperEvery;
                StartCoroutine(Whisper());
            }
        }

        private IEnumerator Whisper()
        {
            var t = Instantiate(WhisperTemplate, WhisperRoot);
            t.gameObject.SetActive(true);
            t.text = MadnessVisuals.Phrases[Random.Range(0, MadnessVisuals.Phrases.Length)];
            Rect area = WhisperRoot.rect;
            var rt = t.rectTransform;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            // Keep whispers on the right, away from the buttons.
            rt.anchoredPosition = new Vector2(Random.Range(0.55f, 0.9f) * area.width, Random.Range(0.2f, 0.85f) * area.height);
            rt.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-6f, 6f));
            Color c = t.color;
            float life = Random.Range(3f, 5f);
            Vector2 start = rt.anchoredPosition;
            for (float a = 0f; a < 1f; a += Time.deltaTime / life)
            {
                if (t == null) yield break;
                c.a = Mathf.Sin(a * Mathf.PI) * 0.7f;
                t.color = c;
                rt.anchoredPosition = start + new Vector2(Mathf.Sin(a * 6f) * 5f, a * 25f);
                yield return null;
            }
            if (t != null) Destroy(t.gameObject);
        }
    }
}
