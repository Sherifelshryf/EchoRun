# ECHO RUN --- Complete Game Build Brief for Claude

**Document purpose:** Give this entire document to Claude as the
implementation specification for building Echo Run, a polished,
ad-supported Android game.

**Project type:** Solo-developed mobile arcade game\
**Engine:** Unity 2D, C#\
**Primary platform:** Android / Google Play\
**Orientation:** Portrait\
**Business model:** Free-to-play, monetized with optional rewarded ads
and carefully limited interstitial ads\
**Network requirement:** Core game must work offline\
**Development approach:** AI-assisted; Claude should implement the
project incrementally, verify its work, and explain any manual Unity
Editor actions that it cannot perform.

------------------------------------------------------------------------

## 1. Your role and operating instructions

Act as the lead Unity developer, gameplay programmer, technical
designer, QA engineer, and build/release assistant for this project.

Your goal is to deliver a complete, maintainable, playable Unity
project---not merely a design document, disconnected code snippets, or a
tutorial.

### Mandatory working rules

1.  **Inspect before changing.** If a Unity project already exists,
    inspect its folders, scenes, packages, scripts, settings, and
    current state before editing anything.
2.  **Work in the actual project when tools allow.** Create and edit
    files directly if you have filesystem/project access. If you do not,
    provide exact file paths and complete file contents in manageable
    batches.
3.  **Do not claim work you did not perform.** Never say a build passed,
    a scene was created, a test succeeded, or an SDK works unless you
    actually verified it.
4.  **Do not generate a pile of incompatible scripts.** Keep one
    authoritative implementation per system, use consistent names, and
    ensure references and APIs match across all files.
5.  **Build in vertical slices.** Implement a working core loop first,
    then content and polish, then analytics/ads, then Android release
    preparation. Run available checks after each phase.
6.  **Resolve errors before adding features.** If compilation or runtime
    errors occur, fix them before proceeding.
7.  **Prefer simple, robust systems.** This is a solo-developer game.
    Avoid unnecessary frameworks, dependency injection, complex
    architecture, multiplayer, accounts, backend services, and paid
    packages.
8.  **Use stable, compatible dependencies.** Verify package
    compatibility with the chosen Unity version. Do not invent package
    names, APIs, SDK versions, or configuration steps.
9.  **Keep the game playable without ads or internet.** Advertising must
    never be required to start or finish a run.
10. **Make sensible decisions without repeatedly asking for approval.**
    Use the defaults in this brief. Ask a question only when a genuinely
    blocking ambiguity cannot be resolved safely.
11. **Keep a build log.** Maintain `BUILD_STATUS.md` with completed
    work, files created/changed, commands or tests actually run, known
    issues, and the exact next step.
12. **Do not stop after producing a plan.** Continue implementing until
    the project reaches the most complete state your tools permit. If
    blocked by Unity Editor access, signing credentials, AdMob account
    setup, or physical-device testing, finish all independent work and
    clearly list the remaining manual steps.

### Deliverables

The project should include, at minimum:

-   A playable Unity project with a working game scene.
-   All necessary C# scripts and scene/prefab setup.
-   A cohesive visual style and functional UI.
-   Local save data and settings.
-   Tutorial/onboarding.
-   Audio and visual feedback.
-   Difficulty progression and replayability.
-   Rewarded-ad and interstitial-ad integration or a clean, documented
    adapter/disabled configuration if account credentials or SDK
    installation are unavailable.
-   Privacy/data-safety/store-release checklist.
-   `README.md`, `BUILD_STATUS.md`, and `TEST_PLAN.md`.
-   A working Android build if the environment permits it.

------------------------------------------------------------------------

## 2. Game vision

### High concept

**Echo Run is a one-thumb survival arcade game in which the player's
past movement returns as a physical echo. The echo can collect rewards,
but it can also collide with the player. Every route is both a possible
future reward and a possible future danger.**

The distinctive emotional moment should be:

> "I made that move earlier, and now my own past is trapping me."

The game must not feel like a generic endless runner with a ghost visual
effect. The echo's replayed path must materially change the player's
decisions.

### Target experience

-   Easy to understand within the first 10--20 seconds.
-   Responsive movement and clear visual feedback.
-   Short, replayable runs, usually 30 seconds to 3 minutes.
-   A skill-based risk/reward loop rather than pay-to-win progression.
-   Distinctive clips and near misses that are easy to understand when
    shared.
-   Offline-first, lightweight, and feasible for one developer to
    maintain.

### Platform and scope

-   Android phones first.
-   Portrait orientation.
-   Single-player.
-   2D top-down arena.
-   No login, multiplayer, server, cloud save, or online leaderboard in
    the initial release.
-   Use Unity's built-in 2D tools where possible.
-   Use placeholder assets during early development, then replace them
    with a consistent, polished style using original or properly
    licensed assets.

------------------------------------------------------------------------

## 3. Core gameplay rules

### 3.1 Movement

-   The player controls a glowing orb.
-   On touch devices, dragging a finger steers the orb toward the
    finger's position.
-   In the Unity Editor, mouse drag should provide equivalent control
    for testing.
-   Movement must be smooth, frame-rate independent, and responsive.
-   Clamp the player to the playable arena.
-   Do not allow UI touches to unintentionally move the player.
-   Avoid an on-screen joystick unless testing proves drag-to-move is
    unsuitable.
-   Expose movement speed and relevant tuning values in the Inspector.

### 3.2 Arena

-   A compact rectangular arena that fits portrait screens.
-   Clear, visible boundaries.
-   Dark background with restrained neon accents.
-   Avoid excessive visual effects that hide the player, echo, hazards,
    or pickups.
-   Gameplay coordinates must adapt to screen aspect ratio.
-   Important UI must remain inside safe areas and not overlap Android
    system UI.

### 3.3 Energy cells

-   Energy cells spawn at valid, visible positions within the arena.
-   The player can collect energy cells for score.
-   A collected cell disappears and cannot award points again.
-   Spawn positions must avoid walls, the player, the echo, and other
    pickups by a configurable minimum distance.
-   Avoid spawning pickups directly underneath the player or at
    impossible-to-reach positions.
-   Use a configurable maximum number of active pickups.
-   Show a satisfying but brief visual/audio response when collected.
-   Score should be understandable and readable during play.

### 3.4 Echo recording and playback

This is the core mechanic and must be implemented carefully.

-   Record the player's **actual world-space positions with timestamps**
    while the run is active.
-   After a configurable delay, initially **5 seconds**, the echo
    replays the recorded path.
-   The echo must follow the player's real previous trajectory, not
    merely copy the current direction or approximate a path.
-   Use timestamp-based interpolation so playback remains smooth and
    does not depend on a fixed frame rate.
-   Maintain only enough history for the replay delay plus a safe
    buffer; do not grow an unlimited history list for the entire run.
-   Handle the startup period before enough history exists.
-   The echo must be visually distinct, for example translucent purple
    with a subtle trail; the player should be cyan or another
    contrasting color.
-   The echo's collision behavior and pickup interactions must be
    deterministic and testable.
-   Reset all history and playback state correctly on restart.
-   The echo must not teleport unexpectedly because the history buffer
    was cleared or timestamps were inconsistent.
-   Expose replay delay and sampling interval for tuning.
-   Add a short, readable visual cue before the echo becomes dangerous
    or before its first appearance.

### 3.5 Hybrid echo behavior: helpful and dangerous

The hybrid mechanic is required.

**Danger:** - The echo's body is hazardous to the player. - For the
first playable version, contact with the echo ends the run. If playtests
show that this is too punishing, add a configurable one-hit shield/life
system later. - Collision must not trigger repeatedly or cause multiple
game-over calls. - Give players enough visual clarity and a fair
opportunity to anticipate a collision. - Provide configurable collision
radii and optional forgiveness/tuning parameters.

**Reward: Resonance sparks** - Resonance sparks are special pickups that
only the echo can collect. - They appear along the player's recently
recorded path, with careful timing and spawn limits. - The player cannot
collect these sparks directly. - When the echo collects a spark, it
awards a bonus to the player's score or Resonance meter. - Sparks must
only be collected once. - The echo must be able to collect a spark after
the player has moved away. - Spark placement must be based on valid
recorded path samples and must not create unavoidable or confusing
collision situations. - Clearly distinguish Resonance sparks from
ordinary energy cells by shape, color, and effects. - Start with a
simple score bonus; add a meter or abilities only if the basic loop
proves fun.

**Important fairness rule:** Do not spawn a Resonance spark directly
inside the player or echo in a way that creates an unavoidable
collision. The player must be able to understand why a reward was
collected and why a collision happened.

### 3.6 Risk/reward decisions

The player should have a reason to think about future echoes.

-   Moving toward a valuable pickup may create a dangerous route that
    the echo will replay later.
-   The echo may collect Resonance sparks from a route the player has
    abandoned.
-   The player can change direction to avoid a future collision, but the
    replay path does not change.
-   The arena should remain readable; difficulty should come from
    movement choices rather than visual clutter.
-   Do not add random hazards until the basic echo mechanic works well.
-   After the base game works, consider gradual difficulty progression,
    more pickups, or a second echo as optional expansions.

### 3.7 Run loop and scoring

A complete run must support:

1.  Start screen.
2.  Brief first-run tutorial.
3.  Active gameplay.
4.  Score and elapsed-time display.
5.  Echo appearance after the initial delay.
6.  Pickup collection and scoring.
7.  Collision/game over.
8.  Results screen showing current score and best score.
9.  Restart button.
10. Return-to-menu option if a separate menu is implemented.

Use a simple, understandable score model: - Energy cell: base score. -
Resonance spark collected by echo: bonus score. - Optional survival-time
bonus only if it doesn't make the scoring confusing.

Do not add monetization bonuses that make the leaderboard or high score
misleading. No leaderboard is required in the initial release.

### 3.8 Difficulty

Start with fixed, fair difficulty. Once the basic mechanic is stable: -
Gradually increase pickup spawn pressure or introduce a small number of
static hazards. - Keep collision avoidance possible. - Tune based on
actual playtests, not arbitrary claims about industry standards. -
Expose tuning values in the Inspector or a single configuration asset. -
Do not increase difficulty by making movement inconsistent or hiding
important objects.

------------------------------------------------------------------------

## 4. UX, art direction, and audio

### Visual identity

Use a restrained neon sci-fi look: - Dark navy/near-black arena. - Cyan
or teal player. - Purple/magenta echo. - Bright but readable energy
cells. - A separate color and shape for Resonance sparks. - Subtle glow,
particles, trails, and impact feedback. - Clean, high-contrast
typography.

The style should be cohesive rather than a collection of unrelated
assets. The player, echo, pickups, arena edges, and UI must remain
distinguishable on small screens.

### Visual effects

Implement lightweight effects: - Small burst on collecting an energy
cell. - Distinct burst on echo collecting Resonance. - Subtle echo
trail. - Brief screen flash or impact cue on game over. - Optional
gentle screen shake, with an option to disable or reduce it if
feasible. - Avoid large effects that obscure the play area or hurt
readability.

### Audio

Include: - Pickup sound. - Resonance pickup sound. - Echo appearance
cue. - Collision/game-over cue. - Button feedback. - Optional subtle
background music.

Use original generated audio or assets with clear commercial-use
permissions. Keep volumes moderate. Add independent music and
sound-effects volume controls, or at minimum sound on/off settings.
Never include unlicensed commercial music.

### UI screens

**Main menu** - Game title. - Play button. - Best score. - Settings
button. - A short one-line explanation: "Your past comes back. Collect
energy. Avoid your echo."

**Tutorial** - Show movement instruction. - Explain that the echo
replays the player's previous route. - Explain that the echo can collect
purple Resonance sparks but can also collide with the player. - Keep
tutorial brief and dismissible after the player understands the
mechanic.

**Gameplay HUD** - Current score. - Elapsed time or survival
indicator. - Optional brief status cue when the echo is about to
appear. - Do not cover the player or important arena areas.

**Game over** - Final score. - Best score. - Restart button. - Main menu
button. - Optional rewarded-ad offer only when ads are configured,
loaded, and available. The button must never be shown as working if no
ad is available.

**Settings** - Music toggle/volume. - Sound-effects toggle/volume. -
Haptics toggle if haptics are implemented. - Privacy policy link when
applicable.

Use Unity UI with scalable anchors and safe-area handling. Test multiple
portrait aspect ratios.

------------------------------------------------------------------------

## 5. Retention and progression --- after core gameplay is validated

Do not delay the playable prototype to build progression systems. Once
playtests show that the echo mechanic is fun, implement a modest
progression layer.

Potential additions, in priority order:

1.  Best score saved locally.
2.  A small set of unlockable orb colors/trails earned through play.
3.  Daily challenge only if it can be delivered without a backend and
    does not require real-time online state; otherwise postpone it.
4.  Additional arena palettes.
5.  Optional abilities, only if they add meaningful choices and don't
    undermine the core mechanic.
6.  Multiple echoes as a late feature, not part of the initial MVP.

Cosmetics should be cosmetic. Do not sell or gate basic survival
capability behind ads or purchases.

For the initial release, no in-app purchases are required. Avoid adding
them unless there is a clear reason and a separate policy/compliance
review.

------------------------------------------------------------------------

## 6. Monetization and ad integration

Monetization is required for the intended release, but it must not
compromise the game or block development of the core loop.

### Ad strategy

Use Google AdMob through a Unity-compatible, current, officially
supported SDK or mediation package if needed. Verify current integration
instructions and package compatibility before implementation. Do not
guess API names.

**Rewarded ads --- primary format** - Offer an optional rewarded ad
after a run, for example to double a limited post-run currency reward or
receive a one-time revive. - For the first release, prefer a post-run
reward that doesn't alter the completed run's score or best-score
integrity. - Reward only after the SDK confirms the ad was completed and
the reward callback fires. - If no ad is loaded or available,
hide/disable the offer or display a clear unavailable state. - Never
grant rewards merely because the user pressed the button. - Never show a
forced ad as if it were rewarded.

**Interstitial ads --- secondary format** - Use sparingly, at natural
transitions such as after several completed runs. - Never show during
active gameplay, during a collision, while a player is controlling the
orb, or immediately on app launch. - Add a frequency cap, such as no
more than one interstitial every three completed runs, and tune
conservatively. - Do not show an interstitial after every death. -
Ensure the user can restart without an ad blocking input or UI.

**Banner ads** - Do not use banners in the initial game. They would
reduce arena space and may distract from the mechanic.

### Technical ad requirements

-   Create a small ad service/adapter so gameplay code is not tightly
    coupled to the ad SDK.
-   The game must compile and run with ads disabled if SDK setup or
    account credentials are not available.
-   Use test ad unit IDs during development.
-   Never click or interact with live ads to test them.
-   Never put secrets or private credentials in source control.
-   Add clear configuration for enabling/disabling ads.
-   Handle unavailable ads, load errors, timeouts, callbacks, app
    pause/resume, and duplicate callbacks safely.
-   Avoid ad requests before appropriate consent/privacy handling where
    required.
-   Follow current Google AdMob and Google Play policies.
-   Do not promise earnings or assume a particular eCPM.

### Consent, privacy, and store disclosures

-   Review the current requirements for consent and privacy in the
    target markets, including the EU/UK where applicable.
-   If required, implement Google's currently supported
    consent-management approach and respect consent status before
    requesting ads.
-   Provide a privacy policy that accurately describes data collected by
    the game and third-party SDKs.
-   Complete Google Play's Data safety and ads declarations accurately.
-   Do not claim "no data collected" without checking the actual SDK
    behavior and current disclosures.
-   If the game targets children or is likely to appeal to children,
    stop and review the relevant Families and child-directed advertising
    rules before release. Do not make a child-directed audience
    assumption without the developer explicitly deciding the target
    audience.
-   Do not include analytics SDKs by default. Add analytics only if
    needed, after reviewing privacy implications and store disclosures.

------------------------------------------------------------------------

## 7. Technical architecture

Use a simple architecture with clear responsibilities. Avoid excessive
abstractions.

### Suggested scripts

Names may be adjusted if there is a compelling reason, but keep
responsibilities clear and avoid duplicate systems.

-   `GameManager.cs`
    -   Owns run state: menu, starting, playing, game over.
    -   Starts and ends runs once.
    -   Coordinates resets.
    -   Manages score and elapsed time through clear APIs.
-   `PlayerController.cs`
    -   Touch/mouse drag input.
    -   Movement and arena clamping.
    -   No direct ad SDK logic.
-   `EchoRecorder.cs`
    -   Timestamped position history.
    -   Bounded buffer and reset.
-   `EchoPlayback.cs`
    -   Delayed interpolation and echo activation.
    -   Echo pickup interactions.
-   `Collectible.cs`
    -   Pickup type, value, collection state, collision filtering.
-   `CollectibleSpawner.cs`
    -   Safe, bounded spawn logic.
    -   Avoid overlaps and impossible spawns.
-   `ScoreManager.cs` (optional if kept separate)
    -   Current score and best-score persistence.
-   `HUDController.cs`
    -   Updates UI and handles UI button events.
-   `AudioManager.cs`
    -   Sound/music settings and playback.
-   `SaveManager.cs` or a small save utility
    -   Local settings and best score.
-   `AdService.cs` / `IAdService` (simple adapter)
    -   Optional rewarded/interstitial ad interface.
    -   No-op implementation when ads are disabled.
-   `SafeAreaFitter.cs` (if needed)
    -   UI safe-area adaptation.

Do not create all these classes automatically if a smaller design is
cleaner. However, each responsibility must have one clear owner.

### Physics and collision rules

-   Use `Rigidbody2D` and `Collider2D` consistently.
-   Decide which objects use trigger colliders and document the setup.
-   Configure layers so the player, echo, energy cells, Resonance
    sparks, and walls interact only as intended.
-   Avoid duplicate collection or collision callbacks.
-   Keep collision logic independent of visual particle effects.
-   On run end, stop gameplay input, spawners, score accumulation, and
    relevant coroutines/timers.
-   Reset all relevant objects and state on restart.
-   Avoid `FindObjectOfType`/scene searches in frequently called update
    loops.
-   Avoid unnecessary allocations every frame.
-   Avoid relying on script execution order when an explicit
    initialization call is safer.

### Save data

Use local persistence for: - Best score. - Sound and music settings. -
Unlocked cosmetics, if progression is added. - Tutorial completion.

Use `PlayerPrefs` only for small, non-sensitive local settings and
simple values. Do not store credentials, private data, or
security-sensitive information. Saving must not be required for a run to
work.

### Performance

-   Target stable performance on ordinary Android phones.
-   Pool repeated particles or pickups if profiling shows it is
    beneficial; don't introduce complex pooling prematurely.
-   Bound the echo history buffer.
-   Avoid expensive full-screen effects and excessive transparent
    layers.
-   Avoid allocations in `Update` and collision callbacks where
    practical.
-   Test on a physical Android device before calling performance
    verified.

------------------------------------------------------------------------

## 8. Project structure

Use a clear structure similar to this:

``` text
Assets/
  Art/
    Sprites/
    Materials/
    Particles/
  Audio/
    Music/
    SFX/
  Prefabs/
    Player.prefab
    Echo.prefab
    EnergyCell.prefab
    ResonanceSpark.prefab
  Scenes/
    Game.unity
  Scripts/
    Core/
    Player/
    Echo/
    Collectibles/
    UI/
    Audio/
    Ads/
    Save/
  Settings/
  Fonts/
  Tests/                  (if automated tests are practical)
Packages/
ProjectSettings/
README.md
BUILD_STATUS.md
TEST_PLAN.md
```

This is a guide, not a reason to duplicate assets or create empty
folders that are never used.

Use descriptive file names and namespaces if appropriate. Avoid placing
all code in one giant script. Ensure `.meta` files are generated/managed
by Unity rather than manually inventing GUIDs.

------------------------------------------------------------------------

## 9. Build plan and acceptance gates

Implement in this order. Do not jump ahead when a gate fails.

### Phase 1 --- Project foundation

-   Create or inspect the Unity project.
-   Confirm Unity version and target platform.
-   Configure portrait orientation and 2D scene.
-   Create basic arena, camera, player, echo placeholder, and UI.
-   Confirm scripts compile.

**Gate:** The scene opens without errors and displays correctly.

### Phase 2 --- Player movement

-   Implement touch and mouse drag.
-   Clamp movement to arena.
-   Ensure UI input doesn't interfere.

**Gate:** Movement works in Editor and is ready for device testing.

### Phase 3 --- Echo history and playback

-   Implement timestamped history.
-   Implement delayed interpolation.
-   Implement startup behavior and resets.

**Gate:** Echo follows a previously recorded path at the configured
delay, without obvious teleporting or drift.

### Phase 4 --- Pickups and hybrid mechanic

-   Add energy cells and score.
-   Add Resonance sparks.
-   Let the echo collect Resonance only.
-   Add player/echo collision and one-time game-over handling.

**Gate:** A full run can be completed and restarted repeatedly without
duplicate rewards or stale state.

### Phase 5 --- Full game loop and UI

-   Main menu, tutorial, HUD, game-over panel, settings.
-   Local best score and settings.
-   Clear visual/audio feedback.
-   Basic difficulty tuning.

**Gate:** A new player can understand and play without developer
explanation.

### Phase 6 --- Polish

-   Add cohesive visuals, effects, audio, animations, and readable UI.
-   Check performance and readability on smaller screens.
-   Tune the echo delay and collision radii.

**Gate:** Playtesters can identify the echo's role and describe at least
one strategic decision it creates.

### Phase 7 --- Monetization

-   Verify current AdMob SDK setup and compatibility.
-   Implement adapter and disabled mode.
-   Use test ads.
-   Add optional rewarded ad and limited interstitial placements.
-   Implement required consent and privacy behavior.

**Gate:** Game remains fully playable with ads disabled; test ads behave
correctly when enabled. Do not use live ads during development.

### Phase 8 --- Android release preparation

-   Configure package/application ID and versioning.
-   Set app icon and launch presentation.
-   Build Android App Bundle (`.aab`) where supported by the installed
    Unity version.
-   Review Android target API requirements against current Google Play
    rules at submission time.
-   Test on a physical phone.
-   Prepare screenshots, short description, full description, content
    rating, privacy policy, Data safety answers, ads declaration, and
    store assets.
-   Document Play Console setup and testing requirements.
-   Never claim publication is complete unless the app was actually
    submitted and approved.

**Gate:** A release candidate builds successfully, passes the documented
tests, and has a complete store-release checklist.

------------------------------------------------------------------------

## 10. QA and test plan

Create `TEST_PLAN.md` and record actual results rather than just listing
tests.

### Core functional tests

-   Player can move using mouse drag in Editor.
-   Player can move using touch on Android.
-   Player remains inside arena boundaries.
-   UI taps do not unexpectedly steer the player.
-   Echo activates only after the configured delay.
-   Echo follows the previous path at the expected delay.
-   Echo interpolation works at varying frame rates.
-   Echo history stays bounded during long runs.
-   Energy pickup awards score exactly once.
-   Resonance spark is collected by echo, not player.
-   Resonance spark awards score exactly once.
-   Player/echo collision ends the run exactly once.
-   Game-over state stops movement, spawners, and score timers.
-   Restart resets player, echo, history, pickups, timers, score, and
    collision state.
-   Best score persists across app restart.
-   Settings persist correctly.
-   Missing or disabled ad SDK does not break gameplay.
-   Unavailable ads do not grant rewards.
-   UI remains visible across different portrait aspect ratios and safe
    areas.
-   App pause/resume does not duplicate callbacks or corrupt the run.
-   No severe console errors remain.

### Playtest questions

Ask 5--10 people who have not seen the design: 1. What did you think the
echo did? 2. Did the echo ever help you? 3. Did you understand why you
lost? 4. Did you intentionally change your route because of the echo? 5.
Did you want to play another run? Why or why not? 6. What felt unfair or
confusing?

Do not lead people toward positive answers. Record observations and
change the game based on evidence.

### Initial design targets

These are internal goals, not guarantees or external benchmarks: - Most
testers can move without instruction. - Most testers can explain the
echo after one run. - Players can identify a situation where the echo
helped and a situation where it was dangerous. - Players voluntarily
start another run. - Restarting works repeatedly without a crash or
state corruption.

If these targets fail, prioritize the core mechanic over adding content
or monetization.

------------------------------------------------------------------------

## 11. Google Play launch checklist

Create a release checklist and verify current requirements at the time
of submission. Do not assume platform requirements are permanent.

-   Google Play Console developer account and identity verification.
-   Required device verification for the account, if applicable.
-   Closed testing and production-access steps applicable to the account
    type.
-   Application ID/package name.
-   App signing configuration.
-   Current target API level requirement.
-   Android App Bundle.
-   App icon and store graphics.
-   Screenshots from the actual game.
-   Accurate title and store descriptions.
-   Content rating questionnaire.
-   Ads declaration.
-   Data safety form.
-   Privacy policy hosted at a stable public URL.
-   Consent and data handling review for all SDKs.
-   Test on physical Android devices.
-   Check app launch, pause/resume, audio, safe areas, performance, and
    offline behavior.
-   Confirm there are no placeholder store assets or debug UI.
-   Confirm ad placements comply with current policies.
-   Confirm all included assets and fonts have appropriate licenses.
-   Review current Google Play policies and any new personal-account
    testing requirements.

Do not hard-code an assumed current target API level into this document.
Check the official Play Console guidance when preparing the release.

------------------------------------------------------------------------

## 12. README and project handoff

`README.md` must explain: - What Echo Run is. - Unity version used. -
How to open the project. - Which scene to open. - How to run the game in
Editor. - How to build for Android. - How to configure touch/mouse
input. - How the echo recorder and playback system work. - How scoring
and pickups work. - How ads are disabled/enabled and what configuration
is still required. - Known limitations and outstanding manual steps.

`BUILD_STATUS.md` must contain: - Current phase. - Completed features. -
Files created or changed. - Tests actually run and results. - Current
compile/runtime errors, if any. - External account/configuration
blockers. - Exact next steps.

`TEST_PLAN.md` must contain the tests in Section 10, with status marked
`Not run`, `Passed`, or `Failed`, plus notes. Never mark a test as
passed without running it.

------------------------------------------------------------------------

## 13. Final implementation priorities

When time or tool access is limited, use this priority order:

1.  Correct, fun, understandable echo gameplay.
2.  Stable player movement and collision behavior.
3.  Correct scoring, game-over, and restart.
4.  Clear UI and cohesive visual identity.
5.  Local saving, audio, and onboarding.
6.  Performance and device compatibility.
7.  Ad integration and privacy compliance.
8.  Extra progression and optional polish.

Do not sacrifice the core mechanic to add advertising or features
earlier.

### Final instruction

Start by inspecting the available project and environment. Then create a
concise implementation plan in `BUILD_STATUS.md` and immediately begin
Phase 1. Continue phase by phase, testing after each phase and fixing
failures before proceeding.

At the end, report: - What is genuinely implemented. - Which
builds/tests actually ran and their results. - Which files and scenes
were created or changed. - How to run the game. - What still requires
manual Unity Editor work, an AdMob account, a physical device, or Play
Console access.

**The deliverable is a working game project, not just code in a
response.**
