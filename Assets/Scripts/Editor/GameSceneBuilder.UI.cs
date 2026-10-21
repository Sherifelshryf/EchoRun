using System.Collections.Generic;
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

        private static UiRefs CreateUI(GameConfig config, SpriteSet sprites, Camera cam)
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
            AddSubCanvas(hud, true);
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
            PlaceCentered((RectTransform)pauseButton.transform, new Vector2(0.5f, 0.69f), new Vector2(120f, 100f));
            for (int i = 0; i < 2; i++)
            {
                Image pauseBar = CreateImage("Bar " + i, pauseButton.transform, sprites.RoundRect, cyan);
                pauseBar.pixelsPerUnitMultiplier = 6f;
                PlaceCentered(pauseBar.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(16f, 46f));
                pauseBar.rectTransform.anchoredPosition = new Vector2(i == 0 ? -14f : 14f, 0f);
            }

            // Invisible margin around the icon: a touch target of at least 48 dp in both orientations.
            AddTouchArea((RectTransform)pauseButton.transform, new Vector2(17f, 25f));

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

            Text echoCount = CreateText("EchoCount", bar, "ECHOES  0", fonts.Display, 30, TextAnchor.MiddleLeft, echoText);
            Place(echoCount.rectTransform, new Vector2(0f, 0.08f), new Vector2(0.47f, 0.47f), new Vector2(34f, 0f), Vector2.zero);
            echoCount.gameObject.SetActive(false);

            RectTransform active = CreateRect("ActivePowerUp", bar);
            Place(active, new Vector2(0.53f, 0.08f), new Vector2(1f, 0.47f), Vector2.zero, new Vector2(-34f, 0f));
            Text activeName = CreateText("Name", active, "", fonts.BodyBold, 26, TextAnchor.UpperRight, Color.white);
            Place(activeName.rectTransform, new Vector2(0f, 0.45f), Vector2.one, Vector2.zero, Vector2.zero);
            Image activeFill = CreateBar("Timer", active, sprites, Color.white, 0f);

            RectTransform combo = CreateRect("Combo", bar);
            Place(combo, new Vector2(0.53f, 0.08f), new Vector2(1f, 0.47f), Vector2.zero, new Vector2(-34f, 0f));
            Text comboText = CreateText("Label", combo, "COMBO x2", fonts.Display, 28, TextAnchor.UpperRight, config.energyCellColor);
            Place(comboText.rectTransform, new Vector2(0f, 0.45f), Vector2.one, Vector2.zero, Vector2.zero);
            Image comboFill = CreateBar("Timer", combo, sprites, config.energyCellColor, 0f);
            comboFill.enabled = true;
            combo.gameObject.SetActive(false);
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
            AddSubCanvas(popupLayer, false);
            Stretch(popupLayer);
            // Popups are placed from screen points, so in landscape the layer grows but still covers the screen.
            AddLandscapeScale(popupLayer, 1.4f, LandscapeFit.Both);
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
            PlaceCentered((RectTransform)demo.transform, new Vector2(0.5f, 0.615f), new Vector2(880f, 300f));

            Text demoHint = CreateText("DemoHint", menu, "Your echo replays your exact path " + delay + " s later. Don't touch it.",
                fonts.Body, 30, TextAnchor.MiddleCenter, Dim);
            AddTextShadow(demoHint);
            PlaceCentered(demoHint.rectTransform, new Vector2(0.5f, 0.522f), new Vector2(960f, 56f));

            // Mode selector: CLASSIC / SWARM (GameMode order).
            string[] modeNames = { "CLASSIC", "SWARM" };
            var modeButtons = new Object[modeNames.Length];
            for (int i = 0; i < modeNames.Length; i++)
            {
                Button b = CreateNeonButton("Mode " + modeNames[i], menu, modeNames[i], echoText, config.backgroundColor, fonts, 40, sprites, false);
                // Fixed offsets from the centre, so the pair stays together on wide screens.
                PlaceCentered((RectTransform)b.transform, new Vector2(0.5f, 0.458f), new Vector2(330f, 96f));
                ((RectTransform)b.transform).anchoredPosition = new Vector2(i == 0 ? -185f : 185f, 0f);
                modeButtons[i] = b;
            }

            RectTransform difficultyRow = CreateRect("DifficultyRow", menu);
            Stretch(difficultyRow);

            DifficultySetting[] difficulties = config.difficulties != null && config.difficulties.Length > 0
                ? config.difficulties
                : new[] { config.GetDifficulty(0) };
            var difficultyButtons = new Object[difficulties.Length];
            for (int i = 0; i < difficulties.Length; i++)
            {
                float x = difficulties.Length == 1 ? 0.5f : (float)i / (difficulties.Length - 1);
                Button b = CreateNeonButton("Difficulty " + difficulties[i].name, difficultyRow, difficulties[i].name, cyan,
                    config.backgroundColor, fonts, 38, sprites, false);
                PlaceCentered((RectTransform)b.transform, new Vector2(0.5f, 0.385f), new Vector2(286f, 96f));
                ((RectTransform)b.transform).anchoredPosition = new Vector2(Mathf.Lerp(-310f, 310f, x), 0f);
                difficultyButtons[i] = b;
            }

            Text hint = CreateText("DifficultyHint", menu, "", fonts.Body, 34, TextAnchor.MiddleCenter, SoftWhite);
            PlaceCentered(hint.rectTransform, new Vector2(0.5f, 0.33f), new Vector2(980f, 60f));

            Button play = CreateNeonButton("PlayButton", menu, "PLAY", cyan, config.backgroundColor, fonts, 70, sprites, true);
            PlaceCentered((RectTransform)play.transform, new Vector2(0.5f, 0.235f), new Vector2(540f, 150f));

            Button howToPlay = CreateNeonButton("HowToPlayButton", menu, "HOW TO PLAY", SoftWhite, config.backgroundColor, fonts, 32,
                sprites, false);
            PlaceCentered((RectTransform)howToPlay.transform, new Vector2(0.5f, 0.13f), new Vector2(420f, 90f));

            Button achievementsButton = CreateIconButton("AchievementsButton", menu, sprites.IconTrophy, config.energyCellColor, config, fonts,
                sprites, new Vector2(-158f, -34f));
            Button shopButton = CreateIconButton("ShopButton", menu, sprites.IconShop, cyan, config, fonts, sprites, new Vector2(-282f, -34f));

            RectTransform coins = CreateRect("Coins", menu);
            coins.anchorMin = new Vector2(0f, 1f);
            coins.anchorMax = new Vector2(0f, 1f);
            coins.pivot = new Vector2(0f, 1f);
            coins.sizeDelta = new Vector2(320f, 104f);
            coins.anchoredPosition = new Vector2(34f, -34f);
            Image coinIcon = CreateImage("Icon", coins, sprites.IconCoin, config.energyCellColor);
            PlaceCentered(coinIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(56f, 56f));
            coinIcon.rectTransform.anchoredPosition = new Vector2(34f, 0f);
            Text coinText = CreateText("Value", coins, "0", fonts.DisplayBlack, 44, TextAnchor.MiddleLeft, config.energyCellColor);
            Place(coinText.rectTransform, Vector2.zero, Vector2.one, new Vector2(76f, 0f), Vector2.zero);
            AddTextShadow(coinText);

            // Gear in the top-right corner (above the arena; the HUD bar is hidden on the menu).
            Button gear = CreateNeonButton("SettingsButton", menu, "", SoftWhite, config.backgroundColor, fonts, 30, sprites, false);
            gear.GetComponent<RectTransform>().anchorMin = Vector2.one;
            gear.GetComponent<RectTransform>().anchorMax = Vector2.one;
            gear.GetComponent<RectTransform>().pivot = Vector2.one;
            gear.GetComponent<RectTransform>().sizeDelta = new Vector2(104f, 104f);
            gear.GetComponent<RectTransform>().anchoredPosition = new Vector2(-34f, -34f);
            Image gearIcon = CreateImage("Icon", gear.transform, sprites.IconGear, SoftWhite);
            PlaceCentered(gearIcon.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(58f, 58f));

            // ------------------------------------------------ How to play: what everything on screen is.
            RectTransform howTo = CreatePanel("HowToPlayPanel", safeArea, 0.7f);
            Text howTitle = CreateText("Title", howTo, "HOW TO PLAY", fonts.DisplayBlack, 76, TextAnchor.MiddleCenter, cyan);
            PlaceCentered(howTitle.rectTransform, new Vector2(0.5f, 0.84f), new Vector2(1000f, 120f));
            AddTextGlow(howTitle, cyan);

            // One page per mode; HUDController shows the one for the selected mode.
            Color shield = config.GetPowerUp(PowerUpType.Shield).color;
            RectTransform classicCards = CreateRect("ClassicCards", howTo);
            Stretch(classicCards);
            CreateInfoCard(classicCards, 0.735f, sprites.Orb, cyan, "YOU", "Drag anywhere. The orb follows your finger.", fonts, sprites);
            CreateInfoCard(classicCards, 0.635f, sprites.Ring, echoText, "YOUR ECHO",
                "Replays your exact route " + delay + " s later. Touching it ends the run.", fonts, sprites);
            CreateInfoCard(classicCards, 0.535f, sprites.Hex, config.energyCellColor, "ENERGY  +" + config.energyCellScore,
                "Collect gold cells. They also charge your shield meter.", fonts, sprites);
            CreateInfoCard(classicCards, 0.435f, sprites.Star, config.resonanceSparkColor, "SPARK  +" + config.resonanceSparkScore,
                "Lands on your route. Only your echo can collect it.", fonts, sprites);
            CreateInfoCard(classicCards, 0.335f, sprites.Badge, shield, "POWER-UPS",
                "Diamond orbs with special powers. A new one unlocks after each run.", fonts, sprites);

            RectTransform swarmCards = CreateRect("SwarmCards", howTo);
            Stretch(swarmCards);
            CreateInfoCard(swarmCards, 0.735f, sprites.Orb, cyan, "YOU", "Put your thumb down anywhere and tilt the stick to steer.",
                fonts, sprites);
            CreateInfoCard(swarmCards, 0.635f, sprites.Ring, echoText, "YOUR ECHOES",
                "Every orb adds one. Each replays your whole run from the start.", fonts, sprites);
            CreateInfoCard(swarmCards, 0.535f, sprites.Hex, config.energyCellColor, "ORB  +" + config.swarmOrbScore,
                "Grab the next within " + config.swarmComboWindow.ToString("0.#") + " s for a combo, up to x" + config.swarmMaxCombo + ".",
                fonts, sprites);
            CreateInfoCard(swarmCards, 0.435f, sprites.Ring, Color.white, "CLOSE CALL  +" + config.swarmNearMissScore,
                "Brush past an echo without touching it.", fonts, sprites);
            CreateInfoCard(swarmCards, 0.335f, sprites.Badge, Color.white, "CLEAR ORB",
                "A rare white orb. It removes your oldest echo.", fonts, sprites);
            swarmCards.gameObject.SetActive(false);

            Button howToClose = CreateNeonButton("CloseButton", howTo, "GOT IT", cyan, config.backgroundColor, fonts, 54, sprites, true);
            PlaceCentered((RectTransform)howToClose.transform, new Vector2(0.5f, 0.2f), new Vector2(460f, 130f));
            howTo.gameObject.SetActive(false);

            // ------------------------------------------------ Game over: score, best, unlocks.
            RectTransform gameOver = CreatePanel("GameOverPanel", safeArea, 0.62f);
            Color magenta = config.resonanceSparkColor;
            Text gameOverTitle = CreateTitle("Title", gameOver, "RUN OVER", fonts.DisplayBlack, 116, magenta, sprites, new Vector2(0.5f, 0.75f));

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
            PlaceCentered(unlock.rectTransform, new Vector2(0.5f, 0.372f), new Vector2(980f, 110f));
            Text coinsEarned = CreateText("CoinsEarned", gameOver, "+0 COINS", fonts.Display, 34, TextAnchor.MiddleCenter, config.energyCellColor);
            PlaceCentered(coinsEarned.rectTransform, new Vector2(0.5f, 0.306f), new Vector2(800f, 50f));
            AddTextShadow(coinsEarned);
            AddTextShadow(unlock);
            unlock.gameObject.SetActive(false);

            Button restart = CreateNeonButton("RestartButton", gameOver, "RESTART", cyan, config.backgroundColor, fonts, 64, sprites, true);
            PlaceCentered((RectTransform)restart.transform, new Vector2(0.5f, 0.248f), new Vector2(540f, 145f));

            Button toMenu = CreateNeonButton("MenuButton", gameOver, "MENU", SoftWhite, config.backgroundColor, fonts, 40, sprites, false);
            PlaceCentered((RectTransform)toMenu.transform, new Vector2(0.5f, 0.15f), new Vector2(380f, 100f));
            AddLandscapeScale(gameOver, 1.2f, LandscapeFit.None, new Vector2(0f, 20f));
            gameOver.gameObject.SetActive(false);

            // ------------------------------------------------ Pause menu (its dim background blocks steering presses).
            RectTransform pause = CreatePanel("PausePanel", safeArea, 0.8f);
            CreateTitle("Title", pause, "PAUSED", fonts.DisplayBlack, 116, cyan, sprites, new Vector2(0.5f, 0.68f));

            Text pauseHint = CreateText("Hint", pause, "Your echo waits too.\nAfter RESUME you get " + config.resumeCountdownSeconds.ToString("0.#")
                + " s to put your finger back.", fonts.Body, 38, TextAnchor.MiddleCenter, SoftWhite);
            PlaceCentered(pauseHint.rectTransform, new Vector2(0.5f, 0.595f), new Vector2(960f, 120f));

            Button resume = CreateNeonButton("ResumeButton", pause, "RESUME", cyan, config.backgroundColor, fonts, 64, sprites, true);
            PlaceCentered((RectTransform)resume.transform, new Vector2(0.5f, 0.49f), new Vector2(540f, 145f));

            Button pauseSettings = CreateNeonButton("SettingsButton", pause, "SETTINGS", SoftWhite, config.backgroundColor, fonts, 44, sprites, false);
            PlaceCentered((RectTransform)pauseSettings.transform, new Vector2(0.5f, 0.39f), new Vector2(420f, 106f));

            Button pauseRestart = CreateNeonButton("RestartButton", pause, "RESTART", SoftWhite, config.backgroundColor, fonts, 44, sprites, false);
            PlaceCentered((RectTransform)pauseRestart.transform, new Vector2(0.5f, 0.315f), new Vector2(420f, 106f));

            Button pauseMenu = CreateNeonButton("MenuButton", pause, "MENU", SoftWhite, config.backgroundColor, fonts, 44, sprites, false);
            PlaceCentered((RectTransform)pauseMenu.transform, new Vector2(0.5f, 0.24f), new Vector2(420f, 106f));
            AddLandscapeScale(pause, 1.45f, LandscapeFit.None);
            pause.gameObject.SetActive(false);

            // ------------------------------------------------ Settings: GENERAL and CONTROLS tabs.
            RectTransform settingsPanel = CreatePanel("SettingsPanel", safeArea, 0.86f);
            Text settingsTitle = CreateText("Title", settingsPanel, "SETTINGS", fonts.DisplayBlack, 80, TextAnchor.MiddleCenter, cyan);
            PlaceCentered(settingsTitle.rectTransform, new Vector2(0.5f, 0.855f), new Vector2(1000f, 120f));
            AddTextGlow(settingsTitle, cyan);

            Button generalTabButton = CreateNeonButton("Tab GENERAL", settingsPanel, "GENERAL", cyan, config.backgroundColor, fonts, 36, sprites, false);
            PlaceCentered((RectTransform)generalTabButton.transform, new Vector2(0.5f, 0.78f), new Vector2(330f, 88f));
            ((RectTransform)generalTabButton.transform).anchoredPosition = new Vector2(-180f, 0f);
            Button controlsTabButton = CreateNeonButton("Tab CONTROLS", settingsPanel, "CONTROLS", cyan, config.backgroundColor, fonts, 36, sprites, false);
            PlaceCentered((RectTransform)controlsTabButton.transform, new Vector2(0.5f, 0.78f), new Vector2(330f, 88f));
            ((RectTransform)controlsTabButton.transform).anchoredPosition = new Vector2(180f, 0f);

            RectTransform generalTab = CreateRect("GeneralTab", settingsPanel);
            Stretch(generalTab);
            Slider sfxSlider = CreateSettingSlider(generalTab, 0.685f, "SOUND", "Effects volume", cyan, fonts, sprites, 0f, 1f,
                SettingsStore.DefaultSfxVolume);
            Slider musicSlider = CreateSettingSlider(generalTab, 0.595f, "MUSIC", "Music volume", cyan, fonts, sprites, 0f, 1f,
                SettingsStore.DefaultMusicVolume);
            NeonToggle vibration = CreateSettingToggle(generalTab, 0.505f, "VIBRATION", "Buzz on pickups, hits and power-ups", cyan, fonts, sprites);
            NeonToggle glow = CreateSettingToggle(generalTab, 0.415f, "GLOW", "Neon bloom. Turn off to save battery", cyan, fonts, sprites);
            NeonToggle fps = CreateSettingToggle(generalTab, 0.325f, "SHOW FPS", "Frame rate in the corner", cyan, fonts, sprites);

            RectTransform controlsTab = CreateRect("ControlsTab", settingsPanel);
            Stretch(controlsTab);
            NeonToggle fixedStick = CreateSettingToggle(controlsTab, 0.685f, "FIXED STICK", "Always in one place", cyan, fonts, sprites);
            Button moveStick = CreateNeonButton("MoveButton", fixedStick.transform.parent, "MOVE", SoftWhite, config.backgroundColor, fonts, 28,
                sprites, false);
            var moveRect = (RectTransform)moveStick.transform;
            moveRect.anchorMin = new Vector2(1f, 0.5f);
            moveRect.anchorMax = new Vector2(1f, 0.5f);
            moveRect.pivot = new Vector2(1f, 0.5f);
            moveRect.sizeDelta = new Vector2(130f, 64f);
            moveRect.anchoredPosition = new Vector2(-330f, 0f);
            Slider stickSize = CreateSettingSlider(controlsTab, 0.595f, "STICK SIZE", "Joystick size", cyan, fonts, sprites,
                SettingsStore.MinJoystickSize, SettingsStore.MaxJoystickSize, 1f);
            Text stickSizeValue = CreateSettingValue(stickSize, fonts, cyan);
            Slider stickSpeed = CreateSettingSlider(controlsTab, 0.505f, "SPEED", "Top speed", cyan, fonts, sprites,
                SettingsStore.MinJoystickSpeed, SettingsStore.MaxJoystickSpeed, 1f);
            Text stickSpeedValue = CreateSettingValue(stickSpeed, fonts, cyan);
            Slider stickResponse = CreateSettingSlider(controlsTab, 0.415f, "RESPONSE", "Small tilts", cyan, fonts, sprites, 0f, 1f, 0.5f);
            Text stickResponseValue = CreateSettingValue(stickResponse, fonts, cyan);
            // Last row: SettingsController hides it in Swarm (always joystick), so no gap is left.
            NeonToggle joystick = CreateSettingToggle(controlsTab, 0.325f, "JOYSTICK", "Steer Classic with a thumb stick", cyan, fonts, sprites);

            Button settingsDone = CreateNeonButton("DoneButton", settingsPanel, "DONE", cyan, config.backgroundColor, fonts, 56, sprites, true);
            PlaceCentered((RectTransform)settingsDone.transform, new Vector2(0.5f, 0.2f), new Vector2(460f, 120f));
            // Opened from the pause menu, Settings can appear in landscape; its content fills most of the height, so it
            // moves down to clear the HUD bar.
            AddLandscapeScale(settingsPanel, 1.2f, LandscapeFit.None, new Vector2(0f, -130f));
            settingsPanel.gameObject.SetActive(false);

            StickEditor stickEditor = CreateStickEditor(canvasGo.transform, config, fonts, sprites);

            var settings = canvasGo.AddComponent<SettingsController>();
            SetReferences(settings,
                ("settingsPanel", settingsPanel.gameObject),
                ("generalTabButton", generalTabButton),
                ("controlsTabButton", controlsTabButton),
                ("generalTab", generalTab.gameObject),
                ("controlsTab", controlsTab.gameObject),
                ("sfxSlider", sfxSlider),
                ("musicSlider", musicSlider),
                ("vibrationToggle", vibration),
                ("glowToggle", glow),
                ("fpsToggle", fps),
                ("joystickToggle", joystick),
                ("fixedStickToggle", fixedStick),
                ("moveStickButton", moveStick),
                ("stickEditor", stickEditor),
                ("joystickSizeSlider", stickSize),
                ("joystickSizeText", stickSizeValue),
                ("joystickSpeedSlider", stickSpeed),
                ("joystickSpeedText", stickSpeedValue),
                ("joystickResponseSlider", stickResponse),
                ("joystickResponseText", stickResponseValue),
                ("doneButton", settingsDone),
                ("menuGearButton", gear),
                ("pauseSettingsButton", pauseSettings),
                ("menuPanel", menu.gameObject),
                ("pausePanel", pause.gameObject));

            // Frame-rate readout (Settings ▸ SHOW FPS), just under the HUD bar on the left.
            Text fpsText = CreateText("FpsText", safeArea, "60", fonts.Display, 28, TextAnchor.UpperLeft, new Color(0.6f, 1f, 0.6f, 1f));
            fpsText.rectTransform.anchorMin = new Vector2(0f, 1f);
            fpsText.rectTransform.anchorMax = new Vector2(0f, 1f);
            fpsText.rectTransform.pivot = new Vector2(0f, 1f);
            fpsText.rectTransform.sizeDelta = new Vector2(220f, 40f);
            fpsText.rectTransform.anchoredPosition = new Vector2(40f, -205f);
            AddTextShadow(fpsText);
            fpsText.gameObject.SetActive(false);

            // 3-2-1 after Resume, over the frozen arena. Not a raycast target, so a finger can rest on the arena.
            Text resumeCount = CreateText("ResumeCountdown", safeArea, "3", fonts.DisplayBlack, 260, TextAnchor.MiddleCenter, cyan);
            PlaceCentered(resumeCount.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(600f, 400f));
            AddTextGlow(resumeCount, cyan);
            AddLandscapeScale(resumeCount.rectTransform, 1.45f, LandscapeFit.None);
            resumeCount.gameObject.SetActive(false);

            // Swarm (landscape): the bar grows 1.5x as one row; the FPS readout follows its bottom edge.
            var hudLayout = hud.gameObject.AddComponent<HudLayout>();
            SetReferences(hudLayout,
                ("score", score.rectTransform),
                ("time", time.rectTransform),
                ("pauseButton", (RectTransform)pauseButton.transform),
                ("belowBar", fpsText.rectTransform));
            SetArray(hudLayout, "leftItems", new Object[] { meter, echoCount.rectTransform });
            SetArray(hudLayout, "rightItems", new Object[] { active, combo });

            // Full-screen impact flash, on top of everything, never blocks input.
            ShopController shop = CreateShop(safeArea, menu, shopButton, config, fonts, sprites);
            AchievementsController achievementsScreen = CreateAchievements(safeArea, menu, achievementsButton, config, fonts, sprites);
            ToastView toast = CreateToast(safeArea, config, fonts, sprites);
            AddLandscapeScale((RectTransform)toast.transform, 1.3f, LandscapeFit.None);

            RectTransform joystickRoot = CreateRect("Joystick", canvasGo.transform);
            AddSubCanvas(joystickRoot, false);
            var joystickGroup = joystickRoot.gameObject.AddComponent<CanvasGroup>();
            joystickGroup.blocksRaycasts = false;
            joystickGroup.interactable = false;
            PlaceCentered(joystickRoot, new Vector2(0.5f, 0.5f), new Vector2(200f, 200f));
            Image stickRing = CreateImage("Ring", joystickRoot, sprites.Ring, new Color(1f, 1f, 1f, 0.35f));
            Place(stickRing.rectTransform, Vector2.zero, Vector2.one, new Vector2(-6f, -6f), new Vector2(6f, 6f));
            Image stickBase = CreateImage("Base", joystickRoot, sprites.Glow, new Color(1f, 1f, 1f, 0.07f));
            Stretch(stickBase.rectTransform);
            RectTransform stickKnob = CreateRect("Knob", joystickRoot);
            Place(stickKnob, new Vector2(0.29f, 0.29f), new Vector2(0.71f, 0.71f), Vector2.zero, Vector2.zero);
            Image knobGlow = CreateImage("Glow", stickKnob, sprites.Glow, WithAlpha(cyan, 0.35f));
            Place(knobGlow.rectTransform, Vector2.zero, Vector2.one, new Vector2(-30f, -30f), new Vector2(30f, 30f));
            Image knobBody = CreateImage("Body", stickKnob, sprites.Orb, new Color(1f, 1f, 1f, 0.6f));
            Stretch(knobBody.rectTransform);
            joystickRoot.gameObject.SetActive(false);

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
                ("howToPlayTitle", howTitle),
                ("howToClassic", classicCards.gameObject),
                ("howToSwarm", swarmCards.gameObject),
                ("demoHint", demoHint),
                ("gameOverPanel", gameOver.gameObject),
                ("finalScoreText", finalScore),
                ("restartButton", restart),
                ("menuButton", toMenu),
                ("unlockText", unlock),
                ("gameOverTitle", gameOverTitle),
                ("gameOverCause", cause),
                ("difficultyRow", difficultyRow.gameObject),
                ("echoCountText", echoCount),
                ("joystickRoot", joystickRoot),
                ("joystickKnob", stickKnob),
                ("joystickRing", stickRing),
                ("joystickGroup", joystickGroup),
                ("settings", settings),
                ("fpsText", fpsText),
                ("shop", shop),
                ("achievements", achievementsScreen),
                ("toast", toast),
                ("coinText", coinText),
                ("coinsEarnedText", coinsEarned),
                ("comboRoot", combo.gameObject),
                ("comboText", comboText),
                ("comboFill", comboFill),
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
            SetArray(controller, "modeButtons", modeButtons);

            return new UiRefs
            {
                Hud = controller, Settings = settings, PopupLayer = popupLayer, Popups = popups, OrbLabels = orbLabels, Flash = flash,
            };
        }

        /// <summary>Settings row: glass card with a heading, a hint and a neon slider (0..1).</summary>
        private static Slider CreateSettingSlider(RectTransform parent, float y, string heading, string hint, Color accent, UiFonts fonts,
            SpriteSet sprites, float min, float max, float initial)
        {
            RectTransform card = CreateSettingCard(parent, y, heading, hint, fonts, sprites);

            RectTransform root = CreateRect(heading + "Slider", card);
            Place(root, new Vector2(0.44f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -40f), new Vector2(-50f, 40f));
            var slider = root.gameObject.AddComponent<Slider>();

            Image track = CreateImage("Track", root, sprites.RoundRect, new Color(1f, 1f, 1f, 0.12f));
            track.type = Image.Type.Sliced;
            track.pixelsPerUnitMultiplier = 3f;
            Place(track.rectTransform, new Vector2(0f, 0.38f), new Vector2(1f, 0.62f), Vector2.zero, Vector2.zero);
            track.raycastTarget = true;

            RectTransform fillArea = CreateRect("Fill Area", root);
            Place(fillArea, new Vector2(0f, 0.38f), new Vector2(1f, 0.62f), Vector2.zero, Vector2.zero);
            Image fill = CreateImage("Fill", fillArea, sprites.RoundRect, accent);
            fill.type = Image.Type.Sliced;
            fill.pixelsPerUnitMultiplier = 3f;
            Stretch(fill.rectTransform);
            Image fillGlow = CreateImage("Glow", fill.transform, sprites.RoundGlow, WithAlpha(accent, 0.45f));
            fillGlow.type = Image.Type.Sliced;
            fillGlow.pixelsPerUnitMultiplier = 2f;
            Place(fillGlow.rectTransform, Vector2.zero, Vector2.one, new Vector2(-16f, -16f), new Vector2(16f, 16f));

            RectTransform handleArea = CreateRect("Handle Slide Area", root);
            Place(handleArea, Vector2.zero, Vector2.one, new Vector2(20f, 0f), new Vector2(-20f, 0f));
            RectTransform handle = CreateRect("Handle", handleArea);
            handle.sizeDelta = new Vector2(52f, 0f);
            Image handleGlow = CreateImage("Glow", handle, sprites.Glow, WithAlpha(accent, 0.55f));
            PlaceCentered(handleGlow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(120f, 120f));
            Image knob = CreateImage("Knob", handle, sprites.Orb, Color.white);
            PlaceCentered(knob.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(46f, 46f));
            knob.raycastTarget = true;

            slider.fillRect = fill.rectTransform;
            slider.handleRect = handle;
            slider.targetGraphic = knob;
            slider.transition = Selectable.Transition.None;
            var navigation = slider.navigation;
            navigation.mode = Navigation.Mode.None;
            slider.navigation = navigation;
            slider.minValue = min;
            slider.maxValue = max;
            slider.value = initial;
            return slider;
        }

        /// <summary>Square neon button with an icon, anchored to the top-right corner of its parent.</summary>
        private static Button CreateIconButton(string name, RectTransform parent, Sprite icon, Color color, GameConfig config, UiFonts fonts,
            SpriteSet sprites, Vector2 offsetFromTopRight)
        {
            Button button = CreateNeonButton(name, parent, "", color, config.backgroundColor, fonts, 30, sprites, false);
            var rect = (RectTransform)button.transform;
            rect.anchorMin = Vector2.one;
            rect.anchorMax = Vector2.one;
            rect.pivot = Vector2.one;
            rect.sizeDelta = new Vector2(104f, 104f);
            rect.anchoredPosition = offsetFromTopRight;
            Image image = CreateImage("Icon", button.transform, icon, color);
            PlaceCentered(image.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(58f, 58f));
            return button;
        }

        private static readonly string[] CategoryTabNames = { "COLOURS", "TRAILS", "SHAPES", "THEMES" };

        /// <summary>SHOP screen: coins, four category tabs and a 3x3 grid of item cards per category.</summary>
        private static ShopController CreateShop(RectTransform parent, RectTransform menu, Button openButton, GameConfig config, UiFonts fonts,
            SpriteSet sprites)
        {
            Color cyan = config.playerColor;
            Color gold = config.energyCellColor;
            RectTransform panel = CreatePanel("ShopPanel", parent, 0.9f);
            Text title = CreateText("Title", panel, "SHOP", fonts.DisplayBlack, 84, TextAnchor.MiddleCenter, cyan);
            PlaceCentered(title.rectTransform, new Vector2(0.5f, 0.858f), new Vector2(1000f, 120f));
            AddTextGlow(title, cyan);

            RectTransform coins = CreateRect("Coins", panel);
            PlaceCentered(coins, new Vector2(0.5f, 0.808f), new Vector2(300f, 64f));
            Image coinIcon = CreateImage("Icon", coins, sprites.IconCoin, gold);
            PlaceCentered(coinIcon.rectTransform, new Vector2(0f, 0.5f), new Vector2(50f, 50f));
            coinIcon.rectTransform.anchoredPosition = new Vector2(60f, 0f);
            Text coinsText = CreateText("Value", coins, "0", fonts.DisplayBlack, 42, TextAnchor.MiddleLeft, gold);
            Place(coinsText.rectTransform, Vector2.zero, Vector2.one, new Vector2(100f, 0f), Vector2.zero);

            var tabs = new Object[CategoryTabNames.Length];
            var pages = new Object[CategoryTabNames.Length];
            var cards = new List<Object>();
            for (int c = 0; c < CategoryTabNames.Length; c++)
            {
                Button tab = CreateNeonButton("Tab " + CategoryTabNames[c], panel, CategoryTabNames[c], cyan, config.backgroundColor, fonts, 28, sprites, false);
                PlaceCentered((RectTransform)tab.transform, new Vector2(0.5f, 0.76f), new Vector2(236f, 76f));
                ((RectTransform)tab.transform).anchoredPosition = new Vector2(-375f + 250f * c, 0f);
                tabs[c] = tab;

                RectTransform page = CreateRect("Page " + CategoryTabNames[c], panel);
                Stretch(page);
                pages[c] = page.gameObject;
                List<CosmeticItem> items = CosmeticCatalog.InCategory((CosmeticCategory)c);
                for (int i = 0; i < items.Count && i < 9; i++)
                {
                    float x = -320f + 320f * (i % 3);
                    float y = 0.63f - 0.155f * (i / 3);
                    cards.Add(CreateShopCard(page, items[i], new Vector2(x, 0f), y, config, fonts, sprites));
                }

                page.gameObject.SetActive(c == 0);
            }

            Text message = CreateText("Message", panel, "", fonts.BodyBold, 32, TextAnchor.MiddleCenter, Color.white);
            PlaceCentered(message.rectTransform, new Vector2(0.5f, 0.2f), new Vector2(1000f, 60f));
            AddTextShadow(message);

            Button back = CreateNeonButton("BackButton", panel, "BACK", SoftWhite, config.backgroundColor, fonts, 40, sprites, false);
            PlaceCentered((RectTransform)back.transform, new Vector2(0.5f, 0.12f), new Vector2(380f, 100f));

            var shop = panel.gameObject.AddComponent<ShopController>();
            SetReferences(shop,
                ("shopPanel", panel.gameObject),
                ("openButton", openButton),
                ("closeButton", back),
                ("coinsText", coinsText),
                ("messageText", message),
                ("menuPanel", menu.gameObject));
            SetArray(shop, "tabs", tabs);
            SetArray(shop, "pages", pages);
            SetArray(shop, "cards", cards);
            panel.gameObject.SetActive(false);
            return shop;
        }

        /// <summary>A shop item: glass card with a preview, its name and a status line; tap to buy or equip.</summary>
        private static ShopCard CreateShopCard(RectTransform page, CosmeticItem item, Vector2 offset, float y, GameConfig config, UiFonts fonts,
            SpriteSet sprites)
        {
            Color cyan = config.playerColor;
            RectTransform card = CreateGlass("Card " + item.Id, page, sprites);
            PlaceCentered(card, new Vector2(0.5f, y), new Vector2(300f, 280f));
            card.anchoredPosition = offset;
            Image cardImage = card.GetComponent<Image>();
            cardImage.raycastTarget = true;
            var button = card.gameObject.AddComponent<Button>();
            button.targetGraphic = cardImage;
            button.transition = Selectable.Transition.None;
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;
            Image frame = card.Find("Edge").GetComponent<Image>();

            RectTransform preview = CreateRect("Preview", card);
            PlaceCentered(preview, new Vector2(0.5f, 0.62f), new Vector2(150f, 130f));
            CreateCosmeticPreview(preview, item, config, sprites);

            Text name = CreateText("Name", card, item.Name, fonts.Display, 28, TextAnchor.MiddleCenter, Color.white);
            PlaceCentered(name.rectTransform, new Vector2(0.5f, 0.29f), new Vector2(290f, 44f));
            Text status = CreateText("Status", card, "", fonts.BodyBold, 21, TextAnchor.MiddleCenter, SoftWhite);
            PlaceCentered(status.rectTransform, new Vector2(0.5f, 0.12f), new Vector2(290f, 40f));

            var shopCard = card.gameObject.AddComponent<ShopCard>();
            var serialized = new SerializedObject(shopCard);
            serialized.FindProperty("itemId").stringValue = item.Id;
            serialized.FindProperty("button").objectReferenceValue = button;
            serialized.FindProperty("statusText").objectReferenceValue = status;
            serialized.FindProperty("frame").objectReferenceValue = frame;
            serialized.FindProperty("accent").colorValue = cyan;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return shopCard;
        }

        /// <summary>Small picture of a cosmetic: a tinted orb, a shape, a streak with an orb, or an arena swatch.</summary>
        private static void CreateCosmeticPreview(RectTransform preview, CosmeticItem item, GameConfig config, SpriteSet sprites)
        {
            Color cyan = config.playerColor;
            switch (item.Category)
            {
                case CosmeticCategory.OrbColor:
                {
                    Color c = item.Id == "color.prism" ? new Color(1f, 0.6f, 0.9f) : item.Color;
                    Image glow = CreateImage("Glow", preview, sprites.Glow, WithAlpha(c, 0.45f));
                    PlaceCentered(glow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(150f, 150f));
                    Image orb = CreateImage("Orb", preview, sprites.Orb, c);
                    PlaceCentered(orb.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(72f, 72f));
                    if (item.Id == "color.prism")
                    {
                        Image ring = CreateImage("Ring", preview, sprites.Ring, new Color(0.5f, 1f, 0.9f));
                        PlaceCentered(ring.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(96f, 96f));
                    }

                    break;
                }

                case CosmeticCategory.Shape:
                {
                    Image glow = CreateImage("Glow", preview, sprites.Glow, WithAlpha(cyan, 0.35f));
                    PlaceCentered(glow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(150f, 150f));
                    Sprite shape = item.Shape == OrbShape.Classic ? sprites.Orb : sprites.Shapes[(int)item.Shape];
                    Image body = CreateImage("Shape", preview, shape, cyan);
                    PlaceCentered(body.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(84f, 84f));
                    break;
                }

                case CosmeticCategory.Trail:
                {
                    Color[] colors = item.Trail == TrailStyle.Rainbow
                        ? new[] { new Color(0.3f, 0.6f, 1f), new Color(0.4f, 1f, 0.5f), new Color(1f, 0.85f, 0.3f), new Color(1f, 0.35f, 0.5f) }
                        : new[] { cyan, cyan, cyan, cyan };
                    float length = item.Trail == TrailStyle.Comet ? 1f : 0.8f;
                    for (int i = 0; i < 4; i++)
                    {
                        float alpha = 0.2f + 0.2f * i;
                        Sprite sprite = item.Trail == TrailStyle.Dotted ? sprites.Orb : item.Trail == TrailStyle.Sparkle ? sprites.Star : sprites.LineSoft;
                        Image segment = CreateImage("Segment " + i, preview, sprite, WithAlpha(colors[i], alpha));
                        bool line = sprite == sprites.LineSoft;
                        float size = line ? 40f * length : 18f + 4f * i;
                        PlaceCentered(segment.rectTransform, new Vector2(0.5f, 0.5f), line ? new Vector2(size, item.Trail == TrailStyle.Comet ? 40f : 26f) : new Vector2(size, size));
                        segment.rectTransform.anchoredPosition = new Vector2(-70f + (line ? 38f * length : 30f) * i, 0f);
                    }

                    Image head = CreateImage("Orb", preview, sprites.Orb, cyan);
                    PlaceCentered(head.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(46f, 46f));
                    head.rectTransform.anchoredPosition = new Vector2(62f, 0f);
                    break;
                }

                default:
                {
                    Image floor = CreateImage("Floor", preview, sprites.RoundRect, WithAlpha(item.Floor, 1f));
                    floor.type = Image.Type.Sliced;
                    floor.pixelsPerUnitMultiplier = 2f;
                    Stretch(floor.rectTransform);
                    Image glow = CreateImage("Glow", preview, sprites.RoundGlow, WithAlpha(item.Border, 0.6f));
                    glow.type = Image.Type.Sliced;
                    Place(glow.rectTransform, Vector2.zero, Vector2.one, new Vector2(-24f, -24f), new Vector2(24f, 24f));
                    Image edge = CreateImage("Edge", preview, sprites.RoundLine, WithAlpha(item.Border, 1f));
                    edge.type = Image.Type.Sliced;
                    Stretch(edge.rectTransform);
                    Image orb = CreateImage("Orb", preview, sprites.Orb, cyan);
                    PlaceCentered(orb.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(34f, 34f));
                    orb.rectTransform.anchoredPosition = new Vector2(-28f, -16f);
                    Image echoRing = CreateImage("Echo", preview, sprites.Ring, WithAlpha(config.echoColor, 1f));
                    PlaceCentered(echoRing.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(38f, 38f));
                    echoRing.rectTransform.anchoredPosition = new Vector2(30f, 18f);
                    break;
                }
            }
        }

        /// <summary>ACHIEVEMENTS screen: a scrolling list of every achievement with progress and rewards.</summary>
        private static AchievementsController CreateAchievements(RectTransform parent, RectTransform menu, Button openButton, GameConfig config,
            UiFonts fonts, SpriteSet sprites)
        {
            Color gold = config.energyCellColor;
            RectTransform panel = CreatePanel("AchievementsPanel", parent, 0.9f);
            Text title = CreateText("Title", panel, "ACHIEVEMENTS", fonts.DisplayBlack, 70, TextAnchor.MiddleCenter, gold);
            PlaceCentered(title.rectTransform, new Vector2(0.5f, 0.858f), new Vector2(1060f, 110f));
            AddTextGlow(title, gold);
            Text summary = CreateText("Summary", panel, "0 / 0", fonts.Display, 36, TextAnchor.MiddleCenter, SoftWhite);
            PlaceCentered(summary.rectTransform, new Vector2(0.5f, 0.81f), new Vector2(600f, 56f));

            RectTransform viewport = CreateRect("Viewport", panel);
            Place(viewport, new Vector2(0.5f, 0.18f), new Vector2(0.5f, 0.785f), new Vector2(-500f, 0f), new Vector2(500f, 0f));
            viewport.gameObject.AddComponent<RectMask2D>();
            var viewportImage = viewport.gameObject.AddComponent<Image>();
            viewportImage.color = new Color(0f, 0f, 0f, 0.001f);
            viewportImage.raycastTarget = true;

            IReadOnlyList<Achievement> all = AchievementCatalog.All;
            const float rowHeight = 150f;
            RectTransform content = CreateRect("Content", viewport);
            content.anchorMin = new Vector2(0f, 1f);
            content.anchorMax = new Vector2(1f, 1f);
            content.pivot = new Vector2(0.5f, 1f);
            content.sizeDelta = new Vector2(0f, rowHeight * all.Count + 10f);
            content.anchoredPosition = Vector2.zero;

            var rows = new Object[all.Count];
            for (int i = 0; i < all.Count; i++)
            {
                rows[i] = CreateAchievementRow(content, all[i], -(10f + rowHeight * i), config, fonts, sprites);
            }

            var scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.content = content;
            scroll.viewport = viewport;
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 30f;

            Button back = CreateNeonButton("BackButton", panel, "BACK", SoftWhite, config.backgroundColor, fonts, 40, sprites, false);
            PlaceCentered((RectTransform)back.transform, new Vector2(0.5f, 0.1f), new Vector2(380f, 100f));

            var controller = panel.gameObject.AddComponent<AchievementsController>();
            SetReferences(controller,
                ("panel", panel.gameObject),
                ("openButton", openButton),
                ("closeButton", back),
                ("summaryText", summary),
                ("menuPanel", menu.gameObject));
            SetArray(controller, "rows", rows);
            panel.gameObject.SetActive(false);
            return controller;
        }

        private static AchievementRow CreateAchievementRow(RectTransform content, Achievement achievement, float top, GameConfig config,
            UiFonts fonts, SpriteSet sprites)
        {
            Color gold = config.energyCellColor;
            RectTransform card = CreateGlass("Row " + achievement.Id, content, sprites);
            card.anchorMin = new Vector2(0f, 1f);
            card.anchorMax = new Vector2(1f, 1f);
            card.pivot = new Vector2(0.5f, 1f);
            card.sizeDelta = new Vector2(-20f, 136f);
            card.anchoredPosition = new Vector2(0f, top);

            Image trophy = CreateImage("Trophy", card, sprites.IconTrophy, gold);
            PlaceCentered(trophy.rectTransform, new Vector2(0f, 0.5f), new Vector2(70f, 70f));
            trophy.rectTransform.anchoredPosition = new Vector2(62f, 0f);

            Text name = CreateText("Name", card, achievement.Name, fonts.Display, 30, TextAnchor.UpperLeft, Color.white);
            Place(name.rectTransform, new Vector2(0f, 0.55f), new Vector2(0.7f, 0.92f), new Vector2(124f, 0f), Vector2.zero);
            CosmeticItem exclusive = achievement.Exclusive;
            string description = achievement.Description + (exclusive != null ? "  ·  " + exclusive.Name : "");
            Text text = CreateText("Description", card, description, fonts.Body, 23, TextAnchor.UpperLeft, SoftWhite);
            Place(text.rectTransform, new Vector2(0f, 0.3f), new Vector2(0.78f, 0.58f), new Vector2(124f, 0f), Vector2.zero);

            Text reward = CreateText("Reward", card, "+" + achievement.Coins, fonts.DisplayBlack, 30, TextAnchor.UpperRight, gold);
            Place(reward.rectTransform, new Vector2(0.7f, 0.55f), new Vector2(1f, 0.92f), Vector2.zero, new Vector2(-70f, 0f));
            Image rewardCoin = CreateImage("Coin", card, sprites.IconCoin, gold);
            rewardCoin.rectTransform.anchorMin = new Vector2(1f, 1f);
            rewardCoin.rectTransform.anchorMax = new Vector2(1f, 1f);
            rewardCoin.rectTransform.pivot = new Vector2(1f, 1f);
            rewardCoin.rectTransform.sizeDelta = new Vector2(34f, 34f);
            rewardCoin.rectTransform.anchoredPosition = new Vector2(-28f, -14f);

            Image track = CreateImage("Track", card, sprites.RoundRect, new Color(1f, 1f, 1f, 0.1f));
            track.type = Image.Type.Sliced;
            track.pixelsPerUnitMultiplier = 3f;
            Place(track.rectTransform, new Vector2(0f, 0.12f), new Vector2(1f, 0.26f), new Vector2(124f, 0f), new Vector2(-200f, 0f));
            Image fill = CreateImage("Fill", track.transform, sprites.RoundRect, gold);
            fill.type = Image.Type.Sliced;
            fill.pixelsPerUnitMultiplier = 3f;
            Place(fill.rectTransform, Vector2.zero, new Vector2(0f, 1f), Vector2.zero, Vector2.zero);

            Text progress = CreateText("Progress", card, "0 / 0", fonts.Display, 24, TextAnchor.MiddleRight, SoftWhite);
            Place(progress.rectTransform, new Vector2(1f, 0.04f), new Vector2(1f, 0.34f), new Vector2(-190f, 0f), new Vector2(-28f, 0f));

            var row = card.gameObject.AddComponent<AchievementRow>();
            var serialized = new SerializedObject(row);
            serialized.FindProperty("achievementId").stringValue = achievement.Id;
            serialized.FindProperty("trophy").objectReferenceValue = trophy;
            serialized.FindProperty("barFill").objectReferenceValue = fill;
            serialized.FindProperty("progressText").objectReferenceValue = progress;
            serialized.FindProperty("nameText").objectReferenceValue = name;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return row;
        }

        /// <summary>"ACHIEVEMENT UNLOCKED" banner under the HUD (never blocks touches).</summary>
        private static ToastView CreateToast(RectTransform parent, GameConfig config, UiFonts fonts, SpriteSet sprites)
        {
            Color gold = config.energyCellColor;
            RectTransform root = CreateRect("Toast", parent);
            root.anchorMin = new Vector2(0.5f, 1f);
            root.anchorMax = new Vector2(0.5f, 1f);
            root.pivot = new Vector2(0.5f, 1f);
            root.sizeDelta = new Vector2(920f, 140f);
            // Under the HUD bar in both orientations (the landscape bar is 240 units tall).
            root.anchoredPosition = new Vector2(0f, -252f);
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.blocksRaycasts = false;
            group.interactable = false;

            RectTransform card = CreateGlass("Card", root, sprites);
            Stretch(card);
            Image glow = CreateImage("Glow", card, sprites.RoundGlow, WithAlpha(gold, 0.55f));
            glow.type = Image.Type.Sliced;
            Place(glow.rectTransform, Vector2.zero, Vector2.one, new Vector2(-32f, -32f), new Vector2(32f, 32f));
            Image trophy = CreateImage("Trophy", card, sprites.IconTrophy, gold);
            PlaceCentered(trophy.rectTransform, new Vector2(0f, 0.5f), new Vector2(76f, 76f));
            trophy.rectTransform.anchoredPosition = new Vector2(70f, 0f);

            Text heading = CreateText("Heading", card, "ACHIEVEMENT UNLOCKED", fonts.BodyBold, 24, TextAnchor.UpperLeft, gold);
            Place(heading.rectTransform, new Vector2(0f, 0.66f), new Vector2(1f, 0.92f), new Vector2(136f, 0f), new Vector2(-20f, 0f));
            Text name = CreateText("Name", card, "", fonts.DisplayBlack, 36, TextAnchor.MiddleLeft, Color.white);
            Place(name.rectTransform, new Vector2(0f, 0.32f), new Vector2(1f, 0.68f), new Vector2(136f, 0f), new Vector2(-20f, 0f));
            Text reward = CreateText("Reward", card, "", fonts.BodyBold, 24, TextAnchor.LowerLeft, gold);
            Place(reward.rectTransform, new Vector2(0f, 0.06f), new Vector2(1f, 0.34f), new Vector2(136f, 0f), new Vector2(-20f, 0f));

            var toast = root.gameObject.AddComponent<ToastView>();
            SetReferences(toast,
                ("root", root),
                ("group", group),
                ("nameText", name),
                ("rewardText", reward));
            return toast;
        }

        /// <summary>Value readout (percentage or word) next to a settings slider's hint.</summary>
        private static Text CreateSettingValue(Slider slider, UiFonts fonts, Color color)
        {
            Text value = CreateText("Value", slider.transform.parent, "", fonts.Display, 28, TextAnchor.UpperLeft, color);
            Place(value.rectTransform, new Vector2(0f, 0.12f), new Vector2(0.44f, 0.48f), new Vector2(250f, 0f), Vector2.zero);
            return value;
        }

        /// <summary>
        /// Settings ▸ MOVE: a full-screen layer over the arena where dragging places the fixed stick. On the canvas
        /// root so it maps straight from screen coordinates.
        /// </summary>
        private static StickEditor CreateStickEditor(Transform canvasRoot, GameConfig config, UiFonts fonts, SpriteSet sprites)
        {
            Color cyan = config.playerColor;
            RectTransform root = CreateRect("StickEditorPanel", canvasRoot);
            Stretch(root);
            var catcher = root.gameObject.AddComponent<Image>();
            catcher.color = new Color(0f, 0f, 0f, 0.15f);
            catcher.raycastTarget = true;

            RectTransform stick = CreateRect("Stick", root);
            PlaceCentered(stick, new Vector2(0.5f, 0.5f), new Vector2(200f, 200f));
            Image ring = CreateImage("Ring", stick, sprites.Ring, WithAlpha(cyan, 0.9f));
            Place(ring.rectTransform, Vector2.zero, Vector2.one, new Vector2(-6f, -6f), new Vector2(6f, 6f));
            Image glow = CreateImage("Glow", stick, sprites.Glow, WithAlpha(cyan, 0.25f));
            Place(glow.rectTransform, Vector2.zero, Vector2.one, new Vector2(-40f, -40f), new Vector2(40f, 40f));
            Image knob = CreateImage("Knob", stick, sprites.Orb, new Color(1f, 1f, 1f, 0.7f));
            Place(knob.rectTransform, new Vector2(0.29f, 0.29f), new Vector2(0.71f, 0.71f), Vector2.zero, Vector2.zero);

            // The controls grow in landscape (Swarm) and move down clear of the HUD bar; the stick preview keeps its
            // true size because it sits outside this group.
            RectTransform controls = CreateRect("Controls", root);
            Stretch(controls);
            AddLandscapeScale(controls, 1.4f, LandscapeFit.Both, new Vector2(0f, -250f));

            Text hint = CreateText("Hint", controls, "Drag the stick to where your thumb rests", fonts.BodyBold, 36, TextAnchor.MiddleCenter, Color.white);
            PlaceCentered(hint.rectTransform, new Vector2(0.5f, 0.93f), new Vector2(1000f, 60f));
            AddTextShadow(hint);

            RectTransform tabs = CreateRect("Tabs", controls);
            Stretch(tabs);
            Button classic = CreateNeonButton("Tab CLASSIC", tabs, "CLASSIC", cyan, config.backgroundColor, fonts, 32, sprites, false);
            PlaceCentered((RectTransform)classic.transform, new Vector2(0.5f, 0.865f), new Vector2(280f, 80f));
            ((RectTransform)classic.transform).anchoredPosition = new Vector2(-155f, 0f);
            Button swarm = CreateNeonButton("Tab SWARM", tabs, "SWARM", cyan, config.backgroundColor, fonts, 32, sprites, false);
            PlaceCentered((RectTransform)swarm.transform, new Vector2(0.5f, 0.865f), new Vector2(280f, 80f));
            ((RectTransform)swarm.transform).anchoredPosition = new Vector2(155f, 0f);

            Button reset = CreateNeonButton("ResetButton", controls, "RESET", SoftWhite, config.backgroundColor, fonts, 32, sprites, false);
            PlaceCentered((RectTransform)reset.transform, new Vector2(0.5f, 0.79f), new Vector2(240f, 80f));
            ((RectTransform)reset.transform).anchoredPosition = new Vector2(-135f, 0f);
            Button done = CreateNeonButton("DoneButton", controls, "DONE", cyan, config.backgroundColor, fonts, 36, sprites, true);
            PlaceCentered((RectTransform)done.transform, new Vector2(0.5f, 0.79f), new Vector2(240f, 80f));
            ((RectTransform)done.transform).anchoredPosition = new Vector2(135f, 0f);

            var editor = root.gameObject.AddComponent<StickEditor>();
            SetReferences(editor,
                ("editorRoot", root.gameObject),
                ("stick", stick),
                ("tabsRoot", tabs.gameObject),
                ("classicTab", classic),
                ("swarmTab", swarm),
                ("resetButton", reset),
                ("doneButton", done));
            root.gameObject.SetActive(false);
            return editor;
        }

        /// <summary>Settings row: glass card with a heading, a hint and a neon on/off switch.</summary>
        private static NeonToggle CreateSettingToggle(RectTransform parent, float y, string heading, string hint, Color accent, UiFonts fonts,
            SpriteSet sprites)
        {
            RectTransform card = CreateSettingCard(parent, y, heading, hint, fonts, sprites);

            Image track = CreateImage(heading + "Toggle", card, sprites.RoundRect, WithAlpha(accent, 0.9f));
            track.type = Image.Type.Sliced;
            track.raycastTarget = true;
            track.rectTransform.anchorMin = new Vector2(1f, 0.5f);
            track.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            track.rectTransform.pivot = new Vector2(1f, 0.5f);
            track.rectTransform.sizeDelta = new Vector2(150f, 70f);
            track.rectTransform.anchoredPosition = new Vector2(-50f, 0f);
            var button = track.gameObject.AddComponent<Button>();
            button.targetGraphic = track;
            button.transition = Selectable.Transition.None;
            var navigation = button.navigation;
            navigation.mode = Navigation.Mode.None;
            button.navigation = navigation;

            Image outline = CreateImage("Outline", track.transform, sprites.RoundLine, accent);
            outline.type = Image.Type.Sliced;
            Stretch(outline.rectTransform);

            RectTransform knob = CreateRect("Knob", track.transform);
            PlaceCentered(knob, new Vector2(0.5f, 0.5f), new Vector2(56f, 56f));
            Image knobGlow = CreateImage("Glow", knob, sprites.Glow, WithAlpha(Color.white, 0.4f));
            PlaceCentered(knobGlow.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(110f, 110f));
            Image knobBody = CreateImage("Body", knob, sprites.Orb, Color.white);
            PlaceCentered(knobBody.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(52f, 52f));

            Text state = CreateText("State", card, "ON", fonts.Display, 30, TextAnchor.MiddleRight, accent);
            state.rectTransform.anchorMin = new Vector2(1f, 0.5f);
            state.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            state.rectTransform.pivot = new Vector2(1f, 0.5f);
            state.rectTransform.sizeDelta = new Vector2(120f, 60f);
            state.rectTransform.anchoredPosition = new Vector2(-220f, 0f);

            var toggle = track.gameObject.AddComponent<NeonToggle>();
            var serialized = new SerializedObject(toggle);
            serialized.FindProperty("track").objectReferenceValue = track;
            serialized.FindProperty("knob").objectReferenceValue = knob;
            serialized.FindProperty("stateLabel").objectReferenceValue = state;
            serialized.FindProperty("accent").colorValue = accent;
            serialized.FindProperty("knobTravel").floatValue = 40f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return toggle;
        }

        private static RectTransform CreateSettingCard(RectTransform parent, float y, string heading, string hint, UiFonts fonts, SpriteSet sprites)
        {
            RectTransform card = CreateGlass("Card " + heading, parent, sprites);
            PlaceCentered(card, new Vector2(0.5f, y), new Vector2(960f, 156f));
            Text title = CreateText("Heading", card, heading, fonts.Display, 38, TextAnchor.LowerLeft, Color.white);
            Place(title.rectTransform, new Vector2(0f, 0.5f), new Vector2(0.6f, 0.9f), new Vector2(44f, 0f), Vector2.zero);
            Text text = CreateText("Hint", card, hint, fonts.Body, 26, TextAnchor.UpperLeft, Dim);
            Place(text.rectTransform, new Vector2(0f, 0.12f), new Vector2(0.62f, 0.48f), new Vector2(44f, 0f), Vector2.zero);
            return card;
        }

        // ---------------------------------------------------------------- UI building blocks

        /// <summary>
        /// Gives a UI part that changes every frame (moving popups and labels, the ticking HUD, the joystick) its own
        /// nested canvas, so its changes don't make Unity rebuild the rest of the UI.
        /// </summary>
        private static void AddSubCanvas(RectTransform rect, bool receivesTaps)
        {
            rect.gameObject.AddComponent<Canvas>();
            if (receivesTaps)
            {
                rect.gameObject.AddComponent<GraphicRaycaster>();
            }
        }

        /// <summary>Invisible raycast margin around a small button (taps bubble up to the button).</summary>
        private static void AddTouchArea(RectTransform button, Vector2 margin)
        {
            RectTransform area = CreateRect("TouchArea", button);
            Place(area, Vector2.zero, Vector2.one, -margin, margin);
            area.gameObject.AddComponent<TouchArea>().raycastTarget = true;
            area.SetAsFirstSibling();
        }

        /// <summary>Scales a UI part up on landscape screens (see LandscapeScale).</summary>
        private static void AddLandscapeScale(RectTransform rect, float scale, LandscapeFit fit, Vector2 offset = default)
        {
            var landscape = rect.gameObject.AddComponent<LandscapeScale>();
            var serialized = new SerializedObject(landscape);
            serialized.FindProperty("landscapeScale").floatValue = scale;
            serialized.FindProperty("fit").enumValueIndex = (int)fit;
            serialized.FindProperty("landscapeOffset").vector2Value = offset;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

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
        private static Text CreateTitle(string name, RectTransform parent, string content, Font font, int size, Color color,
            SpriteSet sprites, Vector2 anchor)
        {
            Image glow = CreateImage(name + "Glow", parent, sprites.Glow, WithAlpha(color, 0.16f));
            PlaceCentered(glow.rectTransform, anchor, new Vector2(1150f, size * 2.8f));
            Text title = CreateText(name, parent, content, font, size, TextAnchor.MiddleCenter, color);
            PlaceCentered(title.rectTransform, anchor, new Vector2(1060f, size * 1.5f));
            AddTextGlow(title, color);
            return title;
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

            if (breathe)
            {
                // A breathing button changes colour every frame; its own canvas keeps that from rebuilding its panel.
                AddSubCanvas(rect, true);
            }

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
            // Moves every frame: its own canvas keeps the rest of the menu from being rebuilt each frame.
            AddSubCanvas(area, false);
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
