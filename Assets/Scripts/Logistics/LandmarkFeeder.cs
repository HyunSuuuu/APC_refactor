using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

namespace APC.Logistics
{
    /// <summary>
    /// 랜드마크 뽑기 기계 (M57-11, GDD 4.5): 볼풀(`pool`, Scan 더미)에 던져 넣은 캡슐을 일정 간격으로 1개씩 꺼내
    /// 미끄럼틀 경로를 따라 까는 구역 더미(`buffer`, 분류 작업대 Buffer)로 보낸다. `TakeTop` → `ReceiveFromBelt`.
    /// shortcut: 색별 미끄럼틀 줄 없이 까는 구역 더미 하나로 바로 보냄(색은 까는 구역에서 정함) — 색 줄 연출이 필요하면 색마다 경로를 나눌 것
    /// </summary>
    public sealed class LandmarkFeeder : MonoBehaviour
    {
        [SerializeField, Tooltip("볼풀 더미 (Scan)")] SharedStorage pool;
        [SerializeField, Tooltip("까는 구역 더미 (분류 작업대 Buffer)")] SharedStorage buffer;
        [SerializeField, Tooltip("미끄럼틀 경로 점 (볼풀 → 까는 구역 순서). 끝점 = buffer 위치")] Transform[] path;
        [SerializeField, Min(0.1f), Tooltip("1개 보내는 간격 (초) `임시`")] float interval = 1f;
        [SerializeField, Min(0.1f), Tooltip("미끄럼틀 타는 시간 (초) `임시`")] float travelSeconds = 1.5f;

        readonly List<Vector3> points = new();
        float timer;
        int inFlight; // 미끄럼틀 위 — 까는 구역 빈자리에서 뺀다

        void Update()
        {
            timer += Time.deltaTime;
            if (timer < interval || pool == null || buffer == null) return;
            timer = 0f;
            if (buffer.BeltRoom - inFlight <= 0) return;
            var cargo = pool.TakeTop();
            if (cargo == null) return;

            inFlight++;
            points.Clear();
            if (path != null) foreach (var p in path) if (p != null) points.Add(p.position);
            points.Add(buffer.transform.position + Vector3.up * 0.5f);
            cargo.transform.SetParent(null, true);
            cargo.transform.DOKill();
            cargo.transform.DOPath(points.ToArray(), travelSeconds, PathType.CatmullRom).SetEase(Ease.InQuad).OnComplete(() =>
            {
                inFlight--;
                buffer.ReceiveFromBelt(cargo);
            });
        }
    }
}
