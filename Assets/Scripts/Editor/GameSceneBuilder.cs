using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EchoRun.EditorTools
{
    /// <summary>
    /// Generates the game scene, prefabs, placeholder sprites and required project settings from code,
    /// so the scene is reproducible and nothing depends on hand-edited YAML.
    /// Menu: Echo Run > Rebuild Game Scene. Batch mode: -executeMethod EchoRun.EditorTools.GameSceneBuilder.BuildFromCommandLine
    /// </summary>
    public static class GameSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Game.unity";
        private const string ConfigPath = "Assets/Settings/GameConfig.asset";
        private const string SpriteFolder = "Assets/Art/Sprites";
        private const string MaterialFolder = "Assets/Art/Materials";
        private const string PrefabFolder = "Assets/Prefabs";
        private const string SpriteMaterialPath = MaterialFolder + "/SpriteUnlit.mat";
        private const string FxMaterialPath = MaterialFolder + "/FxUnlit.mat";
        private const string RouteMaterialPath = MaterialFolder + "/RouteLine.mat";
        private const string UnlitSpriteShaderPath = "Packages/com.unity.render-pipelines.universal/Shaders/2D/Sprite-Unlit-Default.shader";

        // Sorting orders; higher draws on top.
        private const int FloorOrder = -10;
        private const int GridOrder = -9;
        private const int BorderGlowOrder = -6;
        private const int BorderOrder = -5;
        private const int RouteOrder = -3;
        private const int PickupOrder = 0;
        private const int EchoOrder = 5;
        private const int PlayerOrder = 10;
        private const int FxOrder = 20;

        private const int BurstPoolSize = 10;
        private const int PopupPoolSize = 6;

        // FrameGlow: 64 px texture with 16 px slices; each slice spans this many world units (the glow line sits
        // in its middle, so Arena.glowReach must be half of this).
        private const float FrameGlowSliceWorld = 0.6f;

        // Used for the edit-time preview layout and as the CanvasScaler reference resolution.
        private static readonly Vector2 ReferenceResolution = new Vector2(1080f, 1920f);

        private struct SpriteSet
        {
            public Sprite Pixel;
            public Sprite Orb;
            public Sprite Glow;
            public Sprite Ring;
            public Sprite Hex;
            public Sprite Star;
            public Sprite Grid;
            public Sprite LineSoft;
            public Sprite FrameGlow;
            public Sprite Badge;
        }

        private struct Materials
        {
            /// <summary>URP unlit sprite shader, for SpriteRenderers.</summary>
            public Material Sprite;

            /// <summary>Legacy Sprites/Default, for Mesh/Trail renderers (takes colour from material and vertices).</summary>
            public Material Fx;

            public Material Route;
        }

        private struct UiRefs
        {
            public HUDController Hud;
            public RectTransform PopupLayer;
            public Text[] Popups;
            public Text[] OrbLabels;
            public Image Flash;
        }

        [MenuItem("Echo Run/Rebuild Game Scene")]
        private static void BuildFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogWarning("[GameSceneBuilder] Exit Play Mode before rebuilding the scene.");
                return;
            }

            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Build();
        }

        /// <summary>Batch-mode entry point. An exception makes Unity exit with a non-zero code.</summary>
        public static void BuildFromCommandLine()
        {
            Build();
        }

        public static void Build()
        {
            ApplyProjectSettings();
            EnsureFolder("Assets/Scenes");
            EnsureFolder("Assets/Settings");
            EnsureFolder(SpriteFolder);
            EnsureFolder(MaterialFolder);
            EnsureFolder(PrefabFolder);

            // Create the scene before loading assets: NewScene unloads unused assets, which leaves
            // earlier C# references (notably a fresh GameConfig) stale and serialized as null.
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            GameConfig config = LoadOrCreateConfig();
            SpriteSet sprites = GenerateSprites();
            Materials materials = LoadOrCreateMaterials(sprites);

            float orbDiameter = config.playerRadius * 2f;
            GameObject playerPrefab = SavePrefab(CreatePlayer(config, orbDiameter, sprites, materials));
            // The echo replays the player's path, so it shares the player's size.
            GameObject echoPrefab = SavePrefab(CreateEcho(config, orbDiameter, sprites, materials));
            GameObject cellPrefab = SavePrefab(CreatePickup("EnergyCell", CollectibleType.EnergyCell, sprites.Hex,
                config.energyCellColor, config.energyCellRadius * 2.2f, 45f, 0.06f, 1.2f, sprites, materials));
            GameObject sparkPrefab = SavePrefab(CreatePickup("ResonanceSpark", CollectibleType.ResonanceSpark, sprites.Star,
                config.resonanceSparkColor, config.resonanceSparkRadius * 2.8f, 0f, 0.18f, 3f, sprites, materials));
            // Tinted per power-up at spawn time.
            GameObject orbPrefab = SavePrefab(CreatePickup("PowerUpOrb", CollectibleType.PowerUp, sprites.Badge,
                Color.white, config.powerUpOrbRadius * 2.6f, 0f, 0.1f, 2f, sprites, materials));

            Camera cam = CreateCamera(config);
            Arena arena = CreateArena(config, sprites, materials);
            ArenaLayout layout = ArenaLayout.Compute(ReferenceResolution.x, ReferenceResolution.y,
                new Rect(Vector2.zero, ReferenceResolution), config);
            arena.Apply(layout, cam, config.borderThickness);
            Rect bounds = layout.Bounds;

            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            player.transform.position = new Vector3(0f, bounds.yMin + bounds.height * 0.3f, 0f);

            // At runtime the echo starts hidden; in the edit-time scene it sits at a fixed spot so its look can be checked.
            var echo = (GameObject)PrefabUtility.InstantiatePrefab(echoPrefab, scene);
            echo.transform.position = new Vector3(bounds.width * 0.2f, bounds.height * 0.1f, 0f);

            var collectibles = new GameObject("Collectibles").AddComponent<CollectibleSpawner>();
            SetReferences(collectibles,
                ("energyCellPrefab", cellPrefab.GetComponent<Collectible>()),
                ("resonanceSparkPrefab", sparkPrefab.GetComponent<Collectible>()),
                ("powerUpOrbPrefab", orbPrefab.GetComponent<Collectible>()));

            EchoRoute route = CreateRoute(materials);
            UiRefs ui = CreateUI(config, sprites);
            FeedbackController feedback = CreateFeedback(ui, sprites, materials);
            CreateEventSystem();

            var manager = new GameObject("GameManager").AddComponent<GameManager>();
            SetReferences(manager,
                ("config", config),
                ("gameCamera", cam),
                ("arena", arena),
                ("hud", ui.Hud),
                ("player", player.GetComponent<PlayerController>()),
                ("echo", echo.GetComponent<EchoPlayback>()),
                ("collectibles", collectibles),
                ("route", route),
                ("feedback", feedback));

            ValidateReferences(manager);
            ValidateReferences(collectibles);
            ValidateReferences(player.GetComponent<PlayerController>());
            ValidateReferences(echo.GetComponent<EchoPlayback>());
            ValidateReferences(arena);
            ValidateReferences(ui.Hud);
            ValidateReferences(feedback);

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new InvalidOperationException("[GameSceneBuilder] Failed to save " + ScenePath);
            }

            RegisterSceneInBuildSettings();
            AssetDatabase.SaveAssets();
            Debug.Log("[GameSceneBuilder] Built " + ScenePath + " (arena " + bounds.size + " at 1080x1920 preview).");
        }

        // ---------------------------------------------------------------- Project settings

        private static void ApplyProjectSettings()
        {
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.allowedAutorotateToPortrait = true;
            PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
            PlayerSettings.allowedAutorotateToLandscapeLeft = false;
            PlayerSettings.allowedAutorotateToLandscapeRight = false;
            EditorSettings.defaultBehaviorMode = EditorBehaviorMode.Mode2D;

            // Smaller Android download: strip unused managed code and compile IL2CPP for size.
            PlayerSettings.SetManagedStrippingLevel(NamedBuildTarget.Android, ManagedStrippingLevel.Medium);
            PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android, Il2CppCodeGeneration.OptimizeSize);
        }

        private static void RegisterSceneInBuildSettings()
        {
            var scenes = new List<EditorBuildSettingsScene>
            {
                new EditorBuildSettingsScene(ScenePath, true),
            };

            // Keep any other scenes that were listed, but only the game scene ships.
            foreach (EditorBuildSettingsScene existing in EditorBuildSettings.scenes)
            {
                if (existing.path != ScenePath)
                {
                    scenes.Add(new EditorBuildSettingsScene(existing.path, false));
                }
            }

            EditorBuildSettings.scenes = scenes.ToArray();
        }

        // ---------------------------------------------------------------- Assets

        private static void EnsureFolder(string path)
        {
            if (AssetDatabase.IsValidFolder(path))
            {
                return;
            }

            int slash = path.LastIndexOf('/');
            string parent = path.Substring(0, slash);
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
        }

        private static GameConfig LoadOrCreateConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
            if (config == null)
            {
                config = ScriptableObject.CreateInstance<GameConfig>();
                AssetDatabase.CreateAsset(config, ConfigPath);
            }
            else
            {
                // Re-save so fields added in newer code are written with their defaults; existing values are kept.
                EditorUtility.SetDirty(config);
            }

            return config;
        }

        private static Materials LoadOrCreateMaterials(SpriteSet sprites)
        {
            Shader spriteShader = AssetDatabase.LoadAssetAtPath<Shader>(UnlitSpriteShaderPath);
            if (spriteShader == null)
            {
                Debug.LogWarning("[GameSceneBuilder] URP unlit sprite shader not found; falling back to Sprites/Default.");
                spriteShader = Shader.Find("Sprites/Default");
            }

            // The URP sprite shader multiplies by a per-renderer sprite colour that only SpriteRenderers supply,
            // so meshes and trails use the legacy Sprites/Default shader (still rendered by URP as unlit).
            Shader fxShader = Shader.Find("Sprites/Default");
            return new Materials
            {
                Sprite = LoadOrCreateMaterial(SpriteMaterialPath, spriteShader, null),
                Fx = LoadOrCreateMaterial(FxMaterialPath, fxShader, null),
                Route = LoadOrCreateMaterial(RouteMaterialPath, fxShader, sprites.LineSoft.texture),
            };
        }

        private static Material LoadOrCreateMaterial(string path, Shader shader, Texture texture)
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader) { name = Path.GetFileNameWithoutExtension(path) };
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }

            if (texture != null)
            {
                material.mainTexture = texture;
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static SpriteSet GenerateSprites()
        {
            return new SpriteSet
            {
                Pixel = WriteSprite("Pixel", 4, 4f, (x, y) => 1f),
                Orb = WriteSprite("Orb", 128, 128f, Radial(d => 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.84f, 1f, d)))),
                Glow = WriteSprite("Glow", 128, 128f, Radial(d => d >= 1f ? 0f : (1f - d) * (1f - d))),
                Ring = WriteSprite("Ring", 128, 128f, Radial(d => 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(d - 0.86f) / 0.1f))),
                // Energy cell: hexagon. Resonance spark: four-point star. Different silhouettes, not just colours.
                Hex = WriteSprite("Hex", 128, 128f, (x, y) =>
                {
                    float h = Mathf.Max(Mathf.Abs(x) * 0.8660254f + Mathf.Abs(y) * 0.5f, Mathf.Abs(y));
                    return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.8f, 0.88f, h));
                }),
                Star = WriteSprite("Star", 128, 128f, (x, y) =>
                {
                    // Exponent < 1 gives concave sides; 0.75 keeps a solid, readable core.
                    float s = Mathf.Pow(Mathf.Abs(x), 0.75f) + Mathf.Pow(Mathf.Abs(y), 0.75f);
                    return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.88f, 1f, s));
                }),
                // One grid cell per world unit; lines on the cell edges (half on each neighbouring cell).
                Grid = WriteSprite("Grid", 64, 64f, (x, y) => Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) > 0.97f ? 1f : 0f),
                // Soft-edged band across V for the route strip: bright core, glowing falloff.
                LineSoft = WriteSprite("LineSoft", 64, 64f, (x, y) =>
                {
                    float d = Mathf.Abs(y);
                    return d < 0.22f ? 1f : Mathf.Pow(1f - Mathf.InverseLerp(0.22f, 1f, d), 2f) * 0.55f;
                }),
                // Power-up orb: diamond core inside a diamond outline. Deliberately not round, so it can't be
                // mistaken for the (round) echo or player.
                Badge = WriteSprite("Badge", 128, 128f, (x, y) =>
                {
                    float d = Mathf.Abs(x) + Mathf.Abs(y);
                    float core = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.4f, 0.48f, d));
                    float ring = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Abs(d - 0.84f) / 0.09f);
                    return Mathf.Max(core, ring);
                }),
                // Box outline at |x|,|y| = 0.75 with a soft falloff, 9-sliced so corners stay intact at any size.
                FrameGlow = WriteSprite("FrameGlow", 64, 16f / FrameGlowSliceWorld, (x, y) =>
                {
                    float d = Mathf.Abs(Mathf.Max(Mathf.Abs(x), Mathf.Abs(y)) - 0.75f);
                    float a = 1f - Mathf.Clamp01(d / 0.25f);
                    return a * a;
                }, new Vector4(16f, 16f, 16f, 16f)),
            };
        }

        private static Func<float, float, float> Radial(Func<float, float> alphaAtDistance)
        {
            return (x, y) => alphaAtDistance(Mathf.Sqrt(x * x + y * y));
        }

        /// <summary>
        /// Writes a white sprite whose alpha is a function of normalised coordinates (-1..1 on each axis,
        /// 0 at the centre). Rewrites the file only when its bytes change.
        /// </summary>
        private static Sprite WriteSprite(string name, int size, float pixelsPerUnit, Func<float, float, float> alphaAt,
            Vector4 sliceBorder = default)
        {
            string assetPath = SpriteFolder + "/" + name + ".png";
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f - half) / half;
                    float dy = (y + 0.5f - half) / half;
                    float alpha = Mathf.Clamp01(alphaAt(dx, dy));
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(alpha * 255f));
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply();
            byte[] png = texture.EncodeToPNG();
            Object.DestroyImmediate(texture);

            string fullPath = Path.Combine(Path.GetDirectoryName(Application.dataPath), assetPath);
            if (!File.Exists(fullPath) || !BytesEqual(File.ReadAllBytes(fullPath), png))
            {
                File.WriteAllBytes(fullPath, png);
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceSynchronousImport);
            }

            var importer = (TextureImporter)AssetImporter.GetAtPath(assetPath);
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = pixelsPerUnit;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.filterMode = FilterMode.Bilinear;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            var settings = new TextureImporterSettings();
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteAlignment = (int)SpriteAlignment.Center;
            settings.spriteBorder = sliceBorder;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();

            var sprite = AssetDatabase.LoadAssetAtPath<Sprite>(assetPath);
            if (sprite == null)
            {
                throw new InvalidOperationException("[GameSceneBuilder] Could not load sprite " + assetPath);
            }

            return sprite;
        }

        private static bool BytesEqual(byte[] a, byte[] b)
        {
            if (a.Length != b.Length)
            {
                return false;
            }

            for (int i = 0; i < a.Length; i++)
            {
                if (a[i] != b[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static GameObject SavePrefab(GameObject source)
        {
            string path = PrefabFolder + "/" + source.name + ".prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(source, path, out bool success);
            Object.DestroyImmediate(source);
            if (!success || prefab == null)
            {
                throw new InvalidOperationException("[GameSceneBuilder] Failed to save prefab " + path);
            }

            return prefab;
        }

        // ---------------------------------------------------------------- Scene objects

        /// <summary>Root carries gameplay components (unscaled); children carry visuals.</summary>
        private static GameObject CreateOrb(string name, Color color, int order, float diameter, float glowAlpha,
            SpriteSet sprites, Materials materials)
        {
            var root = new GameObject(name);

            SpriteRenderer body = CreateSprite("Body", root.transform, sprites.Orb, materials.Sprite, color, order);
            body.transform.localScale = Vector3.one * diameter;

            Color glowColor = color;
            glowColor.a *= glowAlpha;
            SpriteRenderer glow = CreateSprite("Glow", root.transform, sprites.Glow, materials.Sprite, glowColor, order - 1);
            glow.transform.localScale = Vector3.one * diameter * 2.6f;

            return root;
        }

        private static GameObject CreatePlayer(GameConfig config, float diameter, SpriteSet sprites, Materials materials)
        {
            GameObject root = CreateOrb("Player", config.playerColor, PlayerOrder, diameter, 0.35f, sprites, materials);

            // Short motion trail: purely cosmetic (the echo route line is drawn separately).
            var trail = root.AddComponent<TrailRenderer>();
            trail.sharedMaterial = materials.Fx;
            trail.time = 0.12f;
            trail.minVertexDistance = 0.03f;
            trail.widthMultiplier = diameter * 0.45f;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            trail.numCapVertices = 4;
            trail.sortingOrder = PlayerOrder - 2;
            Color head = config.playerColor;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(head, 0f), new GradientColorKey(head, 1f) },
                new[] { new GradientAlphaKey(0.3f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;

            Color shieldColor = config.GetPowerUp(PowerUpType.Shield).color;
            SpriteRenderer shieldRing = CreateSprite("ShieldRing", root.transform, sprites.Ring, materials.Sprite, shieldColor, PlayerOrder + 1);
            shieldRing.transform.localScale = Vector3.one * diameter * 1.7f;
            shieldRing.enabled = false;

            var controller = root.AddComponent<PlayerController>();
            SetReferences(controller,
                ("trail", trail),
                ("shieldRing", shieldRing),
                ("body", root.transform.Find("Body").GetComponent<SpriteRenderer>()));
            return root;
        }

        /// <summary>A ghost of the player: hollow shell, faint flickering core, glow, plus the "incoming" cue ring.</summary>
        private static GameObject CreateEcho(GameConfig config, float diameter, SpriteSet sprites, Materials materials)
        {
            var root = new GameObject("Echo");

            Color coreColor = config.echoColor;
            coreColor.a = 0.75f;
            SpriteRenderer body = CreateSprite("Body", root.transform, sprites.Orb, materials.Sprite, coreColor, EchoOrder);
            body.transform.localScale = Vector3.one * diameter * 0.6f;

            Color shellColor = config.echoColor;
            shellColor.a = 1f;
            SpriteRenderer shell = CreateSprite("Shell", root.transform, sprites.Ring, materials.Sprite, shellColor, EchoOrder + 1);
            shell.transform.localScale = Vector3.one * diameter * 1.3f;

            Color glowColor = config.echoColor;
            glowColor.a = 0.5f;
            SpriteRenderer glow = CreateSprite("Glow", root.transform, sprites.Glow, materials.Sprite, glowColor, EchoOrder - 1);
            glow.transform.localScale = Vector3.one * diameter * 3f;

            // "Incoming" cue: a ring that closes in on the emergence point. Hidden until needed.
            SpriteRenderer cue = CreateSprite("Cue", root.transform, sprites.Ring, materials.Sprite, shellColor, EchoOrder + 2);
            cue.transform.localScale = Vector3.one * diameter * 1.6f;
            cue.enabled = false;

            var playback = root.AddComponent<EchoPlayback>();
            SetReferences(playback, ("body", body), ("shell", shell), ("glow", glow), ("cue", cue));
            return root;
        }

        /// <summary>Pickup root (Collectible, unscaled) with an animated tinted shape and a soft glow behind it.</summary>
        private static GameObject CreatePickup(string name, CollectibleType type, Sprite shape, Color color, float visualSize,
            float spinDegreesPerSecond, float pulseAmount, float pulseRate, SpriteSet sprites, Materials materials)
        {
            var root = new GameObject(name);
            var collectible = root.AddComponent<Collectible>();

            SpriteRenderer body = CreateSprite("Body", root.transform, shape, materials.Sprite, color, PickupOrder);
            body.transform.localScale = Vector3.one * visualSize;

            Color glowColor = color;
            glowColor.a *= 0.4f;
            SpriteRenderer glow = CreateSprite("Glow", body.transform, sprites.Glow, materials.Sprite, glowColor, PickupOrder - 1);
            glow.transform.localScale = Vector3.one * 2.2f;

            var serialized = new SerializedObject(collectible);
            serialized.FindProperty("type").enumValueIndex = (int)type;
            serialized.FindProperty("body").objectReferenceValue = body.transform;
            serialized.FindProperty("spinDegreesPerSecond").floatValue = spinDegreesPerSecond;
            serialized.FindProperty("pulseAmount").floatValue = pulseAmount;
            serialized.FindProperty("pulseRate").floatValue = pulseRate;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }

        private static Camera CreateCamera(GameConfig config)
        {
            var go = new GameObject("Main Camera") { tag = "MainCamera" };
            go.transform.position = new Vector3(0f, 0f, -10f);
            var cam = go.AddComponent<Camera>();
            cam.orthographic = true;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.backgroundColor = config.backgroundColor;
            cam.nearClipPlane = 0.3f;
            cam.farClipPlane = 50f;
            go.AddComponent<AudioListener>();
            return cam;
        }

        private static Arena CreateArena(GameConfig config, SpriteSet sprites, Materials materials)
        {
            var arena = new GameObject("Arena").AddComponent<Arena>();
            Transform t = arena.transform;
            SpriteRenderer grid = CreateSprite("Grid", t, sprites.Grid, materials.Sprite, Color.white, GridOrder);
            grid.drawMode = SpriteDrawMode.Tiled;

            string[] sides = { "Top", "Bottom", "Left", "Right" };
            var borders = new Object[4];
            for (int i = 0; i < 4; i++)
            {
                borders[i] = CreateSprite("Border" + sides[i], t, sprites.Pixel, materials.Sprite, config.arenaBorderColor, BorderOrder);
            }

            SpriteRenderer glow = CreateSprite("BorderGlow", t, sprites.FrameGlow, materials.Sprite, config.arenaBorderColor, BorderGlowOrder);
            glow.drawMode = SpriteDrawMode.Sliced;

            SetReferences(arena,
                ("floor", CreateSprite("Floor", t, sprites.Pixel, materials.Sprite, config.arenaFloorColor, FloorOrder)),
                ("grid", grid),
                ("borderGlow", glow));
            SetArray(arena, "borders", borders);
            var serializedArena = new SerializedObject(arena);
            serializedArena.FindProperty("glowReach").floatValue = FrameGlowSliceWorld * 0.5f;
            serializedArena.ApplyModifiedPropertiesWithoutUndo();
            arena.ApplyColors(config);
            return arena;
        }

        private static EchoRoute CreateRoute(Materials materials)
        {
            var go = new GameObject("EchoRoute", typeof(MeshFilter), typeof(MeshRenderer));
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = materials.Route;
            renderer.sortingOrder = RouteOrder;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.AddComponent<EchoRoute>();
        }

        private static FeedbackController CreateFeedback(UiRefs ui, SpriteSet sprites, Materials materials)
        {
            var go = new GameObject("Feedback");
            var bursts = new Object[BurstPoolSize];
            for (int i = 0; i < bursts.Length; i++)
            {
                SpriteRenderer burst = CreateSprite("Burst " + i, go.transform, sprites.Ring, materials.Sprite, Color.white, FxOrder);
                burst.enabled = false;
                bursts[i] = burst;
            }

            var feedback = go.AddComponent<FeedbackController>();
            SetArray(feedback, "bursts", bursts);
            SetArray(feedback, "popups", ui.Popups);
            SetArray(feedback, "orbLabels", ui.OrbLabels);
            SetReferences(feedback, ("popupLayer", ui.PopupLayer), ("flash", ui.Flash));
            return feedback;
        }

        private static SpriteRenderer CreateSprite(string name, Transform parent, Sprite sprite, Material material, Color color, int order)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sharedMaterial = material;
            renderer.color = color;
            renderer.sortingOrder = order;
            return renderer;
        }

        private static void CreateEventSystem()
        {
            var go = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            // Leave actions unassigned: the module assigns its default UI actions in OnEnable at runtime.
            // Actions created in the editor are in-memory objects and would serialize as broken references.
            go.GetComponent<InputSystemUIInputModule>().UnassignActions();
        }

        // ---------------------------------------------------------------- UI

        private static UiRefs CreateUI(GameConfig config, SpriteSet sprites)
        {
            var canvasGo = new GameObject("UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.layer = LayerMask.NameToLayer("UI");
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            // Expand: the canvas is never narrower than 1080 or shorter than 1920 units, so the layout (designed for
            // 1080 wide) never spills sideways on tall 20:9/21:9 phones and never squashes vertically on tablets.
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            RectTransform safeArea = CreateRect("SafeArea", canvasGo.transform);
            Stretch(safeArea);
            safeArea.gameObject.AddComponent<SafeAreaFitter>();

            Color softWhite = new Color(0.82f, 0.86f, 0.96f, 1f);
            Color echoText = config.echoColor;
            echoText.a = 1f;

            // In-run HUD: a thin band along the top of the safe area, above the arena.
            RectTransform hud = CreateRect("HUD", safeArea);
            hud.anchorMin = new Vector2(0f, 1f);
            hud.anchorMax = new Vector2(1f, 1f);
            hud.pivot = new Vector2(0.5f, 1f);
            hud.sizeDelta = new Vector2(0f, 210f);
            hud.anchoredPosition = Vector2.zero;

            // Row 1: score and time.
            Text score = CreateText("ScoreText", hud, "0", 76, TextAnchor.MiddleLeft, Color.white, FontStyle.Bold);
            Place(score.rectTransform, new Vector2(0f, 0.42f), new Vector2(0.5f, 1f), new Vector2(56f, 0f), Vector2.zero);

            Text time = CreateText("TimeText", hud, "0:00", 58, TextAnchor.MiddleRight, new Color(0.75f, 0.82f, 0.95f, 1f), FontStyle.Normal);
            Place(time.rectTransform, new Vector2(0.5f, 0.42f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-56f, 0f));

            // Pause button between score and time: a translucent tile with two bars.
            Button pauseButton = CreateButton("PauseButton", hud, "", new Color(1f, 1f, 1f, 0.12f), Color.white, 40);
            PlaceCentered((RectTransform)pauseButton.transform, new Vector2(0.5f, 0.71f), new Vector2(116f, 104f));
            for (int i = 0; i < 2; i++)
            {
                var bar = CreateRect("Bar " + i, pauseButton.transform).gameObject.AddComponent<Image>();
                bar.sprite = sprites.Pixel;
                bar.color = Color.white;
                bar.raycastTarget = false;
                PlaceCentered(bar.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(14f, 46f));
                bar.rectTransform.anchoredPosition = new Vector2(i == 0 ? -14f : 14f, 0f);
            }

            // Row 2: shield meter (left) and active power-up (right).
            Color shieldColor = config.GetPowerUp(PowerUpType.Shield).color;
            RectTransform meter = CreateRect("ShieldMeter", hud);
            Place(meter, new Vector2(0f, 0f), new Vector2(0.48f, 0.42f), new Vector2(56f, 10f), Vector2.zero);
            Text meterLabel = CreateText("Label", meter, config.GetPowerUp(PowerUpType.Shield).displayName, 32,
                TextAnchor.UpperLeft, shieldColor, FontStyle.Bold);
            Place(meterLabel.rectTransform, new Vector2(0f, 0.45f), Vector2.one, Vector2.zero, Vector2.zero);
            Image meterFill = CreateBar("Bar", meter, sprites.Pixel, shieldColor);
            meter.gameObject.SetActive(false);

            RectTransform active = CreateRect("ActivePowerUp", hud);
            Place(active, new Vector2(0.52f, 0f), new Vector2(1f, 0.42f), new Vector2(0f, 10f), new Vector2(-56f, 0f));
            Text activeName = CreateText("Name", active, "", 32, TextAnchor.UpperRight, Color.white, FontStyle.Bold);
            Place(activeName.rectTransform, new Vector2(0f, 0.45f), Vector2.one, Vector2.zero, Vector2.zero);
            Image activeFill = CreateBar("Bar", active, sprites.Pixel, Color.white);
            active.gameObject.SetActive(false);

            // Echo countdown / warning banner just inside the top of the arena.
            Text banner = CreateText("EchoBanner", hud, "", 50, TextAnchor.MiddleCenter, echoText, FontStyle.Bold);
            banner.rectTransform.anchorMin = new Vector2(0f, 0f);
            banner.rectTransform.anchorMax = new Vector2(1f, 0f);
            banner.rectTransform.pivot = new Vector2(0.5f, 1f);
            banner.rectTransform.sizeDelta = new Vector2(0f, 90f);
            banner.rectTransform.anchoredPosition = new Vector2(0f, -60f);
            banner.gameObject.SetActive(false);

            // World-following texts: score popups and the echo label.
            RectTransform popupLayer = CreateRect("PopupLayer", safeArea);
            Stretch(popupLayer);
            var popups = new Text[PopupPoolSize];
            for (int i = 0; i < popups.Length; i++)
            {
                popups[i] = CreateText("Popup " + i, popupLayer, "", 60, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
                PlaceCentered(popups[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(520f, 90f));
                popups[i].gameObject.SetActive(false);
            }

            var orbLabels = new Text[2];
            for (int i = 0; i < orbLabels.Length; i++)
            {
                orbLabels[i] = CreateText("OrbLabel " + i, popupLayer, "", 34, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
                PlaceCentered(orbLabels[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(420f, 60f));
                orbLabels[i].gameObject.SetActive(false);
            }

            Text echoLabel = CreateText("EchoLabel", popupLayer, "", 40, TextAnchor.MiddleCenter, echoText, FontStyle.Bold);
            PlaceCentered(echoLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(700f, 70f));
            echoLabel.gameObject.SetActive(false);

            // Main menu overlay.
            RectTransform menu = CreateRect("MenuPanel", safeArea);
            Stretch(menu);
            var dim = menu.gameObject.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.6f);

            Text title = CreateText("Title", menu, "ECHO RUN", 150, TextAnchor.MiddleCenter, config.playerColor, FontStyle.Bold);
            PlaceCentered(title.rectTransform, new Vector2(0.5f, 0.79f), new Vector2(1000f, 200f));

            Text tagline = CreateText("Tagline", menu, "Your past comes back.\nCollect energy. Avoid your echo.", 46,
                TextAnchor.MiddleCenter, softWhite, FontStyle.Normal);
            PlaceCentered(tagline.rectTransform, new Vector2(0.5f, 0.7f), new Vector2(960f, 140f));

            // Legend: what each thing on screen is.
            string delay = config.echoDelay.ToString("0.#");
            Color cellColor = config.energyCellColor;
            Color sparkColor = config.resonanceSparkColor;
            CreateLegendRow(menu, 0.6f, sprites.Orb, config.playerColor, "YOU: drag anywhere to steer", softWhite);
            CreateLegendRow(menu, 0.545f, sprites.Ring, echoText, "YOUR ECHO: your route, " + delay + " s later. Don't touch it", softWhite);
            CreateLegendRow(menu, 0.49f, sprites.Hex, cellColor, "ENERGY +" + config.energyCellScore + ": you collect it", softWhite);
            CreateLegendRow(menu, 0.435f, sprites.Star, sparkColor, "SPARK +" + config.resonanceSparkScore + ": lands on your route, only your echo collects it", softWhite);

            // Difficulty selector.
            DifficultySetting[] difficulties = config.difficulties != null && config.difficulties.Length > 0
                ? config.difficulties
                : new[] { config.GetDifficulty(0) };
            var difficultyButtons = new Object[difficulties.Length];
            for (int i = 0; i < difficulties.Length; i++)
            {
                float x = difficulties.Length == 1 ? 0.5f : (float)i / (difficulties.Length - 1);
                Button b = CreateButton("Difficulty " + difficulties[i].name, menu, difficulties[i].name, config.playerColor,
                    config.backgroundColor, 50);
                PlaceCentered((RectTransform)b.transform, new Vector2(Mathf.Lerp(0.2f, 0.8f, x), 0.33f), new Vector2(290f, 115f));
                difficultyButtons[i] = b;
            }

            Text hint = CreateText("DifficultyHint", menu, "", 40, TextAnchor.MiddleCenter, softWhite, FontStyle.Italic);
            PlaceCentered(hint.rectTransform, new Vector2(0.5f, 0.27f), new Vector2(960f, 70f));

            Button play = CreateButton("PlayButton", menu, "PLAY", config.playerColor, config.backgroundColor, 72);
            PlaceCentered((RectTransform)play.transform, new Vector2(0.5f, 0.15f), new Vector2(560f, 170f));

            // Game over overlay (hidden until a run ends).
            RectTransform gameOver = CreateRect("GameOverPanel", safeArea);
            Stretch(gameOver);
            var gameOverDim = gameOver.gameObject.AddComponent<Image>();
            gameOverDim.color = new Color(0f, 0f, 0f, 0.55f);

            Text gameOverTitle = CreateText("Title", gameOver, "RUN OVER", 120, TextAnchor.MiddleCenter,
                config.resonanceSparkColor, FontStyle.Bold);
            PlaceCentered(gameOverTitle.rectTransform, new Vector2(0.5f, 0.7f), new Vector2(1000f, 200f));

            Text cause = CreateText("Cause", gameOver, "You touched your echo: your own path from " + delay + " s ago.", 42,
                TextAnchor.MiddleCenter, softWhite, FontStyle.Normal);
            PlaceCentered(cause.rectTransform, new Vector2(0.5f, 0.625f), new Vector2(960f, 120f));

            Text finalScore = CreateText("FinalScoreText", gameOver, "Score 0", 76, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
            PlaceCentered(finalScore.rectTransform, new Vector2(0.5f, 0.545f), new Vector2(960f, 140f));

            Text unlock = CreateText("UnlockText", gameOver, "", 40, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
            PlaceCentered(unlock.rectTransform, new Vector2(0.5f, 0.455f), new Vector2(980f, 150f));
            unlock.gameObject.SetActive(false);

            Button restart = CreateButton("RestartButton", gameOver, "RESTART", config.playerColor, config.backgroundColor, 72);
            PlaceCentered((RectTransform)restart.transform, new Vector2(0.5f, 0.34f), new Vector2(560f, 170f));

            Button toMenu = CreateButton("MenuButton", gameOver, "MENU", new Color(0.16f, 0.2f, 0.32f, 1f), Color.white, 72);
            PlaceCentered((RectTransform)toMenu.transform, new Vector2(0.5f, 0.245f), new Vector2(400f, 130f));
            gameOver.gameObject.SetActive(false);

            // Pause menu (its dim background is a raycast target, so presses on it never steer).
            RectTransform pause = CreateRect("PausePanel", safeArea);
            Stretch(pause);
            var pauseDim = pause.gameObject.AddComponent<Image>();
            pauseDim.color = new Color(0f, 0f, 0f, 0.8f);

            Text pauseTitle = CreateText("Title", pause, "PAUSED", 120, TextAnchor.MiddleCenter, config.playerColor, FontStyle.Bold);
            PlaceCentered(pauseTitle.rectTransform, new Vector2(0.5f, 0.68f), new Vector2(1000f, 200f));

            Text pauseHint = CreateText("Hint", pause, "Your echo waits too.\nAfter RESUME you get " + config.resumeCountdownSeconds.ToString("0.#")
                + " s to put your finger back.", 40, TextAnchor.MiddleCenter, softWhite, FontStyle.Normal);
            PlaceCentered(pauseHint.rectTransform, new Vector2(0.5f, 0.595f), new Vector2(960f, 130f));

            Button resume = CreateButton("ResumeButton", pause, "RESUME", config.playerColor, config.backgroundColor, 72);
            PlaceCentered((RectTransform)resume.transform, new Vector2(0.5f, 0.47f), new Vector2(560f, 170f));

            Button pauseRestart = CreateButton("RestartButton", pause, "RESTART", new Color(0.16f, 0.2f, 0.32f, 1f), Color.white, 60);
            PlaceCentered((RectTransform)pauseRestart.transform, new Vector2(0.5f, 0.36f), new Vector2(460f, 130f));

            Button pauseMenu = CreateButton("MenuButton", pause, "MENU", new Color(0.16f, 0.2f, 0.32f, 1f), Color.white, 60);
            PlaceCentered((RectTransform)pauseMenu.transform, new Vector2(0.5f, 0.28f), new Vector2(460f, 130f));
            pause.gameObject.SetActive(false);

            // 3-2-1 after Resume, over the frozen arena. Not a raycast target, so a finger can rest on the arena.
            Text resumeCount = CreateText("ResumeCountdown", safeArea, "3", 260, TextAnchor.MiddleCenter, config.playerColor, FontStyle.Bold);
            PlaceCentered(resumeCount.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(600f, 400f));
            var countShadow = resumeCount.gameObject.AddComponent<Outline>();
            countShadow.effectColor = new Color(0f, 0f, 0f, 0.6f);
            countShadow.effectDistance = new Vector2(4f, -4f);
            resumeCount.gameObject.SetActive(false);

            // Full-screen impact flash, on top of everything, never blocks input.
            RectTransform flashRect = CreateRect("Flash", canvasGo.transform);
            Stretch(flashRect);
            var flash = flashRect.gameObject.AddComponent<Image>();
            flash.color = new Color(1f, 1f, 1f, 0f);
            flash.raycastTarget = false;
            flash.enabled = false;

            var controller = canvasGo.AddComponent<HUDController>();
            SetReferences(controller,
                ("hudRoot", hud.gameObject),
                ("scoreText", score),
                ("timeText", time),
                ("echoBanner", banner),
                ("echoLabel", echoLabel),
                ("menuPanel", menu.gameObject),
                ("playButton", play),
                ("difficultyHint", hint),
                ("gameOverPanel", gameOver.gameObject),
                ("finalScoreText", finalScore),
                ("restartButton", restart),
                ("menuButton", toMenu),
                ("unlockText", unlock),
                ("pauseButton", pauseButton),
                ("pausePanel", pause.gameObject),
                ("resumeButton", resume),
                ("pauseRestartButton", pauseRestart),
                ("pauseMenuButton", pauseMenu),
                ("resumeCountdownText", resumeCount),
                ("meterRoot", meter.gameObject),
                ("meterFill", meterFill),
                ("meterLabel", meterLabel),
                ("activeRoot", active.gameObject),
                ("activeName", activeName),
                ("activeFill", activeFill));
            SetArray(controller, "difficultyButtons", difficultyButtons);

            return new UiRefs { Hud = controller, PopupLayer = popupLayer, Popups = popups, OrbLabels = orbLabels, Flash = flash };
        }

        /// <summary>A thin horizontal progress bar in the lower part of its parent; returns the fill image.</summary>
        private static Image CreateBar(string name, RectTransform parent, Sprite pixel, Color fillColor)
        {
            RectTransform bar = CreateRect(name, parent);
            Place(bar, new Vector2(0f, 0.08f), new Vector2(1f, 0.32f), Vector2.zero, Vector2.zero);
            var background = bar.gameObject.AddComponent<Image>();
            background.sprite = pixel;
            background.color = new Color(1f, 1f, 1f, 0.12f);
            background.raycastTarget = false;

            var fill = CreateRect("Fill", bar).gameObject.AddComponent<Image>();
            Stretch(fill.rectTransform);
            fill.sprite = pixel;
            fill.type = Image.Type.Filled;
            fill.fillMethod = Image.FillMethod.Horizontal;
            fill.fillOrigin = (int)Image.OriginHorizontal.Left;
            fill.fillAmount = 0f;
            fill.color = fillColor;
            fill.raycastTarget = false;
            return fill;
        }

        private static void CreateLegendRow(RectTransform parent, float y, Sprite icon, Color iconColor, string text, Color textColor)
        {
            RectTransform row = CreateRect("Legend " + icon.name, parent);
            PlaceCentered(row, new Vector2(0.5f, y), new Vector2(960f, 90f));

            var image = CreateRect("Icon", row).gameObject.AddComponent<Image>();
            image.sprite = icon;
            image.color = iconColor;
            image.raycastTarget = false;
            image.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            image.rectTransform.anchorMax = new Vector2(0f, 0.5f);
            image.rectTransform.sizeDelta = new Vector2(64f, 64f);
            image.rectTransform.anchoredPosition = new Vector2(40f, 0f);

            Text label = CreateText("Text", row, text, 36, TextAnchor.MiddleLeft, textColor, FontStyle.Normal);
            Place(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(100f, 0f), Vector2.zero);
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static Text CreateText(string name, Transform parent, string content, int fontSize, TextAnchor alignment,
            Color color, FontStyle style)
        {
            var text = CreateRect(name, parent).gameObject.AddComponent<Text>();
            text.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = style;
            text.alignment = alignment;
            text.color = color;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
        }

        private static Button CreateButton(string name, Transform parent, string label, Color fill, Color labelColor, int fontSize)
        {
            RectTransform rect = CreateRect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            image.type = Image.Type.Sliced;
            image.color = fill;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;

            Text text = CreateText("Label", rect, label, fontSize, TextAnchor.MiddleCenter, labelColor, FontStyle.Bold);
            Stretch(text.rectTransform);
            return button;
        }

        private static void Stretch(RectTransform rect)
        {
            Place(rect, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        private static void Place(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
        }

        private static void PlaceCentered(RectTransform rect, Vector2 anchor, Vector2 size)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;
            rect.anchoredPosition = Vector2.zero;
        }

        // ---------------------------------------------------------------- Serialization helpers

        /// <summary>Assigns private [SerializeField] references; throws if a field name doesn't exist.</summary>
        private static void SetReferences(Object target, params (string field, Object value)[] references)
        {
            var serialized = new SerializedObject(target);
            foreach ((string field, Object value) in references)
            {
                FindOrThrow(serialized, target, field).objectReferenceValue = value;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Assigns a private [SerializeField] array of references.</summary>
        private static void SetArray(Object target, string field, IReadOnlyList<Object> values)
        {
            var serialized = new SerializedObject(target);
            SerializedProperty property = FindOrThrow(serialized, target, field);
            property.arraySize = values.Count;
            for (int i = 0; i < values.Count; i++)
            {
                property.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static SerializedProperty FindOrThrow(SerializedObject serialized, Object target, string field)
        {
            SerializedProperty property = serialized.FindProperty(field);
            if (property == null)
            {
                throw new InvalidOperationException("[GameSceneBuilder] " + target.GetType().Name + " has no serialized field '" + field + "'.");
            }

            return property;
        }

        /// <summary>Throws if any top-level object reference field (or element of a reference array) is unassigned.</summary>
        private static void ValidateReferences(Object target)
        {
            SerializedProperty property = new SerializedObject(target).GetIterator();
            bool enterChildren = true;
            while (property.NextVisible(enterChildren))
            {
                enterChildren = false;
                if (property.name == "m_Script")
                {
                    continue;
                }

                if (property.propertyType == SerializedPropertyType.ObjectReference && property.objectReferenceValue == null)
                {
                    throw new InvalidOperationException("[GameSceneBuilder] " + target.GetType().Name + "." + property.name + " is null after building.");
                }

                if (property.isArray && property.propertyType == SerializedPropertyType.Generic)
                {
                    for (int i = 0; i < property.arraySize; i++)
                    {
                        SerializedProperty element = property.GetArrayElementAtIndex(i);
                        if (element.propertyType == SerializedPropertyType.ObjectReference && element.objectReferenceValue == null)
                        {
                            throw new InvalidOperationException("[GameSceneBuilder] " + target.GetType().Name + "." + property.name + "[" + i + "] is null after building.");
                        }
                    }
                }
            }
        }
    }
}
