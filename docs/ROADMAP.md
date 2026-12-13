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

## Phase 3 — Level Editor & Level Progression

- Extend level data: board mask/shape, per-level spawn rules and seed, more blocker types
- Editor tool for authoring levels (likely Unity Graph Toolkit or a custom window)
- Level map, unlock flow and local save of progress and stars (Phase 2 lets players switch
  levels freely)

## Phase 4 — UI, Animations, VFX, Audio & Game Economy

- Final art direction replacing generated placeholder gems
- Juice: particles on clears, screen shake for big combos, score popups, tweened UI
- Landscape-specific HUD layout for desktop and web
- Audio (SFX, music, mixer groups), settings menu
- Soft currency, boosters and a simple shop (no real-money purchases planned)

## Phase 5 — Performance, Testing, Android/Windows/Web Builds

- Profiling (CPU, GC allocations during cascades, draw calls), sprite atlas
- Build profiles and automated builds for Android, Windows and Web
- Mobile input/safe-area validation on device, Web load-time optimisation
- CI pipeline running EditMode/PlayMode tests and builds

## Phase 6 — GitHub Publication & Gameplay Demo

- Public repository with README, screenshots, GIFs and architecture overview
- Gameplay demo video and a playable Web build
- Final code review pass and tagged release
