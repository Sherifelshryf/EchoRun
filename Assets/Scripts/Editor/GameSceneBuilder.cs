using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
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
    public static partial class GameSceneBuilder
    {
        private const string ScenePath = "Assets/Scenes/Game.unity";
        private const string ConfigPath = "Assets/Settings/GameConfig.asset";
        private const string SpriteFolder = "Assets/Art/Sprites";
        private const string MaterialFolder = "Assets/Art/Materials";
        private const string PrefabFolder = "Assets/Prefabs";
        private const string SpriteMaterialPath = MaterialFolder + "/SpriteUnlit.mat";
        private const string FxMaterialPath = MaterialFolder + "/FxUnlit.mat";
        private const string RouteMaterialPath = MaterialFolder + "/RouteLine.mat";
        private const string ParticleMaterialPath = MaterialFolder + "/Particle.mat";
        private const string PostFxProfilePath = "Assets/Settings/EchoRunPostFX.asset";
        private const string MobileRenderPipelinePath = "Assets/Settings/Mobile_RPAsset.asset";
        private const string SfxFolder = "Assets/Audio/Sfx";
        private const string MusicFolder = "Assets/Audio/Music";
        private const string UnlitSpriteShaderPath = "Packages/com.unity.render-pipelines.universal/Shaders/2D/Sprite-Unlit-Default.shader";

        // Sorting orders; higher draws on top.
        private const int FloorOrder = -10;
        private const int AmbienceOrder = -9;
        private const int GridOrder = -8;
        private const int RippleOrder = -7;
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

            /// <summary>UI: filled rounded rectangle, 9-sliced.</summary>
            public Sprite RoundRect;

            /// <summary>UI: rounded rectangle outline, 9-sliced.</summary>
            public Sprite RoundLine;

            /// <summary>UI: soft glow around a rounded rectangle (extends 32 units outside it), 9-sliced.</summary>
            public Sprite RoundGlow;

            public Sprite IconShield;
            public Sprite IconGear;
            public Sprite IconTrophy;
            public Sprite IconShop;
            public Sprite IconCoin;

            /// <summary>Player orb shapes, in OrbShape order (Classic is the Orb sprite).</summary>
            public Sprite[] Shapes;

            /// <summary>One dot per tile, for the Dotted trail (repeating texture).</summary>
            public Sprite TrailDots;
        }

        private struct Materials
        {
            /// <summary>URP unlit sprite shader, for SpriteRenderers.</summary>
            public Material Sprite;

            /// <summary>Legacy Sprites/Default, for Mesh/Trail renderers (takes colour from material and vertices).</summary>
            public Material Fx;

            public Material Route;

            /// <summary>Sprites/Default with the soft glow texture, for sparkle particles.</summary>
            public Material Particle;

            /// <summary>Sprites/Default with the repeating dots texture, for the Dotted trail.</summary>
            public Material TrailDots;
        }

        private struct UiRefs
        {
            public HUDController Hud;
            public SettingsController Settings;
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
            ApplyAppIcon(config);
            SpriteSet sprites = GenerateSprites();
            SetRepeat(sprites.TrailDots);
            Materials materials = LoadOrCreateMaterials(sprites);

            float orbDiameter = config.playerRadius * 2f;
            GameObject playerPrefab = SavePrefab(CreatePlayer(config, orbDiameter, sprites, materials));
            // The echo replays the player's path, so it shares the player's size.
            GameObject echoPrefab = SavePrefab(CreateEcho(config, orbDiameter, sprites, materials));
            GameObject swarmEchoPrefab = SavePrefab(CreateSwarmEcho(config, orbDiameter, sprites, materials));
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
            SwarmMode swarm = CreateSwarm(config, swarmEchoPrefab, scene);
            UiRefs ui = CreateUI(config, sprites, cam);
            FeedbackController feedback = CreateFeedback(ui, sprites, materials);
            AudioManager sound = CreateAudio();
            CreateEventSystem();
            CreatePostProcessing(cam);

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
                ("feedback", feedback),
                ("sound", sound),
                ("swarm", swarm));

            ValidateReferences(manager);
            ValidateReferences(collectibles);
            ValidateReferences(player.GetComponent<PlayerController>());
            ValidateReferences(echo.GetComponent<EchoPlayback>());
            ValidateReferences(arena);
            ValidateReferences(ui.Hud);
            ValidateReferences(feedback);
            ValidateReferences(sound);
            ValidateReferences(swarm);
            ValidateReferences(ui.Settings);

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

            // Unity 6 lets every plan turn off the "Made with Unity" splash, so the game opens straight into its menu.
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;

            // Snappier sound: a 512-sample DSP buffer ("Good latency") instead of 1024 ("Best performance").
            SetSerialized("ProjectSettings/AudioManager.asset", ("m_RequestedDSPBufferSize", 512f), ("m_DSPBufferSize", 512f));

            // Phone renderer: this 2D game uses no HDR, shadows, extra lights, terrain, LOD or lens flares, so turn them
            // off (less bandwidth, fewer shader variants), and render the world at full resolution so the thin neon
            // lines stay crisp (the scene itself is light).
            SetSerialized(MobileRenderPipelinePath,
                ("m_SupportsHDR", 0f),
                ("m_RenderScale", 1f),
                ("m_MainLightShadowsSupported", 0f),
                ("m_AdditionalLightsRenderingMode", 0f),
                ("m_SupportsTerrainHoles", 0f),
                ("m_EnableLODCrossFade", 0f),
                ("m_SupportDataDrivenLensFlare", 0f));
        }

        /// <summary>Sets numeric/bool serialized fields on a settings asset through Unity's serialization (no YAML editing).</summary>
        private static void SetSerialized(string assetPath, params (string field, float value)[] values)
        {
            Object[] assets = AssetDatabase.LoadAllAssetsAtPath(assetPath);
            if (assets.Length == 0 || assets[0] == null)
            {
                throw new InvalidOperationException("[GameSceneBuilder] Missing settings asset " + assetPath);
            }

            var serialized = new SerializedObject(assets[0]);
            foreach ((string field, float value) in values)
            {
                SerializedProperty property = serialized.FindProperty(field);
                if (property == null)
                {
                    throw new InvalidOperationException("[GameSceneBuilder] " + assetPath + " has no field " + field);
                }

                switch (property.propertyType)
                {
                    case SerializedPropertyType.Boolean:
                        property.boolValue = value != 0f;
                        break;
                    case SerializedPropertyType.Float:
                        property.floatValue = value;
                        break;
                    default:
                        property.intValue = Mathf.RoundToInt(value);
                        break;
                }
            }

            if (serialized.ApplyModifiedPropertiesWithoutUndo())
            {
                EditorUtility.SetDirty(assets[0]);
            }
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

            // Swarm's clear orb needs a definition (name and colour on the orb); add it once if missing.
            bool hasClear = false;
            foreach (PowerUpDefinition definition in config.powerUps)
            {
                hasClear |= definition.type == PowerUpType.ClearEcho;
            }

            if (!hasClear)
            {
                var list = new List<PowerUpDefinition>(config.powerUps)
                {
                    new PowerUpDefinition(PowerUpType.ClearEcho, "CLEAR", "Removes your oldest echo (Swarm).", 0f, Color.white),
                };
                config.powerUps = list.ToArray();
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
                Particle = LoadOrCreateMaterial(ParticleMaterialPath, fxShader, sprites.Glow.texture),
                TrailDots = LoadOrCreateMaterial(MaterialFolder + "/TrailDots.mat", fxShader, sprites.TrailDots.texture),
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
                // UI shapes: 1 texture pixel = 1 canvas unit (100 px per unit, the canvas reference).
                RoundRect = WriteSprite("RoundRect", 64, 100f, (x, y) => Mathf.Clamp01(0.5f - RoundBox(x, y, 32f, 31f, 22f)),
                    new Vector4(24f, 24f, 24f, 24f)),
                RoundLine = WriteSprite("RoundLine", 64, 100f, (x, y) =>
                    Mathf.Clamp01(1.9f - Mathf.Abs(RoundBox(x, y, 32f, 31f, 22f) + 2.2f)), new Vector4(24f, 24f, 24f, 24f)),
                RoundGlow = WriteSprite("RoundGlow", 128, 100f, (x, y) =>
                {
                    float d = RoundBox(x, y, 64f, 32f, 22f);
                    return d > 0f ? 0.9f * Mathf.Pow(1f - Mathf.Clamp01(d / 30f), 2.2f) : 0.9f * Mathf.Clamp01(1f + d / 5f);
                }, new Vector4(56f, 56f, 56f, 56f)),
                // Shield: flat top, straight sides, curving to a point at the bottom.
                IconShield = WriteSprite("IconShield", 128, 128f, (x, y) =>
                {
                    float halfWidth = y > -0.05f ? 0.78f : 0.78f * (1f - Mathf.Pow(Mathf.Clamp01((-0.05f - y) / 0.88f), 1.5f));
                    float edge = Mathf.Min(halfWidth - Mathf.Abs(x), 0.86f - y);
                    return Mathf.Clamp01(edge * 64f + 0.5f);
                }),
                IconTrophy = WriteSprite("IconTrophy", 128, 128f, (x, y) =>
                {
                    float bowl = y <= 0.78f && (x / 0.62f) * (x / 0.62f) + ((y - 0.78f) / 0.85f) * ((y - 0.78f) / 0.85f) <= 1f ? 1f : 0f;
                    float stem = Mathf.Abs(x) < 0.1f && y > -0.55f && y < 0f ? 1f : 0f;
                    float foot = Mathf.Abs(x) < 0.45f && y > -0.8f && y <= -0.55f ? 1f : 0f;
                    float handleRing = Mathf.Abs(new Vector2(Mathf.Abs(x) - 0.62f, y - 0.45f).magnitude - 0.2f) < 0.07f && Mathf.Abs(x) > 0.6f ? 1f : 0f;
                    return Mathf.Max(Mathf.Max(bowl, stem), Mathf.Max(foot, handleRing));
                }),
                IconShop = WriteSprite("IconShop", 128, 128f, (x, y) =>
                {
                    float bag = Mathf.Clamp01(0.5f - RoundBox(x, y + 0.2f, 64f, 40f, 10f));
                    float handle = y > 0.3f && Mathf.Abs(new Vector2(x, y - 0.3f).magnitude - 0.32f) < 0.08f ? 1f : 0f;
                    return Mathf.Max(bag, handle);
                }),
                IconCoin = WriteSprite("IconCoin", 128, 128f, Radial(d =>
                {
                    float disk = Mathf.Clamp01((0.92f - d) * 64f);
                    float groove = Mathf.Clamp01(1f - Mathf.Abs(d - 0.62f) / 0.06f);
                    return disk * (1f - 0.55f * groove);
                })),
                Shapes = new[]
                {
                    null, // Classic: the Orb sprite (filled in below)
                    WriteSprite("ShapeHalo", 128, 128f, Radial(d =>
                        Mathf.Max(Mathf.Clamp01((0.55f - d) * 64f), Mathf.Clamp01(1f - Mathf.Abs(d - 0.86f) / 0.08f)))),
                    WriteSprite("ShapeTriangle", 128, 128f, (x, y) =>
                    {
                        Vector2 p = new Vector2(x, y + 0.12f);
                        float edge = Mathf.Max(-p.y, Mathf.Max(Vector2.Dot(p, new Vector2(-0.866f, 0.5f)), Vector2.Dot(p, new Vector2(0.866f, 0.5f))));
                        return Mathf.Clamp01((0.46f - edge) * 40f);
                    }),
                    WriteSprite("ShapeSquare", 128, 128f, (x, y) => Mathf.Clamp01(0.5f - RoundBox(x, y, 64f, 50f, 16f))),
                    WriteSprite("ShapePulsar", 128, 128f, (x, y) =>
                    {
                        float core = Mathf.Clamp01((0.5f - Mathf.Sqrt(x * x + y * y)) * 64f);
                        float vertical = Mathf.Abs(y) < 0.97f && Mathf.Abs(x) < 0.14f * (1f - Mathf.Abs(y)) ? 1f : 0f;
                        float horizontal = Mathf.Abs(x) < 0.97f && Mathf.Abs(y) < 0.14f * (1f - Mathf.Abs(x)) ? 1f : 0f;
                        return Mathf.Max(core, Mathf.Max(vertical, horizontal));
                    }),
                },
                TrailDots = WriteSprite("TrailDots", 64, 64f, Radial(d => Mathf.Clamp01((0.5f - d) * 24f))),
                // Gear: eight rounded teeth around a ring with a hole.
                IconGear = WriteSprite("IconGear", 128, 128f, (x, y) =>
                {
                    float r = Mathf.Sqrt(x * x + y * y);
                    float angle = Mathf.Atan2(y, x);
                    float teeth = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.25f, 0.25f, Mathf.Cos(angle * 8f)));
                    float outer = 0.68f + 0.2f * teeth;
                    return Mathf.Clamp01((outer - r) * 64f + 0.5f) * Mathf.Clamp01((r - 0.3f) * 64f + 0.5f);
                }),
            };
        }

        /// <summary>
        /// Signed distance in texture pixels from a rounded box centred in the sprite (negative inside).
        /// x, y are normalised (-1..1); halfTexture is half the texture size, halfBox and radius are in pixels.
        /// </summary>
        private static void SetRepeat(Sprite sprite)
        {
            string path = AssetDatabase.GetAssetPath(sprite);
            var importer = (TextureImporter)AssetImporter.GetAtPath(path);
            if (importer.wrapMode != TextureWrapMode.Repeat)
            {
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.SaveAndReimport();
            }
        }

        private static float RoundBox(float x, float y, float halfTexture, float halfBox, float radius)
        {
            float qx = Mathf.Abs(x) * halfTexture - (halfBox - radius);
            float qy = Mathf.Abs(y) * halfTexture - (halfBox - radius);
            float outside = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude;
            float inside = Mathf.Min(Mathf.Max(qx, qy), 0f);
            return outside + inside - radius;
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
            sprites.Shapes[0] = sprites.Orb;
            GameObject root = CreateOrb("Player", config.playerColor, PlayerOrder, diameter, 0.35f, sprites, materials);

            // Short motion trail: purely cosmetic (the echo route line is drawn separately).
            var trail = root.AddComponent<TrailRenderer>();
            trail.sharedMaterial = materials.Fx;
            trail.time = 0.2f;
            trail.minVertexDistance = 0.03f;
            trail.widthMultiplier = diameter * 0.75f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f, 0f, -1.4f), new Keyframe(1f, 0f, -0.6f, 0f));
            trail.numCapVertices = 4;
            trail.numCornerVertices = 2;
            trail.sortingOrder = PlayerOrder - 2;
            Color head = config.playerColor;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(head, 0f), new GradientColorKey(head, 1f) },
                new[] { new GradientAlphaKey(0.55f, 0f), new GradientAlphaKey(0.18f, 0.5f), new GradientAlphaKey(0f, 1f) });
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

            // Cosmetics: colour, shape and trail style from the player's profile; sparkles for the Sparkle trail.
            ParticleSystem sparkle = CreateTrailSparkle(root.transform, materials);
            var skin = root.AddComponent<PlayerSkin>();
            SetReferences(skin,
                ("body", root.transform.Find("Body").GetComponent<SpriteRenderer>()),
                ("glow", root.transform.Find("Glow").GetComponent<SpriteRenderer>()),
                ("trail", trail),
                ("sparkle", sparkle),
                ("trailMaterial", materials.Fx),
                ("dottedMaterial", materials.TrailDots));
            SetArray(skin, "shapes", sprites.Shapes);
            var serializedSkin = new SerializedObject(skin);
            serializedSkin.FindProperty("diameter").floatValue = diameter;
            serializedSkin.ApplyModifiedPropertiesWithoutUndo();
            return root;
        }

        /// <summary>Small glowing specks dropped along the path (only emitting for the Sparkle trail).</summary>
        private static ParticleSystem CreateTrailSparkle(Transform parent, Materials materials)
        {
            var go = new GameObject("TrailSparkle");
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = 0.45f;
            main.startSpeed = 0.3f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.13f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;
            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;
            emission.rateOverDistance = 0f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.shapeType = ParticleSystemShapeType.Circle;
            shape.radius = 0.08f;
            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
            color.color = new ParticleSystem.MinMaxGradient(fade);
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = materials.Particle;
            renderer.sortingOrder = PlayerOrder - 1;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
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

            // A subtle fading trail (the brief's "translucent purple with a subtle trail"); only drawn while active.
            var trail = root.AddComponent<TrailRenderer>();
            trail.sharedMaterial = materials.Fx;
            trail.time = 0.45f;
            trail.minVertexDistance = 0.04f;
            trail.widthMultiplier = diameter * 0.45f;
            trail.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f));
            trail.numCapVertices = 3;
            trail.sortingOrder = EchoOrder - 2;
            trail.emitting = false;
            var trailColors = new Gradient();
            trailColors.SetKeys(
                new[] { new GradientColorKey(shellColor, 0f), new GradientColorKey(shellColor, 1f) },
                new[] { new GradientAlphaKey(0.45f, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = trailColors;

            var playback = root.AddComponent<EchoPlayback>();
            SetReferences(playback, ("body", body), ("shell", shell), ("glow", glow), ("cue", cue), ("trail", trail));
            return root;
        }

        /// <summary>A Swarm echo: the same look as the Classic echo, in its own prefab for the Swarm pool.</summary>
        private static GameObject CreateSwarmEcho(GameConfig config, float diameter, SpriteSet sprites, Materials materials)
        {
            GameObject root = CreateEcho(config, diameter, sprites, materials);
            root.name = "SwarmEcho";
            return root;
        }

        /// <summary>Swarm rules object with its fixed pool of echoes (GameConfig.swarmMaxEchoes).</summary>
        private static SwarmMode CreateSwarm(GameConfig config, GameObject swarmEchoPrefab, Scene scene)
        {
            var swarm = new GameObject("Swarm").AddComponent<SwarmMode>();
            var echoes = new Object[config.swarmMaxEchoes];
            for (int i = 0; i < echoes.Length; i++)
            {
                var echo = (GameObject)PrefabUtility.InstantiatePrefab(swarmEchoPrefab, scene);
                echo.name = "SwarmEcho " + i;
                echo.transform.SetParent(swarm.transform, false);
                echoes[i] = echo.GetComponent<EchoPlayback>();
            }

            SetArray(swarm, "echoes", echoes);
            return swarm;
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
            SetReferences(feedback,
                ("popupLayer", ui.PopupLayer),
                ("flash", ui.Flash),
                ("sparkles", CreateSparkles(go.transform, materials)),
                ("ambience", CreateAmbience(sprites, materials)));
            return feedback;
        }

        /// <summary>
        /// Sound: loads the generated effects (one per Sfx value) and music stems (one per MusicLayer value) and sets
        /// their import options (effects decompressed on load; music compressed in memory, Vorbis).
        /// Regenerate the WAVs with Tools/generate_audio.py.
        /// </summary>
        private static AudioManager CreateAudio()
        {
            var sound = new GameObject("Audio").AddComponent<AudioManager>();
            string[] sfxNames = Enum.GetNames(typeof(Sfx));
            var sfx = new Object[sfxNames.Length];
            for (int i = 0; i < sfxNames.Length; i++)
            {
                sfx[i] = LoadAudio(SfxFolder + "/" + sfxNames[i] + ".wav", AudioClipLoadType.DecompressOnLoad, 0.7f);
            }

            string[] layerNames = Enum.GetNames(typeof(MusicLayer));
            var music = new Object[layerNames.Length];
            for (int i = 0; i < layerNames.Length; i++)
            {
                music[i] = LoadAudio(MusicFolder + "/" + layerNames[i] + ".wav", AudioClipLoadType.CompressedInMemory, 0.55f);
            }

            SetArray(sound, "sfxClips", sfx);
            SetArray(sound, "musicClips", music);
            return sound;
        }

        private static AudioClip LoadAudio(string path, AudioClipLoadType loadType, float quality)
        {
            var importer = AssetImporter.GetAtPath(path) as AudioImporter;
            if (importer == null)
            {
                throw new InvalidOperationException("[GameSceneBuilder] Missing audio " + path + " (run Tools/generate_audio.py)");
            }

            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            bool dirty = !importer.forceToMono || importer.loadInBackground || settings.loadType != loadType
                || settings.compressionFormat != AudioCompressionFormat.Vorbis || !Mathf.Approximately(settings.quality, quality)
                || settings.preloadAudioData != true;
            if (dirty)
            {
                importer.forceToMono = true;
                importer.loadInBackground = false;
                settings.loadType = loadType;
                settings.compressionFormat = AudioCompressionFormat.Vorbis;
                settings.quality = quality;
                settings.preloadAudioData = true;
                settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
                importer.defaultSampleSettings = settings;
                importer.SaveAndReimport();
            }

            return AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        }

        /// <summary>Sparkle bursts: emitted on demand by FeedbackController; particles shrink, fade and slow down.</summary>
        private static ParticleSystem CreateSparkles(Transform parent, Materials materials)
        {
            var go = new GameObject("Sparkles");
            go.transform.SetParent(parent, false);
            var system = go.AddComponent<ParticleSystem>();
            system.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            ParticleSystem.MainModule main = system.main;
            main.loop = true;
            main.playOnAwake = true;
            main.duration = 1f;
            main.startLifetime = 0.5f;
            main.startSpeed = 0f;
            main.startSize = 0.12f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 400;
            main.gravityModifier = 0f;

            ParticleSystem.EmissionModule emission = system.emission;
            emission.rateOverTime = 0f;
            ParticleSystem.ShapeModule shape = system.shape;
            shape.enabled = false;

            ParticleSystem.SizeOverLifetimeModule size = system.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0f)));

            ParticleSystem.ColorOverLifetimeModule color = system.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
            color.color = new ParticleSystem.MinMaxGradient(fade);

            ParticleSystem.LimitVelocityOverLifetimeModule drag = system.limitVelocityOverLifetime;
            drag.enabled = true;
            drag.drag = new ParticleSystem.MinMaxCurve(3.5f);
            drag.multiplyDragByParticleSize = false;
            drag.multiplyDragByParticleVelocity = false;

            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = materials.Particle;
            renderer.renderMode = ParticleSystemRenderMode.Billboard;
            renderer.sortingOrder = FxOrder + 1;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return system;
        }

        /// <summary>Reactive background: two drifting glows behind the grid and a ripple ring.</summary>
        private static ArenaAmbience CreateAmbience(SpriteSet sprites, Materials materials)
        {
            var go = new GameObject("Ambience");
            SpriteRenderer glowA = CreateSprite("GlowA", go.transform, sprites.Glow, materials.Sprite, Color.clear, AmbienceOrder);
            SpriteRenderer glowB = CreateSprite("GlowB", go.transform, sprites.Glow, materials.Sprite, Color.clear, AmbienceOrder);
            SpriteRenderer ripple = CreateSprite("Ripple", go.transform, sprites.Ring, materials.Sprite, Color.clear, RippleOrder);
            ripple.enabled = false;
            var ambience = go.AddComponent<ArenaAmbience>();
            SetReferences(ambience, ("glowA", glowA), ("glowB", glowB), ("ripple", ripple));
            return ambience;
        }

        /// <summary>
        /// Mobile-tuned bloom (quarter resolution, no high-quality filtering) so the neon actually glows, plus a soft
        /// vignette. The profile asset is created once and its values re-applied on every build.
        /// </summary>
        private static void CreatePostProcessing(Camera cam)
        {
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(PostFxProfilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, PostFxProfilePath);
            }

            Bloom bloom = GetOrAddOverride<Bloom>(profile);
            bloom.threshold.Override(0.72f);
            bloom.intensity.Override(1.15f);
            bloom.scatter.Override(0.68f);
            bloom.highQualityFiltering.Override(false);
            bloom.downscale.Override(BloomDownscaleMode.Quarter);
            // Dual blur and four iterations: Unity's recommended cheaper bloom for mobile GPUs.
            bloom.filter.Override(BloomFilterMode.Dual);
            bloom.maxIterations.Override(4);

            Vignette vignette = GetOrAddOverride<Vignette>(profile);
            vignette.color.Override(Color.black);
            vignette.intensity.Override(0.26f);
            vignette.smoothness.Override(0.5f);
            EditorUtility.SetDirty(profile);

            var volume = new GameObject("PostFX").AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 1f;
            volume.sharedProfile = profile;

            UniversalAdditionalCameraData data = cam.GetUniversalAdditionalCameraData();
            data.renderPostProcessing = true;
            data.antialiasing = AntialiasingMode.None;
        }

        private static T GetOrAddOverride<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (!profile.TryGet(out T component))
            {
                component = profile.Add<T>(true);
                component.name = typeof(T).Name;
                component.hideFlags = HideFlags.HideInInspector | HideFlags.HideInHierarchy;
                AssetDatabase.AddObjectToAsset(component, profile);
            }

            component.active = true;
            EditorUtility.SetDirty(component);
            return component;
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
