using System.Collections.Generic;
using TMPro;
using UnityEngine;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 방 이름 매달린 안내판 (2026-12-11 사용자, 시안 02 '천장 매달린 안내판'): 방 가운데 위, 천장에 와이어로 매달린 3D 판.
    /// 세워진 판(빌보드 아님) — 앞면이 문 쪽(Walls 로컬 −z), 시점을 돌려도 판은 안 돌고 뒷면에 같은 내용(Back)이 있어 읽힌다. 판은 와이어 끝(위 가운데)을 축으로 살짝 흔들리고,
    /// 플레이어가 방 안에 들어오면 반투명해진다 (그동안만 재질을 반투명 복사본으로 — 평소엔 공용 불투명 재질).
    /// 빌더 = `RoomSignBuilder` (OfficeWalls가 방을 세울 때 · 메뉴 `APC/UI/Build Room Signs`).
    /// </summary>
    public sealed class RoomSign : MonoBehaviour
    {
        [Inject] APC.Core.Registry<APC.Logistics.CashCollector> cashCollectors; // R3-1
        [Inject] APC.UI.ObjectPlacer objectPlacer; // R2-5
        [SerializeField, Tooltip("흔들리는 판 (피벗 = 위 가운데)")] Transform board;
        [SerializeField, Tooltip("방 반 크기 (m, 모듈 로컬) — 이 안이면 방 안")] float roomHalf = 4.65f;
        [SerializeField, Range(0f, 1f), Tooltip("방 안일 때 투명도 `임시`")] float insideAlpha = 0.15f;
        [SerializeField, Min(0.01f), Tooltip("투명해지는 · 돌아오는 시간 (초) `임시`")] float fadeSeconds = 0.25f;
        [SerializeField, Tooltip("흔들림 각도 (도) `임시`")] float swingDegrees = 1.2f;
        [SerializeField, Min(0.1f), Tooltip("흔들림 한 번 (초) `임시`")] float swingPeriod = 3.6f;


        static readonly int BaseColor = Shader.PropertyToID("_BaseColor");
        static readonly int SrcBlend = Shader.PropertyToID("_SrcBlend");
        static readonly int DstBlend = Shader.PropertyToID("_DstBlend");

        Transform module;
        float phase;
        float alpha = 1f;
        bool hidden;
        MeshRenderer[] meshes;
        Material[] opaque;   // 공용 재질 (되돌릴 때)
        Material[] faded;    // 반투명 복사본 (처음 흐려질 때 만듦)
        readonly List<Color> fadedBase = new();

        void Awake()
        {
            phase = Random.value * swingPeriod; // 방마다 흔들림이 어긋나게
            meshes = GetComponentsInChildren<MeshRenderer>(true);
            meshes = System.Array.FindAll(meshes, r => r.GetComponent<TMP_Text>() == null);
            opaque = System.Array.ConvertAll(meshes, r => r.sharedMaterial);
        }

        void Start()
        {
            // 앞면(로컬 −z)이 문 쪽 — 문은 Walls 로컬 −z 가운데 (OfficeWalls). 모듈을 돌려도 문과 같은 방향 (2026-12-13 사용자)
            var walls = transform.parent != null ? transform.parent.Find("Walls") : null;
            if (walls != null) transform.rotation = Quaternion.Euler(0f, walls.eulerAngles.y, 0f);
        }

        // 오브젝트 배치 화면 동안 판을 숨긴다 — 화면을 가리지 않게 (2026-12-13 사용자). 자기 자신은 켜 둬야 LateUpdate가 돈다
        void SetShown(bool show)
        {
            for (var i = 0; i < transform.childCount; i++) transform.GetChild(i).gameObject.SetActive(show);
        }

        void OnDestroy()
        {
            if (faded == null) return;
            foreach (var m in faded) Destroy(m);
        }

        void LateUpdate()
        {
            var placing = objectPlacer != null && objectPlacer.IsActive;
            if (placing != hidden) SetShown(!(hidden = placing));
            if (hidden) return;

            if (board != null)
                board.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin((Time.time + phase) * Mathf.PI * 2f / swingPeriod) * swingDegrees);

            var target = PlayerInside() ? insideAlpha : 1f;
            if (Mathf.Approximately(alpha, target)) return;
            alpha = Mathf.MoveTowards(alpha, target, Time.deltaTime / fadeSeconds);
            ApplyAlpha();
        }

        void ApplyAlpha()
        {
            var solid = alpha >= 0.999f;
            if (!solid && faded == null) MakeFaded();
            for (var i = 0; i < meshes.Length; i++)
            {
                if (meshes[i] == null) continue;
                if (solid) { meshes[i].sharedMaterial = opaque[i]; continue; }
                var c = fadedBase[i];
                c.a *= alpha;
                faded[i].SetColor(BaseColor, c);
                meshes[i].sharedMaterial = faded[i];
            }
            foreach (var t in GetComponentsInChildren<TMP_Text>()) t.alpha = alpha;
            foreach (var s in GetComponentsInChildren<SpriteRenderer>()) // 방 아이콘
            {
                var c = s.color;
                c.a = alpha;
                s.color = c;
            }
        }

        void MakeFaded()
        {
            faded = new Material[meshes.Length];
            fadedBase.Clear();
            for (var i = 0; i < meshes.Length; i++)
            {
                var m = new Material(opaque[i]);
                m.SetFloat(SrcBlend, (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                m.SetFloat(DstBlend, (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                m.SetOverrideTag("RenderType", "Transparent");
                m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent; // ZWrite는 켠 채 — 판 조각끼리 앞뒤가 뒤집히지 않게
                faded[i] = m;
                fadedBase.Add(opaque[i].GetColor(BaseColor));
            }
        }

        bool PlayerInside()
        {
            if (cashCollectors.Count == 0) return false;
            if (module == null)
            {
                var m = GetComponentInParent<Site.SiteModule>();
                module = m != null ? m.transform : transform.parent;
            }
            // 판 자리 기준 — 3 × 1 사무실(M52-2)은 방마다 판이 가운데에서 ±12m
            var local = module.InverseTransformPoint(cashCollectors[0].transform.position) - module.InverseTransformPoint(transform.position);
            return Mathf.Abs(local.x) <= roomHalf && Mathf.Abs(local.z) <= roomHalf;
        }
    }
}
