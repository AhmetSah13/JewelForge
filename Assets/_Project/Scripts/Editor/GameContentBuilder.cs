using System;
using System.Collections.Generic;
using System.IO;
using JewelForge.Core;
using JewelForge.Gameplay;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

namespace JewelForge.Editor
{
    /// <summary>
    /// Builds every generated asset of the prototype from code: art, ScriptableObject configs,
    /// prefabs, the Game scene and build settings. Idempotent: re-running regenerates the same
    /// content, so the scene can always be rebuilt from source instead of hand-edited.
    /// </summary>
    public static class GameContentBuilder
    {
        public const string Root = "Assets/_Project";
        public const string ScenePath = Root + "/Scenes/Game.unity";
        public const string GameConfigPath = ConfigFolder + "/GameConfig.asset";

        private const string TileArtFolder = Root + "/Art/Tiles";
        private const string SharedArtFolder = Root + "/Art/Shared";
        private const string ConfigFolder = Root + "/Config";
        private const string PrefabFolder = Root + "/Prefabs";
        private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string UnlitSpriteMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

        // Sorting orders inside the default sorting layer.
        private const int FrameSortingOrder = -10;
        private const int CellSortingOrder = 0;
        private const int SelectionSortingOrder = 5;
        private const int TileSortingOrder = 10;
        private const int TileOverlaySortingOrder = 11;
        private const int BlockerSortingOrder = 12;
        private const int FlashSortingOrder = 15;

        private const string SpecialArtFolder = Root + "/Art/Specials";
        private const string LevelFolder = ConfigFolder + "/Levels";

        // HUD layout at the 1080x1920 reference resolution.
        private const int MaxGoalChips = 3;
        private const float TopBarGoalsShare = 0.33f;
        private const float GameOverButtonSpacing = 300f;
        private const int LevelSelectColumns = 3;

        private static readonly Vector2 GameOverButtonSize = new Vector2(280f, 130f);
        private static readonly Vector2 LevelButtonSize = new Vector2(300f, 340f);

        private static readonly Vector2 ReferenceResolution = new Vector2(1080f, 1920f);

        /// <summary>Colour tokens for the UI and scene ("deep indigo backdrop, warm gold accent").</summary>
        private static class Palette
        {
            public static readonly Color Background = ProceduralSprites.ColorFromHex("#141833");
            public static readonly Color PanelDark = ProceduralSprites.ColorFromHex("#1C2246");
            public static readonly Color PanelMid = ProceduralSprites.ColorFromHex("#283063");
            public static readonly Color PanelLight = ProceduralSprites.ColorFromHex("#3B4580");
            public static readonly Color Accent = ProceduralSprites.ColorFromHex("#F2B21E");
            public static readonly Color TextPrimary = Color.white;
            public static readonly Color TextSecondary = ProceduralSprites.ColorFromHex("#AEB6E0");
            public static readonly Color TextOnAccent = ProceduralSprites.ColorFromHex("#1C2246");
            public static readonly Color Overlay = new Color(0.03f, 0.04f, 0.1f, 0.72f);
            public static readonly Color StarMissing = ProceduralSprites.ColorFromHex("#3A4170");
        }

        /// <summary>Font sizes at the 1080x1920 reference resolution.</summary>
        private static class TypeScale
        {
            public const float Caption = 32f;
            public const float Body = 40f;
            public const float Heading = 72f;
            public const float Display = 96f;
        }

        private sealed class GeneratedArt
        {
            public Sprite[] Gems;
            public Sprite Cell;
            public Sprite Selection;
            public Sprite Panel;
            public Sprite RocketHorizontal;
            public Sprite RocketVertical;
            public Sprite BombOverlay;
            public Sprite ColorBomb;
            public Sprite Blocker;
            public Sprite StarIcon;
        }

        private sealed class GeneratedPrefabs
        {
            public TileView Tile;
            public SpriteRenderer Cell;
            public SpriteRenderer Blocker;
            public SpriteRenderer Flash;
        }

        [MenuItem("JewelForge/Setup/1. Import TMP Essentials")]
        public static bool ImportTmpEssentials()
        {
            if (File.Exists(TmpSettingsPath)) return false;

            TMP_PackageResourceImporter.ImportResources(importEssentials: true, importExamples: false, interactive: false);
            return true;
        }

        /// <summary>The TMP Essentials package ships a font .meta in an outdated importer format; re-save it once.</summary>
        [MenuItem("JewelForge/Setup/Upgrade TMP Font Meta")]
        public static void UpgradeTmpFontMeta()
        {
            const string fontPath = "Assets/TextMesh Pro/Fonts/LiberationSans.ttf";
            if (File.Exists(fontPath))
            {
                AssetDatabase.ForceReserializeAssets(new[] { fontPath }, ForceReserializeAssetsOptions.ReserializeMetadata);
            }
        }

        [MenuItem("JewelForge/Setup/2. Build Game Content")]
        public static string BuildAll()
        {
            if (!File.Exists(TmpSettingsPath))
            {
                throw new InvalidOperationException("TMP Essentials are missing. Run 'JewelForge/Setup/1. Import TMP Essentials' first.");
            }

            // Open the new scene first: replacing the open scene unloads assets that nothing in a scene
            // references, which would destroy the freshly generated prefabs/sprites held only by C# variables.
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            UpgradeTmpFontMeta();
            EnsureFolder(TileArtFolder);
            EnsureFolder(SharedArtFolder);
            EnsureFolder(SpecialArtFolder);
            EnsureFolder(ConfigFolder);
            EnsureFolder(LevelFolder);
            EnsureFolder(PrefabFolder);
            EnsureFolder(Path.GetDirectoryName(ScenePath)?.Replace('\\', '/'));

            GeneratedArt art = GenerateArt();
            GameConfig config = CreateConfigs(art);
            GeneratedPrefabs prefabs = CreatePrefabs(art);
            BuildScene(scene, config, prefabs, art);
            ConfigureProject();
            RemoveTemplateSamples();
            AssetDatabase.SaveAssets();

            return $"Built {ScenePath} with {art.Gems.Length} gem types and {config.LevelCount} levels.";
        }

        private static GeneratedArt GenerateArt()
        {
            var gems = new Sprite[ProceduralSprites.Gems.Length];
            for (int i = 0; i < gems.Length; i++)
            {
                ProceduralSprites.GemDefinition gem = ProceduralSprites.Gems[i];
                gems[i] = ProceduralSprites.CreateGem($"{TileArtFolder}/Gem_{i}_{gem.Name}.png", gem);
            }

            return new GeneratedArt
            {
                Gems = gems,
                Cell = ProceduralSprites.CreateCell($"{SharedArtFolder}/Cell.png"),
                Selection = ProceduralSprites.CreateSelectionRing($"{SharedArtFolder}/SelectionRing.png"),
                Panel = ProceduralSprites.CreatePanel($"{SharedArtFolder}/RoundedPanel.png"),
                RocketHorizontal = ProceduralSprites.CreateRocketOverlay($"{SpecialArtFolder}/RocketHorizontal.png", horizontal: true),
                RocketVertical = ProceduralSprites.CreateRocketOverlay($"{SpecialArtFolder}/RocketVertical.png", horizontal: false),
                BombOverlay = ProceduralSprites.CreateBombOverlay($"{SpecialArtFolder}/Bomb.png"),
                ColorBomb = ProceduralSprites.CreateColorBomb($"{SpecialArtFolder}/ColorBomb.png"),
                Blocker = ProceduralSprites.CreateBlocker($"{SpecialArtFolder}/IceBlocker.png"),
                StarIcon = ProceduralSprites.CreateStarIcon($"{SharedArtFolder}/StarIcon.png", Palette.Accent),
            };
        }

        private static GameConfig CreateConfigs(GeneratedArt art)
        {
            TileTheme theme = LoadOrCreate<TileTheme>($"{ConfigFolder}/DefaultTileTheme.asset");
            var themeObject = new SerializedObject(theme);
            SerializedProperty entries = themeObject.FindProperty("entries");
            entries.arraySize = art.Gems.Length;
            for (int i = 0; i < art.Gems.Length; i++)
            {
                SerializedProperty entry = entries.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("displayName").stringValue = ProceduralSprites.Gems[i].Name;
                entry.FindPropertyRelative("sprite").objectReferenceValue = art.Gems[i];
                entry.FindPropertyRelative("accent").colorValue = ProceduralSprites.Gems[i].Color;
            }

            themeObject.FindProperty("rocketHorizontalOverlay").objectReferenceValue = art.RocketHorizontal;
            themeObject.FindProperty("rocketVerticalOverlay").objectReferenceValue = art.RocketVertical;
            themeObject.FindProperty("bombOverlay").objectReferenceValue = art.BombOverlay;
            themeObject.FindProperty("colorBomb").objectReferenceValue = art.ColorBomb;
            themeObject.ApplyModifiedPropertiesWithoutUndo();

            // Rules and levels are designer data: only fill in what is missing, never overwrite
            // values tuned in the Inspector. Sprites above are generated output and always refreshed.
            BoardConfig board = LoadOrCreate<BoardConfig>($"{ConfigFolder}/DefaultBoard.asset");
            GameConfig config = LoadOrCreate<GameConfig>(GameConfigPath);
            var configObject = new SerializedObject(config);
            AssignIfMissing(configObject.FindProperty("board"), board);
            AssignIfMissing(configObject.FindProperty("tileTheme"), theme);

            SerializedProperty levels = configObject.FindProperty("levels");
            bool listWasEmpty = levels.arraySize == 0;
            foreach ((LevelConfig sample, bool isNew) in CreateSampleLevels())
            {
                // An empty list gets every sample. Otherwise only levels created in this run join the play
                // order: a sample the designer removed from the list stays removed, and their order is kept.
                if ((!isNew && !listWasEmpty) || ContainsReference(levels, sample)) continue;
                levels.arraySize++;
                levels.GetArrayElementAtIndex(levels.arraySize - 1).objectReferenceValue = sample;
            }

            configObject.ApplyModifiedPropertiesWithoutUndo();
            LevelAssetUtility.EnsureUniqueLevelIds(config);

            EditorUtility.SetDirty(theme);
            EditorUtility.SetDirty(config);
            return config;
        }

        /// <summary>
        /// Writes sample levels whose assets do not exist yet and returns every sample with that flag. Existing assets are
        /// designer data: only values that are still unset (progress id, star thresholds) are filled in.
        /// </summary>
        private static List<(LevelConfig level, bool isNew)> CreateSampleLevels()
        {
            var samples = new List<(LevelConfig, bool)>();
            foreach (SampleLevelDefinition sample in SampleLevels.Create())
            {
                LevelConfig level = LoadOrCreate<LevelConfig>($"{LevelFolder}/{sample.FileName}.asset", out bool isNew);
                var levelObject = new SerializedObject(level);
                if (isNew)
                {
                    WriteSample(levelObject, sample);
                }
                else
                {
                    FillIfUnset(levelObject, sample);
                }

                levelObject.ApplyModifiedPropertiesWithoutUndo();
                EditorUtility.SetDirty(level);
                samples.Add((level, isNew));
            }

            return samples;
        }

        private static void WriteSample(SerializedObject level, SampleLevelDefinition sample)
        {
            level.FindProperty("levelId").stringValue = sample.LevelId;
            level.FindProperty("displayName").stringValue = sample.DisplayName;
            level.FindProperty("width").intValue = sample.Width;
            level.FindProperty("height").intValue = sample.Height;
            level.FindProperty("tileTypeCount").intValue = sample.TileTypes;
            level.FindProperty("moveLimit").intValue = sample.MoveLimit;
            level.FindProperty("twoStarScore").intValue = sample.TwoStarScore;
            level.FindProperty("threeStarScore").intValue = sample.ThreeStarScore;

            SerializedProperty goals = level.FindProperty("goals");
            goals.arraySize = sample.Goals.Length;
            for (int g = 0; g < sample.Goals.Length; g++)
            {
                SerializedProperty goal = goals.GetArrayElementAtIndex(g);
                goal.FindPropertyRelative("kind").enumValueIndex = (int)sample.Goals[g].kind;
                goal.FindPropertyRelative("amount").intValue = sample.Goals[g].amount;
                goal.FindPropertyRelative("tileType").intValue = sample.Goals[g].tileType;
            }

            WriteRows(level.FindProperty("blockerRows"), sample.BlockerRows);
            WriteRows(level.FindProperty("tileRows"), sample.TileRows);
        }

        private static void FillIfUnset(SerializedObject level, SampleLevelDefinition sample)
        {
            SerializedProperty id = level.FindProperty("levelId");
            if (string.IsNullOrWhiteSpace(id.stringValue)) id.stringValue = sample.LevelId;

            SerializedProperty two = level.FindProperty("twoStarScore");
            SerializedProperty three = level.FindProperty("threeStarScore");
            if (two.intValue == 0 && three.intValue == 0)
            {
                two.intValue = sample.TwoStarScore;
                three.intValue = sample.ThreeStarScore;
            }
        }

        private static void WriteRows(SerializedProperty rows, string[] values)
        {
            rows.arraySize = values.Length;
            for (int r = 0; r < values.Length; r++) rows.GetArrayElementAtIndex(r).stringValue = values[r];
        }

        private static bool ContainsReference(SerializedProperty array, Object value)
        {
            for (int i = 0; i < array.arraySize; i++)
            {
                if (array.GetArrayElementAtIndex(i).objectReferenceValue == value) return true;
            }

            return false;
        }

        private static GeneratedPrefabs CreatePrefabs(GeneratedArt art)
        {
            Material unlit = LoadUnlitSpriteMaterial();

            var tile = new GameObject("Tile");
            SpriteRenderer tileRenderer = tile.AddComponent<SpriteRenderer>();
            tileRenderer.sprite = art.Gems[0];
            tileRenderer.sortingOrder = TileSortingOrder;
            tileRenderer.sharedMaterial = unlit;
            var tileView = tile.AddComponent<TileView>();
            SpriteRenderer overlay = CreateSpriteChild(tile.transform, "Overlay", art.RocketHorizontal, unlit,
                TileOverlaySortingOrder, Color.white);
            overlay.enabled = false;
            SetReferences(tileView, ("overlay", overlay));
            GameObject tilePrefab = SavePrefab(tile, $"{PrefabFolder}/Tile.prefab");

            var blocker = new GameObject("Blocker");
            SpriteRenderer blockerRenderer = blocker.AddComponent<SpriteRenderer>();
            blockerRenderer.sprite = art.Blocker;
            blockerRenderer.sortingOrder = BlockerSortingOrder;
            blockerRenderer.sharedMaterial = unlit;
            GameObject blockerPrefab = SavePrefab(blocker, $"{PrefabFolder}/Blocker.prefab");

            var flash = new GameObject("Flash");
            SpriteRenderer flashRenderer = flash.AddComponent<SpriteRenderer>();
            flashRenderer.sprite = art.Cell;
            flashRenderer.sortingOrder = FlashSortingOrder;
            flashRenderer.sharedMaterial = unlit;
            GameObject flashPrefab = SavePrefab(flash, $"{PrefabFolder}/Flash.prefab");

            var cell = new GameObject("Cell");
            SpriteRenderer cellRenderer = cell.AddComponent<SpriteRenderer>();
            cellRenderer.sprite = art.Cell;
            cellRenderer.sortingOrder = CellSortingOrder;
            cellRenderer.sharedMaterial = unlit;
            GameObject cellPrefab = SavePrefab(cell, $"{PrefabFolder}/Cell.prefab");

            return new GeneratedPrefabs
            {
                Tile = tilePrefab.GetComponent<TileView>(),
                Cell = cellPrefab.GetComponent<SpriteRenderer>(),
                Blocker = blockerPrefab.GetComponent<SpriteRenderer>(),
                Flash = flashPrefab.GetComponent<SpriteRenderer>(),
            };
        }

        private static void BuildScene(Scene scene, GameConfig config, GeneratedPrefabs prefabs, GeneratedArt art)
        {
            Material unlit = LoadUnlitSpriteMaterial();

            // Camera
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 6f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Palette.Background;
            cameraObject.transform.position = new Vector3(0f, 0f, -10f);
            cameraObject.AddComponent<AudioListener>();
            var cameraFitter = cameraObject.AddComponent<CameraFitter>();

            // Board
            var boardObject = new GameObject("Board");
            var boardView = boardObject.AddComponent<BoardView>();
            SpriteRenderer frame = CreateSpriteChild(boardObject.transform, "Frame", art.Panel, unlit, FrameSortingOrder,
                new Color(Palette.PanelDark.r, Palette.PanelDark.g, Palette.PanelDark.b, 0.9f));
            frame.drawMode = SpriteDrawMode.Sliced;
            SpriteRenderer selection = CreateSpriteChild(boardObject.transform, "SelectionMarker", art.Selection, unlit,
                SelectionSortingOrder, Palette.Accent);
            selection.enabled = false;
            SetReferences(boardView, ("tilePrefab", prefabs.Tile), ("cellPrefab", prefabs.Cell), ("selectionMarker", selection),
                ("frame", frame), ("blockerPrefab", prefabs.Blocker), ("flashPrefab", prefabs.Flash));

            // Input
            var inputObject = new GameObject("BoardInput");
            var inputHandler = inputObject.AddComponent<BoardInputHandler>();
            SetReferences(inputHandler, ("worldCamera", camera), ("boardView", boardView));

            // UI
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            HudView hud = BuildHud(art, out RectTransform topBar, out RectTransform bottomBar);
            LevelSelectView levelSelect = BuildLevelSelect(hud.transform, art);
            SetReferences(cameraFitter, ("topReservedArea", topBar), ("bottomReservedArea", bottomBar));

            // Composition root
            var controllerObject = new GameObject("GameController");
            var controller = controllerObject.AddComponent<GameController>();
            SetReferences(controller, ("config", config), ("boardView", boardView), ("inputHandler", inputHandler),
                ("hud", hud), ("levelSelect", levelSelect), ("cameraFitter", cameraFitter));

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new InvalidOperationException($"Failed to save {ScenePath}.");
            }

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        }

        private static HudView BuildHud(GeneratedArt art, out RectTransform topBar, out RectTransform bottomBar)
        {
            var canvasObject = new GameObject("HUD", typeof(RectTransform), typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler),
                typeof(UnityEngine.UI.GraphicRaycaster));
            var canvas = canvasObject.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasObject.GetComponent<UnityEngine.UI.CanvasScaler>();
            scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = ReferenceResolution;
            scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
            var hud = canvasObject.AddComponent<HudView>();

            RectTransform safeArea = CreateRect("SafeArea", canvasObject.transform, Vector2.zero, Vector2.one);
            safeArea.gameObject.AddComponent<SafeAreaFitter>();

            // Top bar: moves on the left, score with target progress on the right, goals underneath.
            topBar = CreateRect("TopBar", safeArea, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -24f), new Vector2(-48f, 390f));
            AddImage(topBar, art.Panel, Palette.PanelMid);

            RectTransform movesBox = CreateRect("MovesBox", topBar, new Vector2(0f, TopBarGoalsShare), new Vector2(0.3f, 1f));
            SetOffsets(movesBox, 24f, 12f, 12f, 24f);
            AddImage(movesBox, art.Panel, Palette.PanelDark);
            CreateText("MovesCaption", movesBox, "MOVES", TypeScale.Caption, Palette.TextSecondary, TextAlignmentOptions.Center,
                false, new Vector2(0f, 0.66f), Vector2.one);
            TMP_Text movesValue = CreateText("MovesValue", movesBox, "20", TypeScale.Display, Palette.TextPrimary,
                TextAlignmentOptions.Center, true, Vector2.zero, new Vector2(1f, 0.72f));

            RectTransform scoreBox = CreateRect("ScoreBox", topBar, new Vector2(0.3f, TopBarGoalsShare), new Vector2(1f, 1f));
            SetOffsets(scoreBox, 12f, 12f, 24f, 24f);
            AddImage(scoreBox, art.Panel, Palette.PanelDark);
            TMP_Text scoreCaption = CreateText("ScoreCaption", scoreBox, "SCORE", TypeScale.Caption, Palette.TextSecondary,
                TextAlignmentOptions.Left, false, new Vector2(0f, 0.66f), new Vector2(0.5f, 1f));
            scoreCaption.margin = new Vector4(28f, 0f, 0f, 0f);
            TMP_Text targetText = CreateText("TargetText", scoreBox, "Target 1,500", TypeScale.Caption, Palette.TextSecondary,
                TextAlignmentOptions.Right, false, new Vector2(0.5f, 0.66f), Vector2.one);
            targetText.margin = new Vector4(0f, 0f, 28f, 0f);
            TMP_Text scoreValue = CreateText("ScoreValue", scoreBox, "0", TypeScale.Heading, Palette.Accent,
                TextAlignmentOptions.Left, true, new Vector2(0f, 0.3f), new Vector2(1f, 0.72f));
            scoreValue.margin = new Vector4(28f, 0f, 28f, 0f);

            RectTransform progressTrack = CreateRect("ProgressTrack", scoreBox, Vector2.zero, new Vector2(1f, 0.26f));
            SetOffsets(progressTrack, 28f, 22f, 28f, 0f);
            AddImage(progressTrack, art.Panel, Palette.PanelLight);
            RectTransform progressFill = CreateRect("ProgressFill", progressTrack, Vector2.zero, new Vector2(0f, 1f));
            AddImage(progressFill, art.Panel, Palette.Accent);

            // Goals: one chip per goal (icon + remaining amount); unused chips are hidden at runtime.
            RectTransform goalsRow = CreateRect("GoalsRow", topBar, Vector2.zero, new Vector2(1f, TopBarGoalsShare));
            SetOffsets(goalsRow, 24f, 20f, 24f, 4f);
            var goalChips = new HudView.GoalChip[MaxGoalChips];
            for (int i = 0; i < MaxGoalChips; i++)
            {
                RectTransform chip = CreateRect($"GoalChip{i}", goalsRow, new Vector2((float)i / MaxGoalChips, 0f),
                    new Vector2((float)(i + 1) / MaxGoalChips, 1f));
                SetOffsets(chip, i == 0 ? 0f : 8f, 0f, i == MaxGoalChips - 1 ? 0f : 8f, 0f);
                AddImage(chip, art.Panel, Palette.PanelDark);
                RectTransform icon = CreateRect("Icon", chip, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(18f, 0f), new Vector2(76f, 76f));
                UnityEngine.UI.Image iconImage = AddImage(icon, art.StarIcon, Color.white);
                iconImage.type = UnityEngine.UI.Image.Type.Simple;
                iconImage.preserveAspect = true;
                TMP_Text count = CreateText("Count", chip, "0", TypeScale.Body * 1.15f, Palette.TextPrimary,
                    TextAlignmentOptions.Center, true, Vector2.zero, Vector2.one);
                count.margin = new Vector4(100f, 0f, 12f, 0f);
                goalChips[i] = new HudView.GoalChip { root = chip.gameObject, icon = iconImage, count = count };
            }

            // Bottom bar: restart, level name with the seed for reproducing a board, level selection.
            bottomBar = CreateRect("BottomBar", safeArea, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 24f), new Vector2(-48f, 150f));
            UnityEngine.UI.Button restartButton = CreateButton("RestartButton", bottomBar, art.Panel, "Restart",
                Palette.PanelLight, Palette.TextPrimary, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f),
                new Vector2(300f, 120f));
            UnityEngine.UI.Button levelsButton = CreateButton("LevelsButton", bottomBar, art.Panel, "Levels",
                Palette.PanelLight, Palette.TextPrimary, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f),
                new Vector2(300f, 120f));
            RectTransform levelInfo = CreateRect("LevelInfo", bottomBar, Vector2.zero, Vector2.one);
            SetOffsets(levelInfo, 332f, 0f, 332f, 0f);
            TMP_Text levelText = CreateText("LevelText", levelInfo, "Level 1/15", TypeScale.Body, Palette.TextPrimary,
                TextAlignmentOptions.Center, true, new Vector2(0f, 0.45f), Vector2.one);
            levelText.enableAutoSizing = true;
            levelText.fontSizeMin = TypeScale.Caption * 0.75f;
            levelText.fontSizeMax = TypeScale.Body;
            TMP_Text seedText = CreateText("SeedText", levelInfo, "Seed 0", TypeScale.Caption * 0.85f, Palette.TextSecondary,
                TextAlignmentOptions.Center, false, Vector2.zero, new Vector2(1f, 0.45f));

            // Game over: dimmed overlay over the board with a centred card: title, stars, score, buttons.
            RectTransform overlay = CreateRect("GameOverPanel", canvasObject.transform, Vector2.zero, Vector2.one);
            UnityEngine.UI.Image overlayImage = AddImage(overlay, null, Palette.Overlay);
            overlayImage.raycastTarget = true; // blocks input to the board while shown
            RectTransform card = CreateRect("Card", overlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(960f, 780f));
            AddImage(card, art.Panel, Palette.PanelMid);
            TMP_Text gameOverTitle = CreateText("Title", card, "Level Complete!", TypeScale.Heading, Palette.Accent,
                TextAlignmentOptions.Center, true, new Vector2(0f, 0.76f), new Vector2(1f, 0.95f));
            UnityEngine.UI.Image[] gameOverStars = CreateStarRow("Stars", card, art.StarIcon, new Vector2(0.5f, 0.66f), 120f, 140f);
            TMP_Text gameOverScore = CreateText("FinalScore", card, "Score 0", TypeScale.Body * 1.2f, Palette.TextPrimary,
                TextAlignmentOptions.Center, false, new Vector2(0f, 0.43f), new Vector2(1f, 0.56f));
            TMP_Text gameOverNewBest = CreateText("NewBest", card, "New best!", TypeScale.Body, Palette.Accent,
                TextAlignmentOptions.Center, true, new Vector2(0f, 0.33f), new Vector2(1f, 0.43f));
            UnityEngine.UI.Button gameOverLevelsButton = CreateButton("LevelsButton", card, art.Panel, "Levels",
                Palette.PanelLight, Palette.TextPrimary, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-GameOverButtonSpacing, 60f),
                GameOverButtonSize);
            UnityEngine.UI.Button playAgainButton = CreateButton("RetryButton", card, art.Panel, "Retry",
                Palette.PanelLight, Palette.TextPrimary, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 60f),
                GameOverButtonSize);
            UnityEngine.UI.Button gameOverNextButton = CreateButton("NextLevelButton", card, art.Panel, "Next",
                Palette.Accent, Palette.TextOnAccent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(GameOverButtonSpacing, 60f),
                GameOverButtonSize);

            SetReferences(hud,
                ("scoreText", scoreValue), ("targetText", targetText), ("movesText", movesValue), ("progressFill", progressFill),
                ("scoreGoalIcon", art.StarIcon), ("blockerGoalIcon", art.Blocker),
                ("restartButton", restartButton), ("seedText", seedText), ("levelText", levelText), ("levelsButton", levelsButton),
                ("gameOverPanel", overlay.gameObject), ("gameOverTitle", gameOverTitle), ("gameOverScore", gameOverScore),
                ("gameOverNewBest", gameOverNewBest), ("playAgainButton", playAgainButton), ("gameOverNextButton", gameOverNextButton),
                ("gameOverLevelsButton", gameOverLevelsButton));
            SetGoalChips(hud, goalChips);
            var hudObject = new SerializedObject(hud);
            hudObject.FindProperty("gameOverButtonSpacing").floatValue = GameOverButtonSpacing;
            hudObject.FindProperty("starEarnedColor").colorValue = Color.white;
            hudObject.FindProperty("starMissingColor").colorValue = Palette.StarMissing;
            SetObjectArray(hudObject.FindProperty("gameOverStars"), gameOverStars);
            hudObject.ApplyModifiedPropertiesWithoutUndo();

            overlay.gameObject.SetActive(false);
            return hud;
        }

        /// <summary>Full-screen level selection: title, total stars and a scrolling grid of level buttons built at runtime from a template.</summary>
        private static LevelSelectView BuildLevelSelect(Transform canvas, GeneratedArt art)
        {
            RectTransform panel = CreateRect("LevelSelectPanel", canvas, Vector2.zero, Vector2.one);
            UnityEngine.UI.Image panelImage = AddImage(panel, null, Palette.Background);
            panelImage.raycastTarget = true; // blocks the board and HUD underneath
            var view = panel.gameObject.AddComponent<LevelSelectView>();

            RectTransform safeArea = CreateRect("SafeArea", panel, Vector2.zero, Vector2.one);
            safeArea.gameObject.AddComponent<SafeAreaFitter>();

            RectTransform header = CreateRect("Header", safeArea, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f),
                new Vector2(0f, -40f), new Vector2(-80f, 300f));
            CreateText("Title", header, "JewelForge", TypeScale.Display, Palette.Accent, TextAlignmentOptions.Center, true,
                new Vector2(0f, 0.5f), Vector2.one);
            CreateText("Subtitle", header, "Select a level", TypeScale.Body, Palette.TextSecondary, TextAlignmentOptions.Center, false,
                new Vector2(0f, 0.25f), new Vector2(1f, 0.5f));
            RectTransform starIcon = CreateRect("TotalStarsIcon", header, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(1f, 0f),
                new Vector2(-12f, 0f), new Vector2(64f, 64f));
            UnityEngine.UI.Image starImage = AddImage(starIcon, art.StarIcon, Color.white);
            starImage.type = UnityEngine.UI.Image.Type.Simple;
            starImage.preserveAspect = true;
            TMP_Text totalStars = CreateText("TotalStars", header, "0 / 45", TypeScale.Body, Palette.TextPrimary, TextAlignmentOptions.Left,
                true, new Vector2(0.5f, 0f), new Vector2(1f, 0.25f));

            // Scrolling grid: ScrollRect > Viewport (masked) > Content (grid, grows with its buttons).
            RectTransform scroll = CreateRect("LevelScroll", safeArea, Vector2.zero, Vector2.one);
            SetOffsets(scroll, 40f, 40f, 40f, 380f);
            var scrollRect = scroll.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            RectTransform viewport = CreateRect("Viewport", scroll, Vector2.zero, Vector2.one);
            viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            UnityEngine.UI.Image viewportImage = AddImage(viewport, null, Color.clear);
            viewportImage.raycastTarget = true; // lets drags anywhere in the grid scroll it
            RectTransform content = CreateRect("Content", viewport, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f),
                Vector2.zero, Vector2.zero);
            var grid = content.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            grid.cellSize = LevelButtonSize;
            grid.spacing = new Vector2(30f, 30f);
            grid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = LevelSelectColumns;
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.padding = new RectOffset(0, 0, 10, 10);
            var fitter = content.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            fitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            scrollRect.viewport = viewport;
            scrollRect.content = content;
            scrollRect.horizontal = false;
            scrollRect.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;

            LevelButtonView template = BuildLevelButtonTemplate(content, art);
            SetReferences(view, ("root", panel.gameObject), ("buttonTemplate", template), ("buttonContainer", content),
                ("totalStarsText", totalStars));
            template.gameObject.SetActive(false);
            return view;
        }

        private static LevelButtonView BuildLevelButtonTemplate(Transform parent, GeneratedArt art)
        {
            RectTransform rect = CreateRect("LevelButtonTemplate", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, LevelButtonSize);
            UnityEngine.UI.Image background = AddImage(rect, art.Panel, Palette.PanelMid);
            background.raycastTarget = true;
            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = background;
            UnityEngine.UI.ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
            colors.pressedColor = new Color(0.72f, 0.72f, 0.72f, 1f);
            colors.disabledColor = Color.white; // locked buttons are tinted through the background colour instead
            button.colors = colors;

            TMP_Text number = CreateText("Number", rect, "1", TypeScale.Display, Palette.TextPrimary, TextAlignmentOptions.Center, true,
                new Vector2(0f, 0.52f), new Vector2(1f, 0.96f));
            TMP_Text levelName = CreateText("Name", rect, "Level", TypeScale.Caption, Palette.TextSecondary, TextAlignmentOptions.Center,
                false, new Vector2(0f, 0.38f), new Vector2(1f, 0.54f));
            levelName.enableAutoSizing = true;
            levelName.fontSizeMin = TypeScale.Caption * 0.6f;
            levelName.fontSizeMax = TypeScale.Caption;
            levelName.margin = new Vector4(12f, 0f, 12f, 0f);
            UnityEngine.UI.Image[] stars = CreateStarRow("Stars", rect, art.StarIcon, new Vector2(0.5f, 0.26f), 64f, 76f);
            TMP_Text detail = CreateText("Best", rect, string.Empty, TypeScale.Caption * 0.75f, Palette.TextSecondary,
                TextAlignmentOptions.Center, false, new Vector2(0f, 0.02f), new Vector2(1f, 0.16f));

            var view = rect.gameObject.AddComponent<LevelButtonView>();
            SetReferences(view, ("button", button), ("background", background), ("numberText", number), ("nameText", levelName),
                ("detailText", detail));
            var serialized = new SerializedObject(view);
            SetObjectArray(serialized.FindProperty("stars"), stars);
            serialized.FindProperty("unlockedColor").colorValue = Palette.PanelMid;
            serialized.FindProperty("lockedColor").colorValue = Palette.PanelDark;
            serialized.FindProperty("starEarnedColor").colorValue = Color.white;
            serialized.FindProperty("starMissingColor").colorValue = Palette.StarMissing;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        /// <summary>Three star images centred on <paramref name="anchor"/>.</summary>
        private static UnityEngine.UI.Image[] CreateStarRow(string name, Transform parent, Sprite star, Vector2 anchor, float size, float spacing)
        {
            RectTransform row = CreateRect(name, parent, anchor, anchor, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(spacing * 3f, size));
            var images = new UnityEngine.UI.Image[StarThresholds.MaxStars];
            for (int i = 0; i < images.Length; i++)
            {
                RectTransform rect = CreateRect($"Star{i}", row, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2((i - 1) * spacing, 0f), new Vector2(size, size));
                images[i] = AddImage(rect, star, Palette.StarMissing);
                images[i].type = UnityEngine.UI.Image.Type.Simple;
                images[i].preserveAspect = true;
            }

            return images;
        }

        private static void SetObjectArray(SerializedProperty array, Object[] values)
        {
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
        }

        private static void SetGoalChips(HudView hud, HudView.GoalChip[] chips)
        {
            var serialized = new SerializedObject(hud);
            SerializedProperty array = serialized.FindProperty("goalChips");
            array.arraySize = chips.Length;
            for (int i = 0; i < chips.Length; i++)
            {
                SerializedProperty element = array.GetArrayElementAtIndex(i);
                element.FindPropertyRelative("root").objectReferenceValue = chips[i].root;
                element.FindPropertyRelative("icon").objectReferenceValue = chips[i].icon;
                element.FindPropertyRelative("count").objectReferenceValue = chips[i].count;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void ConfigureProject()
        {
            PlayerSettings.companyName = "JewelForge";
            PlayerSettings.productName = "JewelForge";
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.defaultScreenWidth = 540;
            PlayerSettings.defaultScreenHeight = 960;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = true;
        }

        /// <summary>Deletes the template's sample scene and readme so only project content remains.</summary>
        private static void RemoveTemplateSamples()
        {
            string[] templateAssets = { "Assets/Scenes/SampleScene.unity", "Assets/Scenes", "Assets/TutorialInfo", "Assets/Readme.asset" };
            foreach (string path in templateAssets)
            {
                if (AssetDatabase.IsValidFolder(path) || File.Exists(path))
                {
                    AssetDatabase.DeleteAsset(path);
                }
            }
        }

        // --- Helpers

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject => LoadOrCreate<T>(path, out _);

        /// <summary>Loads an existing asset, or creates one with the type's default values (<paramref name="created"/> = true).</summary>
        private static T LoadOrCreate<T>(string path, out bool created) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            created = asset == null;
            if (!created) return asset;

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
        }

        private static void AssignIfMissing(SerializedProperty property, Object value)
        {
            if (property.objectReferenceValue == null) property.objectReferenceValue = value;
        }

        private static GameObject SavePrefab(GameObject instance, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(instance, path, out bool success);
            Object.DestroyImmediate(instance);
            if (!success) throw new InvalidOperationException($"Failed to save prefab {path}.");

            // Reload from the asset database: when overwriting an existing prefab, the object returned by
            // SaveAsPrefabAsset can lose its script components after the reimport, leaving null references.
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (prefab == null) throw new InvalidOperationException($"Prefab {path} could not be loaded after saving.");
            return prefab;
        }

        private static Material LoadUnlitSpriteMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(UnlitSpriteMaterialPath);
            if (material == null) throw new InvalidOperationException($"URP unlit sprite material not found at {UnlitSpriteMaterialPath}.");
            return material;
        }

        private static void EnsureFolder(string path)
        {
            if (string.IsNullOrEmpty(path) || AssetDatabase.IsValidFolder(path)) return;

            string parent = Path.GetDirectoryName(path)?.Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(path));
        }

        private static void SetReferences(Object target, params (string field, Object value)[] references)
        {
            var serialized = new SerializedObject(target);
            foreach ((string field, Object value) in references)
            {
                SerializedProperty property = serialized.FindProperty(field);
                if (property == null) throw new InvalidOperationException($"{target.GetType().Name} has no serialized field '{field}'.");
                if (value == null) throw new InvalidOperationException($"{target.GetType().Name}.{field} would be assigned a null reference.");
                property.objectReferenceValue = value;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static SpriteRenderer CreateSpriteChild(Transform parent, string name, Sprite sprite, Material material,
            int sortingOrder, Color color)
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sharedMaterial = material;
            renderer.sortingOrder = sortingOrder;
            renderer.color = color;
            return renderer;
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            RectTransform rect = CreateRect(name, parent, anchorMin, anchorMax, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
            return rect;
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPosition, Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
            return rect;
        }

        /// <summary>Insets a stretched rect from its anchors (left, bottom, right, top), in reference pixels.</summary>
        private static void SetOffsets(RectTransform rect, float left, float bottom, float right, float top)
        {
            rect.offsetMin = new Vector2(left, bottom);
            rect.offsetMax = new Vector2(-right, -top);
        }

        private static UnityEngine.UI.Image AddImage(RectTransform rect, Sprite sprite, Color color)
        {
            var image = rect.gameObject.AddComponent<UnityEngine.UI.Image>();
            image.sprite = sprite;
            image.type = sprite != null ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        private static TMP_Text CreateText(string name, Transform parent, string text, float size, Color color,
            TextAlignmentOptions alignment, bool bold, Vector2 anchorMin, Vector2 anchorMax)
        {
            RectTransform rect = CreateRect(name, parent, anchorMin, anchorMax);
            var label = rect.gameObject.AddComponent<TextMeshProUGUI>();
            label.text = text;
            label.fontSize = size;
            label.color = color;
            label.alignment = alignment;
            label.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        private static UnityEngine.UI.Button CreateButton(string name, Transform parent, Sprite sprite, string label, Color color,
            Color labelColor, Vector2 anchor, Vector2 pivot, Vector2 anchoredPosition, Vector2 size)
        {
            RectTransform rect = CreateRect(name, parent, anchor, anchor, pivot, anchoredPosition, size);
            UnityEngine.UI.Image image = AddImage(rect, sprite, color);
            image.raycastTarget = true;

            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            UnityEngine.UI.ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
            colors.selectedColor = new Color(0.9f, 0.9f, 0.9f, 1f);
            colors.pressedColor = new Color(0.72f, 0.72f, 0.72f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.6f);
            colors.fadeDuration = 0.12f;
            button.colors = colors;

            CreateText("Label", rect, label, TypeScale.Body * 1.1f, labelColor, TextAlignmentOptions.Center, true, Vector2.zero, Vector2.one);
            return button;
        }
    }
}
