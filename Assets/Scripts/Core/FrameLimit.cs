using UnityEngine;

namespace APC.Core
{
    /// <summary>
    /// 목표 프레임 고르기 (M41-1, GDD 15.3). DEBUG 탭 [30] [60] [120]에서 고른 값을 PlayerPrefs에 둬 다음 실행에도 쓴다.
    /// 고른 적이 없으면 30 — 저사양에서 안정적으로 낼 수 있는 값 (2026-12-15 사용자: 기본 30, 60 · 120은 설정 창에서 고름). 전엔 성능 패널 · FPS 창이 120을 먼저 넣었다.
    /// </summary>
    public static class FrameLimit
    {
        const string Key = "APC.FrameLimit";
        public static readonly int[] Options = { 30, 60, 120 };

        public const int Default = 30;

        /// <summary>저장 값이 있으면 그것, 없으면 30을 목표 프레임으로. 절전 모드면 늘 30.</summary>
        public static void Apply() => Application.targetFrameRate = GameOptions.PowerSave ? Default : PlayerPrefs.GetInt(Key, Default);

        public static void Set(int fps)
        {
            PlayerPrefs.SetInt(Key, fps);
            PlayerPrefs.Save();
            Apply();
        }
    }
}
