using System;
using System.Collections;
using System.Threading.Tasks;
using MadnessChess.Core;
using UnityEngine;

namespace MadnessChess
{
    public enum MatchMode { HumanVsAI, HumanVsHuman, AIVsAI }

    /// <summary>
    /// Turn flow: human input or AI thinking -> move animation -> madness check -> next turn.
    /// </summary>
    public class GameController : MonoBehaviour
    {
        public enum State { Idle, HumanTurn, Animating, AIThinking, Promotion, GameOver }

        [Header("Match")]
        public MatchMode Mode = MatchMode.HumanVsAI;
        public PieceColor HumanColor = PieceColor.White;
        [Tooltip("Optional custom start position (FEN). Leave empty for the normal start.")]
        public string StartFen = "";

        [Header("AI")]
        [Range(1, 5)] public int AIDepth = 3;
        public int AIThinkTimeMs = 1500;
        [Tooltip("Minimum seconds the AI 'thinks' so moves don't happen instantly.")]
        public float AIMinDelay = 0.8f;
        [Range(0f, 1f)] public float AIBlunderChance = 0.05f;

        [Header("Hotseat")]
        [Tooltip("In Human vs Human, move the camera to the side whose turn it is.")]
        public bool FlipCameraEachTurn = true;

        [Header("Debug")]
        [Tooltip("M = trigger a random madness event on your turn, N = +10 madness, I = find an item.")]
        public bool DebugKeys = true;

        [Header("References (auto-filled by GameBootstrap)")]
        public BoardView View;
        public MadnessDirector Madness;
        public MadnessVisuals Visuals;
        public SfxSynth Sfx;
        public FirstPersonRig Rig;
        public SelectionController Selection;
        public MadnessCameraDirector CameraDirector;
        public ItemDirector Items;

        public State Current { get; private set; }
        public ChessGame Game { get; private set; }
        public bool IsPaused { get; set; }
        public int PendingPromotionFrom { get; private set; }
        public int PendingPromotionTo { get; private set; }

        public event Action<MoveRecord> MovePlayed;
        public event Action<MadnessOutcome> MadnessHappened;
        public event Action GameEnded;
        public event Action NewGameStarted;
        /// <summary>A short message for the banner (items, wards): title, text, colour.</summary>
        public event Action<string, string, Color> Announced;

        public void Announce(string title, string message, Color color)
        {
            if (Announced != null) Announced(title, message, color);
        }

        public bool IsHumanTurn
        {
            get
            {
                if (Game == null || Game.IsOver) return false;
                if (Mode == MatchMode.HumanVsHuman) return true;
                if (Mode == MatchMode.HumanVsAI) return Game.SideToMove == HumanColor;
                return false;
            }
        }

        public bool AcceptingInput { get { return Current == State.HumanTurn && !IsPaused; } }

        private ChessAI ai;

        public void NewGame()
        {
            StopAllCoroutines();
            IsPaused = false;
            Board start = null;
            if (!string.IsNullOrEmpty(StartFen))
            {
                try { start = Core.Board.FromFen(StartFen); }
                catch (Exception e) { Debug.LogWarning("Invalid StartFen, using the normal start. " + e.Message); }
            }
            Game = new ChessGame(start);
            ai = new ChessAI();

            if (Selection != null) Selection.Deselect();
            if (View != null)
            {
                View.ClearHallucination();
                View.ClearAll();
                View.SyncImmediate(Game.Board);
            }
            if (Madness != null) Madness.ResetMadness();
            if (Visuals != null) Visuals.ResetEffects();
            if (Rig != null)
            {
                PieceColor side = Mode == MatchMode.HumanVsAI ? HumanColor : PieceColor.White;
                Rig.ResetToSide(side);
                Rig.SetCursorLocked(true);
                Rig.InputEnabled = true;
            }
            if (NewGameStarted != null) NewGameStarted();
            BeginTurn();
        }

        private void BeginTurn()
        {
            if (View != null) View.RefreshStatus(Game.Board);
            if (Game.IsOver)
            {
                Current = State.GameOver;
                if (Sfx != null) Sfx.PlayGameOver();
                if (Rig != null) Rig.SetCursorLocked(false);
                if (GameEnded != null) GameEnded();
                return;
            }

            if (IsHumanTurn)
            {
                Current = State.HumanTurn;
                if (Mode == MatchMode.HumanVsHuman && FlipCameraEachTurn && Rig != null
                    && Rig.CurrentMode == FirstPersonRig.Mode.Roam && Rig.ViewSide != Game.SideToMove)
                    Rig.ResetToSide(Game.SideToMove);
            }
            else StartCoroutine(AITurn());
        }

        // ------------------------------------------------------------------ human

        /// <summary>Called by SelectionController. Returns true if the move was accepted.</summary>
        public bool TrySubmitHumanMove(int from, int to)
        {
            if (!AcceptingInput || !Game.IsLegalTarget(from, to)) return false;
            if (Game.NeedsPromotionChoice(from, to))
            {
                PendingPromotionFrom = from;
                PendingPromotionTo = to;
                Current = State.Promotion;
                return true;
            }
            Move m;
            if (!Game.TryGetMove(from, to, PieceType.Queen, out m)) return false;
            StartCoroutine(PlayMove(m));
            return true;
        }

        public void ChoosePromotion(PieceType type)
        {
            if (Current != State.Promotion) return;
            Move m;
            if (Game.TryGetMove(PendingPromotionFrom, PendingPromotionTo, type, out m)) StartCoroutine(PlayMove(m));
            else Current = State.HumanTurn;
        }

        public void CancelPromotion()
        {
            if (Current == State.Promotion) Current = State.HumanTurn;
        }

        // ------------------------------------------------------------------ AI

        private IEnumerator AITurn()
        {
            Current = State.AIThinking;
            float started = Time.time;
            ai.MaxDepth = AIDepth;
            ai.TimeLimitMs = AIThinkTimeMs;
            ai.BlunderChance = AIBlunderChance;
            Board snapshot = Game.Board.Clone();
            Move? result = null;

#if UNITY_WEBGL && !UNITY_EDITOR
            // WebGL has no threads: think on the main thread.
            yield return null;
            result = ai.FindBestMove(snapshot);
#else
            Task<Move?> task = Task.Run(() => ai.FindBestMove(snapshot));
            while (!task.IsCompleted) yield return null;
            if (task.IsFaulted) Debug.LogException(task.Exception);
            else result = task.Result;
#endif
            while (Time.time - started < AIMinDelay || IsPaused) yield return null;

            if (!result.HasValue || !Game.IsLegal(result.Value))
            {
                if (Game.LegalMoves.Count == 0) { BeginTurn(); yield break; }
                result = Game.LegalMoves[0];
            }
            yield return PlayMove(result.Value);
        }

        // ------------------------------------------------------------------ playing moves

        private IEnumerator PlayMove(Move move)
        {
            Current = State.Animating;
            if (Selection != null) Selection.Deselect();
            MoveRecord rec = Game.MakeMove(move);

            if (Sfx != null) { if (rec.Captured.IsEmpty) Sfx.PlayMove(); else Sfx.PlayCapture(); }
            if (View != null)
            {
                View.ClearSelection();
                yield return View.AnimateMove(rec, Game.Board);
                View.SetLastMove(rec.Move.From, rec.Move.To);
            }
            if (Visuals != null) Visuals.OnPly();
            if (rec.GaveCheck && Sfx != null) Sfx.PlayCheck();
            if (MovePlayed != null) MovePlayed(rec);

            if (Madness != null)
            {
                MadnessOutcome outcome = Madness.AfterMove(Game, rec);
                if (outcome != null) yield return PlayMadness(outcome);
            }
            BeginTurn();
        }

        private IEnumerator PlayMadness(MadnessOutcome outcome)
        {
            Current = State.Animating;
            if (MadnessHappened != null) MadnessHappened(outcome);
            if (Sfx != null) Sfx.PlayMadness(outcome.Cue);

            // Fly the camera to this event's shot (see "Madness Camera Shots" in the Hierarchy).
            float hold = 0f;
            bool shot = CameraDirector != null && CameraDirector.BeginShot(outcome, out hold);
            if (shot) yield return new WaitForSeconds(CameraDirector.FlySeconds * 0.85f);

            if (Visuals != null) Visuals.PlayCue(outcome, Game);
            if (outcome.ChangesBoard && View != null) yield return View.AnimateMadness(Game.Board, outcome);
            else yield return new WaitForSeconds(0.8f);
            if (View != null) View.RefreshStatus(Game.Board);

            if (shot)
            {
                yield return new WaitForSeconds(hold);
                CameraDirector.EndShot();
                yield return new WaitForSeconds(CameraDirector.FlySeconds);
            }
        }

        // ------------------------------------------------------------------ items

        /// <summary>Uses the item in slot 0..2 of the side to move (keys 1-3). Returns true if it was used.</summary>
        public bool UseItem(int slot)
        {
            if (!AcceptingInput || !IsHumanTurn || Items == null) return false;
            ItemDefinition item = Items.Take(Game.SideToMove, slot);
            if (item == null) return false;
            StartCoroutine(PlayItem(item));
            return true;
        }

        private IEnumerator PlayItem(ItemDefinition item)
        {
            Current = State.Animating;
            if (Selection != null) Selection.Deselect();
            if (View != null) View.ClearSelection();
            MadnessOutcome follow = Items.Apply(item);
            if (View != null) View.RefreshStatus(Game.Board);
            yield return new WaitForSeconds(0.9f);
            if (follow != null) yield return PlayMadness(follow);
            BeginTurn();
        }

        private IEnumerator DebugMadness()
        {
            MadnessOutcome o = Madness.TriggerRandom(Game, true);
            if (o == null) yield break;
            if (Selection != null) Selection.Deselect();
            yield return PlayMadness(o);
            BeginTurn();
        }

        private void Update()
        {
            if (Game == null) return;

            if (DebugKeys && Madness != null && Current == State.HumanTurn && !IsPaused && InputBridge.Pressed(GameKey.DebugMadness))
                StartCoroutine(DebugMadness());

            if (Current == State.Promotion && !IsPaused)
            {
                if (InputBridge.Pressed(GameKey.Promote1)) ChoosePromotion(PieceType.Queen);
                else if (InputBridge.Pressed(GameKey.Promote2)) ChoosePromotion(PieceType.Rook);
                else if (InputBridge.Pressed(GameKey.Promote3)) ChoosePromotion(PieceType.Bishop);
                else if (InputBridge.Pressed(GameKey.Promote4)) ChoosePromotion(PieceType.Knight);
            }

            if (Current == State.GameOver && InputBridge.Pressed(GameKey.Restart)) NewGame();
        }
    }
}
