using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Interaction;
using APC.Site;
using DG.Tweening;
using TMPro;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 랩핑 건물 (N5, GDD 7.7): 왼쪽 자리(`WrapZone`)에 내려놓은 같은 색 상자 4개를 거기 선 사람이 묶어 래핑 박스 1개로 만들고, 오른쪽 자리(`WrapDoneZone`)에 색마다 쌓는다.
    /// 랩핑재 보관대가 있어야 돈다(랩핑재는 안 떨어짐). 앞 = −z. 값은 `CenterConfig`.
    /// </summary>
    public sealed class WrapHall : MonoBehaviour
    {
        const int Columns = 4;               // 색 줄 수
        const float InX = -4.7f, DoneX = 4.75f, FirstZ = -2.1f, StepZ = 1.35f; // 쌓는 자리 (로컬 m)
        const float InGap = 0.84f, DoneGap = 1.18f, DoneStep = 0.82f;

        Registration<WrapHall> registration;
        [Inject] void BindRegistry(Registry<WrapHall> registry) => registration.Bind(registry, this);
        [Inject] GameDatabase database;
        [Inject] CargoPool cargoPool;
        [Inject] CarriedIndex carried;
        [Inject] Registry<PlacedObject> placed;
        [Inject] Vfx.VfxPool vfx;

        [SerializeField, Tooltip("상자가 묶이는 자리 (건물 문 앞)")] Transform bench;
        [SerializeField, Tooltip("묶을 상자 수 · 진행 글자")] TMP_Text inLabel;
        [SerializeField, Tooltip("완성 수 글자")] TMP_Text doneLabel;

        sealed class Lane
        {
            public ItemDefinition Item;
            public CargoPile In, Done;
            public int Coming;   // 알바가 가지러 간 상자 (예약)
            public int Leaving;  // 알바가 실으러 오는 래핑 박스 (예약)
        }

        readonly List<Lane> lanes = new();
        float progress;
        ItemDefinition wrapping;

        CenterConfig Config => database.Center;
        int Boxes => Config.WrapBoxes;

        /// <summary>묶기 전에 색마다 쌓아 두는 상자 = 래핑 박스 2개 분 `임시`.</summary>
        int InMax => Boxes * 2;

        public bool HasRack => placed.CountPlaced(CenterMap.WrapRack) > 0;

        /// <summary>래핑 박스 1개를 묶은 만큼 0 ~ 1.</summary>
        public float Progress => progress / Mathf.Max(0.01f, Config.WrapSeconds);

        void OnEnable() { registration.Enable(this); Show(true); }
        void OnDisable() { registration.Disable(this); Show(false); }

        void OnDestroy()
        {
            foreach (var lane in lanes)
            {
                lane.In.Forget();
                lane.Done.Forget();
            }
        }

        void Show(bool on)
        {
            foreach (var lane in lanes) lane.In.Shown = lane.Done.Shown = on;
        }

        void Start() => Refresh();

        Lane Of(ItemDefinition item, bool make = false)
        {
            for (var i = 0; i < lanes.Count; i++) if (lanes[i].Item == item) return lanes[i];
            if (!make) return null;
            var z = FirstZ + lanes.Count % Columns * StepZ;
            var lane = new Lane
            {
                Item = item,
                In = new CargoPile(transform, i => new Vector3(InX + (i % 2 - 0.5f) * InGap, i / 2 * database.Carry.BoxHeight, z), () => database.Carry, () => cargoPool),
                Done = new CargoPile(transform, i => new Vector3(DoneX + (i % 2 - 0.5f) * DoneGap, i / 2 * DoneStep, z), () => database.Carry, () => cargoPool),
            };
            lanes.Add(lane);
            return lane;
        }

        // ── 묶을 상자 받기 ───────────────────────────────────

        public int CountIn(ItemDefinition item) => Of(item)?.In.Count ?? 0;
        public int CountDone(ItemDefinition item) => Of(item)?.Done.Count ?? 0;

        /// <summary>지금 내려놓을 자리가 있나 (보관대가 있어야).</summary>
        public bool Accepts(ItemDefinition item) => item != null && HasRack && CountIn(item) < InMax;

        /// <summary>선반에서 더 가져와도 되는 수 = 빈자리 − 알바가 들고 오는 것 − 가지러 간 것. 완성 자리가 꽉 찬 색은 0.</summary>
        public int Need(ItemDefinition item)
        {
            if (item == null || !HasRack || CountDone(item) >= Config.WrapDoneMax) return 0;
            return Mathf.Max(0, InMax - CountIn(item) - carried.Count(item, CargoOrigin.ToWrap) - (Of(item)?.Coming ?? 0));
        }

        public void ReserveIn(ItemDefinition item, int n) => Of(item, true).Coming += n;
        public void UnreserveIn(ItemDefinition item, int n)
        {
            if (Of(item) is { } lane) lane.Coming = Mathf.Max(0, lane.Coming - n);
        }

        internal void Put(Cargo cargo)
        {
            Of(cargo.Item, true).In.Add(cargo);
            Refresh();
        }

        // ── 묶기 ─────────────────────────────────────────────

        Lane Next()
        {
            Lane best = null;
            foreach (var lane in lanes)
            {
                if (lane.In.Count < Boxes || lane.Done.Count >= Config.WrapDoneMax) continue;
                if (lane.Item == wrapping) return lane; // 묶던 색부터 끝낸다
                if (best == null || lane.In.Count > best.In.Count) best = lane;
            }
            return best;
        }

        /// <summary>지금 묶을 수 있는 래핑 박스 수 (알바를 몇 명 부를지).</summary>
        public int ReadyWraps
        {
            get
            {
                if (!HasRack) return 0;
                var n = 0;
                foreach (var lane in lanes) n += Mathf.Min(lane.In.Count / Boxes, Config.WrapDoneMax - lane.Done.Count);
                return n;
            }
        }

        /// <summary>자리에 선 사람이 매 프레임 묶는다 — 여럿이면 그만큼 빠르다. true = 묶는 중. finished = 방금 1개를 다 묶었다.</summary>
        internal bool Work(float seconds, out bool finished)
        {
            finished = false;
            if (!HasRack || Next() is not { } lane) return false;
            wrapping = lane.Item;
            progress += seconds;
            Refresh();
            if (progress < Config.WrapSeconds) return true;
            progress = 0f;
            finished = true;
            for (var i = 0; i < Boxes; i++)
            {
                var box = lane.In.RemoveAt(lane.In.Count - 1);
                var t = box.transform;
                t.SetParent(null, true);
                t.DOJump(bench.position, 1f, 1, 0.25f).OnComplete(box.Release);
            }
            var wrapped = cargoPool.Spawn(lane.Item, CargoState.Wrapped, null, bench.position);
            wrapped.Origin = CargoOrigin.Shelf; // 상차 트럭만 받는다 (선반 상자와 섞어 들 수 있다)
            lane.Done.Add(wrapped);
            Smoke();
            Refresh();
            return true;
        }

        void Smoke()
        {
            vfx?.Play(database.Logistics.OverflowSmoke, bench.position + Vector3.up * 0.4f, 0.8f, 6, 0.15f);
        }

        // ── 완성 자리 ────────────────────────────────────────

        /// <summary>실으러 갈 만한 색: 완성품이 있고(남이 맡은 것 빼고) 트럭이 4개 자리를 비워 둔 것. 없으면 null.</summary>
        public ItemDefinition Wanted(Orders.OrderService orders, Interactor who, InteractionZone zone)
        {
            foreach (var lane in lanes)
            {
                var own = who != null ? who.Reserved(zone, lane.Item) : 0;
                if (lane.Done.Count - lane.Leaving + own <= 0) continue;
                if (orders.GetWrapDemand(lane.Item) + own - CarriedIndex.WrappedByPlayer(who, lane.Item) > 0) return lane.Item;
            }
            return null;
        }

        public int FreeDone(ItemDefinition item) => Of(item) is { } lane ? Mathf.Max(0, lane.Done.Count - lane.Leaving) : 0;

        public void ReserveDone(ItemDefinition item, int n) => Of(item, true).Leaving += n;
        public void UnreserveDone(ItemDefinition item, int n)
        {
            if (Of(item) is { } lane) lane.Leaving = Mathf.Max(0, lane.Leaving - n);
        }

        internal Cargo TakeDone(ItemDefinition item)
        {
            if (Of(item) is not { Done: { Count: > 0 } } lane) return null;
            var cargo = lane.Done.RemoveAt(lane.Done.Count - 1);
            cargo.TakenFrom = this;
            Refresh();
            return cargo;
        }

        internal void PutBack(Cargo cargo)
        {
            Of(cargo.Item, true).Done.Add(cargo);
            Refresh();
        }

        /// <summary>떠오르는 알림 글자.</summary>
        internal void Say(string text) => Visuals.FloatingNotice.Show(inLabel, inLabel.transform.position + Vector3.up * 0.5f, text, database.Carry.NoticeMaterial);

        /// <summary>쌓인 것을 모두 없앤다 (보관함에 넣기, GDD 4.3).</summary>
        public void ClearCargo()
        {
            foreach (var lane in lanes)
            {
                lane.In.Clear();
                lane.Done.Clear();
            }
            progress = 0f;
            Refresh();
        }

        int shownIn = -1, shownDone = -1, shownPercent = -1;

        void Refresh()
        {
            int ins = 0, done = 0;
            foreach (var lane in lanes)
            {
                ins += lane.In.Count;
                done += lane.Done.Count;
            }
            var percent = progress > 0f ? Mathf.FloorToInt(Progress * 10f) * 10 : 0;
            if (ins != shownIn || percent != shownPercent) inLabel.text = percent > 0 ? $"묶는 중 {percent}%" : $"묶을 상자 {ins}";
            if (done != shownDone) doneLabel.text = $"래핑 박스 {done}";
            (shownIn, shownDone, shownPercent) = (ins, done, percent);
        }

        /// <summary>그 색을 받을 랩핑 건물. 없으면 null.</summary>
        public static WrapHall Accepting(Registry<WrapHall> halls, ItemDefinition item)
        {
            for (var i = 0; i < halls.Count; i++) if (halls[i].Accepts(item)) return halls[i];
            return null;
        }

        /// <summary>그 색 상자를 더 원하는 랩핑 건물. 없으면 null.</summary>
        public static WrapHall Needing(Registry<WrapHall> halls, ItemDefinition item)
        {
            for (var i = 0; i < halls.Count; i++) if (halls[i].Need(item) > 0) return halls[i];
            return null;
        }
    }
}
