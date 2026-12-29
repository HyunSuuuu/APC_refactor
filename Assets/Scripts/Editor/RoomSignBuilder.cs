using System.Linq;
using APC.UI;
using TMPro;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 방 이름 매달린 안내판 (2026-12-11 사용자, 시안 02): 방 가운데 위, 천장에 매달린 **3D 판**(상자 메시 + 3D 글자).
    /// 판 = 진한 몸통 + 왼쪽 방 색 띠 + 크림 앞판 + 아이콘 칸(오브젝트 아이콘) + 이름 · 영문, 위로 와이어 2줄 · 금색 리벳 · 천장 고정쇠.
    /// 모듈 바로 아래 `RoomSign` (Walls 밖 — 벽 판정 · 그림자 · 컷아웃이 안내판 메시를 벽으로 보지 않게).
    /// OfficeWalls가 방을 세울 때 부르고, 메뉴 `APC/UI/Build Room Signs`는 세 방(1칸 사장실은 2026-12-29에 뺌) 안내판만 다시 만든다(벽 메시는 안 건드림).
    /// </summary>
    internal static class RoomSignBuilder
    {
        const string SignName = "RoomSign";
        const float Lift = 0.6f; // 판 아래끝 = 벽 윗면에서 이만큼 위, 방 가운데 (m) `임시`
        const float SignScale = 1.5f; // 안내판 전체 배율 — 모바일에서 잘 보이게 (2026-12-11 사용자) `임시`. 아래 치수는 배율 1 기준
        // 치수 (m) `임시` — 샘플 비율 그대로 1px = 1cm
        const float BoardH = 1.1f, Depth = 0.18f, Border = 0.08f, Bar = 0.22f, IconBox = 0.76f, Pad = 0.22f, Gap = 0.18f;
        const float WireH = 0.7f, Wire = 0.05f, Face = 0.04f;
        const float NameSize = 4.4f, EnSize = 2.2f; // TextMeshPro 3D 글자 크기 (10 ≈ 1m)

        static readonly Color Ink = Hex("#4A3728"), Cream = Hex("#FAF5EC"), Sub = Hex("#8A7058"), Rivet = Hex("#E6B645");

        // 방 이름 → 영문 · 방 색 · 아이콘 칸 바탕 · 아이콘 (샘플 '구역 텍스트 표시 UI샘플' 시안 02 색)
        static readonly (string ko, string en, string accent, string soft, string icon)[] Rooms =
        {
            ("인사 담당실", "HR DESK", "#C86D44", "#F4DFD4", "HrDesk"),
            ("사무실", "OFFICE", "#D49B35", "#F5E9CE", "OfficeComputer"),
            ("사장실", "CEO ROOM", "#4A3728", "#E6D9C5", "BossComputer"),
            ("휴게실", "LOUNGE", "#6F825A", "#E3EAD9", "Sofa"),
        };

        static readonly (string path, string label)[] Prefabs =
        {
            ("Assets/Prefabs/Modules/Module_Office.prefab", "사무실"),
            ("Assets/Prefabs/Modules/Module_HrRoom.prefab", "인사 담당실"),
            ("Assets/Prefabs/Modules/Module_Rest.prefab", "휴게실"),
        };

        [MenuItem("APC/UI/Build Room Signs")]
        static void BuildAll()
        {
            foreach (var (path, label) in Prefabs)
            {
                var root = PrefabUtility.LoadPrefabContents(path);
                try
                {
                    var walls = root.transform.Find("Walls");
                    if (walls == null) { Debug.LogWarning($"[RoomSign] {path}: Walls 없음"); continue; }
                    // 벽 윗면 = 벽 메시 가장 높은 곳 (막 연 프리팹은 Renderer.bounds가 틀려 메시로)
                    var top = 0f;
                    foreach (var mf in walls.GetComponentsInChildren<MeshFilter>(true))
                        if (mf.sharedMesh != null) top = Mathf.Max(top, walls.InverseTransformPoint(mf.transform.TransformPoint(mf.sharedMesh.bounds.max)).y);
                    Build(walls, label, new Vector3(0f, top, 0f), RoomHalf(walls));
                    PrefabUtility.SaveAsPrefabAsset(root, path);
                    Debug.Log($"[RoomSign] {label} 안내판 (3D)");
                }
                finally
                {
                    PrefabUtility.UnloadPrefabContents(root);
                }
            }
        }

        // 옛 안내판에 적어 둔 방 반 크기, 없으면 P4 방 기본 (벽 바깥 면 ±4.65)
        static float RoomHalf(Transform walls)
        {
            var old = walls.parent.Find(SignName)?.GetComponent<RoomSign>() ?? walls.Find("RoomLabel")?.GetComponent<RoomSign>();
            return old != null ? new SerializedObject(old).FindProperty("roomHalf").floatValue : 4.65f;
        }

        /// <summary>walls 옆(모듈 바로 아래)에 `RoomSign`. wallTop = 방 가운데 · 벽 윗면 높이 (walls 로컬), roomHalf = 방 반 크기 (방 안 판정). 옛 것(`RoomSign` · `Walls/RoomLabel`)은 지운다.</summary>
        public static RoomSign Build(Transform walls, string label, Vector3 wallTop, float roomHalf, string objectName = SignName)
        {
            var module = walls.parent;
            foreach (var old in new[] { module.Find(objectName), walls.Find("RoomLabel") })
                if (old != null) Object.DestroyImmediate(old.gameObject);

            var info = Rooms.FirstOrDefault(r => r.ko == label);
            if (info.ko == null) info = (label, "", "#8A7058", "#EFE4D2", null);

            var root = new GameObject(objectName, typeof(RoomSign)).transform;
            root.SetParent(module, false);
            root.localPosition = module.InverseTransformPoint(walls.TransformPoint(wallTop + Vector3.up * Lift)); // 판 아래끝
            root.localScale = Vector3.one * SignScale; // 판 아래끝(피벗)은 그대로, 위로 커짐
            root.rotation = Quaternion.Euler(0f, walls.eulerAngles.y, 0f); // 앞면(−z)이 문 쪽 — 문은 Walls 로컬 −z (2026-12-13 사용자). 뒷면에도 같은 내용

            // 글자 먼저 재서 판 폭을 정한다 (앞면 = 로컬 −z)
            var name = Text3D("Name", info.ko, NameSize, Ink);
            var en = string.IsNullOrEmpty(info.en) ? null : Text3D("En", info.en, EnSize, Sub);
            var textW = Mathf.Max(name.GetPreferredValues(info.ko).x, en != null ? en.GetPreferredValues(info.en).x : 0f);
            var w = Border * 2f + Bar + Pad + IconBox + Gap + textW + Pad;

            // 천장 고정쇠 + 와이어 + 리벳 (흔들리지 않음)
            foreach (var x in new[] { -w * 0.3f, w * 0.3f })
            {
                Box(root, "Mount", Ink, new Vector3(x, BoardH + WireH, 0f), new Vector3(0.22f, 0.06f, 0.22f));
                Box(root, "Wire", Ink, new Vector3(x, BoardH + WireH * 0.5f, 0f), new Vector3(Wire, WireH, Wire));
            }

            // 흔들리는 판 (피벗 = 위 가운데)
            var board = new GameObject("Board").transform;
            board.SetParent(root, false);
            board.localPosition = new Vector3(0f, BoardH, 0f);
            var cy = -BoardH * 0.5f;
            foreach (var x in new[] { -w * 0.3f, w * 0.3f })
                Ball(board, "Rivet", Rivet, new Vector3(x, 0.02f, 0f), 0.13f);
            Box(board, "Body", Ink, new Vector3(0f, cy, 0f), new Vector3(w, BoardH, Depth));
            var front = -Depth * 0.5f; // 몸통 앞면 z
            var innerH = BoardH - Border * 2f;
            var left = -w * 0.5f + Border;
            var face = new GameObject("Front").transform; // 앞면 내용 — 끝에 180° 돌린 복사본을 뒷면(Back)으로
            face.SetParent(board, false);
            Box(face, "Bar", Hex(info.accent), new Vector3(left + Bar * 0.5f, cy, front - Face * 0.5f), new Vector3(Bar, innerH, Face));
            var panelW = w - Border * 2f - Bar;
            Box(face, "Panel", Cream, new Vector3(left + Bar + panelW * 0.5f, cy, front - Face * 0.5f), new Vector3(panelW, innerH, Face));
            var panelFront = front - Face;
            var iconX = left + Bar + Pad + IconBox * 0.5f;
            Box(face, "IconBox", Hex(info.soft), new Vector3(iconX, cy, panelFront - 0.015f), new Vector3(IconBox, IconBox, 0.03f));
            var sprite = info.icon != null ? AssetDatabase.LoadAllAssetsAtPath($"Assets/Art/Icons/Objects/{info.icon}.png").OfType<Sprite>().FirstOrDefault() : null;
            if (sprite != null)
            {
                var icon = new GameObject("Icon", typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
                icon.transform.SetParent(face, false);
                icon.transform.localPosition = new Vector3(iconX, cy, panelFront - 0.035f);
                icon.sprite = sprite;
                icon.transform.localScale = Vector3.one * ((IconBox - 0.1f) / Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y));
            }
            var textX = iconX + IconBox * 0.5f + Gap;
            PlaceText(name, face, textX, cy + (en != null ? 0.12f : 0f), panelFront - 0.01f, textW);
            if (en != null) PlaceText(en, face, textX, cy - 0.24f, panelFront - 0.01f, textW);
            var back = Object.Instantiate(face, board); // 뒷면 = 앞면을 판 가운데 세로축으로 180° — 띠는 보는 쪽 왼쪽, 글자도 바로 읽힘
            back.name = "Back";
            back.localRotation = Quaternion.Euler(0f, 180f, 0f);
            for (var i = 0; i < face.childCount; i++) back.GetChild(i).localPosition = face.GetChild(i).localPosition; // 복사된 TMP 위치가 (0,0)으로 풀리는 일이 있음

            var sign = root.GetComponent<RoomSign>();
            BuildKit.SetRef(sign, "board", board);
            BuildKit.SetFloat(sign, "roomHalf", roomHalf);
            return sign;
        }

        static TextMeshPro Text3D(string name, string text, float size, Color color)
        {
            var t = new GameObject(name, typeof(TextMeshPro)).GetComponent<TextMeshPro>();
            t.font = BuildKit.TitleFont;
            t.text = text;
            t.fontSize = size;
            t.color = color;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.alignment = TextAlignmentOptions.Left;
            return t;
        }

        static void PlaceText(TextMeshPro t, Transform board, float left, float y, float z, float width)
        {
            t.transform.SetParent(board, false);
            t.rectTransform.pivot = new Vector2(0f, 0.5f);
            t.rectTransform.sizeDelta = new Vector2(width + 0.05f, t.fontSize * 0.13f);
            t.transform.localPosition = new Vector3(left, y, z);
        }

        static void Box(Transform parent, string name, Color color, Vector3 center, Vector3 size) => Prim(PrimitiveType.Cube, parent, name, color, center, size);

        static void Ball(Transform parent, string name, Color color, Vector3 center, float size) => Prim(PrimitiveType.Sphere, parent, name, color, center, Vector3.one * size);

        static void Prim(PrimitiveType type, Transform parent, string name, Color color, Vector3 center, Vector3 size)
        {
            var go = GameObject.CreatePrimitive(type);
            go.name = name;
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = Material(color);
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        // 색마다 재질 하나 (APC/Flat + 고정 빛 — 면마다 밝기가 달라 입체로 보임, 시간대 색도 받음)
        static Material Material(Color color)
        {
            const string folder = "Assets/Art/Materials/RoomSign";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Art/Materials", "RoomSign");
            var path = $"{folder}/M_RoomSign_{ColorUtility.ToHtmlStringRGB(color)}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material != null) return material;
            material = new Material(Shader.Find("APC/Flat"));
            material.EnableKeyword("_LAMBERT");
            material.SetFloat("_Lambert", 1f);
            material.SetColor("_BaseColor", color);
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        static Color Hex(string hex) => ColorUtility.TryParseHtmlString(hex, out var c) ? c : Color.magenta;
    }
}
