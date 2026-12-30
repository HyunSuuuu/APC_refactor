using APC.Core;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using VContainer;

namespace APC.Visuals
{
    /// <summary>
    /// 실시간 그림자 (2026-12-24 사용자 — 구운 그림자는 움직이는 물체의 그림자가 멈춰 있어서, 옛 `BakedShadows`).
    /// 씬 방향광의 그림자를 바닥 높이의 판 하나(`APC/FloorShadow`)가 받는다. 물체는 언릿이라 바닥에만 그림자가 생긴다.
    /// 드리우는 것 = `Cast Shadows`가 켜져 있고 셰이더에 `ShadowCaster` 패스가 있는 렌더러. 벽(SiteWalls · 방 · 주차장)은 끈다.
    /// 저사양 등급 · 그림자 끔이면 빛과 판을 끈다 — 저사양은 대신 발밑 블롭(`BlobShadow`). SiteGrid가 붙이고 주입한다 (LateUpdate는 Ticker로).
    /// </summary>
    public sealed class SunShadows : MonoBehaviour, ILateUpdate
    {
        TickSlot tick;
        [Inject] void BindTicker(Ticker ticker) => tick.Bind(ticker, this);

        const float SunTilt = 38f;       // 빛 기울기 (수직에서 몇 도), 클수록 그림자가 길다 `임시`
        const float SunTurn = 89f;       // 셰이딩 빛 축에서 돌린 각도 — 화면 오른쪽(조금 아래)으로 눕힌다 `임시`
        const float FloorHeight = 0.13f; // 바닥 타일 윗면(0.117) 위
        const float PlaneSize = 1000f;
        const float DistanceMargin = 5f;

        Light sun;
        MeshRenderer floor;
        UniversalRenderPipelineAsset pipeline;
        float assetDistance;

        /// <summary>셰이딩 빛(`_APC_ShadeDir`)이 이 방향일 때 그림자 빛의 방향.</summary>
        public static Quaternion Rotation(Quaternion shade) => Quaternion.Euler(90f - SunTilt, shade.eulerAngles.y + SunTurn, 0f);

        void Start()
        {
            sun = RenderSettings.sun;
            pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            var material = Resources.Load<Material>("M_FloorShadow");
            if (sun == null || pipeline == null || material == null)
            {
                return;
            }
            assetDistance = pipeline.shadowDistance;
            var go = new GameObject("FloorShadow");
            go.transform.SetPositionAndRotation(new Vector3(0f, FloorHeight, 0f), Quaternion.Euler(90f, 0f, 0f));
            go.transform.localScale = new Vector3(PlaneSize, PlaneSize, 1f);
            go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            floor = go.AddComponent<MeshRenderer>();
            floor.sharedMaterial = material;
            floor.shadowCastingMode = ShadowCastingMode.Off;
            tick.Start(this);
        }

        void OnDisable() => tick.Stop(this);

        public void OnLateUpdate()
        {
            var on = !BlobShadow.Hidden && !GraphicsTier.Low;
            if (sun.enabled != on) sun.enabled = on;
            if (floor.enabled != on) floor.enabled = on;
            if (on) FitDistance(Camera.main);
        }

        /// <summary>그림자 거리를 화면에 보이는 바닥까지만 — 그림자 지도 한 장을 나눠 쓰므로 짧을수록 또렷하다.</summary>
        void FitDistance(Camera cam)
        {
            if (cam == null) return;
            var t = cam.transform;
            var down = Mathf.Max(-t.forward.y, 0.1f);
            var need = !cam.orthographic ? t.position.y / Mathf.Sin(Mathf.Max(5f, Mathf.Asin(down) * Mathf.Rad2Deg - cam.fieldOfView * 0.5f) * Mathf.Deg2Rad) + DistanceMargin // 원근: 화면 맨 위가 닿는 땅까지
                : t.position.y / down + cam.orthographicSize * Mathf.Sqrt(1f - down * down) / down + DistanceMargin;
            if (Mathf.Abs(pipeline.shadowDistance - need) > 0.5f) pipeline.shadowDistance = need;
        }

        void OnDestroy()
        {
            if (floor != null) Destroy(floor.gameObject);
            if (assetDistance > 0f) pipeline.shadowDistance = assetDistance; // 에디터에서 렌더 에셋 값이 남지 않게
        }
    }
}
