using UnityEngine;
using UnityEngine.Rendering;

namespace MadnessChess
{
    /// <summary>
    /// Creates simple materials at runtime that work in both URP and the Built-in pipeline.
    /// If you assign your own materials on GameBootstrap, those are used instead.
    /// </summary>
    public static class MaterialFactory
    {
        private static Shader lit;
        private static Shader overlay;

        public static Shader LitShader
        {
            get
            {
                if (lit == null) lit = FindLitShader();
                return lit;
            }
        }

        private static Shader FindLitShader()
        {
            Shader s = null;
            // The default material of a primitive always uses the active pipeline's lit shader
            // (and is guaranteed to be included in builds), so borrow its shader.
            GameObject probe = GameObject.CreatePrimitive(PrimitiveType.Cube);
            var r = probe.GetComponent<Renderer>();
            if (r != null && r.sharedMaterial != null) s = r.sharedMaterial.shader;
            Object.DestroyImmediate(probe);
            if (s != null && s.name != "Hidden/InternalErrorShader") return s;
            s = null;

            if (GraphicsSettings.currentRenderPipeline != null)
            {
                s = Shader.Find("Universal Render Pipeline/Lit");
                if (s == null) s = Shader.Find("HDRP/Lit");
            }
            if (s == null) s = Shader.Find("Standard");
            if (s == null) s = Shader.Find("Diffuse");
            return s;
        }

        public static Material Lit(Color color, float smoothness = 0.4f, float metallic = 0f, string name = "MC_Lit")
        {
            var m = new Material(LitShader);
            m.name = name;
            SetColor(m, color);
            if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
            if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
            if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", metallic);
            return m;
        }

        /// <summary>Unlit, transparent material for highlights and markers.</summary>
        public static Material Overlay(Color color, string name = "MC_Overlay")
        {
            if (overlay == null)
            {
                overlay = Shader.Find("Sprites/Default");
                if (overlay == null) overlay = Shader.Find("Unlit/Color");
            }
            var m = new Material(overlay);
            m.name = name;
            SetColor(m, color);
            m.renderQueue = 3000;
            return m;
        }

        public static void SetColor(Material m, Color c)
        {
            if (m == null) return;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
        }

        public static Color GetColor(Material m)
        {
            if (m == null) return Color.white;
            if (m.HasProperty("_BaseColor")) return m.GetColor("_BaseColor");
            if (m.HasProperty("_Color")) return m.GetColor("_Color");
            return Color.white;
        }
    }
}
