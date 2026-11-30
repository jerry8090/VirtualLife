#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace VirtualLife.EditorTools
{
    /// <summary>Stage 3 shared helpers: world-scaled meshes, procedural textures, materials, primitives.</summary>
    public static partial class VirtualLifeStage3Builder
    {
        private const string Root = "Assets/VirtualLife";
        private const string MeshDir = Root + "/Art/Environment/Meshes";
        private const string TexDir = Root + "/Art/Environment/Textures";
        private const string MatDir = Root + "/Art/Materials";
        private const string BuildingPrefabDir = Root + "/Prefabs/Buildings";
        private const string EnvPrefabDir = Root + "/Prefabs/Environment";

        private static readonly Dictionary<string, Mesh> MeshCache = new();
        private static readonly Dictionary<string, Material> MatCache = new();
        private static readonly Dictionary<string, Texture2D[]> TexCache = new();
        private static StringBuilder log;

        private static void EnsureDirs()
        {
            foreach (string d in new[] { MeshDir, TexDir, MatDir, BuildingPrefabDir, EnvPrefabDir })
                Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), d));
            AssetDatabase.Refresh();
        }

        // ---------------- Meshes (world-scaled UVs so textures never stretch) ----------------

        private static string K(float v) => Mathf.RoundToInt(v * 100f).ToString();

        private static Mesh Cached(string key, Func<Mesh> build)
        {
            if (MeshCache.TryGetValue(key, out Mesh m) && m != null) return m;
            string path = $"{MeshDir}/{key}.asset";
            m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (m == null) { m = build(); m.name = key; AssetDatabase.CreateAsset(m, path); }
            MeshCache[key] = m;
            return m;
        }

        /// <summary>Box with UVs in meters / uvMeters (one texture tile = uvMeters).</summary>
        private static Mesh BoxMesh(Vector3 size, float uvMeters)
        {
            return Cached($"Box_{K(size.x)}_{K(size.y)}_{K(size.z)}_u{K(uvMeters)}", () =>
            {
                var b = new MeshBuilder(uvMeters);
                Vector3 h = size * 0.5f;
                b.Quad(new(h.x, -h.y, -h.z), new(h.x, -h.y, h.z), new(h.x, h.y, h.z), new(h.x, h.y, -h.z), Vector3.right);
                b.Quad(new(-h.x, -h.y, h.z), new(-h.x, -h.y, -h.z), new(-h.x, h.y, -h.z), new(-h.x, h.y, h.z), Vector3.left);
                b.Quad(new(-h.x, h.y, -h.z), new(h.x, h.y, -h.z), new(h.x, h.y, h.z), new(-h.x, h.y, h.z), Vector3.up);
                b.Quad(new(-h.x, -h.y, h.z), new(h.x, -h.y, h.z), new(h.x, -h.y, -h.z), new(-h.x, -h.y, -h.z), Vector3.down);
                b.Quad(new(-h.x, -h.y, h.z), new(-h.x, h.y, h.z), new(h.x, h.y, h.z), new(h.x, -h.y, h.z), Vector3.forward);
                b.Quad(new(h.x, -h.y, -h.z), new(h.x, h.y, -h.z), new(-h.x, h.y, -h.z), new(-h.x, -h.y, -h.z), Vector3.back);
                return b.ToMesh();
            });
        }

        /// <summary>Triangular gable-end prism: triangle in XY (base baseW, height rise), thickness along Z.</summary>
        private static Mesh PrismMesh(float baseW, float rise, float thick, float uvMeters)
        {
            return Cached($"Prism_{K(baseW)}_{K(rise)}_{K(thick)}_u{K(uvMeters)}", () =>
            {
                var b = new MeshBuilder(uvMeters);
                float hw = baseW * 0.5f, t = thick * 0.5f;
                b.Tri(new(-hw, 0, t), new(hw, 0, t), new(0, rise, t), Vector3.forward);
                b.Tri(new(hw, 0, -t), new(-hw, 0, -t), new(0, rise, -t), Vector3.back);
                b.Quad(new(-hw, 0, -t), new(-hw, 0, t), new(0, rise, t), new(0, rise, -t), new Vector3(-rise, hw, 0).normalized);
                b.Quad(new(hw, 0, -t), new(hw, 0, t), new(0, rise, t), new(0, rise, -t), new Vector3(rise, hw, 0).normalized);
                return b.ToMesh();
            });
        }

        /// <summary>Low-poly sphere (diameter 1, ~90 verts) for foliage; far cheaper than Unity's primitive.</summary>
        private static Mesh LowSphere()
        {
            return Cached("LowSphere_10x7", () =>
            {
                const int lon = 10, lat = 7;
                var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
                for (int i = 0; i <= lat; i++)
                    for (int j = 0; j <= lon; j++)
                    {
                        float th = i * Mathf.PI / lat, ph = j * 2f * Mathf.PI / lon;
                        Vector3 p = new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Cos(th), Mathf.Sin(th) * Mathf.Sin(ph));
                        v.Add(p * 0.5f); n.Add(p); uv.Add(new Vector2((float)j / lon, 1f - (float)i / lat));
                    }
                for (int i = 0; i < lat; i++)
                    for (int j = 0; j < lon; j++)
                    {
                        int a = i * (lon + 1) + j, b = a + lon + 1;
                        AddOutward(v, n, t, a, b, a + 1);
                        AddOutward(v, n, t, a + 1, b, b + 1);
                    }
                var m = new Mesh { vertices = v.ToArray(), normals = n.ToArray(), uv = uv.ToArray(), triangles = t.ToArray() };
                m.RecalculateBounds(); m.RecalculateTangents();
                return m;
            });
        }

        private static void AddOutward(List<Vector3> v, List<Vector3> n, List<int> t, int a, int b, int c)
        {
            Vector3 cross = Vector3.Cross(v[b] - v[a], v[c] - v[a]);
            if (Vector3.Dot(cross, n[a] + n[b] + n[c]) >= 0) { t.Add(a); t.Add(b); t.Add(c); }
            else { t.Add(a); t.Add(c); t.Add(b); }
        }

        private sealed class MeshBuilder
        {
            private readonly List<Vector3> v = new(), n = new(); private readonly List<Vector2> uv = new(); private readonly List<int> t = new();
            private readonly float uvm;
            public MeshBuilder(float uvMeters) { uvm = Mathf.Max(0.01f, uvMeters); }

            public void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal)
            {
                int i = v.Count;
                Vector3 e1 = (b - a).normalized, e2 = Vector3.Cross(normal, e1);
                foreach (Vector3 p in new[] { a, b, c, d }) { v.Add(p); n.Add(normal); uv.Add(new Vector2(Vector3.Dot(p - a, e1), Vector3.Dot(p - a, e2)) / uvm); }
                Winding(i, i + 1, i + 2, normal); Winding(i, i + 2, i + 3, normal);
            }

            public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 normal)
            {
                int i = v.Count;
                Vector3 e1 = (b - a).normalized, e2 = Vector3.Cross(normal, e1);
                foreach (Vector3 p in new[] { a, b, c }) { v.Add(p); n.Add(normal); uv.Add(new Vector2(Vector3.Dot(p - a, e1), Vector3.Dot(p - a, e2)) / uvm); }
                Winding(i, i + 1, i + 2, normal);
            }

            private void Winding(int a, int b, int c, Vector3 normal)
            {
                if (Vector3.Dot(Vector3.Cross(v[b] - v[a], v[c] - v[a]), normal) >= 0) { t.Add(a); t.Add(b); t.Add(c); }
                else { t.Add(a); t.Add(c); t.Add(b); }
            }

            public Mesh ToMesh()
            {
                var m = new Mesh { vertices = v.ToArray(), normals = n.ToArray(), uv = uv.ToArray(), triangles = t.ToArray() };
                m.RecalculateBounds(); m.RecalculateTangents();
                return m;
            }
        }

        // ---------------- Procedural tileable textures ----------------

        private static float Hash(int x, int y, int seed)
        {
            unchecked { int h = x * 374761393 + y * 668265263 + seed * 1442695041; h = (h ^ (h >> 13)) * 1274126177; h ^= h >> 16; return (h & 0xFFFF) / 65535f; }
        }

        private static float VNoise(float u, float v, int period, int seed)
        {
            float x = u * period, y = v * period;
            int xi = Mathf.FloorToInt(x), yi = Mathf.FloorToInt(y);
            float fx = x - xi, fy = y - yi; fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            int x0 = ((xi % period) + period) % period, y0 = ((yi % period) + period) % period, x1 = (x0 + 1) % period, y1 = (y0 + 1) % period;
            return Mathf.Lerp(Mathf.Lerp(Hash(x0, y0, seed), Hash(x1, y0, seed), fx), Mathf.Lerp(Hash(x0, y1, seed), Hash(x1, y1, seed), fx), fy);
        }

        private static float Fbm(float u, float v, int seed, int basePeriod = 8) =>
            0.5f * VNoise(u, v, basePeriod, seed) + 0.3f * VNoise(u, v, basePeriod * 2, seed + 1) + 0.2f * VNoise(u, v, basePeriod * 4, seed + 2);

        /// <summary>Creates (or loads) an albedo + normal PNG pair from a height function. Returns [albedo, normal].</summary>
        private static Texture2D[] TexPair(string name, Func<float, float, float> h, Color c0, Color c1, float strength, int size = 256)
        {
            if (TexCache.TryGetValue(name, out var cached) && cached[0] != null) return cached;
            string aPath = $"{TexDir}/{name}_A.png", nPath = $"{TexDir}/{name}_N.png";
            if (!File.Exists(Path.Combine(Directory.GetCurrentDirectory(), aPath)))
            {
                var hs = new float[size * size];
                for (int y = 0; y < size; y++) for (int x = 0; x < size; x++) hs[y * size + x] = Mathf.Clamp01(h((x + 0.5f) / size, (y + 0.5f) / size));
                var ac = new Color32[size * size]; var nc = new Color32[size * size];
                for (int y = 0; y < size; y++)
                    for (int x = 0; x < size; x++)
                    {
                        int i = y * size + x;
                        ac[i] = Color.Lerp(c0, c1, hs[i]);
                        float dx = (hs[y * size + (x + 1) % size] - hs[y * size + (x - 1 + size) % size]) * strength;
                        float dy = (hs[((y + 1) % size) * size + x] - hs[((y - 1 + size) % size) * size + x]) * strength;
                        Vector3 nn = new Vector3(-dx, -dy, 1f).normalized;
                        nc[i] = new Color(nn.x * 0.5f + 0.5f, nn.y * 0.5f + 0.5f, nn.z * 0.5f + 0.5f, 1f);
                    }
                WritePng(aPath, ac, size); WritePng(nPath, nc, size);
                AssetDatabase.ImportAsset(aPath); AssetDatabase.ImportAsset(nPath);
                var ti = (TextureImporter)AssetImporter.GetAtPath(nPath);
                ti.textureType = TextureImporterType.NormalMap; ti.maxTextureSize = 512; ti.SaveAndReimport();
                var ta = (TextureImporter)AssetImporter.GetAtPath(aPath);
                ta.maxTextureSize = 512; ta.SaveAndReimport();
            }
            var pair = new[] { AssetDatabase.LoadAssetAtPath<Texture2D>(aPath), AssetDatabase.LoadAssetAtPath<Texture2D>(nPath) };
            TexCache[name] = pair;
            return pair;
        }

        private static void WritePng(string assetPath, Color32[] px, int size)
        {
            var t = new Texture2D(size, size, TextureFormat.RGBA32, false);
            t.SetPixels32(px);
            File.WriteAllBytes(Path.Combine(Directory.GetCurrentDirectory(), assetPath), t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
        }

        // ---------------- Materials ----------------

        private static Material Mat(string name, Color color, float smooth, float metal = 0f, string tex = null, float bump = 0.6f, bool emissive = false)
        {
            if (MatCache.TryGetValue(name, out Material cached) && cached != null) return cached;
            string path = $"{MatDir}/VL_{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                Shader sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                m = new Material(sh);
                m.SetColor("_BaseColor", color); m.SetColor("_Color", color);
                m.SetFloat("_Smoothness", smooth); m.SetFloat("_Glossiness", smooth); m.SetFloat("_Metallic", metal);
                if (tex != null && TexCache.TryGetValue(tex, out var pair))
                {
                    m.SetTexture("_BaseMap", pair[0]); m.SetTexture("_MainTex", pair[0]);
                    m.SetTexture("_BumpMap", pair[1]); m.SetFloat("_BumpScale", bump);
                    m.EnableKeyword("_NORMALMAP");
                }
                if (emissive) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.black); }
                m.enableInstancing = true;
                AssetDatabase.CreateAsset(m, path);
            }
            MatCache[name] = m;
            return m;
        }

        // ---------------- Scene object helpers ----------------

        private static GameObject Group(string name, Transform parent = null, Vector3? pos = null)
        {
            var g = new GameObject(name);
            if (parent != null) g.transform.SetParent(parent, false);
            if (pos.HasValue) g.transform.localPosition = pos.Value;
            return g;
        }

        /// <summary>Textured box part (own mesh sized to the part, so no scale distortion).</summary>
        private static GameObject Part(Transform parent, string name, Vector3 pos, Vector3 size, Material m,
                                       bool collider = false, Vector3? euler = null, float uvMeters = 2f)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            if (euler.HasValue) g.transform.localRotation = Quaternion.Euler(euler.Value);
            g.AddComponent<MeshFilter>().sharedMesh = BoxMesh(size, uvMeters);
            g.AddComponent<MeshRenderer>().sharedMaterial = m;
            if (collider) g.AddComponent<BoxCollider>().size = size;
            return g;
        }

        /// <summary>Invisible simplified collider.</summary>
        private static GameObject Block(Transform parent, string name, Vector3 pos, Vector3 size)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos;
            g.AddComponent<BoxCollider>().size = size;
            return g;
        }

        private static GameObject Cyl(Transform parent, string name, Vector3 pos, float diameter, float height, Material m, bool collider = false)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            g.name = name; g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = new Vector3(diameter, height * 0.5f, diameter);
            g.GetComponent<Renderer>().sharedMaterial = m;
            if (!collider) UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
            return g;
        }

        private static GameObject Ball(Transform parent, string name, Vector3 pos, Vector3 size, Material m)
        {
            var g = new GameObject(name);
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localScale = size;
            g.AddComponent<MeshFilter>().sharedMesh = LowSphere();
            g.AddComponent<MeshRenderer>().sharedMaterial = m;
            return g;
        }

        private static void Label(Transform parent, string text, Vector3 pos, Vector3 euler, float heightMeters, Color color)
        {
            var g = new GameObject("Label_" + text.Replace(' ', '_'));
            g.transform.SetParent(parent, false);
            g.transform.localPosition = pos; g.transform.localRotation = Quaternion.Euler(euler);
            var tm = g.AddComponent<TextMesh>();
            Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            tm.font = f; tm.text = text; tm.fontSize = 100; tm.characterSize = heightMeters / 10f;
            tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.color = color;
            g.GetComponent<MeshRenderer>().sharedMaterial = f.material;
        }

        private static GameObject Prefab(string dir, string name, Func<GameObject> make)
        {
            string path = $"{dir}/VL_{name}.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (existing != null) return existing;
            GameObject temp = make();
            temp.name = "VL_" + name;
            GameObject saved = PrefabUtility.SaveAsPrefabAsset(temp, path);
            UnityEngine.Object.DestroyImmediate(temp);
            createdPrefabs.Add(path);
            return saved;
        }

        private static readonly List<string> createdPrefabs = new();

        private static GameObject Spawn(GameObject prefab, Transform parent, Vector3 pos, float yaw = 0f, string name = null)
        {
            var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            g.transform.localPosition = pos; g.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (name != null) g.name = name;
            return g;
        }
    }
}
#endif
