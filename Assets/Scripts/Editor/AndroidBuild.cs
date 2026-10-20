using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace EchoRun.EditorTools
{
    /// <summary>
    /// Builds a side-loadable test APK of Game.unity to Builds/EchoRun.apk, signed with Unity's debug key.
    /// Player settings are not changed here (see GameSceneBuilder). Not a release build: Phase 8 adds the .aab.
    /// Batch mode: -buildTarget Android -executeMethod EchoRun.EditorTools.AndroidBuild.BuildApkFromCommandLine
    /// </summary>
    public static class AndroidBuild
    {
        private const string ScenePath = "Assets/Scenes/Game.unity";
        private const string OutputPath = "Builds/EchoRun.apk";

        [MenuItem("Echo Run/Build Test APK")]
        private static void BuildFromMenu()
        {
            BuildApk();
        }

        public static void BuildApkFromCommandLine()
        {
            BuildApk();
        }

        public static void BuildApk()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(OutputPath));
            EditorUserBuildSettings.buildAppBundle = false;

            var options = new BuildPlayerOptions
            {
                scenes = new[] { ScenePath },
                locationPathName = OutputPath,
                target = BuildTarget.Android,
                targetGroup = BuildTargetGroup.Android,
                options = BuildOptions.None,
            };

            BuildReport report = BuildPipeline.BuildPlayer(options);
            BuildSummary summary = report.summary;
            if (summary.result != BuildResult.Succeeded)
            {
                // Throwing makes batch mode exit with a non-zero code.
                throw new Exception($"[AndroidBuild] Build {summary.result} with {summary.totalErrors} error(s). See the log.");
            }

            float megabytes = new FileInfo(OutputPath).Length / (1024f * 1024f);
            Debug.Log($"[AndroidBuild] Built {OutputPath} ({megabytes:0.0} MB) in {summary.totalTime.TotalSeconds:0} s.");
        }
    }
}
