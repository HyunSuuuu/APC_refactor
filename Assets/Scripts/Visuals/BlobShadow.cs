using UnityEngine;

namespace APC.Visuals
{
    /// <summary>
    /// 캐릭터 발밑 원형 그림자 (2026-11-26). **바뀜** (2026-12-24): 저사양 등급에서만 보인다 — 보통 등급은 실시간 그림자(SunShadows). 플레이어 · 알바 · 트럭에 자식 표시(눕힌 1 × 1 쿼드 자리)를 붙인다.
    /// 그리기는 DecalBatch가 모든 그림자를 메시 하나로 (재질 `Resources/M_BlobShadow`, 셰이더 `APC/BlobShadow`). **바뀜** (최적화 2차 D3, 2026-12-05): 예전엔 그림자마다 쿼드 렌더러 = 드로 하나.
    /// </summary>
    public static class BlobShadow
    {
        const string ChildName = "BlobShadow";
        const float Lift = 0.14f; // 발 위치(y 0)보다 바닥 타일 윗면(0.117)이 높다 — 그 위로

        /// <summary>그림자를 모두 끈다 — 설정 창 · 디버그 토글 (2026-11-30). 실시간 그림자(SunShadows)와 블롭이 매 프레임 읽는다. 기본 켬 (2026-12-23).</summary>
        public static bool Hidden { get; private set; }

        public static void SetHidden(bool hidden) => Hidden = hidden;

        /// <summary>그림자를 붙이거나(이미 있으면) 지름(m)만 바꾼다.</summary>
        public static void Attach(GameObject target, float diameter) => Attach(target, ChildName, new Vector2(diameter, diameter), Vector3.zero);

        /// <summary>
        /// 이름이 다른 그림자를 붙인다 (2026-11-27 — 플레이어 도구 롤테이너 · 구루마). size = 가로(x) · 세로(z) 지름(m) = 타원,
        /// localCenter = 대상 로컬 위치(x · z만 씀). 이미 있으면 크기 · 위치만 바꾼다.
        /// </summary>
        public static Transform Attach(GameObject target, string childName, Vector2 size, Vector3 localCenter)
        {
            var shadow = target.transform.Find(childName);
            if (shadow == null)
            {
                shadow = new GameObject(childName) { layer = target.layer }.transform;
                shadow.SetParent(target.transform, false);
                shadow.localRotation = Quaternion.Euler(90f, 0f, 0f); // 쿼드(XY)를 바닥(XZ)에 눕힘
                DecalBatch.AddBlob(shadow);
            }
            shadow.localPosition = new Vector3(localCenter.x, Lift, localCenter.z);
            shadow.localScale = new Vector3(size.x, size.y, 1f); // 눕힌 쿼드: 로컬 x = 가로, y = 세로(z)
            return shadow;
        }
    }
}
