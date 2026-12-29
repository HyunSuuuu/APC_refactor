using System;
using APC.Visuals;
using UnityEngine;

namespace APC.Lab
{
    /// <summary>
    /// 비교 씬 `ShaderCompare` 전용: Play 동안만 게임 재질을 파스텔 재질(`Materials/…/MP_○○`)과 같게 만든다.
    /// 트럭 · 알바 · 상자처럼 실행 중에 생기는 것과 그 사본 재질(색칠 · 벽 구멍 · 합치기)까지 한 번에 바뀌도록, 물체가 아니라 재질 에셋을 메모리에서만 바꾸고 끝나면 되돌린다.
    /// 끈 채로 Play하면 실행 중에 생기는 것은 원래 모습이다. 다른 씬에는 두지 않는다.
    /// </summary>
    [DefaultExecutionOrder(-32000)] // 다른 스크립트가 재질을 복사하기 전에
    public sealed class PastelTheme : MonoBehaviour
    {
        [Serializable]
        public struct Pair
        {
            public Material original, pastel;
        }

        [Serializable]
        public struct Plant
        {
            public Renderer renderer; // 프리팹 안 렌더러
            public Material pastel;
        }

        [SerializeField, Tooltip("게임 재질 → 똑같이 만들 파스텔 재질")] Pair[] pairs = Array.Empty<Pair>();
        [SerializeField, Tooltip("소품과 재질을 같이 쓰는 나무 · 꽃 프리팹 — 이것만 바람에 흔들리는 재질로 갈아 끼운다")] Plant[] plants = Array.Empty<Plant>();
        [SerializeField, Tooltip("기존 바닥 그림자 판 — 파스텔 바닥이 그림자를 직접 받으므로 그리지 않는다")] Material shadowPlate;

        const string PlatePass = "SRPDefaultUnlit"; // LightMode를 안 적은 패스의 이름

        Material[] plantMaterials;

        void OnEnable()
        {
            // shortcut: 파스텔 캐릭터 셰이더에는 본 베이킹(_BONE_SKIN) 정점 계산이 없어 이 씬의 알바는 Animator로 움직인다. 게임에 넣거나 알바 많은 성능을 비교하려면 셰이더에 넣는다
            BoneSkin.Enabled = false;
            Backup();
            foreach (var p in pairs)
            {
                p.original.shader = p.pastel.shader;
                p.original.CopyPropertiesFromMaterial(p.pastel);
            }
            plantMaterials = Array.ConvertAll(plants, p => p.renderer.sharedMaterial);
            foreach (var p in plants) p.renderer.sharedMaterial = p.pastel;
            if (shadowPlate != null) shadowPlate.SetShaderPassEnabled(PlatePass, false);
            KeepFiles();
        }

        void OnDisable()
        {
            for (var i = 0; i < plants.Length; i++) plants[i].renderer.sharedMaterial = plantMaterials[i];
            if (shadowPlate != null) shadowPlate.SetShaderPassEnabled(PlatePass, true);
            Restore();
            KeepFiles();
            BoneSkin.Enabled = true;
        }

#if UNITY_EDITOR
        string[] files;
        Material[] values;

        // 부모가 있는 재질(Material Variant)은 셰이더를 바꿀 수 없어 Play 동안만 떼어 둔다. 부모 연결까지 되돌리려고 통째로 적어 둔다
        void Backup()
        {
            files = Array.ConvertAll(pairs, p => UnityEditor.EditorJsonUtility.ToJson(p.original));
            values = Array.ConvertAll(pairs, p => new Material(p.original));
            foreach (var p in pairs) p.original.parent = null;
        }

        void Restore()
        {
            for (var i = 0; i < pairs.Length; i++)
            {
                // 파일에 안 적힌 속성(셰이더 기본값)은 files로 안 돌아와 파스텔 값이 남는다 → 보이는 값부터 되돌린다
                pairs[i].original.shader = values[i].shader;
                pairs[i].original.CopyPropertiesFromMaterial(values[i]);
                Destroy(values[i]);
            }
            for (var i = 0; i < pairs.Length; i++) UnityEditor.EditorJsonUtility.FromJsonOverwrite(files[i], pairs[i].original);
        }

        // Play 중에 프로젝트를 저장해도 바뀐 재질 · 프리팹이 에셋 파일에 적히지 않게
        void KeepFiles()
        {
            foreach (var p in pairs) UnityEditor.EditorUtility.ClearDirty(p.original);
            foreach (var p in plants) UnityEditor.EditorUtility.ClearDirty(p.renderer);
            if (shadowPlate != null) UnityEditor.EditorUtility.ClearDirty(shadowPlate);
        }
#else
        // shortcut: 빌드에서는 되돌리지 않는다(앱을 끄면 사라진다). 한 빌드에서 원래 씬과 오가려면 여기서도 되돌려야 한다
        void Backup() { }
        void Restore() { }
        void KeepFiles() { }
#endif
    }
}
