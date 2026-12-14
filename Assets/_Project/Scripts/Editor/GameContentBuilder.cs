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
    /// Builds every generated asset of the game from code: art, audio, ScriptableObject configs,
    /// prefabs, the Game scene and build settings. Idempotent: re-running regenerates the same
    /// content, so the scene can always be rebuilt from source instead of hand-edited.
    /// </summary>
    public static partial class GameContentBuilder
    {
        public const string Root = "Assets/_Project";
        public const string ScenePath = Root + "/Scenes/Game.unity";
        public const string GameConfigPath = ConfigFolder + "/GameConfig.asset";

        private const string TileArtFolder = Root + "/Art/Tiles";
        private const string SharedArtFolder = Root + "/Art/Shared";
        private const string UiArtFolder = Root + "/Art/UI";
        private const string ParticleArtFolder = Root + "/Art/Particles";
        private const string MaterialFolder = Root + "/Materials";
        private const string AudioFolder = Root + "/Audio";
        private const string ConfigFolder = Root + "/Config";
        private const string PrefabFolder = Root + "/Prefabs";
        private const string TmpSettingsPath = "Assets/TextMesh Pro/Resources/TMP Settings.asset";
        private const string UnlitSpriteMaterialPath = "Packages/com.unity.render-pipelines.universal/Runtime/Materials/Sprite-Unlit-Default.mat";

        // Sorting orders inside the default sorting layer.
        private const int BackdropSortingOrder = -100;
        private const int AmbientSortingOrder = -20;
        private const int FrameSortingOrder = -10;
        private const int CellSortingOrder = 0;
        private const int SelectionSortingOrder = 5;
        private const int TileSortingOrder = 10;
        private const int TileOverlaySortingOrder = 11;
        private const int BlockerSortingOrder = 12;
        private const int FlashSortingOrder = 15;
        private const int ParticleSortingOrder = 20;
        private const int FloatingTextSortingOrder = 30;

        private const string SpecialArtFolder = Root + "/Art/Specials";
        private const string LevelFolder = ConfigFolder + "/Levels";

        private static readonly Vector2 ReferenceResolution = new Vector2(1080f, 1920f);

        /// <summary>
        /// Colour tokens for the UI and scene. Art bible: "a gem forge at night" — deep violet and
        /// indigo backdrops, jewel-tone gems as the only saturated colours on the board, warm gold for
        /// rewards and primary actions, soft lavender for secondary text.
        /// </summary>
        private static class Palette
        {
            public static readonly Color Background = ProceduralSprites.ColorFromHex("#120F2E");
            public static readonly Color BackdropTop = ProceduralSprites.ColorFromHex("#2C1459");
            public static readonly Color BackdropMiddle = ProceduralSprites.ColorFromHex("#1A1C4F");
            public static readonly Color BackdropBottom = ProceduralSprites.ColorFromHex("#0A0B24");
            public static readonly Color BackdropGlow = ProceduralSprites.ColorFromHex("#5B3FB0");
            public static readonly Color PanelDark = ProceduralSprites.ColorFromHex("#1A1A45");
            public static readonly Color PanelMid = ProceduralSprites.ColorFromHex("#2A2766");
            public static readonly Color PanelLight = ProceduralSprites.ColorFromHex("#463F96");
            public static readonly Color Accent = ProceduralSprites.ColorFromHex("#FFC233");
            public static readonly Color AccentDeep = ProceduralSprites.ColorFromHex("#C98A12");
            public static readonly Color Success = ProceduralSprites.ColorFromHex("#4CD37A");
            public static readonly Color TextPrimary = Color.white;
            public static readonly Color TextSecondary = ProceduralSprites.ColorFromHex("#B9B4F0");
            public static readonly Color TextOnAccent = ProceduralSprites.ColorFromHex("#3A1E05");
            public static readonly Color TextOutline = ProceduralSprites.ColorFromHex("#0E0A26");
            public static readonly Color Overlay = new Color(0.04f, 0.03f, 0.12f, 0.68f);
            public static readonly Color StarMissing = ProceduralSprites.ColorFromHex("#3A3678");
            public static readonly Color Motes = new Color(0.78f, 0.7f, 1f, 0.55f);
            public static readonly Color SwitchOff = ProceduralSprites.ColorFromHex("#3A3678");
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
            public Sprite ShadedPanel;
            public Sprite PanelRim;
            public Sprite Button;
            public Sprite Glow;
            public Sprite Backdrop;
            public Sprite RocketHorizontal;
            public Sprite RocketVertical;
            public Sprite BombOverlay;
            public Sprite ColorBomb;
            public Sprite Blocker;
            public Sprite StarIcon;
            public Dictionary<ProceduralSprites.Icon, Sprite> Icons;
            public Dictionary<ProceduralSprites.ParticleShape, Sprite> Particles;
            public Material HeadingText;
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
            foreach (string folder in new[] { TileArtFolder, SharedArtFolder, SpecialArtFolder, UiArtFolder, ParticleArtFolder, MaterialFolder,
                         AudioFolder, ConfigFolder, LevelFolder, PrefabFolder, Path.GetDirectoryName(ScenePath)?.Replace('\\', '/') })
            {
                EnsureFolder(folder);
            }

            GeneratedArt art = GenerateArt();
            AudioLibrary audio = GenerateAudio();
            GameConfig config = CreateConfigs(art);
            GeneratedPrefabs prefabs = CreatePrefabs(art);
            BuildScene(scene, config, prefabs, art, audio);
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

            var icons = new Dictionary<ProceduralSprites.Icon, Sprite>();
            foreach (ProceduralSprites.Icon icon in Enum.GetValues(typeof(ProceduralSprites.Icon)))
            {
                icons[icon] = ProceduralSprites.CreateIcon($"{UiArtFolder}/Icon{icon}.png", icon);
            }

            var particles = new Dictionary<ProceduralSprites.ParticleShape, Sprite>();
            foreach (ProceduralSprites.ParticleShape shape in Enum.GetValues(typeof(ProceduralSprites.ParticleShape)))
            {
                particles[shape] = ProceduralSprites.CreateParticle($"{ParticleArtFolder}/{shape}.png", shape);
            }

            return new GeneratedArt
            {
                Gems = gems,
                Cell = ProceduralSprites.CreateCell($"{SharedArtFolder}/Cell.png"),
                Selection = ProceduralSprites.CreateSelectionRing($"{SharedArtFolder}/SelectionRing.png"),
                Panel = ProceduralSprites.CreatePanel($"{SharedArtFolder}/RoundedPanel.png"),
                ShadedPanel = ProceduralSprites.CreateShadedPanel($"{UiArtFolder}/ShadedPanel.png"),
                PanelRim = ProceduralSprites.CreatePanelRim($"{UiArtFolder}/PanelRim.png"),
                Button = ProceduralSprites.CreateButton($"{UiArtFolder}/Button.png"),
                Glow = ProceduralSprites.CreateGlow($"{UiArtFolder}/Glow.png"),
                Backdrop = ProceduralSprites.CreateBackdrop($"{SharedArtFolder}/Backdrop.png", Palette.BackdropTop, Palette.BackdropMiddle,
                    Palette.BackdropBottom, Palette.BackdropGlow),
                RocketHorizontal = ProceduralSprites.CreateRocketOverlay($"{SpecialArtFolder}/RocketHorizontal.png", horizontal: true),
                RocketVertical = ProceduralSprites.CreateRocketOverlay($"{SpecialArtFolder}/RocketVertical.png", horizontal: false),
                BombOverlay = ProceduralSprites.CreateBombOverlay($"{SpecialArtFolder}/Bomb.png"),
                ColorBomb = ProceduralSprites.CreateColorBomb($"{SpecialArtFolder}/ColorBomb.png"),
                Blocker = ProceduralSprites.CreateBlocker($"{SpecialArtFolder}/IceBlocker.png"),
                StarIcon = ProceduralSprites.CreateStarIcon($"{SharedArtFolder}/StarIcon.png", Palette.Accent),
                Icons = icons,
                Particles = particles,
                HeadingText = CreateHeadingTextMaterial(),
            };
        }

        /// <summary>Text material preset for titles and numbers: the default SDF font with a dark outline and a soft drop shadow.</summary>
        private static Material CreateHeadingTextMaterial()
        {
            TMP_FontAsset font = TMP_Settings.defaultFontAsset;
            if (font == null) throw new InvalidOperationException("TMP has no default font asset.");

            string path = $"{MaterialFolder}/TextHeading.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(font.material);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = font.material.shader;
                material.CopyPropertiesFromMaterial(font.material);
            }

            material.EnableKeyword("OUTLINE_ON");
            material.EnableKeyword("UNDERLAY_ON");
            material.SetFloat("_FaceDilate", 0.1f);
            material.SetFloat("_OutlineWidth", 0.22f);
            material.SetColor("_OutlineColor", Palette.TextOutline);
            material.SetColor("_UnderlayColor", new Color(0f, 0f, 0f, 0.55f));
            material.SetFloat("_UnderlayOffsetX", 0.4f);
            material.SetFloat("_UnderlayOffsetY", -0.6f);
            material.SetFloat("_UnderlaySoftness", 0.35f);
            EditorUtility.SetDirty(material);
            return material;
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

        private static void BuildScene(Scene scene, GameConfig config, GeneratedPrefabs prefabs, GeneratedArt art, AudioLibrary audioLibrary)
        {
            Material unlit = LoadUnlitSpriteMaterial();

            // Camera: a rig that shakes, the fitted camera inside it, and the backdrop that follows the camera.
            var rig = new GameObject("CameraRig");
            var shake = rig.AddComponent<CameraShake>();
            var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
            cameraObject.transform.SetParent(rig.transform, false);
            var camera = cameraObject.AddComponent<Camera>();
            camera.orthographic = true;
            camera.orthographicSize = 6f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Palette.Background;
            cameraObject.transform.localPosition = new Vector3(0f, 0f, -10f);
            cameraObject.AddComponent<AudioListener>();
            var cameraFitter = cameraObject.AddComponent<CameraFitter>();
            SpriteRenderer backdrop = CreateSpriteChild(cameraObject.transform, "Backdrop", art.Backdrop, unlit, BackdropSortingOrder, Color.white);
            backdrop.transform.localPosition = new Vector3(0f, 0f, 20f);
            var backgroundFitter = backdrop.gameObject.AddComponent<BackgroundFitter>();
            SetReferences(backgroundFitter, ("targetCamera", camera));

            // Board
            var boardObject = new GameObject("Board");
            var boardView = boardObject.AddComponent<BoardView>();
            SpriteRenderer frame = CreateSpriteChild(boardObject.transform, "Frame", art.ShadedPanel, unlit, FrameSortingOrder,
                new Color(Palette.PanelDark.r, Palette.PanelDark.g, Palette.PanelDark.b, 0.92f));
            frame.drawMode = SpriteDrawMode.Sliced;
            SpriteRenderer selection = CreateSpriteChild(boardObject.transform, "SelectionMarker", art.Selection, unlit,
                SelectionSortingOrder, Palette.Accent);
            selection.enabled = false;
            SetReferences(boardView, ("tilePrefab", prefabs.Tile), ("cellPrefab", prefabs.Cell), ("selectionMarker", selection),
                ("frame", frame), ("blockerPrefab", prefabs.Blocker), ("flashPrefab", prefabs.Flash));
            CreateAmbientMotes(boardObject.transform, art);

            // Input
            var inputObject = new GameObject("BoardInput");
            var inputHandler = inputObject.AddComponent<BoardInputHandler>();
            SetReferences(inputHandler, ("worldCamera", camera), ("boardView", boardView));

            // Feedback (particles, floating text, shake) and audio
            BoardFeedback feedback = BuildFeedback(art, shake);
            var audioObject = new GameObject("Audio");
            var audioDirector = audioObject.AddComponent<AudioDirector>();
            SetReferences(audioDirector, ("library", audioLibrary));

            // UI
            new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
            HudView hud = BuildHud(art, out RectTransform topBar, out RectTransform bottomBar, out List<ResponsiveLayout.Entry> layout);
            LevelSelectView levelSelect = BuildLevelSelect(hud.transform, art, out UnityEngine.UI.GridLayoutGroup levelGrid);
            SettingsView settings = BuildSettings(hud.transform, art);
            var responsive = hud.gameObject.AddComponent<ResponsiveLayout>();
            SetResponsiveEntries(responsive, layout, levelGrid);
            var fitterObject = new SerializedObject(cameraFitter);
            SetObjectArray(fitterObject.FindProperty("reservedAreas"), new Object[] { topBar, bottomBar });
            fitterObject.ApplyModifiedPropertiesWithoutUndo();

            // Composition root
            var controllerObject = new GameObject("GameController");
            var controller = controllerObject.AddComponent<GameController>();
            SetReferences(controller, ("config", config), ("boardView", boardView), ("inputHandler", inputHandler),
                ("hud", hud), ("levelSelect", levelSelect), ("cameraFitter", cameraFitter), ("audioDirector", audioDirector),
                ("feedback", feedback), ("settingsView", settings));

            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new InvalidOperationException($"Failed to save {ScenePath}.");
            }

            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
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

        private static void SetObjectArray(SerializedProperty array, Object[] values)
        {
            array.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = values[i];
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
    }
}
