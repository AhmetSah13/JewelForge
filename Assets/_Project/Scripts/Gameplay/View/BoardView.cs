using System;
using System.Collections;
using System.Collections.Generic;
using JewelForge.Core;
using UnityEngine;
using UnityEngine.Pool;

namespace JewelForge.Gameplay
{
    /// <summary>
    /// Presents the board: owns the gem visuals and replays domain results (<see cref="SwapResult"/>)
    /// as animations. It never decides game rules; it only mirrors what the domain already did.
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        private const int InitialPoolCapacity = 64;
        private const int MaxPoolSize = 256;
        private const float ClearPopPhase = 0.25f;
        private const float ClearPopScale = 1.2f;

        [SerializeField] private TileView tilePrefab;
        [SerializeField] private SpriteRenderer cellPrefab;
        [SerializeField] private SpriteRenderer selectionMarker;
        [Tooltip("Optional sliced sprite drawn behind the cells; resized to the board on Build.")]
        [SerializeField] private SpriteRenderer frame;
        [SerializeField, Min(0f)] private float framePadding = 0.18f;
        [SerializeField, Min(0.1f)] private float cellSize = 1f;
        [Tooltip("Gem size relative to its cell.")]
        [SerializeField, Range(0.5f, 1f)] private float tileScale = 0.94f;
        [SerializeField] private Color cellColorA = new Color(0.165f, 0.192f, 0.376f, 1f);
        [SerializeField] private Color cellColorB = new Color(0.141f, 0.165f, 0.329f, 1f);

        [Header("Blockers and effects")]
        [Tooltip("Drawn over the gem of a cell that holds a blocker.")]
        [SerializeField] private SpriteRenderer blockerPrefab;
        [Tooltip("Tint per remaining layer count: element 0 for one layer, 1 for two, and so on.")]
        [SerializeField] private Color[] blockerLayerColors = { new Color(0.75f, 0.92f, 1f, 0.55f), new Color(0.55f, 0.8f, 1f, 0.8f), new Color(0.4f, 0.65f, 0.95f, 0.92f) };
        [Tooltip("Flash shown on cells cleared by a special gem.")]
        [SerializeField] private SpriteRenderer flashPrefab;

        private readonly Dictionary<int, TileView> _viewsById = new Dictionary<int, TileView>();
        private readonly List<SpriteRenderer> _cells = new List<SpriteRenderer>();
        private readonly List<MoveTween> _tweens = new List<MoveTween>();
        private readonly List<TileView> _clearing = new List<TileView>();
        private readonly List<SpriteRenderer> _flashPool = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> _fadingBlockers = new List<SpriteRenderer>();
        private readonly List<TileView> _createdViews = new List<TileView>();

        private TileView[,] _grid;
        private SpriteRenderer[,] _blockers;
        private int[,] _blockerLayers;
        private ObjectPool<TileView> _pool;
        private Transform _cellRoot;
        private Transform _tileRoot;
        private Transform _effectRoot;
        private TileTheme _theme;
        private AnimationSettings _animation;
        private BoardLayout _layout;
        private TileView _selectedView;
        private TileView _hintA;
        private TileView _hintB;
        private float _hintStartTime;

        /// <summary>A swap starts animating: true for the player's swap, false for the swap back after an invalid move.</summary>
        public event Action<bool> SwapAnimating;
        /// <summary>Special gems are about to fire (flashes start).</summary>
        public event Action<IReadOnlyList<SpecialActivation>> ActivationsPlaying;
        /// <summary>The gems of a cascade step start to clear.</summary>
        public event Action<CascadeStep> StepClearing;
        /// <summary>Blockers are hit and new special gems appear.</summary>
        public event Action<IReadOnlyList<BlockerHit>, IReadOnlyList<TilePlacement>> BlockersAndCreatedPlaying;
        /// <summary>The board starts to reshuffle after a deadlock.</summary>
        public event Action<ShuffleResult> ShufflePlaying;

        public BoardLayout Layout => _layout;
        public int ActiveTileCount => _viewsById.Count;
        public float CellSize => cellSize;
        public bool IsHintVisible => _hintA != null;

        /// <summary>Blocker layers currently shown at a cell (0 when none or not built).</summary>
        public int GetShownBlockerLayers(GridPosition position)
        {
            return _blockerLayers != null && IsInside(position) ? _blockerLayers[position.X, position.Y] : 0;
        }

        private readonly struct MoveTween
        {
            public readonly Transform Target;
            public readonly Vector3 From;
            public readonly Vector3 To;
            public readonly float Duration;

            public MoveTween(Transform target, Vector3 from, Vector3 to, float duration)
            {
                Target = target;
                From = from;
                To = to;
                Duration = duration;
            }
        }

        public void Initialize(TileTheme theme, AnimationSettings animation)
        {
            if (tilePrefab == null || cellPrefab == null || blockerPrefab == null || flashPrefab == null)
            {
                throw new InvalidOperationException($"{name}: tile, cell, blocker and flash prefabs must be assigned.");
            }

            _theme = theme != null ? theme : throw new ArgumentNullException(nameof(theme));
            _animation = animation ?? throw new ArgumentNullException(nameof(animation));

            if (_tileRoot == null)
            {
                _cellRoot = CreateChild("Cells");
                _tileRoot = CreateChild("Tiles");
                _effectRoot = CreateChild("Effects");
            }

            _pool ??= new ObjectPool<TileView>(
                createFunc: () => Instantiate(tilePrefab, _tileRoot),
                actionOnGet: view => view.gameObject.SetActive(true),
                actionOnRelease: view => view.gameObject.SetActive(false),
                actionOnDestroy: view => Destroy(view.gameObject),
                collectionCheck: false,
                defaultCapacity: InitialPoolCapacity,
                maxSize: MaxPoolSize);

            SetSelection(null);
        }

        /// <summary>Discards current visuals and mirrors <paramref name="board"/> exactly.</summary>
        public void Build(Board board)
        {
            if (_theme == null) throw new InvalidOperationException($"{name}: call Initialize before Build.");

            SetSelection(null);
            HideHint();
            ReleaseAllViews();
            StopEffects();

            _layout = new BoardLayout(board.Width, board.Height, cellSize);
            _grid = new TileView[board.Width, board.Height];
            RebuildCells();
            RebuildBlockers(board);
            if (frame != null)
            {
                frame.drawMode = SpriteDrawMode.Sliced;
                frame.size = _layout.Size + Vector2.one * (framePadding * 2f);
            }

            foreach (GridPosition position in board.AllPositions())
            {
                SpawnView(board[position], position, _layout.ToLocal(position));
            }
        }

        public bool TryGetGridPosition(Vector3 worldPoint, out GridPosition position)
        {
            if (_grid == null)
            {
                position = default;
                return false;
            }

            return _layout.TryToGrid(transform.InverseTransformPoint(worldPoint), out position);
        }

        public Bounds GetWorldBounds()
        {
            Vector3 size = Vector3.Scale(new Vector3(_layout.Size.x, _layout.Size.y, 0f), transform.lossyScale);
            return new Bounds(transform.position, size);
        }

        /// <summary>The gem currently shown at a cell (null when empty or not built).</summary>
        public TileView GetViewAt(GridPosition position)
        {
            return IsInside(position) ? _grid[position.X, position.Y] : null;
        }

        /// <summary>Pulses the two gems of a suggested move until <see cref="HideHint"/> or the next swap.</summary>
        public void ShowHint(SwapMove move)
        {
            HideHint();
            _hintA = GetViewAt(move.From);
            _hintB = GetViewAt(move.To);
            if (_hintA == null || _hintB == null)
            {
                HideHint();
                return;
            }

            _hintStartTime = Time.time;
        }

        public void HideHint()
        {
            if (_hintA != null && _hintA != _selectedView) _hintA.SetScaleFactor(1f);
            if (_hintB != null && _hintB != _selectedView) _hintB.SetScaleFactor(1f);
            _hintA = null;
            _hintB = null;
        }

        private void Update()
        {
            if (_hintA == null) return;

            float phase = (Time.time - _hintStartTime) * _animation.hintPulseFrequency * Mathf.PI * 2f;
            float factor = 1f + _animation.hintPulseAmplitude * (0.5f - 0.5f * Mathf.Cos(phase));
            _hintA.SetScaleFactor(factor);
            _hintB.SetScaleFactor(factor);
        }

        public Vector3 GetCellWorldPosition(GridPosition position)
        {
            return transform.TransformPoint(_layout.ToLocal(position));
        }

        public void SetSelection(GridPosition? position)
        {
            if (position.HasValue) HideHint();
            if (_selectedView != null)
            {
                _selectedView.SetScaleFactor(1f);
                _selectedView = null;
            }

            bool show = position.HasValue && _grid != null;
            if (selectionMarker != null)
            {
                selectionMarker.enabled = show;
                if (show) selectionMarker.transform.localPosition = _layout.ToLocal(position.Value);
            }

            if (!show) return;

            _selectedView = _grid[position.Value.X, position.Value.Y];
            if (_selectedView != null) _selectedView.SetScaleFactor(_animation.selectedScale);
        }

        /// <summary>Replays a swap result: the swap (and swap-back if invalid), each cascade and any reshuffle.</summary>
        public IEnumerator PlaySwap(SwapResult result)
        {
            if (result == null) throw new ArgumentNullException(nameof(result));
            if (!result.RequiresPlayback) yield break;

            SetSelection(null);
            HideHint();
            GridPosition from = result.Move.From;
            GridPosition to = result.Move.To;

            SwapAnimating?.Invoke(true);
            yield return AnimateSwap(from, to);
            SwapInGrid(from, to);

            if (!result.IsSuccess)
            {
                SwapAnimating?.Invoke(false);
                yield return AnimateSwap(from, to);
                SwapInGrid(from, to);
                yield break;
            }

            foreach (CascadeStep step in result.Cascades)
            {
                yield return PlayCascadeStep(step);
                if (_animation.cascadePause > 0f) yield return new WaitForSeconds(_animation.cascadePause);
            }

            if (result.Shuffle != null)
            {
                ShufflePlaying?.Invoke(result.Shuffle);
                yield return PlayShuffle(result.Shuffle);
            }
        }

        private IEnumerator AnimateSwap(GridPosition a, GridPosition b)
        {
            TileView viewA = _grid[a.X, a.Y];
            TileView viewB = _grid[b.X, b.Y];

            _tweens.Clear();
            if (viewA != null) _tweens.Add(new MoveTween(viewA.transform, _layout.ToLocal(a), _layout.ToLocal(b), _animation.swapDuration));
            if (viewB != null) _tweens.Add(new MoveTween(viewB.transform, _layout.ToLocal(b), _layout.ToLocal(a), _animation.swapDuration));
            yield return RunTweens(Easing.InOutCubic);
        }

        private IEnumerator PlayCascadeStep(CascadeStep step)
        {
            if (step.Activations.Count > 0)
            {
                ActivationsPlaying?.Invoke(step.Activations);
                yield return AnimateActivations(step.Activations);
            }

            _clearing.Clear();
            foreach (TilePlacement cleared in step.Cleared)
            {
                TileView view = DetachView(cleared.Position, cleared.Tile.Id);
                if (view != null) _clearing.Add(view);
            }

            StepClearing?.Invoke(step);
            yield return AnimateClear(_clearing);
            foreach (TileView view in _clearing) _pool.Release(view);
            _clearing.Clear();

            if (step.BlockerHits.Count > 0 || step.Created.Count > 0)
            {
                BlockersAndCreatedPlaying?.Invoke(step.BlockerHits, step.Created);
                yield return AnimateBlockersAndCreated(step.BlockerHits, step.Created);
            }

            _tweens.Clear();
            foreach (TileMove fall in step.Gravity.Falls)
            {
                TileView view = _grid[fall.From.X, fall.From.Y];
                _grid[fall.From.X, fall.From.Y] = null;
                _grid[fall.To.X, fall.To.Y] = view;
                if (view == null)
                {
                    Debug.LogError($"{name}: no view at {fall.From} for falling {fall.Tile}; visuals are out of sync.", this);
                    continue;
                }

                _tweens.Add(new MoveTween(view.transform, view.transform.localPosition, _layout.ToLocal(fall.To),
                    FallDuration(fall.From.Y - fall.To.Y)));
            }

            foreach (TileSpawn spawn in step.Gravity.Spawns)
            {
                Vector3 start = _layout.ToLocal(spawn.Position.X, spawn.Position.Y + spawn.DropDistance);
                TileView view = SpawnView(spawn.Tile, spawn.Position, start);
                _tweens.Add(new MoveTween(view.transform, start, _layout.ToLocal(spawn.Position), FallDuration(spawn.DropDistance)));
            }

            yield return RunTweens(Easing.OutBack);
        }

        private IEnumerator PlayShuffle(ShuffleResult shuffle)
        {
            var newGrid = new TileView[_layout.Width, _layout.Height];
            var placedIds = new HashSet<int>();
            _tweens.Clear();

            foreach (TilePlacement placement in shuffle.Placements)
            {
                Vector3 target = _layout.ToLocal(placement.Position);
                if (_viewsById.TryGetValue(placement.Tile.Id, out TileView view))
                {
                    _tweens.Add(new MoveTween(view.transform, view.transform.localPosition, target, _animation.shuffleDuration));
                }
                else
                {
                    // Regenerated board: new gems drop in from above.
                    Vector3 start = _layout.ToLocal(placement.Position.X, placement.Position.Y + _layout.Height);
                    view = SpawnView(placement.Tile, placement.Position, start);
                    _tweens.Add(new MoveTween(view.transform, start, target, _animation.shuffleDuration));
                }

                newGrid[placement.Position.X, placement.Position.Y] = view;
                placedIds.Add(placement.Tile.Id);
            }

            var stale = new List<int>();
            foreach (KeyValuePair<int, TileView> pair in _viewsById)
            {
                if (!placedIds.Contains(pair.Key)) stale.Add(pair.Key);
            }

            foreach (int id in stale)
            {
                _pool.Release(_viewsById[id]);
                _viewsById.Remove(id);
            }

            _grid = newGrid;
            yield return RunTweens(Easing.InOutCubic);
        }

        private IEnumerator AnimateClear(List<TileView> views)
        {
            float duration = _animation.clearDuration;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                float scale = t < ClearPopPhase
                    ? Mathf.Lerp(1f, ClearPopScale, t / ClearPopPhase)
                    : Mathf.Lerp(ClearPopScale, 0f, Easing.InQuad((t - ClearPopPhase) / (1f - ClearPopPhase)));

                foreach (TileView view in views)
                {
                    view.SetScaleFactor(scale);
                    view.SetAlpha(1f - Easing.InQuad(t));
                }

                yield return null;
            }
        }

        /// <summary>Animates every queued tween in one coroutine, so a phase costs one update loop.</summary>
        private IEnumerator RunTweens(Func<float, float> ease)
        {
            float longest = 0f;
            foreach (MoveTween tween in _tweens) longest = Mathf.Max(longest, tween.Duration);

            float elapsed = 0f;
            while (elapsed < longest)
            {
                elapsed += Time.deltaTime;
                foreach (MoveTween tween in _tweens)
                {
                    float t = Mathf.Clamp01(elapsed / tween.Duration);
                    tween.Target.localPosition = Vector3.LerpUnclamped(tween.From, tween.To, ease(t));
                }

                yield return null;
            }

            foreach (MoveTween tween in _tweens) tween.Target.localPosition = tween.To;
            _tweens.Clear();
        }

        private float FallDuration(int cells)
        {
            return Mathf.Max(_animation.minFallDuration, _animation.fallDurationPerCell * cells);
        }

        /// <summary>
        /// Flashes every cell each activation clears, sweeping outwards from the special gem, so the
        /// player can read which gem fired and how far it reached.
        /// </summary>
        private IEnumerator AnimateActivations(IReadOnlyList<SpecialActivation> activations)
        {
            var flashes = new List<(SpriteRenderer renderer, float delay)>();
            var flashed = new HashSet<GridPosition>();
            float longestDelay = 0f;
            foreach (SpecialActivation activation in activations)
            {
                Color accent = _theme.GetAccent(activation.Source);
                foreach (GridPosition cell in activation.Area)
                {
                    if (!flashed.Add(cell)) continue;

                    int distance = Mathf.Abs(cell.X - activation.Origin.X) + Mathf.Abs(cell.Y - activation.Origin.Y);
                    float delay = distance * _animation.activationSweepPerCell;
                    longestDelay = Mathf.Max(longestDelay, delay);
                    SpriteRenderer flash = GetFlash();
                    flash.transform.localPosition = _layout.ToLocal(cell);
                    flash.color = new Color(accent.r, accent.g, accent.b, 0f);
                    flashes.Add((flash, delay));
                }
            }

            float duration = _animation.activationFlashDuration;
            float elapsed = 0f;
            while (elapsed < longestDelay + duration)
            {
                elapsed += Time.deltaTime;
                foreach ((SpriteRenderer flash, float delay) in flashes)
                {
                    float t = Mathf.Clamp01((elapsed - delay) / duration);
                    Color color = flash.color;
                    color.a = t <= 0f ? 0f : 1f - Easing.InQuad(t);
                    flash.color = color;
                }

                yield return null;
            }

            StopEffects();
        }

        /// <summary>Updates hit blockers (destroyed ones fade out) and pops in newly created special gems.</summary>
        private IEnumerator AnimateBlockersAndCreated(IReadOnlyList<BlockerHit> hits, IReadOnlyList<TilePlacement> created)
        {
            _fadingBlockers.Clear();
            foreach (BlockerHit hit in hits)
            {
                SpriteRenderer blocker = _blockers[hit.Position.X, hit.Position.Y];
                _blockerLayers[hit.Position.X, hit.Position.Y] = hit.RemainingLayers;
                if (blocker == null) continue;

                if (hit.IsDestroyed)
                {
                    _fadingBlockers.Add(blocker);
                    _blockers[hit.Position.X, hit.Position.Y] = null;
                }
                else
                {
                    blocker.color = BlockerColor(hit.RemainingLayers);
                }
            }

            _createdViews.Clear();
            foreach (TilePlacement placement in created)
            {
                TileView view = SpawnView(placement.Tile, placement.Position, _layout.ToLocal(placement.Position));
                view.SetScaleFactor(0f);
                _createdViews.Add(view);
            }

            float duration = _animation.specialSpawnDuration;
            float elapsed = 0f;
            while (elapsed < duration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / duration);
                foreach (TileView view in _createdViews) view.SetScaleFactor(Easing.OutBack(t));
                foreach (SpriteRenderer blocker in _fadingBlockers)
                {
                    Color color = blocker.color;
                    color.a = Mathf.Min(color.a, 1f - t);
                    blocker.color = color;
                    blocker.transform.localScale = Vector3.one * Mathf.Lerp(1f, 1.25f, t);
                }

                yield return null;
            }

            foreach (TileView view in _createdViews) view.SetScaleFactor(1f);
            foreach (SpriteRenderer blocker in _fadingBlockers) Destroy(blocker.gameObject);
            _createdViews.Clear();
            _fadingBlockers.Clear();
        }

        private SpriteRenderer GetFlash()
        {
            foreach (SpriteRenderer flash in _flashPool)
            {
                if (!flash.gameObject.activeSelf)
                {
                    flash.gameObject.SetActive(true);
                    return flash;
                }
            }

            SpriteRenderer created = Instantiate(flashPrefab, _effectRoot);
            _flashPool.Add(created);
            return created;
        }

        private void StopEffects()
        {
            foreach (SpriteRenderer flash in _flashPool) flash.gameObject.SetActive(false);
        }

        private Color BlockerColor(int layers)
        {
            if (blockerLayerColors == null || blockerLayerColors.Length == 0) return Color.white;
            return blockerLayerColors[Mathf.Clamp(layers - 1, 0, blockerLayerColors.Length - 1)];
        }

        private void RebuildBlockers(Board board)
        {
            if (_blockers != null)
            {
                foreach (SpriteRenderer blocker in _blockers)
                {
                    if (blocker != null) Destroy(blocker.gameObject);
                }
            }

            _blockers = new SpriteRenderer[board.Width, board.Height];
            _blockerLayers = new int[board.Width, board.Height];
            foreach (GridPosition position in board.AllPositions())
            {
                int layers = board.GetBlockerLayers(position);
                _blockerLayers[position.X, position.Y] = layers;
                if (layers == 0) continue;

                SpriteRenderer blocker = Instantiate(blockerPrefab, _cellRoot);
                blocker.transform.localPosition = _layout.ToLocal(position);
                blocker.color = BlockerColor(layers);
                blocker.name = $"Blocker {position.X},{position.Y}";
                _blockers[position.X, position.Y] = blocker;
            }
        }

        private bool IsInside(GridPosition position)
        {
            return _grid != null
                   && position.X >= 0 && position.X < _layout.Width
                   && position.Y >= 0 && position.Y < _layout.Height;
        }

        private TileView SpawnView(Tile tile, GridPosition position, Vector3 localPosition)
        {
            TileView view = _pool.Get();
            view.Bind(tile, _theme.GetSprite(tile), _theme.GetOverlay(tile.Special), tileScale);
            view.transform.localPosition = localPosition;
            _viewsById[tile.Id] = view;
            _grid[position.X, position.Y] = view;
            return view;
        }

        /// <summary>Removes the view of <paramref name="tileId"/> at a cell from the lookup tables (not from the pool).</summary>
        private TileView DetachView(GridPosition position, int tileId)
        {
            TileView view = _grid[position.X, position.Y];
            if (view == null || view.TileId != tileId)
            {
                Debug.LogError($"{name}: expected tile #{tileId} at {position}; visuals are out of sync.", this);
                _viewsById.TryGetValue(tileId, out view);
            }

            _grid[position.X, position.Y] = null;
            _viewsById.Remove(tileId);
            return view;
        }

        private void SwapInGrid(GridPosition a, GridPosition b)
        {
            (_grid[a.X, a.Y], _grid[b.X, b.Y]) = (_grid[b.X, b.Y], _grid[a.X, a.Y]);
        }

        private void ReleaseAllViews()
        {
            foreach (TileView view in _viewsById.Values) _pool.Release(view);
            _viewsById.Clear();
        }

        private void RebuildCells()
        {
            int required = _layout.Width * _layout.Height;
            while (_cells.Count > required)
            {
                Destroy(_cells[_cells.Count - 1].gameObject);
                _cells.RemoveAt(_cells.Count - 1);
            }

            while (_cells.Count < required)
            {
                _cells.Add(Instantiate(cellPrefab, _cellRoot));
            }

            int index = 0;
            for (int y = 0; y < _layout.Height; y++)
            {
                for (int x = 0; x < _layout.Width; x++)
                {
                    SpriteRenderer cell = _cells[index++];
                    cell.transform.localPosition = _layout.ToLocal(x, y);
                    cell.color = (x + y) % 2 == 0 ? cellColorA : cellColorB;
                    cell.name = $"Cell {x},{y}";
                }
            }
        }

        private Transform CreateChild(string childName)
        {
            var child = new GameObject(childName).transform;
            child.SetParent(transform, false);
            return child;
        }
    }
}
