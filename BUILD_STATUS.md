# Echo Run — Build Status

**Current phase:** **power-ups** (developer request after the second playtest, "the game is nice"), between Phases 4 and 5. On branch `phase-1-foundation`: Phase 1 `60dc93b`, Phase 2 `b2234d6`, Phase 3 `eb70339`, Phase 4 `ad1ab4a`, readability pass `fa6adc3`; power-ups aren't committed yet. Next: the developer playtests the power-ups, then Phase 5.

## Environment (inspected 2026-10-19)
- Unity 6000.4.2f1, created from the URP template (Universal Renderer, URP 17.4). Input System 1.19 with **Input System only** handling. uGUI 2.0, Test Framework 1.6.
- Installed platform modules: Windows standalone, plus **Android Build Support** (installed by the developer by 2026-10-20, with SDK 34–36, NDK and OpenJDK).
- The project was a template: `SampleScene`, `TutorialInfo`, `Readme.asset`, plus one commit ("Initial check-in").
- Uncommitted changes that came before this work were left untouched: URP asset version upgrades, `cloudProjectId`/`projectName`, and `URP.png` showing as modified (an LFS pointer artifact).
- Batch-mode Unity only works while the Editor is **closed** on this project.

## Plan
| Phase | Scope | State |
|---|---|---|
| 1 | Foundation: portrait, 2D, arena, camera, player and echo placeholders, basic UI | **Done**; gate passed (batch mode) |
| 2 | Drag-to-move (touch and mouse), clamping, UI-input filtering | **Done**; gate passed with automated input. Hand feel not checked yet |
| 3 | Timestamped echo recorder (bounded), delayed interpolated playback, reset | **Done**; gate passed in automated tests (no teleporting, max drift 0.066 units). Not hand-checked |
| 4 | Energy cells, Resonance sparks (echo-only), player/echo collision, one-time game over | **Done**; gate passed in automated tests (repeated runs and restarts, no duplicate rewards or stale state). Not hand-played |
| 4.5 | Readability pass (playtest feedback): echo route line, difficulty presets, echo cues, feedback effects, visual baseline | **Done** in automated tests and screenshot review; needs a hand playtest |
| 4.6 | Power-ups (7, designed in an interview with the developer) | **Done** in automated tests and screenshot review; needs a hand playtest |
| 5 | Menu, tutorial, game over, settings, saving, feedback, basic difficulty | Next (feedback and difficulty partly done in 4.5; progress saving started in 4.6) |
| 6 | Polish: visuals, VFX, audio, readability, tuning | Not started |
| 7 | Ads (AdMob via adapter, disabled mode, test IDs, consent) | Not started |
| 8 | Android release prep | Not started. The Android module is installed and a debug test APK builds. |

## Phase 1: completed work
- `GameSceneBuilder` (menu **Echo Run ▸ Rebuild Game Scene**, or batch mode) generates:
  - `Assets/Scenes/Game.unity`: camera, arena, player, echo placeholder, `GameManager`, UI canvas and EventSystem (`InputSystemUIInputModule`).
  - `Assets/Prefabs/Player.prefab`, `Assets/Prefabs/Echo.prefab` (the root holds gameplay components; the `Body` and `Glow` children hold the visuals).
  - `Assets/Art/Sprites/{Pixel,Orb,Glow}.png` and `Assets/Art/Materials/SpriteUnlit.mat` (URP Sprite-Unlit-Default).
  - `Assets/Settings/GameConfig.asset` (created only if missing).
  - Project settings: default orientation **Portrait** with autorotation limited to portrait, and the editor default behaviour mode set to **2D**. Build settings list `Game.unity` first and enabled; `SampleScene` is kept but disabled.
  - It checks every serialized reference on `GameManager`, `Arena` and `HUDController` before saving, and fails the build if one is null.
- The arena layout adapts to the aspect ratio and safe area, and re-lays itself out when the screen changes.
- A run-state skeleton: Menu → Playing (timer) → GameOver (single-shot `EndRun`, no in-game trigger yet).
- Menu overlay (title, tagline, PLAY) and HUD (score, time); safe-area fitter.
- `PreviewCapture` renders 4 portrait resolutions to `Logs/Previews/`.
- Tests: `ArenaLayoutTests` (EditMode) and `GameSceneSmokeTests` (PlayMode).
- `Tools/compile_check.py` does an offline Roslyn compile (runtime, player approximation, editor, tests).

## Phase 2: completed work
- `PlayerController` (on the Player prefab root): polls `Pointer.current` (mouse or primary touch). While a valid press is held, it steers toward the pointer's world position with `MovementMath.Step` (exponential ease, speed cap, frame-rate independent), clamped with `Arena.Clamp(position, playerRadius)`. It re-clamps when the arena layout changes.
- UI filtering: when a press begins, a UI raycast (`EventSystem.RaycastAll`, with a cached event and list, so it doesn't allocate every frame) decides whether that press may steer. Press edges are tracked even while control is disabled, so the PLAY tap can't start steering.
- `GameManager` initialises the player explicitly, enables control only while `Playing`, and resets the position on each run.
- `GameConfig`: added `playerRadius` (0.275), `playerMaxSpeed` (14 u/s) and `playerFollowSharpness` (18/s). The builder sizes both orbs from `playerRadius`, and it re-saves the config so new fields are written while existing values are kept.
- Tests: `MovementMathTests` (EditMode) and `PlayerMovementTests` (PlayMode, `InputTestFixture` with a virtual mouse and touchscreen).
- `Tools/compile_check.py` now also references `Unity.InputSystem.TestFramework` for the tests pass.

## Phase 3: completed work
- `EchoRecorder`: a fixed-capacity ring buffer (302 samples at the defaults) of run time and position. It rejects samples that are too frequent or don't move forward in time, uses binary search plus linear interpolation, clamps lookups outside the recorded range, and has `Clear()`.
- `EchoPlayback` (on the Echo prefab): Hidden → Incoming (closing ring and a faint ghost at the emergence point; not dangerous) → Active (replays `now − delay`, trail, `IsDangerous`). The trail is cleared on appearance and on reset. It doesn't allocate every frame.
- `GameManager` owns the recorder and drives a fixed per-frame order: `player.Tick` → clock → `Record` → `echo.Tick`. It records the start position at time 0 and clears history and the echo on every reset. `PlayerController.Update` became `Tick(deltaTime)`, called by `GameManager`.
- `GameConfig`: `echoDelay` (5), `echoSampleInterval` (0.02), `echoHistoryBufferSeconds` (1), `echoCueDuration` (1.5).
- Builder: a generated `Ring` sprite; the Echo prefab gets a Cue child, a `TrailRenderer` and `EchoPlayback`; `GameManager.echo` is wired and validated.
- `PreviewCapture` also renders the echo's incoming and active looks.
- Tests: `EchoRecorderTests` (EditMode, 10) and `EchoPlaybackTests` (PlayMode, 3).

## Power-ups (4.6): design decisions from the interview
- **Chosen:** Phase Shield, Echo Freeze, Ghost Echo, Echo Ally, Magnet, Score x2, Slow Time.
- **Sources:** rare arena orbs plus a charge meter. The meter always gives the Shield and is filled only by energy cells.
- **Activation:** depends on the power-up. Timed effects start on pickup; the Shield is passive.
- **Stacking:** one timed power-up at a time; the Shield is separate.
- **Echo Freeze:** the echo catches up smoothly at 1.5× (no teleport).
- **Difficulty:** power-ups are rarer on harder difficulties.
- **Ads:** decide in Phase 7.
- **Unlocking:** introduced gradually, one per finished run.

## Swarm mode and joystick: decisions (2026-10-21)
Request: "add a gamemode, this, using a joystick to move", with a 20 s landscape screen recording of a reference game.
- **Reading of the video, frame by frame:**
  - A floating joystick appears where the thumb lands.
  - Collecting a yellow orb scores 1.
  - About 1.5–2 s later a red echo bursts in at the run's **start point** and replays the whole run from the beginning, so every echo is "you, delayed by the moment it appeared". Echoes accumulate.
  - Touching one shows CAUGHT, and a tap restarts.
- **Answers:**
  - Rules: echo swarm, without Classic's power-ups or sparks.
  - Joystick: floating.
  - Orientation: **landscape** for the whole Swarm run, including pause and game over. The menu stays portrait.
  - Joystick: also offered for Classic as a setting.
  - Echo motion: "like the video exactly".
  - Mode select: CLASSIC / SWARM buttons above PLAY, with a separate best score per mode.
  - Echo colour: violet, like Classic.

## Whole-game pass: landscape UI, bug hunt, optimization, polish (2026-10-21)
Request: "pause button too small in swarm. check whole game for bugs and fix everything, optimize entire game, do changes you think are good or better, do research for everything make the game perfect enhance and make it very nice".

**Research used:**
- Android touch targets: at least 48 dp (about 9 mm), with about 8 dp between them. The visible icon can be smaller than the touch area ([Google accessibility help](https://support.google.com/accessibility/android/answer/7101858)).
- URP bloom on mobile: Dual or Kawase filtering, quarter-resolution downscale, 3–4 iterations, no high-quality filtering (URP Bloom reference; forum measurements on low-end Mali GPUs).
- Unity 6 lets Personal projects turn off the "Made with Unity" splash ([Unity support](https://support.unity.com/hc/en-us/articles/212165803)).
- Game feel: short hit-stop or slow motion on big hits, small shakes and short haptic pulses. The game already does these; the new mid-run NEW BEST moment follows the same rules.
- 120 Hz on Android: some phones (game-boost modes) keep apps at 60 Hz whatever Unity asks for. SHOW FPS reveals what a phone actually gives.

**Landscape (Swarm) UI.** The canvas is laid out for portrait (1080 x 1920, Expand), so on a landscape phone everything was drawn at about 56% of its portrait size. The pause button was about 22 dp.
- **`HudLayout`:** in landscape the HUD bar is drawn 1.5x larger as one row: score and echo count left, pause in the middle, combo and time right.
- **`TouchArea`:** an invisible raycast margin around the pause button. Its touch area is now about 55 dp in landscape and about 57 dp in portrait. The visible button also grew (120 x 100 units).
- **`LandscapeScale`** in landscape:

  | Part | Scale | Notes |
  |---|---|---|
  | Pause menu | 1.45x | |
  | Game over | 1.2x | moved up 20 units |
  | Settings | 1.2x | moved down 130 units, clear of the bar |
  | 3-2-1 countdown | 1.45x | |
  | Achievement toast | 1.3x | |
  | Popups and labels layer | 1.4x | still covers the screen |
  | Stick editor controls | 1.4x | moved down 250 units |

  `PanelIntro` and the countdown's pop now multiply by the landscape scale instead of resetting it.
- **Arena:** a new `GameConfig.landscapeTopReservedFraction` (0.15) keeps the arena clear of the taller bar. `ArenaLayout` uses it when the screen is wider than tall.

**Bugs found and fixed:**
1. **Swarm death burst in the wrong place:** it played at the hidden Classic echo's position. It now plays at the echo that caught you (`SwarmMode.CatcherPosition`).
2. **Swarm warning cue at the wrong time:** the "+1 ECHO" ring, popup and tick fired at pickup even when the echo was queued by the 3 s gap. They now fire when that echo's warning actually starts.
3. **Prism colour allocated every frame:** with Prism equipped, `PlayerSkin` built a new `Gradient` and key arrays every frame, which caused garbage-collector churn. It now reuses buffers. `PerformanceTests` gained a Prism case.
4. **Settings ticked constantly:** every settings change played the volume-preview tap. Dragging the fixed stick in MOVE ticked continuously, and so did every slider. Only the SOUND slider previews now.
5. **Popups cut off:** popups near a screen edge (for example "x5 COMBO" by the stick) were cut off. They now slide in just enough to be read.
6. **Back button:**
   - In Settings over the pause menu, Android back resumed the run instead of closing Settings.
   - On game over and on the main menu it did nothing.
   - `HUDController.HandleBack` now closes the top panel first (stick editor, Settings, Shop, Achievements, How to Play), then pauses or resumes a run. Game over goes to the menu once its panel is up, and the main menu sends the app to the background (Android `moveTaskToBack`).
7. **Stale comment:** the coin rates in `Progression`'s summary still said ÷ 10 and × 2.

**Optimizations:**
- Bloom uses the Dual filter with 4 iterations (was Gaussian with 5).
- The menu demo and the breathing buttons have their own nested canvases, so their per-frame changes no longer rebuild their whole panel.
- The splash screen is off, which removes the 1.2 MB Unity logo texture from the build and starts straight in the game.

**Enhancements:**
- **How to Play:** has a Swarm page (stick, echoes, orbs and combo, close calls, clear orb), shown when Swarm is selected.
- **Menu hint:** the line under the menu demo describes the selected mode.
- **Mid-run NEW BEST:** passing your previous best during a run gives a gold "NEW BEST!" popup, burst, sting and buzz, once per run (`GameManager.NewBestReached`).
- **App icon:** generated by the builder (`GameSceneBuilder.Icon.cs`) in the game's look: cyan orb, dotted trail and violet echo ring on the arena grid. It sets the default icon and Android's adaptive (background and foreground layers), round and legacy icons.

**Player settings changed by the builder:**
- `PlayerSettings.SplashScreen.show` and `showUnityLogo` set to false.
- Default and Android icons set from `Assets/Art/Icon`.

**Not changed (your decision):** the application id is still the URP template's (`com.UnityTechnologies.com.unity.template.urpblank`). Changing it makes the phone install a separate app, so saved coins and progress wouldn't carry over. Choose it before a store release.

**Verification (Unity batch mode, PlayMode with graphics):**
- **Test suites:**
  - EditMode 72/72 and PlayMode 57/57.
  - New tests: the mid-run NEW BEST is announced once; the Prism colour doesn't allocate every frame.
  - Extended tests:
    - The landscape HUD switches to one row, and the pause touch target is at least 126 px (48 dp on a 1080-wide, 420 dpi phone) in both orientations.
    - Back closes Settings over the pause menu without resuming, and game over goes to the menu.
    - The Swarm How to Play page and the demo hint follow the mode.
    - A queued Swarm echo's warning tick comes when its warning starts.
- **Allocations** (`PerformanceTests`, per 240 frames): Classic +3, Classic with Prism +3, Swarm with 10 echoes +0.
- **Screenshots reviewed:**
  - Landscape: Swarm play, pause, settings, stick editor and caught.
  - Portrait: the Swarm How to Play page, the HUD and the menu.
- **APK:** 25.2 MB. The icons were checked in the exported Gradle project: the adaptive foreground is the artwork, the background is the grid, and the legacy icon is crisp at 144 px.
- **Not checked on a device:**
  - how the bigger pause button and landscape panels feel;
  - back sending the app to the background;
  - the icon on a real launcher;
  - start-up without the splash.

## Device feedback: Swarm settings, coin pace, Swarm ramp (2026-10-21)
Request: "in the settings when playing swarm if you turn off joystick it glitches, remove the turn off joystick in swarm only, coins come too easy, swarm gets hard too fast unless you move around before taking the orb, it has some techniques".
- **JOYSTICK switch:** Swarm always uses the stick, so the switch only belonged to Classic. `SettingsController.Open` now hides the JOYSTICK card whenever the mode is Swarm, and `OnJoystickChanged` ignores Swarm. The builder moved the card to the bottom of CONTROLS, so hiding it leaves no gap. The glitch itself wasn't reproduced: the switch only wrote the Classic setting, and the exact symptom on the phone isn't known.
- **Coins:** halved. Classic pays score ÷ 20 (was ÷ 10) and Swarm pays score × 1 (was × 2). Achievement rewards and prices are unchanged.
- **Swarm ramp:** each echo trails you by (pickup time + warning). Fast early pickups therefore stacked several echoes a second or two apart, all right on your tail, which is why moving around first was the "technique". Changes:
  - New `swarmEchoMinGap` (3 s): an echo's delay is at least the previous echo's delay + 3 s. A quick streak queues each echo's warning behind the last, so echoes spread along your route.
  - `swarmOrbMinDistanceFromPlayer` raised from 3 to 4.5 (also in `GameConfig.asset`), so every orb takes some travel.
  - New `swarmOrbMinDistanceFromStart` (2.5): orbs never appear next to the start point, where every echo emerges.
  - Unchanged: 1.5 s warning, the combo window, near miss and the clear orb.

## Joystick extras, progression and Swarm extras: decisions (2026-10-21)
Request: "do 2, 3, 4, 1", meaning joystick extras, then cosmetics and achievements, then Swarm extras, then tuning on a phone. Interview answers:
- **Joystick:** floating or fixed. MOVE shows the game arena so the stick can be dragged into place. Positions are kept separately for Classic (portrait) and Swarm (landscape). Both SPEED and RESPONSE sliders.
- **Cosmetics:** orb colours, trail styles, orb shapes and arena themes. Unlocked both ways: coins buy most items, and achievements give coins plus some exclusives. Medium coin pace.
- **Achievements:** about 15 (17 built), with a toast and an ACHIEVEMENTS screen.
- **Swarm extras:** near-miss bonus, orb combo, and a rare clear orb. Swarm power-ups were not chosen.

## Joystick extras: completed work
- Settings is split into **GENERAL** (sound, music, vibration, glow, SHOW FPS) and **CONTROLS** tabs. CONTROLS holds the Classic joystick, FIXED STICK + MOVE, STICK SIZE, SPEED (70–140%) and RESPONSE (gentle–snappy, via `JoystickMath.ResponseExponent`).
- **Fixed stick:** `SettingsStore.FixedStick` plus a normalized position per orientation. It only answers touches within 3 radii, never follows the thumb, and is always shown faintly.
- **`StickEditor`:** drag anywhere to place the stick, with RESET and DONE. From the menu, CLASSIC and SWARM tabs switch the arena between portrait and landscape (`GameManager.PreviewOrientation`).
- **SHOW FPS:** a half-second average frame-rate readout under the HUD.

## Progression (coins, shop, achievements): completed work
- **`CosmeticCatalog`** (24 items):
  - 9 orb colours, with no violet because that's the echo's danger colour.
  - 5 trails: Classic, Comet, Dotted, Sparkle, Rainbow.
  - 5 shapes, none of them the pickup shapes: Classic, Halo, Triangle, Square, Pulsar.
  - 5 arena themes: Neon, Sunset, Ice, Midnight, Toxic.
  - 4 exclusives: Rainbow (MARATHON), Pulsar (ECHO MASTER), Prism (LEGEND), Toxic (HARD MODE).
- **`AchievementCatalog`:** 17 achievements, each with a coin reward.
- **`ProfileStore`:** one JSON PlayerPrefs entry holding coins, owned and equipped items, achievements and stats, with snapshot and restore for tests.
- **`Progression`** (owned and ticked by `GameManager`): tracks stats from game events and awards achievements immediately. Coins per run are score ÷ 20 in Classic and score × 1 in Swarm (halved after feedback 2, see below).
- **UI:** coin counter, SHOP and trophy buttons on the menu; a SHOP screen with category tabs, cards and buy/equip; an ACHIEVEMENTS screen as a scrolling list with progress bars; an "ACHIEVEMENT UNLOCKED" toast; "+N COINS" on game over.
- **Visuals:**
  - `PlayerSkin` applies the colour (Prism cycles hues), shape and trail style. Sparkle uses a particle emitter; Dotted uses a repeating texture.
  - Themes recolour the arena (`Arena.ApplyTheme`), the camera background and the ambience palette.
  - The echo stays violet.
- **Sounds:** unlock sting for achievements, "ka-ching" for purchases.

## Swarm extras: completed work
- **Near miss:** passing within 0.45 of an active echo's hit range without touching it scores +1, shows "CLOSE!" with a burst, a light buzz and a high tick. It re-arms once the player is clearly away.
- **Orb combo:** orbs within 2.5 s of each other give x2…x5. The HUD shows "COMBO xN" with a draining bar, plus a popup.
- **Clear orb:** a rare white CLEAR orb (`PowerUpType.ClearEcho`; 22% after a pickup once 3+ echoes are out). It removes the oldest echo with a burst and a sound. The builder adds its definition to `GameConfig`.

## Test-harness findings
- Static events (`ProfileStore.Changed`) leaked subscriptions twice and broke later tests:
  - A component on a panel that starts hidden never gets `OnDestroy`. `ShopController` now subscribes in `OnEnable`/`OnDisable`.
  - The HUD's unsubscribe sat behind a `game != null` check that fails during scene unload. It now always unsubscribes.
- Rule: unsubscribe from static events unconditionally, and only subscribe from components whose enable/disable or destroy is guaranteed.

## STICK SIZE setting (2026-10-21)
- Request: "add a slider in the settings to adjust joystick size".
- `SettingsStore.JoystickSize` ranges from 0.5 to 2 (1 = default) and is saved. `PlayerController.JoystickRadiusPixels` scales the millimetre size and both limits by it, and reads it every frame, so it applies at once, also from the pause menu.
- The Settings panel has a new STICK SIZE row with a percentage readout; the rows were tightened to fit six.
- Covered by `AudioAndSettingsTests` (scaling, the percentage and the minimum clamp) and by `ProgressGuard` and per-test restore. Settings, capture and Swarm tests passed 9/9, and the screenshot was checked.

## Joystick feedback 5: smaller stick, a middle that moves (2026-10-21)
The request was "this piece is too big … 50% smaller", plus wanting the middle of the stick to move the player while staying "a little bit big". I clarified: the joystick (not the character) shrinks by 50%, and the middle becomes a slow-move zone.
- **Size:** radius 13 mm → 6.5 mm. The size limits are halved to 5–11% of the short side (7% without DPI).
- **Precision zone** replaces the dead zone (`JoystickMath.Output`):
  - A 3% still spot at the centre doesn't move.
  - Up to 20% of the radius moves linearly up to 18% of top speed (`joystickPrecisionSpeed`).
  - Beyond that, the curve continues to full speed at 90%.
  - Output is continuous throughout. On screen the zone is the same size as the old 10% dead zone was on the larger stick.
- Unity batch mode: EditMode 65/65; Swarm tests 4/4 after moving the test's slow-zone step leftwards (its rightward step had pushed the orb into the wall before the full-speed check); pause and capture classes passed in the same run. Feel not yet checked on a device.

## Joystick feedback 4: "now player is too slow" (2026-10-21)
- `joystickSpeed` raised from 5.5 to 7 u/s. `joystickResponseExponent` lowered from 2.0 to 1.7 and `joystickOuterSaturation` from 0.92 to 0.9, so partial tilts are quicker as well: half of the live range went from about 1.4 to about 2.2 u/s. Smoothing and the sticky base are unchanged. Asset updated. Swarm tests pass 4/4. Feel not yet checked on a device.

## Joystick feedback 3: "still weird" (2026-10-21)
I asked about the symptoms. The developer picked "too twitchy" (hard to make small moves, overshoots) and "stick feels out of place" (drifts, the thumb loses its centre), in both modes, and asked me to choose the fix.
- **Twitchy:**
  - Longer throw: 13 mm radius instead of 11 (max 22% of the short side).
  - Top speed 5.5 instead of 6.5 u/s.
  - Full speed at 92% of the radius instead of 85%.
  - Response exponent 2.0 instead of 1.6.
  - **Smoothing while steering** (`joystickSmoothing` 16/s, about 60 ms) filters thumb jitter. Letting go still stops at once, so there's no drift or overshoot.
- **Out of place:**
  - **Sticky base:** after the first touch of a run, the stick rests where it was used, shown faintly at 30% alpha. A new touch within 1.5 radii reuses that centre, and a touch farther away moves the stick there.
  - The base only follows a thumb more than 2.5 radii out, instead of 1.6.
- Code: `JoystickMath.PressOrigin` and `Approach` (unit tested); the `PlayerController` rest state and velocity; and `HUDController` showing the resting stick via a `CanvasGroup`.

## Joystick research and optimization pass (2026-10-21)
Request: "do research and optimize joystick as much as you can, then optimize the whole game".

**Research findings applied to the joystick:**
- **Scaled radial inner dead zone** (Game Developer, "Doing Thumbstick Dead Zones Right", and the Inversus article): output ramps from 0 at the dead-zone edge, with no jump. Set to 0.1.
- **Outer saturation zone:** full output before the rim (Inversus "outer dead zone"). Set to 0.85 of the radius, so you don't have to hit the exact rim.
- **Response curve:** a power curve for fine control at small tilts, full speed unchanged (Inversus; bugnet). Exponent 1.6: half of the live range gives about 33% speed.
- **Physical size:** thumb-target studies put comfortable targets at about 9–10 mm or more. The radius is now 11 mm via `Screen.dpi` (22 mm across), clamped to 10–20% of the screen's short side, with 14% as the fallback without DPI.
- **Floating base** (bugnet, Construct): it appears where the thumb lands; it only follows a thumb more than 1.6 radii out.
- **Edge cue** (abratabia): the ring brightens and turns cyan at full output.
- **Latency:** input is polled in `Update` rather than through action callbacks, which some reports show can add a frame; this already held. Android frame rates must divide the refresh rate (Unity issue tracker).
- **Rejected:** pushing a base that starts near the screen edge inward. It would offset the thumb from the centre and move the orb on touch-down.
- The maths lives in `JoystickMath` and is unit tested (`JoystickMathTests`, 9 cases).

**Whole-game optimizations:**
- **Garbage:** a PlayMode allocation test (`PerformanceTests`) counts GC.Alloc samples against an empty-scene baseline (the Editor alone allocates about 10 per frame). Over 240 frames Classic adds 0 allocations, and Swarm with 10 echoes adds about 3 (new score strings). HUD numbers and clock strings are cached (`TextCache`).
- **UI rebuilds:** the HUD, popup layer and joystick have their own nested canvases, so their per-frame movement doesn't rebuild the menus.
- **Audio latency:** DSP buffer 512 ("Good latency") instead of 1024, set by the builder.
- **Phone renderer** (`Mobile_RPAsset`, set by the builder): HDR, main-light shadows, additional lights, terrain holes, LOD cross-fade and lens flares are off. They were unused, so turning them off saves bandwidth and shader variants. Render scale is now 1.0 instead of 0.8, so the neon lines stay crisp; the scene is light.
- **Battery:** menus, pause and game over run at about 60 fps (refresh ÷ whole number). Play and countdowns keep the full refresh rate.

## Swarm on device: feedback 1 (2026-10-21)
- **"It's not landscape":** the screen recording showed the landscape arena squeezed into a portrait screen. Auto-rotation restricted to landscape waits for the phone to be turned and doesn't happen with rotation lock on. `SetLandscape` now forces `ScreenOrientation.LandscapeLeft`, and `Portrait` for the menu.
- **Auto-pause:** the run began with a resume countdown, which suggests the rotation briefly took focus. Focus and pause events are ignored for 1.5 s after an orientation change.
- **"The joystick moves the player too fast":** `joystickSpeed` lowered from 9 to 6.5 u/s (also in `GameConfig.asset`).
- Unity batch mode: Swarm, pause and movement tests 14/14. **The rotation fix has not been checked on a device yet.**
- **Feedback 2, "the joystick is too small so it easily moves from its place":** `joystickRadius` raised from 0.09 to 0.14 of the screen's short side (also in the asset). The base now only slides once the thumb is more than `joystickFollowSlack` (1.6) radii away; anywhere past the rim counts as full tilt. The joystick test checks both. Swarm and capture tests pass 6/6.

## Swarm mode and joystick: completed work
- **`GameMode` and `GameManager`:**
  - `GameMode` (Classic, Swarm), remembered in `ProgressStore.SelectedMode`. `GameManager.SetGameMode`, `ModeChanged`, `BestFor(mode)`.
  - Swarm runs use `TickSwarm`, in the frame order player → clock → record → swarm echoes → collision with any echo → orb.
  - The Classic echo, route and power-ups are off in Swarm. Swarm doesn't unlock power-ups.
  - Echo history now covers `swarmHistorySeconds` (600 s, about 60k samples) so Swarm echoes can replay from the start.
- **`SwarmMode`:**
  - A fixed pool of 30 `SwarmEcho` instances: the Classic echo look plus a fading trail.
  - Each orb collected gives an echo with `EchoPlayback.SetDelay(pickupTime + 1.5, 1.5)`. It warns at the start point for 1.5 s, harmless, then replays the run from t = 0.
  - Collision is swept against every active echo.
  - One orb is always on the field: it respawns at once, at least 3 units (now 4.5) from the player and 1.6 from every echo, falling back to the best spot if the arena is crowded.
- **Landscape:**
  - `ArenaLayout.Compute(..., landscape)`: the height is fixed at 8 and the width adapts (1.2–2.2×).
  - `Arena.Landscape` re-lays the arena out at once.
  - On phones `GameManager.SetLandscape` forces landscape for a Swarm run and portrait for the menu.
  - The player starts in the centre, so the start point survives the rotation.
- **Joystick (`PlayerController`):**
  - The stick centre is where the press began. Speed is `joystickSpeed` (6.5 u/s, lowered from 9 after the device test) × tilt beyond a 12% dead zone. Full tilt is 9% of the screen's short side, and sliding past the rim drags the stick along.
  - The HUD draws the ring and knob (`UI/Joystick`).
  - Classic uses it when the new **JOYSTICK** setting is on, which applies at once even when changed from the pause menu.
- **UI:**
  - CLASSIC / SWARM mode buttons. The difficulty row is hidden for Swarm, and the hint describes the mode.
  - "ECHOES n" in the HUD bar.
  - Game over shows "CAUGHT" with "One of your n echoes caught you."
  - A JOYSTICK row in Settings.
- **Cues:** a soft tick and "+1 ECHO" with a closing ring at the start point when an echo starts warning; a lighter whoosh, sparkles and a ripple when it appears. Classic's countdown, banner and echo label are gated to Classic.
- **Tests:** `ProgressGuard` starts every test session in Classic with finger steering, and Swarm tests reset the mode afterwards.

## Audio and settings: interview decisions (2026-10-21)
Request: do the audio and settings work first, then the tutorial and tuning later. Answers:
- **Sound style:** neon synth. Clean electronic blips, soft zaps and shimmering chimes.
- **Music:** adaptive synthwave. It starts calm and adds layers the longer you survive.
- **Source:** generated in code (original, no licences, nothing downloaded).
- **Settings:** Sound and Music volume sliders, a Vibration toggle and a Glow toggle. Reset progress was not chosen. They're reachable from a gear on the main menu and a SETTINGS button in the pause menu.
- **Echo audio:**
  - Arrival cues: 3-2-1 ticks, then a deep whoosh.
  - "The echo sounds like you": the pickup chime, delayed, lower and ghostly.
  - Each power-up has its own voice.
  - The tension hum was not chosen.

## Audio and settings: completed work
- **Generator:** `Tools/generate_audio.py` (numpy/scipy, deterministic) writes 18 effects to `Assets/Audio/Sfx` and 4 music stems (Pad, Bass, Drums, Arp; 100 BPM, A minor, 8 bars, seamless 19.2 s loops) to `Assets/Audio/Music`. The builder sets the import options: effects are Vorbis and decompressed on load; music is Vorbis and compressed in memory; both are mono.
- **`AudioManager`** (ticked by `GameManager` after feedback):
  - A 10-voice pool for effects.
  - Cell pickups rise a semitone per pickup within 1.6 s.
  - Echo arrival: rising 3-2-1 ticks, then a whoosh.
  - The echo's pickups play `EchoCollect`.
  - Power-up voices (Freeze, Ghost, Magnet, x2, Ally, Slow Time), shield gain and break, and an orb-spawn ping.
  - Death, then NEW BEST and Unlock stings timed to the game-over panel.
  - Resume countdown ticks and a "go" tone; a tap on every neon button (`NeonButtonFx.Pressed`).
  - Music stems are scheduled together and mixed by state:
    - Menu: pad plus soft arp.
    - Run: pad plus bass, with drums from ~5–16 s and arp from ~27–40 s.
    - Game over: pad only.
  - Pausing muffles the music with a 650 Hz low-pass. Slow motion (death, Slow Time) bends the music pitch down like a tape.
- **`SettingsStore`** (PlayerPrefs, cached): SfxVolume 0.8, MusicVolume 0.6, Vibration on, Glow on. `Haptics.Enabled` follows Vibration.
- **`SettingsController`** and the SettingsPanel: neon sliders and `NeonToggle` switches. The panel opens over the menu or pause panel and restores it on DONE, and any run-state change closes it. Glow switches the camera's post-processing.
- The runtime and PlayMode test assemblies now reference the URP Core and Universal runtimes, for the camera data.

## Visual and interface pass: interview decisions (2026-10-21)
Request: "now make the graphics and interface better, interview me". Answers:
- **Style:** polished neon. Keep the dark neon identity, with real glow, light, particles and depth.
- **Typography:** futuristic bold. EchoRun Display (from Orbitron) for titles, numbers and buttons; Exo 2 for text.
- **Effects:** all four: glow and particles, screen shake with a hit slow-motion, animated UI, and vibration.
- **Background:** reactive. It pulses when the echo arrives and builds intensity the longer you survive. Power-up tints and close-call flashes were not chosen.
- **Main menu:** title plus a live demo (orb, route and echo looping). The legend moved behind a HOW TO PLAY button.
- **Buttons:** neon outline. **HUD:** slim glass top bar.
- **Impact:** punchy: ~0.3 s shake, a brief slow motion and particles.
- **Game over:** score plus best score with a NEW BEST flash. Best-score saving was pulled forward from Phase 5, one best per difficulty.
- **Performance:** bloom on, tuned for mobile. A settings toggle comes with Phase 5.

## Visual and interface pass: completed work
- **Fonts** (`Assets/Art/Fonts`, SIL OFL 1.1, licences alongside):
  - Downloaded from github.com/google/fonts with the developer's permission.
  - Static weights were made from the variable fonts with fontTools, because legacy uGUI can't pick variable weights.
  - Orbitron's Reserved Font Name requires modified versions to be renamed, so its instances are **EchoRun Display** Bold and Black. In them the digit 0 is mapped to the O glyph, because Orbitron's slashed zero read as "Ø" in scores.
  - Exo 2 is kept as Medium and Bold.
- **UI** (`GameSceneBuilder.UI.cs`, split out of the builder):
  - Neon outline buttons via `NeonButtonFx`: tinted fill, glow, outline, a press pop and fill-in, filled when selected, and the primary button breathes.
  - Glass HUD bar: big score that ticks up and bumps, time, a neon pause button, a shield icon with a rounded meter, and the power-up timer.
  - Panels fade in and settle from a slight zoom (`PanelIntro`).
  - Glowing titles: "ECHO" cyan and "RUN" violet.
  - Menu live demo (`MenuDemo`) and a HOW TO PLAY panel of glass info cards.
  - Game over: score count-up, BEST, and a pulsing NEW BEST badge.
- **World:**
  - URP bloom (threshold 0.72, quarter resolution, no high-quality filtering) and a soft vignette, in the `PostFX` volume with profile `Assets/Settings/EchoRunPostFX.asset`. Post-processing is on for the camera.
  - Sparkle particles: one pooled `ParticleSystem`, emitted on collect, power-up, shield, echo arrival and death.
  - Longer, wider player trail.
- **Reactive background** (`ArenaAmbience`):
  - Two drifting glows behind the grid.
  - Grid and border glow brighten and breathe faster over 90 s of survival.
  - A violet ripple and grid flash when the echo arrives, and a violet tint while it's dangerous.
  - A magenta ripple on death.
- **Impact:**
  - Camera shake (`FeedbackController`, offset from `Arena.CameraBasePosition`): 0.28 units for 0.35 s on death, 0.14 on shield break.
  - Death slow motion (`GameManager`): `timeScale` 0.2 easing back to 1 over 0.45 s real time.
  - Death flash lowered to 0.12 alpha.
- **Haptics** (`Haptics`): Android one-shot vibrations of 18 ms (light), 40 ms (medium) and 110 ms (heavy). Light pulses are rate-limited. Elsewhere it does nothing. Referencing `Handheld.Vibrate` makes Unity add the VIBRATE permission.
- **Saving:** best score per difficulty in `ProgressStore`, also covered by `ProgressGuard` in tests.
- The Editor assembly now references the URP Core and Universal runtimes (for the volume and camera data).

## Pause menu (developer request, 2026-10-21)
Request: "add a pause button and menu so i can pause a game and add a 3 second timer after resuming".
- New run states `Paused` and `Resuming`. `GameManager.Pause()` and `Resume()`. `IsRunActive` covers Playing, Paused and Resuming. The countdown runs on unscaled time, and `Time.timeScale` is 0 until it ends. Slow Time's scale is restored afterwards.
- **UI** (built by `GameSceneBuilder`):
  - A pause button (two bars) at the top centre of the HUD.
  - `PausePanel` with PAUSED, a hint line, RESUME, RESTART and MENU.
  - A `ResumeCountdown` text: a big 3-2-1 that pops in. It is not a raycast target.
- **Input:**
  - Escape / Android back toggles pause, and pressing it during the countdown pauses again.
  - The run auto-pauses on `OnApplicationPause(true)`, and on focus loss on mobile only. In the Editor, clicking another window doesn't pause.
  - `PlayerController` now records where every press began, even while disabled. When the countdown ends, a finger resting on the arena steers at once. Presses that began on UI (RESUME, PLAY) still need a fresh press.
- HUD cues, the echo label, power-up bars and orb labels stay visible (frozen) under the pause dim. Feedback effects aren't cleared by pause transitions.
- **Design decision:** RESTART or MENU from pause abandons the run, which doesn't count as a completed run, so it doesn't unlock a power-up.
- `GameConfig`: new `resumeCountdownSeconds` (3).

## Input latency and display fit (playtest 4 request, 2026-10-20)
Feedback: "there's an input delay, make it instant, optimize game for all displays" (with a 20:9 Editor screenshot in which the menu legend spilled past the arena frame).
- **Causes of the lag:** the orb eased toward the finger (`playerFollowSharpness` 18/s, which takes ~55 ms to close 63% of the gap) and was capped at 14 u/s, so any brisk drag left it trailing. On Android, the default frame rate is also 30 fps.
- **Fixes:**
  - `MovementMath.Step` treats sharpness ≤ 0 as "go straight to the target". `GameConfig` now uses `playerFollowSharpness` 0 and `playerMaxSpeed` 40.
  - On mobile, `GameManager` sets `Application.targetFrameRate` to the display refresh rate. Desktop and the Editor are unchanged.
  - Collisions and pickups were already swept, so the faster orb can't tunnel. The echo still never teleports.
- **Display fixes:**
  - The CanvasScaler moves from match 0.5 to **Expand**. On a 20:9 screen the old setting made the canvas about 980 units wide, so 960–1000-unit elements reached past the arena border.
  - `maxHeightRatio` goes from 1.8 to 2.2, so tall phones fill the screen instead of showing empty bands.
  - The live player orb is hidden on the menu (it sat behind the difficulty buttons).
  - Echo legend text is shortened.
- `GameConfig.asset` values changed: `playerMaxSpeed` 14 → 40, `playerFollowSharpness` 18 → 0, `maxHeightRatio` 1.8 → 2.2.

## First Android test APK (2026-10-20)
- New `Assets/Scripts/Editor/AndroidBuild.cs` (menu **Echo Run ▸ Build Test APK**, plus a batch entry point) writes a debug-signed `Builds/EchoRun.apk` without changing player settings.
- **Player settings changed through `GameSceneBuilder.ApplyProjectSettings`:** Android managed stripping **Medium**, IL2CPP code generation **OptimizeSize**. This took the APK from 32.9 to 23.7 MiB (libil2cpp went from 59.6 to 21 MB uncompressed). Stripping can remove code that is only reached through reflection. Nothing failed at build time, but **this has not been run on a device yet**. If the game misbehaves on the phone, the first thing to try is `ManagedStrippingLevel.Minimal`.
- The application id is still the URP template's (`com.UnityTechnologies.com.unity.template.urpblank`); pick the real one before Phase 8.
- Unity also wrote editor-generated changes during these sessions (`preloadedAssets`, build-target batching, URP asset upgrades, Android sections in sprite `.meta` files). These are left as Unity wrote them.

## Echo looks per power-up (playtest 3 request)
Feedback: "the power-ups are nice… when I get anything that affects the echo, I want the echo's color to change; ghost echo should turn a passive color so I realize it won't harm me."
- Visual language: **the violet ring means dangerous.** Ghost is the only state that removes it: a pale grey-white ring, a faint core, no glow and no flicker. In its last 0.75 s it flashes back to violet as a warning. Frozen keeps the violet ring with an icy core and glow. Ally keeps the violet ring with a gold (energy-coloured) core and glow.
- The label under the echo names the effect ("HARMLESS", "FROZEN", "COLLECTING ENERGY") while it lasts, and a ring burst in the new colour marks each change.
- Code: `EchoPlayback.ApplyLook` (per-mode ring, core and glow colours), `SetVisualMode(mode, endingSoon)`, and `AccentColor`/`ShellColor`. `GameManager` passes the ghost-ending warning. `HUDController` shows the mode labels and `FeedbackController` the mode-change burst. `GameConfig` gains `echoGhostColor`, `echoFrozenColor` and `ghostEndWarningSeconds`.
- Test: `PowerUpTests.EchoChangesItsLookForEachPowerUpThatAffectsIt`.
- Results (2026-10-19): batch rebuild passed; EditMode 47/47; full PlayMode 33/34. The one failure, `EchoFreezeStopsTheEchoThenItCatchesUpWithoutJumping`, was a **test** issue: the moving player picked up a random arena orb, and the new power-up correctly replaced Echo Freeze (it lasted 1.38 s instead of 2.5 s). The test now clears arena orbs while it times the freeze. After that, the `PowerUpTests` class passed 11/11 (only that test file changed after the full run).
- Screenshots reviewed: the Ghost echo reads as a pale, passive ring labelled HARMLESS; Freeze and Ally keep the violet ring with icy and gold cores labelled FROZEN and COLLECTING ENERGY.

## Power-ups (4.6): completed work
- `PowerUpTypes` (enum and definitions in `GameConfig`), `PowerUpState` (plain C# rules), `ProgressStore` (PlayerPrefs).
- `EchoPlayback` now keeps its own **playback clock**, so Freeze stops it and catch-up is a smooth speed-up. Lag is capped (`maxEchoExtraLag` 4 s), and the history buffer covers delay + cap + 1 s. It has visual modes for frozen (ice blue), ghost (faint) and ally (green). `EchoRoute` and spark placement follow the echo's playback time, so the route and sparks stay correct after a freeze. Easy shows the whole route even when the echo lags.
- `CollectibleSpawner`: a power-up orb pool (2), timed spawns scaled by difficulty, expiry with blink, Magnet pull, and Echo Ally collection.
- `GameManager`: shield, grace and ghost collision rules, Score x2 via the new `PickupCollected` event (points after multiplier), Slow Time via `Time.timeScale` (restored on end, game over and reset), the meter, and unlock-on-game-over.
- UI: a second HUD row (shield meter and active power-up bar), floating orb name labels (shown only while playing), activation, shield and doubled-score popups, a player shield ring that blinks during grace, and an unlock line on the game-over screen. `topReservedFraction` 0.1 → 0.13 for the taller HUD (asset updated).
- Builder: Badge sprite and `PowerUpOrb.prefab`, shield ring, the new HUD and labels.
- Tests: `PowerUpStateTests` (EditMode, 8) and `PowerUpTests` (PlayMode, 10). `ProgressGuard` saves and restores PlayerPrefs progress around the PlayMode run. Older tests turn power-ups off (`PowerUpsEnabled = false`) to stay deterministic. `RunCaptureTests` adds power-up frames.

## Playtest 1 (developer, Editor, 2026-10-19) and the response
Feedback: "the game has no graphics, it's not clear what the echo is, the sparks look like weird random points; I changed my route for the echo because I understand it, not because the game showed me anything." That fails the brief's §10 target ("most testers can explain the echo after one run"), so the core mechanic's readability came before Phase 5.

**Developer decision:** show the echo's upcoming route as a line. Easy shows the full route; harder difficulties show progressively less ("gradient for the difficulties").

## Readability pass: completed work
- **`EchoRoute`:** draws the not-yet-replayed part of the recorded path as a glowing mesh strip, coloured from violet (echo end) to cyan (player end). The echo "eats" it as it replays. Difficulty limits how far ahead of the echo it's drawn, with a smooth fade. It's built into preallocated buffers, so nothing is allocated per frame.
- **Difficulty presets** in `GameConfig.difficulties`: EASY (whole route), NORMAL (2.5 s ahead of the echo), HARD (1 s). There's a menu selector with a one-line hint; it applies from the next run and lasts for the session (saving comes in Phase 5). Difficulty changes only the route visibility.
- **Echo identity:** a ghost version of the player (hollow violet shell, flickering core, bigger glow). The HUD banner counts down "YOUR ECHO ARRIVES IN 3/2/1", then shows "AVOID YOUR ECHO". A label "ECHO = YOU, 5 s AGO" follows the echo for 3.5 s after it appears. The menu has a legend explaining the four objects. The game-over screen states the cause.
- **Feedback (`FeedbackController`):** pooled ring bursts (cell collected, echo collects a spark, echo appears, death impact), floating popups "+10" and "ECHO +25", a ripple where each spark lands on the route, and a light violet flash on death. The game-over panel appears 0.8 s after death, so the impact is visible and a lifted finger can't hit Restart.
- **Visual baseline:** a faint grid floor, a 9-sliced neon glow frame around the arena, pickups that pop in, spin and pulse, and a short subtle player trail.
- **Fixes found by screenshot review:** overlapping difficulty buttons, a too-strong grid, the border glow drawn as solid bands and then with seams (replaced by one 9-sliced sprite), a too-faint echo, a too-heavy impact flash, and a wedge-shaped player trail.
- **Echo fidelity fix:** at 60 fps (16.7 ms frames), the 20 ms sampling interval recorded only every other frame, so the echo cut corners by up to 0.12 units. The default is now 10 ms (`GameConfig.asset` updated to match), and at 60 fps the echo now reproduces the path exactly (measured drift 0.0000).
- **Rendering note:** the URP sprite shader multiplies by a colour that only SpriteRenderers supply. Meshes and trails therefore use `FxUnlit.mat` / `RouteLine.mat` with the legacy `Sprites/Default` shader, which renders fine under URP. The Phase 3 echo `TrailRenderer`, which used the URP sprite material, was probably invisible; it has been removed.
- **`RunCaptureTests`:** a PlayMode "test" that plays a scripted run and saves 10 real screenshots to `Logs/Previews/Run/` (menu, route drawing, countdown, echo appears, spark collected, impact, game over, Hard).
- **Test-harness finding:** in batch mode the frame rate is uncapped, and the Input System test runtime advances its clock per frame. Virtual mouse events then intermittently stopped applying, so a Phase 2 test failed in about half the runs (diagnosed: the device's last update time was frozen at 1.8 s while the input clock read 73.6 s). All input tests now derive from `GameInputTestFixture`, which caps them at 60 fps, and they wait on observable state instead of counting frames. 5/5 isolated runs and 2/2 full runs passed afterwards. This was a test-environment issue, not a game bug.

## Phase 4: completed work
- **Architecture decision:** player/echo collision and pickup collection are swept circle tests (`CollisionMath`) run by `GameManager` at a fixed point in the frame, not Physics2D triggers. Reasons: the brief requires deterministic, testable echo collisions; there's no tunnelling; there are no Rigidbody2D, Collider2D or layer settings; and with a handful of circles the cost is trivial. This deviates from the brief's suggested Rigidbody2D/Collider2D setup on purpose.
- `Collectible` (type, active state, single-success `TryCollect`) and `CollectibleSpawner` (pools created once, placement rules, collection rules, `Spawned` and `Collected` events, `ResetSpawner(seed)`). Sparks are placed on the recorded path in a time window that guarantees the echo reaches them; a safety expiry handles the impossible case.
- `GameManager`: frame order is now player → clock → record → echo → **collision** → **pickups**. Score comes from `Collected` events; there's one seed per run; `EchoCollisionEnabled` is a debug/testing switch.
- `HUDController`: game-over panel (RUN OVER, final score, RESTART, MENU).
- `GameConfig`: collision forgiveness, cell and spark scores, radii, caps, intervals, spacing rules and colours.
- Builder: `Hex` and `Star` sprites, `EnergyCell` and `ResonanceSpark` prefabs, a `Collectibles` object, and game-over UI, all reference-validated. `PreviewCapture` adds pickup and game-over shots.
- The Phase 3 echo tests now switch collision off (otherwise standing still means death at 5 s) and have real-time timeouts so they fail rather than hang.

## Files created or changed
- Docs: `CLAUDE.md`, `README.md`, `BUILD_STATUS.md`, `TEST_PLAN.md`
- Tools: `Tools/compile_check.py`
- Runtime: `Assets/Scripts/EchoRun.asmdef`, `Assets/Scripts/Core/{GameConfig,ArenaLayout,Arena,GameManager}.cs`, `Assets/Scripts/Player/{MovementMath,PlayerController}.cs` (Phase 2), `Assets/Scripts/Echo/{EchoRecorder,EchoPlayback}.cs` (Phase 3), `Assets/Scripts/Core/CollisionMath.cs` and `Assets/Scripts/Collectibles/{Collectible,CollectibleSpawner}.cs` (Phase 4), `Assets/Scripts/Echo/EchoRoute.cs` and `Assets/Scripts/UI/FeedbackController.cs` (readability pass), `Assets/Scripts/PowerUps/{PowerUpTypes,PowerUpState}.cs` and `Assets/Scripts/Save/ProgressStore.cs` (power-ups), `Assets/Scripts/UI/{SafeAreaFitter,HUDController}.cs`
- Editor: `Assets/Scripts/Editor/EchoRun.Editor.asmdef`, `Assets/Scripts/Editor/{GameSceneBuilder,PreviewCapture}.cs`
- Tests: `Assets/Tests/EditMode/{EchoRun.Tests.EditMode.asmdef,ArenaLayoutTests.cs,MovementMathTests.cs,EchoRecorderTests.cs,CollisionMathTests.cs,EchoRouteTests.cs,PowerUpStateTests.cs}`, `Assets/Tests/PlayMode/{EchoRun.Tests.PlayMode.asmdef,GameSceneSmokeTests.cs,PlayerMovementTests.cs,EchoPlaybackTests.cs,PickupAndCollisionTests.cs,ReadabilityTests.cs,RunCaptureTests.cs,GameInputTestFixture.cs,PowerUpTests.cs,ProgressGuard.cs}`
- Generated by the builder: `Assets/Scenes/Game.unity`, `Assets/Prefabs/*.prefab`, `Assets/Art/**`, `Assets/Settings/GameConfig.asset`
- Unity-modified settings: `ProjectSettings/ProjectSettings.asset` (orientation), `EditorSettings.asset` (2D mode), `EditorBuildSettings.asset` (scene list), plus Unity's own `ShaderGraphSettings.asset`, `SceneTemplateSettings.json` and `EchoRun.slnx`.
- All `.meta` files were generated by Unity.

## Tests actually run (2026-10-19)
| What | Result |
|---|---|
| `python Tools/compile_check.py` | Passed: 4 passes, 0 errors, 0 warnings |
| Checker sanity test (a temporary broken file) | The checker reported both errors as expected |
| Batch: `GameSceneBuilder.BuildFromCommandLine`, first run | Exit 0, **but `GameManager.config` was saved as null**. Cause: `NewScene` unloaded the GameConfig loaded before it. Fixed by creating the scene first, and validation was added. |
| Batch: `GameSceneBuilder.BuildFromCommandLine`, second run | Passed: exit 0, all references assigned |
| Batch: `PreviewCapture.CaptureFromCommandLine` | Passed: 8 PNGs inspected. The first attempt drew square orbs in the first frame (async loading); a warm-up render was added and the output is now correct. |
| Batch: EditMode tests | Passed: 10/10 (`Logs/editmode-results.xml`) |
| Batch: PlayMode tests | Passed: 3/3, no warnings or errors in the log (`Logs/playmode-results.xml`) |
| Phase 2: `compile_check.py` | Passed: 4 passes, 0 errors, 0 warnings |
| Phase 2: batch scene rebuild | Passed: exit 0; `GameManager.player` is now a `PlayerController`; config re-saved with the movement fields |
| Phase 2: EditMode tests, first run | 14/15. `ResultIsFrameRateIndependent(5)` failed because of a **test** bug: 0.25 s is 7.5 frames at 30 fps, so it simulated an extra frame |
| Phase 2: EditMode tests, after fixing the test | Passed: 15/15 |
| Phase 2: PlayMode tests, first run | 7/8. `PressThatBeginsOverUIDoesNotSteer` failed because of a **test** bug: the press was off-screen, where UI raycasts never hit |
| Phase 2: PlayMode tests, after fixing the test | Passed: 8/8. The only log warning is Unity's internal compile-service pipe closing |
| Phase 3: `compile_check.py` | Passed: 4 passes, 0 errors, 0 warnings |
| Phase 3: batch scene rebuild | Passed: exit 0; `GameManager.echo` and all `EchoPlayback` references validated |
| Phase 3: EditMode tests | Passed: 25/25 on the first run |
| Phase 3: PlayMode tests | Passed: 11/11 on the first run. Echo drift was at most 0.066 units over 12,157 frames |
| Phase 3: preview capture | Passed: 10 PNGs including the echo's incoming and active looks, inspected |
| Phase 4: `compile_check.py` | Passed: 4 passes, 0 errors, 0 warnings |
| Phase 4: batch scene rebuild | Passed: exit 0; spawner, prefabs and game-over UI references validated |
| Phase 4: EditMode tests | Passed: 32/32 on the first run |
| Phase 4: PlayMode tests | Passed: 17/17 on the first run (echo drift 0.067 this time) |
| Phase 4: preview capture | Passed: pickups and game over inspected. The spark star was thin, so the sprite was made chunkier, then the scene was rebuilt and recaptured. Only the sprite changed, so tests weren't rerun |
| Readability: EditMode tests | Passed: 38/38 |
| Readability: PlayMode tests, iteration 1 | 23/23; the run screenshots showed six visual problems (see above) |
| Readability: PlayMode tests after the visual fixes | 22/23: `PressHeldWhenRunStartsDoesNotSteerUntilRepressed` failed intermittently (test-harness clock issue, see above) |
| Readability: movement tests with `GameInputTestFixture` (60 fps cap) | Passed 5/5 isolated runs |
| Readability: full PlayMode suite | Passed 23/23 twice, then 23/23 again after the 10 ms sampling change (echo drift 0.0000 over 241 frames) |
| Readability: run screenshots | 10 PNGs in `Logs/Previews/Run/`, reviewed after each visual iteration |
| Power-ups: `compile_check.py` | Passed: 4 passes, 0 errors, 0 warnings |
| Power-ups: batch scene rebuild | Passed: exit 0, all references (including arrays) validated |
| Power-ups: EditMode tests | Passed: 47/47 on the first run |
| Power-ups: PlayMode tests, run 1 | 32/33. `EchoCollectsSparksOnceButNeverEnergyCells` failed because of a **test** bug: it counted an earlier collection of the same pooled cell object, which the taller HUD's slightly different arena exposed. Fixed by counting only events after the test's spawn |
| Power-ups: screenshots, run 1 | The power-up frames showed a stationary player (a capture-script release and press in the same frame) and orb labels showing through the game-over overlay (real bug; labels now show only while playing). Both fixed |
| Power-ups: PlayMode tests after the fixes | Passed: 33/33 twice (before and after the label fix); log clean; echo drift 0.0000 |
| Power-ups: screenshots, run 2 | Shield ring, frozen (ice-blue) echo lagging with the full route still shown, Ally (green) echo, HUD meter and active bar, orb labels, and the unlock announcement all look right. Round orbs could be confused with the round echo, so the orb sprite became a **diamond**. After that sprite-only change the capture run passed and was reviewed; the rest of the suite wasn't rerun |

**Not checked:** hand-testing movement feel in the Editor Game view, real touch on a device, real device safe areas or notches, and performance.

## Current compile/runtime errors
- None known.
- The first project import in the Editor log shows a transient ShaderGraph package compile error. It resolved in the next compile and doesn't come from project code.
- Batch logs show Unity licensing-client handshake errors at startup. They're harmless: the runs completed and their results are listed above.

## Open design and tuning notes
- `maxHeightRatio` was raised to 2.2 on 2026-10-20 so tall phones are filled. Lower it in `GameConfig` if the arena feels too tall.
- The text uses uGUI legacy `Text` with the built-in font to avoid importing the TMP essentials. Revisit in Phase 6 for typography polish.
- At runtime the echo starts hidden. In the edit-time scene it sits at a fixed spot so its look can be checked.
- A HUD countdown now backs up the incoming-cue ring.
- Difficulty currently changes only route visibility. The brief's §3.8 warns against "hiding important objects"; the echo, pickups and walls stay fully visible on every difficulty, and only the extra route hint shrinks.
- The route strip shows small notches at sharp corners (no mitre joins). That's cosmetic, for Phase 6.
- Collision fairness: the echo emerges where the run started, so a player who doesn't move for 5 s will be hit (now confirmed by tests). The cue is the warning. Playtesting will show whether that's fair.
- Sparks are guaranteed income as long as you survive. Playtesting should tell whether they create real decisions or need a twist (for example, a lifetime). Brief §3.5 says to start with a simple bonus.
- Audio feedback doesn't exist yet (Phase 5/6). Visual feedback was added in the readability pass.
- Power-up balance (durations, orb frequency, meter cost) is untested by hand. Playtest it, then tune in `GameConfig`.
- When steering to the finger's exact position, the thumb may hide the orb on a phone. If device testing confirms this, add a configurable vertical offset.
- Off-screen pointer positions (only possible with a mouse outside the Game view) still steer toward the clamped edge. Touches are always on-screen.

## External blockers
- Android Build Support module (Unity Hub) is needed for Phase 8 and for any device test.
- AdMob account and app IDs (Phase 7; test IDs are enough until release).
- Google Play Console account, signing key and a physical Android device (Phase 8).

## Next steps
1. Optional manual check: open the Editor, press Play in `Game.unity` (portrait Game view), click PLAY and drag with the mouse to judge the feel. Tune in `GameConfig`.
2. **Playtest the power-ups by hand.** The first run in a fresh profile has none; each finished run unlocks one. Tick `unlockAllPowerUps` on the GameManager to try them all at once. Questions: are they readable, do they create choices around the echo, and are any too strong or too weak?
3. Phase 5: first-run tutorial, best score and settings saved locally (`SaveManager` using PlayerPrefs), a settings panel (music/SFX/haptics), basic collect/death feedback (bursts, flash, sounds), an "echo incoming" HUD cue, and basic difficulty tuning.
