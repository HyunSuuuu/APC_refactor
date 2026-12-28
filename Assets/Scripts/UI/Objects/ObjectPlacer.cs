using System.Collections.Generic;
using APC.Cameras;
using APC.Core;
using APC.Site;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 오브젝트 배치 화면 (M31-5, GDD 4.3 2026-11-30): HUD [배치] 팝업의 [오브젝트] → 팝업을 닫고 3D 부지를 비스듬히 위에서(`PlacementCameraConfig`) 본다. 게임은 멈춘다.
    /// 위 = [닫기], 오른쪽 아래 = [시점 회전] · [되돌리기], 아래 = 보관함 카드 줄(테두리 = 강화 단계 흰 → 동 → 은 → 금).
    /// 적용 = 고른 오브젝트 위 [확인](✓) 아이콘 (2026-12-15 사용자, 옛 [적용] 버튼 삭제).
    /// `NewGame`은 배치 페이지(UI 문서 35, 2026-12-28)를 연결해 쓴다: 위쪽 띠 = 제목 · [배치 저장] · 닫기, 탭 3개, 보관함 목록. 바뀐 것을 모아 두었다가 [배치 저장]에서 한꺼번에 적용한다.
    /// 빈 곳을 끌면 카메라 이동, 두 손가락 · 휠 = 줌. 적용 안 한 변경이 있으면 [닫기]에서 확인창 → [버리기]면 되돌리고 나간다.
    /// R6-3: partial 4파일 → 클래스. 이 클래스 = 열기 · 닫기 · 확인창 · 카드 줄 · 안내 토스트 · 화살표. 입력 `ObjectPointer`, 편집 동작 `ObjectEditor`,
    /// 원래 자리 기록 · 적용 `ObjectEdits`, 놓기 판정 `ObjectRules`, 동선 `ObjectRoutes`, 벽 `ObjectWallGeometry` · `ObjectWallPusher`, 격자 `ObjectOverlay`, [최종 형태] `ObjectAutoFill`.
    /// </summary>
    public sealed class ObjectPlacer : MonoBehaviour, APC.Site.IObjectPlacing
    {
        [Inject] APC.Core.Registry<APC.Staff.StaffWorker> staffWorkers; // R3-1
        [Inject] APC.Core.Toasts toasts; // R5-2: 옛 정적 UI.ToastQueue
        [Inject] APC.Core.Registry<APC.Interaction.InteractionZone> interactionZones; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.SharedStorage> sharedStorages; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.ConveyorBelt> conveyorBelts; // R3-1
        [Inject] APC.Core.Registry<APC.Site.PlacedObject> placedObjects; // R3-1
        [Inject] APC.Site.SiteWalls siteWalls; // R2-5
        [Inject] APC.Site.IPlacementSpace space; // R4-3 — 몸체 · 벨트 겹침
        [Inject] PlacementLabels placementLabels; // 씬 서비스 (남김 다시 고치기)
        [Inject] APC.Site.Areas areas; // R4-1 — 놓기 판정은 공간(위치 · 구역 · 방)만 본다
        [Inject] APC.UI.LevelUpBanner levelUpBanner; // R2-5
        [Inject] APC.Core.GameManager gameMgr; // R2-5
        [Inject] APC.Site.ObjectInventory inventoryService; // R2-5
        [Inject] APC.Data.GameDatabase gameDatabase; // R2-5
        [Inject] APC.Site.SiteExpansion siteExpansion; // R2-5
        [Inject] APC.Staff.StaffService staffService; // R2-5
        [Inject] APC.Site.SiteGrid siteGrid; // R2-5
        [Inject] Core.GameSave save; // R2-5
        [Inject] SettingsPopup settings; // R2-5
        [Inject] Wallet wallet; // [판매]
        [Inject] APC.Rail.RailTrack railTrack; // 전체 맵에만 (R14) — 레일 위 · 역 자리 판정
        [Inject] APC.Core.Registry<APC.Rail.RailStation> railStations; // R14: 원본 RailStation.All
        [SerializeField, Tooltip("위 버튼 줄 · 아래 카드 줄 묶음 (꺼진 채)")] GameObject ui;
        [SerializeField] Button undoButton;
        [SerializeField] Button closeButton;
        [SerializeField, Tooltip("[시점] 카메라를 시계 방향 90° (CameraRig.RotateClockwise — HUD [↻]와 같은 회전, 나가도 유지) (M43-3)")] Button viewButton;
        [SerializeField] TMP_Text hintLabel;
        [SerializeField, Tooltip("공용 안내 메시지 — 넣으면 아래 옛 토스트 대신 쓴다")] ToastQueue notice;
        [Header("안내 토스트 (2026-12-02) — 캡슐 패널, 경고는 삼각 아이콘 · 연붉은 판 · 붉은 테두리 · 글로우")]
        [SerializeField, Tooltip("토스트 루트 (CanvasGroup · 가로 레이아웃 · 크기 맞춤)")] RectTransform toast;
        [SerializeField] Image toastBorder;
        [SerializeField] Image toastFill;
        [SerializeField] Image toastGlow;
        [SerializeField] GameObject toastWarnIcon;
        [SerializeField, Min(0.1f), Tooltip("토스트가 떠 있는 시간 (초)")] float toastSeconds = 2.2f;
        [SerializeField] Color toastFillColor = new(1f, 0.992f, 0.965f, 0.96f);
        [SerializeField] Color toastBorderColor = new(0.231f, 0.153f, 0.102f, 1f);
        [SerializeField] Color toastTextColor = new(0.231f, 0.153f, 0.102f, 1f);
        [SerializeField] Color warnFillColor = new(1f, 0.89f, 0.87f, 0.97f);
        [SerializeField] Color warnBorderColor = new(0.86f, 0.22f, 0.18f, 1f);
        [SerializeField] Color warnTextColor = new(0.55f, 0.10f, 0.07f, 1f);
        [SerializeField] Color warnGlowColor = new(1f, 0.25f, 0.2f, 0.45f);
        [SerializeField, Tooltip("보관함 카드 원본 (꺼진 채, 가로 줄 Content 아래). 자식 Frame · Icon · Name · Count")] RectTransform cardTemplate;
        [SerializeField, Tooltip("보관함이 비었을 때 안내")] TMP_Text emptyLabel;
        [SerializeField, Tooltip("배치 화면 동안 숨길 HUD")] GameObject[] hideWhileActive;
        [SerializeField, Tooltip("강화 단계 테두리 색 (1단계부터, 넘치면 마지막)")] Color[] stageColors =
        {
            Color.white, new(0.80f, 0.50f, 0.25f), new(0.78f, 0.80f, 0.86f), new(1f, 0.80f, 0.20f),
        };
        [SerializeField, Min(0.1f), Tooltip("휠 한 칸 줌 배율")] float wheelZoom = 1.12f;
        [Header("적용 안 한 변경 확인창 (3단계)")]
        [SerializeField] GameObject confirmPanel;
        [SerializeField] Button confirmYes;
        [SerializeField] Button confirmNo;

        [Header("고른 오브젝트 (2단계)")]
        [SerializeField, Tooltip("고른 오브젝트 위 [확인] [돌리기] [빼기] 아이콘 묶음")] GameObject selectPanel;
        [SerializeField, Tooltip("[확인] = 적용 + 보관함에서 꺼낸 것이면 같은 것을 하나 더 (2026-12-15 사용자)")] Button confirmButton;
        [SerializeField] Button rotateButton;
        [SerializeField] Button removeButton;
        [SerializeField, Tooltip("고른 오브젝트 화면 위치에서 패널까지 (px)")] Vector2 selectPanelOffset = new(0f, 170f);
        [SerializeField] Color okColor = new(0.25f, 0.9f, 0.35f, 0.55f);
        [SerializeField] Color badColor = new(1f, 0.2f, 0.2f, 0.6f);
        [SerializeField, Range(0f, 1f), Tooltip("작업 자리 칸 색 진하기 (오브젝트 칸 대비)")] float workAlpha = 0.45f;
        [SerializeField] Color gridLineColor = new(1f, 1f, 1f, 0.35f);
        [SerializeField, Range(0f, 0.3f), Tooltip("화면 가장자리 이만큼(비율) 안으로 끌면 카메라가 따라감")] float edgePan = 0.08f;
        [SerializeField, Min(0f), Tooltip("가장자리 따라가기 속도 (px/초)")] float edgePanSpeed = 900f;
        [SerializeField, Min(0), Tooltip("카드에서 꺼낼 때 화면 가운데에서 놓을 자리를 찾는 반경 (m, 배치 칸 0.5m씩 찾음)")] int spotSearch = 8;
        [SerializeField, Min(0), Tooltip("돌린 모양이 제자리에 안 들어가면 옆으로 옮겨 찾는 반경 (m, 배치 칸 0.5m씩 찾음, M38 `임시`)")] int rotateSearch = 3;


        [Header("배치 페이지 (UI 문서 35) — 비우면 옛 화면")]
        [SerializeField, Tooltip("[배치 저장] — 넣으면 [배치]마다가 아니라 이것을 누를 때 한꺼번에 적용")] Button saveButton;
        [SerializeField, Tooltip("저장 뒤 알림창 (UI 문서 3)")] GameObject savedPanel;
        [SerializeField] Button savedOk;
        [SerializeField, Tooltip("주요 건물 · 하위 건물 · 꾸미기 순서")] Button[] tabs;
        [SerializeField] Color tabOn, tabOff;
        [SerializeField] ScrollRect cardScroll;
        [SerializeField, Tooltip("목록이 오른쪽에 더 있을 때 > 표시")] GameObject moreMark;
        [SerializeField, Tooltip("놓을 수 있는 빈 칸 색 (투명 = 안 그림)")] Color freeColor;
        [SerializeField, Tooltip("고른 물건 테두리 색 (투명 = 안 그림)")] Color frameColor;
        [SerializeField, Tooltip("UI 문서 36: 고른 것만 처음대로")] Button cancelButton;
        [SerializeField] Button upgradeButton;
        [SerializeField] Button sellButton;
        [SerializeField, Tooltip("UI 문서 43")] ObjectUpgradePopup upgradePopup;

        int tab;
        bool Page => saveButton != null;

        System.Action pendingLeave;
        System.Action pendingCancel;

        public bool IsActive { get; private set; }

        CameraRig rig;
        readonly List<RectTransform> cards = new();
        readonly List<bool> hiddenWasActive = new();
        GameObject hiddenSettings; // 배치 화면이 끈 설정 버튼 (켜져 있던 때만)
        System.IDisposable inventorySub;
        System.Action afterEnd; // BeginWith: 닫은 뒤 (전화기로 돌아가기)
        Image hintArrow;

        ObjectRules rules;
        ObjectRoutes routes;
        ObjectEdits edits;
        ObjectEditor editor;
        ObjectPointer pointer;
        ObjectWallPusher wallPusher;
        ObjectAutoFill autoFill;
        ObjectOverlay overlay;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            HintId = null;
            HintRect = null;
        }

        /// <summary>튜토리얼 · 열림 안내: 지금 놓아야 하는 오브젝트 — 화살표가 카드 → [확인] → [닫기]를 차례로 가리킨다. null = 끔 (2026-12-14 사용자).</summary>
        public static string HintId;

        /// <summary>첫 튜토리얼 (M56-12, `튜토리얼_v2` `배치` 탭): HintId 오브젝트는 이 몸체 자리(월드 x · z)에만 놓인다 · 전화기 카드가 보관함의 무료 물건을 바로 놓기로. null = 끔.</summary>
        public static Rect? HintRect;

        /// <summary>부품은 처음 쓸 때 만든다 (주입이 끝난 뒤 — Start · 열기 · [최종 형태]).</summary>
        void EnsureParts()
        {
            if (rules != null) return;
            var walls = new ObjectWallGeometry(siteWalls, siteGrid, areas);
            rules = new ObjectRules(areas, space, placedObjects, interactionZones, gameDatabase, walls, railTrack, railStations);
            routes = new ObjectRoutes(areas, siteGrid, placedObjects, conveyorBelts, interactionZones, rules, gameDatabase);
            edits = new ObjectEdits(rules, routes, areas, placedObjects, staffWorkers, inventoryService, staffService, siteExpansion, save, this, wallet, gameDatabase.Logistics.BeltRefundRate);
            editor = new ObjectEditor(rules, edits, areas, placedObjects, inventoryService,
                new ObjectEditorView(selectPanel, removeButton, upgradeButton, sellButton, selectPanelOffset, spotSearch, rotateSearch, edgePan, edgePanSpeed), Hint, Page);
            pointer = new ObjectPointer(editor, wheelZoom);
            wallPusher = new ObjectWallPusher(rules, walls, areas, placedObjects, staffWorkers, inventoryService, toasts, gameDatabase, gameObject, () => IsActive);
            autoFill = new ObjectAutoFill(rules, routes, areas, siteGrid, placedObjects, interactionZones, inventoryService);
        }

        /// <summary>[닫기]: 적용 안 한 변경이 있으면 확인창 → [버리기]면 되돌리고 진행, [취소]면 onCancel 후 유지.</summary>
        void ConfirmLeave(System.Action leave, System.Action onCancel = null)
        {
            if (!edits.HasChanges)
            {
                leave();
                return;
            }
            pendingLeave = leave;
            pendingCancel = onCancel;
            confirmPanel.SetActive(true);
        }

        /// <summary>배치 화면을 열고 보관함의 id 하나를 바로 꺼낸다 (튜토리얼 전화기 카드, M56-12). 닫으면 onEnd.</summary>
        public void BeginWith(string id, System.Action onEnd)
        {
            Begin();
            if (!IsActive) return;
            afterEnd = onEnd;
            editor.PickCard(id, 1);
        }

        void UpdateHintArrow()
        {
            TapHint.Show(ref hintArrow, ui.transform, confirmPanel.activeSelf ? null : HintTarget());
        }

        RectTransform HintTarget()
        {
            if (HintId == null) return null;
            if (placedObjects.CountPlaced(HintId) == 0) return cards.Find(c => c.name.StartsWith(HintId + "_"));
            if (!edits.HasChanges) return (RectTransform)closeButton.transform;
            return selectPanel.activeInHierarchy ? (RectTransform)confirmButton.transform : null;
        }

        void Awake()
        {
            closeButton.onClick.AddListener(() => ConfirmLeave(End));
            undoButton.onClick.AddListener(() => editor.Revert());
            confirmYes.onClick.AddListener(() =>
            {
                confirmPanel.SetActive(false);
                var then = pendingLeave;
                pendingLeave = null;
                pendingCancel = null;
                then?.Invoke();
            });
            confirmNo.onClick.AddListener(() =>
            {
                confirmPanel.SetActive(false);
                var cancel = pendingCancel;
                pendingLeave = null;
                pendingCancel = null;
                cancel?.Invoke();
            });
            confirmPanel.SetActive(false);
            confirmButton.onClick.AddListener(() => editor.ConfirmSelected());
            rotateButton.onClick.AddListener(() => editor.RotateSelected());
            if (viewButton != null) viewButton.onClick.AddListener(() => { if (rig != null) rig.RotateClockwise(); });
            removeButton.onClick.AddListener(() => editor.RemoveSelected());
            selectPanel.SetActive(false);
            ui.SetActive(false);
            if (!Page) return;
            savedPanel.SetActive(false);
            cancelButton.onClick.AddListener(() => editor.CancelSelected());
            sellButton.onClick.AddListener(() => editor.SellSelected());
            upgradeButton.onClick.AddListener(() =>
            {
                HideToast(); // 안내 메시지가 팝업을 가리지 않게
                upgradePopup.Open(editor.Selected.GetComponent<Logistics.Shelf>(), gameDatabase.Objects.Get(editor.Selected.Id));
            });
            saveButton.onClick.AddListener(Save);
            savedOk.onClick.AddListener(() => savedPanel.SetActive(false));
            for (var i = 0; i < tabs.Length; i++)
            {
                var index = i;
                tabs[i].onClick.AddListener(() => ShowTab(index));
            }
        }

        void Save()
        {
            if (!editor.Apply()) return; // 막힌 이유는 안내 메시지로
            HideToast();
            savedPanel.SetActive(true);
        }

        void ShowTab(int index)
        {
            tab = index;
            for (var i = 0; i < tabs.Length; i++) tabs[i].image.color = i == tab ? tabOn : tabOff;
            cardScroll.StopMovement();
            cardScroll.content.anchoredPosition = Vector2.zero;
            BuildCards();
        }

        void Start()
        {
            EnsureParts();
            var grid = siteGrid;
            if (grid == null) return;
            grid.OnMoved.Subscribe(_ => wallPusher.Schedule()).AddTo(this);
            grid.OnUnlocked.Subscribe(_ => wallPusher.Schedule()).AddTo(this);
        }

        void OnDestroy()
        {
            inventorySub?.Dispose();
        }

        /// <summary>배치 화면 시작 — 지금 화면 가운데의 구역으로 카메라를 옮긴다.</summary>
        public void Begin()
        {
            if (IsActive || Camera.main == null) return;
            rig = Camera.main.GetComponent<CameraRig>();
            if (rig == null) return;
            EnsureParts();
            IsActive = true;
            placementLabels.Enter(); // 용량 글자 숨김 (2026-12-15)
            gameMgr.OpenPopup(); // 게임 멈춤 + 이동 · 상호작용 막음
            // 구역 배치 [적용]의 팝 연출(크기 0 → 1)은 멈춘 시간으로 돌아 이 화면에선 크기 0 = 빈 칸으로 보였다 → 멈춘 시간과 상관없이 다시 재생 (M42-2)
            foreach (var area in areas.All)
            {
                if (DOTween.IsTweening(area.Root)) FacilityPop.Play(area.Root, gameDatabase.Logistics.FacilityPopDuration).SetUpdate(true);
            }
            var banner = levelUpBanner; // R2-5: 옛 FindFirstObjectByType
            if (banner != null) banner.Dismiss();
            hiddenWasActive.Clear();
            foreach (var go in hideWhileActive)
            {
                hiddenWasActive.Add(go.activeSelf);
                go.SetActive(false);
            }
            // 설정 버튼도 숨김 (2026-12-13 사용자) — 씬마다 hideWhileActive에 넣지 않게 코드로
            hiddenSettings = settings != null ? settings.OpenButton : null;
            if (hiddenSettings != null && hiddenSettings.activeSelf) hiddenSettings.SetActive(false);
            else hiddenSettings = null;

            var config = gameDatabase.PlacementCamera;
            rig.ScreenToGround(new Vector2(Screen.width * 0.5f, Screen.height * 0.5f), out var center);
            if (HintRect is { } spot) center = new Vector3(spot.center.x, 0f, spot.center.y); // 튜토리얼 자리를 화면에 (M56-12)
            else if (Page) // 땅 가운데에서 시작
            {
                Bounds? land = null;
                foreach (var area in areas.Open)
                {
                    var bounds = new Bounds(area.Root.position, Vector3.zero);
                    if (land is { } sum) bounds.Encapsulate(sum);
                    land = bounds;
                }
                if (land is { } all) center = all.center;
            }
            rig.BeginTopDown(ZoneBounds(center), config.MoveDuration, config.Pitch, config.Yaw, true);

            ui.SetActive(true);
            editor.Rig = rig;
            editor.Reset();
            overlay = new ObjectOverlay(rules, areas, gameDatabase.Logistics.BeltOverlayMaterial, new ObjectOverlayColors(okColor, badColor, gridLineColor, freeColor, frameColor, workAlpha));
            edits.Begin();
            var inventory = inventoryService;
            inventorySub = inventory?.Changed.Subscribe(_ => BuildCards());
            if (Page) ShowTab(0);
            else BuildCards();
            HideToast(); // 조작 방법은 왼쪽 위 안내 패널에 늘 보임
        }

        /// <summary>[닫기] — 게임으로. 적용 안 한 변경은 되돌린다 (확인은 ConfirmLeave가 먼저 받음).</summary>
        public void End()
        {
            if (!IsActive) return;
            if (edits.HasChanges) editor.Revert();
            IsActive = false;
            placementLabels.Exit();
            confirmPanel.SetActive(false);
            if (Page) savedPanel.SetActive(false);
            pendingLeave = null;
            pendingCancel = null;
            inventorySub?.Dispose();
            inventorySub = null;
            pointer.Clear();
            editor.End();
            overlay?.Dispose();
            overlay = null;
            HideToast();
            ui.SetActive(false);
            for (var i = 0; i < hideWhileActive.Length; i++) hideWhileActive[i].SetActive(hiddenWasActive[i]);
            if (hiddenSettings != null) hiddenSettings.SetActive(true);
            hiddenSettings = null;
            rig.EndTopDown();
            gameMgr.ClosePopup();
            wallPusher.Schedule(); // 벽에 박히게 놓은 것은 배치 화면을 나간 뒤 안쪽 격자로 (ObjectWallPusher)
            var then = afterEnd;
            afterEnd = null;
            then?.Invoke();
        }

        /// <summary>그 지점이 든 모듈 칸 (없으면 그 지점 둘레 한 칸) — 카메라가 이 칸을 채운다.</summary>
        Bounds ZoneBounds(Vector3 point)
        {
            var grid = siteGrid;
            var size = gameDatabase.Site.CellSize;
            if (grid != null)
            {
                Area best = null;
                var bestDistance = float.MaxValue;
                foreach (var area in areas.Open)
                {
                    var d = (area.Root.position - point).sqrMagnitude;
                    if (d >= bestDistance) continue;
                    bestDistance = d;
                    best = area;
                }
                if (best != null) point = best.Root.position;
            }
            size *= gameDatabase.PlacementCamera.StartModules; // 줌아웃해서 시작 (2026-12-13 사용자)
            return new Bounds(new Vector3(point.x, 0f, point.z), new Vector3(size, 0f, size));
        }

        void BuildCards()
        {
            foreach (var card in cards) Destroy(card.gameObject);
            cards.Clear();
            cardTemplate.gameObject.SetActive(false);
            var inventory = inventoryService;
            var entries = inventory != null ? inventory.Entries() : new List<(Data.ObjectDefinition, int, int)>();
            if (Page) entries.RemoveAll(e => ObjectBuyPage.TabOf(e.Item1) != tab);
            if (emptyLabel != null) emptyLabel.gameObject.SetActive(entries.Count == 0);
            foreach (var (definition, stage, count) in entries)
            {
                var card = Core.Spawn.Instantiate(cardTemplate, cardTemplate.parent);
                card.gameObject.SetActive(true);
                card.name = $"{definition.id}_{stage}";
                card.Find("Frame").GetComponent<Image>().color = stageColors[Mathf.Clamp(stage - 1, 0, stageColors.Length - 1)];
                var icon = card.Find("Icon").GetComponent<Image>();
                icon.sprite = definition.icon;
                icon.enabled = definition.icon != null;
                card.Find("Name").GetComponent<TMP_Text>().text = stage > 1 ? $"{definition.displayName} {stage}단계" : definition.displayName;
                card.Find("Count").GetComponent<TMP_Text>().text = $"×{count}";
                var id = definition.id;
                card.GetComponent<Button>().onClick.AddListener(() => editor.PickCard(id, stage));
                cards.Add(card);
            }
        }

        /// <summary>안내 토스트: 팝 → toastSeconds 뒤 사라짐. warn = 경고 모양 (삼각 아이콘 · 연붉은 판 · 붉은 테두리 · 글로우).</summary>
        void Hint(string text, bool warn = false)
        {
            if (notice != null)
            {
                notice.ShowNow(text);
                return;
            }
            text = text.Replace(" — ", "\n"); // 문장 사이는 하이픈 대신 줄바꿈 (2026-12-02)
            if (hintLabel != null)
            {
                hintLabel.text = text;
                hintLabel.color = warn ? warnTextColor : toastTextColor;
            }
            if (toast == null) return;
            if (toastFill != null) toastFill.color = warn ? warnFillColor : toastFillColor;
            if (toastBorder != null) toastBorder.color = warn ? warnBorderColor : toastBorderColor;
            if (toastGlow != null)
            {
                toastGlow.gameObject.SetActive(warn);
                toastGlow.color = warnGlowColor;
            }
            if (toastWarnIcon != null) toastWarnIcon.SetActive(warn);

            var group = toast.GetComponent<CanvasGroup>();
            toast.gameObject.SetActive(true);
            LayoutRebuilder.ForceRebuildLayoutImmediate(toast);
            // 캡슐 끝 = 높이를 지름으로 하는 반원 (HUD_Capsule 32px · HUD_Glow 64px 기준)
            var height = toast.rect.height;
            if (toastBorder != null) toastBorder.pixelsPerUnitMultiplier = 32f / height;
            if (toastFill != null) toastFill.pixelsPerUnitMultiplier = 32f / Mathf.Max(1f, height - 8f);
            if (toastGlow != null) toastGlow.pixelsPerUnitMultiplier = 64f / (height + 48f);
            toast.DOKill();
            if (group != null) group.DOKill();
            toast.localScale = Vector3.one * 0.9f;
            if (group != null) group.alpha = 0f;
            var seq = DOTween.Sequence()
                .Append(toast.DOScale(1f, 0.22f).SetEase(Ease.OutBack))
                .AppendInterval(toastSeconds)
                .SetTarget(toast)
                .SetUpdate(true)
                .SetLink(gameObject)
                .OnComplete(() => toast.gameObject.SetActive(false));
            if (group != null)
            {
                seq.Insert(0f, group.DOFade(1f, 0.15f));
                seq.Append(group.DOFade(0f, 0.25f));
            }
        }

        void HideToast()
        {
            if (notice != null) notice.Hide();
            if (toast == null) return;
            toast.DOKill();
            toast.gameObject.SetActive(false);
        }

        void Update()
        {
            if (!IsActive) return;
            UpdateHintArrow();
            if (Page) moreMark.SetActive(cardScroll.content.rect.width + cardScroll.content.anchoredPosition.x > cardScroll.viewport.rect.width + 1f);
            if (confirmPanel.activeSelf || Page && savedPanel.activeSelf) return; // 확인창: 지도 입력 안 받음
            pointer.Read(rig);
            overlay.DrawFree(editor.Selected, placedObjects.Count);
            overlay.Draw(editor.Selected, edits.BlockedRects);
            editor.PlaceSelectPanel();
        }

        // ── 디버그 [최종 형태] (2026-12-03) ─────────────────────

        /// <summary>
        /// 디버그 [최종 형태]: 열린 칸(빈 바닥 포함, M53-10)마다 1m 칸을 훑으며 ids를 돌아가며 놓는다 (id마다 counts개까지, 돈 없음 · 보관함에 있으면 거기서 꺼냄).
        /// 판정은 배치 화면과 같고 놓을 때마다 동선 검사 (`ObjectAutoFill`). only = 그 구역에만. 놓은 수.
        /// </summary>
        public int DebugFill(IReadOnlyList<string> ids, IReadOnlyList<int> counts, Area only = null, bool fromEnd = false)
        {
            EnsureParts();
            return autoFill.Fill(ids, counts, only, fromEnd);
        }

        /// <summary>[최종 형태] 정해진 자리에 하나 (M54 분류 작업대): 못 놓으면 null. 동선 검사는 뒤에 오는 DebugFill이 한다.</summary>
        public GameObject DebugPlaceAt(string id, Vector3 point, float yaw)
        {
            EnsureParts();
            return autoFill.PlaceAt(id, point, yaw);
        }

        GameObject APC.Site.IObjectPlacing.PlaceAt(string id, Vector3 point, float yaw, out string why)
        {
            EnsureParts();
            return autoFill.PlaceAt(id, point, yaw, out why);
        }
        void APC.Site.IObjectPlacing.MoveTo(Transform placed, Vector3 to) => DebugMoveTo(placed, to);

        /// <summary>디버그 (전체 맵 최종 형태, 원본 R14): 놓인 오브젝트를 검사 없이 그 자리로 옮긴다 (그 구역에 딸리게). 부른 뒤 `SiteGrid.NotifyMoved`.</summary>
        public void DebugMoveTo(Transform placed, Vector3 to)
        {
            var module = areas.At(to);
            placed.SetParent(module != null ? module.Content : null, true);
            placed.position = to;
        }
    }
}
