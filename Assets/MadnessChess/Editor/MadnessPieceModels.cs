using System.Collections.Generic;
using System.IO;
using System.Linq;
using MadnessChess.Core;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace MadnessChess.EditorTools
{
    /// <summary>
    /// Tools > Madness Chess > Use Detailed Piece Models: puts the turned (Staunton-style) meshes from
    /// Models/Pieces into the 12 piece prefabs, then rebuilds the scene pieces.
    /// Each prefab gets a "Body" (White/Black Piece material) and, where the piece has one, an "Accent"
    /// (glowing Accent material). Tools > Madness Chess > Recreate Piece Prefabs goes back to the simple shapes.
    /// </summary>
    public static class MadnessPieceModels
    {
        private const string ModelDir = "Assets/MadnessChess/Models/Pieces";
        /// <summary>The editable source: one Blender file with every piece. Falls back to the OBJ files without it.</summary>
        public const string BlendPath = ModelDir + "/Chess Pieces.blend";
        private const string GameScenePath = "Assets/MadnessChess/Scenes/MadnessChess.unity";
        // Unity imports Blender's front (-Y, the Front view) as -Z. Pieces face +Z in the game, so turn them around.
        private static readonly Quaternion FromBlender = Quaternion.Euler(0f, 180f, 0f);
        private const string PieceDir = "Assets/MadnessChess/Prefabs/Pieces";

        // Height of each Body mesh in metres (used to check the importer's scale).
        private static readonly Dictionary<PieceType, float> BodyHeight = new Dictionary<PieceType, float>
        {
            { PieceType.Pawn, 1.75f }, { PieceType.Knight, 2.388f }, { PieceType.Bishop, 2.584f },
            { PieceType.Rook, 2.2f }, { PieceType.Queen, 2.76f }, { PieceType.King, 2.92f }
        };

        private static readonly PieceType[] Types =
        {
            PieceType.Pawn, PieceType.Knight, PieceType.Bishop, PieceType.Rook, PieceType.Queen, PieceType.King
        };

        [MenuItem("Tools/Madness Chess/Use Detailed Piece Models", priority = 22)]
        public static void UseDetailedModels()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Madness Chess", "Stop Play mode first.", "OK");
                return;
            }
            var boot = Object.FindAnyObjectByType<GameBootstrap>();
            if (boot == null && File.Exists(GameScenePath) && EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                EditorSceneManager.OpenScene(GameScenePath, OpenSceneMode.Single);
                boot = Object.FindAnyObjectByType<GameBootstrap>();
            }
            if (boot == null)
            {
                EditorUtility.DisplayDialog("Madness Chess", "Open the Madness Chess scene first (no GameBootstrap found).", "OK");
                return;
            }
            if (boot.WhitePieceMaterial == null || boot.BlackPieceMaterial == null || boot.AccentMaterial == null)
            {
                EditorUtility.DisplayDialog("Madness Chess", "Run Build Editable Board first so the piece materials exist.", "OK");
                return;
            }

            int done = 0;
            var factory = new PieceFactory { Scale = 1f };
            bool fromBlend = PrepareBlend();
            foreach (var t in Types)
            {
                Mesh body = fromBlend ? BlendMesh(t + " Body") : LoadMesh(t, "Body");
                if (body == null) { Debug.LogWarning("[Madness Chess] Missing the " + t + " Body mesh."); continue; }
                Mesh accent = fromBlend ? BlendMesh(t + " Accent") : LoadMesh(t, "Accent");

                string whitePath = PieceDir + "/White " + t + ".prefab";
                if (AssetDatabase.LoadAssetAtPath<GameObject>(whitePath) == null)
                {
                    Debug.LogWarning("[Madness Chess] " + whitePath + " not found. Run Build Editable Board first.");
                    continue;
                }
                GameObject root = PrefabUtility.LoadPrefabContents(whitePath);
                // Remove the old shapes, keep the Eye.
                var pm = root.GetComponent<PieceModel>();
                var kill = new List<GameObject>();
                foreach (Transform c in root.transform)
                    if (pm == null || c != pm.Eye) kill.Add(c.gameObject);
                foreach (var g in kill) Object.DestroyImmediate(g);

                if (fromBlend)
                {
                    // Keep each part's rotation and scale from the import, so it stands the way it does in Blender.
                    Pose bp, ap; Vector3 bs, as_;
                    BlendPose(t + " Body", t, out bp, out bs);
                    AddPart(root.transform, "Body", body, boot.WhitePieceMaterial, true, bp, bs);
                    if (accent != null && BlendPose(t + " Accent", t, out ap, out as_))
                        AddPart(root.transform, "Accent", accent, boot.AccentMaterial, false, ap, as_);
                }
                else
                {
                    AddPart(root.transform, "Body", body, boot.WhitePieceMaterial, true);
                    if (accent != null) AddPart(root.transform, "Accent", accent, boot.AccentMaterial, false);
                }

                if (pm != null)
                {
                    if (pm.Eye == null)
                    {
                        pm.Eye = new GameObject("Eye").transform;
                        pm.Eye.SetParent(root.transform, false);
                    }
                    Vector3 eye;
                    pm.Eye.localPosition = fromBlend && BlendEye(t, out eye) ? eye : new Vector3(0f, factory.EyeHeight(t), 0.12f);
                }
                PrefabUtility.SaveAsPrefabAsset(root, whitePath);
                PrefabUtility.UnloadPrefabContents(root);
                done++;
            }

            // Black prefabs are variants of the white ones: give them the black material again.
            MadnessChessMenu.RecolorBlackPieces();
            AssetDatabase.SaveAssets();

            // Rebuild the 32 scene pieces from the updated prefabs.
            MadnessChessMenu.RebuildBoard(boot);
            Debug.Log("[Madness Chess] " + done + " piece prefabs now use the detailed models" + (fromBlend ? " from " + BlendPath + ". Edit them in Blender (Tools > Madness Chess > Open Pieces in Blender) and save." : " (OBJ files)."));
        }

        [MenuItem("Tools/Madness Chess/Open Pieces in Blender", priority = 23)]
        public static void OpenInBlender()
        {
            var asset = AssetDatabase.LoadMainAssetAtPath(BlendPath);
            if (asset == null)
            {
                EditorUtility.DisplayDialog("Madness Chess", BlendPath + " was not found.", "OK");
                return;
            }
            AssetDatabase.OpenAsset(asset);
        }

        // ------------------------------------------------------------------ Blender file

        /// <summary>Sets the import options for the .blend file. False if it is missing or Unity could not read it.</summary>
        private static bool PrepareBlend()
        {
            if (!File.Exists(BlendPath)) return false;
            var imp = AssetImporter.GetAtPath(BlendPath) as ModelImporter;
            if (imp == null)
            {
                Debug.LogWarning("[Madness Chess] Unity could not read " + BlendPath + ". Is Blender installed and set to open .blend files? Using the OBJ files instead.");
                return false;
            }
            bool changed = false;
            if (!imp.bakeAxisConversion) { imp.bakeAxisConversion = true; changed = true; }
            if (imp.importNormals != ModelImporterNormals.Import) { imp.importNormals = ModelImporterNormals.Import; changed = true; }
            if (imp.materialImportMode != ModelImporterMaterialImportMode.None) { imp.materialImportMode = ModelImporterMaterialImportMode.None; changed = true; }
            if (imp.meshCompression != ModelImporterMeshCompression.Off) { imp.meshCompression = ModelImporterMeshCompression.Off; changed = true; }
            if (imp.importAnimation) { imp.importAnimation = false; changed = true; }
            if (imp.importCameras) { imp.importCameras = false; changed = true; }
            if (imp.importLights) { imp.importLights = false; changed = true; }
            if (imp.addCollider) { imp.addCollider = false; changed = true; }
            if (changed) imp.SaveAndReimport();

            Mesh pawn = BlendMesh("Pawn Body");
            if (pawn == null)
            {
                Debug.LogWarning("[Madness Chess] No 'Pawn Body' mesh in " + BlendPath + " (meshes: " + string.Join(", ", AllBlendMeshes().Select(m => m.name)) + "). Using the OBJ files.");
                return false;
            }
            // Fix unit mix-ups only (x100 or x0.01); a deliberately taller or shorter pawn is left alone.
            // (The mesh may still be in Blender's axes here, so use its largest side: a pawn's height.)
            float h = Mathf.Max(pawn.bounds.size.x, Mathf.Max(pawn.bounds.size.y, pawn.bounds.size.z));
            if (h > 0.0001f && (h < BodyHeight[PieceType.Pawn] * 0.3f || h > BodyHeight[PieceType.Pawn] * 3f))
            {
                float pow = Mathf.Pow(10f, Mathf.Round(Mathf.Log10(BodyHeight[PieceType.Pawn] / h)));
                imp.globalScale *= pow;
                imp.SaveAndReimport();
                pawn = BlendMesh("Pawn Body");
            }
            return true;
        }

        private static IEnumerable<Mesh> AllBlendMeshes()
        {
            return AssetDatabase.LoadAllAssetsAtPath(BlendPath).OfType<Mesh>();
        }

        private static Mesh BlendMesh(string name)
        {
            var all = AllBlendMeshes().ToList();
            return all.FirstOrDefault(m => m.name == name) ?? all.FirstOrDefault(m => m.name.StartsWith(name));
        }

        private static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t)
            {
                var r = FindDeep(c, name);
                if (r != null) return r;
            }
            return null;
        }

        /// <summary>The '<Piece> Eye' marker's position relative to its body, from the Blender file.</summary>
        private static bool BlendEye(PieceType t, out Vector3 eye)
        {
            eye = Vector3.zero;
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(BlendPath);
            if (root == null) return false;
            Transform body = FindDeep(root.transform, t + " Body");
            Transform e = FindDeep(root.transform, t + " Eye");
            if (body == null || e == null) return false;
            eye = FromBlender * (root.transform.InverseTransformPoint(e.position) - root.transform.InverseTransformPoint(body.position));
            return true;
        }

        /// <summary>Where a part sits relative to its piece's body, in the model's axes, plus its scale.</summary>
        private static bool BlendPose(string node, PieceType t, out Pose pose, out Vector3 scale)
        {
            pose = Pose.identity; scale = Vector3.one;
            var root = AssetDatabase.LoadAssetAtPath<GameObject>(BlendPath);
            if (root == null) return false;
            Transform body = FindDeep(root.transform, t + " Body");
            Transform n = FindDeep(root.transform, node);
            if (body == null || n == null) return false;
            Transform r = root.transform;
            pose = new Pose(FromBlender * (r.InverseTransformPoint(n.position) - r.InverseTransformPoint(body.position)),
                            FromBlender * (Quaternion.Inverse(r.rotation) * n.rotation));
            scale = n.lossyScale;
            return true;
        }

        /// <summary>Called after the .blend is re-imported: moves each prefab's Eye to its marker.</summary>
        internal static void SyncEyes()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !File.Exists(BlendPath)) return;
            // Only once the import converts Blender's Z-up to Unity's Y-up (set by Use Detailed Piece Models).
            var imp = AssetImporter.GetAtPath(BlendPath) as ModelImporter;
            if (imp == null || !imp.bakeAxisConversion) return;
            int moved = 0;
            foreach (var t in Types)
            {
                Vector3 eye;
                if (!BlendEye(t, out eye)) continue;
                string whitePath = PieceDir + "/White " + t + ".prefab";
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(whitePath);
                var pm = prefab != null ? prefab.GetComponent<PieceModel>() : null;
                if (pm == null || pm.Eye == null || (pm.Eye.localPosition - eye).sqrMagnitude < 1e-6f) continue;
                // Leave prefabs alone that do not use the Blender meshes.
                var mf = prefab.GetComponentInChildren<MeshFilter>(true);
                if (mf == null || AssetDatabase.GetAssetPath(mf.sharedMesh) != BlendPath) continue;
                GameObject root = PrefabUtility.LoadPrefabContents(whitePath);
                var p2 = root.GetComponent<PieceModel>();
                if (p2 != null && p2.Eye != null) p2.Eye.localPosition = eye;
                PrefabUtility.SaveAsPrefabAsset(root, whitePath);
                PrefabUtility.UnloadPrefabContents(root);
                moved++;
            }
            if (moved > 0) Debug.Log("[Madness Chess] Updated " + moved + " piece eye position(s) from Blender.");
        }


        private static void AddPart(Transform parent, string name, Mesh mesh, Material mat, bool castShadows, Pose? pose = null, Vector3? scale = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            if (pose.HasValue)
            {
                go.transform.localPosition = pose.Value.position;
                go.transform.localRotation = pose.Value.rotation;
            }
            if (scale.HasValue) go.transform.localScale = scale.Value;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = castShadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Loads the mesh inside an OBJ, fixing its import settings (and scale) first.</summary>
        private static Mesh LoadMesh(PieceType t, string part)
        {
            string path = ModelDir + "/" + t + " " + part + ".obj";
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) return null;
            bool changed = false;
            if (importer.importNormals != ModelImporterNormals.Import) { importer.importNormals = ModelImporterNormals.Import; changed = true; }
            if (importer.materialImportMode != ModelImporterMaterialImportMode.None) { importer.materialImportMode = ModelImporterMaterialImportMode.None; changed = true; }
            if (importer.meshCompression != ModelImporterMeshCompression.Off) { importer.meshCompression = ModelImporterMeshCompression.Off; changed = true; }
            if (importer.importAnimation) { importer.importAnimation = false; changed = true; }
            if (importer.addCollider) { importer.addCollider = false; changed = true; }
            if (changed) importer.SaveAndReimport();

            Mesh mesh = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();
            if (mesh == null || part != "Body") return mesh;

            // OBJ files have no units: make sure 1 unit came in as 1 metre.
            float expected = BodyHeight[t];
            float got = mesh.bounds.max.y; // already includes the importer's scale
            if (got > 0.0001f && Mathf.Abs(got - expected) > expected * 0.05f)
            {
                importer.globalScale = importer.globalScale * expected / got;
                importer.SaveAndReimport();
                mesh = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>().FirstOrDefault();
                // Apply the same scale to the accent part of this piece.
                var acc = AssetImporter.GetAtPath(ModelDir + "/" + t + " Accent.obj") as ModelImporter;
                if (acc != null && Mathf.Abs(acc.globalScale - importer.globalScale) > 0.0001f)
                {
                    acc.globalScale = importer.globalScale;
                    acc.SaveAndReimport();
                }
            }
            return mesh;
        }
    }

    /// <summary>Watches the Blender file: after you save it in Blender, Unity re-imports it and this syncs the eyes.</summary>
    internal class PieceBlendWatcher : AssetPostprocessor
    {
        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Contains(MadnessPieceModels.BlendPath))
                EditorApplication.delayCall += MadnessPieceModels.SyncEyes;
        }
    }
}
