# Echo Run

A one-thumb, portrait, 2D survival arcade game for Android. You steer a glowing orb to collect energy. Five seconds later, your past movement replays as a physical **echo**. The echo can collect purple Resonance sparks for you, but touching it ends the run.

> Status: **Phases 1–4, a readability pass and power-ups are complete**: a full, readable run with three difficulties and seven power-ups that unlock one per run. Tutorial, settings, saving of best score and settings, audio and ads don't exist yet. See `BUILD_STATUS.md`.

## Requirements
- Unity **6000.4.2f1** (Unity 6.4) via Unity Hub.
- To build for Android: the **Android Build Support** module (with OpenJDK and Android SDK & NDK tools), added in Unity Hub ▸ Installs ▸ 6000.4.2f1 ▸ Add modules. It is installed on the dev machine.
- **Test APK:** menu **Echo Run ▸ Build Test APK**, or in batch mode (Editor closed):
  `"C:\Program Files\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe" -batchmode -nographics -projectPath . -buildTarget Android -executeMethod EchoRun.EditorTools.AndroidBuild.BuildApkFromCommandLine -logFile Logs/batch_android.log -quit`
  This writes `Builds/EchoRun.apk` (about 24 MB, ARM64, Android 7.1+), signed with Unity's debug key, so it sideloads but can't go on the Play Store. Install it with `adb install -r Builds/EchoRun.apk`, or copy it to the phone and allow installs from unknown sources.
- Optional: Python 3 and the .NET SDK for the offline compile check.

## Opening and running
1. Open the `EchoRun` folder in Unity Hub with Unity 6000.4.2f1.
2. On a fresh checkout, or after pulling builder changes, run **Echo Run ▸ Rebuild Game Scene**. It generates `Assets/Scenes/Game.unity`, the prefabs and the placeholder sprites. It also sets portrait orientation and 2D editor mode.
3. Open `Assets/Scenes/Game.unity`.
4. In the Game view, choose a portrait resolution (for example 1080x1920), then press Play and click **PLAY**.

## Game modes
- **Classic** (portrait): one echo replays your path 5 s late. There are energy cells, sparks the echo collects, power-ups, and three difficulties.
- **Swarm** (landscape, joystick): one orb at a time, worth 1 point each. Every orb adds an echo: after a 1.5 s warning at the run's start point, it appears there and replays your whole run from the beginning, as late as the moment it appeared. Echoes pile up, and touching any of them ends the run ("CAUGHT"). Each echo arrives at least 3 s after the previous one (`swarmEchoMinGap`), so a quick orb streak spreads them along your route instead of bunching them on your tail. Orbs appear at least 4.5 from you and never within 2.5 of the start point. Swarm has its own best score.
- Pick the mode with CLASSIC / SWARM on the menu. The choice is remembered. HOW TO PLAY explains the selected mode.
- **Landscape UI:** in Swarm the HUD bar is drawn 1.5x larger as one row (`HudLayout`). The pause menu, game over, settings, countdown, toast, popups and stick editor also grow in landscape (`LandscapeScale`), because the portrait-sized canvas would otherwise shrink them to about 56%.
- **Swarm extras:** a near miss with an echo scores +1 ("CLOSE!"); quick orb chains build a combo up to x5; and a rare white CLEAR orb removes your oldest echo.

## Controls
- Android: hold and drag a finger, and the orb steers toward it. Lift the finger and the orb stops.
- Editor: hold the left mouse button and drag, with the same behaviour. The Device Simulator's touch also works.
- The orb sits exactly under the pointer with no smoothing lag (`playerFollowSharpness` 0). Its only limit is `playerMaxSpeed` (40 u/s), which normal drags stay under; it turns a new touch far from the orb into a quick dash instead of a teleport, so the echo never jumps. It is clamped to the arena. Setting `playerFollowSharpness` above 0 brings back an eased, laggier follow.
- On phones the game runs at the display's refresh rate (60/90/120 Hz) instead of Android's default 30 fps.
- A press that **begins** over interactive UI (any raycast-target graphic) never steers. A press that was already held when the run started (the PLAY tap) is ignored until it's released.
- **Pause:** the **II** button at the top centre of the HUD (a touch target of about 55 dp), Escape, or the Android back button. The pause menu has RESUME, RESTART and MENU. After RESUME, a big **3-2-1** (`resumeCountdownSeconds`, 3 s) plays over the frozen arena. A finger put down on the arena during the countdown starts steering the moment play continues, without lifting it. Pressing pause or back during the countdown returns to the pause menu.
- **Back button (Android):** closes the panel on top first (stick editor, Settings, Shop, Achievements, How to Play), then pauses or resumes a run. On the game over screen it goes to the menu, and on the main menu it sends the app to the background.
- **Auto-pause:** the run pauses when the app goes to the background, and on phones also when it loses focus (for example, when the notification shade comes down). Coming back shows the pause menu.
- While paused, the run clock, echo, pickups and power-up timers stop, and `Time.timeScale` is 0. Slow Time's 0.5 is restored after the countdown. RESTART and MENU abandon the run: an abandoned run doesn't count toward power-up unlocks.
- **Joystick:** Swarm always uses a floating joystick: it appears where your thumb lands, and the orb moves its way. It is 6.5 mm in radius (by screen DPI). Only a tiny centre spot is still; the middle 20% moves slowly (up to 18% of top speed) for fine control. Full speed comes at 90% of the radius, a response curve (exponent 1.7) gives fine control at small tilts, and light smoothing filters thumb jitter. After the first touch the stick rests faintly where it was used, and a nearby touch reuses that centre. The ring lights up at full speed. See `JoystickMath`. Classic can use it too (Settings ▸ JOYSTICK). The base stays put unless the thumb goes well past the rim. Tune `joystickSpeed` (7), `joystickSmoothing`, `joystickReuseDistance`, `joystickRadiusMillimetres`, `joystickOuterSaturation`, `joystickResponseExponent`, `joystickFollowSlack` and `joystickDeadZone` in `GameConfig`.
- The project uses the **Input System package only** (Player Settings ▸ Active Input Handling = Input System). UI input runs through `InputSystemUIInputModule` with its default UI actions.

## How it's put together
| Area | Owner | Notes |
|---|---|---|
| Run state, score, timer, init order | `GameManager` | `Menu → Playing → GameOver`. `EndRun()` only takes effect once. |
| Arena size and camera framing | `Arena` + `ArenaLayout` | The arena width is fixed at 8 world units. Its height adapts to the aspect ratio (1.2×–2.2× the width, so 20:9 and 21:9 phones are filled), inside the safe area and below the HUD band. |
| Player input and movement | `PlayerController` + `MovementMath` | Polls `Pointer.current` (mouse or primary touch). No physics yet. |
| Echo history | `EchoRecorder` | Plain C# ring buffer of (run time, position). See below. |
| Echo | `EchoPlayback` | On the Echo prefab. Phases: Hidden → Incoming (cue) → Active (dangerous). |
| Echo route line | `EchoRoute` | Mesh strip of the not-yet-replayed path; its visible length depends on difficulty. |
| Feedback | `FeedbackController` | Bursts, score popups, spark ripples and the death flash. Cosmetic only, on unscaled time. |
| Power-up rules | `PowerUpState` (plain C#), owned by `GameManager` | One timed power-up at a time, separate Shield, charge meter, unlock gating. |
| Saved progress | `ProgressStore` | PlayerPrefs: unlocked power-ups, completed runs. |
| Pickups | `Collectible`, `CollectibleSpawner` | Pooled. The spawner decides placement, who can collect, and value. |
| Collision | `CollisionMath` (called by `GameManager`) | Swept circle tests. No physics engine. |
| UI | `HUDController`, `SafeAreaFitter` | uGUI with a Screen Space Overlay canvas, scaled from a 1080×1920 reference in Expand mode: the canvas is never narrower than 1080 units, so menus fit tall phones, and never shorter than 1920, so they don't squash on tablets. |
| Tuning | `Assets/Settings/GameConfig.asset` | Created once by the builder and never overwritten. |
| Scene generation | `Editor/GameSceneBuilder` | Reproducible. Rebuilding replaces manual scene edits. |
| Layout previews | `Editor/PreviewCapture` | **Echo Run ▸ Capture Layout Previews** writes PNGs to `Logs/Previews/`. |

Future systems are planned in brief §7: echo recording and playback (timestamped ring buffer with interpolation), pickups, saving, audio and an ad adapter. This README will describe each system once it exists.

## How the echo works
- **One clock.** Everything uses the run's elapsed time (`GameManager.ElapsedTime`), not `Time.time`, so restarts and pauses can't desync it.
- **Fixed per-frame order** in `GameManager.Update`: move the player, advance the clock, record `(time, player position)`, then place the echo. A sample's timestamp always matches its position.
- **Recording.** `EchoRecorder` keeps samples at least `echoSampleInterval` (0.02 s) apart in a fixed-size ring buffer that holds `echoDelay + echoHistoryBufferSeconds` of history. Memory never grows, and the oldest samples are overwritten. Each run records its start position at time 0.
- **Playback.** The echo's position is the recorded path at `now − echoDelay` (5 s). It's found by binary search and linear interpolation between the two neighbouring samples, so it works at any frame rate and with uneven frame times. Requests before the first sample clamp to it, so there's never an empty lookup at startup.
- **Phases.** *Hidden* until `echoCueDuration` (1.5 s) before the delay ends. Then *Incoming*: a ring closes in on the emergence point while a faint ghost fades up; it isn't dangerous. Then *Active*: it replays the path, leaves a trail, and `IsDangerous` is true (collision arrives in Phase 4).
- **Restart** clears the history and hides the echo, and the trail is cleared whenever the echo appears, so nothing streaks or teleports in from an old run.
- Changes to the echo timing in `GameConfig` take effect on the next scene load (the buffer size depends on them).

## Scoring, pickups and collision
- **Energy cell** (gold hexagon): only the **player** collects it, for `energyCellScore` (10). Up to `maxEnergyCells` (3) are active at once, one every `energyCellSpawnInterval` (1.5 s) while below the cap. A spawn spot must be at least the cell radius + 0.35 from the walls, 1.8 from the player, 1.5 from the visible echo and 1.0 from other pickups. If no valid spot is found after 16 tries, it waits until the next frame.
- **Resonance spark** (pink four-point star): only the **active echo** collects it, for `resonanceSparkScore` (25). It's placed on a point of the player's *recorded path* that the player left at least `sparkMinPathAge` (1 s) ago and that the echo will reach no sooner than `sparkMinLeadTime` (1.5 s) from now. It must also be 1.2 from the player and the echo. Because the echo replays exactly that path, it always reaches the spark; sparks also preview the echo's route.
- Each pickup pays out **once**: `Collectible.TryCollect()` only succeeds while it's active. Score changes only while playing.
- **Echo collision**: when the echo is active, the run ends if the player and echo centres come within `2 × playerRadius − echoHitForgiveness` (0.47) of each other at the *same moment* within the frame. `EndRun()` only takes effect once.
- **Why no Physics2D:** collisions are swept geometry tests run by `GameManager` at a fixed point in the frame. That makes them deterministic and testable, independent of the physics clock and immune to fast-movement tunnelling. There are no Rigidbody2D, Collider2D or layer-matrix settings to maintain. `GameManager.EchoCollisionEnabled` (Inspector: "echo Collision Enabled") can switch collisions off to observe the echo while playtesting.
- **Game over** freezes the run (timer, score, echo, spawner) and shows RUN OVER with the score, RESTART and MENU. Restart clears the pickups, history and echo.

## Difficulty and the route line
The part of your recorded path the echo hasn't replayed yet is drawn as a glowing line: violet where the echo is, cyan where you are. The echo erases it as it goes. Difficulty sets how much of it you see:

| Difficulty | Route shown |
|---|---|
| EASY | The whole route (from the echo to you) |
| NORMAL | 2.5 s ahead of the echo, fading out |
| HARD | 1 s ahead of the echo, fading out |

Choose on the main menu; the choice applies from the next run. Presets are in `GameConfig.difficulties` (name, `routeVisibleSeconds`, menu hint). The echo, pickups and walls are always fully visible.

## Power-ups
Designed with the developer in an interview (2026-10-19). All values live in `GameConfig` (Power-ups section).

| Power-up | Effect | Duration | Source |
|---|---|---|---|
| SHIELD | Absorbs one echo hit, followed by 1.2 s of invulnerability to escape. Holds at most one charge | until hit | Charge meter: 8 energy cells (×1.4 Normal, ×1.8 Hard) |
| ECHO FREEZE | The echo stops; afterwards it replays 1.5× faster until it is back to 5 s behind. It never jumps, and it never falls more than 4 s extra behind | 2.5 s | Arena orb |
| GHOST ECHO | The echo is translucent and harmless | 3 s | Arena orb |
| MAGNET | Energy cells within 3.5 units drift to you | 5 s | Arena orb |
| SCORE x2 | All points doubled (popups show the doubled value) | 6 s | Arena orb |
| ECHO ALLY | The echo (tinted green) also collects energy cells ("ECHO +10") | 5 s | Arena orb |
| SLOW TIME | Everything, including the echo, runs at half speed (`Time.timeScale`, always restored) | 3 s | Arena orb |

- **The echo's look shows what it can do** (playtest request, 2026-10-19). A violet ring means "can hurt you":

  | Echo state | Look | Label under the echo |
  |---|---|---|
  | Normal | Violet ring, flickering violet core and glow | "ECHO = YOU, 5 s AGO" (first 3.5 s only) |
  | Ghost | **Pale grey-white ring, faint core, no glow, no flicker.** Flashes back to violet for the last 0.75 s | HARMLESS |
  | Frozen | Violet ring (still dangerous), icy core and glow, no flicker | FROZEN |
  | Ally | Violet ring (still dangerous), gold (energy) core and glow | COLLECTING ENERGY |

  Each change of look also fires a ring burst in the new colour. The colours are `echoGhostColor`, `echoFrozenColor` and `energyCellColor`, plus `ghostEndWarningSeconds`, in `GameConfig`.
- **One timed power-up at a time:** a new one replaces the active one. The Shield is separate and coexists with them.
- **Arena orbs** are diamond-shaped, so they can't be mistaken for the round echo or player. The first appears about 7 s into a run, then roughly every 12 s (±20%) on Easy. They're rarer on harder difficulties (`powerUpRarity` 1 / 1.4 / 1.8). Each orb lasts 7 s, blinks for its last 1.5 s, carries a floating name label, and is collected by the player only.
- **Charge meter:** filled only by energy cells. It pauses ("SHIELD READY") while a shield is held, and is hidden until the Shield is unlocked.
- **Gradual introduction:** the first run has no power-ups. Each finished run unlocks the next one, in `powerUpUnlockOrder` (Shield, Freeze, Ghost, Magnet, x2, Ally, Slow), and the game-over screen announces it. Progress is saved in PlayerPrefs.
- **HUD:** row 2 shows the shield meter (left) and the active power-up with a draining bar (right). Durations are real seconds, unaffected by Slow Time.
- **Ads:** no link to power-ups. To be decided in Phase 7.
- **Debug toggles on the GameManager:** `unlockAllPowerUps`, `powerUpsEnabled`, `echoCollisionEnabled`. To replay the gradual introduction, clear progress (PlayerPrefs keys `echorun.powerups.unlocked` and `echorun.runs.completed`).

## Look and feel
- **Fonts:** EchoRun Display (Bold/Black, a renamed Orbitron derivative) and Exo 2 (Medium/Bold), both SIL OFL 1.1. See `Assets/Art/Fonts/*-OFL.txt`.
- **UI:** neon outline buttons (`NeonButtonFx`), glass panels and HUD bar, panel fade-ins (`PanelIntro`), the menu demo (`MenuDemo`) and a HOW TO PLAY panel. It is all generated by `GameSceneBuilder.UI.cs`.
- **Glow:** URP bloom and vignette in the `PostFX` volume (`Assets/Settings/EchoRunPostFX.asset`, values set by the builder). The UI canvas is Screen Space Overlay, so bloom only affects the world.
- **Reactive background:** `ArenaAmbience`. Glow, grid brightness and pulse speed rise over 90 s of survival. Ripples mark the echo's arrival and a death.
- **Feedback:** sparkle particles, camera shake on death and shield break, a death slow motion (`GameManager`), score tick-up and count-up, a gold "NEW BEST!" moment the instant a run passes your previous best, and a NEW BEST badge on game over.
- **App icon and start-up:** the builder draws the icon in code (`GameSceneBuilder.Icon.cs`, files in `Assets/Art/Icon`), including Android adaptive layers. The Unity splash is off, so the game opens straight into its menu. Android vibration goes through `Haptics`, which follows the Vibration setting.

## Sound and settings
- **Audio** is original and synthesized by `python Tools/generate_audio.py`, which needs numpy and scipy. Rerun it after changing a sound, then rebuild the scene. Effect names match the `Sfx` enum, and music layers match `MusicLayer`.
- **`AudioManager`** plays the effects and mixes the four synthwave stems by run intensity. It muffles music while paused and bends the pitch during slow motion.
- **Settings** (gear on the menu, SETTINGS in the pause menu):
  - GENERAL: Sound and Music volume, Vibration, Glow, SHOW FPS.
  - CONTROLS: FIXED STICK (with MOVE to place it on the arena, separately for Classic and Swarm), STICK SIZE (50–200%), SPEED (70–140%), RESPONSE (gentle–snappy) and, in Classic only, JOYSTICK (Swarm always uses the stick, so the switch is hidden there). They're saved in PlayerPrefs through `SettingsStore`.

## Coins, shop and achievements
- Every finished run pays coins: Classic score ÷ 20, Swarm score × 1. The total shows on the menu, and the run's coins on game over.
- **SHOP** (bag button on the menu): orb colours, trails, orb shapes and arena themes. Tap an owned item to equip it, or an affordable one to buy and equip it. Four looks can only be earned through achievements.
- **ACHIEVEMENTS** (trophy button): 17 goals across both modes, with progress bars. Earning one shows a toast and gives coins, and sometimes an exclusive look.
- Data lives in `CosmeticCatalog`, `AchievementCatalog`, `ProfileStore` (one JSON PlayerPrefs entry) and `Progression`.

## Ads
Not implemented yet (Phase 7). The game will compile and run with ads disabled.

## Building for Android
Not possible yet: Android Build Support is missing. Instructions come in Phase 8.

## Verification tools
- `python Tools/compile_check.py` compiles the scripts against Unity's reference DLLs with the .NET SDK. It works while the Editor is open. It isn't a replacement for a Unity compile.
- Batch-mode scene build (Editor closed):
  `"C:\Program Files\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe" -batchmode -nographics -projectPath . -executeMethod EchoRun.EditorTools.GameSceneBuilder.BuildFromCommandLine -logFile Logs/batch_build.log -quit`
- Scripted-run screenshots: the PlayMode suite's `RunCaptureTests` saves 10 real gameplay frames to `Logs/Previews/Run/`.
- Batch-mode layout previews (Editor closed; graphics needed, so no `-nographics`):
  `"C:\Program Files\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe" -batchmode -projectPath . -executeMethod EchoRun.EditorTools.PreviewCapture.CaptureFromCommandLine -logFile Logs/batch_preview.log -quit`

- Tests (Editor closed; results go to `Logs/*-results.xml`). You can also use Window ▸ General ▸ Test Runner in the Editor.
  `"C:\Program Files\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults Logs/editmode-results.xml -logFile Logs/batch_editmode.log`
  `"C:\Program Files\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe" -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults Logs/playmode-results.xml -logFile Logs/batch_playmode.log`

## Known limitations
- Placeholder art (generated circles and rectangles) and the built-in legacy font.
- No device testing yet.
