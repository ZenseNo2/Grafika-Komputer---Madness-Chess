using MadnessChess.Core;
using UnityEngine;

namespace MadnessChess
{
    /// <summary>
    /// Builds the 3D model for a piece. Uses, in order: the piece prefabs set on GameBootstrap
    /// (Tools > Madness Chess makes editable ones for you), then built-in primitive shapes.
    /// </summary>
    public class PieceFactory
    {
        /// <summary>Multiplier: 1 = designed for 2 m squares.</summary>
        public float Scale = 1f;
        /// <summary>Prefabs indexed by (int)PieceType. Null = use primitives. A missing black prefab reuses the white one.</summary>
        public GameObject[] WhitePrefabs = new GameObject[7];
        public GameObject[] BlackPrefabs = new GameObject[7];
        /// <summary>Models WITHOUT a PieceModel component (e.g. straight from the Asset Store): paint them with the piece materials.</summary>
        public bool TintPrefabs = true;
        /// <summary>Models WITHOUT a PieceModel component: extra scale.</summary>
        public float PrefabScale = 1f;
        /// <summary>Models WITHOUT a PieceModel component: auto-scale to the standard piece heights.</summary>
        public bool NormalizePrefabHeight = true;

        public Material WhiteMaterial;
        public Material BlackMaterial;
        public Material AccentMaterial;

        public Material MaterialFor(PieceColor c) { return c == PieceColor.White ? WhiteMaterial : BlackMaterial; }

        /// <summary>Design height of each piece type in metres (at Scale 1).</summary>
        public float DesignHeight(PieceType t)
        {
            switch (t)
            {
                case PieceType.Pawn: return 1.75f;
                case PieceType.Knight: return 2.35f;
                case PieceType.Bishop: return 2.6f;
                case PieceType.Rook: return 2.2f;
                case PieceType.Queen: return 2.85f;
                case PieceType.King: return 3.3f;
                default: return 1f;
            }
        }

        /// <summary>Height of the "eyes" used by the possess camera.</summary>
        public float EyeHeight(PieceType t)
        {
            switch (t)
            {
                case PieceType.Pawn: return 1.45f;
                case PieceType.Knight: return 2.0f;
                case PieceType.Bishop: return 2.05f;
                case PieceType.Rook: return 1.85f;
                case PieceType.Queen: return 2.35f;
                case PieceType.King: return 2.6f;
                default: return 1f;
            }
        }

        /// <summary>The prefab used for this piece, or null for primitive shapes.</summary>
        public GameObject PrefabFor(PieceType type, PieceColor color)
        {
            GameObject own = Get(color == PieceColor.White ? WhitePrefabs : BlackPrefabs, type);
            return own != null ? own : Get(color == PieceColor.White ? BlackPrefabs : WhitePrefabs, type);
        }

        private static GameObject Get(GameObject[] arr, PieceType t)
        {
            return arr != null && (int)t < arr.Length ? arr[(int)t] : null;
        }

        public GameObject BuildModel(PieceType type, PieceColor color, out float height, out float eyeHeight)
        {
            GameObject prefab = PrefabFor(type, color);
            if (prefab != null && prefab.GetComponent<PieceModel>() != null) return BuildFromKitPrefab(prefab, type, color, out height, out eyeHeight);
            if (prefab != null) return BuildFromPrefab(prefab, type, color, out height, out eyeHeight);
            return BuildPrimitive(type, color, out height, out eyeHeight);
        }

        /// <summary>The built-in shapes (also what Tools > Madness Chess turns into prefabs).</summary>
        public GameObject BuildPrimitive(PieceType type, PieceColor color, out float height, out float eyeHeight)
        {

            var root = new GameObject(type.ToString() + "_Model");
            Material m = MaterialFor(color);
            Material accent = AccentMaterial != null ? AccentMaterial : m;
            switch (type)
            {
                case PieceType.Pawn: BuildPawn(root.transform, m); break;
                case PieceType.Knight: BuildKnight(root.transform, m, accent); break;
                case PieceType.Bishop: BuildBishop(root.transform, m, accent); break;
                case PieceType.Rook: BuildRook(root.transform, m); break;
                case PieceType.Queen: BuildQueen(root.transform, m, accent); break;
                case PieceType.King: BuildKing(root.transform, m, accent); break;
            }
            root.transform.localScale = Vector3.one * Scale;
            height = DesignHeight(type) * Scale;
            eyeHeight = EyeHeight(type) * Scale;
            return root;
        }

        /// <summary>A prefab with a PieceModel: used exactly as it looks in the prefab (pivot on the board, Eye for the camera).</summary>
        private GameObject BuildFromKitPrefab(GameObject prefab, PieceType type, PieceColor color, out float height, out float eyeHeight)
        {
            GameObject inst = Object.Instantiate(prefab);
            inst.name = color.Name() + " " + type + " (model)";
            inst.transform.position = Vector3.zero;
            inst.transform.rotation = Quaternion.identity;
            inst.transform.localScale = prefab.transform.localScale * Scale;
            foreach (var c in inst.GetComponentsInChildren<Collider>()) UnityUtil.SafeDestroy(c);

            // Using the other side's prefab (its slot was empty): swap its piece material for ours.
            var pm = inst.GetComponent<PieceModel>();
            if (pm != null && pm.Side != color)
            {
                Material from = MaterialFor(pm.Side), to = MaterialFor(color);
                foreach (var r in inst.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) if (mats[i] == from) mats[i] = to;
                    r.sharedMaterials = mats;
                }
                pm.Side = color;
            }
            MeasureKitModel(inst, out height, out eyeHeight);
            return inst;
        }

        /// <summary>Height and eye height of a model with a PieceModel, measured from its pivot.</summary>
        public static void MeasureKitModel(GameObject model, out float height, out float eyeHeight)
        {
            float baseY = model.transform.position.y;
            Bounds b;
            height = TryGetBounds(model, out b) ? Mathf.Max(0.1f, b.max.y - baseY) : 1f;
            var pm = model.GetComponent<PieceModel>();
            eyeHeight = pm != null && pm.Eye != null ? pm.Eye.position.y - baseY : height * 0.82f;
        }

        /// <summary>Any other prefab (e.g. from the Asset Store): optionally painted, auto-sized and centred.</summary>
        private GameObject BuildFromPrefab(GameObject prefab, PieceType type, PieceColor color, out float height, out float eyeHeight)
        {
            var root = new GameObject(type.ToString() + "_Model");
            GameObject inst = Object.Instantiate(prefab, root.transform);
            inst.transform.localPosition = Vector3.zero;
            inst.transform.localRotation = Quaternion.identity;

            if (TintPrefabs)
            {
                Material m = MaterialFor(color);
                foreach (var r in inst.GetComponentsInChildren<Renderer>())
                {
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = m;
                    r.sharedMaterials = mats;
                }
            }
            // The PieceView adds one collider for the whole piece.
            foreach (var c in inst.GetComponentsInChildren<Collider>()) UnityUtil.SafeDestroy(c);

            // Measure, then scale and sit the model on the board.
            Bounds bounds;
            bool hasBounds = TryGetBounds(inst, out bounds);
            float targetHeight = DesignHeight(type) * Scale;
            float scale = PrefabScale * Scale;
            if (NormalizePrefabHeight && hasBounds && bounds.size.y > 0.0001f) scale = targetHeight / bounds.size.y * PrefabScale;
            inst.transform.localScale = inst.transform.localScale * scale;
            if (hasBounds)
            {
                TryGetBounds(inst, out bounds);
                inst.transform.localPosition = new Vector3(-bounds.center.x + root.transform.position.x, -bounds.min.y + root.transform.position.y, -bounds.center.z + root.transform.position.z);
                height = bounds.size.y;
            }
            else height = targetHeight;
            eyeHeight = height * 0.82f;
            return root;
        }

        public static bool TryGetBounds(GameObject go, out Bounds b)
        {
            var rs = go.GetComponentsInChildren<Renderer>();
            b = new Bounds();
            if (rs.Length == 0) return false;
            b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
            return true;
        }

        // ------------------------------------------------------------------ primitive pieces

        private static GameObject Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Vector3 euler, Material m)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            go.name = type.ToString();
            var col = go.GetComponent<Collider>();
            if (col != null) UnityUtil.SafeDestroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(euler);
            go.transform.localScale = scale;
            var r = go.GetComponent<Renderer>();
            if (r != null && m != null) r.sharedMaterial = m;
            return go;
        }

        // Unity primitives: Cube 1x1x1, Sphere d=1, Cylinder d=1 h=2, Capsule d=1 h=2.
        private static void Base(Transform t, Material m, float width)
        {
            Part(PrimitiveType.Cylinder, t, new Vector3(0, 0.1f, 0), new Vector3(width, 0.1f, width), Vector3.zero, m);
            Part(PrimitiveType.Cylinder, t, new Vector3(0, 0.28f, 0), new Vector3(width * 0.78f, 0.08f, width * 0.78f), Vector3.zero, m);
        }

        private static void BuildPawn(Transform t, Material m)
        {
            Base(t, m, 1.1f);
            Part(PrimitiveType.Cylinder, t, new Vector3(0, 0.75f, 0), new Vector3(0.45f, 0.4f, 0.45f), Vector3.zero, m);
            Part(PrimitiveType.Cylinder, t, new Vector3(0, 1.15f, 0), new Vector3(0.7f, 0.05f, 0.7f), Vector3.zero, m);
            Part(PrimitiveType.Sphere, t, new Vector3(0, 1.45f, 0), Vector3.one * 0.6f, Vector3.zero, m);
        }

        private static void BuildRook(Transform t, Material m)
        {
            Base(t, m, 1.3f);
            Part(PrimitiveType.Cylinder, t, new Vector3(0, 0.95f, 0), new Vector3(0.85f, 0.65f, 0.85f), Vector3.zero, m);
            Part(PrimitiveType.Cylinder, t, new Vector3(0, 1.75f, 0), new Vector3(1.1f, 0.15f, 1.1f), Vector3.zero, m);
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * 0.5f;
                var p = new Vector3(Mathf.Cos(a) * 0.38f, 2.05f, Mathf.Sin(a) * 0.38f);
                Part(PrimitiveType.Cube, t, p, new Vector3(0.3f, 0.3f, 0.3f), new Vector3(0, -a * Mathf.Rad2Deg, 0), m);
            }
        }

        private static void BuildKnight(Transform t, Material m, Material accent)
        {
            Base(t, m, 1.3f);
            Part(PrimitiveType.Cylinder, t, new Vector3(0, 0.6f, 0), new Vector3(0.9f, 0.3f, 0.9f), Vector3.zero, m);
            Part(PrimitiveType.Cube, t, new Vector3(0, 1.35f, -0.05f), new Vector3(0.55f, 1.0f, 0.75f), new Vector3(-12f, 0, 0), m);
            Part(PrimitiveType.Cube, t, new Vector3(0, 1.95f, 0.25f), new Vector3(0.5f, 0.45f, 1.0f), new Vector3(18f, 0, 0), m);
            Part(PrimitiveType.Cube, t, new Vector3(0.15f, 2.25f, -0.05f), new Vector3(0.12f, 0.25f, 0.12f), new Vector3(-10f, 0, 10f), m);
            Part(PrimitiveType.Cube, t, new Vector3(-0.15f, 2.25f, -0.05f), new Vector3(0.12f, 0.25f, 0.12f), new Vector3(-10f, 0, -10f), m);
            // Glowing eyes - creepy at night.
            Part(PrimitiveType.Sphere, t, new Vector3(0.26f, 2.02f, 0.38f), Vector3.one * 0.09f, Vector3.zero, accent);
            Part(PrimitiveType.Sphere, t, new Vector3(-0.26f, 2.02f, 0.38f), Vector3.one * 0.09f, Vector3.zero, accent);
        }

        private static void BuildBishop(Transform t, Material m, Material accent)
        {
            Base(t, m, 1.25f);
            Part(PrimitiveType.Capsule, t, new Vector3(0, 1.1f, 0), new Vector3(0.65f, 0.8f, 0.65f), Vector3.zero, m);
            Part(PrimitiveType.Cylinder, t, new Vector3(0, 1.72f, 0), new Vector3(0.72f, 0.05f, 0.72f), Vector3.zero, m);
            Part(PrimitiveType.Sphere, t, new Vector3(0, 2.08f, 0), new Vector3(0.55f, 0.72f, 0.55f), Vector3.zero, m);
            Part(PrimitiveType.Cube, t, new Vector3(0, 2.2f, 0.17f), new Vector3(0.5f, 0.06f, 0.3f), new Vector3(0, 0, 35f), accent);
            Part(PrimitiveType.Sphere, t, new Vector3(0, 2.5f, 0), Vector3.one * 0.18f, Vector3.zero, m);
        }

        private static void BuildQueen(Transform t, Material m, Material accent)
        {
            Base(t, m, 1.4f);
            Part(PrimitiveType.Cylinder, t, new Vector3(0, 1.15f, 0), new Vector3(0.7f, 0.85f, 0.7f), Vector3.zero, m);
            Part(PrimitiveType.Cylinder, t, new Vector3(0, 2.05f, 0), new Vector3(0.95f, 0.08f, 0.95f), Vector3.zero, m);
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                Part(PrimitiveType.Sphere, t, new Vector3(Mathf.Cos(a) * 0.4f, 2.25f, Mathf.Sin(a) * 0.4f), Vector3.one * 0.22f, Vector3.zero, accent);
            }
            Part(PrimitiveType.Sphere, t, new Vector3(0, 2.45f, 0), Vector3.one * 0.5f, Vector3.zero, m);
            Part(PrimitiveType.Sphere, t, new Vector3(0, 2.78f, 0), Vector3.one * 0.15f, Vector3.zero, accent);
        }

        private static void BuildKing(Transform t, Material m, Material accent)
        {
            Base(t, m, 1.45f);
            Part(PrimitiveType.Cylinder, t, new Vector3(0, 1.25f, 0), new Vector3(0.78f, 0.95f, 0.78f), Vector3.zero, m);
            Part(PrimitiveType.Cylinder, t, new Vector3(0, 2.25f, 0), new Vector3(1.0f, 0.07f, 1.0f), Vector3.zero, m);
            Part(PrimitiveType.Cylinder, t, new Vector3(0, 2.55f, 0), new Vector3(0.68f, 0.24f, 0.68f), Vector3.zero, m);
            Part(PrimitiveType.Cube, t, new Vector3(0, 3.02f, 0), new Vector3(0.14f, 0.55f, 0.14f), Vector3.zero, accent);
            Part(PrimitiveType.Cube, t, new Vector3(0, 3.08f, 0), new Vector3(0.45f, 0.14f, 0.14f), Vector3.zero, accent);
        }
    }
}
