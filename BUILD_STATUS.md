# Echo Run — Build Status

**Current phase:** 2 (Player movement) is **complete in automated testing** (2026-10-19). Phase 1 is committed as `60dc93b` on branch `phase-1-foundation`; the Phase 2 work isn't committed yet. Next is Phase 3 (echo recording and playback).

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
| 3 | Timestamped echo recorder (bounded), delayed interpolated playback, reset | Next |
| 4 | Energy cells, Resonance sparks (echo-only), player/echo collision, one-time game over | Not started |
| 5 | Menu, tutorial, game over, settings, saving, feedback, basic difficulty | Not started |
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

## Files created or changed
- Docs: `CLAUDE.md`, `README.md`, `BUILD_STATUS.md`, `TEST_PLAN.md`
- Tools: `Tools/compile_check.py`
- Runtime: `Assets/Scripts/EchoRun.asmdef`, `Assets/Scripts/Core/{GameConfig,ArenaLayout,Arena,GameManager}.cs`, `Assets/Scripts/Player/{MovementMath,PlayerController}.cs` (Phase 2), `Assets/Scripts/UI/{SafeAreaFitter,HUDController}.cs`
- Editor: `Assets/Scripts/Editor/EchoRun.Editor.asmdef`, `Assets/Scripts/Editor/{GameSceneBuilder,PreviewCapture}.cs`
- Tests: `Assets/Tests/EditMode/{EchoRun.Tests.EditMode.asmdef,ArenaLayoutTests.cs,MovementMathTests.cs}`, `Assets/Tests/PlayMode/{EchoRun.Tests.PlayMode.asmdef,GameSceneSmokeTests.cs,PlayerMovementTests.cs}`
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

**Not checked:** hand-testing movement feel in the Editor Game view, real touch on a device, real device safe areas or notches, and performance.

## Current compile/runtime errors
- None known.
- The first project import in the Editor log shows a transient ShaderGraph package compile error. It resolved in the next compile and doesn't come from project code.
- Batch logs show Unity licensing-client handshake errors at startup. They're harmless: the runs completed and their results are listed above.

## Open design and tuning notes
- On 20:9 phones the arena reaches `maxHeightRatio` 1.8, which leaves empty bands above and below. Decide during playtesting whether to raise it to about 2.0 or keep the arena compact. It's a single `GameConfig` value.
- The text uses uGUI legacy `Text` with the built-in font to avoid importing the TMP essentials. Revisit in Phase 6 for typography polish.
- The echo placeholder sits at a fixed spot until Phase 3 adds playback.
- When steering to the finger's exact position, the thumb may hide the orb on a phone. If device testing confirms this, add a configurable vertical offset.
- Off-screen pointer positions (only possible with a mouse outside the Game view) still steer toward the clamped edge. Touches are always on-screen.

## External blockers
- Android Build Support module (Unity Hub) is needed for Phase 8 and for any device test.
- AdMob account and app IDs (Phase 7; test IDs are enough until release).
- Google Play Console account, signing key and a physical Android device (Phase 8).

## Next steps
1. Optional manual check: open the Editor, press Play in `Game.unity` (portrait Game view), click PLAY and drag with the mouse to judge the feel. Tune in `GameConfig`.
2. Phase 3: `EchoRecorder`, a fixed-capacity ring buffer of (time, position) samples at a configurable sampling interval, sized for the delay plus a buffer. `EchoPlayback` interpolates the position at `now - delay` (5 s), with an activation cue before it appears. Reset both on restart.
3. Phase 3 tests: EditMode tests for buffer bounds, interpolation, startup and frame-rate variance; a PlayMode test that the echo retraces a driven path at the delay.
