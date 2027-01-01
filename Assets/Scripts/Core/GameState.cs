namespace APC.Core
{
    /// <summary>
    /// 게임 진행 상태. 여러 조건이 겹치면 Popup &gt; Paused &gt; Cutscene &gt; Playing 순으로 정한다.
    /// </summary>
    public enum GameState
    {
        /// <summary>정상 진행. timeScale = 배속.</summary>
        Playing,

        /// <summary>연출 중. 시간은 흐르지만 플레이어 입력을 막는다 (`GameManager.BeginCutscene` ~ `EndCutscene`).</summary>
        Cutscene,

        /// <summary>일시정지. timeScale = 0.</summary>
        Paused,

        /// <summary>팝업이 열려 있음 — 이동 · 상호작용 막힘. 보통 timeScale = 0(하루 타이머도 멈춤, GDD 10.6), 컴퓨터 창 · 튜토리얼 강조는 시간이 흐른다 (`OpenPopup(stopTime: false)`, 2026-12-14).</summary>
        Popup,
    }
}
