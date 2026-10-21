# Echo Run — permanent project instructions

Echo Run is a 2D portrait Android arcade game. The player's past movement replays as a hazardous "echo." The full specification is in `Echo_Run_Claude_Build_Brief.md` and wins over this file if they conflict.

## Environment
- Unity **6000.4.2f1** at `C:\Program Files\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe`. URP 17.4 (Universal Renderer), Input System 1.19 (**Input System only**; the legacy `UnityEngine.Input` API is disabled), uGUI 2.0.
- Android Build Support is installed (with SDK platforms 34–36, NDK and OpenJDK, as of 2026-10-20). The Android player uses IL2CPP and ARM64. The application id is still the URP template's and must be chosen before release.
- C# language version is 9.0, so don't use file-scoped namespaces, `global using` or record structs.

## Rules
- Follow the build phases in brief §9. Don't start the next phase until the current phase's gate passes. After each phase, update `BUILD_STATUS.md` and `TEST_PLAN.md`.
- Never claim something compiles, builds, runs or passes unless it was actually checked. Report the kind of check you ran (offline Roslyn check, Unity batch mode, or a manual Editor check by the user).
- Never hand-write `.meta` files or GUIDs, and never hand-edit `.unity`, `.prefab` or `ProjectSettings/*.asset` YAML. Unity generates and owns those files.
- Keep the existing project settings. Change player settings only through `GameSceneBuilder`, and list every change in `BUILD_STATUS.md`.
- Don't add packages or SDKs without checking compatibility and documenting why they're needed. Ads come in Phase 7, behind `IAdService`, with a no-op mode.
- `GameManager.Update` owns the gameplay frame order: player tick → run clock → echo record → echo tick. Gameplay systems expose `Tick(...)` and get called from there; they don't use their own `Update`. All gameplay timing uses the run clock (`ElapsedTime`).
- Keep one owner per responsibility (see brief §7). Don't call `FindObjectOfType` in update loops or allocate every frame.

## Layout
- Runtime code: `Assets/Scripts/<Area>/`, assembly `EchoRun` (`Assets/Scripts/EchoRun.asmdef`), namespace `EchoRun`.
- Editor code: `Assets/Scripts/Editor/`, assembly `EchoRun.Editor`, namespace `EchoRun.EditorTools`.
- Tuning values: `Assets/Settings/GameConfig.asset` (`GameConfig` ScriptableObject). The builder creates it once and **never overwrites** it, so tune values there.
- The game scene is `Assets/Scenes/Game.unity`. **The scene, the prefabs and the generated sprites are produced by `GameSceneBuilder`** (menu **Echo Run ▸ Rebuild Game Scene**). Rebuilding overwrites manual scene edits, so change the builder instead.

## Verification commands
- Offline compile check (works while the Editor is open; it uses Unity's reference DLLs and doesn't replace a Unity compile):
  `python Tools/compile_check.py`
- Unity batch mode (needs the Editor **closed** on this project):
  `"C:\Program Files\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe" -batchmode -nographics -projectPath . -executeMethod EchoRun.EditorTools.GameSceneBuilder.BuildFromCommandLine -logFile Logs/batch_build.log -quit`
- PlayMode tests that drive virtual input must derive from `GameInputTestFixture` (it caps them at 60 fps; uncapped batch frame rates break the Input System test clock) and should wait on observable state, not frame counts.
- Game mode and the Joystick setting are saved preferences: `ProgressGuard` forces Classic and finger steering for the test session, and tests that change them reset them in `TearDown`.
- PlayMode tests that don't test power-ups set `game.PowerUpsEnabled = false` (random orbs make results non-deterministic). Saved progress is snapshotted and restored by `ProgressGuard`.
- After visual changes, review `Logs/Previews/Run/*.png` (written by `RunCaptureTests` during the PlayMode run). Don't claim something "looks right" without looking.
- Test APK (Editor closed; takes about 7 min and writes `Builds/EchoRun.apk`, debug-signed):
  `"C:\Program Files\Unity\Hub\Editor\6000.4.2f1\Editor\Unity.exe" -batchmode -nographics -projectPath . -buildTarget Android -executeMethod EchoRun.EditorTools.AndroidBuild.BuildApkFromCommandLine -logFile Logs/batch_android.log -quit`
- Audio: `python Tools/generate_audio.py` regenerates `Assets/Audio` (the WAVs are generated; don't hand-edit them). Batch mode has no audio output, so tests check `AudioManager`'s bookkeeping (`TimesPlayed`, `LayerVolume`, `MusicCutoff`).
- Tests (Editor closed, no `-quit`): add `-runTests -testPlatform EditMode|PlayMode -testResults Logs/<platform>-results.xml` to the batch command. **Run PlayMode without `-nographics`**: `RunCaptureTests` renders, and under `-nographics` Unity crashes natively in URP (no results file). Tests live in `Assets/Tests/{EditMode,PlayMode}`.
- Layout previews (Editor closed, without `-nographics`): `-executeMethod EchoRun.EditorTools.PreviewCapture.CaptureFromCommandLine`, then look at `Logs/Previews/*.png`.
- When the Editor is open, read its log at `%LOCALAPPDATA%\Unity\Editor\Editor.log` for compile errors (`error CS`).
