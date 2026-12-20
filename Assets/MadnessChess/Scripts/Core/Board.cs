using System;
using System.Collections.Generic;
using System.Text;

namespace MadnessChess.Core
{
    /// <summary>Everything needed to take a move back (used by the AI search and legality checks).</summary>
    public struct UndoInfo
    {
        public Move Move;
        public Piece Moved;
        public Piece Captured;
        public int CapturedSquare;
        public CastlingRights Castling;
        public int EnPassant;
        public int HalfmoveClock;
        public int FullmoveNumber;
    }

    /// <summary>
    /// The chess position plus the extra state that madness events add:
    /// holes (squares nobody can enter or pass through) and frozen pieces.
    /// </summary>
    public sealed class Board
    {
        public const string StartFen = "rnbqkbnr/pppppppp/8/8/8/8/PPPPPPPP/RNBQKBNR w KQkq - 0 1";

        private readonly Piece[] squares = new Piece[64];
        private readonly int[] kingSquare = { -1, -1 };
        private int nextPieceId = 1;

        public PieceColor SideToMove { get; set; }
        public CastlingRights Castling { get; set; }
        /// <summary>Square a pawn can capture onto en passant, or -1.</summary>
        public int EnPassant { get; set; } = -1;
        public int HalfmoveClock { get; set; }
        public int FullmoveNumber { get; set; } = 1;

        /// <summary>Madness: plies left that a square is a hole. A hole blocks movement and sliding attacks.</summary>
        public readonly int[] Holes = new int[64];

        /// <summary>Madness: piece id -> plies left frozen. Frozen pieces cannot move but still attack.</summary>
        public readonly Dictionary<int, int> Frozen = new Dictionary<int, int>();

        // Castling-rights mask per square: moving from or to these squares removes rights.
        private static readonly byte[] CastleMask = BuildCastleMask();

        private static byte[] BuildCastleMask()
        {
            var m = new byte[64];
            for (int i = 0; i < 64; i++) m[i] = (byte)CastlingRights.All;
            m[0] = (byte)(CastlingRights.All & ~CastlingRights.WhiteQueen);
            m[7] = (byte)(CastlingRights.All & ~CastlingRights.WhiteKing);
            m[4] = (byte)(CastlingRights.All & ~(CastlingRights.WhiteKing | CastlingRights.WhiteQueen));
            m[56] = (byte)(CastlingRights.All & ~CastlingRights.BlackQueen);
            m[63] = (byte)(CastlingRights.All & ~CastlingRights.BlackKing);
            m[60] = (byte)(CastlingRights.All & ~(CastlingRights.BlackKing | CastlingRights.BlackQueen));
            return m;
        }

        public Piece this[int s]
        {
            get { return squares[s]; }
            set
            {
                squares[s] = value;
                if (value.Type == PieceType.King) kingSquare[(int)value.Color] = s;
            }
        }

        public int KingSquare(PieceColor c) { return kingSquare[(int)c]; }
        public bool IsHole(int s) { return Holes[s] > 0; }
        /// <summary>Empty and not a hole.</summary>
        public bool IsFree(int s) { return squares[s].Type == PieceType.None && Holes[s] <= 0; }

        public bool IsFrozen(Piece p)
        {
            int t;
            return p.Id != 0 && Frozen.Count > 0 && Frozen.TryGetValue(p.Id, out t) && t > 0;
        }

        /// <summary>Creates a piece with a new unique id (does not place it).</summary>
        public Piece CreatePiece(PieceType type, PieceColor color)
        {
            return new Piece(type, color, nextPieceId++);
        }

        public void Clear()
        {
            Array.Clear(squares, 0, 64);
            Array.Clear(Holes, 0, 64);
            Frozen.Clear();
            kingSquare[0] = kingSquare[1] = -1;
            SideToMove = PieceColor.White;
            Castling = CastlingRights.None;
            EnPassant = -1;
            HalfmoveClock = 0;
            FullmoveNumber = 1;
        }

        public void RecomputeKings()
        {
            kingSquare[0] = kingSquare[1] = -1;
            for (int s = 0; s < 64; s++)
                if (squares[s].Type == PieceType.King) kingSquare[(int)squares[s].Color] = s;
        }

        public Board Clone()
        {
            var b = new Board();
            Array.Copy(squares, b.squares, 64);
            Array.Copy(Holes, b.Holes, 64);
            foreach (var kv in Frozen) b.Frozen[kv.Key] = kv.Value;
            b.kingSquare[0] = kingSquare[0];
            b.kingSquare[1] = kingSquare[1];
            b.nextPieceId = nextPieceId;
            b.SideToMove = SideToMove;
            b.Castling = Castling;
            b.EnPassant = EnPassant;
            b.HalfmoveClock = HalfmoveClock;
            b.FullmoveNumber = FullmoveNumber;
            return b;
        }

        public static Board CreateStandard() { return FromFen(StartFen); }

        public static Board FromFen(string fen)
        {
            var b = new Board();
            b.Clear();
            string[] parts = fen.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length < 1) throw new ArgumentException("Empty FEN");

            int rank = 7, file = 0;
            foreach (char c in parts[0])
            {
                if (c == '/') { rank--; file = 0; continue; }
                if (char.IsDigit(c)) { file += c - '0'; continue; }
                PieceType t = Piece.TypeFromChar(c);
                if (t == PieceType.None || !Sq.OnBoard(file, rank)) throw new ArgumentException("Bad FEN: " + fen);
                var color = char.IsUpper(c) ? PieceColor.White : PieceColor.Black;
                b[Sq.Make(file, rank)] = b.CreatePiece(t, color);
                file++;
            }

            b.SideToMove = (parts.Length > 1 && parts[1] == "b") ? PieceColor.Black : PieceColor.White;
            if (parts.Length > 2 && parts[2] != "-")
            {
                foreach (char c in parts[2])
                {
                    if (c == 'K') b.Castling |= CastlingRights.WhiteKing;
                    else if (c == 'Q') b.Castling |= CastlingRights.WhiteQueen;
                    else if (c == 'k') b.Castling |= CastlingRights.BlackKing;
                    else if (c == 'q') b.Castling |= CastlingRights.BlackQueen;
                }
            }
            b.EnPassant = (parts.Length > 3 && parts[3] != "-") ? Sq.Parse(parts[3]) : -1;
            int hm, fm;
            if (parts.Length > 4 && int.TryParse(parts[4], out hm)) b.HalfmoveClock = hm;
            if (parts.Length > 5 && int.TryParse(parts[5], out fm)) b.FullmoveNumber = Math.Max(1, fm);
            b.RecomputeKings();
            return b;
        }

        public string ToFen()
        {
            var sb = new StringBuilder(80);
            AppendPlacement(sb);
            sb.Append(SideToMove == PieceColor.White ? " w " : " b ");
            AppendCastling(sb);
            sb.Append(' ').Append(EnPassant >= 0 ? Sq.Name(EnPassant) : "-");
            sb.Append(' ').Append(HalfmoveClock).Append(' ').Append(FullmoveNumber);
            return sb.ToString();
        }

        /// <summary>Key used for threefold repetition (includes madness holes).</summary>
        public string PositionKey()
        {
            var sb = new StringBuilder(96);
            AppendPlacement(sb);
            sb.Append(SideToMove == PieceColor.White ? 'w' : 'b');
            AppendCastling(sb);
            sb.Append(EnPassant);
            for (int s = 0; s < 64; s++) if (Holes[s] > 0) sb.Append('h').Append(s);
            return sb.ToString();
        }

        private void AppendPlacement(StringBuilder sb)
        {
            for (int r = 7; r >= 0; r--)
            {
                int empty = 0;
                for (int f = 0; f < 8; f++)
                {
                    var p = squares[Sq.Make(f, r)];
                    if (p.IsEmpty) { empty++; continue; }
                    if (empty > 0) { sb.Append(empty); empty = 0; }
                    sb.Append(p.FenChar);
                }
                if (empty > 0) sb.Append(empty);
                if (r > 0) sb.Append('/');
            }
        }

        private void AppendCastling(StringBuilder sb)
        {
            if (Castling == CastlingRights.None) { sb.Append('-'); return; }
            if ((Castling & CastlingRights.WhiteKing) != 0) sb.Append('K');
            if ((Castling & CastlingRights.WhiteQueen) != 0) sb.Append('Q');
            if ((Castling & CastlingRights.BlackKing) != 0) sb.Append('k');
            if ((Castling & CastlingRights.BlackQueen) != 0) sb.Append('q');
        }

        /// <summary>Plays a move without any legality check. Use Rules/ChessGame for legal play.</summary>
        public UndoInfo MakeMove(Move m)
        {
            Piece p = squares[m.From];
            var u = new UndoInfo
            {
                Move = m,
                Moved = p,
                Castling = Castling,
                EnPassant = EnPassant,
                HalfmoveClock = HalfmoveClock,
                FullmoveNumber = FullmoveNumber,
                CapturedSquare = -1
            };

            int capSq = m.To;
            if ((m.Flags & MoveFlags.EnPassant) != 0) capSq = m.To + (p.Color == PieceColor.White ? -8 : 8);
            if (!squares[capSq].IsEmpty)
            {
                u.Captured = squares[capSq];
                u.CapturedSquare = capSq;
                squares[capSq] = Piece.Empty;
            }

            squares[m.From] = Piece.Empty;
            squares[m.To] = m.Promotion != PieceType.None ? p.WithType(m.Promotion) : p;
            if (p.Type == PieceType.King) kingSquare[(int)p.Color] = m.To;

            if ((m.Flags & MoveFlags.CastleKing) != 0)
            {
                squares[m.To - 1] = squares[m.To + 1];
                squares[m.To + 1] = Piece.Empty;
            }
            else if ((m.Flags & MoveFlags.CastleQueen) != 0)
            {
                squares[m.To + 1] = squares[m.To - 2];
                squares[m.To - 2] = Piece.Empty;
            }

            Castling = (CastlingRights)((byte)Castling & CastleMask[m.From] & CastleMask[m.To]);
            EnPassant = (m.Flags & MoveFlags.DoublePush) != 0 ? (m.From + m.To) / 2 : -1;
            HalfmoveClock = (p.Type == PieceType.Pawn || u.CapturedSquare >= 0) ? 0 : HalfmoveClock + 1;
            if (p.Color == PieceColor.Black) FullmoveNumber++;
            SideToMove = SideToMove.Opponent();
            return u;
        }

        public void UnmakeMove(in UndoInfo u)
        {
            Move m = u.Move;
            if ((m.Flags & MoveFlags.CastleKing) != 0)
            {
                squares[m.To + 1] = squares[m.To - 1];
                squares[m.To - 1] = Piece.Empty;
            }
            else if ((m.Flags & MoveFlags.CastleQueen) != 0)
            {
                squares[m.To - 2] = squares[m.To + 1];
                squares[m.To + 1] = Piece.Empty;
            }

            squares[m.To] = Piece.Empty;
            squares[m.From] = u.Moved;
            if (u.Moved.Type == PieceType.King) kingSquare[(int)u.Moved.Color] = m.From;
            if (u.CapturedSquare >= 0) squares[u.CapturedSquare] = u.Captured;

            Castling = u.Castling;
            EnPassant = u.EnPassant;
            HalfmoveClock = u.HalfmoveClock;
            FullmoveNumber = u.FullmoveNumber;
            SideToMove = SideToMove.Opponent();
        }

        /// <summary>Drops castling rights whose king or rook is no longer on its home square (after madness).</summary>
        public void RevalidateCastling()
        {
            if (!squares[4].Is(PieceType.King, PieceColor.White))
                Castling &= ~(CastlingRights.WhiteKing | CastlingRights.WhiteQueen);
            if (!squares[7].Is(PieceType.Rook, PieceColor.White)) Castling &= ~CastlingRights.WhiteKing;
            if (!squares[0].Is(PieceType.Rook, PieceColor.White)) Castling &= ~CastlingRights.WhiteQueen;
            if (!squares[60].Is(PieceType.King, PieceColor.Black))
                Castling &= ~(CastlingRights.BlackKing | CastlingRights.BlackQueen);
            if (!squares[63].Is(PieceType.Rook, PieceColor.Black)) Castling &= ~CastlingRights.BlackKing;
            if (!squares[56].Is(PieceType.Rook, PieceColor.Black)) Castling &= ~CastlingRights.BlackQueen;
        }

        public int Count(PieceType type, PieceColor color)
        {
            int n = 0;
            for (int s = 0; s < 64; s++) if (squares[s].Is(type, color)) n++;
            return n;
        }

        public void SquaresOf(PieceColor color, List<int> result)
        {
            result.Clear();
            for (int s = 0; s < 64; s++) if (squares[s].Is(color)) result.Add(s);
        }

        public static int Value(PieceType t)
        {
            switch (t)
            {
                case PieceType.Pawn: return 100;
                case PieceType.Knight: return 320;
                case PieceType.Bishop: return 330;
                case PieceType.Rook: return 500;
                case PieceType.Queen: return 900;
                default: return 0;
            }
        }

        /// <summary>Material in centipawns (kings not counted).</summary>
        public int Material(PieceColor color)
        {
            int sum = 0;
            for (int s = 0; s < 64; s++) if (squares[s].Is(color)) sum += Value(squares[s].Type);
            return sum;
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            for (int r = 7; r >= 0; r--)
            {
                for (int f = 0; f < 8; f++)
                {
                    int s = Sq.Make(f, r);
                    sb.Append(Holes[s] > 0 ? '#' : squares[s].FenChar).Append(' ');
                }
                sb.AppendLine();
            }
            return sb.ToString();
        }
    }
}
