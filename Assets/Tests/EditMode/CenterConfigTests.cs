using System.Linq;
using APC.Data;
using APC.Site;
using APC.UI;
using NUnit.Framework;
using UnityEditor;

namespace APC.Tests
{
    /// <summary>새 물류센터 표 (N0-4): 가져오기 오류가 없고, 시작 돈으로 첫 트럭까지 갈 수 있다 (GDD v0.5 4.7).</summary>
    public sealed class CenterConfigTests
    {
        static CenterConfig Config => AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/Data/Castle/GameDatabase_Castle.asset").Center;

        static CenterBuildingRow Building(string id)
        {
            Assert.IsTrue(Config.Buildings.TryGet(id, out var row), id);
            return row;
        }

        [Test]
        public void Tables_ImportWithoutErrors()
        {
            Assert.That(Config.Buildings.ImportErrors, Is.Empty);
            Assert.That(Config.Levels.ImportErrors, Is.Empty);
            Assert.That(Config.Buildings.Rows, Is.Not.Empty);
            Assert.That(Config.Levels.Rows.Select(r => r.cells), Is.EqualTo(new[] { 3, 5, 7, 10 }));
            Assert.That(Config.Buildings.Rows.Max(r => r.level), Is.LessThanOrEqualTo(Config.Levels.Rows.Count));
        }

        /// <summary>하위 건물은 제 주요 건물보다 먼저 열리지 않는다.</summary>
        [Test]
        public void SubBuilding_OpensWithOrAfterParent()
        {
            foreach (var row in Config.Buildings.Rows.Where(r => !string.IsNullOrEmpty(r.parent)))
                Assert.GreaterOrEqual(row.level, Building(row.parent).level, row.id);
        }

        /// <summary>파는 것마다 그림 · 묶음이 있고, 레벨이 오를 때마다 새로 열리는 것이 있다 (상점 추가 안내).</summary>
        [Test]
        public void Shop_HasIconsAndNewsForEveryLevel()
        {
            var database = AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/Data/Castle/GameDatabase_Castle.asset");
            var shop = new CenterShop(database, null, null);
            for (var level = 1; level <= Config.Levels.Rows.Count; level++)
            {
                var opened = shop.OpenedAt(level);
                Assert.IsNotEmpty(opened, $"레벨 {level}");
                foreach (var definition in opened)
                {
                    Assert.IsNotNull(definition.icon, definition.id);
                    Assert.Less(shop.GroupOf(definition.id).order, int.MaxValue, definition.id);
                }
            }
            Assert.AreEqual(int.MaxValue, shop.MaxOf("ShelfBrown"), "선반은 제한 없음");
            Assert.AreEqual(1, shop.MaxOf(CenterMap.Rest));
        }

        /// <summary>건물마다 미니맵 그림 칸이 있다 — 빠뜨리면 오류 없이 지도에서만 사라진다. 문 · 기찻길은 그림 대신 선으로 그린다.</summary>
        [Test]
        public void MiniMap_HasIconForEveryBuilding()
        {
            var missing = Config.Buildings.Rows.Where(r => r.kind is CenterBuildingKind.Main or CenterBuildingKind.Sub && !MiniMap.Icons.ContainsKey(r.id)).Select(r => $"{r.id} ({r.name})");
            Assert.That(missing, Is.Empty, "`MiniMap.Icons`에 그림 칸을 적고 APC > UI > Bake MiniMap Icons");
        }

        /// <summary>겉모습 크기 (`CenterSizeConfig`): 놓는 건물마다 크기를 바꿀 모델이 있고, 모델 안쪽에 같이 커져 버릴 충돌체가 없다.</summary>
        [Test]
        public void Sizes_CoverEveryPlacedBuilding()
        {
            Assert.IsNotNull(Config.Sizes);
            var small = UnityEngine.ScriptableObject.CreateInstance<CenterSizeConfig>();
            var so = new SerializedObject(small);
            var each = so.GetIterator();
            for (var into = true; each.NextVisible(into); into = false)
                if (each.propertyType == SerializedPropertyType.Float) each.floatValue = 0.5f;
            so.ApplyModifiedPropertiesWithoutUndo();
            var objects = AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/Data/Castle/GameDatabase_Castle.asset").Objects;
            foreach (var row in Config.Buildings.Rows)
            {
                var prefab = objects.Get(row.id)?.prefab;
                if (prefab == null || row.id == "Office") continue; // 기찻길 · 기차, 사장실은 맵 위의 방이라 크기를 안 바꾼다
                Assert.AreEqual(0.5f, small.Of(row.id), row.id);
                var model = Visuals.SizedModel.ModelOf(prefab.transform);
                Assert.IsNotNull(model, row.id);
                Assert.IsNotEmpty(model.GetComponentsInChildren<UnityEngine.Renderer>(true), row.id);
                Assert.IsTrue(model.GetComponentsInChildren<UnityEngine.Collider>(true).All(c => c.transform == model && c is UnityEngine.BoxCollider), row.id);
            }
            UnityEngine.Object.DestroyImmediate(small);
        }

        [Test]
        public void CashPile_GivesBackEveryWon([Values(1, 80, 1200, 4807)] int amount)
        {
            var pile = new Logistics.CashPile(10, 40);
            pile.Add(amount);
            Assert.LessOrEqual(pile.Bundles, 40);
            var sum = pile.Take();
            pile.Add(200); // 줍는 도중에 또 떨어져도
            while (pile.Bundles > 0) sum += pile.Take();
            Assert.AreEqual(amount + 200, sum);
            Assert.AreEqual(0, pile.Amount);
        }

        [Test]
        public void CashBundle_DrawsInBuild() // 인스턴싱이 꺼진 재질은 기기에서 안 보인다
        {
            foreach (var renderer in Config.CashBundle.GetComponentsInChildren<UnityEngine.MeshRenderer>(true)) Assert.IsTrue(renderer.sharedMaterial.enableInstancing, renderer.sharedMaterial.name);
        }

        [Test]
        public void Inbound_IsRedBeforeAnyLoadGate() // 상차 게이트가 하나도 없으면 빨강 (GDD 6.2)
        {
            var database = AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/Data/Castle/GameDatabase_Castle.asset");
            for (var i = 0; i < 20; i++) Assert.AreEqual("A", Logistics.SharedStorage.PickInboundItem(null, null, null, database, 15).Id);
        }

        [Test]
        public void Colors_OpenInOrder() // 빨강 → 파랑(잠긴 구역) → 노랑(레벨 3) → 초록(레벨 4), 선반과 게이트가 같이 (GDD 6.1)
        {
            foreach (var (color, level, area, price) in new[] { ("Brown", 1, false, 10), ("Blue", 1, true, 15), ("Purple", 3, false, 25), ("Green", 4, false, 40) })
            foreach (var id in new[] { "Shelf" + color, "Load" + color })
            {
                Assert.AreEqual(level, Building(id).level, id);
                Assert.AreEqual(area, Building(id).afterArea, id);
                var database = AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/Data/Castle/GameDatabase_Castle.asset");
                Assert.AreEqual(price, database.Objects.Get(id).company.ContractUnitPrice, id);
            }
        }

        [Test]
        public void TruckStages_FollowCenterLevel() // 트럭 2 · 3 · 4단계 = 센터 레벨 2 · 3 · 4 (GDD 7.5)
        {
            var center = 1;
            var database = AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/Data/Castle/GameDatabase_Castle.asset");
            using var wallet = new Core.Wallet(1200 + 4500 + 12000);
            using var upgrades = new Core.PlayerUpgrades(database.Player, database.Logistics, wallet, null, centerLevel: () => center);
            upgrades.RestoreTrucks(new[] { 1, 1 }, new[] { 1, 1 });
            for (var stage = 2; stage <= 4; stage++)
            {
                Assert.IsFalse(upgrades.TryUpgradeLoadTrucks(), $"{stage}단계는 센터 레벨 {stage} 전에 잠김");
                Assert.IsFalse(upgrades.CanUpgradeUnloadTrucks);
                center = stage;
                Assert.IsTrue(upgrades.TryUpgradeLoadTrucks());
                upgrades.RestoreTrucks(new[] { 1, 1 }, new[] { stage, stage });
            }
            Assert.AreEqual(0, wallet.Cash.CurrentValue);
        }

        [Test]
        public void LockedArea_StandsBesideTheGate() // 잠긴 구역 자리 (GDD 4.5)
        {
            Assert.IsNotNull(Config.LockModel);
            var land = CenterMap.Land(CenterMap.Cells(3));
            var gate = new UnityEngine.Vector3(88f, 0f, -49f);
            var none = new UnityEngine.Rect[0];
            Assert.AreEqual(-56f, LockedArea.SpotBeside(land, gate, none).z, "아래 옆자리");
            var taken = new[] { new UnityEngine.Rect(86f, -59f, 4f, 6f) };
            Assert.AreEqual(-63f, LockedArea.SpotBeside(land, gate, taken).z, "옆이 차면 그 다음");
            Assert.AreEqual(84f, LockedArea.SpotBeside(land, gate, new[] { land }).x, "벽이 다 차도 열 수 있게 게이트 앞");
            // 시퀀스 배치: 첫 상차 게이트 (34, 15), 위쪽은 보관 구역 — 둘째 상차 게이트는 아래
            var first = new UnityEngine.Vector3(88f, 0f, -57f);
            var jenga = new UnityEngine.Rect(82.3f, -49.7f, 3.4f, 3.4f);
            Assert.AreEqual(-64f, LockedArea.SpotBeside(land, first, new[] { jenga }).z, "아래쪽 먼저");
            Assert.AreEqual(-71f, LockedArea.SpotBeside(land, first, new[] { jenga, new UnityEngine.Rect(84f, -65f, 1.5f, 2f) }).z, "돈 발판 자리만 막혀도 비킨다 (위는 젠가가 발판을 덮음)");
        }

        /// <summary>가장 비싼 알바만 뽑아도 게이트 2개 · 알바 2명 · 곰돌이 젠가 · 빨강 선반을 살 수 있다. 첫 트럭 = 8개.</summary>
        [Test]
        public void StartingCash_ReachesFirstShelf()
        {
            const int firstLoad = 8;
            var database = AssetDatabase.LoadAssetAtPath<GameDatabase>("Assets/Data/Castle/GameDatabase_Castle.asset");
            var hire = database.Staff.GetHireCost(4 * 5); // 능력치 4가지 × 최대 5
            var red = database.Companies[0].Items[0].UnitPrice;
            var beforeTruck = Config.StartingCash - Building("Unload").price - Building("LoadBrown").price - hire;
            Assert.GreaterOrEqual(beforeTruck, 0, "첫 트럭 전");
            Assert.GreaterOrEqual(beforeTruck + firstLoad * red - Building("Storage").price - Building("ShelfBrown").price - hire, 0, "두 번째 알바까지");
        }
    }
}
