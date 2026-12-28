using System.IO;
using APC.Data;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 오브젝트 카드 아이콘 굽기 (M31-4, 2026-11-30): `ObjectCatalog`의 프리팹마다 비스듬히 위에서 찍어
    /// `Assets/Art/Icons/Objects/{id}.png`(스프라이트, 바탕 = 카드 크림색)로 저장하고 목록의 `icon`에 넣는다. 아트 아이콘이 나오면 교체.
    /// 메뉴: APC > Objects > Bake Icons.
    /// </summary>
    public static class ObjectIconBaker
    {
        const string Folder = "Assets/Art/Icons/Objects";
        const int Size = 256;

        [MenuItem("APC/Objects/Bake Icons")]
        public static void BakeAll() => Bake("Assets/Data/ObjectCatalog.asset", Folder, _ => true);

        /// <summary>새 물류센터 (N1-5): 건물 표에 있는 것만 — 꾸미기 · 사무실 가구는 옛 목록과 같은 그림을 쓴다.</summary>
        [MenuItem("APC/Objects/Bake Center Icons")]
        public static void BakeCenter()
        {
            var center = AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/Data/Castle/GameDatabase_Castle.asset").Center;
            Bake("Assets/Data/Castle/ObjectCatalog_Castle.asset", Folder + "/Center", d => center.Buildings.TryGet(d.id, out _));
        }

        static void Bake(string catalogPath, string folder, System.Predicate<ObjectDefinition> match)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<ObjectCatalog>(catalogPath);
            if (catalog == null)
            {
                Debug.LogError($"[ObjectIconBaker] {catalogPath}이 없습니다.");
                return;
            }
            Directory.CreateDirectory(folder);
            var baked = 0;
            var preview = new PreviewRenderUtility();
            try
            {
                preview.camera.fieldOfView = 25f;
                preview.camera.clearFlags = CameraClearFlags.SolidColor;
                // shortcut: 정적 미리보기는 알파를 남기지 않아 투명 대신 카드 바탕색(ObjectShopPanel 카드 크림)으로 찍는다 — 카드 색을 바꾸면 다시 굽기
                preview.camera.backgroundColor = new Color(1f, 0.98f, 0.93f, 1f);
                preview.camera.nearClipPlane = 0.1f;
                preview.camera.farClipPlane = 100f;
                preview.lights[0].intensity = 1.2f;
                preview.lights[0].transform.rotation = Quaternion.Euler(50f, -30f, 0f);
                preview.lights[1].intensity = 0.6f;
                preview.ambientColor = new Color(0.45f, 0.45f, 0.45f);

                foreach (var definition in catalog.Objects)
                {
                    if (definition.prefab == null || !match(definition)) continue;
                    var path = $"{folder}/{definition.id}.png";
                    File.WriteAllBytes(path, Render(preview, definition).EncodeToPNG());
                    AssetDatabase.ImportAsset(path);
                    var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                    importer.textureType = TextureImporterType.Sprite;
                    importer.alphaIsTransparency = true;
                    importer.mipmapEnabled = false;
                    importer.SaveAndReimport();
                    definition.icon = AssetDatabase.LoadAssetAtPath<Sprite>(path);
                    baked++;
                }
            }
            finally
            {
                preview.Cleanup();
            }
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            Debug.Log($"[ObjectIconBaker] 아이콘 {baked}개를 {folder}에 구웠습니다.");
        }

        static Texture2D Render(PreviewRenderUtility preview, ObjectDefinition definition)
        {
            var go = preview.InstantiatePrefabInScene(definition.prefab);
            if (definition.mount != WallMount.None)
                foreach (var renderer in go.GetComponentsInChildren<MeshRenderer>()) renderer.enabled = true; // 게이트: 실행 중에만 보이는 하차 팔레트까지
            // 수량 글자는 빼고 모델만 (팔레트는 존 바닥 메시 `Box_Interaction`이 곧 모양이라 남김)
            foreach (var text in go.GetComponentsInChildren<TMPro.TMP_Text>(true)) text.gameObject.SetActive(false);
            var bounds = new Bounds(go.transform.position, Vector3.zero);
            var any = false;
            foreach (var renderer in go.GetComponentsInChildren<Renderer>())
            {
                if (renderer is ParticleSystemRenderer) continue;
                if (!any) bounds = renderer.bounds;
                else bounds.Encapsulate(renderer.bounds);
                any = true;
            }
            var radius = Mathf.Max(0.5f, bounds.extents.magnitude);
            var rotation = Quaternion.Euler(35f, -35f, 0f);
            var distance = radius / Mathf.Sin(preview.camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            preview.camera.transform.SetPositionAndRotation(bounds.center - rotation * Vector3.forward * distance, rotation);

            preview.BeginStaticPreview(new Rect(0, 0, Size, Size));
            preview.camera.Render();
            var texture = preview.EndStaticPreview();
            Object.DestroyImmediate(go);
            if (definition.company != null && ByColor(definition.prefab)) Dot(texture, definition.company.Items[0].TapeColor);
            return texture;
        }

        /// <summary>색마다 하나씩인 것 = 선반 · 상차 게이트. 기차역 · 정차 지점도 `company`가 있지만 색과 상관없다.</summary>
        static bool ByColor(GameObject prefab) => prefab.GetComponentInChildren<Logistics.Shelf>(true) != null || prefab.GetComponentInChildren<Logistics.OutboundBay>(true) != null;

        /// <summary>색마다 하나씩인 것은 모형이 똑같다 — 오른쪽 아래에 받는 색 점.</summary>
        static void Dot(Texture2D texture, Color color)
        {
            const int radius = 30, rim = 5, margin = 8;
            var rimColor = new Color(0.33f, 0.22f, 0.11f);
            var center = new Vector2(texture.width - margin - radius, margin + radius);
            for (var y = 0; y < margin + radius * 2 + 1; y++)
                for (var x = texture.width - margin - radius * 2 - 1; x < texture.width; x++)
                {
                    var far = Vector2.Distance(new Vector2(x, y), center);
                    if (far > radius) continue;
                    texture.SetPixel(x, y, far > radius - rim ? rimColor : color);
                }
            texture.Apply();
        }
    }
}
