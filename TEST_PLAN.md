# Echo Run — Test Plan

Status values: `Not run`, `Passed`, `Failed`. A test is only marked `Passed` after it has actually been run; the notes say how.

## Build and tooling checks
| Check | Status | Date | Notes |
|---|---|---|---|
| Offline compile check (`python Tools/compile_check.py`): runtime, player approximation, editor, tests | Passed | 2026-10-19 | 0 errors, 0 warnings. Roslyn against Unity 6000.4.2f1 reference DLLs. Not a Unity compile. A deliberately broken file was detected correctly. |
| Unity compiles the scripts with no console errors | Passed | 2026-10-19 | Unity 6000.4.2f1 batch mode. No `error CS` in `Logs/batch_build.log`, `batch_editmode.log` or `batch_playmode.log`. |
| `GameSceneBuilder` builds Game.unity without exceptions | Passed | 2026-10-19 | Exit code 0. **The first run saved `GameManager.config` as null** (stale reference after `NewScene`). Fixed, and the builder now validates every serialized reference before saving. On the second run all references were assigned. |
| Game.unity opens without errors and shows the arena, player, echo placeholder and menu (Phase 1 gate) | Passed | 2026-10-19 | PlayMode smoke tests load the scene with no logged errors or warnings, and the previews show correct rendering. Not checked in the interactive Editor Game view. |
| Layout previews look correct at 16:9, 20:9 and 16:10 | Passed | 2026-10-19 | `PreviewCapture`: 1080x1920, 1080x2400, 1440x3200, 1200x1920, menu and play states, inspected visually. The first capture showed square orbs, a capture-tool warm-up artifact that is now fixed. Note: on 20:9 the arena reaches its 1.8× height cap, which leaves empty bands above and below it (tuning question). |
| EditMode tests: `ArenaLayoutTests` (10 cases) | Passed | 2026-10-19 | 10/10. Width fixed, height clamped, arena inside the usable viewport, safe-area inset respected, centred on origin. |
| EditMode tests: `MovementMathTests` (9 cases) | Passed | 2026-10-20 | 9/9. Speed cap, no overshoot, zero/negative dt, same result at 30 and 144 fps. The first run failed because of a test bug (0.25 s isn't a whole number of 30 fps frames); fixed by using frame-aligned durations. |
| Input latency and display fit (2026-10-20 request) | Passed | 2026-10-20 | Unity batch mode: rebuild OK, EditMode 51/51, PlayMode 34/34. New `MovementMathTests`: with sharpness 0 the orb reaches a nearby target in one frame at 30/60/120 fps, and the speed cap still holds. Previews at 1080x1920, 1080x2400, 1440x3200 and 1200x1920, plus `Run/00_menu_easy.png`, reviewed by eye: the menu stays inside the arena frame, tall phones are filled, and the menu shows no live orb. **Not yet felt by hand, and the refresh-rate frame cap only takes effect on a phone.** |
| PlayMode tests: `GameSceneSmokeTests` (3) | Passed | 2026-10-19 | 3/3. Starts in Menu with HUD hidden; PLAY starts the run and the timer advances; `EndRun` takes effect once and freezes the timer; restart resets time and score. |
| EditMode tests: `EchoRecorderTests` (10 cases) | Passed | 2026-10-19 | 10/10. Interpolation by timestamp (including uneven spacing), clamping at the ends, rejecting non-increasing or too-frequent samples, a bounded buffer over ~55 min that still covers the delay, playback error < 0.02 at 20/30/60/144 fps with ±30% jitter, and Clear() for a new run. Passed on the first run. |
| PlayMode tests: `EchoPlaybackTests` (3, real 5 s delay) | Passed | 2026-10-19 | 3/3 on the first run. Phases Hidden → Incoming → Active exactly at the configured times; the echo retraces a path with turns, with max error **0.066** against a bound of 0.16 over 12,157 frames and no step faster than the player can move; restart clears history and the echo emerges at the new start. |
| Layout previews: echo "incoming" cue and active echo | Passed | 2026-10-19 | `1200x1920_echo_incoming.png` (ring plus faint ghost) and `_echo_active.png`, inspected. The trail can't be captured in a single still frame. |
| EditMode tests: `CollisionMathTests` (7) | Passed | 2026-10-19 | 7/7. Fast movement doesn't tunnel through a target; paths that cross at *different* times don't collide; forgiveness makes grazes safe. |
| PlayMode tests: `PickupAndCollisionTests` (6) | Passed | 2026-10-19 | 6/6 on the first run (~44 s). See the individual tests below. |
| Layout previews: pickups and game over | Passed | 2026-10-19 | `1200x1920_pickups.png` (cyan player, violet echo, gold hex cell, pink star spark: distinct shape and colour) and `_gameover.png`. The spark star was made chunkier after the first capture. |
| EditMode tests: `EchoRouteTests` (6) | Passed | 2026-10-19 | Route window for Easy, Normal and Hard, before and after the echo appears, and never before the oldest sample. |
| PlayMode tests: `ReadabilityTests` (5) | Passed | 2026-10-19 | The Easy route runs from the echo to the player and the echo eats it; Hard shows exactly 1 s ahead and hides the part near the player; difficulty can't change mid-run; menu buttons select and persist; countdown 3→1, "AVOID YOUR ECHO" and the echo label appear and disappear on time; "+10" and "ECHO +25" popups appear. |
| PlayMode: `RunCaptureTests` (scripted run → 10 screenshots) | Passed | 2026-10-19 | `Logs/Previews/Run/*.png`, reviewed by eye. This is a capture tool, not an assertion test. |
| Test stability: input tests at 60 fps (`GameInputTestFixture`) | Passed | 2026-10-19 | The movement suite passed 5/5 isolated runs and the full PlayMode suite 3/3 runs after the fix. Before it, one test failed in about half the runs because of the uncapped batch frame rate (see `BUILD_STATUS.md`). |
| EditMode tests: `PowerUpStateTests` (8) | Passed | 2026-10-19 | A new timed power-up replaces the active one; the shield is separate with one charge; the shield absorbs one hit then grace then nothing; expiry; the meter grants a shield and pauses while one is held; the meter is locked before unlock; random orbs use only unlocked timed power-ups and skip the active one; x2 and reset. |
| PlayMode test: `PowerUpTests.EchoChangesItsLookForEachPowerUpThatAffectsIt` | See `BUILD_STATUS.md` | 2026-10-19 | Normal: violet ring. Ghost: pale ring and a "HARMLESS" label, with violet flashing back only in the last 0.75 s, then normal again. Freeze and Ally: violet ring kept, with "FROZEN" and "COLLECTING ENERGY" labels. |
| PlayMode tests: `PowerUpTests` (10) | See the PlayMode row in `BUILD_STATUS.md` | 2026-10-19 | Shield absorbs one real echo hit and the next hit ends the run; Ghost is harmless for its duration; Freeze holds the echo still, then it catches up with no jump and ends exactly 5 s behind; Ally collects a cell on the echo's route; Magnet pulls a cell into a standing player; x2 doubles score and popup; Slow Time halves `timeScale` and always restores it; orbs grant their power-up, show a name and expire; the meter earns a shield ("SHIELD READY"); each finished run unlocks the next power-up with an announcement. |
| PlayMode tests: `PlayerMovementTests` (5, virtual devices via `InputTestFixture`) | Passed | 2026-10-19 | 5/5. The first run failed because of a test bug (it pressed off-screen, where UI raycasts never hit); fixed by pressing inside the arena. |
| Android test APK builds | Passed | 2026-10-20 | Unity batch mode, `AndroidBuild.BuildApkFromCommandLine`: "Build Finished, Result: Success". 34.5 MB at first, then 23.7 MB after Medium stripping and IL2CPP OptimizeSize. `aapt` shows arm64-v8a, minSdk 25, targetSdk 36. `apksigner` shows the Android Debug certificate. **Not yet installed or run on a device.** |
| Android release build (.aab) | Not run | | Phase 8 (needs a release keystore and a final application id). |

## Core functional tests (brief §10)
| Test | Status | Notes |
|---|---|---|
| Player can move using mouse drag in Editor | Passed (automated) | 2026-10-19. A virtual mouse through the real Input System path steers the orb to the pointer. Not hand-tested for feel yet. |
| Player can move using touch on Android | Not run | Needs a device. A virtual touchscreen in the Editor passes (`TouchDragSteersTowardFinger`). |
| Player remains inside arena boundaries | Passed (automated) | 2026-10-19. Dragging past the top-right corner stops at the edge, inset by the player radius. |
| UI taps do not unexpectedly steer the player | Passed (automated) | 2026-10-19. A press that begins over a raycast-target UI element never steers, even after the UI disappears. A finger still held from the PLAY tap doesn't steer until it is pressed again. |
| Echo activates only after the configured delay | Passed (automated) | 2026-10-19, `EchoPhasesFollowTheConfiguredDelay` |
| Echo follows the previous path at the expected delay | Passed (automated) | 2026-10-19, `EchoRetracesThePlayerPathWithoutTeleporting` (max error 0.066 world units) |
| Echo interpolation works at varying frame rates | Passed (automated) | 2026-10-19. EditMode test at 20/30/60/144 fps with jitter. PlayMode at 60 fps: exact (drift 0.0000) after the sampling interval was lowered to 10 ms. |
| Echo history stays bounded during long runs | Passed (automated) | 2026-10-19. Fixed-capacity ring buffer: 302 samples for 5 s delay + 1 s buffer at 0.02 s. |
| Energy pickup awards score exactly once | Passed (automated) | 2026-10-19, `EnergyCellPaysOnceToThePlayer` |
| Resonance spark is collected by echo, not player | Passed (automated) | 2026-10-19, `PlayerCannotCollectResonanceSparks` and `EchoCollectsSparksOnceButNeverEnergyCells` (the echo also never collects cells) |
| Resonance spark awards score exactly once | Passed (automated) | 2026-10-19. Score always equals exactly one payout per Collected event. |
| Player/echo collision ends the run exactly once | Passed (automated) | 2026-10-19, `EchoCollisionEndsTheRunExactlyOnceAndFreezesIt`. One state change; no hit while the echo is only incoming; the hit lands within 0.1 s of the echo appearing. |
| Game-over state stops movement, spawners, and score timers | Passed (automated) | 2026-10-19. The timer, score, spawner and echo are all frozen after game over; movement was checked in Phase 2. |
| Restart resets player, echo, history, pickups, timers, score, and collision state | Passed (automated) | 2026-10-19, `RestartAndMenuResetEverythingRepeatedly`: three deaths, two restarts via the Restart button, then Menu. No carried-over pickups, history or score. |
| Best score persists across app restart | Not run | Phase 5 |
| Settings persist correctly | Not run | Phase 5 |
| Missing or disabled ad SDK does not break gameplay | Not run | Phase 7 |
| Unavailable ads do not grant rewards | Not run | Phase 7 |
| UI remains visible across different portrait aspect ratios and safe areas | Not run | Partly covered by `PreviewCapture`; safe areas need a device or the Device Simulator |
| PlayMode tests: `PauseTests` (5) | Passed | 2026-10-21 | 5/5 in the full suite. The pause button freezes the clock, echo and `timeScale`, and the tap doesn't steer; RESUME leads to a 3-2-1 (~3 s, still frozen), then play continues; RESTART and MENU from the pause menu work; a finger put down during the countdown steers at once; Escape/back toggles pause; `OnApplicationPause` pauses; power-up timers freeze and Slow Time comes back. The first run failed 2 tests because of a test bug: `GameObject.Find` with a hierarchy path also returns inactive objects, so the tests now check `activeInHierarchy`. A one-frame HUD ordering issue was fixed by updating the countdown in `OnStateChanged`. |
| Full suites after the pause feature | Passed | 2026-10-21 | Unity batch mode: EditMode 51/51. PlayMode 38/39 in the full run; the one failure was `SpawnedPickupsFollowPlacementRules`. That was a test artifact of the faster steering (it compared sparks to per-frame samples up to 0.67 apart). It now measures against path segments and passed 6/6 in a class rerun. Screenshots `15_paused` and `16_resume_countdown` reviewed. Test APK rebuilt: 23.7 MB, not yet run on a device. |
| Visual and interface pass | Passed | 2026-10-21 | Unity batch mode: scene rebuild OK, EditMode 51/51, PlayMode 39/39 in the full run. After the last small UI fix (hiding the menu behind How to Play), the UI-related classes passed 9/9. Screenshots reviewed: menu with live demo, How to Play, HUD bar, ghost/ally looks, pause, countdown, impact and game over with NEW BEST. Layout previews at 4 aspect ratios. `VIBRATE` is present in the merged Android manifest. The APK builds (24.4 MB). **Not checked on a device: bloom cost, haptics, feel.** The game-over Slow Time assertion now waits for the death slow motion to end. |
| App pause/resume does not duplicate callbacks or corrupt the run | Passed (automated) | 2026-10-21, `PauseTests`: `OnApplicationPause` freezes the run and coming back keeps the pause menu up. Not yet checked on a real phone. |
| No severe console errors remain | Not run | Phase 1 scope is clean in batch Play Mode; this needs a full game to check. |

## Playtest questions (brief §10)
Ask 5–10 people who haven't seen the design, and record their answers without leading them:
1. What did you think the echo did?
2. Did the echo ever help you?
3. Did you understand why you lost?
4. Did you intentionally change your route because of the echo?
5. Did you want to play another run? Why or why not?
6. What felt unfair or confusing?

### Playtest 1: developer, Unity Editor, 2026-10-19 (after Phase 4)
- Couldn't tell what the echo was from the game itself, and only understood it from knowing the design.
- Sparks looked like random points.
- "No graphics."
- Did change their route because of the echo, but because of prior knowledge, not anything on screen.
- **Result:** fails the §10 target "most testers can explain the echo after one run". **Action:** the readability pass (route line with difficulty-based visibility, echo cues, feedback, visual baseline). It needs a second playtest, ideally with someone who hasn't seen the design.
