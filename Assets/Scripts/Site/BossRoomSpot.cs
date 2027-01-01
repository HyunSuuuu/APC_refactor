using APC.Interaction;

namespace APC.Site
{
    /// <summary>
    /// 사장실 안 자리 (`Center_Office` 프리팹). 하는 일은 없다 — 배치 검사(`UI.ObjectRoutes`)가 '플레이어가 걸어 들어갈 수 있나'를 이 자리로 봐서 문을 건물로 막지 못한다.
    /// 들어가면 `UI.BossRoomView`가 사장실 화면을 연다.
    /// </summary>
    public sealed class BossRoomSpot : InteractionZone
    {
        public override void Tick(Interactor who, float deltaTime) { }
    }
}
