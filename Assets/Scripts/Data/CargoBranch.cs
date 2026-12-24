namespace APC.Data
{
    /// <summary>상자가 나뉘는 분류기 (전체 맵): 메인 또는 냉동 · 온실 창고.
    /// R14: 설정(FullMapConfig)이 쓰므로 데이터 층으로 (원본은 APC.Logistics — 데이터 층이 게임 층을 참조했다).</summary>
    public enum CargoBranch
    {
        Main,
        Cold,
        Green,
    }
}
