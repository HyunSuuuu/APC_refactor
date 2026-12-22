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
            var step = new Step { Message = row.message, PlaceId = string.IsNullOrEmpty(row.place) ? null : row.place, NoSpotlight = row.noSpotlight };
            var lockTab = TabOf(row);
            step.Target = TargetOf(row, spot);
            var done = DoneOf(row, spot, out var beginDone);
            step.Done = done;
            step.Begin = () =>
            {
                if (lockTab.set) contractPopup.SetTutorialTab(lockTab.tab);
                GlowRect(spot);
                ObjectPlacer.HintRect = step.PlaceId != null ? spot : null;
                step.Message = Fill(row.message);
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

        Contracts.Desk DeskOf(TutorialStepRow row)
        {
            if (Enum.TryParse<Contracts.Desk>(row.targetArg, true, out var desk)) return desk;
            Debug.LogError($"[튜토리얼] {row.id}: 모르는 컴퓨터 '{row.targetArg}'");
            return Contracts.Desk.Phone;
        }

        /// <summary>화살표 대상 (null = 강조 · 화살표 없음).</summary>
        Func<Transform> TargetOf(TutorialStepRow row, Rect? spot)
        {
            switch (row.target)
            {
                case TutorialTarget.None: return null;
                case TutorialTarget.Glow: return () => glow != null ? glow.transform : null;
                case TutorialTarget.Desk: { var desk = DeskOf(row); return () => DeskPc(desk); }
                case TutorialTarget.DeskIdle: { var desk = DeskOf(row); return () => Placing() || contractPopup.IsOpen ? null : DeskPc(desk); }
                case TutorialTarget.DeskNotPlacing: { var desk = DeskOf(row); return () => Placing() ? null : DeskPc(desk); }
                case TutorialTarget.PalletZone: return () => Find<StorageZone>(z => z.Storage.Kind == StorageKind.Pallet);
                case TutorialTarget.ShelfWithItem: return () => Find<Shelf>(s => s.Item != null);
                case TutorialTarget.TruckLoadZone: return () => Find<TruckLoadZone>(_ => true);
            }
            Debug.LogError($"[튜토리얼] {row.id}: 아직 없는 대상 {row.target}");
            return null;
        }

        /// <summary>끝 조건. begin = 단계가 시작할 때 기준값을 잡는 일 (없으면 null).</summary>
        Func<bool> DoneOf(TutorialStepRow row, Rect? spot, out Action begin)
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
                    var id = arg[0];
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
                case TutorialDone.Carrying: return Carrying;
                case TutorialDone.Shelved: return () => ShelvedCount() > 0;
                case TutorialDone.CollectBoxes: return () => ShelvedCount() + Loaded() >= boxes || Shipped(); // 트럭에 바로 실은 것도 센다
                case TutorialDone.TakeOut: return () => Carrying() || Loaded() > 0 || Shipped(); // 이미 상차해 봤으면 넘어감
                case TutorialDone.Loaded: return () => Loaded() > 0 || Shipped();
                case TutorialDone.Shipped: return Shipped;
            }
            Debug.LogError($"[튜토리얼] {row.id}: 아직 없는 끝 조건 {row.done}");
            return () => true;
        }

        /// <summary>글의 {…}을 지금 값으로.</summary>
        string Fill(string message)
        {
            if (string.IsNullOrEmpty(message) || message.IndexOf('{') < 0) return message;
            return message
                .Replace("{cash}", wallet.Cash.CurrentValue.ToString("N0"))
                .Replace("{capacity}", playerUpgrades.Capacity.ToString())
                .Replace("{boxes}", PartService.TutorialBoxes.ToString());
        }
    }
}
