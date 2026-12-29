using System;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using R3;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 오브젝트 보관함 (M31-3, GDD 4.3 2026-11-30): 산 오브젝트 · 배치에서 뺀 오브젝트를 **종류 + 단계별 개수**로 든다. 칸 제한 없음. 판매는 새 물류센터만 (`SellPriceOf`).
    /// 가진 개수 = 보관함 + 부지에 놓인 것(`PlacedObject`). 처음엔 카탈로그 `startCount`만 든다 (빨강 선반 4, M33-3 — 시작 구역에 깔린 것은 '놓인 것').
    /// 게임 중 메모리만 — 세이브(M31-9)는 `Export` · `Import`를 쓴다. `GameManager.Objects`.
    /// </summary>
    public sealed class ObjectInventory : IDisposable
    {
        /// <summary>구매를 막는 이유.</summary>
        public enum BuyBlock { None, Unknown, Locked, Max, NoMoney }

        readonly ObjectCatalog catalog;
        readonly Wallet wallet;
        readonly LevelProgress level;
        readonly Dictionary<(string id, int stage), int> counts = new();
        readonly Subject<Unit> changed = new();

        readonly Core.Registry<PlacedObject> placed; // 놓인 것 (R3-1, 옛 정적 목록) — 없으면 0개

        readonly float sellRate;
        readonly Func<WallMount, int?> dockCap; // 상하차 최대 수를 땅 단계로 (전체 맵만, R14: 옛 FullMap.Instance 분기) — null이면 레벨 표

        readonly CenterShop shop; // 새 물류센터: 잠김 · 최대 개수는 건물 표 (N1-5) — 다른 씬은 null

        public ObjectInventory(ObjectCatalog catalog, Wallet wallet, LevelProgress level, Core.Registry<PlacedObject> placed = null, Func<WallMount, int?> dockCap = null, float sellRate = 0f, CenterShop shop = null)
        {
            this.shop = shop;
            this.sellRate = sellRate;
            this.dockCap = dockCap;
            this.placed = placed;
            this.catalog = catalog;
            this.wallet = wallet;
            this.level = level;
            foreach (var definition in catalog.Objects)
            {
                if (definition.startCount > 0) counts[(definition.id, 1)] = definition.startCount; // 새 게임 시작 물건 (세이브를 불러오면 Import가 덮음)
            }
        }

        /// <summary>보관함이 바뀔 때 (구매 · 넣기 · 꺼내기 · 불러오기).</summary>
        public Observable<Unit> Changed => changed;

        /// <summary>보관함에 든 그 종류 · 단계 수.</summary>
        public int Count(string id, int stage = 1) => counts.TryGetValue((id, stage), out var n) ? n : 0;

        /// <summary>보관함에 든 그 종류 수 (모든 단계).</summary>
        public int CountAll(string id)
        {
            var n = 0;
            foreach (var pair in counts)
            {
                if (pair.Key.id == id) n += pair.Value;
            }
            return n;
        }

        /// <summary>가진 개수 = 보관함 + 놓인 것 (최대 개수 검사 기준).</summary>
        public int Owned(string id) => CountAll(id) + placed.CountPlaced(id);

        /// <summary>보관함 줄 (종류 · 단계 · 개수, 0개는 빠짐) — 배치 화면 카드용 (M31-5).</summary>
        public List<(ObjectDefinition definition, int stage, int count)> Entries()
        {
            var list = new List<(ObjectDefinition, int, int)>();
            foreach (var definition in catalog.Objects)
            {
                if (definition.id == CenterMap.TrainCar) continue; // 놓는 것이 아니라 기찻길을 달린다
                foreach (var pair in counts)
                {
                    if (pair.Key.id == definition.id && pair.Value > 0) list.Add((definition, pair.Key.stage, pair.Value));
                }
            }
            return list;
        }

        /// <summary>지금 레벨의 최대 개수 (M46-10: `maxPerLevel`, 없으면 `maxCount`). 새 물류센터는 건물 표, 제한 없으면 int.MaxValue.</summary>
        public int MaxOf(ObjectDefinition definition)
            => shop?.MaxOf(definition.id) is { } max ? max
                : definition.mount != WallMount.None && dockCap?.Invoke(definition.mount) is { } dock ? dock // 상하차는 땅 단계로 (GDD 13.1)
                : definition.maxPerLevel != null && definition.maxPerLevel.Length > 0
                ? definition.maxPerLevel[Mathf.Clamp(level.Level.CurrentValue - 1, 0, definition.maxPerLevel.Length - 1)]
                : definition.maxCount;

        /// <summary>최대 개수에 세는 수 = 같은 `limitGroup` 종류 합 (선반 4색, M46-10). 그룹 없으면 그 종류만.</summary>
        public int OwnedForLimit(ObjectDefinition definition)
        {
            if (shop != null || string.IsNullOrEmpty(definition.limitGroup)) return Owned(definition.id);
            var n = 0;
            foreach (var other in catalog.Objects)
            {
                if (other.limitGroup == definition.limitGroup) n += Owned(other.id);
            }
            return n;
        }

        /// <summary>다음 1개 값 (M56-4): price × priceRate^(가진 수 − 시작 무료 수). 같은 `priceGroup`은 합쳐 셈. ahead = 그만큼 더 산 뒤의 값 (여러 개 살 때 합계).</summary>
        public int PriceOf(ObjectDefinition definition, int ahead = 0) => NextPrice(definition, -ahead);

        /// <summary>팔 때 돌려받는 돈 = 마지막에 산 1개 값 × `CenterConfig.SellRate` (N1-3, GDD 4.4).</summary>
        public int SellPriceOf(ObjectDefinition definition) => Mathf.FloorToInt(NextPrice(definition, 1) * sellRate);

        /// <summary>지금보다 back개 적게 가졌을 때의 다음 1개 값.</summary>
        int NextPrice(ObjectDefinition definition, int back)
        {
            if (definition.priceRate <= 1f) return definition.price;
            int owned = 0, free = 0;
            foreach (var other in catalog.Objects)
            {
                if (other != definition && (string.IsNullOrEmpty(definition.priceGroup) || other.priceGroup != definition.priceGroup)) continue;
                owned += Owned(other.id);
                free += other.startCount;
            }
            return Rules.Pricing.NextPrice(definition.price, definition.priceRate, owned - back, free);
        }

        /// <summary>id로 다음 1개 값. 없으면 int.MaxValue.</summary>
        public int PriceOf(string id) => catalog.Get(id) is { } d ? PriceOf(d) : int.MaxValue;

        /// <summary>지금 살 수 있나 (해금 레벨 · 최대 개수 · 돈).</summary>
        public BuyBlock CanBuy(string id)
        {
            var definition = catalog.Get(id);
            if (definition == null) return BuyBlock.Unknown;
            if (shop != null ? shop.LockOf(id, Owned) != null : level.Level.CurrentValue < definition.unlockLevel) return BuyBlock.Locked;
            if (OwnedForLimit(definition) >= MaxOf(definition)) return BuyBlock.Max;
            if (wallet.Cash.CurrentValue < PriceOf(definition)) return BuyBlock.NoMoney;
            return BuyBlock.None;
        }

        /// <summary>산다 → 보관함 +1 (1단계). 막히면 false.</summary>
        public bool Buy(string id)
        {
            if (CanBuy(id) != BuyBlock.None || !wallet.TrySpend(PriceOf(id), what: catalog.Get(id).displayName)) return false;
            Add(id);
            return true;
        }

        /// <summary>보관함에 넣는다 (구매 · 배치에서 뺌 — 선반은 단계 유지).</summary>
        public void Add(string id, int stage = 1)
        {
            counts[(id, stage)] = Count(id, stage) + 1;
            changed.OnNext(Unit.Default);
        }

        /// <summary>보관함에서 하나 꺼낸다 (배치에 놓음). 없으면 false.</summary>
        public bool Take(string id, int stage = 1)
        {
            var n = Count(id, stage);
            if (n <= 0) return false;
            if (n == 1) counts.Remove((id, stage));
            else counts[(id, stage)] = n - 1;
            changed.OnNext(Unit.Default);
            return true;
        }

        /// <summary>세이브용 목록 (M31-9, 2026-12-15 `Region.inventory`).</summary>
        public StoredObjectDto[] Export()
        {
            var saved = new List<StoredObjectDto>();
            foreach (var pair in counts) saved.Add(new StoredObjectDto { id = pair.Key.id, stage = pair.Key.stage, count = pair.Value });
            return saved.ToArray();
        }

        /// <summary>세이브 목록을 불러와 보관함을 바꾼다. 카탈로그에 없는 id는 버린다.</summary>
        public void Import(StoredObjectDto[] saved)
        {
            counts.Clear();
            foreach (var o in saved)
            {
                if (catalog.Get(o.id) == null || o.count <= 0) continue;
                counts[(o.id, Mathf.Max(1, o.stage))] = o.count;
            }
            changed.OnNext(Unit.Default);
        }

        public void Dispose() => changed.Dispose();
    }
}
