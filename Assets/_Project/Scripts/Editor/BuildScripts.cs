using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace JewelForge.Editor
{
    /// <summary>Command-line and menu entry points for player builds. Output goes to Builds/ (git-ignored).</summary>
    public static class BuildScripts
    {
        private const string BuildRoot = "Builds";

        [MenuItem("JewelForge/Build/Windows (Development)")]
        public static string BuildWindowsDevelopment()
        {
            string location = Path.Combine(BuildRoot, "Windows", "JewelForge.exe");
            return Build(BuildTarget.StandaloneWindows64, location, BuildOptions.Development);
        }

        private static string Build(BuildTarget target, string locationPathName, BuildOptions options)
        {
            var buildOptions = new BuildPlayerOptions
            {
                scenes = new[] { GameContentBuilder.ScenePath },
                locationPathName = locationPathName,
                target = target,
                options = options,
            };

            BuildReport report = BuildPipeline.BuildPlayer(buildOptions);
            BuildSummary summary = report.summary;
            string message = $"{summary.platform} build {summary.result}: {summary.totalErrors} errors, {summary.totalWarnings} warnings, " +
                             $"{summary.totalSize / (1024f * 1024f):F1} MB in {summary.totalTime.TotalSeconds:F0}s -> {summary.outputPath}";

            if (summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException(message);
            }

            return message;
        }
    }
}
