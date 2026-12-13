using System.Linq;
using JewelForge.Editor;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace JewelForge.Gameplay.Tests
{
    /// <summary>Level Editor asset operations on real assets in a temporary folder.</summary>
    public class LevelAssetUtilityTests
    {
        private const string Folder = "Assets/_JewelForgeEditorTestTemp";

        private GameConfig _config;

        [SetUp]
        public void SetUp()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets", "_JewelForgeEditorTestTemp");
            _config = ScriptableObject.CreateInstance<GameConfig>();
            AssetDatabase.CreateAsset(_config, $"{Folder}/TestGameConfig.asset");
        }

        [TearDown]
        public void TearDown()
        {
            AssetDatabase.DeleteAsset(Folder);
        }

        [Test]
        public void CreateLevel_AddsAnAssetWithAFreshId_ToTheEndOfThePlayOrder()
        {
            LevelConfig first = LevelAssetUtility.CreateLevel(_config, Folder);
            LevelConfig second = LevelAssetUtility.CreateLevel(_config, Folder);

            Assert.AreEqual(2, _config.LevelCount);
            Assert.AreSame(second, _config.Levels[1]);
            Assert.IsTrue(AssetDatabase.Contains(second));
            Assert.IsFalse(string.IsNullOrWhiteSpace(first.LevelId));
            Assert.AreNotEqual(first.LevelId, second.LevelId);
        }

        [Test]
        public void DuplicateLevel_CopiesTheData_ButGetsAUniqueId_AndFollowsTheOriginal()
        {
            LevelConfig original = LevelAssetUtility.CreateLevel(_config, Folder);
            LevelAssetUtility.CreateLevel(_config, Folder);
            var serialized = new SerializedObject(original);
            serialized.FindProperty("moveLimit").intValue = 17;
            serialized.FindProperty("blockerRows").arraySize = 8;
            for (int i = 0; i < 8; i++) serialized.FindProperty("blockerRows").GetArrayElementAtIndex(i).stringValue = "..2.....";
            serialized.ApplyModifiedPropertiesWithoutUndo();

            LevelConfig copy = LevelAssetUtility.DuplicateLevel(_config, original);
            LevelConfig secondCopy = LevelAssetUtility.DuplicateLevel(_config, original);

            Assert.AreNotSame(original, copy);
            Assert.AreNotEqual(AssetDatabase.GetAssetPath(original), AssetDatabase.GetAssetPath(copy));
            Assert.AreEqual(17, copy.MoveLimit);
            CollectionAssert.AreEqual(original.BlockerRows, copy.BlockerRows);
            Assert.AreEqual(original.DisplayName + " Copy", copy.DisplayName);

            string[] ids = _config.Levels.Select(level => level.LevelId).ToArray();
            Assert.AreEqual(ids.Length, ids.Distinct().Count(), "every copy gets its own progress id");
            Assert.AreSame(secondCopy, _config.Levels[1], "a copy is inserted right after the original");
            Assert.AreSame(copy, _config.Levels[2]);
        }

        [Test]
        public void MoveAndRemove_ChangeOnlyThePlayOrder()
        {
            LevelConfig a = LevelAssetUtility.CreateLevel(_config, Folder);
            LevelConfig b = LevelAssetUtility.CreateLevel(_config, Folder);

            Assert.AreEqual(1, LevelAssetUtility.MoveLevel(_config, 0, 1));
            Assert.AreSame(b, _config.Levels[0]);
            Assert.AreEqual(0, LevelAssetUtility.MoveLevel(_config, 0, -1), "moving past the start is clamped");

            LevelAssetUtility.RemoveFromConfig(_config, 1);
            Assert.AreEqual(1, _config.LevelCount);
            Assert.IsTrue(AssetDatabase.Contains(a), "the asset is kept");
        }

        [Test]
        public void EnsureUniqueLevelIds_FixesMissingAndDuplicateIds_ButKeepsUniqueOnes()
        {
            LevelConfig a = LevelAssetUtility.CreateLevel(_config, Folder);
            LevelConfig b = LevelAssetUtility.CreateLevel(_config, Folder);
            LevelConfig c = LevelAssetUtility.CreateLevel(_config, Folder);
            string keptId = a.LevelId;
            SetId(b, keptId);
            SetId(c, string.Empty);

            Assert.AreEqual(2, LevelAssetUtility.EnsureUniqueLevelIds(_config));

            Assert.AreEqual(keptId, a.LevelId);
            Assert.AreNotEqual(keptId, b.LevelId);
            Assert.IsFalse(string.IsNullOrWhiteSpace(c.LevelId));
            Assert.AreEqual(0, LevelAssetUtility.EnsureUniqueLevelIds(_config), "running again changes nothing");
        }

        private static void SetId(LevelConfig level, string id)
        {
            var serialized = new SerializedObject(level);
            serialized.FindProperty("levelId").stringValue = id;
            serialized.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
