using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace XaiCave.Editor
{
    // Menu commands to build the standalone app. Windows is the real target;
    // the macOS one is handy for testing on a Mac.
    public static class BuildScript
    {
        private static readonly string[] Scenes = { "Assets/Scenes/Main.unity" };

        [MenuItem("XAI CAVE/Build Windows (x64)")]
        public static void BuildWindows() =>
            Build(BuildTarget.StandaloneWindows64, "Builds/Windows/XaiCaveTestScenario.exe");

        [MenuItem("XAI CAVE/Build macOS")]
        public static void BuildMacOS() =>
            Build(BuildTarget.StandaloneOSX, "Builds/macOS/XaiCaveTestScenario.app");

        private static void Build(BuildTarget target, string path)
        {
            BuildReport report = BuildPipeline.BuildPlayer(Scenes, path, target, BuildOptions.None);
            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new System.Exception($"Build failed: {report.summary.result}, {report.summary.totalErrors} errors");
            }
            Debug.Log($"Build succeeded: {path} ({report.summary.totalSize / (1024 * 1024)} MB)");
        }
    }
}
