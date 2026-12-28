using System.Collections.Generic;
using System.IO;
using APC.Economy;
using APC.Site;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 성 3단계 모델(작은 · 중간 · 큰)과 `Landmark_Castle` 프리팹을 굽는다. 성 하나 = 메시 하나 · 재질 하나(드로 1번). 앞 = −z.
    /// 모양을 고치려면 아래 `Small` · `Medium` · `Large`를 고치고 메뉴를 다시 누른다 (프리팹 GUID는 그대로).
    /// </summary>
    static partial class CastleBuilder
    {
        const string Folder = "Assets/Art/Castle";
        const string PrefabPath = "Assets/Prefabs/Full/Landmark_Castle.prefab";

        enum C { Wall, WallLight, Stone, StoneDark, Blue, TealLight, Gold, GoldDark, Wood, WoodDark, Teal, Red, RedDark, Pink, TealDark, Ink, Glass = Gold }

        static readonly Color32[] Palette =
        {
            new(255, 232, 200, 255), new(255, 250, 236, 255), new(238, 204, 168, 255), new(196, 164, 168, 255),
            new(98, 164, 236, 255), new(112, 206, 196, 255), new(255, 206, 84, 255), new(236, 166, 56, 255),
            new(196, 134, 88, 255), new(136, 88, 62, 255), new(62, 172, 164, 255), new(236, 92, 88, 255),
            new(208, 68, 72, 255), new(255, 178, 176, 255), new(40, 128, 130, 255), new(84, 62, 66, 255),
        };

        // 구울 때 줄이는 비율: 기본 카메라(거리 14 · 초점 높이 3.58)의 세로 화면 폭 약 7.9m(9:16) · 6.3m(9:20)에 성이 통째로 들어온다 (2026-12-23 사용자)
        static readonly float[] Sizes = { 0.48f, 0.45f, 0.4f, 0.5f }; // 작은 · 중간 · 큰 성 · 동전 `임시`

        static List<Vector3> v;
        static List<Vector3> n;
        static List<Vector2> uv;
        static List<int> t;

        [MenuItem("APC/Art/Build Castle")]
        static void Build()
        {
            Directory.CreateDirectory(Folder);
            var material = BuildMaterial(Folder, "Castle", Palette);
            var names = new[] { "Castle_Small", "Castle_Medium", "Castle_Large" };
            var shapes = new System.Action[] { Small, Medium, Large };
            var meshes = new Mesh[4];
            var report = "";
            for (var i = 0; i < 4; i++)
            {
                (v, n, uv, t) = (new(), new(), new(), new());
                if (i < 3) shapes[i]();
                else CoinPile();
                for (var k = 0; k < v.Count; k++) v[k] *= Sizes[i];
                meshes[i] = Save(i < 3 ? names[i] : "Castle_Coins");
                report += $" {meshes[i].name} 정점 {meshes[i].vertexCount}";
            }

            var root = new GameObject("Landmark_Castle");
            var placed = root.AddComponent<PlacedObject>();
            Set(placed, "id", p => p.stringValue = CastleStages.Castle);
            var body = root.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, 2f, 0f);
            body.size = new Vector3(4.1f, 4f, 4.1f);
            var jar = new GameObject("Models").transform;
            jar.SetParent(root.transform, false);
            var models = new GameObject[3];
            for (var i = 0; i < 3; i++)
            {
                models[i] = Model(names[i], meshes[i], material, jar);
                models[i].SetActive(i == 0);
            }
            var vault = new GameObject("Vault").transform; // 발판 · 말풍선 기준 자리
            vault.SetParent(root.transform, false);
            vault.localPosition = new Vector3(3.3f, 0f, 0.3f); // 발판(앞 3.6m)이 카메라 쪽 모서리 (3.3, −3.3)에 — 밟고 서면 성이 바로 뒤에 다 보인다
            var spawn = new GameObject("StaffSpawn", typeof(APC.Staff.StaffSpawnPoint)).transform; // 고용한 알바가 나타나는 자리 (발판 앞)
            spawn.SetParent(root.transform, false);
            spawn.SetLocalPositionAndRotation(new Vector3(-1f, 0f, -5f), Quaternion.Euler(0f, 180f, 0f));
            var layers = new GameObject[3];
            var spots = new[] { new Vector3(-6.3f, 0f, -3.2f), new Vector3(0.6f, 0f, -1.2f), new Vector3(-6.9f, 0f, -2f) };
            for (var i = 0; i < 3; i++)
            {
                layers[i] = Model($"Coins_{i}", meshes[3], material, vault);
                layers[i].transform.localPosition = spots[i];
                layers[i].transform.localRotation = Quaternion.Euler(0f, i * 70f, 0f);
            }
            var piggy = vault.gameObject.AddComponent<PiggyBankView>();
            var so = new SerializedObject(piggy);
            SetArray(so, "layers", layers);
            so.FindProperty("jar").objectReferenceValue = jar;
            so.FindProperty("hintText").stringValue = "발판에 돈을 넣으면\n성이 자라고 땅이 넓어져요";
            so.FindProperty("hintRadius").floatValue = 4f;
            so.ApplyModifiedPropertiesWithoutUndo();
            var view = root.AddComponent<CastleView>();
            so = new SerializedObject(view);
            SetArray(so, "models", models);
            var bodies = so.FindProperty("bodies");
            bodies.arraySize = 3;
            bodies.GetArrayElementAtIndex(0).vector2Value = new Vector2(4.1f, 4.1f);
            bodies.GetArrayElementAtIndex(1).vector2Value = new Vector2(4.7f, 4.7f);
            bodies.GetArrayElementAtIndex(2).vector2Value = new Vector2(5.4f, 5.4f);
            so.FindProperty("body").objectReferenceValue = body;
            so.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            Object.DestroyImmediate(root);
            AssetDatabase.SaveAssets();
            Debug.Log($"[성] 구움:{report}");
        }

        // ── 성 모양 (장난감 성, 2026-12-23 사용자 그림: 둥근 받침 · 줄무늬 차양 · 별 셔터 · 시계 박공 · 통통한 종 지붕) ──

        static void Small()
        {
            Stage(4.8f, 0.5f, 18);
            Hall(0f, 0.2f, 3.9f, 3.5f, 0.5f, 3f, 1.9f, C.Red);
            Turret(-2.6f, -0.5f, 0.98f, 0.5f, 3.1f, 1.7f, C.Teal);
            Turret(2.6f, -0.5f, 0.98f, 0.5f, 3.1f, 1.7f, C.Red);
            Flag(new Vector3(0f, 5.5f, 0.2f), 1.1f, C.Pink);
            Gift(-1.55f, 0.5f, -2.6f, 0.8f, C.Red, C.Gold, 12f);
            Gift(1.6f, 0.5f, -2.65f, 0.66f, C.Pink, C.Red, -15f);
            Bear(3.1f, 0.5f, -2.4f, 0.75f);
            Rings(-3.2f, 0.5f, -2.2f, 0.62f);
        }

        static void Medium()
        {
            Stage(5.9f, 0.5f, 22);
            Fence(4.55f, 0.5f, 1.5f);
            Hall(0f, 0f, 4.6f, 4.2f, 0.5f, 3.9f, 2.3f, C.Red);
            Turret(-3.15f, -1f, 1.15f, 0.5f, 3.9f, 2f, C.Teal);
            Turret(3.15f, -1f, 1.15f, 0.5f, 3.9f, 2f, C.Red);
            Turret(-2.5f, 2.2f, 1.1f, 0.5f, 5.6f, 2.1f, C.Red, true);
            Turret(2.5f, 2.2f, 1.1f, 0.5f, 5.6f, 2.1f, C.Teal, true);
            Flag(new Vector3(0f, 6.8f, 0f), 1.4f, C.Red);
            Gift(-1.75f, 0.5f, -3.4f, 0.9f, C.Red, C.Gold, 12f);
            Gift(-2.55f, 0.5f, -3.75f, 0.6f, C.Teal, C.WallLight, -20f);
            Gift(1.9f, 0.5f, -3.5f, 0.85f, C.Pink, C.Red, -14f);
            Bear(3.5f, 0.5f, -3.1f, 0.95f);
            Rings(-3.8f, 0.5f, -2.9f, 0.75f);
        }

        static void Large()
        {
            Stage(7.6f, 0.5f, 28);
            Fence(6.3f, 0.5f, 1.7f);
            Tier(5.2f, 0.5f, 0.45f, C.Pink);
            const float y = 0.95f;
            Hall(0f, -0.4f, 5.4f, 4.6f, y, 4.4f, 2.5f, C.Red);
            Turret(-3.75f, -1.6f, 1.35f, y, 4.4f, 2.3f, C.Teal);
            Turret(3.75f, -1.6f, 1.35f, y, 4.4f, 2.3f, C.Red);
            Turret(-3.5f, 2.5f, 1.3f, y, 6.7f, 2.5f, C.Red, true);
            Turret(3.5f, 2.5f, 1.3f, y, 6.7f, 2.5f, C.Teal, true);
            // 뒤 가운데 큰 탑: 사방 시계 + 금별
            RBox(new Vector3(0f, 5.4f, 2.4f), new Vector3(3.5f, 9f, 3.3f), C.Wall, 0.3f);
            for (var i = 0; i < 6; i++) Window(new Vector3((i % 2 - 0.5f) * 1.7f, 2.5f + i / 2 * 1.75f, 4.05f), 0f, 0.62f, 1.15f);
            RBox(new Vector3(0f, 1.15f, 2.4f), new Vector3(3.8f, 0.45f, 3.6f), C.Stone, 0.12f);
            RBox(new Vector3(0f, 7.35f, 2.4f), new Vector3(3.8f, 0.3f, 3.6f), C.Teal, 0.12f);
            RBox(new Vector3(0f, 9.95f, 2.4f), new Vector3(4f, 0.36f, 3.8f), C.Gold, 0.14f);
            Clock(new Vector3(0f, 8.6f, 0.75f), 0.95f, 0f);
            Clock(new Vector3(0f, 8.6f, 4.05f), 0.95f, 180f);
            Clock(new Vector3(-1.75f, 8.6f, 2.4f), 0.95f, 90f);
            Clock(new Vector3(1.75f, 8.6f, 2.4f), 0.95f, 270f);
            foreach (var sx in new[] { -1f, 1f }) foreach (var sz in new[] { -1f, 1f }) Turret(sx * 1.75f, 2.4f + sz * 1.65f, 0.5f, 8f, 2.3f, 1.2f, sx * sz > 0f ? C.Teal : C.Pink);
            Dome(new Vector3(0f, 10.1f, 2.4f), 1.55f, 3f, C.Red, 20);
            Star(new Vector3(0f, 13.95f, 2.4f), 0.75f, 0.26f, C.Gold, 0f);
            Star(new Vector3(0f, 13.95f, 2.4f), 0.75f, 0.26f, C.Gold, 180f);
            foreach (var (x, z, s, a, b) in new[] { (-2f, -4f, 0.95f, C.Red, C.Gold), (-2.9f, -4.4f, 0.66f, C.Teal, C.WallLight), (2.1f, -4.1f, 0.9f, C.Pink, C.Red), (2.95f, -4.3f, 0.6f, C.Gold, C.Red) }) Gift(x, 0.5f, z - 0.9f, s, a, b, x * 8f);
            Bear(4.4f, 0.5f, -4.4f, 1.15f);
            Rings(-4.7f, 0.5f, -4.1f, 0.95f);
            Blocks(-5.9f, 0.5f, 0.6f);
            Blocks(5.7f, 0.5f, 1.6f);
        }

        // ── 부품 ─────────────────────────────────────────────

        /// <summary>둥근 받침 무대: 크림 윗면 · 청록 띠 · 금 전구 · 앞 계단.</summary>
        static void Stage(float r, float h, int bulbs)
        {
            const int sides = 40;
            Lathe(Vector3.zero, sides, C.TealDark, (r, 0f), (r, h * 0.3f));
            Lathe(Vector3.zero, sides, C.Teal, (r, h * 0.3f), (r, h * 0.72f));
            Lathe(Vector3.zero, sides, C.WallLight, (r, h * 0.68f), (r + 0.1f, h * 0.74f), (r + 0.1f, h * 0.9f), (r, h), (r - 0.45f, h));
            Lathe(Vector3.zero, sides, C.Pink, (r - 0.45f, h), (r - 0.65f, h));
            Lathe(Vector3.zero, sides, C.Wall, (r - 0.65f, h), (0f, h));
            for (var i = 0; i < bulbs; i++)
            {
                var a = (i + 0.5f) * 360f / bulbs;
                if (Mathf.Abs(Mathf.DeltaAngle(a, 180f)) < 18f) continue; // 계단 자리
                Ball(Quaternion.Euler(0f, a, 0f) * new Vector3(0f, h * 0.5f, r + 0.02f), Vector3.one * 0.12f, C.Gold, 8);
            }
            for (var i = 0; i < 2; i++) RBox(new Vector3(0f, h * (0.5f - i * 0.33f), -r - 0.02f - i * 0.28f), new Vector3(2.4f + i * 0.4f, h * 0.34f, 0.7f), i == 0 ? C.WallLight : C.Pink, 0.08f);
        }

        static void Tier(float r, float y, float h, C band)
        {
            Lathe(Vector3.up * y, 36, band, (r, 0f), (r, h * 0.6f));
            Lathe(Vector3.up * y, 36, C.WallLight, (r + 0.08f, h * 0.6f), (r + 0.08f, h * 0.88f), (r, h), (0f, h));
            for (var i = 0; i < 24; i++) Ball(Quaternion.Euler(0f, i * 15f, 0f) * new Vector3(0f, y + h * 0.32f, r), Vector3.one * 0.09f, C.Gold, 6);
        }

        /// <summary>둘레 장난감 블록 담 (앞은 비움).</summary>
        static void Fence(float r, float y, float gap)
        {
            var count = Mathf.RoundToInt(r * Mathf.PI * 2f / gap);
            var colors = new[] { C.WallLight, C.Teal, C.WallLight, C.Red, C.WallLight, C.Gold };
            for (var i = 0; i < count; i++)
            {
                var a = i * 360f / count;
                if (Mathf.Abs(Mathf.DeltaAngle(a, 180f)) < 62f) continue;
                var q = Quaternion.Euler(0f, a, 0f);
                RBox(q * new Vector3(0f, 0f, r) + Vector3.up * (y + 0.4f), new Vector3(gap * 1.02f, 0.8f, 0.55f), C.Wall, 0.12f, q);
                RBox(q * new Vector3(0f, 0f, r) + Vector3.up * (y + 1.02f), new Vector3(gap * 0.56f, 0.55f, 0.6f), colors[i % colors.Length], 0.12f, q);
            }
        }

        /// <summary>본관: 통통한 벽 · 색 블록 · 별 셔터와 줄무늬 차양(앞) · 시계 박공 · 박공지붕 · 옆뒤 창.</summary>
        static void Hall(float x, float z, float w, float d, float y, float h, float rise, C roof)
        {
            var c = new Vector3(x, y, z);
            float front = z - d * 0.5f, back = z + d * 0.5f, top = y + h;
            RBox(c + Vector3.up * h * 0.5f, new Vector3(w, h, d), C.Wall, 0.22f);
            RBox(c + Vector3.up * 0.22f, new Vector3(w + 0.26f, 0.44f, d + 0.26f), C.Stone, 0.12f);
            RBox(c + Vector3.up * (h - 0.05f), new Vector3(w + 0.3f, 0.3f, d + 0.3f), C.Teal, 0.12f);
            foreach (var sx in new[] { -1f, 1f }) foreach (var sz in new[] { -1f, 1f }) // 모서리 나무 기둥
                RBox(c + new Vector3(sx * w * 0.49f, h * 0.5f, sz * d * 0.49f), new Vector3(0.42f, h, 0.42f), C.WallLight, 0.14f);
            for (var i = 0; i < 7; i++) // 색 블록 몇 개
            {
                var at = new Vector3((Hash(i * 5 + 1) - 0.5f) * (w - 1.3f), 0.8f + Hash(i * 3 + 2) * (h - 1.6f), 0f);
                RBox(c + at + Vector3.forward * d * 0.5f, new Vector3(0.52f, 0.3f, 0.12f), i % 3 == 0 ? C.Pink : i % 3 == 1 ? C.TealLight : C.WallLight, 0.05f);
            }

            // 셔터 문 + 별
            float dw = w * 0.56f, dh = h * 0.56f;
            RBox(new Vector3(x, y + dh * 0.5f + 0.1f, front - 0.02f), new Vector3(dw + 0.4f, dh + 0.3f, 0.3f), C.Gold, 0.1f);
            RBox(new Vector3(x, y + dh * 0.5f + 0.05f, front - 0.1f), new Vector3(dw, dh, 0.26f), C.Teal, 0.05f);
            var slats = Mathf.Max(4, Mathf.RoundToInt(dh / 0.32f));
            for (var i = 0; i < slats; i++) RBox(new Vector3(x, y + 0.05f + dh * (i + 0.5f) / slats, front - 0.23f), new Vector3(dw - 0.1f, dh / slats * 0.72f, 0.08f), C.TealLight, 0.03f);
            Star(new Vector3(x, y + dh * 0.5f, front - 0.27f), dh * 0.3f, 0.12f, C.Gold, 0f);
            Awning(new Vector3(x, y + dh + 0.72f, front - 0.05f), dw + 0.9f, 0.95f);

            // 박공 (앞뒤 삼각 벽) + 시계 · 둥근 창
            var peak = new Vector3(x, top + rise, 0f);
            foreach (var s in new[] { -1f, 1f })
            {
                var at = z + s * d * 0.5f;
                Quad(new Vector3(x - w * 0.5f, top, at), new Vector3(x + w * 0.5f, top, at), new Vector3(peak.x, peak.y, at), new Vector3(peak.x, peak.y, at), Vector3.forward * s, C.WallLight);
            }
            Clock(new Vector3(x, top + rise * 0.4f, front - 0.02f), rise * 0.37f, 0f);
            Clock(new Vector3(x, top + rise * 0.4f, back + 0.02f), rise * 0.37f, 180f);

            // 지붕 두 쪽
            const float over = 0.45f;
            float half = w * 0.5f + over, drop = rise * half / (w * 0.5f), length = Mathf.Sqrt(half * half + drop * drop);
            foreach (var s in new[] { -1f, 1f })
            {
                var q = Quaternion.Euler(0f, 0f, -s * Mathf.Atan2(drop, half) * Mathf.Rad2Deg);
                var mid = new Vector3(x + s * half * 0.5f, peak.y - drop * 0.5f + 0.05f, z) + q * Vector3.up * 0.14f;
                RBox(mid, new Vector3(length, 0.34f, d + 1f), roof, 0.14f, q);
                foreach (var e in new[] { -1f, 1f }) RBox(mid + new Vector3(0f, 0f, e * (d * 0.5f + 0.42f)), new Vector3(length + 0.05f, 0.44f, 0.26f), C.WallLight, 0.1f, q); // 처마 테
                var rows = Mathf.RoundToInt(length / 0.75f);
                for (var i = 0; i < rows; i++) RBox(mid + q * new Vector3(s * ((i + 0.75f) / rows - 0.5f) * length, 0.17f, 0f), new Vector3(0.14f, 0.12f, d + 0.5f), C.RedDark, 0.05f, q); // 기와 줄
            }
            RBox(new Vector3(x, peak.y + 0.28f, z), new Vector3(0.42f, 0.36f, d + 1.1f), C.Gold, 0.15f);
            foreach (var e in new[] { -1f, 1f }) Ball(new Vector3(x, peak.y + 0.34f, z + e * (d * 0.5f + 0.55f)), Vector3.one * 0.26f, C.Gold, 10);

            // 옆 · 뒤 창
            foreach (var s in new[] { -1f, 1f })
                for (var i = 0; i < 2; i++) Window(new Vector3(x + s * w * 0.5f, y + h * 0.52f, z + (i - 0.5f) * d * 0.46f), s * 90f, 0.62f, 1.1f);
            foreach (var s in new[] { -1f, 1f }) Window(new Vector3(x + s * w * 0.24f, y + h * 0.5f, back), 0f, 0.66f, 1.2f);
        }

        /// <summary>빨강 · 크림 줄무늬 차양: 앞으로 기울고 끝이 둥글다.</summary>
        static void Awning(Vector3 at, float w, float reach)
        {
            var q = Quaternion.Euler(-32f, 0f, 0f);
            var count = Mathf.RoundToInt(w / 0.42f) | 1;
            for (var i = 0; i < count; i++)
            {
                var x = ((i + 0.5f) / count - 0.5f) * w;
                var color = i % 2 == 0 ? C.Red : C.WallLight;
                RBox(at + new Vector3(x, -0.18f, 0f) + q * new Vector3(0f, 0f, -reach * 0.5f), new Vector3(w / count, 0.16f, reach), color, 0.05f, q);
                Ball(at + new Vector3(x, -0.24f, 0f) + q * new Vector3(0f, 0f, -reach + 0.04f), new Vector3(w / count * 0.5f, 0.2f, 0.1f), color, 10);
            }
            RBox(at + new Vector3(0f, -0.1f, -0.06f), new Vector3(w + 0.1f, 0.24f, 0.24f), C.Gold, 0.09f);
        }

        /// <summary>통통한 둥근 탑: 배부른 몸통 · 색 띠 · 창 · 종 지붕 · 금 방울.</summary>
        static void Turret(float x, float z, float r, float y, float h, float dome, C roof, bool flag = false)
        {
            var at = new Vector3(x, y, z);
            var sides = r > 0.7f ? 20 : 12;
            var band = roof == C.Red ? C.Teal : C.Red;
            Lathe(at, sides, C.Wall, (r * 0.98f, 0f), (r * 1.03f, h * 0.3f), (r, h * 0.7f), (r * 0.94f, h));
            Lathe(at, sides, C.Stone, (r * 1.12f, 0f), (r * 1.16f, 0.12f), (r * 1.14f, 0.34f), (r * 1.02f, 0.42f));
            Lathe(at + Vector3.up * h * 0.36f, sides, band, (r * 1.02f, -0.02f), (r * 1.1f, 0.06f), (r * 1.1f, 0.2f), (r * 1.01f, 0.28f));
            Lathe(at + Vector3.up * (h - 0.34f), sides, C.WallLight, (r * 0.95f, -0.12f), (r * 1.16f, 0.06f), (r * 1.18f, 0.3f), (r * 1.06f, 0.4f));
            Dome(at + Vector3.up * h, r * 1.02f, dome, roof, sides);
            if (flag) Flag(at + Vector3.up * (h + dome + 0.2f), r, roof == C.Red ? C.Gold : C.Pink);
            if (r < 0.7f)
            {
                for (var i = 0; i < 4; i++) Ball(at + Quaternion.Euler(0f, 45f + i * 90f, 0f) * new Vector3(0f, h * 0.7f, r), Vector3.one * 0.1f, C.Gold, 6);
                return;
            }
            var floors = h > 5f ? new[] { 0.22f, 0.7f } : new[] { 0.68f };
            foreach (var f in floors)
                foreach (var a in new[] { 180f, x < 0f ? 270f : 90f, 0f }) Window(at + Quaternion.Euler(0f, a, 0f) * new Vector3(0f, 0f, r * 0.97f) + Vector3.up * (h * f), a, r * 0.42f, r * 0.82f);
        }

        /// <summary>종 모양 지붕 + 금 방울.</summary>
        static void Dome(Vector3 at, float r, float h, C color, int sides)
        {
            Lathe(at, sides, C.Gold, (r * 1.1f, -0.04f), (r * 1.34f, 0.02f), (r * 1.34f, 0.14f), (r * 1.2f, 0.2f));
            Lathe(at + Vector3.up * 0.12f, sides, color, (r * 1.28f, 0f), (r * 1.22f, h * 0.1f), (r * 1.08f, h * 0.24f), (r * 0.98f, h * 0.38f), (r * 0.8f, h * 0.55f), (r * 0.52f, h * 0.72f), (r * 0.26f, h * 0.86f), (r * 0.12f, h * 0.97f));
            Lathe(at + Vector3.up * (0.12f + h * 0.36f), sides, C.WallLight, (r * 0.98f, -0.04f), (r * 1.04f, 0.02f), (r * 1f, 0.14f), (r * 0.92f, 0.18f));
            Ball(at + Vector3.up * (h * 1.02f + 0.2f), Vector3.one * Mathf.Max(0.14f, r * 0.2f), C.Gold, 10);
        }

        static void Clock(Vector3 at, float r, float yaw)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            Disc(at, r * 1.16f, 0.16f, C.Gold, q);
            Disc(at + q * Vector3.back * 0.1f, r * 0.96f, 0.09f, C.WallLight, q);
            for (var i = 0; i < 12; i++)
            {
                var t = Quaternion.Euler(0f, yaw, i * 30f);
                Box(at + t * new Vector3(0f, r * 0.78f, -0.2f), new Vector3(r * (i % 3 == 0 ? 0.11f : 0.06f), r * (i % 3 == 0 ? 0.22f : 0.12f), 0.03f), i % 3 == 0 ? C.Red : C.Ink, t);
            }
            var hour = Quaternion.Euler(0f, yaw, 55f);
            var minute = Quaternion.Euler(0f, yaw, -60f);
            Box(at + hour * new Vector3(0f, r * 0.22f, -0.22f), new Vector3(r * 0.13f, r * 0.5f, 0.04f), C.Ink, hour);
            Box(at + minute * new Vector3(0f, r * 0.3f, -0.24f), new Vector3(r * 0.09f, r * 0.68f, 0.04f), C.Ink, minute);
            Ball(at + q * Vector3.back * 0.25f, Vector3.one * r * 0.1f, C.Red, 8);
        }

        /// <summary>볼록한 다섯 꼭지 별 (yaw 0 = −z를 봄).</summary>
        static void Star(Vector3 at, float r, float thick, C color, float yaw)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            Vector3 P(int i) => at + q * (Quaternion.Euler(0f, 0f, i * 36f) * Vector3.up * (i % 2 == 0 ? r : r * 0.5f));
            var tip = at + q * Vector3.back * thick;
            for (var i = 0; i < 10; i++)
            {
                Vector3 a = P(i), b = P(i + 1), normal = Vector3.Cross(b - a, tip - a).normalized;
                if (Vector3.Dot(normal, q * Vector3.back) < 0f) normal = -normal;
                Quad(a, b, tip, tip, normal, color);
            }
        }

        static void Gift(float x, float y, float z, float s, C box, C ribbon, float yaw)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            var at = new Vector3(x, y, z);
            RBox(at + Vector3.up * s * 0.4f, new Vector3(s, s * 0.8f, s), box, s * 0.08f, q);
            RBox(at + Vector3.up * s * 0.82f, new Vector3(s * 1.12f, s * 0.24f, s * 1.12f), box, s * 0.08f, q);
            RBox(at + Vector3.up * s * 0.48f, new Vector3(s * 0.22f, s * 0.99f, s * 1.15f), ribbon, s * 0.03f, q);
            RBox(at + Vector3.up * s * 0.48f, new Vector3(s * 1.15f, s * 0.99f, s * 0.22f), ribbon, s * 0.03f, q);
            foreach (var e in new[] { -1f, 1f }) Ball(at + q * new Vector3(e * s * 0.22f, s * 1.08f, 0f), new Vector3(0.23f, 0.14f, 0.13f) * s, ribbon, 8);
            Ball(at + Vector3.up * s * 1.07f, Vector3.one * s * 0.1f, ribbon, 8);
        }

        /// <summary>앉은 곰 인형 (−z를 봄).</summary>
        static void Bear(float x, float y, float z, float s)
        {
            var q = Quaternion.Euler(0f, x > 0f ? 18f : -18f, 0f);
            void Part(float px, float py, float pz, float rx, float ry, float rz, C color, int sides = 12) => Ball(new Vector3(x, y, z) + q * (new Vector3(px, py, pz) * s), new Vector3(rx, ry, rz) * s, color, sides);
            Part(0f, 0.48f, 0f, 0.46f, 0.5f, 0.42f, C.Wood);
            Part(0f, 0.44f, -0.2f, 0.3f, 0.34f, 0.28f, C.Stone);
            Part(0f, 1.18f, -0.02f, 0.42f, 0.38f, 0.38f, C.Wood);
            Part(0f, 1.08f, -0.34f, 0.19f, 0.15f, 0.14f, C.Stone);
            Part(0f, 1.15f, -0.46f, 0.07f, 0.05f, 0.05f, C.Ink, 8);
            foreach (var e in new[] { -1f, 1f })
            {
                Part(e * 0.32f, 1.5f, 0f, 0.16f, 0.16f, 0.1f, C.Wood, 10);
                Part(e * 0.16f, 1.26f, -0.36f, 0.05f, 0.06f, 0.04f, C.Ink, 6);
                Part(e * 0.46f, 0.62f, -0.12f, 0.15f, 0.28f, 0.16f, C.Wood, 10);
                Part(e * 0.3f, 0.16f, -0.46f, 0.17f, 0.17f, 0.3f, C.Wood, 10);
                Part(e * 0.12f, 0.86f, -0.34f, 0.13f, 0.09f, 0.07f, C.Red, 8); // 나비 넥타이
            }
        }

        /// <summary>고리 쌓기 장난감.</summary>
        static void Rings(float x, float y, float z, float r)
        {
            var at = new Vector3(x, y, z);
            Lathe(at, 18, C.WallLight, (r, 0f), (r, r * 0.18f), (0f, r * 0.2f));
            var colors = new[] { C.Red, C.Gold, C.Teal, C.Pink };
            for (var i = 0; i < 4; i++)
            {
                var k = r * (0.92f - i * 0.16f);
                Lathe(at + Vector3.up * r * (0.2f + i * 0.34f), 16, colors[i], (k * 0.8f, 0f), (k, r * 0.09f), (k, r * 0.23f), (k * 0.8f, r * 0.33f), (0f, r * 0.33f));
            }
            Ball(at + Vector3.up * r * 1.7f, Vector3.one * r * 0.22f, C.Red, 10);
        }

        /// <summary>색 나무 블록 더미.</summary>
        static void Blocks(float x, float y, float z)
        {
            var at = new Vector3(x, y, z);
            RBox(at + new Vector3(0f, 0.35f, -0.45f), Vector3.one * 0.7f, C.Red, 0.1f, Quaternion.Euler(0f, 12f, 0f));
            RBox(at + new Vector3(0.05f, 0.35f, 0.4f), Vector3.one * 0.7f, C.Gold, 0.1f, Quaternion.Euler(0f, -8f, 0f));
            RBox(at + new Vector3(0f, 1.03f, -0.05f), Vector3.one * 0.66f, C.Teal, 0.1f, Quaternion.Euler(0f, 30f, 0f));
        }

        static void Window(Vector3 at, float yaw, float w, float h)
        {
            var q = Quaternion.Euler(0f, yaw, 0f);
            // Arch는 −z를 보므로 yaw 180이 앞
            Arch(at - Vector3.up * h * 0.5f - q * Vector3.forward * 0.04f, w * 0.72f, h * 0.5f, 0.15f, C.WallLight, yaw + 180f);
            Arch(at - Vector3.up * h * 0.4f + q * Vector3.forward * 0.06f, w * 0.5f, h * 0.44f, 0.08f, C.Glass, yaw + 180f);
            Box(at + q * new Vector3(0f, -h * 0.02f, 0.16f), new Vector3(0.07f, h * 0.84f, 0.04f), C.WallLight, q);
            Box(at + q * new Vector3(0f, -h * 0.08f, 0.16f), new Vector3(w * 0.96f, 0.07f, 0.04f), C.WallLight, q);
            RBox(at + q * new Vector3(0f, -h * 0.55f, 0.12f), new Vector3(w * 1.7f, 0.15f, 0.3f), C.Pink, 0.05f, q);
        }

        static void Flag(Vector3 at, float size, C color)
        {
            Tube(at - Vector3.up * 0.1f, 0.06f, 0.05f, size * 1.25f, 6, C.WoodDark);
            Ball(at + Vector3.up * size * 1.2f, Vector3.one * 0.12f, C.Gold, 8);
            Vector3 a = at + Vector3.up * size * 1.1f, b = at + Vector3.up * size * 0.5f, tip = at + new Vector3(size * 0.95f, size * 0.82f, size * 0.12f);
            Quad(a, tip, b, b, Vector3.back, color);
            Quad(b, tip, a, a, Vector3.forward, color);
        }

        static void CoinPile()
        {
            for (var i = 0; i < 16; i++)
            {
                var a = i * 137.5f;
                var d = 0.14f * Mathf.Sqrt(i) * 1.7f;
                var stack = Mathf.Max(1, 6 - Mathf.FloorToInt(d * 5f));
                for (var k = 0; k < stack; k++)
                    Tube(Quaternion.Euler(0f, a, 0f) * new Vector3(0f, k * 0.1f, d) + new Vector3(Hash(i * 3 + k) * 0.05f, 0f, 0f), 0.2f, 0.2f, 0.085f, 10, k % 2 == 0 ? C.Gold : C.GoldDark);
            }
        }

        // ── 기본 도형 ─────────────────────────────────────────

        static float Hash(int i) => Mathf.Repeat(Mathf.Sin(i * 12.9898f) * 43758.547f, 1f); // 굽는 때마다 같은 모양

        static void Vert(Vector3 p, Vector3 normal, C c)
        {
            v.Add(p);
            n.Add(normal);
            uv.Add(new Vector2(((int)c % 4 + 0.5f) / 4f, ((int)c / 4 + 0.5f) / 4f));
        }

        static void Quad(Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, C color)
        {
            var i = v.Count;
            foreach (var p in new[] { a, b, c, d }) Vert(p, normal, color);
            var front = Vector3.Dot(Vector3.Cross(b - a, c - a), normal) > 0f;
            t.AddRange(front ? new[] { i, i + 1, i + 2, i, i + 2, i + 3 } : new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
        }

        static void Box(Vector3 c, Vector3 size, C color, Quaternion q)
        {
            foreach (var d in new[] { Vector3.up, Vector3.right, Vector3.left, Vector3.forward, Vector3.back }) // 바닥면은 안 보인다
            {
                var u = d == Vector3.up ? Vector3.forward : Vector3.up;
                var w = Vector3.Cross(d, u);
                Vector3 P(float a, float b) => c + q * Vector3.Scale((d + u * a + w * b) * 0.5f, size);
                Quad(P(-1f, -1f), P(1f, -1f), P(1f, 1f), P(-1f, 1f), q * d, color);
            }
        }

        /// <summary>둥근 기둥 · 고깔 (옆면은 부드러운 노멀 = 둥근 2 ~ 3톤, 윗면 있음).</summary>
        static void Tube(Vector3 at, float r0, float r1, float h, int sides, C color)
        {
            var i = v.Count;
            var slope = (r0 - r1) / Mathf.Max(0.001f, h);
            for (var k = 0; k <= sides; k++)
            {
                var a = k * Mathf.PI * 2f / sides;
                var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                var normal = (d + Vector3.up * slope).normalized;
                Vert(at + d * r0, normal, color);
                Vert(at + d * r1 + Vector3.up * h, normal, color);
            }
            for (var k = 0; k < sides; k++) t.AddRange(new[] { i + k * 2, i + k * 2 + 2, i + k * 2 + 1, i + k * 2 + 1, i + k * 2 + 2, i + k * 2 + 3 });
            if (r1 < 0.08f) return;
            i = v.Count;
            Vert(at + Vector3.up * h, Vector3.up, color);
            for (var k = 0; k <= sides; k++)
            {
                var a = k * Mathf.PI * 2f / sides;
                Vert(at + new Vector3(Mathf.Sin(a) * r1, h, Mathf.Cos(a) * r1), Vector3.up, color);
            }
            for (var k = 0; k < sides; k++) t.AddRange(new[] { i, i + 1 + k, i + 2 + k });
        }

        /// <summary>돌림판 모양: (반지름, 높이) 점들을 이어 돌린다. 노멀은 옆 점끼리 부드럽게.</summary>
        static void Lathe(Vector3 at, int sides, C color, params (float r, float y)[] profile)
        {
            var i = v.Count;
            for (var p = 0; p < profile.Length; p++)
            {
                var (before, after) = (profile[Mathf.Max(0, p - 1)], profile[Mathf.Min(profile.Length - 1, p + 1)]);
                var slope = new Vector2(after.y - before.y, before.r - after.r).normalized; // (바깥, 위)
                for (var k = 0; k <= sides; k++)
                {
                    var a = k * Mathf.PI * 2f / sides;
                    var d = new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a));
                    Vert(at + d * profile[p].r + Vector3.up * profile[p].y, d * slope.x + Vector3.up * slope.y, color);
                }
            }
            for (var p = 0; p < profile.Length - 1; p++)
                for (var k = 0; k < sides; k++)
                {
                    int a = i + p * (sides + 1) + k, b = a + sides + 1;
                    t.AddRange(new[] { a, a + 1, b, b, a + 1, b + 1 });
                }
        }

        /// <summary>모서리가 둥근 상자 (한 단 깎고 노멀을 부드럽게 — 장난감 블록).</summary>
        static void RBox(Vector3 c, Vector3 size, C color, float r, Quaternion? turn = null)
        {
            var q = turn ?? Quaternion.identity;
            var half = size * 0.5f;
            r = Mathf.Min(r, Mathf.Min(half.x, half.y, half.z));
            var inner = half - Vector3.one * r;
            foreach (var d in new[] { Vector3.up, Vector3.down, Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
            {
                var u = d.y != 0f ? Vector3.forward : Vector3.up;
                var w = Vector3.Cross(d, u);
                float Steps(Vector3 axis, int k) { float h = Mathf.Abs(Vector3.Dot(half, axis)), n = h - r; return k switch { 0 => -h, 1 => -n, 2 => n, _ => h }; }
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
                        int k = i + a * 4 + b;
                        t.AddRange(new[] { k, k + 4, k + 1, k + 1, k + 4, k + 5 });
                    }
            }
        }

        static void Ball(Vector3 c, Vector3 r, C color, int sides)
        {
            var i = v.Count;
            var rings = Mathf.Max(3, sides / 2);
            for (var y = 0; y <= rings; y++)
                for (var k = 0; k <= sides; k++)
                {
                    float p = Mathf.PI * y / rings, a = k * Mathf.PI * 2f / sides;
                    var d = new Vector3(Mathf.Sin(p) * Mathf.Sin(a), Mathf.Cos(p), Mathf.Sin(p) * Mathf.Cos(a));
                    Vert(c + Vector3.Scale(d, r), new Vector3(d.x / r.x, d.y / r.y, d.z / r.z).normalized, color);
                }
            for (var y = 0; y < rings; y++)
                for (var k = 0; k < sides; k++)
                {
                    int a = i + y * (sides + 1) + k, b = a + sides + 1;
                    t.AddRange(new[] { a, b, a + 1, a + 1, b, b + 1 });
                }
        }

        /// <summary>원판 (turn 없으면 −z를 봄).</summary>
        static void Disc(Vector3 at, float r, float thick, C color, Quaternion turn)
        {
            const int sides = 24;
            for (var k = 0; k < sides; k++)
            {
                float a = k * Mathf.PI * 2f / sides, b = (k + 1) * Mathf.PI * 2f / sides;
                Vector3 p = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f), q = new Vector3(Mathf.Sin(b), Mathf.Cos(b), 0f), f = Vector3.back * thick;
                (p, q, f) = (turn * p, turn * q, turn * f);
                Quad(at + f, at + p * r + f, at + q * r + f, at + q * r + f, turn * Vector3.back, color);
                Quad(at + p * r, at + p * r + f, at + q * r + f, at + q * r, (p + q).normalized, color);
            }
        }

        /// <summary>위가 반원인 판 (at = 아래 가운데, 기본은 −z를 봄).</summary>
        static void Arch(Vector3 at, float r, float straight, float thick, C color, float yaw = 0f)
        {
            const int sides = 10;
            var turn = Quaternion.Euler(0f, yaw, 0f);
            var edge = new List<Vector3> { new(-r, 0f, 0f) };
            for (var k = 0; k <= sides; k++)
            {
                var a = Mathf.PI - k * Mathf.PI / sides;
                edge.Add(new Vector3(Mathf.Cos(a) * r, straight + Mathf.Sin(a) * r, 0f));
            }
            edge.Add(new Vector3(r, 0f, 0f));
            var center = new Vector3(0f, straight * 0.5f, 0f);
            var f = Vector3.back * thick;
            for (var k = 0; k < edge.Count - 1; k++)
            {
                Vector3 p = edge[k], q = edge[k + 1], side = Vector3.Cross(q - p, Vector3.back).normalized;
                if (Vector3.Dot(side, (p + q) * 0.5f - center) < 0f) side = -side;
                Quad(at + turn * (center + f), at + turn * (p + f), at + turn * (q + f), at + turn * (q + f), turn * Vector3.back, color);
                Quad(at + turn * p, at + turn * (p + f), at + turn * (q + f), at + turn * q, turn * side, color);
            }
            Quad(at + turn * (center + f), at + turn * (edge[^1] + f), at + turn * (edge[0] + f), at + turn * (edge[0] + f), turn * Vector3.back, color);
        }

        // ── 저장 ─────────────────────────────────────────────

        static Mesh Save(string name, string folder = Folder)
        {
            for (var i = 0; i < t.Count; i += 3) // 앞뒤는 노멀에 맞춘다
                if (Vector3.Dot(Vector3.Cross(v[t[i + 1]] - v[t[i]], v[t[i + 2]] - v[t[i]]), n[t[i]] + n[t[i + 1]] + n[t[i + 2]]) < 0f) (t[i + 1], t[i + 2]) = (t[i + 2], t[i + 1]);
            var path = $"{folder}/{name}.asset";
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
            Visuals.CreaseEdges.Bake(mesh); // 모서리 밝은 선 · AO (APC/SoftTone, 2026-12-23)
            AoBake.Bake(mesh);
            if (fresh) AssetDatabase.CreateAsset(mesh, path);
            EditorUtility.SetDirty(mesh);
            return mesh;
        }

        static Material BuildMaterial(string folder, string name, Color32[] palette)
        {
            string texturePath = $"{folder}/T_{name}.png", materialPath = $"{folder}/M_{name}.mat";
            var texture = new Texture2D(16, palette.Length, TextureFormat.RGB24, false); // 네 칸 한 줄 = 4px
            for (var y = 0; y < palette.Length; y++) for (var x = 0; x < 16; x++) texture.SetPixel(x, y, palette[y / 4 * 4 + x / 4]);
            File.WriteAllBytes(texturePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(texturePath);
            var importer = (TextureImporter)AssetImporter.GetAtPath(texturePath);
            (importer.mipmapEnabled, importer.filterMode, importer.wrapMode, importer.textureCompression) = (false, FilterMode.Point, TextureWrapMode.Clamp, TextureImporterCompression.Uncompressed);
            importer.SaveAndReimport();
            var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            if (material == null)
            {
                material = new Material(Shader.Find("APC/SoftTone")) { enableInstancing = true };
                material.SetFloat("_RimIntensity", 0.25f);
                material.SetFloat("_Rim", 1f);
                material.EnableKeyword("_RIM");
                AssetDatabase.CreateAsset(material, materialPath);
            }
            material.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath));
            return material;
        }

        static GameObject Model(string name, Mesh mesh, Material material, Transform parent)
        {
            var go = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(parent, false);
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
            return go;
        }

        static void Set(Object target, string field, System.Action<SerializedProperty> set)
        {
            var so = new SerializedObject(target);
            set(so.FindProperty(field));
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        static void SetArray(SerializedObject so, string field, GameObject[] items)
        {
            var array = so.FindProperty(field);
            array.arraySize = items.Length;
            for (var i = 0; i < items.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }
    }
}
