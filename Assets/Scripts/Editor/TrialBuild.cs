using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;

namespace EpochOfWar.Editor
{
    public static class TrialBuild
    {
        [MenuItem("Epoch of War/Balance/Build Windows Trial")]
        public static void Build()
        {
            var options = new BuildPlayerOptions
            {
                target = BuildTarget.StandaloneWindows64,
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                locationPathName = "Builds/WindowsTrial/ARES.exe",
                extraScriptingDefines = new[] { "ARES_BALANCE_TRIAL" }
            };
            var report = BuildPipeline.BuildPlayer(options);
            UnityEngine.Debug.Log($"TRIAL BUILD {report.summary.result} errors={report.summary.totalErrors} warnings={report.summary.totalWarnings}");
            if (report.summary.result != BuildResult.Succeeded)
                throw new System.InvalidOperationException("Windows trial build failed");
        }
    }
}
