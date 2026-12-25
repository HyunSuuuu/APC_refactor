using APC.Data;

namespace APC.Logistics
{
    /// <summary>
    /// 상자 1개의 데이터 (R9-1). 쌓여 있는 상자(더미 · 선반)는 이것만 남고 그림은 `CargoRenderer`가 한꺼번에 그린다.
    /// 들고 있는 · 날아가는 상자만 `Cargo` GameObject가 이 값을 들고 다닌다 — 판단 코드(받을 수 있나 · 줄 수 있나)는 이것을 본다.
    /// </summary>
    public struct CargoInfo
    {
        public ItemDefinition Item;
        public CargoState State;

        /// <summary>마지막으로 꺼낸 곳 (받는 쪽이 판단, GDD 7.2).</summary>
        public CargoOrigin Origin;

        /// <summary>분류 전 상자 (GDD 7.3). 색(Item)은 하차 때 정해져 있다 (M45-2).</summary>
        public bool Unsorted;

        /// <summary>트럭에서 꺼낸 화물이 가야 할 하차 팔레트 (GDD 7.2). 그 밖에는 null.</summary>
        public SharedStorage Home;

        /// <summary>더미 · 선반에 착지하는 게임 시각. 벨트는 착지 후 잠깐 지난 상자만 가져간다 (GDD 7.7).</summary>
        public float LandedAt;

        /// <summary>마지막으로 꺼낸 더미 · 선반. 플레이어가 같은 곳에 되돌려 놓을 수 있다 (2026-12-02).</summary>
        public UnityEngine.Object TakenFrom;

        /// <summary>어느 분류기에서 나뉘나 (전체 맵, R14 원본 Cargo.Branch).</summary>
        public CargoBranch Branch;

        /// <summary>냉동 · 온실 창고를 거쳤다 — 상차 때 값을 더 받는다 (`FullMapConfig.AnnexBonus`).</summary>
        public bool Premium;

        /// <summary>방금 기차에서 내린 상자 — 다음 자리에 놓일 때까지 다시 태우지 않는다 (전체 맵).</summary>
        public bool RodeTrain;

        /// <summary>기차에 실을 때 정한 내릴 구역 (`RailStation.District`, 0 = 없음). 놓이면 지운다.</summary>
        public int District;

        /// <summary>작업대에서 만들어진 게임 시각 (0 = 만든 것이 아님) — 갓 만든 보너스 (IdeaProposal 추가안).</summary>
        public float MadeAt;
    }
}
