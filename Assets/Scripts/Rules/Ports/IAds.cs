using System;

namespace APC.Rules
{
    /// <summary>보상형 광고 (R5-2). 구현은 `APC.Ads.AdService`.</summary>
    public interface IAds
    {
        bool IsShowing { get; }

        /// <summary>광고 재생 시작 · 끝 — 게임이 받아 팝업처럼 멈춘다.</summary>
        event Action ShowStarted;
        event Action ShowEnded;

        /// <summary>해당 일차에 긴급 구제 광고를 아직 쓰지 않았는지 (1일 1회).</summary>
        bool CanUseReliefToday(int day);
        void MarkReliefUsed(int day);

        void ShowRewarded(string placementId, Action onRewarded, Action<string> onFailed = null);
    }
}
