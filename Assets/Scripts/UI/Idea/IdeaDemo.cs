using System.Collections;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Site;
using APC.Staff;
using APC.Workshop;
using UnityEngine;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 아이디어 시연 씬 `Scenes/IdeaDemo` 시작 · 시연 조작 (IdeaProposal 6장): 튜토리얼을 건너뛰고 부지 3장 · Lv.5로 연 뒤
    /// 위쪽 = 기존 색 상자 길(하차 → 분류 → 선반 → 상차), 아래쪽 = 신선 작업장(개봉대 · 냉장고 · 조합대 1대씩) + 교육장 + 쉼터를 놓는다.
    /// 신선 작업장엔 알바를 두지 않는다 — 처음엔 사장이 손으로 한 바퀴 돌고, 화면(`IdeaHud`)의 [장소]에서 빈자리를 채운다.
    /// 자리 · 인원 · 돈 모두 `임시`.
    /// </summary>
    public sealed class IdeaDemo : IdeaStage
    {
        [Inject] SiteGrid grid;
        [Inject] SiteExpansion expansion;
        [Inject] Areas areas;
        [Inject] GameDatabase database;
        [Inject] LevelProgress level;
        [Inject] PlayerUpgrades upgrades;
        [Inject] TutorialProgress tutorial;
        [Inject] Wallet wallet;
        [Inject] Toasts toasts;
        [Inject] Economy.PartService parts;
        [Inject] ObjectPlacer placer;
        [Inject] StaffService staff;
        [Inject] Characters.PlayerMover mover;
        [Inject] WorkshopService workshop;
        [Inject] TraitService traits;
        [Inject] GrowthPerks perks;
        [Inject] Registry<StationBelt> belts;
        [Inject] Registry<TrainingRoom> rooms;
        [Inject] LevelUpBanner banner;

        [SerializeField, Tooltip("부지 장 수 (3 = 4 × 4칸)")] int stage = 3;
        [SerializeField] int startLevel = 5;
        [SerializeField, Min(0), Tooltip("시작 돈 (₩) — 작업대를 바로 늘려 볼 수 있게 넉넉히")] int startCash = 6000;
        [SerializeField] Vector3 playerStart = new(21f, 0.1f, -28.5f);
        [SerializeField, Tooltip("기존 길 알바 수: 하차 · 분류 · 보관 · 상차")] int[] crew = { 2, 1, 3, 4 };

        /// <summary>작업대 자리 — 놓는 순서대로. 앞의 하나씩이 시작 배치.</summary>
        static readonly (StationKind kind, Vector3 at)[] Spots =
        {
            (StationKind.Open, new Vector3(23f, 0f, -23f)),
            (StationKind.Chill, new Vector3(30f, 0f, -23f)),
            (StationKind.Pack, new Vector3(38f, 0f, -23f)),
            (StationKind.Pack, new Vector3(38f, 0f, -28f)),
            (StationKind.Chill, new Vector3(30f, 0f, -28f)),
            (StationKind.Pack, new Vector3(38f, 0f, -33f)),
            (StationKind.Heat, new Vector3(30f, 0f, -33f)),
            (StationKind.Open, new Vector3(23f, 0f, -28f)),
            (StationKind.Gift, new Vector3(45.5f, 0f, -33f)),
            (StationKind.Heat, new Vector3(30f, 0f, -38f)),
            (StationKind.Chill, new Vector3(38f, 0f, -38f)),
            (StationKind.Pack, new Vector3(45.5f, 0f, -38f)),
        };

        /// <summary>처음 배치에서 못 놓은 것 (있으면 화면에 알린다).</summary>
        public string Problem { get; private set; } = "";

        IEnumerator Start()
        {
            while (grid.OpenedCells.Count == 0 || !tutorial.CanSkip) yield return null;
            yield return null; // 시작 세트 · 튜토리얼이 첫 프레임에 깔린 뒤

            while (expansion.Stage.CurrentValue < stage) expansion.Expand();
            level.ReachLevel(startLevel);
            var player = database.Player;
            upgrades.Restore(player.CarrySteps.Length / 2, player.SpeedSteps.Length / 2);
            upgrades.RestoreTrucks(new[] { player.OutboundTruckMax[player.OutboundTruckMax.Length - 1], 6 }, new[] { 1, 2 });
            tutorial.SkipAll();
            foreach (var zone in expansion.Catalog) if (zone.stage <= stage && !grid.IsUnlocked(zone.id)) grid.Unlock(zone.id);
            foreach (var entry in grid.Entries) if (entry.instance != null) DG.Tweening.ShortcutExtensions.DOKill(entry.instance.transform, true); // 구역 팝 중에 놓으면 자리가 틀어진다
            banner.Dismiss(); // 준비하며 올린 레벨의 축하는 건너뛴다
            ClearStarter();
            yield return null;

            Layout();
            grid.NotifyMoved(); // 벽 · 알바 길찾기 다시
            yield return null;
            Crew(); // 파트 시계를 켜기 전에 뽑아야 세 파트 모두 일한다
            StartSequence.ReleaseTutorial(parts); // 트럭 · 파트 시계 시작
            if (wallet.Cash.CurrentValue < startCash) wallet.Add(startCash - wallet.Cash.CurrentValue);
            mover.Teleport(playerStart, mover.transform.rotation);
            perks.Listening = true;
            perks.Grant(); // 첫 카드 한 장은 바로 골라 볼 수 있게
            Ready = true;
            GameLog.Info($"[IdeaDemo] 준비 끝 — Lv.{level.Level.CurrentValue} · 작업대 {workshop.Stations.Count} · 알바 {staff.Workers.Count}{(Problem.Length > 0 ? " · 못 놓음: " + Problem : "")}");
        }

        // 튜토리얼이 깔아 둔 시작 하차장 · 상차장 · 선반은 시연 자리와 겹치지 않게 치운다
        void ClearStarter()
        {
            foreach (var placed in FindObjectsByType<PlacedObject>(FindObjectsSortMode.None))
            {
                var definition = database.Objects.Get(placed.Id);
                if (definition == null || definition.required) continue; // 사장실 책상 · 저금통은 그대로
                placed.gameObject.SetActive(false);
                Destroy(placed.gameObject);
            }
        }

        void Layout()
        {
            // 벽에 붙는 것 먼저: 왼쪽 = 하차, 오른쪽 = 상차 (위에서부터 빨강 · 파랑 · 신선 · 온기 · 선물). 입구끼리 벽 한 칸을 띄워야 해서 7.5m마다
            Put("Unload", new Vector3(12f, 0f, -12f), 0f);
            Put("Unload", new Vector3(12f, 0f, -25f), 0f);
            var docks = new[] { "LoadBrown", "LoadBlue", "LoadFresh", "LoadWarm", "LoadGift" };
            for (var i = 0; i < docks.Length; i++) Put(docks[i], new Vector3(52f, 0f, -9f - 7.5f * i), 180f);

            // 위쪽: 기존 색 상자 길
            Put("SortStation", new Vector3(26f, 0f, -13f), 0f);
            var shelves = new[] { "ShelfBrown", "ShelfBlue", "ShelfBrown", "ShelfBlue", "ShelfBrown", "ShelfBlue" };
            for (var i = 0; i < shelves.Length; i++) Put(shelves[i], new Vector3(36f + 5f * (i / 2), 0f, i % 2 == 0 ? -9.5f : -15f), 0f);

            // 아래쪽: 신선 작업장 + 교육장 + 쉼터
            foreach (var kind in new[] { StationKind.Open, StationKind.Chill, StationKind.Pack }) Place(kind);
            Put("TrainingRoom", new Vector3(23f, 0f, -38f), 0f);
            Put("Sofa", new Vector3(9f, 0f, -35f), 0f);
            Put("Sofa", new Vector3(13f, 0f, -35f), 0f);
            Put("Sofa", new Vector3(9f, 0f, -39f), 0f);
            Put("VendingMachine", new Vector3(13f, 0f, -39.5f), 0f);
            Put("TrashBin", new Vector3(16f, 0f, -36f), 0f);
        }

        GameObject Put(string id, Vector3 at, float yaw)
        {
            var go = ((IObjectPlacing)placer).PlaceAt(id, at, yaw, out var why);
            if (go == null) Problem += $"{id}{at}({why}) ";
            return go;
        }

        void Crew()
        {
            var roles = new[] { StaffRole.Unload, StaffRole.Scan, StaffRole.Sort, StaffRole.Pick };
            for (var r = 0; r < roles.Length; r++)
                for (var i = 0; i < crew[r]; i++)
                {
                    var worker = staff.Spawn(roles[r]);
                    if (worker != null) staff.KeepAllDay(worker, roles[r]);
                }
            // 본보기 특성: 교육자로 쓸 두 명 (신선 담당 골드 — 같은 특성이라 가끔 플래티넘) + 자기 장소에서 바로 보이는 특성 셋
            Teach(StaffRole.Scan, 0, new TraitSlot(TraitId.Lecturer, TraitGrade.Silver), new TraitSlot(TraitId.FreshHand, TraitGrade.Gold));
            Teach(StaffRole.Sort, 0, new TraitSlot(TraitId.FreshHand, TraitGrade.Gold), new TraitSlot(TraitId.Mindless, TraitGrade.Silver));
            Teach(StaffRole.Unload, 0, new TraitSlot(TraitId.Alert, TraitGrade.Silver));
            Teach(StaffRole.Pick, 0, new TraitSlot(TraitId.Muscle, TraitGrade.Gold));
            Teach(StaffRole.Pick, 1, new TraitSlot(TraitId.LastSpurt, TraitGrade.Silver), new TraitSlot(TraitId.SwiftFoot, TraitGrade.Silver));

            void Teach(StaffRole role, int index, params TraitSlot[] slots)
            {
                foreach (var worker in staff.Workers)
                    if (worker.Role == role && index-- == 0) worker.Traits.Set(slots);
            }
        }

        // ── 화면 버튼 ─────────────────────────────

        public int PriceOf(StationKind kind) => database.Objects.Get(workshop.Config.Info(kind).objectId)?.price ?? 0;

        bool Place(StationKind kind)
        {
            foreach (var (spotKind, at) in Spots)
            {
                if (spotKind != kind || Taken(at)) continue;
                if (((IObjectPlacing)placer).PlaceAt(workshop.Config.Info(kind).objectId, at, 0f, out var why) != null) return true;
                Problem += $"{kind}{at}({why}) ";
            }
            return false;
        }

        bool Taken(Vector3 at)
        {
            foreach (var station in workshop.Stations) if ((station.transform.position - at).sqrMagnitude < 1f) return true;
            return false;
        }

        /// <summary>정해 둔 다음 자리에 작업대 하나 더 (값을 낸다). 안 되면 까닭, 되면 null.</summary>
        public string AddStation(StationKind kind)
        {
            var price = PriceOf(kind);
            if (wallet.Cash.CurrentValue < price) return "돈이 모자라요";
            if (!Place(kind)) return "정해 둔 자리가 다 찼어요 — 컴퓨터의 배치 화면에서 직접 놓아 주세요";
            wallet.TrySpend(price);
            grid.NotifyMoved();
            return null;
        }

        /// <summary>벨트로 이을 수 있는 다음 짝 (가까운 것부터). 없으면 false.</summary>
        public bool NextBelt(out Workstation from, out Workstation to)
        {
            from = to = null;
            var best = float.MaxValue;
            foreach (var a in workshop.Stations)
                foreach (var b in workshop.Stations)
                {
                    if (a == b || !StationBelt.Fits(a, b) || Linked(a, b)) continue;
                    var distance = (a.transform.position - b.transform.position).sqrMagnitude;
                    if (distance >= best) continue;
                    (from, to, best) = (a, b, distance);
                }
            return from != null;

            bool Linked(Workstation a, Workstation b)
            {
                foreach (var belt in belts) if (belt.From == a && (belt.To == b || belt.To.Kind == b.Kind) || belt.To == b && belt.From.Kind == a.Kind) return true; // 한 작업대는 종류마다 한 줄
                return false;
            }
        }

        public string AddBelt()
        {
            if (!NextBelt(out var from, out var to)) return "더 이을 곳이 없어요";
            if (wallet.Cash.CurrentValue < workshop.Config.BeltPrice) return "돈이 모자라요";
            if (StationBelt.Connect(from, to, belts, database) == null) return "너무 멀어요";
            wallet.TrySpend(workshop.Config.BeltPrice);
            return null;
        }

        public int BeltCount => belts.Count;

        public void ClearBelts()
        {
            for (var i = belts.Count - 1; i >= 0; i--) Destroy(belts[i].gameObject);
        }

        /// <summary>시연: 그 레벨까지 바로 올린다 (레시피 · 상차가 함께 열리고, 오른 만큼 성장 카드가 쌓인다).</summary>
        public void ReachLevel(int to)
        {
            level.ReachLevel(to);
            banner.Dismiss(); // 레벨마다 하나씩 8번 뜨지 않게
            toasts.Show(ToastKind.Info, $"Lv.{to} — 성장 카드 {perks.Pending}장을 고를 수 있어요");
        }

        static readonly Place[] places = { new(StaffRole.Unload), new(StaffRole.Scan), new(StaffRole.Sort), new(StaffRole.Pick), new(StaffRole.Fresh) };
        public override IReadOnlyList<Place> Places => places;

        /// <summary>그 장소의 지금 파트 빈자리.</summary>
        public int FreeSeats(StaffRole role)
        {
            var slots = staff.SlotCount(role);
            return slots == int.MaxValue ? 0 : Mathf.Max(0, slots - staff.CountRoleForPart(role, Mathf.Max(1, parts.Part.CurrentValue)));
        }

        public override int FreeSeats(Place place) => FreeSeats(place.Role);
        public override int Count(Place place) => staff.CountRole(place.Role);

        public StaffWorker FillSeat(StaffRole role) => staff.HireInto(role, allDay: true);
        public override bool FillSeat(Place place) => FillSeat(place.Role) != null;
        public override bool Move(StaffWorker worker, Place place) => Move(worker, place.Role);

        /// <summary>일하던 알바를 그 장소로 옮긴다 (세 파트 모두).</summary>
        public bool Move(StaffWorker worker, StaffRole role)
        {
            if (FreeSeats(role) <= 0) return false;
            if (!staff.AssignRole(worker, Mathf.Max(1, parts.Part.CurrentValue), role)) return false;
            staff.KeepAllDay(worker, role);
            return true;
        }

        public override TrainingRoom Room => rooms.Count > 0 ? rooms[0] : null;
        public override string NoRoom => "교육장이 없어요. 컴퓨터의 배치 화면에서 놓아 주세요.";
    }
}
