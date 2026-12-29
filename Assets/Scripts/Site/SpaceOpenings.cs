using System;

namespace APC.Site
{
    /// <summary>잠긴 구역이 돈으로 열렸음을 알린다 (UI 문서 12) — 씬 서비스. 발판(`ExpansionPad`)이 알리고 화면(`UI.LockedAreaPopup`)이 알림창을 띄운다.</summary>
    public sealed class SpaceOpenings
    {
        /// <summary>인자 = 알림창에 쓸 문장.</summary>
        public event Action<string> Opened;

        public void Open(string message) => Opened?.Invoke(message);
    }
}
