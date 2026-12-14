# Project Status

_Last updated: 2026-12-14_

**Current phase:** Phases 5 and 6 (builds, verification, publication preparation) — merged and **closed**,
with the gaps listed below. No profiler data was obtained.
**Next:** no further development is planned. Published at
<https://github.com/AhmetSah13/JewelForge> with a v1.0.0 release (Windows build and test APK).

## Phases 5-6 deliverables

| Area | Status |
|---|---|
| Release builds for Windows, Android (APK) and Web; Windows development build | Done |
| Web saves: automatic IndexedDB synchronisation enabled by a build post-process | Fixed (progress was lost on reload) |
| Android frame rate set to 60 (the player defaulted to 30) | Fixed |
| Level grid clipped on 20:9 phones: the portrait canvas now expands | Fixed, with a PlayMode regression test |
| Application identifier `com.jewelforge.jewelforge` | Done |
| README, architecture notes, asset licences, status | Done |
| Profiling (CPU, GC, draw calls, memory) | **Not done** |
| Sprite atlas, Build Profiles, CI, demo video/GIF, hosted Web build, final code review | Dropped to close the project |

## Phases 5-6 verification (2026-12-14)

| Check | Result |
|---|---|
| EditMode tests (`JewelForge.Tests.EditMode`), final code | **265 / 265 passed** |
| PlayMode tests (`JewelForge.Tests.PlayMode`), final code | **23 / 23 passed** (22 + 1 new portrait layout test) |
| Windows release build | Succeeded: 0 errors, 0 warnings, 104.8 MB |
| Windows development build | Succeeded: 0 errors, 0 warnings, 179.1 MB |
| Web release build | Succeeded: 0 errors, 3 warnings (not analysed), 11.6 MB |
| Android release APK | Succeeded: 0 errors, 3 warnings (not analysed), 34.5 MB file |
| Web build, headless Chrome on the development PC | Level 1 won, Next opened level 2; progress and the music setting survived a page reload; no console errors |
| Android APK, emulator (1080x2400) | Tap and swipe moves; level 1 won with an earlier APK and still saved after installing the final one; level grid shows all three columns; frame time 16.7 ms (60 FPS) |
| Windows release build, isolated test copy | Boot, level selection, level 1 opened, settings written to disk, first swap applied |
| Saves | Windows player checks used a separate product name (and save folder); the player's `progress.json` matches its backup |

### Not verified

- **Profiler:** the single session captured only start-up frames and the input driver lost window
  focus before the first move, so there are no CPU, GC allocation, draw call or memory figures.
- **Windows player:** winning a level, moving to the next one and saving progress were not
  completed in a build (the save code is covered by PlayMode tests).
- No physical Android device and no mobile browser was used; audio was not judged by ear.

## Environment

| Item | Value |
|---|---|
| Unity | 6000.7.0f1 (Unity 6.7 LTS) |
| Template | Universal 2D (`com.unity.template.universal-2d` 8.0.4), URP 17.7.0 |
| Key packages | Input System 6.7.0, Test Framework 1.9.0, uGUI 2.7.0 (incl. TextMesh Pro), Pipeline 1.1.0 |
| Removed template packages | Visual Scripting, Version Control (collab-proxy), AI Navigation |
| Active input handling | Input System package only |
| Colour space | Linear |
| Version control | Git with Git LFS, hosted on GitHub |

## Phase 4 deliverables

| Area | Status |
|---|---|
| Procedural, original art: faceted gems, specials, ice blocker, stars, backdrop, panels, buttons, icons, particle sprites | Done |
| Procedural, original audio: 13 synthesized sound effects and a looping music track | Done |
| `AudioDirector`: music, pooled effect voices, repeat guard, ducking on win/lose | Done |
| Settings panel (Music / Sound switches), saved to `persistentDataPath/settings.json` | Done |
| Board effects: particle bursts, floating score and combo words, rising match pitch, camera shake, win confetti, ambient motes | Done |
| UI polish: framed panels, icon buttons, press/pop/punch animations, low-moves warning, goal check marks, sequential star reveal | Done |
| Separate portrait and landscape HUD layouts; level grid with 3 or 5 columns | Done |
| EditMode + PlayMode tests, real Play Mode verification, documentation | Done |

Left out on purpose: soft currency, boosters and a shop (game economy was removed from Phase 4 by
request); DOTween (the existing coroutine and `Easing` tweens cover the needs, so the project
avoids an Asset Store dependency).

## Phase 4 verification (2026-12-14)

| Check | Result |
|---|---|
| Script compilation and Console | Succeeded, 0 errors |
| EditMode tests (`JewelForge.Tests.EditMode`) | **265 / 265 passed** (252 from earlier phases + 13 new in `PresentationPolishTests`) |
| PlayMode tests (`JewelForge.Tests.PlayMode`) | **22 / 22 passed** (18 from earlier phases + 4 new in `PolishSceneTests`) |
| Play Mode, real scene at 1080x1920 and 1920x1080 | Level selection, board, a swap with 3 cascades (particles, floating texts, sounds, combo word), 3-star win card, music switched off in settings (written to a temporary folder), landscape gameplay and level selection; screenshots reviewed |
| Saves | Verification used temporary stores; the player's `progress.json` was not written and no real `settings.json` was created |
| Platform builds | Not repeated in this phase |

## Known limitations

- Audio was checked only by automated tests and playback counts; the mix has not been judged by ear.
- No Audio Mixer asset (mixers cannot be created from code): music and sound are on/off only.
- No pause screen. The font is the stock TMP LiberationSans with an outline and shadow material.
- Win confetti is drawn in world space, so the game-over overlay partly dims it.
- The APK is signed with the debug keystore: fine for sideloading, not for a store.
- The Web build is Brotli-compressed without a decompression fallback: the server must send
  `Content-Encoding: br`. Hosts that cannot (for example GitHub Pages) need the fallback enabled.
- Touch input was tested in the Android emulator only, not on a physical device.
- Builds and Play Mode can write glyphs into or clear the dynamic TMP font asset
  (`LiberationSans SDF.asset`); discard that change before committing.
- Simulated win rates and difficulty labels come from scripted policies (random and greedy hint);
  they rank levels but are not real-player win rates, and no check proves a level solvable.
  Levels 2-15 are labelled Hard or Very hard *for the greedy policy*; play-testing with people
  has not been done.
- Only wins are saved; a loss records nothing (no attempt counter or best score for lost games).
- The save file is a plain JSON file on the device: it is not protected against editing (values
  are only sanitised). Cloud save and multiple profiles are not supported.
- Safe saves use `File.Replace`; saving and reloading was checked in the Windows Editor, the Web
  build and the Android emulator.
- Blockers are overlay-type (ice) only and boards are rectangular; board masks, new blocker types
  and special gems as starting tiles were left out on purpose.
- The HUD's goal counters and score update when a swap is resolved by the domain, so they can
  run slightly ahead of the board animation (the score counter rolls up to soften this).
- A single rocket or bomb cannot be fired by swapping it with a plain gem; it needs a match
  (or another special) — a deliberate rule choice, documented in ARCHITECTURE.md.
- Goals are capped at three chips in the HUD; the domain supports more.

## Phase 3 deliverables

| Area | Status |
|---|---|
| Per-level board size (3-12), gem types (3-6), optional fixed seed, star thresholds and a stable progress id | Done |
| Starting gems painted per cell (`tileRows`); the generator places them first and fills the rest without matches | Done |
| Level Editor window: level list (new, duplicate with a new id, reorder, remove from play order), all settings, goals, paintable board (gems, random, blocker 1-3, erase), generated-board preview per seed, Undo | Done |
| Validation: exact checks and clearly labelled sampled (statistical) checks; "Validate all levels" | Done |
| Difficulty analysis: hint and random policies, win rates, goal completion, difficulty label, suggested stars | Done |
| Fifteen levels (the three Phase 2 levels unchanged plus twelve new ones) | Done |
| Level selection screen in the Game scene: unlocks, stars, best scores, total stars | Done |
| Sequential unlocks, 1-3 stars from score thresholds, best score and stars kept per level | Done |
| JSON progress (`persistentDataPath/progress.json`): missing file = new player, unreadable file moved to `.corrupt`, values sanitised, save via temporary file | Done |
| Game-over card with stars, "New best", Levels / Retry / Next; Restart and Levels in the bottom bar (the free `<` `>` level arrows were removed) | Done |
| Content builder keeps designer data: existing levels only get unset values (id, stars), new samples are appended, editor-made levels are untouched | Done |
| EditMode + PlayMode tests, real Play Mode verification, documentation | Done |

Out of scope on purpose (not scheduled): board masks, new blocker types, special gems as starting tiles.

### Validation: what is exact and what is not

| Check | Kind |
|---|---|
| Layout shape and characters, gem types in play, blocker layers, goals that need blockers, star threshold order | Exact (the level cannot load otherwise) |
| Starting gems that already form a match | Exact |
| Level id missing or used twice in the config | Exact |
| A fixed seed that cannot produce a starting board with a valid move | Exact (that one board is generated) |
| Duplicate goals, stars not set or below the score goal | Exact (warnings) |
| Random seeds that cannot produce a playable board | **Statistical**: 30 sampled seeds; passing is no guarantee |
| A goal never reached / no game won in simulation | **Statistical** warning: may be unreachable, not proven |

No check proves that a level is solvable; the simulated policies are not real players.

## Levels

Win rates from 300 seeds per policy on the shipped assets (`BalanceShipped` scratch script,
not committed). "Hint" always plays the suggested move: greedy, it prefers specials but never
plans ahead. The rates rank levels against each other; they are **not** expected real-player win
rates, and difficulty labels are relative to that policy (a deliberate player should do better).

| Level | Board, gem types | Moves | Goals | Random policy | Hint policy | Label | Stars (2 / 3) |
|---|---|---|---|---|---|---|---|
| 1 First Sparks | 8x8, 6 | 20 | 1,500 points, 15 Ember | 46% | 92% | Easy | 1,750 / 2,250 |
| 2 Frozen Garden | 8x8, 6 | 30 | clear 20 ice, 1,500 points | 31% | 57% | Hard | 3,850 / 4,950 |
| 3 Crystal Vault | 8x8, 6 | 30 | clear 16 ice, 18 Tide, 2,500 points | 24% | 57% | Hard | 3,750 / 4,950 |
| 4 Amber Steps | 8x8, 6 | 21 | 25 Amber, 2,000 points | 10% | 55% | Hard | 2,500 / 3,100 |
| 5 Narrow Pass | 7x9, 5 | 20 | clear 14 ice (bottom rows), 25 Leaf | 5% | 55% | Hard | 4,100 / 6,250 |
| 6 Mosaic | 8x8, 6 | 20 | 30 Ember, 30 Tide (checker of starting gems) | 11% | 52% | Hard | 2,950 / 3,650 |
| 7 Deep Freeze | 8x8, 6 | 35 | clear 22 ice (bottom), 2,500 points | 2% | 44% | Hard | 4,300 / 5,700 |
| 8 Twin Towers | 9x9, 6 | 34 | clear 18 ice (two columns), 20 Orchid | 4% | 39% | Very hard | 5,450 / 7,100 |
| 9 Ember Core | 8x8, 6 | 27 | clear 16 ice (3-layer core), 24 Ember, 3,000 points | 12% | 43% | Hard | 3,650 / 4,750 |
| 10 Checkerboard | 9x9, 5 | 27 | clear 41 ice (checker), 3,500 points | 1% | 38% | Very hard | 10,750 / 14,400 |
| 11 Tide Locks | 8x8, 6 | 24 | clear 12 ice, 25 Tide | 7% | 34% | Very hard | 3,600 / 4,650 |
| 12 Glacier Wall | 9x8, 6 | 30 | clear 24 ice (layered wall), 4,000 points | 3% | 34% | Very hard | 4,950 / 6,100 |
| 13 Prism Field | 7x7, 6 | 20 | 22 Leaf, 22 Orchid, 2,200 points | 4% | 29% | Very hard | 2,400 / 2,750 |
| 14 Frozen Forge | 9x9, 6 | 34 | clear 17 ice (layered centre, 35 layers), 25 Frost, 4,500 points | 1% | 27% | Very hard | 6,700 / 8,750 |
| 15 Heart of the Forge | 9x9, 6 | 37 | clear 24 ice (layered ring), 30 Ember, 5,000 points | 1% | 20% | Very hard | 7,400 / 9,050 |

Moves and layouts of levels 4-15 were tuned in four simulation rounds (150 seeds each) towards a
falling hint-policy curve; small local bumps (level 9 vs 8) are within the sampling noise of ±5-6
points. Star thresholds are the hint policy's median and 85th-percentile winning scores, rounded up
to 50. Levels 1-3 keep their Phase 2 values; only their star thresholds and ids were added.

## Phase 3 verification (2026-12-13)

| Check | Result |
|---|---|
| Script compilation and Console | Succeeded, 0 errors. Console: 0 errors; the only warnings are the expected "damaged save set aside" messages from the store tests (temporary folders) |
| EditMode tests (`JewelForge.Tests.EditMode`) | **252 / 252 passed** (96 from Phases 1-2 + 156 new test cases, re-run on the final code; parameterised tests count each case: 60 generation seeds, 40 old-vs-new generator seeds, 15 shipped levels, 5 damaged save files) |
| PlayMode tests (`JewelForge.Tests.PlayMode`) | **18 / 18 passed** (13 from Phases 1-2, two of them updated for the new flow; 5 new) |
| Content builder | Rebuilt after setting level 1's move limit to 77 and adding an editor-made level at position 4: both kept (value, position, id), twelve new levels appended, existing levels only gained the new fields with their previous values; then restored |
| Level Editor (driven through its own code paths) | New level created, starting gems and 2- and 3-layer blockers painted, goals set, validation reported "stars not set", analysis (100 games per policy) suggested stars which were applied, validation then clean, assets saved and re-read from disk, duplicate got a new id and copied the layouts; the test levels were removed afterwards. Layout and preview screenshots reviewed |
| Play Mode, real scene and real save file | Started with no save: level selection showed only level 1 unlocked, 0/45 stars. Level 1 played from its button with hinted moves at normal speed: won in 11 moves (1,530 points, 1 star, "New best", Next offered), 0 view/model mismatches, `progress.json` written. Retry restarted level 1 (20 moves, score 0); Levels showed levels 1-2 unlocked; level 2 started from its button (8x8, 20 ice); a locked level 3 click was ignored. After leaving and re-entering Play Mode the selection loaded level 2 unlocked, 1 star and "Best 1,530" on level 1. The save file created by this check was deleted afterwards |
| Damaged save at boot | Covered by a PlayMode test with a real `JsonProgressStore` (file moved to `.corrupt`, game starts fresh) |
| Platform builds | Not repeated in this phase (as agreed) |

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
| README, ARCHITECTURE, ROADMAP, PROJECT_STATUS | Done |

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

