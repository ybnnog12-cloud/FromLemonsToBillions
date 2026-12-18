using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Lemons.Editor.Builders
{
    /// <summary>Builds de jugador desde batchmode: -executeMethod Lemons.Editor.Builders.BuildAll.Windows (o Linux, Mac).</summary>
    public static class BuildAll
    {
        [MenuItem("Lemons/Build/Regenerar todo")]
        public static void RegenerateAll() => BootSceneBuilder.Build();

        public static void Windows() => Run(BuildTarget.StandaloneWindows64, "Builds/Windows/FromLemonsToBillions.exe");
        public static void Linux() => Run(BuildTarget.StandaloneLinux64, "Builds/Linux/FromLemonsToBillions.x86_64");
        public static void Mac() => Run(BuildTarget.StandaloneOSX, "Builds/Mac/FromLemonsToBillions.app");

        private static void Run(BuildTarget target, string path)
        {
            RegenerateAll();
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = new[] { BootSceneBuilder.ScenePath },
                locationPathName = path,
                target = target,
                options = BuildOptions.None,
            });
            Debug.Log($"[Lemons] Build {target}: {report.summary.result}, {report.summary.totalErrors} errores");
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
