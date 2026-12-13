using System.Collections.Generic;
using System.Linq;
using JewelForge.Core;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace JewelForge.Gameplay.Tests
{
    /// <summary>Level assets: conversion to domain settings, validation, and the shipped level set.</summary>
    public class LevelConfigTests
    {
        private const string GameConfigPath = "Assets/_Project/Config/GameConfig.asset";
        private const int ShippedLevelCount = 15;

        private readonly List<Object> _created = new List<Object>();

        [TearDown]
        public void TearDown()
        {
            foreach (Object asset in _created) Object.DestroyImmediate(asset);
            _created.Clear();
        }

        [Test]
        public void LevelData_BecomesSettings_WithSizeTypesPresetsAndStars()
        {
            LevelConfig level = CreateLevel(serialized =>
            {
                serialized.FindProperty("width").intValue = 7;
                serialized.FindProperty("height").intValue = 5;
                serialized.FindProperty("tileTypeCount").intValue = 5;
                serialized.FindProperty("twoStarScore").intValue = 2000;
                serialized.FindProperty("threeStarScore").intValue = 2500;
                SetRows(serialized.FindProperty("tileRows"), ".......", "...4...", ".......", ".......", "0......");
                SetRows(serialized.FindProperty("blockerRows"), ".......", ".......", "..2....", ".......", ".......");
            });

            GameSessionSettings settings = level.CreateSessionSettings(new ScoringRules(10));

            Assert.AreEqual(7, settings.Width);
            Assert.AreEqual(5, settings.Height);
            Assert.AreEqual(5, settings.TileTypeCount);
            Assert.AreEqual(2, settings.InitialTiles.Count);
            Assert.AreEqual(new GridPosition(3, 3), settings.InitialTiles[0].Position);
            Assert.AreEqual(new GridPosition(2, 2), settings.Blockers.Single().Position);
            Assert.AreEqual(new StarThresholds(2000, 2500), settings.Stars);
        }

        [Test]
        public void BrokenLevelData_FailsWithTheLevelName()
        {
            LevelConfig level = CreateLevel(serialized => SetRows(serialized.FindProperty("tileRows"), "111....."));
            level.name = "BrokenLevel";

            var exception = Assert.Throws<System.InvalidOperationException>(() => level.CreateSessionSettings(new ScoringRules(10)));
            StringAssert.Contains("BrokenLevel", exception.Message);
        }

        [Test]
        public void Validation_ReportsMissingAndDuplicateIds_AndStructuralErrors()
        {
            GameConfig shipped = LoadShippedConfig();
            LevelConfig noId = CreateLevel(serialized => serialized.FindProperty("levelId").stringValue = string.Empty);
            LevelConfig duplicate = CreateLevel(serialized => serialized.FindProperty("levelId").stringValue = shipped.GetLevel(0).LevelId);
            LevelConfig tooManyTypes = CreateLevel(serialized =>
            {
                serialized.FindProperty("levelId").stringValue = "unique-test-id";
                serialized.FindProperty("tileTypeCount").intValue = 6;
                SetGoals(serialized.FindProperty("goals"), (GoalKind.CollectTiles, 30, 7));
            });

            // A copy of the shipped config whose list also holds the duplicate, so ids are compared within one config.
            GameConfig config = Object.Instantiate(shipped);
            _created.Add(config);
            var configObject = new SerializedObject(config);
            SerializedProperty levels = configObject.FindProperty("levels");
            levels.arraySize++;
            levels.GetArrayElementAtIndex(levels.arraySize - 1).objectReferenceValue = duplicate;
            configObject.ApplyModifiedPropertiesWithoutUndo();

            Assert.IsTrue(HasError(config.ValidateLevel(noId, 3), "no id"));
            Assert.IsTrue(HasError(config.ValidateLevel(duplicate, 3), "also used by"));
            Assert.IsTrue(HasError(config.ValidateLevel(tooManyTypes, 3), "type 7"));
        }

        [Test]
        public void ShippedConfig_HasFifteenLevels_WithUniqueIds()
        {
            GameConfig config = LoadShippedConfig();
            Assert.AreEqual(ShippedLevelCount, config.LevelCount);

            List<string> ids = config.GetLevelIds();
            Assert.IsTrue(ids.All(id => !string.IsNullOrWhiteSpace(id)));
            Assert.AreEqual(ids.Count, ids.Distinct().Count());
        }

        [Test]
        public void ShippedLevels_PassValidation_WithoutErrors([NUnit.Framework.Range(0, ShippedLevelCount - 1)] int index)
        {
            GameConfig config = LoadShippedConfig();
            LevelConfig level = config.GetLevel(index);

            List<ValidationIssue> issues = config.ValidateLevel(level, 20);

            Assert.IsFalse(LevelValidator.HasErrors(issues), $"{level.name}:\n{string.Join("\n", issues)}");
            Assert.IsTrue(config.CreateSessionSettings(level).Stars.IsConfigured, $"{level.name} has star thresholds");
        }

        private static GameConfig LoadShippedConfig()
        {
            var config = AssetDatabase.LoadAssetAtPath<GameConfig>(GameConfigPath);
            Assert.IsNotNull(config, $"{GameConfigPath} is missing; run the content builder.");
            return config;
        }

        private LevelConfig CreateLevel(System.Action<SerializedObject> edit)
        {
            var level = ScriptableObject.CreateInstance<LevelConfig>();
            _created.Add(level);
            var serialized = new SerializedObject(level);
            serialized.FindProperty("levelId").stringValue = System.Guid.NewGuid().ToString("N");
            edit(serialized);
            serialized.ApplyModifiedPropertiesWithoutUndo();
            return level;
        }

        private static void SetRows(SerializedProperty rows, params string[] values)
        {
            rows.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++) rows.GetArrayElementAtIndex(i).stringValue = values[i];
        }

        private static void SetGoals(SerializedProperty goals, params (GoalKind kind, int amount, int type)[] values)
        {
            goals.arraySize = values.Length;
            for (int i = 0; i < values.Length; i++)
            {
                SerializedProperty goal = goals.GetArrayElementAtIndex(i);
                goal.FindPropertyRelative("kind").enumValueIndex = (int)values[i].kind;
                goal.FindPropertyRelative("amount").intValue = values[i].amount;
                goal.FindPropertyRelative("tileType").intValue = values[i].type;
            }
        }

        private static bool HasError(IEnumerable<ValidationIssue> issues, string fragment) =>
            issues.Any(issue => issue.Severity == IssueSeverity.Error && issue.Message.Contains(fragment));
    }
}
