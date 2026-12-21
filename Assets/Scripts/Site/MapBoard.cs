using APC.Core;
using APC.Interaction;
using UnityEngine;
using VContainer;

namespace APC.Site
{
    /// <summary>
    /// 사장실 뒷벽 지도 (M56-3, 레벨디자인_v2 — 다음 센터로 가는 입구). 최대 레벨에서 번 돈이 조건에 닿으면 열린다.
    /// 다음 센터 규칙(비용 · 가져가는 것 · 크기)은 기획 미정이라 열려도 '준비 중' 알림만 (GDD 18장 106 ①).
    /// 잠긴 동안 판은 회색, 열리면 원래 색. 앞에 서서 게이지가 차면 알림.
    /// </summary>
    public sealed class MapBoard : GaugeZone
    {
        [Inject] APC.Core.LevelProgress levelProgress; // R2-5
        [Inject] APC.Core.Toasts toasts; // R5-2: 옛 정적 UI.ToastQueue
        [SerializeField, Min(0), Tooltip("열리는 누적 번 돈 (₩, 최대 레벨에서) `임시` — 엑셀 '레벨' 탭 지도 줄")] int earnedRequired = 573000;
        [SerializeField, Tooltip("잠긴 동안 회색으로 칠할 판")] Renderer board;
        [SerializeField] Color lockedColor = new(0.55f, 0.55f, 0.55f, 1f);

        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        bool? shownOpen;

        public bool IsOpen
        {
            get
            {
                var level = levelProgress;
                return level.IsMax && level.TotalXp >= earnedRequired;
            }
        }

        void Update()
        {
            var open = IsOpen;
            if (shownOpen == open || board == null) return;
            shownOpen = open;
            var block = new MaterialPropertyBlock();
            board.GetPropertyBlock(block);
            if (open) block.Clear();
            else block.SetColor(BaseColorId, lockedColor);
            board.SetPropertyBlock(block);
        }

        protected override void OnCompleted(Interactor who)
        {
            toasts.Show(APC.Core.ToastKind.Info, IsOpen
                ? "다음 센터는 준비 중이에요"
                : $"Lv.{levelProgress.MaxLevel}에서 ₩{earnedRequired:N0}을 벌면 열려요");
        }

        protected override void OnExit(Interactor who) => ResetGauge();
    }
}
