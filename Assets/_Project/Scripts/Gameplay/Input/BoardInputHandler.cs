using System;
using JewelForge.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace JewelForge.Gameplay
{
    /// <summary>
    /// Reads pointer input (mouse, pen or primary touch through the Input System's Pointer
    /// abstraction) and turns it into swap requests. Supports both tap-tap and swipe.
    /// It only reports intent; the domain decides whether a swap is legal.
    /// </summary>
    public sealed class BoardInputHandler : MonoBehaviour
    {
        [SerializeField] private Camera worldCamera;
        [SerializeField] private BoardView boardView;
        [Tooltip("Drag distance, in cells, that commits a swipe.")]
        [SerializeField, Range(0.1f, 1f)] private float swipeThresholdInCells = 0.35f;

        private InputAction _pressAction;
        private InputAction _pointAction;
        private GridPosition? _selected;
        private bool _dragging;
        private GridPosition _dragOrigin;
        private Vector3 _dragStartWorld;
        private bool _isLocked;

        /// <summary>Raised with (from, to) when the player asks to swap two cells.</summary>
        public event Action<GridPosition, GridPosition> SwapRequested;

        /// <summary>Raised with the selected cell, or null when the selection is cleared.</summary>
        public event Action<GridPosition?> SelectionChanged;

        /// <summary>While locked (e.g. during a cascade) input is ignored and the selection is cleared.</summary>
        public bool IsLocked
        {
            get => _isLocked;
            set
            {
                _isLocked = value;
                if (value)
                {
                    _dragging = false;
                    ClearSelection();
                }
            }
        }

        private void Awake()
        {
            if (worldCamera == null) worldCamera = Camera.main;
            if (boardView == null)
            {
                Debug.LogError($"{name}: BoardView reference is missing; input is disabled.", this);
                enabled = false;
            }
        }

        private void OnEnable()
        {
            _pressAction = new InputAction("BoardPress", InputActionType.Button, "<Pointer>/press");
            _pointAction = new InputAction("BoardPoint", InputActionType.Value, "<Pointer>/position", expectedControlType: "Vector2");
            _pressAction.Enable();
            _pointAction.Enable();
        }

        private void OnDisable()
        {
            _pressAction?.Dispose();
            _pointAction?.Dispose();
            _pressAction = null;
            _pointAction = null;
            _dragging = false;
        }

        private void Update()
        {
            if (_isLocked || worldCamera == null) return;

            if (_pressAction.WasPressedThisFrame())
            {
                HandlePress(PointerWorldPosition());
            }
            else if (_dragging && _pressAction.IsPressed())
            {
                HandleDrag(PointerWorldPosition());
            }

            if (_pressAction.WasReleasedThisFrame())
            {
                _dragging = false;
            }
        }

        private void HandlePress(Vector3 worldPosition)
        {
            if (!boardView.TryGetGridPosition(worldPosition, out GridPosition cell))
            {
                ClearSelection();
                return;
            }

            if (_selected.HasValue && _selected.Value.IsAdjacentTo(cell))
            {
                GridPosition from = _selected.Value;
                ClearSelection();
                SwapRequested?.Invoke(from, cell);
                return;
            }

            if (_selected.HasValue && _selected.Value == cell)
            {
                ClearSelection();
                return;
            }

            Select(cell);
            _dragging = true;
            _dragOrigin = cell;
            _dragStartWorld = worldPosition;
        }

        private void HandleDrag(Vector3 worldPosition)
        {
            Vector2 delta = worldPosition - _dragStartWorld;
            float threshold = swipeThresholdInCells * boardView.CellSize;
            if (!SwipeResolver.TryGetDirection(delta, threshold, out GridPosition direction)) return;

            _dragging = false;
            ClearSelection();
            SwapRequested?.Invoke(_dragOrigin, _dragOrigin + direction);
        }

        private Vector3 PointerWorldPosition()
        {
            Vector2 screen = _pointAction.ReadValue<Vector2>();
            Vector3 world = worldCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -worldCamera.transform.position.z));
            world.z = 0f;
            return world;
        }

        private void Select(GridPosition cell)
        {
            _selected = cell;
            SelectionChanged?.Invoke(cell);
        }

        private void ClearSelection()
        {
            if (!_selected.HasValue) return;
            _selected = null;
            SelectionChanged?.Invoke(null);
        }
    }
}
