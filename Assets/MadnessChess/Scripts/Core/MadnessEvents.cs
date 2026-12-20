using System;
using System.Collections.Generic;

namespace MadnessChess.Core
{
    /// <summary>What the 3D layer should play when an event fires.</summary>
    public enum MadnessCue
    {
        None, Swap, Teleport, Shapeshift, Sinkhole, Freeze, Resurrect, Frenzy, Mirror, Surge, Vanish,
        Blackout, Vertigo, Hallucination, Whispers
    }

    /// <summary>Result of a madness event, sent to the HUD, visuals and audio.</summary>
    public sealed class MadnessOutcome
    {
        public string EventId;
        public string Title;
        public string Message;
        public MadnessCue Cue;
        public bool ChangesBoard;
        public bool GrantsExtraMove;
        public readonly List<int> Squares = new List<int>(); // squares worth highlighting
        internal Action<ChessGame> OnCommit;
    }

    /// <summary>Data an event can use. Board is a private copy; edit it freely.</summary>
    public sealed class MadnessContext
    {
        public readonly Board Board;
        public readonly Random Rng;
        public readonly ChessGame Game;
        private readonly List<int> scratch = new List<int>(64);

        public MadnessContext(Board board, Random rng, ChessGame game)
        {
            Board = board;
            Rng = rng;
            Game = game;
        }

        public PieceColor SideToMove { get { return Board.SideToMove; } }

        public PieceColor RandomColor() { return Rng.Next(2) == 0 ? PieceColor.White : PieceColor.Black; }

        /// <summary>Random square holding a piece that matches the filter, or -1.</summary>
        public int RandomPieceSquare(Func<Piece, int, bool> filter)
        {
            scratch.Clear();
            for (int s = 0; s < 64; s++)
            {
                Piece p = Board[s];
                if (!p.IsEmpty && filter(p, s)) scratch.Add(s);
            }
            return scratch.Count == 0 ? -1 : scratch[Rng.Next(scratch.Count)];
        }

        /// <summary>Random empty, non-hole square that matches the filter, or -1.</summary>
        public int RandomFreeSquare(Func<int, bool> filter)
        {
            scratch.Clear();
            for (int s = 0; s < 64; s++) if (Board.IsFree(s) && (filter == null || filter(s))) scratch.Add(s);
            return scratch.Count == 0 ? -1 : scratch[Rng.Next(scratch.Count)];
        }

        public static bool PawnCanStand(int square)
        {
            int r = Sq.Rank(square);
            return r != 0 && r != 7;
        }

        public static string Describe(Piece p)
        {
            return p.Color.Name() + "'s " + p.Type.ToString().ToLowerInvariant();
        }
    }

    /// <summary>
    /// Base class for all madness events. To add your own: subclass this, return an
    /// outcome from Apply (or null if it cannot happen right now), and add it to
    /// MadnessLibrary.CreateDefault(). ChessGame validates the result and retries.
    /// </summary>
    public abstract class MadnessEvent
    {
        public abstract string Id { get; }
        public abstract string Title { get; }
        /// <summary>Relative chance of being picked.</summary>
        public virtual int Weight { get { return 10; } }
        /// <summary>Madness level (0..1) needed before this event can appear.</summary>
        public virtual float MinMadness { get { return 0f; } }
        /// <summary>One line for players (shown in the Index).</summary>
        public virtual string Description { get { return ""; } }

        public abstract MadnessOutcome Apply(MadnessContext ctx);

        protected MadnessOutcome Outcome(string message, MadnessCue cue, bool changesBoard)
        {
            return new MadnessOutcome { Title = Title, Message = message, Cue = cue, ChangesBoard = changesBoard };
        }
    }

    // ====================================================================== board events

    /// <summary>Two pieces of the same colour trade places.</summary>
    public sealed class SwapEvent : MadnessEvent
    {
        public override string Id { get { return "swap"; } }
        public override string Title { get { return "Identity Crisis"; } }
        public override string Description { get { return "Two pieces of the same side swap places."; } }
        public override int Weight { get { return 14; } }

        public override MadnessOutcome Apply(MadnessContext ctx)
        {
            PieceColor c = ctx.RandomColor();
            int a = ctx.RandomPieceSquare((p, s) => p.Color == c && p.Type != PieceType.King);
            if (a < 0) return null;
            Piece pa = ctx.Board[a];
            int b = ctx.RandomPieceSquare((p, s) => p.Color == c && p.Type != PieceType.King && p.Type != pa.Type);
            if (b < 0) return null;
            Piece pb = ctx.Board[b];
            if (pa.Type == PieceType.Pawn && !MadnessContext.PawnCanStand(b)) return null;
            if (pb.Type == PieceType.Pawn && !MadnessContext.PawnCanStand(a)) return null;

            ctx.Board[a] = pb;
            ctx.Board[b] = pa;
            var o = Outcome(MadnessContext.Describe(pa) + " and " + pb.Type.ToString().ToLowerInvariant()
                            + " swapped bodies (" + Sq.Name(a) + " <-> " + Sq.Name(b) + ").", MadnessCue.Swap, true);
            o.Squares.Add(a);
            o.Squares.Add(b);
            return o;
        }
    }

    /// <summary>A random piece blinks to a random empty square.</summary>
    public sealed class TeleportEvent : MadnessEvent
    {
        public override string Id { get { return "teleport"; } }
        public override string Title { get { return "Blink"; } }
        public override string Description { get { return "A piece vanishes and reappears on a random empty square."; } }
        public override int Weight { get { return 14; } }

        public override MadnessOutcome Apply(MadnessContext ctx)
        {
            int from = ctx.RandomPieceSquare((p, s) => p.Type != PieceType.King);
            if (from < 0) return null;
            Piece p0 = ctx.Board[from];
            int to = ctx.RandomFreeSquare(s => p0.Type != PieceType.Pawn || MadnessContext.PawnCanStand(s));
            if (to < 0) return null;
            ctx.Board[from] = Piece.Empty;
            ctx.Board[to] = p0;
            var o = Outcome(MadnessContext.Describe(p0) + " vanished from " + Sq.Name(from)
                            + " and reappeared on " + Sq.Name(to) + ".", MadnessCue.Teleport, true);
            o.Squares.Add(from);
            o.Squares.Add(to);
            return o;
        }
    }

    /// <summary>One piece of each side turns into something else.</summary>
    public sealed class ShapeshiftEvent : MadnessEvent
    {
        private static readonly PieceType[] Pool =
        {
            PieceType.Pawn, PieceType.Pawn, PieceType.Knight, PieceType.Knight, PieceType.Knight,
            PieceType.Bishop, PieceType.Bishop, PieceType.Bishop, PieceType.Rook, PieceType.Rook, PieceType.Queen
        };

        public override string Id { get { return "shapeshift"; } }
        public override string Title { get { return "Metamorphosis"; } }
        public override string Description { get { return "One piece on each side turns into a different piece."; } }
        public override int Weight { get { return 12; } }
        public override float MinMadness { get { return 0.2f; } }

        public override MadnessOutcome Apply(MadnessContext ctx)
        {
            var o = Outcome("", MadnessCue.Shapeshift, true);
            var parts = new List<string>();
            foreach (PieceColor c in new[] { PieceColor.White, PieceColor.Black })
            {
                int s = ctx.RandomPieceSquare((p, sq) => p.Color == c && p.Type != PieceType.King);
                if (s < 0) continue;
                Piece old = ctx.Board[s];
                PieceType t = Pool[ctx.Rng.Next(Pool.Length)];
                if (t == old.Type) continue;
                if (t == PieceType.Pawn && !MadnessContext.PawnCanStand(s)) continue;
                ctx.Board[s] = old.WithType(t);
                parts.Add(MadnessContext.Describe(old) + " on " + Sq.Name(s) + " became a " + t.ToString().ToLowerInvariant());
                o.Squares.Add(s);
            }
            if (parts.Count == 0) return null;
            o.Message = string.Join(". ", parts.ToArray()) + ".";
            return o;
        }
    }

    /// <summary>A few empty squares collapse into holes for a while.</summary>
    public sealed class SinkholeEvent : MadnessEvent
    {
        public override string Id { get { return "sinkhole"; } }
        public override string Title { get { return "The Floor Gives Way"; } }
        public override string Description { get { return "Empty squares collapse into holes. Nothing can stand on or cross them until they close."; } }
        public override int Weight { get { return 12; } }

        public override MadnessOutcome Apply(MadnessContext ctx)
        {
            int count = 2 + ctx.Rng.Next(3);
            int plies = 6;
            var o = Outcome("", MadnessCue.Sinkhole, true);
            for (int i = 0; i < count; i++)
            {
                int s = ctx.RandomFreeSquare(sq => Sq.Rank(sq) >= 2 && Sq.Rank(sq) <= 5);
                if (s < 0) break;
                ctx.Board.Holes[s] = plies;
                o.Squares.Add(s);
            }
            if (o.Squares.Count == 0) return null;
            var names = o.Squares.ConvertAll(Sq.Name);
            o.Message = "Holes opened at " + string.Join(", ", names.ToArray()) + ". Nothing may cross them for " + (plies / 2) + " turns.";
            return o;
        }
    }

    /// <summary>One piece of each side cannot move for two of its turns.</summary>
    public sealed class FreezeEvent : MadnessEvent
    {
        public override string Id { get { return "freeze"; } }
        public override string Title { get { return "Paralysis"; } }
        public override string Description { get { return "One piece on each side is paralysed for two turns. It still guards its squares."; } }
        public override int Weight { get { return 10; } }

        public override MadnessOutcome Apply(MadnessContext ctx)
        {
            var o = Outcome("", MadnessCue.Freeze, true);
            var parts = new List<string>();
            foreach (PieceColor c in new[] { PieceColor.White, PieceColor.Black })
            {
                int s = ctx.RandomPieceSquare((p, sq) => p.Color == c && p.Type != PieceType.King && p.Type != PieceType.Pawn);
                if (s < 0) s = ctx.RandomPieceSquare((p, sq) => p.Color == c && p.Type != PieceType.King);
                if (s < 0) continue;
                Piece p0 = ctx.Board[s];
                ctx.Board.Frozen[p0.Id] = 4;
                parts.Add(MadnessContext.Describe(p0) + " on " + Sq.Name(s));
                o.Squares.Add(s);
            }
            if (parts.Count == 0) return null;
            o.Message = string.Join(" and ", parts.ToArray()) + " are paralysed for 2 turns.";
            return o;
        }
    }

    /// <summary>A lost piece of the side that is behind returns to its home rank.</summary>
    public sealed class ResurrectionEvent : MadnessEvent
    {
        public override string Id { get { return "resurrect"; } }
        public override string Title { get { return "They Return"; } }
        public override string Description { get { return "A lost piece of the side that is behind crawls back onto its home rank."; } }
        public override int Weight { get { return 8; } }
        public override float MinMadness { get { return 0.3f; } }

        public override MadnessOutcome Apply(MadnessContext ctx)
        {
            int w = ctx.Board.Material(PieceColor.White), b = ctx.Board.Material(PieceColor.Black);
            PieceColor side = w == b ? ctx.RandomColor() : (w < b ? PieceColor.White : PieceColor.Black);
            IReadOnlyList<Piece> lost = ctx.Game.Lost(side);
            if (lost.Count == 0) return null;

            var candidates = new List<Piece>();
            foreach (var p in lost) if (p.Type != PieceType.Pawn && p.Type != PieceType.King) candidates.Add(p);
            if (candidates.Count == 0) foreach (var p in lost) if (p.Type == PieceType.Pawn) candidates.Add(p);
            if (candidates.Count == 0) return null;

            Piece ghost = candidates[ctx.Rng.Next(candidates.Count)];
            int homeRank = side == PieceColor.White ? 0 : 7;
            if (ghost.Type == PieceType.Pawn) homeRank = side == PieceColor.White ? 1 : 6;
            int s = ctx.RandomFreeSquare(sq => Sq.Rank(sq) == homeRank);
            if (s < 0) return null;

            Piece reborn = ctx.Board.CreatePiece(ghost.Type, side);
            ctx.Board[s] = reborn;
            var o = Outcome(side.Name() + "'s fallen " + ghost.Type.ToString().ToLowerInvariant()
                            + " crawls back onto " + Sq.Name(s) + ".", MadnessCue.Resurrect, true);
            o.Squares.Add(s);
            o.OnCommit = g => g.RemoveFromLost(ghost);
            return o;
        }
    }

    /// <summary>The player to move gets two moves in a row (ends early if the first gives check).</summary>
    public sealed class FrenzyEvent : MadnessEvent
    {
        public override string Id { get { return "frenzy"; } }
        public override string Title { get { return "Frenzy"; } }
        public override string Description { get { return "The player to move takes two moves in a row. Giving check ends it."; } }
        public override int Weight { get { return 6; } }
        public override float MinMadness { get { return 0.4f; } }

        public override MadnessOutcome Apply(MadnessContext ctx)
        {
            var o = Outcome(ctx.SideToMove.Name() + " moves twice! (A check ends the frenzy.)", MadnessCue.Frenzy, false);
            o.GrantsExtraMove = true;
            return o;
        }
    }

    /// <summary>The whole board is mirrored left to right.</summary>
    public sealed class MirrorEvent : MadnessEvent
    {
        public override string Id { get { return "mirror"; } }
        public override string Title { get { return "Looking Glass"; } }
        public override string Description { get { return "The whole board flips from left to right."; } }
        public override int Weight { get { return 4; } }
        public override float MinMadness { get { return 0.6f; } }

        public override MadnessOutcome Apply(MadnessContext ctx)
        {
            var pieces = new Piece[64];
            var holes = new int[64];
            for (int s = 0; s < 64; s++)
            {
                int m = Sq.Make(7 - Sq.File(s), Sq.Rank(s));
                pieces[m] = ctx.Board[s];
                holes[m] = ctx.Board.Holes[s];
            }
            for (int s = 0; s < 64; s++)
            {
                ctx.Board[s] = pieces[s];
                ctx.Board.Holes[s] = holes[s];
            }
            return Outcome("The board turned inside out. Left is right now.", MadnessCue.Mirror, true);
        }
    }

    /// <summary>Every pawn that can steps forward at once (never onto the last rank).</summary>
    public sealed class SurgeEvent : MadnessEvent
    {
        public override string Id { get { return "surge"; } }
        public override string Title { get { return "March of the Damned"; } }
        public override string Description { get { return "Every pawn that can steps forward at once."; } }
        public override int Weight { get { return 8; } }
        public override float MinMadness { get { return 0.2f; } }

        public override MadnessOutcome Apply(MadnessContext ctx)
        {
            var original = ctx.Board.Clone();
            var o = Outcome("", MadnessCue.Surge, true);
            int moved = 0;
            for (int s = 0; s < 64; s++)
            {
                Piece p = original[s];
                if (p.Type != PieceType.Pawn) continue;
                int dir = p.Color == PieceColor.White ? 8 : -8;
                int t = s + dir;
                if (t < 0 || t > 63 || !MadnessContext.PawnCanStand(t) || !original.IsFree(t)) continue;
                ctx.Board[s] = Piece.Empty;
                ctx.Board[t] = p;
                o.Squares.Add(t);
                moved++;
            }
            if (moved == 0) return null;
            o.Message = moved + " pawns lurched forward on their own.";
            return o;
        }
    }

    /// <summary>Each side loses one random pawn.</summary>
    public sealed class VanishEvent : MadnessEvent
    {
        public override string Id { get { return "vanish"; } }
        public override string Title { get { return "Lost Souls"; } }
        public override string Description { get { return "Each side loses a random pawn to the dark."; } }
        public override int Weight { get { return 6; } }
        public override float MinMadness { get { return 0.5f; } }

        public override MadnessOutcome Apply(MadnessContext ctx)
        {
            int w = ctx.RandomPieceSquare((p, s) => p.Is(PieceType.Pawn, PieceColor.White));
            int b = ctx.RandomPieceSquare((p, s) => p.Is(PieceType.Pawn, PieceColor.Black));
            if (w < 0 || b < 0) return null;
            Piece pw = ctx.Board[w], pb = ctx.Board[b];
            ctx.Board[w] = Piece.Empty;
            ctx.Board[b] = Piece.Empty;
            var o = Outcome("The pawns on " + Sq.Name(w) + " and " + Sq.Name(b) + " were taken by the dark.", MadnessCue.Vanish, true);
            o.Squares.Add(w);
            o.Squares.Add(b);
            o.OnCommit = g => { g.AddToLost(pw); g.AddToLost(pb); };
            return o;
        }
    }

    // ====================================================================== visual-only events

    public sealed class BlackoutEvent : MadnessEvent
    {
        public override string Id { get { return "blackout"; } }
        public override string Title { get { return "Lights Out"; } }
        public override string Description { get { return "The lights die until your next move. Only your lantern remains."; } }
        public override int Weight { get { return 8; } }
        public override float MinMadness { get { return 0.2f; } }
        public override MadnessOutcome Apply(MadnessContext ctx)
        {
            return Outcome("The lights die. Only your lantern remains.", MadnessCue.Blackout, false);
        }
    }

    public sealed class VertigoEvent : MadnessEvent
    {
        public override string Id { get { return "vertigo"; } }
        public override string Title { get { return "Vertigo"; } }
        public override string Description { get { return "The board tilts and sways until your next move."; } }
        public override int Weight { get { return 8; } }
        public override MadnessOutcome Apply(MadnessContext ctx)
        {
            return Outcome("The board tilts. Or is it you?", MadnessCue.Vertigo, false);
        }
    }

    public sealed class HallucinationEvent : MadnessEvent
    {
        public override string Id { get { return "hallucination"; } }
        public override string Title { get { return "Hallucination"; } }
        public override string Description { get { return "Some enemy pieces look like other pieces. Trust the move markers, not your eyes."; } }
        public override int Weight { get { return 8; } }
        public override float MinMadness { get { return 0.4f; } }
        public override MadnessOutcome Apply(MadnessContext ctx)
        {
            return Outcome("Some pieces are not what they seem. Trust the move markers, not your eyes.", MadnessCue.Hallucination, false);
        }
    }

    public sealed class WhispersEvent : MadnessEvent
    {
        public override string Id { get { return "whispers"; } }
        public override string Title { get { return "Whispers"; } }
        public override string Description { get { return "Voices crowd your vision with things you should not hear."; } }
        public override int Weight { get { return 8; } }
        public override MadnessOutcome Apply(MadnessContext ctx)
        {
            return Outcome("Something on the board is talking to you.", MadnessCue.Whispers, false);
        }
    }

    // ====================================================================== registry

    public static class MadnessLibrary
    {
        /// <summary>All built-in events. Add your own here.</summary>
        public static List<MadnessEvent> CreateDefault()
        {
            return new List<MadnessEvent>
            {
                new SwapEvent(),
                new TeleportEvent(),
                new ShapeshiftEvent(),
                new SinkholeEvent(),
                new FreezeEvent(),
                new ResurrectionEvent(),
                new FrenzyEvent(),
                new MirrorEvent(),
                new SurgeEvent(),
                new VanishEvent(),
                new BlackoutEvent(),
                new VertigoEvent(),
                new HallucinationEvent(),
                new WhispersEvent()
            };
        }
    }
}
