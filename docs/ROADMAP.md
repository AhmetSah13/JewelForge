# Roadmap

Each phase ends with passing tests, a clean Console and an updated
[PROJECT_STATUS.md](PROJECT_STATUS.md). A phase starts only after the previous one is complete.

## Phase 1 — Foundation & Core Gameplay ✅

- Universal 2D (URP) project, Input System, Test Framework, Git + LFS, assembly definitions
- Pure C# match-3 engine: generation, matching, swap validation, gravity, refill, cascades,
  deadlock detection and reshuffle, deterministic seeding, scoring and move limit
- Game state machine and event-driven presentation
- Playable prototype with generated art, animations, mouse/touch input and adaptive HUD
- EditMode and PlayMode tests, Windows development build

## Phase 2 — Special Tiles, Combos & Game Mechanics ✅

- Match shapes beyond straight lines (L, T, 4 and 5 in a row), grouped from the matcher's runs
- Special gems: rockets (row/column), bomb (area), colour bomb
- Special + special combinations and chain activation inside a resolution step
- Breakable, layered blockers as level data (ice, 1-3 layers)
- Level goals (score, collect gems of a colour, clear blockers), several per level
- `LevelConfig` assets with three sample levels and simple level navigation
- Hint system on idle (ranks `MoveFinder` moves)
- `SwapResult` steps extended with activations, blocker hits and created specials for the view

## Phase 3 — Level Editor & Level Progression ✅

- Per-level board size, gem types, optional fixed seed, star thresholds and starting gems
- Level Editor window: level list (create, duplicate, reorder), settings, paintable board,
  generated-board preview, validation, simulation-based difficulty analysis
- Fifteen levels of rising difficulty, balanced with headless simulation
- Level selection screen, sequential unlocks, 1-3 stars, best scores
- JSON save with safe handling of missing and damaged files; Retry / Next / Levels flows

Left out of scope on purpose and not scheduled for a later phase: board masks (non-rectangular
boards), new blocker types and special gems as starting tiles.

## Phase 4 — Visual Polish & Game Feel ✅

- Final procedural art direction replacing the placeholder gems
- Juice: particles, camera shake, score and combo popups, tweened UI, star reveal
- Landscape HUD and level-grid layout for desktop and web
- Procedural sound effects and music, settings menu

Game economy (soft currency, boosters, shop) was removed from this phase by request and is not
scheduled. Audio uses on/off switches instead of mixer groups.

## Phases 5-6 — Builds, Verification and Publication ✅ (reduced scope)

Merged to close the project.

- Build menu entries for Windows, Android and Web; platform fixes for Web saves, Android frame
  rate and tall-screen layout
- README, screenshots, architecture overview, licences and verified test results
- Public GitHub repository and a v1.0.0 release with the Windows build and a test APK

## Not scheduled

Dropped or not achieved: profiling figures, sprite atlas, Build Profiles, CI, validation on a
physical device, Web load-time optimisation, demo video and GIFs, hosted Web build and final code
review.
