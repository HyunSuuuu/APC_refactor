using System.Collections.Generic;
using APC.Data;
using APC.Staff;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 배치 탭(알바 명부)의 알바 카드 1장. 클릭 또는 드래그 앤 드롭으로 직무 · 보관함에 배치한다.
    /// </summary>
    public sealed class RosterCard : MonoBehaviour, IPointerClickHandler, IBeginDragHandler, IDragHandler, IEndDragHandler
    {
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Staff.StaffService staffService; // R2-5
        [SerializeField] Image colorBar;
        [SerializeField] TMP_Text nameLabel;
        [SerializeField, Tooltip("시급")] TMP_Text statsLabel;
        [SerializeField] TMP_Text speedLabel;
        [SerializeField, Tooltip("게이지 채움 (가로 늘림, anchorMax.x = 비율)")] Image speedBar;
        [SerializeField] TMP_Text accuracyLabel;
        [SerializeField] Image accuracyBar;
        [SerializeField] TMP_Text carryLabel;
        [SerializeField] Image carryBar;
        [SerializeField] Button fireButton;
        [SerializeField, Tooltip("옛 근무 파트 토글 (숨김)")] Button[] shiftButtons;
        [SerializeField] Color shiftOnColor = new(0.25f, 0.7f, 0.4f);
        [SerializeField] Color shiftOffColor = new(0.75f, 0.75f, 0.75f);

        [Header("선택 (세로 템플릿 등, 비워도 됨)")]
        [SerializeField, Tooltip("캐릭터 이미지 자리: 직무 색 사각형")] Image avatar;
        [SerializeField, Tooltip("캐릭터 이미지 자리: 직무 첫 글자")] TMP_Text avatarLabel;
        [SerializeField, Tooltip("켜면 이동 속도 · 적재 글자에 수치만 (아이콘 옆)")] bool valuesOnly;
        [SerializeField, Tooltip("켜면 시급 패널 안에 숫자만 표시")] bool wageValueOnly;

        static readonly Color ReserveColor = new(0.62f, 0.54f, 0.45f);
        static readonly Color SelectedTint = new(1f, 0.94f, 0.76f);
        static readonly List<RaycastResult> Hits = new();
        const float DragThreshold = 12f;
        const float GhostSourceAlpha = 0.4f;

        CanvasGroup group;
        Graphic bg;
        Color bgColor;
        Transform originalParent;
        int originalSibling;
        Vector2 pressPos;
        Vector2 grabOffset;
        bool dragging;
        bool draggable = true;
        ScrollRect forwardTo;
        RosterRoleTab hoveredTab;
        RosterPanel ownerPanel;
        RosterPanel ghostPanel;

        public StaffWorker Worker { get; private set; }

        public void SetDraggable(bool value) => draggable = value;
        internal void SetOwner(RosterPanel panel) => ownerPanel = panel;
        RosterPanel Panel => ownerPanel != null ? ownerPanel : GetComponentInParent<RosterPanel>();

        void Awake()
        {
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>();
            bg = GetComponent<Graphic>();
            if (bg != null) bgColor = bg.color;
            fireButton.onClick.AddListener(() => Panel?.AskFire(Worker));
            if (shiftButtons != null)
            {
                for (var i = 0; i < shiftButtons.Length; i++)
                {
                    if (shiftButtons[i] != null) shiftButtons[i].gameObject.SetActive(false);
                }
            }
        }

        void OnDisable() => EndDragState();

        public void Bind(StaffWorker worker, StaffRules rules, int part, bool selected)
        {
            Worker = worker;
            var role = worker.Duty.GetRoleForPart(part);
            var roleColor = role is { } r ? rules.GetRoleColor(r) : ReserveColor;
            if (colorBar != null) colorBar.color = roleColor;
            if (avatar != null) avatar.color = roleColor;
            if (avatarLabel != null) avatarLabel.text = role is { } rv ? StaffRules.RoleName(rv).Substring(0, 1) : "대"; // 대기 명단 ("보" = 보관, M50-1)
            nameLabel.text = role == null ? $"{worker.DisplayName}  <size=75%><color=#888888>대기 명단</color></size>" : worker.DisplayName;
            if (database.Center != null) // 새 물류센터: 직무 탭 · 일급이 없어 이름 옆에 직무 (GDD 10.1)
            {
                if (role is { } job) nameLabel.text += $"  <size=75%><color=#888888>{StaffRules.RoleName(job)}</color></size>";
                statsLabel.transform.parent.gameObject.SetActive(false);
            }
            if (worker.Duty.StartsTomorrow && role != null) nameLabel.text += $"  <size=75%><color=#4A7BD0>{database.AlbaMessage("msg_tomorrow")}</color></size>"; // M50-3 · 16
            if (worker.Duty.HasKeyForPart(part) && role != null) nameLabel.text += "  <size=75%><color=#C9A227>열쇠</color></size>"; // M50-13
            if (worker.Duty.UnpaidWage > 0) nameLabel.text += $"  <size=75%><color=#E0662B>₩{worker.Duty.UnpaidWage:N0} 밀림</color></size>"; // M50-11
            if (fireButton != null) fireButton.interactable = staffService == null || staffService.CanFire(worker); // 밀린 일급을 못 내면 회색 (M50-12)

            var stats = worker.Stats;
            var forkliftCarry = worker.Duty.HasKeyForPart(part) && StaffDuty.CanHoldKey(role) ? $" (지게차 {rules.GetCarry(StaffRole.Forklift, stats.carry)}개)" : ""; // 열쇠 = 힘 × 배수 (M50-1)
            if (valuesOnly)
            {
                speedLabel.text = $"{stats.moveSpeed}/{rules.StatMax}";
                if (accuracyLabel != null) accuracyLabel.text = $"{rules.GetAccuracy(stats.accuracy)}%";
                carryLabel.text = $"{stats.carry}/{rules.StatMax}{forkliftCarry}";
            }
            else
            {
                speedLabel.text = $"이동 속도  {stats.moveSpeed}/{rules.StatMax}";
                if (accuracyLabel != null) accuracyLabel.text = $"정확도  {rules.GetAccuracy(stats.accuracy)}%";
                carryLabel.text = $"힘  {stats.carry}/{rules.StatMax}{forkliftCarry}";
            }
            if (speedBar != null) speedBar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01((float)stats.moveSpeed / rules.StatMax), 1f);
            if (accuracyBar != null) accuracyBar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01((float)stats.accuracy / rules.StatMax), 1f);
            if (carryBar != null) carryBar.rectTransform.anchorMax = new Vector2(Mathf.Clamp01((float)stats.carry / rules.StatMax), 1f);
            statsLabel.text = wageValueOnly
                ? $"{rules.GetWage(stats.Total):N0}"
                : $"<size=70%>일급</size>\n{rules.GetWage(stats.Total):N0}"; // M50-3 일급 하루 1번

            transform.localScale = Vector3.one * (selected ? 1.03f : 1f);
            if (bg != null) bg.color = selected ? bgColor * SelectedTint : bgColor;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (!dragging) GetComponentInParent<RosterPanel>()?.SelectCard(this);
        }

        public void OnBeginDrag(PointerEventData eventData)
        {
            if (!draggable) return;
            var panel = GetComponentInParent<RosterPanel>();
            if (panel == null || Worker == null) return;
            pressPos = eventData.position;
            dragging = false;
        }

        public void OnDrag(PointerEventData eventData)
        {
            if (forwardTo != null) { forwardTo.OnDrag(eventData); return; }
            if (!draggable) return;
            var panel = GetComponentInParent<RosterPanel>();
            if (panel == null || Worker == null) return;
            if (!dragging)
            {
                if (Vector2.Distance(pressPos, eventData.position) < DragThreshold) return;
                dragging = true;
                group.blocksRaycasts = false;
                ghostPanel = panel.ShowDragGhost(Worker, eventData.position) ? panel : null;
                if (ghostPanel != null)
                {
                    // 카드는 제자리에 흐리게 두고, 작은 이름 사각형 고스트가 손가락을 따라간다
                    group.alpha = GhostSourceAlpha;
                }
                else
                {
                    originalParent = transform.parent;
                    originalSibling = transform.GetSiblingIndex();
                    group.alpha = 0.85f;
                    transform.SetParent(panel.transform, true);
                    transform.SetAsLastSibling();
                    grabOffset = (Vector2)transform.position - eventData.position;
                }
                panel.SelectCard(this, true);
            }
            if (ghostPanel != null) ghostPanel.MoveDragGhost(eventData.position);
            else transform.position = eventData.position + grabOffset;
            UpdateHover(eventData);
        }

        public void OnEndDrag(PointerEventData eventData)
        {
            if (forwardTo != null) { forwardTo.OnEndDrag(eventData); forwardTo = null; return; }
            if (!dragging) return;
            var tab = FindRoleTab(eventData);
            var target = tab == null ? FindColumn(eventData) : null;
            var panel = GetComponentInParent<RosterPanel>();
            EndDragState();
            if (panel == null) return;
            if (tab != null) panel.DropWorkerToRole(Worker, tab.Role);
            else if (target != null) panel.DropCard(this, target);
            else panel.RefreshNow();
        }

        void EndDragState()
        {
            dragging = false;
            forwardTo = null;
            ClearHover();
            if (ghostPanel != null)
            {
                ghostPanel.HideDragGhost();
                ghostPanel = null;
            }
            if (group != null) { group.blocksRaycasts = true; group.alpha = 1f; }
            if (originalParent != null)
            {
                if (transform.parent != originalParent)
                {
                    transform.SetParent(originalParent, false);
                    transform.SetSiblingIndex(originalSibling);
                }
                if (originalParent is RectTransform rt) LayoutRebuilder.ForceRebuildLayoutImmediate(rt);
            }
            originalParent = null;
        }

        void UpdateHover(PointerEventData eventData)
        {
            var next = FindRoleTab(eventData);
            if (next == hoveredTab) return;
            ClearHover();
            hoveredTab = next;
            if (hoveredTab != null) hoveredTab.SetDropHover(true);
        }

        void ClearHover()
        {
            if (hoveredTab != null)
            {
                hoveredTab.SetDropHover(false);
                hoveredTab = null;
            }
        }

        static RosterRoleTab FindRoleTab(PointerEventData eventData)
        {
            Hits.Clear();
            EventSystem.current.RaycastAll(eventData, Hits);
            for (var i = 0; i < Hits.Count; i++)
            {
                var tab = Hits[i].gameObject.GetComponentInParent<RosterRoleTab>();
                if (tab != null) return tab;
            }
            return null;
        }

        static RosterColumn FindColumn(PointerEventData eventData)
        {
            Hits.Clear();
            EventSystem.current.RaycastAll(eventData, Hits);
            for (var i = 0; i < Hits.Count; i++)
            {
                var col = Hits[i].gameObject.GetComponentInParent<RosterColumn>();
                if (col != null) return col;
            }
            return null;
        }
    }
}
