# Echo Run

A one-thumb 2D survival arcade game for Android, made in Unity. You steer a glowing orb to collect energy. Five seconds later, your past movement replays as a physical **echo**. The echo can collect purple Resonance sparks for you, but touching it ends the run.

**Status: in development.** Both game modes are playable, with power-ups, audio, settings, saved progress, coins, a shop and achievements. A debug-signed test APK builds and has been tried on a phone. Ads, a guided first-run tutorial and Play Store release prep are not done yet. See [BUILD_STATUS.md](BUILD_STATUS.md) for the detailed development log.

## Features

- **Classic mode** (portrait): one echo replays your path 5 seconds late. Collect energy cells, let the echo collect sparks, and avoid touching it.
- **Swarm mode** (landscape, joystick): every orb you collect adds another echo that replays your whole run. Echoes pile up until one catches you.
- Three difficulties (EASY, NORMAL, HARD) that change how much of the echo's upcoming route you can see.
- Seven power-ups that unlock one per finished run.
- Original synthesized sound effects and adaptive synthwave music.
- Settings for volume, vibration, glow, FPS readout and joystick feel.
- Coins, a cosmetics shop and 17 achievements.
- Best scores per difficulty and for Swarm, saved on the device.
- Pause menu with a 3-2-1 resume countdown, auto-pause when the app goes to the background, and Android back button support.
- EditMode and PlayMode test suites.

## Tech stack

- Unity **6000.4.2f1** (Unity 6.4), C#
- Universal Render Pipeline 17.4 (2D, with bloom and vignette post-processing)
- Input System 1.19 (Input System only; no legacy input)
- uGUI, built entirely from code by an editor script
- Unity Test Framework (EditMode and PlayMode tests)
- Python 3 tools: `Tools/generate_audio.py` (numpy, scipy) and `Tools/compile_check.py` (needs the .NET SDK)

## Getting started

### Requirements

- Unity **6000.4.2f1**, installed through Unity Hub.
- To build for Android: the **Android Build Support** module (with OpenJDK and the Android SDK and NDK tools). Add it in Unity Hub under Installs, 6000.4.2f1, Add modules.
- Optional: Python 3 and the .NET SDK for the offline compile check, and numpy and scipy to regenerate audio.

### Open and play in the Editor

1. Open the `EchoRun` folder in Unity Hub with Unity 6000.4.2f1.
2. On a fresh checkout, or after pulling changes to the scene builder, run the menu **Echo Run > Rebuild Game Scene**. It generates `Assets/Scenes/Game.unity`, the prefabs and the placeholder sprites. It also sets portrait orientation and 2D editor mode.
3. Open `Assets/Scenes/Game.unity`.
4. In the Game view, choose a portrait resolution (for example 1080x1920), press Play, then click **PLAY**.

### Build a test APK

Use the menu **Echo Run > Build Test APK**, or run Unity in batch mode with the Editor closed. On Windows, for example:

```
"C:\Program Files\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe" -batchmode -nographics -projectPath . -buildTarget Android -executeMethod EchoRun.EditorTools.AndroidBuild.BuildApkFromCommandLine -logFile Logs/batch_android.log -quit
```

This writes `Builds/EchoRun.apk` (ARM64, Android 7.1+). It is signed with Unity's debug key, so it can be sideloaded but not uploaded to the Play Store. Install it with `adb install -r Builds/EchoRun.apk`, or copy it to the phone and allow installs from unknown sources.

A prebuilt test APK is also kept in `Releases/EchoRun.apk`.

## Game modes

- **Classic** (portrait): one echo replays your path 5 s late. There are energy cells, sparks that the echo collects, power-ups and three difficulties.
- **Swarm** (landscape, joystick): one orb at a time, worth 1 point each. Every orb adds an echo. After a 1.5 s warning at the run's start point, the new echo appears there and replays your whole run from the beginning. Echoes pile up, and touching any of them ends the run ("CAUGHT").
  - Each echo arrives at least 3 s after the previous one (`swarmEchoMinGap`), so a quick orb streak spreads echoes along your route instead of bunching them on your tail.
  - Orbs appear at least 4.5 units from you and never within 2.5 units of the start point.
  - A near miss with an echo scores +1 ("CLOSE!"). Quick orb chains build a combo up to x5. A rare white CLEAR orb removes your oldest echo.
  - Swarm has its own best score.
- Pick the mode with CLASSIC / SWARM on the menu. The choice is remembered. HOW TO PLAY explains the selected mode.
- **Landscape UI:** in Swarm the HUD bar is drawn 1.5x larger as one row (`HudLayout`). Menus, popups and the stick editor also grow in landscape (`LandscapeScale`), because the portrait-sized canvas would otherwise shrink them to about 56%.

## Controls

- **Android:** hold and drag a finger, and the orb steers toward it. Lift the finger and the orb stops.
- **Editor:** hold the left mouse button and drag. The Device Simulator's touch also works.
- The orb sits exactly under the pointer with no smoothing lag (`playerFollowSharpness` 0). Its only limit is `playerMaxSpeed` (40 units/s). A new touch far from the orb becomes a quick dash instead of a teleport, so the echo never jumps. Setting `playerFollowSharpness` above 0 brings back an eased follow.
- On phones the game runs at the display's refresh rate (60/90/120 Hz) instead of Android's default 30 fps.
- A press that begins over interactive UI never steers. A press that was already held when the run started (the PLAY tap) is ignored until it is released.
- **Joystick:** Swarm always uses a floating joystick that appears where your thumb lands. Classic can use it too (Settings > JOYSTICK).
  - Radius 6.5 mm (by screen DPI). Only a tiny centre spot is still; the middle 20% moves slowly for fine control, and full speed comes at 90% of the radius.
  - A response curve (exponent 1.7) and light smoothing make small tilts precise and filter thumb jitter.
  - After the first touch the stick rests faintly where it was used, and a nearby touch reuses that centre.
  - Tuning values are in `GameConfig` (`joystickSpeed`, `joystickSmoothing`, `joystickReuseDistance`, `joystickRadiusMillimetres`, `joystickOuterSaturation`, `joystickResponseExponent`, `joystickFollowSlack`, `joystickDeadZone`). The maths is in `JoystickMath`.
- **Pause:** the **II** button at the top centre of the HUD, Escape, or the Android back button. The pause menu has RESUME, RESTART and MENU. After RESUME, a 3-2-1 countdown plays over the frozen arena. A finger put down during the countdown starts steering as soon as play continues.
- **Back button (Android):** closes the top panel first (stick editor, Settings, Shop, Achievements, How to Play), then pauses or resumes a run. On the game over screen it goes to the menu. On the main menu it sends the app to the background.
- **Auto-pause:** the run pauses when the app goes to the background, and on phones also when it loses focus (for example, when the notification shade comes down).
- While paused, the run clock, echo, pickups and power-up timers stop. RESTART and MENU abandon the run, and an abandoned run doesn't count toward power-up unlocks.

## How the echo works

- **One clock.** Everything uses the run's elapsed time (`GameManager.ElapsedTime`), not `Time.time`, so restarts and pauses can't desync it.
- **Fixed per-frame order** in `GameManager.Update`: move the player, advance the clock, record `(time, player position)`, then place the echo.
- **Recording.** `EchoRecorder` keeps samples at least `echoSampleInterval` (0.01 s) apart in a fixed-size ring buffer that holds `echoDelay + echoHistoryBufferSeconds` of history. Memory never grows.
- **Playback.** The echo's position is the recorded path at `now - echoDelay` (5 s), found by binary search and linear interpolation. It works at any frame rate and with uneven frame times.
- **Phases.** *Hidden* until 1.5 s before the delay ends. Then *Incoming*: a ring closes in on the emergence point while a faint ghost fades up; it isn't dangerous yet. Then *Active*: it replays the path, leaves a trail and can end the run.
- **Restart** clears the history and hides the echo, so nothing streaks or teleports in from an old run.
- Changes to echo timing in `GameConfig` take effect on the next scene load, because the buffer size depends on them.

## Scoring, pickups and collision

- **Energy cell** (gold hexagon): only the player collects it, for 10 points. Up to 3 are active at once, one every 1.5 s while below the cap. Spawn spots keep a distance from walls, the player, the visible echo and other pickups.
- **Resonance spark** (pink four-point star): only the active echo collects it, for 25 points. It is placed on a point of your recorded path that the echo will reach no sooner than 1.5 s from now, so the echo always reaches it. Sparks also preview the echo's route.
- Each pickup pays out once, and score only changes while playing.
- **Echo collision:** the run ends if the player and echo centres come within `2 x playerRadius - echoHitForgiveness` (0.47 units) of each other at the same moment within the frame.
- **No Physics2D.** Collisions are swept geometry tests run by `GameManager` at a fixed point in the frame. This keeps them deterministic, testable and free of fast-movement tunnelling. `GameManager.EchoCollisionEnabled` can switch collisions off for playtesting.
- **Game over** freezes the run and shows the score with RESTART and MENU.

## Difficulty and the route line

The part of your recorded path that the echo hasn't replayed yet is drawn as a glowing line: violet where the echo is, cyan where you are. Difficulty sets how much of it you see:

| Difficulty | Route shown |
|---|---|
| EASY | The whole route, from the echo to you |
| NORMAL | 2.5 s ahead of the echo, fading out |
| HARD | 1 s ahead of the echo, fading out |

Power-up orbs are also rarer on harder difficulties. Choose on the main menu; the choice applies from the next run. The echo, pickups and walls are always fully visible. Presets are in `GameConfig.difficulties`.

## Power-ups

All values live in `GameConfig` (Power-ups section).

| Power-up | Effect | Duration | Source |
|---|---|---|---|
| SHIELD | Absorbs one echo hit, then 1.2 s of invulnerability. Holds at most one charge | Until hit | Charge meter: 8 energy cells (x1.4 Normal, x1.8 Hard) |
| ECHO FREEZE | The echo stops, then replays 1.5x faster until it is back to 5 s behind | 2.5 s | Arena orb |
| GHOST ECHO | The echo is translucent and harmless | 3 s | Arena orb |
| MAGNET | Energy cells within 3.5 units drift to you | 5 s | Arena orb |
| SCORE x2 | All points doubled | 6 s | Arena orb |
| ECHO ALLY | The echo also collects energy cells | 5 s | Arena orb |
| SLOW TIME | Everything, including the echo, runs at half speed | 3 s | Arena orb |

- Only one timed power-up is active at a time; a new one replaces it. The Shield is separate and works alongside them.
- The echo's look shows what it can do. A violet ring always means it can hurt you. Ghost turns it pale grey-white (and flashes back to violet for the last 0.75 s), Freeze gives it an icy core, and Ally gives it a gold core. A short label under the echo names the state.
- Arena orbs are diamond-shaped, so they can't be mistaken for the round echo or player. Each lasts 7 s and blinks before it disappears.
- **Gradual introduction:** the first run has no power-ups. Each finished run unlocks the next one (Shield, Freeze, Ghost, Magnet, x2, Ally, Slow), and the game over screen announces it.
- **Debug toggles on the GameManager:** `unlockAllPowerUps`, `powerUpsEnabled`, `echoCollisionEnabled`. To replay the gradual introduction, clear the PlayerPrefs keys `echorun.powerups.unlocked` and `echorun.runs.completed`.

## Look and sound

- **Fonts:** EchoRun Display (a renamed Orbitron derivative) and Exo 2, both under the SIL Open Font License 1.1. See `Assets/Art/Fonts/*-OFL.txt`.
- **UI:** neon outline buttons, glass panels, panel fade-ins, an animated menu demo and a HOW TO PLAY panel. All of it is generated by `GameSceneBuilder.UI.cs`.
- **Glow:** URP bloom and vignette in the `PostFX` volume. The UI canvas is Screen Space Overlay, so bloom only affects the game world.
- **Reactive background** (`ArenaAmbience`): glow, grid brightness and pulse speed rise over 90 s of survival.
- **Feedback:** particles, camera shake on death and shield break, slow motion on death, score count-up, a "NEW BEST!" moment the instant a run passes your best, and Android vibration through `Haptics`.
- **App icon:** drawn in code by `GameSceneBuilder.Icon.cs`, including Android adaptive icon layers. The Unity splash screen is off.
- **Audio** is original and synthesized by `python Tools/generate_audio.py` (needs numpy and scipy). It writes 18 effects and 4 music stems. Rerun it after changing a sound, then rebuild the scene.
- **`AudioManager`** plays the effects and mixes the four synthwave stems by run intensity. It muffles the music while paused and bends the pitch during slow motion.

## Settings

Open Settings from the gear on the menu or SETTINGS in the pause menu. Values are saved in PlayerPrefs through `SettingsStore`.

- **General:** Sound and Music volume, Vibration, Glow, SHOW FPS.
- **Controls:** FIXED STICK (with MOVE to place it, separately for Classic and Swarm), STICK SIZE (50-200%), SPEED (70-140%), RESPONSE (gentle to snappy) and, in Classic only, JOYSTICK.

## Coins, shop and achievements

- Every finished run pays coins: Classic score divided by 20, Swarm score x1.
- **SHOP:** orb colours, trails, orb shapes and arena themes. Four looks can only be earned through achievements.
- **ACHIEVEMENTS:** 17 goals across both modes, with progress bars. Earning one shows a toast and pays coins.
- Data lives in `CosmeticCatalog`, `AchievementCatalog`, `ProfileStore` (one JSON PlayerPrefs entry) and `Progression`.

## Project structure

| Area | Main classes | Notes |
|---|---|---|
| Run state, score, timer | `GameManager` | `Menu -> Playing -> GameOver`. `EndRun()` only takes effect once. |
| Arena and camera | `Arena`, `ArenaLayout` | Arena width is fixed at 8 units; height adapts to the aspect ratio and safe area. |
| Player | `PlayerController`, `MovementMath`, `JoystickMath` | Polls `Pointer.current` (mouse or primary touch). |
| Echo | `EchoRecorder`, `EchoPlayback`, `EchoRoute` | Ring buffer, delayed playback and the route line. |
| Swarm mode | `SwarmMode` | Multiple echoes, combos, near misses, CLEAR orbs. |
| Pickups | `Collectible`, `CollectibleSpawner` | Pooled. The spawner decides placement, who can collect and value. |
| Collision | `CollisionMath` | Swept circle tests, no physics engine. |
| Power-ups | `PowerUpState`, `PowerUpTypes` | Timed power-up, Shield, charge meter, unlock order. |
| Saving | `ProgressStore`, `SettingsStore`, `ProfileStore` | PlayerPrefs. |
| Audio | `AudioManager` | Effects pool and layered music. |
| UI | `HUDController`, `SettingsController`, `ShopController`, `AchievementsController` and others in `Assets/Scripts/UI` | uGUI, Screen Space Overlay, 1080x1920 reference in Expand mode. |
| Tuning | `Assets/Settings/GameConfig.asset` | Created once by the builder and never overwritten. |
| Scene generation | `Editor/GameSceneBuilder` | Reproducible. Rebuilding replaces manual scene edits. |
| Android build | `Editor/AndroidBuild` | Debug-signed test APK. |
| Layout previews | `Editor/PreviewCapture` | **Echo Run > Capture Layout Previews** writes PNGs to `Logs/Previews/`. |

## Testing and tools

Tests live in `Assets/Tests/EditMode` and `Assets/Tests/PlayMode`. Run them in the Editor with Window > General > Test Runner, or in batch mode with the Editor closed (results go to `Logs/*-results.xml`):

```
"C:\Program Files\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults Logs/editmode-results.xml -logFile Logs/batch_editmode.log
"C:\Program Files\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe" -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults Logs/playmode-results.xml -logFile Logs/batch_playmode.log
```

Other tools:

- `python Tools/compile_check.py` compiles the scripts against Unity's reference DLLs with the .NET SDK. It works while the Editor is open, but it doesn't replace a real Unity compile.
- Batch-mode scene build (Editor closed):
  `"C:\Program Files\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe" -batchmode -nographics -projectPath . -executeMethod EchoRun.EditorTools.GameSceneBuilder.BuildFromCommandLine -logFile Logs/batch_build.log -quit`
- Batch-mode layout previews (Editor closed; needs graphics, so no `-nographics`):
  `"C:\Program Files\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe" -batchmode -projectPath . -executeMethod EchoRun.EditorTools.PreviewCapture.CaptureFromCommandLine -logFile Logs/batch_preview.log -quit`
- The PlayMode test `RunCaptureTests` saves 10 real gameplay frames to `Logs/Previews/Run/`.

The Windows paths above are examples. Use the path to your own Unity 6000.4.2f1 install.

## Status

Done:

- Classic and Swarm modes, difficulties, power-ups, pause and auto-pause
- Audio, settings, saved best scores and progress
- Coins, shop and achievements
- Landscape UI for Swarm, visual polish and a debug test APK

Not done yet:

- Ads (planned: AdMob behind an adapter, with a disabled mode)
- A guided first-run tutorial (there is a HOW TO PLAY panel)
- Play Store release prep: the Android application ID is still the Unity template's, and there is no release signing key yet
- Power-up balance and general tuning still need more hand playtesting

## License

MIT, Sherif Mohamed Samir. See [LICENSE](LICENSE).
