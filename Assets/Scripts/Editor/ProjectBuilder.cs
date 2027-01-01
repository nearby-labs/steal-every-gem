using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace StealEveryGem.EditorTools
{
    public static class ProjectBuilder
    {
        private const string LinuxOutputPath = "Builds/Linux/StealEveryGem.x86_64";

        [MenuItem("Steal Every Gem/Build/Linux Development")]
        public static void BuildLinuxDevelopment()
        {
            var scenes = EditorBuildSettings.scenes
                .Where(scene => scene.enabled)
                .Select(scene => scene.path)
                .ToArray();

            if (scenes.Length == 0)
            {
                throw new InvalidOperationException("No enabled scenes are configured in EditorBuildSettings.");
            }

            Directory.CreateDirectory(Path.GetDirectoryName(LinuxOutputPath) ?? "Builds/Linux");

            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes,
                locationPathName = LinuxOutputPath,
                target = BuildTarget.StandaloneLinux64,
                options = BuildOptions.Development
            });

            if (report.summary.result != BuildResult.Succeeded)
            {
                throw new InvalidOperationException($"Linux development build failed: {report.summary.result}");
            }

            Debug.Log($"Linux development build succeeded: {report.summary.outputPath} ({report.summary.totalSize} bytes)");
        }
    }
}
