# JewelForge

An original 2D match-3 puzzle game built with **Unity 6.7 LTS** and **C#**, developed as a
portfolio project. The focus is on clean, testable game architecture: a pure C# rules engine
with no Unity dependency, a presentation layer that replays domain results as animations,
and an automated content pipeline.

<p align="center">
  <img src="docs/images/gameplay-portrait.png" width="320" alt="JewelForge gameplay, portrait">
  <img src="docs/images/gameplay-landscape.png" width="480" alt="JewelForge gameplay, landscape">
</p>

> **Status:** playable and complete as a portfolio project, with builds for Windows, Android and Web.
> What was and was not verified is listed in [docs/PROJECT_STATUS.md](docs/PROJECT_STATUS.md).

| Verified on the final code (2026-12-14) | Result |
|---|---|
| EditMode tests | 265 / 265 passed |
| PlayMode tests | 23 / 23 passed |
| Windows, Android and Web builds | Succeeded, 0 errors |

## Download

Builds are attached to the [v1.0.0 release](https://github.com/AhmetSah13/JewelForge/releases/tag/v1.0.0):

- **Windows:** unzip and run `JewelForge.exe`.
- **Android:** the APK is **for testing only**. It is signed with a debug key and was tried in an
  emulator, not on a physical phone.

## Features

Core gameplay (Phase 1):

- Configurable grid (8x8 by default) with six gem types, each with a distinct colour **and** shape
- Boards that start with no matches and at least one valid move
- Tap-tap and swipe swapping with mouse and touch (Input System pointer abstraction)
- Invalid swaps animate back; valid swaps clear matches, apply gravity, refill and cascade
- Cascade score multiplier, move limit, win/lose screen and restart
- Deadlock detection with automatic reshuffle (falls back to regeneration if needed)
- Seed-based, platform-independent deterministic generation (PCG32); the seed is shown in the HUD
- Input is locked while a swap resolves; the rules layer also rejects requests (defence in depth)
- Layout adapts to portrait and landscape aspect ratios and respects the device safe area
- All art, audio, prefabs, configs and the scene are generated from code

Special gems and level mechanics (Phase 2):

| Shape / swap | Result |
|---|---|
| 4 in a row | **Rocket** (same direction as the match) clears its row or column |
| L / T / + shape | **Bomb** clears the 3x3 square around it |
| 5 in a row | **Colour bomb**: swap it with any gem to clear every gem of that colour |
| Rocket + rocket | Clears a row and a column |
| Rocket + bomb | Clears three rows and three columns |
| Bomb + bomb | Clears a 5x5 square |
| Colour bomb + rocket/bomb | Every gem of the partner's colour becomes that special and fires |
| Colour bomb + colour bomb | Clears the whole board |

- Specials caught in another special's blast fire too (chain reactions inside one step)
- Breakable **ice blockers** with 1-3 layers; a layer breaks when the gem on its cell is cleared
- Level goals: **score**, **collect N gems of a colour**, **clear all blockers**, combinable per level
- Level goals and blockers are level data (ScriptableObjects)
- Idle **hint** that prefers moves firing specials, then moves creating them, then plain matches
- Score bonuses for broken blocker layers and created specials; activation flashes, special
  pop-in, blocker break animations and goal chips in the HUD

Levels and progression (Phase 3):

- **Level Editor** window (**JewelForge > Level Editor**): create, duplicate and reorder levels; edit board
  size, gem types, moves, seed, goals and star thresholds; paint starting gems and blocker layers;
  preview the generated board for any seed; validate; estimate difficulty by simulation
- Fifteen levels of rising difficulty, tuned with headless simulation (see
  [docs/PROJECT_STATUS.md](docs/PROJECT_STATUS.md))
- Level selection screen with sequential unlocks, 1-3 stars per level (score thresholds) and best scores
- Progress saved as JSON; missing files start fresh, damaged files are set aside and never crash the game
- Retry, Next Level and Levels buttons on the game-over card; Restart and Levels during play

Polish (Phase 4):

- Original procedural art and synthesized sound effects and music
- Particles, floating score and combo words, camera shake and a star reveal on the win card
- Music / Sound settings, saved between sessions
- Dedicated portrait and landscape layouts

<p align="center">
  <img src="docs/images/level-select.png" width="240" alt="Level selection">
  <img src="docs/images/win-card.png" width="240" alt="Level complete card">
  <img src="docs/images/settings.png" width="240" alt="Settings panel">
</p>

## Architecture at a glance

```
JewelForge.Core        Pure C# (noEngineReferences): board, matching, specials, blockers,
                       gravity, cascades, shuffling, scoring, goals, hints, session,
                       level layouts, validation, simulation, stars, progress rules
JewelForge.Gameplay    Unity layer: ScriptableObject configs, BoardView, input, HUD, level
                       selection, JSON progress store, camera
JewelForge.Editor      Content builder (sprites, prefabs, scene, sample levels), Level Editor, build scripts
Tests                  EditMode (rules + presentation math) and PlayMode (real scene)
```

A swap is fully resolved by the domain in one call, which returns a `SwapResult` describing
every step (swap, special activations, clears, blocker hits, created specials, falls, spawns,
cascades, reshuffle). The view replays it; the domain never waits on animations. Details: [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md).

## Getting started

Requirements: Unity **6000.7.0f1** (Unity 6.7 LTS), Git LFS.

```bash
git lfs install
git clone https://github.com/AhmetSah13/JewelForge.git
```

Open the project in Unity 6000.7.0f1 and play `Assets/_Project/Scenes/Game.unity`.

### Regenerating content

The scene, prefabs, configs, art and audio are generated by
`Assets/_Project/Scripts/Editor/GameContentBuilder.cs`:

1. **JewelForge > Setup > 1. Import TMP Essentials** (first time only)
2. **JewelForge > Setup > 2. Build Game Content**

Gameplay values (scoring, animation timings, defaults for new levels, a debug seed) live in
`Assets/_Project/Config/*.asset`; levels (board size, gem types, moves, seed, goals, stars, blocker
and starting-gem layouts) live in `Assets/_Project/Config/Levels/*.asset` and are edited with
**JewelForge > Level Editor**. Rebuilding content refreshes generated art, audio, prefabs and the scene but
never overwrites values tuned by a designer; sample levels are only created when missing, and
levels created in the editor are left alone.

### Running tests

In the Editor: **Window > General > Test Runner** (EditMode and PlayMode tabs).

From the command line with the Unity CLI (`unity`), the project's `com.unity.pipeline` package and an open Editor:

```bash
unity command test run --mode editor --filter-type assembly --filter JewelForge.Tests.EditMode
unity command test run --mode playmode --async-tests true --filter-type assembly --filter JewelForge.Tests.PlayMode
```

### Building

The **JewelForge > Build** menu writes to `Builds/` (git-ignored). Android and Web need the matching
Unity platform modules.

| Menu item | Output |
|---|---|
| Windows (Development) | `Builds/Windows/JewelForge.exe` |
| Windows (Release) | `Builds/WindowsRelease/JewelForge.exe` |
| Android APK (Release) | `Builds/Android/JewelForge.apk`, debug-signed unless a release keystore is set |
| Web (Release) | `Builds/Web/`; the server must send `Content-Encoding: br` for `.br` files |

### Known limitations

No profiling figures have been collected, and the game has not been tried on a physical phone or in
a mobile browser. The full list is in [docs/PROJECT_STATUS.md](docs/PROJECT_STATUS.md#known-limitations).

## Project layout

```
Assets/_Project/
  Art/            Generated sprites (gems, specials, UI, particles, backdrop)
  Audio/          Generated sound effects and music
  Config/         GameConfig, BoardConfig, TileTheme ScriptableObjects; Levels/ holds the level assets
  Prefabs/        Tile, Cell, Blocker and Flash prefabs
  Scenes/         Game.unity
  Scripts/Core/       Rules engine (no UnityEngine reference)
  Scripts/Gameplay/   Presentation, input, UI, composition root
  Scripts/Editor/     Content builder, Level Editor and build scripts
  Tests/EditMode/     Unit tests
  Tests/PlayMode/     Scene integration tests
docs/             Architecture, roadmap, status, asset licenses
```

## License

The original source code is released under the [MIT License](LICENSE).

The MIT License does not cover third-party material: the LiberationSans font (SIL Open Font
License 1.1) and the other TextMesh Pro resources in `Assets/TextMesh Pro`, or Unity and its
packages, which keep their own terms. See [docs/ASSET_LICENSES.md](docs/ASSET_LICENSES.md).
