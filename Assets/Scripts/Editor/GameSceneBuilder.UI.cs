using UnityEditor;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace EchoRun.EditorTools
{
    /// <summary>
    /// UI half of the scene builder: the canvas, HUD bar, menus and overlays in the "polished neon" style
    /// (neon outline buttons, glass panels, EchoRun Display / Exo 2 fonts). Object names that tests look up
    /// (MenuPanel, HUD, PlayButton, PausePanel/ResumeButton, ShieldMeter/Label, EchoLabel, ...) must stay.
    /// </summary>
    public static partial class GameSceneBuilder
    {
        private const string FontFolder = "Assets/Art/Fonts";

        private struct UiFonts
        {
            /// <summary>EchoRun Display Bold (from Orbitron): numbers, buttons, banners.</summary>
            public Font Display;

            /// <summary>EchoRun Display Black: titles and big numbers.</summary>
            public Font DisplayBlack;

            /// <summary>Exo 2 Medium: body text.</summary>
            public Font Body;

            /// <summary>Exo 2 Bold: labels and emphasis.</summary>
            public Font BodyBold;
        }

        private static readonly Color SoftWhite = new Color(0.82f, 0.86f, 0.96f, 1f);
        private static readonly Color Dim = new Color(0.62f, 0.68f, 0.82f, 1f);
        private static readonly Color GlassFill = new Color(0.03f, 0.05f, 0.11f, 0.82f);
        private static readonly Color GlassEdge = new Color(0.6f, 0.85f, 1f, 0.16f);
        private static readonly Color NewBestColor = new Color(1f, 0.82f, 0.3f, 1f);

        private static UiFonts LoadFonts()
        {
            return new UiFonts
            {
                Display = LoadFont("EchoRunDisplay-Bold.ttf"),
                DisplayBlack = LoadFont("EchoRunDisplay-Black.ttf"),
                Body = LoadFont("Exo2-Medium.ttf"),
                BodyBold = LoadFont("Exo2-Bold.ttf"),
            };
        }

        private static Font LoadFont(string file)
        {
            var font = AssetDatabase.LoadAssetAtPath<Font>(FontFolder + "/" + file);
            if (font == null)
            {
                throw new System.InvalidOperationException("[GameSceneBuilder] Missing font " + FontFolder + "/" + file);
            }

            return font;
        }

        private static UiRefs CreateUI(GameConfig config, SpriteSet sprites)
        {
            UiFonts fonts = LoadFonts();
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

            Color cyan = config.playerColor;
            Color echoText = config.echoColor;
            echoText.a = 1f;
            string delay = config.echoDelay.ToString("0.#");

            // ------------------------------------------------ In-run HUD: a slim glass bar at the top.
            RectTransform hud = CreateRect("HUD", safeArea);
            hud.anchorMin = new Vector2(0f, 1f);
            hud.anchorMax = new Vector2(1f, 1f);
            hud.pivot = new Vector2(0.5f, 1f);
            hud.sizeDelta = new Vector2(0f, 200f);
            hud.anchoredPosition = Vector2.zero;

            RectTransform bar = CreateGlass("Bar", hud, sprites);
            Place(bar, Vector2.zero, Vector2.one, new Vector2(24f, 10f), new Vector2(-24f, -10f));

            Text score = CreateText("ScoreText", bar, "0", fonts.DisplayBlack, 66, TextAnchor.MiddleLeft, Color.white);
            score.rectTransform.pivot = new Vector2(0f, 0.5f);
            Place(score.rectTransform, new Vector2(0f, 0.45f), new Vector2(0.42f, 1f), new Vector2(34f, 0f), Vector2.zero);

            Text time = CreateText("TimeText", bar, "0:00", fonts.Display, 46, TextAnchor.MiddleRight, SoftWhite);
            Place(time.rectTransform, new Vector2(0.58f, 0.45f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-34f, 0f));

            Button pauseButton = CreateNeonButton("PauseButton", hud, "", cyan, config.backgroundColor, fonts, 30, sprites, false);
            PlaceCentered((RectTransform)pauseButton.transform, new Vector2(0.5f, 0.69f), new Vector2(104f, 86f));
            for (int i = 0; i < 2; i++)
            {
                Image pauseBar = CreateImage("Bar " + i, pauseButton.transform, sprites.RoundRect, cyan);
                pauseBar.pixelsPerUnitMultiplier = 6f;
                PlaceCentered(pauseBar.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(13f, 40f));
                pauseBar.rectTransform.anchoredPosition = new Vector2(i == 0 ? -12f : 12f, 0f);
            }

            // Row 2: shield meter (left) and the active power-up (right).
            Color shieldColor = config.GetPowerUp(PowerUpType.Shield).color;
            RectTransform meter = CreateRect("ShieldMeter", bar);
            Place(meter, new Vector2(0f, 0.08f), new Vector2(0.47f, 0.47f), new Vector2(34f, 0f), Vector2.zero);
            Image shieldIcon = CreateImage("Icon", meter, sprites.IconShield, shieldColor);
            Place(shieldIcon.rectTransform, new Vector2(0f, 0.1f), new Vector2(0f, 0.95f), Vector2.zero, new Vector2(34f, 0f));
            Text meterLabel = CreateText("Label", meter, config.GetPowerUp(PowerUpType.Shield).displayName, fonts.BodyBold, 26,
                TextAnchor.UpperLeft, shieldColor);
            Place(meterLabel.rectTransform, new Vector2(0f, 0.45f), Vector2.one, new Vector2(46f, 0f), Vector2.zero);
            Image meterFill = CreateBar("Meter", meter, sprites, shieldColor, 46f);
            meter.gameObject.SetActive(false);

            RectTransform active = CreateRect("ActivePowerUp", bar);
            Place(active, new Vector2(0.53f, 0.08f), new Vector2(1f, 0.47f), Vector2.zero, new Vector2(-34f, 0f));
            Text activeName = CreateText("Name", active, "", fonts.BodyBold, 26, TextAnchor.UpperRight, Color.white);
            Place(activeName.rectTransform, new Vector2(0f, 0.45f), Vector2.one, Vector2.zero, Vector2.zero);
            Image activeFill = CreateBar("Timer", active, sprites, Color.white, 0f);
            active.gameObject.SetActive(false);

            // Echo countdown / warning banner just inside the top of the arena.
            Text banner = CreateText("EchoBanner", hud, "", fonts.Display, 42, TextAnchor.MiddleCenter, echoText);
            banner.rectTransform.anchorMin = new Vector2(0f, 0f);
            banner.rectTransform.anchorMax = new Vector2(1f, 0f);
            banner.rectTransform.pivot = new Vector2(0.5f, 1f);
            banner.rectTransform.sizeDelta = new Vector2(0f, 90f);
            banner.rectTransform.anchoredPosition = new Vector2(0f, -70f);
            AddTextGlow(banner, echoText);
            banner.gameObject.SetActive(false);

            // ------------------------------------------------ World-following texts: popups, orb names, echo label.
            RectTransform popupLayer = CreateRect("PopupLayer", safeArea);
            Stretch(popupLayer);
            var popups = new Text[PopupPoolSize];
            for (int i = 0; i < popups.Length; i++)
            {
                popups[i] = CreateText("Popup " + i, popupLayer, "", fonts.DisplayBlack, 52, TextAnchor.MiddleCenter, Color.white);
                PlaceCentered(popups[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(560f, 90f));
                AddTextShadow(popups[i]);
                popups[i].gameObject.SetActive(false);
            }

            var orbLabels = new Text[2];
            for (int i = 0; i < orbLabels.Length; i++)
            {
                orbLabels[i] = CreateText("OrbLabel " + i, popupLayer, "", fonts.BodyBold, 30, TextAnchor.MiddleCenter, Color.white);
                PlaceCentered(orbLabels[i].rectTransform, new Vector2(0.5f, 0.5f), new Vector2(420f, 60f));
                AddTextShadow(orbLabels[i]);
                orbLabels[i].gameObject.SetActive(false);
            }

            Text echoLabel = CreateText("EchoLabel", popupLayer, "", fonts.BodyBold, 34, TextAnchor.MiddleCenter, echoText);
            PlaceCentered(echoLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(700f, 70f));
            AddTextShadow(echoLabel);
            echoLabel.gameObject.SetActive(false);

            // ------------------------------------------------ Main menu: title, live demo, difficulty, PLAY.
            RectTransform menu = CreatePanel("MenuPanel", safeArea, 0.55f);

            CreateTitle("Title", menu, "ECHO <color=#" + ColorUtility.ToHtmlStringRGB(echoText) + ">RUN</color>", fonts.DisplayBlack, 150,
                cyan, sprites, new Vector2(0.5f, 0.815f));

            Text tagline = CreateText("Tagline", menu, "Your past comes back.\nCollect energy. Avoid your echo.", fonts.Body, 42,
                TextAnchor.MiddleCenter, SoftWhite);
            PlaceCentered(tagline.rectTransform, new Vector2(0.5f, 0.735f), new Vector2(960f, 120f));

            MenuDemo demo = CreateMenuDemo(menu, config, fonts, sprites);
            PlaceCentered((RectTransform)demo.transform, new Vector2(0.5f, 0.575f), new Vector2(880f, 360f));

            Text demoHint = CreateText("DemoHint", menu, "Your echo replays your exact path " + delay + " s later. Don't touch it.",
                fonts.Body, 32, TextAnchor.MiddleCenter, Dim);
            PlaceCentered(demoHint.rectTransform, new Vector2(0.5f, 0.457f), new Vector2(960f, 60f));

            DifficultySetting[] difficulties = config.difficulties != null && config.difficulties.Length > 0
                ? config.difficulties
                : new[] { config.GetDifficulty(0) };
            var difficultyButtons = new Object[difficulties.Length];
            for (int i = 0; i < difficulties.Length; i++)
            {
                float x = difficulties.Length == 1 ? 0.5f : (float)i / (difficulties.Length - 1);
                Button b = CreateNeonButton("Difficulty " + difficulties[i].name, menu, difficulties[i].name, cyan,
                    config.backgroundColor, fonts, 38, sprites, false);
                PlaceCentered((RectTransform)b.transform, new Vector2(Mathf.Lerp(0.2f, 0.8f, x), 0.383f), new Vector2(286f, 100f));
                difficultyButtons[i] = b;
            }

            Text hint = CreateText("DifficultyHint", menu, "", fonts.Body, 34, TextAnchor.MiddleCenter, SoftWhite);
            PlaceCentered(hint.rectTransform, new Vector2(0.5f, 0.328f), new Vector2(980f, 60f));

            Button play = CreateNeonButton("PlayButton", menu, "PLAY", cyan, config.backgroundColor, fonts, 70, sprites, true);
            PlaceCentered((RectTransform)play.transform, new Vector2(0.5f, 0.228f), new Vector2(540f, 150f));

            Button howToPlay = CreateNeonButton("HowToPlayButton", menu, "HOW TO PLAY", SoftWhite, config.backgroundColor, fonts, 32,
                sprites, false);
            PlaceCentered((RectTransform)howToPlay.transform, new Vector2(0.5f, 0.125f), new Vector2(420f, 90f));

            // ------------------------------------------------ How to play: what everything on screen is.
            RectTransform howTo = CreatePanel("HowToPlayPanel", safeArea, 0.7f);
            Text howTitle = CreateText("Title", howTo, "HOW TO PLAY", fonts.DisplayBlack, 76, TextAnchor.MiddleCenter, cyan);
            PlaceCentered(howTitle.rectTransform, new Vector2(0.5f, 0.84f), new Vector2(1000f, 120f));
            AddTextGlow(howTitle, cyan);

            Color shield = config.GetPowerUp(PowerUpType.Shield).color;
            CreateInfoCard(howTo, 0.735f, sprites.Orb, cyan, "YOU", "Drag anywhere. The orb follows your finger.", fonts, sprites);
            CreateInfoCard(howTo, 0.635f, sprites.Ring, echoText, "YOUR ECHO",
                "Replays your exact route " + delay + " s later. Touching it ends the run.", fonts, sprites);
            CreateInfoCard(howTo, 0.535f, sprites.Hex, config.energyCellColor, "ENERGY  +" + config.energyCellScore,
                "Collect gold cells. They also charge your shield meter.", fonts, sprites);
            CreateInfoCard(howTo, 0.435f, sprites.Star, config.resonanceSparkColor, "SPARK  +" + config.resonanceSparkScore,
                "Lands on your route. Only your echo can collect it.", fonts, sprites);
            CreateInfoCard(howTo, 0.335f, sprites.Badge, shield, "POWER-UPS",
                "Diamond orbs with special powers. A new one unlocks after each run.", fonts, sprites);

            Button howToClose = CreateNeonButton("CloseButton", howTo, "GOT IT", cyan, config.backgroundColor, fonts, 54, sprites, true);
            PlaceCentered((RectTransform)howToClose.transform, new Vector2(0.5f, 0.2f), new Vector2(460f, 130f));
            howTo.gameObject.SetActive(false);

            // ------------------------------------------------ Game over: score, best, unlocks.
            RectTransform gameOver = CreatePanel("GameOverPanel", safeArea, 0.62f);
            Color magenta = config.resonanceSparkColor;
            CreateTitle("Title", gameOver, "RUN OVER", fonts.DisplayBlack, 116, magenta, sprites, new Vector2(0.5f, 0.75f));

            Text cause = CreateText("Cause", gameOver, "You touched your echo: your own path from " + delay + " s ago.", fonts.Body, 36,
                TextAnchor.MiddleCenter, SoftWhite);
            PlaceCentered(cause.rectTransform, new Vector2(0.5f, 0.675f), new Vector2(960f, 110f));

            Text scoreCaption = CreateText("ScoreCaption", gameOver, "SCORE", fonts.BodyBold, 30, TextAnchor.MiddleCenter, Dim);
            PlaceCentered(scoreCaption.rectTransform, new Vector2(0.5f, 0.612f), new Vector2(600f, 50f));

            Text finalScore = CreateText("FinalScoreText", gameOver, "0", fonts.DisplayBlack, 140, TextAnchor.MiddleCenter, Color.white);
            PlaceCentered(finalScore.rectTransform, new Vector2(0.5f, 0.55f), new Vector2(960f, 170f));
            AddTextGlow(finalScore, cyan);

            Text best = CreateText("BestText", gameOver, "BEST  0", fonts.Display, 40, TextAnchor.MiddleCenter, SoftWhite);
            PlaceCentered(best.rectTransform, new Vector2(0.5f, 0.484f), new Vector2(800f, 60f));

            RectTransform newBest = CreateRect("NewBestBadge", gameOver);
            PlaceCentered(newBest, new Vector2(0.5f, 0.433f), new Vector2(330f, 72f));
            Image newBestGlow = CreateImage("Glow", newBest, sprites.RoundGlow, WithAlpha(NewBestColor, 0.7f));
            newBestGlow.type = Image.Type.Sliced;
            Place(newBestGlow.rectTransform, Vector2.zero, Vector2.one, new Vector2(-32f, -32f), new Vector2(32f, 32f));
            Image newBestFill = CreateImage("Fill", newBest, sprites.RoundRect, NewBestColor);
            newBestFill.type = Image.Type.Sliced;
            Stretch(newBestFill.rectTransform);
            Text newBestText = CreateText("Label", newBest, "NEW BEST!", fonts.DisplayBlack, 34, TextAnchor.MiddleCenter, config.backgroundColor);
            Stretch(newBestText.rectTransform);
            newBest.gameObject.SetActive(false);

            Text unlock = CreateText("UnlockText", gameOver, "", fonts.BodyBold, 34, TextAnchor.MiddleCenter, Color.white);
            PlaceCentered(unlock.rectTransform, new Vector2(0.5f, 0.355f), new Vector2(980f, 130f));
            AddTextShadow(unlock);
            unlock.gameObject.SetActive(false);

            Button restart = CreateNeonButton("RestartButton", gameOver, "RESTART", cyan, config.backgroundColor, fonts, 64, sprites, true);
            PlaceCentered((RectTransform)restart.transform, new Vector2(0.5f, 0.248f), new Vector2(540f, 145f));

            Button toMenu = CreateNeonButton("MenuButton", gameOver, "MENU", SoftWhite, config.backgroundColor, fonts, 40, sprites, false);
            PlaceCentered((RectTransform)toMenu.transform, new Vector2(0.5f, 0.15f), new Vector2(380f, 100f));
            gameOver.gameObject.SetActive(false);

            // ------------------------------------------------ Pause menu (its dim background blocks steering presses).
            RectTransform pause = CreatePanel("PausePanel", safeArea, 0.8f);
            CreateTitle("Title", pause, "PAUSED", fonts.DisplayBlack, 116, cyan, sprites, new Vector2(0.5f, 0.68f));

            Text pauseHint = CreateText("Hint", pause, "Your echo waits too.\nAfter RESUME you get " + config.resumeCountdownSeconds.ToString("0.#")
                + " s to put your finger back.", fonts.Body, 38, TextAnchor.MiddleCenter, SoftWhite);
            PlaceCentered(pauseHint.rectTransform, new Vector2(0.5f, 0.595f), new Vector2(960f, 120f));

            Button resume = CreateNeonButton("ResumeButton", pause, "RESUME", cyan, config.backgroundColor, fonts, 64, sprites, true);
            PlaceCentered((RectTransform)resume.transform, new Vector2(0.5f, 0.47f), new Vector2(540f, 145f));

            Button pauseRestart = CreateNeonButton("RestartButton", pause, "RESTART", SoftWhite, config.backgroundColor, fonts, 44, sprites, false);
            PlaceCentered((RectTransform)pauseRestart.transform, new Vector2(0.5f, 0.365f), new Vector2(420f, 110f));

            Button pauseMenu = CreateNeonButton("MenuButton", pause, "MENU", SoftWhite, config.backgroundColor, fonts, 44, sprites, false);
            PlaceCentered((RectTransform)pauseMenu.transform, new Vector2(0.5f, 0.285f), new Vector2(420f, 110f));
            pause.gameObject.SetActive(false);

            // 3-2-1 after Resume, over the frozen arena. Not a raycast target, so a finger can rest on the arena.
            Text resumeCount = CreateText("ResumeCountdown", safeArea, "3", fonts.DisplayBlack, 260, TextAnchor.MiddleCenter, cyan);
            PlaceCentered(resumeCount.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(600f, 400f));
            AddTextGlow(resumeCount, cyan);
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
                ("howToPlayButton", howToPlay),
                ("howToPlayPanel", howTo.gameObject),
                ("howToPlayCloseButton", howToClose),
                ("gameOverPanel", gameOver.gameObject),
                ("finalScoreText", finalScore),
                ("restartButton", restart),
                ("menuButton", toMenu),
                ("unlockText", unlock),
                ("bestText", best),
                ("newBestBadge", newBest.gameObject),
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

        // ---------------------------------------------------------------- UI building blocks

        /// <summary>Full-screen overlay with a dim background (a raycast target) that fades in when shown.</summary>
        private static RectTransform CreatePanel(string name, RectTransform parent, float dim)
        {
            RectTransform panel = CreateRect(name, parent);
            Stretch(panel);
            var background = panel.gameObject.AddComponent<Image>();
            background.color = new Color(0.005f, 0.01f, 0.03f, dim);
            panel.gameObject.AddComponent<CanvasGroup>();
            panel.gameObject.AddComponent<PanelIntro>();
            return panel;
        }

        /// <summary>A large glowing title: soft glow sprite behind glowing text.</summary>
        private static void CreateTitle(string name, RectTransform parent, string content, Font font, int size, Color color,
            SpriteSet sprites, Vector2 anchor)
        {
            Image glow = CreateImage(name + "Glow", parent, sprites.Glow, WithAlpha(color, 0.16f));
            PlaceCentered(glow.rectTransform, anchor, new Vector2(1150f, size * 2.8f));
            Text title = CreateText(name, parent, content, font, size, TextAnchor.MiddleCenter, color);
            PlaceCentered(title.rectTransform, anchor, new Vector2(1060f, size * 1.5f));
            AddTextGlow(title, color);
        }

        /// <summary>
        /// Neon outline button: dark tinted rounded fill (the raycast target), outer glow, bright outline and label.
        /// NeonButtonFx animates press, selection and breathing.
        /// </summary>
        private static Button CreateNeonButton(string name, Transform parent, string label, Color accent, Color darkLabel, UiFonts fonts,
            int fontSize, SpriteSet sprites, bool breathe)
        {
            RectTransform rect = CreateRect(name, parent);
            Image fill = rect.gameObject.AddComponent<Image>();
            fill.sprite = sprites.RoundRect;
            fill.type = Image.Type.Sliced;
            fill.color = WithAlpha(accent, 0.1f);
            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = fill;
            button.transition = Selectable.Transition.None;
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;

            Image glow = CreateImage("Glow", rect, sprites.RoundGlow, WithAlpha(accent, 0.5f));
            glow.type = Image.Type.Sliced;
            Place(glow.rectTransform, Vector2.zero, Vector2.one, new Vector2(-32f, -32f), new Vector2(32f, 32f));

            Image outline = CreateImage("Outline", rect, sprites.RoundLine, accent);
            outline.type = Image.Type.Sliced;
            Stretch(outline.rectTransform);

            Text text = CreateText("Label", rect, label, fontSize >= 50 ? fonts.DisplayBlack : fonts.Display, fontSize,
                TextAnchor.MiddleCenter, accent);
            Stretch(text.rectTransform);

            var fx = rect.gameObject.AddComponent<NeonButtonFx>();
            var serialized = new SerializedObject(fx);
            serialized.FindProperty("fill").objectReferenceValue = fill;
            serialized.FindProperty("glow").objectReferenceValue = glow;
            serialized.FindProperty("outline").objectReferenceValue = outline;
            serialized.FindProperty("label").objectReferenceValue = text;
            serialized.FindProperty("accent").colorValue = accent;
            serialized.FindProperty("selectedLabelColor").colorValue = darkLabel;
            serialized.FindProperty("breathe").boolValue = breathe;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return button;
        }

        /// <summary>Dark frosted-glass panel with a thin light edge.</summary>
        private static RectTransform CreateGlass(string name, Transform parent, SpriteSet sprites)
        {
            Image fill = CreateImage(name, parent, sprites.RoundRect, GlassFill);
            fill.type = Image.Type.Sliced;
            Image edge = CreateImage("Edge", fill.transform, sprites.RoundLine, GlassEdge);
            edge.type = Image.Type.Sliced;
            Stretch(edge.rectTransform);
            return fill.rectTransform;
        }

        /// <summary>A rounded progress bar in the lower part of its parent; returns the fill (grown by width).</summary>
        private static Image CreateBar(string name, RectTransform parent, SpriteSet sprites, Color fillColor, float leftInset)
        {
            Image track = CreateImage(name, parent, sprites.RoundRect, new Color(1f, 1f, 1f, 0.1f));
            track.type = Image.Type.Sliced;
            track.pixelsPerUnitMultiplier = 3f;
            Place(track.rectTransform, new Vector2(0f, 0.1f), new Vector2(1f, 0.38f), new Vector2(leftInset, 0f), Vector2.zero);

            Image fill = CreateImage("Fill", track.transform, sprites.RoundRect, fillColor);
            fill.type = Image.Type.Sliced;
            fill.pixelsPerUnitMultiplier = 3f;
            Place(fill.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);
            fill.enabled = false;

            Image glow = CreateImage("Glow", fill.transform, sprites.RoundGlow, WithAlpha(fillColor, 0.45f));
            glow.type = Image.Type.Sliced;
            glow.pixelsPerUnitMultiplier = 2f;
            Place(glow.rectTransform, Vector2.zero, Vector2.one, new Vector2(-16f, -16f), new Vector2(16f, 16f));
            return fill;
        }

        /// <summary>How-to-play row: glass card, glowing icon, coloured heading and a description.</summary>
        private static void CreateInfoCard(RectTransform parent, float y, Sprite icon, Color color, string heading, string body,
            UiFonts fonts, SpriteSet sprites)
        {
            RectTransform card = CreateGlass("Card " + heading, parent, sprites);
            PlaceCentered(card, new Vector2(0.5f, y), new Vector2(960f, 160f));

            Image glow = CreateImage("IconGlow", card, sprites.Glow, WithAlpha(color, 0.35f));
            PlaceCentered(glow.rectTransform, new Vector2(0f, 0.5f), new Vector2(170f, 170f));
            glow.rectTransform.anchoredPosition = new Vector2(90f, 0f);
            Image image = CreateImage("Icon", card, icon, color);
            PlaceCentered(image.rectTransform, new Vector2(0f, 0.5f), new Vector2(76f, 76f));
            image.rectTransform.anchoredPosition = new Vector2(90f, 0f);

            Text title = CreateText("Heading", card, heading, fonts.Display, 34, TextAnchor.LowerLeft, color);
            Place(title.rectTransform, new Vector2(0f, 0.52f), new Vector2(1f, 0.92f), new Vector2(170f, 0f), new Vector2(-30f, 0f));
            Text text = CreateText("Text", card, body, fonts.Body, 30, TextAnchor.UpperLeft, SoftWhite);
            Place(text.rectTransform, new Vector2(0f, 0.06f), new Vector2(1f, 0.5f), new Vector2(170f, 0f), new Vector2(-30f, 0f));
        }

        /// <summary>The menu's animated example: orb, its trail, the route it leaves and its echo following it.</summary>
        private static MenuDemo CreateMenuDemo(RectTransform parent, GameConfig config, UiFonts fonts, SpriteSet sprites)
        {
            RectTransform area = CreateRect("MenuDemo", parent);
            Color echo = config.echoColor;
            echo.a = 1f;

            var route = new Object[22];
            for (int i = 0; i < route.Length; i++)
            {
                Image dot = CreateImage("Route " + i, area, sprites.Orb, WithAlpha(echo, 0.15f + 0.4f * i / route.Length));
                PlaceCentered(dot.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(15f, 15f));
                route[i] = dot.rectTransform;
            }

            RectTransform echoRoot = CreateRect("Echo", area);
            PlaceCentered(echoRoot, new Vector2(0.5f, 0.5f), new Vector2(80f, 80f));
            Image echoGlow = CreateImage("Glow", echoRoot, sprites.Glow, WithAlpha(echo, 0.45f));
            PlaceCentered(echoGlow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(180f, 180f));
            Image echoCore = CreateImage("Core", echoRoot, sprites.Orb, WithAlpha(echo, 0.75f));
            PlaceCentered(echoCore.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(34f, 34f));
            Image echoRing = CreateImage("Ring", echoRoot, sprites.Ring, echo);
            PlaceCentered(echoRing.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(74f, 74f));

            var trail = new Object[8];
            for (int i = 0; i < trail.Length; i++)
            {
                float k = 1f - (float)i / trail.Length;
                Image dot = CreateImage("Trail " + i, area, sprites.Orb, WithAlpha(config.playerColor, 0.45f * k));
                PlaceCentered(dot.rectTransform, new Vector2(0.5f, 0.5f), Vector2.one * Mathf.Lerp(14f, 46f, k));
                trail[i] = dot.rectTransform;
            }

            RectTransform orbRoot = CreateRect("Orb", area);
            PlaceCentered(orbRoot, new Vector2(0.5f, 0.5f), new Vector2(60f, 60f));
            Image orbGlow = CreateImage("Glow", orbRoot, sprites.Glow, WithAlpha(config.playerColor, 0.5f));
            PlaceCentered(orbGlow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(170f, 170f));
            Image orbBody = CreateImage("Body", orbRoot, sprites.Orb, config.playerColor);
            PlaceCentered(orbBody.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(54f, 54f));

            Text you = CreateText("YouLabel", area, "YOU", fonts.BodyBold, 26, TextAnchor.MiddleCenter, config.playerColor);
            PlaceCentered(you.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(240f, 44f));
            AddTextShadow(you);
            Text echoLabel = CreateText("EchoLabel", area, "YOUR ECHO", fonts.BodyBold, 26, TextAnchor.MiddleCenter, echo);
            PlaceCentered(echoLabel.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(240f, 44f));
            AddTextShadow(echoLabel);

            var demo = area.gameObject.AddComponent<MenuDemo>();
            SetReferences(demo,
                ("orb", orbRoot),
                ("echo", echoRoot),
                ("youLabel", you.rectTransform),
                ("echoLabel", echoLabel.rectTransform));
            SetArray(demo, "trail", trail);
            SetArray(demo, "route", route);
            return demo;
        }

        private static Image CreateImage(string name, Transform parent, Sprite sprite, Color color)
        {
            var image = CreateRect(name, parent).gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>A soft coloured halo around text (legacy UI has no blur, so a wide translucent outline).</summary>
        private static void AddTextGlow(Text text, Color color)
        {
            var glow = text.gameObject.AddComponent<Outline>();
            glow.effectColor = WithAlpha(color, 0.28f);
            glow.effectDistance = new Vector2(3f, -3f);
        }

        /// <summary>Dark drop shadow so small text stays readable over the busy arena.</summary>
        private static void AddTextShadow(Text text)
        {
            var shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.75f);
            shadow.effectDistance = new Vector2(2f, -3f);
        }

        private static Color WithAlpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }

        private static RectTransform CreateRect(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static Text CreateText(string name, Transform parent, string content, Font font, int fontSize, TextAnchor alignment,
            Color color)
        {
            var text = CreateRect(name, parent).gameObject.AddComponent<Text>();
            text.font = font;
            text.text = content;
            text.fontSize = fontSize;
            text.fontStyle = FontStyle.Normal;
            text.alignment = alignment;
            text.color = color;
            text.supportRichText = true;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            return text;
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
    }
}
