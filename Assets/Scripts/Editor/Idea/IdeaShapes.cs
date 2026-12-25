using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>아이디어 시연 모델의 색 (팔레트 4 × 8 칸).</summary>
    enum Tint
    {
        White, Cream, Ice, IceDeep, Frost, Mint, Navy, Ink,
        Carton, CartonDark, Wood, WoodDark, Steel, SteelDark, Glass, Glow,
        Orange, OrangeDeep, Red, RedDeep, Peach, Yellow, Gold, GoldDeep,
        Pink, PinkDeep, Purple, PurpleDeep, Green, GreenDeep, Teal, Bamboo,
    }

    /// <summary>
    /// 아이디어 시연 모델을 코드로 만드는 도구 (`CastleBuilder`와 같은 방식): 도형을 모아 메시 하나 · 재질 하나(APC/SoftTone + 팔레트)로 굽는다. 앞 = −z.
    /// 임시 모델이다 — 아트가 나오면 프리팹의 메시만 바꾼다.
    /// </summary>
    sealed class IdeaShapes
    {
        public const string Folder = "Assets/Art/Idea";

        static readonly Color32[] Palette =
        {
            new(252, 252, 250, 255), new(255, 238, 208, 255), new(176, 224, 250, 255), new(82, 170, 240, 255), new(226, 246, 255, 255), new(184, 232, 214, 255), new(58, 84, 132, 255), new(74, 58, 66, 255),
            new(222, 178, 124, 255), new(184, 138, 90, 255), new(238, 192, 134, 255), new(168, 112, 74, 255), new(206, 214, 224, 255), new(138, 150, 168, 255), new(156, 214, 236, 255), new(255, 226, 120, 255),
            new(255, 164, 72, 255), new(240, 122, 44, 255), new(238, 92, 80, 255), new(196, 62, 66, 255), new(255, 206, 168, 255), new(255, 216, 88, 255), new(255, 200, 70, 255), new(226, 152, 42, 255),
            new(255, 176, 198, 255), new(240, 118, 156, 255), new(176, 132, 232, 255), new(126, 88, 190, 255), new(126, 206, 122, 255), new(70, 156, 92, 255), new(78, 188, 182, 255), new(232, 204, 142, 255),
        };

        readonly List<Vector3> v = new();
        readonly List<Vector3> n = new();
        readonly List<Vector2> uv = new();
        readonly List<int> t = new();

        void Vert(Vector3 p, Vector3 normal, Tint c)
        {
            v.Add(p);
            n.Add(normal);
            uv.Add(new Vector2(((int)c % 8 + 0.5f) / 8f, ((int)c / 8 + 0.5f) / 4f));
        }

        void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Tint color)
        {
            var i = v.Count;
            Vert(a, normal, color);
            Vert(b, normal, color);
            Vert(c, normal, color);
            Vert(d, normal, color);
            t.AddRange(new[] { i, i + 1, i + 2, i, i + 2, i + 3 });
        }

        /// <summary>각진 상자 (밑면 없음 — 안 보인다).</summary>
        public IdeaShapes Box(Vector3 c, Vector3 size, Tint color, Quaternion? turn = null)
        {
            var q = turn ?? Quaternion.identity;
            foreach (var d in new[] { Vector3.up, Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                var u = d == Vector3.up ? Vector3.forward : Vector3.up;
                var w = Vector3.Cross(d, u);
                Vector3 P(float a, float b) => c + q * Vector3.Scale((d + u * a + w * b) * 0.5f, size);
                Quad(P(-1f, -1f), P(1f, -1f), P(1f, 1f), P(-1f, 1f), q * d, color);
            }
            return this;
        }

        /// <summary>모서리가 둥근 상자 (장난감 블록).</summary>
        public IdeaShapes Round(Vector3 c, Vector3 size, Tint color, float r, Quaternion? turn = null)
        {
            var q = turn ?? Quaternion.identity;
            var half = size * 0.5f;
            r = Mathf.Min(r, Mathf.Min(half.x, half.y, half.z));
            var inner = half - Vector3.one * r;
            foreach (var d in new[] { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                var u = d.y != 0f ? Vector3.forward : Vector3.up;
                var w = Vector3.Cross(d, u);
                float Steps(Vector3 axis, int k) { float h = Mathf.Abs(Vector3.Dot(half, axis)), m = h - r; return k switch { 0 => -h, 1 => -m, 2 => m, _ => h }; }
                var i = v.Count;
                for (var a = 0; a < 4; a++)
                    for (var b = 0; b < 4; b++)
                    {
                        var p = Vector3.Scale(d, half) + u * Steps(u, a) + w * Steps(w, b);
                        var core = Vector3.Max(-inner, Vector3.Min(inner, p));
                        var normal = (p - core).normalized;
                        Vert(c + q * (core + normal * r), q * normal, color);
                    }
                for (var a = 0; a < 3; a++)
                    for (var b = 0; b < 3; b++)
                    {
                        var k = i + a * 4 + b;
                        t.AddRange(new[] { k, k + 4, k + 1, k + 1, k + 4, k + 5 });
                    }
            }
            return this;
        }

        /// <summary>둥근 기둥 · 고깔 (at = 아래 가운데, 윗면 있음).</summary>
        public IdeaShapes Tube(Vector3 at, float r0, float r1, float h, int sides, Tint color, Quaternion? turn = null)
        {
            var q = turn ?? Quaternion.identity;
            var i = v.Count;
            var slope = (r0 - r1) / Mathf.Max(0.001f, h);
            for (var k = 0; k <= sides; k++)
            {
                var a = k * Mathf.PI * 2f / sides;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var normal = q * (d + Vector3.up * slope).normalized;
                Vert(at + q * (d * r0), normal, color);
                Vert(at + q * (d * r1 + Vector3.up * h), normal, color);
            }
            for (var k = 0; k < sides; k++) t.AddRange(new[] { i + k * 2, i + k * 2 + 2, i + k * 2 + 1, i + k * 2 + 1, i + k * 2 + 2, i + k * 2 + 3 });
            if (r1 < 0.02f) return this;
            Cap(at + q * (Vector3.up * h), r1, q, sides, color);
            if (turn != null) Cap(at, r0, q * Quaternion.Euler(180f, 0f, 0f), sides, color);
            return this;
        }

        void Cap(Vector3 center, float r, Quaternion q, int sides, Tint color)
        {
            var i = v.Count;
            var up = q * Vector3.up;
            Vert(center, up, color);
            for (var k = 0; k <= sides; k++)
            {
                var a = k * Mathf.PI * 2f / sides;
                Vert(center + q * new Vector3(Mathf.Sin(a) * r, 0f, Mathf.Cos(a) * r), up, color);
            }
            for (var k = 0; k < sides; k++) t.AddRange(new[] { i, i + 1 + k, i + 2 + k });
        }

        // ── 거미줄 작업장 바닥 · 줄 (가운데 = 원점, 각도 0° = +z · 시계 방향) ──

        static Vector3 Polar(float degrees, float r, float y) => Quaternion.Euler(0f, degrees, 0f) * new Vector3(0f, y, r);

        /// <summary>바닥 부채꼴 (r0 ~ r1). 바깥 가장자리는 teeth개 삐죽삐죽(서리 · 불꽃), 깊이 bite.</summary>
        public IdeaShapes Sector(float from, float to, float r0, float r1, float y, Tint color, int teeth = 0, float bite = 0f)
        {
            var steps = Mathf.Max(6, teeth * 2);
            for (var i = 0; i < steps; i++)
            {
                float a = Mathf.Lerp(from, to, (float)i / steps), b = Mathf.Lerp(from, to, (i + 1f) / steps);
                float ra = r1 - (teeth > 0 && i % 2 == 0 ? bite : 0f), rb = r1 - (teeth > 0 && i % 2 == 1 ? bite : 0f);
                Quad(Polar(a, r0, y), Polar(a, ra, y), Polar(b, rb, y), Polar(b, r0, y), Vector3.up, color);
            }
            return this;
        }

        /// <summary>가운데에서 바깥으로 곧게 뻗는 바닥 띠.</summary>
        public IdeaShapes Ribbon(float degrees, float r0, float r1, float side, float width, float y, Tint color)
        {
            var q = Quaternion.Euler(0f, degrees, 0f);
            Quad(q * new Vector3(side - width * 0.5f, y, r0), q * new Vector3(side - width * 0.5f, y, r1), q * new Vector3(side + width * 0.5f, y, r1), q * new Vector3(side + width * 0.5f, y, r0), Vector3.up, color);
            return this;
        }

        /// <summary>바닥 화살표 (바깥 · 안쪽을 가리킴).</summary>
        public IdeaShapes Chevron(float degrees, float r, float size, bool outward, float y, Tint color)
        {
            var q = Quaternion.Euler(0f, degrees, 0f);
            var s = outward ? 1f : -1f;
            foreach (var side in new[] { -1f, 1f })
            {
                Vector3 tip = q * new Vector3(0f, y, r + s * size * 0.5f), tail = q * new Vector3(side * size * 0.5f, y, r), back = q * new Vector3(0f, 0f, -s * size * 0.3f);
                Quad(tip, tail, tail + back, tip + back, Vector3.up, color);
            }
            return this;
        }

        /// <summary>두 점을 잇는 늘어진 줄: 가운데가 sag만큼 처지고(아래로) pull만큼 원점 쪽으로 당겨진다. beads = 매단 방울 수.</summary>
        public IdeaShapes Cable(Vector3 a, Vector3 b, float sag, float pull, float r, Tint color, int beads = 0, Tint bead = Tint.White, float beadSize = 0.1f)
        {
            const int steps = 9;
            Vector3 At(float k)
            {
                var bend = 4f * k * (1f - k);
                var p = Vector3.Lerp(a, b, k);
                return p - new Vector3(p.x, 0f, p.z).normalized * (pull * bend) + Vector3.down * (sag * bend);
            }
            for (var i = 0; i < steps; i++)
            {
                Vector3 p = At((float)i / steps), d = At((i + 1f) / steps) - p;
                Tube(p, r, r, d.magnitude + r * 0.5f, 6, color, Quaternion.FromToRotation(Vector3.up, d));
            }
            for (var i = 1; i <= beads; i++) Ball(At(i / (beads + 1f)) + Vector3.down * beadSize, Vector3.one * beadSize, bead, 8);
            return this;
        }

        public IdeaShapes Ball(Vector3 c, Vector3 r, Tint color, int sides = 12, Quaternion? turn = null)
        {
            var q = turn ?? Quaternion.identity;
            var i = v.Count;
            var rings = Mathf.Max(4, sides / 2);
            for (var y = 0; y <= rings; y++)
                for (var k = 0; k <= sides; k++)
                {
                    float p = Mathf.PI * y / rings, a = k * Mathf.PI * 2f / sides;
                    var d = new Vector3(Mathf.Sin(p) * Mathf.Sin(a), Mathf.Cos(p), Mathf.Sin(p) * Mathf.Cos(a));
                    Vert(c + q * Vector3.Scale(d, r), q * new Vector3(d.x / r.x, d.y / r.y, d.z / r.z).normalized, color);
                }
            for (var y = 0; y < rings; y++)
                for (var k = 0; k < sides; k++)
                {
                    int a = i + y * (sides + 1) + k, b = a + sides + 1;
                    t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
            return this;
        }

        /// <summary>눈 결정 (막대 셋을 겹침). turn = 눕힌 면의 방향.</summary>
        public IdeaShapes Snow(Vector3 at, float size, Tint color, Quaternion turn)
        {
            for (var k = 0; k < 3; k++) Box(at, new Vector3(size, 0.03f, size * 0.2f), color, turn * Quaternion.Euler(0f, k * 60f, 0f));
            return this;
        }

        /// <summary>해 (원 + 빛살).</summary>
        public IdeaShapes Sun(Vector3 at, float size, Tint color, Quaternion turn)
        {
            Tube(at - turn * Vector3.up * 0.015f, size * 0.28f, size * 0.28f, 0.035f, 12, color, turn);
            for (var k = 0; k < 8; k++)
            {
                var q = turn * Quaternion.Euler(0f, k * 45f, 0f);
                Box(at + q * new Vector3(0f, 0f, size * 0.42f), new Vector3(size * 0.1f, 0.03f, size * 0.16f), color, q);
            }
            return this;
        }

        /// <summary>리본 매듭 (고리 둘 + 가운데).</summary>
        public IdeaShapes Bow(Vector3 at, float size, Tint color, Tint knot)
        {
            Ball(at + new Vector3(-size * 0.5f, size * 0.18f, 0f), new Vector3(size * 0.5f, size * 0.26f, size * 0.3f), color, 10, Quaternion.Euler(0f, 0f, 24f));
            Ball(at + new Vector3(size * 0.5f, size * 0.18f, 0f), new Vector3(size * 0.5f, size * 0.26f, size * 0.3f), color, 10, Quaternion.Euler(0f, 0f, -24f));
            Ball(at + new Vector3(0f, size * 0.16f, 0f), Vector3.one * size * 0.22f, knot, 8);
            return this;
        }

        public Mesh Save(string name)
        {
            for (var i = 0; i < t.Count; i += 3) // 앞뒤는 노멀에 맞춘다
                if (Vector3.Dot(Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]), n[t[i]] + n[t[i + 1]] + n[t[i + 2]]) < 0f) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
            Directory.CreateDirectory($"{Folder}/Meshes");
            var path = $"{Folder}/Meshes/{name}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            var fresh = mesh == null;
            if (fresh) mesh = new Mesh();
            mesh.Clear();
            mesh.name = name;
            mesh.SetVertices(v);
            mesh.SetNormals(n);
            mesh.SetUVs(0, uv);
            mesh.SetTriangles(t, 0);
            mesh.RecalculateBounds();
            MeshUtility.Optimize(mesh);
            Visuals.CreaseEdges.Bake(mesh); // 모서리 밝은 선 (APC/SoftTone)
            if (fresh) AssetDatabase.CreateAsset(mesh, path);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        public static Material Material()
        {
            Directory.CreateDirectory(Folder);
            const string texturePath = Folder + "/T_Idea.png", materialPath = Folder + "/M_Idea.mat";
            var texture = new Texture2D(32, 16, TextureFormat.RGB24, false);
            for (var y = 0; y < 16; y++) for (var x = 0; x < 32; x++) texture.SetPixel(x, y, Palette[y / 4 * 8 + x / 4]);
            File.WriteAllBytes(texturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(texturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            (importer.mipmapEnabled, importer.filterMode, importer.wrapMode, importer.textureCompression) = (false, FilterMode.Point, TextureWrapMode.Clamp, TextureImporterCompression.Uncompressed);
            importer.SaveAndReimport();
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("APC/SoftTone")) { enableInstancing = true }; // 쌓인 상자는 인스턴싱으로 그린다 (CargoRenderer)
                material.SetFloat("_RimIntensity", 0.2f);
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            EditorUtility.SetDirty(material);
            return material;
        }
    }
}
