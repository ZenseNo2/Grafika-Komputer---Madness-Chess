using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;

namespace MadnessChess.Core
{
    /// <summary>
    /// Small alpha-beta chess engine (iterative deepening + quiescence + piece-square tables).
    /// Plain C#: safe to run on a background thread with a cloned board.
    /// Depth 1-2 is easy, 3 is a decent club-level opponent for a game jam, 4 is slow-ish.
    /// </summary>
    public sealed class ChessAI
    {
        public int MaxDepth = 3;
        public int TimeLimitMs = 1500;
        /// <summary>0..1 chance to play a random legal move instead of the best one (makes easy bots).</summary>
        public double BlunderChance = 0.0;

        private const int Infinity = 1000000;
        private const int MateScore = 100000;
        private const int MaxPly = 64;

        private readonly Random rng;
        private readonly List<Move>[] buffers = new List<Move>[MaxPly + 16];
        private readonly Stopwatch clock = new Stopwatch();
        private CancellationToken token;
        private bool aborted;
        private long nodes;

        public long LastNodeCount { get { return nodes; } }
        public int LastDepthCompleted { get; private set; }

        public ChessAI(int seed = 0)
        {
            rng = seed == 0 ? new Random() : new Random(seed);
            for (int i = 0; i < buffers.Length; i++) buffers[i] = new List<Move>(64);
        }

        /// <summary>Returns the chosen move, or null if there are no legal moves.</summary>
        public Move? FindBestMove(Board position, CancellationToken cancel = default(CancellationToken))
        {
            Board b = position.Clone();
            token = cancel;
            aborted = false;
            nodes = 0;
            LastDepthCompleted = 0;
            clock.Restart();

            var rootMoves = new List<Move>(64);
            Rules.GenerateLegal(b, rootMoves);
            if (rootMoves.Count == 0) return null;
            if (rootMoves.Count == 1) return rootMoves[0];
            if (BlunderChance > 0 && rng.NextDouble() < BlunderChance) return rootMoves[rng.Next(rootMoves.Count)];

            // Shuffle so equal moves are chosen with variety, then order (stable for ties).
            for (int i = rootMoves.Count - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                Move t = rootMoves[i]; rootMoves[i] = rootMoves[j]; rootMoves[j] = t;
            }
            OrderMoves(b, rootMoves, default(Move));

            Move best = rootMoves[0];
            for (int depth = 1; depth <= Math.Max(1, MaxDepth); depth++)
            {
                int alpha = -Infinity, beta = Infinity;
                Move bestThisDepth = rootMoves[0];
                int bestScore = -Infinity;
                foreach (Move m in rootMoves)
                {
                    UndoInfo u = b.MakeMove(m);
                    int score = -Negamax(b, depth - 1, -beta, -alpha, 1);
                    b.UnmakeMove(u);
                    if (aborted) break;
                    if (score > bestScore) { bestScore = score; bestThisDepth = m; }
                    if (score > alpha) alpha = score;
                }
                if (aborted) break;
                best = bestThisDepth;
                LastDepthCompleted = depth;
                // Search the best move first next iteration.
                rootMoves.Remove(best);
                rootMoves.Insert(0, best);
                if (bestScore >= MateScore - MaxPly) break; // found a forced mate
            }
            return best;
        }

        private bool TimeUp()
        {
            if ((nodes & 1023) == 0)
            {
                if (token.IsCancellationRequested) aborted = true;
                else if (TimeLimitMs > 0 && clock.ElapsedMilliseconds > TimeLimitMs) aborted = true;
            }
            return aborted;
        }

        private int Negamax(Board b, int depth, int alpha, int beta, int ply)
        {
            nodes++;
            if (TimeUp()) return 0;
            if (depth <= 0 || ply >= MaxPly) return Quiesce(b, alpha, beta, ply, 0);
            if (b.HalfmoveClock >= 100) return 0;

            List<Move> moves = buffers[ply];
            Rules.GenerateLegal(b, moves);
            if (moves.Count == 0) return Rules.IsInCheck(b, b.SideToMove) ? -MateScore + ply : 0;
            OrderMoves(b, moves, default(Move));

            int best = -Infinity;
            for (int i = 0; i < moves.Count; i++)
            {
                UndoInfo u = b.MakeMove(moves[i]);
                int score = -Negamax(b, depth - 1, -beta, -alpha, ply + 1);
                b.UnmakeMove(u);
                if (aborted) return 0;
                if (score > best) best = score;
                if (best > alpha) alpha = best;
                if (alpha >= beta) break;
            }
            return best;
        }

        private int Quiesce(Board b, int alpha, int beta, int ply, int qdepth)
        {
            nodes++;
            if (TimeUp()) return 0;
            int standPat = Evaluate(b);
            if (standPat >= beta) return beta;
            if (standPat > alpha) alpha = standPat;
            if (qdepth >= 6 || ply >= MaxPly) return alpha;

            List<Move> moves = buffers[ply];
            Rules.GenerateLegal(b, moves);
            if (moves.Count == 0) return Rules.IsInCheck(b, b.SideToMove) ? -MateScore + ply : 0;

            // Keep only captures and promotions.
            int w = 0;
            for (int i = 0; i < moves.Count; i++) if (moves[i].IsCapture || moves[i].IsPromotion) moves[w++] = moves[i];
            moves.RemoveRange(w, moves.Count - w);
            OrderMoves(b, moves, default(Move));

            for (int i = 0; i < moves.Count; i++)
            {
                UndoInfo u = b.MakeMove(moves[i]);
                int score = -Quiesce(b, -beta, -alpha, ply + 1, qdepth + 1);
                b.UnmakeMove(u);
                if (aborted) return 0;
                if (score >= beta) return beta;
                if (score > alpha) alpha = score;
            }
            return alpha;
        }

        // ------------------------------------------------------------------ ordering

        private static int OrderScore(Board b, Move m)
        {
            int s = 0;
            if (m.IsCapture)
            {
                int victimSq = m.IsEnPassant ? m.To + (b.SideToMove == PieceColor.White ? -8 : 8) : m.To;
                s += 10000 + Board.Value(b[victimSq].Type) * 10 - Board.Value(b[m.From].Type) / 10;
            }
            if (m.IsPromotion) s += 9000 + Board.Value(m.Promotion);
            return s;
        }

        private static void OrderMoves(Board b, List<Move> moves, Move first)
        {
            // Insertion sort (lists are short; stable so the shuffle survives for ties).
            var scores = new int[moves.Count];
            for (int i = 0; i < moves.Count; i++) scores[i] = OrderScore(b, moves[i]);
            for (int i = 1; i < moves.Count; i++)
            {
                Move m = moves[i];
                int sc = scores[i];
                int j = i - 1;
                while (j >= 0 && scores[j] < sc)
                {
                    moves[j + 1] = moves[j];
                    scores[j + 1] = scores[j];
                    j--;
                }
                moves[j + 1] = m;
                scores[j + 1] = sc;
            }
        }

        // ------------------------------------------------------------------ evaluation

        /// <summary>Score from the side-to-move's point of view, in centipawns.</summary>
        public static int Evaluate(Board b)
        {
            int score = 0;
            int nonPawnMaterial = 0;
            for (int s = 0; s < 64; s++)
            {
                Piece p = b[s];
                if (p.Type != PieceType.None && p.Type != PieceType.Pawn && p.Type != PieceType.King)
                    nonPawnMaterial += Board.Value(p.Type);
            }
            bool endgame = nonPawnMaterial <= 1300;

            for (int s = 0; s < 64; s++)
            {
                Piece p = b[s];
                if (p.IsEmpty) continue;
                int idx = p.Color == PieceColor.White ? (7 - Sq.Rank(s)) * 8 + Sq.File(s) : Sq.Rank(s) * 8 + Sq.File(s);
                int v = Board.Value(p.Type);
                switch (p.Type)
                {
                    case PieceType.Pawn: v += PawnTable[idx]; break;
                    case PieceType.Knight: v += KnightTable[idx]; break;
                    case PieceType.Bishop: v += BishopTable[idx]; break;
                    case PieceType.Rook: v += RookTable[idx]; break;
                    case PieceType.Queen: v += QueenTable[idx]; break;
                    case PieceType.King: v += endgame ? KingEndTable[idx] : KingMidTable[idx]; break;
                }
                if (b.IsFrozen(p)) v -= 15;
                score += p.Color == PieceColor.White ? v : -v;
            }
            return b.SideToMove == PieceColor.White ? score : -score;
        }

        // Piece-square tables (simplified evaluation function), written from White's view:
        // first row = rank 8, last row = rank 1.
        private static readonly int[] PawnTable =
        {
              0,  0,  0,  0,  0,  0,  0,  0,
             50, 50, 50, 50, 50, 50, 50, 50,
             10, 10, 20, 30, 30, 20, 10, 10,
              5,  5, 10, 25, 25, 10,  5,  5,
              0,  0,  0, 20, 20,  0,  0,  0,
              5, -5,-10,  0,  0,-10, -5,  5,
              5, 10, 10,-20,-20, 10, 10,  5,
              0,  0,  0,  0,  0,  0,  0,  0
        };

        private static readonly int[] KnightTable =
        {
            -50,-40,-30,-30,-30,-30,-40,-50,
            -40,-20,  0,  0,  0,  0,-20,-40,
            -30,  0, 10, 15, 15, 10,  0,-30,
            -30,  5, 15, 20, 20, 15,  5,-30,
            -30,  0, 15, 20, 20, 15,  0,-30,
            -30,  5, 10, 15, 15, 10,  5,-30,
            -40,-20,  0,  5,  5,  0,-20,-40,
            -50,-40,-30,-30,-30,-30,-40,-50
        };

        private static readonly int[] BishopTable =
        {
            -20,-10,-10,-10,-10,-10,-10,-20,
            -10,  0,  0,  0,  0,  0,  0,-10,
            -10,  0,  5, 10, 10,  5,  0,-10,
            -10,  5,  5, 10, 10,  5,  5,-10,
            -10,  0, 10, 10, 10, 10,  0,-10,
            -10, 10, 10, 10, 10, 10, 10,-10,
            -10,  5,  0,  0,  0,  0,  5,-10,
            -20,-10,-10,-10,-10,-10,-10,-20
        };

        private static readonly int[] RookTable =
        {
              0,  0,  0,  0,  0,  0,  0,  0,
              5, 10, 10, 10, 10, 10, 10,  5,
             -5,  0,  0,  0,  0,  0,  0, -5,
             -5,  0,  0,  0,  0,  0,  0, -5,
             -5,  0,  0,  0,  0,  0,  0, -5,
             -5,  0,  0,  0,  0,  0,  0, -5,
             -5,  0,  0,  0,  0,  0,  0, -5,
              0,  0,  0,  5,  5,  0,  0,  0
        };

        private static readonly int[] QueenTable =
        {
            -20,-10,-10, -5, -5,-10,-10,-20,
            -10,  0,  0,  0,  0,  0,  0,-10,
            -10,  0,  5,  5,  5,  5,  0,-10,
             -5,  0,  5,  5,  5,  5,  0, -5,
              0,  0,  5,  5,  5,  5,  0, -5,
            -10,  5,  5,  5,  5,  5,  0,-10,
            -10,  0,  5,  0,  0,  0,  0,-10,
            -20,-10,-10, -5, -5,-10,-10,-20
        };

        private static readonly int[] KingMidTable =
        {
            -30,-40,-40,-50,-50,-40,-40,-30,
            -30,-40,-40,-50,-50,-40,-40,-30,
            -30,-40,-40,-50,-50,-40,-40,-30,
            -30,-40,-40,-50,-50,-40,-40,-30,
            -20,-30,-30,-40,-40,-30,-30,-20,
            -10,-20,-20,-20,-20,-20,-20,-10,
             20, 20,  0,  0,  0,  0, 20, 20,
             20, 30, 10,  0,  0, 10, 30, 20
        };

        private static readonly int[] KingEndTable =
        {
            -50,-40,-30,-20,-20,-30,-40,-50,
            -30,-20,-10,  0,  0,-10,-20,-30,
            -30,-10, 20, 30, 30, 20,-10,-30,
            -30,-10, 30, 40, 40, 30,-10,-30,
            -30,-10, 30, 40, 40, 30,-10,-30,
            -30,-10, 20, 30, 30, 20,-10,-30,
            -30,-30,  0,  0,  0,  0,-30,-30,
            -50,-30,-30,-30,-30,-30,-30,-50
        };
    }
}
