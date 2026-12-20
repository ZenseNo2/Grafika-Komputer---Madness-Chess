using System.Collections.Generic;

namespace MadnessChess.Core
{
    /// <summary>
    /// Move generation and attack detection. Full chess rules: castling, en passant,
    /// promotion, check. Madness extras: holes block movement and sliding attacks,
    /// frozen pieces cannot move (unless that would leave the side with no move at all).
    /// </summary>
    public static class Rules
    {
        private static readonly int[] KnightDF = { 1, 2, 2, 1, -1, -2, -2, -1 };
        private static readonly int[] KnightDR = { 2, 1, -1, -2, -2, -1, 1, 2 };
        private static readonly int[] KingDF = { 1, 1, 0, -1, -1, -1, 0, 1 };
        private static readonly int[] KingDR = { 0, 1, 1, 1, 0, -1, -1, -1 };
        private static readonly int[] OrthoDF = { 1, -1, 0, 0 };
        private static readonly int[] OrthoDR = { 0, 0, 1, -1 };
        private static readonly int[] DiagDF = { 1, 1, -1, -1 };
        private static readonly int[] DiagDR = { 1, -1, 1, -1 };

        private static readonly PieceType[] PromotionTypes = { PieceType.Queen, PieceType.Rook, PieceType.Bishop, PieceType.Knight };

        // ------------------------------------------------------------------ legal moves

        /// <summary>Fills <paramref name="moves"/> with every legal move for the side to move.</summary>
        public static void GenerateLegal(Board b, List<Move> moves)
        {
            moves.Clear();
            AppendLegal(b, moves, true);
            // Madness must never stalemate a player by itself: if freezing removed
            // every option, frozen pieces are allowed to move this turn.
            if (moves.Count == 0 && b.Frozen.Count > 0) AppendLegal(b, moves, false);
        }

        public static List<Move> LegalMoves(Board b)
        {
            var list = new List<Move>(48);
            GenerateLegal(b, list);
            return list;
        }

        private static void AppendLegal(Board b, List<Move> moves, bool respectFreeze)
        {
            int start = moves.Count;
            GeneratePseudoLegal(b, moves, respectFreeze);
            PieceColor mover = b.SideToMove;
            int write = start;
            for (int i = start; i < moves.Count; i++)
            {
                Move m = moves[i];
                UndoInfo u = b.MakeMove(m);
                bool ok = !IsInCheck(b, mover);
                b.UnmakeMove(u);
                if (ok) moves[write++] = m;
            }
            moves.RemoveRange(write, moves.Count - write);
        }

        public static bool HasAnyLegalMove(Board b)
        {
            var tmp = new List<Move>(48);
            GenerateLegal(b, tmp);
            return tmp.Count > 0;
        }

        // ------------------------------------------------------------------ pseudo-legal

        public static void GeneratePseudoLegal(Board b, List<Move> moves, bool respectFreeze)
        {
            PieceColor us = b.SideToMove;
            for (int s = 0; s < 64; s++)
            {
                Piece p = b[s];
                if (!p.Is(us)) continue;
                if (respectFreeze && b.IsFrozen(p)) continue;
                switch (p.Type)
                {
                    case PieceType.Pawn: PawnMoves(b, s, us, moves); break;
                    case PieceType.Knight: StepMoves(b, s, us, KnightDF, KnightDR, moves); break;
                    case PieceType.Bishop: SlideMoves(b, s, us, DiagDF, DiagDR, moves); break;
                    case PieceType.Rook: SlideMoves(b, s, us, OrthoDF, OrthoDR, moves); break;
                    case PieceType.Queen:
                        SlideMoves(b, s, us, DiagDF, DiagDR, moves);
                        SlideMoves(b, s, us, OrthoDF, OrthoDR, moves);
                        break;
                    case PieceType.King:
                        StepMoves(b, s, us, KingDF, KingDR, moves);
                        CastleMoves(b, s, us, moves);
                        break;
                }
            }
        }

        private static void PawnMoves(Board b, int s, PieceColor us, List<Move> moves)
        {
            int dir = us == PieceColor.White ? 1 : -1;
            int startRank = us == PieceColor.White ? 1 : 6;
            int promoRank = us == PieceColor.White ? 7 : 0;
            int f = Sq.File(s), r = Sq.Rank(s);
            int r1 = r + dir;
            if (!Sq.OnBoard(f, r1)) return;

            int one = Sq.Make(f, r1);
            if (b.IsFree(one))
            {
                if (r1 == promoRank) AddPromotions(s, one, MoveFlags.None, moves);
                else
                {
                    moves.Add(new Move(s, one));
                    int r2 = r + 2 * dir;
                    if (r == startRank && Sq.OnBoard(f, r2))
                    {
                        int two = Sq.Make(f, r2);
                        if (b.IsFree(two)) moves.Add(new Move(s, two, MoveFlags.DoublePush));
                    }
                }
            }

            for (int df = -1; df <= 1; df += 2)
            {
                int cf = f + df;
                if (!Sq.OnBoard(cf, r1)) continue;
                int t = Sq.Make(cf, r1);
                Piece target = b[t];
                if (target.Is(us.Opponent()))
                {
                    if (r1 == promoRank) AddPromotions(s, t, MoveFlags.Capture, moves);
                    else moves.Add(new Move(s, t, MoveFlags.Capture));
                }
                else if (t == b.EnPassant && target.IsEmpty && !b.IsHole(t))
                {
                    int victim = t - 8 * dir;
                    if (b[victim].Is(PieceType.Pawn, us.Opponent()))
                        moves.Add(new Move(s, t, MoveFlags.Capture | MoveFlags.EnPassant));
                }
            }
        }

        private static void AddPromotions(int from, int to, MoveFlags flags, List<Move> moves)
        {
            for (int i = 0; i < PromotionTypes.Length; i++)
                moves.Add(new Move(from, to, flags | MoveFlags.Promotion, PromotionTypes[i]));
        }

        private static void StepMoves(Board b, int s, PieceColor us, int[] dfs, int[] drs, List<Move> moves)
        {
            int f = Sq.File(s), r = Sq.Rank(s);
            for (int i = 0; i < dfs.Length; i++)
            {
                int nf = f + dfs[i], nr = r + drs[i];
                if (!Sq.OnBoard(nf, nr)) continue;
                int t = Sq.Make(nf, nr);
                if (b.IsHole(t)) continue;
                Piece target = b[t];
                if (target.IsEmpty) moves.Add(new Move(s, t));
                else if (target.Color != us) moves.Add(new Move(s, t, MoveFlags.Capture));
            }
        }

        private static void SlideMoves(Board b, int s, PieceColor us, int[] dfs, int[] drs, List<Move> moves)
        {
            int f = Sq.File(s), r = Sq.Rank(s);
            for (int i = 0; i < dfs.Length; i++)
            {
                int nf = f + dfs[i], nr = r + drs[i];
                while (Sq.OnBoard(nf, nr))
                {
                    int t = Sq.Make(nf, nr);
                    if (b.IsHole(t)) break;
                    Piece target = b[t];
                    if (target.IsEmpty) moves.Add(new Move(s, t));
                    else
                    {
                        if (target.Color != us) moves.Add(new Move(s, t, MoveFlags.Capture));
                        break;
                    }
                    nf += dfs[i];
                    nr += drs[i];
                }
            }
        }

        private static void CastleMoves(Board b, int s, PieceColor us, List<Move> moves)
        {
            PieceColor them = us.Opponent();
            if (us == PieceColor.White)
            {
                if (s != 4) return;
                if ((b.Castling & CastlingRights.WhiteKing) != 0 && b[7].Is(PieceType.Rook, us)
                    && b.IsFree(5) && b.IsFree(6)
                    && !IsSquareAttacked(b, 4, them) && !IsSquareAttacked(b, 5, them) && !IsSquareAttacked(b, 6, them))
                    moves.Add(new Move(4, 6, MoveFlags.CastleKing));
                if ((b.Castling & CastlingRights.WhiteQueen) != 0 && b[0].Is(PieceType.Rook, us)
                    && b.IsFree(1) && b.IsFree(2) && b.IsFree(3)
                    && !IsSquareAttacked(b, 4, them) && !IsSquareAttacked(b, 3, them) && !IsSquareAttacked(b, 2, them))
                    moves.Add(new Move(4, 2, MoveFlags.CastleQueen));
            }
            else
            {
                if (s != 60) return;
                if ((b.Castling & CastlingRights.BlackKing) != 0 && b[63].Is(PieceType.Rook, us)
                    && b.IsFree(61) && b.IsFree(62)
                    && !IsSquareAttacked(b, 60, them) && !IsSquareAttacked(b, 61, them) && !IsSquareAttacked(b, 62, them))
                    moves.Add(new Move(60, 62, MoveFlags.CastleKing));
                if ((b.Castling & CastlingRights.BlackQueen) != 0 && b[56].Is(PieceType.Rook, us)
                    && b.IsFree(57) && b.IsFree(58) && b.IsFree(59)
                    && !IsSquareAttacked(b, 60, them) && !IsSquareAttacked(b, 59, them) && !IsSquareAttacked(b, 58, them))
                    moves.Add(new Move(60, 58, MoveFlags.CastleQueen));
            }
        }

        // ------------------------------------------------------------------ attacks

        public static bool IsInCheck(Board b, PieceColor color)
        {
            int k = b.KingSquare(color);
            return k >= 0 && IsSquareAttacked(b, k, color.Opponent());
        }

        /// <summary>Is square <paramref name="s"/> attacked by any piece of color <paramref name="by"/>?</summary>
        public static bool IsSquareAttacked(Board b, int s, PieceColor by)
        {
            int f = Sq.File(s), r = Sq.Rank(s);

            // Pawns: a white pawn attacks diagonally upward, so look one rank below.
            int pr = by == PieceColor.White ? r - 1 : r + 1;
            for (int df = -1; df <= 1; df += 2)
            {
                int pf = f + df;
                if (Sq.OnBoard(pf, pr) && b[Sq.Make(pf, pr)].Is(PieceType.Pawn, by)) return true;
            }

            for (int i = 0; i < 8; i++)
            {
                int nf = f + KnightDF[i], nr = r + KnightDR[i];
                if (Sq.OnBoard(nf, nr) && b[Sq.Make(nf, nr)].Is(PieceType.Knight, by)) return true;
                nf = f + KingDF[i]; nr = r + KingDR[i];
                if (Sq.OnBoard(nf, nr) && b[Sq.Make(nf, nr)].Is(PieceType.King, by)) return true;
            }

            if (RayHits(b, f, r, OrthoDF, OrthoDR, by, PieceType.Rook)) return true;
            if (RayHits(b, f, r, DiagDF, DiagDR, by, PieceType.Bishop)) return true;
            return false;
        }

        private static bool RayHits(Board b, int f, int r, int[] dfs, int[] drs, PieceColor by, PieceType slider)
        {
            for (int i = 0; i < dfs.Length; i++)
            {
                int nf = f + dfs[i], nr = r + drs[i];
                while (Sq.OnBoard(nf, nr))
                {
                    int t = Sq.Make(nf, nr);
                    if (b.IsHole(t)) break;
                    Piece p = b[t];
                    if (!p.IsEmpty)
                    {
                        if (p.Color == by && (p.Type == slider || p.Type == PieceType.Queen)) return true;
                        break;
                    }
                    nf += dfs[i];
                    nr += drs[i];
                }
            }
            return false;
        }

        // ------------------------------------------------------------------ draws & sanity

        public static bool IsInsufficientMaterial(Board b)
        {
            int minors = 0, lightBishops = 0, darkBishops = 0, knights = 0;
            for (int s = 0; s < 64; s++)
            {
                Piece p = b[s];
                switch (p.Type)
                {
                    case PieceType.None:
                    case PieceType.King:
                        break;
                    case PieceType.Bishop:
                        minors++;
                        if (Sq.IsLightSquare(s)) lightBishops++; else darkBishops++;
                        break;
                    case PieceType.Knight:
                        minors++;
                        knights++;
                        break;
                    default:
                        return false; // pawn, rook or queen on board
                }
            }
            if (minors <= 1) return true;
            // Only bishops, all on the same square colour.
            return knights == 0 && (lightBishops == 0 || darkBishops == 0);
        }

        /// <summary>
        /// Structural checks every position must pass, used to validate madness events:
        /// one king each, no pawns on the first/last rank, nothing standing in a hole,
        /// and the side that just moved is not in check.
        /// </summary>
        public static bool IsSane(Board b)
        {
            int wk = 0, bk = 0;
            for (int s = 0; s < 64; s++)
            {
                Piece p = b[s];
                if (p.IsEmpty) continue;
                if (b.IsHole(s)) return false;
                if (p.Type == PieceType.King) { if (p.Color == PieceColor.White) wk++; else bk++; }
                if (p.Type == PieceType.Pawn && (Sq.Rank(s) == 0 || Sq.Rank(s) == 7)) return false;
            }
            if (wk != 1 || bk != 1) return false;
            b.RecomputeKings();
            return !IsInCheck(b, b.SideToMove.Opponent());
        }

        // ------------------------------------------------------------------ testing

        /// <summary>Counts leaf nodes. Standard positions have published perft numbers for testing.</summary>
        public static long Perft(Board b, int depth)
        {
            if (depth == 0) return 1;
            var moves = new List<Move>(48);
            GenerateLegal(b, moves);
            if (depth == 1) return moves.Count;
            long n = 0;
            foreach (var m in moves)
            {
                var u = b.MakeMove(m);
                n += Perft(b, depth - 1);
                b.UnmakeMove(u);
            }
            return n;
        }
    }
}
