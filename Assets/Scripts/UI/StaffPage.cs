using System;
using System.Collections.Generic;
using APC.Contracts;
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
    /// 알바 페이지 (2026-12-28, UI 문서 37 · 38 · 39 · 42): 사장실 인사 책상 → 고용 · 관리 카드 → 고용 팝업 · 관리 팝업 → 능력치 화면.
    /// 고용한 알바는 미분류로 맵에 나오고, 끌어다 놓은 곳(<see cref="Controls.StaffDragger"/>)의 직무가 된다. 직무별 인원수는 [인원수 조절]이 여는 옛 화면(<see cref="HeadcountPanel"/>)에서.
    /// UI는 씬 `HudTop/Staff`에 꺼진 채 있고, 알바 줄만 `rowTemplate`을 복제한다.
    /// </summary>
    public sealed class StaffPage : MonoBehaviour
    {
        const int FaceSize = 384;

        [Serializable]
        struct Gauge
        {
            [Tooltip("오른쪽 앵커가 값만큼 늘어난다")] public RectTransform fill;
            public TMP_Text value;
        }

        [SerializeField, Tooltip("낮은 화면(가로)에서 줄여 다 보이게 할 창들")] RectTransform[] windows;
        [SerializeField] Color faceBack;

        [Header("37 인사 책상")]
        [SerializeField] GameObject deskPanel;
        [SerializeField] Button deskClose, openHire, openManage;

        [Header("38 고용")]
        [SerializeField] GameObject hirePanel;
        [SerializeField] Button hireClose, refresh, stamp;
        [SerializeField] TMP_Text refreshCost, stampLabel;
        [SerializeField, Tooltip("후보가 없을 때 글")] GameObject noCandidates;
        [SerializeField] StaffHireCard[] cards;

        [Header("42 관리")]
        [SerializeField] GameObject managePanel;
        [SerializeField] Button manageClose, headcount;
        [SerializeField] ScrollRect scroll;
        [SerializeField, Tooltip("알바 줄 원본 (꺼진 채)")] StaffRow rowTemplate;
        [SerializeField, Tooltip("알바가 없을 때 글")] GameObject noWorkers;

        [Header("39 능력치")]
        [SerializeField] GameObject statsPanel;
        [SerializeField] Button statsClose;
        [SerializeField] RawImage statsFace;
        [SerializeField] TMP_Text statsName, statsRole;
        [SerializeField, Tooltip("이동 속도 · 힘 · 정확도 · 스트레스 순서")] Gauge[] gauges;

        [Header("해고 확인창 (UI 문서 2)")]
        [SerializeField] GameObject confirmPanel;
        [SerializeField] TMP_Text confirmLabel;
        [SerializeField] Button confirmYes, confirmNo;

        [Inject] GameDatabase database;
        [Inject] StaffService staff;
        [Inject] Wallet wallet;
        [Inject] IDeskScreen deskScreen;

        readonly List<StaffRow> rows = new();
        readonly Dictionary<string, RenderTexture> faces = new(); // 모델 이름 → 사진. 알바가 많아도 모델 수만큼만 찍는다
        StaffCandidate picked;
        StaffWorker firing;
        GameObject statsFrom;

        void Awake()
        {
            deskClose.onClick.AddListener(() => gameObject.SetActive(false));
            openHire.onClick.AddListener(OpenHire);
            openManage.onClick.AddListener(() => Show(managePanel));
            hireClose.onClick.AddListener(() => Show(deskPanel));
            manageClose.onClick.AddListener(() => Show(deskPanel));
            statsClose.onClick.AddListener(() => Show(statsFrom));
            refresh.onClick.AddListener(() => staff.TryPost());
            stamp.onClick.AddListener(Hire);
            headcount.onClick.AddListener(() => deskScreen.Open(Desk.Hr));
            confirmNo.onClick.AddListener(() => confirmPanel.SetActive(false));
            confirmYes.onClick.AddListener(() =>
            {
                confirmPanel.SetActive(false);
                staff.Fire(firing);
            });
            staff.OnCandidatesChanged.Subscribe(_ => Refresh()).AddTo(this);
            staff.OnWorkersChanged.Subscribe(_ => Refresh()).AddTo(this);
            wallet.Cash.Subscribe(_ => Refresh()).AddTo(this);
        }

        void OnDestroy()
        {
            foreach (var face in faces.Values)
            {
                face.Release();
                Destroy(face);
            }
        }

        void OnRectTransformDimensionsChange()
        {
            var height = ((RectTransform)transform).rect.height;
            foreach (var window in windows) window.localScale = Vector3.one * Mathf.Min(1f, height / (window.rect.height + Mathf.Abs(window.anchoredPosition.y) * 2f + 40f));
        }

        void Update()
        {
            if (!managePanel.activeSelf) return;
            foreach (var row in rows) if (row.gameObject.activeSelf) row.RefreshStress();
        }

        public void Open()
        {
            gameObject.SetActive(true);
            Show(deskPanel);
        }

        void OpenHire()
        {
            picked = null;
            if (staff.Candidates.Count == 0 && staff.PostCost == 0) staff.TryPost(); // 하루 첫 공고는 무료 — 빈 창을 보여 주지 않게
            Show(hirePanel);
        }

        void Show(GameObject panel)
        {
            foreach (var each in new[] { deskPanel, hirePanel, managePanel, statsPanel }) each.SetActive(each == panel);
            confirmPanel.SetActive(false);
            Refresh();
        }

        void Refresh()
        {
            if (hirePanel.activeSelf) RefreshHire();
            if (managePanel.activeSelf) RefreshRows();
            if (confirmPanel.activeSelf && !staff.CanFire(firing)) confirmPanel.SetActive(false); // 그 사이 돈이 줄었거나 떠났다
        }

        // ── 고용 ──

        void RefreshHire()
        {
            var list = staff.Candidates;
            if (picked != null && (picked.Hired || !Contains(picked))) picked = null;
            noCandidates.SetActive(list.Count == 0);
            for (var i = 0; i < cards.Length; i++)
            {
                cards[i].gameObject.SetActive(i < list.Count);
                if (i >= list.Count) continue;
                var candidate = list[i];
                var title = $"지원자 {i + 1}";
                var face = FaceOf(staff.ModelOf(candidate));
                cards[i].Show(title, face, staff.GetHireCost(candidate), database.Staff.GetWage(candidate.Stats.Total), candidate.Hired, candidate == picked,
                    () =>
                    {
                        picked = candidate;
                        RefreshHire();
                    },
                    () => ShowStats(title, face, "직무: 미분류", candidate.Stats));
            }
            refreshCost.text = staff.PostCost == 0 ? "무료" : staff.PostCost.ToString("N0");
            refresh.interactable = wallet.Cash.CurrentValue >= staff.PostCost;
            var block = picked == null ? HireBlock.None : staff.GetBlock(picked);
            stamp.interactable = picked != null && block == HireBlock.None;
            stampLabel.text = block switch
            {
                HireBlock.Cash => "돈이 부족해요",
                HireBlock.Full => "자리가 꽉 찼어요",
                _ => "고용 도장",
            };
        }

        bool Contains(StaffCandidate candidate)
        {
            foreach (var each in staff.Candidates) if (each == candidate) return true;
            return false;
        }

        void Hire()
        {
            if (picked == null) return;
            var hired = picked;
            if (!staff.TryHire(hired, out _)) return;
            for (var i = 0; i < cards.Length && i < staff.Candidates.Count; i++) if (staff.Candidates[i] == hired) cards[i].Stamp();
        }

        // ── 관리 ──

        void RefreshRows()
        {
            var workers = staff.Workers;
            while (rows.Count < workers.Count) rows.Add(Spawn.Instantiate(rowTemplate, scroll.content));
            for (var i = 0; i < rows.Count; i++)
            {
                rows[i].gameObject.SetActive(i < workers.Count);
                if (i >= workers.Count) continue;
                var worker = workers[i];
                rows[i].Show(worker, FaceOf(worker.Model), RoleOf(worker), staff.CanFire(worker),
                    () => ShowStats(worker.DisplayName, FaceOf(worker.Model), RoleOf(worker), worker.Stats),
                    () => AskFire(worker));
            }
            noWorkers.SetActive(workers.Count == 0);
        }

        static string RoleOf(StaffWorker worker) => "직무: " + (worker.Role == StaffRole.Idle ? "미분류" : StaffRules.RoleName(worker.Role));

        void AskFire(StaffWorker worker)
        {
            firing = worker;
            var unpaid = worker.Duty.UnpaidWage > 0 ? $"\n밀린 일급 {worker.Duty.UnpaidWage:N0}원을 함께 내요" : "";
            confirmLabel.text = $"{worker.DisplayName}을(를) 해고할까요?\n<size=75%>고용금은 돌려받지 않습니다{unpaid}</size>";
            confirmPanel.SetActive(true);
        }

        // ── 능력치 ──

        void ShowStats(string title, Texture face, string role, StaffStats stats)
        {
            statsFrom = hirePanel.activeSelf ? hirePanel : managePanel;
            statsName.text = title;
            statsRole.text = role;
            statsFace.texture = face;
            statsFace.enabled = face != null;
            var values = new[] { stats.moveSpeed, stats.carry, stats.accuracy, stats.stressMax };
            for (var i = 0; i < gauges.Length; i++)
            {
                gauges[i].fill.anchorMax = new Vector2((float)values[i] / database.Staff.StatMax, 1f);
                gauges[i].value.text = $"{values[i]}/{database.Staff.StatMax}";
            }
            Show(statsPanel);
        }

        Texture FaceOf(GameObject model)
        {
            if (model == null) return null;
            if (!faces.TryGetValue(model.name, out var face)) faces[model.name] = face = new RenderTexture(FaceSize, FaceSize, 24) { name = "StaffFace", antiAliasing = 4 };
            if (!face.IsCreated()) StaffPortrait.Capture(model, face, faceBack); // 처음, 또는 앱 전환으로 그림을 잃었을 때
            return face;
        }
    }
}
