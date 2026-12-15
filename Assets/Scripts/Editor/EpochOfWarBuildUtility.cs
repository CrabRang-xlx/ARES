#nullable disable

using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace EpochOfWar.Editor
{
    public static class EpochOfWarBuildUtility
    {
        public static readonly string[] Era1AndEra2BuildScenes =
        {
            "Assets/Scenes/WorldMap_Main.unity",
            "Assets/Scenes/Gate2_Thermopylae_Sandbox.unity",
            "Assets/Scenes/Era1_Alesia.unity",
            "Assets/Scenes/Era1_Boss_Cannae.unity",
            "Assets/Scenes/Era2_RainSiegeBridge.unity",
            "Assets/Scenes/Era2_BurningKeep.unity",
            "Assets/Scenes/Era2_Boss_Agincourt.unity"
        };

        [MenuItem("Tools/EpochOfWar/Build Windows x64 Standalone (Era 1 + Era 2)")]
        public static void BuildEra1AndEra2WindowsPlayer()
        {
            foreach (string scenePath in Era1AndEra2BuildScenes)
            {
                if (!File.Exists(scenePath))
                    throw new FileNotFoundException($"Required campaign scene missing before build: {scenePath}", scenePath);
            }

            PlayerSettings.companyName = "EpochOfWar";
            PlayerSettings.productName = "EpochOfWar";
            PlayerSettings.bundleVersion = "0.2.0-era1-era2";
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.defaultScreenWidth = 1920;
            PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.resizableWindow = true;
            PlayerSettings.runInBackground = false;

            string projectRoot = Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
            string outDir = Path.Combine(projectRoot, "Builds", "EpochOfWar_Era1_Era2_Win64");
            if (Directory.Exists(outDir))
                Directory.Delete(outDir, true);
            Directory.CreateDirectory(outDir);

            string exePath = Path.Combine(outDir, "EpochOfWar.exe");
            var options = new BuildPlayerOptions
            {
                scenes = Era1AndEra2BuildScenes.ToArray(),
                locationPathName = exePath,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            Debug.Log($"[EpochOfWarBuildUtility] Result={summary.result} Size={summary.totalSize / (1024f * 1024f):F2} MB Errors={summary.totalErrors} Warnings={summary.totalWarnings} Output={exePath}");
            if (summary.result != BuildResult.Succeeded || !File.Exists(exePath))
                throw new InvalidOperationException($"Windows x64 build failed: result={summary.result}, errors={summary.totalErrors}");
        }
    }
}
