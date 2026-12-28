using System.IO;
using APC.Data;
using APC.Logistics;
using APC.UI;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 미니맵 건물 그림 굽기 (2026-12-24): 성 맵 목록의 건물을 게임 화면 각도로 찍어 흰 테두리를 두르고 한 장(`Assets/Resources/MiniMapIcons.png`, 6 × 6칸)에 모은다.
    /// 건물 모델이 바뀌면 다시 굽는다. 칸 번호는 `MiniMap.Icons`. 메뉴: APC > UI > Bake MiniMap Icons.
    /// </summary>
    public static class MiniMapIconBaker
    {
        const string Catalog = "Assets/Data/Castle/ObjectCatalog_Castle.asset", Output = "Assets/Resources/MiniMapIcons.png";
        const int Cell = 256, Outline = 5; // px

        [MenuItem("APC/UI/Bake MiniMap Icons")]
        public static void Bake()
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ObjectCatalog>(Catalog);
            var sheet = new Texture2D(Cell * MiniMap.Grid, Cell * MiniMap.Grid, TextureFormat.RGBA32, false);
            sheet.SetPixels32(new Color32[sheet.width * sheet.height]);
            var white = new Color32[32 * 32];
            System.Array.Fill(white, new Color32(255, 255, 255, 255));
            sheet.SetPixels32(0, 0, 32, 32, white); // 단색 도형이 쓰는 자리 (uv 0, 0)

            var preview = new PreviewRenderUtility();
            try
            {
                preview.camera.orthographic = true;
                preview.camera.clearFlags = CameraClearFlags.SolidColor;
                preview.camera.nearClipPlane = 0.1f;
                preview.camera.farClipPlane = 200f;
                preview.lights[0].intensity = 1.2f;
                preview.lights[0].transform.rotation = Quaternion.Euler(50f, -75f, 0f);
                preview.lights[1].intensity = 0.6f;
                preview.ambientColor = new Color(0.45f, 0.45f, 0.45f);
                foreach (var (id, icon) in MiniMap.Icons)
                {
                    var prefab = catalog.Get(id).prefab;
                    var stages = id == Site.CenterMap.Castle ? MiniMap.CastleLooks : 1;
                    for (var stage = 0; stage < stages; stage++)
                    {
                        var cell = icon.Cell + stage;
                        sheet.SetPixels32(cell % MiniMap.Grid * Cell, cell / MiniMap.Grid * Cell, Cell, Cell, Render(preview, prefab, id == Site.CenterMap.Sorter ? 270f : 0f, stage));
                    }
                }
            }
            finally
            {
                preview.Cleanup();
            }

            File.WriteAllBytes(Output, sheet.EncodeToPNG());
            Object.DestroyImmediate(sheet);
            AssetDatabase.ImportAsset(Output);
            var importer = (TextureImporter)AssetImporter.GetAtPath(Output);
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true; // 256px 그림을 작게 줄여 그린다
            importer.npotScale = TextureImporterNPOTScale.None; // 1536px — 2의 거듭제곱으로 늘리지 않는다
            importer.SaveAndReimport();
            Debug.Log($"[MiniMapIconBaker] {Output}에 구웠습니다.");
        }

        static Color32[] Render(PreviewRenderUtility preview, GameObject prefab, float yaw, int castleStage)
        {
            var go = preview.InstantiatePrefabInScene(prefab);
            try
            {
                go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.Euler(0f, yaw, 0f));
                foreach (var text in go.GetComponentsInChildren<TMPro.TMP_Text>(true)) text.gameObject.SetActive(false);
                if (go.transform.Find("Art") != null) // 건물 몸체만 — 바닥 자리 · 줄은 뺀다
                    foreach (Transform child in go.transform) child.gameObject.SetActive(child.name == "Art");
                if (go.transform.Find("Vault") is { } vault) vault.gameObject.SetActive(false); // 성 옆 동전 더미
                if (go.transform.Find("Models") is { } models)
                    for (var i = 0; i < models.childCount; i++) models.GetChild(i).gameObject.SetActive(i == castleStage);
                if (go.GetComponentInChildren<ShelfSlot>(true) is { } slot)
                {
                    var item = (ItemDefinition)new SerializedObject(slot).FindProperty("item").objectReferenceValue;
                    foreach (var model in go.GetComponentsInChildren<ShelfModel>())
                        if (model.IconRenderer != null) Visuals.TintedMaterials.Apply(model.IconRenderer, item.TapeColor);
                }

                var camera = preview.camera;
                var rotation = Quaternion.Euler(45f, -45f, 0f); // 게임 카메라 방향
                var center = Vector3.up * 2f;
                camera.orthographicSize = 12f;
                Color[] pixels = null;
                for (var pass = 0; pass < 3; pass++) // 넓게 찍어 꽉 차게 맞춘다
                {
                    camera.transform.SetPositionAndRotation(center - rotation * Vector3.forward * 60f, rotation);
                    pixels = Shoot(preview);
                    int x0 = Cell, x1 = -1, y0 = Cell, y1 = -1;
                    for (var i = 0; i < pixels.Length; i++)
                    {
                        if (pixels[i].a < 0.1f) continue;
                        (x0, x1) = (Mathf.Min(x0, i % Cell), Mathf.Max(x1, i % Cell));
                        (y0, y1) = (Mathf.Min(y0, i / Cell), Mathf.Max(y1, i / Cell));
                    }
                    if (x1 < 0) throw new System.InvalidOperationException($"{prefab.name}: 찍힌 것이 없습니다.");
                    if (pass == 2) break;
                    var metre = camera.orthographicSize * 2f / Cell;
                    center += rotation * new Vector3((x0 + x1 + 1 - Cell) * 0.5f * metre, (y0 + y1 + 1 - Cell) * 0.5f * metre, 0f);
                    camera.orthographicSize *= Mathf.Max(x1 - x0, y1 - y0) / (Cell - 4f * Outline);
                }
                return AddOutline(pixels);
            }
            finally
            {
                Object.DestroyImmediate(go);
            }
        }

        /// <summary>정적 미리보기는 알파를 남기지 않아 검은 · 흰 바탕으로 두 번 찍어 투명도를 구한다.</summary>
        static Color[] Shoot(PreviewRenderUtility preview)
        {
            Color[] Take(Color back)
            {
                preview.camera.backgroundColor = back;
                preview.BeginStaticPreview(new Rect(0, 0, Cell, Cell));
                preview.camera.Render();
                var shot = preview.EndStaticPreview();
                var result = shot.GetPixels(0, 0, Cell, Cell);
                Object.DestroyImmediate(shot);
                return result;
            }
            var black = Take(Color.black);
            var white = Take(Color.white);
            for (var i = 0; i < black.Length; i++)
            {
                var a = Mathf.Clamp01(1f - (white[i].g - black[i].g));
                black[i] = a < 0.02f ? Color.clear : new Color(black[i].r / a, black[i].g / a, black[i].b / a, a);
            }
            return black;
        }

        /// <summary>작게 봐도 바탕과 갈라지게 흰 테두리.</summary>
        static Color32[] AddOutline(Color[] source)
        {
            var result = new Color32[source.Length];
            for (var y = 0; y < Cell; y++)
                for (var x = 0; x < Cell; x++)
                {
                    var c = source[y * Cell + x];
                    var edge = c.a;
                    for (var dy = -Outline; dy <= Outline; dy++)
                        for (var dx = -Outline; dx <= Outline; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx < 0 || ny < 0 || nx >= Cell || ny >= Cell) continue;
                            edge = Mathf.Max(edge, source[ny * Cell + nx].a * Mathf.Clamp01(Outline + 0.5f - Mathf.Sqrt(dx * dx + dy * dy)));
                        }
                    var color = Color.Lerp(Color.white, c, c.a);
                    color.a = edge;
                    result[y * Cell + x] = color;
                }
            return result;
        }
    }
}
