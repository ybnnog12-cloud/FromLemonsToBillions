using System.IO;
using UnityEditor;
using UnityEditor.AddressableAssets.Settings;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Lemons.Editor.Builders
{
    /// <summary>Builds de jugador desde batchmode: -executeMethod Lemons.Editor.Builders.BuildAll.Windows (o Linux, Mac).</summary>
    public static class BuildAll
    {
        /// <summary>Escenas que entran en el juego, en orden. La primera es la que se abre al arrancar.</summary>
        public static readonly string[] Scenes = { VillalimonBuilder.ScenePath };

        [MenuItem("Lemons/Build/Regenerar todo")]
        public static void RegenerateAll()
        {
            LocalizationBuilder.Build();
            BootSceneBuilder.Build();
            VillalimonBuilder.Build();
            EditorBuildSettings.scenes = System.Array.ConvertAll(Scenes, s => new EditorBuildSettingsScene(s, true));
            AssetDatabase.SaveAssets();
        }

        public static void Windows() => Run(BuildTarget.StandaloneWindows64, "Builds/Windows/FromLemonsToBillions.exe");
        public static void Linux() => Run(BuildTarget.StandaloneLinux64, "Builds/Linux/FromLemonsToBillions.x86_64");
        public static void Mac() => Run(BuildTarget.StandaloneOSX, "Builds/Mac/FromLemonsToBillions.app");

        private static void Run(BuildTarget target, string path)
        {
            RegenerateAll();
            if (EditorUserBuildSettings.activeBuildTarget != target)
                EditorUserBuildSettings.SwitchActiveBuildTarget(BuildPipeline.GetBuildTargetGroup(target), target);
            // Los textos traducidos viajan como contenido de Addressables: hay que construirlos antes.
            AddressableAssetSettings.BuildPlayerContent(out var addressables);
            if (!string.IsNullOrEmpty(addressables.Error))
            {
                Debug.LogError("[Lemons] Addressables: " + addressables.Error);
                EditorApplication.Exit(1);
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = Scenes,
                locationPathName = path,
                target = target,
                // LEMONS_DEV=1: compilación de desarrollo, con números de línea en los errores.
                options = System.Environment.GetEnvironmentVariable("LEMONS_DEV") == "1" ? BuildOptions.Development : BuildOptions.None,
            });
            Debug.Log($"[Lemons] Build {target}: {report.summary.result}, {report.summary.totalErrors} errores");
            if (report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
