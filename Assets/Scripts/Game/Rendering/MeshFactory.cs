using System.Collections.Generic;
using UnityEngine;

namespace Lemons.Game.Rendering
{
    /// <summary>
    /// Mallas low-poly generadas por código (§16.2): cajas biseladas, cilindros y esferas.
    /// Todas guardan normales suavizadas en UV3 para que el contorno no se abra en las aristas.
    /// </summary>
    public static class MeshFactory
    {
        /// <summary>Caja con aristas achaflanadas. <paramref name="bevel"/> en metros.</summary>
        public static Mesh BeveledBox(Vector3 size, float bevel, string name = "BeveledBox")
        {
            Vector3 h = size * 0.5f;
            float r = Mathf.Clamp(bevel, 0.001f, Mathf.Min(h.x, Mathf.Min(h.y, h.z)) * 0.95f);
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();
            // Cada cara es una rejilla 4×4 con líneas en el borde y donde empieza el bisel.
            AddFace(Vector3.forward, Vector3.right, Vector3.up, h, r, verts, norms, tris);
            AddFace(Vector3.back, Vector3.left, Vector3.up, h, r, verts, norms, tris);
            AddFace(Vector3.right, Vector3.back, Vector3.up, h, r, verts, norms, tris);
            AddFace(Vector3.left, Vector3.forward, Vector3.up, h, r, verts, norms, tris);
            AddFace(Vector3.up, Vector3.right, Vector3.back, h, r, verts, norms, tris);
            AddFace(Vector3.down, Vector3.right, Vector3.forward, h, r, verts, norms, tris);
            return Build(name, verts, norms, tris);
        }

        private static void AddFace(Vector3 n, Vector3 u, Vector3 v, Vector3 h, float r,
            List<Vector3> verts, List<Vector3> norms, List<int> tris)
        {
            float hu = Mathf.Abs(Vector3.Dot(h, u)), hv = Mathf.Abs(Vector3.Dot(h, v)), hn = Mathf.Abs(Vector3.Dot(h, n));
            float[] us = { -hu, -hu + r, hu - r, hu };
            float[] vs = { -hv, -hv + r, hv - r, hv };
            int start = verts.Count;
            for (int j = 0; j < 4; j++)
            for (int i = 0; i < 4; i++)
            {
                Vector3 p = n * hn + u * us[i] + v * vs[j];
                // Punto de la caja interior (reducida en r) más cercano; el vértice se empuja r desde él.
                Vector3 inner = new Vector3(
                    Mathf.Clamp(p.x, -h.x + r, h.x - r),
                    Mathf.Clamp(p.y, -h.y + r, h.y - r),
                    Mathf.Clamp(p.z, -h.z + r, h.z - r));
                Vector3 dir = (p - inner).normalized;
                verts.Add(inner + dir * r);
                norms.Add(dir);
            }
            for (int j = 0; j < 3; j++)
            for (int i = 0; i < 3; i++)
            {
                int a = start + j * 4 + i, b = a + 1, c = a + 4, d = c + 1;
                // u × v = n en todas las caras: (a, b, c) queda de frente hacia fuera.
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(b); tris.Add(d); tris.Add(c);
            }
        }

        /// <summary>Cilindro vertical centrado, con tapas planas.</summary>
        public static Mesh Cylinder(float radius, float height, int segments = 16, string name = "Cylinder", float topRadius = -1)
        {
            if (topRadius < 0) topRadius = radius;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();
            float y0 = -height / 2, y1 = height / 2;
            float slope = (radius - topRadius) / height;
            for (int i = 0; i <= segments; i++)
            {
                float a = i * Mathf.PI * 2 / segments;
                var dir = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a));
                var n = new Vector3(dir.x, slope, dir.z).normalized;
                verts.Add(dir * radius + Vector3.up * y0); norms.Add(n);
                verts.Add(dir * topRadius + Vector3.up * y1); norms.Add(n);
            }
            for (int i = 0; i < segments; i++)
            {
                int a = i * 2;
                tris.Add(a); tris.Add(a + 1); tris.Add(a + 2);
                tris.Add(a + 2); tris.Add(a + 1); tris.Add(a + 3);
            }
            Cap(verts, norms, tris, y1, topRadius, segments, true);
            Cap(verts, norms, tris, y0, radius, segments, false);
            return Build(name, verts, norms, tris);
        }

        private static void Cap(List<Vector3> verts, List<Vector3> norms, List<int> tris, float y, float r, int seg, bool up)
        {
            int center = verts.Count;
            var n = up ? Vector3.up : Vector3.down;
            verts.Add(new Vector3(0, y, 0)); norms.Add(n);
            for (int i = 0; i <= seg; i++)
            {
                float a = i * Mathf.PI * 2 / seg;
                verts.Add(new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r)); norms.Add(n);
            }
            for (int i = 0; i < seg; i++)
            {
                int a = center + 1 + i;
                if (up) { tris.Add(center); tris.Add(a + 1); tris.Add(a); }
                else { tris.Add(center); tris.Add(a); tris.Add(a + 1); }
            }
        }

        /// <summary>Esfera UV de pocos polígonos (cabezas, limones, copas de árbol).</summary>
        public static Mesh Sphere(float radius, int rings = 8, int segments = 12, string name = "Sphere", Vector3? scale = null)
        {
            var s = scale ?? Vector3.one;
            var verts = new List<Vector3>();
            var norms = new List<Vector3>();
            var tris = new List<int>();
            for (int r = 0; r <= rings; r++)
            {
                float phi = Mathf.PI * r / rings;
                for (int i = 0; i <= segments; i++)
                {
                    float th = Mathf.PI * 2 * i / segments;
                    var d = new Vector3(Mathf.Sin(phi) * Mathf.Cos(th), Mathf.Cos(phi), Mathf.Sin(phi) * Mathf.Sin(th));
                    verts.Add(Vector3.Scale(d * radius, s));
                    norms.Add(new Vector3(d.x / s.x, d.y / s.y, d.z / s.z).normalized);
                }
            }
            int row = segments + 1;
            for (int r = 0; r < rings; r++)
            for (int i = 0; i < segments; i++)
            {
                int a = r * row + i, b = a + 1, c = a + row, d = c + 1;
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(b); tris.Add(d); tris.Add(c);
            }
            return Build(name, verts, norms, tris);
        }

        private static Mesh Build(string name, List<Vector3> verts, List<Vector3> norms, List<int> tris)
        {
            var mesh = new Mesh { name = name };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetTriangles(tris, 0);
            var white = new Color[verts.Count];
            for (int i = 0; i < white.Length; i++) white[i] = Color.white;
            mesh.colors = white;
            WriteSmoothNormals(mesh);
            mesh.RecalculateBounds();
            mesh.RecalculateTangents();
            return mesh;
        }

        /// <summary>Promedia las normales de los vértices que comparten posición y las guarda en UV3 (para el contorno).</summary>
        public static void WriteSmoothNormals(Mesh mesh)
        {
            var pos = mesh.vertices;
            var nrm = mesh.normals;
            var sum = new Dictionary<Vector3Int, Vector3>();
            Vector3Int Key(Vector3 p) => new Vector3Int(Mathf.RoundToInt(p.x * 1e4f), Mathf.RoundToInt(p.y * 1e4f), Mathf.RoundToInt(p.z * 1e4f));
            for (int i = 0; i < pos.Length; i++)
            {
                var k = Key(pos[i]);
                sum[k] = sum.TryGetValue(k, out var s) ? s + nrm[i] : nrm[i];
            }
            var smooth = new List<Vector4>(pos.Length);
            for (int i = 0; i < pos.Length; i++)
            {
                var n = sum[Key(pos[i])].normalized;
                smooth.Add(new Vector4(n.x, n.y, n.z, 0));
            }
            mesh.SetUVs(3, smooth);
        }
    }
}
