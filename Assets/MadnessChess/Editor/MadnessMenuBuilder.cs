using System.IO;
using System.Linq;
using MadnessChess.Core;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using U = MadnessChess.EditorTools.MadnessUIBuilder;
using Object = UnityEngine.Object;

namespace MadnessChess.EditorTools
{
    /// <summary>
    /// Tools > Madness Chess > Build Main Menu: makes the "MainMenu" scene (a slowly orbiting camera around
    /// candle-lit pieces, the title, match options and Play), puts it first in the build, and links the
    /// game's pause and game-over "Main menu" buttons to it.
    /// Tools > Madness Chess > Update Whisper Font: gives the game's whispers the IM Fell font and letter shake.
    /// </summary>
    public static class MadnessMenuBuilder
    {
        public const string MenuSceneName = "MainMenu";
        private const string MenuPath = "Assets/MadnessChess/Scenes/" + MenuSceneName + ".unity";
        private const string DefaultGamePath = "Assets/MadnessChess/Scenes/MadnessChess.unity";
        private const string MaterialDir = "Assets/MadnessChess/Materials";
        private const string PieceDir = "Assets/MadnessChess/Prefabs/Pieces";

        [MenuItem("Tools/Madness Chess/Build Main Menu", priority = 4)]
        public static void BuildMainMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Madness Chess", "Stop Play mode first.", "OK");
                return;
            }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            if (File.Exists(MenuPath) && !EditorUtility.DisplayDialog("Madness Chess",
                    MenuPath + " already exists. Rebuild it? Your changes to the menu scene will be replaced.", "Rebuild", "Cancel"))
                return;

            Scene active = SceneManager.GetActiveScene();
            string gamePath = Object.FindAnyObjectByType<GameBootstrap>() != null && !string.IsNullOrEmpty(active.path) ? active.path : DefaultGamePath;
            if (!File.Exists(gamePath))
            {
                EditorUtility.DisplayDialog("Madness Chess", "Game scene not found at " + gamePath + ". Create it first (Tools > Madness Chess > Create Game Scene).", "OK");
                return;
            }
            U.EnsureTextMeshProThen(() => Build(gamePath));
        }

        [MenuItem("Tools/Madness Chess/Update Whisper Font", priority = 5)]
        public static void UpdateWhisperFontMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode) return;
            U.EnsureTextMeshProThen(() =>
            {
                U.LoadAssets();
                var ui = Object.FindAnyObjectByType<MadnessUI>();
                if (ui == null) { Debug.LogWarning("[Madness Chess] Open the game scene (no Madness UI found)."); return; }
                ApplyWhisperFont(ui);
                U.Save(ui.gameObject.scene);
                Debug.Log("[Madness Chess] Whispers now use " + (U.fWhisper != null ? U.fWhisper.name : "the default font") + " with shaking letters.");
            });
        }

        private static void ApplyWhisperFont(MadnessUI ui)
        {
            if (ui.WhisperTemplate == null) return;
            if (U.fWhisper != null) ui.WhisperTemplate.font = U.fWhisper;
            ui.WhisperTemplate.fontSize = 34f;
            ui.WhisperTemplate.fontStyle = FontStyles.Normal;
            if (ui.WhisperTemplate.GetComponent<TextJitter>() == null) ui.WhisperTemplate.gameObject.AddComponent<TextJitter>();
            EditorUtility.SetDirty(ui.WhisperTemplate);
            EditorUtility.SetDirty(ui);
        }

        private static void Build(string gamePath)
        {
            U.LoadAssets();

            // 1. The game scene: link "Main menu" buttons and update the whisper font.
            Scene game = EditorSceneManager.OpenScene(gamePath, OpenSceneMode.Single);
            var ui = Object.FindAnyObjectByType<MadnessUI>();
            if (ui != null)
            {
                ui.MenuSceneName = MenuSceneName;
                ApplyWhisperFont(ui);
            }
            var hud = Object.FindAnyObjectByType<ChessHUD>();
            if (hud != null) { hud.MenuSceneName = MenuSceneName; EditorUtility.SetDirty(hud); }
            var boot = Object.FindAnyObjectByType<GameBootstrap>();
            EditorSceneManager.MarkSceneDirty(game);
            EditorSceneManager.SaveScene(game);

            // 2. The menu scene.
            Scene menu = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            BuildBackdrop(boot);
            BuildCanvas(Path.GetFileNameWithoutExtension(gamePath));
            U.EnsureEventSystem();
            EditorSceneManager.SaveScene(menu, MenuPath);

            // 3. Build order: menu first, then the game.
            var scenes = EditorBuildSettings.scenes.Where(s => s.path != MenuPath && s.path != gamePath).ToList();
            scenes.Insert(0, new EditorBuildSettingsScene(gamePath, true));
            scenes.Insert(0, new EditorBuildSettingsScene(MenuPath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
            AssetDatabase.SaveAssets();

            Selection.activeGameObject = GameObject.Find("Menu UI");
            Debug.Log("[Madness Chess] Main menu built at " + MenuPath + " (first in the build). Press Play here to try it; the game's pause and game-over screens now have a Main menu button.");
        }

        // ------------------------------------------------------------------ 3D background

        private static void BuildBackdrop(GameBootstrap gameBoot)
        {
            RenderSettings.skybox = null;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = new Color(0.13f, 0.12f, 0.17f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = new Color(0.03f, 0.02f, 0.04f);
            RenderSettings.fogDensity = 0.04f;

            // Camera
            var camGo = new GameObject("Menu Camera");
            camGo.tag = "MainCamera";
            var cam = camGo.AddComponent<Camera>();
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = RenderSettings.fogColor;
            cam.fieldOfView = 45f;
            cam.nearClipPlane = 0.1f;
            cam.farClipPlane = 200f;
            camGo.AddComponent<AudioListener>();
            var orbit = camGo.AddComponent<MenuCameraOrbit>();
            camGo.transform.position = new Vector3(-4.7f, 3.4f, -8.2f);
            camGo.transform.LookAt(orbit.Target);

            // Lights
            var lights = new GameObject("Lighting").transform;
            var moon = NewLight("Moon", lights, LightType.Directional, new Color(0.55f, 0.6f, 0.9f), 0.45f, Vector3.zero);
            moon.transform.rotation = Quaternion.Euler(50f, -30f, 0f);
            moon.shadows = LightShadows.Soft;
            var candle = NewLight("Candle", lights, LightType.Point, new Color(1f, 0.6f, 0.3f), 3f, new Vector3(-3f, 2.6f, 1.5f));
            candle.range = 10f;
            candle.shadows = LightShadows.Soft;
            candle.gameObject.AddComponent<LightFlicker>();
            var blood = NewLight("Red Glow", lights, LightType.Point, new Color(1f, 0.1f, 0.12f), 2.2f, new Vector3(3f, 0.8f, -2.5f));
            blood.range = 8f;
            var bf = blood.gameObject.AddComponent<LightFlicker>();
            bf.Speed = 0.8f; bf.Amount = 0.5f; bf.DropoutChance = 0f;

            // Board patch and floor
            Material light = AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + "/Light Square.mat");
            Material dark = AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + "/Dark Square.mat");
            Material frame = AssetDatabase.LoadAssetAtPath<Material>(MaterialDir + "/Frame.mat");
            var board = new GameObject("Board").transform;
            for (int x = 0; x < 6; x++)
                for (int z = 0; z < 6; z++)
                {
                    var t = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    t.name = "Tile " + x + "," + z;
                    Object.DestroyImmediate(t.GetComponent<Collider>());
                    t.transform.SetParent(board, false);
                    t.transform.localPosition = new Vector3((x - 2.5f) * 2f, -0.15f, (z - 2.5f) * 2f);
                    t.transform.localScale = new Vector3(2f, 0.3f, 2f);
                    var mat = ((x + z) & 1) == 1 ? light : dark;
                    if (mat != null) t.GetComponent<Renderer>().sharedMaterial = mat;
                }
            var floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            floor.name = "Floor";
            Object.DestroyImmediate(floor.GetComponent<Collider>());
            floor.transform.SetParent(board, false);
            floor.transform.localPosition = new Vector3(0f, -0.45f, 0f);
            floor.transform.localScale = new Vector3(60f, 0.3f, 60f);
            if (frame != null) floor.GetComponent<Renderer>().sharedMaterial = frame;

            // Pieces: a mid-game standoff (prefab instances, so they follow your piece prefabs)
            var pieces = new GameObject("Pieces").transform;
            Place(pieces, "Black King", new Vector3(1f, 0f, 3f), 180f);
            Place(pieces, "Black Queen", new Vector3(-1f, 0f, 3f), 190f);
            Place(pieces, "Black Bishop", new Vector3(-3f, 0f, 3f), 160f);
            Place(pieces, "Black Knight", new Vector3(3f, 0f, 1f), 215f);
            Place(pieces, "Black Pawn", new Vector3(-3f, 0f, 1f), 180f);
            Place(pieces, "White Knight", new Vector3(-1f, 0f, -1f), 25f);
            Place(pieces, "White Queen", new Vector3(1f, 0f, -3f), 0f);
            Place(pieces, "White Rook", new Vector3(-3f, 0f, -3f), 0f);
            Place(pieces, "White Pawn", new Vector3(3f, 0f, -1f), 0f);
            // A fallen pawn
            var fallen = Place(pieces, "White Pawn", new Vector3(1.2f, 0.5f, 0.6f), 0f);
            if (fallen != null) fallen.transform.rotation = Quaternion.Euler(0f, 40f, 88f);

            // Audio: the same generated drone and UI sounds as the game
            var audio = new GameObject("Audio");
            var sfx = audio.AddComponent<SfxSynth>();
            sfx.AmbientVolume = 0.3f;
        }

        private static Light NewLight(string name, Transform parent, LightType type, Color c, float intensity, Vector3 pos)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var l = go.AddComponent<Light>();
            l.type = type;
            l.color = c;
            l.intensity = intensity;
            return l;
        }

        private static GameObject Place(Transform parent, string prefabName, Vector3 pos, float yaw)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PieceDir + "/" + prefabName + ".prefab");
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            go.transform.position = pos;
            go.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            return go;
        }

        // ------------------------------------------------------------------ menu UI

        private static void BuildCanvas(string gameSceneName)
        {
            var canvasGo = new GameObject("Menu UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            var menu = canvasGo.AddComponent<MainMenuController>();
            menu.GameSceneName = gameSceneName;
            menu.Sfx = Object.FindAnyObjectByType<SfxSynth>();
            Transform root = canvasGo.transform;

            // Backdrop shading: dark on the left behind the text, vignette around the edges
            var shade = U.Img("Left Shade", root, U.sGradient, new Color(0.02f, 0.015f, 0.03f, 0.92f), false);
            shade.rectTransform.anchorMin = new Vector2(0f, 0f);
            shade.rectTransform.anchorMax = new Vector2(0f, 1f);
            shade.rectTransform.pivot = new Vector2(0f, 0.5f);
            shade.rectTransform.offsetMin = Vector2.zero;
            shade.rectTransform.offsetMax = new Vector2(1150f, 0f);
            var vig = U.Img("Vignette", root, U.sVignette, new Color(0f, 0f, 0f, 0.85f), false);
            U.Stretch(vig.rectTransform);

            // Whispers (right half)
            menu.WhisperRoot = U.Stretch(U.Node("Whispers", root));
            var w = U.Txt("Whisper Template", menu.WhisperRoot, "the king knows", U.fWhisper, 36f, new Color(0.92f, 0.72f, 0.72f, 0f), TextAlignmentOptions.Center);
            U.Place(w.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800f, 90f));
            w.gameObject.AddComponent<TextJitter>();
            w.gameObject.SetActive(false);
            menu.WhisperTemplate = w;

            // Title
            var eyebrow = U.Txt("Tagline", root, "A GAME OF CHESS THAT LOSES ITS MIND", U.fBody, 16f, U.MutedColor, TextAlignmentOptions.TopLeft);
            eyebrow.characterSpacing = 22f;
            eyebrow.fontStyle = FontStyles.Bold;
            eyebrow.textWrappingMode = TextWrappingModes.NoWrap;
            U.TopLeft(eyebrow.rectTransform, new Vector2(124f, -150f), new Vector2(900f, 24f));
            var t1 = U.Txt("Title Madness", root, "MADNESS", U.fTitle, 120f, U.TextColor, TextAlignmentOptions.TopLeft);
            t1.fontStyle = FontStyles.Bold;
            t1.textWrappingMode = TextWrappingModes.NoWrap;
            U.TopLeft(t1.rectTransform, new Vector2(116f, -180f), new Vector2(1000f, 130f));
            var j = t1.gameObject.AddComponent<TextJitter>();
            j.Amount = 0.6f; j.TwitchChance = 0.01f; j.TwitchAmount = 5f;
            var t2 = U.Txt("Title Chess", root, "CHESS", U.fTitle, 120f, U.Accent, TextAlignmentOptions.TopLeft);
            t2.fontStyle = FontStyles.Bold;
            t2.textWrappingMode = TextWrappingModes.NoWrap;
            U.TopLeft(t2.rectTransform, new Vector2(116f, -300f), new Vector2(1000f, 130f));
            var line = U.Img("Divider", root, U.sDivider, new Color(U.Accent.r, U.Accent.g, U.Accent.b, 0.8f), false);
            U.TopLeft(line.rectTransform, new Vector2(124f, -446f), new Vector2(460f, 2f));

            // Buttons
            var buttons = U.VerticalList("Buttons", root, Vector2.zero, new Vector2(440f, 420f), 2f);
            buttons.anchorMin = buttons.anchorMax = buttons.pivot = new Vector2(0f, 1f);
            buttons.anchoredPosition = new Vector2(96f, -470f);
            menu.MainButtons = buttons.gameObject;
            TMP_Text label;
            menu.PlayButton = U.MakeButton("Play", buttons, "Play", true, 440f, 56f, out label);
            label.fontSize = 27f;
            menu.ModeButton = U.MakeButton("Mode", buttons, "Mode: vs Computer", false, 440f, 46f, out menu.ModeLabel);
            menu.SideButton = U.MakeButton("Play As", buttons, "Play as: White", false, 440f, 46f, out menu.SideLabel);
            menu.OptionsButton = U.MakeButton("Options", buttons, "Options", false, 440f, 46f, out label);
            menu.ControlsButton = U.MakeButton("Index", buttons, "Index", false, 440f, 46f, out label);
            menu.QuitButton = U.MakeButton("Quit", buttons, "Quit", false, 440f, 46f, out label);

            // Index (controls, madness, items) over the menu
            var index = U.BuildIndex(root, 0.88f);
            menu.Index = index;
            menu.ControlsPanel = index.gameObject;
            menu.ControlsBackButton = index.CloseButton;

            // Options (difficulty, madness, camera motion, volumes)
            menu.Options = U.BuildOptions(root, 0.88f, false);

            // Fade (on top)
            var fade = U.Img("Fade", root, null, Color.black, false);
            U.Stretch(fade.rectTransform);
            menu.Fade = fade.gameObject.AddComponent<CanvasGroup>();
            menu.Fade.alpha = 0f;
            menu.Fade.blocksRaycasts = false;

            U.SetLayerRecursive(canvasGo, 5);
            EditorUtility.SetDirty(menu);
        }
    }
}
