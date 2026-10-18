using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EchoRun.EditorTools
{
    /// <summary>
    /// Renders Game.unity at several portrait resolutions to PNGs in Logs/Previews, so layout can be
    /// checked without a device. The scene is reopened afterwards; nothing is saved.
    /// Batch mode (needs graphics, so no -nographics): -executeMethod EchoRun.EditorTools.PreviewCapture.CaptureFromCommandLine
    /// </summary>
    public static class PreviewCapture
    {
        private const string ScenePath = "Assets/Scenes/Game.unity";
        private const string OutputFolder = "Logs/Previews";

        private static readonly Vector2Int[] Resolutions =
        {
            new Vector2Int(1080, 1920), // 16:9
            new Vector2Int(1080, 2400), // 20:9
            new Vector2Int(1440, 3200), // 20:9 high density
            new Vector2Int(1200, 1920), // 16:10 tablet-like
        };

        [MenuItem("Echo Run/Capture Layout Previews")]
        private static void CaptureFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            {
                return;
            }

            Capture();
            EditorUtility.RevealInFinder(OutputFolder);
        }

        public static void CaptureFromCommandLine()
        {
            Capture();
        }

        public static void Capture()
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var game = Object.FindAnyObjectByType<GameManager>();
            var hud = Object.FindAnyObjectByType<HUDController>();
            var canvas = hud.GetComponent<Canvas>();
            var scaler = hud.GetComponent<CanvasScaler>();
            Camera cam = GetReference<Camera>(game, "gameCamera");
            var menuPanel = GetReference<GameObject>(hud, "menuPanel");
            var hudRoot = GetReference<GameObject>(hud, "hudRoot");
            var gameOverPanel = GetReference<GameObject>(hud, "gameOverPanel");
            GameConfig config = game.Config;

            Directory.CreateDirectory(OutputFolder);

            // Lay the canvas out in world space in front of the camera, reproducing CanvasScaler's
            // match-width-or-height maths, so the capture does not depend on a canvas update tick.
            scaler.enabled = false;
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 1000;
            var canvasRect = (RectTransform)canvas.transform;

            // Without this, the first render can use placeholder textures/shaders that are still loading.
            bool previousAsync = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
            Render(cam, 64, 64, null);

            foreach (Vector2Int res in Resolutions)
            {
                ArenaLayout layout = ArenaLayout.Compute(res.x, res.y, new Rect(0f, 0f, res.x, res.y), config);
                game.Arena.Apply(layout, cam, config.borderThickness);

                float logW = Mathf.Log(res.x / scaler.referenceResolution.x, 2f);
                float logH = Mathf.Log(res.y / scaler.referenceResolution.y, 2f);
                float scale = Mathf.Pow(2f, Mathf.Lerp(logW, logH, scaler.matchWidthOrHeight));
                float worldPerPixel = 2f * cam.orthographicSize / res.y;
                canvasRect.sizeDelta = new Vector2(res.x / scale, res.y / scale);
                canvasRect.localScale = Vector3.one * worldPerPixel * scale;
                canvasRect.position = cam.transform.position + cam.transform.forward * 1f;
                canvasRect.rotation = cam.transform.rotation;

                foreach (bool showMenu in new[] { true, false })
                {
                    menuPanel.SetActive(showMenu);
                    hudRoot.SetActive(!showMenu);
                    string file = Path.Combine(OutputFolder, $"{res.x}x{res.y}_{(showMenu ? "menu" : "play")}.png");
                    Render(cam, res.x, res.y, file);
                }

                Debug.Log($"[PreviewCapture] {res.x}x{res.y}: arena {layout.ArenaSize}, ortho {layout.OrthographicSize:0.###}");
            }

            Vector2Int last = Resolutions[Resolutions.Length - 1];
            gameOverPanel.SetActive(true);
            Render(cam, last.x, last.y, Path.Combine(OutputFolder, $"{last.x}x{last.y}_gameover.png"));
            gameOverPanel.SetActive(false);

            CapturePickups(game, cam, config, last);
            CaptureEchoStates(game, cam, config, last);
            ShaderUtil.allowAsyncCompilation = previousAsync;

            // Discard the temporary changes.
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            Debug.Log("[PreviewCapture] Wrote previews to " + Path.GetFullPath(OutputFolder));
        }

        /// <summary>Places one of each pickup next to the player to check their look and contrast.</summary>
        private static void CapturePickups(GameManager game, Camera cam, GameConfig config, Vector2Int res)
        {
            CollectibleSpawner spawner = game.Collectibles;
            var history = new EchoRecorder(4, 0f);
            spawner.Initialize(config, game.Arena, history, game.Player, game.Echo);
            Vector2 p = game.Player.Position;
            spawner.SpawnAt(CollectibleType.EnergyCell, p + new Vector2(-1.6f, 1.2f), 0f);
            spawner.SpawnAt(CollectibleType.ResonanceSpark, p + new Vector2(1.6f, 1.2f), 0f);
            Render(cam, res.x, res.y, Path.Combine(OutputFolder, $"{res.x}x{res.y}_pickups.png"));
        }

        /// <summary>Drives the echo with a synthetic path to show its "incoming" cue and active look (no trail: it needs frames).</summary>
        private static void CaptureEchoStates(GameManager game, Camera cam, GameConfig config, Vector2Int res)
        {
            var history = new EchoRecorder(16, 0f);
            history.Record(0f, new Vector2(1.5f, 1.5f));
            history.Record(config.echoDelay + 10f, new Vector2(1.5f, 1.5f));
            EchoPlayback echo = game.Echo;
            echo.Initialize(config, history);

            float cueDuration = Mathf.Min(config.echoCueDuration, config.echoDelay);
            echo.Tick(config.echoDelay - cueDuration * 0.5f);
            Render(cam, res.x, res.y, Path.Combine(OutputFolder, $"{res.x}x{res.y}_echo_incoming.png"));

            echo.Tick(config.echoDelay + 0.5f);
            Render(cam, res.x, res.y, Path.Combine(OutputFolder, $"{res.x}x{res.y}_echo_active.png"));
        }

        private static void Render(Camera cam, int width, int height, string path)
        {
            RenderTexture rt = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32);
            RenderTexture previousActive = RenderTexture.active;
            try
            {
                Canvas.ForceUpdateCanvases();
                cam.targetTexture = rt;
                cam.Render();
                RenderTexture.active = rt;
                var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
                texture.ReadPixels(new Rect(0f, 0f, width, height), 0, 0);
                texture.Apply();
                if (path != null)
                {
                    File.WriteAllBytes(path, texture.EncodeToPNG());
                }

                Object.DestroyImmediate(texture);
            }
            finally
            {
                cam.targetTexture = null;
                RenderTexture.active = previousActive;
                RenderTexture.ReleaseTemporary(rt);
            }
        }

        private static T GetReference<T>(Object target, string field) where T : Object
        {
            var value = new SerializedObject(target).FindProperty(field)?.objectReferenceValue as T;
            if (value == null)
            {
                throw new System.InvalidOperationException($"[PreviewCapture] {target.GetType().Name}.{field} is not assigned.");
            }

            return value;
        }
    }
}
