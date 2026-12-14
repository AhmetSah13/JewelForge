using System;
using System.IO;
using UnityEngine;

namespace JewelForge.Gameplay
{
    /// <summary>Writes a file through a temporary file and a replace, so an interrupted write never leaves a half-written file.</summary>
    internal static class AtomicFile
    {
        private const string TempSuffix = ".tmp";

        /// <summary>Returns false (and logs an error naming <paramref name="what"/>) when the file could not be written.</summary>
        public static bool TryWriteAllText(string path, string contents, string what)
        {
            string tempPath = path + TempSuffix;
            try
            {
                string directory = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);

                File.WriteAllText(tempPath, contents);
                if (File.Exists(path)) File.Replace(tempPath, path, null);
                else File.Move(tempPath, path);
                return true;
            }
            catch (Exception exception) when (exception is IOException || exception is UnauthorizedAccessException)
            {
                Debug.LogError($"Could not save {what} to '{path}': {exception.Message}");
                return false;
            }
        }
    }
}
