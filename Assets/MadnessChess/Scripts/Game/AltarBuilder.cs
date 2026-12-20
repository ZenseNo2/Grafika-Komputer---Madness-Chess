using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace MadnessChess
{
    /// <summary>
    /// Builds the cursed altar around the board: glowing seams, bronze rails, rune inlays, an
    /// inverted stone ziggurat hanging in the void, iron thorns, four obelisks with burning tops,
    /// chains sagging between them, candle clusters, ritual circles and the eye in the abyss, plus
    /// embers, falling mist and blood drops.
    /// Nothing here has a collider and nothing rises above the walkway, so clicking squares and
    /// walking work exactly as before. No lights are added: the madness lighting is untouched.
    /// </summary>
    public static class AltarBuilder
    {
        public class Options
        {
            public float SquareSize = 2f, TileThickness = 0.3f, Gap = 0.07f;
            public bool Obelisks = true, Chains = true, Thorns = true, Candles = true, Abyss = true, Particles = true;
            public Material Stone;
            public AltarMaterials M;
        }

        public static Transform Build(Transform parent, Options o)
        {
            float S = o.SquareSize, H = S * 4f, k = S / 2f;
            var M = o.M;
            var root = new GameObject("Altar").transform;
            root.SetParent(parent, false);

            float frameTop = -0.02f;
            float frameBottom = frameTop - o.TileThickness;

            // ---- glowing seams (seen through the gaps between squares)
            var seams = Group(root, "Seams");
            float seamY = -o.TileThickness * 0.45f, seamW = o.Gap * 1.4f;
            for (int i = 0; i <= 8; i++)
            {
                float c = (i - 4) * S;
                Box(seams, "Rune Seam", new Vector3(c, seamY, 0f), new Vector3(seamW, 0.01f, 8f * S), M.SeamGlow, false);
                Box(seams, "Rune Seam", new Vector3(0f, seamY, c), new Vector3(8f * S, 0.01f, seamW), M.SeamGlow, false);
            }
            Glow(seams.gameObject, 1f, 1f, 0f, 1f, 0f);

            // ---- bronze rails on both edges of the walkway
            var rails = Group(root, "Bronze Rails");
            float railH = 0.05f * k, railW = 0.1f * S;
            foreach (float off in new[] { H + railW * 0.5f, H + S - railW * 0.5f })
            {
                float len = off * 2f + railW, y = frameTop + railH * 0.5f;
                Box(rails, "Rail", new Vector3(0, y, -off), new Vector3(len, railH, railW), M.Trim, true);
                Box(rails, "Rail", new Vector3(0, y, off), new Vector3(len, railH, railW), M.Trim, true);
                Box(rails, "Rail", new Vector3(-off, y, 0), new Vector3(railW, railH, len), M.Trim, true);
                Box(rails, "Rail", new Vector3(off, y, 0), new Vector3(railW, railH, len), M.Trim, true);
            }

            // ---- rune inlays on the walkway, outside the letters
            var inlays = Group(root, "Rune Inlays");
            float inlayW = 0.2f * S, inlayOff = H + S * 0.8f, inlayLen = inlayOff * 2f - inlayW;
            for (int side = 0; side < 4; side++)
            {
                Quaternion q = Quaternion.Euler(0f, side * 90f, 0f);
                var go = Quad(inlays, "Rune Inlay", inlayLen, inlayW, Mathf.Max(1f, Mathf.Round(inlayLen / (inlayW * 8f))), M.RuneGlow);
                go.transform.localRotation = q;
                go.transform.localPosition = q * new Vector3(0f, frameTop + 0.006f, -inlayOff);
                Glow(go, 0.6f, 0.7f, 0f, 1f, 0.03f);
            }

            // ---- the altar's body: a hollow shaft of stone rings, narrowing as it sinks into the void.
            // Nothing sits under the 8x8 squares, so holes opened by madness still drop into the abyss.
            float ledge = H + S + 0.35f * S;                 // outer edge of the top ring (candles stand here)
            float[] halves = { ledge, H + 0.95f * S, H + 0.6f * S, H + 0.3f * S };
            float[] heights = { 0.7f * S, 0.8f * S, 1.0f * S, 1.6f * S };
            float top = frameBottom + 0.01f;
            float ledgeTop = top;
            var tierTops = new float[halves.Length];
            for (int t = 0; t < halves.Length; t++)
            {
                tierTops[t] = top;
                float y = top - heights[t] * 0.5f, o2 = halves[t], wall = o2 - H, c = (H + o2) * 0.5f;
                Box(root, "Plinth", new Vector3(0f, y, -c), new Vector3(o2 * 2f, heights[t], wall), o.Stone, true);
                Box(root, "Plinth", new Vector3(0f, y, c), new Vector3(o2 * 2f, heights[t], wall), o.Stone, true);
                Box(root, "Plinth", new Vector3(-c, y, 0f), new Vector3(wall, heights[t], H * 2f), o.Stone, true);
                Box(root, "Plinth", new Vector3(c, y, 0f), new Vector3(wall, heights[t], H * 2f), o.Stone, true);
                top -= heights[t];
            }

            float postC = H + S + 0.55f * S;                 // obelisk centres (outside the walkway)

            // ---- iron thorns
            if (o.Thorns)
            {
                var thorns = new List<CombineInstance>();
                var rng = new System.Random(5);
                Mesh cone = Cone(8);
                // Upward thorns along the top ledge, pointing out.
                AddThornRing(thorns, cone, rng, ledge - 0.06f * S, ledgeTop, S, k, postC, 30f, 0.5f, 1.2f);
                // Long thorns jutting out and down from the lower tiers.
                AddThornRing(thorns, cone, rng, halves[1], tierTops[1] - heights[1] * 0.55f, S * 0.8f, k, postC, 115f, 0.9f, 1.8f);
                AddThornRing(thorns, cone, rng, halves[2], tierTops[2] - heights[2] * 0.6f, S * 0.9f, k, 0f, 140f, 1.0f, 2.2f);
                // Teeth hanging from the bottom of the shaft.
                AddThornRing(thorns, cone, rng, halves[3] - 0.12f * S, tierTops[3] - heights[3] + 0.05f, S * 0.6f, k, 0f, 178f, 1.2f, 3.0f);
                var go = Combined(root, "Iron Thorns", thorns, M.Iron);
                go.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            }

            // ---- obelisks with burning tops
            var anchors = new Vector3[4];
            if (o.Obelisks)
            {
                var obelisks = Group(root, "Obelisks");
                Mesh body = Obelisk(1.0f * S, 0.6f * S, 9.5f * S, 0.7f * S, 1.8f * S, S);
                float bottom = -4f * S;
                int i = 0;
                foreach (var sgn in new[] { new Vector2(-1, -1), new Vector2(1, -1), new Vector2(1, 1), new Vector2(-1, 1) })
                {
                    var ob = new GameObject("Obelisk");
                    ob.transform.SetParent(obelisks, false);
                    ob.transform.localPosition = new Vector3(sgn.x * postC, bottom, sgn.y * postC);
                    ob.transform.localRotation = Quaternion.Euler(0f, Rand(i) * 8f - 4f, 0f);
                    ob.AddComponent<MeshFilter>().sharedMesh = body;
                    var mr = ob.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = o.Stone;
                    mr.shadowCastingMode = ShadowCastingMode.Off;

                    // Rune strips on the two faces that look at the board.
                    for (int f = 0; f < 2; f++)
                    {
                        Vector3 n = f == 0 ? new Vector3(-sgn.x, 0, 0) : new Vector3(0, 0, -sgn.y);
                        AddObeliskRunes(ob.transform, n, 1.0f * S, 0.6f * S, 9.5f * S, S, M.RuneGlow);
                    }

                    // Fire floating above the tip.
                    var fire = new GameObject("Obelisk Fire");
                    fire.transform.SetParent(ob.transform, false);
                    fire.transform.localPosition = new Vector3(0f, 9.5f * S + 0.7f * S + 0.55f * S, 0f);
                    var core = Prim(PrimitiveType.Sphere, fire.transform, "Fire Core", Vector3.zero, new Vector3(0.28f, 0.5f, 0.28f) * S, M.Flame);
                    Glow(core, 0.3f, 2.2f, 0.6f, 1.5f, 0f);
                    var halo = Prim(PrimitiveType.Sphere, fire.transform, "Fire Halo", Vector3.zero, new Vector3(0.55f, 0.8f, 0.55f) * S, M.Flame);
                    var hg = Glow(halo, 0.5f, 1.4f, 0.4f, 1.5f, 0f);
                    hg.UseTint = true;
                    hg.Tint = new Color(1f, 0.15f, 0.05f, 0.35f);
                    if (o.Particles)
                    {
                        var sparks = Particles(fire.transform, "Fire Sparks", Vector3.down * 0.1f * S, Quaternion.Euler(-90f, 0f, 0f),
                            new Vector3(0.3f, 0.3f, 0.1f) * S, M.SoftParticle);
                        SetupParticles(sparks, 22f, 120, new Vector2(1.0f, 1.8f), new Vector2(1.0f, 2.4f) * k, new Vector2(0.08f, 0.25f) * k,
                            new Color(2.2f, 0.8f, 0.2f, 1f), new Color(1.8f, 0.15f, 0.05f, 1f), -0.1f, 0.8f);
                        Glow(sparks.gameObject, 0.2f, 1f, 0.5f, 1.2f, 0f);
                    }
                    var motion = fire.AddComponent<AltarMotion>();
                    motion.Bob = 0.12f * S; motion.BobSpeed = 0.35f; motion.Spin = 25f;

                    anchors[i] = new Vector3(sgn.x * postC, 0f, sgn.y * postC);
                    i++;
                }
            }

            // ---- chains sagging between the obelisks
            if (o.Chains && o.Obelisks)
            {
                var chains = Group(root, "Chains");
                Mesh link = Torus(0.16f * S, 0.035f * S, 1.7f, 12, 6);
                for (int i = 0; i < 4; i++)
                {
                    Vector3 a = anchors[i], b = anchors[(i + 1) % 4];
                    Vector3 dir = (b - a).normalized;
                    float inset = 0.42f * S;
                    a += dir * inset; b -= dir * inset;
                    AddChain(chains, link, a + Vector3.up * 2.4f * S, b + Vector3.up * 2.4f * S, 3.6f * S, M.Iron, S, i * 2);
                    AddChain(chains, link, a + Vector3.up * 1.2f * S, b + Vector3.up * 1.2f * S, 2.5f * S, M.Iron, S, i * 2 + 1);
                }
            }

            // ---- candle clusters on the top ledge
            if (o.Candles)
            {
                var candles = Group(root, "Candles");
                float rLedge = (H + S + ledge) * 0.5f;
                var rng = new System.Random(77);
                for (int side = 0; side < 4; side++)
                {
                    Quaternion q = Quaternion.Euler(0f, side * 90f, 0f);
                    foreach (float along in new[] { -0.62f, -0.2f, 0.25f, 0.6f })
                    {
                        Vector3 p = q * new Vector3(along * (H + S), ledgeTop, -rLedge);
                        AddCandleCluster(candles, p, k, rng, M.Wax, M.Flame);
                    }
                }
            }

            // ---- the abyss: ritual circles and the eye
            if (o.Abyss)
            {
                var abyss = Group(root, "Abyss");
                var c1 = Quad(abyss, "Ritual Circle", H * 4.4f, H * 4.4f, 1f, M.RitualCircle);
                c1.transform.localPosition = new Vector3(0f, -10f * k, 0f);
                Glow(c1, 0.35f, 0.6f, 0f, 1.2f, 0f);
                c1.AddComponent<AltarMotion>().Spin = 1.5f;
                var c2 = Quad(abyss, "Ritual Circle Deep", H * 5.5f, H * 5.5f, 1f, M.RitualCircle);
                c2.transform.localPosition = new Vector3(0f, -18f * k, 0f);
                Glow(c2, 0.5f, 0.45f, 0f, 1f, 0f);
                c2.AddComponent<AltarMotion>().Spin = -0.8f;

                var eye = new GameObject("Abyss Eye");
                eye.transform.SetParent(abyss, false);
                float w = H * 6f;
                eye.transform.localPosition = new Vector3(0f, -26f * k, 0f);
                eye.transform.localScale = new Vector3(w, 1f, w);
                var white = Quad(eye.transform, "Eye White", 1f, 1f, 1f, M.EyeWhite);
                Glow(white, 0.25f, 0.4f, 0f, 0.8f, 0f);
                var iris = Quad(eye.transform, "Eye Iris", 1f, 1f, 1f, M.EyeIris);
                iris.transform.localPosition = new Vector3(0f, 0.05f, 0f);
                iris.transform.localScale = new Vector3(0.32f, 1f, 0.32f);
                Glow(iris, 0.3f, 0.9f, 0f, 1.2f, 0f);
                eye.AddComponent<AbyssEye>().Iris = iris.transform;
            }

            // ---- particles: embers from the abyss, mist pouring off the edges, blood dripping
            if (o.Particles)
            {
                var fx = Group(root, "Particles");
                var ember = Particles(fx, "Embers", new Vector3(0f, -9f * k, 0f), Quaternion.Euler(-90f, 0f, 0f),
                    new Vector3(H * 3.2f, H * 3.2f, 0.5f), M.SoftParticle);
                SetupParticles(ember, 18f, 500, new Vector2(10f, 15f), new Vector2(0.6f, 1.5f) * k, new Vector2(0.05f, 0.14f) * k,
                    new Color(2f, 0.55f, 0.15f, 1f), new Color(1.6f, 0.12f, 0.05f, 1f), 0f, 0.5f);
                Glow(ember.gameObject, 0.2f, 1f, 0.2f, 1.5f, 0f);

                for (int side = 0; side < 4; side++)
                {
                    Quaternion q = Quaternion.Euler(0f, side * 90f, 0f);
                    Vector3 edge = q * new Vector3(0f, ledgeTop - 0.1f * S, -(ledge + 0.1f * S));
                    var mist = Particles(fx, "Edge Mist", edge, q * Quaternion.Euler(100f, 0f, 0f),
                        new Vector3(ledge * 2f, 0.3f * S, 0.3f), M.SoftParticle);
                    SetupParticles(mist, 7f, 160, new Vector2(6f, 9f), new Vector2(0.4f, 0.9f) * k, new Vector2(1.6f, 3.2f) * k,
                        new Color(0.32f, 0.26f, 0.28f, 0.10f), new Color(0.30f, 0.08f, 0.08f, 0.08f), 0f, 0.25f);
                    Glow(mist.gameObject, 0f, 1f, 0f, 0.3f, 0.3f);

                    var blood = Particles(fx, "Blood Drops", edge, q * Quaternion.Euler(90f, 0f, 0f),
                        new Vector3(ledge * 2f, 0.05f, 0.05f), M.SoftParticle);
                    SetupParticles(blood, 2.5f, 60, new Vector2(2.5f, 3.5f), new Vector2(0.05f, 0.2f), new Vector2(0.06f, 0.1f) * k,
                        new Color(0.35f, 0.01f, 0.01f, 1f), new Color(0.22f, 0f, 0f, 1f), 0.9f, 0f);
                    blood.GetComponent<ParticleSystemRenderer>().renderMode = ParticleSystemRenderMode.Stretch;
                    blood.GetComponent<ParticleSystemRenderer>().velocityScale = 0.08f;
                    Glow(blood.gameObject, 0f, 1f, 0f, 0f, 0.15f);
                }
            }
            return root;
        }

        // ------------------------------------------------------------------ pieces

        private static void AddThornRing(List<CombineInstance> list, Mesh cone, System.Random rng, float half, float y,
                                         float spacing, float k, float skipNearCorner, float tiltDeg, float minLen, float maxLen)
        {
            for (int side = 0; side < 4; side++)
            {
                Quaternion q = Quaternion.Euler(0f, side * 90f, 0f);
                int n = Mathf.FloorToInt(half * 2f / spacing);
                for (int i = 0; i <= n; i++)
                {
                    float x = -half + i * (half * 2f / n);
                    if (skipNearCorner > 0f && Mathf.Abs(x) > skipNearCorner - 1.1f * spacing) continue;
                    float len = Mathf.Lerp(minLen, maxLen, (float)rng.NextDouble()) * k;
                    float rad = len * Mathf.Lerp(0.08f, 0.12f, (float)rng.NextDouble());
                    float yaw = (float)(rng.NextDouble() * 24 - 12);
                    float tilt = tiltDeg + (float)(rng.NextDouble() * 16 - 8);
                    // Cone points +Y; tilt it outwards (towards -Z before the side rotation).
                    Quaternion rot = q * Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(-tilt, 0f, 0f);
                    Vector3 pos = q * new Vector3(x, y, -half);
                    list.Add(new CombineInstance { mesh = cone, transform = Matrix4x4.TRS(pos, rot, new Vector3(rad, len, rad)) });
                }
            }
        }

        private static void AddObeliskRunes(Transform ob, Vector3 normal, float baseW, float topW, float height, float S, Material m)
        {
            // The face leans in as the obelisk tapers; the strip follows it.
            float y0 = 4f * S + 0.3f * S, y1 = height - 0.6f * S;   // from just above the walkway to near the top
            float t0 = y0 / height, t1 = y1 / height;
            float off0 = Mathf.Lerp(baseW, topW, t0) * 0.5f + 0.01f, off1 = Mathf.Lerp(baseW, topW, t1) * 0.5f + 0.01f;
            float len = Mathf.Sqrt((y1 - y0) * (y1 - y0) + (off0 - off1) * (off0 - off1));
            float w = 0.22f * S;
            var go = Quad(ob, "Obelisk Runes", len, w, Mathf.Max(1f, Mathf.Round(len / (w * 8f))), m);
            // The quad lies in XZ (length along X, facing +Y). Stand it up: X runs up the leaning face,
            // Y (its front) faces out of the obelisk.
            Vector3 tangent = Vector3.Cross(Vector3.up, normal).normalized;
            Vector3 lenDir = (Vector3.up * (y1 - y0) - normal * (off0 - off1)).normalized;
            Vector3 faceN = Vector3.Cross(tangent, lenDir).normalized;
            go.transform.localRotation = Quaternion.LookRotation(Vector3.Cross(lenDir, faceN), faceN);
            go.transform.localPosition = normal * ((off0 + off1) * 0.5f) + Vector3.up * ((y0 + y1) * 0.5f);
            Glow(go, 0.8f, 0.6f, 0f, 1.2f, 0.02f);
        }

        private static void AddChain(Transform parent, Mesh link, Vector3 a, Vector3 b, float sag, Material m, float S, int seed)
        {
            var go = new GameObject("Chain");
            go.transform.SetParent(parent, false);
            Vector3 mid = (a + b) * 0.5f;
            go.transform.localPosition = mid;
            // Local X runs along the chain, so swaying around X swings it like a hanging chain.
            go.transform.localRotation = Quaternion.FromToRotation(Vector3.right, (b - a).normalized);
            Quaternion toLocal = Quaternion.Inverse(go.transform.localRotation);

            // Sample the sag curve (a parabola is close enough to a catenary) with arc lengths.
            const int samples = 240;
            var pts = new Vector3[samples + 1];
            var dist = new float[samples + 1];
            for (int i = 0; i <= samples; i++)
            {
                float t = i / (float)samples;
                Vector3 p = Vector3.Lerp(a, b, t) - mid;
                p.y -= sag * 4f * t * (1f - t);
                pts[i] = toLocal * p;
                if (i > 0) dist[i] = dist[i - 1] + (pts[i] - pts[i - 1]).magnitude;
            }

            // Lay links every "step" along the curve, every other one turned 90 degrees.
            float step = 0.16f * S * 1.7f * 2f * 0.72f;
            var list = new List<CombineInstance>();
            int seg = 1, n = 0;
            for (float d = step * 0.5f; d < dist[samples]; d += step, n++)
            {
                while (seg < samples && dist[seg] < d) seg++;
                float f = Mathf.InverseLerp(dist[seg - 1], dist[seg], d);
                Vector3 p = Vector3.Lerp(pts[seg - 1], pts[seg], f);
                Vector3 tan = (pts[seg] - pts[seg - 1]).normalized;
                Quaternion rot = Quaternion.LookRotation(tan, Vector3.up) * Quaternion.Euler(0f, 0f, (n % 2) * 90f) * Quaternion.Euler(0f, 90f, 0f);
                list.Add(new CombineInstance { mesh = link, transform = Matrix4x4.TRS(p, rot, Vector3.one) });
            }
            var mesh = new Mesh { name = "MC_Chain", indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(list.ToArray(), true, true);
            mesh.RecalculateBounds();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            var sway = go.AddComponent<AltarMotion>();
            sway.Sway = 1.5f + Rand(seed) * 1.5f;
            sway.SwaySpeed = 0.12f + Rand(seed + 9) * 0.08f;
            sway.MadnessSpeedUp = 4f;
        }

        private static void AddCandleCluster(Transform parent, Vector3 pos, float k, System.Random rng, Material wax, Material flame)
        {
            var cluster = new GameObject("Candle Cluster");
            cluster.transform.SetParent(parent, false);
            cluster.transform.localPosition = pos;
            Mesh cyl = PrimitiveMesh(PrimitiveType.Cylinder), sph = PrimitiveMesh(PrimitiveType.Sphere);
            var waxList = new List<CombineInstance>();
            var flameList = new List<CombineInstance>();
            // A puddle of old wax.
            waxList.Add(new CombineInstance { mesh = cyl, transform = Matrix4x4.TRS(new Vector3(0, 0.01f * k, 0), Quaternion.identity, new Vector3(0.5f, 0.01f, 0.42f) * k) });
            int count = 4 + rng.Next(4);
            for (int i = 0; i < count; i++)
            {
                float ang = (float)(rng.NextDouble() * Mathf.PI * 2), r = (float)rng.NextDouble() * 0.2f * k;
                float h = Mathf.Lerp(0.12f, 0.6f, (float)(rng.NextDouble() * rng.NextDouble())) * k * 2f;
                float rad = Mathf.Lerp(0.035f, 0.07f, (float)rng.NextDouble()) * k * 2f;
                var p = new Vector3(Mathf.Cos(ang) * r, 0f, Mathf.Sin(ang) * r);
                Quaternion tilt = Quaternion.Euler((float)(rng.NextDouble() * 10 - 5), 0f, (float)(rng.NextDouble() * 10 - 5));
                // Unity's cylinder is 2 units tall with its pivot in the middle.
                waxList.Add(new CombineInstance { mesh = cyl, transform = Matrix4x4.TRS(p + tilt * Vector3.up * (h * 0.5f), tilt, new Vector3(rad, h * 0.5f, rad)) });
                // Drip of wax down one side.
                waxList.Add(new CombineInstance { mesh = sph, transform = Matrix4x4.TRS(p + tilt * new Vector3(rad * 0.4f, h * 0.7f, 0f), tilt, new Vector3(rad * 0.7f, h * 0.45f, rad * 0.7f)) });
                Vector3 tip = p + tilt * Vector3.up * (h + 0.05f * k);
                flameList.Add(new CombineInstance { mesh = sph, transform = Matrix4x4.TRS(tip, tilt, new Vector3(0.045f, 0.11f, 0.045f) * k * 2f) });
            }
            var waxGo = Combined(cluster.transform, "Wax", waxList, wax);
            waxGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            var flameGo = Combined(cluster.transform, "Flames", flameList, flame);
            flameGo.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;
            Glow(flameGo, 0.15f, 3f, 0.8f, 0.6f, 0f);
        }

        // ------------------------------------------------------------------ particles

        private static ParticleSystem Particles(Transform parent, string name, Vector3 pos, Quaternion rot, Vector3 box, Material m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = rot;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var shape = ps.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = box;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = m;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        private static void SetupParticles(ParticleSystem ps, float rate, int max, Vector2 life, Vector2 speed, Vector2 size,
                                           Color a, Color b, float gravity, float noise)
        {
            var main = ps.main;
            main.loop = true;
            main.prewarm = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startColor = new ParticleSystem.MinMaxGradient(a, b);
            main.maxParticles = max;
            main.gravityModifier = gravity;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission;
            em.enabled = true;
            em.rateOverTime = rate;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = new ParticleSystem.MinMaxGradient(g);
            if (noise > 0f)
            {
                var n = ps.noise;
                n.enabled = true;
                n.strength = noise;
                n.frequency = 0.25f;
            }
            ps.Play();
        }

        // ------------------------------------------------------------------ helpers

        private static Transform Group(Transform parent, string name)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            return t;
        }

        private static AltarGlow Glow(GameObject go, float pulse, float speed, float flicker, float madness, float blackoutKeep)
        {
            var g = go.AddComponent<AltarGlow>();
            g.Pulse = pulse; g.Speed = speed; g.Flicker = flicker; g.Madness = madness; g.BlackoutKeep = blackoutKeep;
            return g;
        }

        private static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material m, bool shadows)
        {
            var go = Prim(PrimitiveType.Cube, parent, name, pos, size, m);
            if (!shadows) go.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off;
            return go;
        }

        private static GameObject Prim(PrimitiveType type, Transform parent, string name, Vector3 pos, Vector3 size, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            UnityUtil.SafeDestroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go;
        }

        private static GameObject Quad(Transform parent, string name, float length, float width, float repeat, Material m)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = StripMesh(length, width, repeat);
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = m;
            mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.receiveShadows = false;
            return go;
        }

        private static GameObject Combined(Transform parent, string name, List<CombineInstance> parts, Material m)
        {
            var mesh = new Mesh { name = "MC_" + name.Replace(' ', '_'), indexFormat = IndexFormat.UInt32 };
            mesh.CombineMeshes(parts.ToArray(), true, true);
            mesh.RecalculateBounds();
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = m;
            return go;
        }

        private static readonly Dictionary<PrimitiveType, Mesh> primMeshes = new Dictionary<PrimitiveType, Mesh>();

        private static Mesh PrimitiveMesh(PrimitiveType type)
        {
            Mesh m;
            if (primMeshes.TryGetValue(type, out m) && m != null) return m;
            var go = GameObject.CreatePrimitive(type);
            m = go.GetComponent<MeshFilter>().sharedMesh;
            UnityUtil.SafeDestroy(go);
            primMeshes[type] = m;
            return m;
        }

        private static float Rand(int seed)
        {
            return (float)new System.Random(seed * 7919 + 3).NextDouble();
        }

        // ------------------------------------------------------------------ meshes

        /// <summary>A flat, upward-facing quad: length along local X, width along Z, U repeating along the length.</summary>
        public static Mesh StripMesh(float length, float width, float repeat)
        {
            float hx = length * 0.5f, hz = width * 0.5f;
            var m = new Mesh { name = "MC_Strip" };
            m.vertices = new[] { new Vector3(-hx, 0, -hz), new Vector3(hx, 0, -hz), new Vector3(-hx, 0, hz), new Vector3(hx, 0, hz) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(repeat, 0), new Vector2(0, 1), new Vector2(repeat, 1) };
            m.triangles = new[] { 0, 2, 1, 1, 2, 3 };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A cone along +Y, base radius 1 at y=0, tip at y=1.</summary>
        private static Mesh Cone(int sides)
        {
            var v = new List<Vector3>(); var t = new List<int>(); var uv = new List<Vector2>();
            for (int i = 0; i < sides; i++)
            {
                float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
                int b = v.Count;
                v.Add(new Vector3(Mathf.Cos(a0), 0, Mathf.Sin(a0)));
                v.Add(new Vector3(0, 1, 0));
                v.Add(new Vector3(Mathf.Cos(a1), 0, Mathf.Sin(a1)));
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(0.5f, 1)); uv.Add(new Vector2(1, 0));
                t.Add(b); t.Add(b + 1); t.Add(b + 2);
            }
            var m = new Mesh { name = "MC_Cone" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

        /// <summary>A torus in the XY plane, stretched along X (a chain link).</summary>
        private static Mesh Torus(float major, float minor, float stretch, int seg, int ring)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>();
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2f / seg;
                var c = new Vector3(Mathf.Cos(a) * major * stretch, Mathf.Sin(a) * major, 0f);
                var outDir = new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f);
                for (int j = 0; j <= ring; j++)
                {
                    float b = j * Mathf.PI * 2f / ring;
                    Vector3 d = outDir * Mathf.Cos(b) + Vector3.forward * Mathf.Sin(b);
                    v.Add(c + d * minor);
                    n.Add(d);
                }
            }
            for (int i = 0; i < seg; i++)
                for (int j = 0; j < ring; j++)
                {
                    int a = i * (ring + 1) + j, b = (i + 1) * (ring + 1) + j;
                    t.Add(a); t.Add(b); t.Add(a + 1);
                    t.Add(a + 1); t.Add(b); t.Add(b + 1);
                }
            var m = new Mesh { name = "MC_ChainLink" };
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0);
            m.RecalculateBounds();
            return m;
        }

        /// <summary>
        /// A tapered obelisk standing on y=0: square body (baseW to topW over bodyH), a pyramid tip,
        /// and a long spike below y=0 hanging into the void. UVs are in board squares.
        /// </summary>
        private static Mesh Obelisk(float baseW, float topW, float bodyH, float tipH, float spikeH, float S)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            float b = baseW * 0.5f, tp = topW * 0.5f;
            Vector3[] lo = { new Vector3(-b, 0, -b), new Vector3(b, 0, -b), new Vector3(b, 0, b), new Vector3(-b, 0, b) };
            Vector3[] hi = { new Vector3(-tp, bodyH, -tp), new Vector3(tp, bodyH, -tp), new Vector3(tp, bodyH, tp), new Vector3(-tp, bodyH, tp) };
            var apex = new Vector3(0, bodyH + tipH, 0);
            var bottom = new Vector3(0, -spikeH, 0);
            for (int i = 0; i < 4; i++)
            {
                int j = (i + 1) % 4;
                // Body side (outward winding).
                AddQuad(v, uv, t, lo[i], lo[j], hi[j], hi[i], baseW / S, bodyH / S);
                AddTri(v, uv, t, hi[i], hi[j], apex, topW / S, tipH / S);
                AddTri(v, uv, t, lo[j], lo[i], bottom, baseW / S, spikeH / S);
            }
            var m = new Mesh { name = "MC_Obelisk" };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(t, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            return m;
        }

        private static void AddQuad(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float uMax, float vMax)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c); v.Add(d);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(uMax, 0)); uv.Add(new Vector2(uMax, vMax)); uv.Add(new Vector2(0, vMax));
            // Clockwise seen from outside (Unity's front face).
            t.Add(i); t.Add(i + 2); t.Add(i + 1);
            t.Add(i); t.Add(i + 3); t.Add(i + 2);
        }

        private static void AddTri(List<Vector3> v, List<Vector2> uv, List<int> t, Vector3 a, Vector3 b, Vector3 c, float uMax, float vMax)
        {
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(uMax, 0)); uv.Add(new Vector2(uMax * 0.5f, vMax));
            t.Add(i); t.Add(i + 2); t.Add(i + 1);
        }
    }
}
