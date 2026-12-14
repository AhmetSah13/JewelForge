using System;
using System.Collections.Generic;
using JewelForge.Core;
using JewelForge.Gameplay;
using TMPro;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace JewelForge.Editor
{
    /// <summary>The HUD canvas: top and bottom bars (with their landscape arrangement), game-over card, level selection and settings.</summary>
    public static partial class GameContentBuilder
    {
        private const int MaxGoalChips = 3;
        private const float GameOverButtonSpacing = 300f;
        private const int LevelSelectColumns = 3;
        private const int LevelSelectLandscapeColumns = 5;
        private const float SideColumnWidth = 640f;
        private const float BarMargin = 24f;

        private static readonly Vector2 GameOverButtonSize = new Vector2(280f, 130f);
        private static readonly Vector2 LevelButtonSize = new Vector2(300f, 340f);
        private static readonly Vector2 IconButtonSize = new Vector2(130f, 120f);
        private static readonly Vector2 SwitchSize = new Vector2(170f, 84f);

        private static HudView BuildHud(GeneratedArt art, out RectTransform topBar, out RectTransform bottomBar,
            out List<ResponsiveLayout.Entry> layout)
        {
            layout = new List<ResponsiveLayout.Entry>();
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
            // In landscape it becomes the upper part of a column on the left of the board.
            topBar = CreateRect("TopBar", safeArea, Vector2.zero, Vector2.zero);
            AddResponsive(layout, topBar,
                r => SetRect(r, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f), new Vector2(0f, -BarMargin), new Vector2(-BarMargin * 2f, 390f)),
                r => SetRect(r, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(BarMargin, -BarMargin), new Vector2(SideColumnWidth, 660f)));
            AddFramedPanel(topBar, art, Palette.PanelMid);

            RectTransform movesBox = CreateRect("MovesBox", topBar, Vector2.zero, Vector2.one);
            AddResponsive(layout, movesBox,
                r => SetAnchorsAndOffsets(r, new Vector2(0f, 0.33f), new Vector2(0.3f, 1f), 24f, 12f, 12f, 24f),
                r => SetAnchorsAndOffsets(r, new Vector2(0f, 0.64f), new Vector2(0.36f, 1f), 24f, 12f, 12f, 24f));
            AddImage(movesBox, art.ShadedPanel, Palette.PanelDark);
            CreateText("MovesCaption", movesBox, "MOVES", TypeScale.Caption, Palette.TextSecondary, TextAlignmentOptions.Center,
                false, new Vector2(0f, 0.66f), Vector2.one);
            TMP_Text movesValue = CreateText("MovesValue", movesBox, "20", TypeScale.Display, Palette.TextPrimary,
                TextAlignmentOptions.Center, true, Vector2.zero, new Vector2(1f, 0.72f), art.HeadingText);
            PunchScale movesPunch = movesValue.gameObject.AddComponent<PunchScale>();

            RectTransform scoreBox = CreateRect("ScoreBox", topBar, Vector2.zero, Vector2.one);
            AddResponsive(layout, scoreBox,
                r => SetAnchorsAndOffsets(r, new Vector2(0.3f, 0.33f), Vector2.one, 12f, 12f, 24f, 24f),
                r => SetAnchorsAndOffsets(r, new Vector2(0.36f, 0.64f), Vector2.one, 12f, 12f, 24f, 24f));
            AddImage(scoreBox, art.ShadedPanel, Palette.PanelDark);
            TMP_Text scoreCaption = CreateText("ScoreCaption", scoreBox, "SCORE", TypeScale.Caption, Palette.TextSecondary,
                TextAlignmentOptions.Left, false, new Vector2(0f, 0.66f), new Vector2(0.5f, 1f));
            scoreCaption.margin = new Vector4(28f, 0f, 0f, 0f);
            TMP_Text targetText = CreateText("TargetText", scoreBox, "Target 1,500", TypeScale.Caption, Palette.TextSecondary,
                TextAlignmentOptions.Right, false, new Vector2(0.5f, 0.66f), Vector2.one);
            targetText.margin = new Vector4(0f, 0f, 28f, 0f);
            targetText.enableAutoSizing = true;
            targetText.fontSizeMin = TypeScale.Caption * 0.6f;
            targetText.fontSizeMax = TypeScale.Caption;
            TMP_Text scoreValue = CreateText("ScoreValue", scoreBox, "0", TypeScale.Heading, Palette.Accent,
                TextAlignmentOptions.Left, true, new Vector2(0f, 0.3f), new Vector2(1f, 0.72f), art.HeadingText);
            scoreValue.margin = new Vector4(28f, 0f, 28f, 0f);
            PunchScale scorePunch = scoreValue.gameObject.AddComponent<PunchScale>();

            RectTransform progressTrack = CreateRect("ProgressTrack", scoreBox, Vector2.zero, new Vector2(1f, 0.26f));
            SetOffsets(progressTrack, 28f, 22f, 28f, 0f);
            AddImage(progressTrack, art.Panel, Palette.Background);
            RectTransform progressFill = CreateRect("ProgressFill", progressTrack, Vector2.zero, new Vector2(0f, 1f));
            AddImage(progressFill, art.ShadedPanel, Palette.Accent);

            // Goals: one chip per goal (icon + remaining amount); unused chips are hidden at runtime.
            RectTransform goalsRow = CreateRect("GoalsRow", topBar, Vector2.zero, Vector2.one);
            AddResponsive(layout, goalsRow,
                r => SetAnchorsAndOffsets(r, Vector2.zero, new Vector2(1f, 0.33f), 24f, 20f, 24f, 4f),
                r => SetAnchorsAndOffsets(r, Vector2.zero, new Vector2(1f, 0.64f), 24f, 24f, 24f, 8f));
            var goalChips = new HudView.GoalChip[MaxGoalChips];
            for (int i = 0; i < MaxGoalChips; i++)
            {
                int index = i;
                RectTransform chip = CreateRect($"GoalChip{i}", goalsRow, Vector2.zero, Vector2.one);
                AddResponsive(layout, chip,
                    r => SetAnchorsAndOffsets(r, new Vector2((float)index / MaxGoalChips, 0f), new Vector2((float)(index + 1) / MaxGoalChips, 1f),
                        index == 0 ? 0f : 8f, 0f, index == MaxGoalChips - 1 ? 0f : 8f, 0f),
                    r => SetAnchorsAndOffsets(r, new Vector2(0f, 1f - (float)(index + 1) / MaxGoalChips), new Vector2(1f, 1f - (float)index / MaxGoalChips),
                        0f, 6f, 0f, 6f));
                AddImage(chip, art.ShadedPanel, Palette.PanelDark);
                RectTransform icon = CreateRect("Icon", chip, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                    new Vector2(18f, 0f), new Vector2(80f, 80f));
                UnityEngine.UI.Image iconImage = AddImage(icon, art.StarIcon, Color.white);
                iconImage.type = UnityEngine.UI.Image.Type.Simple;
                iconImage.preserveAspect = true;
                RectTransform done = CreateRect("Done", icon, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0.5f),
                    new Vector2(-6f, 10f), new Vector2(46f, 46f));
                AddImage(done, art.Icons[ProceduralSprites.Icon.Check], Palette.Success).type = UnityEngine.UI.Image.Type.Simple;
                done.gameObject.SetActive(false);
                TMP_Text count = CreateText("Count", chip, "0", TypeScale.Body * 1.15f, Palette.TextPrimary,
                    TextAlignmentOptions.Center, true, Vector2.zero, Vector2.one, art.HeadingText);
                count.margin = new Vector4(100f, 0f, 12f, 0f);
                count.enableAutoSizing = true;
                count.fontSizeMin = TypeScale.Caption * 0.8f;
                count.fontSizeMax = TypeScale.Body * 1.15f;
                goalChips[i] = new HudView.GoalChip
                {
                    root = chip.gameObject, icon = iconImage, count = count, doneMark = done.gameObject,
                    punch = chip.gameObject.AddComponent<PunchScale>()
                };
            }

            // Bottom bar: restart, level name with the seed for reproducing a board, settings and level selection.
            bottomBar = CreateRect("BottomBar", safeArea, Vector2.zero, Vector2.zero);
            AddResponsive(layout, bottomBar,
                r => SetRect(r, Vector2.zero, new Vector2(1f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, BarMargin), new Vector2(-BarMargin * 2f, 150f)),
                r => SetRect(r, Vector2.zero, Vector2.zero, Vector2.zero, new Vector2(BarMargin, BarMargin), new Vector2(SideColumnWidth, 150f)));
            UnityEngine.UI.Button restartButton = CreateIconButton("RestartButton", bottomBar, art, ProceduralSprites.Icon.Restart,
                Palette.PanelLight, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f));
            UnityEngine.UI.Button levelsButton = CreateIconButton("LevelsButton", bottomBar, art, ProceduralSprites.Icon.Levels,
                Palette.PanelLight, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f, 0f));
            UnityEngine.UI.Button settingsButton = CreateIconButton("SettingsButton", bottomBar, art, ProceduralSprites.Icon.Gear,
                Palette.PanelLight, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-16f - IconButtonSize.x - 16f, 0f));
            RectTransform levelInfo = CreateRect("LevelInfo", bottomBar, Vector2.zero, Vector2.one);
            AddResponsive(layout, levelInfo,
                r => SetAnchorsAndOffsets(r, Vector2.zero, Vector2.one, 16f + IconButtonSize.x + 16f, 0f, 2f * (IconButtonSize.x + 16f) + 16f, 0f),
                r => SetRect(r, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 0f), new Vector2(0f, 12f), new Vector2(0f, 110f)));
            TMP_Text levelText = CreateText("LevelText", levelInfo, "Level 1/15", TypeScale.Body, Palette.TextPrimary,
                TextAlignmentOptions.Center, true, new Vector2(0f, 0.45f), Vector2.one, art.HeadingText);
            levelText.enableAutoSizing = true;
            levelText.fontSizeMin = TypeScale.Caption * 0.75f;
            levelText.fontSizeMax = TypeScale.Body;
            TMP_Text seedText = CreateText("SeedText", levelInfo, "Seed 0", TypeScale.Caption * 0.75f, Palette.TextSecondary,
                TextAlignmentOptions.Center, false, Vector2.zero, new Vector2(1f, 0.45f));

            // Game over: dimmed overlay over the board with a centred card: title, stars, score, buttons.
            RectTransform overlay = CreateRect("GameOverPanel", canvasObject.transform, Vector2.zero, Vector2.one);
            UnityEngine.UI.Image overlayImage = AddImage(overlay, null, Palette.Overlay);
            overlayImage.raycastTarget = true; // blocks input to the board while shown
            RectTransform card = CreateRect("Card", overlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(960f, 820f));
            AddPopIn(card);
            AddFramedPanel(card, art, Palette.PanelMid);
            TMP_Text gameOverTitle = CreateText("Title", card, "Level Complete!", TypeScale.Heading, Palette.Accent,
                TextAlignmentOptions.Center, true, new Vector2(0f, 0.78f), new Vector2(1f, 0.95f), art.HeadingText);
            RectTransform starGlow = CreateRect("StarGlow", card, new Vector2(0.5f, 0.64f), new Vector2(0.5f, 0.64f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(620f, 300f));
            AddImage(starGlow, art.Glow, new Color(Palette.Accent.r, Palette.Accent.g, Palette.Accent.b, 0.35f)).type = UnityEngine.UI.Image.Type.Simple;
            UnityEngine.UI.Image[] gameOverStars = CreateStarRow("Stars", card, art.StarIcon, new Vector2(0.5f, 0.64f), 150f, 170f);
            TMP_Text gameOverScore = CreateText("FinalScore", card, "Score 0", TypeScale.Body * 1.3f, Palette.TextPrimary,
                TextAlignmentOptions.Center, true, new Vector2(0f, 0.41f), new Vector2(1f, 0.53f), art.HeadingText);
            TMP_Text gameOverNewBest = CreateText("NewBest", card, "New best!", TypeScale.Body, Palette.Accent,
                TextAlignmentOptions.Center, true, new Vector2(0f, 0.31f), new Vector2(1f, 0.41f));
            UnityEngine.UI.Button gameOverLevelsButton = CreateButton("LevelsButton", card, art, "Levels",
                Palette.PanelLight, Palette.TextPrimary, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-GameOverButtonSpacing, 60f),
                GameOverButtonSize);
            UnityEngine.UI.Button playAgainButton = CreateButton("RetryButton", card, art, "Retry",
                Palette.PanelLight, Palette.TextPrimary, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 60f),
                GameOverButtonSize);
            UnityEngine.UI.Button gameOverNextButton = CreateButton("NextLevelButton", card, art, "Next",
                Palette.Accent, Palette.TextOnAccent, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(GameOverButtonSpacing, 60f),
                GameOverButtonSize);

            SetReferences(hud,
                ("scoreText", scoreValue), ("targetText", targetText), ("movesText", movesValue), ("progressFill", progressFill),
                ("movesPunch", movesPunch), ("scorePunch", scorePunch),
                ("scoreGoalIcon", art.StarIcon), ("blockerGoalIcon", art.Blocker),
                ("restartButton", restartButton), ("seedText", seedText), ("levelText", levelText), ("levelsButton", levelsButton),
                ("settingsButton", settingsButton),
                ("gameOverPanel", overlay.gameObject), ("gameOverTitle", gameOverTitle), ("gameOverScore", gameOverScore),
                ("gameOverNewBest", gameOverNewBest), ("playAgainButton", playAgainButton), ("gameOverNextButton", gameOverNextButton),
                ("gameOverLevelsButton", gameOverLevelsButton));
            SetGoalChips(hud, goalChips);
            var hudObject = new SerializedObject(hud);
            hudObject.FindProperty("gameOverButtonSpacing").floatValue = GameOverButtonSpacing;
            hudObject.FindProperty("starEarnedColor").colorValue = Color.white;
            hudObject.FindProperty("starMissingColor").colorValue = Palette.StarMissing;
            hudObject.FindProperty("movesNormalColor").colorValue = Palette.TextPrimary;
            hudObject.FindProperty("goalDoneColor").colorValue = Palette.Success;
            SetObjectArray(hudObject.FindProperty("gameOverStars"), gameOverStars);
            hudObject.ApplyModifiedPropertiesWithoutUndo();

            overlay.gameObject.SetActive(false);
            return hud;
        }

        /// <summary>Full-screen level selection: title, total stars, settings and a scrolling grid of level buttons built at runtime from a template.</summary>
        private static LevelSelectView BuildLevelSelect(Transform canvas, GeneratedArt art, out UnityEngine.UI.GridLayoutGroup grid)
        {
            RectTransform panel = CreateRect("LevelSelectPanel", canvas, Vector2.zero, Vector2.one);
            UnityEngine.UI.Image panelImage = AddImage(panel, null, Palette.Background);
            panelImage.raycastTarget = true; // blocks the board and HUD underneath
            var view = panel.gameObject.AddComponent<LevelSelectView>();

            // The forge backdrop, cropped to cover any aspect ratio.
            RectTransform backdrop = CreateRect("Backdrop", panel, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(720f, 1280f));
            AddImage(backdrop, art.Backdrop, Color.white).type = UnityEngine.UI.Image.Type.Simple;
            var envelope = backdrop.gameObject.AddComponent<UnityEngine.UI.AspectRatioFitter>();
            envelope.aspectMode = UnityEngine.UI.AspectRatioFitter.AspectMode.EnvelopeParent;
            envelope.aspectRatio = 720f / 1280f;

            RectTransform safeArea = CreateRect("SafeArea", panel, Vector2.zero, Vector2.one);
            safeArea.gameObject.AddComponent<SafeAreaFitter>();

            RectTransform header = CreateRect("Header", safeArea, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f),
                new Vector2(0f, -30f), new Vector2(-80f, 360f));
            RectTransform titleGlow = CreateRect("TitleGlow", header, new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.62f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(900f, 300f));
            AddImage(titleGlow, art.Glow, new Color(Palette.BackdropGlow.r, Palette.BackdropGlow.g, Palette.BackdropGlow.b, 0.7f)).type =
                UnityEngine.UI.Image.Type.Simple;

            // A row of the six gems above the title.
            RectTransform gemRow = CreateRect("GemRow", header, new Vector2(0.5f, 0.86f), new Vector2(0.5f, 0.86f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(84f * art.Gems.Length, 84f));
            for (int i = 0; i < art.Gems.Length; i++)
            {
                RectTransform gem = CreateRect($"Gem{i}", gemRow, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2(42f + i * 84f, 0f), new Vector2(76f, 76f));
                AddImage(gem, art.Gems[i], Color.white).type = UnityEngine.UI.Image.Type.Simple;
            }

            CreateText("Title", header, "JewelForge", TypeScale.Display * 1.2f, Palette.Accent, TextAlignmentOptions.Center, true,
                new Vector2(0f, 0.44f), new Vector2(1f, 0.78f), art.HeadingText);
            CreateText("Subtitle", header, "Select a level", TypeScale.Body, Palette.TextSecondary, TextAlignmentOptions.Center, false,
                new Vector2(0f, 0.28f), new Vector2(1f, 0.44f));

            RectTransform badge = CreateRect("TotalStarsBadge", header, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0.5f, 0f),
                new Vector2(0f, 6f), new Vector2(300f, 84f));
            AddImage(badge, art.ShadedPanel, Palette.PanelDark);
            RectTransform starIcon = CreateRect("TotalStarsIcon", badge, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(22f, 0f), new Vector2(64f, 64f));
            UnityEngine.UI.Image starImage = AddImage(starIcon, art.StarIcon, Color.white);
            starImage.type = UnityEngine.UI.Image.Type.Simple;
            starImage.preserveAspect = true;
            TMP_Text totalStars = CreateText("TotalStars", badge, "0 / 45", TypeScale.Body, Palette.TextPrimary, TextAlignmentOptions.Center,
                true, Vector2.zero, Vector2.one, art.HeadingText);
            totalStars.margin = new Vector4(80f, 0f, 16f, 0f);

            UnityEngine.UI.Button settingsButton = CreateIconButton("SettingsButton", header, art, ProceduralSprites.Icon.Gear, Palette.PanelLight,
                Vector2.one, Vector2.one, new Vector2(0f, 0f));

            // Scrolling grid: ScrollRect > Viewport (masked) > Content (grid, grows with its buttons).
            RectTransform scroll = CreateRect("LevelScroll", safeArea, Vector2.zero, Vector2.one);
            SetOffsets(scroll, 40f, 40f, 40f, 420f);
            var scrollRect = scroll.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
            RectTransform viewport = CreateRect("Viewport", scroll, Vector2.zero, Vector2.one);
            viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            UnityEngine.UI.Image viewportImage = AddImage(viewport, null, Color.clear);
            viewportImage.raycastTarget = true; // lets drags anywhere in the grid scroll it
            RectTransform content = CreateRect("Content", viewport, new Vector2(0f, 1f), Vector2.one, new Vector2(0.5f, 1f),
                Vector2.zero, Vector2.zero);
            grid = content.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
            grid.cellSize = LevelButtonSize;
            grid.spacing = new Vector2(30f, 30f);
            grid.constraint = UnityEngine.UI.GridLayoutGroup.Constraint.FixedColumnCount;
            grid.constraintCount = LevelSelectColumns;
            grid.childAlignment = TextAnchor.UpperCenter;
            grid.padding = new RectOffset(0, 0, 40, 20);
            var fitter = content.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>();
            fitter.verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
            scrollRect.viewport = viewport;
            scrollRect.content = content;
            scrollRect.horizontal = false;
            scrollRect.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;

            LevelButtonView template = BuildLevelButtonTemplate(content, art);
            SetReferences(view, ("root", panel.gameObject), ("buttonTemplate", template), ("buttonContainer", content),
                ("totalStarsText", totalStars), ("settingsButton", settingsButton));
            template.gameObject.SetActive(false);
            return view;
        }

        private static LevelButtonView BuildLevelButtonTemplate(Transform parent, GeneratedArt art)
        {
            RectTransform rect = CreateRect("LevelButtonTemplate", parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0.5f, 0.5f), Vector2.zero, LevelButtonSize);

            RectTransform face = CreateRect("Face", rect, Vector2.zero, Vector2.one);
            UnityEngine.UI.Image background = AddImage(face, art.ShadedPanel, Palette.PanelMid);
            background.raycastTarget = true;
            RectTransform rim = CreateRect("Rim", face, Vector2.zero, Vector2.one);
            AddImage(rim, art.PanelRim, new Color(Palette.Accent.r, Palette.Accent.g, Palette.Accent.b, 0.45f));
            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = background;
            UnityEngine.UI.ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.disabledColor = Color.white; // locked buttons are tinted through the background colour instead
            button.colors = colors;
            rect.gameObject.AddComponent<ButtonPressFeedback>();

            // "Play this next": a pulsing gold frame around the first level not won yet.
            RectTransform highlight = CreateRect("CurrentHighlight", face, Vector2.zero, Vector2.one);
            SetOffsets(highlight, -10f, -10f, -10f, -10f);
            AddImage(highlight, art.PanelRim, Palette.Accent);
            highlight.gameObject.AddComponent<CanvasGroup>();
            highlight.gameObject.AddComponent<Pulse>();
            highlight.gameObject.SetActive(false);

            TMP_Text number = CreateText("Number", face, "1", TypeScale.Display, Palette.TextPrimary, TextAlignmentOptions.Center, true,
                new Vector2(0f, 0.52f), new Vector2(1f, 0.96f), art.HeadingText);
            RectTransform lockRect = CreateRect("Lock", face, new Vector2(0.5f, 0.74f), new Vector2(0.5f, 0.74f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(104f, 104f));
            AddImage(lockRect, art.Icons[ProceduralSprites.Icon.Lock], Palette.TextSecondary).type = UnityEngine.UI.Image.Type.Simple;
            lockRect.gameObject.SetActive(false);
            TMP_Text levelName = CreateText("Name", face, "Level", TypeScale.Caption, Palette.TextSecondary, TextAlignmentOptions.Center,
                false, new Vector2(0f, 0.38f), new Vector2(1f, 0.54f));
            levelName.enableAutoSizing = true;
            levelName.fontSizeMin = TypeScale.Caption * 0.6f;
            levelName.fontSizeMax = TypeScale.Caption;
            levelName.margin = new Vector4(12f, 0f, 12f, 0f);
            UnityEngine.UI.Image[] stars = CreateStarRow("Stars", face, art.StarIcon, new Vector2(0.5f, 0.26f), 68f, 78f);
            TMP_Text detail = CreateText("Best", face, string.Empty, TypeScale.Caption * 0.75f, Palette.TextSecondary,
                TextAlignmentOptions.Center, false, new Vector2(0f, 0.02f), new Vector2(1f, 0.16f));

            var view = rect.gameObject.AddComponent<LevelButtonView>();
            SetReferences(view, ("button", button), ("background", background), ("numberText", number), ("nameText", levelName),
                ("detailText", detail), ("lockIcon", lockRect.gameObject), ("currentHighlight", highlight.gameObject));
            var serialized = new SerializedObject(view);
            SetObjectArray(serialized.FindProperty("stars"), stars);
            serialized.FindProperty("unlockedColor").colorValue = Palette.PanelMid;
            serialized.FindProperty("lockedColor").colorValue = Palette.PanelDark;
            serialized.FindProperty("starEarnedColor").colorValue = Color.white;
            serialized.FindProperty("starMissingColor").colorValue = Palette.StarMissing;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        /// <summary>Modal settings card with music and sound switches; drawn above every other panel.</summary>
        private static SettingsView BuildSettings(Transform canvas, GeneratedArt art)
        {
            RectTransform overlay = CreateRect("SettingsPanel", canvas, Vector2.zero, Vector2.one);
            AddImage(overlay, null, Palette.Overlay).raycastTarget = true;
            var view = overlay.gameObject.AddComponent<SettingsView>();

            RectTransform card = CreateRect("Card", overlay, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(820f, 660f));
            AddPopIn(card);
            AddFramedPanel(card, art, Palette.PanelMid);
            CreateText("Title", card, "Settings", TypeScale.Heading, Palette.Accent, TextAlignmentOptions.Center, true,
                new Vector2(0f, 0.8f), new Vector2(1f, 0.96f), art.HeadingText);

            SwitchView music = BuildSettingRow(card, art, "MusicRow", "Music", ProceduralSprites.Icon.Music, 0.63f);
            SwitchView sound = BuildSettingRow(card, art, "SoundRow", "Sound", ProceduralSprites.Icon.Speaker, 0.42f);
            UnityEngine.UI.Button close = CreateButton("CloseButton", card, art, "Close", Palette.Accent, Palette.TextOnAccent,
                new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 56f), new Vector2(320f, 130f));

            SetReferences(view, ("root", overlay.gameObject), ("musicSwitch", music), ("soundSwitch", sound), ("closeButton", close));
            overlay.gameObject.SetActive(false);
            return view;
        }

        private static SwitchView BuildSettingRow(Transform card, GeneratedArt art, string name, string label, ProceduralSprites.Icon icon, float anchorY)
        {
            RectTransform row = CreateRect(name, card, new Vector2(0f, anchorY), new Vector2(1f, anchorY), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(-120f, 120f));
            AddImage(row, art.ShadedPanel, Palette.PanelDark);
            RectTransform iconRect = CreateRect("Icon", row, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f),
                new Vector2(30f, 0f), new Vector2(72f, 72f));
            AddImage(iconRect, art.Icons[icon], Palette.TextSecondary).type = UnityEngine.UI.Image.Type.Simple;
            TMP_Text text = CreateText("Label", row, label, TypeScale.Body * 1.1f, Palette.TextPrimary, TextAlignmentOptions.Left, true,
                Vector2.zero, Vector2.one, art.HeadingText);
            text.margin = new Vector4(130f, 0f, 0f, 0f);

            RectTransform switchRect = CreateRect("Switch", row, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f),
                new Vector2(-30f, 0f), SwitchSize);
            UnityEngine.UI.Image track = AddImage(switchRect, art.Panel, Palette.Success);
            track.raycastTarget = true;
            var button = switchRect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = track;
            RectTransform knob = CreateRect("Knob", switchRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                Vector2.zero, new Vector2(68f, 68f));
            AddImage(knob, art.ShadedPanel, Color.white);
            var view = switchRect.gameObject.AddComponent<SwitchView>();
            SetReferences(view, ("button", button), ("track", track), ("knob", knob));
            var serialized = new SerializedObject(view);
            serialized.FindProperty("onColor").colorValue = Palette.Success;
            serialized.FindProperty("offColor").colorValue = Palette.SwitchOff;
            serialized.FindProperty("knobTravel").floatValue = (SwitchSize.x - 68f) * 0.5f - 8f;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        // --- Responsive layout

        /// <summary>Records a rect's portrait and landscape arrangements, then leaves it in portrait (the scene's default).</summary>
        private static void AddResponsive(List<ResponsiveLayout.Entry> layout, RectTransform rect, Action<RectTransform> portrait,
            Action<RectTransform> landscape)
        {
            landscape(rect);
            ResponsiveLayout.RectPreset landscapePreset = ResponsiveLayout.RectPreset.From(rect);
            portrait(rect);
            layout.Add(new ResponsiveLayout.Entry { target = rect, portrait = ResponsiveLayout.RectPreset.From(rect), landscape = landscapePreset });
        }

        private static void SetResponsiveEntries(ResponsiveLayout responsive, List<ResponsiveLayout.Entry> layout, UnityEngine.UI.GridLayoutGroup grid)
        {
            var serialized = new SerializedObject(responsive);
            SerializedProperty entries = serialized.FindProperty("entries");
            entries.arraySize = layout.Count;
            for (int i = 0; i < layout.Count; i++)
            {
                SerializedProperty entry = entries.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("target").objectReferenceValue = layout[i].target;
                WritePreset(entry.FindPropertyRelative("portrait"), layout[i].portrait);
                WritePreset(entry.FindPropertyRelative("landscape"), layout[i].landscape);
            }

            serialized.FindProperty("levelGrid").objectReferenceValue = grid;
            serialized.FindProperty("portraitColumns").intValue = LevelSelectColumns;
            serialized.FindProperty("landscapeColumns").intValue = LevelSelectLandscapeColumns;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void WritePreset(SerializedProperty property, ResponsiveLayout.RectPreset preset)
        {
            property.FindPropertyRelative("anchorMin").vector2Value = preset.anchorMin;
            property.FindPropertyRelative("anchorMax").vector2Value = preset.anchorMax;
            property.FindPropertyRelative("pivot").vector2Value = preset.pivot;
            property.FindPropertyRelative("anchoredPosition").vector2Value = preset.anchoredPosition;
            property.FindPropertyRelative("sizeDelta").vector2Value = preset.sizeDelta;
        }

        // --- UI helpers

        /// <summary>Three star images centred on <paramref name="anchor"/>.</summary>
        private static UnityEngine.UI.Image[] CreateStarRow(string name, Transform parent, Sprite star, Vector2 anchor, float size, float spacing)
        {
            RectTransform row = CreateRect(name, parent, anchor, anchor, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(spacing * 3f, size));
            var images = new UnityEngine.UI.Image[StarThresholds.MaxStars];
            for (int i = 0; i < images.Length; i++)
            {
                // The middle star sits a little higher and larger, like a podium.
                float scale = i == 1 ? 1.15f : 1f;
                RectTransform rect = CreateRect($"Star{i}", row, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                    new Vector2((i - 1) * spacing, i == 1 ? size * 0.12f : 0f), new Vector2(size, size) * scale);
                images[i] = AddImage(rect, star, Palette.StarMissing);
                images[i].type = UnityEngine.UI.Image.Type.Simple;
                images[i].preserveAspect = true;
            }

            return images;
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
                element.FindPropertyRelative("doneMark").objectReferenceValue = chips[i].doneMark;
                element.FindPropertyRelative("punch").objectReferenceValue = chips[i].punch;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Shaded panel background plus a thin gold rim on top of it.</summary>
        private static void AddFramedPanel(RectTransform rect, GeneratedArt art, Color color)
        {
            AddImage(rect, art.ShadedPanel, color);
            RectTransform rim = CreateRect("Rim", rect, Vector2.zero, Vector2.one);
            AddImage(rim, art.PanelRim, new Color(Palette.Accent.r, Palette.Accent.g, Palette.Accent.b, 0.55f));
        }

        private static void AddPopIn(RectTransform rect)
        {
            rect.gameObject.AddComponent<CanvasGroup>();
            rect.gameObject.AddComponent<PopIn>();
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax)
        {
            return CreateRect(name, parent, anchorMin, anchorMax, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero);
        }

        private static RectTransform CreateRect(string name, Transform parent, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot,
            Vector2 anchoredPosition, Vector2 sizeDelta)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(parent, false);
            SetRect(rect, anchorMin, anchorMax, pivot, anchoredPosition, sizeDelta);
            return rect;
        }

        private static void SetRect(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 anchoredPosition, Vector2 sizeDelta)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = pivot;
            rect.anchoredPosition = anchoredPosition;
            rect.sizeDelta = sizeDelta;
        }

        private static void SetAnchorsAndOffsets(RectTransform rect, Vector2 anchorMin, Vector2 anchorMax, float left, float bottom, float right, float top)
        {
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            SetOffsets(rect, left, bottom, right, top);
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
            TextAlignmentOptions alignment, bool bold, Vector2 anchorMin, Vector2 anchorMax, Material material = null)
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
            if (material != null) label.fontSharedMaterial = material;
            return label;
        }

        private static UnityEngine.UI.Button CreateButton(string name, Transform parent, GeneratedArt art, string label, Color color,
            Color labelColor, Vector2 anchor, Vector2 pivot, Vector2 anchoredPosition, Vector2 size)
        {
            UnityEngine.UI.Button button = CreateButtonBase(name, parent, art, color, anchor, pivot, anchoredPosition, size);
            TMP_Text text = CreateText("Label", button.transform, label, TypeScale.Body * 1.1f, labelColor, TextAlignmentOptions.Center, true,
                Vector2.zero, Vector2.one);
            text.margin = new Vector4(0f, 8f, 0f, 0f); // optical centre: the button's lip is at the bottom
            return button;
        }

        private static UnityEngine.UI.Button CreateIconButton(string name, Transform parent, GeneratedArt art, ProceduralSprites.Icon icon, Color color,
            Vector2 anchor, Vector2 pivot, Vector2 anchoredPosition)
        {
            UnityEngine.UI.Button button = CreateButtonBase(name, parent, art, color, anchor, pivot, anchoredPosition, IconButtonSize);
            RectTransform iconRect = CreateRect("Icon", button.transform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 5f), new Vector2(64f, 64f));
            AddImage(iconRect, art.Icons[icon], Color.white).type = UnityEngine.UI.Image.Type.Simple;
            return button;
        }

        private static UnityEngine.UI.Button CreateButtonBase(string name, Transform parent, GeneratedArt art, Color color, Vector2 anchor, Vector2 pivot,
            Vector2 anchoredPosition, Vector2 size)
        {
            RectTransform rect = CreateRect(name, parent, anchor, anchor, pivot, anchoredPosition, size);
            UnityEngine.UI.Image image = AddImage(rect, art.Button, color);
            image.raycastTarget = true;

            var button = rect.gameObject.AddComponent<UnityEngine.UI.Button>();
            button.targetGraphic = image;
            UnityEngine.UI.ColorBlock colors = button.colors;
            colors.normalColor = Color.white;
            colors.highlightedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
            colors.selectedColor = Color.white;
            colors.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
            colors.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.6f);
            colors.fadeDuration = 0.1f;
            button.colors = colors;
            rect.gameObject.AddComponent<ButtonPressFeedback>();
            return button;
        }
    }
}
