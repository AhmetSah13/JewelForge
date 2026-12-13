using System;
using System.Collections.Generic;
using JewelForge.Core;
using JewelForge.Gameplay;
using UnityEditor;
using UnityEngine;

namespace JewelForge.Editor
{
    /// <summary>
    /// Visual level editor: the level list of a <see cref="GameConfig"/> (create, duplicate, reorder),
    /// every level setting, a paintable board (starting gems and blocker layers), a preview of the
    /// generated board for any seed, validation and a simulation-based difficulty analysis.
    /// Edits go through <see cref="SerializedObject"/>, so they support Undo and mark assets dirty.
    /// </summary>
    public sealed class LevelEditorWindow : EditorWindow
    {
        private enum Brush
        {
            Gem,
            RandomGem,
            Blocker,
            EraseBlocker
        }

        private enum CanvasMode
        {
            Layout,
            Preview
        }

        private const float ListWidth = 230f;
        private const float MinCellSize = 18f;
        private const float MaxCellSize = 56f;
        private const float MaxCanvasHeight = 460f;
        private const int MinAnalysisGames = 10;
        private const int MaxAnalysisGames = 2000;
        private const string StatisticalNote = " (sampled estimate, not a proof)";

        private readonly string[] _brushLabels = { "Gem", "Random gem", "Blocker", "Erase blocker" };
        private readonly string[] _canvasModeLabels = { "Layout", "Preview generated board" };

        [SerializeField] private GameConfig config;
        [SerializeField] private int selectedIndex;
        [SerializeField] private Brush brush;
        [SerializeField] private int brushGemType;
        [SerializeField] private int brushLayers = 1;
        [SerializeField] private CanvasMode canvasMode;
        [SerializeField] private int previewSeed = 1;
        [SerializeField] private int analysisGames = LevelSimulator.DefaultGames;

        private LevelConfig _levelAsset;
        private SerializedObject _level;
        private Vector2 _listScroll;
        private Vector2 _detailScroll;

        // Results derived from the current level data; cleared whenever it changes.
        private List<ValidationIssue> _issues;
        private SimulationReport _hintReport;
        private SimulationReport _randomReport;
        private Board _previewBoard;
        private string _previewError;
        private List<string> _allLevelsSummary;

        [MenuItem("JewelForge/Level Editor")]
        public static LevelEditorWindow Open()
        {
            var window = GetWindow<LevelEditorWindow>("Level Editor");
            window.minSize = new Vector2(760f, 520f);
            return window;
        }

        /// <summary>Opens the editor on a specific level of the config (also used by tools).</summary>
        public static LevelEditorWindow Open(GameConfig gameConfig, int levelIndex)
        {
            LevelEditorWindow window = Open();
            window.config = gameConfig;
            window.Select(levelIndex);
            return window;
        }

        private void OnEnable()
        {
            if (config == null) config = AssetDatabase.LoadAssetAtPath<GameConfig>(GameContentBuilder.GameConfigPath);
            Undo.undoRedoPerformed += OnUndoRedo;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
        }

        private void OnUndoRedo()
        {
            _level?.Update();
            InvalidateResults();
            Repaint();
        }

        private void OnGUI()
        {
            config = (GameConfig)EditorGUILayout.ObjectField("Game Config", config, typeof(GameConfig), false);
            if (config == null)
            {
                EditorGUILayout.HelpBox("Assign a Game Config, or run JewelForge > Setup > 2. Build Game Content.", MessageType.Info);
                return;
            }

            EditorGUILayout.BeginHorizontal();
            DrawLevelList();
            DrawSelectedLevel();
            EditorGUILayout.EndHorizontal();
        }

        // --- Level list

        private void DrawLevelList()
        {
            EditorGUILayout.BeginVertical(GUILayout.Width(ListWidth));
            EditorGUILayout.LabelField($"Levels ({config.LevelCount})", EditorStyles.boldLabel);

            _listScroll = EditorGUILayout.BeginScrollView(_listScroll, EditorStyles.helpBox);
            for (int i = 0; i < config.LevelCount; i++)
            {
                LevelConfig level = config.Levels[i];
                string label = level != null ? $"{i + 1}. {level.DisplayName}" : $"{i + 1}. (missing)";
                bool selected = i == selectedIndex;
                if (GUILayout.Toggle(selected, label, EditorStyles.miniButton) && !selected) Select(i);
            }

            EditorGUILayout.EndScrollView();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("New")) Select(IndexOf(LevelAssetUtility.CreateLevel(config)));
            using (new EditorGUI.DisabledScope(SelectedLevel == null))
            {
                if (GUILayout.Button("Duplicate")) Select(IndexOf(LevelAssetUtility.DuplicateLevel(config, SelectedLevel)));
            }

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Move up")) Select(LevelAssetUtility.MoveLevel(config, selectedIndex, -1));
            if (GUILayout.Button("Move down")) Select(LevelAssetUtility.MoveLevel(config, selectedIndex, 1));
            EditorGUILayout.EndHorizontal();

            using (new EditorGUI.DisabledScope(config.LevelCount == 0))
            {
                if (GUILayout.Button("Remove from play order") && ConfirmRemove())
                {
                    LevelAssetUtility.RemoveFromConfig(config, selectedIndex);
                    Select(Mathf.Min(selectedIndex, config.LevelCount - 1));
                }
            }

            EditorGUILayout.Space();
            if (GUILayout.Button("Validate all levels")) ValidateAllLevels();
            if (_allLevelsSummary != null)
            {
                foreach (string line in _allLevelsSummary) EditorGUILayout.LabelField(line, EditorStyles.miniLabel);
            }

            if (GUILayout.Button("Save assets")) AssetDatabase.SaveAssets();
            EditorGUILayout.EndVertical();
        }

        private bool ConfirmRemove()
        {
            LevelConfig level = SelectedLevel;
            string name = level != null ? level.DisplayName : "this entry";
            return EditorUtility.DisplayDialog("Remove level",
                $"Remove '{name}' from the play order? The asset is kept and can be added back.", "Remove", "Cancel");
        }

        private void ValidateAllLevels()
        {
            _allLevelsSummary = new List<string>();
            try
            {
                for (int i = 0; i < config.LevelCount; i++)
                {
                    LevelConfig level = config.Levels[i];
                    EditorUtility.DisplayProgressBar("Validating levels", level != null ? level.DisplayName : "(missing)", (float)i / config.LevelCount);
                    if (level == null)
                    {
                        _allLevelsSummary.Add($"{i + 1}. missing asset: error");
                        continue;
                    }

                    List<ValidationIssue> issues = config.ValidateLevel(level);
                    int errors = issues.FindAll(issue => issue.Severity == IssueSeverity.Error).Count;
                    _allLevelsSummary.Add($"{i + 1}. {level.DisplayName}: {errors} errors, {issues.Count - errors} warnings");
                }
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        // --- Selected level

        private LevelConfig SelectedLevel =>
            config != null && selectedIndex >= 0 && selectedIndex < config.LevelCount ? config.Levels[selectedIndex] : null;

        private void Select(int index)
        {
            selectedIndex = Mathf.Max(0, index);
            _levelAsset = null;
            _level = null;
            InvalidateResults();
            GUI.FocusControl(null);
        }

        private int IndexOf(LevelConfig level)
        {
            for (int i = 0; i < config.LevelCount; i++)
            {
                if (config.Levels[i] == level) return i;
            }

            return selectedIndex;
        }

        private void InvalidateResults()
        {
            _issues = null;
            _hintReport = null;
            _randomReport = null;
            _previewBoard = null;
            _previewError = null;
        }

        private void DrawSelectedLevel()
        {
            EditorGUILayout.BeginVertical();
            LevelConfig level = SelectedLevel;
            if (level == null)
            {
                EditorGUILayout.HelpBox("Select a level, or create one with New.", MessageType.Info);
                EditorGUILayout.EndVertical();
                return;
            }

            if (_levelAsset != level || _level == null)
            {
                _levelAsset = level;
                _level = new SerializedObject(level);
                InvalidateResults();
            }

            _level.Update();
            _detailScroll = EditorGUILayout.BeginScrollView(_detailScroll);

            DrawHeader(level);
            DrawSettings();
            if (_level.ApplyModifiedProperties()) InvalidateResults();

            DrawCanvasSection(level);
            DrawValidation(level);
            DrawAnalysis(level);

            EditorGUILayout.EndScrollView();
            EditorGUILayout.EndVertical();
        }

        private void DrawHeader(LevelConfig level)
        {
            EditorGUILayout.BeginHorizontal();
            EditorGUILayout.LabelField(level.name, EditorStyles.boldLabel);
            if (GUILayout.Button("Select asset", GUILayout.Width(100f)))
            {
                Selection.activeObject = level;
                EditorGUIUtility.PingObject(level);
            }

            EditorGUILayout.EndHorizontal();
            EditorGUILayout.SelectableLabel($"Progress id: {level.LevelId}", EditorStyles.miniLabel, GUILayout.Height(EditorGUIUtility.singleLineHeight));
        }

        private void DrawSettings()
        {
            EditorGUILayout.PropertyField(_level.FindProperty("displayName"));

            EditorGUILayout.LabelField("Board", EditorStyles.boldLabel);
            SerializedProperty width = _level.FindProperty("width");
            SerializedProperty height = _level.FindProperty("height");
            int oldWidth = width.intValue;
            int oldHeight = height.intValue;
            int newWidth = EditorGUILayout.IntSlider("Width", oldWidth, LevelConfig.MinBoardSize, LevelConfig.MaxBoardSize);
            int newHeight = EditorGUILayout.IntSlider("Height", oldHeight, LevelConfig.MinBoardSize, LevelConfig.MaxBoardSize);
            if (newWidth != oldWidth || newHeight != oldHeight)
            {
                // Layouts keep their bottom-left corner, so painted cells keep their coordinates.
                SetRows("blockerRows", LayoutRows.Resize(GetRows("blockerRows"), oldWidth, oldHeight, newWidth, newHeight));
                SetRows("tileRows", LayoutRows.Resize(GetRows("tileRows"), oldWidth, oldHeight, newWidth, newHeight));
                width.intValue = newWidth;
                height.intValue = newHeight;
            }

            int themeTypes = config.TileTheme != null ? config.TileTheme.Count : GameSessionSettings.MinTileTypes;
            SerializedProperty types = _level.FindProperty("tileTypeCount");
            int newTypes = EditorGUILayout.IntSlider("Gem types", types.intValue, GameSessionSettings.MinTileTypes,
                Mathf.Max(GameSessionSettings.MinTileTypes, themeTypes));
            if (newTypes != types.intValue) types.intValue = newTypes;

            SerializedProperty useFixedSeed = _level.FindProperty("useFixedSeed");
            EditorGUILayout.PropertyField(useFixedSeed, new GUIContent("Fixed seed"));
            if (useFixedSeed.boolValue) EditorGUILayout.PropertyField(_level.FindProperty("fixedSeed"), new GUIContent("Seed"));

            EditorGUILayout.PropertyField(_level.FindProperty("moveLimit"));
            EditorGUILayout.PropertyField(_level.FindProperty("goals"), true);

            EditorGUILayout.PropertyField(_level.FindProperty("twoStarScore"), new GUIContent("Two stars at"));
            EditorGUILayout.PropertyField(_level.FindProperty("threeStarScore"), new GUIContent("Three stars at"));
        }

        // --- Board canvas

        private void DrawCanvasSection(LevelConfig level)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Board layout", EditorStyles.boldLabel);
            canvasMode = (CanvasMode)GUILayout.Toolbar((int)canvasMode, _canvasModeLabels);

            if (canvasMode == CanvasMode.Layout)
            {
                DrawBrushTools(level);
            }
            else
            {
                EditorGUILayout.BeginHorizontal();
                int seed = EditorGUILayout.IntField("Preview seed", level.UseFixedSeed ? level.FixedSeed : previewSeed);
                if (!level.UseFixedSeed && seed != previewSeed)
                {
                    previewSeed = seed;
                    _previewBoard = null;
                }

                using (new EditorGUI.DisabledScope(level.UseFixedSeed))
                {
                    if (GUILayout.Button("Next seed", GUILayout.Width(90f)))
                    {
                        previewSeed++;
                        _previewBoard = null;
                    }
                }

                EditorGUILayout.EndHorizontal();
                EnsurePreview(level);
                if (_previewError != null) EditorGUILayout.HelpBox(_previewError, MessageType.Error);
            }

            DrawCanvas(level);
        }

        private void DrawBrushTools(LevelConfig level)
        {
            brush = (Brush)GUILayout.Toolbar((int)brush, _brushLabels);
            if (brush == Brush.Gem)
            {
                EditorGUILayout.BeginHorizontal();
                for (int type = 0; type < level.TileTypeCount && config.TileTheme != null && type < config.TileTheme.Count; type++)
                {
                    Sprite sprite = config.TileTheme.GetSprite(type);
                    Rect rect = GUILayoutUtility.GetRect(36f, 36f, GUILayout.Width(36f), GUILayout.Height(36f));
                    if (type == brushGemType) EditorGUI.DrawRect(rect, new Color(1f, 0.75f, 0.1f, 0.9f));
                    DrawSprite(new Rect(rect.x + 3f, rect.y + 3f, rect.width - 6f, rect.height - 6f), sprite);
                    if (Event.current.type == EventType.MouseDown && rect.Contains(Event.current.mousePosition))
                    {
                        brushGemType = type;
                        Event.current.Use();
                    }
                }

                GUILayout.FlexibleSpace();
                EditorGUILayout.EndHorizontal();
                brushGemType = Mathf.Clamp(brushGemType, 0, level.TileTypeCount - 1);
            }
            else if (brush == Brush.Blocker)
            {
                brushLayers = EditorGUILayout.IntSlider("Layers", brushLayers, 1, GameSessionSettings.MaxBlockerLayers);
            }

            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Clear starting gems")) SetRowsAndApply("tileRows", Array.Empty<string>());
            if (GUILayout.Button("Clear blockers")) SetRowsAndApply("blockerRows", Array.Empty<string>());
            EditorGUILayout.EndHorizontal();
            EditorGUILayout.HelpBox("Click or drag on the board to paint. '?' cells get a random gem when the level starts.", MessageType.None);
        }

        private void DrawCanvas(LevelConfig level)
        {
            int width = level.Width;
            int height = level.Height;
            float available = Mathf.Max(100f, position.width - ListWidth - 60f);
            float cell = Mathf.Clamp(Mathf.Min(available / width, MaxCanvasHeight / height), MinCellSize, MaxCellSize);

            Rect area = GUILayoutUtility.GetRect(width * cell, height * cell, GUILayout.Width(width * cell), GUILayout.Height(height * cell));
            Event current = Event.current;

            if (current.type == EventType.Repaint)
            {
                for (int y = 0; y < height; y++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        Rect cellRect = new Rect(area.x + x * cell, area.y + (height - 1 - y) * cell, cell, cell);
                        DrawCell(level, x, y, cellRect);
                    }
                }
            }

            bool painting = canvasMode == CanvasMode.Layout && current.button == 0 &&
                            (current.type == EventType.MouseDown || current.type == EventType.MouseDrag) && area.Contains(current.mousePosition);
            if (painting)
            {
                int x = Mathf.Clamp(Mathf.FloorToInt((current.mousePosition.x - area.x) / cell), 0, width - 1);
                int row = Mathf.Clamp(Mathf.FloorToInt((current.mousePosition.y - area.y) / cell), 0, height - 1);
                Paint(level, x, height - 1 - row);
                current.Use();
            }
        }

        private void DrawCell(LevelConfig level, int x, int y, Rect rect)
        {
            Rect inner = new Rect(rect.x + 1f, rect.y + 1f, rect.width - 2f, rect.height - 2f);
            EditorGUI.DrawRect(inner, new Color(0.16f, 0.19f, 0.32f, 1f));

            int blockerLayers;
            if (canvasMode == CanvasMode.Preview)
            {
                if (_previewBoard == null || x >= _previewBoard.Width || y >= _previewBoard.Height) return;

                Tile tile = _previewBoard[x, y];
                if (tile != null && config.TileTheme != null) DrawSprite(Shrink(inner, 0.12f), config.TileTheme.GetSprite(tile));
                blockerLayers = _previewBoard.GetBlockerLayers(new GridPosition(x, y));
            }
            else
            {
                char gem = LayoutRows.GetCell(level.TileRows, level.Width, level.Height, x, y);
                int type = gem - '0';
                if (gem != LayoutRows.EmptyCell && config.TileTheme != null && type >= 0 && type < config.TileTheme.Count)
                {
                    DrawSprite(Shrink(inner, 0.12f), config.TileTheme.GetSprite(type));
                }
                else
                {
                    GUI.Label(inner, gem == LayoutRows.EmptyCell ? "?" : gem.ToString(), CenteredLabel(new Color(1f, 1f, 1f, 0.3f)));
                }

                char blocker = LayoutRows.GetCell(level.BlockerRows, level.Width, level.Height, x, y);
                blockerLayers = blocker == LayoutRows.EmptyCell ? 0 : blocker - '0';
            }

            if (blockerLayers > 0)
            {
                EditorGUI.DrawRect(inner, new Color(0.6f, 0.9f, 1f, 0.18f + 0.14f * blockerLayers));
                GUI.Label(inner, blockerLayers.ToString(), CenteredLabel(Color.white));
            }
        }

        private void Paint(LevelConfig level, int x, int y)
        {
            string property;
            char value;
            switch (brush)
            {
                case Brush.Gem: property = "tileRows"; value = (char)('0' + brushGemType); break;
                case Brush.RandomGem: property = "tileRows"; value = LayoutRows.EmptyCell; break;
                case Brush.Blocker: property = "blockerRows"; value = (char)('0' + brushLayers); break;
                default: property = "blockerRows"; value = LayoutRows.EmptyCell; break;
            }

            string[] rows = GetRows(property);
            if (LayoutRows.GetCell(rows, level.Width, level.Height, x, y) == value) return; // no undo step for repaints

            string[] painted = LayoutRows.SetCell(rows, level.Width, level.Height, x, y, value);
            SetRowsAndApply(property, LayoutRows.IsEmpty(painted) ? Array.Empty<string>() : painted);
        }

        private string[] GetRows(string propertyName)
        {
            SerializedProperty rows = _level.FindProperty(propertyName);
            var values = new string[rows.arraySize];
            for (int i = 0; i < values.Length; i++) values[i] = rows.GetArrayElementAtIndex(i).stringValue;
            return values;
        }

        private void SetRows(string propertyName, string[] values)
        {
            SerializedProperty rows = _level.FindProperty(propertyName);
            rows.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) rows.GetArrayElementAtIndex(i).stringValue = values[i];
        }

        private void SetRowsAndApply(string propertyName, string[] values)
        {
            _level.Update();
            SetRows(propertyName, values);
            if (_level.ApplyModifiedProperties()) InvalidateResults();
            Repaint();
        }

        private void EnsurePreview(LevelConfig level)
        {
            if (_previewBoard != null || _previewError != null) return;

            try
            {
                var session = new GameSession(config.CreateSessionSettings(level));
                session.StartNewGame(level.UseFixedSeed ? level.FixedSeed : previewSeed);
                _previewBoard = session.Board;
            }
            catch (InvalidOperationException exception)
            {
                _previewError = exception.Message;
            }
        }

        // --- Validation and analysis

        private void DrawValidation(LevelConfig level)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Validation", EditorStyles.boldLabel);
            if (GUILayout.Button("Validate level"))
            {
                try
                {
                    EditorUtility.DisplayProgressBar("Validating", level.DisplayName, 0.5f);
                    _issues = config.ValidateLevel(level);
                }
                finally
                {
                    EditorUtility.ClearProgressBar();
                }
            }

            if (_issues == null) return;

            if (_issues.Count == 0)
            {
                EditorGUILayout.HelpBox("No issues found. Sampled checks are estimates: they do not prove the level can be solved.", MessageType.Info);
            }

            foreach (ValidationIssue issue in _issues)
            {
                string text = issue.Message + (issue.IsStatistical ? StatisticalNote : string.Empty);
                EditorGUILayout.HelpBox(text, issue.Severity == IssueSeverity.Error ? MessageType.Error : MessageType.Warning);
            }
        }

        private void DrawAnalysis(LevelConfig level)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Difficulty analysis (simulation)", EditorStyles.boldLabel);
            EditorGUILayout.BeginHorizontal();
            analysisGames = Mathf.Clamp(EditorGUILayout.IntField("Games per policy", analysisGames), MinAnalysisGames, MaxAnalysisGames);
            if (GUILayout.Button("Analyze", GUILayout.Width(90f))) RunAnalysis(level);
            EditorGUILayout.EndHorizontal();

            if (_hintReport == null || _randomReport == null) return;

            LevelDifficulty difficulty = LevelSimulator.Classify(_hintReport.WinRate);
            EditorGUILayout.LabelField("Estimated difficulty", difficulty.ToString(), EditorStyles.boldLabel);
            DrawReport("Hint policy (greedy, prefers specials)", _hintReport);
            DrawReport("Random valid move", _randomReport);

            IReadOnlyList<LevelConfig.GoalEntry> goals = level.Goals;
            for (int g = 0; g < goals.Count && g < _hintReport.GoalCompletions.Length; g++)
            {
                EditorGUILayout.LabelField($"Goal {g + 1} ({goals[g].kind}) completed",
                    $"hint {_hintReport.GoalCompletionRate(g):P0}, random {_randomReport.GoalCompletionRate(g):P0}");
            }

            if (LevelSimulator.TrySuggestStars(_hintReport, out StarThresholds suggested))
            {
                EditorGUILayout.BeginHorizontal();
                EditorGUILayout.LabelField("Suggested stars", $"two at {suggested.TwoStars}, three at {suggested.ThreeStars}");
                if (GUILayout.Button("Apply", GUILayout.Width(60f)))
                {
                    _level.Update();
                    _level.FindProperty("twoStarScore").intValue = suggested.TwoStars;
                    _level.FindProperty("threeStarScore").intValue = suggested.ThreeStars;
                    _level.ApplyModifiedProperties();
                    _issues = null;
                }

                EditorGUILayout.EndHorizontal();
            }

            string fixedSeedNote = level.UseFixedSeed ? " The level uses a fixed seed, so every hint game is identical." : string.Empty;
            EditorGUILayout.HelpBox(
                "Simulated policies compare levels with each other. They are not real players' win rates and they do not prove " +
                "that a level can or cannot be solved." + fixedSeedNote, MessageType.None);
        }

        private static void DrawReport(string label, SimulationReport report)
        {
            EditorGUILayout.LabelField(label,
                $"win {report.WinRate:P0} of {report.GamesPlayed}, moves left on win {report.AverageMovesLeftOnWin:F1}, " +
                $"median score {report.MedianScore}{(report.FailedGenerations > 0 ? $", {report.FailedGenerations} boards failed" : string.Empty)}" +
                $"{(report.Cancelled ? " (cancelled)" : string.Empty)}");
        }

        private void RunAnalysis(LevelConfig level)
        {
            GameSessionSettings settings;
            try
            {
                settings = config.CreateSessionSettings(level);
            }
            catch (InvalidOperationException exception)
            {
                _issues = new List<ValidationIssue> { new ValidationIssue(IssueSeverity.Error, exception.Message) };
                return;
            }

            int? fixedSeed = level.UseFixedSeed ? level.FixedSeed : (int?)null;
            int games = analysisGames;
            try
            {
                _hintReport = LevelSimulator.Run(settings, SimulationPolicy.Hint, games, fixedSeed,
                    onGameFinished: done => !EditorUtility.DisplayCancelableProgressBar("Analyzing", $"Hint policy {done}/{games}", 0.5f * done / games));
                _randomReport = LevelSimulator.Run(settings, SimulationPolicy.RandomMove, games, fixedSeed,
                    onGameFinished: done => !EditorUtility.DisplayCancelableProgressBar("Analyzing", $"Random policy {done}/{games}", 0.5f + 0.5f * done / games));
            }
            finally
            {
                EditorUtility.ClearProgressBar();
            }
        }

        // --- Drawing helpers

        private static void DrawSprite(Rect rect, Sprite sprite)
        {
            if (sprite == null || sprite.texture == null) return;

            Texture2D texture = sprite.texture;
            Rect source = sprite.textureRect;
            var uv = new Rect(source.x / texture.width, source.y / texture.height, source.width / texture.width, source.height / texture.height);
            GUI.DrawTextureWithTexCoords(rect, texture, uv);
        }

        private static Rect Shrink(Rect rect, float fraction)
        {
            float dx = rect.width * fraction;
            float dy = rect.height * fraction;
            return new Rect(rect.x + dx, rect.y + dy, rect.width - 2f * dx, rect.height - 2f * dy);
        }

        private static GUIStyle CenteredLabel(Color color)
        {
            var style = new GUIStyle(EditorStyles.boldLabel) { alignment = TextAnchor.MiddleCenter };
            style.normal.textColor = color;
            return style;
        }
    }
}
