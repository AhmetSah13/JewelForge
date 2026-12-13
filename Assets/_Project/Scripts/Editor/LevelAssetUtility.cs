using System;
using System.Collections.Generic;
using System.IO;
using JewelForge.Gameplay;
using UnityEditor;
using UnityEngine;

namespace JewelForge.Editor
{
    /// <summary>
    /// Asset operations behind the Level Editor: creating, duplicating, ordering and removing level
    /// assets in a <see cref="GameConfig"/>'s list, and keeping every level's progress id set and unique.
    /// All changes are undoable and go through <see cref="SerializedObject"/>.
    /// </summary>
    public static class LevelAssetUtility
    {
        public const string DefaultLevelFolder = "Assets/_Project/Config/Levels";

        /// <summary>A new random id. Ids never derive from names, so renaming or copying a level cannot collide.</summary>
        public static string NewLevelId() => Guid.NewGuid().ToString("N");

        /// <summary>Creates a level with the board config's defaults and appends it to the config.</summary>
        public static LevelConfig CreateLevel(GameConfig config, string folder = DefaultLevelFolder)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));

            var level = ScriptableObject.CreateInstance<LevelConfig>();
            string path = AssetDatabase.GenerateUniqueAssetPath($"{folder}/Level{config.LevelCount + 1:00}_New.asset");
            AssetDatabase.CreateAsset(level, path);
            Undo.RegisterCreatedObjectUndo(level, "Create Level");

            var serialized = new SerializedObject(level);
            serialized.FindProperty("levelId").stringValue = NewLevelId();
            serialized.FindProperty("displayName").stringValue = "New Level";
            BoardConfig board = config.Board;
            if (board != null)
            {
                serialized.FindProperty("width").intValue = board.Width;
                serialized.FindProperty("height").intValue = board.Height;
                serialized.FindProperty("tileTypeCount").intValue = board.TileTypeCount;
            }

            serialized.ApplyModifiedPropertiesWithoutUndo();
            InsertLevel(config, level, config.LevelCount);
            AssetDatabase.SaveAssets();
            return level;
        }

        /// <summary>Copies a level next to the original, gives the copy a new id and inserts it after the original.</summary>
        public static LevelConfig DuplicateLevel(GameConfig config, LevelConfig source)
        {
            if (config == null) throw new ArgumentNullException(nameof(config));
            if (source == null) throw new ArgumentNullException(nameof(source));

            string sourcePath = AssetDatabase.GetAssetPath(source);
            if (string.IsNullOrEmpty(sourcePath)) throw new ArgumentException("The level is not an asset.", nameof(source));

            string directory = Path.GetDirectoryName(sourcePath)?.Replace('\\', '/');
            string copyPath = AssetDatabase.GenerateUniqueAssetPath($"{directory}/{source.name}_Copy.asset");
            if (!AssetDatabase.CopyAsset(sourcePath, copyPath)) throw new InvalidOperationException($"Could not copy {sourcePath}.");

            var copy = AssetDatabase.LoadAssetAtPath<LevelConfig>(copyPath);
            Undo.RegisterCreatedObjectUndo(copy, "Duplicate Level");
            var serialized = new SerializedObject(copy);
            serialized.FindProperty("levelId").stringValue = NewLevelId();
            serialized.FindProperty("displayName").stringValue = source.DisplayName + " Copy";
            serialized.ApplyModifiedPropertiesWithoutUndo();

            int sourceIndex = IndexOf(config, source);
            InsertLevel(config, copy, sourceIndex >= 0 ? sourceIndex + 1 : config.LevelCount);
            AssetDatabase.SaveAssets();
            return copy;
        }

        /// <summary>Moves the level at <paramref name="index"/> by <paramref name="offset"/> places. Returns its new index.</summary>
        public static int MoveLevel(GameConfig config, int index, int offset)
        {
            int target = Mathf.Clamp(index + offset, 0, config.LevelCount - 1);
            if (index < 0 || index >= config.LevelCount || target == index) return index;

            var serialized = new SerializedObject(config);
            serialized.FindProperty("levels").MoveArrayElement(index, target);
            serialized.ApplyModifiedProperties();
            return target;
        }

        /// <summary>Removes a level from the play order; the asset itself is kept.</summary>
        public static void RemoveFromConfig(GameConfig config, int index)
        {
            if (index < 0 || index >= config.LevelCount) return;

            var serialized = new SerializedObject(config);
            SerializedProperty levels = serialized.FindProperty("levels");
            levels.GetArrayElementAtIndex(index).objectReferenceValue = null;
            levels.DeleteArrayElementAtIndex(index);
            serialized.ApplyModifiedProperties();
        }

        /// <summary>
        /// Gives every listed level without an id, or with an id used by an earlier level, a new id.
        /// Returns the number of levels changed. Existing unique ids are never touched.
        /// </summary>
        public static int EnsureUniqueLevelIds(GameConfig config)
        {
            var seen = new HashSet<string>(StringComparer.Ordinal);
            var visited = new HashSet<LevelConfig>();
            int changed = 0;
            foreach (LevelConfig level in config.Levels)
            {
                if (level == null || !visited.Add(level)) continue; // the same asset listed twice keeps its id
                if (!string.IsNullOrWhiteSpace(level.LevelId) && seen.Add(level.LevelId)) continue;

                var serialized = new SerializedObject(level);
                serialized.FindProperty("levelId").stringValue = NewLevelId();
                serialized.ApplyModifiedProperties();
                seen.Add(level.LevelId);
                changed++;
            }

            return changed;
        }

        private static void InsertLevel(GameConfig config, LevelConfig level, int index)
        {
            var serialized = new SerializedObject(config);
            SerializedProperty levels = serialized.FindProperty("levels");
            index = Mathf.Clamp(index, 0, levels.arraySize);
            levels.InsertArrayElementAtIndex(index);
            levels.GetArrayElementAtIndex(index).objectReferenceValue = level;
            serialized.ApplyModifiedProperties();
        }

        private static int IndexOf(GameConfig config, LevelConfig level)
        {
            for (int i = 0; i < config.LevelCount; i++)
            {
                if (config.Levels[i] == level) return i;
            }

            return -1;
        }
    }
}
