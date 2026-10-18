using System;
using System.IO;
using UnityEditor;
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
        private const string MaterialPath = MaterialFolder + "/SpriteUnlit.mat";
        private const string UnlitSpriteShaderPath = "Packages/com.unity.render-pipelines.universal/Shaders/2D/Sprite-Unlit-Default.shader";

        // Sprite sorting orders; higher draws on top.
        private const int FloorOrder = -10;
        private const int BorderOrder = -5;
        private const int PickupOrder = 0;
        private const int EchoOrder = 5;
        private const int PlayerOrder = 10;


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
            Material material = LoadOrCreateMaterial();

            float orbDiameter = config.playerRadius * 2f;
            GameObject playerSource = CreateOrb("Player", config.playerColor, PlayerOrder, orbDiameter, 0.35f, sprites, material);
            playerSource.AddComponent<PlayerController>();
            GameObject playerPrefab = SavePrefab(playerSource);
            // The echo replays the player's path, so it shares the player's size.
            GameObject echoPrefab = SavePrefab(CreateEcho(config, orbDiameter, sprites, material));
            GameObject cellPrefab = SavePrefab(CreatePickup("EnergyCell", CollectibleType.EnergyCell, sprites.Hex,
                config.energyCellColor, config.energyCellRadius * 2.2f, sprites, material));
            GameObject sparkPrefab = SavePrefab(CreatePickup("ResonanceSpark", CollectibleType.ResonanceSpark, sprites.Star,
                config.resonanceSparkColor, config.resonanceSparkRadius * 2.8f, sprites, material));

            Camera cam = CreateCamera(config);
            Arena arena = CreateArena(config, sprites, material);
            ArenaLayout layout = ArenaLayout.Compute(ReferenceResolution.x, ReferenceResolution.y,
                new Rect(Vector2.zero, ReferenceResolution), config);
            arena.Apply(layout, cam, config.borderThickness);
            Rect bounds = layout.Bounds;

            var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
            player.transform.position = new Vector3(0f, bounds.yMin + bounds.height * 0.3f, 0f);

            // Phase 1 placeholder: shown at a fixed spot so its look can be checked. Playback arrives in Phase 3.
            var echo = (GameObject)PrefabUtility.InstantiatePrefab(echoPrefab, scene);
            echo.transform.position = new Vector3(bounds.width * 0.2f, bounds.height * 0.1f, 0f);

            var collectibles = new GameObject("Collectibles").AddComponent<CollectibleSpawner>();
            SetReferences(collectibles,
                ("energyCellPrefab", cellPrefab.GetComponent<Collectible>()),
                ("resonanceSparkPrefab", sparkPrefab.GetComponent<Collectible>()));

            HUDController hud = CreateUI(config);
            CreateEventSystem();

            var manager = new GameObject("GameManager").AddComponent<GameManager>();
            SetReferences(manager,
                ("config", config),
                ("gameCamera", cam),
                ("arena", arena),
                ("hud", hud),
                ("player", player.GetComponent<PlayerController>()),
                ("echo", echo.GetComponent<EchoPlayback>()),
                ("collectibles", collectibles));

            ValidateReferences(manager);
            ValidateReferences(collectibles);
            ValidateReferences(echo.GetComponent<EchoPlayback>());
            ValidateReferences(arena);
            ValidateReferences(hud);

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
        }

        private static void RegisterSceneInBuildSettings()
        {
            var scenes = new System.Collections.Generic.List<EditorBuildSettingsScene>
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

        private static Material LoadOrCreateMaterial()
        {
            Shader shader = AssetDatabase.LoadAssetAtPath<Shader>(UnlitSpriteShaderPath);
            if (shader == null)
            {
                Debug.LogWarning("[GameSceneBuilder] URP unlit sprite shader not found; falling back to Sprites/Default.");
                shader = Shader.Find("Sprites/Default");
            }

            var material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
            if (material == null)
            {
                material = new Material(shader) { name = "SpriteUnlit" };
                AssetDatabase.CreateAsset(material, MaterialPath);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
                EditorUtility.SetDirty(material);
            }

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
        private static Sprite WriteSprite(string name, int size, float pixelsPerUnit, Func<float, float, float> alphaAt)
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
            SpriteSet sprites, Material material)
        {
            var root = new GameObject(name);

            SpriteRenderer body = CreateSprite("Body", root.transform, sprites.Orb, material, color, order);
            body.transform.localScale = Vector3.one * diameter;

            Color glowColor = color;
            glowColor.a *= glowAlpha;
            SpriteRenderer glow = CreateSprite("Glow", root.transform, sprites.Glow, material, glowColor, order - 1);
            glow.transform.localScale = Vector3.one * diameter * 2.6f;

            return root;
        }

        private static GameObject CreateEcho(GameConfig config, float diameter, SpriteSet sprites, Material material)
        {
            GameObject root = CreateOrb("Echo", config.echoColor, EchoOrder, diameter, 0.5f, sprites, material);

            // "Incoming" cue: a ring that closes in on the emergence point. Hidden until needed.
            SpriteRenderer cue = CreateSprite("Cue", root.transform, sprites.Ring, material, config.echoColor, EchoOrder + 1);
            cue.transform.localScale = Vector3.one * diameter * 1.6f;
            cue.enabled = false;

            var trail = root.AddComponent<TrailRenderer>();
            trail.sharedMaterial = material;
            trail.time = 0.35f;
            trail.minVertexDistance = 0.04f;
            trail.widthMultiplier = diameter * 0.7f;
            trail.widthCurve = AnimationCurve.Linear(0f, 1f, 1f, 0f);
            trail.numCapVertices = 4;
            trail.sortingOrder = EchoOrder - 2;
            trail.emitting = false;
            Color head = config.echoColor;
            head.a *= 0.45f;
            var gradient = new Gradient();
            gradient.SetKeys(
                new[] { new GradientColorKey(head, 0f), new GradientColorKey(head, 1f) },
                new[] { new GradientAlphaKey(head.a, 0f), new GradientAlphaKey(0f, 1f) });
            trail.colorGradient = gradient;

            var playback = root.AddComponent<EchoPlayback>();
            SetReferences(playback,
                ("body", root.transform.Find("Body").GetComponent<SpriteRenderer>()),
                ("glow", root.transform.Find("Glow").GetComponent<SpriteRenderer>()),
                ("cue", cue),
                ("trail", trail));
            return root;
        }

        /// <summary>Pickup root (Collectible, unscaled) with a tinted shape and a soft glow behind it.</summary>
        private static GameObject CreatePickup(string name, CollectibleType type, Sprite shape, Color color, float visualSize,
            SpriteSet sprites, Material material)
        {
            var root = new GameObject(name);
            var collectible = root.AddComponent<Collectible>();
            var serialized = new SerializedObject(collectible);
            serialized.FindProperty("type").enumValueIndex = (int)type;
            serialized.ApplyModifiedPropertiesWithoutUndo();

            SpriteRenderer body = CreateSprite("Body", root.transform, shape, material, color, PickupOrder);
            body.transform.localScale = Vector3.one * visualSize;

            Color glowColor = color;
            glowColor.a *= 0.4f;
            SpriteRenderer glow = CreateSprite("Glow", root.transform, sprites.Glow, material, glowColor, PickupOrder - 1);
            glow.transform.localScale = Vector3.one * visualSize * 2.2f;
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

        private static Arena CreateArena(GameConfig config, SpriteSet sprites, Material material)
        {
            var arena = new GameObject("Arena").AddComponent<Arena>();
            Transform t = arena.transform;
            SetReferences(arena,
                ("floor", CreateSprite("Floor", t, sprites.Pixel, material, config.arenaFloorColor, FloorOrder)),
                ("borderTop", CreateSprite("BorderTop", t, sprites.Pixel, material, config.arenaBorderColor, BorderOrder)),
                ("borderBottom", CreateSprite("BorderBottom", t, sprites.Pixel, material, config.arenaBorderColor, BorderOrder)),
                ("borderLeft", CreateSprite("BorderLeft", t, sprites.Pixel, material, config.arenaBorderColor, BorderOrder)),
                ("borderRight", CreateSprite("BorderRight", t, sprites.Pixel, material, config.arenaBorderColor, BorderOrder)));
            return arena;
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

        private static HUDController CreateUI(GameConfig config)
        {
            var canvasGo = new GameObject("UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.layer = LayerMask.NameToLayer("UI");
            var canvas = canvasGo.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            RectTransform safeArea = CreateRect("SafeArea", canvasGo.transform);
            Stretch(safeArea);
            safeArea.gameObject.AddComponent<SafeAreaFitter>();

            // In-run HUD: a thin band along the top of the safe area, above the arena.
            RectTransform hud = CreateRect("HUD", safeArea);
            hud.anchorMin = new Vector2(0f, 1f);
            hud.anchorMax = new Vector2(1f, 1f);
            hud.pivot = new Vector2(0.5f, 1f);
            hud.sizeDelta = new Vector2(0f, 150f);
            hud.anchoredPosition = Vector2.zero;

            Text score = CreateText("ScoreText", hud, "0", 76, TextAnchor.MiddleLeft, Color.white, FontStyle.Bold);
            Place(score.rectTransform, new Vector2(0f, 0f), new Vector2(0.5f, 1f), new Vector2(56f, 0f), Vector2.zero);

            Text time = CreateText("TimeText", hud, "0:00", 58, TextAnchor.MiddleRight, new Color(0.75f, 0.82f, 0.95f, 1f), FontStyle.Normal);
            Place(time.rectTransform, new Vector2(0.5f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-56f, 0f));

            // Main menu overlay.
            RectTransform menu = CreateRect("MenuPanel", safeArea);
            Stretch(menu);
            var dim = menu.gameObject.AddComponent<Image>();
            dim.color = new Color(0f, 0f, 0f, 0.5f);

            Text title = CreateText("Title", menu, "ECHO RUN", 150, TextAnchor.MiddleCenter, config.playerColor, FontStyle.Bold);
            PlaceCentered(title.rectTransform, new Vector2(0.5f, 0.66f), new Vector2(1000f, 220f));

            Text tagline = CreateText("Tagline", menu, "Your past comes back.\nCollect energy. Avoid your echo.", 48,
                TextAnchor.MiddleCenter, new Color(0.82f, 0.86f, 0.96f, 1f), FontStyle.Normal);
            PlaceCentered(tagline.rectTransform, new Vector2(0.5f, 0.55f), new Vector2(960f, 170f));

            Button play = CreateButton("PlayButton", menu, "PLAY", config.playerColor, config.backgroundColor);
            PlaceCentered((RectTransform)play.transform, new Vector2(0.5f, 0.36f), new Vector2(560f, 170f));

            // Game over overlay (hidden until a run ends).
            RectTransform gameOver = CreateRect("GameOverPanel", safeArea);
            Stretch(gameOver);
            var gameOverDim = gameOver.gameObject.AddComponent<Image>();
            gameOverDim.color = new Color(0f, 0f, 0f, 0.55f);

            Text gameOverTitle = CreateText("Title", gameOver, "RUN OVER", 120, TextAnchor.MiddleCenter,
                config.resonanceSparkColor, FontStyle.Bold);
            PlaceCentered(gameOverTitle.rectTransform, new Vector2(0.5f, 0.64f), new Vector2(1000f, 200f));

            Text finalScore = CreateText("FinalScoreText", gameOver, "Score 0", 76, TextAnchor.MiddleCenter, Color.white, FontStyle.Bold);
            PlaceCentered(finalScore.rectTransform, new Vector2(0.5f, 0.54f), new Vector2(960f, 140f));

            Button restart = CreateButton("RestartButton", gameOver, "RESTART", config.playerColor, config.backgroundColor);
            PlaceCentered((RectTransform)restart.transform, new Vector2(0.5f, 0.4f), new Vector2(560f, 170f));

            Button toMenu = CreateButton("MenuButton", gameOver, "MENU", new Color(0.16f, 0.2f, 0.32f, 1f), Color.white);
            PlaceCentered((RectTransform)toMenu.transform, new Vector2(0.5f, 0.3f), new Vector2(400f, 130f));
            gameOver.gameObject.SetActive(false);

            var controller = canvasGo.AddComponent<HUDController>();
            SetReferences(controller,
                ("hudRoot", hud.gameObject),
                ("scoreText", score),
                ("timeText", time),
                ("menuPanel", menu.gameObject),
                ("playButton", play),
                ("gameOverPanel", gameOver.gameObject),
                ("finalScoreText", finalScore),
                ("restartButton", restart),
                ("menuButton", toMenu));
            return controller;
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

        private static Button CreateButton(string name, Transform parent, string label, Color fill, Color labelColor)
        {
            RectTransform rect = CreateRect(name, parent);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
            image.type = Image.Type.Sliced;
            image.color = fill;
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;

            Text text = CreateText("Label", rect, label, 72, TextAnchor.MiddleCenter, labelColor, FontStyle.Bold);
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

        // ---------------------------------------------------------------- Serialization helper

        /// <summary>Assigns private [SerializeField] references; throws if a field name doesn't exist.</summary>
        private static void SetReferences(Object target, params (string field, Object value)[] references)
        {
            var serialized = new SerializedObject(target);
            foreach ((string field, Object value) in references)
            {
                SerializedProperty property = serialized.FindProperty(field);
                if (property == null)
                {
                    throw new InvalidOperationException("[GameSceneBuilder] " + target.GetType().Name + " has no serialized field '" + field + "'.");
                }

                property.objectReferenceValue = value;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Throws if any top-level object reference field on the component is unassigned.</summary>
        private static void ValidateReferences(Object target)
        {
            SerializedProperty property = new SerializedObject(target).GetIterator();
            bool enterChildren = true;
            while (property.NextVisible(enterChildren))
            {
                enterChildren = false;
                if (property.propertyType == SerializedPropertyType.ObjectReference
                    && property.name != "m_Script"
                    && property.objectReferenceValue == null)
                {
                    throw new InvalidOperationException("[GameSceneBuilder] " + target.GetType().Name + "." + property.name + " is null after building.");
                }
            }
        }
    }
}
