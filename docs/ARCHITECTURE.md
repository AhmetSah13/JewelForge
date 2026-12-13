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
| `Tile` | Gem with a session-unique `Id` (lets the view track a gem as it moves) and a `Type` |
| `Board` | Grid storage only; no rules |
| `TileFactory` | Creates tiles from a seeded `IRandomSource` |
| `Pcg32Random` | PCG32 generator; identical sequences on every runtime (verified against reference outputs) |
| `MatchFinder` | Maximal horizontal/vertical runs of 3+; local `HasMatchAt` check |
| `MoveFinder` | Valid swaps (swap, local check, revert); deadlock detection |
| `BoardGenerator` | Fills without matches (per-cell type exclusion), retries until a valid move exists |
| `GravityResolver` | Compacts columns and refills from the top; reports falls and spawns |
| `BoardShuffler` | Fisher–Yates over the existing tiles until match-free and playable; regenerates as a fallback |
| `Match3Engine` | Validates a swap, resolves cascades, reshuffles on deadlock, returns a `SwapResult` |
| `ScoringRules` | `tiles × pointsPerTile × (cascadeIndex + 1)` |
| `GameSession` | Score, move budget, win/lose; the only API the presentation layer calls |
| `GameStateMachine` | Explicit transition table; illegal transitions throw |

### Resolve first, animate later

`Match3Engine.TrySwap` resolves the whole turn synchronously and returns a `SwapResult`:

```
SwapResult
 ├─ Outcome        Success | NoMatch | NotAdjacent | OutOfBounds | EmptyCell | InputLocked
 ├─ Move           (from, to)
 ├─ Cascades[]     CascadeStep: Matches, Cleared tiles, Gravity (Falls, Spawns), Score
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
    Resolving --> Won: score >= target
    Resolving --> Lost: moves == 0
    Won --> Initializing: restart
    Lost --> Initializing: restart
```

Input is accepted only in `Idle`. A rejected-but-attempted swap (`NoMatch`) also enters
`Resolving`, so the swap-back animation is protected by the same lock. Restart is not allowed
during `Resolving` (the transition table forbids it and the HUD disables the button).

### Determinism

A game is fully defined by its seed and the sequence of swaps. One `Pcg32Random` stream feeds
generation, refills and reshuffles in a fixed order. `Pcg32Random` is used instead of
`System.Random` because the latter's sequence is a runtime implementation detail. Tests cover
same-seed generation, different-seed divergence, reference outputs and full replays.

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
- **`HudView`** shows pushed values and raises `RestartRequested`; the score rolls up over time.
- **`CameraFitter`** sizes the orthographic camera so the board fits the band between the HUD
  bars for any aspect ratio, including safe-area insets.

### Configuration

| Asset | Contents |
|---|---|
| `BoardConfig` | Width, height, gem type count, optional fixed seed |
| `TileTheme` | Sprite and accent colour per gem type |
| `GameConfig` | References to the above, move limit, target score, points per tile, animation timings |

`GameConfig.CreateSessionSettings()` validates references and converts Unity-side config into
the engine-independent `GameSessionSettings`.

## Editor tooling

`GameContentBuilder.BuildAll()` regenerates, idempotently: procedural SDF sprites, configs,
prefabs, the `Game` scene (camera, board, input, EventSystem with `InputSystemUIInputModule`,
HUD canvas, controller) and build settings. Serialized references are assigned through
`SerializedObject` and fail loudly when null. Generating content from code keeps the scene
reproducible and reviewable in diffs.

Notable pitfall handled there: opening a new scene in `Single` mode unloads assets no scene
references, which destroys freshly generated prefabs held only by C# variables; the builder
opens the new scene before generating assets.

## Testing strategy

| Suite | Scope |
|---|---|
| EditMode (`JewelForge.Tests.EditMode`) | RNG reference values and determinism, match/move detection, generation invariants over 300 seeds, gravity/refill, cascades with scripted refills, overlapping runs, deadlock reshuffle and regeneration fallback, session rules and state machine, randomized play-throughs checking board invariants after every move, swipe and layout math |
| PlayMode (`JewelForge.Tests.PlayMode`) | Real `Game` scene: boot state, camera framing, valid and invalid swaps with view/model sync, input lock, restart determinism, game over panel, reshuffle playback |
