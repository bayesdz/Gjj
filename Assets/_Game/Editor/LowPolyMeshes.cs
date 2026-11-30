using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace FalseParadise.EditorTools
{
    /// <summary>
    /// Генератор low-poly мешей с плоским затенением (каждый треугольник — своя грань).
    /// Меши сохраняются ассетами в Assets/_Game/Art/GeneratedMeshes.
    /// </summary>
    public static class LowPolyMeshes
    {
        const string MeshDir = "Assets/_Game/Art/OgreCavern/Meshes";

        /// <summary>Накопитель треугольников с плоским затенением и несколькими сабмешами.</summary>
        public class FlatBuilder
        {
            readonly List<Vector3> verts = new List<Vector3>();
            readonly List<Vector2> uvs = new List<Vector2>();
            readonly List<int>[] subs;

            public FlatBuilder(int subMeshes = 1)
            {
                subs = new List<int>[subMeshes];
                for (int i = 0; i < subMeshes; i++) subs[i] = new List<int>();
            }

            public void Tri(Vector3 a, Vector3 b, Vector3 c, int sub = 0)
            {
                if (Vector3.Cross(b - a, c - a).sqrMagnitude < 1e-8f) return; // вырожденный
                int i = verts.Count;
                verts.Add(a); verts.Add(b); verts.Add(c);
                uvs.Add(new Vector2(a.x + a.y, a.z)); uvs.Add(new Vector2(b.x + b.y, b.z)); uvs.Add(new Vector2(c.x + c.y, c.z));
                subs[sub].Add(i); subs[sub].Add(i + 1); subs[sub].Add(i + 2);
            }

            /// <summary>Треугольник, повёрнутый лицом к точке (или от неё).</summary>
            public void TriFacing(Vector3 a, Vector3 b, Vector3 c, Vector3 towards, int sub = 0)
            {
                var n = Vector3.Cross(b - a, c - a);
                var centre = (a + b + c) / 3f;
                if (Vector3.Dot(n, towards - centre) < 0f) Tri(a, c, b, sub);
                else Tri(a, b, c, sub);
            }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, int sub = 0)
            {
                Tri(a, b, c, sub);
                Tri(a, c, d, sub);
            }

            public Mesh ToMesh(string name)
            {
                var m = new Mesh { name = name };
                if (verts.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(verts);
                m.SetUVs(0, uvs);
                m.subMeshCount = subs.Length;
                for (int i = 0; i < subs.Length; i++) m.SetTriangles(subs[i], i);
                m.RecalculateNormals();
                m.RecalculateTangents();
                m.RecalculateBounds();
                return m;
            }
        }

        /// <summary>Сохранить меш ассетом (перезаписывая старый).</summary>
        public static Mesh Save(Mesh mesh, string name)
        {
            SandboxBuilder.EnsureFolder(MeshDir);
            string path = $"{MeshDir}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null)
            {
                existing.Clear();
                EditorUtility.CopySerialized(mesh, existing);
                EditorUtility.SetDirty(existing);
                return existing;
            }
            AssetDatabase.CreateAsset(mesh, path);
            return mesh;
        }

        static Mesh Cached(string name, System.Func<Mesh> build)
        {
            string path = $"{MeshDir}/{name}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;
            SandboxBuilder.EnsureFolder(MeshDir);
            var m = build();
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>Цилиндр: радиус 0.5, высота 1 (от y=0 до y=1), с крышками.</summary>
        public static Mesh Cylinder(int sides)
        {
            return Cached($"LP_Cylinder{sides}", () =>
            {
                var b = new FlatBuilder();
                var c0 = Vector3.zero;
                var c1 = Vector3.up;
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i / (float)sides * Mathf.PI * 2f, a1 = (i + 1) / (float)sides * Mathf.PI * 2f;
                    var p0 = new Vector3(Mathf.Cos(a0) * 0.5f, 0f, Mathf.Sin(a0) * 0.5f);
                    var p1 = new Vector3(Mathf.Cos(a1) * 0.5f, 0f, Mathf.Sin(a1) * 0.5f);
                    var q0 = p0 + Vector3.up;
                    var q1 = p1 + Vector3.up;
                    var outward = (p0 + p1) * 2f + Vector3.up * 0.5f;
                    b.TriFacing(p0, p1, q1, outward);
                    b.TriFacing(p0, q1, q0, outward);
                    b.TriFacing(c1, q0, q1, c1 + Vector3.up);
                    b.TriFacing(c0, p0, p1, c0 - Vector3.up);
                }
                return b.ToMesh($"LP_Cylinder{sides}");
            });
        }

        /// <summary>Конус: радиус основания 0.5, высота 1, вершина вверху.</summary>
        public static Mesh Cone(int sides)
        {
            return Cached($"LP_Cone{sides}", () =>
            {
                var b = new FlatBuilder();
                var tip = Vector3.up;
                for (int i = 0; i < sides; i++)
                {
                    float a0 = i / (float)sides * Mathf.PI * 2f, a1 = (i + 1) / (float)sides * Mathf.PI * 2f;
                    var p0 = new Vector3(Mathf.Cos(a0) * 0.5f, 0f, Mathf.Sin(a0) * 0.5f);
                    var p1 = new Vector3(Mathf.Cos(a1) * 0.5f, 0f, Mathf.Sin(a1) * 0.5f);
                    b.TriFacing(p0, p1, tip, (p0 + p1) * 2f + Vector3.up * 0.3f);
                    b.TriFacing(Vector3.zero, p0, p1, Vector3.down);
                }
                return b.ToMesh($"LP_Cone{sides}");
            });
        }

        /// <summary>Икосфера радиуса 0.5 с плоскими гранями (0 — 20 граней, 1 — 80).</summary>
        public static Mesh Icosphere(int subdivisions, int seed = 0, float jitter = 0f)
        {
            return Cached($"LP_Ico{subdivisions}_{seed}_{Mathf.RoundToInt(jitter * 100)}", () =>
            {
                float t = (1f + Mathf.Sqrt(5f)) / 2f;
                var v = new List<Vector3>
                {
                    new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
                    new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
                    new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1)
                };
                var f = new List<int[]>
                {
                    new[]{0,11,5}, new[]{0,5,1}, new[]{0,1,7}, new[]{0,7,10}, new[]{0,10,11},
                    new[]{1,5,9}, new[]{5,11,4}, new[]{11,10,2}, new[]{10,7,6}, new[]{7,1,8},
                    new[]{3,9,4}, new[]{3,4,2}, new[]{3,2,6}, new[]{3,6,8}, new[]{3,8,9},
                    new[]{4,9,5}, new[]{2,4,11}, new[]{6,2,10}, new[]{8,6,7}, new[]{9,8,1}
                };
                for (int s = 0; s < subdivisions; s++)
                {
                    var cache = new Dictionary<long, int>();
                    int Mid(int a, int b)
                    {
                        long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                        if (cache.TryGetValue(key, out int idx)) return idx;
                        v.Add((v[a] + v[b]) * 0.5f);
                        cache[key] = v.Count - 1;
                        return v.Count - 1;
                    }
                    var nf = new List<int[]>();
                    foreach (var tri in f)
                    {
                        int a = Mid(tri[0], tri[1]), b = Mid(tri[1], tri[2]), c = Mid(tri[2], tri[0]);
                        nf.Add(new[] { tri[0], a, c }); nf.Add(new[] { tri[1], b, a });
                        nf.Add(new[] { tri[2], c, b }); nf.Add(new[] { a, b, c });
                    }
                    f = nf;
                }
                var rng = new System.Random(seed);
                for (int i = 0; i < v.Count; i++)
                {
                    float r = 0.5f * (1f + ((float)rng.NextDouble() * 2f - 1f) * jitter);
                    v[i] = v[i].normalized * r;
                }
                var b2 = new FlatBuilder();
                foreach (var tri in f) b2.TriFacing(v[tri[0]], v[tri[1]], v[tri[2]], (v[tri[0]] + v[tri[1]] + v[tri[2]]) * 2f);
                return b2.ToMesh($"LP_Ico{subdivisions}_{seed}");
            });
        }

        /// <summary>Клинок кинжала: длина 1 по Y, ромб в сечении.</summary>
        public static Mesh Blade()
        {
            return Cached("LP_Blade", () =>
            {
                var b = new FlatBuilder();
                var tip = new Vector3(0f, 1f, 0f);
                var mid = new[] { new Vector3(0.5f, 0.25f, 0f), new Vector3(0f, 0.25f, 0.12f), new Vector3(-0.5f, 0.25f, 0f), new Vector3(0f, 0.25f, -0.12f) };
                var bas = new[] { new Vector3(0.38f, 0f, 0f), new Vector3(0f, 0f, 0.1f), new Vector3(-0.38f, 0f, 0f), new Vector3(0f, 0f, -0.1f) };
                for (int i = 0; i < 4; i++)
                {
                    int j = (i + 1) % 4;
                    var outward = (mid[i] + mid[j]) * 3f + Vector3.up * 0.3f;
                    b.TriFacing(mid[i], mid[j], tip, outward);
                    b.TriFacing(bas[i], bas[j], mid[j], (bas[i] + bas[j]) * 3f);
                    b.TriFacing(bas[i], mid[j], mid[i], (bas[i] + bas[j]) * 3f);
                    b.TriFacing(Vector3.zero, bas[i], bas[j], Vector3.down);
                }
                return b.ToMesh("LP_Blade");
            });
        }

        /// <summary>
        /// Световой луч: несколько скрещенных полос вдоль оси Y (от 0 до 1), прозрачность через цвет вершин —
        /// яркий центр, мягкие края, затухание к концам. Рисуется аддитивным материалом.
        /// </summary>
        public static Mesh LightBeam(int sheets, float topWidth, float bottomWidth)
        {
            var m = new Mesh { name = "LP_LightBeam" };
            var verts = new List<Vector3>();
            var cols = new List<Color>();
            var tris = new List<int>();
            int rows = 6;
            for (int s = 0; s < sheets; s++)
            {
                float ang = s / (float)sheets * Mathf.PI;
                var dir = new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang));
                int baseIdx = verts.Count;
                for (int r = 0; r <= rows; r++)
                {
                    float y = r / (float)rows;          // 0 — земля, 1 — пролом
                    float w = Mathf.Lerp(bottomWidth, topWidth, y) * 0.5f;
                    float along = Mathf.Sin(Mathf.Clamp01(y) * Mathf.PI * 0.9f + 0.1f); // гаснет у земли и у самого пролома
                    float a = Mathf.Clamp01(along) * Mathf.Lerp(0.35f, 1f, y);
                    verts.Add(-dir * w + Vector3.up * y); cols.Add(new Color(1f, 1f, 1f, 0f));
                    verts.Add(Vector3.up * y); cols.Add(new Color(1f, 1f, 1f, a));
                    verts.Add(dir * w + Vector3.up * y); cols.Add(new Color(1f, 1f, 1f, 0f));
                }
                for (int r = 0; r < rows; r++)
                {
                    int i0 = baseIdx + r * 3, i1 = i0 + 3;
                    for (int c = 0; c < 2; c++)
                    {
                        tris.Add(i0 + c); tris.Add(i1 + c); tris.Add(i1 + c + 1);
                        tris.Add(i0 + c); tris.Add(i1 + c + 1); tris.Add(i0 + c + 1);
                    }
                }
            }
            m.SetVertices(verts);
            m.SetColors(cols);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateBounds();
            return m;
        }
    }
}
