using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;

namespace JewelForge.Editor
{
    /// <summary>
    /// Turns on automatic IndexedDB synchronisation in Web builds. The default template leaves it off,
    /// so files under persistentDataPath (progress, settings) would be lost when the page is reloaded.
    /// </summary>
    internal sealed class WebPersistencePostprocess : IPostprocessBuildWithReport
    {
        private const string DisabledLine = "// config.autoSyncPersistentDataPath = true;";
        private const string EnabledLine = "config.autoSyncPersistentDataPath = true;";

        public int callbackOrder => 0;

        public void OnPostprocessBuild(BuildReport report)
        {
            if (report.summary.platform != BuildTarget.WebGL) return;

            string indexPath = Path.Combine(report.summary.outputPath, "index.html");
            string html = File.ReadAllText(indexPath);
            if (html.Contains(DisabledLine))
            {
                File.WriteAllText(indexPath, html.Replace(DisabledLine, EnabledLine));
            }
            else if (!html.Contains(EnabledLine))
            {
                throw new BuildFailedException($"'{indexPath}' has no autoSyncPersistentDataPath line: saves would not persist. Check the Web template.");
            }
        }
    }
}
