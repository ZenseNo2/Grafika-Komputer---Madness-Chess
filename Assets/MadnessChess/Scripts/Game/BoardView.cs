using System;
using System.Collections;
using System.Collections.Generic;
using MadnessChess.Core;
using TMPro;
using UnityEngine;

namespace MadnessChess
{
    /// <summary>
    /// Builds and animates the 3D board: tiles, frame, labels, piece objects and highlights.
    /// White sits on -Z, black on +Z, the board is centred on this transform.
    /// </summary>
    public class BoardView : MonoBehaviour
    {
        [Header("Layout")]
        public float SquareSize = 2f;
        public float TileThickness = 0.3f;
        public bool ShowCoordinates = true;

        [Header("Style: cursed altar (Tools > Madness Chess > Apply Gothic Board Style)")]
        [Tooltip("All the altar decoration. Off = plain board. Rebuild the board after changing the switches below.")]
        public bool Ornate = true;
        public bool Obelisks = true;
        public bool Chains = true;
        public bool Thorns = true;
        public bool Candles = true;
        [Tooltip("Ritual circles and the giant eye far below the board.")]
        public bool Abyss = true;
        [Tooltip("Embers rising from the abyss, mist pouring off the edges, blood dripping.")]
        public bool Particles = true;
        [Tooltip("Width of the glowing seams between squares, in metres at 2 m squares.")]
        public float SeamWidth = 0.07f;
        [Tooltip("Materials of the altar. Empty = generated at Play.")]
        public AltarMaterials Altar = new AltarMaterials();
        [Tooltip("TextMeshPro font for the a-h / 1-8 letters (Cinzel SDF). Empty = Unity's default font.")]
        public TMP_FontAsset CoordinateFont;
        public Color CoordinateColor = new Color(0.72f, 0.08f, 0.06f, 0.95f);
        [Tooltip("How strongly the runes and veins breathe while calm.")]
        [Range(0f, 1f)] public float GlowPulse = 0.4f;
        [Tooltip("Extra glow at full madness (multiplies the glow colour).")]
        public float MadnessGlowBoost = 2.2f;
        [Tooltip("Heartbeats per second of the glowing veins in the dark squares.")]
        public float HeartRate = 0.9f;

        [Header("Animation (more settings on the Piece Animation Settings component)")]
        [Tooltip("Seconds a normal move takes (longer moves take a bit longer).")]
        public float MoveDuration = 0.5f;
        public float MadnessAnimDuration = 1.1f;
        [Tooltip("Filled automatically with the PieceAnimationSettings on this object.")]
        public PieceAnimationSettings Anim;

        [Header("Highlight colours")]
        public Color HoverColor = new Color(1f, 1f, 1f, 0.22f);
        public Color SelectedColor = new Color(1f, 0.85f, 0.2f, 0.55f);
        public Color MoveColor = new Color(0.2f, 0.95f, 0.45f, 0.42f);
        public Color CaptureColor = new Color(1f, 0.15f, 0.15f, 0.55f);
        public Color LastMoveColor = new Color(0.3f, 0.5f, 1f, 0.3f);
        public Color CheckColor = new Color(1f, 0f, 0f, 0.65f);
        public Color EventColor = new Color(0.75f, 0.1f, 1f, 0.6f);
        public Color FrozenTint = new Color(0.55f, 0.85f, 1f, 1f);

        /// <summary>Fired when a piece object is removed (captured, vanished...).</summary>
        public event Action<PieceView> ViewRemoved;
        /// <summary>Fired the moment a capture lands (strength 0..2, used for camera shake).</summary>
        public event Action<float> CaptureImpact;

        /// <summary>Set by SelectionController: only pieces you can move lift when you look at them.</summary>
        public bool HoverLiftsPiece { get; set; }
        /// <summary>Set by MadnessVisuals (0..1): high madness makes pieces twitch.</summary>
        public float MadnessLevel { get; set; }

        public float Scale { get { return SquareSize / 2f; } }
        /// <summary>Half the board width, frame excluded.</summary>
        public float HalfExtent { get { return SquareSize * 4f; } }
        public IEnumerable<PieceView> Views { get { return views.Values; } }
        public PieceFactory Factory { get { return factory; } }

        private PieceFactory factory;
        private Transform tilesRoot, piecesRoot, markersRoot;
        private readonly GameObject[] tiles = new GameObject[64];
        private readonly float[] tileTargetY = new float[64];
        private readonly float[] tileRestY = new float[64];
        private readonly float[] topOffset = new float[64];
        private readonly Dictionary<int, GameObject> sceneTemplates = new Dictionary<int, GameObject>();
        private readonly Renderer[] markerRenderers = new Renderer[64];
        private readonly GameObject[] orbs = new GameObject[64];
        private readonly Dictionary<int, PieceView> views = new Dictionary<int, PieceView>();
        private readonly Dictionary<Color, Material> markerMats = new Dictionary<Color, Material>();
        private Material orbMoveMat, orbCaptureMat;
        private struct GlowEntry { public AltarGlow Glow; public Renderer R; public Color Base; public float Phase; }
        private readonly List<GlowEntry> glows = new List<GlowEntry>();
        private readonly Color[] tileEmission = new Color[64];
        private readonly Renderer[] tileRenderers = new Renderer[64];
        private bool anyTileEmission;
        private MadnessVisuals visuals;
        private MaterialPropertyBlock mpb;

        private int selected = -1, hover = -1, lastFrom = -1, lastTo = -1, checkSquare = -1;
        private readonly HashSet<int> moveTargets = new HashSet<int>();
        private readonly HashSet<int> captureTargets = new HashSet<int>();
        private readonly HashSet<int> eventSquares = new HashSet<int>();
        private float eventFlashUntil;
        private bool markersDirty = true;

        // ------------------------------------------------------------------ building

        /// <summary>
        /// Runtime setup. Uses the tiles and pieces already in the scene (made by Tools > Madness Chess,
        /// so you can edit them in the Hierarchy) and builds whatever is missing.
        /// </summary>
        public void Build(PieceFactory pieceFactory, Material lightSquare, Material darkSquare, Material frame)
        {
            factory = pieceFactory;
            factory.Scale = Scale;
            if (Anim == null) Anim = GetComponent<PieceAnimationSettings>();
            if (Anim == null) Anim = gameObject.AddComponent<PieceAnimationSettings>();
            EnsureRoots();
            if (!AdoptTiles())
            {
                ClearChildren(tilesRoot);
                BuildTiles(lightSquare, darkSquare, frame);
            }
            BuildMarkers();
            CollectScenePieces();
            ApplySurfaceTiling();
            CollectGlow();
        }

        /// <summary>Editor: (re)builds the tiles, frame and coordinate labels as normal scene objects.</summary>
        public void BuildTilesInEditor(Material lightSquare, Material darkSquare, Material frame)
        {
            EnsureRoots();
            ClearChildren(tilesRoot);
            BuildTiles(lightSquare, darkSquare, frame);
            ApplySurfaceTiling();
        }

        /// <summary>Parent of the piece objects (scene pieces in edit mode, live pieces in Play mode).</summary>
        public Transform PiecesRoot { get { EnsureRoots(); return piecesRoot; } }

        private void EnsureRoots()
        {
            tilesRoot = ChildRoot("Tiles");
            piecesRoot = ChildRoot("Pieces");
            markersRoot = ChildRoot("Markers");
        }

        private Transform ChildRoot(string childName)
        {
            Transform t = transform.Find(childName);
            if (t == null)
            {
                t = new GameObject(childName).transform;
                t.SetParent(transform, false);
            }
            return t;
        }

        public static void ClearChildren(Transform t)
        {
            for (int i = t.childCount - 1; i >= 0; i--) UnityUtil.SafeDestroy(t.GetChild(i).gameObject);
        }

        private bool AdoptTiles()
        {
            int found = 0;
            foreach (var tag in tilesRoot.GetComponentsInChildren<SquareTag>(true))
            {
                if (tag.Square < 0 || tag.Square > 63 || tiles[tag.Square] != null) continue;
                tiles[tag.Square] = tag.gameObject;
                found++;
            }
            if (found != 64) return false;
            for (int s = 0; s < 64; s++) RememberTile(s);
            return true;
        }

        private void RememberTile(int s)
        {
            Transform t = tiles[s].transform;
            tileRestY[s] = t.position.y;
            tileTargetY[s] = t.position.y;
            var r = tiles[s].GetComponent<Renderer>();
            float top = r != null ? r.bounds.max.y : t.position.y + TileThickness * 0.5f;
            topOffset[s] = top - t.position.y;
        }

        private void BuildTiles(Material lightSquare, Material darkSquare, Material frame)
        {
            float gap = (Ornate ? SeamWidth : 0.03f) * Scale;
            for (int s = 0; s < 64; s++)
            {
                var tile = GameObject.CreatePrimitive(PrimitiveType.Cube);
                tile.name = "Tile " + Sq.Name(s);
                tile.transform.SetParent(tilesRoot, false);
                tile.transform.localScale = new Vector3(SquareSize - gap, TileThickness, SquareSize - gap);
                tile.transform.position = SquareToWorld(s) + Vector3.down * (TileThickness * 0.5f);
                tile.GetComponent<Renderer>().sharedMaterial = Sq.IsLightSquare(s) ? lightSquare : darkSquare;
                tile.AddComponent<SquareTag>().Square = s;
                tiles[s] = tile;
                RememberTile(s);
            }
            BuildFrame(frame);
            if (Ornate) BuildOrnaments(frame, gap);
        }

        private void BuildMarkers()
        {
            ClearChildren(markersRoot);
            for (int s = 0; s < 64; s++)
            {
                float top = tileRestY[s] + topOffset[s];
                var marker = GameObject.CreatePrimitive(PrimitiveType.Cube);
                marker.name = "Marker " + Sq.Name(s);
                UnityUtil.SafeDestroy(marker.GetComponent<Collider>());
                marker.transform.SetParent(markersRoot, false);
                marker.transform.localScale = new Vector3(SquareSize * 0.92f, 0.02f, SquareSize * 0.92f);
                Vector3 mp = SquareToWorld(s);
                mp.y = top + 0.015f;
                marker.transform.position = mp;
                markerRenderers[s] = marker.GetComponent<Renderer>();
                marker.SetActive(false);

                var orb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                orb.name = "Orb " + Sq.Name(s);
                UnityUtil.SafeDestroy(orb.GetComponent<Collider>());
                orb.transform.SetParent(markersRoot, false);
                orb.transform.localScale = Vector3.one * 0.35f * Scale;
                Vector3 op = SquareToWorld(s);
                op.y = top + 0.6f * Scale;
                orb.transform.position = op;
                orbs[s] = orb;
                orb.SetActive(false);
            }
            orbMoveMat = MaterialFactory.Overlay(new Color(0.3f, 1f, 0.5f, 0.7f), "MC_OrbMove");
            orbCaptureMat = MaterialFactory.Overlay(new Color(1f, 0.25f, 0.2f, 0.8f), "MC_OrbCapture");
        }

        /// <summary>
        /// The pieces you placed or edited under Board > Pieces become the models for the pieces that
        /// start on those squares (kept hidden as templates, so a restart brings them back).
        /// </summary>
        private void CollectScenePieces()
        {
            sceneTemplates.Clear();
            var children = new List<Transform>();
            for (int i = 0; i < piecesRoot.childCount; i++) children.Add(piecesRoot.GetChild(i));
            foreach (var t in children)
            {
                if (t.GetComponent<PieceView>() != null) continue;
                var pm = t.GetComponent<PieceModel>();
                if (pm != null)
                {
                    int sq = WorldToSquare(t.position);
                    if (sq >= 0 && !sceneTemplates.ContainsKey(sq)) sceneTemplates[sq] = t.gameObject;
                }
                t.gameObject.SetActive(false);
            }
        }

        private void BuildFrame(Material frame)
        {
            float w = SquareSize; // frame is one square wide so you can walk around the board
            float len = SquareSize * 8f + 2f * w;
            float y = -TileThickness * 0.5f - 0.02f;
            float off = HalfExtent + w * 0.5f;
            CreateFrameBar(new Vector3(0, y, -off), new Vector3(len, TileThickness, w), frame);
            CreateFrameBar(new Vector3(0, y, off), new Vector3(len, TileThickness, w), frame);
            CreateFrameBar(new Vector3(-off, y, 0), new Vector3(w, TileThickness, SquareSize * 8f), frame);
            CreateFrameBar(new Vector3(off, y, 0), new Vector3(w, TileThickness, SquareSize * 8f), frame);

            if (!ShowCoordinates) return;
            Font font = null;
            if (CoordinateFont == null)
            {
                try { font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch (Exception) { font = null; }
                if (font == null) return;
            }
            for (int i = 0; i < 8; i++)
            {
                string file = ((char)('a' + i)).ToString();
                string rank = (i + 1).ToString();
                float c = (i - 3.5f) * SquareSize;
                CreateLabel(file, new Vector3(c, 0.01f, -off), 0f, font);
                CreateLabel(file, new Vector3(c, 0.01f, off), 180f, font);
                CreateLabel(rank, new Vector3(-off, 0.01f, c), 0f, font);
                CreateLabel(rank, new Vector3(off, 0.01f, c), 180f, font);
            }
        }

        private void CreateFrameBar(Vector3 localPos, Vector3 size, Material m)
        {
            var bar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            bar.name = "Frame";
            bar.transform.SetParent(tilesRoot, false);
            bar.transform.localPosition = localPos;
            bar.transform.localScale = size;
            bar.GetComponent<Renderer>().sharedMaterial = m;
            // The frame is walkable but not selectable.
            UnityUtil.SafeDestroy(bar.GetComponent<Collider>());
        }

        // ------------------------------------------------------------------ cursed altar

        /// <summary>The altar around the board (see AltarBuilder). Visual only: no colliders, no lights.</summary>
        private void BuildOrnaments(Material stone, float gap)
        {
            if (Altar == null) Altar = new AltarMaterials();
            Altar.FillMissing();
            AltarBuilder.Build(tilesRoot, new AltarBuilder.Options
            {
                SquareSize = SquareSize,
                TileThickness = TileThickness,
                Gap = gap,
                Obelisks = Obelisks,
                Chains = Chains,
                Thorns = Thorns,
                Candles = Candles,
                Abyss = Abyss,
                Particles = Particles,
                Stone = stone,
                M = Altar,
            });
        }

        /// <summary>
        /// Gives every square its own patch of the marble (no two look alike) and keeps the stone
        /// texture at one block per square on the frame and plinth, however they are stretched.
        /// Property blocks are not saved, so this runs on every build and at Play.
        /// </summary>
        private void ApplySurfaceTiling()
        {
            if (mpb == null) mpb = new MaterialPropertyBlock();
            for (int s = 0; s < 64; s++)
            {
                if (tiles[s] == null) continue;
                var r = tiles[s].GetComponent<Renderer>();
                if (r == null) continue;
                var rng = new System.Random(s * 7919 + 13);
                var st = new Vector4(0.5f, 0.5f, (float)rng.NextDouble(), (float)rng.NextDouble());
                SetTiling(r, st);
            }
            foreach (var r in tilesRoot.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name != "Frame" && r.name != "Plinth") continue;
                Vector3 sc = r.transform.localScale;
                SetTiling(r, new Vector4(sc.x / SquareSize, sc.z / SquareSize, 0f, 0f));
            }
        }

        private void SetTiling(Renderer r, Vector4 st)
        {
            r.GetPropertyBlock(mpb);
            mpb.SetVector("_BaseMap_ST", st);
            mpb.SetVector("_MainTex_ST", st);
            r.SetPropertyBlock(mpb);
        }

        /// <summary>Finds everything that glows or moves on the altar (Play mode).</summary>
        private void CollectGlow()
        {
            glows.Clear();
            int i = 0;
            foreach (var g in tilesRoot.GetComponentsInChildren<AltarGlow>(true))
            {
                foreach (var r in g.GetComponentsInChildren<Renderer>(true))
                {
                    if (r.GetComponentInParent<AltarGlow>() != g) continue;
                    Color c = g.UseTint ? g.Tint : MaterialFactory.GetColor(r.sharedMaterial);
                    glows.Add(new GlowEntry { Glow = g, R = r, Base = c, Phase = (i++) * 0.37f });
                }
            }
            foreach (var e in tilesRoot.GetComponentsInChildren<AbyssEye>(true)) e.Board = this;
            foreach (var mo in tilesRoot.GetComponentsInChildren<AltarMotion>(true)) mo.Board = this;

            anyTileEmission = false;
            for (int s = 0; s < 64; s++)
            {
                tileEmission[s] = Color.black;
                var r = tiles[s] != null ? tiles[s].GetComponent<Renderer>() : null;
                tileRenderers[s] = r;
                if (r == null || r.sharedMaterial == null) continue;
                var m = r.sharedMaterial;
                if (m.IsKeywordEnabled("_EMISSION") && m.HasProperty("_EmissionColor"))
                {
                    tileEmission[s] = m.GetColor("_EmissionColor");
                    anyTileEmission = true;
                }
            }
        }

        /// <summary>
        /// Runes breathe, flames flicker and the obsidian veins beat like a heart while calm; all of it
        /// flares as madness rises. During a madness blackout the altar goes dark too, so the
        /// blackout looks as it always did.
        /// </summary>
        private void UpdateGlow()
        {
            if (glows.Count == 0 && !anyTileEmission) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            if (visuals == null) visuals = FindAnyObjectByType<MadnessVisuals>();
            float m = Mathf.Clamp01(MadnessLevel);
            float dark = visuals != null ? Mathf.Clamp01(visuals.BlackoutAmount) : 0f;
            float t = Time.time;

            for (int i = 0; i < glows.Count; i++)
            {
                var e = glows[i];
                if (e.R == null) continue;
                var g = e.Glow;
                float breathe = 1f + GlowPulse * g.Pulse * Mathf.Sin(t * g.Speed * (1f + m * 2f) + e.Phase);
                float flick = 1f;
                if (g.Flicker > 0f) flick = 1f - g.Flicker * 0.5f * Mathf.PerlinNoise(t * 7f, e.Phase * 3f);
                if (m > 0.6f) flick *= 1f - (m - 0.6f) * 1.2f * Mathf.PerlinNoise(t * 11f, e.Phase); // madness stutter
                float k = Mathf.Max(0f, breathe * flick * (1f + m * MadnessGlowBoost * g.Madness));
                k *= Mathf.Lerp(1f, g.BlackoutKeep, dark);
                Color c = e.Base;
                Color col = new Color(c.r * k, c.g * k, c.b * k, c.a * Mathf.Lerp(1f, Mathf.Max(g.BlackoutKeep, 0.0f), dark));
                e.R.GetPropertyBlock(mpb);
                mpb.SetColor("_Color", col);
                mpb.SetColor("_BaseColor", col);
                e.R.SetPropertyBlock(mpb);
            }

            if (anyTileEmission)
            {
                // A heartbeat that ripples out from the centre of the board.
                float rate = HeartRate * (1f + m * 1.2f);
                for (int s = 0; s < 64; s++)
                {
                    if (tileEmission[s].maxColorComponent <= 0f) continue;
                    float dist = new Vector2(Sq.File(s) - 3.5f, Sq.Rank(s) - 3.5f).magnitude;
                    float ph = Mathf.Repeat(t * rate - dist * 0.12f, 1f);
                    float beat = Mathf.Exp(-ph * 18f) + 0.6f * Mathf.Exp(-Mathf.Abs(ph - 0.22f) * 22f);
                    float k = (0.45f + GlowPulse * 1.4f * beat) * (1f + m * MadnessGlowBoost * 0.6f) * (1f - dark * 0.97f);
                    var r = tileRenderers[s];
                    if (r == null) continue;
                    r.GetPropertyBlock(mpb);
                    mpb.SetColor("_EmissionColor", tileEmission[s] * k);
                    r.SetPropertyBlock(mpb);
                }
            }
        }

        private void CreateLabel(string text, Vector3 localPos, float yaw, Font font)
        {
            var go = new GameObject("Label_" + text);
            go.transform.SetParent(tilesRoot, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(90f, yaw, 0f);
            if (CoordinateFont != null)
            {
                go.transform.localPosition = localPos + Vector3.up * 0.005f;
                var tmp = go.AddComponent<TextMeshPro>();
                tmp.font = CoordinateFont;
                tmp.text = text.ToUpperInvariant();
                tmp.fontSize = 7f * Scale;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.color = CoordinateColor;
                tmp.rectTransform.sizeDelta = new Vector2(1.6f, 1.6f) * Scale;
                return;
            }
            var tm = go.AddComponent<TextMesh>();
            tm.text = text;
            tm.font = font;
            tm.fontSize = 64;
            tm.characterSize = 0.06f * Scale;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = new Color(0.85f, 0.8f, 0.7f, 0.85f);
            var r = go.GetComponent<MeshRenderer>();
            if (r != null) r.sharedMaterial = font.material;
        }

        // ------------------------------------------------------------------ coordinates

        public Vector3 SquareToWorld(int s)
        {
            return transform.position + new Vector3((Sq.File(s) - 3.5f) * SquareSize, 0f, (Sq.Rank(s) - 3.5f) * SquareSize);
        }

        public int WorldToSquare(Vector3 p)
        {
            Vector3 local = p - transform.position;
            int f = Mathf.FloorToInt(local.x / SquareSize + 4f);
            int r = Mathf.FloorToInt(local.z / SquareSize + 4f);
            return Sq.OnBoard(f, r) ? Sq.Make(f, r) : -1;
        }

        public PieceView ViewOnSquare(int s)
        {
            foreach (var v in views.Values) if (v.Square == s) return v;
            return null;
        }

        public bool TryGetView(int pieceId, out PieceView view) { return views.TryGetValue(pieceId, out view); }

        // ------------------------------------------------------------------ pieces

        private PieceView CreateView(Piece p, int square)
        {
            float h = 0f, eye = 0f;
            GameObject model = null;
            GameObject tpl;
            if (sceneTemplates.TryGetValue(square, out tpl) && tpl != null)
            {
                var pm = tpl.GetComponent<PieceModel>();
                if (pm != null && pm.Type == p.Type && pm.Side == p.Color)
                {
                    model = Instantiate(tpl);
                    model.name = tpl.name + " (model)";
                    model.transform.rotation = Quaternion.identity; // facing is handled by PieceView
                    model.SetActive(true);
                    foreach (var c in model.GetComponentsInChildren<Collider>()) UnityUtil.SafeDestroy(c);
                    PieceFactory.MeasureKitModel(model, out h, out eye);
                }
            }
            if (model == null) model = factory.BuildModel(p.Type, p.Color, out h, out eye);

            var go = new GameObject("Piece");
            go.transform.SetParent(piecesRoot, false);
            go.transform.position = SquareToWorld(square);
            var v = go.AddComponent<PieceView>();
            v.Setup(p, square, model, h, eye, 0.55f * Scale);
            v.Anim = Anim;
            v.AnimScale = Scale;
            views[p.Id] = v;
            return v;
        }

        private void RetypeView(PieceView v, PieceType type)
        {
            float h, eye;
            GameObject model = factory.BuildModel(type, v.Side, out h, out eye);
            v.ReplaceModel(model, type, h, eye);
        }

        private void RemoveView(PieceView v, bool immediate)
        {
            if (v == null) return;
            views.Remove(v.PieceId);
            v.AnimHover = v.AnimSelected = v.AnimCheck = false;
            if (ViewRemoved != null) ViewRemoved(v);
            if (immediate) Destroy(v.gameObject);
        }

        /// <summary>Makes the 3D pieces match the board instantly (no animation).</summary>
        public void SyncImmediate(Board b)
        {
            var present = new HashSet<int>();
            for (int s = 0; s < 64; s++)
            {
                Piece p = b[s];
                if (p.IsEmpty) continue;
                present.Add(p.Id);
                PieceView v;
                if (!views.TryGetValue(p.Id, out v)) { CreateView(p, s); continue; }
                if (v.Type != p.Type) RetypeView(v, p.Type);
                v.Square = s;
                v.transform.position = SquareToWorld(s);
                v.ModelRoot.localScale = Vector3.one;
                v.ModelRoot.localRotation = Quaternion.identity;
                v.ModelRoot.localPosition = Vector3.zero;
            }
            var stale = new List<PieceView>();
            foreach (var v in views.Values) if (!present.Contains(v.PieceId)) stale.Add(v);
            foreach (var v in stale) RemoveView(v, true);
            RefreshStatus(b);
        }

        public void ClearAll()
        {
            var all = new List<PieceView>(views.Values);
            foreach (var v in all) RemoveView(v, true);
            for (int s = 0; s < 64; s++) tileTargetY[s] = tileRestY[s];
            ClearSelection();
            SetLastMove(-1, -1);
            eventSquares.Clear();
        }

        /// <summary>Animates a normal chess move (crouch, hop, lean, land with a wobble; knights jump high;
        /// castling rook; captures knocked away; promotion).</summary>
        public IEnumerator AnimateMove(MoveRecord rec, Board after)
        {
            PieceView mover;
            if (!views.TryGetValue(rec.Piece.Id, out mover)) { SyncImmediate(after); yield break; }
            PieceAnimationSettings an = Anim;

            PieceView victim = null;
            if (!rec.Captured.IsEmpty) views.TryGetValue(rec.Captured.Id, out victim);
            PieceView rook = rec.RookFrom >= 0 ? ViewOnSquare(rec.RookFrom) : null;

            Vector3 a = mover.transform.position;
            Vector3 b = SquareToWorld(rec.Move.To);
            Vector3 ra = rook != null ? rook.transform.position : Vector3.zero;
            Vector3 rb = rec.RookTo >= 0 ? SquareToWorld(rec.RookTo) : Vector3.zero;
            Vector3 dir = b - a;
            dir.y = 0f;
            dir = dir.sqrMagnitude > 0.0001f ? dir.normalized : Vector3.forward;

            float distSquares = Vector3.Distance(a, b) / SquareSize;
            float duration = MoveDuration * Mathf.Clamp(0.7f + distSquares * 0.12f, 0.8f, 1.6f);
            bool knight = rec.Piece.Type == PieceType.Knight;
            float hop = (an != null ? (knight ? an.KnightHopHeight : an.HopHeight) : (knight ? 1.6f : 0.15f)) * Scale;
            // While sane, moves are clean and heavy; they get bouncier as madness rises.
            float bounce = an != null ? an.Bounce(MadnessLevel) : 1f;
            if (!knight) hop *= Mathf.Lerp(0.45f, 1f, bounce);
            float squashAmt = an != null ? an.Squash * bounce : 0f;
            float stretchAmt = an != null ? an.Stretch * bounce : 0f;
            float leanAmt = an != null ? an.LeanIntoMove * bounce : 0f;

            // 1. anticipation: crouch before take-off
            float antic = an != null ? an.AnticipationSeconds * bounce : 0f;
            if (antic < 0.03f) antic = 0f;
            if (antic > 0.001f)
            {
                for (float t = 0f; t < 1f; t += Time.deltaTime / antic)
                {
                    float e = Mathf.SmoothStep(0f, 1f, t);
                    mover.DriveSquash(-squashAmt * e);
                    mover.SetLean(-leanAmt * 0.4f * e, dir);
                    if (rook != null) rook.DriveSquash(-squashAmt * e);
                    yield return null;
                }
            }

            // 2. travel
            bool victimStarted = false;
            for (float t = 0f; t < 1f; t += Time.deltaTime / duration)
            {
                float e = an != null ? PieceAnimationSettings.Eval(an.MoveEase, t, false) : Mathf.SmoothStep(0f, 1f, t);
                float h = an != null ? PieceAnimationSettings.Eval(an.HopShape, t, true) : Mathf.Sin(t * Mathf.PI);
                float air = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI);
                mover.transform.position = Vector3.LerpUnclamped(a, b, e) + Vector3.up * h * hop;
                mover.DriveSquash(stretchAmt * air);
                mover.SetLean(leanAmt * air, dir);
                if (rook != null)
                {
                    rook.transform.position = Vector3.LerpUnclamped(ra, rb, e) + Vector3.up * h * Mathf.Max(hop, 1.2f * Scale);
                    rook.DriveSquash(stretchAmt * air);
                }
                if (victim != null && !victimStarted && t > 0.65f)
                {
                    victimStarted = true;
                    StartCoroutine(CaptureRoutine(victim, dir));
                }
                yield return null;
            }

            // 3. land with a squash that springs back
            mover.transform.position = b;
            mover.Square = rec.Move.To;
            mover.ReleaseSquash(-squashAmt * (knight ? 1.3f : 1f));
            mover.SetLean(0f, dir);
            if (rook != null)
            {
                rook.transform.position = rb;
                rook.Square = rec.RookTo;
                rook.ReleaseSquash(-squashAmt);
            }
            if (victim != null && !victimStarted) StartCoroutine(CaptureRoutine(victim, dir));

            if (rec.Move.IsPromotion)
            {
                RetypeView(mover, rec.Move.Promotion);
                mover.Flash(new Color(1f, 0.9f, 0.4f), 1f);
                mover.ReleaseSquash(0.35f * Mathf.Max(0.3f, bounce));
            }
            SyncImmediate(after);
        }

        private IEnumerator CaptureRoutine(PieceView v, Vector3 pushDir)
        {
            RemoveView(v, false);
            if (v == null) yield break;
            PieceAnimationSettings an = Anim;
            if (CaptureImpact != null) CaptureImpact(an != null ? an.CaptureShake : 0.4f);
            v.Flash(new Color(0.6f, 0f, 0f), 1f);
            if (pushDir.sqrMagnitude < 0.01f) pushDir = Vector3.forward;
            pushDir.y = 0f;
            pushDir.Normalize();

            if (an != null && an.CaptureFor(MadnessLevel) == CaptureStyle.Launch)
            {
                // Knocked into the air, spinning, then falls through the board and shrinks away.
                Vector3 side = Vector3.Cross(Vector3.up, pushDir) * UnityEngine.Random.Range(-0.35f, 0.35f);
                Vector3 vel = ((pushDir + side).normalized * an.LaunchSpeed + Vector3.up * an.LaunchUpSpeed) * Scale;
                Vector3 spinAxis = (Vector3.Cross(Vector3.up, pushDir) + UnityEngine.Random.insideUnitSphere * 0.4f).normalized;
                float gravity = 18f * Scale;
                float life = Mathf.Max(0.3f, an.LaunchSeconds);
                v.ReleaseSquash(-0.35f);
                for (float t = 0f; t < life; t += Time.deltaTime)
                {
                    if (v == null) yield break;
                    float dt = Time.deltaTime;
                    vel += Vector3.down * gravity * dt;
                    v.transform.position += vel * dt;
                    v.ModelRoot.rotation = Quaternion.AngleAxis(an.LaunchSpin * dt, spinAxis) * v.ModelRoot.rotation;
                    float fade = Mathf.InverseLerp(life * 0.6f, life, t);
                    v.ModelRoot.localScale = Vector3.one * Mathf.Lerp(1f, 0.05f, fade);
                    yield return null;
                }
            }
            else
            {
                // Topple over, then sink.
                Vector3 axis = Vector3.Cross(Vector3.up, pushDir);
                Quaternion start = v.ModelRoot.rotation;
                Vector3 startPos = v.transform.position;
                for (float t = 0f; t < 1f; t += Time.deltaTime / 0.35f)
                {
                    if (v == null) yield break;
                    v.ModelRoot.rotation = Quaternion.AngleAxis(90f * Mathf.SmoothStep(0f, 1f, t), axis) * start;
                    yield return null;
                }
                for (float t = 0f; t < 1f; t += Time.deltaTime / 0.8f)
                {
                    if (v == null) yield break;
                    v.transform.position = startPos + Vector3.down * (t * t * 4f * Scale);
                    v.ModelRoot.localScale = Vector3.one * (1f - t * 0.6f);
                    yield return null;
                }
            }
            if (v != null) Destroy(v.gameObject);
        }

        private class Motion
        {
            public PieceView View;
            public Vector3 From, To;
            public int ToSquare;
            public PieceType NewType;
            public bool Retype, Retyped;
        }

        /// <summary>Animates whatever a madness event changed by diffing the 3D pieces against the board.</summary>
        public IEnumerator AnimateMadness(Board b, MadnessOutcome outcome)
        {
            var present = new HashSet<int>();
            var moving = new List<Motion>();
            var retyping = new List<Motion>();
            var spawning = new List<PieceView>();
            var removing = new List<PieceView>();

            for (int s = 0; s < 64; s++)
            {
                Piece p = b[s];
                if (p.IsEmpty) continue;
                present.Add(p.Id);
                PieceView v;
                if (views.TryGetValue(p.Id, out v))
                {
                    if (v.Square != s) moving.Add(new Motion { View = v, From = v.transform.position, To = SquareToWorld(s), ToSquare = s });
                    if (v.Type != p.Type) retyping.Add(new Motion { View = v, NewType = p.Type, Retype = true });
                }
                else
                {
                    v = CreateView(p, s);
                    v.ModelRoot.localScale = Vector3.one * 0.01f;
                    v.Flash(new Color(0.3f, 1f, 0.6f), 1f);
                    spawning.Add(v);
                }
            }
            foreach (var v in views.Values) if (!present.Contains(v.PieceId)) removing.Add(v);
            foreach (var v in removing) RemoveView(v, false);

            if (outcome != null) FlashSquares(outcome.Squares, 2.5f);
            bool blink = outcome != null && outcome.Cue == MadnessCue.Teleport;
            float arc = outcome != null && outcome.Cue == MadnessCue.Surge ? 0.4f * Scale : 2.5f * Scale;
            foreach (var m in moving) m.View.Flash(EventColor, 1f);
            foreach (var m in retyping) m.View.Flash(EventColor, 1f);

            float dur = Mathf.Max(0.2f, MadnessAnimDuration);
            for (float t = 0f; t < 1f; t += Time.deltaTime / dur)
            {
                float e = Mathf.SmoothStep(0f, 1f, t);
                foreach (var m in moving)
                {
                    if (m.View == null) continue;
                    if (blink)
                    {
                        float s = t < 0.5f ? Mathf.Lerp(1f, 0.02f, t * 2f) : Mathf.Lerp(0.02f, 1f, (t - 0.5f) * 2f);
                        m.View.ModelRoot.localScale = Vector3.one * s;
                        m.View.transform.position = t < 0.5f ? m.From : m.To;
                    }
                    else
                    {
                        m.View.transform.position = Vector3.Lerp(m.From, m.To, e) + Vector3.up * Mathf.Sin(t * Mathf.PI) * arc;
                        if (Anim != null) m.View.DriveSquash(Anim.Stretch * 1.5f * Mathf.Sin(t * Mathf.PI));
                    }
                }
                foreach (var m in retyping)
                {
                    if (m.View == null) continue;
                    if (t >= 0.5f && !m.Retyped) { RetypeView(m.View, m.NewType); m.Retyped = true; m.View.Flash(EventColor, 1f); }
                    float s = t < 0.5f ? Mathf.Lerp(1f, 0.05f, t * 2f) : Mathf.Lerp(0.05f, 1f, (t - 0.5f) * 2f);
                    m.View.ModelRoot.localScale = Vector3.one * s;
                }
                foreach (var v in spawning)
                {
                    if (v == null) continue;
                    v.ModelRoot.localScale = Vector3.one * Mathf.Max(0.01f, e);
                    v.ModelRoot.localPosition = Vector3.down * (1f - e) * 2.5f * Scale;
                }
                foreach (var v in removing)
                {
                    if (v == null) continue;
                    v.ModelRoot.localPosition = Vector3.down * e * 3f * Scale;
                    v.ModelRoot.localScale = Vector3.one * (1f - e * 0.9f);
                }
                yield return null;
            }

            foreach (var m in moving)
            {
                if (m.View == null) continue;
                m.View.Square = m.ToSquare;
                m.View.ReleaseSquash(Anim != null ? -Anim.Squash * 1.4f : 0f);
            }
            foreach (var v in removing) if (v != null) Destroy(v.gameObject);
            SyncImmediate(b);
        }

        // ------------------------------------------------------------------ status & madness visuals

        /// <summary>Updates holes, frozen tints and the check marker.</summary>
        public void RefreshStatus(Board b)
        {
            for (int s = 0; s < 64; s++) tileTargetY[s] = b.IsHole(s) ? tileRestY[s] - 6f * Scale : tileRestY[s];
            for (int s = 0; s < 64; s++)
            {
                Piece p = b[s];
                PieceView v;
                if (p.IsEmpty || !views.TryGetValue(p.Id, out v)) continue;
                v.SetTint(FrozenTint, b.IsFrozen(p) ? 0.6f : 0f);
            }
            checkSquare = Rules.IsInCheck(b, b.SideToMove) ? b.KingSquare(b.SideToMove) : -1;
            markersDirty = true;
        }

        /// <summary>Hallucination: some pieces of <paramref name="victims"/> look like other pieces.</summary>
        public void StartHallucination(PieceColor victims, int count, System.Random rng)
        {
            var candidates = new List<PieceView>();
            foreach (var v in views.Values) if (v.Side == victims && v.Type != PieceType.King) candidates.Add(v);
            for (int i = 0; i < count && candidates.Count > 0; i++)
            {
                int idx = rng.Next(candidates.Count);
                PieceView v = candidates[idx];
                candidates.RemoveAt(idx);
                PieceType fake;
                do { fake = (PieceType)rng.Next(1, 6); } while (fake == v.Type);
                float h, eye;
                v.ShowDisguise(factory.BuildModel(fake, v.Side, out h, out eye));
            }
        }

        public void ClearHallucination()
        {
            foreach (var v in views.Values) if (v.Disguised) v.ClearDisguise();
        }

        public void SetStare(Vector3 target, float weight)
        {
            foreach (var v in views.Values)
            {
                v.StareTarget = target;
                v.StareWeight = weight;
            }
        }

        // ------------------------------------------------------------------ highlights

        public void SetSelection(int square, IEnumerable<Move> moves)
        {
            selected = square;
            moveTargets.Clear();
            captureTargets.Clear();
            if (moves != null)
                foreach (var m in moves)
                    if (m.IsCapture) captureTargets.Add(m.To); else moveTargets.Add(m.To);
            markersDirty = true;
        }

        public void ClearSelection() { SetSelection(-1, null); }

        public void SetHover(int square)
        {
            if (square == hover) return;
            hover = square;
            markersDirty = true;
        }

        public void SetLastMove(int from, int to)
        {
            lastFrom = from;
            lastTo = to;
            markersDirty = true;
        }

        public void FlashSquares(IEnumerable<int> squares, float seconds)
        {
            eventSquares.Clear();
            if (squares != null) foreach (int s in squares) eventSquares.Add(s);
            eventFlashUntil = Time.time + seconds;
            markersDirty = true;
        }

        private Material MarkerMaterial(Color c)
        {
            Material m;
            if (!markerMats.TryGetValue(c, out m))
            {
                m = MaterialFactory.Overlay(c, "MC_Marker");
                markerMats[c] = m;
            }
            return m;
        }

        private void RefreshMarkers()
        {
            float pulse = 0.65f + 0.35f * Mathf.Sin(Time.time * 6f);
            bool eventsOn = Time.time < eventFlashUntil;
            for (int s = 0; s < 64; s++)
            {
                Color? c = null;
                if (s == hover) c = HoverColor;
                else if (s == selected) c = SelectedColor;
                else if (captureTargets.Contains(s)) c = CaptureColor;
                else if (moveTargets.Contains(s)) c = MoveColor;
                else if (eventsOn && eventSquares.Contains(s)) c = EventColor;
                else if (s == checkSquare) c = CheckColor;
                else if (s == lastFrom || s == lastTo) c = LastMoveColor;

                if (s == hover && (captureTargets.Contains(s) || moveTargets.Contains(s))) c = Color.Lerp(HoverColor, captureTargets.Contains(s) ? CaptureColor : MoveColor, 0.6f) + new Color(0, 0, 0, 0.2f);

                var r = markerRenderers[s];
                if (c.HasValue)
                {
                    Color col = c.Value;
                    if ((eventsOn && eventSquares.Contains(s)) || s == checkSquare) col.a *= pulse;
                    r.sharedMaterial = MarkerMaterial(Quantize(col));
                    r.gameObject.SetActive(true);
                }
                else r.gameObject.SetActive(false);

                bool orb = moveTargets.Contains(s) || captureTargets.Contains(s);
                orbs[s].SetActive(orb);
                if (orb) orbs[s].GetComponent<Renderer>().sharedMaterial = captureTargets.Contains(s) ? orbCaptureMat : orbMoveMat;
            }
        }

        // Pulsing colours are rounded so we do not create a new material every frame.
        private static Color Quantize(Color c)
        {
            return new Color(Mathf.Round(c.r * 20f) / 20f, Mathf.Round(c.g * 20f) / 20f, Mathf.Round(c.b * 20f) / 20f, Mathf.Round(c.a * 20f) / 20f);
        }

        private void Update()
        {
            UpdateGlow();
            foreach (var v in views.Values)
            {
                v.Anim = Anim;
                v.AnimScale = Scale;
                v.AnimHover = HoverLiftsPiece && hover >= 0 && v.Square == hover;
                v.AnimSelected = selected >= 0 && v.Square == selected;
                v.AnimCheck = checkSquare >= 0 && v.Square == checkSquare;
                v.MadnessLevel = MadnessLevel;
            }
            if (tiles[0] == null) return;
            float k = 1f - Mathf.Exp(-4f * Time.deltaTime);
            for (int s = 0; s < 64; s++)
            {
                Transform t = tiles[s].transform;
                Vector3 p = t.position;
                if (Mathf.Abs(p.y - tileTargetY[s]) > 0.001f)
                {
                    p.y = Mathf.Lerp(p.y, tileTargetY[s], k);
                    t.position = p;
                    Vector3 mp = markerRenderers[s].transform.position;
                    mp.y = p.y + topOffset[s] + 0.015f;
                    markerRenderers[s].transform.position = mp;
                }
            }

            float bob = Mathf.Sin(Time.time * 3f) * 0.12f * Scale;
            for (int s = 0; s < 64; s++)
            {
                if (!orbs[s].activeSelf) continue;
                Vector3 op = SquareToWorld(s);
                op.y = tiles[s].transform.position.y + topOffset[s] + 0.6f * Scale + bob;
                orbs[s].transform.position = op;
            }

            bool animated = checkSquare >= 0 || Time.time < eventFlashUntil + 0.2f;
            if (markersDirty || animated)
            {
                RefreshMarkers();
                markersDirty = false;
            }
        }

        private void OnDestroy()
        {
            foreach (var m in markerMats.Values) if (m != null) Destroy(m);
        }
    }
}
