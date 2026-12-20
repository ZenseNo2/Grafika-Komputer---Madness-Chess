using System;
using System.Collections.Generic;
using System.Text;

namespace MadnessChess.Core
{
    /// <summary>One played move, with everything the 3D view needs to animate it.</summary>
    public sealed class MoveRecord
    {
        public Move Move;
        public Piece Piece;          // the piece that moved (before promotion)
        public Piece Captured;       // Piece.Empty if nothing was captured
        public int CapturedSquare = -1;
        public int RookFrom = -1, RookTo = -1; // set when castling
        public PieceColor Mover;
        public string San;
        public bool GaveCheck;
        public bool GaveMate;
        public int Ply;
        public int MoveNumber;       // chess move number (1. e4 e5 = both move 1)
        public bool ExtraMoveFollows; // a madness "Frenzy" lets the mover go again
    }

    /// <summary>
    /// A full game: legal play, history, results and madness application.
    /// Always read the board through game.Board (madness events replace the Board object).
    /// </summary>
    public sealed class ChessGame
    {
        private readonly List<Move> legal = new List<Move>(64);
        private readonly List<MoveRecord> history = new List<MoveRecord>();
        private readonly List<Piece> lostWhite = new List<Piece>();
        private readonly List<Piece> lostBlack = new List<Piece>();
        private readonly Dictionary<string, int> repetitions = new Dictionary<string, int>();

        public Board Board { get; private set; }
        public GameResult Result { get; private set; }
        public string ResultReason { get; private set; } = "";
        public bool IsOver { get { return Result != GameResult.Ongoing; } }
        public int Ply { get; private set; }
        public bool ExtraMovePending { get; private set; }

        public IReadOnlyList<Move> LegalMoves { get { return legal; } }
        public IReadOnlyList<MoveRecord> History { get { return history; } }
        public MoveRecord LastMove { get { return history.Count > 0 ? history[history.Count - 1] : null; } }
        public PieceColor SideToMove { get { return Board.SideToMove; } }
        public bool InCheck { get { return Rules.IsInCheck(Board, Board.SideToMove); } }

        /// <summary>Pieces of <paramref name="owner"/> that have been captured (or removed by madness).</summary>
        public IReadOnlyList<Piece> Lost(PieceColor owner) { return owner == PieceColor.White ? lostWhite : lostBlack; }

        public ChessGame() : this(null) { }

        public ChessGame(Board start) { Reset(start); }

        public void Reset(Board start = null)
        {
            Board = start != null ? start.Clone() : Board.CreateStandard();
            Result = GameResult.Ongoing;
            ResultReason = "";
            Ply = 0;
            ExtraMovePending = false;
            history.Clear();
            lostWhite.Clear();
            lostBlack.Clear();
            repetitions.Clear();
            CountRepetition();
            Refresh();
        }

        // ------------------------------------------------------------------ queries

        public List<Move> MovesFrom(int square)
        {
            var list = new List<Move>();
            foreach (var m in legal) if (m.From == square) list.Add(m);
            return list;
        }

        public bool IsLegal(Move move)
        {
            foreach (var m in legal) if (m.Equals(move)) return true;
            return false;
        }

        public bool IsLegalTarget(int from, int to)
        {
            foreach (var m in legal) if (m.From == from && m.To == to) return true;
            return false;
        }

        public bool NeedsPromotionChoice(int from, int to)
        {
            foreach (var m in legal) if (m.From == from && m.To == to && m.IsPromotion) return true;
            return false;
        }

        /// <summary>Finds the legal move from-&gt;to (promotion piece only matters for pawns reaching the last rank).</summary>
        public bool TryGetMove(int from, int to, PieceType promotion, out Move move)
        {
            foreach (var m in legal)
            {
                if (m.From != from || m.To != to) continue;
                if (m.IsPromotion && m.Promotion != promotion) continue;
                move = m;
                return true;
            }
            move = default(Move);
            return false;
        }

        // ------------------------------------------------------------------ playing

        public MoveRecord MakeMove(Move move)
        {
            if (IsOver) throw new InvalidOperationException("Game is over");
            if (!IsLegal(move)) throw new InvalidOperationException("Illegal move " + move.Uci);
            // Use the generated move (it carries the correct flags).
            foreach (var m in legal) if (m.Equals(move)) { move = m; break; }

            PieceColor mover = Board.SideToMove;
            string san = SanWithoutSuffix(move);
            var rec = new MoveRecord { Move = move, Piece = Board[move.From], Mover = mover, MoveNumber = Board.FullmoveNumber };

            UndoInfo u = Board.MakeMove(move);
            Ply++;
            rec.Ply = Ply;
            if (u.CapturedSquare >= 0)
            {
                rec.Captured = u.Captured;
                rec.CapturedSquare = u.CapturedSquare;
                (u.Captured.Color == PieceColor.White ? lostWhite : lostBlack).Add(u.Captured);
                Board.Frozen.Remove(u.Captured.Id);
            }
            if ((move.Flags & MoveFlags.CastleKing) != 0) { rec.RookFrom = move.To + 1; rec.RookTo = move.To - 1; }
            if ((move.Flags & MoveFlags.CastleQueen) != 0) { rec.RookFrom = move.To - 2; rec.RookTo = move.To + 1; }

            TickMadnessTimers();

            bool check = Rules.IsInCheck(Board, Board.SideToMove);
            if (ExtraMovePending)
            {
                ExtraMovePending = false;
                if (!check)
                {
                    // Frenzy: the mover plays again. En passant rights belonged to the opponent.
                    Board.SideToMove = mover;
                    Board.EnPassant = -1;
                    rec.ExtraMoveFollows = true;
                }
            }

            history.Add(rec);
            CountRepetition();
            Refresh();

            rec.GaveCheck = check;
            rec.GaveMate = check && legal.Count == 0;
            rec.San = san + (rec.GaveMate ? "#" : check ? "+" : "");
            return rec;
        }

        public void Resign(PieceColor loser)
        {
            if (IsOver) return;
            Result = loser == PieceColor.White ? GameResult.BlackWins : GameResult.WhiteWins;
            ResultReason = loser.Name() + " resigned";
        }

        /// <summary>
        /// Applies a madness event on a copy of the board. The result is only kept if the
        /// position is still a valid chess position and the player to move still has a move.
        /// Returns null if the event could not be applied.
        /// </summary>
        public MadnessOutcome TryApplyMadness(MadnessEvent ev, Random rng, int attempts = 8)
        {
            if (IsOver || ev == null) return null;
            for (int i = 0; i < attempts; i++)
            {
                Board copy = Board.Clone();
                var ctx = new MadnessContext(copy, rng, this);
                MadnessOutcome outcome = ev.Apply(ctx);
                if (outcome == null) continue;
                outcome.EventId = ev.Id;
                if (string.IsNullOrEmpty(outcome.Title)) outcome.Title = ev.Title;

                if (outcome.ChangesBoard)
                {
                    copy.EnPassant = -1;
                    copy.RevalidateCastling();
                    copy.RecomputeKings();
                    if (!Rules.IsSane(copy)) continue;
                    if (!Rules.HasAnyLegalMove(copy)) continue;
                    Board = copy;
                }

                if (outcome.OnCommit != null) outcome.OnCommit(this);
                if (outcome.GrantsExtraMove) ExtraMovePending = true;
                Refresh();
                return outcome;
            }
            return null;
        }

        /// <summary>Item "Bloodlust": the side to move plays twice (a check still ends it).</summary>
        public void GrantExtraMove()
        {
            if (!IsOver) ExtraMovePending = true;
        }

        /// <summary>
        /// Item "Holy Water": thaws <paramref name="side"/>'s frozen pieces and closes every hole,
        /// unless closing the holes would leave the other king in check. Returns how many curses were lifted.
        /// </summary>
        public int Cleanse(PieceColor side)
        {
            if (IsOver) return 0;
            int lifted = 0;
            if (Board.Frozen.Count > 0)
            {
                for (int s = 0; s < 64; s++)
                {
                    Piece p = Board[s];
                    if (p.IsEmpty || p.Color != side || !Board.IsFrozen(p)) continue;
                    Board.Frozen.Remove(p.Id);
                    lifted++;
                }
            }
            var saved = (int[])Board.Holes.Clone();
            int holes = 0;
            for (int s = 0; s < 64; s++) if (Board.Holes[s] > 0) { Board.Holes[s] = 0; holes++; }
            if (holes > 0 && Rules.IsInCheck(Board, Board.SideToMove.Opponent()))
                Array.Copy(saved, Board.Holes, 64);
            else lifted += holes;
            Refresh();
            return lifted;
        }

        internal void RemoveFromLost(Piece p)
        {
            lostWhite.Remove(p);
            lostBlack.Remove(p);
        }

        internal void AddToLost(Piece p)
        {
            (p.Color == PieceColor.White ? lostWhite : lostBlack).Add(p);
        }

        // ------------------------------------------------------------------ internals

        private void TickMadnessTimers()
        {
            // Frozen pieces thaw over time.
            if (Board.Frozen.Count > 0)
            {
                var keys = new List<int>(Board.Frozen.Keys);
                foreach (int id in keys)
                {
                    int left = Board.Frozen[id] - 1;
                    if (left <= 0) Board.Frozen.Remove(id); else Board.Frozen[id] = left;
                }
            }

            // Holes close over time. A hole that would expose the player who just moved
            // to check stays open one more ply (otherwise the king could be captured).
            var closing = new List<int>();
            for (int s = 0; s < 64; s++)
            {
                if (Board.Holes[s] <= 0) continue;
                Board.Holes[s]--;
                if (Board.Holes[s] == 0) closing.Add(s);
            }
            if (closing.Count > 0 && Rules.IsInCheck(Board, Board.SideToMove.Opponent()))
                foreach (int s in closing) Board.Holes[s] = 1;
        }

        private void CountRepetition()
        {
            string key = Board.PositionKey();
            int n;
            repetitions.TryGetValue(key, out n);
            repetitions[key] = n + 1;
        }

        private void Refresh()
        {
            Rules.GenerateLegal(Board, legal);
            if (Result != GameResult.Ongoing) return;

            if (legal.Count == 0)
            {
                if (Rules.IsInCheck(Board, Board.SideToMove))
                {
                    Result = Board.SideToMove == PieceColor.White ? GameResult.BlackWins : GameResult.WhiteWins;
                    ResultReason = "Checkmate";
                }
                else
                {
                    Result = GameResult.Draw;
                    ResultReason = "Stalemate";
                }
                return;
            }
            if (Board.HalfmoveClock >= 100) { Result = GameResult.Draw; ResultReason = "Fifty-move rule"; return; }
            if (Rules.IsInsufficientMaterial(Board)) { Result = GameResult.Draw; ResultReason = "Insufficient material"; return; }
            int reps;
            if (repetitions.TryGetValue(Board.PositionKey(), out reps) && reps >= 3)
            {
                Result = GameResult.Draw;
                ResultReason = "Threefold repetition";
            }
        }

        /// <summary>Standard algebraic notation (without +/#). Must be called before the move is made.</summary>
        private string SanWithoutSuffix(Move m)
        {
            if ((m.Flags & MoveFlags.CastleKing) != 0) return "O-O";
            if ((m.Flags & MoveFlags.CastleQueen) != 0) return "O-O-O";

            Piece p = Board[m.From];
            var sb = new StringBuilder(8);
            if (p.Type == PieceType.Pawn)
            {
                if (m.IsCapture) sb.Append((char)('a' + Sq.File(m.From))).Append('x');
                sb.Append(Sq.Name(m.To));
                if (m.IsPromotion) sb.Append('=').Append(Piece.ToFenChar(m.Promotion, PieceColor.White));
                return sb.ToString();
            }

            sb.Append(Piece.ToFenChar(p.Type, PieceColor.White));
            bool ambiguous = false, sameFile = false, sameRank = false;
            foreach (var other in legal)
            {
                if (other.To != m.To || other.From == m.From) continue;
                if (Board[other.From].Type != p.Type) continue;
                ambiguous = true;
                if (Sq.File(other.From) == Sq.File(m.From)) sameFile = true;
                if (Sq.Rank(other.From) == Sq.Rank(m.From)) sameRank = true;
            }
            if (ambiguous)
            {
                if (!sameFile) sb.Append((char)('a' + Sq.File(m.From)));
                else if (!sameRank) sb.Append((char)('1' + Sq.Rank(m.From)));
                else sb.Append(Sq.Name(m.From));
            }
            if (m.IsCapture) sb.Append('x');
            sb.Append(Sq.Name(m.To));
            return sb.ToString();
        }
    }
}
