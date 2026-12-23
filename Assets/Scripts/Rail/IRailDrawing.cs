namespace APC.Rail
{
    /// <summary>레일 그리기 화면 열기 (R14 — 원본은 게임 코드가 `UI.RailPlacer.Instance`를 불렀다). 구현 = `UI.RailPlacer`, 전체 맵 씬에만.</summary>
    public interface IRailDrawing
    {
        void Begin();
    }
}
