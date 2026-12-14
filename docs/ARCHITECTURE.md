# Architecture

JewelForge separates **what happens** (rules, in pure C#) from **how it is shown** (Unity
views and animation). This document explains the layers, the main data flow and the reasons
behind the key decisions.

## Assemblies

```mermaid
graph TD
    Core["JewelForge.Core<br/>(noEngineReferences)"]
    Gameplay["JewelForge.Gameplay<br/>(UnityEngine, Input System, uGUI, TMP)"]
    Editor["JewelForge.Editor<br/>(Editor only)"]
    EditTests["JewelForge.Tests.EditMode"]
    PlayTests["JewelForge.Tests.PlayMode"]

    Gameplay --> Core
    Editor --> Gameplay
    Editor --> Core
    EditTests --> Core
    EditTests --> Gameplay
    PlayTests --> Gameplay
    PlayTests --> Core
```

| Assembly | Responsibility | Depends on |
|---|---|---|
| `JewelForge.Core` | Board model, match/move detection, generation, gravity, cascades, reshuffle, scoring, session and state machine | .NET only (`noEngineReferences: true`) |
| `JewelForge.Gameplay` | ScriptableObject configs, `BoardView`/`TileView`, pointer input, HUD, camera fitting, `GameController` composition root | Core, Input System, uGUI, TextMesh Pro |
| `JewelForge.Editor` | Procedural sprites, content builder (configs, prefabs, scene, build settings), build scripts | Core, Gameplay |

`noEngineReferences` makes the boundary compiler-enforced: Core cannot reference `UnityEngine`
by accident, so it stays unit-testable in milliseconds and portable (e.g. to a server-side
move validator later).

## Core (domain)

| Type | Role |
|---|---|
| `GridPosition` | Immutable cell coordinate; X = column, Y = row (0 = bottom, gravity pulls to Y = 0) |
| `Tile` | Immutable gem: session-unique `Id` (lets the view track a gem as it moves), `Type` and `Special` (`None`, rockets, bomb, colour bomb; the colour bomb has `Type = NoType` and never matches) |
| `Board` | Grid storage only: a tile and a blocker layer count per cell; no rules |
| `TileFactory` | Creates plain and special tiles; random types come from a seeded `IRandomSource` |
| `Pcg32Random` | PCG32 generator; identical sequences on every runtime (verified against reference outputs) |
| `MatchFinder` | Maximal horizontal/vertical runs of 3+; local `HasMatchAt` check |
| `MatchGroup` | Merges same-type runs that share cells into shapes and decides the special they create (5 in a row > L/T > 4 in a row) and its cell |
| `MoveFinder` | Valid swaps (match-making or special-activating), deadlock detection |
| `HintFinder` | Ranks valid swaps: activates specials > uses or creates a special > plain match |
| `SpecialEffects` | Geometry of every activation and combination (rows, columns, squares, colours) |
| `BoardGenerator` | Places designer-fixed starting gems, fills the rest without matches (per-cell type exclusion against every placed neighbour), retries until a valid move exists |
| `GravityResolver` | Compacts columns and refills from the top; reports falls and spawns |
| `BoardShuffler` | Fisher–Yates over the existing tiles until match-free and playable; regenerates as a fallback |
| `Match3Engine` | Validates a swap, resolves specials and cascades, reshuffles on deadlock, returns a `SwapResult` |
| `ClearPlan` (internal) | Cells one step clears; sets off every special inside them (chain reactions), then removes tiles and hits blockers |
| `ScoringRules` | `(tiles × pointsPerTile + blockerLayers × pointsPerLayer + specialsCreated × pointsPerSpecial) × (cascadeIndex + 1)` |
| `LevelGoal`, `GoalTracker` | Score / collect colour / clear blockers goals; progress is derived from the `SwapResult` log |
| `BlockerLayout` | Parses the readable blocker rows stored in level assets |
| `GameSession` | Level rules, score, move budget, goals, hints, win/lose; the only API the presentation layer calls |
| `GameStateMachine` | Explicit transition table; illegal transitions throw |
| `LayoutRows`, `TileLayout` | Readable per-cell layouts (top row first): editing helpers (get, set, resize keeping the bottom-left corner) and the starting-gem parser |
| `StarThresholds` | Score thresholds for the second and third star; a win always earns one |
| `PlayerProgress`, `LevelProgression` | Best stars and score per level id (never decrease, damaged values are sanitised); sequential unlocks |
| `LevelSimulator` | Plays a level headlessly with a random or hint policy; win rate, goal completion, score percentiles, star suggestions |
| `LevelValidator` | Exact checks (fixed seed playable, duplicate goals, star thresholds) and statistical ones (sampled seeds playable, every goal reached in simulation) |

### Special gems

A resolution step works on a `ClearPlan`:

1. Matches are grouped into shapes (`MatchGroup`); each shape may create a special.
2. All matched cells enter the plan. Every special inside the plan fires once, adding its area
   to the plan; cells added later are visited too, so chains need no recursion.
3. Tiles are removed, each cleared cell hits its blocker once, created specials are placed
   (preferring the swapped cells for the player's own match), then gravity runs.

Swapping a colour bomb with anything, or two rockets/bombs together, is valid without a match
and starts the turn with a combination step (`SpecialActivation.Partner` set). A single rocket
or bomb swapped with a plain gem still needs a match. Blockers belong to cells, not tiles, so
gravity and shuffles never move them.

### Resolve first, animate later

`Match3Engine.TrySwap` resolves the whole turn synchronously and returns a `SwapResult`:

```
SwapResult
 ├─ Outcome        Success | NoMatch | NotAdjacent | OutOfBounds | EmptyCell | InputLocked
 ├─ Move           (from, to)
 ├─ Cascades[]     CascadeStep: Matches, Activations, Cleared tiles, BlockerHits,
 │                Created specials, Gravity (Falls, Spawns), Score
 ├─ Shuffle        null, or final placement of every tile after a deadlock reshuffle
 └─ ScoreGained
```

The presentation replays this log. Benefits:

- Rules are testable without frames, coroutines or a scene.
- Animation timing can change freely without touching rules.
- The same log could drive replays, a headless simulation, or server validation.

The trade-off is that the domain state runs ahead of the visuals during playback; the session
therefore stays in `Resolving` until the view calls `CompleteResolution()`.

### Game flow

```mermaid
stateDiagram-v2
    [*] --> None
    None --> Initializing: StartNewGame
    Initializing --> Idle
    Idle --> Resolving: swap (success or no-match)
    Idle --> Initializing: restart
    Resolving --> Idle: CompleteResolution
    Resolving --> Won: every goal complete
    Resolving --> Lost: moves == 0
    Won --> Initializing: restart
    Lost --> Initializing: restart
```

The game opens on the level selection screen; the session stays in `None` until a level is chosen.
Input is accepted only in `Idle`. A rejected-but-attempted swap (`NoMatch`) also enters
`Resolving`, so the swap-back animation is protected by the same lock. Restart is not allowed
during `Resolving` (the transition table forbids it and the HUD disables the button).

### Levels, stars and progress

A level is data: board size, gem types, move limit, goals, star thresholds, optional fixed seed,
and two readable layouts (blocker layers and starting gems, one string per row). `GameSessionSettings`
validates everything once; starting gems that already form a match are rejected there, because the
generator only guarantees "no match" for the cells it fills itself.

Starting gems are placed first; every other cell excludes the types that would complete a run with
any placed neighbour (left, right, above or below). Without starting gems the cells to the right and
above are still empty, so the generator draws exactly the same numbers as in Phase 1 and 2: existing
seeds keep producing the same boards (covered by a test against the old algorithm).

Progress is keyed by a level's stable `levelId`, not by its index, so reordering levels in the
config does not move stars to another level. The first level is always unlocked; every other level
unlocks when the one before it in the play order has been won. Only wins are recorded: best stars
and best score are kept independently and never decrease. `PlayerProgress` holds these rules; the
Gameplay layer only stores them.

**Simulation is an estimate.** `LevelSimulator` plays with two scripted policies: a random valid
move and the greedy hint move. Their win rates rank levels against each other and drive star
suggestions; they are not real players' win rates and they do not prove that a level can or cannot
be solved. `LevelValidator` labels every check based on sampling as statistical.

### Determinism

A game is fully defined by its seed and the sequence of swaps. One `Pcg32Random` stream feeds
generation, refills and reshuffles in a fixed order. `Pcg32Random` is used instead of
`System.Random` because the latter's sequence is a runtime implementation detail. Tests cover
same-seed generation, different-seed divergence, reference outputs and full replays. Phase 2 rules
add no randomness: special cells, colour-bomb targets (most common colour, lowest type on ties)
and combination conversions follow the board scan order.

### Static state

The Core avoids static mutable fields. Unity 6.7's lifecycle analyzer (UAL0010) flags static
fields because they survive Play Mode entry when domain reload is disabled; the transition
table is a `switch` instead of a static dictionary. The one constant static table in Editor
code is marked `[NoAutoStaticsCleanup]` so it is not cleared.

## Gameplay (presentation)

```mermaid
sequenceDiagram
    participant Input as BoardInputHandler
    participant GC as GameController
    participant S as GameSession (Core)
    participant BV as BoardView
    participant HUD as HudView

    Input->>GC: SwapRequested(from, to)
    GC->>S: RequestSwap(from, to)
    S-->>HUD: MovesChanged / ScoreChanged (events)
    S-->>GC: StateChanged(Idle → Resolving) ⇒ input locked
    S->>GC: SwapResult
    GC->>BV: PlaySwap(result) (coroutine)
    BV-->>GC: playback finished
    GC->>S: CompleteResolution()
    S-->>GC: StateChanged(→ Idle / Won / Lost)
    GC->>HUD: ShowGameOver (if Won/Lost)
```

- **`GameController`** is the composition root: it builds the `GameSession` from `GameConfig`
  and wires events. It contains no rules.
- **`BoardView`** keeps a `TileView[,]` mirror and an id → view map, uses `ObjectPool<TileView>`
  and animates each phase (swap, clear, fall/spawn, shuffle) with one coroutine loop over a
  list of tweens. A mismatch between the expected tile id and the view at a cell is logged as
  an error instead of silently corrupting the board.
- **`BoardInputHandler`** binds `<Pointer>/press` and `<Pointer>/position` in code, so mouse,
  pen and primary touch share one path; it supports tap-tap and swipe and only reports intent.
- **`HudView`** shows pushed values and raises `RestartRequested`, `NextLevelRequested` and
  `LevelsRequested`; the score rolls up over time; the game-over card shows stars, "New best"
  and the Levels / Retry / Next buttons.
- **`LevelSelectView`** is a full-screen panel in the same scene. It instantiates one
  `LevelButtonView` per configured level from a template and raises `LevelChosen`; the controller
  decides what is unlocked (from `LevelProgression`) and locks board input while the panel is open.
- **`JsonProgressStore`** (behind `IProgressStore`) saves progress to
  `Application.persistentDataPath/progress.json` with `JsonUtility`. A missing file means a new
  player. A file that cannot be read (bad JSON, empty, unknown or newer format) is moved to
  `progress.json.corrupt` and the player starts fresh with a warning. Saves write a temporary file
  and then replace the old one. Tests inject their own store before `Start()`, so they never touch
  the real save.
- **`CameraFitter`** sizes the orthographic camera so the board fits the band between the HUD
  bars for any aspect ratio, including safe-area insets.

### Configuration

| Asset | Contents |
|---|---|
| `BoardConfig` | Defaults for new levels (width, height, gem types) and a debug seed that overrides every level |
| `TileTheme` | Sprite and accent colour per gem type; special overlays and the colour bomb sprite |
| `LevelConfig` | Progress id, display name, board size, gem types, optional fixed seed, move limit, goals, star thresholds, blocker rows (`.` or `1`-`3`) and starting-gem rows (`.` or a type digit), top row first |
| `GameConfig` | References to the above, ordered level list, scoring, animation and hint timings |

`GameConfig.CreateSessionSettings(level)` validates references and converts Unity-side
config into the engine-independent `GameSessionSettings`; `GameConfig.ValidateLevel` adds id checks
(set and unique) to `LevelValidator`; `GameSession.StartNewGame(settings, seed)`
switches levels without re-wiring events.

- **Hints:** `GameController` counts idle time in `Idle` and asks the session for a hint after
  `hintDelay`; `BoardView` pulses the two gems until the next selection or swap.
- **Playback of specials:** per step, `BoardView` flashes every activated cell (sweeping out from
  the special), pops the cleared gems, updates/fades blockers and pops in created specials,
  then plays gravity.

### Audio, settings, effects and layout

- **Feedback:** `BoardView` raises events while it replays a `SwapResult` (`SwapAnimating`,
  `ActivationsPlaying`, `StepClearing`, `BlockersAndCreatedPlaying`, `ShufflePlaying`).
  `BoardFeedback` answers them with pooled particle bursts, floating score and combo texts,
  camera shake and sound. It never touches rules or tile views.
- **Audio:** `AudioDirector` owns the music source and a small round-robin set of effect voices;
  clips and volumes come from the `AudioLibrary` asset, keyed by `SoundId`. The Music / Sound
  switches act as the gain layer: no Audio Mixer is used because one cannot be created from code.
- **Settings:** `SettingsView` edits `GameSettings`; `JsonSettingsStore` (behind `ISettingsStore`)
  saves them to `settings.json` on every change. A missing or damaged file gives the defaults.
  Board input is locked while the panel is open. Both stores write through `AtomicFile`.
- **Layout:** `ResponsiveLayout` applies portrait or landscape HUD rectangles written by the content
  builder. `BoardFraming` classifies the HUD panels as top/bottom bars or side columns and fits the
  board into the free area; `BackgroundFitter` keeps the backdrop covering the view. In portrait the
  canvas scaler uses `Expand`, so tall phones keep the full reference width.
- **Camera shake:** the camera is a child of a `CameraRig` that `CameraShake` moves, so the fitter
  (which sets the camera's local position) and the shake do not overwrite each other.

## Platform builds

`BuildScripts` holds the menu entry points. Two platform differences are handled explicitly:

- **Web:** `WebPersistencePostprocess` enables `autoSyncPersistentDataPath` in the generated
  `index.html`; without it, saves are lost on reload. The build fails if the line is missing.
- **Android:** `GameController` sets a 60 FPS target; the player otherwise runs at 30.

## Editor tooling

`GameContentBuilder.BuildAll()` regenerates, idempotently: procedural SDF sprites, audio, configs,
prefabs, the `Game` scene (camera, board, input, EventSystem with `InputSystemUIInputModule`,
HUD canvas, controller) and build settings. Designer data is never overwritten: existing
configs keep their values (only missing references are filled in) and sample levels are
created only when their assets do not exist. Serialized references are assigned through
`SerializedObject` and fail loudly when null. Generating content from code keeps the scene
reproducible and reviewable in diffs.

Levels: the fifteen shipped levels are defined in `SampleLevels.cs`. A sample asset is written
only when it does not exist; for an existing asset only unset values (empty id, star thresholds
left at 0) are filled in. Newly created samples are appended to the play order, a sample the
designer removed from the list stays removed, and levels created in the Level Editor are never
touched. Missing or duplicate ids are replaced with new random ids.

### Level Editor

`LevelEditorWindow` (IMGUI, **JewelForge > Level Editor**) edits the `GameConfig` play order and
the selected `LevelConfig` through `SerializedObject`, so every change supports Undo and marks the
asset dirty. The board canvas paints starting gems and blocker layers (layouts are resized keeping
the bottom-left corner, so painted cells keep their coordinates) or previews the board generated
for a seed. Validation and analysis call the same Core code the game uses. Asset operations
(`LevelAssetUtility`: create, duplicate with a new id, reorder, remove from the list, repair ids)
live outside the window so they are unit-tested. IMGUI was chosen over UI Toolkit or Graph
Toolkit because the tool is a grid painter plus a form; it needs no graph and no styling.

Notable pitfall handled there: opening a new scene in `Single` mode unloads assets no scene
references, which destroys freshly generated prefabs held only by C# variables; the builder
opens the new scene before generating assets.

## Testing strategy

| Suite | Scope |
|---|---|
| EditMode (`JewelForge.Tests.EditMode`) | RNG reference values and determinism, match/move detection, generation invariants over 300 seeds, gravity/refill, cascades with scripted refills, overlapping runs, deadlock reshuffle and regeneration fallback, session rules and state machine, randomized play-throughs checking board invariants after every move, swipe and layout math |
| EditMode, Phase 2 | Special creation per shape, single activations, chains, every combination, special-aware move detection, blocker hits and scoring, goal tracking, level validation, blocker layout parsing, hint ranking, randomized play-throughs with specials |
| PlayMode (`JewelForge.Tests.PlayMode`) | Real `Game` scene: boot state, camera framing, valid and invalid swaps with view/model sync (including specials), input lock, restart determinism, game over panel, reshuffle playback, colour bomb and combo playback, blocker display, hints, level navigation |
| EditMode, Phase 3 | Layout editing and parsing, generation with starting gems (and equality with the previous generator without them), settings validation, stars, progress rules and unlocks, simulation (determinism, ranking, cancel, star suggestion), validator (exact vs statistical findings), JSON store (round trip, missing, damaged, newer and hand-edited files), level config conversion and id validation, every shipped level validating without errors, Level Editor asset operations (unique ids on create and duplicate) |
| PlayMode, Phase 3 | Boot into level selection with only level 1 unlocked, locked levels cannot start, Levels button, a real win saving stars and unlocking level 2 (and surviving a scene reload with the same save file), a damaged save set aside at boot, Retry on the game-over card |
| EditMode, Phase 4 | Panel classification and board framing in both orientations, orientation detection, combo words, settings store (round trip, missing and damaged files), audio library completeness |
| PlayMode, Phase 4 | Sounds, particles and score text on a valid swap, settings locking the board and persisting switches, landscape side column, star reveal on the win card |
