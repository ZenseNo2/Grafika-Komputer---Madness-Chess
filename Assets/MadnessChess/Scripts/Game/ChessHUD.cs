using System.Text;
using MadnessChess.Core;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace MadnessChess
{
    /// <summary>
    /// Placeholder HUD drawn with IMGUI (no Canvas or TextMeshPro setup needed).
    /// Day 5 of the guide replaces the important parts with a proper uGUI/TMP HUD.
    /// </summary>
    public class ChessHUD : MonoBehaviour
    {
        [Header("References (auto-filled by GameBootstrap)")]
        public GameController Controller;
        public MadnessDirector Director;
        public SelectionController Selection;
        public FirstPersonRig Rig;

        [Header("Options")]
        public bool ShowHelp = true;
        public bool ShowMoveList = true;
        public float BannerSeconds = 5f;
        public Color AccentColor = new Color(0.85f, 0.15f, 0.25f);
        [Tooltip("Name of your main menu scene (must be in Build Settings). Empty = the Quit button quits the game.")]
        public string MenuSceneName = "";

        private string bannerTitle = "", bannerText = "";
        private float bannerTime = -100f;
        private bool stylesReady;
        private GUIStyle panel, label, small, header, bannerTitleStyle, bannerTextStyle, centerLabel, button;
        private Texture2D panelTex;
        private bool cursorWasLockedBeforePromotion;
        private GameController.State lastState;

        public void Init()
        {
            if (Controller != null)
            {
                Controller.MadnessHappened -= OnMadness;
                Controller.MadnessHappened += OnMadness;
                Controller.NewGameStarted -= OnNewGame;
                Controller.NewGameStarted += OnNewGame;
            }
        }

        private void OnDestroy()
        {
            if (Controller != null)
            {
                Controller.MadnessHappened -= OnMadness;
                Controller.NewGameStarted -= OnNewGame;
            }
            if (panelTex != null) Destroy(panelTex);
        }

        private void OnNewGame()
        {
            ShowBanner("Madness Chess", "Walk the board. Keep your mind.");
        }

        private void OnMadness(MadnessOutcome o)
        {
            ShowBanner(o.Title, o.Message);
        }

        public void ShowBanner(string title, string text)
        {
            bannerTitle = title;
            bannerText = text;
            bannerTime = Time.time;
        }

        private void Update()
        {
            if (Controller == null || Rig == null) return;

            if (InputBridge.Pressed(GameKey.Pause) && Controller.Current != GameController.State.GameOver) SetPaused(!Controller.IsPaused);
            if (InputBridge.Pressed(GameKey.Help)) ShowHelp = !ShowHelp;

            // Free the mouse for the promotion buttons, then grab it again.
            var state = Controller.Current;
            if (state == GameController.State.Promotion && lastState != GameController.State.Promotion)
            {
                cursorWasLockedBeforePromotion = Rig.CursorLocked;
                Rig.SetCursorLocked(false);
            }
            else if (state != GameController.State.Promotion && lastState == GameController.State.Promotion && cursorWasLockedBeforePromotion)
            {
                Rig.SetCursorLocked(true);
            }
            lastState = state;
        }

        public void SetPaused(bool paused)
        {
            Controller.IsPaused = paused;
            Rig.InputEnabled = !paused;
            Rig.SetCursorLocked(!paused && Rig.CurrentMode != FirstPersonRig.Mode.Overview);
        }

        // ------------------------------------------------------------------ drawing

        private void EnsureStyles()
        {
            if (stylesReady) return;
            panelTex = new Texture2D(1, 1);
            panelTex.SetPixel(0, 0, new Color(0.03f, 0.02f, 0.04f, 0.72f));
            panelTex.Apply();

            panel = new GUIStyle(GUI.skin.box);
            panel.normal.background = panelTex;
            panel.padding = new RectOffset(14, 14, 10, 10);

            label = new GUIStyle(GUI.skin.label) { fontSize = 20, richText = true, wordWrap = true };
            label.normal.textColor = new Color(0.92f, 0.9f, 0.88f);
            small = new GUIStyle(label) { fontSize = 16 };
            small.normal.textColor = new Color(0.75f, 0.72f, 0.72f);
            header = new GUIStyle(label) { fontSize = 24, fontStyle = FontStyle.Bold };
            centerLabel = new GUIStyle(label) { alignment = TextAnchor.MiddleCenter };
            bannerTitleStyle = new GUIStyle(label) { fontSize = 46, fontStyle = FontStyle.Bold, alignment = TextAnchor.MiddleCenter };
            bannerTextStyle = new GUIStyle(label) { fontSize = 24, alignment = TextAnchor.UpperCenter };
            button = new GUIStyle(GUI.skin.button) { fontSize = 22 };
            stylesReady = true;
        }

        private void OnGUI()
        {
            if (Controller == null || Controller.Game == null) return;
            EnsureStyles();

            Matrix4x4 oldMatrix = GUI.matrix;
            float s = Screen.height / 1080f;
            GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(s, s, 1f));
            float w = Screen.width / s, h = 1080f;

            DrawCrosshair(w, h);
            DrawTurnPanel();
            DrawMeter(w);
            if (ShowMoveList) DrawMoveList();
            DrawHoverInfo(w, h);
            DrawBanner(w);
            if (ShowHelp) DrawHelp(h);

            if (Controller.Current == GameController.State.Promotion) DrawPromotion(w, h);
            if (Controller.Current == GameController.State.GameOver) DrawGameOver(w, h);
            else if (Controller.IsPaused) DrawPause(w, h);

            GUI.matrix = oldMatrix;
        }

        private void DrawCrosshair(float w, float h)
        {
            if (Rig == null || !Rig.CursorLocked || Rig.CurrentMode == FirstPersonRig.Mode.Overview) return;
            Color c = new Color(1f, 1f, 1f, 0.8f);
            if (Selection != null && Selection.HoverSquare >= 0)
            {
                var g = Controller.Game;
                if (Selection.SelectedSquare >= 0 && g.IsLegalTarget(Selection.SelectedSquare, Selection.HoverSquare))
                    c = new Color(0.3f, 1f, 0.5f, 0.95f);
                else if (g.Board[Selection.HoverSquare].Is(g.SideToMove) && Controller.AcceptingInput)
                    c = new Color(1f, 0.85f, 0.25f, 0.95f);
            }
            Color old = GUI.color;
            GUI.color = c;
            float cx = w * 0.5f, cy = h * 0.5f;
            GUI.DrawTexture(new Rect(cx - 9, cy - 1, 18, 2), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx - 1, cy - 9, 2, 18), Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void DrawTurnPanel()
        {
            ChessGame g = Controller.Game;
            GUILayout.BeginArea(new Rect(20, 20, 420, 210), panel);
            GUILayout.Label("<color=#d9263f>MADNESS</color> CHESS", header);
            int moveNo = g.Board.FullmoveNumber;
            GUILayout.Label("Move " + moveNo + " - <b>" + g.SideToMove.Name() + "</b> to move", label);

            string status;
            switch (Controller.Current)
            {
                case GameController.State.AIThinking: status = "The opponent is thinking..."; break;
                case GameController.State.Animating: status = "..."; break;
                case GameController.State.Promotion: status = "Choose a promotion"; break;
                case GameController.State.GameOver: status = "Game over"; break;
                default: status = Controller.Mode == MatchMode.HumanVsHuman ? g.SideToMove.Name() + "'s turn" : "Your turn"; break;
            }
            if (!g.IsOver && g.InCheck) status = "<color=#ff4040><b>CHECK!</b></color>  " + status;
            if (g.ExtraMovePending) status += "  <color=#c070ff>(Frenzy: two moves)</color>";
            GUILayout.Label(status, label);
            GUILayout.Label("White lost: " + LostString(g, PieceColor.White), small);
            GUILayout.Label("Black lost: " + LostString(g, PieceColor.Black), small);
            if (Rig != null && Rig.Possessed != null)
                GUILayout.Label("<color=#c070ff>Inside: " + Rig.Possessed.Side.Name() + " " + Rig.Possessed.Type + " (F to leave)</color>", small);
            GUILayout.EndArea();
        }

        private static string LostString(ChessGame g, PieceColor c)
        {
            var lost = g.Lost(c);
            if (lost.Count == 0) return "-";
            var sb = new StringBuilder();
            foreach (var p in lost) sb.Append(Piece.ToFenChar(p.Type, PieceColor.White)).Append(' ');
            return sb.ToString();
        }

        private void DrawMeter(float w)
        {
            if (Director == null || !Director.MadnessEnabled) return;
            float m = Director.Madness01;
            float jitter = Director.Tier >= 3 ? Mathf.Sin(Time.time * 40f) * 2f * m : 0f;
            Rect r = new Rect(w - 400 + jitter, 20, 380, 92);
            GUI.Box(r, GUIContent.none, panel);
            GUI.Label(new Rect(r.x + 14, r.y + 8, 352, 30), "SANITY  -  <b>" + Director.TierName + "</b>", label);
            Rect bar = new Rect(r.x + 14, r.y + 48, 352, 24);
            Color old = GUI.color;
            GUI.color = new Color(0.15f, 0.12f, 0.15f, 1f);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
            GUI.color = Color.Lerp(new Color(0.45f, 0.35f, 0.9f), new Color(0.95f, 0.05f, 0.1f), m);
            GUI.DrawTexture(new Rect(bar.x, bar.y, bar.width * m, bar.height), Texture2D.whiteTexture);
            GUI.color = new Color(1f, 1f, 1f, 0.35f);
            for (int i = 1; i < 5; i++) GUI.DrawTexture(new Rect(bar.x + bar.width * i / 5f, bar.y, 1, bar.height), Texture2D.whiteTexture);
            GUI.color = old;
        }

        private void DrawMoveList()
        {
            var hist = Controller.Game.History;
            if (hist.Count == 0) return;
            var sb = new StringBuilder();
            int start = Mathf.Max(0, hist.Count - 16);
            for (int i = start; i < hist.Count; i++)
            {
                var rec = hist[i];
                sb.Append(rec.Mover == PieceColor.White ? "<color=#f0e6d0>" : "<color=#a090a0>");
                sb.Append(rec.MoveNumber).Append(rec.Mover == PieceColor.White ? ". " : "... ").Append(rec.San);
                if (rec.ExtraMoveFollows) sb.Append(" (frenzy)");
                sb.Append("</color>\n");
            }
            GUILayout.BeginArea(new Rect(20, 245, 240, 440), panel);
            GUILayout.Label("Moves", small);
            GUILayout.Label(sb.ToString(), small);
            GUILayout.EndArea();
        }

        private void DrawHoverInfo(float w, float h)
        {
            if (Selection == null || Selection.HoverSquare < 0) return;
            if (Rig != null && Rig.CurrentMode == FirstPersonRig.Mode.Overview) return;
            Board b = Controller.Game.Board;
            int sq = Selection.HoverSquare;
            Piece p = b[sq];
            string text;
            if (p.IsEmpty) text = Sq.Name(sq) + (b.IsHole(sq) ? "  <color=#c070ff>(hole)</color>" : "");
            else
            {
                PieceView v = Selection.HoverPiece;
                if (v != null && v.Disguised) text = p.Color.Name() + " <color=#c070ff>???</color>  " + Sq.Name(sq);
                else text = p.Color.Name() + " " + p.Type + "  " + Sq.Name(sq);
                if (b.IsFrozen(p)) text += "  <color=#8cd8ff>(paralysed)</color>";
            }
            GUI.Label(new Rect(w * 0.5f - 250, h * 0.5f + 22, 500, 32), text, centerLabel);
        }

        private void DrawBanner(float w)
        {
            float age = Time.time - bannerTime;
            if (age > BannerSeconds) return;
            float a = Mathf.Clamp01(age * 3f) * Mathf.Clamp01((BannerSeconds - age) * 1.5f);
            Color old = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, a);
            float shake = Mathf.Max(0f, 1f - age * 2f) * 6f;
            Rect tr = new Rect(w * 0.5f - 500 + Random.Range(-shake, shake), 150, 1000, 64);
            var c = bannerTitleStyle.normal.textColor;
            bannerTitleStyle.normal.textColor = AccentColor;
            GUI.Label(tr, bannerTitle, bannerTitleStyle);
            bannerTitleStyle.normal.textColor = c;
            GUI.Label(new Rect(w * 0.5f - 450, 218, 900, 90), bannerText, bannerTextStyle);
            GUI.color = old;
        }

        private void DrawHelp(float h)
        {
            const string text =
                "<b>WASD</b> walk   <b>Shift</b> run   <b>Mouse</b> look\n" +
                "<b>Left click</b> select / move   <b>Right click</b> cancel\n" +
                "<b>F</b> possess the piece you look at   <b>Tab</b> overview\n" +
                "<b>Esc</b> pause   <b>H</b> hide help   <b>M</b> force madness (debug)";
            GUILayout.BeginArea(new Rect(20, h - 150, 620, 130), panel);
            GUILayout.Label(text, small);
            GUILayout.EndArea();
        }

        private void DrawPromotion(float w, float h)
        {
            GUILayout.BeginArea(new Rect(w * 0.5f - 260, h * 0.5f - 110, 520, 220), panel);
            GUILayout.Label("Promote your pawn", header);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("1  Queen", button, GUILayout.Height(60))) Controller.ChoosePromotion(PieceType.Queen);
            if (GUILayout.Button("2  Rook", button, GUILayout.Height(60))) Controller.ChoosePromotion(PieceType.Rook);
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("3  Bishop", button, GUILayout.Height(60))) Controller.ChoosePromotion(PieceType.Bishop);
            if (GUILayout.Button("4  Knight", button, GUILayout.Height(60))) Controller.ChoosePromotion(PieceType.Knight);
            GUILayout.EndHorizontal();
            GUILayout.EndArea();
        }

        private void DrawPause(float w, float h)
        {
            GUILayout.BeginArea(new Rect(w * 0.5f - 230, h * 0.5f - 260, 460, 520), panel);
            GUILayout.Label("Paused", header);
            if (GUILayout.Button("Resume", button, GUILayout.Height(54))) SetPaused(false);
            if (GUILayout.Button("Restart", button, GUILayout.Height(54))) Controller.NewGame();
            if (GUILayout.Button("Mode: " + ModeName(Controller.Mode), button, GUILayout.Height(54)))
            {
                Controller.Mode = (MatchMode)(((int)Controller.Mode + 1) % 3);
                Controller.NewGame();
            }
            if (Controller.Mode == MatchMode.HumanVsAI && GUILayout.Button("Play as: " + Controller.HumanColor.Name(), button, GUILayout.Height(54)))
            {
                Controller.HumanColor = Controller.HumanColor.Opponent();
                Controller.NewGame();
            }
            if (Director != null && GUILayout.Button("Madness: " + (Director.MadnessEnabled ? "ON" : "OFF"), button, GUILayout.Height(54)))
                Director.MadnessEnabled = !Director.MadnessEnabled;
            if (!string.IsNullOrEmpty(MenuSceneName) && GUILayout.Button("Main menu", button, GUILayout.Height(54)))
                GoToMenu();
            if (GUILayout.Button("Quit", button, GUILayout.Height(54)))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
            GUILayout.EndArea();
        }

        private void GoToMenu()
        {
            Controller.IsPaused = false;
            if (Rig != null) Rig.SetCursorLocked(false);
            SceneManager.LoadScene(MenuSceneName);
        }

        private static string ModeName(MatchMode m)
        {
            switch (m)
            {
                case MatchMode.HumanVsAI: return "vs Computer";
                case MatchMode.HumanVsHuman: return "Hotseat (2 players)";
                default: return "Watch (AI vs AI)";
            }
        }

        private void DrawGameOver(float w, float h)
        {
            ChessGame g = Controller.Game;
            string result = g.Result == GameResult.Draw ? "Draw" : (g.Result == GameResult.WhiteWins ? "White wins" : "Black wins");
            GUILayout.BeginArea(new Rect(w * 0.5f - 260, h * 0.5f - 150, 520, 300), panel);
            GUILayout.Label(result, header);
            GUILayout.Label(g.ResultReason + (Director != null ? "\nFinal sanity: " + Director.TierName : ""), label);
            if (GUILayout.Button("Play again (R)", button, GUILayout.Height(56))) Controller.NewGame();
            if (!string.IsNullOrEmpty(MenuSceneName) && GUILayout.Button("Main menu", button, GUILayout.Height(56))) GoToMenu();
            GUILayout.EndArea();
        }
    }
}
