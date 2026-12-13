using System.IO;
using JewelForge.Core;
using NUnit.Framework;
using UnityEngine;

namespace JewelForge.Gameplay.Tests
{
    /// <summary>JSON progress persistence, including missing, damaged and hand-edited files.</summary>
    public class ProgressStoreTests
    {
        private string _directory;
        private string _path;

        [SetUp]
        public void SetUp()
        {
            _directory = Path.Combine(Path.GetTempPath(), "JewelForgeTests", System.Guid.NewGuid().ToString("N"));
            _path = Path.Combine(_directory, JsonProgressStore.DefaultFileName);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_directory)) Directory.Delete(_directory, recursive: true);
        }

        [Test]
        public void MissingFile_MeansANewPlayer()
        {
            PlayerProgress progress = new JsonProgressStore(_path).Load();
            Assert.AreEqual(0, progress.RecordCount);
            Assert.IsFalse(File.Exists(_path));
        }

        [Test]
        public void SavedProgress_LoadsBack_AndLeavesNoTemporaryFile()
        {
            var store = new JsonProgressStore(_path);
            var progress = new PlayerProgress();
            progress.RecordWin("Level01", 2100, 2);
            progress.RecordWin("Level02", 3900, 3);

            Assert.IsTrue(store.Save(progress), "the folder is created when missing");
            progress.RecordWin("Level01", 2500, 3);
            Assert.IsTrue(store.Save(progress), "saving again replaces the file");

            PlayerProgress loaded = new JsonProgressStore(_path).Load();
            Assert.AreEqual(2, loaded.RecordCount);
            Assert.AreEqual(3, loaded.GetStars("Level01"));
            Assert.AreEqual(2500, loaded.GetRecord("Level01").BestScore);
            Assert.AreEqual(3900, loaded.GetRecord("Level02").BestScore);
            Assert.AreEqual(1, Directory.GetFiles(_directory).Length, "only progress.json remains");
        }

        [TestCase("{ not json")]
        [TestCase("")]
        [TestCase("null")]
        [TestCase("{\"version\": 99, \"levels\": []}")]
        [TestCase("{\"levels\": [{\"id\": \"a\", \"stars\": 3, \"score\": 10}]}")]
        public void UnreadableFile_IsMovedAside_AndProgressStartsFresh(string content)
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllText(_path, content);

            PlayerProgress progress = new JsonProgressStore(_path).Load();

            Assert.AreEqual(0, progress.RecordCount);
            Assert.IsFalse(File.Exists(_path));
            Assert.AreEqual(content, File.ReadAllText(_path + JsonProgressStore.CorruptSuffix), "the original bytes are kept");
        }

        [Test]
        public void HandEditedValues_AreSanitised()
        {
            Directory.CreateDirectory(_directory);
            File.WriteAllText(_path,
                "{\"version\": 1, \"levels\": [" +
                "{\"id\": \"ok\", \"stars\": 9, \"score\": -5}," +
                "{\"id\": \"\", \"stars\": 3, \"score\": 100}," +
                "{\"id\": \"zero\", \"stars\": 0, \"score\": 100}]}");

            PlayerProgress progress = new JsonProgressStore(_path).Load();

            Assert.AreEqual(1, progress.RecordCount);
            Assert.AreEqual(3, progress.GetStars("ok"));
            Assert.AreEqual(0, progress.GetRecord("ok").BestScore);
            Assert.IsTrue(File.Exists(_path), "a readable file is not treated as corrupt");
        }
    }
}
