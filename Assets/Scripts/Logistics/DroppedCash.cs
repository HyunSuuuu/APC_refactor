using System.Collections.Generic;
using APC.Core;
using APC.Data;
using UnityEngine;
using UnityEngine.Rendering;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 새 물류센터의 떨어진 돈 (N2-2, GDD 7.5 · 8.1): 상차 트럭이 떠나며 게이트 앞에 떨어뜨린 돈과 시작 돈.
    /// 플레이어가 가까이 가면 멈추지 않아도 다발이 하나씩 빨려 들어오고, 닿는 순간 지갑에 더한다. 저절로 사라지지 않고 알바는 줍지 않는다.
    /// 다발은 GameObject 없이 한 번에 그린다 (게이트 10곳 × 40다발). 다른 씬에는 없다 — 상차 돈이 지갑에 바로.
    /// </summary>
    public sealed class DroppedCash : MonoBehaviour
    {
        const float DropHeight = 1.5f, DropSeconds = 0.35f, DropGap = 0.04f, FlyArc = 1.2f; // `임시`
        const int IconEvery = 4; // HUD 지갑으로 날아가는 지폐는 다발 4개마다 하나
        static readonly CargoGridLayout Layout = new(3, 4, 0.68f, 0.19f, 0.39f);

        sealed class Heap
        {
            public CashPile Pile;
            public Transform Gate; // 게이트를 옮기면 돈도 같이. 시작 돈은 없음
            public bool HasGate;
            public Vector3 At;     // 게이트 로컬 (게이트가 없으면 월드)
            public readonly List<float> LandsAt = new();
            public float NextTake;

            public Vector3 World => HasGate ? Gate.TransformPoint(At) : At;
            public Quaternion Rotation => HasGate ? Gate.rotation : Quaternion.identity;
        }

        struct Flight
        {
            public Vector3 From;
            public CashCollector To;
            public float Start;
            public int Value;
        }

        [Inject] Wallet wallet;
        [Inject] GameDatabase database;
        [Inject] Registry<CashCollector> collectors;
        [Inject] Visuals.CashFlyEffect cashFly;

        readonly List<Heap> heaps = new();
        readonly List<Flight> flights = new();
        readonly List<Matrix4x4> roots = new(), parts = new();
        MeshFilter[] shapes;
        int arrived;

        /// <summary>바닥에 있는 돈 (날아오는 중인 것 포함).</summary>
        public int Total
        {
            get
            {
                var sum = 0;
                foreach (var heap in heaps) sum += heap.Pile.Amount;
                foreach (var flight in flights) sum += flight.Value;
                return sum;
            }
        }

        public static DroppedCash Create(IObjectResolver resolver)
        {
            var cash = new GameObject("DroppedCash").AddComponent<DroppedCash>();
            resolver.Inject(cash);
            cash.shapes = cash.database.Center.CashBundle.GetComponentsInChildren<MeshFilter>(true);
            return cash;
        }

        /// <summary>돈을 떨어뜨린다. gate가 있으면 그 게이트의 더미에 더해지고 게이트를 따라다닌다.</summary>
        public void Drop(int amount, Vector3 at, Transform gate = null)
        {
            if (amount <= 0) return;
            var economy = database.Economy;
            var heap = gate != null ? heaps.Find(h => h.Gate == gate) : null;
            if (heap == null)
            {
                heap = new Heap { Pile = new CashPile(economy.CashPerBundle, economy.CashMaxVisibleBundles), Gate = gate, HasGate = gate != null, At = gate != null ? gate.InverseTransformPoint(at) : at };
                heaps.Add(heap);
            }
            heap.Pile.Add(amount);
            for (var i = 0; heap.LandsAt.Count < heap.Pile.Bundles; i++) heap.LandsAt.Add(Time.time + DropSeconds + DropGap * i);
        }

        /// <summary>바닥의 돈을 모두 치운다 (치트 — 이미 주운 뒤의 구간부터 시작할 때).</summary>
        public void Clear()
        {
            heaps.Clear();
            flights.Clear();
        }

        void Update()
        {
            for (var i = heaps.Count - 1; i >= 0; i--)
            {
                var heap = heaps[i];
                if (heap.HasGate && heap.Gate == null) // 게이트를 뺐거나 팔았다 — 그 자리에 다른 건물이 서면 못 주우니 바로 지갑으로
                {
                    wallet.AddToPiggy(heap.Pile.Amount);
                    heaps.RemoveAt(i);
                    continue;
                }
                Absorb(heap);
                if (heap.Pile.Bundles == 0) heaps.RemoveAt(i);
            }
            for (var i = flights.Count - 1; i >= 0; i--)
                if (Time.time - flights[i].Start >= database.Economy.CashFlyDuration) Arrive(i);
        }

        void Absorb(Heap heap)
        {
            if (Time.time < heap.NextTake || Time.time < heap.LandsAt[^1]) return; // 다 떨어진 뒤에 줍는다
            var at = heap.World;
            var radius = database.Economy.CashPickupRadius;
            foreach (var who in collectors)
            {
                var offset = who.transform.position - at;
                offset.y = 0f;
                if (offset.sqrMagnitude > radius * radius) continue;
                heap.NextTake = Time.time + database.Economy.CashAbsorbInterval;
                var top = heap.Pile.Bundles - 1;
                flights.Add(new Flight { From = at + heap.Rotation * Layout.GetLocalPosition(top), To = who, Start = Time.time, Value = heap.Pile.Take() });
                heap.LandsAt.RemoveAt(top);
                return;
            }
        }

        void Arrive(int index)
        {
            var flight = flights[index];
            flights.RemoveAt(index);
            wallet.AddToPiggy(flight.Value);
            if (cashFly == null || flight.To == null) return;
            cashFly.PopAmount(flight.To.transform, flight.Value);
            if (arrived++ % IconEvery == 0) cashFly.Fly(flight.To.CatchPoint, null);
        }

        void LateUpdate()
        {
            roots.Clear();
            foreach (var heap in heaps)
            {
                if (heap.HasGate && heap.Gate == null) continue;
                Vector3 at = heap.World;
                var turn = heap.Rotation;
                for (var i = 0; i < heap.LandsAt.Count; i++)
                {
                    var left = Mathf.Clamp01((heap.LandsAt[i] - Time.time) / DropSeconds); // 1 = 막 떨어짐 · 0 = 바닥
                    var size = Mathf.Clamp01((1f - left) * 3f);
                    if (size <= 0f) continue;
                    roots.Add(Matrix4x4.TRS(at + turn * Layout.GetLocalPosition(i) + Vector3.up * (DropHeight * (1f - (1f - left) * (1f - left))), turn, Vector3.one * size));
                }
            }
            foreach (var flight in flights)
            {
                var t = Mathf.Clamp01((Time.time - flight.Start) / database.Economy.CashFlyDuration);
                t *= t;
                var to = flight.To != null ? flight.To.CatchPoint : flight.From;
                roots.Add(Matrix4x4.TRS(Vector3.Lerp(flight.From, to, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * FlyArc), Quaternion.identity, Vector3.one * Mathf.Lerp(1f, 0.4f, t)));
            }
            if (roots.Count == 0) return;
            foreach (var shape in shapes)
            {
                parts.Clear();
                var local = Matrix4x4.TRS(shape.transform.localPosition, shape.transform.localRotation, shape.transform.localScale);
                foreach (var root in roots) parts.Add(root * local);
                var rp = new RenderParams(shape.GetComponent<MeshRenderer>().sharedMaterial) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true };
                for (var start = 0; start < parts.Count; start += 1000) Graphics.RenderMeshInstanced(rp, shape.sharedMesh, 0, parts, Mathf.Min(1000, parts.Count - start), start);
            }
        }
    }
}
