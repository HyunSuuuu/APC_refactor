using UnityEngine;

namespace APC.Data
{
    /// <summary>비용 · 보상 · 하루 길이 (GDD 7.4, 7.5, 8.1, 8.2). 출고 단가는 회사(CompanyDefinition)에, 알바 비용은 StaffRules에 있다.</summary>
    [CreateAssetMenu(menuName = "APC/Data/Economy Config", fileName = "EconomyConfig")]
    public sealed class EconomyConfig : ScriptableObject
    {
        [Header("시작")]
        [SerializeField, Min(0), Tooltip("시작 보유 재화 (GDD 8.1)")] int startingCash;

        [Header("구매 패드")]
        [SerializeField, Min(0.1f), Tooltip("금액과 관계없이 전액이 들어가는 시간 (초)")] float padFillDuration = 1.5f;

        [Header("강화 — 단계별 비용")]
        [SerializeField, Tooltip("선반 1개 2 · 3 · 4단계 비용 (M56-10 레벨디자인 v2 ₩200 · 700 · 2,000). 단계 = 이 배열 길이 + 1")] int[] shelfStageCosts = { 200, 700, 2000 };

        [Header("현금 더미 (GDD 7.5)")]
        [SerializeField, Min(1), Tooltip("지폐 다발 1개의 금액. 나머지는 마지막 다발에 포함 (52원 = 6개)")] int cashPerBundle = 10;
        [SerializeField, Min(1), Tooltip("현금 존에 보이는 다발 최대 수 (넘으면 +금액 숫자)")] int cashMaxVisibleBundles = 40;
        [SerializeField, Min(0.1f), Tooltip("바닥에 떨어진 돈 · 황금 트럭 금 더미를 줍는 반경 (m, 멈출 필요 없음)")] float cashPickupRadius = 1.5f;
        [SerializeField, Min(0.01f), Tooltip("다발이 하나씩 빨려 들어가는 간격 (초)")] float cashAbsorbInterval = 0.05f;
        [SerializeField, Min(0.05f), Tooltip("다발 하나가 플레이어에게 날아가는 시간 (초)")] float cashFlyDuration = 0.3f;

        [Header("하루 (GDD 8.2)")]
        [SerializeField, Min(30f), Tooltip("하루 길이 (초) — 지나면 영수증")] float dayLengthSeconds = 540f;

        [Header("오프라인 수익 (GDD 16 백로그 — 저장이 없는 지금은 꺼져 있다)")]
        [SerializeField, Min(0f), Tooltip("최대로 쌓이는 오프라인 시간 (시간) `임시`")] float offlineMaxHours = 5f;
        [SerializeField, Min(0f), Tooltip("이보다 짧게 꺼두면 지급하지 않는다 (초) `임시`")] float offlineMinSeconds = 60f;
        [SerializeField, Min(0), Tooltip("지금 안 씀 (옛: 알바 스탯 1포인트가 하루에 버는 돈 — 오프라인 계산용)")] int offlineIncomePerStat = 10;

        public int StartingCash => startingCash;

        public float PadFillDuration => padFillDuration;
        public int[] ShelfStageCosts => shelfStageCosts;
        public int CashPerBundle => cashPerBundle;
        public int CashMaxVisibleBundles => cashMaxVisibleBundles;
        public float CashPickupRadius => cashPickupRadius;
        public float CashAbsorbInterval => cashAbsorbInterval;
        public float CashFlyDuration => cashFlyDuration;
        public float DayLengthSeconds => dayLengthSeconds;
        public float OfflineMaxHours => offlineMaxHours;
        public float OfflineMinSeconds => offlineMinSeconds;
        public int OfflineIncomePerStat => offlineIncomePerStat;
    }
}
