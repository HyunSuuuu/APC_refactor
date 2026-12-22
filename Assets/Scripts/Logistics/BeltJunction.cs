using System.Collections.Generic;
using APC.Core;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 컨베이어 합류 · 분리 지점 (GDD 7.10a, M40). 벨트 구간(`ConveyorBelt`)의 End이자 Start — 들어온 상자를 멈추지 않고 나가는 구간 첫 칸에 바로 넘긴다.
    /// 합류 = 들어옴 2~3 · 나감 1 (오래 기다린 줄부터 번갈아), 분리 = 들어옴 1 · 나감 2~3 (`PickOutput`). 나갈 줄이 없으면 들어오는 줄이 지점 앞에서 줄지어 멈춘다.
    /// </summary>
    public sealed class BeltJunction : MonoBehaviour, IBeltStart, IBeltEnd
    {
        APC.Core.Registration<BeltJunction> registration; // 켜진 동안 Registry<BeltJunction>에 (R3-1, 옛 정적 목록)
        [Inject] void BindRegistry(APC.Core.Registry<BeltJunction> registry) => registration.Bind(registry, this);
        /// <summary>한 지점에 들어오는 줄 · 나가는 줄 최대 수 (T · + 모양, 사용자 2026-12-04).</summary>
        public const int MaxLines = 3;



        readonly List<ConveyorBelt> inputs = new();
        readonly List<ConveyorBelt> outputs = new();
        readonly Dictionary<ConveyorBelt, float> lastServed = new(); // 들어오는 줄마다 마지막으로 받은 시각 (합류 번갈아)
        int nextOutput; // 분리: 같은 조건이면 번갈아

        public IReadOnlyList<ConveyorBelt> Inputs => inputs;
        public IReadOnlyList<ConveyorBelt> Outputs => outputs;
        public bool IsMerge => inputs.Count > 1;
        public bool IsSplit => outputs.Count > 1;

        /// <summary>설치비 (지점이 새로 생길 때, 철거 환불 기준 — GDD 7.10a).</summary>
        public int Cost { get; set; }


        void OnEnable() => registration.Enable(this);

        void OnDisable() => registration.Disable(this);

        /// <summary>지점을 만든다 (바닥 점). 모양 = `beltJunction` 모델(Middle, M40-8) — 비었으면 벨트 색 사각판.</summary>
        public static BeltJunction Create(Vector3 point, Data.LogisticsConfig config) // R2-5: 설정을 인자로
        {
            var junction = new GameObject("BeltJunction").AddComponent<BeltJunction>();
            Core.Spawn.Resolver?.Inject(junction); // 등록소 Bind — 빠지면 세이브 · 철거 · 부지 판정이 지점을 못 봄 (R3-1 회귀, 2026-12-22 점검에서 발견)
            junction.transform.position = new Vector3(point.x, 0f, point.z);
            if (config.BeltJunction.model != null)
            {
                var model = Core.Spawn.Instantiate(config.BeltJunction.model, junction.transform, false);
                model.name = config.BeltJunction.model.name;
                model.transform.localRotation = Quaternion.Euler(0f, config.BeltJunction.yaw, 0f);
                return junction;
            }
            var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(plate.GetComponent<Collider>());
            plate.name = "JunctionPlate";
            plate.transform.SetParent(junction.transform, false);
            var width = config.BeltWidth;
            plate.transform.localPosition = Vector3.up * (config.BeltHeight * 0.5f + 0.01f);
            plate.transform.localScale = new Vector3(width, config.BeltHeight, width);
            if (config.BeltMaterial != null) plate.GetComponent<Renderer>().sharedMaterial = config.BeltMaterial;
            return junction;
        }

        /// <summary>구간이 이 지점에서 끝나거나(들어옴) 시작하면(나감) 붙인다 — ConveyorBelt.Create가 부른다.</summary>
        internal void Attach(ConveyorBelt belt)
        {
            if ((Object)belt.End == this && inputs.Count == 0 && belt.Points.Count >= 2) // 첫 줄(분리 · 합류 때 자른 본선) 방향으로 모델을 돌림 — 불러올 때도 같음
                transform.rotation = Quaternion.LookRotation(belt.Points[^1] - belt.Points[^2]);
            if ((Object)belt.End == this && !inputs.Contains(belt)) inputs.Add(belt);
            if ((Object)belt.Start == this && !outputs.Contains(belt)) outputs.Add(belt);
        }

        internal void Detach(ConveyorBelt belt)
        {
            inputs.Remove(belt);
            outputs.Remove(belt);
            lastServed.Remove(belt);
        }

        // ── End (들어오는 줄 쪽) ─────────────────────────────

        /// <summary>
        /// 이 상자를 보내도 되는가 (하차 팔레트가 벨트에 올리기 전에 묻는다) = 지점 뒤 빈자리 − **들어오는 줄 위 상자 모두**가 남고(M40-5 '찼다',
        /// GDD 7.10a — 분리 앞 상자는 작업대들 빈자리 합에서 뺌), 나가는 줄 중 하나라도 그 끝이 원함.
        /// </summary>
        public bool Wants(in CargoInfo cargo)
        {
            if (RoomExcept(null) <= 0) return false;
            foreach (var output in outputs)
            {
                if (output != null && (output.End as Object) != null && output.End.Wants(in cargo)) return true;
            }
            return false;
        }

        /// <summary>맨 앞 상자를 지금 넘길 수 있는가: 넘길 줄이 있고, 합류면 이 상자의 줄 차례.</summary>
        public bool CanTakeFromBelt(ConveyorBelt from, in CargoInfo cargo) => PickOutput(in cargo) != null && IsTurnOf(from);

        public bool HasBeltSpace => RoomExcept(null) > 0;

        public void ReceiveFromBelt(ConveyorBelt from, in CargoInfo cargo)
        {
            var output = PickOutput(in cargo);
            if (output == null) return;
            if (inputs.Contains(from)) lastServed[from] = Time.time;
            output.PushFromStart(in cargo);
            nextOutput = (outputs.IndexOf(output) + 1) % Mathf.Max(1, outputs.Count);
        }

        /// <summary>합류 차례: 지점에 닿아 기다리는 줄 중 가장 오래 못 받은 줄이 from인가 (사용자: 번갈아 하나씩).</summary>
        bool IsTurnOf(ConveyorBelt from)
        {
            ConveyorBelt turn = null;
            var oldest = float.MaxValue;
            foreach (var input in inputs)
            {
                if (input == null || !input.HasArrived) continue;
                var served = lastServed.TryGetValue(input, out var t) ? t : float.MinValue;
                if (served >= oldest) continue;
                oldest = served;
                turn = input;
            }
            return turn != null && turn == from;
        }

        /// <summary>
        /// 이 상자를 보낼 나가는 줄. 합류(나감 1) = 첫 칸이 비면 그 줄.
        /// 분리 (M40-4, GDD 7.10a 사용자): 그 끝이 원하는 줄 중 **빈자리(`RoomVia`) 가장 많은 쪽**, 같으면 `nextOutput`부터(번갈아).
        /// 고른 줄의 첫 칸이 차 있으면 다른 줄로 돌리지 않고 기다린다 — 모두 가득이면 null(지점 앞에서 멈춤).
        /// </summary>
        ConveyorBelt PickOutput(in CargoInfo cargo)
        {
            var count = outputs.Count;
            if (count == 1)
            {
                var only = outputs[0];
                return only != null && (only.End as Object) != null && only.ReadyToFeed ? only : null;
            }
            ConveyorBelt best = null;
            var bestRoom = 0;
            for (var k = 0; k < count; k++)
            {
                var output = outputs[(nextOutput + k) % count];
                if (output == null || (output.End as Object) == null || !output.End.Wants(in cargo)) continue;
                var room = RoomVia(output);
                if (room <= bestRoom) continue; // 같으면 먼저 본(번갈아 차례) 줄
                bestRoom = room;
                best = output;
            }
            return best != null && best.ReadyToFeed ? best : null;
        }

        /// <summary>그 구간 끝으로 더 보낼 수 있는 수: 스캔 작업대 = `BeltRoom`(그 구간 위 상자 이미 뺌), 지점 = 그 지점 `RoomExcept` − 구간 위 상자.</summary>
        static int RoomVia(ConveyorBelt belt)
        {
            if (belt.End is SharedStorage storage) return storage.BeltRoom;
            if (belt.End is BeltJunction junction && junction != null) return junction.RoomExcept(belt) - belt.CargoCount;
            return 0;
        }

        /// <summary>
        /// 이 지점 뒤로 더 보낼 수 있는 수 = 나가는 줄 빈자리 합 − (from 말고) 다른 들어오는 줄 위 상자.
        /// shortcut: 뒤 합류 지점의 다른 줄 상자를 다 빼는 어림 — 분리 · 합류가 여러 번 겹친 망에서 몇 개 오차, 문제 되면 상자마다 갈 곳을 정해 셈 (M40-5).
        /// </summary>
        int RoomExcept(ConveyorBelt from)
        {
            var room = 0;
            foreach (var output in outputs)
            {
                if (output != null) room += Mathf.Max(0, RoomVia(output));
            }
            foreach (var input in inputs)
            {
                if (input != null && input != from) room -= input.CargoCount;
            }
            return room;
        }

        // ── Start (나가는 줄 쪽) ─────────────────────────────

        /// <summary>지점은 들어온 상자를 바로 넘기므로(ReceiveFromBelt) 따로 꺼내 주지 않는다.</summary>
        public Cargo TakeForBelt(IBeltEnd end) => null;

        /// <summary>
        /// 철거로 나가는 줄 위 상자를 되돌릴 때: 그 상자의 처음 하차 팔레트(`Cargo.Home`)로 — 철거 묶음에서 들어오는 줄이 먼저 없어져도 잃지 않게 (M40-6).
        /// Home이 없으면 들어오는 줄을 거슬러, 그것도 없으면 없앰.
        /// </summary>
        public void ReturnFromBelt(Cargo cargo)
        {
            if (cargo.Home != null && cargo.Home.isActiveAndEnabled)
            {
                cargo.Home.ReturnFromBelt(cargo);
                return;
            }
            foreach (var input in inputs)
            {
                if (input == null || (input.Start as Object) == null) continue;
                input.Start.ReturnFromBelt(cargo);
                return;
            }
            cargo.Release();
        }
    }
}
