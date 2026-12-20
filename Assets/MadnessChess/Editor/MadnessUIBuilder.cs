using System;
using System.Collections.Generic;
using System.IO;
using MadnessChess.Core;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.TextCore.LowLevel;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif
using Object = UnityEngine.Object;

namespace MadnessChess.EditorTools
{
    /// <summary>
    /// Tools > Madness Chess > Build UI (Canvas): builds the whole HUD and menus as normal uGUI objects
    /// under "Madness UI" in the Hierarchy, so every panel, colour, font and position can be edited.
    /// Tools > Madness Chess > Build Camera Shots: one camera shot object per madness event.
    /// </summary>
    public static class MadnessUIBuilder
    {
        private const string UIRoot = "Assets/MadnessChess/UI";
        private const string SpriteDir = UIRoot + "/Sprites";
        private const string FontDir = UIRoot + "/Fonts";
        public const string CanvasName = "Madness UI";
        public const string ShotsName = "Madness Camera Shots";

        // Palette (change these and rebuild, or recolour objects directly in the Hierarchy).
        internal static readonly Color PanelColor = new Color(0.03f, 0.025f, 0.04f, 0.82f);
        internal static readonly Color CardColor = new Color(0.035f, 0.03f, 0.045f, 0.94f);
        internal static readonly Color OutlineColor = new Color(1f, 1f, 1f, 0.07f);
        internal static readonly Color TextColor = new Color(0.929f, 0.910f, 0.890f);
        internal static readonly Color MutedColor = new Color(0.639f, 0.624f, 0.659f);
        internal static readonly Color Accent = new Color(0.851f, 0.122f, 0.247f);
        internal static readonly Color AccentHover = new Color(0.94f, 0.22f, 0.34f);
        internal static readonly Color AccentPressed = new Color(0.62f, 0.07f, 0.17f);
        internal static readonly Color ButtonColor = new Color(0.14f, 0.13f, 0.17f, 1f);
        internal static readonly Color ButtonHover = new Color(0.23f, 0.21f, 0.27f, 1f);
        internal static readonly Color ButtonPressed = new Color(0.1f, 0.09f, 0.12f, 1f);
        internal static readonly Color ShadowColor = new Color(0f, 0f, 0f, 0.55f);
        internal static readonly Color BandColor = new Color(0.55f, 0.05f, 0.12f, 1f);

        private const string Prewarm = " !\"#$%&'()*+,-./0123456789:;<=>?@ABCDEFGHIJKLMNOPQRSTUVWXYZ[\\]^_`abcdefghijklmnopqrstuvwxyz{|}~";

        private static Action pendingAfterImport;

        internal static Sprite sPanel, sOutline, sPill, sRing, sDot, sVignette, sGlow, sDivider, sGradient;
        internal static Sprite sSoft, sSlot, sSlotFrame, sRingThin, sDotSoft, sSmoke, sBand, sHairline, sCut, sTrack, sWoundGlow, sDrip;
        internal static Sprite[] sWound;
        internal static Sprite[] sItemIcons;
        internal static TMP_FontAsset fBody, fTitle, fWhisper;

        // ------------------------------------------------------------------ menu

        [MenuItem("Tools/Madness Chess/Build UI (Canvas)", priority = 2)]
        public static void BuildUIMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Madness Chess", "Stop Play mode first.", "OK");
                return;
            }
            var existing = GameObject.Find(CanvasName);
            if (existing != null && !EditorUtility.DisplayDialog("Madness Chess",
                    "'" + CanvasName + "' already exists. Rebuild it? Your changes to the UI objects will be replaced.", "Rebuild", "Cancel"))
                return;
            EnsureTextMeshProThen(() => BuildUI(true));
        }

        [MenuItem("Tools/Madness Chess/Build Camera Shots", priority = 3)]
        public static void BuildCameraShotsMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Madness Chess", "Stop Play mode first.", "OK");
                return;
            }
            var boot = Object.FindAnyObjectByType<GameBootstrap>();
            if (boot == null)
            {
                EditorUtility.DisplayDialog("Madness Chess", "Open the Madness Chess scene first (no GameBootstrap found).", "OK");
                return;
            }
            int added = BuildCameraShots(boot);
            Save(boot.gameObject.scene);
            Selection.activeTransform = boot.transform.Find(ShotsName);
            Debug.Log("[Madness Chess] Camera shots ready (" + added + " new). Select one under '" + ShotsName + "' to edit it.");
        }

        // ------------------------------------------------------------------ TextMesh Pro essentials

        /// <summary>TMP needs its "Essential Resources" in the project. Imports them silently if missing,
        /// then runs <paramref name="next"/> once they are in (never during Play mode).</summary>
        public static void EnsureTextMeshProThen(Action next)
        {
            StopWaiting();
            if (TmpReady()) { next(); return; }
            string pkg = Path.GetFullPath("Packages/com.unity.ugui/Package Resources/TMP Essential Resources.unitypackage");
            if (!File.Exists(pkg))
            {
                Debug.LogWarning("[Madness Chess] Could not find TMP Essential Resources. Use Window > TextMeshPro > Import TMP Essential Resources, then run Build UI again.");
                return;
            }
            Debug.Log("[Madness Chess] Importing TextMesh Pro Essential Resources...");
            pendingAfterImport = next;
            waitUntil = EditorApplication.timeSinceStartup + 120.0;
            EditorApplication.update += WaitForTmp;
            // Still the plain import call; its replacement is newer than some Unity 6 builds.
#pragma warning disable CS0618
            AssetDatabase.ImportPackage(pkg, false);
#pragma warning restore CS0618
        }

        private static double waitUntil;

        private static bool TmpReady() { return Resources.Load<TMP_Settings>("TMP Settings") != null; }

        private static void StopWaiting()
        {
            EditorApplication.update -= WaitForTmp;
            pendingAfterImport = null;
        }

        // Polls until the import has landed. Gives up after two minutes or if Play mode starts.
        private static void WaitForTmp()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                StopWaiting();
                Debug.LogWarning("[Madness Chess] Play mode started before the UI was built. Stop Play and run Build UI again.");
                return;
            }
            if (EditorApplication.timeSinceStartup > waitUntil)
            {
                StopWaiting();
                Debug.LogWarning("[Madness Chess] TextMesh Pro import is taking long. Run Build UI again when it finishes.");
                return;
            }
            if (EditorApplication.isUpdating || EditorApplication.isCompiling || !TmpReady()) return;
            Action next = pendingAfterImport;
            StopWaiting();
            if (next != null) next();
        }

        // ------------------------------------------------------------------ assets

        internal static void LoadAssets()
        {
            sVignette = LoadSprite("Vignette", Vector4.zero);
            sDivider = LoadSprite("Divider", Vector4.zero);
            sGradient = LoadSprite("Gradient Left", Vector4.zero);

            // High-resolution set
            sSoft = LoadSprite("Soft Panel", new Vector4(96, 96, 96, 96));
            sSlot = LoadSprite("Slot", new Vector4(60, 60, 60, 60));
            sSlotFrame = LoadSprite("Slot Frame", new Vector4(60, 60, 60, 60));
            sRingThin = LoadSprite("Ring Thin", Vector4.zero, true);
            sDotSoft = LoadSprite("Dot Soft", Vector4.zero, true);
            sSmoke = LoadSprite("Smoke", Vector4.zero);
            sBand = LoadSprite("Band", Vector4.zero);
            sHairline = LoadSprite("Hairline", Vector4.zero);
            sCut = LoadSprite("Cut Mark", Vector4.zero, true);
            sTrack = LoadSprite("Wound Track", Vector4.zero, true);
            sWoundGlow = LoadSprite("Wound Glow", Vector4.zero);
            sDrip = LoadSprite("Drip", Vector4.zero, true);
            var frames = new List<Sprite>();
            for (int i = 0; i < 32; i++)
            {
                string file = "Wound " + i.ToString("00");
                if (!File.Exists(SpriteDir + "/" + file + ".png")) break;
                Sprite s = LoadSprite(file, Vector4.zero, true);
                if (s != null) frames.Add(s);
            }
            sWound = frames.ToArray();
            string[] icons = { "Icon Salts", "Icon Holy Water", "Icon Candle", "Icon Ward", "Icon Bloodlust" };
            sItemIcons = new Sprite[icons.Length];
            for (int i = 0; i < icons.Length; i++) sItemIcons[i] = LoadSprite(icons[i], Vector4.zero, true);

            TMP_FontAsset fallback = TMP_Settings.defaultFontAsset;
            fBody = LoadFont("Inter.ttf", "Inter SDF", fallback);
            fTitle = LoadFont("Cinzel.ttf", "Cinzel SDF", fBody);
            fWhisper = LoadFont("IMFellEnglish-Italic.ttf", "IM Fell SDF", fBody);
        }

        /// <summary>Sets up a UI sprite's import settings. Mipmaps keep big sprites smooth when drawn small.</summary>
        internal static Sprite LoadSprite(string file, Vector4 border, bool mipmaps = false)
        {
            string path = SpriteDir + "/" + file + ".png";
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null)
            {
                Debug.LogWarning("[Madness Chess] Missing sprite " + path);
                return null;
            }
            bool changed = false;
            if (ti.textureType != TextureImporterType.Sprite) { ti.textureType = TextureImporterType.Sprite; changed = true; }
            if (ti.spriteImportMode != SpriteImportMode.Single) { ti.spriteImportMode = SpriteImportMode.Single; changed = true; }
            if (ti.spriteBorder != border) { ti.spriteBorder = border; changed = true; }
            if (ti.mipmapEnabled != mipmaps) { ti.mipmapEnabled = mipmaps; changed = true; }
            if (!ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
            if (ti.wrapMode != TextureWrapMode.Clamp) { ti.wrapMode = TextureWrapMode.Clamp; changed = true; }
            if (ti.filterMode != FilterMode.Trilinear && mipmaps) { ti.filterMode = FilterMode.Trilinear; changed = true; }
            if (ti.textureCompression != TextureImporterCompression.Uncompressed) { ti.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
            if (changed) ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        internal static TMP_FontAsset LoadFont(string ttf, string assetName, TMP_FontAsset fallback)
        {
            string path = FontDir + "/" + assetName + ".asset";
            var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(path);
            if (existing != null) return existing;

            var font = AssetDatabase.LoadAssetAtPath<Font>(FontDir + "/" + ttf);
            if (font == null) return fallback;
            TMP_FontAsset fa = null;
            try
            {
                fa = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024, AtlasPopulationMode.Dynamic, true);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[Madness Chess] Could not make a font asset from " + ttf + ": " + e.Message);
            }
            if (fa == null) return fallback;

            fa.name = assetName;
            AssetDatabase.CreateAsset(fa, path);
            // The atlas texture and material must live inside the font asset or they are lost on reload.
            if (fa.atlasTextures != null)
            {
                for (int i = 0; i < fa.atlasTextures.Length; i++)
                {
                    Texture2D tex = fa.atlasTextures[i];
                    if (tex == null || AssetDatabase.Contains(tex)) continue;
                    tex.name = assetName + " Atlas" + (i > 0 ? " " + i : "");
                    AssetDatabase.AddObjectToAsset(tex, fa);
                }
            }
            if (fa.material != null && !AssetDatabase.Contains(fa.material))
            {
                fa.material.name = assetName + " Material";
                AssetDatabase.AddObjectToAsset(fa.material, fa);
            }
            if (fallback != null && fallback != fa)
            {
                if (fa.fallbackFontAssetTable == null) fa.fallbackFontAssetTable = new List<TMP_FontAsset>();
                fa.fallbackFontAssetTable.Add(fallback);
            }
            string missing;
            fa.TryAddCharacters(Prewarm, out missing);
            EditorUtility.SetDirty(fa);
            AssetDatabase.SaveAssets();
            return fa;
        }

        // ------------------------------------------------------------------ build the canvas

        public static void BuildUI(bool select)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[Madness Chess] Build UI skipped: stop Play mode first.");
                return;
            }
            LoadAssets();

            var old = GameObject.Find(CanvasName);
            // Keep the main menu link across rebuilds.
            string menuScene = "";
            var oldUi = old != null ? old.GetComponent<MadnessUI>() : null;
            if (oldUi != null) menuScene = oldUi.MenuSceneName;
            if (string.IsNullOrEmpty(menuScene) && File.Exists("Assets/MadnessChess/Scenes/MainMenu.unity")) menuScene = "MainMenu";
            if (old != null) Undo.DestroyObjectImmediate(old);

            // Canvas
            var canvasGo = new GameObject(CanvasName, typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            Undo.RegisterCreatedObjectUndo(canvasGo, "Build Madness UI");
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            var ui = canvasGo.AddComponent<MadnessUI>();
            ui.MenuSceneName = menuScene;
            ui.HintSeconds = 0f;
            Transform root = canvasGo.transform;

            BuildOverlays(ui, root);
            BuildHud(ui, root);
            BuildPause(ui, root);
            BuildPromotion(ui, root);
            BuildGameOver(ui, root);
            AssignItemIcons(ui);

            SetLayerRecursive(canvasGo, 5); // "UI" layer
            EnsureEventSystem();

            EditorUtility.SetDirty(ui);
            Save(canvasGo.scene);
            if (select) Selection.activeGameObject = canvasGo;
            Debug.Log("[Madness Chess] UI built under '" + CanvasName + "'. Select its children to edit them; press Play to see it live.");
        }

        /// <summary>Gives each item its icon (on the ItemDirector next to GameBootstrap) and the UI a fallback set.</summary>
        private static void AssignItemIcons(MadnessUI ui)
        {
            ui.KindIcons = sItemIcons;
            var boot = Object.FindAnyObjectByType<GameBootstrap>();
            if (boot == null) return;
            var items = boot.GetComponent<ItemDirector>();
            if (items == null) items = Undo.AddComponent<ItemDirector>(boot.gameObject);
            items.SyncItems();
            foreach (var def in items.Items)
            {
                int k = (int)def.Kind;
                if (def.Icon == null && sItemIcons != null && k < sItemIcons.Length) def.Icon = sItemIcons[k];
            }
            EditorUtility.SetDirty(items);
        }

        private static void BuildOverlays(MadnessUI ui, Transform root)
        {
            var overlays = Stretch(Node("Overlays", root));
            ui.Vignette = Img("Vignette", overlays, sVignette, new Color(0.08f, 0f, 0.02f, 0f), false);
            Stretch(ui.Vignette.rectTransform);
            ui.Pulse = Img("Heartbeat Pulse", overlays, null, new Color(0.6f, 0f, 0f, 0f), false);
            Stretch(ui.Pulse.rectTransform);
            ui.Blackout = Img("Blackout", overlays, null, new Color(0f, 0f, 0f, 0f), false);
            Stretch(ui.Blackout.rectTransform);
            ui.WhisperRoot = Stretch(Node("Whispers", overlays));
            var w = Txt("Whisper Template", ui.WhisperRoot, "the king knows", fWhisper, 34f, new Color(0.92f, 0.72f, 0.72f, 0.8f), TextAlignmentOptions.Center);
            w.gameObject.AddComponent<TextJitter>();
            Place(w.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(800f, 90f));
            w.gameObject.SetActive(false);
            ui.WhisperTemplate = w;
        }

        /// <summary>A soft dark blob behind text so it reads on any background (no box edges).</summary>
        internal static Image Shadow(string name, Transform parent, Vector2 pos, Vector2 size, float alpha, Vector2 anchor)
        {
            var s = Img(name, parent, sSmoke, new Color(0f, 0f, 0f, alpha), false);
            Place(s.rectTransform, anchor, anchor, pos, size);
            s.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            return s;
        }

        private static void BuildHud(MadnessUI ui, Transform root)
        {
            var hud = Stretch(Node("HUD", root));
            ui.Hud = hud.gameObject.AddComponent<CanvasGroup>();
            ui.Hud.blocksRaycasts = false;
            ui.Hud.interactable = false;

            // ---- turn (top left): one line, a status line only when something is happening
            var turn = Node("Turn", hud);
            TopLeft(turn, new Vector2(56f, -44f), new Vector2(560f, 80f));
            ui.TurnCard = turn;
            Shadow("Shadow", turn, new Vector2(190f, -34f), new Vector2(620f, 190f), 0.6f, new Vector2(0f, 1f));
            ui.TurnMark = Img("Side Mark", turn, sDotSoft, ui.WhiteSide, false);
            Place(ui.TurnMark.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, -21f), new Vector2(11f, 11f));
            ui.TurnMark.rectTransform.pivot = new Vector2(0f, 0.5f);
            var row = Node("Title Row", turn);
            TopLeft(row, new Vector2(26f, 0f), new Vector2(520f, 42f));
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 18f;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            ui.TurnTitle = Txt("Title", row, "Your move", fTitle, 28f, TextColor, TextAlignmentOptions.MidlineLeft);
            ui.TurnTitle.fontStyle = FontStyles.Bold;
            ui.TurnTitle.characterSpacing = 3f;
            ui.TurnTitle.textWrappingMode = TextWrappingModes.NoWrap;
            var check = Txt("Check", row, "CHECK", fBody, 14f, new Color(1f, 0.32f, 0.36f), TextAlignmentOptions.MidlineLeft);
            check.fontStyle = FontStyles.Bold;
            check.characterSpacing = 26f;
            check.textWrappingMode = TextWrappingModes.NoWrap;
            check.gameObject.AddComponent<CanvasGroup>();
            ui.CheckPill = check.gameObject;
            ui.TurnStatus = Txt("Status", turn, "", fBody, 16f, new Color(MutedColor.r, MutedColor.g, MutedColor.b, 0.9f), TextAlignmentOptions.TopLeft);
            ui.TurnStatus.fontStyle = FontStyles.Italic;
            ui.TurnStatus.textWrappingMode = TextWrappingModes.NoWrap;
            TopLeft(ui.TurnStatus.rectTransform, new Vector2(27f, -44f), new Vector2(520f, 24f));

            BuildWound(ui, hud);
            BuildItems(ui, hud);

            // ---- move list (top right, hidden until L)
            var list = Node("Move List", hud);
            Place(list, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-56f, -44f), new Vector2(240f, 360f));
            ui.MoveListGroup = list.gameObject.AddComponent<CanvasGroup>();
            ui.MoveListGroup.alpha = 0f;
            Shadow("Shadow", list, new Vector2(-110f, -170f), new Vector2(420f, 520f), 0.65f, new Vector2(1f, 1f));
            var mlTitle = Txt("Label", list, "MOVES", fBody, 12f, MutedColor, TextAlignmentOptions.TopRight);
            mlTitle.characterSpacing = 30f;
            mlTitle.fontStyle = FontStyles.Bold;
            Place(mlTitle.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(240f, 18f));
            var mlLine = Img("Line", list, sHairline, new Color(1f, 1f, 1f, 0.18f), false);
            Place(mlLine.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -26f), new Vector2(240f, 2f));
            ui.MoveListText = Txt("Moves", list, "No moves yet", fBody, 16f, TextColor, TextAlignmentOptions.TopRight);
            ui.MoveListText.lineSpacing = 20f;
            Place(ui.MoveListText.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -40f), new Vector2(240f, 320f));

            // ---- crosshair (centre)
            var cross = Node("Crosshair", hud);
            Place(cross, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40f, 40f));
            ui.Crosshair = cross;
            ui.CrosshairRing = Img("Ring", cross, sRingThin, new Color(1f, 1f, 1f, 0.55f), false);
            Place(ui.CrosshairRing.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(24f, 24f));
            ui.CrosshairDot = Img("Dot", cross, sDotSoft, new Color(1f, 1f, 1f, 0.9f), false);
            Place(ui.CrosshairDot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(4f, 4f));

            // ---- hover line (under the crosshair)
            var hover = Node("Hover Label", hud);
            Place(hover, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(600f, 30f));
            ui.HoverGroup = hover.gameObject.AddComponent<CanvasGroup>();
            ui.HoverGroup.alpha = 0f;
            Shadow("Shadow", hover, Vector2.zero, new Vector2(420f, 70f), 0.45f, new Vector2(0.5f, 0.5f));
            ui.HoverText = Txt("Text", hover, "white knight", fBody, 16f, new Color(0.95f, 0.93f, 0.91f, 0.95f), TextAlignmentOptions.Center);
            ui.HoverText.characterSpacing = 4f;
            ui.HoverText.textWrappingMode = TextWrappingModes.NoWrap;
            Stretch(ui.HoverText.rectTransform);

            // ---- key hints (bottom left, shown at the start and with H)
            var prompt = Node("Key Hints", hud);
            Place(prompt, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(56f, 44f), new Vector2(560f, 60f));
            ui.PromptGroup = prompt.gameObject.AddComponent<CanvasGroup>();
            ui.PromptGroup.alpha = 0f;
            Shadow("Shadow", prompt, new Vector2(240f, 30f), new Vector2(700f, 170f), 0.55f, new Vector2(0f, 0f));
            ui.PromptText = Txt("Text", prompt, "WASD  walk", fBody, 15f, new Color(0.8f, 0.78f, 0.8f, 0.85f), TextAlignmentOptions.BottomLeft);
            ui.PromptText.lineSpacing = 18f;
            ui.PromptText.textWrappingMode = TextWrappingModes.NoWrap;
            Stretch(ui.PromptText.rectTransform);

            // ---- event banner (top centre)
            var banner = Node("Event Banner", hud);
            Place(banner, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -120f), new Vector2(1100f, 170f));
            banner.pivot = new Vector2(0.5f, 1f);
            ui.BannerRect = banner;
            ui.BannerGroup = banner.gameObject.AddComponent<CanvasGroup>();
            ui.BannerGroup.alpha = 0f;
            var glow = Img("Backdrop", banner, sSmoke, new Color(0f, 0f, 0f, 0.7f), false);
            Place(glow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300f, 300f));
            ui.BannerLine = Img("Line", banner, sHairline, new Color(Accent.r, Accent.g, Accent.b, 0.9f), false);
            Place(ui.BannerLine.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -12f), new Vector2(520f, 2f));
            ui.BannerTitle = Txt("Title", banner, "Madness Chess", fTitle, 54f, TextColor, TextAlignmentOptions.Center);
            ui.BannerTitle.fontStyle = FontStyles.Bold;
            ui.BannerTitle.characterSpacing = 4f;
            Place(ui.BannerTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -26f), new Vector2(1100f, 74f));
            ui.BannerBody = Txt("Message", banner, "Walk the board. Keep your mind.", fWhisper, 27f, new Color(0.9f, 0.84f, 0.85f), TextAlignmentOptions.Center);
            Place(ui.BannerBody.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(980f, 40f));
        }

        // ---- the sanity wound (bottom centre)
        private static void BuildWound(MadnessUI ui, Transform hud)
        {
            var san = Node("Sanity", hud);
            Place(san, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f), new Vector2(640f, 160f));
            san.pivot = new Vector2(0.5f, 0f);
            ui.SanityPanel = san;
            Shadow("Shadow", san, new Vector2(0f, 64f), new Vector2(900f, 230f), 0.45f, new Vector2(0.5f, 0f));

            ui.SanityTier = Txt("Tier", san, "LUCID", fTitle, 19f, TextColor, TextAlignmentOptions.Center);
            ui.SanityTier.fontStyle = FontStyles.Bold;
            ui.SanityTier.characterSpacing = 34f;
            ui.SanityTier.textWrappingMode = TextWrappingModes.NoWrap;
            Place(ui.SanityTier.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -4f), new Vector2(360f, 26f));
            var l = Img("Ornament Left", san, sHairline, new Color(1f, 1f, 1f, 0.22f), false);
            Place(l.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-190f, -17f), new Vector2(110f, 2f));
            var r = Img("Ornament Right", san, sHairline, new Color(1f, 1f, 1f, 0.22f), false);
            Place(r.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(190f, -17f), new Vector2(110f, 2f));

            // 1024 x 200 sprites drawn at 600 x 117
            var wound = Node("Wound", san);
            Place(wound, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -32f), new Vector2(600f, 117f));
            wound.pivot = new Vector2(0.5f, 1f);
            ui.WoundGlow = Img("Glow", wound, sWoundGlow, new Color(0.9f, 0.05f, 0.08f, 0.1f), false);
            Stretch(ui.WoundGlow.rectTransform);
            ui.WoundTrack = Img("Scar", wound, sTrack, new Color(0.93f, 0.84f, 0.82f, 0.5f), false);
            Stretch(ui.WoundTrack.rectTransform);
            ui.WoundFrames = sWound;
            Sprite first = sWound != null && sWound.Length > 0 ? sWound[0] : null;
            ui.WoundA = Img("Cut", wound, first, ui.MeterCalm, false);
            Stretch(ui.WoundA.rectTransform);
            ui.WoundB = Img("Cut Opening", wound, first, new Color(ui.MeterCalm.r, ui.MeterCalm.g, ui.MeterCalm.b, 0f), false);
            Stretch(ui.WoundB.rectTransform);

            // drips run from the lower lip as the madness rises
            var drips = Node("Drips", wound);
            Stretch(drips);
            Vector2[] at = { new Vector2(-62f, -68f), new Vector2(18f, -64f), new Vector2(-128f, -66f) };
            float[] len = { 46f, 62f, 38f };
            ui.Drips = new Image[at.Length];
            for (int i = 0; i < at.Length; i++)
            {
                var d = Img("Drip " + (i + 1), drips, sDrip, ui.MeterCalm, false);
                Place(d.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), at[i], new Vector2(len[i] * 0.45f, len[i]));
                d.rectTransform.pivot = new Vector2(0.5f, 1f);
                d.type = Image.Type.Filled;
                d.fillMethod = Image.FillMethod.Vertical;
                d.fillOrigin = (int)Image.OriginVertical.Top;
                d.fillAmount = 0f;
                ui.Drips[i] = d;
            }

            Sprite ward = sItemIcons != null && sItemIcons.Length > 3 ? sItemIcons[3] : null;
            ui.WardMark = Img("Ward", san, ward, new Color(1f, 0.85f, 0.45f, 0f), false);
            ui.WardMark.preserveAspect = true;
            Place(ui.WardMark.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(-330f, -90f), new Vector2(34f, 34f));
            ui.WardMark.rectTransform.pivot = new Vector2(0.5f, 0.5f);
        }

        // ---- items (bottom right)
        private static void BuildItems(MadnessUI ui, Transform hud)
        {
            const float size = 82f, gap = 14f;
            var bar = Node("Items", hud);
            Place(bar, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-56f, 48f), new Vector2(size * 3f + gap * 2f, size));
            ui.ItemBar = bar.gameObject.AddComponent<CanvasGroup>();
            ui.ItemBar.alpha = 0f;
            ui.ItemSlots = new RectTransform[3];
            ui.ItemIcons = new Image[3];
            ui.ItemKeys = new TMP_Text[3];
            for (int i = 0; i < 3; i++)
            {
                var slot = Node("Slot " + (i + 1), bar);
                Place(slot, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(i * (size + gap) + size * 0.5f, size * 0.5f), new Vector2(size, size));
                slot.pivot = new Vector2(0.5f, 0.5f);
                var back = Img("Back", slot, sSlot, new Color(0.04f, 0.035f, 0.055f, 0.78f), true);
                back.pixelsPerUnitMultiplier = 2.4f;
                Stretch(back.rectTransform);
                var frame = Img("Frame", slot, sSlotFrame, new Color(1f, 1f, 1f, 0.16f), true);
                frame.pixelsPerUnitMultiplier = 2.4f;
                Stretch(frame.rectTransform);
                var icon = Img("Icon", slot, null, new Color(1f, 1f, 1f, 0f), false);
                icon.preserveAspect = true;
                Place(icon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -1f), new Vector2(52f, 52f));
                var key = Txt("Key", slot, (i + 1).ToString(), fBody, 13f, TextColor, TextAlignmentOptions.TopLeft);
                key.fontStyle = FontStyles.Bold;
                key.alpha = 0.3f;
                TopLeft(key.rectTransform, new Vector2(10f, -7f), new Vector2(20f, 18f));
                ui.ItemSlots[i] = slot;
                ui.ItemIcons[i] = icon;
                ui.ItemKeys[i] = key;
            }

            // "found an item" note, above the slots
            var note = Node("Item Note", bar);
            Place(note, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, 18f), new Vector2(460f, 76f));
            note.pivot = new Vector2(1f, 0f);
            ui.ItemNote = note.gameObject.AddComponent<CanvasGroup>();
            ui.ItemNote.alpha = 0f;
            Shadow("Shadow", note, new Vector2(-170f, -38f), new Vector2(620f, 180f), 0.6f, new Vector2(1f, 1f));
            ui.ItemNoteTitle = Txt("Name", note, "Smelling Salts", fTitle, 21f, TextColor, TextAlignmentOptions.TopRight);
            ui.ItemNoteTitle.fontStyle = FontStyles.Bold;
            ui.ItemNoteTitle.characterSpacing = 3f;
            Place(ui.ItemNoteTitle.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), Vector2.zero, new Vector2(460f, 28f));
            ui.ItemNoteBody = Txt("Description", note, "Your head clears.", fBody, 15f, new Color(0.82f, 0.8f, 0.82f, 0.9f), TextAlignmentOptions.TopRight);
            Place(ui.ItemNoteBody.rectTransform, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(0f, -30f), new Vector2(420f, 46f));
        }

        private static void BuildPause(MadnessUI ui, Transform root)
        {
            RectTransform card;
            ui.PausePanel = Modal("Pause Menu", root, 0.55f, new Vector2(620f, 680f), out card);
            var title = Txt("Title", card, "PAUSED", fTitle, 48f, TextColor, TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold;
            title.characterSpacing = 22f;
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(10f, -80f), new Vector2(560f, 60f));
            var sub = Txt("Subtitle", card, "MADNESS CHESS", fBody, 12f, MutedColor, TextAlignmentOptions.Center);
            sub.characterSpacing = 40f;
            Place(sub.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(8f, -144f), new Vector2(560f, 18f));
            var div = Img("Divider", card, sHairline, new Color(Accent.r, Accent.g, Accent.b, 0.85f), false);
            Place(div.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -180f), new Vector2(380f, 2f));

            var buttons = VerticalList("Buttons", card, new Vector2(0f, -206f), new Vector2(380f, 540f), 2f);
            ui.PauseButtons = buttons.gameObject;
            TMP_Text label;
            ui.ResumeButton = MakeButton("Resume", buttons, "Resume", true, 380f, 54f, out label);
            ui.RestartButton = MakeButton("Restart", buttons, "Restart", false, 380f, 50f, out label);
            ui.ModeButton = MakeButton("Mode", buttons, "Mode: vs Computer", false, 380f, 50f, out ui.ModeLabel);
            ui.ColorButton = MakeButton("Play As", buttons, "Play as: White", false, 380f, 50f, out ui.ColorLabel);
            ui.OptionsButton = MakeButton("Options", buttons, "Options", false, 380f, 50f, out label);
            ui.ControlsButton = MakeButton("Index", buttons, "Index", false, 380f, 50f, out label);
            ui.MenuButton = MakeButton("Main Menu", buttons, "Main menu", false, 380f, 50f, out label);
            ui.QuitButton = MakeButton("Quit", buttons, "Quit", false, 380f, 50f, out label);

            // The Index replaces the pause card while it is open (Esc or Back returns).
            var index = BuildIndex(ui.PausePanel.transform, 0.2f);
            ui.Index = index;
            ui.ControlsPanel = index.gameObject;
            ui.ControlsBackButton = index.CloseButton;
            // Options too.
            ui.Options = BuildOptions(ui.PausePanel.transform, 0.2f, true);
            ui.PauseButtons = card.gameObject;
        }

        // ------------------------------------------------------------------ the Index

        /// <summary>
        /// The Index screen (tabs: Controls, Madness, Items). Used by the pause menu and the main menu.
        /// Starts hidden; the owner's Index button opens it and wires its Back button.
        /// </summary>
        internal static IndexPanel BuildIndex(Transform parent, float dim)
        {
            var root = Stretch(Node("Index", parent));
            var panel = root.gameObject.AddComponent<IndexPanel>();
            panel.ItemIcons = sItemIcons;
            var shade = Img("Dim", root, null, new Color(0.01f, 0.005f, 0.015f, dim), false);
            shade.raycastTarget = true;
            Stretch(shade.rectTransform);
            var card = Panel("Card", root, CardColor, false);
            Place(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(1300f, 900f));

            var title = Txt("Title", card, "INDEX", fTitle, 40f, TextColor, TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold;
            title.characterSpacing = 24f;
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(10f, -92f), new Vector2(700f, 50f));

            // tabs
            var tabs = Node("Tabs", card);
            Place(tabs, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(720f, 50f));
            var h = tabs.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 12f;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            TMP_Text label;
            string[] names = { "Controls", "Madness", "Items" };
            panel.Tabs = new Button[names.Length];
            for (int i = 0; i < names.Length; i++) panel.Tabs[i] = MakeButton(names[i] + " Tab", tabs, names[i], false, 200f, 48f, out label, true);
            var line = Img("Line", card, sHairline, new Color(1f, 1f, 1f, 0.16f), false);
            Place(line.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -206f), new Vector2(980f, 2f));

            // pages
            var pages = Node("Pages", card);
            Place(pages, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -226f), new Vector2(1100f, 500f));
            pages.pivot = new Vector2(0.5f, 1f);
            panel.Pages = new GameObject[3];

            // Controls
            var controls = Stretch(Node("Controls", pages));
            var keys = Txt("Keys", controls, ControlsText(), fBody, 18f, TextColor, TextAlignmentOptions.TopLeft);
            keys.lineSpacing = 34f;
            Place(keys.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(600f, 490f));
            keys.rectTransform.pivot = new Vector2(0.5f, 1f);
            panel.Pages[0] = controls.gameObject;

            // Madness
            var madness = Stretch(Node("Madness", pages));
            var mIntro = Txt("Intro", madness, "The madness meter rises with every move, capture and check. The deeper it cuts, the more often these strike.",
                fWhisper, 20f, MutedColor, TextAlignmentOptions.Top);
            Place(mIntro.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(1000f, 30f));
            mIntro.rectTransform.pivot = new Vector2(0.5f, 1f);
            var mList = Node("List", madness);
            Place(mList, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -46f), new Vector2(1100f, 450f));
            mList.pivot = new Vector2(0.5f, 1f);
            var grid = mList.gameObject.AddComponent<GridLayoutGroup>();
            grid.cellSize = new Vector2(350f, 84f);
            grid.spacing = new Vector2(24f, 4f);
            grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = 3;
            grid.childAlignment = TextAnchor.UpperCenter;
            panel.MadnessList = mList;
            var mRow = Node("Row Template", mList);
            var mTitle = Txt("Title", mRow, "Identity Crisis", fTitle, 18f, TextColor, TextAlignmentOptions.TopLeft);
            mTitle.fontStyle = FontStyles.Bold;
            mTitle.textWrappingMode = TextWrappingModes.NoWrap;
            TopLeft(mTitle.rectTransform, Vector2.zero, new Vector2(250f, 24f));
            var mTier = Txt("Tier", mRow, "UNEASY", fBody, 10f, new Color(0.95f, 0.36f, 0.4f, 0.9f), TextAlignmentOptions.TopRight);
            mTier.fontStyle = FontStyles.Bold;
            mTier.characterSpacing = 18f;
            mTier.textWrappingMode = TextWrappingModes.NoWrap;
            mTier.rectTransform.anchorMin = mTier.rectTransform.anchorMax = mTier.rectTransform.pivot = new Vector2(1f, 1f);
            mTier.rectTransform.anchoredPosition = new Vector2(0f, -4f);
            mTier.rectTransform.sizeDelta = new Vector2(110f, 16f);
            var mText = Txt("Text", mRow, "Two pieces of the same side swap places.", fBody, 14f, new Color(0.8f, 0.78f, 0.8f, 0.9f), TextAlignmentOptions.TopLeft);
            mText.lineSpacing = -4f;
            TopLeft(mText.rectTransform, new Vector2(0f, -27f), new Vector2(350f, 56f));
            mRow.gameObject.SetActive(false);
            panel.MadnessRowTemplate = mRow.gameObject;
            panel.Pages[1] = madness.gameObject;

            // Items
            var items = Stretch(Node("Items", pages));
            var iIntro = Txt("Intro", items, "Capturing a piece may leave something behind. Press 1, 2 or 3 on your turn to use it; it does not end your turn.",
                fWhisper, 20f, MutedColor, TextAlignmentOptions.Top);
            Place(iIntro.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, 0f), new Vector2(1000f, 30f));
            iIntro.rectTransform.pivot = new Vector2(0.5f, 1f);
            var iList = VerticalList("List", items, new Vector2(0f, -56f), new Vector2(760f, 440f), 10f);
            iList.GetComponent<VerticalLayoutGroup>().childForceExpandWidth = true;
            panel.ItemList = iList;
            var iRow = Node("Row Template", iList);
            iRow.gameObject.AddComponent<LayoutElement>().preferredHeight = 74f;
            var slot = Img("Slot", iRow, sSlot, new Color(0.05f, 0.045f, 0.07f, 0.8f), true);
            slot.pixelsPerUnitMultiplier = 2.4f;
            Place(slot.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0f), new Vector2(68f, 68f));
            slot.rectTransform.pivot = new Vector2(0f, 0.5f);
            var icon = Img("Icon", iRow, null, Color.white, false);
            icon.preserveAspect = true;
            Place(icon.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(11f, 0f), new Vector2(46f, 46f));
            icon.rectTransform.pivot = new Vector2(0f, 0.5f);
            var iName = Txt("Name", iRow, "Smelling Salts", fTitle, 20f, TextColor, TextAlignmentOptions.TopLeft);
            iName.fontStyle = FontStyles.Bold;
            iName.textWrappingMode = TextWrappingModes.NoWrap;
            Place(iName.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(90f, -8f), new Vector2(660f, 26f));
            var iText = Txt("Text", iRow, "Your head clears.", fBody, 15f, new Color(0.8f, 0.78f, 0.8f, 0.9f), TextAlignmentOptions.TopLeft);
            Place(iText.rectTransform, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(90f, -36f), new Vector2(660f, 40f));
            iRow.gameObject.SetActive(false);
            panel.ItemRowTemplate = iRow.gameObject;
            panel.Pages[2] = items.gameObject;

            // back
            var back = MakeButton("Back", card, "Back", true, 200f, 50f, out label, true);
            var brt = (RectTransform)back.transform;
            Place(brt, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 86f), new Vector2(200f, 50f));
            panel.CloseButton = back;

            controls.gameObject.SetActive(true);
            madness.gameObject.SetActive(false);
            items.gameObject.SetActive(false);
            root.gameObject.SetActive(false);
            return panel;
        }

        // ------------------------------------------------------------------ Options

        /// <summary>
        /// The Options screen (difficulty, madness, camera motion, master/ambience/effects volume). Used by the pause
        /// menu (<paramref name="inGame"/> on: changes apply to the running match) and the main menu. Starts hidden;
        /// the owner's Options button opens it and wires its Back button.
        /// </summary>
        internal static OptionsPanel BuildOptions(Transform parent, float dim, bool inGame)
        {
            var root = Stretch(Node("Options", parent));
            var panel = root.gameObject.AddComponent<OptionsPanel>();
            panel.InGame = inGame;
            var shade = Img("Dim", root, null, new Color(0.01f, 0.005f, 0.015f, dim), false);
            shade.raycastTarget = true;
            Stretch(shade.rectTransform);
            var card = Panel("Card", root, CardColor, false);
            Place(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(980f, 860f));

            var title = Txt("Title", card, "OPTIONS", fTitle, 40f, TextColor, TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold;
            title.characterSpacing = 24f;
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(10f, -92f), new Vector2(700f, 50f));
            var line = Img("Line", card, sHairline, new Color(Accent.r, Accent.g, Accent.b, 0.85f), false);
            Place(line.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(380f, 2f));

            var content = Node("Content", card);
            Place(content, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(640f, 860f));

            Eyebrow("Game Heading", content, "GAME", new Vector2(0f, -182f), 300f);
            panel.DifficultyButton = OptionRow("Difficulty", content, "Difficulty", "Normal", -206f, out panel.DifficultyValue);
            panel.MadnessButton = OptionRow("Madness", content, "Madness", "On", -260f, out panel.MadnessValue);
            panel.CameraButton = OptionRow("Camera Motion", content, "Camera motion", "Full", -314f, out panel.CameraValue);
            var note = Txt("Note", content, "Difficulty only matters against the computer. Camera motion tones down the tilt, sway and shake that madness brings.",
                fWhisper, 17f, MutedColor, TextAlignmentOptions.TopLeft);
            TopLeft(note.rectTransform, new Vector2(0f, -374f), new Vector2(640f, 50f));

            Eyebrow("Audio Heading", content, "AUDIO", new Vector2(0f, -450f), 300f);
            panel.MasterSlider = SliderRow("Master", content, "Master volume", -474f, out panel.MasterValue);
            panel.AmbienceSlider = SliderRow("Ambience", content, "Ambience", -528f, out panel.AmbienceValue);
            panel.EffectsSlider = SliderRow("Effects", content, "Effects", -582f, out panel.EffectsValue);

            TMP_Text label;
            var back = MakeButton("Back", card, "Back", true, 200f, 50f, out label, true);
            Place((RectTransform)back.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 96f), new Vector2(200f, 50f));
            panel.CloseButton = back;

            root.gameObject.SetActive(false);
            return panel;
        }

        /// <summary>A label on the left and a clickable value on the right that cycles through choices.</summary>
        private static Button OptionRow(string name, Transform parent, string text, string value, float y, out TMP_Text valueLabel)
        {
            var t = Txt(name + " Label", parent, text, fTitle, 21f, new Color(0.86f, 0.83f, 0.82f, 0.85f), TextAlignmentOptions.MidlineLeft);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            TopLeft(t.rectTransform, new Vector2(0f, y), new Vector2(380f, 50f));
            var b = MakeButton(name, parent, value, false, 240f, 50f, out valueLabel, true);
            TopLeft((RectTransform)b.transform, new Vector2(400f, y), new Vector2(240f, 50f));
            var left = Txt("Arrow Left", b.transform, "\u2039", fBody, 24f, new Color(1f, 1f, 1f, 0.35f), TextAlignmentOptions.Center);
            Place(left.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 2f), new Vector2(24f, 40f));
            var right = Txt("Arrow Right", b.transform, "\u203A", fBody, 24f, new Color(1f, 1f, 1f, 0.35f), TextAlignmentOptions.Center);
            Place(right.rectTransform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-18f, 2f), new Vector2(24f, 40f));
            left.rectTransform.pivot = right.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            return b;
        }

        /// <summary>A label, a thin slider (0 to 1) and its value as a percentage.</summary>
        private static Slider SliderRow(string name, Transform parent, string text, float y, out TMP_Text valueLabel)
        {
            var t = Txt(name + " Label", parent, text, fTitle, 21f, new Color(0.86f, 0.83f, 0.82f, 0.85f), TextAlignmentOptions.MidlineLeft);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            TopLeft(t.rectTransform, new Vector2(0f, y), new Vector2(300f, 50f));
            var s = MakeSlider(name + " Slider", parent, new Vector2(300f, y - 10f), 250f);
            valueLabel = Txt(name + " Value", parent, "100%", fBody, 16f, MutedColor, TextAlignmentOptions.MidlineRight);
            valueLabel.textWrappingMode = TextWrappingModes.NoWrap;
            TopLeft(valueLabel.rectTransform, new Vector2(560f, y), new Vector2(80f, 50f));
            return s;
        }

        internal static Slider MakeSlider(string name, Transform parent, Vector2 pos, float width)
        {
            var hit = Img(name, parent, null, new Color(0f, 0f, 0f, 0f), false);
            hit.raycastTarget = true;
            var root = hit.rectTransform;
            TopLeft(root, pos, new Vector2(width, 30f));
            var track = Img("Track", root, null, new Color(1f, 1f, 1f, 0.14f), false);
            Place(track.rectTransform, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(0f, 4f));
            var fillArea = Node("Fill Area", root);
            Place(fillArea, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(-18f, 4f));
            var fill = Img("Fill", fillArea, null, Accent, false);
            fill.rectTransform.anchorMin = Vector2.zero;
            fill.rectTransform.anchorMax = new Vector2(1f, 1f);
            fill.rectTransform.offsetMin = fill.rectTransform.offsetMax = Vector2.zero;
            var handleArea = Stretch(Node("Handle Slide Area", root));
            handleArea.offsetMin = new Vector2(9f, 0f);
            handleArea.offsetMax = new Vector2(-9f, 0f);
            var knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
            var handle = Img("Handle", handleArea, knob, TextColor, false);
            handle.raycastTarget = true;
            var hr = handle.rectTransform;
            hr.anchorMin = new Vector2(0f, 0.5f);
            hr.anchorMax = new Vector2(0f, 0.5f);
            hr.pivot = new Vector2(0.5f, 0.5f);
            hr.anchoredPosition = Vector2.zero;
            hr.sizeDelta = new Vector2(18f, 18f);
            var s = root.gameObject.AddComponent<Slider>();
            s.fillRect = fill.rectTransform;
            s.handleRect = hr;
            s.targetGraphic = handle;
            s.direction = Slider.Direction.LeftToRight;
            s.transition = Selectable.Transition.None;
            s.navigation = new Navigation { mode = Navigation.Mode.None };
            s.minValue = 0f;
            s.maxValue = 1f;
            s.value = 1f;
            return s;
        }

        internal static string ControlsText()
        {
            string[,] rows =
            {
                { "Walk", "W A S D / arrows" }, { "Run", "Shift" }, { "Look", "Mouse" },
                { "Select / move", "Left click" }, { "Cancel", "Right click" }, { "See through a piece", "F" },
                { "Overview", "Tab" }, { "Use an item", "1  2  3" }, { "Move list", "L" }, { "Key hints", "H" },
                { "Pause", "Esc" }, { "Promote", "1  2  3  4" }, { "Restart (game over)", "R" }
            };
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < rows.GetLength(0); i++)
                sb.Append("<color=#A39FA8>").Append(rows[i, 0]).Append("</color><pos=58%><b>").Append(rows[i, 1]).Append("</b>\n");
            return sb.ToString();
        }

        private static void BuildPromotion(MadnessUI ui, Transform root)
        {
            RectTransform card;
            ui.PromotionPanel = Modal("Promotion", root, 0.35f, new Vector2(900f, 360f), out card);
            var title = Txt("Title", card, "Promote your pawn", fTitle, 32f, TextColor, TextAlignmentOptions.Center);
            title.fontStyle = FontStyles.Bold;
            title.characterSpacing = 3f;
            Place(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -56f), new Vector2(760f, 46f));
            var hint = Txt("Hint", card, "click a piece or press 1 - 4", fWhisper, 20f, MutedColor, TextAlignmentOptions.Center);
            Place(hint.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(760f, 28f));

            var row = Node("Choices", card);
            Place(row, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -150f), new Vector2(760f, 150f));
            row.pivot = new Vector2(0.5f, 1f);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 18f;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            ui.PromoQueen = MakeCardButton("Queen", row, "Queen", "1", 170f, 140f);
            ui.PromoRook = MakeCardButton("Rook", row, "Rook", "2", 170f, 140f);
            ui.PromoBishop = MakeCardButton("Bishop", row, "Bishop", "3", 170f, 140f);
            ui.PromoKnight = MakeCardButton("Knight", row, "Knight", "4", 170f, 140f);
        }

        private static void BuildGameOver(MadnessUI ui, Transform root)
        {
            RectTransform card;
            ui.GameOverPanel = Modal("Game Over", root, 0.6f, new Vector2(900f, 480f), out card);
            var eyebrow = Txt("Label", card, "GAME OVER", fBody, 12f, MutedColor, TextAlignmentOptions.Center);
            eyebrow.characterSpacing = 40f;
            eyebrow.fontStyle = FontStyles.Bold;
            Place(eyebrow.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(8f, -70f), new Vector2(600f, 18f));
            ui.GameOverTitle = Txt("Title", card, "Checkmate", fTitle, 76f, TextColor, TextAlignmentOptions.Center);
            ui.GameOverTitle.fontStyle = FontStyles.Bold;
            ui.GameOverTitle.characterSpacing = 4f;
            Place(ui.GameOverTitle.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -96f), new Vector2(820f, 96f));
            var div = Img("Divider", card, sHairline, new Color(Accent.r, Accent.g, Accent.b, 0.85f), false);
            Place(div.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -206f), new Vector2(380f, 2f));
            ui.GameOverReason = Txt("Reason", card, "Checkmate", fBody, 19f, MutedColor, TextAlignmentOptions.Top);
            Place(ui.GameOverReason.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -226f), new Vector2(720f, 60f));

            var row = Node("Buttons", card);
            Place(row, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(660f, 54f));
            row.pivot = new Vector2(0.5f, 0f);
            var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 10f;
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            TMP_Text label;
            ui.RematchButton = MakeButton("Rematch", row, "Rematch", true, 210f, 54f, out label, true);
            ui.GameOverMenuButton = MakeButton("Main Menu", row, "Main menu", false, 210f, 54f, out label, true);
            ui.GameOverQuitButton = MakeButton("Quit", row, "Quit", false, 210f, 54f, out label, true);
        }

        // ------------------------------------------------------------------ pieces of UI

        internal static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        internal static RectTransform Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
            return rt;
        }

        internal static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = anchorMin == anchorMax ? anchorMin : new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        internal static void TopLeft(RectTransform rt, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        internal static Image Img(string name, Transform parent, Sprite sprite, Color color, bool sliced)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var img = go.GetComponent<Image>();
            img.sprite = sprite;
            img.color = color;
            img.raycastTarget = false;
            if (sliced && sprite != null) img.type = Image.Type.Sliced;
            return img;
        }

        /// <summary>A soft-edged dark panel (no hard box). Older layouts used a rounded box with an outline.</summary>
        internal static RectTransform Panel(string name, Transform parent, Color color, bool outline)
        {
            var img = Img(name, parent, sSoft != null ? sSoft : sPanel, color, true);
            if (sSoft == null && outline)
            {
                var o = Img("Outline", img.transform, sOutline, OutlineColor, true);
                Stretch(o.rectTransform);
            }
            return img.rectTransform;
        }

        internal static TextMeshProUGUI Txt(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color, TextAlignmentOptions align)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var t = go.GetComponent<TextMeshProUGUI>();
            if (font != null) t.font = font;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.Normal;
            t.richText = true;
            t.raycastTarget = false;
            return t;
        }

        internal static TextMeshProUGUI Eyebrow(string name, Transform parent, string text, Vector2 pos, float width, bool centered = false)
        {
            var t = Txt(name, parent, text, fBody, 13f, MutedColor, centered ? TextAlignmentOptions.Center : TextAlignmentOptions.TopLeft);
            t.characterSpacing = 18f;
            t.fontStyle = FontStyles.Bold;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            if (centered) Place(t.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), pos, new Vector2(400f, 20f));
            else TopLeft(t.rectTransform, pos, new Vector2(width, 20f));
            return t;
        }

        /// <summary>Text on a soft shadow that grows to fit (kept for older layouts and your own additions).</summary>
        internal static RectTransform Badge(string name, Transform parent, string text, float size, out TMP_Text label)
        {
            var bg = Img(name, parent, sSmoke != null ? sSmoke : sPill, new Color(0f, 0f, 0f, 0.55f), sSmoke == null);
            var h = bg.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.padding = new RectOffset(40, 40, 16, 16);
            h.childAlignment = TextAnchor.MiddleCenter;
            h.childControlWidth = h.childControlHeight = true;
            h.childForceExpandWidth = h.childForceExpandHeight = false;
            var fit = bg.gameObject.AddComponent<ContentSizeFitter>();
            fit.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
            fit.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            var t = Txt("Text", bg.transform, text, fBody, size, TextColor, TextAlignmentOptions.Center);
            t.textWrappingMode = TextWrappingModes.NoWrap;
            label = t;
            return bg.rectTransform;
        }

        /// <summary>Full-screen dim + vignette, with a soft-edged card in the middle (the "Card" child).</summary>
        internal static CanvasGroup Modal(string name, Transform root, float dim, Vector2 cardSize, out RectTransform card)
        {
            var panel = Stretch(Node(name, root));
            var g = panel.gameObject.AddComponent<CanvasGroup>();
            g.alpha = 0f;
            g.interactable = false;
            g.blocksRaycasts = false;
            var shade = Img("Dim", panel, null, new Color(0.01f, 0.005f, 0.015f, dim), false);
            shade.raycastTarget = true;
            Stretch(shade.rectTransform);
            var vig = Img("Vignette", panel, sVignette, new Color(0f, 0f, 0f, 0.8f), false);
            Stretch(vig.rectTransform);
            card = Panel("Card", panel, CardColor, false);
            Place(card, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, cardSize + new Vector2(120f, 120f));
            return g;
        }

        internal static RectTransform VerticalList(string name, Transform parent, Vector2 pos, Vector2 size, float spacing)
        {
            var rt = Node(name, parent);
            Place(rt, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), pos, size);
            rt.pivot = new Vector2(0.5f, 1f);
            var v = rt.gameObject.AddComponent<VerticalLayoutGroup>();
            v.spacing = spacing;
            v.childAlignment = TextAnchor.UpperCenter;
            v.childControlWidth = v.childControlHeight = true;
            v.childForceExpandWidth = true;
            v.childForceExpandHeight = false;
            return rt;
        }

        /// <summary>
        /// A text button: no box, the label brightens and slides on hover while a red cut mark draws in and a soft
        /// band fades in behind (see UIButtonFX on the button). <paramref name="centered"/> puts the mark under the label.
        /// </summary>
        internal static Button MakeButton(string name, Transform parent, string text, bool primary, float width, float height, out TMP_Text label, bool centered = false)
        {
            var hit = Img(name, parent, null, new Color(0f, 0f, 0f, 0f), false);
            hit.raycastTarget = true;
            var go = hit.gameObject;
            var b = go.AddComponent<Button>();
            b.targetGraphic = hit;
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;
            ((RectTransform)go.transform).sizeDelta = new Vector2(width, height);

            var band = Img("Hover Band", go.transform, centered ? sSmoke : sBand, new Color(BandColor.r, BandColor.g, BandColor.b, 0f), false);
            Stretch(band.rectTransform);
            if (centered) band.rectTransform.offsetMin = new Vector2(-20f, -10f);
            if (centered) band.rectTransform.offsetMax = new Vector2(20f, 10f);

            var mark = Img("Cut Mark", go.transform, sCut, Accent, false);
            if (centered)
            {
                Place(mark.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(70f, 6f));
                mark.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            }
            else
            {
                Place(mark.rectTransform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(4f, 0f), new Vector2(26f, 7f));
                mark.rectTransform.pivot = new Vector2(0f, 0.5f);
            }
            mark.rectTransform.localScale = new Vector3(0f, 1f, 1f);

            var t = Txt("Label", go.transform, text, fTitle, primary ? 23f : 21f, TextColor, centered ? TextAlignmentOptions.Center : TextAlignmentOptions.MidlineLeft);
            t.fontStyle = primary ? FontStyles.Bold : FontStyles.Normal;
            t.characterSpacing = 3f;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            Stretch(t.rectTransform);
            if (!centered) t.rectTransform.offsetMin = new Vector2(42f, 0f);
            label = t;

            var fx = go.AddComponent<UIButtonFX>();
            fx.Label = t;
            fx.Marker = mark.rectTransform;
            fx.Band = band;
            fx.BandAlpha = centered ? 0.3f : 0.38f;
            fx.Slide = centered ? 0f : 10f;
            fx.LabelNormal = primary ? new Color(0.97f, 0.95f, 0.93f, 0.95f) : new Color(0.86f, 0.83f, 0.82f, 0.72f);
            fx.LabelHover = Color.white;
            t.color = fx.LabelNormal;
            return b;
        }

        /// <summary>A soft card button (promotion choices): title, key hint, red frame on hover.</summary>
        internal static Button MakeCardButton(string name, Transform parent, string text, string key, float width, float height)
        {
            var back = Img(name, parent, sSlot, new Color(0.06f, 0.05f, 0.08f, 0.92f), true);
            back.pixelsPerUnitMultiplier = 1.6f;
            back.raycastTarget = true;
            var go = back.gameObject;
            var b = go.AddComponent<Button>();
            b.targetGraphic = back;
            b.transition = Selectable.Transition.None;
            b.navigation = new Navigation { mode = Navigation.Mode.None };
            var le = go.AddComponent<LayoutElement>();
            le.preferredWidth = width;
            le.preferredHeight = height;
            var frame = Img("Frame", go.transform, sSlotFrame, new Color(1f, 1f, 1f, 0.12f), true);
            frame.pixelsPerUnitMultiplier = 1.6f;
            Stretch(frame.rectTransform);
            var glow = Img("Hover Frame", go.transform, sSlotFrame, new Color(Accent.r, Accent.g, Accent.b, 0f), true);
            glow.pixelsPerUnitMultiplier = 1.6f;
            Stretch(glow.rectTransform);
            var t = Txt("Label", go.transform, text, fTitle, 26f, TextColor, TextAlignmentOptions.Center);
            t.fontStyle = FontStyles.Bold;
            Place(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 10f), new Vector2(width, 40f));
            var k = Txt("Key", go.transform, key, fBody, 13f, MutedColor, TextAlignmentOptions.Center);
            k.fontStyle = FontStyles.Bold;
            k.characterSpacing = 10f;
            Place(k.rectTransform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 22f), new Vector2(width, 20f));
            var fx = go.AddComponent<UIButtonFX>();
            fx.HoverScale = 1.04f;
            fx.Label = t;
            fx.Slide = 0f;
            fx.Band = glow;
            fx.BandAlpha = 0.9f;
            fx.LabelNormal = new Color(0.9f, 0.88f, 0.86f, 0.9f);
            fx.LabelHover = Color.white;
            t.color = fx.LabelNormal;
            return b;
        }

        internal static void SetLayerRecursive(GameObject go, int layer)
        {
            go.layer = layer;
            foreach (Transform c in go.transform) SetLayerRecursive(c.gameObject, layer);
        }

        internal static void EnsureEventSystem()
        {
            if (Object.FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            Undo.RegisterCreatedObjectUndo(go, "Add EventSystem");
#if ENABLE_INPUT_SYSTEM
            var module = go.AddComponent<InputSystemUIInputModule>();
            module.AssignDefaultActions();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }

        // ------------------------------------------------------------------ camera shots

        private static readonly HashSet<string> VisualOnlyEvents = new HashSet<string> { "blackout", "vertigo", "hallucination", "whispers", "frenzy" };

        /// <summary>Makes "Madness Camera Shots" with one shot per madness event. Keeps shots that already exist.</summary>
        public static int BuildCameraShots(GameBootstrap boot)
        {
            var dir = boot.GetComponent<MadnessCameraDirector>();
            if (dir == null) dir = Undo.AddComponent<MadnessCameraDirector>(boot.gameObject);
            Transform board = boot.transform.Find("Board");
            if (board != null && board.GetComponent<PieceAnimationSettings>() == null) Undo.AddComponent<PieceAnimationSettings>(board.gameObject);

            Transform root = boot.transform.Find(ShotsName);
            if (root == null)
            {
                root = new GameObject(ShotsName).transform;
                Undo.RegisterCreatedObjectUndo(root.gameObject, "Add Camera Shots");
                root.SetParent(boot.transform, false);
            }
            dir.ShotsRoot = root;
            EditorUtility.SetDirty(dir);

            var have = new HashSet<string>();
            foreach (var s in root.GetComponentsInChildren<MadnessCameraShot>(true)) have.Add(s.EventId);

            float square = boot.SquareSize;
            Vector3 centre = board != null ? board.position : boot.transform.position;
            List<MadnessEvent> events = MadnessLibrary.CreateDefault();
            int added = 0;
            for (int i = 0; i < events.Count; i++)
            {
                MadnessEvent ev = events[i];
                if (have.Contains(ev.Id)) continue;
                var go = new GameObject("Shot - " + ev.Title);
                Undo.RegisterCreatedObjectUndo(go, "Add Camera Shot");
                go.transform.SetParent(root, false);
                // A starting pose around the board (only used when Mode = Use This Object).
                float angle = i * Mathf.PI * 2f / events.Count;
                Vector3 pos = centre + new Vector3(Mathf.Sin(angle), 0f, -Mathf.Cos(angle)) * square * 6.5f + Vector3.up * square * 4.5f;
                go.transform.position = pos;
                go.transform.rotation = Quaternion.LookRotation(centre - pos);
                var shot = go.AddComponent<MadnessCameraShot>();
                shot.EventId = ev.Id;
                shot.Mode = VisualOnlyEvents.Contains(ev.Id) ? ShotMode.Off : ShotMode.AutoFrame;
                shot.FieldOfView = 55f;
                shot.HoldSeconds = 0.9f;
                added++;
            }
            return added;
        }

        // ------------------------------------------------------------------ helpers

        internal static void Save(Scene scene)
        {
            EditorSceneManager.MarkSceneDirty(scene);
            if (!string.IsNullOrEmpty(scene.path)) EditorSceneManager.SaveScene(scene);
        }
    }
}
