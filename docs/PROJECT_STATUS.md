# Project Status

_Last updated: 2026-12-13_

**Current phase:** Phase 2 — Special Tiles, Combos & Game Mechanics — **complete**.
**Next:** Phase 3 — Level Editor & Level Progression (not started).

## Environment

| Item | Value |
|---|---|
| Unity | 6000.7.0f1 (Unity 6.7 LTS) |
| Template | Universal 2D (`com.unity.template.universal-2d` 8.0.4), URP 17.7.0 |
| Key packages | Input System 6.7.0, Test Framework 1.9.0, uGUI 2.7.0 (incl. TextMesh Pro), Pipeline 1.1.0 |
| Removed template packages | Visual Scripting, Version Control (collab-proxy), AI Navigation |
| Active input handling | Input System package only |
| Colour space | Linear |
| Version control | Local Git repository with Git LFS (no remote yet) |

## Phase 2 deliverables

| Area | Status |
|---|---|
| Match shapes grouped from runs (`MatchGroup`): 4 in a row, L/T/+, 5 in a row | Done |
| Special gems: horizontal/vertical rocket, bomb (3x3), colour bomb | Done |
| Combinations: rocket+rocket, rocket+bomb, bomb+bomb, colour bomb + gem/rocket/bomb/colour bomb | Done |
| Chain activation inside a step; special-aware move validation and deadlock detection | Done |
| Breakable layered blockers (ice, 1-3 layers) stored per cell, as level data | Done |
| Goals: score, collect gems of a colour, clear all blockers; several per level | Done |
| Hint after idle time, ranking moves that fire or create specials first | Done |
| Scoring for broken blocker layers and created specials | Done |
| Presentation: special overlays and colour-bomb sprite, activation flashes, special pop-in, blocker updates, goal chips, level navigation, "Next Level" on a win | Done |
| `LevelConfig` ScriptableObjects; three sample levels | Done |
| Content builder no longer overwrites tuned configs; sample levels created only when missing | Done |
| EditMode + PlayMode tests, real Play Mode verification, documentation | Done |

### Sample levels

| Level | Moves | Goals | Blockers |
|---|---|---|---|
| 1 First Sparks | 20 | 1,500 points, collect 15 Ember | none |
| 2 Frozen Garden | 30 | clear all blockers, 1,500 points | 20 cells (4 with two layers) |
| 3 Crystal Vault | 30 | clear all blockers, collect 18 Tide, 2,500 points | 16 cells (4 with two layers) |

## Phase 2 verification (2026-12-13)

| Check | Result |
|---|---|
| Script compilation | Succeeded, 0 errors; Console 0 errors, 0 warnings after the final run |
| EditMode tests (`JewelForge.Tests.EditMode`) | **96 / 96 passed** (61 from Phase 1 + 35 new) |
| PlayMode tests (`JewelForge.Tests.PlayMode`) | **14 / 14 passed** (8 from Phase 1 + 6 new) |
| Play Mode, real scene (driven through the Pipeline package) | One of each special shown on the blocker level; rocket+bomb combination cleared 39 gems and hit 13 blocker layers; level 1 played with hinted moves at normal speed was won in 10 moves (5 specials created: both rockets and a bomb, 2 activations, 1 combination), with 0 view/model mismatches after every move and "Next Level" offered; clicking it loaded level 2; the automatic hint appeared after ~5 s idle; 12 moves on level 2 reduced the blocker cells from 20 to 6, with the view matching the board; no Console errors |
| Content builder | Rebuilt after setting a level's move limit to 77 and points per tile to 13: both values were kept (then restored) |
| Platform builds | Not repeated in this phase (as agreed) |

## Phase 2 balance

Each level was simulated for 300 seeds with two policies: a random valid move, and always
taking the hint (`BalanceLevels` scratch script, not committed).

| Level | Random policy win rate | Hint policy win rate |
|---|---|---|
| 1 First Sparks | 46% | 92% |
| 2 Frozen Garden | 31% | 57% |
| 3 Crystal Vault | 24% | 57% |

The random policy mirrors the Phase 1 calibration (about 40% wins for the default level), and
difficulty rises from level 1 to 3. A deliberate player, who also aims specials at blockers,
should beat the hint policy.

## Known limitations

- Placeholder art is generated procedurally; no audio or particle effects yet (Phase 4).
- The HUD is portrait-first; in landscape the bars take a large share of the screen height.
- Android and Web builds were not produced (planned for Phase 5); the Windows build was last
  verified in Phase 1 and was not rebuilt in Phase 2.
- On-device touch input has not been tested; touch goes through the same `<Pointer>` bindings
  as the mouse, which were exercised in the Editor.
- Levels can be switched freely from the HUD; there is no unlock flow or saved progress (Phase 3).
- The HUD's goal counters and score update when a swap is resolved by the domain, so they can
  run slightly ahead of the board animation (the score counter rolls up to soften this).
- A single rocket or bomb cannot be fired by swapping it with a plain gem; it needs a match
  (or another special) — a deliberate rule choice, documented in ARCHITECTURE.md.
- Blockers are overlay-type (ice): they never stop gravity. Blockers that occupy a cell and
  block falling gems would need diagonal refill rules and are left for later phases.
- Goals are capped at three chips in the HUD; the domain supports more.

## Phase 1 deliverables

| Area | Status |
|---|---|
| Project setup, packages, `.gitignore`, `.gitattributes` (LFS), asmdefs | Done |
| Core engine: generation, matching, swaps, invalid-swap revert, gravity, refill, cascades | Done |
| Valid-move detection, deadlock detection, reshuffle (+ regeneration fallback) | Done |
| Seeded deterministic generation (PCG32) | Done |
| Score (cascade multiplier), move limit, target score, win/lose | Done |
| Game state machine, event-driven session, input lock during resolution | Done |
| ScriptableObject configuration (board, theme, game rules, animation) | Done |
| Generated scene, prefabs, configs and placeholder art | Done |
| Mouse/touch input (tap-tap and swipe), selection/swap/clear/fall/shuffle animations | Done |
| HUD: score with progress, moves, target, seed, restart, game-over panel; safe area; aspect fitting | Done |
| EditMode + PlayMode tests, Play Mode smoke test, Windows development build | Done |
| README, CLAUDE.md, ARCHITECTURE, ROADMAP, PROJECT_STATUS | Done |

## Phase 1 verification (2026-12-13)

| Check | Result |
|---|---|
| Script compilation | Succeeded, 0 errors, 0 warnings from project code |
| EditMode tests (`JewelForge.Tests.EditMode`) | **61 / 61 passed** |
| PlayMode tests (`JewelForge.Tests.PlayMode`) | **8 / 8 passed** |
| Play Mode smoke test (Editor, driven through the Pipeline package) | Game boots to `Idle` with 64 gems; three real swaps resolved with cascades; a second request during playback was rejected with `InputLocked`; view and model matched cell by cell; no Console errors |
| Visual review | Portrait (1080x1920) and landscape (1920x1080) captures reviewed; game-over card reviewed |
| Windows development build | Succeeded: 0 errors, 0 warnings, 175.7 MB, `Builds/Windows/JewelForge.exe`; the player ran for 12 s with no errors in its log |

## Phase 1 balance note

The default target (1500 points in 20 moves) comes from a simulation of 1000 games of 20 moves
with a random-valid-move policy on 8x8 / 6 types / 10 points per tile:

| min | p10 | p25 | median | p75 | p90 | max | mean |
|---|---|---|---|---|---|---|---|
| 650 | 960 | 1130 | 1390 | 1680 | 2020 | 3900 | 1448 |

A random player wins roughly 40% of games, so a player who picks moves deliberately should win
most of them. Deadlock reshuffles happened 8 times in 20,000 moves. Superseded by the Phase 2
balance above, which covers special gems and goals.

