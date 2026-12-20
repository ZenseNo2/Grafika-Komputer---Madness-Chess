using System;
using System.Collections;
using System.Collections.Generic;
using MadnessChess.Core;
using UnityEngine;

namespace MadnessChess
{
    public enum ItemKind { SmellingSalts, HolyWater, BlackCandle, WardCharm, Bloodlust }

    [Serializable]
    public class ItemDefinition
    {
        public ItemKind Kind;
        public string Name;
        [TextArea(2, 3)] public string Description;
        public bool Enabled = true;
        [Tooltip("How often this item drops compared to the others.")]
        [Range(0f, 10f)] public float DropWeight = 1f;
        public Color Tint = Color.white;
        [Tooltip("Icon in the item slots (filled by Tools > Madness Chess > Build UI).")]
        public Sprite Icon;
    }

    /// <summary>
    /// Items. When a piece is captured the capturing player may find an item (and the player who lost the
    /// piece sometimes gets one too). Keys 1-3 use the items in the slots on your turn; using one does not
    /// end your turn. Computer players don't collect items. Everything is tunable in the Inspector.
    /// </summary>
    public class ItemDirector : MonoBehaviour
    {
        [Header("Drops")]
        public bool ItemsEnabled = true;
        [Tooltip("Chance the capturing player finds an item.")]
        [Range(0f, 1f)] public float DropChance = 0.35f;
        [Tooltip("Extra chance when the captured piece is a knight, bishop, rook or queen.")]
        [Range(0f, 1f)] public float MajorPieceBonus = 0.2f;
        [Tooltip("Chance the player who lost the piece finds one instead.")]
        [Range(0f, 1f)] public float LossDropChance = 0.12f;
        [Range(1, 3)] public int Slots = 3;

        [Header("Effects")]
        [Tooltip("Smelling Salts: how much the madness meter drops (meter is 0-100).")]
        public float SaltsCalm = 25f;
        [Tooltip("Black Candle: how much the madness meter rises before the event.")]
        public float CandleMadness = 15f;

        [Header("Look")]
        [Tooltip("Seconds the glowing wisp takes to fly from the captured piece to your slots.")]
        public float WispSeconds = 1.1f;

        public List<ItemDefinition> Items = new List<ItemDefinition>();

        [Header("References (auto-filled by GameBootstrap)")]
        public GameController Controller;
        public MadnessDirector Director;
        public MadnessVisuals Visuals;
        public BoardView View;
        public FirstPersonRig Rig;
        public SfxSynth Sfx;

        /// <summary>side, slot, item: raised when an item lands in a slot.</summary>
        public event Action<PieceColor, int, ItemDefinition> ItemGained;
        /// <summary>side, slot, item: raised when an item is used.</summary>
        public event Action<PieceColor, int, ItemDefinition> ItemUsed;

        private readonly ItemDefinition[][] inventory = { new ItemDefinition[3], new ItemDefinition[3] };
        private readonly int[] pending = new int[2];
        private readonly List<GameObject> wisps = new List<GameObject>();
        private System.Random rng = new System.Random();
        private bool initialized;

        /// <summary>True when items are part of this match (madness on, at least one human player).</summary>
        public bool Active
        {
            get
            {
                return ItemsEnabled && Controller != null && Controller.Mode != MatchMode.AIVsAI
                       && (Director == null || Director.MadnessEnabled);
            }
        }

        public int SlotCount { get { return Mathf.Clamp(Slots, 1, 3); } }

        /// <summary>Whether this side picks up items (humans only).</summary>
        public bool Collects(PieceColor side)
        {
            if (!Active) return false;
            return Controller.Mode == MatchMode.HumanVsHuman || side == Controller.HumanColor;
        }

        public ItemDefinition Get(PieceColor side, int slot)
        {
            if (slot < 0 || slot >= SlotCount) return null;
            return inventory[(int)side][slot];
        }

        private void Reset() { SyncItems(); }
        private void OnValidate() { SyncItems(); }

        /// <summary>Makes sure every item kind appears in the Inspector list.</summary>
        public void SyncItems()
        {
            if (Items == null) Items = new List<ItemDefinition>();
            foreach (ItemKind k in Enum.GetValues(typeof(ItemKind)))
            {
                bool found = false;
                foreach (var d in Items) if (d != null && d.Kind == k) { found = true; break; }
                if (!found) Items.Add(Default(k));
            }
        }

        public ItemDefinition Definition(ItemKind kind)
        {
            foreach (var d in Items) if (d != null && d.Kind == kind) return d;
            return null;
        }

        public static ItemDefinition Default(ItemKind k)
        {
            switch (k)
            {
                case ItemKind.SmellingSalts:
                    return new ItemDefinition { Kind = k, Name = "Smelling Salts", Description = "Your head clears. The madness meter drops.", DropWeight = 3f, Tint = new Color(0.62f, 0.95f, 0.86f) };
                case ItemKind.HolyWater:
                    return new ItemDefinition { Kind = k, Name = "Holy Water", Description = "Lifts the curses: blackout, vertigo, false pieces, whispers, holes and your frozen pieces.", DropWeight = 2.5f, Tint = new Color(0.66f, 0.82f, 1f) };
                case ItemKind.BlackCandle:
                    return new ItemDefinition { Kind = k, Name = "Black Candle", Description = "Light it and invite the madness in. A madness event happens right now.", DropWeight = 2f, Tint = new Color(1f, 0.62f, 0.35f) };
                case ItemKind.WardCharm:
                    return new ItemDefinition { Kind = k, Name = "Ward Charm", Description = "The next madness event breaks against the ward.", DropWeight = 2f, Tint = new Color(1f, 0.85f, 0.45f) };
                default:
                    return new ItemDefinition { Kind = ItemKind.Bloodlust, Name = "Bloodlust", Description = "Move twice this turn. Giving check ends it.", DropWeight = 1.2f, Tint = new Color(1f, 0.27f, 0.32f) };
            }
        }

        public void Init()
        {
            SyncItems();
            if (initialized) return;
            initialized = true;
            if (Controller != null)
            {
                Controller.NewGameStarted += ResetItems;
                Controller.MovePlayed += OnMovePlayed;
            }
            if (Director != null) Director.WardBroken += OnWardBroken;
        }

        private void OnDestroy()
        {
            if (Controller != null)
            {
                Controller.NewGameStarted -= ResetItems;
                Controller.MovePlayed -= OnMovePlayed;
            }
            if (Director != null) Director.WardBroken -= OnWardBroken;
        }

        public void ResetItems()
        {
            StopAllCoroutines();
            foreach (var w in wisps) if (w != null) Destroy(w);
            wisps.Clear();
            for (int c = 0; c < 2; c++)
            {
                Array.Clear(inventory[c], 0, inventory[c].Length);
                pending[c] = 0;
            }
            rng = new System.Random();
        }

        private void Update()
        {
            if (Controller == null || !Controller.AcceptingInput || !Controller.IsHumanTurn) return;
            if (Controller.DebugKeys)
            {
                // I = find a random item, N = +10 madness (debug keys, see GameBootstrap > Debug Keys)
                PieceColor side = Controller.Game.SideToMove;
                if (InputBridge.Pressed(GameKey.DebugItem) && Collects(side) && FreeSlots(side) > 0)
                    Give(side, Controller.Game.Board.KingSquare(side));
                if (InputBridge.Pressed(GameKey.DebugMadnessUp) && Director != null) Director.AddMadness(10f);
            }
            if (InputBridge.Pressed(GameKey.Item1)) Controller.UseItem(0);
            else if (InputBridge.Pressed(GameKey.Item2)) Controller.UseItem(1);
            else if (InputBridge.Pressed(GameKey.Item3)) Controller.UseItem(2);
        }

        // ------------------------------------------------------------------ finding

        private int FreeSlots(PieceColor side)
        {
            int free = 0;
            for (int i = 0; i < SlotCount; i++) if (inventory[(int)side][i] == null) free++;
            return free - pending[(int)side];
        }

        private void OnMovePlayed(MoveRecord rec)
        {
            if (!Active || rec == null || rec.Captured.IsEmpty) return;
            PieceColor taker = rec.Mover;
            PieceColor loser = rec.Captured.Color;
            bool major = rec.Captured.Type != PieceType.Pawn && rec.Captured.Type != PieceType.King;
            float chance = DropChance + (major ? MajorPieceBonus : 0f);
            int square = rec.CapturedSquare >= 0 ? rec.CapturedSquare : rec.Move.To;

            if (Collects(taker) && FreeSlots(taker) > 0 && rng.NextDouble() < chance)
                Give(taker, square);
            else if (Collects(loser) && FreeSlots(loser) > 0 && rng.NextDouble() < LossDropChance)
                Give(loser, square);
        }

        private ItemDefinition Roll()
        {
            float total = 0f;
            foreach (var d in Items) if (d != null && d.Enabled) total += Mathf.Max(0f, d.DropWeight);
            if (total <= 0f) return null;
            double r = rng.NextDouble() * total;
            foreach (var d in Items)
            {
                if (d == null || !d.Enabled) continue;
                r -= Mathf.Max(0f, d.DropWeight);
                if (r <= 0) return d;
            }
            foreach (var d in Items) if (d != null && d.Enabled) return d;
            return null;
        }

        /// <summary>Gives a random item to <paramref name="side"/>, flying out of <paramref name="fromSquare"/>.</summary>
        public void Give(PieceColor side, int fromSquare)
        {
            ItemDefinition item = Roll();
            if (item == null) return;
            pending[(int)side]++;
            StartCoroutine(WispRoutine(side, item, fromSquare));
        }

        private IEnumerator WispRoutine(PieceColor side, ItemDefinition item, int square)
        {
            GameObject wisp = SpawnWisp(item.Tint, square);
            float t = 0f;
            float dur = Mathf.Max(0.2f, WispSeconds);
            Vector3 start = wisp != null ? wisp.transform.position : Vector3.zero;
            Vector3 rise = start + Vector3.up * (View != null ? View.SquareSize * 0.9f : 1.8f);
            while (t < dur && wisp != null)
            {
                t += Time.deltaTime;
                float u = Mathf.Clamp01(t / dur);
                Vector3 target = WispTarget();
                Vector3 p;
                if (u < 0.4f)
                {
                    float a = Mathf.SmoothStep(0f, 1f, u / 0.4f);
                    p = Vector3.Lerp(start, rise, a);
                }
                else
                {
                    float b = Mathf.SmoothStep(0f, 1f, (u - 0.4f) / 0.6f);
                    p = Vector3.Lerp(rise, target, b * b);
                }
                p += new Vector3(Mathf.Sin(t * 11f), Mathf.Cos(t * 9f), Mathf.Sin(t * 7f)) * 0.06f;
                wisp.transform.position = p;
                float s = (View != null ? View.Scale : 1f) * Mathf.Lerp(0.5f, 0.12f, Mathf.Clamp01((u - 0.5f) * 2f)) * (1f + 0.15f * Mathf.Sin(t * 25f));
                wisp.transform.localScale = Vector3.one * s;
                yield return null;
            }
            if (wisp != null) { wisps.Remove(wisp); Destroy(wisp); }

            pending[(int)side] = Mathf.Max(0, pending[(int)side] - 1);
            int slot = -1;
            for (int i = 0; i < SlotCount; i++) if (inventory[(int)side][i] == null) { slot = i; break; }
            if (slot < 0) yield break;
            inventory[(int)side][slot] = item;
            if (Sfx != null) Sfx.PlayItemFound();
            if (ItemGained != null) ItemGained(side, slot, item);
        }

        private Vector3 WispTarget()
        {
            Camera cam = Rig != null ? Rig.Cam : Camera.main;
            if (cam == null) return Vector3.zero;
            return cam.ViewportToWorldPoint(new Vector3(0.86f, 0.1f, 1.2f));
        }

        private GameObject SpawnWisp(Color color, int square)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Item Wisp";
            var col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            var r = go.GetComponent<Renderer>();
            r.sharedMaterial = MaterialFactory.Overlay(new Color(color.r, color.g, color.b, 0.9f), "Item Wisp");
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.range = 4f * (View != null ? View.Scale : 1f);
            light.intensity = 3f;
            go.transform.position = (View != null ? View.SquareToWorld(square) : Vector3.zero) + Vector3.up * (View != null ? View.Scale : 1f);
            wisps.Add(go);
            return go;
        }

        // ------------------------------------------------------------------ using

        /// <summary>Removes and returns the item in a slot (null if empty).</summary>
        public ItemDefinition Take(PieceColor side, int slot)
        {
            ItemDefinition item = Get(side, slot);
            if (item == null) return null;
            inventory[(int)side][slot] = null;
            if (ItemUsed != null) ItemUsed(side, slot, item);
            return item;
        }

        /// <summary>Applies an item for the side to move. Returns a madness event to play, if the item caused one.</summary>
        public MadnessOutcome Apply(ItemDefinition item)
        {
            ChessGame game = Controller != null ? Controller.Game : null;
            if (item == null || game == null) return null;
            if (Sfx != null) Sfx.PlayItemUse();
            switch (item.Kind)
            {
                case ItemKind.SmellingSalts:
                    if (Director != null) Director.AddMadness(-SaltsCalm);
                    Say(item, "Your head clears. The wound closes a little.");
                    return null;

                case ItemKind.HolyWater:
                {
                    int lifted = game.Cleanse(game.SideToMove);
                    bool visual = Visuals != null && Visuals.ClearCurses();
                    Say(item, lifted > 0 || visual ? "The curses are washed away." : "Nothing here is cursed. Yet.");
                    return null;
                }

                case ItemKind.BlackCandle:
                {
                    if (Director == null) return null;
                    Director.AddMadness(CandleMadness);
                    MadnessOutcome o = Director.TriggerRandom(game) ?? Director.TriggerRandom(game, true);
                    if (o == null) Say(item, "The flame gutters. Something is coming.");
                    return o;
                }

                case ItemKind.WardCharm:
                    if (Director != null) Director.Wards++;
                    Say(item, "The next madness will break against the ward.");
                    return null;

                case ItemKind.Bloodlust:
                    game.GrantExtraMove();
                    Say(item, "Move twice this turn. Giving check ends it.");
                    return null;
            }
            return null;
        }

        private void OnWardBroken()
        {
            ItemDefinition ward = Definition(ItemKind.WardCharm);
            if (Controller != null)
                Controller.Announce("The ward shatters", "Madness tried to break through. Not this time.", ward != null ? ward.Tint : Color.white);
        }

        private void Say(ItemDefinition item, string message)
        {
            if (Controller != null) Controller.Announce(item.Name, message, item.Tint);
        }
    }
}
