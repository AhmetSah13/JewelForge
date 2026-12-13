# Project Status

_Last updated: 2026-12-13_

**Current phase:** Phase 1 — Foundation & Core Gameplay — **complete**.
**Next:** Phase 2 — Special Tiles, Combos & Game Mechanics (not started).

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

## Verification (2026-12-13)

| Check | Result |
|---|---|
| Script compilation | Succeeded, 0 errors, 0 warnings from project code |
| EditMode tests (`JewelForge.Tests.EditMode`) | **61 / 61 passed** |
| PlayMode tests (`JewelForge.Tests.PlayMode`) | **8 / 8 passed** |
| Play Mode smoke test (Editor, driven through the Pipeline package) | Game boots to `Idle` with 64 gems; three real swaps resolved with cascades; a second request during playback was rejected with `InputLocked`; view and model matched cell by cell; no Console errors |
| Visual review | Portrait (1080x1920) and landscape (1920x1080) captures reviewed; game-over card reviewed |
| Windows development build | Succeeded: 0 errors, 0 warnings, 175.7 MB, `Builds/Windows/JewelForge.exe`; the player ran for 12 s with no errors in its log |

## Balance note

The default target (1500 points in 20 moves) comes from a simulation of 1000 games of 20 moves
with a random-valid-move policy on 8x8 / 6 types / 10 points per tile:

| min | p10 | p25 | median | p75 | p90 | max | mean |
|---|---|---|---|---|---|---|---|
| 650 | 960 | 1130 | 1390 | 1680 | 2020 | 3900 | 1448 |

A random player wins roughly 40% of games, so a player who picks moves deliberately should win
most of them. Deadlock reshuffles happened 8 times in 20,000 moves. Revisit when special gems
arrive in Phase 2.

## Known limitations

- Placeholder art is generated procedurally; no audio or particle effects yet (Phase 4).
- The HUD is portrait-first; in landscape the bars take a large share of the screen height.
- Android and Web builds were not produced in Phase 1 (planned for Phase 5); only the
  Windows development build was verified.
- On-device touch input has not been tested; touch goes through the same `<Pointer>` bindings
  as the mouse, which were exercised in the Editor.
- Rebuilding content with the builder resets `GameConfig` move limit and target score to the
  builder defaults.
