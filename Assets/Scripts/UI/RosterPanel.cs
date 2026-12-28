using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Staff;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 인사 담당실 `배치` · `목록` 탭 (M50-13, 옛 명부 · GDD 10.3). 목록 = 같은 페이지를 `SetListMode(true)` — 파트 · 직무 탭 · 대기 명단을 숨기고 모든 알바 줄 + 해고.
    /// 배치 = 직무 탭 `n/자리`, 지게차 탭 = 열쇠 칸(그 파트 보관 · 상차 알바, 누르거나 놓으면 열쇠 주기 · 거두기).
    /// 아래는 옛 설명 — 클립보드 책상 팝업의 배치 탭 = 알바 명부 (GDD 10.3).
    /// 파트 탭(오전 · 오후 · 새벽) 아래 직무별 인덱스(하차 · 분류 · 보관 · 상차 · 지게차 열쇠)가 있다. 옛 검수(6)는 숨김.
    /// 보관함은 파트 구분 없이 미배치 알바를 이름 사각형으로 표시하며, 클릭(터치) 시 동일 가로의 스테이터스 UI를 띄운다.
    /// 드래그 앤 드롭으로 보관함 ↔ 직무, 직무 → 직무 인덱스로 배치·이동한다.
    /// </summary>
    public sealed class RosterPanel : MonoBehaviour
    {
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Staff.StaffService staffService; // R2-5
        [Inject] APC.Economy.PartService partService; // R2-5
        [SerializeField, Tooltip("보관함 · 직군 칸")] RosterColumn[] columns;
        [SerializeField, Tooltip("카드 템플릿 (가로 · 세로 화면이 각자 다른 모양으로 씬에 둔다)")] RosterCard cardTemplate;
        [SerializeField, Tooltip("알바 n/최대")] TMP_Text headerLabel;

        [Header("파트 탭 (오전 · 오후 · 새벽)")]
        [SerializeField] Button[] partButtons;
        [SerializeField] Color partOnColor = new(0.31f, 0.62f, 0.45f);
        [SerializeField] Color partOffColor = new(0.93f, 0.88f, 0.80f);
        [SerializeField] Color[] partColors =
        {
            new(0.29f, 0.64f, 0.90f), // 오전: 푸른 하늘색
            new(0.91f, 0.45f, 0.24f), // 오후: 저무는 노을색
            new(0.18f, 0.24f, 0.44f), // 새벽: 어두운 밤하늘색
        };

        [Header("직무별 인덱스 (파트 아래)")]
        [SerializeField] RosterRoleTab[] roleTabs;
        [SerializeField] Image activeRoleBar;
        [SerializeField] RectTransform activeRoleDropArea;

        [Header("보관함 (이름 사각형 + 클릭 스테이터스 팝업)")]
        [SerializeField] RosterReserveChip reserveChipTemplate;
        [SerializeField] RectTransform reserveContent;
        [SerializeField] GameObject inspectOverlay;
        [SerializeField] RosterCard inspectCard;
        [SerializeField] Button inspectCloseButton;
        [SerializeField] Button inspectBackdropButton;

        [Header("드래그 고스트 (최상위 Canvas 맨 아래에 비활성으로 둔다)")]
        [SerializeField, Tooltip("드래그 중 손가락을 따라다니는 작은 이름 사각형. 마스크 밖으로 나가도 보이도록 Canvas 직속에 둔다")] RectTransform dragGhost;
        [SerializeField] TMP_Text dragGhostLabel;

        [Header("해고 확인")]
        [SerializeField] GameObject confirm;
        [SerializeField] TMP_Text confirmLabel;
        [SerializeField] Button confirmButton;
        [SerializeField] Button cancelButton;

        readonly List<RosterCard> cards = new();
        readonly List<RosterReserveChip> reserveChips = new();
        StaffWorker pendingFire;
        StaffWorker selectedWorker;
        StaffWorker inspectingWorker;
        int selectedPart = 1;
        StaffRole selectedRole = StaffRole.Unload;
        bool listMode; // `목록` 탭 (M50-13)

        /// <summary>`목록` 탭이면 true (ContractPopup.SelectTab). 배치 · 목록은 같은 페이지라 켜진 채 바뀐다.</summary>
        public void SetListMode(bool on)
        {
            listMode = on;
            if (on && gameManager.Database.Center != null) // 새 물류센터는 목록만 쓴다 — 직무 탭 줄을 빼고 목록을 페이지 끝까지 (GDD 10.1)
            {
                roleTabs[0].transform.parent.gameObject.SetActive(false);
                var column = (RectTransform)ListColumn().GetComponentInParent<ScrollRect>(true).transform.parent; // 목록을 감싼 상자
                column.anchorMin = Vector2.zero;
                column.anchorMax = Vector2.one;
                column.offsetMin = new Vector2(column.offsetMin.x, 40f);
                column.offsetMax = new Vector2(column.offsetMax.x, -164f);
            }
            selectedWorker = null;
            inspectingWorker = null;
            if (inspectOverlay != null) inspectOverlay.SetActive(false);
            CloseConfirm();
            Refresh();
        }

        // 배치 탭에 보이는 직무 탭: 옛 검수(6) 숨김, 지게차 = 열쇠 칸은 열쇠를 줄 수 있을 때만
        static bool ShowsRole(StaffRole role, StaffService staff)
            => role != (StaffRole)6 && (role != StaffRole.Forklift || staff.KeysOpen);

        bool UsesIndexedLayout => roleTabs != null && roleTabs.Length > 0 && reserveChipTemplate != null && reserveContent != null;

        void Awake()
        {
            if (headerLabel != null) headerLabel.gameObject.SetActive(false);
            if (cardTemplate != null) cardTemplate.gameObject.SetActive(false);
            if (reserveChipTemplate != null) reserveChipTemplate.gameObject.SetActive(false);
            if (inspectOverlay != null) inspectOverlay.SetActive(false);
            if (dragGhost != null)
            {
                foreach (var g in dragGhost.GetComponentsInChildren<Graphic>(true)) g.raycastTarget = false;
                dragGhost.gameObject.SetActive(false);
            }
            if (inspectCard != null)
            {
                inspectCard.SetDraggable(false);
                inspectCard.SetOwner(this);
            }
            if (inspectCloseButton != null) inspectCloseButton.onClick.AddListener(CloseInspect);
            if (inspectBackdropButton != null) inspectBackdropButton.onClick.AddListener(CloseInspect);

            if (confirm != null) confirm.SetActive(false);
            if (confirmButton != null) confirmButton.onClick.AddListener(ConfirmFire);
            if (cancelButton != null) cancelButton.onClick.AddListener(CloseConfirm);
            if (partButtons != null)
            {
                for (var i = 0; i < partButtons.Length; i++)
                {
                    var part = i + 1;
                    if (partButtons[i] != null) partButtons[i].onClick.AddListener(() => SelectPart(part));
                }
            }
        }

        void Start()
        {
            if (staffService != null) staffService.OnWorkersChanged.Subscribe(_ => Refresh()).AddTo(this);
        }

        void OnEnable()
        {
            var cur = partService != null ? partService.Part.CurrentValue : 1;
            selectedPart = cur >= 1 && cur <= 3 ? cur : 1;
            selectedWorker = null;
            inspectingWorker = null;
            if (inspectOverlay != null) inspectOverlay.SetActive(false);
            Refresh();
        }

        void OnDisable()
        {
            selectedWorker = null;
            inspectingWorker = null;
            if (inspectOverlay != null) inspectOverlay.SetActive(false);
            HideDragGhost();
            CloseConfirm();
        }

        /// <summary>드래그 시작: 하이어라키에 둔 고스트를 켜고 이름을 넣는다. 고스트가 없으면 false.</summary>
        internal bool ShowDragGhost(StaffWorker worker, Vector2 screenPos)
        {
            if (dragGhost == null || worker == null) return false;
            if (dragGhostLabel != null) dragGhostLabel.text = worker.DisplayName;
            dragGhost.gameObject.SetActive(true);
            dragGhost.SetAsLastSibling();
            dragGhost.position = screenPos;
            return true;
        }

        internal void MoveDragGhost(Vector2 screenPos)
        {
            if (dragGhost != null) dragGhost.position = screenPos;
        }

        internal void HideDragGhost()
        {
            if (dragGhost != null) dragGhost.gameObject.SetActive(false);
        }

        void SelectPart(int part)
        {
            if (selectedPart == part) return;
            selectedPart = part;
            selectedWorker = null;
            Refresh();
        }

        internal void SelectRole(StaffRole role)
        {
            if (selectedRole == role) return;
            selectedRole = role;
            selectedWorker = null;
            Refresh();
        }

        internal void ToggleInspect(StaffWorker worker)
        {
            if (worker == null || inspectOverlay == null || inspectCard == null) return;
            selectedWorker = null;
            if (inspectingWorker == worker && inspectOverlay.activeSelf)
            {
                CloseInspect();
                return;
            }
            inspectingWorker = worker;
            var gm = gameManager;
            if (gm != null) inspectCard.Bind(worker, gm.Database.Staff, selectedPart, false);
            inspectOverlay.SetActive(true);
            Refresh();
        }

        void CloseInspect()
        {
            inspectingWorker = null;
            if (inspectOverlay != null) inspectOverlay.SetActive(false);
            Refresh();
        }

        internal void SelectCard(RosterCard card, bool forceSelect = false)
        {
            if (card == null || card.Worker == null) return;
            if (!listMode && selectedRole == StaffRole.Forklift) // 열쇠 칸: 누르면 열쇠 주기 · 거두기 (M50-13)
            {
                staffService?.ToggleKey(card.Worker, selectedPart);
                Refresh();
                return;
            }
            selectedWorker = !forceSelect && selectedWorker == card.Worker ? null : card.Worker;
            Refresh();
        }

        internal void SelectColumn(RosterColumn column)
        {
            if (column == null || selectedWorker == null) return;
            Assign(selectedWorker, column);
        }

        internal void DropCard(RosterCard card, RosterColumn column)
        {
            if (card == null || card.Worker == null || column == null) return;
            Assign(card.Worker, column);
        }

        internal bool IsOverActiveRoleArea(UnityEngine.EventSystems.PointerEventData eventData)
            => activeRoleDropArea != null && activeRoleDropArea.gameObject.activeInHierarchy &&
               RectTransformUtility.RectangleContainsScreenPoint(activeRoleDropArea, eventData.position, eventData.pressEventCamera);

        internal void DropWorkerToSelectedRole(StaffWorker worker) => DropWorkerToRole(worker, selectedRole);

        internal void DropWorkerToRole(StaffWorker worker, StaffRole role)
        {
            var staff = staffService;
            if (staff == null || worker == null) return;
            if (role == StaffRole.Forklift) // 열쇠 칸에 놓기 = 열쇠 주기 (직무는 그대로, M50-13)
            {
                if (!worker.Duty.HasKeyForPart(selectedPart)) staff.ToggleKey(worker, selectedPart);
                Refresh();
                return;
            }
            if (staff.AssignRole(worker, selectedPart, role))
            {
                selectedWorker = null;
                if (inspectingWorker == worker) CloseInspect();
            }
            else
            {
                Refresh();
            }
        }

        internal void RefreshNow() => Refresh();

        void Assign(StaffWorker worker, RosterColumn column)
        {
            var staff = staffService;
            if (staff == null) return;
            if (column.IsReserve)
            {
                if (UsesIndexedLayout ? staff.MoveToReserve(worker) : staff.AssignRole(worker, selectedPart, null))
                {
                    selectedWorker = null;
                }
                else
                {
                    Refresh();
                }
                return;
            }
            if (column.Role == StaffRole.Forklift)
            {
                DropWorkerToRole(worker, StaffRole.Forklift);
                return;
            }
            if (staff.AssignRole(worker, selectedPart, column.Role))
            {
                selectedWorker = null;
                if (inspectingWorker == worker) CloseInspect();
            }
            else
            {
                Refresh();
            }
        }

        /// <summary>줄의 [해고]를 눌렀다.</summary>
        internal void AskFire(StaffWorker worker)
        {
            if (worker == null) return;
            if (inspectOverlay != null && inspectOverlay.activeSelf) inspectOverlay.SetActive(false);
            pendingFire = worker;
            var unpaid = worker.Duty.UnpaidWage > 0 ? $"\n밀린 일급 {worker.Duty.UnpaidWage:N0}원을 함께 내요" : ""; // M50-12
            confirmLabel.text = $"{worker.DisplayName}을(를) 해고할까요?\n<size=75%>고용금은 돌려받지 않습니다{unpaid}</size>";
            confirm.SetActive(true);
        }

        void ConfirmFire()
        {
            if (pendingFire != null && staffService != null)
            {
                if (inspectingWorker == pendingFire) CloseInspect();
                staffService.Fire(pendingFire);
            }
            CloseConfirm();
        }

        void CloseConfirm()
        {
            pendingFire = null;
            if (confirm != null) confirm.SetActive(false);
        }

        void Refresh()
        {
            var staff = staffService;
            var gm = gameManager;
            if (staff == null || gm == null) return;

            if (partButtons != null)
            {
                for (var i = 0; i < partButtons.Length; i++)
                {
                    if (partButtons[i] == null) continue;
                    partButtons[i].gameObject.SetActive(!listMode); // 목록은 파트 구분 없음 (M50-13)
                    var active = selectedPart == i + 1;
                    var theme = partColors != null && i < partColors.Length ? partColors[i] : partOnColor;
                    partButtons[i].image.color = active ? theme : Color.Lerp(partOffColor, theme, 0.16f);
                    if (partButtons[i].GetComponentInChildren<TMP_Text>(true) is { } t)
                        t.color = active ? Color.white : new Color(0.24f, 0.16f, 0.09f);
                }
            }

            if (UsesIndexedLayout) RefreshIndexed(staff, gm);
            else RefreshLegacy(staff, gm);
        }

        void RefreshIndexed(StaffService staff, GameManager gm)
        {
            var rules = gm.Database.Staff;
            if (!ShowsRole(selectedRole, staff)) selectedRole = StaffRole.Unload; // 열쇠 칸이 닫혔으면

            for (var i = 0; i < roleTabs.Length; i++)
            {
                var tab = roleTabs[i];
                if (tab == null) continue;
                var show = !listMode && ShowsRole(tab.Role, staff); // 지게차 직무 없음 → 열쇠 칸 (M50-1 · 13)
                tab.gameObject.SetActive(show);
                if (!show) continue;
                if (tab.Role == StaffRole.Forklift)
                    tab.Bind(rules.GetRoleColor(StaffRole.Forklift), staff.CountKeysForPart(selectedPart), staff.KeyCount, true, tab.Role == selectedRole);
                else
                    tab.Bind(rules.GetRoleColor(tab.Role), staff.CountRoleForPart(tab.Role, selectedPart), staffService.SlotCount(tab.Role), staff.IsRoleOpen(tab.Role), tab.Role == selectedRole);
            }

            var activeColumn = listMode ? ListColumn() : ActiveRoleColumn();
            foreach (var col in columns)
            {
                if (col == null) continue;
                if (col.IsReserve)
                {
                    col.gameObject.SetActive(!listMode);
                    col.SetCount(staff.CountReserve(), true);
                }
                else
                {
                    var isSelected = col == activeColumn;
                    col.gameObject.SetActive(isSelected);
                    if (!isSelected) continue;
                    if (listMode) col.SetTitle($"알바 목록 <color=#8C6747>({staff.Workers.Count})</color>");
                    else if (col.Role == StaffRole.Forklift) col.SetCount(staff.CountKeysForPart(selectedPart), true, staff.KeyCount);
                    else col.SetCount(staff.CountRoleForPart(col.Role, selectedPart), staff.IsRoleOpen(col.Role), staffService.SlotCount(col.Role));
                    if (activeRoleBar != null) activeRoleBar.color = listMode ? new Color(0.55f, 0.45f, 0.35f) : rules.GetRoleColor(col.Role);
                }
            }

            var workers = staff.Workers;
            var roleWorkers = 0;
            var reserveCount = 0;

            for (var i = 0; i < workers.Count; i++)
            {
                var w = workers[i];
                if (listMode) // 목록: 모든 알바 한 줄씩 (그 알바의 파트 직무로 보임)
                {
                    if (activeColumn == null) continue;
                    var card = NextCard(ref roleWorkers, activeColumn);
                    card.SetDraggable(false);
                    card.Bind(w, rules, PartOf(w), false);
                }
                else if (staff.IsInReserve(w))
                {
                    while (reserveChips.Count <= reserveCount) reserveChips.Add(Core.Spawn.Instantiate(reserveChipTemplate, reserveContent));
                    var chip = reserveChips[reserveCount++];
                    chip.gameObject.SetActive(true);
                    chip.Bind(w, inspectingWorker == w);
                    chip.transform.SetAsLastSibling();
                }
                else if (activeColumn != null && (selectedRole == StaffRole.Forklift
                             ? StaffDuty.CanHoldKey(w.Duty.GetRoleForPart(selectedPart)) // 열쇠 칸 = 그 파트 보관 · 상차 알바
                             : w.Duty.GetRoleForPart(selectedPart) == selectedRole))
                {
                    var card = NextCard(ref roleWorkers, activeColumn);
                    card.SetDraggable(true);
                    card.Bind(w, rules, selectedPart, selectedWorker == w);
                }
            }

            for (var i = roleWorkers; i < cards.Count; i++) cards[i].gameObject.SetActive(false);
            for (var i = reserveCount; i < reserveChips.Count; i++) reserveChips[i].gameObject.SetActive(false);

            if (activeColumn != null && activeColumn.Content != null)
            {
                LayoutRebuilder.ForceRebuildLayoutImmediate(activeColumn.Content);
                if (activeColumn.Content.parent is RectTransform colRt) LayoutRebuilder.ForceRebuildLayoutImmediate(colRt);
                if (activeColumn.Content.parent != null && activeColumn.Content.parent.parent is RectTransform listContentRt)
                    LayoutRebuilder.ForceRebuildLayoutImmediate(listContentRt);
            }

            if (inspectingWorker != null && inspectOverlay != null && inspectOverlay.activeSelf)
            {
                if (!staff.IsInReserve(inspectingWorker))
                {
                    inspectingWorker = null;
                    inspectOverlay.SetActive(false);
                }
                else if (inspectCard != null)
                {
                    inspectCard.Bind(inspectingWorker, rules, selectedPart, false);
                }
            }
        }

        void RefreshLegacy(StaffService staff, GameManager gm)
        {
            var workers = staff.Workers;
            while (cards.Count < workers.Count) cards.Add(Core.Spawn.Instantiate(cardTemplate, cardTemplate.transform.parent));

            for (var i = 0; i < cards.Count; i++)
            {
                var card = cards[i];
                var visible = i < workers.Count;
                card.gameObject.SetActive(visible);
                if (!visible) continue;
                var worker = workers[i];
                card.Bind(worker, gm.Database.Staff, selectedPart, selectedWorker == worker);
                card.transform.SetParent(ColumnFor(worker).Content, worldPositionStays: false);
                card.transform.SetAsLastSibling();
            }

            foreach (var column in columns)
            {
                if (column.IsReserve) column.SetCount(staff.CountReserveForPart(selectedPart), true);
                else column.SetCount(staff.CountRoleForPart(column.Role, selectedPart), staff.IsRoleOpen(column.Role));
            }
        }

        RosterCard NextCard(ref int used, RosterColumn column)
        {
            while (cards.Count <= used) cards.Add(Core.Spawn.Instantiate(cardTemplate, column.Content));
            var card = cards[used++];
            card.gameObject.SetActive(true);
            card.transform.SetParent(column.Content, worldPositionStays: false);
            card.transform.SetAsLastSibling();
            return card;
        }

        // 목록에 쓰는 칸 = 첫 직무 칸 (제목만 바꿈)
        RosterColumn ListColumn()
        {
            foreach (var column in columns)
            {
                if (column != null && !column.IsReserve) return column;
            }
            return null;
        }

        // 그 알바가 놓인 파트 (1명 = 1파트, M50-3). 대기 명단이면 지금 파트
        int PartOf(StaffWorker worker)
        {
            for (var p = 1; p <= Economy.PartService.PartsPerDay; p++)
            {
                if (worker.Duty.GetRoleForPart(p) != null) return p;
            }
            return selectedPart;
        }

        RosterColumn ActiveRoleColumn()
        {
            foreach (var column in columns)
            {
                if (column != null && !column.IsReserve && column.Role == selectedRole) return column;
            }
            return null;
        }

        RosterColumn ColumnFor(StaffWorker worker)
        {
            var role = worker.Duty.GetRoleForPart(selectedPart);
            foreach (var column in columns)
            {
                if (column == null) continue;
                if (role == null && column.IsReserve) return column;
                if (role != null && !column.IsReserve && column.Role == role.Value) return column;
            }
            return columns[0];
        }
    }
}
