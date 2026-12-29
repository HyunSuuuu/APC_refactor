using System;
using System.Collections.Generic;
using APC.Data;
using APC.Economy;
using APC.Logistics;
using APC.Site;
using UnityEngine;

namespace APC.UI
{
    /// <summary>
    /// 표(`TutorialStep.csv`) 한 줄 → 단계 (R7). 코드는 종류(`TutorialTarget` · `TutorialDone`)마다 화살표 대상 · 끝 조건만 안다.
    /// 단계가 시작할 때: 탭 잠금(`tab`), 반짝이는 칸(`spot`, 없으면 끔), 배치 자리(`place` + `spot`이면 그 자리에만), 글의 {…}을 채움.
    /// </summary>
    public sealed partial class TutorialGuide
    {
        const string FirstGuide = "T"; // 첫 튜토리얼 안내 키

        // `튜토리얼_v2` `배치` 탭 (부지 왼쪽 위 = (0, 0) m, x 동 · y 남, 몸체) → 월드 x = 6 + x, z = 6 − y (Lv.1 3 × 3 = 36m, 칸 12m)
        static Rect ExcelRect(float x, float y, float w, float d) => Rect.MinMaxRect(6f + x, 6f - y - d, 6f + x + w, 6f - y);

        /// <summary>그 안내의 단계 (brief = 해 본 뒤 짧은 단계, 없으면 처음 단계). region = 지역 안내의 지역 번호 (없으면 0).</summary>
        List<Step> StepsOf(string guide, bool brief, int region)
        {
            var rows = gameDatabase.TutorialSteps(guide, brief);
            var steps = new List<Step>(rows.Count);
            foreach (var row in rows) steps.Add(FromRow(row, region));
            return steps;
        }

        Step FromRow(TutorialStepRow row, int region)
        {
            Rect? spot = row.spot is { Length: 4 } s ? ExcelRect(s[0], s[1], s[2], s[3]) : null;
            var step = new Step { Message = row.message, PlaceId = ObjectId(row.place, region), NoSpotlight = row.noSpotlight };
            var lockTab = row.target == TutorialTarget.BuyPlace ? (false, null) : TabOf(row); // 사서 놓기의 tab = 사는 탭 (대상이 따라 잠금)
            step.Target = TargetOf(row, step.PlaceId, region);
            step.Done = DoneOf(row, spot, region, out var beginDone);
            step.Begin = () =>
            {
                if (lockTab.set) contractPopup.SetTutorialTab(lockTab.tab);
                GlowRect(spot);
                if (row.target == TutorialTarget.NewCell) GlowNewCell();
                ObjectPlacer.HintRect = step.PlaceId != null ? spot : null;
                step.Message = Fill(row.message, region);
                beginDone?.Invoke();
            };
            return step;
        }

        /// <summary>단계가 시작할 때 잠글 탭. 빈칸 = 그대로, None = 풂.</summary>
        (bool set, ContractPopup.Tab? tab) TabOf(TutorialStepRow row)
        {
            if (string.IsNullOrEmpty(row.tab)) return (false, null);
            if (string.Equals(row.tab, "None", StringComparison.OrdinalIgnoreCase)) return (true, null);
            if (Enum.TryParse<ContractPopup.Tab>(row.tab, true, out var tab)) return (true, tab);
            Debug.LogError($"[튜토리얼] {row.id}: 모르는 탭 '{row.tab}'");
            return (false, null);
        }

        Contracts.Desk DeskOf(TutorialStepRow row, string arg)
        {
            if (Enum.TryParse<Contracts.Desk>(arg, true, out var desk)) return desk;
            Debug.LogError($"[튜토리얼] {row.id}: 모르는 컴퓨터 '{arg}'");
            return Contracts.Desk.Phone;
        }

        /// <summary>오브젝트 id. `@load` · `@shelf` = 그 지역 색 상차 · 선반. 빈칸 = null.</summary>
        string ObjectId(string id, int region)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (id == "@load") return LoadOf(region).id;
            if (id == "@shelf") return ShelfOf(region)?.id;
            return id;
        }

        bool RegionShelfExists(int region, bool filled) => Find<Shelf>(s => s.Item == Region(region).Items[0] && (!filled || s.Count.CurrentValue > 0)) != null;

        /// <summary>사장실에서 가까운 새로 열린 빈 칸을 반짝인다.</summary>
        void GlowNewCell()
        {
            var boss = siteGrid.IsUnlocked(BossId) ? siteGrid.WorldToCell(DeskPc(Contracts.Desk.Boss)?.position ?? Vector3.zero) : Vector2Int.zero;
            if (siteGrid.TryFindEmptyCell(boss, out var cell)) ShowGlow(cell);
        }

        /// <summary>화살표 대상 (null = 강조 · 화살표 없음).</summary>
        Func<Transform> TargetOf(TutorialStepRow row, string placeId, int region)
        {
            switch (row.target)
            {
                case TutorialTarget.None: return null;
                case TutorialTarget.Glow:
                case TutorialTarget.NewCell: return () => glow != null ? glow.transform : null;
                case TutorialTarget.Desk: { var desk = DeskOf(row, row.targetArg); return () => DeskPc(desk); }
                case TutorialTarget.DeskIdle: { var desk = DeskOf(row, row.targetArg); return () => Placing() || contractPopup.IsOpen ? null : DeskPc(desk); }
                case TutorialTarget.DeskNotPlacing: { var desk = DeskOf(row, row.targetArg); return () => Placing() ? null : DeskPc(desk); }
                case TutorialTarget.BuyPlace:
                {
                    // 주문 전화기 사는 탭에서 사서 → 센터 모형 탁자 [배치]에서 놓기 (M56-13). 보관함에 있으면(시작 세트 · 이미 삼) 화살표 · 탭 잠금이 모형 탁자 [배치]로
                    var (set, tab) = TabOf(row);
                    var buyTab = set && tab != null ? tab.Value : RestObject(placeId) ? ContractPopup.Tab.Rest : ContractPopup.Tab.Object; // 빈칸 = 쉼 오브젝트면 [쉼]
                    ContractPopup.Tab? locked = null;
                    return () =>
                    {
                        var stored = InStorage(placeId);
                        var lockTo = stored ? ContractPopup.Tab.Place : buyTab;
                        if (locked != lockTo) contractPopup.SetTutorialTab(locked = lockTo);
                        return Placing() ? null : DeskPc(stored ? Contracts.Desk.Office : Contracts.Desk.Phone);
                    };
                }
                case TutorialTarget.PalletZone: return () => Find<StorageZone>(z => z.Storage.Kind == StorageKind.Pallet);
                case TutorialTarget.TruckPickupZone: return () => Find<TruckPickupZone>(_ => true);
                case TutorialTarget.PalletOrTruck: return () => PalletCount() > 0 ? Find<StorageZone>(z => z.Storage.Kind == StorageKind.Pallet) : Find<TruckPickupZone>(_ => true); // 팔레트가 비었으면 트럭에서 더
                case TutorialTarget.ShelfWithItem: return () => Find<Shelf>(s => s.Item != null);
                case TutorialTarget.TruckLoadZone: return () => Find<TruckLoadZone>(_ => true);
                case TutorialTarget.Pad: return Pad;
                case TutorialTarget.FullRestArea: return FullRestArea;
                case TutorialTarget.RestTrash: return () => Find<Staff.RestTrash>(_ => true);
                case TutorialTarget.TrashBin: return () => Find<Staff.TrashBinZone>(_ => true);
                case TutorialTarget.UpgradedShelf: return UpgradedShelf;
                case TutorialTarget.NewestWorker: return NewestWorker;
                case TutorialTarget.RestSeat: return () => Find<Staff.RestSeat>(_ => true);
                case TutorialTarget.PalletStorage: return () => StorageOf(StorageKind.Pallet, _ => true);
                case TutorialTarget.ScanStorage: return () => StorageOf(StorageKind.Scan, _ => true);
                case TutorialTarget.SortedAny: return SortedAny;
                case TutorialTarget.RegionShelf: return () => Find<Shelf>(s => s.Item == Region(region).Items[0]);
                case TutorialTarget.FirstBelt: return () => conveyorBelts.Count > 0 ? conveyorBelts[0].transform : null;
                case TutorialTarget.OutboundBay: return () => Find<OutboundBay>(_ => true);
                case TutorialTarget.ForkliftYard: return () => Find<Staff.ForkliftYard>(_ => true);
                case TutorialTarget.LastInboundBay: return () => inboundBays.Count > 1 ? inboundBays[^1].transform : null;
            }
            Debug.LogError($"[튜토리얼] {row.id}: 아직 없는 대상 {row.target}");
            return null;
        }

        /// <summary>끝 조건. begin = 단계가 시작할 때 기준값을 잡는 일 (없으면 null).</summary>
        Func<bool> DoneOf(TutorialStepRow row, Rect? spot, int region, out Action begin)
        {
            begin = null;
            var boxes = PartService.TutorialBoxes;
            switch (row.done)
            {
                case TutorialDone.Tap: return () => tapped;
                case TutorialDone.PopupOpen: return () => contractPopup.IsOpen;
                case TutorialDone.WalkSpot:
                {
                    var area = Grow(spot ?? default, 0.5f);
                    return () => contractPopup.IsOpen || player != null && area.Contains(new Vector2(player.transform.position.x, player.transform.position.z)); // 먼저 전화기를 열어도 넘어감
                }
                case TutorialDone.PlacedCount:
                {
                    var arg = (row.doneArg ?? "").Split('|');
                    var id = ObjectId(arg[0], region);
                    var count = arg.Length > 1 && int.TryParse(arg[1], out var n) ? n : 1;
                    return () => !Placing() && placedObjects.CountPlaced(id) >= count;
                }
                case TutorialDone.UnloadTruck: return () => playerUpgrades.UnloadTrucks > 0;
                case TutorialDone.LoadTruck: return () => playerUpgrades.LoadTrucks > 0;
                case TutorialDone.HangUp:
                    return () =>
                    {
                        if (contractPopup.IsOpen || Placing()) return false;
                        StartSequence.OpenTrucks(); // 첫 하차 트럭 (튜토리얼 동안 1대만)
                        return true;
                    };
                case TutorialDone.PalletHasBox: return () => Find<StorageZone>(z => z.Storage.Kind == StorageKind.Pallet && z.Storage.Count.CurrentValue > 0) != null;
                case TutorialDone.TruckDocked: return () => Find<TruckPickupZone>(z => z.Bay.DockedTruck != null) != null;
                case TutorialDone.TakenFromTruck: return () => Carrying() || PalletCount() > 0;
                case TutorialDone.DroppedOnPallet: return () => PalletCount() > 0 && !Carrying();
                case TutorialDone.PickedFromPallet: return () => Carrying(CargoOrigin.Unscanned) || ShelvedCount() > 0;
                case TutorialDone.Carrying: return Carrying;
                case TutorialDone.Shelved: return () => ShelvedCount() > 0;
                case TutorialDone.CollectBoxes: return () => ShelvedCount() + Loaded() >= boxes || Shipped(); // 트럭에 바로 실은 것도 센다
                case TutorialDone.TakeOut: return () => Carrying() || Loaded() > 0 || Shipped(); // 이미 상차해 봤으면 넘어감
                case TutorialDone.Loaded: return () => Loaded() > 0 || Shipped();
                case TutorialDone.Shipped: return Shipped;
                case TutorialDone.RegionShelfPlaced: return () => !Placing() && RegionShelfExists(region, false);
                case TutorialDone.RegionShelfFilled: return () => RegionShelfExists(region, true);
                case TutorialDone.PadPaid:
                {
                    var paid = 0;
                    begin = () => paid = siteExpansion.Pad != null ? siteExpansion.Pad.Paid : 0;
                    return () => siteExpansion.Pad == null || siteExpansion.Pad.Paid > paid;
                }
                case TutorialDone.DeskOpen: { var desk = DeskOf(row, row.doneArg); return () => contractPopup.IsOpen && contractPopup.OpenedDesk == desk; }
                case TutorialDone.TrashPicked: return () => trashCarry.Carried > 0 || Find<Staff.RestTrash>(_ => true) == null;
                case TutorialDone.TrashDropped: return () => trashCarry.Carried == 0;
                case TutorialDone.ShelfUpgraded: return () => UpgradedShelf() != null;
                case TutorialDone.BossUpgraded: return BossUpgraded;
                case TutorialDone.Hired:
                {
                    var hired = 0;
                    begin = () => hired = staffService.Workers.Count;
                    return () => staffService.Workers.Count > hired;
                }
                case TutorialDone.Assigned:
                {
                    var assigned = 0;
                    begin = () => assigned = Staff.StaffService.Assigned;
                    return () => Staff.StaffService.Assigned > assigned;
                }
                case TutorialDone.PopupClosed: return () => !contractPopup.IsOpen && !Placing();
                case TutorialDone.ScanFed: return () => StorageOf(StorageKind.Scan, s => s.Stored > 0) != null || SortedAny() != null;
                case TutorialDone.Sorted: return () => SortedAny() != null;
                case TutorialDone.BeltBuilt: return () => conveyorBelts.Count > 0 && !Placing();
                case TutorialDone.BeltCarrying: return () => ConveyorBelt.CountOnBelts(conveyorBelts, _ => true, _ => true) > 0;
                case TutorialDone.LoadStage: { var stage = int.TryParse(row.doneArg, out var n) ? n : 2; return () => playerUpgrades.LoadStage >= stage; }
                case TutorialDone.ForkliftKey: return ForkliftAssigned;
                case TutorialDone.RestSeatUpgraded: return () => Find<Staff.RestSeat>(s => s.Stage >= 2) != null;
            }
            Debug.LogError($"[튜토리얼] {row.id}: 아직 없는 끝 조건 {row.done}");
            return () => true;
        }

        /// <summary>글의 {…}을 지금 값으로.</summary>
        string Fill(string message, int region)
        {
            if (string.IsNullOrEmpty(message) || message.IndexOf('{') < 0) return message;
            message = message
                .Replace("{cash}", wallet.Cash.CurrentValue.ToString("N0"))
                .Replace("{capacity}", playerUpgrades.Capacity.ToString())
                .Replace("{boxes}", PartService.TutorialBoxes.ToString());
            if (message.Contains("{gains}")) message = message.Replace("{gains}", Gains(Level()));
            if (message.Contains("{region}") || message.Contains("{이/가}") || message.Contains("{을/를}"))
            {
                var name = Region(region).DisplayName;
                message = message.Replace("{region}", name).Replace("{이/가}", Core.Korean.Josa(name, "이", "가")).Replace("{을/를}", Core.Korean.Josa(name, "을", "를"));
            }
            return message;
        }
    }
}
