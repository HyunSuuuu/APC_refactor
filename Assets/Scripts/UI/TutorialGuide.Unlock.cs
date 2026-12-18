using System;
using System.Collections;
using System.Collections.Generic;
using APC.Core;
using APC.Site;
using UnityEngine;

namespace APC.UI
{
    /// <summary>
    /// 열림 안내 (M48, `튜토리얼_1` `열림 목록` · `열림 단계`): 새로 열리는 모듈 · 오브젝트 · 기능 · 지역마다 짧은 튜토리얼.
    /// 첫 튜토리얼이 끝난 뒤(또는 세이브를 이어 하면) 0.5초마다 목록을 순서대로 보고, 열린(레벨 + 돈 조건) 첫 안내를 돌린다 — 한 번에 하나, 같이 열리면 목록 순서.
    /// 잠금은 첫 튜토리얼과 같다(그 컴퓨터 탭만 · 닫기 · HUD 카메라 버튼, 걷기 자유), 게임 시간은 흐른다(첫 단계 강조만 잠깐 멈춤).
    /// 이미 가진 것(`Owned`)은 해 본 것으로 치고 건너뛴다(옛 세이브). 끝낸 안내 키는 세이브 `progress.guides`. 같은 안내 두 번째부터는 `Short`.
    /// </summary>
    public sealed partial class TutorialGuide
    {
        sealed class Unlock
        {
            public string Id;                 // 엑셀 번호 (E02 …)
            public Func<bool> Opened;         // 열리는 순간 = 레벨 조건 + 돈 조건
            public Func<bool> Owned;          // 이미 가진 것 = 해 본 것 (null = 없음)
            public Func<List<Step>> Steps;    // 처음
            public Func<List<Step>> Short;    // 같은 Id를 해 본 뒤 (null = Steps)
            public Func<string> Key;          // 다시 열리는 안내의 저장 키 (예: E10@2). null = Id
        }

        static readonly HashSet<string> doneGuides = new();
        string currentUnlock; // 돌리는 중인 안내의 키 (null = 없음)

        /// <summary>세이브: 끝낸 열림 안내 키.</summary>
        public static List<string> ExportGuides() => new(doneGuides);

        public static void RestoreGuides(List<string> keys)
        {
            doneGuides.Clear();
            if (keys != null) doneGuides.UnionWith(keys);
        }

        /// <summary>디버그 [최종 형태]: 지금 레벨 · 장의 열림 안내를 모두 끝낸 것으로 친다.</summary>
        public void SkipGuides()
        {
            foreach (var u in CreateUnlocks())
            {
                var key = u.Key?.Invoke() ?? u.Id;
                if (key != null) doneGuides.Add(key);
            }
        }

        /// <summary>지금 열림 안내를 돌리는 중인가 (디버그 메뉴 표시).</summary>
        public string CurrentUnlock => currentUnlock;

        bool SeenBefore(string id)
        {
            foreach (var key in doneGuides)
            {
                if (key == id || key.StartsWith(id + "@")) return true;
            }
            return false;
        }

        IEnumerator RunUnlocks()
        {
            var list = CreateUnlocks();
            var wait = new WaitForSecondsRealtime(0.5f);
            while (true)
            {
                yield return wait;
                if (startStage == int.MaxValue && siteExpansion != null)
                {
                    startStage = siteExpansion.Stage.CurrentValue; // 세이브를 불러온 뒤
                    startLevel = Level();
                }
                if (Disabled || GameManager.Instance.State.CurrentValue != GameState.Playing) continue; // 팝업 · 연출 중엔 시작 안 함
                Unlock next = null;
                string nextKey = null;
                foreach (var u in list)
                {
                    var key = u.Key?.Invoke() ?? u.Id;
                    if (key == null || doneGuides.Contains(key) || !u.Opened()) continue;
                    if (u.Owned != null && u.Owned())
                    {
                        doneGuides.Add(key); // 이미 가짐 = 해 본 것
                        continue;
                    }
                    next = u;
                    nextKey = key;
                    break;
                }
                if (next == null) continue;

                currentUnlock = nextKey;
                var steps = SeenBefore(next.Id) && next.Short != null ? next.Short() : next.Steps();
                LockCameraButtons();
                yield return RunSteps(steps, false, null);
                EndUnlock();
            }
        }

        /// <summary>지금 안내를 끝낸 것으로 저장하고 잠금 · 배너를 푼다.</summary>
        void EndUnlock()
        {
            if (currentUnlock != null) doneGuides.Add(currentUnlock);
            currentUnlock = null;
            stepIndex = -1;
            ShowGlow(null);
            ModulePanel.ClearDragHint();
            ObjectPlacer.HintId = null;
            if (contractPopup != null)
                contractPopup.SetTutorialTab(null);
            UnlockCameraButtons();
            GuideArrow.TutorialTarget = null;
            bannerOn = false;
        }

        List<Unlock> CreateUnlocks()
        {
            // 목록 순서 = 같이 열릴 때 순서 (튜토리얼_1 `열림 목록` F칸: 넓히기 E10 · E11 → 그 레벨 안내 → E22 알림)
            // E01 상차 트럭 더 사기 · E09 상하차 설비는 뺌 (M46-5 · GDD 18장 99, 2026-12-11 사용자)
            var db = GameManager.Instance.Database;
            var staff = staffService;
            return new List<Unlock>
            {
                // ── Lv.1 (M48-2) ──
                new()
                {
                    Id = "E10", // 저금통 — 넓히기 조건(번 돈)이 된 순간, 장마다 (2번째부터 1단계)
                    Key = () => siteExpansion != null && siteExpansion.Pad != null ? "E10@" + siteExpansion.Stage.CurrentValue : null,
                    Opened = () => siteExpansion.EarnedReady,
                    Owned = () => siteExpansion.Pad.Paid > 0, // 이미 넣기 시작함 (옛 세이브)
                    Steps = () => new List<Step>
                    {
                        TapStep("저금통이 켜졌어요! (화면을 누르세요)", Pad),
                        PaidStep("서 있으면 돈이 들어가요 — 저금통 앞에 서세요"),
                        TapStep("다 채우면 땅이 넓어져요 (화면을 누르세요)", Pad),
                    },
                    Short = () => new List<Step> { TapStep("저금통이 켜졌어요! 다 채우면 땅이 넓어져요 (화면을 누르세요)", Pad) },
                },
                new()
                {
                    Id = "E11", // 넓히기 (레벨 업) — 저금통이 다 차서 장이 오른 직후 (넓히는 연출은 SiteExpansion이 먼저 함)
                    Key = () => siteExpansion != null && siteExpansion.Stage.CurrentValue >= 2 ? "E11@" + siteExpansion.Stage.CurrentValue : null,
                    Opened = () => siteExpansion != null && siteExpansion.Stage.CurrentValue >= 2, // 1장에서 열리면 키 "E11"로 끝나 2장이 짧게 나옴
                    Owned = () => siteExpansion.Stage.CurrentValue <= startStage, // 이번 실행 전에 이미 넓힌 장 (옛 세이브)
                    Steps = () => new List<Step>
                    {
                        TapStep("땅이 넓어졌어요! (화면을 누르세요)", null),
                        NewCellStep("새 바닥에 물건을 놓을 수 있어요 (화면을 누르세요)"),
                    },
                    Short = () => new List<Step> { NewCellStep("땅이 넓어졌어요! 새 바닥에 물건을 놓아요 (화면을 누르세요)") },
                },
                new()
                {
                    Id = "E08", // 쓰레기 — M53-6: '소파 앞 쓰레기가 처음 가득 찼을 때' (옛 M49 휴게실 바닥 가득)
                    Opened = () => FullRestArea() != null,
                    Steps = () => new List<Step>
                    {
                        TapStep("소파 앞 쓰레기가 쌓이면 그 소파에서 덜 쉬어요 (화면을 누르세요)", FullRestArea),
                        new()
                        {
                            Message = "지나가면 주워요 — 쓰레기 옆을 걸어요",
                            Target = () => Find<Staff.RestTrash>(_ => true),
                            Done = () => Staff.RestTrash.Carried > 0 || Find<Staff.RestTrash>(_ => true) == null,
                        },
                        new()
                        {
                            Message = "쓰레기통 앞에 서 있으면 버려요",
                            Target = () => Find<Staff.TrashBinZone>(_ => true),
                            Done = () => Staff.RestTrash.Carried == 0,
                        },
                    },
                },
                new()
                {
                    Id = "E02", // 사무실 (자세히)
                    Opened = () => true, // M52: 사무실은 3 × 1 사무실 모듈에 처음부터 있음 — 컴퓨터 안내만
                    Steps = () => new List<Step>
                    {
                        DeskStep("여기서 물건을 키워요 — 센터 모형 탁자 앞에 서세요", ContractPopup.Desk.Office),
                    },
                },
                new()
                {
                    Id = "E03", // 선반 강화 (자세히)
                    Opened = () => Find<Logistics.Shelf>(_ => true) != null && CashAtLeast(db.Economy.ShelfStageCosts[0]),
                    Owned = () => UpgradedShelf() != null,
                    Steps = () => new List<Step>
                    {
                        DeskStep("선반을 키울 수 있어요 — 센터 모형 탁자 앞에 서세요", ContractPopup.Desk.Office, ContractPopup.Tab.Facility),
                        new() { Message = "선반마다 따로 올려요 — 선반 하나를 [올리기]", Done = () => UpgradedShelf() != null },
                        TapStep("상자가 더 많이 들어가요 (화면을 누르세요)", UpgradedShelf),
                    },
                },
                new()
                {
                    Id = "E04", // 사장 강화 (자세히) — 사장실 [스탯]
                    Opened = () => CashAtLeast(Mathf.Min(db.Player.CarrySteps[0].cost, db.Player.SpeedSteps[0].cost)),
                    Owned = BossUpgraded,
                    Steps = () => new List<Step>
                    {
                        DeskStep("사장님도 강해질 수 있어요 — 컴퓨터 앞에 서세요", ContractPopup.Desk.Boss, ContractPopup.Tab.Upgrade),
                        new() { Message = "한 번에 더 많이 들어요 — [적재량]을 올려요", Done = BossUpgraded },
                        TapStep("걷기 · 일 속도도 올릴 수 있어요 (화면을 누르세요)", null),
                    },
                },
                new()
                {
                    Id = "E05", // 인사 담당실 · 알바 고용 (자세히)
                    Opened = () => CashAtLeast(db.Staff.GetHireCost(12)), // 고용금 = 능력치 합 평균 12 기준 (레벨디자인 '알바 고용금 (평균)'). M52: 인사 담당실도 3 × 1 사무실에 처음부터 있음
                    Owned = () => staff != null && staff.Workers.Count > 0,
                    Steps = () =>
                    {
                        var hired = 0;
                        var assigned = 0;
                        return new List<Step>
                        {
                            DeskStep("후보 3명이 와요 — 인사 책상 앞에 서세요", ContractPopup.Desk.Hr, ContractPopup.Tab.Hire),
                            new()
                            {
                                Message = "능력치를 보고 골라요 — 1명을 고용해요",
                                Begin = () => hired = staff.Workers.Count,
                                Done = () => staff.Workers.Count > hired,
                            },
                            new()
                            {
                                Message = "일할 곳을 정해요 — [배치]에서 직무 칸으로 끌어요",
                                Begin = () =>
                                {
                                    assigned = Staff.StaffService.Assigned;
                                    contractPopup.SetTutorialTab(ContractPopup.Tab.Roster);
                                },
                                Done = () => Staff.StaffService.Assigned > assigned,
                            },
                            TapStep("일급은 하루마다 나가요 (화면을 누르세요)", NewestWorker),
                        };
                    },
                },
                new()
                {
                    Id = "E06", // 휴게 · 스트레스 (자세히) — M53-3: 휴게실 모듈 없음, 소파 = 부지 어디든
                    Opened = () => staff != null && staff.Workers.Count > 0 && CanGet("Sofa"), // 시작 세트에 소파 1 무료 (M56-11)
                    Owned = () => PlacedObject.CountPlaced("Sofa") > 0,
                    Steps = () => new List<Step>
                    {
                        ObjectTabStep("알바가 쉬는 곳이에요 — 소파를 빈 바닥에 놓아요", "Sofa"),
                        TapStep("일하면 스트레스가 쌓여요 (화면을 누르세요)", NewestWorker),
                        TapStep("쉬면 다시 줄어요 (화면을 누르세요)", () => Find<Staff.RestSeat>(_ => true)),
                    },
                },
                new()
                {
                    Id = "E07", // 휴게 물건 강화 (짧게)
                    Opened = () => Find<Staff.RestSeat>(_ => true) != null && CashAtLeast(db.Economy.RestStageCosts[0]),
                    Owned = () => Find<Staff.RestSeat>(s => s.Stage >= 2) != null,
                    Steps = () => new List<Step>
                    {
                        DeskStep("쉼 물건도 키워요 — 센터 모형 탁자 앞에 서세요", ContractPopup.Desk.Office, ContractPopup.Tab.Facility),
                        new() { Message = "[설비]에서 휴게 물건 하나를 올려요", Done = () => Find<Staff.RestSeat>(s => s.Stage >= 2) != null },
                    },
                },

                // ── Lv.2 (M48-3) — 엑셀의 '스캔'은 지금 '분류'(M45) ──
                new()
                {
                    Id = "E12", // 옮기기 (짧게)
                    Opened = () => Level() >= 2 && (doneGuides.Contains("E11@2") || startStage >= 2),
                    Owned = () => startStage >= 2, // 이번 실행 전에 Lv.2가 됨 (옛 세이브)
                    Steps = () => new List<Step>
                    {
                        DeskStep("놓인 것을 옮길 수 있어요 — 센터 모형 탁자 앞에 서세요", ContractPopup.Desk.Office, ContractPopup.Tab.Module),
                        new()
                        {
                            Message = "옮기는 건 무료예요 — 끌어서 옮기고 [적용] (안 옮기려면 닫기)",
                            Begin = () => contractPopup.SetTutorialTab(null),
                            Done = () => !contractPopup.IsOpen && !Placing(),
                        },
                    },
                },
                new()
                {
                    Id = "E13", // 새 지역 초록 (자세히)
                    Opened = () => Level() >= Region(1).UnlockLevel && doneGuides.Contains("E12"),
                    Owned = () => RegionReady(1),
                    Steps = () => new List<Step>
                    {
                        TapStep($"새 지역 '{Region(1).DisplayName}'{Josa(Region(1).DisplayName, "이", "가")} 열렸어요 (화면을 누르세요)", null),
                        TapStep("이제 색이 섞여 와요 (화면을 누르세요)", () => StorageOf(Logistics.StorageKind.Pallet, _ => true)),
                        TapStep("색을 나누려면 분류가 필요해요 (화면을 누르세요)", () => DeskPc(ContractPopup.Desk.Phone)),
                    },
                },
                new()
                {
                    Id = "E14", // 분류 (옛 스캔, 자세히) — M54-1: 분류 모듈 → 분류 작업대 오브젝트
                    Opened = () => doneGuides.Contains("E13") && Level() >= ObjectLevel(SortStationId) && CanGet(SortStationId),
                    Owned = SortBuilt,
                    Steps = () => new List<Step>
                    {
                        ObjectTabStep("색을 나눠 주는 곳이에요 — 분류 작업대를 사서 빈 바닥에", SortStationId),
                        new()
                        {
                            Message = "하차 상자를 임시 보관함에 놓아요",
                            Begin = () => contractPopup.SetTutorialTab(null),
                            Target = () => StorageOf(Logistics.StorageKind.Scan, _ => true),
                            Done = () => StorageOf(Logistics.StorageKind.Scan, s => s.Stored > 0) != null || SortedAny() != null,
                        },
                        new()
                        {
                            Message = "분류 자리에 서 있으면 1개씩 분류돼요",
                            Target = () => StorageOf(Logistics.StorageKind.Scan, _ => true),
                            Done = () => SortedAny() != null,
                        },
                        TapStep("색마다 나뉘어 모여요 (화면을 누르세요)", SortedAny),
                    },
                },
                new()
                {
                    Id = "E15", // 초록 상차 · 초록 선반 (자세히) — 끝나야 초록 상자가 섞여 온다 (SharedStorage.PickInboundItem)
                    Opened = () => SortBuilt() && Level() >= LoadOf(1).unlockLevel && CashAtLeast(LoadPrice(1) + ShelfPrice(1)),
                    Owned = () => RegionReady(1),
                    Steps = () => new List<Step>
                    {
                        LoadStep($"{Region(1).DisplayName} 트럭이 오는 곳 — 상차 {Region(1).DisplayName}{Josa(Region(1).DisplayName, "을", "를")} 사서 오른쪽 벽에", 1),
                        ShelfStep($"{Region(1).DisplayName} 선반을 놓아요 — 사서 빈 바닥에", 1),
                        new()
                        {
                            Message = "같은 색만 같이 들어요 — 색 칸의 상자를 그 색 선반에",
                            Begin = () => contractPopup.SetTutorialTab(null),
                            Target = () => Find<Logistics.Shelf>(s => s.Item == Region(1).Items[0]),
                            Done = () => Find<Logistics.Shelf>(s => s.Item == Region(1).Items[0] && s.Count.CurrentValue > 0) != null,
                        },
                    },
                },
                new()
                {
                    Id = "E16", // 컨베이어 벨트 (짧게)
                    Opened = () => SortBuilt() && Level() >= db.Logistics.BeltUnlockLevel && CashAtLeast(BeltPrice),
                    Owned = () => Logistics.ConveyorBelt.All.Count > 0,
                    Steps = () => new List<Step>
                    {
                        DeskStep("상자를 나르는 벨트예요 — 센터 모형 탁자 앞에 서세요", ContractPopup.Desk.Office, ContractPopup.Tab.Belt),
                        new()
                        {
                            Message = "하차에서 분류 작업대 임시 보관함까지 이어요",
                            Target = () => Placing() ? null : DeskPc(ContractPopup.Desk.Office),
                            Done = () => Logistics.ConveyorBelt.All.Count > 0 && !Placing(),
                        },
                        new()
                        {
                            Message = "올리면 저절로 가요 — 벨트 시작점에 상자를 올려요",
                            Begin = () => contractPopup.SetTutorialTab(null),
                            Target = () => Logistics.ConveyorBelt.All.Count > 0 ? Logistics.ConveyorBelt.All[0].transform : null,
                            Done = () => Logistics.ConveyorBelt.CountOnBelts(_ => true, _ => true) > 0,
                        },
                    },
                },
                new()
                {
                    Id = "E17", // 상차 트럭 강화 2단계 (자세히) — 3 · 4단계는 E22 알림. M56-5: 모든 트럭 같이
                    Opened = () => GameManager.Instance.Upgrades.LoadTrucks > 0 && GameManager.Instance.Upgrades.LoadStage == 1 && Level() >= db.Player.TruckSteps[1].unlockLevel && CashAtLeast(db.Player.TruckSteps[1].cost),
                    Owned = () => GameManager.Instance.Upgrades.LoadStage >= 2,
                    Steps = () => new List<Step>
                    {
                        DeskStep("트럭을 키울 수 있어요 — 센터 모형 탁자 앞에 서세요", ContractPopup.Desk.Office, ContractPopup.Tab.Truck),
                        new() { Message = "상차 트럭 전체가 같이 올라요 — [강화]", Done = () => GameManager.Instance.Upgrades.LoadStage >= 2 },
                        TapStep("더 많이 싣고 더 빨리 와요 (화면을 누르세요)", () => Find<Logistics.OutboundBay>(_ => true)),
                    },
                },
                new()
                {
                    Id = "E18", // 꾸미기 (짧게, 안 사도 됨) — Lv.2 안내가 다 끝난 뒤
                    Opened = () => Level() >= 2 && AllDone("E12", "E13", "E14", "E15", "E16", "E17") && CashAtLeast(CheapestDecor()),
                    Owned = () => DecorPlaced(),
                    Steps = () => new List<Step>
                    {
                        DeskStep("센터를 꾸며 봐요 — 주문 전화기 앞에 서세요", ContractPopup.Desk.Phone, ContractPopup.Tab.Decor),
                        new()
                        {
                            Message = "보기만 하는 물건이에요 — 놓거나 닫아요",
                            Begin = () => contractPopup.SetTutorialTab(null),
                            Done = () => !contractPopup.IsOpen && !Placing(),
                        },
                    },
                },
                NewRegion(2),
                NewRegion(3),
                MoreInbound(),
                new()
                {
                    Id = "E21", // 지게차 (자세히) — M53-4: 지게차 = 주차 자리 오브젝트 1개 = 1대
                    Opened = () => Level() >= ObjectLevel(ForkliftId) && CanGet(ForkliftId),
                    Owned = () => siteExpansion.Forklifts > 0,
                    Steps = () => new List<Step>
                    {
                        // M56-8: 지게차는 주문 전화기 [트럭]에서 산다 → 보관함 → 모형 탁자 [배치]에서 놓기
                        BuyPlaceStep("지게차예요 — 전화기 [트럭]에서 사서 빈 바닥에", ForkliftId, ContractPopup.Tab.Truck, () => Site.PlacedObject.CountPlaced(ForkliftId) > 0),
                        new()
                        {
                            // M50-1: 지게차 직무 없음 → 열쇠 HUD에서 보관 · 상차 알바에게 열쇠
                            Message = "[지게차] 열쇠 버튼을 누르고 보관 · 상차 알바 머리 위 칸을 눌러요",
                            Done = ForkliftAssigned,
                        },
                        TapStep("같은 색을 한꺼번에 옮겨요 (화면을 누르세요)", () => Find<Staff.ForkliftYard>(_ => true)),
                    },
                },
                new()
                {
                    Id = "E22", // 최대 개수 · 단계만 늘어난 것 (짧게) — 목록 맨 끝 = 그 레벨 안내가 다 끝난 뒤
                    Key = () => "E22@" + Level(),
                    Opened = () => Level() >= 2 && Gains(Level()) != null,
                    Owned = () => Level() <= startLevel,
                    Steps = () => new List<Step> { TapStep($"새로 생겼어요 — {Gains(Level())} (화면을 누르세요)", () => DeskPc(ContractPopup.Desk.Phone)) },
                },
            };
        }

        /// <summary>E19 새 지역 (파랑 · 보라, 짧게) — 그 색 상차 + 그 색 선반. 두 번째 지역부터 알림 없이.</summary>
        Unlock NewRegion(int i) => new()
        {
            Id = "E19",
            Key = () => "E19@" + i,
            Opened = () => Level() >= Math.Max(Region(i).UnlockLevel, LoadOf(i).unlockLevel) && CashAtLeast(LoadPrice(i) + ShelfPrice(i)),
            Owned = () => RegionReady(i),
            Steps = () => new List<Step>
            {
                TapStep($"새 지역 '{Region(i).DisplayName}'{Josa(Region(i).DisplayName, "이", "가")} 열렸어요 (화면을 누르세요)", null),
                LoadStep($"상차 {Region(i).DisplayName}{Josa(Region(i).DisplayName, "을", "를")} 사서 오른쪽 벽에", i),
                ShelfStep($"{Region(i).DisplayName} 선반도 놓아요 — 사서 빈 바닥에", i),
            },
            Short = () => new List<Step>
            {
                LoadStep($"새 지역 '{Region(i).DisplayName}' — 상차 {Region(i).DisplayName}{Josa(Region(i).DisplayName, "을", "를")} 사서 오른쪽 벽에", i),
                ShelfStep($"{Region(i).DisplayName} 선반도 놓아요 — 사서 빈 바닥에", i),
            },
        };

        /// <summary>E20 하차 하나 더 (짧게, 하차 트럭은 사지 않음). M53-10: 하차 = 왼쪽 벽 오브젝트 — 두 번째 하차가 열리면 한 번.</summary>
        Unlock MoreInbound() => new()
        {
            Id = "E20",
            Opened = () => Level() >= ObjectLevel(UnloadId) && CanGet(UnloadId),
            Owned = () => PlacedObject.CountPlaced(UnloadId) >= 2,
            Steps = () => new List<Step>
            {
                ObjectTabStep("하차장을 하나 더 — 사서 왼쪽 벽에", UnloadId, 2),
                TapStep("트럭 줄이 하나 더 생겨요 (화면을 누르세요)", () => Logistics.InboundBay.All.Count > 1 ? Logistics.InboundBay.All[^1].transform : null),
            },
        };

        /// <summary>받침 있으면 a(을 · 이), 없으면 b(를 · 가) — 지역 이름(초록 · 파랑 · 보라)이 바뀌어도 맞게.</summary>
        string Josa(string word, string a, string b)
        {
            var c = string.IsNullOrEmpty(word) ? ' ' : word[^1];
            return c >= '가' && c <= '힣' && (c - 0xAC00) % 28 != 0 ? a : b;
        }

        const string ForkliftId = "Forklift"; // 지게차 주차 자리 오브젝트 (M53-4)
        const string SortStationId = Staff.StaffService.SortStationId; // 분류 작업대 오브젝트 (M54-1)

        bool SortBuilt() => Site.PlacedObject.CountPlaced(SortStationId) > 0;

        int ObjectLevel(string id) => GameManager.Instance.Database.Objects.Get(id)?.unlockLevel ?? int.MaxValue;

        int ObjectPrice(string id) => GameManager.Instance.Objects.PriceOf(id); // 다음 1개 값 (M56-4)

        bool ForkliftAssigned()
        {
            foreach (var w in staffService.Workers)
            {
                if (w != null && w.HasKey) return true; // 열쇠 (M50-1)
            }
            return false;
        }

        /// <summary>
        /// E22 말풍선: 그 레벨에서 최대 개수 · 단계만 늘어난 것 (예 `보관 +2 · 휴게실 +1 · 선반 +2 · 상차 트럭 3단계`). 없으면 null.
        /// 따로 안내가 있는 것(상차 · 하차 · 지게차 구역 · 분류, 트럭 2단계)은 뺀다.
        /// </summary>
        string Gains(int level)
        {
            var db = GameManager.Instance.Database;
            var parts = new List<string>();
            var groups = new HashSet<string>();
            foreach (var o in db.Objects.Objects)
            {
                if (o.maxPerLevel == null || o.maxPerLevel.Length < level || level < 2) continue;
                var more = o.maxPerLevel[level - 1] - o.maxPerLevel[level - 2];
                if (more <= 0 || (!string.IsNullOrEmpty(o.limitGroup) && !groups.Add(o.limitGroup))) continue;
                parts.Add($"{(o.limitGroup == "Shelf" ? "선반" : o.displayName)} +{more}"); // 선반 4색은 합계 하나 (M46-10)
            }
            var steps = db.Player.TruckSteps;
            for (var k = 2; k < steps.Length; k++)
            {
                if (steps[k].unlockLevel == level) parts.Add($"트럭 {k + 1}단계"); // 상 · 하차 같은 표 (M56-7)
            }
            return parts.Count > 0 ? string.Join(" · ", parts) : null;
        }

        int startStage = int.MaxValue; // 열림 안내를 시작할 때의 장 (그 전 넓히기는 해 본 것)
        int startLevel = int.MaxValue; // 열림 안내를 시작할 때의 레벨 (그 전 E22 알림은 해 본 것)

        const int BeltPrice = 200; // 벨트 몇 m 값쯤 (₩15/m, M56-4) — 실제는 길이마다라 대략 `임시`

        int Level() => GameManager.Instance.Level.Level.CurrentValue;

        Data.CompanyDefinition Region(int index) => GameManager.Instance.Database.Companies[index];

        int ShelfPrice(int index) => ShelfOf(index) is { } d ? GameManager.Instance.Objects.PriceOf(d) : 0;

        int LoadPrice(int index) => LoadOf(index) is { unlockLevel: < int.MaxValue } d ? GameManager.Instance.Objects.PriceOf(d) : int.MaxValue / 2;

        /// <summary>그 지역 색 선반 (선반 묶음 `Shelf`).</summary>
        Data.ObjectDefinition ShelfOf(int index) => ObjectOf(index, o => o.limitGroup == "Shelf");

        /// <summary>그 지역 색 상차 = 오른쪽 벽 오브젝트 (M53-8 색마다 카드). 없으면 못 여는 값.</summary>
        Data.ObjectDefinition LoadOf(int index) => ObjectOf(index, o => o.mount == Data.WallMount.Right) ?? new Data.ObjectDefinition { unlockLevel = int.MaxValue, price = int.MaxValue / 2 };

        Data.ObjectDefinition ObjectOf(int index, Predicate<Data.ObjectDefinition> match)
        {
            foreach (var o in GameManager.Instance.Database.Objects.Objects)
            {
                if (o.company == Region(index) && match(o)) return o;
            }
            return null;
        }

        /// <summary>그 지역이 다 갖춰졌나 = 그 색 상차 + 그 색 선반 (옛 세이브 건너뛰기).</summary>
        bool RegionReady(int index) => PlacedObject.CountPlaced(LoadOf(index).id) > 0 && Find<Logistics.Shelf>(s => s.Item == Region(index).Items[0]) != null;

        bool AllDone(params string[] ids)
        {
            foreach (var id in ids)
            {
                if (!doneGuides.Contains(id)) return false;
            }
            return true;
        }


        int CheapestDecor()
        {
            var min = int.MaxValue;
            foreach (var o in GameManager.Instance.Database.Objects.Objects)
            {
                if (o.kind == Data.ObjectKind.Decor && o.unlockLevel <= Level()) min = Mathf.Min(min, o.price);
            }
            return min;
        }

        bool DecorPlaced()
        {
            foreach (var placed in PlacedObject.All)
            {
                var def = GameManager.Instance.Database.Objects.Get(placed.Id);
                if (def != null && def.kind == Data.ObjectKind.Decor) return true;
            }
            return false;
        }

        Transform StorageOf(Logistics.StorageKind kind, Predicate<Logistics.SharedStorage> match)
        {
            foreach (var s in Logistics.SharedStorage.All)
            {
                if (s.Kind == kind && match(s)) return s.transform;
            }
            return null;
        }

        Transform SortedAny() => StorageOf(Logistics.StorageKind.Sorted, s => s.Stored > 0);

        /// <summary>오브젝트 탭을 잠그고 그 오브젝트를 놓는다 (M53-10 — 옛 [구역] 사기 + [배치] 놓기 두 단계).</summary>
        bool RestObject(string id) => GameManager.Instance.Database.Objects.Get(id) is { } d && d.zones != Data.ObjectZone.All && (d.zones & Data.ObjectZone.Rest) != 0;

        Step ObjectTabStep(string message, string id, int count = 1)
            => BuyPlaceStep(message, id, RestObject(id) ? ContractPopup.Tab.Rest : ContractPopup.Tab.Object, () => PlacedObject.CountPlaced(id) >= count); // 쉼 오브젝트는 [쉼] 탭 (M56-3 보충)

        /// <summary>
        /// 주문 전화기 buyTab에서 사서 → 센터 모형 탁자 [배치]에서 놓기 (M56-13). 보관함에 그 물건이 있으면(시작 세트 · 이미 삼) 화살표 · 탭 잠금이 모형 탁자 [배치]로, 없으면 전화기로.
        /// </summary>
        Step BuyPlaceStep(string message, string id, ContractPopup.Tab buyTab, Func<bool> placed)
        {
            ContractPopup.Tab? locked = null;
            return new()
            {
                Message = message,
                PlaceId = id,
                Begin = () => locked = null,
                Target = () =>
                {
                    var stored = InStorage(id);
                    var tab = stored ? ContractPopup.Tab.Module : buyTab;
                    if (locked != tab) contractPopup.SetTutorialTab(locked = tab);
                    return Placing() ? null : DeskPc(stored ? ContractPopup.Desk.Office : ContractPopup.Desk.Phone);
                },
                Done = () => !Placing() && placed(),
            };
        }

        bool InStorage(string id) => id != null && GameManager.Instance.Objects.Count(id, 1) > 0;

        /// <summary>보관함에 있거나(시작 세트 무료) 살 돈이 있다 (M56-13).</summary>
        bool CanGet(string id) => InStorage(id) || CashAtLeast(ObjectPrice(id));

        /// <summary>그 지역 색 상차를 사서 오른쪽 벽에 (M53-8).</summary>
        Step LoadStep(string message, int region) => ObjectTabStep(message, LoadOf(region).id);

        /// <summary>그 지역 선반을 사서 놓는다 (주문 전화기 [물류], M56-3).</summary>
        Step ShelfStep(string message, int region)
            => BuyPlaceStep(message, ShelfOf(region)?.id, ContractPopup.Tab.Object, () => Find<Logistics.Shelf>(s => s.Item == Region(region).Items[0]) != null);

        /// <summary>새로 열린 빈 칸을 반짝이고 누르면 끝.</summary>
        Step NewCellStep(string message) => new()
        {
            Message = message,
            Begin = () =>
            {
                contractPopup.SetTutorialTab(null);
                var boss = siteGrid.IsUnlocked(BossId) ? siteGrid.WorldToCell(DeskPc(ContractPopup.Desk.Boss)?.position ?? Vector3.zero) : Vector2Int.zero;
                if (siteGrid.TryFindEmptyCell(boss, out var cell)) ShowGlow(cell);
            },
            Target = () => glow != null ? glow.transform : null,
            Done = () =>
            {
                if (!tapped) return false;
                ShowGlow(null);
                return true;
            },
        };

        Transform Pad() => siteExpansion != null && siteExpansion.Pad != null ? siteExpansion.Pad.transform : null;

        Transform FullRestArea() => Staff.RestArea.Current is { } area ? Find<Staff.RestSeat>(s => s.TrashCount >= area.TrashPerSofa) : null; // 쓰레기 가득인 소파 (M53-6)

        Transform UpgradedShelf() => Find<Logistics.Shelf>(s => s.Stage >= 2);

        bool BossUpgraded()
        {
            var up = GameManager.Instance.Upgrades;
            return up.CarryStep.CurrentValue > 0 || up.SpeedStep.CurrentValue > 0;
        }

        Transform NewestWorker()
        {
            var workers = staffService != null ? staffService.Workers : null;
            for (var i = (workers?.Count ?? 0) - 1; i >= 0; i--)
                if (workers[i] != null && workers[i].isActiveAndEnabled) return workers[i].transform; // 직무가 없는 알바는 화면에 없다
            return null;
        }

        // ── 안내 조각 ──

        bool CashAtLeast(int amount) => GameManager.Instance.Wallet.Cash.CurrentValue >= amount;


        /// <summary>대상을 보여 주고 화면을 누르면 끝 (컴퓨터 탭 잠금을 푼다 — 컴퓨터를 닫고 볼 수 있게). target null = 화살표 없음.</summary>
        Step TapStep(string message, Func<Transform> target) => new()
        {
            Message = message,
            Begin = () => contractPopup.SetTutorialTab(null),
            Target = target,
            Done = () => tapped,
        };

        /// <summary>저금통 발판에 돈이 들어가기 시작하면.</summary>
        Step PaidStep(string message)
        {
            var paid = 0;
            return new()
            {
                Message = message,
                Begin = () => paid = siteExpansion.Pad != null ? siteExpansion.Pad.Paid : 0,
                Target = Pad,
                Done = () => siteExpansion.Pad == null || siteExpansion.Pad.Paid > paid,
            };
        }

        /// <summary>그 방 컴퓨터 앞에 서서 연다 (tab = 잠글 탭, null = 그 컴퓨터 기본 탭).</summary>
        Step DeskStep(string message, ContractPopup.Desk desk, ContractPopup.Tab? tab = null) => new()
        {
            Message = message,
            Begin = () => contractPopup.SetTutorialTab(tab),
            Target = () => DeskPc(desk),
            Done = () => contractPopup.IsOpen && contractPopup.OpenedDesk == desk,
        };
    }
}
