using System;
using System.IO;
using UnityEditor;
using UnityEngine;

// Paints the game's seamless textures (albedo + normal map) in code and saves them as PNGs.
public static class TextureGenerator
{
    public const string Folder = "Assets/Textures";

    public struct TextureSet
    {
        public Texture2D albedo;
        public Texture2D normal;
    }

    delegate void Painter(float u, float v, out Color albedo, out float height);

    public static TextureSet Grass() => Generate("Grass", 512, 2f, PaintGrass);
    public static TextureSet Stone() => Generate("Stone", 512, 4f, PaintStone);
    public static TextureSet Metal() => Generate("Metal", 512, 3f, PaintMetal);
    public static TextureSet Wood() => Generate("Wood", 512, 3f, PaintWood);
    public static TextureSet Hazard() => Generate("Hazard", 512, 2f, PaintHazard);
    public static TextureSet BoxFace() => Generate("BoxFace", 256, 4f, PaintBoxFace);
    public static TextureSet ButtonPlate() => Generate("ButtonPlate", 256, 3f, PaintButton);
    public static TextureSet LabPanels() => Generate("LabPanels", 512, 4f, PaintLabPanels);
    public static TextureSet Snow() => Generate("Snow", 512, 2f, PaintSnow);
    public static TextureSet Ice() => Generate("Ice", 512, 1.5f, PaintIce);

    // Soft white snow with gentle drifts and a few glinting crystals.
    static void PaintSnow(float u, float v, out Color albedo, out float height)
    {
        float drifts = Fbm(u, v, 4, 4, 81);
        float grain = Fbm(u, v, 64, 2, 82);
        float sparkle = Smooth(0.86f, 0.9f, Fbm(u, v, 128, 1, 83));
        float shade = 0.86f + drifts * 0.1f + grain * 0.04f;
        albedo = new Color(shade * 0.96f, shade * 0.98f, shade, 1f);
        albedo = Color.Lerp(albedo, Color.white, sparkle * 0.6f);
        albedo.a = 1f;
        height = drifts * 0.7f + grain * 0.3f;
    }

    // Pale blue ice with frosty patches and thin white cracks.
    static void PaintIce(float u, float v, out Color albedo, out float height)
    {
        float depth = Fbm(u, v, 4, 4, 91);
        float frost = Smooth(0.55f, 0.75f, Fbm(u, v, 8, 4, 92));
        float cracks = Smooth(0.01f, 0f, Mathf.Abs(Fbm(u, v, 6, 3, 93) - 0.5f));
        var deep = new Color(0.55f, 0.75f, 0.92f);
        var light = new Color(0.82f, 0.92f, 1f);
        albedo = Color.Lerp(deep, light, depth);
        albedo = Color.Lerp(albedo, new Color(0.93f, 0.96f, 1f), frost * 0.5f);
        albedo = Color.Lerp(albedo, Color.white, cracks * 0.8f);
        albedo.a = 1f;
        height = 0.5f - cracks * 0.4f + frost * 0.1f;
    }

    // Clean square wall/floor panels with thin seams, for the test-chamber look.
    static void PaintLabPanels(float u, float v, out Color albedo, out float height)
    {
        const int panels = 2;
        float pu = u * panels, pv = v * panels;
        int iu = Mathf.FloorToInt(pu), iv = Mathf.FloorToInt(pv);
        float fx = pu - iu, fy = pv - iv;

        float edge = Mathf.Min(Mathf.Min(fx, 1f - fx), Mathf.Min(fy, 1f - fy)) / panels;
        float seam = Smooth(0.004f, 0.012f, edge);
        float bevel = Smooth(0.012f, 0.03f, edge);
        float tone = Hash(iu, iv, 71);
        float grime = Fbm(u, v, 16, 4, 72);

        float shade = (0.9f + tone * 0.07f) * (0.94f + grime * 0.08f) * Mathf.Lerp(0.82f, 1f, bevel);
        albedo = Color.Lerp(new Color(0.2f, 0.21f, 0.23f), new Color(shade, shade, shade), seam);
        albedo.a = 1f;
        height = seam * (0.6f + bevel * 0.4f);
    }

    static void PaintGrass(float u, float v, out Color albedo, out float height)
    {
        float broad = Fbm(u, v, 4, 4, 11);
        float blades = Fbm(u, v, 64, 2, 12);
        float clumps = Fbm(u, v, 16, 3, 13);
        var dark = new Color(0.20f, 0.38f, 0.13f);
        var light = new Color(0.46f, 0.66f, 0.24f);
        albedo = Color.Lerp(dark, light, Mathf.Clamp01(broad * 0.7f + blades * 0.5f - 0.1f));
        albedo *= 0.88f + clumps * 0.24f;
        // Small dry patches.
        float dry = Smooth(0.62f, 0.75f, Fbm(u, v, 8, 3, 14));
        albedo = Color.Lerp(albedo, new Color(0.58f, 0.6f, 0.3f), dry * 0.45f);
        albedo.a = 1f;
        height = blades * 0.6f + clumps * 0.4f;
    }

    static void PaintStone(float u, float v, out Color albedo, out float height)
    {
        const int rows = 4, cols = 2;
        const float mortar = 0.012f;

        float rowF = v * rows;
        int row = Mathf.FloorToInt(rowF);
        float colF = u * cols + (row % 2) * 0.5f;
        int col = Mod(Mathf.FloorToInt(colF), cols);
        float fx = colF - Mathf.Floor(colF);
        float fy = rowF - row;

        float edge = Mathf.Min(Mathf.Min(fx, 1f - fx) / cols, Mathf.Min(fy, 1f - fy) / rows);
        float bevel = Smooth(mortar, mortar + 0.025f, edge);
        float tone = Hash(col, Mod(row, rows), 21);
        float grain = Fbm(u, v, 32, 4, 22);
        // Thin cracks along the noise's mid contour.
        float cracks = Smooth(0.012f, 0f, Mathf.Abs(Fbm(u, v, 8, 3, 23) - 0.5f)) * Smooth(0.55f, 0.7f, Fbm(u, v, 4, 2, 24));

        var stone = new Color(0.64f, 0.62f, 0.58f) * (0.82f + tone * 0.3f) * (0.85f + grain * 0.3f);
        var mortarColor = new Color(0.34f, 0.32f, 0.3f);
        albedo = Color.Lerp(mortarColor, stone, bevel) * (1f - cracks * 0.25f);
        albedo.a = 1f;
        height = bevel * (0.75f + grain * 0.25f) - cracks * 0.15f;
    }

    static void PaintMetal(float u, float v, out Color albedo, out float height)
    {
        const float border = 0.09f;
        float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
        float brushed = Fbm(u, v, 8, 128, 2, 31);

        if (edge < border)
        {
            // Hazard stripes around the rim.
            bool stripe = Mod(Mathf.FloorToInt((u + v) * 14f), 2) == 0;
            float wear = Fbm(u, v, 32, 3, 32);
            albedo = (stripe ? new Color(0.95f, 0.95f, 0.95f) : new Color(0.12f, 0.12f, 0.13f)) * (0.85f + wear * 0.2f);
            height = 1f;
        }
        else
        {
            float groove = Mathf.Min(Mathf.Abs(u - 0.5f), Mathf.Abs(v - 0.5f));
            float grooveShade = Smooth(0.004f, 0.012f, groove);
            albedo = new Color(0.78f, 0.79f, 0.8f) * (0.88f + brushed * 0.16f) * (0.6f + grooveShade * 0.4f);
            height = 0.7f * grooveShade;

            // Rivets near the inner corners of each quarter panel.
            float qu = Mathf.Repeat(u * 2f, 1f), qv = Mathf.Repeat(v * 2f, 1f);
            float rx = Mathf.Min(qu, 1f - qu), ry = Mathf.Min(qv, 1f - qv);
            float rivet = new Vector2(rx - 0.26f, ry - 0.26f).magnitude;
            if (rivet < 0.03f)
            {
                float dome = 1f - rivet / 0.03f;
                albedo *= 0.9f + dome * 0.25f;
                height += dome * 0.3f;
            }
        }
        float rim = Smooth(border - 0.01f, border, edge) * Smooth(border + 0.01f, border, edge);
        albedo *= 1f - rim * 0.5f;
        albedo.a = 1f;
    }

    static void PaintWood(float u, float v, out Color albedo, out float height)
    {
        const int planks = 4;
        float plankF = v * planks;
        int plank = Mathf.FloorToInt(plankF);
        float fy = plankF - plank;
        float offset = Hash(plank, 0, 41);

        float warp = Fbm(u, v, 4, 3, 42) * 0.6f;
        float grain = Mathf.Sin((v * planks * 6f + warp * 8f + offset * 10f) * Mathf.PI * 2f) * 0.5f + 0.5f;
        float fibres = Fbm(u, v, 16, 64, 2, 43 + plank * 7);
        float gap = Smooth(0f, 0.06f, Mathf.Min(fy, 1f - fy));

        var dark = new Color(0.36f, 0.22f, 0.12f);
        var light = new Color(0.66f, 0.46f, 0.27f);
        albedo = Color.Lerp(dark, light, grain * 0.5f + fibres * 0.35f + offset * 0.2f) * (0.45f + gap * 0.55f);
        albedo.a = 1f;
        height = gap * (0.8f + grain * 0.2f);
    }

    static void PaintHazard(float u, float v, out Color albedo, out float height)
    {
        bool stripe = Mod(Mathf.FloorToInt((u + v) * 4f), 2) == 0;
        float wear = Fbm(u, v, 32, 4, 51);
        float scratches = Smooth(0.7f, 0.75f, Fbm(u, v, 8, 64, 2, 52));
        var yellow = new Color(0.95f, 0.72f, 0.12f);
        var dark = new Color(0.16f, 0.16f, 0.17f);
        albedo = (stripe ? yellow : dark) * (0.82f + wear * 0.25f);
        albedo = Color.Lerp(albedo, new Color(0.6f, 0.6f, 0.6f), scratches * 0.5f);
        albedo.a = 1f;
        height = 0.5f + wear * 0.2f - scratches * 0.3f;
    }

    static void PaintBoxFace(float u, float v, out Color albedo, out float height)
    {
        float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
        float bevel = Smooth(0f, 0.1f, edge);
        float soft = Fbm(u, v, 8, 3, 61);
        float shade = Mathf.Lerp(0.62f, 1f, bevel) * (0.95f + soft * 0.08f);
        albedo = new Color(shade, shade, shade, 1f);
        height = bevel;
    }

    static void PaintButton(float u, float v, out Color albedo, out float height)
    {
        float r = new Vector2(u - 0.5f, v - 0.5f).magnitude;
        float ring = Smooth(0.012f, 0.0f, Mathf.Abs(r - 0.4f));
        float dome = Smooth(0.4f, 0.0f, r);
        float shade = 0.75f + dome * 0.25f - ring * 0.5f;
        albedo = new Color(shade, shade, shade, 1f);
        height = dome * 0.6f - ring * 0.4f + (r > 0.4f ? 0.2f : 0f);
    }

    static TextureSet Generate(string name, int size, float normalStrength, Painter paint)
    {
        if (!AssetDatabase.IsValidFolder(Folder))
            AssetDatabase.CreateFolder("Assets", "Textures");

        string albedoPath = $"{Folder}/{name}.png";
        string normalPath = $"{Folder}/{name}_Normal.png";

        // Keep existing textures (they may have been edited or replaced); delete them to regenerate.
        var existingAlbedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath);
        var existingNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath);
        if (existingAlbedo != null && existingNormal != null)
            return new TextureSet { albedo = existingAlbedo, normal = existingNormal };

        var colors = new Color32[size * size];
        var heights = new float[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                paint((x + 0.5f) / size, (y + 0.5f) / size, out var albedo, out var h);
                colors[y * size + x] = albedo;
                heights[y * size + x] = h;
            }
        }

        // Normal map from the height field, wrapping at the edges so it tiles.
        var normals = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = heights[y * size + Mod(x + 1, size)] - heights[y * size + Mod(x - 1, size)];
                float dy = heights[Mod(y + 1, size) * size + x] - heights[Mod(y - 1, size) * size + x];
                var n = new Vector3(-dx * normalStrength, -dy * normalStrength, 1f).normalized;
                normals[y * size + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
            }
        }

        Save(colors, size, albedoPath, isNormal: false);
        Save(normals, size, normalPath, isNormal: true);

        return new TextureSet
        {
            albedo = AssetDatabase.LoadAssetAtPath<Texture2D>(albedoPath),
            normal = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath),
        };
    }

    static void Save(Color32[] pixels, int size, string path, bool isNormal)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false, isNormal);
        tex.SetPixels32(pixels);
        tex.Apply();
        File.WriteAllBytes(path, tex.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(tex);

        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var importer = (TextureImporter)AssetImporter.GetAtPath(path);
        importer.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.anisoLevel = 8;
        importer.mipmapEnabled = true;
        importer.SaveAndReimport();
    }

    // Seamless value noise: the lattice wraps every `period` cells, so the result tiles over 0..1.
    static float Fbm(float u, float v, int period, int octaves, int seed) => Fbm(u, v, period, period, octaves, seed);

    // Separate periods along u and v give stretched noise (brushed metal, wood fibres) that still tiles.
    static float Fbm(float u, float v, int periodU, int periodV, int octaves, int seed)
    {
        float sum = 0f, amp = 0.5f, norm = 0f;
        for (int o = 0; o < octaves; o++)
        {
            sum += ValueNoise(u * periodU, v * periodV, periodU, periodV, seed + o * 101) * amp;
            norm += amp;
            amp *= 0.5f;
            periodU *= 2;
            periodV *= 2;
        }
        return sum / norm;
    }

    static float ValueNoise(float x, float y, int periodX, int periodY, int seed)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);

        float a = Hash(Mod(x0, periodX), Mod(y0, periodY), seed);
        float b = Hash(Mod(x0 + 1, periodX), Mod(y0, periodY), seed);
        float c = Hash(Mod(x0, periodX), Mod(y0 + 1, periodY), seed);
        float d = Hash(Mod(x0 + 1, periodX), Mod(y0 + 1, periodY), seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    static float Hash(int x, int y, int seed)
    {
        unchecked
        {
            int h = x * 374761393 + y * 668265263 + seed * 1442695041;
            h = (h ^ (h >> 13)) * 1274126177;
            h ^= h >> 16;
            return (h & 0x7fffffff) / (float)int.MaxValue;
        }
    }

    static int Mod(int a, int m) => ((a % m) + m) % m;

    // Shader-style smoothstep: 0 at edge0, 1 at edge1 (Mathf.SmoothStep is an interpolation, not this).
    static float Smooth(float edge0, float edge1, float x)
    {
        float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return t * t * (3f - 2f * t);
    }
}
