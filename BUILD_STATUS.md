# Echo Run — Build Status

**Current phase:** 4 (Pickups and the hybrid mechanic) is **complete in automated testing** (2026-10-19). On branch `phase-1-foundation`: Phase 1 `60dc93b`, Phase 2 `b2234d6`, Phase 3 `eb70339`; the Phase 4 work isn't committed yet. Next is Phase 5 (full game loop and UI).

## Environment (inspected 2026-10-19)
- Unity 6000.4.2f1, created from the URP template (Universal Renderer, URP 17.4). Input System 1.19 with **Input System only** handling. uGUI 2.0, Test Framework 1.6.
- Installed platform modules: **Windows standalone only. Android Build Support is missing.**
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
| 5 | Menu, tutorial, game over, settings, saving, feedback, basic difficulty | Next |
| 6 | Polish: visuals, VFX, audio, readability, tuning | Not started |
| 7 | Ads (AdMob via adapter, disabled mode, test IDs, consent) | Not started |
| 8 | Android release prep | Blocked: Android module missing |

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
- Runtime: `Assets/Scripts/EchoRun.asmdef`, `Assets/Scripts/Core/{GameConfig,ArenaLayout,Arena,GameManager}.cs`, `Assets/Scripts/Player/{MovementMath,PlayerController}.cs` (Phase 2), `Assets/Scripts/Echo/{EchoRecorder,EchoPlayback}.cs` (Phase 3), `Assets/Scripts/Core/CollisionMath.cs` and `Assets/Scripts/Collectibles/{Collectible,CollectibleSpawner}.cs` (Phase 4), `Assets/Scripts/UI/{SafeAreaFitter,HUDController}.cs`
- Editor: `Assets/Scripts/Editor/EchoRun.Editor.asmdef`, `Assets/Scripts/Editor/{GameSceneBuilder,PreviewCapture}.cs`
- Tests: `Assets/Tests/EditMode/{EchoRun.Tests.EditMode.asmdef,ArenaLayoutTests.cs,MovementMathTests.cs,EchoRecorderTests.cs,CollisionMathTests.cs}`, `Assets/Tests/PlayMode/{EchoRun.Tests.PlayMode.asmdef,GameSceneSmokeTests.cs,PlayerMovementTests.cs,EchoPlaybackTests.cs,PickupAndCollisionTests.cs}`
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

**Not checked:** hand-testing movement feel in the Editor Game view, real touch on a device, real device safe areas or notches, and performance.

## Current compile/runtime errors
- None known.
- The first project import in the Editor log shows a transient ShaderGraph package compile error. It resolved in the next compile and doesn't come from project code.
- Batch logs show Unity licensing-client handshake errors at startup. They're harmless: the runs completed and their results are listed above.

## Open design and tuning notes
- On 20:9 phones the arena reaches `maxHeightRatio` 1.8, which leaves empty bands above and below. Decide during playtesting whether to raise it to about 2.0 or keep the arena compact. It's a single `GameConfig` value.
- The text uses uGUI legacy `Text` with the built-in font to avoid importing the TMP essentials. Revisit in Phase 6 for typography polish.
- At runtime the echo starts hidden. In the edit-time scene it sits at a fixed spot so its look can be checked.
- The incoming-cue ring is subtle at mid-cue. Consider a brighter ring and/or a HUD "echo incoming" label in Phase 5/6.
- Collision fairness: the echo emerges where the run started, so a player who doesn't move for 5 s will be hit (now confirmed by tests). The cue is the warning. Playtesting will show whether that's fair.
- Sparks are guaranteed income as long as you survive. Playtesting should tell whether they create real decisions or need a twist (for example, a lifetime). Brief §3.5 says to start with a simple bonus.
- There's no feedback yet when collecting or dying (no burst, flash or sound). That's planned for Phase 5/6.
- When steering to the finger's exact position, the thumb may hide the orb on a phone. If device testing confirms this, add a configurable vertical offset.
- Off-screen pointer positions (only possible with a mouse outside the Game view) still steer toward the clamped edge. Touches are always on-screen.

## External blockers
- Android Build Support module (Unity Hub) is needed for Phase 8 and for any device test.
- AdMob account and app IDs (Phase 7; test IDs are enough until release).
- Google Play Console account, signing key and a physical Android device (Phase 8).

## Next steps
1. Optional manual check: open the Editor, press Play in `Game.unity` (portrait Game view), click PLAY and drag with the mouse to judge the feel. Tune in `GameConfig`.
2. **Strongly recommended before Phase 5:** play a few runs by hand in the Editor (open `Game.unity`, use a portrait Game view, press Play, then PLAY). Phase 4 is the first playable loop, and the brief prioritises "fun, understandable echo gameplay" over everything that follows.
3. Phase 5: first-run tutorial, best score and settings saved locally (`SaveManager` using PlayerPrefs), a settings panel (music/SFX/haptics), basic collect/death feedback (bursts, flash, sounds), an "echo incoming" HUD cue, and basic difficulty tuning.
