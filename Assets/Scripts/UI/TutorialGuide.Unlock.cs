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
            public int Region;                // 지역 안내의 지역 번호 (글 {region} · @load · @shelf). 단계 = TutorialStep.csv의 Id 줄 (R7-2)
            public Func<string> Key;          // 다시 열리는 안내의 저장 키 (예: E10@2). null = Id
        }

        string currentUnlock; // 돌리는 중인 안내의 키 (null = 없음). 끝낸 안내 키는 TutorialProgress (R5-2)

        /// <summary>디버그 [최종 형태]: 지금 레벨 · 장의 열림 안내를 모두 끝낸 것으로 친다.</summary>
        public void SkipGuides()
        {
            foreach (var u in CreateUnlocks())
            {
                var key = u.Key?.Invoke() ?? u.Id;
                if (key != null) progress.Add(key);
            }
        }

        /// <summary>지금 열림 안내를 돌리는 중인가 (디버그 메뉴 표시).</summary>
        public string CurrentUnlock => currentUnlock;

        bool SeenBefore(string id)
        {
            foreach (var key in progress.Done)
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
                if (Disabled || gameMgr.State.CurrentValue != GameState.Playing) continue; // 팝업 · 연출 중엔 시작 안 함
                Unlock next = null;
                string nextKey = null;
                foreach (var u in list)
                {
                    var key = u.Key?.Invoke() ?? u.Id;
                    if (key == null || progress.Contains(key) || !u.Opened()) continue;
                    if (u.Owned != null && u.Owned())
                    {
                        progress.Add(key); // 이미 가짐 = 해 본 것
                        continue;
                    }
                    next = u;
                    nextKey = key;
                    break;
                }
                if (next == null) continue;

                currentUnlock = nextKey;
                var steps = StepsOf(next.Id, SeenBefore(next.Id), next.Region); // 해 본 안내 = 짧은 단계(없으면 처음 단계)
                LockCameraButtons();
                yield return RunSteps(steps, false, null);
                EndUnlock();
            }
        }

        /// <summary>지금 안내를 끝낸 것으로 저장하고 잠금 · 배너를 푼다.</summary>
        void EndUnlock()
        {
            if (currentUnlock != null) progress.Add(currentUnlock);
            currentUnlock = null;
            stepIndex = -1;
            ShowGlow(null);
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
            var db = gameDatabase;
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
                },
                new()
                {
                    Id = "E11", // 넓히기 (레벨 업) — 저금통이 다 차서 장이 오른 직후 (넓히는 연출은 SiteExpansion이 먼저 함)
                    Key = () => siteExpansion != null && siteExpansion.Stage.CurrentValue >= 2 ? "E11@" + siteExpansion.Stage.CurrentValue : null,
                    Opened = () => siteExpansion != null && siteExpansion.Stage.CurrentValue >= 2, // 1장에서 열리면 키 "E11"로 끝나 2장이 짧게 나옴
                    Owned = () => siteExpansion.Stage.CurrentValue <= startStage, // 이번 실행 전에 이미 넓힌 장 (옛 세이브)
                },
                new()
                {
                    Id = "E08", // 쓰레기 — M53-6: '소파 앞 쓰레기가 처음 가득 찼을 때' (옛 M49 휴게실 바닥 가득)
                    Opened = () => FullRestArea() != null,
                },
                new()
                {
                    Id = "E02", // 사무실 (자세히)
                    Opened = () => true, // M52: 사무실은 3 × 1 사무실 모듈에 처음부터 있음 — 컴퓨터 안내만
                },
                new()
                {
                    Id = "E03", // 선반 강화 (자세히)
                    Opened = () => Find<Logistics.Shelf>(_ => true) != null && CashAtLeast(db.Economy.ShelfStageCosts[0]),
                    Owned = () => UpgradedShelf() != null,
                },
                new()
                {
                    Id = "E04", // 사장 강화 (자세히) — 사장실 [스탯]
                    Opened = () => CashAtLeast(Mathf.Min(db.Player.CarrySteps[0].cost, db.Player.SpeedSteps[0].cost)),
                    Owned = BossUpgraded,
                },
                new()
                {
                    Id = "E05", // 인사 담당실 · 알바 고용 (자세히)
                    Opened = () => CashAtLeast(db.Staff.GetHireCost(12)), // 고용금 = 능력치 합 평균 12 기준 (레벨디자인 '알바 고용금 (평균)'). M52: 인사 담당실도 3 × 1 사무실에 처음부터 있음
                    Owned = () => staff != null && staff.Workers.Count > 0,
                },
                new()
                {
                    Id = "E06", // 휴게 · 스트레스 (자세히) — M53-3: 휴게실 모듈 없음, 소파 = 부지 어디든
                    Opened = () => staff != null && staff.Workers.Count > 0 && CanGet("Sofa"), // 시작 세트에 소파 1 무료 (M56-11)
                    Owned = () => placedObjects.CountPlaced("Sofa") > 0,
                },
                new()
                {
                    Id = "E07", // 휴게 물건 강화 (짧게)
                    Opened = () => Find<Staff.RestSeat>(_ => true) != null && CashAtLeast(db.Economy.RestStageCosts[0]),
                    Owned = () => Find<Staff.RestSeat>(s => s.Stage >= 2) != null,
                },

                // ── Lv.2 (M48-3) — 엑셀의 '스캔'은 지금 '분류'(M45) ──
                new()
                {
                    Id = "E12", // 옮기기 (짧게)
                    Opened = () => Level() >= 2 && (progress.Contains("E11@2") || startStage >= 2),
                    Owned = () => startStage >= 2, // 이번 실행 전에 Lv.2가 됨 (옛 세이브)
                },
                new()
                {
                    Id = "E13", // 새 지역 초록 (자세히)
                    Region = 1,
                    Opened = () => Level() >= Region(1).UnlockLevel && progress.Contains("E12"),
                    Owned = () => RegionReady(1),
                },
                new()
                {
                    Id = "E14", // 분류 (옛 스캔, 자세히) — M54-1: 분류 모듈 → 분류 작업대 오브젝트
                    Opened = () => progress.Contains("E13") && Level() >= ObjectLevel(SortStationId) && CanGet(SortStationId),
                    Owned = SortBuilt,
                },
                new()
                {
                    Id = "E15", // 초록 상차 · 초록 선반 (자세히) — 끝나야 초록 상자가 섞여 온다 (SharedStorage.PickInboundItem)
                    Region = 1,
                    Opened = () => SortBuilt() && Level() >= LoadOf(1).unlockLevel && CashAtLeast(LoadPrice(1) + ShelfPrice(1)),
                    Owned = () => RegionReady(1),
                },
                new()
                {
                    Id = "E16", // 컨베이어 벨트 (짧게)
                    Opened = () => SortBuilt() && Level() >= db.Logistics.BeltUnlockLevel && CashAtLeast(BeltPrice),
                    Owned = () => conveyorBelts.Count > 0,
                },
                new()
                {
                    Id = "E17", // 상차 트럭 강화 2단계 (자세히) — 3 · 4단계는 E22 알림. M56-5: 모든 트럭 같이
                    Opened = () => playerUpgrades.LoadTrucks > 0 && playerUpgrades.LoadStage == 1 && Level() >= db.Player.TruckSteps[1].unlockLevel && CashAtLeast(db.Player.TruckSteps[1].cost),
                    Owned = () => playerUpgrades.LoadStage >= 2,
                },
                new()
                {
                    Id = "E18", // 꾸미기 (짧게, 안 사도 됨) — Lv.2 안내가 다 끝난 뒤
                    Opened = () => Level() >= 2 && AllDone("E12", "E13", "E14", "E15", "E16", "E17") && CashAtLeast(CheapestDecor()),
                    Owned = () => DecorPlaced(),
                },
                NewRegion(2),
                NewRegion(3),
                MoreInbound(),
                new()
                {
                    Id = "E21", // 지게차 (자세히) — M53-4: 지게차 = 주차 자리 오브젝트 1개 = 1대
                    Opened = () => Level() >= ObjectLevel(ForkliftId) && CanGet(ForkliftId),
                    Owned = () => siteExpansion.Forklifts > 0,
                },
                new()
                {
                    Id = "E22", // 최대 개수 · 단계만 늘어난 것 (짧게) — 목록 맨 끝 = 그 레벨 안내가 다 끝난 뒤
                    Key = () => "E22@" + Level(),
                    Opened = () => Level() >= 2 && Gains(Level()) != null,
                    Owned = () => Level() <= startLevel,
                },
            };
        }

        /// <summary>E19 새 지역 (파랑 · 보라, 짧게) — 그 색 상차 + 그 색 선반. 두 번째 지역부터 알림 없이.</summary>
        Unlock NewRegion(int i) => new()
        {
            Id = "E19",
            Region = i,
            Key = () => "E19@" + i,
            Opened = () => Level() >= Math.Max(Region(i).UnlockLevel, LoadOf(i).unlockLevel) && CashAtLeast(LoadPrice(i) + ShelfPrice(i)),
            Owned = () => RegionReady(i),
        };

        /// <summary>E20 하차 하나 더 (짧게, 하차 트럭은 사지 않음). M53-10: 하차 = 왼쪽 벽 오브젝트 — 두 번째 하차가 열리면 한 번.</summary>
        Unlock MoreInbound() => new()
        {
            Id = "E20",
            Opened = () => Level() >= ObjectLevel(UnloadId) && CanGet(UnloadId),
            Owned = () => placedObjects.CountPlaced(UnloadId) >= 2,
        };

        /// <summary>받침 있으면 a(을 · 이), 없으면 b(를 · 가) — 지역 이름(초록 · 파랑 · 보라)이 바뀌어도 맞게.</summary>
        string Josa(string word, string a, string b)
        {
            var c = string.IsNullOrEmpty(word) ? ' ' : word[^1];
            return c >= '가' && c <= '힣' && (c - 0xAC00) % 28 != 0 ? a : b;
        }

        const string ForkliftId = "Forklift"; // 지게차 주차 자리 오브젝트 (M53-4)
        const string UnloadId = "Unload"; // 하차장 오브젝트 (M53-7)
        const string SortStationId = Staff.StaffService.SortStationId; // 분류 작업대 오브젝트 (M54-1)

        bool SortBuilt() => placedObjects.CountPlaced(SortStationId) > 0;

        int ObjectLevel(string id) => gameDatabase.Objects.Get(id)?.unlockLevel ?? int.MaxValue;

        int ObjectPrice(string id) => objectInventory.PriceOf(id); // 다음 1개 값 (M56-4)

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
            var db = gameDatabase;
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

        int Level() => levelProgress.Level.CurrentValue;

        Data.CompanyDefinition Region(int index) => gameDatabase.Companies[index];

        int ShelfPrice(int index) => ShelfOf(index) is { } d ? objectInventory.PriceOf(d) : 0;

        int LoadPrice(int index) => LoadOf(index) is { unlockLevel: < int.MaxValue } d ? objectInventory.PriceOf(d) : int.MaxValue / 2;

        /// <summary>그 지역 색 선반 (선반 묶음 `Shelf`).</summary>
        Data.ObjectDefinition ShelfOf(int index) => ObjectOf(index, o => o.limitGroup == "Shelf");

        /// <summary>그 지역 색 상차 = 오른쪽 벽 오브젝트 (M53-8 색마다 카드). 없으면 못 여는 값.</summary>
        Data.ObjectDefinition LoadOf(int index) => ObjectOf(index, o => o.mount == Data.WallMount.Right) ?? new Data.ObjectDefinition { unlockLevel = int.MaxValue, price = int.MaxValue / 2 };

        Data.ObjectDefinition ObjectOf(int index, Predicate<Data.ObjectDefinition> match)
        {
            foreach (var o in gameDatabase.Objects.Objects)
            {
                if (o.company == Region(index) && match(o)) return o;
            }
            return null;
        }

        /// <summary>그 지역이 다 갖춰졌나 = 그 색 상차 + 그 색 선반 (옛 세이브 건너뛰기).</summary>
        bool RegionReady(int index) => placedObjects.CountPlaced(LoadOf(index).id) > 0 && Find<Logistics.Shelf>(s => s.Item == Region(index).Items[0]) != null;

        bool AllDone(params string[] ids)
        {
            foreach (var id in ids)
            {
                if (!progress.Contains(id)) return false;
            }
            return true;
        }


        int CheapestDecor()
        {
            var min = int.MaxValue;
            foreach (var o in gameDatabase.Objects.Objects)
            {
                if (o.kind == Data.ObjectKind.Decor && o.unlockLevel <= Level()) min = Mathf.Min(min, o.price);
            }
            return min;
        }

        bool DecorPlaced()
        {
            foreach (var placed in placedObjects)
            {
                var def = gameDatabase.Objects.Get(placed.Id);
                if (def != null && def.kind == Data.ObjectKind.Decor) return true;
            }
            return false;
        }

        Transform StorageOf(Logistics.StorageKind kind, Predicate<Logistics.SharedStorage> match)
        {
            foreach (var s in sharedStorages)
            {
                if (s.Kind == kind && match(s)) return s.transform;
            }
            return null;
        }

        Transform SortedAny() => StorageOf(Logistics.StorageKind.Sorted, s => s.Stored > 0);

        /// <summary>쉼 오브젝트인가 — 사서 놓기 단계의 탭 빈칸이면 [쉼], 아니면 [물류] (M56-3 보충).</summary>
        bool RestObject(string id) => gameDatabase.Objects.Get(id) is { } d && d.zones != Data.ObjectZone.All && (d.zones & Data.ObjectZone.Rest) != 0;

        bool InStorage(string id) => id != null && objectInventory.Count(id, 1) > 0;

        /// <summary>보관함에 있거나(시작 세트 무료) 살 돈이 있다 (M56-13).</summary>
        bool CanGet(string id) => InStorage(id) || CashAtLeast(ObjectPrice(id));

        Transform Pad() => siteExpansion != null && siteExpansion.Pad != null ? siteExpansion.Pad.transform : null;

        Transform FullRestArea() => Staff.RestArea.Current(restAreas) is { } area ? Find<Staff.RestSeat>(s => s.TrashCount >= area.TrashPerSofa) : null; // 쓰레기 가득인 소파 (M53-6)

        Transform UpgradedShelf() => Find<Logistics.Shelf>(s => s.Stage >= 2);

        bool BossUpgraded()
        {
            var up = playerUpgrades;
            return up.CarryStep.CurrentValue > 0 || up.SpeedStep.CurrentValue > 0;
        }

        Transform NewestWorker()
        {
            var workers = staffService != null ? staffService.Workers : null;
            for (var i = (workers?.Count ?? 0) - 1; i >= 0; i--)
                if (workers[i] != null && workers[i].isActiveAndEnabled) return workers[i].transform; // 직무가 없는 알바는 화면에 없다
            return null;
        }

        bool CashAtLeast(int amount) => wallet.Cash.CurrentValue >= amount;
    }
}
