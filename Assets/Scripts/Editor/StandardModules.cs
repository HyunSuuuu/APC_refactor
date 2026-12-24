using APC.Data;
using System;
using System.Collections.Generic;
using APC.Contracts;
using APC.Interaction;
using APC.Logistics;
using APC.Site;
using APC.Staff;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace APC.EditorTools
{
    /// <summary>
    /// 기본 모듈 프리팹들 (Assets/Prefabs/Modules). 없을 때만 만들고, 디자이너가 고친 프리팹은 덮어쓰지 않는다.
    /// 다시 만들려면 메뉴 APC > Module > Rebuild Standard Modules.
    /// 모든 좌표는 모듈 중심 기준 (1칸 = −5 ~ +5).
    /// </summary>
    public static class StandardModules
    {
        const string PrefabRoot = "Assets/Prefabs";
        // 모듈 이름 바닥 글자(Label)는 뺌 (2026-12-15 사용자)

        /// <summary>
        /// SiteLayout id → 기본 모듈 (처음 배치할 때 config에 채운다). 같은 모듈을 여러 칸에 재사용한다. 6 × 4 배치 (GDD 4.1).
        /// 하차 · 상차장은 회전으로 주차장 방향을 정한다 (로컬 −x = 바깥, 0 = 왼쪽 · 90 = 위 · 180 = 오른쪽 · 270 = 아래).
        /// 같은 바깥 칸으로 트럭이 들어오는 두 주차장은 주차 칸을 서로 먼 쪽으로 비킨다 (_M = 반대쪽).
        /// </summary>
        public static readonly IReadOnlyDictionary<string, (string asset, int rotation)> DefaultAssignments = BuildAssignments();

        static Dictionary<string, (string, int)> BuildAssignments()
        {
            var map = new Dictionary<string, (string, int)>
            {
                ["Office"] = ("Module_Office", 0),
                ["In1"] = ("Module_LotInbound_M", 0),       // (4,2) 트럭 왼쪽에서, 주차 칸은 아래쪽
                ["StoreA1"] = ("Module_ShelfArea_A", 0),
                ["Out1"] = ("Module_LotOutbound_M", 180),   // (2,4) 트럭 오른쪽에서, 주차 칸은 위쪽
                ["StoreB"] = ("Module_ShelfArea_B", 0),
                ["StoreC"] = ("Module_ShelfArea_C", 0),
                ["In2"] = ("Module_LotInbound", 270),       // (3,1) 트럭 아래에서, 주차 칸은 왼쪽
                ["StoreD"] = ("Module_ShelfArea_D", 0),
                ["StoreA2"] = ("Module_ShelfArea_A", 0),
                ["Out2"] = ("Module_LotOutbound", 90),      // (3,5) 트럭 위에서, 주차 칸은 오른쪽
                ["Out3"] = ("Module_LotOutbound", 90),      // (3,6) 트럭 위에서
            };
            foreach (var placement in APC.Data.SiteLayout.EmptyCells) map[placement] = ("Module_Empty", 0);
            return map;
        }

        static readonly (string asset, SiteModule.ModuleKind kind, Action<GameObject> build)[] Builders =
        {
            ("Module_LotInbound", SiteModule.ModuleKind.Fixed, root => BuildLot(root, inbound: true, parkSide: 1f)),
            ("Module_LotInbound_M", SiteModule.ModuleKind.Fixed, root => BuildLot(root, inbound: true, parkSide: -1f)),
            ("Module_LotOutbound", SiteModule.ModuleKind.Fixed, root => BuildLot(root, inbound: false, parkSide: 1f)),
            ("Module_LotOutbound_M", SiteModule.ModuleKind.Fixed, root => BuildLot(root, inbound: false, parkSide: -1f)),
            ("Module_ShelfArea_A", SiteModule.ModuleKind.Movable, root => BuildShelfArea(root, "A")),
            ("Module_ShelfArea_B", SiteModule.ModuleKind.Movable, root => BuildShelfArea(root, "B")),
            ("Module_ShelfArea_C", SiteModule.ModuleKind.Movable, root => BuildShelfArea(root, "C")),
            ("Module_ShelfArea_D", SiteModule.ModuleKind.Movable, root => BuildShelfArea(root, "D", PalletRackPrefab())),
            ("Module_Office", SiteModule.ModuleKind.Fixed, BuildOffice),
            // 빈 공간 (바닥만): 걸어 다닐 수 있고, 해금 모듈이 이 칸에 붙으면 꺼진다 (GDD 4.1)
            ("Module_Empty", SiteModule.ModuleKind.Empty, _ => { }),
        };

        [MenuItem("APC/Module/Rebuild Standard Modules (덮어쓰기)")]
        static void RebuildAll()
        {
            if (!EditorUtility.DisplayDialog("기본 모듈 다시 만들기", "기본 모듈 프리팹을 모두 덮어씁니다. 프리팹에서 고친 내용은 사라집니다.", "덮어쓰기", "취소")) return;
            EnsureAll(overwrite: true);
        }

        public static void EnsureAll(bool overwrite)
        {
            foreach (var (asset, _, _) in Builders)
            {
                if (!overwrite && ModuleFactory.Load(asset) != null) continue;
                Rebuild(asset);
            }
        }

        /// <summary>기본 모듈 하나를 코드 기준으로 다시 만든다 (같은 경로에 덮어써서 참조는 유지된다).</summary>
        public static void Rebuild(string asset)
        {
            foreach (var (name, kind, build) in Builders)
            {
                if (name != asset) continue;
                var root = ModuleFactory.CreateEmpty(asset, Vector2Int.one, BuildKit.Database.Site.CellSize);
                root.GetComponent<SiteModule>().Configure(Vector2Int.one, BuildKit.Database.Site.CellSize, kind);
                build(root);
                ModuleFactory.Save(root, asset);
                return;
            }
            Debug.LogWarning($"[StandardModules] 기본 모듈 '{asset}'이 없습니다.");
        }

        // ── 모듈 ────────────────────────────────────────────────────────

        /// <summary>
        /// 하차장 · 상차장 (1칸, 가장자리용, GDD 4.1). 주차장은 **칸 바깥 가장자리(−x)** 에 붙어 있고,
        /// 바깥에 나타난 트럭이 후진으로 곧장 들어와 뒷문을 가장자리(슬라이드 도어 자리)에 댄다.
        /// 트럭 뒷문 앞(칸 안 가장자리)에 하차 · 상차 존. 하차장은 그 안쪽에 팔레트(공용 보관소)가 있고, 상차장은 상차 존 옆에 현금 존이 있다.
        /// parkSide(±1): 주차 칸을 가장자리를 따라 비킬 방향 — 같은 모서리를 향하는 두 주차장이 겹치지 않게.
        /// </summary>
        static void BuildLot(GameObject root, bool inbound, float parkSide)
        {
            var content = ModuleFactory.Content(root);
            const float edge = -5f;
            var lane = 2.5f * parkSide;                       // 주차 칸 중심 (가장자리를 따라)
            // 트럭 루트 기준 뒷면 −2.2 → 뒷면을 가장자리에 대려면 루트는 가장자리에서 2.2 바깥
            var park = new Vector3(edge - 2.2f, 0f, lane);
            var dock = new Vector3(-3.6f, 0f, lane);

            // 바깥 주차 칸 (칸 판정 밖이라 걸어 들어갈 수 없다)
            BuildKit.Cube("Asphalt", content, new Vector3(edge - 4f, 0.006f, lane), new Vector3(8f, 0.012f, 3.4f), BuildKit.Asphalt);
            foreach (var side in new[] { -1.75f, 1.75f })
                BuildKit.Cube("Line", content, new Vector3(edge - 4f, 0.014f, lane + side), new Vector3(8f, 0.012f, 0.12f), BuildKit.Mat("M_Line", Color.white));
            // 슬라이드 도어 자리 (나중에 모델로 교체)
            var frame = BuildKit.Mat("M_DoorFrame", new Color(0.45f, 0.47f, 0.5f));
            foreach (var side in new[] { -1.55f, 1.55f })
                BuildKit.Cube("DoorPost", content, new Vector3(edge, 1.3f, lane + side), new Vector3(0.2f, 2.6f, 0.2f), frame);
            BuildKit.Cube("DoorLintel", content, new Vector3(edge, 2.7f, lane), new Vector3(0.2f, 0.25f, 3.3f), frame);

            var bayGo = new GameObject(inbound ? "InboundBay" : "OutboundBay");
            bayGo.transform.SetParent(content, false);
            var parkPoint = new GameObject("ParkPoint").transform;
            parkPoint.SetParent(bayGo.transform, false);
            parkPoint.SetPositionAndRotation(park, Quaternion.LookRotation(Vector3.left));
            var spawnPoint = new GameObject("SpawnPoint").transform;
            spawnPoint.SetParent(bayGo.transform, false);
            spawnPoint.SetPositionAndRotation(park + new Vector3(-8f, 0f, 0f), Quaternion.LookRotation(Vector3.left));

            if (inbound)
            {
                var bay = bayGo.AddComponent<InboundBay>();
                BuildKit.SetRef(bay, "truckPrefab", TruckPrefab());
                BuildKit.SetRef(bay, "parkPoint", parkPoint);
                BuildKit.SetRef(bay, "spawnPoint", spawnPoint);
                var zone = BuildKit.Zone<TruckPickupZone>(content, "PickupZone", dock, new Vector2(2f, 2.6f),
                    new Color(0.85f, 0.75f, 0.4f), new Color(1f, 0.85f, 0.3f), "하차");
                BuildKit.SetRef(zone, "bay", bay);
                WorkSlots(zone, new Vector3(0.3f, 0f, -0.7f), new Vector3(0.3f, 0f, 0.7f)); // 트럭 뒷문 앞 좌우
                BuildPallet(content);
            }
            else
            {
                var bay = bayGo.AddComponent<OutboundBay>();
                BuildKit.SetRef(bay, "truckPrefab", OutboundTruckPrefab());
                BuildKit.SetRef(bay, "parkPoint", parkPoint);
                BuildKit.SetRef(bay, "spawnPoint", spawnPoint);
                var zone = BuildKit.Zone<TruckLoadZone>(content, "LoadZone", dock, new Vector2(2f, 2.6f),
                    new Color(0.85f, 0.65f, 0.45f), new Color(1f, 0.6f, 0.25f), "상차");
                BuildKit.SetRef(zone, "bay", bay);
                WorkSlots(zone, new Vector3(0.3f, 0f, -0.7f), new Vector3(0.3f, 0f, 0.7f));
            }
        }

        /// <summary>하차장 안의 팔레트(공용 보관소) + 둘레 존 하나 (내려놓기 우선, 없으면 선반 빈자리만큼 집기).</summary>
        static void BuildPallet(Transform content)
        {
            var storage = content.gameObject.AddComponent<SharedStorage>();
            var pallet = new Vector3(1.4f, 0f, 0f);
            BuildKit.Cube("Pallet", content, pallet + new Vector3(0f, 0.05f, 0f), new Vector3(2.8f, 0.1f, 2.4f), BuildKit.Mat("M_Pallet", new Color(0.6f, 0.45f, 0.28f)));
            var pileRoot = new GameObject("Pile").transform;
            pileRoot.SetParent(content, false);
            pileRoot.position = pallet + new Vector3(0f, 0.1f, 0f);
            BuildKit.SetRef(storage, "pileRoot", pileRoot);
            BuildKit.SetRef(storage, "countLabel", BuildKit.BillboardLabel(content, "0/10", pallet + new Vector3(0f, 2.2f, 0f), 7f));

            // 팔레트(2.8 × 2.4)를 0.7m씩 두른 존. 하차 존(x −4.6 ~ −2.6)과 겹치지 않는다.
            var zone = BuildKit.Zone<StorageZone>(content, "Zone", pallet, new Vector2(4.2f, 3.8f),
                new Color(0.5f, 0.72f, 0.5f), new Color(0.35f, 0.95f, 0.35f), null);
            BuildKit.SetRef(zone, "storage", storage);
            // 팔레트 네 변 (존 둘레 0.7m 띠 안)
            WorkSlots(zone, new Vector3(-1.8f, 0f, 0f), new Vector3(1.8f, 0f, 0f), new Vector3(0f, 0f, -1.6f), new Vector3(0f, 0f, 1.6f));
        }

        /// <summary>보관 더미 하나 (팔레트와 같은 SharedStorage, 쓰임은 kind). 자기 오브젝트에 붙인다.</summary>
        static SharedStorage Storage(Transform content, string name, StorageKind kind, Vector3 pilePosition, CargoGridLayout layout, string countText)
        {
            var go = new GameObject(name);
            go.transform.SetParent(content, false);
            var storage = go.AddComponent<SharedStorage>();
            var pileRoot = new GameObject("Pile").transform;
            pileRoot.SetParent(go.transform, false);
            pileRoot.position = pilePosition;
            BuildKit.SetRef(storage, "pileRoot", pileRoot);
            BuildKit.SetRef(storage, "countLabel", BuildKit.BillboardLabel(go.transform, countText, pilePosition + new Vector3(0f, 2f, 0f), 6f));
            var so = new SerializedObject(storage);
            so.FindProperty("kind").enumValueIndex = (int)kind;
            var grid = so.FindProperty("layout");
            grid.FindPropertyRelative("columns").intValue = layout.columns;
            grid.FindPropertyRelative("rows").intValue = layout.rows;
            grid.FindPropertyRelative("spacing").floatValue = layout.spacing;
            grid.FindPropertyRelative("layerHeight").floatValue = layout.layerHeight;
            so.ApplyModifiedPropertiesWithoutUndo();
            return storage;
        }

        /// <summary>
        /// 알바 작업 지점 (WorkSlot, M6). offsets = 존 중심 기준, 존 사각형 안이어야 한다 (알바가 서면 그 존이 잡히게).
        /// 슬롯은 존 중심을 바라본다.
        /// </summary>
        static void WorkSlots(InteractionZone zone, params Vector3[] offsets)
        {
            for (var i = 0; i < offsets.Length; i++)
            {
                var go = new GameObject($"WorkSlot_{i + 1}");
                go.transform.SetParent(zone.transform, false);
                go.transform.position = zone.transform.position + offsets[i];
                if (offsets[i].sqrMagnitude > 0f) go.transform.rotation = Quaternion.LookRotation(-offsets[i]);
                go.AddComponent<WorkSlot>();
            }
        }

        /// <summary>
        /// 색 보관 구역 (GDD 4.1 · 7.3): + 모양 통로를 뺀 네 모서리에 그 색 선반 모델 4개 + 가운데 보관함 하나 (M20-2 통합).
        /// rack = 선반 대신 쓸 모양 (D 팔레트 랙).
        /// </summary>
        static void BuildShelfArea(GameObject root, string companyId, ShelfModel rack = null)
        {
            APC.Data.ItemDefinition item = null;
            foreach (var company in BuildKit.Database.Companies)
            {
                if (company.Id == companyId && company.Items.Count > 0) item = company.Items[0];
            }
            if (item == null) Debug.LogWarning($"[StandardModules] 회사 '{companyId}' 품목이 없어 선반 없이 만듭니다.");
            BuildShelfGroup(ModuleFactory.Content(root), item, rack);
        }

        /// <summary>
        /// 보관 구역 보관함 (GDD 7.4, M20-2): `ShelfArea` = ShelfSlot(품목 · 용량) + Shelf(보관함 · 수량 하나) + 가운데 사각 존 하나,
        /// 바로 아래 네 모서리에 선반 모델 중첩 프리팹 (Shelf.prefab을 고치면 모든 구역에 반영). 용량 0 = LogisticsConfig.shelfCapacity(24), 랙 16.
        /// </summary>
        public static Shelf BuildShelfGroup(Transform content, APC.Data.ItemDefinition item, ShelfModel rack = null)
        {
            var model = rack != null ? rack : ShelfPrefab();
            var area = new GameObject("ShelfArea");
            area.transform.SetParent(content, false);
            foreach (var offset in new[] { new Vector3(-2.4f, 0f, 2.4f), new Vector3(2.4f, 0f, 2.4f), new Vector3(-2.4f, 0f, -2.4f), new Vector3(2.4f, 0f, -2.4f) })
            {
                var instance = (GameObject)PrefabUtility.InstantiatePrefab(model.gameObject, area.transform);
                instance.transform.localPosition = offset;
            }
            var boxRoot = new GameObject("Boxes").transform;
            boxRoot.SetParent(area.transform, false);
            var label = BuildKit.BillboardLabel(area.transform, "0/24", new Vector3(0f, 2.5f, 0f), 6f);

            // 가운데 사각 존 하나 (크기 `임시`) — 모서리 선반 사이 통로 안
            var zone = rack != null
                ? BuildKit.Zone<ShelfZone>(area.transform, "Zone", Vector3.zero, new Vector2(2.4f, 2.4f), new Color(0.8f, 0.62f, 0.45f), new Color(1f, 0.6f, 0.2f), null)
                : BuildKit.Zone<ShelfZone>(area.transform, "Zone", Vector3.zero, new Vector2(2.4f, 2.4f), new Color(0.5f, 0.62f, 0.8f), new Color(0.35f, 0.7f, 1f), null);
            WorkSlots(zone, new Vector3(-0.8f, 0f, 0f), new Vector3(0.8f, 0f, 0f), new Vector3(0f, 0f, -0.8f), new Vector3(0f, 0f, 0.8f));

            var slot = area.AddComponent<ShelfSlot>();
            BuildKit.SetInt(slot, "unlockLevel", 1);
            BuildKit.SetRef(slot, "item", item);
            BuildKit.SetInt(slot, "capacity", rack != null ? 16 : 0); // 팔레트 랙 4개 × 4 (GDD 7.4)
            var shelf = area.AddComponent<Shelf>();
            BuildKit.SetRef(shelf, "boxRoot", boxRoot);
            BuildKit.SetRef(shelf, "countLabel", label);
            BuildKit.SetRef(zone, "shelf", shelf);
            return shelf;
        }

        /// <summary>사무실 (7번). 사장실 책상은 오른쪽 위.</summary>
        static void BuildOffice(GameObject root)
        {
            var content = ModuleFactory.Content(root);
            var pc = BuildKit.Zone<ContractPC>(content, "ContractPC", new Vector3(2f, 0f, 2f), new Vector2(2.2f, 2.2f),
                new Color(0.75f, 0.68f, 0.5f), new Color(1f, 0.85f, 0.3f), "계약 PC");
            var desk = new Vector3(2f, 0f, 3.6f);
            BuildKit.Cube("Desk", pc.transform, desk + new Vector3(0f, 0.4f, 0f), new Vector3(1.8f, 0.8f, 0.7f), BuildKit.Mat("M_Desk", new Color(0.55f, 0.4f, 0.3f)));
            BuildKit.Cube("Monitor", pc.transform, desk + new Vector3(0f, 1.1f, 0.1f), new Vector3(0.9f, 0.55f, 0.08f), BuildKit.Mat("M_Monitor", new Color(0.15f, 0.2f, 0.3f))); // 게이지는 플레이어 머리 위 HeadGaugeBar
            BuildPiggyBank(content, new Vector3(-2.6f, 0f, 2.6f));

            // 고용한 알바가 나타나는 곳: 사장실 책상 책상 건너편 = PC 존 바로 앞, PC 쪽을 바라봄 (GDD 11.1. 고용은 PC 팝업 고용 탭)
            var spawn = new GameObject("StaffSpawnPoint");
            spawn.transform.SetParent(content, false);
            spawn.transform.SetPositionAndRotation(new Vector3(2f, 0f, -0.4f), Quaternion.LookRotation(Vector3.forward));
            spawn.AddComponent<StaffSpawnPoint>();
        }

        /// <summary>사무실 투명 저금통 (GDD 8.3): 반투명 원통(사람 키) + 금색 동전 층(10단계, 아래부터) + 위 금액 글자.</summary>
        static void BuildPiggyBank(Transform parent, Vector3 position)
        {
            var go = new GameObject("PiggyBank");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = position;

            const float height = 1.8f;
            const float radius = 0.55f;
            var jar = new GameObject("Jar").transform;
            jar.SetParent(go.transform, false);
            BuildKit.Cube("Base", jar, position + new Vector3(0f, 0.06f, 0f), new Vector3(radius * 2.3f, 0.12f, radius * 2.3f), BuildKit.Mat("M_PiggyBase", new Color(0.45f, 0.4f, 0.38f)));

            // 동전 층: 피벗을 바닥에 둬서 y 크기로 아래부터 차오르게
            var fill = new GameObject("FillPivot").transform;
            fill.SetParent(jar, false);
            fill.position = position + new Vector3(0f, 0.12f, 0f);
            var coins = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            coins.name = "Coins";
            UnityEngine.Object.DestroyImmediate(coins.GetComponent<Collider>());
            coins.transform.SetParent(fill, false);
            coins.transform.localPosition = new Vector3(0f, 0.5f, 0f);
            coins.transform.localScale = new Vector3(radius * 1.8f, 0.5f, radius * 1.8f); // 원통은 높이 2 → 0.5배 = 1
            coins.GetComponent<Renderer>().sharedMaterial = BuildKit.Mat("M_Coins", new Color(0.45f, 0.75f, 0.4f)); // 지폐 층 (GDD 8.3, 2026-11-15) — 이름은 옛 동전 그대로
            fill.localScale = new Vector3(1f, 0f, 1f);

            var glass = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            glass.name = "Glass";
            UnityEngine.Object.DestroyImmediate(glass.GetComponent<Collider>());
            glass.transform.SetParent(jar, false);
            glass.transform.position = position + new Vector3(0f, 0.12f + height * 0.5f, 0f);
            glass.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            glass.GetComponent<Renderer>().sharedMaterial = BuildKit.TransparentMat("M_PiggyGlass", new Color(0.75f, 0.9f, 1f, 0.28f));

            var label = BuildKit.BillboardLabel(go.transform, "", position + new Vector3(0f, height + 0.6f, 0f), 6f);
            label.name = "Amount";
            BuildKit.FlatLabel(go.transform, "저금통", position + new Vector3(0f, 0.03f, -1.1f), 3f, new Color(0.35f, 0.35f, 0.35f));

            var view = go.AddComponent<APC.Economy.PiggyBankView>();
            BuildKit.SetRef(view, "fill", fill);
            BuildKit.SetRef(view, "jar", jar);
            BuildKit.SetRef(view, "amountLabel", label);
            var so = new SerializedObject(view);
            so.FindProperty("fullHeight").floatValue = height - 0.1f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ── 시설 프리팹 ─────────────────────────────────────────────────

        /// <summary>선반 모델 (GDD 7.4, M20-2): 모양 · 상자 칸 · 장애물만. 보관함 · 존 · 수량은 구역(BuildShelfGroup)이 갖는다.</summary>
        public static ShelfModel ShelfPrefab(bool overwrite = false)
        {
            var path = $"{PrefabRoot}/Shelf.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<ShelfModel>(path);
            if (existing != null && !overwrite) return existing;

            // 정사각형 선반 1.6m (한 단 3 × 3칸, 3단) (GDD 7.4)
            var root = new GameObject("Shelf");
            var metal = BuildKit.Mat("M_Shelf", new Color(0.35f, 0.45f, 0.6f));
            foreach (var x in new[] { -0.77f, 0.77f })
            foreach (var z in new[] { -0.77f, 0.77f })
                BuildKit.Cube("Post", root.transform, new Vector3(x, 0.85f, z), new Vector3(0.06f, 1.7f, 0.06f), metal);
            foreach (var y in new[] { 0.1f, 0.9f, 1.7f })
                BuildKit.Cube("Board", root.transform, new Vector3(0f, y, 0f), new Vector3(1.6f, 0.05f, 1.6f), metal);
            var icon = BuildKit.Cube("ItemIcon", root.transform, new Vector3(0f, 2.35f, 0f), new Vector3(0.6f, 0.06f, 0.6f), BuildKit.Mat("M_Tape", Color.white));
            var boxRoot = new GameObject("Boxes").transform;
            boxRoot.SetParent(root.transform, false);

            var shelf = root.AddComponent<ShelfModel>();
            BuildKit.SetRef(shelf, "boxRoot", boxRoot);
            BuildKit.SetRef(shelf, "iconRenderer", icon.GetComponent<Renderer>());

            // 장애물 (M6): 플레이어는 충돌체에 막히고, 알바는 네비메시 구멍(carve)을 돌아간다.
            // 충돌체가 바닥처럼 구워지지 않게 네비메시 굽기에서는 뺀다.
            var body = root.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, 0.9f, 0f);
            body.size = new Vector3(1.6f, 1.8f, 1.6f);
            var obstacle = root.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = body.center;
            obstacle.size = body.size;
            obstacle.carving = true;
            root.AddComponent<NavMeshModifier>().ignoreFromBuild = true;

            PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return AssetDatabase.LoadAssetAtPath<ShelfModel>(path);
        }

        /// <summary>
        /// D 가구 구역 팔레트 랙 모델 (GDD 7.4): 낮은 나무 팔레트 2 × 2 한 단 (용량은 구역에서). 장애물은 선반과 같다.
        /// 지게차 전용 규칙은 M11-8에서 붙인다.
        /// </summary>
        public static ShelfModel PalletRackPrefab(bool overwrite = false)
        {
            var path = $"{PrefabRoot}/PalletRack.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<ShelfModel>(path);
            if (existing != null && !overwrite) return existing;

            var root = new GameObject("PalletRack");
            var frame = BuildKit.Mat("M_RackFrame", new Color(0.9f, 0.5f, 0.15f));
            foreach (var x in new[] { -0.77f, 0.77f })
            foreach (var z in new[] { -0.77f, 0.77f })
                BuildKit.Cube("Post", root.transform, new Vector3(x, 0.6f, z), new Vector3(0.1f, 1.2f, 0.1f), frame);
            BuildKit.Cube("Pallet", root.transform, new Vector3(0f, 0.08f, 0f), new Vector3(1.6f, 0.16f, 1.6f), BuildKit.Mat("M_Pallet", new Color(0.7f, 0.52f, 0.32f)));
            var icon = BuildKit.Cube("ItemIcon", root.transform, new Vector3(0f, 1.9f, 0f), new Vector3(0.6f, 0.06f, 0.6f), BuildKit.Mat("M_Tape", Color.white));
            var boxRoot = new GameObject("Boxes").transform;
            boxRoot.SetParent(root.transform, false);

            var shelf = root.AddComponent<ShelfModel>();
            BuildKit.SetRef(shelf, "boxRoot", boxRoot);
            BuildKit.SetRef(shelf, "iconRenderer", icon.GetComponent<Renderer>());
            BuildKit.SetInt(shelf, "boxesPerSide", 2);
            BuildKit.SetFloat(shelf, "boxSpacing", 0.75f);
            BuildKit.SetFloat(shelf, "firstLevelHeight", 0.16f);

            var body = root.AddComponent<BoxCollider>();
            body.center = new Vector3(0f, 0.6f, 0f);
            body.size = new Vector3(1.6f, 1.2f, 1.6f);
            var obstacle = root.AddComponent<NavMeshObstacle>();
            obstacle.shape = NavMeshObstacleShape.Box;
            obstacle.center = body.center;
            obstacle.size = body.size;
            obstacle.carving = true;
            root.AddComponent<NavMeshModifier>().ignoreFromBuild = true;

            PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return AssetDatabase.LoadAssetAtPath<ShelfModel>(path);
        }

        public static InboundTruck TruckPrefab()
        {
            var path = $"{PrefabRoot}/InboundTruck.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<InboundTruck>(path);
            if (existing != null) return existing;

            var root = new GameObject("InboundTruck");
            BuildKit.Cube("Cargo", root.transform, new Vector3(0f, 1.5f, -0.5f), new Vector3(2.2f, 2.2f, 3.4f), BuildKit.Mat("M_TruckBody", new Color(0.92f, 0.92f, 0.9f)));
            BuildKit.Cube("Cab", root.transform, new Vector3(0f, 1.15f, 1.9f), new Vector3(2.2f, 1.8f, 1.4f), BuildKit.Mat("M_TruckCab", new Color(0.2f, 0.5f, 0.85f)));
            var exit = new GameObject("CargoExit").transform;
            exit.SetParent(root.transform, false);
            exit.localPosition = new Vector3(0f, 1f, -2.5f); // 뒷문 (후진 주차하면 물류센터 쪽)
            var label = BuildKit.BillboardLabel(root.transform, "8", new Vector3(0f, 3.5f, -0.5f), 11f);

            var truck = root.AddComponent<InboundTruck>();
            BuildKit.SetRef(truck, "cargoExit", exit);
            BuildKit.SetRef(truck, "countLabel", label);

            PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return AssetDatabase.LoadAssetAtPath<InboundTruck>(path);
        }

        /// <summary>출고 트럭: 입고 트럭과 같은 크기, 주황 운전석. 위에 주문 카드(품목 실은 수/필요 수).</summary>
        public static OutboundTruck OutboundTruckPrefab(bool overwrite = false)
        {
            var path = $"{PrefabRoot}/OutboundTruck.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<OutboundTruck>(path);
            if (existing != null && !overwrite) return existing;

            var root = new GameObject("OutboundTruck");
            BuildKit.Cube("Cargo", root.transform, new Vector3(0f, 1.5f, -0.5f), new Vector3(2.2f, 2.2f, 3.4f), BuildKit.Mat("M_TruckBody", new Color(0.92f, 0.92f, 0.9f)));
            BuildKit.Cube("Cab", root.transform, new Vector3(0f, 1.15f, 1.9f), new Vector3(2.2f, 1.8f, 1.4f), BuildKit.Mat("M_TruckCabOut", new Color(0.95f, 0.55f, 0.2f)));
            var entry = new GameObject("CargoEntry").transform;
            entry.SetParent(root.transform, false);
            entry.localPosition = new Vector3(0f, 1.2f, -2.3f); // 뒷문 (후진 주차하면 물류센터 쪽)
            var label = BuildKit.BillboardLabel(root.transform, "A1 0/3", new Vector3(0f, 4.4f, -0.5f), 8f);
            label.alignment = TMPro.TextAlignmentOptions.Bottom; // 줄이 늘면 위로 쌓인다
            label.rectTransform.sizeDelta = new Vector2(5f, 3f);
            label.name = "OrderLabel";

            var truck = root.AddComponent<OutboundTruck>();
            BuildKit.SetRef(truck, "cargoEntry", entry);
            BuildKit.SetRef(truck, "orderLabel", label);

            PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return AssetDatabase.LoadAssetAtPath<OutboundTruck>(path);
        }

        /// <summary>
        /// 공사장 가설 울타리 (칸 1개, GDD 4.1 · 9.3): 칸 둘레에 주황 · 흰 줄무늬 패널 + 기둥, 가운데 위에 `잠금해제 : LV N` 표지.
        /// SiteUnlocker가 다음 해금 구역에 놓는다.
        /// </summary>
        public static ConstructionFence ConstructionFencePrefab(bool overwrite = false)
        {
            var path = $"{PrefabRoot}/ConstructionFence.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<ConstructionFence>(path);
            if (existing != null && !overwrite) return existing;

            var root = new GameObject("ConstructionFence");
            var orange = BuildKit.Mat("M_FenceOrange", new Color(0.95f, 0.55f, 0.15f));
            var white = BuildKit.Mat("M_FenceWhite", new Color(0.95f, 0.95f, 0.92f));
            var post = BuildKit.Mat("M_FencePost", new Color(0.4f, 0.4f, 0.42f));
            const float half = 4.6f;   // 칸 가장자리에서 0.4m 안쪽
            const int panels = 5;      // 한 변 패널 수
            var length = half * 2f / panels;

            for (var side = 0; side < 4; side++)
            {
                var rotation = Quaternion.Euler(0f, side * 90f, 0f);
                for (var i = 0; i < panels; i++)
                {
                    var along = -half + length * (i + 0.5f);
                    var center = rotation * new Vector3(along, 0f, half);
                    var panel = BuildKit.Cube("Panel", root.transform, center + new Vector3(0f, 0.65f, 0f), new Vector3(length - 0.1f, 0.9f, 0.06f), i % 2 == 0 ? orange : white);
                    panel.transform.rotation = rotation;
                    var cornerPos = rotation * new Vector3(-half + length * i, 0f, half);
                    BuildKit.Cube("Post", root.transform, cornerPos + new Vector3(0f, 0.6f, 0f), new Vector3(0.12f, 1.2f, 0.12f), post);
                }
            }

            var sign = BuildKit.BillboardLabel(root.transform, "잠금해제 : LV 3", new Vector3(0f, 2.2f, 0f), 9f);
            sign.name = "Sign";
            sign.rectTransform.sizeDelta = new Vector2(8f, 1.6f);
            var fence = root.AddComponent<ConstructionFence>();
            BuildKit.SetRef(fence, "label", sign);

            PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return AssetDatabase.LoadAssetAtPath<ConstructionFence>(path);
        }

        /// <summary>
        /// 모듈 해금 발판 (GDD 4.4 · 9.3): 바닥 존 + 원형 게이지 + 남은 금액 + 이름. 위치 · 이름 · 비용은 실행 중 SiteUnlocker가 정한다.
        /// </summary>
        public static ExpansionPad ExpansionPadPrefab(bool overwrite = false)
        {
            var path = $"{PrefabRoot}/ExpansionPad.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<ExpansionPad>(path);
            if (existing != null && !overwrite) return existing;

            var holder = new GameObject("Holder");
            var pad = BuildKit.Zone<ExpansionPad>(holder.transform, "ExpansionPad", Vector3.zero, new Vector2(2.2f, 2.2f),
                new Color(0.45f, 0.75f, 0.45f), new Color(0.35f, 0.95f, 0.4f), null);
            var root = pad.gameObject;
            root.transform.SetParent(null, false);
            UnityEngine.Object.DestroyImmediate(holder);

            BuildKit.GaugeRing(pad, root.transform);
            var cost = BuildKit.FlatLabel(root.transform, "100", new Vector3(0f, 0.08f, 0f), 4.2f, Color.white);
            cost.name = "CostLabel";
            cost.font = BuildKit.TitleFont;
            var title = BuildKit.FlatLabel(root.transform, "확장", new Vector3(0f, 0.03f, -1.7f), 3.2f, Color.white);
            title.name = "NameLabel";
            BuildKit.SetRef(pad, "costLabel", cost);
            BuildKit.SetRef(pad, "nameLabel", title);

            PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return AssetDatabase.LoadAssetAtPath<ExpansionPad>(path);
        }

        /// <summary>
        /// 알바 (M6): 모델 uniformT(유니폼) · macaron · rabbit · SBS(코스튬) 중 하나(고용 때 정함, `Model` 아래) + 발밑 역할 색 원판 + 머리 위 운반 스택
        /// + CharacterAnimator (이동 = A* `StaffNav`, 2026-11-26 NavMeshAgent 뺌). 충돌체가 없어 플레이어와 부딪히지 않는다.
        /// </summary>
        public static StaffWorker StaffWorkerPrefab(bool overwrite = false)
        {
            var path = $"{PrefabRoot}/StaffWorker.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<StaffWorker>(path);
            if (existing != null && !overwrite) return existing;

            CharacterArt.PrepareAssets();
            var root = new GameObject("StaffWorker");
            var modelRoot = new GameObject("Model").transform;
            modelRoot.SetParent(root.transform, false);
            var models = new GameObject[CharacterArt.Workers.Length];
            for (var i = 0; i < models.Length; i++) models[i] = CharacterArt.Model(CharacterArt.Workers[i], modelRoot);

            // 역할 색 원판 (GDD 10.3 — 역할은 색으로 구분). 모델은 텍스처라 칠하지 않는다.
            var ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            ring.name = "RoleRing";
            UnityEngine.Object.DestroyImmediate(ring.GetComponent<Collider>());
            ring.transform.SetParent(root.transform, false);
            ring.transform.localPosition = new Vector3(0f, 0.02f, 0f);
            ring.transform.localScale = new Vector3(0.8f, 0.01f, 0.8f);
            var body = ring.GetComponent<Renderer>();
            body.sharedMaterial = BuildKit.Mat("M_Staff", Color.white);

            var anchor = new GameObject("StackAnchor").transform;
            anchor.SetParent(root.transform, false);
            anchor.localPosition = new Vector3(0f, 0.55f, 0.45f); // 맨손 = 손 바로 위, 큰 머리를 피해 앞으로 (GDD 5.4)

            // 이동은 A* 격자(StaffNav · NavCrowd, 회피 없음 = 겹쳐 지나감 GDD 10.4) — NavMeshAgent 없음 (2026-11-26)

            var stack = root.AddComponent<CarryStack>();
            BuildKit.SetRef(stack, "anchor", anchor);
            BuildKit.SetRef(root.AddComponent<Interactor>(), "stack", stack);
            BuildKit.SetRef(root.AddComponent<APC.Characters.CharacterAnimator>(), "stack", stack);

            var worker = root.AddComponent<StaffWorker>();
            BuildKit.SetRef(worker, "body", body);
            BuildKit.SetList(worker, "models", models);

            PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return AssetDatabase.LoadAssetAtPath<StaffWorker>(path);
        }

        /// <summary>현금 뭉치 1개 (초록 지폐 다발 + 띠).</summary>
        public static Transform CashBundlePrefab()
        {
            var path = $"{PrefabRoot}/CashBundle.prefab";
            var existing = AssetDatabase.LoadAssetAtPath<Transform>(path);
            if (existing != null) return existing;

            var root = new GameObject("CashBundle");
            BuildKit.Cube("Bills", root.transform, new Vector3(0f, 0.07f, 0f), new Vector3(0.5f, 0.14f, 0.28f), BuildKit.Mat("M_Cash", new Color(0.35f, 0.72f, 0.38f)));
            BuildKit.Cube("Band", root.transform, new Vector3(0f, 0.07f, 0f), new Vector3(0.1f, 0.15f, 0.29f), BuildKit.Mat("M_CashBand", new Color(0.95f, 0.9f, 0.6f)));

            PrefabUtility.SaveAsPrefabAsset(root, path);
            UnityEngine.Object.DestroyImmediate(root);
            return AssetDatabase.LoadAssetAtPath<Transform>(path);
        }
    }
}
