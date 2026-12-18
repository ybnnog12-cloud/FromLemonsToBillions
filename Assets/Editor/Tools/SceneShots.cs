using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lemons.Editor.Tools
{
    /// <summary>
    /// Capturas de la escena desde puntos fijos, para revisar el aspecto sin abrir el editor
    /// (-executeMethod Lemons.Editor.Tools.SceneShots.Take). Se guardan en Logs/shots (no se suben).
    /// </summary>
    public static class SceneShots
    {
        [MenuItem("Lemons/Dev/Capturas de Villalimón")]
        public static void Take()
        {
            EditorSceneManager.OpenScene(Builders.VillalimonBuilder.ScenePath);
            Directory.CreateDirectory("Logs/shots");
            var cam = Object.FindFirstObjectByType<Camera>();
            var work = GameObject.Find("WorkPose").transform;
            Shot(cam, "work", work.position, work.rotation);
            Shot(cam, "front", new Vector3(0, 1.8f, 4.5f), Quaternion.Euler(10, 0, 0));
            Shot(cam, "paco", new Vector3(-3.6f, 1.75f, 6.6f), Quaternion.LookRotation(new Vector3(-2.2f, 1.5f, 7f) - new Vector3(-3.6f, 1.75f, 6.6f)));
            Shot(cam, "street", new Vector3(12, 2.2f, 2), Quaternion.Euler(8, -110, 0));
            Debug.Log("[Lemons] Capturas en Logs/shots");
        }

        private static void Shot(Camera cam, string name, Vector3 pos, Quaternion rot)
        {
            cam.transform.SetPositionAndRotation(pos, rot);
            var rt = new RenderTexture(1280, 720, 24);
            cam.targetTexture = rt;
            cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            File.WriteAllBytes($"Logs/shots/{name}.png", tex.EncodeToPNG());
            RenderTexture.active = null;
            cam.targetTexture = null;
            Object.DestroyImmediate(tex);
            rt.Release();
        }
    }
}
