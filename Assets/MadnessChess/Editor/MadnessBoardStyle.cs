using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MadnessChess.EditorTools
{
    /// <summary>
    /// Tools > Madness Chess > Apply Gothic Board Style: generates the cursed-altar textures
    /// (bone marble, blood obsidian, carved basalt, runes, ritual circle) as PNG files in
    /// Materials/Textures, puts them on the board materials and rebuilds the board's tiles and frame.
    /// The 32 pieces in the scene are left alone.
    /// </summary>
    public static class MadnessBoardStyle
    {
        private const string MaterialDir = "Assets/MadnessChess/Materials";
        private const string TextureDir = MaterialDir + "/Textures";
        private const string FontPath = "Assets/MadnessChess/UI/Fonts/Cinzel SDF.asset";
        private const int Size = 1024;

        [MenuItem("Tools/Madness Chess/Apply Gothic Board Style", priority = 2)]
        public static void Apply()
        {
            var boot = Object.FindAnyObjectByType<GameBootstrap>();
            if (boot == null)
            {
                EditorUtility.DisplayDialog("Madness Chess", "Open the game scene first (Scenes/MadnessChess), or run Create Game Scene.", "OK");
                return;
            }
            if (!EditorUtility.DisplayDialog("Madness Chess",
                    "Give the board the cursed-altar look?\n\nThis regenerates the textures, resets the colours of the Light Square, Dark Square and Frame materials, then rebuilds the board's tiles, frame and altar. Pieces and the madness settings are kept.",
                    "Apply", "Cancel"))
                return;

            try
            {
                Ensure(boot, true);
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }

            var board = boot.GetComponentInChildren<BoardView>();
            if (board != null)
            {
                Undo.RegisterFullObjectHierarchyUndo(board.gameObject, "Apply Gothic Board Style");
                board.SquareSize = boot.SquareSize;
                board.BuildTilesInEditor(boot.LightSquareMaterial, boot.DarkSquareMaterial, boot.FrameMaterial);
                EditorUtility.SetDirty(board);
            }
            EditorUtility.SetDirty(boot);
            EditorSceneManager.MarkSceneDirty(boot.gameObject.scene);
            if (!string.IsNullOrEmpty(boot.gameObject.scene.path)) EditorSceneManager.SaveScene(boot.gameObject.scene);
            Debug.Log("[Madness Chess] Gothic board style applied. Textures are in " + TextureDir + "; tune the look on the Board's BoardView (Style).");
        }

        /// <summary>
        /// Makes sure the style textures and materials exist and are assigned to the bootstrap and board.
        /// <paramref name="overwrite"/> regenerates the textures and resets the board materials' look.
        /// </summary>
        public static void Ensure(GameBootstrap boot, bool overwrite)
        {
            EnsureFolder(TextureDir);
            var board = boot.GetComponentInChildren<BoardView>();

            bool need = overwrite || !File.Exists(TextureDir + "/Abyss Eye.png") || !File.Exists(TextureDir + "/Blood Obsidian Glow.png");
            if (need)
            {
                Texture2D a, n, e;
                Progress("ashen bone marble", 0.05f);
                BoardStyle.Marble(Size, false, 11, out a, out n, out e);
                Save(a, "Bone Marble", false); Save(n, "Bone Marble Normal", true);
                Progress("blood obsidian", 0.3f);
                BoardStyle.Marble(Size, true, 23, out a, out n, out e);
                Save(a, "Blood Obsidian", false); Save(n, "Blood Obsidian Normal", true); Save(e, "Blood Obsidian Glow", false);
                Progress("carved basalt", 0.55f);
                BoardStyle.Basalt(Size, 37, out a, out n);
                Save(a, "Carved Basalt", false); Save(n, "Carved Basalt Normal", true);
                Progress("runes and ritual circle", 0.7f);
                Save(BoardStyle.RuneStrip(1024, 51), "Rune Strip", false, true);
                Save(BoardStyle.RitualCircle(Size, 67), "Ritual Circle", false, true);
                Progress("the eye", 0.85f);
                Save(BoardStyle.EyeWhite(Size, 81), "Abyss Eye", false, true);
                Save(BoardStyle.EyeIris(512, 93), "Abyss Iris", false, true);
                Save(BoardStyle.SoftDot(64), "Soft Dot", false, true);
            }
            Progress("materials", 0.95f);

            boot.LightSquareMaterial = Lit(boot.LightSquareMaterial, "Light Square", Load("Bone Marble"), Load("Bone Marble Normal"), null, 0.8f, 0.45f, 0f, overwrite);
            boot.DarkSquareMaterial = Lit(boot.DarkSquareMaterial, "Dark Square", Load("Blood Obsidian"), Load("Blood Obsidian Normal"), Load("Blood Obsidian Glow"), 0.6f, 0.82f, 0.1f, overwrite);
            boot.FrameMaterial = Lit(boot.FrameMaterial, "Frame", Load("Carved Basalt"), Load("Carved Basalt Normal"), null, 1.2f, 0.22f, 0f, overwrite);

            if (board != null)
            {
                if (board.Altar == null) board.Altar = new AltarMaterials();
                var A = board.Altar;
                A.Trim = LoadOrCreate("Trim Bronze", BoardStyle.TarnishedBronze);
                A.Iron = LoadOrCreate("Black Iron", BoardStyle.BlackIron);
                A.Wax = LoadOrCreate("Old Wax", BoardStyle.OldWax);
                A.SeamGlow = LoadOrCreate("Seam Glow", BoardStyle.SeamGlowMaterial);
                A.Flame = LoadOrCreate("Flame", BoardStyle.FlameMaterial);
                A.RuneGlow = Unlit("Rune Glow", BoardStyle.RuneGlow, "Rune Strip", 3000);
                A.RitualCircle = Unlit("Ritual Circle", BoardStyle.CircleGlow, "Ritual Circle", 2990);
                A.SoftParticle = Unlit("Soft Particle", Color.white, "Soft Dot", 3000);
                A.EyeWhite = Unlit("Eye White", new Color(1.15f, 1.05f, 0.9f, 1f), "Abyss Eye", 2980);
                A.EyeIris = Unlit("Eye Iris", new Color(1.6f, 1.5f, 1.4f, 1f), "Abyss Iris", 2985);
                if (overwrite)
                {
                    board.Ornate = board.Obelisks = board.Chains = board.Thorns = board.Candles = board.Abyss = board.Particles = true;
                    board.CoordinateColor = new Color(0.72f, 0.08f, 0.06f, 0.95f);
                }
                if (board.CoordinateFont == null) board.CoordinateFont = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
                EditorUtility.SetDirty(board);
            }
            AssetDatabase.SaveAssets();
        }

        private static Material Unlit(string name, Color color, string texture, int queue)
        {
            var m = LoadOrCreate(name, () => MaterialFactory.Overlay(color, name));
            var tex = Load(texture);
            if (tex != null) m.mainTexture = tex;
            m.renderQueue = queue;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ------------------------------------------------------------------ helpers

        private static Material Lit(Material m, string name, Texture2D albedo, Texture2D normal, Texture2D emission, float bump,
                                    float smoothness, float metallic, bool resetLook)
        {
            if (m == null)
            {
                m = LoadOrCreate(name, () => MaterialFactory.Lit(Color.white, smoothness, metallic, name));
                resetLook = true;
            }
            bool hasTexture = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") != null : m.mainTexture != null;
            if (resetLook || !hasTexture)
            {
                MaterialFactory.SetColor(m, Color.white);
                if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
                if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
                if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
                BoardStyle.SetMaps(m, albedo, normal, bump);
                if (emission != null) BoardStyle.SetEmission(m, emission, BoardStyle.VeinEmission);
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material LoadOrCreate(string name, System.Func<Material> make)
        {
            string path = MaterialDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m != null) return m;
            m = make();
            m.name = name;
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        private static Texture2D Save(Texture2D tex, string name, bool normal, bool alpha = false)
        {
            string path = TextureDir + "/" + name + ".png";
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                imp.sRGBTexture = !normal;
                imp.alphaIsTransparency = alpha;
                imp.alphaSource = alpha ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
                bool clamp = name == "Ritual Circle" || name == "Abyss Eye" || name == "Abyss Iris" || name == "Soft Dot";
                imp.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
                if (name == "Rune Strip") imp.wrapModeV = TextureWrapMode.Clamp;
                imp.anisoLevel = 4;
                imp.mipmapEnabled = true;
                imp.maxTextureSize = 2048;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D Load(string name)
        {
            return AssetDatabase.LoadAssetAtPath<Texture2D>(TextureDir + "/" + name + ".png");
        }

        private static void Progress(string what, float t)
        {
            EditorUtility.DisplayProgressBar("Madness Chess", "Carving the altar: " + what + "...", t);
        }

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path)) return;
            string parent = Path.GetDirectoryName(path).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }
    }
}
