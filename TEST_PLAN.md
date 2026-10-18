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
| EditMode tests: `MovementMathTests` (5 cases) | Passed | 2026-10-19 | 5/5. Speed cap, no overshoot, zero/negative dt, same result at 30 and 144 fps. The first run failed because of a test bug (0.25 s isn't a whole number of 30 fps frames); fixed by using frame-aligned durations. |
| PlayMode tests: `GameSceneSmokeTests` (3) | Passed | 2026-10-19 | 3/3. Starts in Menu with HUD hidden; PLAY starts the run and the timer advances; `EndRun` takes effect once and freezes the timer; restart resets time and score. |
| EditMode tests: `EchoRecorderTests` (10 cases) | Passed | 2026-10-19 | 10/10. Interpolation by timestamp (including uneven spacing), clamping at the ends, rejecting non-increasing or too-frequent samples, a bounded buffer over ~55 min that still covers the delay, playback error < 0.02 at 20/30/60/144 fps with ±30% jitter, and Clear() for a new run. Passed on the first run. |
| PlayMode tests: `EchoPlaybackTests` (3, real 5 s delay) | Passed | 2026-10-19 | 3/3 on the first run. Phases Hidden → Incoming → Active exactly at the configured times; the echo retraces a path with turns, with max error **0.066** against a bound of 0.16 over 12,157 frames and no step faster than the player can move; restart clears history and the echo emerges at the new start. |
| Layout previews: echo "incoming" cue and active echo | Passed | 2026-10-19 | `1200x1920_echo_incoming.png` (ring plus faint ghost) and `_echo_active.png`, inspected. The trail can't be captured in a single still frame. |
| PlayMode tests: `PlayerMovementTests` (5, virtual devices via `InputTestFixture`) | Passed | 2026-10-19 | 5/5. The first run failed because of a test bug (it pressed off-screen, where UI raycasts never hit); fixed by pressing inside the arena. |
| Android build (.aab) | Not run | | Blocked: Android Build Support isn't installed. |

## Core functional tests (brief §10)
| Test | Status | Notes |
|---|---|---|
| Player can move using mouse drag in Editor | Passed (automated) | 2026-10-19. A virtual mouse through the real Input System path steers the orb to the pointer. Not hand-tested for feel yet. |
| Player can move using touch on Android | Not run | Needs a device. A virtual touchscreen in the Editor passes (`TouchDragSteersTowardFinger`). |
| Player remains inside arena boundaries | Passed (automated) | 2026-10-19. Dragging past the top-right corner stops at the edge, inset by the player radius. |
| UI taps do not unexpectedly steer the player | Passed (automated) | 2026-10-19. A press that begins over a raycast-target UI element never steers, even after the UI disappears. A finger still held from the PLAY tap doesn't steer until it is pressed again. |
| Echo activates only after the configured delay | Passed (automated) | 2026-10-19, `EchoPhasesFollowTheConfiguredDelay` |
| Echo follows the previous path at the expected delay | Passed (automated) | 2026-10-19, `EchoRetracesThePlayerPathWithoutTeleporting` (max error 0.066 world units) |
| Echo interpolation works at varying frame rates | Passed (automated) | 2026-10-19. EditMode test at 20/30/60/144 fps with jitter. PlayMode ran at the batch frame rate only. |
| Echo history stays bounded during long runs | Passed (automated) | 2026-10-19. Fixed-capacity ring buffer: 302 samples for 5 s delay + 1 s buffer at 0.02 s. |
| Energy pickup awards score exactly once | Not run | Phase 4 |
| Resonance spark is collected by echo, not player | Not run | Phase 4 |
| Resonance spark awards score exactly once | Not run | Phase 4 |
| Player/echo collision ends the run exactly once | Not run | Phase 4. `GameManager.EndRun` is already single-shot (PlayMode test); the collision trigger doesn't exist yet. |
| Game-over state stops movement, spawners, and score timers | Not run | Movement and timer stop at game over (automated, 2026-10-19). Spawners and score arrive in Phase 4. |
| Restart resets player, echo, history, pickups, timers, score, and collision state | Not run | Player, echo, history, timer and score reset are covered by automated tests (2026-10-19). Pickups and collision arrive in Phase 4. |
| Best score persists across app restart | Not run | Phase 5 |
| Settings persist correctly | Not run | Phase 5 |
| Missing or disabled ad SDK does not break gameplay | Not run | Phase 7 |
| Unavailable ads do not grant rewards | Not run | Phase 7 |
| UI remains visible across different portrait aspect ratios and safe areas | Not run | Partly covered by `PreviewCapture`; safe areas need a device or the Device Simulator |
| App pause/resume does not duplicate callbacks or corrupt the run | Not run | |
| No severe console errors remain | Not run | Phase 1 scope is clean in batch Play Mode; this needs a full game to check. |

## Playtest questions (brief §10)
Ask 5–10 people who haven't seen the design, and record their answers without leading them:
1. What did you think the echo did?
2. Did the echo ever help you?
3. Did you understand why you lost?
4. Did you intentionally change your route because of the echo?
5. Did you want to play another run? Why or why not?
6. What felt unfair or confusing?

No playtests yet.
