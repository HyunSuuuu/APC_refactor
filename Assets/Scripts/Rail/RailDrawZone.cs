using APC.Interaction;
using APC.Visuals;
using UnityEngine;
using VContainer;

namespace APC.Rail
{
    /// <summary>기차역 랜드마크 앞 [레일 그리기] 자리: 플레이어가 서서 게이지를 채우면 그리기 화면이 열린다 (`ContractPC`와 같은 방식).
    /// R14: 화면은 UI 층이라 포트 `IRailDrawing`으로 연다 (원본 `RailPlacer.Instance`).</summary>
    public sealed class RailDrawZone : GaugeZone
    {
        [Inject] IRailDrawing drawing;
        [Inject] APC.Data.GameDatabase database;

        void Start()
        {
            var mark = FloorMarks.Create(transform, database.Logistics.BeltOverlayMaterial, true);
            mark.Add(new Rect(-Size * 0.5f, Size), new Color(1f, 1f, 1f, 0.8f), 0.2f);
            mark.Apply();
            if (GetComponentInChildren<TMPro.TMP_Text>() is { } label) StorageGauge.Swap(label, StorageGauge.Icon.Rail, 1.6f);
        }

        protected override bool CanProgress(Interactor who) => !who.RestrictToTarget && drawing != null;

        protected override void OnCompleted(Interactor who) => drawing.Begin();

        protected override void OnExit(Interactor who) => ResetGauge();
    }
}
