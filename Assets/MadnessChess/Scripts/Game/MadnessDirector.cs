using System;
using System.Collections.Generic;
using MadnessChess.Core;
using UnityEngine;

namespace MadnessChess
{
    [Serializable]
    public class MadnessEventSetting
    {
        public string Id;
        public bool Enabled = true;
        [Range(0f, 5f)] public float WeightMultiplier = 1f;
    }

    /// <summary>
    /// The madness meter. It rises every ply, faster on captures and checks. The higher it is,
    /// the more often chaos events fire and the stronger the visual effects get.
    /// Tune everything in the Inspector while playing.
    /// </summary>
    public class MadnessDirector : MonoBehaviour
    {
        [Header("Meter")]
        public bool MadnessEnabled = true;
        [Range(0f, 100f)] public float Madness;
        public float MaxMadness = 100f;
        public float StartMadness = 5f;

        [Header("Gain")]
        public float PerPly = 1.5f;
        public float PerCapture = 7f;
        public float PerMajorCapture = 12f;
        public float PerCheck = 6f;
        public float PerEvent = 3f;
        [Tooltip("When the meter is full an event is guaranteed, then the meter drops by this much.")]
        public float FullMadnessRelease = 35f;

        [Header("Events")]
        public int MinPliesBetweenEvents = 3;
        [Tooltip("Chance of an event after a move, per tier (Lucid, Uneasy, Disturbed, Unhinged, MADNESS).")]
        public float[] EventChanceByTier = { 0.0f, 0.18f, 0.3f, 0.45f, 0.7f };
        [Tooltip("0 = different every game. Any other number = same madness every game (handy for testing).")]
        public int Seed = 0;
        public List<MadnessEventSetting> Events = new List<MadnessEventSetting>();

        public static readonly string[] TierNames = { "Lucid", "Uneasy", "Disturbed", "Unhinged", "MADNESS" };

        public float Madness01 { get { return MaxMadness <= 0f ? 0f : Mathf.Clamp01(Madness / MaxMadness); } }
        public int Tier { get { return Mathf.Clamp(Mathf.FloorToInt(Madness01 * 5f), 0, 4); } }
        public string TierName { get { return TierNames[Tier]; } }
        public System.Random Rng { get { return rng; } }
        public MadnessOutcome LastOutcome { get; private set; }
        /// <summary>Each ward (item "Ward Charm") cancels the next madness event.</summary>
        public int Wards { get; set; }
        /// <summary>Raised when a ward cancels an event.</summary>
        public event Action WardBroken;

        private List<MadnessEvent> library;
        private System.Random rng = new System.Random();
        private int pliesSinceEvent;

        private void Reset() { SyncEventList(); }
        private void OnValidate() { SyncEventList(); }

        /// <summary>Makes sure every built-in event appears in the Inspector list.</summary>
        public void SyncEventList()
        {
            if (Events == null) Events = new List<MadnessEventSetting>();
            foreach (var ev in MadnessLibrary.CreateDefault())
            {
                bool found = false;
                foreach (var s in Events) if (s != null && s.Id == ev.Id) { found = true; break; }
                if (!found) Events.Add(new MadnessEventSetting { Id = ev.Id });
            }
        }

        public void ResetMadness()
        {
            if (library == null) library = MadnessLibrary.CreateDefault();
            SyncEventList();
            rng = Seed == 0 ? new System.Random() : new System.Random(Seed);
            Madness = StartMadness;
            pliesSinceEvent = 0;
            LastOutcome = null;
            Wards = 0;
        }

        /// <summary>Raise (positive) or lower (negative) the meter right away, e.g. from an item.</summary>
        public void AddMadness(float amount)
        {
            Madness = Mathf.Clamp(Madness + amount, 0f, MaxMadness);
        }

        /// <summary>Called after every move. Returns the event that fired (already applied to the game) or null.</summary>
        public MadnessOutcome AfterMove(ChessGame game, MoveRecord rec)
        {
            if (!MadnessEnabled || game == null) return null;
            Madness += PerPly;
            if (!rec.Captured.IsEmpty)
                Madness += rec.Captured.Type == PieceType.Queen || rec.Captured.Type == PieceType.Rook ? PerMajorCapture : PerCapture;
            if (rec.GaveCheck) Madness += PerCheck;
            Madness = Mathf.Clamp(Madness, 0f, MaxMadness);

            pliesSinceEvent++;
            if (game.IsOver) return null;

            bool full = Madness >= MaxMadness - 0.01f;
            if (!full)
            {
                if (pliesSinceEvent < MinPliesBetweenEvents) return null;
                float chance = EventChanceByTier != null && EventChanceByTier.Length > Tier ? EventChanceByTier[Tier] : 0f;
                if (rng.NextDouble() >= chance) return null;
            }

            if (Wards > 0)
            {
                Wards--;
                pliesSinceEvent = 0;
                if (full) Madness = Mathf.Max(0f, Madness - FullMadnessRelease);
                if (WardBroken != null) WardBroken();
                return null;
            }

            MadnessOutcome o = TriggerRandom(game);
            if (o != null && full) Madness = Mathf.Max(0f, Madness - FullMadnessRelease);
            return o;
        }

        /// <summary>Fires a random eligible event right now (used by AfterMove and the M debug key).</summary>
        public MadnessOutcome TriggerRandom(ChessGame game, bool ignoreTier = false)
        {
            if (library == null) ResetMadness();
            var pool = new List<MadnessEvent>(library);
            for (int attempt = 0; attempt < 6 && pool.Count > 0; attempt++)
            {
                MadnessEvent ev = PickWeighted(pool, ignoreTier);
                if (ev == null) return null;
                pool.Remove(ev);
                MadnessOutcome o = game.TryApplyMadness(ev, rng);
                if (o != null)
                {
                    pliesSinceEvent = 0;
                    Madness = Mathf.Clamp(Madness + PerEvent, 0f, MaxMadness);
                    LastOutcome = o;
                    return o;
                }
            }
            return null;
        }

        public MadnessOutcome TriggerById(ChessGame game, string id)
        {
            if (library == null) ResetMadness();
            foreach (var ev in library)
            {
                if (ev.Id != id) continue;
                MadnessOutcome o = game.TryApplyMadness(ev, rng);
                if (o != null) { pliesSinceEvent = 0; LastOutcome = o; }
                return o;
            }
            return null;
        }

        private MadnessEvent PickWeighted(List<MadnessEvent> pool, bool ignoreTier)
        {
            float m = Madness01;
            float total = 0f;
            var weights = new float[pool.Count];
            for (int i = 0; i < pool.Count; i++)
            {
                MadnessEvent ev = pool[i];
                MadnessEventSetting s = SettingFor(ev.Id);
                if (s != null && !s.Enabled) continue;
                if (!ignoreTier && m + 0.0001f < ev.MinMadness) continue;
                weights[i] = ev.Weight * (s != null ? s.WeightMultiplier : 1f);
                total += weights[i];
            }
            if (total <= 0f) return null;
            double roll = rng.NextDouble() * total;
            for (int i = 0; i < pool.Count; i++)
            {
                roll -= weights[i];
                if (roll <= 0 && weights[i] > 0f) return pool[i];
            }
            for (int i = pool.Count - 1; i >= 0; i--) if (weights[i] > 0f) return pool[i];
            return null;
        }

        private MadnessEventSetting SettingFor(string id)
        {
            if (Events == null) return null;
            foreach (var s in Events) if (s != null && s.Id == id) return s;
            return null;
        }
    }
}
