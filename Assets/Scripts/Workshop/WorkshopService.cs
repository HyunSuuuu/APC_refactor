using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Interaction;
using APC.Logistics;
using R3;
using UnityEngine;

namespace APC.Workshop
{
    /// <summary>
    /// 신선 작업장 전체 (IdeaProposal 3장) — 씬 서비스, 시연 씬에만 (다른 씬은 null = 기능 없음).
    /// 재료 유입(필요한 만큼만 트럭에 섞기), 작업대마다 더 보낼 수 있는 수, 레시피 열림, 라인 진단(어디가 막혔나 · 무엇을 늘릴까).
    /// </summary>
    public sealed class WorkshopService
    {
        const float RateWindow = 60f; // 분당 생산을 재는 시간 (초)

        readonly GameDatabase database;
        readonly Registry<Workstation> stations;
        readonly Registry<SharedStorage> storages;
        readonly CarriedIndex carried;
        readonly LevelProgress level;
        readonly GrowthPerks perks;
        readonly Dictionary<ItemDefinition, int> reserved = new(); // 알바가 가지러 가는 중인 수
        readonly Queue<(float time, ItemDefinition item, int count)> made = new();
        readonly Dictionary<ItemDefinition, int> total = new();
        readonly Subject<(Workstation station, ItemDefinition item, int count)> crafted = new();

        public WorkshopService(GameDatabase database, Registry<Workstation> stations, Registry<SharedStorage> storages, CarriedIndex carried, LevelProgress level, GrowthPerks perks)
        {
            this.database = database;
            this.stations = stations;
            this.storages = storages;
            this.carried = carried;
            this.level = level;
            this.perks = perks;
        }

        public WorkshopConfig Config => database.Workshop;
        public Registry<Workstation> Stations => stations;
        public Observable<(Workstation station, ItemDefinition item, int count)> Crafted => crafted;

        /// <summary>모든 작업대 속도 배율 (성장 카드).</summary>
        public float StationSpeed => perks != null ? perks.StationSpeed : 1f;

        // ── 열림 ─────────────────────────────

        public bool IsOpen(StationRecipe recipe) => level.Level.CurrentValue >= recipe.unlockLevel;

        public bool IsOpen(MaterialLine line)
        {
            foreach (var recipe in Config.Recipes) if (recipe.output == line.product) return IsOpen(recipe);
            return false;
        }

        public int Count(StationKind kind)
        {
            var n = 0;
            foreach (var station in stations) if (station.Kind == kind) n++;
            return n;
        }

        /// <summary>라인이 다 놓였나 — 하나라도 없으면 재료가 안 온다.</summary>
        public bool LineReady(MaterialLine line)
        {
            if (!IsOpen(line)) return false;
            foreach (var kind in line.stations) if (Count(kind) == 0) return false;
            return true;
        }

        /// <summary>그 완성품을 만들 수 있다 — 상차 트럭이 와도 된다 (선반이 없는 상품).</summary>
        public bool Makes(ItemDefinition item)
        {
            foreach (var line in Config.Lines) if (line.product == item) return LineReady(line);
            foreach (var station in stations) if (station.Produces(item)) return true; // 선물 세트
            return false;
        }

        // ── 유입: 필요한 만큼만 (3.4) ─────────────────────────────

        /// <summary>하차 상자 1개를 재료로 바꿀까: 열린 라인마다 상품 · 팩 재고가 목표보다 적을 때만. 아니면 null (일반 상자).</summary>
        public ItemDefinition PickMaterial()
        {
            if (Random.value >= Config.MaterialShare) return null;
            MaterialLine best = null;
            var bestMix = Rules.WorkshopMath.Mix.None;
            var bestStock = int.MaxValue;
            foreach (var line in Config.Lines)
            {
                if (!LineReady(line)) continue;
                var goods = 0;
                foreach (var item in line.goods) goods += Stock(item);
                var packs = Stock(line.packBox) * line.packPerBox;
                foreach (var pack in line.packs) packs += Stock(pack);
                var mix = Rules.WorkshopMath.PickMix(goods, packs, Target(line));
                var stock = Mathf.Min(goods, packs);
                if (mix == Rules.WorkshopMath.Mix.None || stock >= bestStock) continue;
                best = line;
                bestMix = mix;
                bestStock = stock;
            }
            if (best == null) return null;
            return bestMix == Rules.WorkshopMath.Mix.Pack ? best.packBox : best.goods[Random.Range(0, best.goods.Length)];
        }

        // 두 라인이 조합대를 나눠 쓰므로 목표도 열린 라인 수로 나눈다
        int Target(MaterialLine line)
        {
            var open = 0;
            foreach (var other in Config.Lines) if (LineReady(other)) open++;
            return Mathf.CeilToInt((float)Config.StockPerPack * Mathf.Max(1, Count(StationKind.Pack)) / Mathf.Max(1, open));
        }

        /// <summary>그 물건 재고: 작업대 · 하차 팔레트 · 알바 손.</summary>
        public int Stock(ItemDefinition item)
        {
            var n = carried.Count(item, CargoOrigin.Material) + carried.Count(item, CargoOrigin.Truck);
            foreach (var station in stations) n += station.Stock(item);
            foreach (var storage in storages) if (storage.Kind == StorageKind.Pallet) n += storage.CountOf(item);
            return n;
        }

        // ── 나르기: 받는 쪽 빈자리만큼 ─────────────────────────────

        /// <summary>작업대들이 그 물건을 더 받을 수 있는 수 (들고 가는 것을 뺌).</summary>
        int FreeFor(ItemDefinition item)
        {
            var free = 0;
            foreach (var station in stations) free += station.Free(item);
            return free - carried.Count(item, CargoOrigin.Material);
        }

        /// <summary>급한 주문이 떠 있는 완성품 (MarketService) — 그동안 알바는 이것을 선물 재료로 쓰지 않고 트럭에 싣는다.</summary>
        internal ItemDefinition Rushing { get; set; }

        /// <summary>그 사람이 그 물건을 더 집어도 되는 수. 알바는 남의 예약을 빼고, 플레이어는 자기 손을 뺀다.</summary>
        public int AllowanceFor(Interactor who, InteractionZone at, ItemDefinition item)
        {
            var free = FreeFor(item);
            if (free <= 0 || who == null || who.RestrictToTarget && item == Rushing) return 0;
            if (!who.RestrictToTarget) return free - CarriedIndex.HeldByPlayer(who, item, CargoOrigin.Material) - (item.IsMaterial ? 0 : CarriedIndex.HeldByPlayer(who, item, CargoOrigin.Shelf));
            return free - Reserved(item) + who.Reserved(at, item);
        }

        int Reserved(ItemDefinition item) => reserved.TryGetValue(item, out var n) ? n : 0;
        internal void Reserve(ItemDefinition item, int count) => reserved[item] = Reserved(item) + count;
        internal void Unreserve(ItemDefinition item, int count) => reserved[item] = Mathf.Max(0, Reserved(item) - count);

        /// <summary>그 물건을 받는 작업대들이 찬 비율 (비어 있을수록 급하다).</summary>
        public float FillOf(ItemDefinition item)
        {
            var fill = 1f;
            foreach (var station in stations) fill = Mathf.Min(fill, station.FillOf(item));
            return fill;
        }

        const float Hunger = 20f; // 다음 작업대가 가득이면 이만큼(m) 멀게 본다 — 빈 칸부터 채우게 `임시`

        /// <summary>신선 작업장 알바가 가지러 갈 곳 고르기: 그곳 재료를 받는 작업대가 찰수록 큰 벌점 (m).</summary>
        internal float FillPenalty(CargoZone zone)
        {
            var fill = 1f;
            switch (zone)
            {
                case StationOutputZone { Station: { } station }:
                    for (var i = 0; i < station.TrayCount; i++) if (station.TrayStock(i) > 0) fill = Mathf.Min(fill, FillOf(station.TrayItem(i)));
                    break;
                case StorageZone { Storage: { } storage }:
                    foreach (var line in Config.Lines)
                    {
                        if (storage.CountOf(line.packBox) > 0) fill = Mathf.Min(fill, FillOf(line.packBox));
                        foreach (var item in line.goods) if (storage.CountOf(item) > 0) fill = Mathf.Min(fill, FillOf(item));
                    }
                    break;
            }
            return fill * Hunger;
        }

        // ── 생산 기록 · 라인 진단 ─────────────────────────────

        internal void NotifyMade(Workstation station, ItemDefinition item, int count)
        {
            made.Enqueue((Time.time, item, count));
            total[item] = MadeTotal(item) + count;
            crafted.OnNext((station, item, count));
        }

        /// <summary>지금까지 만든 수.</summary>
        public int MadeTotal(ItemDefinition item) => total.TryGetValue(item, out var n) ? n : 0;

        /// <summary>최근 1분 동안 만든 수.</summary>
        public int MadePerMinute(ItemDefinition item)
        {
            while (made.Count > 0 && Time.time - made.Peek().time > RateWindow) made.Dequeue();
            var n = 0;
            foreach (var entry in made) if (entry.item == item) n += entry.count;
            return n;
        }

        /// <summary>작업대 수로 계산한 최대 처리량 (분당 완성품)과 막히는 작업대 — 재료 · 사람이 충분할 때.</summary>
        public float MaxPerMinute(MaterialLine line, out StationKind bottleneck, StationKind? plusOne = null)
        {
            var counts = new int[line.stations.Length];
            var rates = new float[line.stations.Length];
            for (var i = 0; i < line.stations.Length; i++)
            {
                counts[i] = Count(line.stations[i]) + (plusOne == line.stations[i] ? 1 : 0);
                foreach (var recipe in Config.Recipes)
                    if (recipe.kind == line.stations[i] && Feeds(recipe, line)) rates[i] = Rules.WorkshopMath.PerMinute(recipe.seconds, recipe.outputCount) * StationSpeed;
            }
            var rate = Rules.WorkshopMath.Throughput(counts, rates, out var index);
            bottleneck = index >= 0 ? line.stations[index] : line.stations[0];
            return rate;
        }

        static bool Feeds(StationRecipe recipe, MaterialLine line) => recipe.output == line.product || System.Array.IndexOf(line.packs, recipe.output) >= 0;

        float Usage(StationKind kind, StationBlock block)
        {
            float sum = 0f;
            var n = 0;
            foreach (var station in stations)
            {
                if (station.Kind != kind) continue;
                sum += station.Usage(block);
                n++;
            }
            return n > 0 ? sum / n : 0f;
        }

        /// <summary>
        /// 라인 진단 (추가 아이디어): 지금 무엇이 막고 있고 무엇을 하면 되는지 한 줄. 최근 20초 상태를 보고 사람 → 완성품이 안 빠짐 → 재료 → 작업대 수 순서로 고른다.
        /// </summary>
        public string Diagnose(MaterialLine line, out bool healthy)
        {
            healthy = false;
            const float Often = 0.4f; // 이만큼 자주 멈추면 문제로 본다
            foreach (var kind in line.stations) if (Count(kind) == 0) return $"{Name(kind)}가 없어요 → 1대 놓기";
            if (MadeTotal(line.product) == 0) return "아직 만든 것이 없어요 → 직접 만들거나 알바 채우기";
            for (var i = line.stations.Length - 1; i >= 0; i--)
                if (Usage(line.stations[i], StationBlock.NoWorker) > Often) return $"{Name(line.stations[i])}에 일할 사람이 없어요 → 알바 더 두기 · 벨트로 나를 일 줄이기";
            if (Usage(StationKind.Pack, StationBlock.OutputFull) > Often) return "완성품이 안 빠져요 → 상차 알바 · 상차장 늘리기";
            var max = MaxPerMinute(line, out var bottleneck);
            if (Usage(StationKind.Pack, StationBlock.NoMaterial) > Often)
            {
                if (bottleneck != StationKind.Pack && Usage(bottleneck, StationBlock.None) > 0.6f) return Advice();
                return "조합대가 재료를 기다려요 → 나를 알바 더 두기 · 벨트 잇기";
            }
            if (Usage(StationKind.Pack, StationBlock.None) > 0.6f) return Advice();
            healthy = true;
            return "잘 돌아가고 있어요";

            string Advice()
            {
                var next = MaxPerMinute(line, out _, bottleneck);
                return next > max + 0.5f ? $"{Name(bottleneck)}가 가장 바빠요 → 1대 늘리면 분당 {max:0} → {next:0}개" : $"{Name(bottleneck)}와 다음 단계를 함께 늘려야 해요 (분당 {max:0}개)";
            }
        }

        string Name(StationKind kind) => Config.Info(kind)?.displayName ?? kind.ToString();
    }
}
