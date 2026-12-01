using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace ShadowForge.EditorTools
{
    public static class DemoBuildCheck
    {
        [MenuItem("ShadowForge/Build macOS Demo (Auto-Shots)")]
        public static void BuildMacDemo()
        {
            string outPath = "/tmp/c4_demo_app/ShadowForge.app";
            Directory.CreateDirectory(Path.GetDirectoryName(outPath));
            var opts = new BuildPlayerOptions
            {
                scenes = new[] { "Assets/Scenes/Main.scene" },
                locationPathName = outPath,
                target = BuildTarget.StandaloneOSX,
                options = BuildOptions.None
            };
            var rep = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[DemoBuildCheck] Build result: {rep.summary.result}, errors: {rep.summary.totalErrors}");
            if (rep.summary.result != BuildResult.Succeeded)
                EditorApplication.Exit(1);
        }
    }
}
