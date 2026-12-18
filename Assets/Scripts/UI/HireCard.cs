using APC.Data;
using APC.Staff;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 고용 탭 후보 카드 1장 (GDD 11.1): 이동 속도 · 적재량 · 고용금 · 시급. 도장을 찍으면 고용한다 (HirePanel.TryHire).
    /// 모양은 가로 이력서 (UI 샘플 ClipboardScene, 2026-11-19): 직무 색 아바타 · 스탯 게이지 2개 · 고용금 · 상태(도장 대기중 / 채용 확정).
    /// 고용되면 `[ 고용 ]` 도장 자국 + 회색 필터, 고용할 수 없으면 흔들리며 사유 (StampCard). 지갑 돈이 모자라면 카드 바탕이 회색.
    /// </summary>
    public sealed class HireCard : StampCard
    {
        [Inject] APC.Data.GameDatabase database; // R2-5
        [SerializeField] TMP_Text titleLabel;
        [SerializeField] TMP_Text speedLabel;
        [SerializeField] TMP_Text carryLabel;
        [SerializeField] TMP_Text accuracyLabel;
        [SerializeField] TMP_Text costLabel;
        [SerializeField] TMP_Text wageLabel;
        [SerializeField, Tooltip("지게차 후보일 때만 켜는 아이콘 (Art/Temp/forklift). 비워도 됨")] Image roleIcon;
        [SerializeField, Tooltip("직무 색 사각형 + 직무 첫 글자")] Image avatar;
        [SerializeField] TMP_Text avatarLabel;
        [SerializeField, Tooltip("게이지 채움 (가로 늘림, anchorMax.x = 비율)")] Image speedBar;
        [SerializeField] Image carryBar;
        [SerializeField] Image accuracyBar;
        [SerializeField, Tooltip("도장 대기중 / 채용 확정")] TMP_Text statusLabel;
        [SerializeField] Color costColor = new(0.25f, 0.22f, 0.2f);
        [SerializeField] Color costShortColor = new(0.85f, 0.2f, 0.2f);
        [SerializeField, Tooltip("돈이 모자랄 때 카드 바탕 색 (바탕 원래 색에 곱함)")] Color shortTint = new(0.7f, 0.7f, 0.7f);
        [SerializeField, Tooltip("켜면 아이콘 옆 수치만 표시 (고용금/시급 패널 포함)")] bool valuesOnly;

        Graphic background;
        Color backgroundColor;

        public StaffCandidate Candidate { get; private set; }

        public void Bind(int number, StaffCandidate candidate, StaffRules rules, bool canAfford, bool full = false)
        {
            var changed = Candidate != candidate;
            Candidate = candidate;
            var stats = candidate.Stats;
            titleLabel.text = candidate.Costume ? $"후보 {number}  <size=70%><color=#D9662B>코스튬</color></size>" : $"후보 {number}";
            if (roleIcon != null) roleIcon.gameObject.SetActive(false);
            avatar.color = new Color(0.55f, 0.45f, 0.35f);
            avatarLabel.text = "알";
            avatarLabel.gameObject.SetActive(true);
            if (valuesOnly)
            {
                speedLabel.text = $"{stats.moveSpeed}/{rules.StatMax}";
                carryLabel.text = $"{stats.carry}/{rules.StatMax}";
                if (accuracyLabel != null) accuracyLabel.text = $"{rules.GetAccuracy(stats.accuracy)}%";
            }
            else
            {
                speedLabel.text = $"이동 속도  {stats.moveSpeed}/{rules.StatMax}";
                carryLabel.text = $"힘  {stats.carry}/{rules.StatMax}"; // 작은 글씨(적재 개수) 없음 (M34)
                if (accuracyLabel != null) accuracyLabel.text = $"정확도  {rules.GetAccuracy(stats.accuracy)}%";
            }
            SetBar(speedBar, (float)stats.moveSpeed / rules.StatMax);
            SetBar(carryBar, (float)stats.carry / rules.StatMax);
            if (accuracyBar != null) SetBar(accuracyBar, (float)stats.accuracy / rules.StatMax);
            if (statusLabel != null)
            {
                if (valuesOnly)
                {
                    statusLabel.gameObject.SetActive(false);
                }
                else
                {
                    statusLabel.gameObject.SetActive(true);
                    statusLabel.text = candidate.Hired ? "채용 확정" : full ? "자리 꽉 참" : canAfford ? "도장 대기중" : "재화 부족"; // full = 뽑기 한도 (M50-4)
                    statusLabel.color = candidate.Hired ? new Color(0.73f, 0.11f, 0.11f) : canAfford ? new Color(0.71f, 0.33f, 0.04f) : costShortColor;
                }
            }
            if (valuesOnly)
            {
                costLabel.text = candidate.Free ? "고용금 무료" : $"고용금 {rules.GetHireCost(stats.Total):N0}";
                wageLabel.text = $"일급 {rules.GetWage(stats.Total):N0}";
            }
            else
            {
                costLabel.text = candidate.Free ? "고용금 0 <size=70%>(무료)</size>" : $"고용금 {rules.GetHireCost(stats.Total):N0}";
                wageLabel.text = $"시급 {rules.GetWage(stats.Total):N0}";
            }
            costLabel.color = canAfford || candidate.Hired ? costColor : costShortColor;
            if (background == null && TryGetComponent(out background)) backgroundColor = background.color;
            if (background != null) background.color = canAfford || candidate.Hired ? backgroundColor : backgroundColor * shortTint;
            if (changed || !candidate.Hired) SetStamped(candidate.Hired); // 방금 찍은 자국 연출은 끊지 않는다
        }

        static void SetBar(Image bar, float ratio) => bar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01(ratio), 1f);

        /// <summary>직무 이름 (GDD 11.3).</summary>
        public static string RoleName(StaffRole role) => role switch
        {
            StaffRole.Unload => "하차",
            StaffRole.Sort => "보관", // M50-1 (옛 운반)
            StaffRole.Pick => "상차",
            StaffRole.Scan => "분류", // M45-1 (옛 스캔)
            StaffRole.Idle => "대기 명단",
            _ => "지게차",
        };

        public override bool TryStamp()
        {
            var panel = GetComponentInParent<HirePanel>();
            return panel != null && panel.TryHire(this);
        }

        internal void ShowHired() => PlayStamped();

        internal void ShowBlocked(HireBlock block) => Flash(block switch
        {
            HireBlock.Hired => "이미 고용함",
            HireBlock.Cash => "보유 재화 부족",
            HireBlock.NoForklift => "빈 지게차 없음",
            HireBlock.Full => database.AlbaMessage("msg_hire_full"), // M50-4 · 16
            _ => "고용할 수 없음",
        });
    }
}
