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

        void ShowRewarded(string placementId, Action onRewarded, Action<string> onFailed = null);
    }
}
