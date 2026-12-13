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

## Phase 2 — Special Tiles, Combos & Game Mechanics

- Match shapes beyond straight lines (L, T, 4 and 5 in a row) reported by the matcher
- Special gems: line clearers (row/column), area bomb, colour bomb
- Special + special combinations and chain activation inside cascades
- Board blockers/obstacles (e.g. layered tiles, locked gems) as data, not hard-coded cases
- Hint system on idle (reuse `MoveFinder`)
- Extend `SwapResult` steps with activation events for the view

## Phase 3 — Level Editor & Level Progression

- Level data asset (board mask/shape, goals, move limit, spawn rules, seed)
- Goal types: score, collect N gems of a colour, clear obstacles
- Editor tool for authoring levels (likely Unity Graph Toolkit or a custom window)
- Level map, unlock flow and local save of progress and stars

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
