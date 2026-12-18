using Lemons.Game;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lemons.Editor.Builders
{
    /// <summary>Genera la escena inicial de M0 desde código (regla 3: nada a mano).</summary>
    public static class BootSceneBuilder
    {
        public const string ScenePath = "Assets/Scenes/Boot.unity";

        [MenuItem("Lemons/Build/Escena inicial")]
        public static void Build()
        {
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            var cam = new GameObject("Main Camera");
            cam.tag = "MainCamera";
            var camera = cam.AddComponent<Camera>();
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.16f, 0.55f, 0.6f);

            var light = new GameObject("Sun").AddComponent<Light>();
            light.type = LightType.Directional;
            light.transform.rotation = Quaternion.Euler(50f, -30f, 0f);

            new GameObject("HelloLemon").AddComponent<HelloLemon>();

            EditorSceneManager.SaveScene(scene, ScenePath);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
            AssetDatabase.SaveAssets();
            Debug.Log("[Lemons] Escena inicial generada: " + ScenePath);
        }
    }
}
