using System;
using APC.Core;
using APC.Data;
using APC.Economy;
using APC.Staff;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 알바 수 화면 (성 맵 인사 책상, 2026-12-23 사용자): 직무마다 원하는 수를 누르거나 직접 입력하고 [적용]하면 모자란 만큼 고용, 넘치는 만큼 해고한다.
    /// 씬 `ContractPopup/BodyPortrait`의 `HeadcountPage`에 꺼진 채 있고, 새 물류센터에서는 배치 페이지(`RosterPanel`) 대신 켜진다(`ContractPopupView.RosterPage`).
    /// </summary>
    public sealed class HeadcountPanel : MonoBehaviour
    {
        [Serializable]
        struct Step
        {
            public Button button;
            [Tooltip("누르면 더하는 수 (빼기는 음수)")] public int amount;
        }

        [Serializable]
        struct Row
        {
            public StaffRole role;
            [Tooltip("직무 색 띠 — 색은 `StaffRules`")] public Image color;
            [Tooltip("직무 이름 — 글은 `GameDatabase.RoleName`")] public TMP_Text name;
            public TMP_InputField input;
            public TMP_Text limit;
            public Step[] steps;
        }

        [SerializeField] Row[] rows;
        [SerializeField] TMP_Text total, summary, applyLabel;
        [SerializeField] Button none, most, apply;

        [Inject] StaffService staff;
        [Inject] Wallet wallet;
        [Inject] GameDatabase database;

        int[] wanted;

        void Awake()
        {
            for (var i = 0; i < rows.Length; i++)
            {
                var index = i;
                var row = rows[i];
                row.color.color = database.Staff.GetRoleColor(row.role);
                row.name.text = $"<b>{database.RoleName(row.role)}</b>";
                row.input.onEndEdit.AddListener(text => Want(index, int.TryParse(text, out var n) ? n : wanted[index]));
                foreach (var step in row.steps) step.button.onClick.AddListener(() => Want(index, wanted[index] + step.amount));
            }
            none.onClick.AddListener(() => WantAll(false));
            most.onClick.AddListener(() => WantAll(true));
            apply.onClick.AddListener(Apply);
            staff.OnWorkersChanged.Subscribe(_ => Refresh()).AddTo(this);
            wallet.Cash.Subscribe(_ => Refresh()).AddTo(this);
        }

        void OnEnable()
        {
            wanted ??= new int[rows.Length];
            for (var i = 0; i < rows.Length; i++) wanted[i] = staff.CountRole(rows[i].role);
            Refresh();
        }

        void Want(int i, int count)
        {
            wanted[i] = Mathf.Clamp(count, 0, staff.SlotCount(rows[i].role));
            Refresh();
        }

        void WantAll(bool full)
        {
            for (var i = 0; i < rows.Length; i++) wanted[i] = full ? staff.SlotCount(rows[i].role) : 0;
            Refresh();
        }

        void Refresh()
        {
            if (!isActiveAndEnabled || wanted == null) return; // 닫힌 동안은 안 고친다 — 켤 때 다시 부른다
            int hire = 0, fire = 0;
            for (var i = 0; i < rows.Length; i++)
            {
                var change = wanted[i] - staff.CountRole(rows[i].role);
                if (change > 0) hire += change;
                else fire -= change;
                rows[i].input.SetTextWithoutNotify(wanted[i].ToString());
                rows[i].limit.text = $"/ {staff.SlotCount(rows[i].role)}";
            }
            total.text = $"지금 일하는 알바 {staff.Workers.Count - staff.CountReserve()}명" + (staff.CountReserve() > 0 ? $" · 미분류 {staff.CountReserve()}명" : "");
            var cost = Mathf.Max(0, hire - staff.CountReserve()) * staff.BulkHireCost; // 미분류 알바부터 쓴다
            var enough = wallet.Cash.CurrentValue >= cost;
            summary.text = hire == 0 && fire == 0 ? "바꿀 수를 정하세요"
                : (hire > 0 ? $"고용 {hire}명 (₩{cost:N0})" : "") + (hire > 0 && fire > 0 ? "  ·  " : "") + (fire > 0 ? $"해고 {fire}명" : "") + (enough ? "" : "  <color=#D94A46>돈이 모자라요</color>");
            apply.interactable = (hire > 0 || fire > 0) && enough;
            applyLabel.alpha = apply.interactable ? 1f : 0.6f;
        }

        void Apply()
        {
            var goal = (int[])wanted.Clone(); // 고용 · 해고마다 Refresh가 불린다
            for (var i = 0; i < rows.Length; i++) staff.SetHeadcount(rows[i].role, goal[i]);
            OnEnable();
        }
    }
}
