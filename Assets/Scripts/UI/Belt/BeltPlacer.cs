using System.Collections.Generic;
using APC.Cameras;
using APC.Core;
using APC.Interaction;
using APC.Logistics;
using APC.Site;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 컨베이어 벨트 설치 상태 (GDD 7.10, M18-3). B책상 `벨트` 탭 [설치]로 들어온다.
    /// 게임 멈춤 + 카메라 위에서 내려다보기 · 열린 칸(옅게) · 시설 · 벨트 · 존 자리(붉게) → Start 존 누르기(파랑) → 가로 · 세로로 0.5m씩 늘인 미리보기를
    /// 눌러 꺾임 점 → End 존 위에 오면 축에 맞춘 연결 구간을 자동으로 붙여 초록 → [저장] = 길이(m, 올림) × beltCostPerMeter 지불 · 벨트 생성.
    /// M20-4: 격자 없음 · 시설 바로 옆 허용 · 다른 벨트와 교차 금지 · 저장 때 벨트 자리 사람 밀어내기.
    /// Start · End 끝은 존 중심을 지나는 가로 · 세로 축 위에서 존 변에 붙는다 (Start는 첫 구간이 존 중심에서 나가므로 저절로, End는 가까운 변으로 꺾임 자동 추가).
    /// 끌어 그리기 (M50-11, 2026-12-15): 시작 자리(하차 팔레트 · 깔린 벨트)나 그리던 끝을 잡고 끌면 지나간 1m 칸을 그대로 따라 깔린다(`Trace`, 되돌아오면 지워짐, 막힌 곳은 `TryRoute`로 돌아감), 떼면 거기까지 고정 · End 위면 완성.
    /// 끄는 동안 화면 가장자리에 닿으면 화면이 따라간다. 다른 바닥을 끌면 화면 이동, 짧게 누르면 그 자리까지 잇기. 손가락 · 마우스 같음. PC: 이동 = 미리보기, 휠 = 줌. 모바일: 두 손가락 = 이동 · 줌.
    /// [나가기](옛 [취소]) = 저장 안 한 것 버리고 나감, [저장]해도 설치 화면은 남는다 (M20-5).
    /// [게이트] 모드 (M28-4): 벨트 칸을 누르면 게이트 설치 · 게이트를 누르면 철거. 옛 [테이블](벨트 옆 스캔 구역)은 M32-2에서 삭제.
    /// M40-2 (GDD 7.10a): 하차 팔레트에서 시작한 줄을 깔린 벨트 위에서 끝내면 합류, 깔린 벨트 위에서 시작해 분류 테이블로 끝내면 분리 —
    /// [저장] 때 그 자리에 지점(`BeltJunction`)을 만들고 깔린 구간을 둘로 자른다(`ConveyorBelt.SplitAt`). 벨트 철거는 [철거] 모드로 옮김.
    /// R6-2: 이 클래스는 설치 화면 열기 · 닫기 · 모드 · 버튼만. 입력 `BeltPointer`, 부지 판정 `BeltSiteMap`, 그리던 줄 `BeltDraft` + 길 찾기 `BeltRouter`,
    /// 바닥 그림 `BeltPreview`, 설치 · 게이트 · 철거 `BeltBuilder`.
    /// </summary>
    public sealed class BeltPlacer : MonoBehaviour
    {
        [Inject] APC.Core.Registry<APC.Interaction.InteractionZone> interactionZones; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.SharedStorage> sharedStorages; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.ConveyorBelt> conveyorBelts; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.BeltJunction> beltJunctions; // R3-1
        [Inject] APC.Core.Registry<APC.Interaction.Interactor> interactors; // R3-1
        [Inject] APC.UI.LevelUpBanner levelUpBanner; // R2-5
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Core.Wallet wallet; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Site.SiteGrid siteGrid; // R2-5
        [Inject] APC.Site.IPlacementSpace space; // R4-3 — 열린 바닥
        [Inject] APC.Core.Registry<ShelfModel> shelfModels; // 옛 Find (남김 다시 고치기)
        [Inject] Core.GameSave save; // R2-5
        [SerializeField, Tooltip("저장 · 취소 · 안내 · 비용 묶음 (꺼진 채)")] GameObject ui;
        [SerializeField] Button saveButton;
        [SerializeField] Button cancelButton;
        [SerializeField, Tooltip("선택 취소: 마지막 끌기 → … → Start 순으로 하나씩 되돌림")] Button undoButton;
        [SerializeField, Tooltip("설치 상태 동안 숨길 HUD (카메라 버튼)")] GameObject[] hideWhileActive;

        [Header("철거 확인 (M18-4)")]
        [SerializeField] GameObject removePanel;
        [SerializeField] TMP_Text removeLabel;
        [SerializeField] Button removeConfirmButton;
        [SerializeField] Button removeCancelButton;
        [SerializeField, Min(0.1f), Tooltip("누른 곳에서 벨트 경로까지 이 거리(m) 안이면 그 벨트를 고름")] float pickDistance = 1f;
        [SerializeField, Tooltip("미리보기 끝 옆 비용 숫자")] TMP_Text costLabel;
        [SerializeField, Tooltip("위쪽 안내 한 줄")] TMP_Text hintLabel;
        [SerializeField, Min(0.05f)] float cameraDuration = 0.5f;
        [SerializeField, Min(1f), Tooltip("누른 채 이만큼(px) 움직이면 화면 이동 (PC)")] float dragThreshold = 12f;
        [SerializeField, Tooltip("비용 숫자 위치 = 미리보기 끝 화면 위치 + 이만큼 (px)")] Vector2 costOffset = new(70f, 40f);

        [Header("모드")]
        [SerializeField, Tooltip("벨트 설치 모드")] Button beltModeButton;
        [SerializeField, Tooltip("게이트 모드 (M28-4, 옛 스캔 구역 버튼)"), UnityEngine.Serialization.FormerlySerializedAs("scanModeButton")] Button gateModeButton;
        [SerializeField, Tooltip("철거 모드 (M40-2): 벨트 누르기 = 철거 확인 — 벨트 모드에서 벨트 누르기는 분리 시작")] Button removeModeButton;

        [Header("색")]
        [SerializeField] Color gridColor = new(1f, 1f, 1f, 0.3f);
        [SerializeField] Color blockedColor = new(1f, 0.15f, 0.15f, 0.55f);
        [SerializeField] Color startColor = new(0.2f, 0.5f, 1f, 0.65f);
        [SerializeField] Color endColor = new(0.2f, 0.9f, 0.3f, 0.65f);
        [SerializeField] Color previewColor = new(0.35f, 0.65f, 1f, 0.55f);
        [SerializeField] Color noMoneyColor = new(1f, 0.2f, 0.2f, 0.65f);

        public bool IsActive { get; private set; }

        readonly List<bool> hiddenWasActive = new();

        CameraRig rig;
        Camera cam;
        BeltSiteMap map;
        BeltHint hint;
        BeltDraft draft;
        BeltBuilder builder;
        BeltPointer pointer;
        BeltPreview preview;
        ConveyorBelt selected;     // 철거 확인 중인 벨트

        bool gateMode; // [게이트] 모드 (M28-4)
        bool removeMode; // [철거] 모드 (M40-2)

        bool DrawMode => !gateMode && !removeMode;
        Data.LogisticsConfig Config => database.Logistics;

        void Awake()
        {
            saveButton.onClick.AddListener(Save);
            cancelButton.onClick.AddListener(Finish);
            undoButton.onClick.AddListener(Undo);
            removeConfirmButton.onClick.AddListener(ConfirmRemove);
            removeCancelButton.onClick.AddListener(CloseRemove);
            beltModeButton.onClick.AddListener(() => SetMode(false));
            gateModeButton.onClick.AddListener(() => SetMode(true));
            if (removeModeButton != null) removeModeButton.onClick.AddListener(() => SetMode(false, true));
            removePanel.SetActive(false);
            ui.SetActive(false);
        }

        /// <summary>설치 상태 시작 (B책상 `벨트` 탭 [설치]).</summary>
        public void Begin()
        {
            if (IsActive || siteGrid == null || Camera.main == null) return;
            cam = Camera.main;
            rig = cam.GetComponent<CameraRig>();
            if (rig == null) return;
            IsActive = true;
            gameManager.OpenPopup(); // 게임 멈춤 + 이동 · 상호작용 막음
            var banner = levelUpBanner; // R2-5: 옛 FindFirstObjectByType
            if (banner != null) banner.Dismiss(); // 레벨업 배너는 게임 시간 연출 → 멈추면 화면에 남음
            hiddenWasActive.Clear();
            foreach (var go in hideWhileActive)
            {
                hiddenWasActive.Add(go.activeSelf);
                go.SetActive(false);
            }

            if (map == null)
            {
                map = new BeltSiteMap(interactionZones, sharedStorages, conveyorBelts, beltJunctions, shelfModels, space, database, pickDistance);
                hint = new BeltHint(hintLabel);
                draft = new BeltDraft(map, hint, conveyorBelts, database);
                builder = new BeltBuilder(map, hint, conveyorBelts, beltJunctions, interactors, wallet, save, database);
            }
            pointer = new BeltPointer(rig, draft, dragThreshold, TryBeginStroke);
            ResetDrawing();
            map.Collect();
            preview = new BeltPreview(map, sharedStorages, conveyorBelts, Config, new BeltColors(gridColor, blockedColor, startColor, endColor, previewColor, noMoneyColor));

            rig.BeginTopDown(map.Area, cameraDuration);
            ui.SetActive(true);
            SetMode(false);
        }

        /// <summary>[벨트 설치] · [게이트] · [철거] 모드. 바꾸면 그리던 벨트 · 선택은 지운다.</summary>
        void SetMode(bool gate, bool remove = false)
        {
            gateMode = gate;
            removeMode = remove;
            ResetDrawing();
            CloseRemove();
            hint.Show(gateMode ? $"벨트 칸을 누르면 게이트 ₩{Config.BeltGateCost:N0} (플레이어만 지나감) · 게이트를 누르면 철거"
                : removeMode ? "철거할 벨트를 누르세요"
                : BeltDraft.StartHint);
        }

        /// <summary>[나가기]: 저장 안 한 그리던 벨트는 버리고 게임으로 (M20-5).</summary>
        void Finish()
        {
            if (!IsActive) return;
            IsActive = false;
            pointer.EndStroke();
            CloseRemove();
            ui.SetActive(false);
            preview.Dispose();
            preview = null;
            for (var i = 0; i < hideWhileActive.Length; i++) hideWhileActive[i].SetActive(hiddenWasActive[i]);
            rig.EndTopDown();
            gameManager.ClosePopup();
        }

        /// <summary>[저장] = 그린 벨트 설치, 설치 화면은 그대로 (M20-5). 게이트는 누를 때 바로 설치.</summary>
        void Save()
        {
            if (!DrawMode || !draft.Done) return;
            if (!builder.TryBuild(draft)) return;
            ResetDrawing();
            map.Collect(); // 새 벨트가 막는 자리 · 교차 금지에 들어감
            preview.BuildGrid();
            hint.Show("저장했어요 · 이어서 설치하거나 [나가기]");
            save?.PlacementSaved("belt");
        }

        /// <summary>
        /// [최종 형태] (M54): from 하차 팔레트의 출구(to에 가까운 것부터)에서 to 보관함까지 벨트 1줄 — 설치 화면의 그리기 · 길 찾기를 그대로 쓰고 값은 돌려준다.
        /// to에 벨트가 이미 있으면 그 벨트에 합류(7.10a) — 작업대 여러 면으로 벨트를 넣으면 작업대 안이 벨트에 둘러싸여 알바가 못 들어간다.
        /// </summary>
        public bool DebugConnect(SharedStorage from, SharedStorage to)
        {
            var opened = !IsActive;
            if (opened) Begin();
            if (!IsActive) return false;
            map.CollectExits();
            var candidates = map.Exits.FindAll(e => ReferenceEquals(BeltSiteMap.AsStart(e.Zone), from));
            var targets = new List<Vector3>();
            foreach (var belt in conveyorBelts)
            {
                if (!ReferenceEquals(belt.End, to)) continue;
                for (var i = 1; i < belt.Points.Count; i++) // 합류 자리 = 깔린 벨트 1m마다 (시작 · 끝 2m는 빼고)
                {
                    var a = belt.Points[i - 1];
                    var b = belt.Points[i];
                    for (var t = 0f; t <= Vector3.Distance(a, b); t += 1f) targets.Add(Vector3.MoveTowards(a, b, t));
                }
                var first = belt.Points[0];
                var last = belt.Points[^1];
                targets.RemoveAll(p => Vector3.Distance(p, first) < 2f || Vector3.Distance(p, last) < 2f);
            }
            if (targets.Count == 0) targets.Add(to.transform.position);
            var home = from.Center; // 몸체 가운데 (원본 R14: 피트 · 공 더미는 transform이 가장자리)
            targets.Sort((a, b) => (a - home).sqrMagnitude.CompareTo((b - home).sqrMagnitude));
            var aim = targets[0];
            candidates.Sort((a, b) => (a.Edge - aim).sqrMagnitude.CompareTo((b.Edge - aim).sqrMagnitude));
            var linked = false;
            foreach (var target in targets)
            {
                foreach (var exit in candidates)
                {
                    ResetDrawing();
                    draft.Hover(exit);
                    draft.Click();
                    draft.UpdatePreview(target);
                    draft.Click();
                    if (!draft.Done) continue;
                    wallet.Add(draft.Cost);
                    Save();
                    linked = true;
                    break;
                }
                if (linked) break;
            }
            ResetDrawing();
            if (opened) Finish();
            return linked;
        }

        void ResetDrawing()
        {
            draft.Reset();
            pointer.Reset();
            pointer.EndStroke();
        }

        void Update()
        {
            if (!IsActive) return;
            if (selected != null) // 철거 확인 창: 지도 입력 안 받음
            {
                Redraw();
                return;
            }
            pointer.Read(out var hover, out var click);
            if (hover.HasValue && rig.ScreenToGround(hover.Value, out var ground))
            {
                if (DrawMode) draft.UpdatePreview(ground);
                else draft.LastGround = ground;
            }
            if (click.HasValue && rig.ScreenToGround(click.Value, out var target))
            {
                if (gateMode)
                {
                    draft.LastGround = target;
                    builder.GateClick(target);
                }
                else if (removeMode)
                {
                    var belt = map.BeltAt(target);
                    if (belt != null) SelectForRemoval(belt);
                }
                else
                {
                    draft.UpdatePreview(target);
                    draft.Click();
                }
                pointer.EndStroke();
            }
            Redraw();
        }

        /// <summary>누른 채 움직이기 시작 (`BeltPointer`): 벨트 모드에서 누른 자리 · 그리던 끝을 잡았는가.</summary>
        bool TryBeginStroke(Vector2 position)
        {
            if (!DrawMode || !rig.ScreenToGround(position, out var ground)) return false;
            var reach = BeltDraft.GrabRadius; // 손가락 굵기(약 9mm)만큼은 화면을 줄여도 잡힌다
            if (rig.ScreenToGround(position + Vector2.right * (Screen.dpi * 0.35f), out var side)) reach = Mathf.Max(reach, Vector3.Distance(ground, side));
            return draft.BeginStroke(ground, reach);
        }

        /// <summary>선택 취소: End 확정 → 마지막 끌기(누르기) → … → Start 순으로 하나씩 되돌린다.</summary>
        void Undo() => draft.Undo(ResetDrawing);

        // ── 철거 확인 (M18-4) ─────────────────────────────────

        void SelectForRemoval(ConveyorBelt belt)
        {
            selected = belt;
            var refund = builder.CollectRemoval(belt);
            var count = builder.RemovalBelts.Count;
            var extra = count > 1 ? $"\n끊기는 벨트 {count - 1}개도 함께" : "";
            removeLabel.text = $"이 벨트를 철거할까요?{extra}\n₩{refund:N0} 돌려받음";
            removePanel.SetActive(true);
        }

        void ConfirmRemove()
        {
            if (selected == null) return;
            builder.Remove(selected);
            CloseRemove();
            map.Collect(); // 철거한 벨트 자리가 다시 비었음
            preview.BuildGrid();
            save?.PlacementSaved("belt_remove");
        }

        void CloseRemove()
        {
            selected = null;
            if (removePanel != null) removePanel.SetActive(false);
        }

        // ── 화면 ─────────────────────────────────────────────

        void Redraw()
        {
            var cost = draft.Cost;
            var affordable = wallet.Cash.CurrentValue >= cost;
            preview.Redraw(draft, DrawMode, affordable, selected != null ? builder.RemovalBelts : null);

            var path = draft.Path;
            var showCost = DrawMode && path.Count >= 2;
            costLabel.gameObject.SetActive(showCost);
            if (showCost)
            {
                costLabel.text = $"₩{cost:N0}";
                costLabel.color = affordable ? Color.white : noMoneyColor;
                costLabel.transform.position = (Vector2)cam.WorldToScreenPoint(path[^1]) + costOffset;
            }
            saveButton.interactable = DrawMode && draft.Done && affordable;
            undoButton.interactable = DrawMode && draft.Started;
            beltModeButton.interactable = gateMode || removeMode;   // 지금 모드 버튼은 눌린 채(꺼짐)
            gateModeButton.interactable = !gateMode;
            if (removeModeButton != null) removeModeButton.interactable = !removeMode;
        }
    }
}
