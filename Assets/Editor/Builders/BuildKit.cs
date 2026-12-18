using System.Collections.Generic;
using System.IO;
using Lemons.Game.Rendering;
using UnityEditor;
using UnityEngine;

namespace Lemons.Editor.Builders
{
    /// <summary>
    /// Utilidades de los builders: materiales toon por color y mallas generadas, guardados como assets
    /// en Assets/Art/Generated para que las escenas los referencien.
    /// </summary>
    public sealed class BuildKit
    {
        public const string Generated = "Assets/Art/Generated";
        private readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        private readonly Dictionary<string, Mesh> meshes = new Dictionary<string, Mesh>();
        private readonly Shader toon;
        public CityPalette Palette { get; }

        public BuildKit(CityPalette palette)
        {
            Palette = palette;
            toon = Shader.Find("Lemons/Toon");
            if (toon == null) throw new System.InvalidOperationException("No encuentro el shader Lemons/Toon");
            Directory.CreateDirectory(Generated + "/Materials");
            Directory.CreateDirectory(Generated + "/Meshes");
            Directory.CreateDirectory(Generated + "/Prefabs");
        }

        public Material Mat(string name, Color color, float rim = 0.2f, float spec = 0.15f)
        {
            if (materials.TryGetValue(name, out var m)) return m;
            // Se reutiliza el asset si ya existe: así los GUID no cambian entre regeneraciones.
            string path = $"{Generated}/Materials/{name}.mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            bool isNew = m == null;
            if (isNew) m = new Material(toon) { name = name };
            m.shader = toon;
            m.enableInstancing = true;
            m.SetColor("_BaseColor", color);
            m.SetColor("_ShadowTint", Palette.shadowTint);
            m.SetFloat("_RimStrength", rim);
            m.SetFloat("_SpecStrength", spec);
            if (isNew) AssetDatabase.CreateAsset(m, path); else EditorUtility.SetDirty(m);
            materials[name] = m;
            return m;
        }

        public Mesh SaveMesh(string name, System.Func<Mesh> make)
        {
            if (meshes.TryGetValue(name, out var mesh)) return mesh;
            var fresh = make();
            fresh.name = name;
            string path = $"{Generated}/Meshes/{name}.asset";
            mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (mesh == null)
            {
                string dir = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
                if (!AssetDatabase.IsValidFolder(dir))
                {
                    System.IO.Directory.CreateDirectory(dir);
                    AssetDatabase.ImportAsset(dir);
                }
                mesh = fresh;
                AssetDatabase.CreateAsset(mesh, path);
            }
            else { EditorUtility.CopySerialized(fresh, mesh); Object.DestroyImmediate(fresh); EditorUtility.SetDirty(mesh); }
            meshes[name] = mesh;
            return mesh;
        }

        public Mesh Box(Vector3 size, float bevel = 0.03f)
        {
            string key = $"box_{size.x:0.###}x{size.y:0.###}x{size.z:0.###}_b{bevel:0.###}".Replace(',', '.');
            return SaveMesh(key, () => MeshFactory.BeveledBox(size, bevel));
        }

        public Mesh Cyl(float radius, float height, int segments = 16, float topRadius = -1)
        {
            string key = $"cyl_r{radius:0.###}_h{height:0.###}_s{segments}_t{topRadius:0.###}".Replace(',', '.');
            return SaveMesh(key, () => MeshFactory.Cylinder(radius, height, segments, "cyl", topRadius));
        }

        public Mesh Ball(float radius, Vector3? scale = null, int rings = 8, int segments = 12)
        {
            var s = scale ?? Vector3.one;
            string key = $"ball_r{radius:0.###}_{s.x:0.##}_{s.y:0.##}_{s.z:0.##}_{rings}_{segments}".Replace(',', '.');
            return SaveMesh(key, () => MeshFactory.Sphere(radius, rings, segments, "ball", s));
        }

        /// <summary>Objeto con malla y material; colisión de caja opcional.</summary>
        public GameObject Part(string name, Transform parent, Mesh mesh, Material mat, Vector3 localPos, Vector3? euler = null, bool collider = false)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler ?? Vector3.zero);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (collider)
            {
                var bc = go.AddComponent<BoxCollider>();
                bc.center = mesh.bounds.center;
                bc.size = mesh.bounds.size;
            }
            return go;
        }

        public static GameObject Empty(string name, Transform parent, Vector3 localPos, Vector3? euler = null)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = Quaternion.Euler(euler ?? Vector3.zero);
            return go;
        }
    }
}
