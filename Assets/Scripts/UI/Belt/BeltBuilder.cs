using System.Collections.Generic;
using APC.Core;
using APC.Interaction;
using APC.Logistics;
using UnityEngine;
using static APC.UI.BeltGeometry;

namespace APC.UI
{
    /// <summary>
    /// 벨트 설치 화면이 세상을 바꾸는 일 (R6-2, 옛 BeltPlacer 안): [저장] = 지불 · 지점 · 벨트 생성 · 사람 밀어내기,
    /// [게이트] 모드 = 바로 설치 · 철거, [철거] 모드 = 끊기는 구간까지 묶어 환불하고 없앰. 값은 지갑, 안내는 `BeltHint`, 기록은 `GameSave`.
    /// </summary>
    sealed class BeltBuilder
    {
        const float WalkStep = 0.5f; // 밀어낼 빈 바닥을 찾는 간격 (m)

        readonly BeltSiteMap map;
        readonly BeltHint hint;
        readonly Registry<ConveyorBelt> belts;
        readonly Registry<BeltJunction> junctions;
        readonly Registry<Interactor> interactors;
        readonly Wallet wallet;
        readonly GameSave save;
        readonly Data.GameDatabase database;
        readonly List<Rect> blockRects = new();
        readonly List<BeltJunction> removalJunctions = new();  // 없어지거나 한 줄로 이어질 지점

        /// <summary>철거 묶음: 누른 구간 + 끊기는 구간 (M40-6).</summary>
        public readonly List<ConveyorBelt> RemovalBelts = new();

        public BeltBuilder(BeltSiteMap map, BeltHint hint, Registry<ConveyorBelt> belts, Registry<BeltJunction> junctions, Registry<Interactor> interactors,
            Wallet wallet, GameSave save, Data.GameDatabase database)
        {
            this.map = map;
            this.hint = hint;
            this.belts = belts;
            this.junctions = junctions;
            this.interactors = interactors;
            this.wallet = wallet;
            this.save = save;
            this.database = database;
        }

        Data.LogisticsConfig Config => database.Logistics;

        // ── [저장] ───────────────────────────────────────────

        /// <summary>다 그린 줄을 설치: 값 지불 → 붙는 자리마다 지점 → 벨트 → 그 자리 사람 밀어내기. 돈이 모자라면 false.</summary>
        public bool TryBuild(BeltDraft draft)
        {
            var cost = draft.Cost;
            if (!wallet.TrySpend(cost)) return false;
            var from = draft.StartTap is { } s ? MakeJunction(s) : draft.Start;
            var to = draft.EndTap is { } e ? MakeJunction(e) : draft.End;
            ConveyorBelt.Create(from, to, draft.Path).Cost = cost - draft.NewJunctions * Config.BeltJunctionCost;
            PushPeopleOff(draft.Path);
            return true;
        }

        /// <summary>붙는 자리 → 지점: 이미 있으면 그것, 아니면 그 자리에 새 지점을 만들고 깔린 구간을 둘로 자른다.</summary>
        BeltJunction MakeJunction(BeltTap tap)
        {
            if (tap.Junction != null) return tap.Junction;
            var junction = BeltJunction.Create(tap.Point, Config);
            junction.Cost = Config.BeltJunctionCost;
            tap.Belt.SplitAt(tap.Along, junction);
            return junction;
        }

        // ── 밀어내기 (M20-4) — 길 막힘 검사는 삭제 (2026-12-14 사용자: 길을 막아도 설치) ──

        /// <summary>저장한 벨트 자리에 선 플레이어 · 알바를 가장 가까운 빈 바닥으로 옮긴다 (들고 있던 상자는 그대로, GDD 7.10 M20-4).</summary>
        void PushPeopleOff(IReadOnlyList<Vector3> beltPath)
        {
            var r = Config.BeltWalkerRadius;
            blockRects.Clear();
            ConveyorBelt.BlockRects(beltPath, Config.BeltWidth, r, blockRects);
            foreach (var who in interactors)
            {
                var p = who.transform.position;
                if (!InsideAny(blockRects, p) || !TryFindFloor(p, r, out var floor)) continue;
                floor.y = p.y;
                if (who.TryGetComponent<Staff.StaffWorker>(out var worker)) // 알바는 A* 이동이 위치를 쥐고 있다 (2026-11-26)
                {
                    worker.Warp(floor);
                    continue;
                }
                var body = who.GetComponent<CharacterController>();
                if (body != null) body.enabled = false; // 켠 채 옮기면 되돌아감
                who.transform.position = floor;
                if (body != null) body.enabled = true;
            }
        }

        /// <summary>p 둘레를 0.5m씩 넓혀 가며 열린 칸 · 시설 · 벨트 밖의 첫 자리.</summary>
        bool TryFindFloor(Vector3 p, float r, out Vector3 floor)
        {
            for (var ring = 1; ring <= 16; ring++)
            {
                var d = ring * WalkStep;
                for (var k = 0; k < 16; k++)
                {
                    var angle = k * Mathf.PI / 8f;
                    floor = p + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * d;
                    if (!map.IsOpen(new Vector2(floor.x, floor.z)) || InsideAny(blockRects, floor)) continue;
                    var clear = true;
                    foreach (var rect in map.FacilityRects)
                    {
                        if (Rect.MinMaxRect(rect.xMin - r, rect.yMin - r, rect.xMax + r, rect.yMax + r).Contains(new Vector2(floor.x, floor.z))) clear = false;
                    }
                    if (clear) return true;
                }
            }
            floor = p;
            return false;
        }

        // ── [철거] 모드 (M18-4 · M40-6) ─────────────────────

        /// <summary>그 벨트 + 끊기는 구간을 묶고 돌려받을 값을 센다.</summary>
        public int CollectRemoval(ConveyorBelt belt)
        {
            ConveyorBelt.CollectRemoval(belts, junctions, new[] { belt }, RemovalBelts, removalJunctions);
            var refund = 0;
            foreach (var b in RemovalBelts) refund += Mathf.FloorToInt(b.Cost * Config.BeltRefundRate); // 벨트 Cost에 게이트 값도 들어 있음 (같은 비율)
            foreach (var j in removalJunctions) refund += Mathf.FloorToInt(j.Cost * Config.BeltRefundRate);
            return refund;
        }

        /// <summary>묶음을 다시 모아(창을 띄운 뒤 바뀌었을 수 있음) 철거하고 환불. 기록은 부르는 쪽이 부지를 다시 모은 뒤.</summary>
        public void Remove(ConveyorBelt belt)
        {
            ConveyorBelt.CollectRemoval(belts, junctions, new[] { belt }, RemovalBelts, removalJunctions);
            wallet.Add(ConveyorBelt.Remove(RemovalBelts, removalJunctions, Config.BeltRefundRate)); // 위 물건은 처음 하차 팔레트로 (바로 꺼져 아래 수집에서 빠짐)
        }

        // ── [게이트] 모드 (M28-4) ───────────────────────────

        /// <summary>게이트 = 철거(벨트와 같은 비율 환불), 벨트 칸 = 그 칸에 게이트 (바로 냄 — 저장 없음).</summary>
        public void GateClick(Vector3 ground)
        {
            foreach (var b in belts)
            {
                foreach (var gate in b.Gates)
                {
                    if (gate == null || Vector3.Distance(new Vector3(ground.x, 0f, ground.z), new Vector3(gate.transform.position.x, 0f, gate.transform.position.z)) > 0.6f) continue;
                    var refund = Mathf.FloorToInt(Config.BeltGateCost * Config.BeltRefundRate);
                    wallet.Add(refund);
                    b.Cost = Mathf.Max(0, b.Cost - Config.BeltGateCost);
                    Object.Destroy(gate.gameObject);
                    hint.Show($"게이트를 철거했어요 (₩{refund:N0} 돌려받음)");
                    save?.PlacementSaved("gate_remove");
                    return;
                }
            }
            var belt = map.BeltAt(ground);
            if (belt == null) return;
            var distance = ClampAlong(belt, belt.DistanceAlong(ground));
            if (TileTaken(belt, distance))
            {
                hint.Show("그 칸에는 이미 게이트가 있어요");
                return;
            }
            if (!wallet.TrySpend(Config.BeltGateCost))
            {
                hint.Show("돈이 모자라요");
                return;
            }
            BeltGate.Create(belt, distance);
            belt.Cost += Config.BeltGateCost; // 벨트 철거 · 재배치 환불에 같이 들어감
            hint.Show("게이트를 설치했어요 — 플레이어만 지나갈 수 있어요");
            save?.PlacementSaved("gate");
        }

        float ClampAlong(ConveyorBelt belt, float distance)
        {
            var snapped = Mathf.Round(distance / Config.BeltSnap) * Config.BeltSnap;
            return Mathf.Clamp(snapped, Mathf.Min(1f, belt.Length * 0.5f), Mathf.Max(belt.Length - 1f, belt.Length * 0.5f)); // 양 끝(올리고 내리는 자리)은 피함
        }

        /// <summary>그 벨트 칸(반 칸 안)에 다른 게이트가 있는가 (M28-4 — 칸마다 하나).</summary>
        static bool TileTaken(ConveyorBelt belt, float distance)
        {
            foreach (var gate in belt.Gates)
            {
                if (gate != null && Mathf.Abs(gate.Distance - distance) < 0.5f) return true;
            }
            return false;
        }
    }
}
