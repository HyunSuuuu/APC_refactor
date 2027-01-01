using System;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Interaction;
using APC.Logistics;
using APC.Orders;
using APC.Site;
using APC.Staff;
using UnityEngine;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 표(`TutorialStep.csv`) 한 줄 → 단계 (R7). 코드는 종류(`TutorialTarget` · `TutorialDone`)마다 화살표 대상 · 끝 조건만 안다.
    /// 단계가 시작할 때: 반짝이는 자리(`spot`, 없으면 끔), 배치 자리(`place` + `spot`이면 그 자리에만), 글의 {…}을 채움.
    /// </summary>
    public sealed partial class TutorialGuide
    {
        const string FirstGuide = "T"; // 첫 튜토리얼 안내 키

        /// <summary>그 안내의 단계 (brief = 해 본 뒤 짧은 단계, 없으면 처음 단계). region = 지역 안내의 지역 번호 (없으면 0).</summary>
        List<Step> StepsOf(string guide, bool brief, int region)
        {
            var rows = database.TutorialSteps(guide, brief);
            var steps = new List<Step>(rows.Count);
            foreach (var row in rows) steps.Add(FromRow(row, region));
            return steps;
        }

        Step FromRow(TutorialStepRow row, int region)
        {
            Rect? spot = row.spot is { Length: 4 } s ? new Rect(s[0], s[1], s[2], s[3]) : null;
            var step = new Step { PlaceId = ObjectId(row.place, region), NoSpotlight = row.noSpotlight };
            step.Target = TargetOf(row, region);
            step.Done = DoneOf(row, spot, region, out var beginDone);
            step.Begin = () =>
            {
                GlowRect(spot);
                ObjectPlacer.HintRect = step.PlaceId != null ? spot : null;
                step.Message = Fill(row.message, region);
                beginDone?.Invoke();
            };
            return step;
        }

        /// <summary>오브젝트 id. `@load` · `@shelf` = 그 지역 색 상차 게이트 · 선반. 빈칸 = null.</summary>
        string ObjectId(string id, int region) => string.IsNullOrEmpty(id) ? null : id == "@load" ? LoadOf(region).id : id == "@shelf" ? ShelfOf(region).id : id;

        /// <summary>화살표 대상 (null = 강조 · 화살표 없음).</summary>
        Func<Transform> TargetOf(TutorialStepRow row, int region)
        {
            switch (row.target)
            {
                case TutorialTarget.None: return null;
                case TutorialTarget.Glow: return () => glow != null ? glow.transform : null;
                case TutorialTarget.PalletZone: return PalletZone;
                case TutorialTarget.TruckPickupZone: return () => Find<TruckPickupZone>(_ => true);
                case TutorialTarget.PalletOrTruck: return () => PalletCount() > 0 ? PalletZone() : Find<TruckPickupZone>(_ => true); // 팔레트가 비었으면 트럭에서 더
                case TutorialTarget.ShelfWithItem: return () => Find<Shelf>(s => s.Item != null);
                case TutorialTarget.TruckLoadZone: return () => Find<TruckLoadZone>(_ => true);
                case TutorialTarget.UpgradedShelf: return UpgradedShelf;
                case TutorialTarget.NewestWorker: return NewestWorker;
                case TutorialTarget.PalletStorage: return () => StorageOf(StorageKind.Pallet, _ => true);
                case TutorialTarget.ScanStorage: return () => StorageOf(StorageKind.Scan, _ => true);
                case TutorialTarget.SortedAny: return SortedAny;
                case TutorialTarget.RegionShelf: return () => RegionShelf(region);
                case TutorialTarget.OutboundBay: return () => Find<OutboundBay>(_ => true);
                case TutorialTarget.LastInboundBay: return () => inboundBays.Count > 1 ? inboundBays[^1].transform : null;
            }
            Debug.LogError($"[튜토리얼] {row.id}: 아직 없는 대상 {row.target}");
            return null;
        }

        /// <summary>끝 조건. begin = 단계가 시작할 때 기준값을 잡는 일 (없으면 null).</summary>
        Func<bool> DoneOf(TutorialStepRow row, Rect? spot, int region, out Action begin)
        {
            begin = null;
            switch (row.done)
            {
                case TutorialDone.Tap: return () => tapped;
                case TutorialDone.PopupOpen: return () => gameManager.State.CurrentValue == GameState.Popup;
                case TutorialDone.PopupClosed: return () => gameManager.State.CurrentValue == GameState.Playing && !placer.IsActive;
                case TutorialDone.WalkSpot:
                {
                    var area = spot ?? default;
                    area.min -= Vector2.one * 0.5f;
                    area.max += Vector2.one * 0.5f;
                    return () => area.Contains(new Vector2(player.transform.position.x, player.transform.position.z));
                }
                case TutorialDone.PlacedCount:
                {
                    var arg = row.doneArg.Split('|');
                    var id = ObjectId(arg[0], region);
                    var count = int.Parse(arg[1]);
                    return () => !placer.IsActive && placedObjects.CountPlaced(id) >= count;
                }
                case TutorialDone.RegionShelfPlaced: return () => !placer.IsActive && RegionShelf(region) != null;
                case TutorialDone.RegionShelfFilled: return () => Find<Shelf>(s => s.Item == Region(region).Items[0] && s.Count.CurrentValue > 0) != null;
                case TutorialDone.PalletHasBox: return () => PalletCount() > 0;
                case TutorialDone.TruckDocked: return () => Find<TruckPickupZone>(z => z.Bay.DockedTruck != null) != null;
                case TutorialDone.TakenFromTruck: return () => Carrying() || PalletCount() > 0;
                case TutorialDone.DroppedOnPallet: return () => PalletCount() > 0 && !Carrying();
                case TutorialDone.PickedFromPallet: return () => Carrying() && player.Stack.Items[0].Origin == CargoOrigin.Unscanned || ShelvedCount() > 0;
                case TutorialDone.Carrying: return Carrying;
                case TutorialDone.Shelved: return () => ShelvedCount() > 0;
                case TutorialDone.CollectBoxes: return () => ShelvedCount() + Loaded() >= OrderService.FirstOrderBoxes || Shipped(); // 트럭에 바로 실은 것도 센다
                case TutorialDone.TakeOut: return () => Carrying() || Loaded() > 0 || Shipped(); // 이미 상차해 봤으면 넘어감
                case TutorialDone.Loaded: return () => Loaded() > 0 || Shipped();
                case TutorialDone.Shipped: return Shipped;
                case TutorialDone.ShelfUpgraded: return () => UpgradedShelf() != null;
                case TutorialDone.BossUpgraded: return BossUpgraded;
                case TutorialDone.Hired:
                {
                    var hired = 0;
                    begin = () => hired = staff.Workers.Count;
                    return () => staff.Workers.Count > hired;
                }
                case TutorialDone.Assigned:
                {
                    var assigned = 0;
                    begin = () => assigned = StaffService.Assigned;
                    return () => StaffService.Assigned > assigned;
                }
                case TutorialDone.ScanFed: return () => StorageOf(StorageKind.Scan, s => s.Stored > 0) != null || SortedAny() != null;
                case TutorialDone.Sorted: return () => SortedAny() != null;
                case TutorialDone.LoadStage: { var stage = int.Parse(row.doneArg); return () => upgrades.LoadStage >= stage; }
            }
            Debug.LogError($"[튜토리얼] {row.id}: 아직 없는 끝 조건 {row.done}");
            return () => true;
        }

        /// <summary>글의 {…}을 지금 값으로.</summary>
        string Fill(string message, int region)
        {
            var name = Region(region).DisplayName;
            return message
                .Replace("{cash}", wallet.Cash.CurrentValue.ToString("N0"))
                .Replace("{capacity}", upgrades.Capacity.ToString())
                .Replace("{boxes}", OrderService.FirstOrderBoxes.ToString())
                .Replace("{region}", name).Replace("{이/가}", Korean.Josa(name, "이", "가")).Replace("{을/를}", Korean.Josa(name, "을", "를"));
        }

        // ── 게임 상태 읽기 (단계 · 열림 조건이 같이 쓴다) ─────────────

        bool Carrying() => player.Stack.Items.Count > 0;

        bool Shipped() => OutboundBay.ShippedCount > 0;

        /// <summary>하차 팔레트에 쌓인 상자 수 (M58).</summary>
        int PalletCount()
        {
            var n = 0;
            foreach (var storage in sharedStorages) if (storage.Kind == StorageKind.Pallet) n += storage.Count.CurrentValue;
            return n;
        }

        int ShelvedCount()
        {
            var n = 0;
            foreach (var shelf in shelves) n += shelf.Count.CurrentValue;
            return n;
        }

        /// <summary>정차한 상차 트럭들에 실린 수.</summary>
        int Loaded()
        {
            var n = 0;
            foreach (var bay in outboundBays)
            {
                if (bay.DockedTruck != null && bay.DockedTruck.Order != null) n += bay.DockedTruck.Order.LoadedCount;
            }
            return n;
        }

        bool BossUpgraded() => upgrades.CarryStep.CurrentValue > 0 || upgrades.SpeedStep.CurrentValue > 0;

        Transform PalletZone() => Find<StorageZone>(z => z.Storage.Kind == StorageKind.Pallet);

        Transform SortedAny() => StorageOf(StorageKind.Sorted, s => s.Stored > 0);

        Transform UpgradedShelf() => Find<Shelf>(s => s.Stage >= 2);

        Transform RegionShelf(int region) => Find<Shelf>(s => s.Item == Region(region).Items[0]);

        Transform StorageOf(StorageKind kind, Predicate<SharedStorage> match)
        {
            foreach (var s in sharedStorages)
            {
                if (s.Kind == kind && match(s)) return s.transform;
            }
            return null;
        }

        Transform NewestWorker()
        {
            for (var i = staff.Workers.Count - 1; i >= 0; i--)
                if (staff.Workers[i].isActiveAndEnabled) return staff.Workers[i].transform; // 직무가 없는 알바는 화면에 없다
            return null;
        }

        /// <summary>켜진 T 중 match인 첫 것. 존(InteractionZone 계열)은 존 목록에서, 나머지는 Registry&lt;T&gt; — T는 Registration을 가져야 한다 (없으면 늘 null).</summary>
        Transform Find<T>(Predicate<T> match) where T : Component
        {
            if (typeof(InteractionZone).IsAssignableFrom(typeof(T)))
            {
                foreach (var zone in interactionZones)
                {
                    if (zone is T c && match(c)) return c.transform;
                }
                return null;
            }
            foreach (var c in resolver.Resolve<Registry<T>>())
            {
                if (match(c)) return c.transform;
            }
            return null;
        }
    }
}
