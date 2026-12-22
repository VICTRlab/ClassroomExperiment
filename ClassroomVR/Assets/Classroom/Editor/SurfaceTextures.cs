using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ClassroomVR
{
    /// Draws the few surface textures the original scene lacked. All tile seamlessly.
    public static class SurfaceTextures
    {
        public const string Dir = "Assets/Classroom/Textures";
        static float Hash(int x, int y, int s) { unchecked { uint h = (uint)(x * 374761393 + y * 668265263 + s * 974634777); h = (h ^ (h >> 13)) * 1274126177; return ((h ^ (h >> 16)) & 0xFFFFFF) / 16777215f; } }
        /// Value noise that repeats every "period" cells.
        static float Noise(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period; int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y); float fx = Mathf.SmoothStep(0, 1, x - x0), fy = Mathf.SmoothStep(0, 1, y - y0); int W(int i) => ((i % period) + period) % period;
            return Mathf.Lerp(Mathf.Lerp(Hash(W(x0), W(y0), seed), Hash(W(x0 + 1), W(y0), seed), fx), Mathf.Lerp(Hash(W(x0), W(y0 + 1), seed), Hash(W(x0 + 1), W(y0 + 1), seed), fx), fy);
        }
        static float Fbm(float u, float v, int period, int octaves, int seed) { float s = 0, a = 0.5f, t = 0; for (int i = 0; i < octaves; i++) { s += a * Noise(u, v, period << i, seed + i); t += a; a *= 0.5f; } return s / t; }

        static void Save(string name, int w, int h, Func<float, float, Color> f, bool normal = false, bool clamp = false)
        {
            string p = $"{Dir}/{name}.png"; var px = new Color[w * h]; System.Threading.Tasks.Parallel.For(0, h, y => { for (int x = 0; x < w; x++) px[y * w + x] = f((x + 0.5f) / w, (y + 0.5f) / h); });
            var t = new Texture2D(w, h, TextureFormat.RGB24, false); t.SetPixels(px); File.WriteAllBytes(p, t.EncodeToPNG()); AssetDatabase.ImportAsset(p);
            var i = (TextureImporter)AssetImporter.GetAtPath(p); i.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; if (clamp) i.wrapModeV = TextureWrapMode.Clamp; i.SaveAndReimport();
        }
        static Func<float, float, Color> Normal(Func<float, float, float> height, float strength, int size) => (u, v) =>
        {
            float e = 1f / size; Vector3 n = new Vector3((height(u - e, v) - height(u + e, v)) * strength, (height(u, v - e) - height(u, v + e)) * strength, 1).normalized; return new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f);
        };

        public static void Make()
        {
            Directory.CreateDirectory(Dir); if (File.Exists(Dir + "/Sky.png")) return;
            // Painted plaster: soft roller texture.
            Save("Plaster_N", 512, 512, Normal((u, v) => Fbm(u, v, 48, 3, 5) + 0.6f * Fbm(u, v, 6, 2, 9), 2.2f, 512), true);
            // Acoustic ceiling tile, one 60 cm tile per repeat.
            float Hole(float u, float v) { float g = 34; int x = Mathf.FloorToInt(u * g), y = Mathf.FloorToInt(v * g); float a = (Hash(x, y, 3) - 0.5f) * 0.6f, b = (Hash(x, y, 4) - 0.5f) * 0.6f, r = 0.08f + 0.2f * Hash(x, y, 5); float dx = u * g - x - 0.5f - a, dy = v * g - y - 0.5f - b; return Mathf.SmoothStep(0, 1, (r - Mathf.Sqrt(dx * dx + dy * dy)) * 9); }
            Save("CeilingTile", 512, 512, (u, v) => { float g = 0, c = 0.86f + 0.05f * Fbm(u, v, 24, 3, 7) - 0.34f * Hole(u, v) * (1 - g); c = Mathf.Lerp(c, 0.93f, g); return new Color(c, c, c); });
            Save("CeilingTile_N", 512, 512, Normal((u, v) => Mathf.Lerp(0.6f - 0.5f * Hole(u, v) + 0.1f * Fbm(u, v, 48, 2, 8), 0.9f, 0), 1.6f, 512), true);
            Save("Grass", 512, 512, (u, v) => { float n = Fbm(u, v, 8, 6, 21), f = Hash((int)(u * 512), (int)(v * 512), 22); return Color.Lerp(new Color(0.17f, 0.26f, 0.09f), new Color(0.40f, 0.48f, 0.20f), Mathf.Clamp01(n * 1.1f - 0.15f + (f - 0.5f) * 0.3f)); });
            // Blue sky with light cloud; the lower half fades to haze.
            Save("Sky", 2048, 1024, (u, v) =>
            {
                float el = (v - 0.5f) * 2; Color sky = Color.Lerp(new Color(0.78f, 0.87f, 0.95f), new Color(0.25f, 0.47f, 0.78f), Mathf.Pow(Mathf.Clamp01(el * 1.6f), 0.6f)); if (el < 0) sky = Color.Lerp(new Color(0.78f, 0.87f, 0.95f), new Color(0.52f, 0.55f, 0.50f), Mathf.Clamp01(-el * 8));
                float c = Fbm(u, Mathf.Pow(Mathf.Clamp01(el), 0.55f), 7, 6, 31), a = Mathf.SmoothStep(0.50f, 0.74f, c) * Mathf.SmoothStep(0.02f, 0.16f, el); a = Mathf.SmoothStep(0, 1, Mathf.Clamp01((c - 0.50f) / 0.24f)) * Mathf.Clamp01((el - 0.02f) / 0.14f);
                return Color.Lerp(sky, Color.Lerp(new Color(0.80f, 0.84f, 0.89f), Color.white, Mathf.Clamp01((c - 0.5f) * 4)), a * 0.9f);
            }, false, true);
        }
    }
}
