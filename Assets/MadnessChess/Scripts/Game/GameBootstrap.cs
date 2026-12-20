using System.Collections.Generic;
using MadnessChess.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace MadnessChess
{
    /// <summary>
    /// Put this on one empty GameObject in an empty scene and press Play.
    /// It creates (or finds) everything else: board, pieces, lights, first-person camera,
    /// madness systems, sound and HUD. Match and look settings live here; each system's
    /// fine-tuning (camera speed, madness gains, visuals) lives on its own component.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public class GameBootstrap : MonoBehaviour
    {
        [Header("Match")]
        public MatchMode Mode = MatchMode.HumanVsAI;
        public PieceColor HumanColor = PieceColor.White;
        [Range(1, 5)] public int AIDepth = 3;
        public int AIThinkTimeMs = 1500;
        [Range(0f, 1f)] public float AIBlunderChance = 0.05f;
        [Tooltip("Optional FEN start position, e.g. to test promotion or endgames.")]
        public string StartFen = "";

        [Header("Board")]
        public float SquareSize = 2f;

        [Header("Materials (Tools > Madness Chess makes editable ones; empty = built-in colours)")]
        public Material LightSquareMaterial;
        public Material DarkSquareMaterial;
        public Material FrameMaterial;
        public Material WhitePieceMaterial;
        public Material BlackPieceMaterial;
        public Material AccentMaterial;

        [Header("Piece prefabs (Tools > Madness Chess makes editable ones; empty = primitive shapes)")]
        public GameObject WhitePawn;
        public GameObject WhiteKnight;
        public GameObject WhiteBishop;
        public GameObject WhiteRook;
        public GameObject WhiteQueen;
        public GameObject WhiteKing;
        [Tooltip("Leave a black slot empty to reuse the white model in the Black Piece Material.")]
        public GameObject BlackPawn;
        public GameObject BlackKnight;
        public GameObject BlackBishop;
        public GameObject BlackRook;
        public GameObject BlackQueen;
        public GameObject BlackKing;

        [Header("Models without a PieceModel component (e.g. straight from the Asset Store)")]
        [Tooltip("Paint them with the White/Black Piece Material.")]
        public bool TintPrefabs = true;
        [Tooltip("Auto-scale them to the standard piece heights.")]
        public bool NormalizePrefabHeight = true;
        public float PrefabScale = 1f;

        [Header("Madness")]
        public bool MadnessEnabled = true;
        [Tooltip("0 = random every game.")]
        public int MadnessSeed = 0;

        [Header("Debug")]
        public bool DebugKeys = true;

        public SceneRefs Refs { get; private set; }

        private void Awake()
        {
            // A main menu can choose the match before loading this scene (see MatchSettings).
            if (MatchSettings.UseOverride)
            {
                Mode = MatchSettings.Mode;
                HumanColor = MatchSettings.HumanColor;
                AIDepth = MatchSettings.AIDepth;
                MadnessEnabled = MatchSettings.MadnessEnabled;
            }

            Refs = SceneAssembler.EnsureAll(this);
            var r = Refs;
            SceneAssembler.DisableOtherCameras(r.Camera);

            // Look
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Flat;
            // Empty slots get the cursed-altar textures, generated now (the Tools menu saves them as assets).
            Material light = LightSquareMaterial != null ? LightSquareMaterial : BoardStyle.BoneMarble(256);
            Material dark = DarkSquareMaterial != null ? DarkSquareMaterial : BoardStyle.BloodObsidian(256);
            Material frame = FrameMaterial != null ? FrameMaterial : BoardStyle.CarvedBasalt(256);

            var factory = CreateFactory();
            if (factory.WhiteMaterial == null) factory.WhiteMaterial = KitDefaults.WhitePiece();
            if (factory.BlackMaterial == null) factory.BlackMaterial = KitDefaults.BlackPiece();
            if (factory.AccentMaterial == null) factory.AccentMaterial = KitDefaults.Accent();

            r.Board.SquareSize = SquareSize;
            r.Board.Build(factory, light, dark, frame);
            SceneAssembler.PlaceCandles(r, SquareSize, frame, factory.AccentMaterial);

            // Camera rig
            r.Rig.Pivot = r.Pivot;
            r.Rig.Cam = r.Camera;
            r.Rig.Init(r.Board, Mode == MatchMode.HumanVsAI ? HumanColor : PieceColor.White);

            // Madness
            r.Director.MadnessEnabled = MadnessEnabled;
            r.Director.Seed = MadnessSeed;
            r.Visuals.Director = r.Director;
            r.Visuals.Rig = r.Rig;
            r.Visuals.View = r.Board;
            r.Visuals.Controller = r.Controller;
            r.Visuals.Moon = r.Moon;
            r.Visuals.Lantern = r.Lantern;
            r.Visuals.Candles = r.Candles;
            r.Visuals.CameraDirector = r.CameraDirector;
            r.Visuals.Init();
            r.CameraDirector.Rig = r.Rig;
            r.CameraDirector.View = r.Board;

            // Audio
            r.Sfx.Director = r.Director;
            r.Sfx.Init();

            // Items
            r.Items.Controller = r.Controller;
            r.Items.Director = r.Director;
            r.Items.Visuals = r.Visuals;
            r.Items.View = r.Board;
            r.Items.Rig = r.Rig;
            r.Items.Sfx = r.Sfx;
            r.Items.Init();

            // Input + HUD
            r.Selection.Controller = r.Controller;
            r.Selection.Rig = r.Rig;
            r.Selection.View = r.Board;
            // The Canvas UI (Tools > Madness Chess > Build UI) replaces the simple built-in HUD.
            r.UI = Object.FindAnyObjectByType<MadnessUI>();
            if (r.UI != null)
            {
                r.Hud.enabled = false;
                r.UI.Items = r.Items;
                r.UI.Init(r.Controller, r.Director, r.Selection, r.Rig, r.Visuals);
            }
            else
            {
                r.Hud.Controller = r.Controller;
                r.Hud.Director = r.Director;
                r.Hud.Selection = r.Selection;
                r.Hud.Rig = r.Rig;
                r.Hud.Init();
            }

            // Game
            var gc = r.Controller;
            gc.Mode = Mode;
            gc.HumanColor = HumanColor;
            gc.AIDepth = AIDepth;
            gc.AIThinkTimeMs = AIThinkTimeMs;
            gc.AIBlunderChance = AIBlunderChance;
            gc.StartFen = StartFen;
            gc.DebugKeys = DebugKeys;
            gc.View = r.Board;
            gc.Madness = r.Director;
            gc.Visuals = r.Visuals;
            gc.Sfx = r.Sfx;
            gc.Rig = r.Rig;
            gc.Selection = r.Selection;
            gc.CameraDirector = r.CameraDirector;
            gc.Items = r.Items;
        }

        private void Start()
        {
            Refs.Controller.NewGame();
        }

        /// <summary>A PieceFactory set up from this component's prefab and material slots.</summary>
        public PieceFactory CreateFactory()
        {
            var f = new PieceFactory
            {
                WhiteMaterial = WhitePieceMaterial,
                BlackMaterial = BlackPieceMaterial,
                AccentMaterial = AccentMaterial,
                TintPrefabs = TintPrefabs,
                NormalizePrefabHeight = NormalizePrefabHeight,
                PrefabScale = PrefabScale,
                Scale = SquareSize / 2f
            };
            f.WhitePrefabs[(int)PieceType.Pawn] = WhitePawn;
            f.WhitePrefabs[(int)PieceType.Knight] = WhiteKnight;
            f.WhitePrefabs[(int)PieceType.Bishop] = WhiteBishop;
            f.WhitePrefabs[(int)PieceType.Rook] = WhiteRook;
            f.WhitePrefabs[(int)PieceType.Queen] = WhiteQueen;
            f.WhitePrefabs[(int)PieceType.King] = WhiteKing;
            f.BlackPrefabs[(int)PieceType.Pawn] = BlackPawn;
            f.BlackPrefabs[(int)PieceType.Knight] = BlackKnight;
            f.BlackPrefabs[(int)PieceType.Bishop] = BlackBishop;
            f.BlackPrefabs[(int)PieceType.Rook] = BlackRook;
            f.BlackPrefabs[(int)PieceType.Queen] = BlackQueen;
            f.BlackPrefabs[(int)PieceType.King] = BlackKing;
            return f;
        }
    }

    /// <summary>The kit's default look (used when a material slot is empty, and by the editor tools).</summary>
    public static class KitDefaults
    {
        public static Material LightSquare() { return MaterialFactory.Lit(new Color(0.74f, 0.70f, 0.62f), 0.35f, 0f, "Light Square"); }
        public static Material DarkSquare() { return MaterialFactory.Lit(new Color(0.17f, 0.08f, 0.09f), 0.45f, 0f, "Dark Square"); }
        public static Material Frame() { return MaterialFactory.Lit(new Color(0.07f, 0.05f, 0.045f), 0.3f, 0f, "Frame"); }
        public static Material WhitePiece() { return MaterialFactory.Lit(new Color(0.9f, 0.87f, 0.8f), 0.7f, 0f, "White Piece"); }
        public static Material BlackPiece() { return MaterialFactory.Lit(new Color(0.07f, 0.07f, 0.09f), 0.85f, 0.2f, "Black Piece"); }
        public static Material Accent() { return MaterialFactory.Overlay(new Color(1f, 0.12f, 0.18f, 1f), "Accent Glow"); }
    }

    /// <summary>
    /// Set from a main menu before loading the game scene, e.g.
    /// MatchSettings.Set(MatchMode.HumanVsAI, PieceColor.White, 3, true); SceneManager.LoadScene("MadnessChess");
    /// GameBootstrap then uses these instead of its Inspector values.
    /// </summary>
    public static class MatchSettings
    {
        public static bool UseOverride;
        public static MatchMode Mode = MatchMode.HumanVsAI;
        public static PieceColor HumanColor = PieceColor.White;
        public static int AIDepth = 3;
        public static bool MadnessEnabled = true;

        public static void Set(MatchMode mode, PieceColor humanColor, int aiDepth, bool madnessEnabled)
        {
            UseOverride = true;
            Mode = mode;
            HumanColor = humanColor;
            AIDepth = aiDepth;
            MadnessEnabled = madnessEnabled;
        }
    }

    /// <summary>All the objects the game is made of.</summary>
    public class SceneRefs
    {
        public GameController Controller;
        public MadnessDirector Director;
        public MadnessVisuals Visuals;
        public ChessHUD Hud;
        public MadnessUI UI;
        public MadnessCameraDirector CameraDirector;
        public ItemDirector Items;
        public SelectionController Selection;
        public SfxSynth Sfx;
        public BoardView Board;
        public FirstPersonRig Rig;
        public Transform Pivot;
        public Camera Camera;
        public Light Moon;
        public Light Lantern;
        public List<Light> Candles = new List<Light>();
        public Transform LightingRoot;
    }

    /// <summary>
    /// Creates the scene hierarchy. Used at runtime by GameBootstrap and in the editor by
    /// Tools > Madness Chess > Create Game Scene (so you can see and tweak everything in the Hierarchy).
    /// Existing objects are reused, matched by name.
    /// </summary>
    public static class SceneAssembler
    {
        public static SceneRefs EnsureAll(GameBootstrap boot)
        {
            var r = new SceneRefs();
            GameObject root = boot.gameObject;
            r.Controller = Ensure<GameController>(root);
            r.Director = Ensure<MadnessDirector>(root);
            r.Visuals = Ensure<MadnessVisuals>(root);
            r.Hud = Ensure<ChessHUD>(root);
            r.Selection = Ensure<SelectionController>(root);
            r.Sfx = Ensure<SfxSynth>(root);
            r.CameraDirector = Ensure<MadnessCameraDirector>(root);
            r.Items = Ensure<ItemDirector>(root);
            r.Director.SyncEventList();
            r.Items.SyncItems();

            Transform boardT = Child(root.transform, "Board");
            r.Board = Ensure<BoardView>(boardT.gameObject);
            r.Board.Anim = Ensure<PieceAnimationSettings>(boardT.gameObject);
            if (r.CameraDirector.ShotsRoot == null)
            {
                Transform shots = root.transform.Find("Madness Camera Shots");
                if (shots != null) r.CameraDirector.ShotsRoot = shots;
            }

            r.LightingRoot = Child(root.transform, "Lighting");
            Transform moonT = Child(r.LightingRoot, "Moon");
            r.Moon = moonT.GetComponent<Light>();
            if (r.Moon == null)
            {
                r.Moon = moonT.gameObject.AddComponent<Light>();
                r.Moon.type = LightType.Directional;
                r.Moon.intensity = 0.55f;
                r.Moon.color = new Color(0.62f, 0.68f, 0.9f);
                r.Moon.shadows = LightShadows.Soft;
                moonT.rotation = Quaternion.Euler(52f, -35f, 0f);
            }
            for (int i = 0; i < 4; i++)
            {
                Transform ct = Child(r.LightingRoot, "Candle " + i);
                Light l = ct.GetComponent<Light>();
                if (l == null)
                {
                    l = ct.gameObject.AddComponent<Light>();
                    l.type = LightType.Point;
                    l.range = 12f;
                    l.intensity = 2.2f;
                    l.color = new Color(1f, 0.62f, 0.32f);
                    l.shadows = LightShadows.None;
                }
                r.Candles.Add(l);
            }

            Transform rigT = Child(root.transform, "Player Rig");
            r.Rig = Ensure<FirstPersonRig>(rigT.gameObject);
            r.Pivot = Child(rigT, "Pivot");
            Transform camT = Child(r.Pivot, "Camera");
            r.Camera = camT.GetComponent<Camera>();
            if (r.Camera == null)
            {
                r.Camera = camT.gameObject.AddComponent<Camera>();
                r.Camera.nearClipPlane = 0.05f;
                r.Camera.farClipPlane = 250f;
                r.Camera.fieldOfView = 70f;
                r.Camera.clearFlags = CameraClearFlags.SolidColor;
                r.Camera.backgroundColor = new Color(0.05f, 0.05f, 0.08f);
            }
            camT.gameObject.tag = "MainCamera";
            if (camT.GetComponent<AudioListener>() == null) camT.gameObject.AddComponent<AudioListener>();

            Transform lanternT = Child(camT, "Lantern");
            r.Lantern = lanternT.GetComponent<Light>();
            if (r.Lantern == null)
            {
                r.Lantern = lanternT.gameObject.AddComponent<Light>();
                r.Lantern.type = LightType.Spot;
                r.Lantern.range = 22f;
                r.Lantern.spotAngle = 55f;
                r.Lantern.intensity = 0f;
                r.Lantern.color = new Color(1f, 0.8f, 0.55f);
                r.Lantern.shadows = LightShadows.None;
                r.Lantern.enabled = false;
            }
            return r;
        }

        /// <summary>Puts the candle lights (and little candle meshes) on the frame corners.</summary>
        public static void PlaceCandles(SceneRefs r, float squareSize, Material standMat, Material flameMat)
        {
            float k = squareSize / 2f;
            float c = squareSize * 4.5f;
            Vector3[] corners = { new Vector3(-c, 0, -c), new Vector3(c, 0, -c), new Vector3(-c, 0, c), new Vector3(c, 0, c) };
            Vector3 origin = r.Board.transform.position;
            for (int i = 0; i < r.Candles.Count && i < corners.Length; i++)
            {
                Light l = r.Candles[i];
                l.transform.position = origin + corners[i] + Vector3.up * 2.4f * k;
                l.range = 12f * k;
                if (l.transform.Find("Stand") != null) continue;
                var stand = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                stand.name = "Stand";
                UnityUtil.SafeDestroy(stand.GetComponent<Collider>());
                stand.transform.SetParent(l.transform, false);
                stand.transform.localPosition = new Vector3(0, -1.3f * k, 0);
                stand.transform.localScale = new Vector3(0.35f * k, 1.1f * k, 0.35f * k);
                stand.GetComponent<Renderer>().sharedMaterial = standMat;
                var flame = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                flame.name = "Flame";
                UnityUtil.SafeDestroy(flame.GetComponent<Collider>());
                flame.transform.SetParent(l.transform, false);
                flame.transform.localPosition = new Vector3(0, -0.05f * k, 0);
                flame.transform.localScale = new Vector3(0.18f, 0.3f, 0.18f) * k;
                flame.GetComponent<Renderer>().sharedMaterial = flameMat;
                flame.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            }
        }

        /// <summary>Turns off any other camera (e.g. the default Main Camera) so there is only one view and one listener.</summary>
        public static void DisableOtherCameras(Camera keep)
        {
            foreach (var cam in Camera.allCameras)
            {
                if (cam == keep) continue;
                if (cam.targetTexture != null) continue;
                cam.gameObject.SetActive(false);
                Debug.Log("[Madness Chess] Disabled extra camera '" + cam.name + "'. The game uses its own first-person camera.");
            }
        }

        private static T Ensure<T>(GameObject go) where T : Component
        {
            T c = go.GetComponent<T>();
            if (c == null) c = go.AddComponent<T>();
            return c;
        }

        private static Transform Child(Transform parent, string name)
        {
            Transform t = parent.Find(name);
            if (t == null)
            {
                t = new GameObject(name).transform;
                t.SetParent(parent, false);
            }
            return t;
        }
    }
}
