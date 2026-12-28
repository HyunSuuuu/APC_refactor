namespace APC.Core
{
    /// <summary>
    /// 공용 알림창 (N1-1, GDD 11.3): 센터 확장 · 새로운 공간 개방처럼 큰 소식. 게임 층이 UI를 모르게 하는 포트 — 구현 = `UI.CenterDialogs`.
    /// 새 물류센터(`NewGame`)에만 있다. 다른 씬은 null.
    /// </summary>
    public interface INotices
    {
        /// <summary>알림 · 확인창이 떠 있거나 차례를 기다리는가.</summary>
        bool IsOpen { get; }

        /// <summary>한 개씩 차례로 띄운다. 닫을 때까지 이동 · 상호작용만 막힌다 (시간은 흐름).</summary>
        void Show(string title, string body);
    }
}
