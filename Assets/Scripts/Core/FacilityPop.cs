using DG.Tweening;
using UnityEngine;

namespace APC.Core
{
    /// <summary>시설 생성 팝 연출 (체크리스트 M3-6). 선반 · 구매한 시설 · 확장 칸이 같이 쓴다.</summary>
    public static class FacilityPop
    {
        public static Tween Play(Transform target, float duration) // R2-5: 길이(LogisticsConfig.FacilityPopDuration)를 인자로
        {
            target.DOKill();
            // 크기 0에서 MeshCollider가 켜지면(방 모서리 막기 — 배치 때 SiteWalls가 켬) PhysX가 메시를 못 구워 에러 · Error Pause (2026-12-11 사용자) — 팝 동안 끈다
            var colliders = new System.Collections.Generic.List<MeshCollider>();
            foreach (var c in target.GetComponentsInChildren<MeshCollider>(true))
                if (c.enabled) { c.enabled = false; colliders.Add(c); }
            target.localScale = Vector3.zero;
            return target.DOScale(1f, duration).SetEase(Ease.OutBack, 2.2f).SetLink(target.gameObject)
                .OnKill(() => { foreach (var c in colliders) if (c != null) c.enabled = true; });
        }
    }
}
