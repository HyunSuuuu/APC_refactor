using System;
using System.Collections;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Logistics;
using APC.Site;
using UnityEngine;

namespace APC.UI
{
    /// <summary>
    /// 열림 안내 (M48, 표 `TutorialGuide.csv`): 새로 열리는 건물 · 기능 · 지역마다 짧은 튜토리얼.
    /// 첫 튜토리얼이 끝난 뒤(또는 세이브를 이어 하면) 0.5초마다 목록을 순서대로 보고, 열린 첫 안내를 돌린다 — 한 번에 하나, 같이 열리면 목록 순서.
    /// 게임 시간은 흐르고, 첫 단계만 강조한다. 이미 가진 것(`owned`)은 해 본 것으로 치고 건너뛴다. 끝낸 안내 키는 `TutorialProgress`(세이브 `guides`). 같은 안내 두 번째부터는 짧은 단계(`brief`).
    /// </summary>
    public sealed partial class TutorialGuide
    {
        sealed class Unlock
        {
            public string Guide;      // 단계 묶음 (TutorialStep.csv의 guide)
            public int Region;        // 지역 안내의 지역 번호 (글 {region} · @load · @shelf)
            public Func<string> Key;  // 저장 키 (다시 열리는 안내는 `안내@장`). null = 아직 열 수 없음
            public Func<bool> Opened; // 열리는 순간
            public Func<bool> Owned;  // 이미 가진 것 = 해 본 것
        }

        string currentUnlock; // 돌리는 중인 안내의 키 (null = 없음)
        int startStage = int.MaxValue; // 열림 안내를 시작할 때의 센터 레벨 (그 전에 넓힌 것은 해 본 것)

        IEnumerator RunUnlocks()
        {
            if (database.TutorialGuides.Count == 0) yield break;
            var list = new List<Unlock>();
            foreach (var row in database.TutorialGuides) list.Add(UnlockOf(row)); // 파일 순서 = 같이 열릴 때 순서
            var wait = new WaitForSecondsRealtime(0.5f);
            while (true)
            {
                yield return wait;
                if (startStage == int.MaxValue) startStage = expansion.Stage.CurrentValue; // 세이브를 불러온 뒤
                if (gameManager.State.CurrentValue != GameState.Playing) continue; // 창 · 연출 중엔 시작 안 함
                if (NextUnlock(list) is not { } next) continue;
                currentUnlock = next.Key();
                yield return RunSteps(StepsOf(next.Guide, progress.Seen(next.Guide), next.Region), false, null);
                End();
            }
        }

        /// <summary>열렸고 아직 안 해 본 첫 안내. 이미 가진 것은 여기서 해 본 것으로 적는다.</summary>
        Unlock NextUnlock(List<Unlock> list)
        {
            foreach (var u in list)
            {
                var key = u.Key();
                if (key == null || progress.Contains(key) || !u.Opened()) continue;
                if (!u.Owned()) return u;
                progress.Add(key);
            }
            return null;
        }

        Unlock UnlockOf(TutorialGuideRow row)
        {
            var opened = Conditions(row.key, row.opened, row.region);
            var owned = Conditions(row.key, row.owned, row.region);
            return new Unlock
            {
                Guide = row.guide,
                Region = row.region,
                Key = row.keyBy == TutorialKey.Stage
                    ? () => expansion.Stage.CurrentValue >= 2 ? row.guide + "@" + expansion.Stage.CurrentValue : null
                    : () => row.key,
                Opened = () => opened.TrueForAll(c => c()),
                Owned = () => owned.Exists(c => c()),
            };
        }

        List<Func<bool>> Conditions(string key, string[] tokens, int region)
        {
            var list = new List<Func<bool>>();
            foreach (var token in tokens)
            {
                if (TutorialConditions.TryParse(token, out var kind, out var args)) list.Add(Condition(kind, args, region));
                else
                {
                    Debug.LogError($"[열림 안내] {key}: 모르는 조건 '{token}'");
                    list.Add(() => false);
                }
            }
            return list;
        }

        /// <summary>조건 종류 하나 (`TutorialCondition`).</summary>
        Func<bool> Condition(TutorialCondition kind, string[] args, int region)
        {
            var arg = args.Length > 0 ? args[0] : null;
            var n = int.TryParse(arg, out var parsed) ? parsed : 0;
            switch (kind)
            {
                case TutorialCondition.StageAtLeast: return () => expansion.Stage.CurrentValue >= n;
                case TutorialCondition.StageSeen: return () => expansion.Stage.CurrentValue <= startStage;
                case TutorialCondition.StartStageAtLeast: return () => startStage >= n;
                case TutorialCondition.Done: return () => progress.Contains(arg);
                case TutorialCondition.CashAtLeast: return () => CashAtLeast(n);
                case TutorialCondition.CashShelfUpgrade: return () => CashAtLeast(database.Economy.ShelfStageCosts[0]);
                case TutorialCondition.CashBossUpgrade: return () => CashAtLeast(Mathf.Min(database.Player.CarrySteps[0].cost, database.Player.SpeedSteps[0].cost));
                case TutorialCondition.CashHire: return () => CashAtLeast(database.Staff.GetHireCost(n));
                case TutorialCondition.CashRegion: return () => CashAtLeast(inventory.PriceOf(LoadOf(region)) + inventory.PriceOf(ShelfOf(region)));
                case TutorialCondition.CashTruckStep: return () => CashAtLeast(database.Player.TruckSteps[n].cost);
                case TutorialCondition.CashDecor: return () => CashAtLeast(CheapestDecor());
                case TutorialCondition.CanGet: return () => inventory.Count(arg, 1) > 0 || CashAtLeast(inventory.PriceOf(arg));
                case TutorialCondition.Placed: { var count = args.Length > 1 ? int.Parse(args[1]) : 1; return () => placedObjects.CountPlaced(arg) >= count; }
                case TutorialCondition.RegionReady: return () => placedObjects.CountPlaced(LoadOf(region).id) > 0 && RegionShelf(region) != null;
                case TutorialCondition.HasShelf: return () => shelves.Count > 0;
                case TutorialCondition.ShelfUpgraded: return () => UpgradedShelf() != null;
                case TutorialCondition.BossUpgraded: return BossUpgraded;
                case TutorialCondition.HasWorker: return () => staff.Workers.Count > 0;
                case TutorialCondition.LoadStageIs: return () => upgrades.LoadStage == n;
                case TutorialCondition.LoadStageAtLeast: return () => upgrades.LoadStage >= n;
                case TutorialCondition.DecorPlaced: return DecorPlaced;
            }
            Debug.LogError($"[열림 안내] 아직 없는 조건 {kind}");
            return () => false;
        }

        bool CashAtLeast(int amount) => wallet.Cash.CurrentValue >= amount;

        CompanyDefinition Region(int index) => database.Companies[index];

        /// <summary>그 지역 색 선반.</summary>
        ObjectDefinition ShelfOf(int index) => ObjectOf(index, o => o.mount == WallMount.None);

        /// <summary>그 지역 색 상차 게이트 = 오른쪽 벽 오브젝트 (M53-8).</summary>
        ObjectDefinition LoadOf(int index) => ObjectOf(index, o => o.mount == WallMount.Right);

        ObjectDefinition ObjectOf(int index, Predicate<ObjectDefinition> match)
        {
            foreach (var o in database.Objects.Objects)
            {
                if (o.company == Region(index) && match(o)) return o;
            }
            return null;
        }

        int CheapestDecor()
        {
            var min = int.MaxValue;
            foreach (var o in database.Objects.Objects) if (o.kind == ObjectKind.Decor) min = Mathf.Min(min, o.price);
            return min;
        }

        bool DecorPlaced()
        {
            foreach (var placed in placedObjects) if (database.Objects.Get(placed.Id) is { kind: ObjectKind.Decor }) return true;
            return false;
        }
    }
}
