// Madness Chess - core types.
// Everything in the Core folder is plain C# (no UnityEngine), so the rules can be
// unit tested outside Unity and the AI can run on a background thread.
using System;

namespace MadnessChess.Core
{
    public enum PieceType : byte { None = 0, Pawn = 1, Knight = 2, Bishop = 3, Rook = 4, Queen = 5, King = 6 }

    public enum PieceColor : byte { White = 0, Black = 1 }

    public enum GameResult { Ongoing, WhiteWins, BlackWins, Draw }

    [Flags]
    public enum CastlingRights : byte
    {
        None = 0,
        WhiteKing = 1,
        WhiteQueen = 2,
        BlackKing = 4,
        BlackQueen = 8,
        All = 15
    }

    [Flags]
    public enum MoveFlags : byte
    {
        None = 0,
        Capture = 1,
        DoublePush = 2,
        EnPassant = 4,
        CastleKing = 8,
        CastleQueen = 16,
        Promotion = 32
    }

    public static class ColorExtensions
    {
        public static PieceColor Opponent(this PieceColor c)
        {
            return c == PieceColor.White ? PieceColor.Black : PieceColor.White;
        }

        public static string Name(this PieceColor c)
        {
            return c == PieceColor.White ? "White" : "Black";
        }
    }

    /// <summary>
    /// A piece on the board. Id is a stable identity so the 3D view can keep
    /// tracking the same GameObject through moves, promotions and madness events.
    /// </summary>
    public readonly struct Piece : IEquatable<Piece>
    {
        public readonly PieceType Type;
        public readonly PieceColor Color;
        public readonly int Id;

        public Piece(PieceType type, PieceColor color, int id)
        {
            Type = type;
            Color = color;
            Id = id;
        }

        public static readonly Piece Empty = default(Piece);

        public bool IsEmpty { get { return Type == PieceType.None; } }

        public bool Is(PieceColor color) { return Type != PieceType.None && Color == color; }

        public bool Is(PieceType type, PieceColor color) { return Type == type && Color == color && type != PieceType.None; }

        public Piece WithType(PieceType type) { return new Piece(type, Color, Id); }

        public char FenChar { get { return ToFenChar(Type, Color); } }

        public static char ToFenChar(PieceType type, PieceColor color)
        {
            char c;
            switch (type)
            {
                case PieceType.Pawn: c = 'p'; break;
                case PieceType.Knight: c = 'n'; break;
                case PieceType.Bishop: c = 'b'; break;
                case PieceType.Rook: c = 'r'; break;
                case PieceType.Queen: c = 'q'; break;
                case PieceType.King: c = 'k'; break;
                default: return '.';
            }
            return color == PieceColor.White ? char.ToUpperInvariant(c) : c;
        }

        public static PieceType TypeFromChar(char c)
        {
            switch (char.ToLowerInvariant(c))
            {
                case 'p': return PieceType.Pawn;
                case 'n': return PieceType.Knight;
                case 'b': return PieceType.Bishop;
                case 'r': return PieceType.Rook;
                case 'q': return PieceType.Queen;
                case 'k': return PieceType.King;
                default: return PieceType.None;
            }
        }

        public static string TypeName(PieceType type)
        {
            return type == PieceType.None ? "Empty" : type.ToString();
        }

        public bool Equals(Piece other) { return Type == other.Type && Color == other.Color && Id == other.Id; }
        public override bool Equals(object obj) { return obj is Piece p && Equals(p); }
        public override int GetHashCode() { return ((int)Type * 31 + (int)Color) * 997 + Id; }
        public override string ToString() { return IsEmpty ? "Empty" : Color.Name() + " " + Type; }
    }

    /// <summary>Square helpers. Squares are 0..63, a1 = 0, h1 = 7, a8 = 56, h8 = 63.</summary>
    public static class Sq
    {
        public static int File(int s) { return s & 7; }
        public static int Rank(int s) { return s >> 3; }
        public static int Make(int file, int rank) { return rank * 8 + file; }
        public static bool OnBoard(int file, int rank) { return (uint)file < 8u && (uint)rank < 8u; }
        public static bool IsLightSquare(int s) { return ((File(s) + Rank(s)) & 1) == 1; }

        public static string Name(int s)
        {
            if (s < 0 || s > 63) return "-";
            return new string(new[] { (char)('a' + File(s)), (char)('1' + Rank(s)) });
        }

        public static int Parse(string name)
        {
            if (string.IsNullOrEmpty(name) || name.Length < 2) return -1;
            int f = char.ToLowerInvariant(name[0]) - 'a';
            int r = name[1] - '1';
            return OnBoard(f, r) ? Make(f, r) : -1;
        }
    }

    public readonly struct Move : IEquatable<Move>
    {
        public readonly int From;
        public readonly int To;
        public readonly MoveFlags Flags;
        public readonly PieceType Promotion;

        public Move(int from, int to, MoveFlags flags = MoveFlags.None, PieceType promotion = PieceType.None)
        {
            From = from;
            To = to;
            Flags = flags;
            Promotion = promotion;
        }

        public bool IsCapture { get { return (Flags & MoveFlags.Capture) != 0; } }
        public bool IsEnPassant { get { return (Flags & MoveFlags.EnPassant) != 0; } }
        public bool IsCastle { get { return (Flags & (MoveFlags.CastleKing | MoveFlags.CastleQueen)) != 0; } }
        public bool IsPromotion { get { return Promotion != PieceType.None; } }

        /// <summary>Long algebraic form, e.g. e2e4 or e7e8q.</summary>
        public string Uci
        {
            get
            {
                string s = Sq.Name(From) + Sq.Name(To);
                if (IsPromotion) s += char.ToLowerInvariant(Piece.ToFenChar(Promotion, PieceColor.Black));
                return s;
            }
        }

        public bool Equals(Move other) { return From == other.From && To == other.To && Promotion == other.Promotion; }
        public override bool Equals(object obj) { return obj is Move m && Equals(m); }
        public override int GetHashCode() { return (From * 64 + To) * 8 + (int)Promotion; }
        public override string ToString() { return Uci; }
    }
}
