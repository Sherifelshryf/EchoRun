using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;

namespace EchoRun.EditorTools
{
    /// <summary>
    /// The app icon, drawn in code in the game's own look: the cyan orb with its glow, a dotted trail and the violet
    /// echo ring on the dark arena grid. Sets the default icon and Android's adaptive (background + foreground), round
    /// and legacy icons. Files are rewritten only when their pixels change.
    /// </summary>
    public static partial class GameSceneBuilder
    {
        private const string IconFolder = "Assets/Art/Icon";

        private enum IconLayer
        {
            /// <summary>Background and artwork together (legacy, round and default icons).</summary>
            Full,

            /// <summary>Adaptive icon background: the arena floor and grid, edge to edge.</summary>
            Background,

            /// <summary>Adaptive icon foreground: the artwork on transparency, inside the launcher's safe zone.</summary>
            Foreground,
        }

        private static void ApplyAppIcon(GameConfig config)
        {
            EnsureFolder(IconFolder);
            Texture2D full = WriteIcon("AppIcon", 1024, config, IconLayer.Full);
            Texture2D background = WriteIcon("AppIconBackground", 432, config, IconLayer.Background);
            Texture2D foreground = WriteIcon("AppIconForeground", 432, config, IconLayer.Foreground);

            PlayerSettings.SetIcons(NamedBuildTarget.Unknown, new[] { full }, IconKind.Application);
            foreach (PlatformIconKind kind in PlayerSettings.GetSupportedIconKinds(NamedBuildTarget.Android))
            {
                bool adaptive = kind.ToString().Contains("Adaptive");
                PlatformIcon[] icons = PlayerSettings.GetPlatformIcons(NamedBuildTarget.Android, kind);
                foreach (PlatformIcon icon in icons)
                {
                    if (adaptive)
                    {
                        // Layer 0 is the background, layer 1 the foreground (checked in the built APK's resources).
                        icon.SetTextures(background, foreground);
                    }
                    else
                    {
                        icon.SetTexture(full);
                    }
                }

                PlayerSettings.SetPlatformIcons(NamedBuildTarget.Android, kind, icons);
            }
        }

        private static Texture2D WriteIcon(string name, int size, GameConfig config, IconLayer layer)
        {
            var pixels = new Color[size * size];
            Color cyan = config.playerColor;
            Color violet = config.echoColor;
            violet.a = 1f;
            // The artwork fills the full icon, but only the central ~61% of an adaptive foreground is always shown.
            float contentScale = layer == IconLayer.Foreground ? 0.72f : 0.94f;
            float pixel = 2f / size;
            Vector2[] dots = TrailDots(7);

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = (x + 0.5f) / size * 2f - 1f;
                    float v = (y + 0.5f) / size * 2f - 1f;
                    Color c = layer == IconLayer.Foreground ? new Color(0f, 0f, 0f, 0f) : IconBackground(u, v, pixel);
                    if (layer != IconLayer.Background)
                    {
                        c = IconArtwork(c, u / contentScale, v / contentScale, pixel / contentScale, cyan, violet, dots);
                    }

                    pixels[y * size + x] = c;
                }
            }

            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.SetPixels(pixels);
            texture.Apply();
            byte[] png = texture.EncodeToPNG();
            Object.DestroyImmediate(texture);

            string assetPath = IconFolder + "/" + name + ".png";
            string fullPath = Path.Combine(Path.GetDirectoryName(Application.dataPath), assetPath);
            if (!File.Exists(fullPath) || !BytesEqual(File.ReadAllBytes(fullPath), png))
            {
                File.WriteAllBytes(fullPath, png);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            importer.textureType = TextureImporterType.Default;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = layer == IconLayer.Foreground;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(assetPath);
        }

        // Dark arena floor with a soft blue centre and a faint grid.
        private static Color IconBackground(float u, float v, float pixel)
        {
            float r = Mathf.Sqrt(u * u + v * v);
            Color c = Color.Lerp(new Color(0.07f, 0.1f, 0.26f, 1f), new Color(0.015f, 0.02f, 0.07f, 1f), Mathf.SmoothStep(0f, 1f, r / 1.35f));
            const float cell = 2f / 6f;
            float gx = Mathf.Abs(Mathf.Repeat(u + 1f, cell) - cell * 0.5f);
            float gy = Mathf.Abs(Mathf.Repeat(v + 1f, cell) - cell * 0.5f);
            float halfLine = pixel * 1.5f;
            float line = Mathf.Max(Coverage(halfLine - (cell * 0.5f - gx), pixel), Coverage(halfLine - (cell * 0.5f - gy), pixel));
            return Over(c, new Color(0.35f, 0.55f, 1f, 0.13f * line));
        }

        private static readonly Vector2 IconEcho = new Vector2(-0.42f, -0.36f);
        private static readonly Vector2 IconOrb = new Vector2(0.36f, 0.34f);
        private static readonly Vector2 IconBend = new Vector2(-0.02f, -0.62f);

        // Trail dot centres between the echo ring and the orb, evenly spaced along the curve.
        private static Vector2[] TrailDots(int count)
        {
            const int samples = 128;
            var points = new Vector2[samples + 1];
            var length = new float[samples + 1];
            for (int i = 0; i <= samples; i++)
            {
                float t = (float)i / samples;
                points[i] = (1f - t) * (1f - t) * IconEcho + 2f * (1f - t) * t * IconBend + t * t * IconOrb;
                length[i] = i == 0 ? 0f : length[i - 1] + (points[i] - points[i - 1]).magnitude;
            }

            var dots = new Vector2[count];
            float from = length[samples] * 0.27f;
            float to = length[samples] * 0.82f;
            for (int d = 0, i = 0; d < count; d++)
            {
                float target = Mathf.Lerp(from, to, (float)d / (count - 1));
                while (i < samples && length[i + 1] < target)
                {
                    i++;
                }

                float span = Mathf.Max(1e-6f, length[i + 1] - length[i]);
                dots[d] = Vector2.Lerp(points[i], points[i + 1], (target - length[i]) / span);
            }

            return dots;
        }

        // The menu legend in one picture: your echo (violet ring) bottom-left, your trail dipping and rising to you
        // (the cyan orb) top-right.
        private static Color IconArtwork(Color c, float u, float v, float pixel, Color cyan, Color violet, Vector2[] dots)
        {
            Vector2 echo = IconEcho;
            Vector2 orb = IconOrb;
            var p = new Vector2(u, v);

            c = Over(c, WithAlpha(violet, 0.55f * Glow((p - echo).magnitude, 0.55f)));
            c = Over(c, WithAlpha(cyan, 0.65f * Glow((p - orb).magnitude, 0.7f)));

            // Dotted trail: bigger and bluer toward the orb.
            for (int i = 0; i < dots.Length; i++)
            {
                float t = (float)i / (dots.Length - 1);
                float radius = Mathf.Lerp(0.03f, 0.05f, t);
                float dot = Coverage(radius - (p - dots[i]).magnitude, pixel);
                c = Over(c, WithAlpha(Color.Lerp(violet, cyan, t), 0.9f * dot));
            }

            // Echo: a ring with a faint core.
            float d = (p - echo).magnitude;
            c = Over(c, WithAlpha(violet, 0.45f * Coverage(0.07f - d, pixel)));
            c = Over(c, WithAlpha(violet, Coverage(0.045f - Mathf.Abs(d - 0.2f), pixel)));

            // Player orb: solid with a bright centre.
            float o = (p - orb).magnitude;
            c = Over(c, WithAlpha(cyan, Coverage(0.24f - o, pixel)));
            c = Over(c, WithAlpha(Color.white, 0.55f * Coverage(0.1f - o, pixel * 6f)));
            return c;
        }

        // 0..1 edge coverage from a signed distance (positive inside), anti-aliased over about one pixel.
        private static float Coverage(float signedDistance, float pixel)
        {
            return Mathf.Clamp01(signedDistance / pixel + 0.5f);
        }

        private static float Glow(float distance, float reach)
        {
            float t = Mathf.Clamp01(1f - distance / reach);
            return t * t * t;
        }

        // Straight-alpha "over" compositing.
        private static Color Over(Color under, Color top)
        {
            float a = top.a + under.a * (1f - top.a);
            if (a <= 0f)
            {
                return new Color(0f, 0f, 0f, 0f);
            }

            Color rgb = (top * top.a + under * under.a * (1f - top.a)) / a;
            rgb.a = a;
            return rgb;
        }
    }
}
