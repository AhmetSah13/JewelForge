using System;
using System.IO;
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

        // Rules tuned with the balance simulation in docs/PROJECT_STATUS.md.
        private const int DefaultMoveLimit = 20;
        private const int DefaultTargetScore = 1500;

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
        }

        private sealed class GeneratedPrefabs
        {
            public TileView Tile;
            public SpriteRenderer Cell;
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
            EnsureFolder(ConfigFolder);
            EnsureFolder(PrefabFolder);
            EnsureFolder(Path.GetDirectoryName(ScenePath)?.Replace('\\', '/'));

            GeneratedArt art = GenerateArt();
            GameConfig config = CreateConfigs(art);
            GeneratedPrefabs prefabs = CreatePrefabs(art);
            BuildScene(scene, config, prefabs, art);
            ConfigureProject();
            RemoveTemplateSamples();
            AssetDatabase.SaveAssets();

            return $"Built {ScenePath} with {art.Gems.Length} gem types.";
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

            themeObject.ApplyModifiedPropertiesWithoutUndo();

            BoardConfig board = LoadOrCreate<BoardConfig>($"{ConfigFolder}/DefaultBoard.asset");
            GameConfig config = LoadOrCreate<GameConfig>(GameConfigPath);
            var configObject = new SerializedObject(config);
            configObject.FindProperty("board").objectReferenceValue = board;
            configObject.FindProperty("tileTheme").objectReferenceValue = theme;
            configObject.FindProperty("moveLimit").intValue = DefaultMoveLimit;
            configObject.FindProperty("targetScore").intValue = DefaultTargetScore;
            configObject.ApplyModifiedPropertiesWithoutUndo();

            EditorUtility.SetDirty(theme);
            EditorUtility.SetDirty(board);
            EditorUtility.SetDirty(config);
            return config;
        }

        private static GeneratedPrefabs CreatePrefabs(GeneratedArt art)
        {
            Material unlit = LoadUnlitSpriteMaterial();

            var tile = new GameObject("Tile");
            SpriteRenderer tileRenderer = tile.AddComponent<SpriteRenderer>();
            tileRenderer.sprite = art.Gems[0];
            tileRenderer.sortingOrder = TileSortingOrder;
            tileRenderer.sharedMaterial = unlit;
            tile.AddComponent<TileView>();
            GameObject tilePrefab = SavePrefab(tile, $"{PrefabFolder}/Tile.prefab");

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
            SetReferences(boardView, ("tilePrefab", prefabs.Tile), ("cellPrefab", prefabs.Cell), ("selectionMarker", selection), ("frame", frame));

            // Input
            var inputObject = new GameObject("BoardInput");
            var inputHandler = inputObject.AddComponent<BoardInputHandler>();
            SetReferences(inputHandler, ("worldCamera", camera), ("boardView", boardView));

            // UI
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            HudView hud = BuildHud(art, out RectTransform topBar, out RectTransform bottomBar);
            SetReferences(cameraFitter, ("topReservedArea", topBar), ("bottomReservedArea", bottomBar));

            // Composition root
            var controllerObject = new GameObject("GameController");
            var controller = controllerObject.AddComponent<GameController>();
            SetReferences(controller, ("config", config), ("boardView", boardView), ("inputHandler", inputHandler),
                ("hud", hud), ("cameraFitter", cameraFitter));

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

            // Top bar: moves on the left, score with target progress on the right.
            topBar = CreateRect("TopBar", safeArea, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f),
                new Vector2(0f, -24f), new Vector2(-48f, 260f));
            AddImage(topBar, art.Panel, Palette.PanelMid);

            RectTransform movesBox = CreateRect("MovesBox", topBar, new Vector2(0f, 0f), new Vector2(0.3f, 1f));
            SetOffsets(movesBox, 24f, 24f, 12f, 24f);
            AddImage(movesBox, art.Panel, Palette.PanelDark);
            CreateText("MovesCaption", movesBox, "MOVES", TypeScale.Caption, Palette.TextSecondary, TextAlignmentOptions.Center,
                false, new Vector2(0f, 0.66f), Vector2.one);
            TMP_Text movesValue = CreateText("MovesValue", movesBox, "20", TypeScale.Display, Palette.TextPrimary,
                TextAlignmentOptions.Center, true, Vector2.zero, new Vector2(1f, 0.72f));

            RectTransform scoreBox = CreateRect("ScoreBox", topBar, new Vector2(0.3f, 0f), new Vector2(1f, 1f));
            SetOffsets(scoreBox, 12f, 24f, 24f, 24f);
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

            // Bottom bar: restart and the seed for reproducing a board.
            bottomBar = CreateRect("BottomBar", safeArea, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 24f), new Vector2(-48f, 150f));
            UnityEngine.UI.Button restartButton = CreateButton("RestartButton", bottomBar, art.Panel, "Restart",
                Palette.PanelLight, Palette.TextPrimary, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f),
                new Vector2(380f, 120f));
            TMP_Text seedText = CreateText("SeedText", bottomBar, "Seed 0", TypeScale.Caption, Palette.TextSecondary,
                TextAlignmentOptions.Right, false, new Vector2(0.5f, 0f), Vector2.one);
            seedText.margin = new Vector4(0f, 0f, 16f, 0f);

            // Game over: dimmed overlay over the board with a centred card.
            RectTransform overlay = CreateRect("GameOverPanel", canvasObject.transform, Vector2.zero, Vector2.one);
            UnityEngine.UI.Image overlayImage = AddImage(overlay, null, Palette.Overlay);
            overlayImage.raycastTarget = true; // blocks input to the board while shown
            RectTransform card = CreateRect("Card", overlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(840f, 660f));
            AddImage(card, art.Panel, Palette.PanelMid);
            TMP_Text gameOverTitle = CreateText("Title", card, "Level Complete!", TypeScale.Heading, Palette.Accent,
                TextAlignmentOptions.Center, true, new Vector2(0f, 0.64f), new Vector2(1f, 0.92f));
            TMP_Text gameOverScore = CreateText("FinalScore", card, "Score 0", TypeScale.Body * 1.2f, Palette.TextPrimary,
                TextAlignmentOptions.Center, false, new Vector2(0f, 0.42f), new Vector2(1f, 0.62f));
            UnityEngine.UI.Button playAgainButton = CreateButton("PlayAgainButton", card, art.Panel, "Play Again",
                Palette.Accent, Palette.TextOnAccent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 70f),
                new Vector2(480f, 140f));

            SetReferences(hud,
                ("scoreText", scoreValue), ("targetText", targetText), ("movesText", movesValue), ("progressFill", progressFill),
                ("restartButton", restartButton), ("seedText", seedText),
                ("gameOverPanel", overlay.gameObject), ("gameOverTitle", gameOverTitle), ("gameOverScore", gameOverScore),
                ("playAgainButton", playAgainButton));
            overlay.gameObject.SetActive(false);
            return hud;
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

        private static T LoadOrCreate<T>(string path) where T : ScriptableObject
        {
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset != null) return asset;

            asset = ScriptableObject.CreateInstance<T>();
            AssetDatabase.CreateAsset(asset, path);
            return asset;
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
