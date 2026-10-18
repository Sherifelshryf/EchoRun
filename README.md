# Echo Run

A one-thumb, portrait, 2D survival arcade game for Android. You steer a glowing orb to collect energy. Five seconds later, your past movement replays as a physical **echo**. The echo can collect purple Resonance sparks for you, but touching it ends the run.

> Status: **Phases 1–3 are complete** (foundation, player movement, echo recording and playback). Pickups, collisions, saving, audio and ads don't exist yet. See `BUILD_STATUS.md`.

## Requirements
- Unity **6000.4.2f1** (Unity 6.4) via Unity Hub.
- To build for Android: the **Android Build Support** module (with OpenJDK and Android SDK & NDK tools), added in Unity Hub ▸ Installs ▸ 6000.4.2f1 ▸ Add modules. It isn't installed on the current dev machine.
- Optional: Python 3 and the .NET SDK for the offline compile check.

## Opening and running
1. Open the `EchoRun` folder in Unity Hub with Unity 6000.4.2f1.
2. On a fresh checkout, or after pulling builder changes, run **Echo Run ▸ Rebuild Game Scene**. It generates `Assets/Scenes/Game.unity`, the prefabs and the placeholder sprites. It also sets portrait orientation and 2D editor mode.
3. Open `Assets/Scenes/Game.unity`.
4. In the Game view, choose a portrait resolution (for example 1080x1920), then press Play and click **PLAY**.

## Controls
- Android: hold and drag a finger, and the orb steers toward it. Lift the finger and the orb stops.
- Editor: hold the left mouse button and drag, with the same behaviour. The Device Simulator's touch also works.
- Movement uses a frame-rate independent ease toward the pointer, capped at a top speed, and is clamped to the arena. Tune `playerMaxSpeed`, `playerFollowSharpness` and `playerRadius` in `GameConfig`.
- A press that **begins** over interactive UI (any raycast-target graphic) never steers. A press that was already held when the run started (the PLAY tap) is ignored until it's released.
- The project uses the **Input System package only** (Player Settings ▸ Active Input Handling = Input System). UI input runs through `InputSystemUIInputModule` with its default UI actions.

## How it's put together
| Area | Owner | Notes |
|---|---|---|
| Run state, score, timer, init order | `GameManager` | `Menu → Playing → GameOver`. `EndRun()` only takes effect once. |
| Arena size and camera framing | `Arena` + `ArenaLayout` | The arena width is fixed at 8 world units. Its height adapts to the aspect ratio (1.2×–1.8× the width), inside the safe area and below the HUD band. |
| Player input and movement | `PlayerController` + `MovementMath` | Polls `Pointer.current` (mouse or primary touch). No physics yet. |
| Echo history | `EchoRecorder` | Plain C# ring buffer of (run time, position). See below. |
| Echo | `EchoPlayback` | On the Echo prefab. Phases: Hidden → Incoming (cue) → Active (dangerous). |
| UI | `HUDController`, `SafeAreaFitter` | uGUI with a Screen Space Overlay canvas, scaled from a 1080×1920 reference. |
| Tuning | `Assets/Settings/GameConfig.asset` | Created once by the builder and never overwritten. |
| Scene generation | `Editor/GameSceneBuilder` | Reproducible. Rebuilding replaces manual scene edits. |
| Layout previews | `Editor/PreviewCapture` | **Echo Run ▸ Capture Layout Previews** writes PNGs to `Logs/Previews/`. |

Future systems are planned in brief §7: echo recording and playback (timestamped ring buffer with interpolation), pickups, saving, audio and an ad adapter. This README will describe each system once it exists.

## How the echo works
- **One clock.** Everything uses the run's elapsed time (`GameManager.ElapsedTime`), not `Time.time`, so restarts and future pauses can't desync it.
- **Fixed per-frame order** in `GameManager.Update`: move the player, advance the clock, record `(time, player position)`, then place the echo. A sample's timestamp always matches its position.
- **Recording.** `EchoRecorder` keeps samples at least `echoSampleInterval` (0.02 s) apart in a fixed-size ring buffer that holds `echoDelay + echoHistoryBufferSeconds` of history. Memory never grows, and the oldest samples are overwritten. Each run records its start position at time 0.
- **Playback.** The echo's position is the recorded path at `now − echoDelay` (5 s). It's found by binary search and linear interpolation between the two neighbouring samples, so it works at any frame rate and with uneven frame times. Requests before the first sample clamp to it, so there's never an empty lookup at startup.
- **Phases.** *Hidden* until `echoCueDuration` (1.5 s) before the delay ends. Then *Incoming*: a ring closes in on the emergence point while a faint ghost fades up; it isn't dangerous. Then *Active*: it replays the path, leaves a trail, and `IsDangerous` is true (collision arrives in Phase 4).
- **Restart** clears the history and hides the echo, and the trail is cleared whenever the echo appears, so nothing streaks or teleports in from an old run.
- Changes to the echo timing in `GameConfig` take effect on the next scene load (the buffer size depends on them).

## Ads
Not implemented yet (Phase 7). The game will compile and run with ads disabled.

## Building for Android
Not possible yet: Android Build Support is missing. Instructions come in Phase 8.

## Verification tools
- `python Tools/compile_check.py` compiles the scripts against Unity's reference DLLs with the .NET SDK. It works while the Editor is open. It isn't a replacement for a Unity compile.
- Batch-mode scene build (Editor closed):
  `"C:\Program Files\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe" -batchmode -nographics -projectPath . -executeMethod EchoRun.EditorTools.GameSceneBuilder.BuildFromCommandLine -logFile Logs/batch_build.log -quit`
- Batch-mode layout previews (Editor closed; graphics needed, so no `-nographics`):
  `"C:\Program Files\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe" -batchmode -projectPath . -executeMethod EchoRun.EditorTools.PreviewCapture.CaptureFromCommandLine -logFile Logs/batch_preview.log -quit`

- Tests (Editor closed; results go to `Logs/*-results.xml`). You can also use Window ▸ General ▸ Test Runner in the Editor.
  `"C:\Program Files\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe" -batchmode -projectPath . -runTests -testPlatform EditMode -testResults Logs/editmode-results.xml -logFile Logs/batch_editmode.log`
  `"C:\Program Files\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe" -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults Logs/playmode-results.xml -logFile Logs/batch_playmode.log`

## Known limitations
- Placeholder art (generated circles and rectangles) and the built-in legacy font.
- No device testing yet.
