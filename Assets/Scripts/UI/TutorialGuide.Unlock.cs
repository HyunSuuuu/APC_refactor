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
            if (FullMap.Instance != null) yield break; // 전체 맵 프로토타입은 안내 없음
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

        /// <summary>열림 안내 목록 = `TutorialGuide.csv` 줄 (R7-3). 파일 순서 = 같이 열릴 때 순서.</summary>
        List<Unlock> CreateUnlocks()
        {
            var list = new List<Unlock>();
            foreach (var row in gameDatabase.TutorialGuides) list.Add(UnlockOf(row));
            return list;
        }

        Unlock UnlockOf(Data.TutorialGuideRow row)
        {
            var region = row.region;
            var opened = Conditions(row.key, row.opened, region);
            var owned = Conditions(row.key, row.owned, region);
            return new Unlock
            {
                Id = row.guide,
                Region = region,
                Key = KeyOf(row),
                Opened = () => All(opened),
                Owned = owned.Count == 0 ? null : () => Any(owned),
            };
        }

        /// <summary>저장 키. null = 아직 열 수 없음.</summary>
        Func<string> KeyOf(Data.TutorialGuideRow row)
        {
            var guide = row.guide;
            switch (row.keyBy)
            {
                case Data.TutorialKey.PadStage: return () => siteExpansion != null && siteExpansion.Pad != null ? guide + "@" + siteExpansion.Stage.CurrentValue : null;
                case Data.TutorialKey.Stage: return () => siteExpansion != null && siteExpansion.Stage.CurrentValue >= 2 ? guide + "@" + siteExpansion.Stage.CurrentValue : null;
                case Data.TutorialKey.Level: return () => guide + "@" + Level();
                default: { var key = row.key; return () => key; }
            }
        }

        static bool All(List<Func<bool>> conditions)
        {
            foreach (var c in conditions)
            {
                if (!c()) return false;
            }
            return true;
        }

        static bool Any(List<Func<bool>> conditions)
        {
            foreach (var c in conditions)
            {
                if (c()) return true;
            }
            return false;
        }

        List<Func<bool>> Conditions(string key, string[] tokens, int region)
        {
            var list = new List<Func<bool>>();
            if (tokens == null) return list;
            foreach (var token in tokens)
            {
                if (string.IsNullOrWhiteSpace(token)) continue;
                if (!Data.TutorialConditions.TryParse(token, out var kind, out var args))
                {
                    Debug.LogError($"[열림 안내] {key}: 모르는 조건 '{token}'");
                    list.Add(() => false);
                    continue;
                }
                list.Add(Condition(kind, args, region));
            }
            return list;
        }

        /// <summary>조건 종류 하나 (`TutorialCondition`).</summary>
        Func<bool> Condition(Data.TutorialCondition kind, string[] args, int region)
        {
            var db = gameDatabase;
            var arg = args.Length > 0 ? args[0] : null;
            var n = int.TryParse(arg, out var parsed) ? parsed : 0;
            switch (kind)
            {
                case Data.TutorialCondition.ExpandReady: return () => siteExpansion.EarnedReady;
                case Data.TutorialCondition.PadPaid: return () => siteExpansion.Pad != null && siteExpansion.Pad.Paid > 0;
                case Data.TutorialCondition.StageAtLeast: return () => siteExpansion != null && siteExpansion.Stage.CurrentValue >= n;
                case Data.TutorialCondition.StageSeen: return () => siteExpansion.Stage.CurrentValue <= startStage;
                case Data.TutorialCondition.StartStageAtLeast: return () => startStage >= n;
                case Data.TutorialCondition.Expanded: return () => progress.Contains("E11@" + n) || startStage >= n;
                case Data.TutorialCondition.LevelAtLeast: return () => Level() >= n;
                case Data.TutorialCondition.LevelSeen: return () => Level() <= startLevel;
                case Data.TutorialCondition.Done: return () => progress.Contains(arg);
                case Data.TutorialCondition.CashAtLeast: return () => CashAtLeast(n);
                case Data.TutorialCondition.CashShelfUpgrade: return () => CashAtLeast(db.Economy.ShelfStageCosts[0]);
                case Data.TutorialCondition.CashBossUpgrade: return () => CashAtLeast(Mathf.Min(db.Player.CarrySteps[0].cost, db.Player.SpeedSteps[0].cost));
                case Data.TutorialCondition.CashHire: return () => CashAtLeast(db.Staff.GetHireCost(n));
                case Data.TutorialCondition.CashRestUpgrade: return () => CashAtLeast(db.Economy.RestStageCosts[0]);
                case Data.TutorialCondition.CashRegion: return () => CashAtLeast(LoadPrice(region) + ShelfPrice(region));
                case Data.TutorialCondition.CashTruckStep: return () => CashAtLeast(db.Player.TruckSteps[n].cost);
                case Data.TutorialCondition.CashDecor: return () => CashAtLeast(CheapestDecor());
                case Data.TutorialCondition.CanGet: return () => CanGet(arg);
                case Data.TutorialCondition.ObjectLevel: return () => Level() >= ObjectLevel(arg);
                case Data.TutorialCondition.Placed: { var count = args.Length > 1 && int.TryParse(args[1], out var c) ? c : 1; return () => placedObjects.CountPlaced(arg) >= count; }
                case Data.TutorialCondition.RegionLevel: return () => Level() >= Region(region).UnlockLevel;
                case Data.TutorialCondition.LoadLevel: return () => Level() >= LoadOf(region).unlockLevel;
                case Data.TutorialCondition.RegionLoadLevel: return () => Level() >= Math.Max(Region(region).UnlockLevel, LoadOf(region).unlockLevel);
                case Data.TutorialCondition.RegionReady: return () => RegionReady(region);
                case Data.TutorialCondition.BeltLevel: return () => Level() >= db.Logistics.BeltUnlockLevel;
                case Data.TutorialCondition.TruckStepLevel: return () => Level() >= db.Player.TruckSteps[n].unlockLevel;
                case Data.TutorialCondition.HasShelf: return () => Find<Logistics.Shelf>(_ => true) != null;
                case Data.TutorialCondition.ShelfUpgraded: return () => UpgradedShelf() != null;
                case Data.TutorialCondition.BossUpgraded: return BossUpgraded;
                case Data.TutorialCondition.HasWorker: return () => staffService != null && staffService.Workers.Count > 0;
                case Data.TutorialCondition.HasRestSeat: return () => Find<Staff.RestSeat>(_ => true) != null;
                case Data.TutorialCondition.RestSeatUpgraded: return () => Find<Staff.RestSeat>(s => s.Stage >= 2) != null;
                case Data.TutorialCondition.RestTrashFull: return () => FullRestArea() != null;
                case Data.TutorialCondition.HasBelt: return () => conveyorBelts.Count > 0;
                case Data.TutorialCondition.HasLoadTruck: return () => playerUpgrades.LoadTrucks > 0;
                case Data.TutorialCondition.LoadStageIs: return () => playerUpgrades.LoadStage == n;
                case Data.TutorialCondition.LoadStageAtLeast: return () => playerUpgrades.LoadStage >= n;
                case Data.TutorialCondition.DecorPlaced: return DecorPlaced;
                case Data.TutorialCondition.HasForklift: return () => siteExpansion.Forklifts > 0;
                case Data.TutorialCondition.HasGains: return () => Gains(Level()) != null;
            }
            Debug.LogError($"[열림 안내] 아직 없는 조건 {kind}");
            return () => false;
        }

        /// <summary>받침 있으면 a(을 · 이), 없으면 b(를 · 가) — 지역 이름(초록 · 파랑 · 보라)이 바뀌어도 맞게.</summary>
        string Josa(string word, string a, string b)
        {
            var c = string.IsNullOrEmpty(word) ? ' ' : word[^1];
            return c >= '가' && c <= '힣' && (c - 0xAC00) % 28 != 0 ? a : b;
        }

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
