using System;
using System.Collections.Generic;
using System.IO;
using MadnessChess.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace MadnessChess.EditorTools
{
    /// <summary>
    /// Menu: Tools > Madness Chess.
    /// Builds the game as normal, editable objects: piece prefabs (white + black variants),
    /// material assets, and a scene with the board, 32 pieces, lights and camera in the Hierarchy.
    /// </summary>
    public static class MadnessChessMenu
    {
        private const string Root = "Assets/MadnessChess";
        private const string ScenePath = Root + "/Scenes/MadnessChess.unity";
        private const string MaterialDir = Root + "/Materials";
        private const string PieceDir = Root + "/Prefabs/Pieces";

        private static readonly PieceType[] Types =
        {
            PieceType.Pawn, PieceType.Knight, PieceType.Bishop, PieceType.Rook, PieceType.Queen, PieceType.King
        };

        // ------------------------------------------------------------------ menu items

        [MenuItem("Tools/Madness Chess/Create Game Scene", priority = 0)]
        public static void CreateGameScene()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (File.Exists(ScenePath) &&
                !EditorUtility.DisplayDialog("Madness Chess", ScenePath + " already exists. Replace it?", "Replace", "Cancel"))
                return;

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var go = new GameObject("Madness Chess");
            var boot = go.AddComponent<GameBootstrap>();
            BuildEditable(boot, false);

            EnsureFolder(Path.GetDirectoryName(ScenePath).Replace('\\', '/'));
            EditorSceneManager.SaveScene(scene, ScenePath);
            AddToBuildSettings(ScenePath);
            MadnessUIBuilder.BuildCameraShots(boot);
            EditorSceneManager.SaveScene(scene, ScenePath);
            Selection.activeGameObject = go;
            Debug.Log("[Madness Chess] Scene created at " + ScenePath + ". Board, pieces, lights and camera are in the Hierarchy. Press Play!");
            MadnessUIBuilder.EnsureTextMeshProThen(() => MadnessUIBuilder.BuildUI(false));
        }

        [MenuItem("Tools/Madness Chess/Build Editable Board (current scene)", priority = 1)]
        public static void BuildInCurrentScene()
        {
            var boot = Object.FindAnyObjectByType<GameBootstrap>();
            if (boot == null)
            {
                var go = new GameObject("Madness Chess");
                Undo.RegisterCreatedObjectUndo(go, "Add Madness Chess");
                boot = go.AddComponent<GameBootstrap>();
            }
            if (!BuildEditable(boot, true)) return;
            SaveIfPossible(boot.gameObject.scene);
            Debug.Log("[Madness Chess] Board, pieces, lights and camera are now in the Hierarchy.");
        }

        /// <summary>Rebuilds the board and the 32 scene pieces from the current prefabs, then saves the scene.</summary>
        public static void RebuildBoard(GameBootstrap boot)
        {
            if (BuildEditable(boot, false)) SaveIfPossible(boot.gameObject.scene);
        }

        [MenuItem("Tools/Madness Chess/Recreate Piece Prefabs", priority = 20)]
        public static void RecreatePiecePrefabs()
        {
            if (!EditorUtility.DisplayDialog("Madness Chess",
                    "Replace the 12 piece prefabs in " + PieceDir + " with fresh primitive ones? Your changes to them will be lost.",
                    "Replace", "Cancel"))
                return;
            var boot = Object.FindAnyObjectByType<GameBootstrap>();
            if (boot == null) { Debug.LogWarning("[Madness Chess] Open the game scene first."); return; }
            EnsureMaterials(boot);
            EnsurePrefabs(boot, true);
            EditorUtility.SetDirty(boot);
            Debug.Log("[Madness Chess] Piece prefabs recreated. Use Build Editable Board to refresh the scene pieces.");
        }

        [MenuItem("Tools/Madness Chess/Recolor Black Pieces", priority = 21)]
        public static void RecolorBlackPieces()
        {
            Material white = AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + "/White Piece.mat");
            Material black = AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + "/Black Piece.mat");
            if (white == null || black == null) { Debug.LogWarning("[Madness Chess] White/Black Piece materials not found in " + MaterialDir); return; }
            int changed = 0;
            foreach (var t in Types)
            {
                string path = PieceDir + "/Black " + t + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(path) == null) continue;
                GameObject root = PrefabUtility.LoadPrefabContents(path);
                changed += SwapMaterial(root, white, black);
                PrefabUtility.SaveAsPrefabAsset(root, path);
                PrefabUtility.UnloadPrefabContents(root);
            }
            Debug.Log("[Madness Chess] Recolored " + changed + " material slots in the black piece prefabs.");
        }

        [MenuItem("Tools/Madness Chess/Open Guide (README)", priority = 40)]
        public static void OpenReadme()
        {
            var readme = AssetDatabase.LoadAssetAtPath<TextAsset>(Root + "/README.md");
            if (readme != null) AssetDatabase.OpenAsset(readme);
            else Debug.Log("[Madness Chess] README.md not found in " + Root + ".");
        }

        // ------------------------------------------------------------------ building

        /// <summary>Creates any missing assets and (re)builds the board, pieces, lights and camera in the scene.</summary>
        private static bool BuildEditable(GameBootstrap boot, bool askBeforeReplacing)
        {
            SceneRefs r = SceneAssembler.EnsureAll(boot);
            BoardView board = r.Board;
            if (askBeforeReplacing && board.PiecesRoot.childCount > 0 &&
                !EditorUtility.DisplayDialog("Madness Chess",
                    "Rebuild the board and the 32 pieces in this scene? Changes you made to individual pieces in the scene are replaced (your prefabs are kept).",
                    "Rebuild", "Cancel"))
                return false;

            EnsureMaterials(boot);
            try { MadnessBoardStyle.Ensure(boot, false); }
            finally { EditorUtility.ClearProgressBar(); }
            EnsurePrefabs(boot, false);
            PieceFactory factory = boot.CreateFactory();

            board.SquareSize = boot.SquareSize;
            board.BuildTilesInEditor(boot.LightSquareMaterial, boot.DarkSquareMaterial, boot.FrameMaterial);
            BoardView.ClearChildren(board.PiecesRoot);
            PlacePieces(board, factory);
            SceneAssembler.PlaceCandles(r, boot.SquareSize, boot.FrameMaterial, boot.AccentMaterial);

            r.Rig.Pivot = r.Pivot;
            r.Rig.Cam = r.Camera;
            r.Rig.Init(board, boot.Mode == MatchMode.HumanVsAI ? boot.HumanColor : PieceColor.White);

            // Scene lighting that matches the game's calm state.
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.22f, 0.22f, 0.28f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.05f, 0.05f, 0.08f);
            RenderSettings.fogDensity = 0.012f;
            r.Camera.backgroundColor = RenderSettings.fogColor;

            EditorUtility.SetDirty(boot);
            EditorSceneManager.MarkSceneDirty(boot.gameObject.scene);
            Selection.activeGameObject = board.gameObject;
            return true;
        }

        private static void PlacePieces(BoardView board, PieceFactory factory)
        {
            Core.Board start = Core.Board.CreateStandard();
            for (int s = 0; s < 64; s++)
            {
                Piece p = start[s];
                if (p.IsEmpty) continue;
                GameObject prefab = factory.PrefabFor(p.Type, p.Color);
                GameObject go;
                if (prefab != null && prefab.GetComponent<PieceModel>() != null)
                {
                    go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, board.PiecesRoot);
                    go.transform.localScale = prefab.transform.localScale * factory.Scale;
                    var pm = go.GetComponent<PieceModel>();
                    if (pm.Side != p.Color)
                    {
                        // A black slot is empty: reuse the white prefab in black.
                        SwapMaterial(go, factory.MaterialFor(pm.Side), factory.MaterialFor(p.Color));
                        pm.Side = p.Color;
                    }
                }
                else
                {
                    // No kit prefab: wrap whatever the factory builds in an editable PieceModel root.
                    go = new GameObject();
                    go.transform.SetParent(board.PiecesRoot, false);
                    float h, eye;
                    GameObject model = factory.BuildModel(p.Type, p.Color, out h, out eye);
                    model.transform.SetParent(go.transform, false);
                    var pm = go.AddComponent<PieceModel>();
                    pm.Type = p.Type;
                    pm.Side = p.Color;
                    var e = new GameObject("Eye").transform;
                    e.SetParent(go.transform, false);
                    e.localPosition = new Vector3(0f, eye, 0.12f);
                    pm.Eye = e;
                }
                go.name = p.Color.Name() + " " + p.Type + " " + Sq.Name(s);
                go.transform.position = board.SquareToWorld(s);
                go.transform.rotation = Quaternion.Euler(0f, p.Color == PieceColor.White ? 0f : 180f, 0f);
            }
        }

        private static void EnsureMaterials(GameBootstrap boot)
        {
            EnsureFolder(MaterialDir);
            if (boot.LightSquareMaterial == null) boot.LightSquareMaterial = LoadOrCreate("Light Square", KitDefaults.LightSquare);
            if (boot.DarkSquareMaterial == null) boot.DarkSquareMaterial = LoadOrCreate("Dark Square", KitDefaults.DarkSquare);
            if (boot.FrameMaterial == null) boot.FrameMaterial = LoadOrCreate("Frame", KitDefaults.Frame);
            if (boot.WhitePieceMaterial == null) boot.WhitePieceMaterial = LoadOrCreate("White Piece", KitDefaults.WhitePiece);
            if (boot.BlackPieceMaterial == null) boot.BlackPieceMaterial = LoadOrCreate("Black Piece", KitDefaults.BlackPiece);
            if (boot.AccentMaterial == null) boot.AccentMaterial = LoadOrCreate("Accent Glow", KitDefaults.Accent);
        }

        private static Material LoadOrCreate(string name, Func<Material> make)
        {
            string path = MaterialDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = make();
            m.name = name;
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>Makes "White Pawn" ... "White King" prefabs and "Black ..." prefab variants of them.</summary>
        private static void EnsurePrefabs(GameBootstrap boot, bool overwrite)
        {
            EnsureFolder(PieceDir);
            var factory = new PieceFactory
            {
                WhiteMaterial = boot.WhitePieceMaterial,
                BlackMaterial = boot.BlackPieceMaterial,
                AccentMaterial = boot.AccentMaterial,
                Scale = 1f
            };

            foreach (var t in Types)
            {
                string whitePath = PieceDir + "/White " + t + ".prefab";
                string blackPath = PieceDir + "/Black " + t + ".prefab";

                GameObject white = overwrite ? null : AssetDatabase.LoadAssetAtPath<GameObject>(whitePath);
                if (white == null)
                {
                    float h, eye;
                    GameObject model = factory.BuildPrimitive(t, PieceColor.White, out h, out eye);
                    model.name = "White " + t;
                    var pm = model.AddComponent<PieceModel>();
                    pm.Type = t;
                    pm.Side = PieceColor.White;
                    var e = new GameObject("Eye").transform;
                    e.SetParent(model.transform, false);
                    e.localPosition = new Vector3(0f, eye, 0.12f);
                    pm.Eye = e;
                    white = PrefabUtility.SaveAsPrefabAsset(model, whitePath);
                    Object.DestroyImmediate(model);
                }

                GameObject black = overwrite ? null : AssetDatabase.LoadAssetAtPath<GameObject>(blackPath);
                if (black == null)
                {
                    // A prefab variant: shape changes to the white prefab carry over automatically.
                    var inst = (GameObject)PrefabUtility.InstantiatePrefab(white);
                    inst.name = "Black " + t;
                    SwapMaterial(inst, boot.WhitePieceMaterial, boot.BlackPieceMaterial);
                    inst.GetComponent<PieceModel>().Side = PieceColor.Black;
                    black = PrefabUtility.SaveAsPrefabAsset(inst, blackPath);
                    Object.DestroyImmediate(inst);
                }

                AssignSlot(boot, t, PieceColor.White, white, overwrite);
                AssignSlot(boot, t, PieceColor.Black, black, overwrite);
            }
            AssetDatabase.SaveAssets();
        }

        private static void AssignSlot(GameBootstrap boot, PieceType t, PieceColor c, GameObject prefab, bool force)
        {
            bool w = c == PieceColor.White;
            switch (t)
            {
                case PieceType.Pawn: if (w) { if (force || boot.WhitePawn == null) boot.WhitePawn = prefab; } else if (force || boot.BlackPawn == null) boot.BlackPawn = prefab; break;
                case PieceType.Knight: if (w) { if (force || boot.WhiteKnight == null) boot.WhiteKnight = prefab; } else if (force || boot.BlackKnight == null) boot.BlackKnight = prefab; break;
                case PieceType.Bishop: if (w) { if (force || boot.WhiteBishop == null) boot.WhiteBishop = prefab; } else if (force || boot.BlackBishop == null) boot.BlackBishop = prefab; break;
                case PieceType.Rook: if (w) { if (force || boot.WhiteRook == null) boot.WhiteRook = prefab; } else if (force || boot.BlackRook == null) boot.BlackRook = prefab; break;
                case PieceType.Queen: if (w) { if (force || boot.WhiteQueen == null) boot.WhiteQueen = prefab; } else if (force || boot.BlackQueen == null) boot.BlackQueen = prefab; break;
                case PieceType.King: if (w) { if (force || boot.WhiteKing == null) boot.WhiteKing = prefab; } else if (force || boot.BlackKing == null) boot.BlackKing = prefab; break;
            }
        }

        private static int SwapMaterial(GameObject root, Material from, Material to)
        {
            int n = 0;
            if (from == null || to == null) return 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                bool any = false;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] == from) { mats[i] = to; any = true; n++; }
                if (any) r.sharedMaterials = mats;
            }
            return n;
        }

        // ------------------------------------------------------------------ helpers

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static void SaveIfPossible(Scene scene)
        {
            if (!string.IsNullOrEmpty(scene.path)) EditorSceneManager.SaveScene(scene);
        }

        private static void AddToBuildSettings(string path)
        {
            var scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            foreach (var s in scenes) if (s.path == path) return;
            scenes.Insert(0, new EditorBuildSettingsScene(path, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
