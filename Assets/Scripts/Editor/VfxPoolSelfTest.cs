using APC.Vfx;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// VFX 풀 자가 점검 (2026-12-17): 숨겨진 임시 파티클로 보이기 조건 · 재사용(다시 만들지 않음) · 최대 수를 본다.
    /// 에디터에서는 파티클이 시뮬레이션되지 않으니 시간을 `VfxPool.Tick`에 직접 넣는다. 씬에 아무것도 남기지 않는다.
    /// </summary>
    static class VfxPoolSelfTest
    {
        [MenuItem("APC/VFX/VFX 풀 자가 점검")]
        static void Run()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("[VFX 풀] Play 중에는 점검하지 않습니다 — 에디터 시간(Tick에 직접 넣는 시각)과 섞임.");
                return;
            }
            var go = EditorUtility.CreateGameObjectWithHideFlags("VfxSelfTest", HideFlags.HideAndDontSave, typeof(ParticleSystem));
            var fx = go.GetComponent<ParticleSystem>();
            fx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = fx.main;
            main.loop = false;
            main.playOnAwake = false;
            var pool = new VfxPool(); // R14: 게임 풀과 따로 — 새 풀 하나로 점검 (원본은 정적 풀을 비우고 썼다)
            try
            {
                var fail = Check(pool, fx);
                if (fail == null) Debug.Log($"[VFX 풀] 자가 점검 통과 — 보이기 조건 · 재사용 · 최대 {VfxPool.MaxPerPrefab}개");
                else Debug.LogError($"[VFX 풀] 자가 점검 실패 — {fail}");
            }
            finally
            {
                pool.Dispose();
                Object.DestroyImmediate(go);
            }
        }

        static string Check(VfxPool pool, ParticleSystem fx)
        {
            var later = Time.time + 100f; // emitTime(1초)을 훨씬 넘긴 시각

            pool.CanShow = (_, showZoomedOut) => showZoomedOut; // 줌아웃 흉내: 큰 이펙트만
            if (pool.Play(fx, Vector3.zero, emitTime: 1f) || pool.Active != 0) return "줌아웃인데 작은 이펙트가 터짐";
            if (!pool.Play(fx, Vector3.zero, emitTime: 1f, showZoomedOut: true)) return "줌아웃인데 큰 이펙트가 안 터짐";
            pool.Tick(later);
            if (pool.Active != 0 || pool.Created != 1) return $"큰 이펙트 뒤 떠 있음 {pool.Active} · 만듦 {pool.Created}";
            pool.CanShow = null;

            for (var i = 0; i < 2; i++)
                if (!pool.Play(fx, Vector3.right * i, emitTime: 1f)) return $"{i + 1}번째 Play가 false";
            if (pool.Active != 2 || pool.Created != 2) return $"2개 터뜨렸는데 떠 있음 {pool.Active} · 만듦 {pool.Created}";

            pool.Tick(later);
            if (pool.Active != 0) return $"emitTime이 지났는데 {pool.Active}개가 풀로 안 돌아옴";

            for (var i = 0; i < VfxPool.MaxPerPrefab; i++)
                if (!pool.Play(fx, Vector3.zero, emitTime: 1f)) return $"최대 수 안({i + 1}번째)인데 false";
            if (pool.Created != VfxPool.MaxPerPrefab) return $"만든 수 {pool.Created} — 돌아온 2개를 다시 쓰지 않음 (기대 {VfxPool.MaxPerPrefab})";
            if (pool.Play(fx, Vector3.zero, emitTime: 1f) || pool.Capped != 1) return "최대 수를 넘었는데 터짐";

            pool.Tick(later);
            return pool.Active == 0 ? null : $"마지막 정리 뒤 {pool.Active}개 남음";
        }
    }
}
