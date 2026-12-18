using System.Collections.Generic;
using Lemons.Game.Rendering;
using UnityEngine;

namespace Lemons.Editor.Builders
{
    /// <summary>
    /// Junta muchas piezas pequeñas (cajas, cilindros, bolas) en una malla por material y trozo de ciudad, con el
    /// color en los vértices. Así la ciudad entera son pocas decenas de draw calls. Las colisiones van aparte.
    /// </summary>
    public sealed class CityBatch
    {
        private sealed class Lists
        {
            public readonly List<Vector3> V = new List<Vector3>();
            public readonly List<Vector3> N = new List<Vector3>();
            public readonly List<Color> C = new List<Color>();
            public readonly List<Vector4> S = new List<Vector4>();
            public readonly List<int> T = new List<int>();
        }

        private sealed class Source
        {
            public Vector3[] V, N;
            public Vector4[] S;
            public int[] T;
        }

        private readonly Dictionary<Material, Lists> byMaterial = new Dictionary<Material, Lists>();
        private static readonly Dictionary<string, Source> Cache = new Dictionary<string, Source>();

        public int VertexCount
        {
            get { int n = 0; foreach (var l in byMaterial.Values) n += l.V.Count; return n; }
        }

        public static void ClearCache() => Cache.Clear();

        // ------------------------------------------------------------------ piezas

        /// <summary>Caja con aristas biseladas (para cuerpos de edificio, que llevan contorno).</summary>
        public void Box(Material mat, Vector3 center, Vector3 size, Color color, float bevel = 0.12f, float yaw = 0)
        {
            string key = $"bb{size.x:0.##}_{size.y:0.##}_{size.z:0.##}_{bevel:0.##}";
            var src = Get(key, () => MeshFactory.BeveledBox(size, bevel));
            Add(src, Matrix4x4.TRS(center, Quaternion.Euler(0, yaw, 0), Vector3.one), color, mat);
        }

        /// <summary>Caja de 24 vértices sin bisel (suelos, ventanas, rayas).</summary>
        public void Flat(Material mat, Vector3 center, Vector3 size, Color color, float yaw = 0)
        {
            Add(SimpleBox(), Matrix4x4.TRS(center, Quaternion.Euler(0, yaw, 0), size), color, mat);
        }

        public void Cyl(Material mat, Vector3 center, float radius, float height, Color color, int segments = 10, float topRadius = -1, Vector3? euler = null)
        {
            string key = $"cy{radius:0.###}_{height:0.##}_{segments}_{topRadius:0.###}";
            var src = Get(key, () => MeshFactory.Cylinder(radius, height, segments, "cyl", topRadius));
            Add(src, Matrix4x4.TRS(center, Quaternion.Euler(euler ?? Vector3.zero), Vector3.one), color, mat);
        }

        public void Ball(Material mat, Vector3 center, float radius, Vector3 scale, Color color)
        {
            string key = $"ba{radius:0.###}_{scale.x:0.##}_{scale.y:0.##}_{scale.z:0.##}";
            var src = Get(key, () => MeshFactory.Sphere(radius, 6, 10, "ball", scale));
            Add(src, Matrix4x4.TRS(center, Quaternion.identity, Vector3.one), color, mat);
        }

        private static Source Get(string key, System.Func<Mesh> make)
        {
            key = key.Replace(',', '.');
            if (Cache.TryGetValue(key, out var s)) return s;
            var m = make();
            var uv = new List<Vector4>();
            m.GetUVs(3, uv);
            s = new Source { V = m.vertices, N = m.normals, S = uv.Count == m.vertexCount ? uv.ToArray() : null, T = m.triangles };
            Object.DestroyImmediate(m);
            Cache[key] = s;
            return s;
        }

        private static Source unitBox;

        /// <summary>Cubo unidad de 24 vértices; la normal suavizada (contorno) es la diagonal de la esquina.</summary>
        private static Source SimpleBox()
        {
            if (unitBox != null) return unitBox;
            var v = new List<Vector3>();
            var n = new List<Vector3>();
            var s = new List<Vector4>();
            var t = new List<int>();
            void Face(Vector3 normal, Vector3 u, Vector3 w)
            {
                int i0 = v.Count;
                var c = normal * 0.5f;
                Vector3[] corners = { c - u * 0.5f - w * 0.5f, c + u * 0.5f - w * 0.5f, c + u * 0.5f + w * 0.5f, c - u * 0.5f + w * 0.5f };
                foreach (var p in corners)
                {
                    v.Add(p);
                    n.Add(normal);
                    var d = new Vector3(Mathf.Sign(p.x), Mathf.Sign(p.y), Mathf.Sign(p.z)).normalized;
                    s.Add(new Vector4(d.x, d.y, d.z, 0));
                }
                // u × w = normal: (0, 1, 2) y (0, 2, 3) quedan de frente hacia fuera (como en MeshFactory).
                t.Add(i0); t.Add(i0 + 1); t.Add(i0 + 2);
                t.Add(i0); t.Add(i0 + 2); t.Add(i0 + 3);
            }
            Face(Vector3.forward, Vector3.right, Vector3.up);
            Face(Vector3.back, Vector3.left, Vector3.up);
            Face(Vector3.right, Vector3.back, Vector3.up);
            Face(Vector3.left, Vector3.forward, Vector3.up);
            Face(Vector3.up, Vector3.right, Vector3.back);
            Face(Vector3.down, Vector3.right, Vector3.forward);
            unitBox = new Source { V = v.ToArray(), N = n.ToArray(), S = s.ToArray(), T = t.ToArray() };
            return unitBox;
        }

        private void Add(Source src, Matrix4x4 m, Color color, Material mat)
        {
            if (!byMaterial.TryGetValue(mat, out var l)) byMaterial[mat] = l = new Lists();
            int start = l.V.Count;
            var nm = m.inverse.transpose;
            for (int i = 0; i < src.V.Length; i++)
            {
                l.V.Add(m.MultiplyPoint3x4(src.V[i]));
                l.N.Add(nm.MultiplyVector(src.N[i]).normalized);
                l.C.Add(color);
                var sn = src.S != null ? (Vector3)src.S[i] : src.N[i];
                var ws = nm.MultiplyVector(sn).normalized;
                l.S.Add(new Vector4(ws.x, ws.y, ws.z, 0));
            }
            foreach (int idx in src.T) l.T.Add(start + idx);
        }

        // ------------------------------------------------------------------ volcado

        /// <summary>Crea un objeto por material con la malla combinada (guardada como asset) y vacía el lote.</summary>
        public void Flush(BuildKit kit, Transform parent, string name, Vector3 origin)
        {
            foreach (var kv in byMaterial)
            {
                var l = kv.Value;
                if (l.V.Count == 0) continue;
                var mat = kv.Key;
                var mesh = kit.SaveMesh($"City/{name}_{mat.name}", () =>
                {
                    var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    var local = new List<Vector3>(l.V.Count);
                    foreach (var p in l.V) local.Add(p - origin);
                    m.SetVertices(local);
                    m.SetNormals(l.N);
                    m.SetColors(l.C);
                    m.SetUVs(3, l.S);
                    m.SetTriangles(l.T, 0);
                    m.RecalculateBounds();
                    return m;
                });
                var go = new GameObject(name + "_" + mat.name);
                go.transform.SetParent(parent, false);
                // Los vértices ya están en orientación de mundo: el objeto no hereda el giro del padre.
                go.transform.SetPositionAndRotation(origin, Quaternion.identity);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                go.isStatic = true;
            }
            byMaterial.Clear();
        }
    }
}
