using System.Collections;
using System.Collections.Generic;
using System.Text;
using MadnessChess.Core;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace MadnessChess
{
    /// <summary>
    /// Drives the Canvas UI built by Tools > Madness Chess > Build UI. Every visual piece is a normal
    /// object under "Madness UI" in the Hierarchy: move it, recolour it, change fonts in the Inspector.
    /// This script only fills in text, shows/hides panels and animates them.
    /// </summary>
    [DefaultExecutionOrder(60)]
    public class MadnessUI : MonoBehaviour
    {
        [Header("Colours used while playing")]
        public Color Accent = new Color(0.851f, 0.122f, 0.247f);
        [Tooltip("Blood colour of the wound while sane.")]
        public Color MeterCalm = new Color(0.45f, 0.03f, 0.06f);
        [Tooltip("Blood colour of the wound at full madness.")]
        public Color MeterMad = new Color(0.98f, 0.1f, 0.14f);
        public Color CrosshairIdle = new Color(1f, 1f, 1f, 0.55f);
        public Color CrosshairSelectable = new Color(1f, 0.86f, 0.45f, 1f);
        public Color CrosshairMove = new Color(0.55f, 1f, 0.7f, 1f);
        public Color CrosshairCapture = new Color(1f, 0.32f, 0.3f, 1f);
        public Color VignetteTint = new Color(0.08f, 0f, 0.02f, 1f);
        public Color WhiteSide = new Color(0.93f, 0.9f, 0.84f);
        public Color BlackSide = new Color(0.55f, 0.5f, 0.6f);

        [Header("Behaviour")]
        public float BannerSeconds = 3.5f;
        [Tooltip("Show the move list (L toggles it while playing).")]
        public bool ShowMoveList = false;
        [Tooltip("Always show the key hints at the bottom left (H toggles it while playing).")]
        public bool ShowPrompt = false;
        [Tooltip("Seconds the key hints stay up at the start of a match (0 = only with H; the controls are in the Index).")]
        public float HintSeconds = 0f;
        [Tooltip("Seconds the 'item found' note stays up.")]
        public float ItemNoteSeconds = 4f;
        [Tooltip("Madness level (0-1) where the HUD starts to shake.")]
        [Range(0f, 1f)] public float GlitchFrom = 0.6f;
        [Tooltip("Madness levels (0-1) where each blood drip starts to run.")]
        public float[] DripFrom = { 0.45f, 0.65f, 0.85f };
        [Tooltip("Main menu scene name (in Build Profiles). Empty = no Main menu button.")]
        public string MenuSceneName = "";

        [Header("Turn (filled by Build UI)")]
        public CanvasGroup Hud;
        public RectTransform TurnCard;
        public TMP_Text TurnTitle;
        public TMP_Text TurnStatus;
        public Image TurnMark;
        public GameObject CheckPill;
        [Tooltip("Optional (older layout).")] public TMP_Text LostWhite;
        [Tooltip("Optional (older layout).")] public TMP_Text LostBlack;
        [Tooltip("Optional (older layout).")] public GameObject PossessBadge;
        [Tooltip("Optional (older layout).")] public TMP_Text PossessLabel;

        [Header("Sanity wound (filled by Build UI)")]
        public RectTransform SanityPanel;
        public TMP_Text SanityTier;
        [Tooltip("Opening stages of the wound, from a scratch to a gash.")]
        public Sprite[] WoundFrames;
        public Image WoundTrack;
        public Image WoundA;
        public Image WoundB;
        public Image WoundGlow;
        public Image[] Drips;
        public Image WardMark;
        [Tooltip("Optional (older layout): a plain fill bar.")] public Image SanityFill;

        [Header("Items (filled by Build UI)")]
        public CanvasGroup ItemBar;
        public RectTransform[] ItemSlots;
        public Image[] ItemIcons;
        public TMP_Text[] ItemKeys;
        [Tooltip("Icon per item kind, used when an item has no icon of its own.")]
        public Sprite[] KindIcons;
        public CanvasGroup ItemNote;
        public TMP_Text ItemNoteTitle;
        public TMP_Text ItemNoteBody;

        [Header("Crosshair and hints (filled by Build UI)")]
        public RectTransform Crosshair;
        public Image CrosshairRing;
        public Image CrosshairDot;
        public CanvasGroup HoverGroup;
        public TMP_Text HoverText;
        public CanvasGroup PromptGroup;
        public TMP_Text PromptText;
        public CanvasGroup MoveListGroup;
        public TMP_Text MoveListText;

        [Header("Banner (filled by Build UI)")]
        public CanvasGroup BannerGroup;
        public RectTransform BannerRect;
        public TMP_Text BannerTitle;
        public TMP_Text BannerBody;
        public Image BannerLine;

        [Header("Overlays (filled by Build UI)")]
        public Image Vignette;
        public Image Pulse;
        public Image Blackout;
        public RectTransform WhisperRoot;
        public TMP_Text WhisperTemplate;

        [Header("Pause (filled by Build UI)")]
        public CanvasGroup PausePanel;
        public GameObject PauseButtons;
        public Button ResumeButton, RestartButton, ModeButton, ColorButton, MadnessButton, OptionsButton, ControlsButton, MenuButton, QuitButton;
        [Tooltip("The Options screen (difficulty, madness, camera motion, volumes). Opened by the pause menu's Options button.")]
        public OptionsPanel Options;
        public TMP_Text ModeLabel, ColorLabel, MadnessLabel;
        public GameObject ControlsPanel;
        public Button ControlsBackButton;
        [Tooltip("The Index (controls, madness, items). Opened by the pause menu's Index button.")]
        public IndexPanel Index;

        [Header("Promotion (filled by Build UI)")]
        public CanvasGroup PromotionPanel;
        public Button PromoQueen, PromoRook, PromoBishop, PromoKnight;

        [Header("Game over (filled by Build UI)")]
        public CanvasGroup GameOverPanel;
        public TMP_Text GameOverTitle;
        public TMP_Text GameOverReason;
        public Button RematchButton, GameOverMenuButton, GameOverQuitButton;

        /// <summary>Set by GameBootstrap before Init.</summary>
        [System.NonSerialized] public ItemDirector Items;

        // runtime
        private GameController controller;
        private MadnessDirector director;
        private SelectionController selection;
        private FirstPersonRig rig;
        private MadnessVisuals visuals;
        private bool pauseShown, promoShown, overShown;
        private float meterShown, promptAlpha, moveListAlpha, hoverAlpha, itemBarAlpha, wardAlpha;
        private float hintsUntil;
        private Vector2 bannerHome, turnHome, sanityHome, bannerTitleHome;
        private Coroutine bannerCo, noteCo;
        private readonly Dictionary<CanvasGroup, Coroutine> fades = new Dictionary<CanvasGroup, Coroutine>();
        private PieceColor lastSide;
        private bool cursorLockedBeforePromotion;
        private GameController.State lastState;
        private readonly StringBuilder sb = new StringBuilder(256);

        public void Init(GameController gc, MadnessDirector md, SelectionController sel, FirstPersonRig r, MadnessVisuals vis)
        {
            controller = gc;
            director = md;
            selection = sel;
            rig = r;
            visuals = vis;

            if (BannerRect != null) bannerHome = BannerRect.anchoredPosition;
            if (TurnCard != null) turnHome = TurnCard.anchoredPosition;
            if (SanityPanel != null) sanityHome = SanityPanel.anchoredPosition;
            if (BannerTitle != null) bannerTitleHome = BannerTitle.rectTransform.anchoredPosition;

            controller.MadnessHappened -= OnMadness;
            controller.MadnessHappened += OnMadness;
            controller.NewGameStarted -= OnNewGame;
            controller.NewGameStarted += OnNewGame;
            controller.Announced -= OnAnnounced;
            controller.Announced += OnAnnounced;
            if (visuals != null)
            {
                visuals.UseCanvasOverlay = true;
                visuals.WhisperSpawned -= OnWhisper;
                visuals.WhisperSpawned += OnWhisper;
                visuals.CursesCleared -= ClearWhispers;
                visuals.CursesCleared += ClearWhispers;
            }
            if (Items != null)
            {
                Items.ItemGained -= OnItemGained;
                Items.ItemGained += OnItemGained;
                Items.ItemUsed -= OnItemUsed;
                Items.ItemUsed += OnItemUsed;
            }

            Wire(ResumeButton, () => SetPaused(false));
            Wire(RestartButton, () => controller.NewGame());
            Wire(ModeButton, () => { controller.Mode = (MatchMode)(((int)controller.Mode + 1) % 3); controller.NewGame(); });
            Wire(ColorButton, () => { controller.HumanColor = controller.HumanColor.Opponent(); controller.NewGame(); });
            Wire(MadnessButton, () => { if (director != null) director.MadnessEnabled = !director.MadnessEnabled; RefreshPauseLabels(); });
            Wire(OptionsButton, () => ShowOptions(true));
            if (Options != null) Wire(Options.CloseButton, () => ShowOptions(false));
            Wire(ControlsButton, () => ShowControls(true));
            Wire(ControlsBackButton, () => ShowControls(false));
            Wire(MenuButton, GoToMenu);
            Wire(QuitButton, Quit);
            Wire(PromoQueen, () => controller.ChoosePromotion(PieceType.Queen));
            Wire(PromoRook, () => controller.ChoosePromotion(PieceType.Rook));
            Wire(PromoBishop, () => controller.ChoosePromotion(PieceType.Bishop));
            Wire(PromoKnight, () => controller.ChoosePromotion(PieceType.Knight));
            Wire(RematchButton, () => controller.NewGame());
            Wire(GameOverMenuButton, GoToMenu);
            Wire(GameOverQuitButton, Quit);

            bool hasMenu = !string.IsNullOrEmpty(MenuSceneName);
            if (MenuButton != null) MenuButton.gameObject.SetActive(hasMenu);
            if (GameOverMenuButton != null) GameOverMenuButton.gameObject.SetActive(hasMenu);

            HideInstant(PausePanel);
            HideInstant(PromotionPanel);
            HideInstant(GameOverPanel);
            if (BannerGroup != null) BannerGroup.alpha = 0f;
            if (ItemNote != null) ItemNote.alpha = 0f;
            if (ControlsPanel != null) ControlsPanel.SetActive(false);
            if (Options != null) Options.gameObject.SetActive(false);
            GameSettings.Load();
            if (WhisperTemplate != null) WhisperTemplate.gameObject.SetActive(false);
            if (CheckPill != null) CheckPill.SetActive(false);
            if (PossessBadge != null) PossessBadge.SetActive(false);
        }

        private void OnDestroy()
        {
            if (controller != null)
            {
                controller.MadnessHappened -= OnMadness;
                controller.NewGameStarted -= OnNewGame;
                controller.Announced -= OnAnnounced;
            }
            if (visuals != null)
            {
                visuals.WhisperSpawned -= OnWhisper;
                visuals.CursesCleared -= ClearWhispers;
            }
            if (Items != null)
            {
                Items.ItemGained -= OnItemGained;
                Items.ItemUsed -= OnItemUsed;
            }
        }

        private static void Wire(Button b, UnityEngine.Events.UnityAction a)
        {
            if (b == null) return;
            b.onClick.RemoveListener(a);
            b.onClick.AddListener(a);
        }

        // ------------------------------------------------------------------ events

        private void OnNewGame()
        {
            ShowBanner("Madness Chess", "Walk the board. Keep your mind.", Accent);
            meterShown = director != null ? director.Madness01 : 0f;
            hintsUntil = Time.unscaledTime + HintSeconds;
            if (ItemNote != null) ItemNote.alpha = 0f;
        }

        private void OnMadness(MadnessOutcome o) { ShowBanner(o.Title, o.Message, Accent); }

        private void OnAnnounced(string title, string message, Color color) { ShowBanner(title, message, color); }

        public void ShowBanner(string title, string body) { ShowBanner(title, body, Accent); }

        public void ShowBanner(string title, string body, Color color)
        {
            if (BannerGroup == null) return;
            if (bannerCo != null) StopCoroutine(bannerCo);
            bannerCo = StartCoroutine(BannerRoutine(title, body, color));
        }

        private IEnumerator BannerRoutine(string title, string body, Color color)
        {
            if (BannerTitle != null) BannerTitle.text = title;
            if (BannerBody != null) BannerBody.text = body;
            if (BannerLine != null) BannerLine.color = new Color(color.r, color.g, color.b, 0.9f);
            yield return UITween.PopIn(BannerGroup, BannerRect, bannerHome, new Vector2(0f, 24f), 0.4f);
            float end = Time.unscaledTime + BannerSeconds;
            while (Time.unscaledTime < end) yield return null;
            yield return UITween.Fade(BannerGroup, 0f, 0.7f);
            bannerCo = null;
        }

        private void OnWhisper(string text, Vector2 pos01, float life, int size)
        {
            if (WhisperTemplate == null || WhisperRoot == null) return;
            var t = Instantiate(WhisperTemplate, WhisperRoot);
            t.gameObject.SetActive(true);
            t.text = text;
            t.fontSize = size * 1.4f;
            var rt = t.rectTransform;
            Rect area = WhisperRoot.rect;
            rt.anchorMin = rt.anchorMax = Vector2.zero;
            rt.anchoredPosition = new Vector2(pos01.x * area.width, (1f - pos01.y) * area.height);
            rt.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-6f, 6f));
            StartCoroutine(WhisperRoutine(t, life));
        }

        private IEnumerator WhisperRoutine(TMP_Text t, float life)
        {
            Vector2 start = t.rectTransform.anchoredPosition;
            Color c = t.color;
            for (float a = 0f; a < 1f; a += Time.unscaledDeltaTime / Mathf.Max(0.1f, life))
            {
                if (t == null) yield break;
                c.a = Mathf.Sin(a * Mathf.PI) * 0.8f;
                t.color = c;
                t.rectTransform.anchoredPosition = start + new Vector2(Mathf.Sin(a * 7f) * 6f, a * 30f);
                yield return null;
            }
            if (t != null) Destroy(t.gameObject);
        }

        private void ClearWhispers()
        {
            if (WhisperRoot == null) return;
            for (int i = WhisperRoot.childCount - 1; i >= 0; i--)
            {
                Transform c = WhisperRoot.GetChild(i);
                if (WhisperTemplate != null && c == WhisperTemplate.transform) continue;
                Destroy(c.gameObject);
            }
        }

        private void OnItemGained(PieceColor side, int slot, ItemDefinition item)
        {
            if (!SideShown(side)) return;
            if (ItemSlots != null && slot < ItemSlots.Length && ItemSlots[slot] != null)
                StartCoroutine(UITween.Punch(ItemSlots[slot], 0.22f, 0.45f));
            if (ItemNote == null) return;
            if (noteCo != null) StopCoroutine(noteCo);
            noteCo = StartCoroutine(NoteRoutine(item));
        }

        private IEnumerator NoteRoutine(ItemDefinition item)
        {
            if (ItemNoteTitle != null)
            {
                ItemNoteTitle.text = item.Name;
                ItemNoteTitle.color = Color.Lerp(item.Tint, Color.white, 0.25f);
            }
            if (ItemNoteBody != null) ItemNoteBody.text = item.Description;
            yield return UITween.Fade(ItemNote, 1f, 0.25f);
            float end = Time.unscaledTime + ItemNoteSeconds;
            while (Time.unscaledTime < end) yield return null;
            yield return UITween.Fade(ItemNote, 0f, 0.6f);
            noteCo = null;
        }

        private void OnItemUsed(PieceColor side, int slot, ItemDefinition item)
        {
            if (!SideShown(side)) return;
            if (ItemSlots != null && slot < ItemSlots.Length && ItemSlots[slot] != null)
                StartCoroutine(UITween.Punch(ItemSlots[slot], -0.12f, 0.35f));
        }

        // ------------------------------------------------------------------ per frame

        private void Update()
        {
            if (controller == null || controller.Game == null) return;

            if (InputBridge.Pressed(GameKey.Pause) && controller.Current != GameController.State.GameOver)
            {
                if (ControlsPanel != null && ControlsPanel.activeSelf) ShowControls(false);
                else if (Options != null && Options.gameObject.activeSelf) ShowOptions(false);
                else SetPaused(!controller.IsPaused);
            }
            if (InputBridge.Pressed(GameKey.MoveList)) ShowMoveList = !ShowMoveList;
            if (InputBridge.Pressed(GameKey.Help)) { ShowPrompt = !ShowPrompt; hintsUntil = 0f; }

            HandlePromotionCursor();
            UpdatePanels();
            UpdateTurn();
            UpdateWound();
            UpdateItems();
            UpdateCrosshairAndHints();
            UpdateMoveList();
            UpdateOverlays();
        }

        private void HandlePromotionCursor()
        {
            var state = controller.Current;
            if (state == GameController.State.Promotion && lastState != GameController.State.Promotion)
            {
                cursorLockedBeforePromotion = rig.CursorLocked;
                rig.SetCursorLocked(false);
            }
            else if (state != GameController.State.Promotion && lastState == GameController.State.Promotion && cursorLockedBeforePromotion && !controller.IsPaused)
            {
                rig.SetCursorLocked(true);
            }
            lastState = state;
        }

        private void UpdatePanels()
        {
            bool over = controller.Current == GameController.State.GameOver;
            bool pause = controller.IsPaused && !over;
            bool promo = controller.Current == GameController.State.Promotion && !pause;

            if (pause != pauseShown) { pauseShown = pause; if (pause) { ShowControls(false); RefreshPauseLabels(); } Show(PausePanel, pause); }
            if (promo != promoShown) { promoShown = promo; Show(PromotionPanel, promo); }
            if (over != overShown)
            {
                overShown = over;
                if (over) FillGameOver();
                Show(GameOverPanel, over);
            }
            float hudTarget = pause || over ? 0f : (promo ? 0.4f : 1f);
            if (Hud != null) Hud.alpha = Mathf.MoveTowards(Hud.alpha, hudTarget, Time.unscaledDeltaTime * 4f);
        }

        /// <summary>Which side's items and turn wording the HUD is about.</summary>
        private PieceColor ShownSide
        {
            get { return controller.Mode == MatchMode.HumanVsAI ? controller.HumanColor : controller.Game.SideToMove; }
        }

        private bool SideShown(PieceColor side) { return side == ShownSide; }

        private void UpdateTurn()
        {
            ChessGame g = controller.Game;
            bool vsAI = controller.Mode == MatchMode.HumanVsAI;
            if (TurnTitle != null)
            {
                string title;
                if (vsAI) title = g.SideToMove == controller.HumanColor ? "Your move" : "Opponent's move";
                else title = g.SideToMove.Name() + " to move";
                TurnTitle.text = title;
                if (g.SideToMove != lastSide)
                {
                    lastSide = g.SideToMove;
                    StartCoroutine(UITween.Punch(TurnTitle.rectTransform, 0.06f, 0.35f));
                }
            }
            if (TurnMark != null)
            {
                Color c = g.SideToMove == PieceColor.White ? WhiteSide : BlackSide;
                TurnMark.color = Color.Lerp(TurnMark.color, c, 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime));
            }
            if (TurnStatus != null)
            {
                string status = "";
                bool possessing = rig != null && rig.Possessed != null;
                switch (controller.Current)
                {
                    case GameController.State.AIThinking:
                        status = "thinking" + new string('.', 1 + (int)(Time.unscaledTime * 2.5f) % 3);
                        break;
                    case GameController.State.Promotion:
                        status = "choose a promotion";
                        break;
                    case GameController.State.HumanTurn:
                        if (g.ExtraMovePending) status = "frenzy: you move twice";
                        break;
                }
                if (status.Length == 0 && possessing)
                    status = "inside the " + rig.Possessed.Side.Name().ToLowerInvariant() + " " + rig.Possessed.Type.ToString().ToLowerInvariant();
                TurnStatus.text = status;
            }
            if (CheckPill != null)
            {
                bool check = !g.IsOver && g.InCheck;
                if (CheckPill.activeSelf != check) CheckPill.SetActive(check);
                if (check)
                {
                    var cg = CheckPill.GetComponent<CanvasGroup>();
                    float pulse = 0.65f + 0.35f * Mathf.Sin(Time.unscaledTime * 6f);
                    if (cg != null) cg.alpha = pulse;
                }
            }
            if (LostWhite != null) LostWhite.text = "";
            if (LostBlack != null) LostBlack.text = "";
            if (PossessLabel != null && PossessBadge != null && PossessBadge.activeSelf) PossessBadge.SetActive(false);
            if (TurnCard != null) TurnCard.anchoredPosition = turnHome + Jitter(1.5f);
        }

        private void UpdateWound()
        {
            if (director == null) return;
            if (SanityPanel != null && SanityPanel.gameObject.activeSelf != director.MadnessEnabled)
                SanityPanel.gameObject.SetActive(director.MadnessEnabled);
            if (!director.MadnessEnabled) return;

            float t = Time.unscaledTime;
            meterShown = Mathf.MoveTowards(meterShown, director.Madness01, Time.unscaledDeltaTime * 0.4f);
            float m = meterShown;
            float beat = director.Tier >= 3 ? Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * 7.5f)), 12f) : 0f;
            Color blood = Color.Lerp(MeterCalm, MeterMad, Mathf.SmoothStep(0f, 1f, m));
            blood = Color.Lerp(blood, Color.white, beat * 0.12f);

            // The wound opens through its stages; two frames cross-fade so it grows smoothly.
            if (WoundFrames != null && WoundFrames.Length > 0 && WoundA != null)
            {
                float f = m * (WoundFrames.Length - 1);
                int a = Mathf.Clamp(Mathf.FloorToInt(f), 0, WoundFrames.Length - 1);
                int b = Mathf.Min(a + 1, WoundFrames.Length - 1);
                if (WoundA.sprite != WoundFrames[a]) WoundA.sprite = WoundFrames[a];
                WoundA.color = blood;
                if (WoundB != null)
                {
                    if (WoundB.sprite != WoundFrames[b]) WoundB.sprite = WoundFrames[b];
                    WoundB.color = new Color(blood.r, blood.g, blood.b, b == a ? 0f : f - a);
                }
            }
            if (WoundGlow != null)
            {
                WoundGlow.color = new Color(MeterMad.r, MeterMad.g * 0.5f, MeterMad.b * 0.5f, 0.08f + 0.5f * m + beat * 0.25f);
                WoundGlow.rectTransform.localScale = new Vector3(Mathf.Lerp(0.3f, 1f, m), Mathf.Lerp(0.7f, 1.1f, m), 1f);
            }
            if (Drips != null)
            {
                for (int i = 0; i < Drips.Length; i++)
                {
                    if (Drips[i] == null) continue;
                    float from = DripFrom != null && i < DripFrom.Length ? DripFrom[i] : 0.5f + i * 0.15f;
                    float run = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(from, from + 0.15f, m));
                    Drips[i].fillAmount = run * (0.82f + 0.18f * Mathf.Sin(t * 0.6f + i * 2.1f));
                    Drips[i].color = blood;
                }
            }
            if (SanityFill != null)
            {
                if (SanityFill.type == Image.Type.Filled) SanityFill.fillAmount = m;
                SanityFill.color = blood;
            }
            if (SanityTier != null)
            {
                SanityTier.text = director.TierName.ToUpperInvariant();
                SanityTier.color = Color.Lerp(new Color(0.92f, 0.88f, 0.86f, 0.85f), MeterMad, Mathf.Clamp01((m - 0.35f) * 1.8f));
            }
            if (WardMark != null)
            {
                wardAlpha = Mathf.MoveTowards(wardAlpha, director.Wards > 0 ? 1f : 0f, Time.unscaledDeltaTime * 3f);
                Color w = WardMark.color;
                w.a = wardAlpha * (0.75f + 0.25f * Mathf.Sin(t * 2.2f));
                WardMark.color = w;
            }
            if (SanityPanel != null)
            {
                SanityPanel.localScale = Vector3.one * (1f + beat * 0.03f);
                SanityPanel.anchoredPosition = sanityHome + Jitter(3f);
            }
        }

        private void UpdateItems()
        {
            bool active = Items != null && Items.Active;
            bool menus = controller.IsPaused || controller.Current == GameController.State.GameOver;
            itemBarAlpha = Mathf.MoveTowards(itemBarAlpha, active && !menus ? 1f : 0f, Time.unscaledDeltaTime * 4f);
            if (ItemBar != null)
            {
                ItemBar.alpha = itemBarAlpha;
                if (ItemBar.gameObject.activeSelf != active) ItemBar.gameObject.SetActive(active);
            }
            if (!active || ItemSlots == null) return;

            PieceColor side = ShownSide;
            bool usable = controller.AcceptingInput && controller.IsHumanTurn && controller.Game.SideToMove == side;
            for (int i = 0; i < ItemSlots.Length; i++)
            {
                if (ItemSlots[i] == null) continue;
                bool exists = i < Items.SlotCount;
                if (ItemSlots[i].gameObject.activeSelf != exists) ItemSlots[i].gameObject.SetActive(exists);
                if (!exists) continue;
                ItemDefinition item = Items.Get(side, i);
                Image icon = ItemIcons != null && i < ItemIcons.Length ? ItemIcons[i] : null;
                if (icon != null)
                {
                    if (item != null)
                    {
                        Sprite s = item.Icon;
                        if (s == null && KindIcons != null && (int)item.Kind < KindIcons.Length) s = KindIcons[(int)item.Kind];
                        if (s != null && icon.sprite != s) icon.sprite = s;
                    }
                    Color c = item != null ? item.Tint : Color.white;
                    c.a = item == null ? 0f : (usable ? 1f : 0.45f);
                    icon.color = Color.Lerp(icon.color, c, 1f - Mathf.Exp(-12f * Time.unscaledDeltaTime));
                }
                TMP_Text key = ItemKeys != null && i < ItemKeys.Length ? ItemKeys[i] : null;
                if (key != null) key.alpha = item != null && usable ? 0.9f : 0.3f;
            }
        }

        private Vector2 Jitter(float pixels)
        {
            if (director == null) return Vector2.zero;
            float m = director.Madness01;
            if (m < GlitchFrom) return Vector2.zero;
            float k = (m - GlitchFrom) / Mathf.Max(0.01f, 1f - GlitchFrom);
            // Mostly still, with sudden twitches.
            if (Mathf.PerlinNoise(Time.unscaledTime * 3f, 7.7f) > 0.72f - 0.2f * k)
                return new Vector2(Random.Range(-1f, 1f), Random.Range(-1f, 1f)) * pixels * (1f + 3f * k);
            return Vector2.zero;
        }

        private void UpdateCrosshairAndHints()
        {
            bool menus = controller.IsPaused || controller.Current == GameController.State.GameOver || controller.Current == GameController.State.Promotion;
            bool firstPerson = rig != null && rig.CursorLocked && rig.CurrentMode != FirstPersonRig.Mode.Overview && !rig.InCinematic;
            if (Crosshair != null) Crosshair.gameObject.SetActive(firstPerson && !menus);

            ChessGame g = controller.Game;
            int hov = selection != null ? selection.HoverSquare : -1;
            int sel = selection != null ? selection.SelectedSquare : -1;
            Piece hp = hov >= 0 ? g.Board[hov] : Piece.Empty;
            bool accepting = controller.AcceptingInput;
            bool target = accepting && sel >= 0 && hov >= 0 && g.IsLegalTarget(sel, hov);

            // Crosshair state
            Color ring = CrosshairIdle;
            float scale = 1f;
            if (accepting && hov >= 0)
            {
                if (target) { ring = hp.IsEmpty ? CrosshairMove : CrosshairCapture; scale = 1.3f; }
                else if (hp.Is(g.SideToMove)) { ring = CrosshairSelectable; scale = 1.15f; }
            }
            float k = 1f - Mathf.Exp(-14f * Time.unscaledDeltaTime);
            if (CrosshairRing != null)
            {
                CrosshairRing.color = Color.Lerp(CrosshairRing.color, ring, k);
                float s = Mathf.Lerp(CrosshairRing.rectTransform.localScale.x, scale, k);
                CrosshairRing.rectTransform.localScale = new Vector3(s, s, 1f);
            }
            if (CrosshairDot != null) CrosshairDot.color = Color.Lerp(CrosshairDot.color, ring, k);

            // One short line under the crosshair: what you are looking at, or what a click will do.
            string hoverText = null;
            if (firstPerson && !menus && hov >= 0)
            {
                Board b = g.Board;
                PieceView v = selection.HoverPiece;
                string kind = v != null && v.Disguised ? "???" : hp.Type.ToString().ToLowerInvariant();
                if (target) hoverText = hp.IsEmpty ? "move to " + Sq.Name(hov) : "<color=#FF5A5A>capture the " + kind + "</color>";
                else if (!hp.IsEmpty)
                {
                    hoverText = hp.Color.Name().ToLowerInvariant() + " " + kind;
                    if (b.IsFrozen(hp)) hoverText += "  <alpha=#88>paralysed";
                }
                else if (b.IsHole(hov)) hoverText = "<alpha=#AA>a hole in the board";
            }
            hoverAlpha = Mathf.MoveTowards(hoverAlpha, hoverText != null ? 1f : 0f, Time.unscaledDeltaTime * 8f);
            if (HoverGroup != null) HoverGroup.alpha = hoverAlpha;
            if (HoverText != null && hoverText != null) HoverText.text = hoverText;

            // Key hints (bottom left): at the start of a match, or while H is on.
            string prompt = null;
            if (!menus && (ShowPrompt || Time.unscaledTime < hintsUntil))
            {
                bool items = Items != null && Items.Active;
                if (rig != null && rig.CurrentMode == FirstPersonRig.Mode.Overview)
                    prompt = Key("Click") + "select / move   " + Key("A D") + "orbit   " + Key("Tab") + "first person";
                else
                {
                    prompt = Key("WASD") + "walk     " + Key("Click") + "select / move     " + Key("F") + (rig != null && rig.Possessed != null ? "leave body" : "possess")
                             + "\n" + Key("Tab") + "overview     " + (items ? Key("1 2 3") + "items     " : "") + Key("H") + "hints     " + Key("Esc") + "menu";
                }
            }
            promptAlpha = Mathf.MoveTowards(promptAlpha, prompt != null ? 1f : 0f, Time.unscaledDeltaTime * (prompt != null ? 6f : 1.5f));
            if (PromptGroup != null) PromptGroup.alpha = promptAlpha;
            if (PromptText != null && prompt != null) PromptText.text = prompt;
        }

        private static string Key(string k) { return "<b><color=#FFFFFF>" + k + "</color></b>  "; }

        private void UpdateMoveList()
        {
            if (MoveListGroup == null || MoveListText == null) return;
            moveListAlpha = Mathf.MoveTowards(moveListAlpha, ShowMoveList ? 1f : 0f, Time.unscaledDeltaTime * 6f);
            MoveListGroup.alpha = moveListAlpha;
            if (moveListAlpha <= 0f) return;
            var hist = controller.Game.History;
            sb.Length = 0;
            int start = Mathf.Max(0, hist.Count - 12);
            for (int i = start; i < hist.Count; i++)
            {
                var rec = hist[i];
                sb.Append("<alpha=#77>").Append(rec.MoveNumber).Append(rec.Mover == PieceColor.White ? ".  " : "...  ").Append("<alpha=#FF>").Append(rec.San);
                if (rec.ExtraMoveFollows) sb.Append("  <alpha=#77>frenzy");
                sb.Append('\n');
            }
            MoveListText.text = hist.Count == 0 ? "<alpha=#77>No moves yet" : sb.ToString();
        }

        private void UpdateOverlays()
        {
            if (visuals == null) return;
            if (Vignette != null) Vignette.color = new Color(VignetteTint.r, VignetteTint.g, VignetteTint.b, visuals.VignetteAlpha);
            if (Pulse != null) Pulse.color = new Color(MeterMad.r, 0f, 0f, visuals.HeartbeatAlpha);
            if (Blackout != null) Blackout.color = new Color(0f, 0f, 0f, visuals.BlackoutAmount * 0.55f);
            if (BannerTitle != null) BannerTitle.rectTransform.anchoredPosition = bannerTitleHome + Jitter(4f);
        }

        // ------------------------------------------------------------------ panels

        private void Show(CanvasGroup g, bool show)
        {
            if (g == null) return;
            Coroutine running;
            if (fades.TryGetValue(g, out running) && running != null) StopCoroutine(running);
            g.interactable = show;
            g.blocksRaycasts = show;
            if (show) g.gameObject.SetActive(true);
            fades[g] = StartCoroutine(UITween.Fade(g, show ? 1f : 0f, show ? 0.3f : 0.2f));
            if (show)
            {
                var card = g.transform.Find("Card") as RectTransform;
                if (card != null) StartCoroutine(UITween.Punch(card, 0.025f, 0.35f));
            }
        }

        private static void HideInstant(CanvasGroup g)
        {
            if (g == null) return;
            g.alpha = 0f;
            g.interactable = false;
            g.blocksRaycasts = false;
        }

        public void SetPaused(bool paused)
        {
            controller.IsPaused = paused;
            rig.InputEnabled = !paused;
            rig.SetCursorLocked(!paused && rig.CurrentMode != FirstPersonRig.Mode.Overview);
        }

        private void ShowControls(bool show)
        {
            if (ControlsPanel != null) ControlsPanel.SetActive(show);
            if (show && Index != null) Index.Open();
            if (PauseButtons != null) PauseButtons.SetActive(!show);
        }

        private void ShowOptions(bool show)
        {
            if (Options == null) return;
            if (show) Options.Open();
            else Options.gameObject.SetActive(false);
            if (PauseButtons != null) PauseButtons.SetActive(!show);
            if (!show) RefreshPauseLabels();
        }

        private void RefreshPauseLabels()
        {
            if (ModeLabel != null) ModeLabel.text = "Mode: " + ModeName(controller.Mode);
            if (ColorLabel != null) ColorLabel.text = "Play as: " + controller.HumanColor.Name();
            if (ColorButton != null) ColorButton.gameObject.SetActive(controller.Mode == MatchMode.HumanVsAI);
            if (MadnessLabel != null) MadnessLabel.text = "Madness: " + (director != null && director.MadnessEnabled ? "On" : "Off");
        }

        private static string ModeName(MatchMode m)
        {
            switch (m)
            {
                case MatchMode.HumanVsAI: return "vs Computer";
                case MatchMode.HumanVsHuman: return "Two players";
                default: return "Watch AI vs AI";
            }
        }

        private void FillGameOver()
        {
            ChessGame g = controller.Game;
            if (GameOverTitle != null)
            {
                string t = g.Result == GameResult.Draw ? "Draw" : (g.Result == GameResult.WhiteWins ? "White wins" : "Black wins");
                if (controller.Mode == MatchMode.HumanVsAI && g.Result != GameResult.Draw)
                    t = (g.Result == GameResult.WhiteWins) == (controller.HumanColor == PieceColor.White) ? "You win" : "You lose";
                GameOverTitle.text = t;
            }
            if (GameOverReason != null)
                GameOverReason.text = g.ResultReason + (director != null && director.MadnessEnabled ? "   <alpha=#77>|<alpha=#FF>   final sanity: " + director.TierName.ToLowerInvariant() : "");
        }

        private void GoToMenu()
        {
            if (string.IsNullOrEmpty(MenuSceneName)) return;
            controller.IsPaused = false;
            if (rig != null) rig.SetCursorLocked(false);
            SceneManager.LoadScene(MenuSceneName);
        }

        private static void Quit()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }
    }
}
