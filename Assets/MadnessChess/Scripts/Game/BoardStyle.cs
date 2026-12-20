using System;
using System.Collections.Generic;
using UnityEngine;

namespace MadnessChess
{
    /// <summary>The extra materials of the cursed altar (Tools > Madness Chess > Apply Gothic Board Style saves them).</summary>
    [Serializable]
    public class AltarMaterials
    {
        [Tooltip("Tarnished bronze rails along the walkway.")] public Material Trim;
        [Tooltip("Black iron: chains and spikes.")] public Material Iron;
        [Tooltip("Old candle wax.")] public Material Wax;
        [Tooltip("Glow in the seams between squares.")] public Material SeamGlow;
        [Tooltip("Glowing rune strips (frame and obelisks).")] public Material RuneGlow;
        [Tooltip("The ritual circles in the abyss.")] public Material RitualCircle;
        [Tooltip("Candle flames and the obelisk fires.")] public Material Flame;
        [Tooltip("Soft dot for embers, mist and blood drops.")] public Material SoftParticle;
        [Tooltip("The eye in the abyss.")] public Material EyeWhite;
        [Tooltip("The eye's iris and slit pupil.")] public Material EyeIris;

        /// <summary>Fills empty slots with materials generated now (used at Play when assets are missing).</summary>
        public void FillMissing()
        {
            if (Trim == null) Trim = BoardStyle.Cached("trim", BoardStyle.TarnishedBronze);
            if (Iron == null) Iron = BoardStyle.Cached("iron", BoardStyle.BlackIron);
            if (Wax == null) Wax = BoardStyle.Cached("wax", BoardStyle.OldWax);
            if (SeamGlow == null) SeamGlow = BoardStyle.Cached("seam", BoardStyle.SeamGlowMaterial);
            if (RuneGlow == null) RuneGlow = BoardStyle.Cached("rune", () => BoardStyle.RuneGlowMaterial(256));
            if (RitualCircle == null) RitualCircle = BoardStyle.Cached("circle", () => BoardStyle.RitualCircleMaterial(512));
            if (Flame == null) Flame = BoardStyle.Cached("flame", BoardStyle.FlameMaterial);
            if (SoftParticle == null) SoftParticle = BoardStyle.Cached("soft", BoardStyle.SoftParticleMaterial);
            if (EyeWhite == null) EyeWhite = BoardStyle.Cached("eyewhite", () => BoardStyle.EyeWhiteMaterial(256));
            if (EyeIris == null) EyeIris = BoardStyle.Cached("iris", () => BoardStyle.EyeIrisMaterial(256));
        }
    }

    /// <summary>
    /// The "cursed altar" look of the board: procedural, seamless textures (ashen bone marble with
    /// old blood and claw marks, obsidian with glowing veins, carved basalt, runes, ritual circle,
    /// the eye in the abyss) and the materials that use them.
    /// Tools > Madness Chess > Apply Gothic Board Style saves these as PNG + material assets;
    /// at runtime the same generators fill in for any material left empty.
    /// </summary>
    public static class BoardStyle
    {
        // ------------------------------------------------------------------ palette

        public static readonly Color BoneBase = new Color(0.60f, 0.55f, 0.46f);
        public static readonly Color BoneVein = new Color(0.17f, 0.13f, 0.12f);
        public static readonly Color BloodBase = new Color(0.045f, 0.02f, 0.024f);
        public static readonly Color BloodVein = new Color(0.40f, 0.03f, 0.04f);
        public static readonly Color VeinEmission = new Color(2.2f, 0.12f, 0.08f);
        public static readonly Color BasaltBase = new Color(0.085f, 0.072f, 0.07f);
        public static readonly Color DriedBlood = new Color(0.20f, 0.025f, 0.02f);
        public static readonly Color Bronze = new Color(0.30f, 0.19f, 0.10f);
        public static readonly Color RuneGlow = new Color(1.8f, 0.10f, 0.10f, 1f);
        public static readonly Color CircleGlow = new Color(1.4f, 0.06f, 0.08f, 0.9f);

        private static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

        public static Material Cached(string key, Func<Material> make)
        {
            Material m;
            if (!cache.TryGetValue(key, out m) || m == null) { m = make(); cache[key] = m; }
            return m;
        }

        // ------------------------------------------------------------------ materials

        public static Material BoneMarble(int size = 512)
        {
            var m = MaterialFactory.Lit(Color.white, 0.45f, 0f, "Light Square");
            Texture2D albedo, normal, emission;
            Marble(size, false, 11, out albedo, out normal, out emission);
            SetMaps(m, albedo, normal, 0.8f);
            return m;
        }

        public static Material BloodObsidian(int size = 512)
        {
            var m = MaterialFactory.Lit(Color.white, 0.82f, 0.1f, "Dark Square");
            Texture2D albedo, normal, emission;
            Marble(size, true, 23, out albedo, out normal, out emission);
            SetMaps(m, albedo, normal, 0.6f);
            SetEmission(m, emission, VeinEmission);
            return m;
        }

        public static Material CarvedBasalt(int size = 512)
        {
            var m = MaterialFactory.Lit(Color.white, 0.22f, 0f, "Frame");
            Texture2D albedo, normal;
            Basalt(size, 37, out albedo, out normal);
            SetMaps(m, albedo, normal, 1.2f);
            return m;
        }

        public static Material TarnishedBronze() { return MaterialFactory.Lit(Bronze, 0.5f, 0.85f, "Trim Bronze"); }
        public static Material BlackIron() { return MaterialFactory.Lit(new Color(0.07f, 0.06f, 0.06f), 0.38f, 0.9f, "Black Iron"); }
        public static Material OldWax() { return MaterialFactory.Lit(new Color(0.66f, 0.6f, 0.5f), 0.3f, 0f, "Old Wax"); }
        public static Material SeamGlowMaterial() { return MaterialFactory.Overlay(new Color(1.6f, 0.08f, 0.06f, 1f), "Seam Glow"); }
        public static Material FlameMaterial() { return MaterialFactory.Overlay(new Color(2.2f, 0.7f, 0.25f, 1f), "Flame"); }

        public static Material RuneGlowMaterial(int size = 512)
        {
            var m = MaterialFactory.Overlay(RuneGlow, "Rune Glow");
            m.mainTexture = RuneStrip(size, 51);
            return m;
        }

        public static Material RitualCircleMaterial(int size = 512)
        {
            var m = MaterialFactory.Overlay(CircleGlow, "Ritual Circle");
            m.mainTexture = RitualCircle(size, 67);
            m.renderQueue = 2990;
            return m;
        }

        public static Material SoftParticleMaterial()
        {
            var m = MaterialFactory.Overlay(Color.white, "Soft Particle");
            m.mainTexture = SoftDot(64);
            return m;
        }

        public static Material EyeWhiteMaterial(int size = 512)
        {
            var m = MaterialFactory.Overlay(new Color(1.15f, 1.05f, 0.9f, 1f), "Eye White");
            m.mainTexture = EyeWhite(size, 81);
            m.renderQueue = 2980;
            return m;
        }

        public static Material EyeIrisMaterial(int size = 256)
        {
            var m = MaterialFactory.Overlay(new Color(1.6f, 1.5f, 1.4f, 1f), "Eye Iris");
            m.mainTexture = EyeIris(size, 93);
            m.renderQueue = 2985;
            return m;
        }

        /// <summary>Puts albedo + normal maps on a lit material (URP Lit or Standard).</summary>
        public static void SetMaps(Material m, Texture2D albedo, Texture2D normal, float bumpScale)
        {
            if (m.HasProperty("_BaseMap")) m.SetTexture("_BaseMap", albedo);
            if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", albedo);
            if (normal != null && m.HasProperty("_BumpMap"))
            {
                m.SetTexture("_BumpMap", normal);
                if (m.HasProperty("_BumpScale")) m.SetFloat("_BumpScale", bumpScale);
                m.EnableKeyword("_NORMALMAP");
            }
        }

        /// <summary>Glowing map on a lit material (the obsidian's veins).</summary>
        public static void SetEmission(Material m, Texture2D emission, Color color)
        {
            if (emission == null || !m.HasProperty("_EmissionColor")) return;
            if (m.HasProperty("_EmissionMap")) m.SetTexture("_EmissionMap", emission);
            m.SetColor("_EmissionColor", color);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }

        // ------------------------------------------------------------------ texture generators

        /// <summary>
        /// Light: ashen bone marble with grime, old blood splatters and claw marks.
        /// Dark: black obsidian whose crimson veins glow (emission map).
        /// </summary>
        public static void Marble(int size, bool dark, int seed,
                                  out Texture2D albedo, out Texture2D normal, out Texture2D emission)
        {
            var px = new Color[size * size];
            var em = dark ? new Color[size * size] : null;
            var h = new float[size * size];
            var rng = new System.Random(seed);
            // Splatters and claw marks (positions in 0..1, wrapping).
            var splats = new List<Vector4>();
            for (int i = 0; i < (dark ? 3 : 5); i++)
                splats.Add(new Vector4((float)rng.NextDouble(), (float)rng.NextDouble(), 0.03f + 0.06f * (float)rng.NextDouble(), rng.Next(1000)));
            var claws = new List<Vector4>();
            for (int i = 0; i < 3; i++)
            {
                float cx = (float)rng.NextDouble(), cy = (float)rng.NextDouble();
                float ang = (float)(rng.NextDouble() * Math.PI * 2);
                claws.Add(new Vector4(cx, cy, ang, 0.10f + 0.08f * (float)rng.NextDouble()));
            }

            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float cloud = Fbm(u, v, 3, 5, seed);
                    float warp = Fbm(u, v, 2, 4, seed + 7);
                    float a = Mathf.Abs(Mathf.Sin(Mathf.PI * (u * 2f + v * 1f + warp * 3.2f)));
                    float vein = Mathf.Pow(1f - a, dark ? 16f : 9f);
                    float b = Mathf.Abs(Mathf.Sin(Mathf.PI * (u * 3f - v * 4f + Fbm(u, v, 4, 4, seed + 13) * 4.5f)));
                    float hair = Mathf.Pow(1f - b, 26f) * 0.8f;
                    float veins = Mathf.Clamp01(vein + hair);
                    float grime = Mathf.Clamp01((Fbm(u, v, 2, 4, seed + 41) - 0.45f) * 2.2f);
                    float pits = Mathf.Clamp01((Fbm(u, v, 32, 2, seed + 5) - 0.7f) * 5f);

                    // Old blood: noisy blobs with droplets around them.
                    float blood = 0f;
                    foreach (var s in splats)
                    {
                        float dx = WrapDist(u, s.x), dy = WrapDist(v, s.y);
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float edge = s.z * (0.7f + 0.6f * Fbm(u, v, 16, 3, (int)s.w));
                        blood = Mathf.Max(blood, 1f - Mathf.SmoothStep(edge * 0.8f, edge, r));
                        float drops = Fbm(u, v, 64, 1, (int)s.w + 3);
                        if (r < s.z * 2.4f && drops > 0.82f) blood = Mathf.Max(blood, (drops - 0.82f) * 6f * (1f - r / (s.z * 2.4f)));
                    }
                    blood = Mathf.Clamp01(blood);

                    // Claw marks: three parallel gouges.
                    float claw = 0f;
                    foreach (var c in claws)
                    {
                        var dir = new Vector2(Mathf.Cos(c.z), Mathf.Sin(c.z));
                        var nrm = new Vector2(-dir.y, dir.x);
                        var p = new Vector2(WrapSigned(u, c.x), WrapSigned(v, c.y));
                        for (int k = -1; k <= 1; k++)
                        {
                            Vector2 o = nrm * (k * 0.018f);
                            float t = Vector2.Dot(p - o, dir) / c.w;
                            if (t < -0.5f || t > 0.5f) continue;
                            float width = 0.0045f * (1f - Mathf.Abs(t) * 1.8f);
                            float d = Mathf.Abs(Vector2.Dot(p - o, nrm));
                            if (width > 0f) claw = Mathf.Max(claw, 1f - Mathf.SmoothStep(width * 0.4f, width, d));
                        }
                    }

                    Color col;
                    if (!dark)
                    {
                        col = BoneBase * (0.72f + 0.45f * cloud);
                        col = Color.Lerp(col, new Color(0.30f, 0.26f, 0.19f), grime * 0.55f);
                        Color vc = Color.Lerp(BoneVein, new Color(0.30f, 0.05f, 0.04f), hair > vein ? 0.7f : 0.2f);
                        col = Color.Lerp(col, vc, veins * 0.85f);
                        col = Color.Lerp(col, col * 0.45f, pits);
                        col = Color.Lerp(col, DriedBlood * (0.7f + 0.6f * cloud), blood * 0.9f);
                        col = Color.Lerp(col, new Color(0.08f, 0.04f, 0.03f), claw);
                    }
                    else
                    {
                        col = BloodBase * (0.7f + 0.6f * cloud);
                        col = Color.Lerp(col, BloodVein * (0.6f + 0.6f * cloud), veins);
                        col = Color.Lerp(col, new Color(0.12f, 0.0f, 0.0f), blood * 0.6f);
                        col = Color.Lerp(col, new Color(0.25f, 0.02f, 0.02f), claw);
                        float glow = Mathf.Clamp01(vein * 1.3f + hair * 0.5f + claw * 0.9f) * (0.55f + 0.45f * warp);
                        em[y * size + x] = new Color(glow, glow, glow, 1f);
                    }
                    col.a = 1f;
                    px[y * size + x] = col;
                    h[y * size + x] = cloud * 0.35f - veins * 0.6f - claw * 0.9f - pits * 0.3f + blood * 0.1f;
                }
            }
            string n = dark ? "MC_BloodObsidian" : "MC_BoneMarble";
            albedo = Make(size, size, px, false, TextureWrapMode.Repeat, n);
            normal = NormalFromHeight(size, h, 2.5f, n + "_N");
            emission = dark ? Make(size, size, em, false, TextureWrapMode.Repeat, n + "_E") : null;
        }

        /// <summary>Dark basalt flagstones, one texture per board square: two staggered rows with deep joints.</summary>
        public static void Basalt(int size, int seed, out Texture2D albedo, out Texture2D normal)
        {
            var px = new Color[size * size];
            var h = new float[size * size];
            const float joint = 0.022f;
            for (int y = 0; y < size; y++)
            {
                float v = y / (float)size;
                int row = v < 0.5f ? 0 : 1;
                float rv = (v * 2f) % 1f;
                for (int x = 0; x < size; x++)
                {
                    float u = x / (float)size;
                    float bu = (u + row * 0.5f) % 1f;
                    float edge = Mathf.Min(Mathf.Min(bu, 1f - bu) * 0.5f, Mathf.Min(rv, 1f - rv) * 0.5f);
                    float groove = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((edge - joint * 0.5f) / joint));
                    float grain = Fbm(u, v, 8, 4, seed);
                    float cloud = Fbm(u, v, 2, 4, seed + 3);
                    float crackA = Mathf.Abs(Mathf.Sin(Mathf.PI * (u * 1f + v * 2f + Fbm(u, v, 3, 4, seed + 9) * 3f)));
                    float crack = Mathf.Pow(1f - crackA, 40f);
                    float chip = Mathf.Clamp01((Fbm(u, v, 16, 2, seed + 21) - 0.62f) * 4f) * (1f - Mathf.Clamp01(edge * 12f));
                    float stain = Mathf.Clamp01((Fbm(u, v, 4, 4, seed + 33) - 0.6f) * 3f);
                    float height = groove * (0.75f + 0.25f * grain) - crack * 0.5f - chip * 0.4f;

                    float shade = 0.65f + 0.5f * cloud + 0.25f * (grain - 0.5f);
                    Color c = BasaltBase * shade;
                    c = Color.Lerp(new Color(0.02f, 0.015f, 0.015f), c, groove);
                    c = Color.Lerp(c, DriedBlood * 0.6f, stain * 0.5f);
                    c = Color.Lerp(c, new Color(0.45f, 0.05f, 0.03f), crack * 0.7f);
                    c.a = 1f;
                    px[y * size + x] = c;
                    h[y * size + x] = height;
                }
            }
            albedo = Make(size, size, px, false, TextureWrapMode.Repeat, "MC_Basalt");
            normal = NormalFromHeight(size, h, 4f, "MC_Basalt_N");
        }

        /// <summary>A horizontal strip of 8 glowing runes (white on transparent; the material colour tints it).</summary>
        public static Texture2D RuneStrip(int width, int seed)
        {
            int height = width / 8;
            var px = new Color[width * height];
            var glyphs = new List<Vector4>[8];
            for (int i = 0; i < 8; i++) glyphs[i] = Glyph(seed + i * 17);
            float cell = height;
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    int gi = Mathf.Min(7, (int)(x / cell));
                    float lx = (x - gi * cell) / cell, ly = y / cell;
                    float d = GlyphDistance(glyphs[gi], lx, ly);
                    float core = 1f - Mathf.SmoothStep(0.025f, 0.05f, d);
                    float glow = Mathf.Exp(-d * d / 0.008f) * 0.45f;
                    float border = Mathf.Min(ly, 1f - ly);
                    float line = 1f - Mathf.SmoothStep(0.015f, 0.035f, border);
                    float aVal = Mathf.Clamp01(Mathf.Max(core, Mathf.Max(glow, line * 0.8f)));
                    px[y * width + x] = new Color(1f, 1f, 1f, aVal);
                }
            }
            var t = Make(width, height, px, false, TextureWrapMode.Repeat, "MC_RuneStrip");
            t.wrapModeV = TextureWrapMode.Clamp;
            return t;
        }

        /// <summary>Rings, a ring of runes, a seven-pointed star and ticks. White on transparent.</summary>
        public static Texture2D RitualCircle(int size, int seed)
        {
            var px = new Color[size * size];
            const int runeCount = 30;
            var glyphs = new List<Vector4>[runeCount];
            for (int i = 0; i < runeCount; i++) glyphs[i] = Glyph(seed + i * 13);
            const float starR = 0.66f;
            var star = new Vector2[7];
            for (int i = 0; i < 7; i++)
            {
                float ang = Mathf.PI * 0.5f + i * Mathf.PI * 2f / 7f;
                star[i] = new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * starR;
            }
            float px1 = 2f / size;

            for (int y = 0; y < size; y++)
            {
                float py = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float pxx = (x + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(pxx * pxx + py * py);
                    if (r > 1f) { px[y * size + x] = new Color(1, 1, 1, 0); continue; }

                    float d = 10f;
                    d = Mathf.Min(d, Mathf.Abs(r - 0.97f));
                    d = Mathf.Min(d, Mathf.Abs(r - 0.93f) * 1.6f);
                    d = Mathf.Min(d, Mathf.Abs(r - 0.76f));
                    d = Mathf.Min(d, Mathf.Abs(r - starR));
                    d = Mathf.Min(d, Mathf.Abs(r - 0.28f));
                    d = Mathf.Min(d, Mathf.Abs(r - 0.22f) * 1.6f);
                    var p = new Vector2(pxx, py);
                    for (int i = 0; i < 7; i++) d = Mathf.Min(d, SegmentDistance(p, star[i], star[(i + 3) % 7]));

                    float ang01 = (Mathf.Atan2(py, pxx) / (Mathf.PI * 2f) + 1f) % 1f;
                    if (r > 0.78f && r < 0.91f)
                    {
                        float fa = ang01 * runeCount;
                        int gi = Mathf.Min(runeCount - 1, (int)fa);
                        d = Mathf.Min(d, GlyphDistance(glyphs[gi], fa - gi, (r - 0.78f) / 0.13f) * 0.13f);
                    }
                    if (r > starR && r < 0.76f)
                    {
                        float ta = ang01 * 84f;
                        float dt = Mathf.Abs(ta - Mathf.Round(ta)) / 84f * Mathf.PI * 2f * r;
                        float len = (Mathf.RoundToInt(ta) % 3 == 0) ? 0.06f : 0.03f;
                        if (r < starR + len + 0.01f) d = Mathf.Min(d, dt);
                    }

                    float w = px1 * 1.6f;
                    float core = 1f - Mathf.SmoothStep(w, w * 2.2f, d);
                    float glow = Mathf.Exp(-d * d / 0.0009f) * 0.35f;
                    float haze = Mathf.Clamp01(1f - r) * 0.06f * Fbm(pxx * 0.5f + 0.5f, py * 0.5f + 0.5f, 4, 3, seed);
                    float fade = 1f - Mathf.SmoothStep(0.985f, 1f, r);
                    px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(Mathf.Max(core, glow) + haze) * fade);
                }
            }
            return Make(size, size, px, false, TextureWrapMode.Clamp, "MC_RitualCircle");
        }

        /// <summary>Round soft dot for particles.</summary>
        public static Texture2D SoftDot(int size)
        {
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f, dy = (y + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy);
                    float a = Mathf.Clamp01(1f - r);
                    px[y * size + x] = new Color(1f, 1f, 1f, a * a);
                }
            return Make(size, size, px, false, TextureWrapMode.Clamp, "MC_SoftDot");
        }

        /// <summary>
        /// The white of the giant eye, seen from above: an almond of sick yellow, bloodshot towards
        /// the corners, inside a black lid rim with a red glow around it. U = across, V = up the eye.
        /// </summary>
        public static Texture2D EyeWhite(int size, int seed)
        {
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float py = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float pxx = (x + 0.5f) / size * 2f - 1f;
                    float lid = 0.56f * (1f - pxx * pxx);          // half-height of the opening at this x
                    float inside = lid - Mathf.Abs(py);              // > 0 inside the eye
                    float u = pxx * 0.5f + 0.5f, v = py * 0.5f + 0.5f;
                    Color c;
                    float a;
                    if (inside > 0f)
                    {
                        float r = Mathf.Sqrt(pxx * pxx + py * py * 3f);
                        c = Color.Lerp(new Color(0.86f, 0.80f, 0.55f), new Color(0.55f, 0.10f, 0.06f), Mathf.Clamp01(r * 0.9f - 0.15f));
                        // Veins crawling in from the corners.
                        float va = Mathf.Abs(Mathf.Sin(Mathf.PI * (v * 9f + Fbm(u, v, 6, 4, seed) * 6f)));
                        float vein = Mathf.Pow(1f - va, 18f) * Mathf.Clamp01(Mathf.Abs(pxx) * 1.6f - 0.25f);
                        c = Color.Lerp(c, new Color(0.6f, 0.02f, 0.02f), vein);
                        // Wet shading towards the lids.
                        c *= Mathf.Lerp(0.35f, 1f, Mathf.Clamp01(inside / 0.18f));
                        float rim = 1f - Mathf.SmoothStep(0f, 0.035f, inside);
                        c = Color.Lerp(c, Color.black, rim);
                        a = 1f;
                    }
                    else
                    {
                        float d = -inside;
                        c = Color.Lerp(Color.black, new Color(0.6f, 0.02f, 0.03f), Mathf.SmoothStep(0.02f, 0.06f, d));
                        a = Mathf.Exp(-d * d / 0.012f);
                    }
                    float fade = 1f - Mathf.SmoothStep(0.9f, 1f, Mathf.Max(Mathf.Abs(pxx), Mathf.Abs(py)));
                    c.a = a * fade;
                    px[y * size + x] = c;
                }
            }
            return Make(size, size, px, false, TextureWrapMode.Clamp, "MC_EyeWhite");
        }

        /// <summary>Burning iris with a vertical slit pupil.</summary>
        public static Texture2D EyeIris(int size, int seed)
        {
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                float py = (y + 0.5f) / size * 2f - 1f;
                for (int x = 0; x < size; x++)
                {
                    float pxx = (x + 0.5f) / size * 2f - 1f;
                    float r = Mathf.Sqrt(pxx * pxx + py * py);
                    if (r > 1f) { px[y * size + x] = new Color(0, 0, 0, 0); continue; }
                    float ang = Mathf.Atan2(py, pxx) / (Mathf.PI * 2f) + 0.5f;
                    float streak = Fbm(ang, r * 0.25f, 24, 3, seed);
                    Color c = Color.Lerp(new Color(1f, 0.75f, 0.2f), new Color(0.75f, 0.05f, 0.02f), Mathf.Clamp01(r * 1.2f - 0.1f));
                    c *= 0.6f + 0.7f * streak;
                    float limbal = Mathf.SmoothStep(0.82f, 0.98f, r);
                    c = Color.Lerp(c, new Color(0.05f, 0f, 0f), limbal);
                    // Slit pupil along V.
                    float slitW = 0.16f * Mathf.Sqrt(Mathf.Max(0f, 1f - py * py / 0.7f));
                    float pupil = 1f - Mathf.SmoothStep(slitW * 0.85f, slitW, Mathf.Abs(pxx));
                    c = Color.Lerp(c, Color.black, pupil);
                    float edge = 1f - Mathf.SmoothStep(0.96f, 1f, r);
                    c.a = edge;
                    px[y * size + x] = c;
                }
            }
            return Make(size, size, px, false, TextureWrapMode.Clamp, "MC_EyeIris");
        }

        // ------------------------------------------------------------------ helpers

        private static float WrapDist(float a, float b) { float d = Mathf.Abs(a - b); return Mathf.Min(d, 1f - d); }
        private static float WrapSigned(float a, float b) { float d = a - b; if (d > 0.5f) d -= 1f; if (d < -0.5f) d += 1f; return d; }

        private static Texture2D Make(int w, int h, Color[] px, bool linear, TextureWrapMode wrap, string name)
        {
            var t = new Texture2D(w, h, TextureFormat.RGBA32, true, linear);
            t.name = name;
            t.wrapMode = wrap;
            t.anisoLevel = 4;
            t.filterMode = FilterMode.Trilinear;
            t.SetPixels(px);
            t.Apply(true);
            return t;
        }

        private static Texture2D NormalFromHeight(int size, float[] h, float strength, string name)
        {
            var px = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                int yu = (y + 1) % size, yd = (y - 1 + size) % size;
                for (int x = 0; x < size; x++)
                {
                    int xr = (x + 1) % size, xl = (x - 1 + size) % size;
                    float dx = (h[y * size + xr] - h[y * size + xl]) * strength * size / 256f;
                    float dy = (h[yu * size + x] - h[yd * size + x]) * strength * size / 256f;
                    var n = new Vector3(-dx, -dy, 1f).normalized;
                    px[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                }
            }
            return Make(size, size, px, true, TextureWrapMode.Repeat, name);
        }

        private static List<Vector4> Glyph(int seed)
        {
            var rng = new System.Random(seed);
            var strokes = new List<Vector4>();
            int count = 3 + rng.Next(3);
            if (rng.NextDouble() < 0.7) strokes.Add(new Vector4(0.5f, 0.18f, 0.5f, 0.82f));
            int guard = 0;
            while (strokes.Count < count && guard++ < 40)
            {
                int a = rng.Next(9), b = rng.Next(9);
                if (a == b) continue;
                Vector2 pa = GridPoint(a), pb = GridPoint(b);
                if ((pa - pb).magnitude > 0.5f) continue;
                strokes.Add(new Vector4(pa.x, pa.y, pb.x, pb.y));
            }
            return strokes;
        }

        private static Vector2 GridPoint(int i) { return new Vector2(0.25f + (i % 3) * 0.25f, 0.18f + (i / 3) * 0.32f); }

        private static float GlyphDistance(List<Vector4> strokes, float x, float y)
        {
            var p = new Vector2(x, y);
            float d = 10f;
            foreach (var s in strokes) d = Mathf.Min(d, SegmentDistance(p, new Vector2(s.x, s.y), new Vector2(s.z, s.w)));
            return d;
        }

        private static float SegmentDistance(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / Mathf.Max(1e-6f, ab.sqrMagnitude));
            return (p - (a + ab * t)).magnitude;
        }

        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                int h = x * 374761393 + y * 668265263 + seed * 1442695041;
                h = (h ^ (h >> 13)) * 1274126177;
                h ^= h >> 16;
                return (h & 0x7fffffff) / (float)0x7fffffff;
            }
        }

        private static float Noise(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx);
            fy = fy * fy * (3f - 2f * fy);
            int xa = ((x0 % period) + period) % period, xb = (xa + 1) % period;
            int ya = ((y0 % period) + period) % period, yb = (ya + 1) % period;
            float a = Hash(xa, ya, seed), b = Hash(xb, ya, seed);
            float c = Hash(xa, yb, seed), d = Hash(xb, yb, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        /// <summary>Seamless fractal noise over u, v in 0..1 (0..1 out).</summary>
        public static float Fbm(float u, float v, int basePeriod, int octaves, int seed)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int per = basePeriod;
            for (int o = 0; o < octaves; o++)
            {
                sum += amp * Noise(u * per, v * per, per, seed + o * 31);
                norm += amp;
                per *= 2;
                amp *= 0.5f;
            }
            return sum / norm;
        }
    }
}
