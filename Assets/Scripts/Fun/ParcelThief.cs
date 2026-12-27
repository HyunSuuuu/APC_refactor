using System.Collections.Generic;
using APC.Data;
using APC.Logistics;
using APC.Site;
using APC.Staff;
using DG.Tweening;
using UnityEngine;

namespace APC.Fun
{
    /// <summary>
    /// 택배 도둑 너구리 (타이쿤 게임의 돌발 사건): 굴에서 나와 선반에서 상자 하나를 안고 달아난다. 빈손인 알바 하나가 바로 쫓고, [잡아라!]를 누르면 더 부른다.
    /// 잡는 것은 알바의 달리기 — 걷기가 빠를수록 잘 잡는다. 플레이어도 닿으면 잡는다. 잡으면 상자는 선반으로, 상금과 경험치. 놓쳐도 상자 하나뿐.
    /// 너구리는 훔친 뒤 첫 숨을 고를 때까지 내달려 옆에 있던 알바를 따돌리고, 그 뒤로는 무거워 가끔 멈춰 숨을 고른다 — 뒤에서 쫓아도 따라잡을 틈.
    /// </summary>
    public sealed class ParcelThief
    {
        public enum Phase { Rest, Sneak, Grab, Flee }

        const float SneakSpeed = 2.6f, GrabSeconds = 1.3f, Reach = 1.5f, PlayerReach = 1.8f, RunSeconds = 4.5f, PuffSeconds = 0.7f, SlipSeconds = 1.5f, DashScale = 1.6f; // `임시`
        const int LeastStock = 3; // 선반에 이만큼은 있어야 훔친다
        static readonly string[] CatchLines = { "잡았다 요놈!", "어딜 가져가!", "택배는 제 겁니다" };
        static readonly string[] ChaseLines = { "거기 서!", "도둑이야!", "내 상자!" };

        readonly FunPack fun;
        readonly List<StaffWorker> chasers = new();
        Transform body, look, hole;
        ShowWalker walker;
        Shelf shelf;
        Cargo cargo;
        RectTransform label;
        Vector3 home;
        float next = float.MaxValue, until, breath, slip;
        bool puffing, tired;
        int prize;

        internal ParcelThief(FunPack fun) => this.fun = fun;

        public Phase State { get; private set; }

        /// <summary>지금 쫓는 알바 수 · 오늘까지 잡은 수 · 놓친 수.</summary>
        public int Chasing => chasers.Count;
        public int Caught { get; private set; }
        public int Lost { get; private set; }
        /// <summary>맵에서 없어진 상자 (들고 달아난 것 + 지금 안고 있는 것) — 상자 수 검사용.</summary>
        public int Taken => gone + (cargo != null ? 1 : 0);
        int gone;
        public Vector3 Position => body != null ? body.position : home;

        internal bool Hunts(StaffWorker worker) => State != Phase.Rest && chasers.Contains(worker);

        /// <summary>쫓는 알바가 향할 곳: 굴에 더 가까우면 마주 가고, 뒤에 있으면 조금 앞을 노린다.</summary>
        internal Vector3 Aim(StaffWorker worker)
        {
            var at = body.position;
            var ahead = FunPack.Flat(worker.transform.position - home).sqrMagnitude < FunPack.Flat(at - home).sqrMagnitude;
            return ahead || State != Phase.Flee || puffing ? at : at + body.forward * 1.2f;
        }

        void Rest() => next = Time.time + Random.Range(fun.Config.ThiefEvery.x, fun.Config.ThiefEvery.y) / fun.Policy.Scale(p => p.luck);

        internal void Tick()
        {
            if (!fun.Config.Thief) return;
            if (State == Phase.Rest)
            {
                if (next == float.MaxValue && fun.Staff.Workers.Count >= fun.Config.ThiefStaff) Rest();
                if (Time.time >= next && !Come()) next = Time.time + 10f; // 훔칠 것이 없다
                return;
            }
            if (State != Phase.Flee && shelf == null) // 성이 자라 선반이 바뀌었다
            {
                Leave();
                return;
            }
            Waddle();
            if (Seized()) return;
            switch (State)
            {
                case Phase.Sneak:
                    if (!walker.Walk(shelf.transform.position, SneakSpeed)) break;
                    if ((FunPack.Flat(body.position) - FunPack.Flat(shelf.transform.position)).sqrMagnitude > 64f) // 길이 막혔다
                    {
                        Leave();
                        break;
                    }
                    State = Phase.Grab;
                    until = Time.time + GrabSeconds;
                    break;
                case Phase.Grab when Time.time >= until:
                    Take();
                    break;
                case Phase.Flee:
                    Flee();
                    break;
            }
            if (State != Phase.Rest) PlaceLabel();
        }

        // ── 오고 가기 ─────────────────────────────

        /// <summary>온다. 훔칠 선반이 없으면 false.</summary>
        public bool Come()
        {
            if (State != Phase.Rest) return false;
            shelf = null;
            var seen = 0;
            foreach (var candidate in fun.Warehouse.Shelves)
                if (candidate.isActiveAndEnabled && candidate.Item != null && candidate.Stored >= LeastStock && Random.Range(0, ++seen) == 0) shelf = candidate;
            if (shelf == null) return false;
            prize = fun.PriceOf(shelf.Item) * fun.Config.ThiefReward;
            home = Hole(shelf.transform.position);
            Build();
            body.position = home;
            walker = new ShowWalker(body, fun.Grid, null, null);
            State = Phase.Sneak;
            fun.Show.Smoke(home + Vector3.up * 0.3f, 1f);
            fun.Toasts.Show(Core.ToastKind.Info, "택배 도둑 너구리가 나타났어요!", home, "너구리");
            label = ShowLabel.Create(fun.Labels.transform, "잡아라!", new Color(0.93f, 0.33f, 0.27f), Color.white, new Vector2(220f, 84f), 42f, Call);
            return true;
        }

        /// <summary>굴 자리: 열린 땅 가운데 선반에서 적당히 먼 곳 (너무 가까우면 못 잡고, 너무 멀면 늘 잡는다).</summary>
        Vector3 Hole(Vector3 from)
        {
            var best = fun.Player.transform.position;
            var least = float.MaxValue;
            foreach (var cell in fun.Grid.OpenedCells)
            {
                var spread = Random.insideUnitCircle * 4f;
                var at = ShowWalker.Ground(fun.Grid, fun.Grid.CellCenter(cell) + new Vector3(spread.x, 0f, spread.y));
                var off = Mathf.Abs((FunPack.Flat(at) - FunPack.Flat(from)).magnitude - 30f) + Random.value * 6f;
                if (off < least) (best, least) = (at, off);
            }
            return best;
        }

        void Take()
        {
            State = Phase.Flee;
            breath = Time.time + RunSeconds;
            slip = Time.time + SlipSeconds;
            puffing = tired = false;
            if (shelf != null && shelf.Stored > 0) cargo = shelf.TakeOne();
            if (cargo != null)
            {
                cargo.transform.DOKill();
                cargo.transform.SetParent(look, true);
                cargo.transform.DOLocalJump(new Vector3(0f, 1.15f, 0f), 1f, 1, 0.3f).SetLink(cargo.gameObject);
                cargo.transform.DOLocalRotate(Vector3.zero, 0.3f).SetLink(cargo.gameObject);
            }
            if (Chasing == 0) Call(1); // 알바 하나는 스스로 알아챈다
        }

        void Flee()
        {
            if (puffing)
            {
                if (Time.time < breath) return;
                puffing = false;
                breath = Time.time + RunSeconds;
            }
            else if (Time.time >= breath)
            {
                puffing = tired = true;
                breath = Time.time + PuffSeconds;
                walker.Stop();
                fun.Show.Smoke(body.position + Vector3.up * 0.8f, 0.4f);
                return;
            }
            if (!walker.Walk(home, fun.Config.ThiefSpeed(fun.Parts.Day) * (tired ? 1f : DashScale))) return;
            Lost++;
            if (cargo != null)
            {
                cargo.transform.DOKill();
                cargo.transform.SetParent(null, true);
                cargo.Release();
                gone++;
                fun.Toasts.Show(Core.ToastKind.Info, "너구리가 상자 하나를 들고 달아났어요", home, "너구리");
            }
            Leave();
        }

        void Leave()
        {
            cargo = null;
            fun.Show.Smoke(body.position + Vector3.up * 0.3f, 1.5f);
            walker.Release();
            Object.Destroy(body.gameObject);
            Object.Destroy(hole.gameObject);
            Object.Destroy(label.gameObject);
            body = null;
            State = Phase.Rest;
            foreach (var worker in chasers) if (worker != null) worker.EndChase();
            chasers.Clear();
            Rest();
        }

        // ── 쫓기 ─────────────────────────────

        /// <summary>[잡아라!]: 빈손인 알바를 정원까지 부른다.</summary>
        public void Call()
        {
            if (State != Phase.Rest) Call(fun.Config.Chasers);
        }

        void Call(int people)
        {
            while (Chasing < people)
            {
                StaffWorker best = null;
                var least = float.MaxValue;
                foreach (var worker in fun.Workers) // 먼저 닿을 알바 = 가깝고 발 빠른 알바
                {
                    if (chasers.Contains(worker) || !worker.CanChase) continue;
                    var time = (FunPack.Flat(worker.transform.position) - FunPack.Flat(body.position)).magnitude / worker.Pace;
                    if (time < least) (best, least) = (worker, time);
                }
                if (best == null) return;
                chasers.Add(best);
                best.BeginChase();
                fun.Show.Speak(best, ChaseLines);
            }
        }

        /// <summary>누가 닿았나: 쫓는 알바 · 플레이어.</summary>
        bool Seized()
        {
            chasers.RemoveAll(w => w == null || !w.Chasing);
            var slippery = State == Phase.Flee && Time.time < slip; // 훔친 직후에는 옆에 서 있던 알바도 못 잡는다
            foreach (var worker in chasers)
                if (!slippery && (FunPack.Flat(worker.transform.position) - FunPack.Flat(body.position)).sqrMagnitude < Reach * Reach)
                {
                    Seize(worker);
                    return true;
                }
            if (!fun.PlayerNear(body.position, PlayerReach)) return false;
            Seize(null);
            return true;
        }

        /// <param name="by">잡은 알바. null = 플레이어.</param>
        void Seize(StaffWorker by)
        {
            Caught++;
            fun.Wallet.AddToPiggy(prize);
            fun.Quests.Add(QuestKind.Catch);
            if (cargo != null) // 상자는 선반으로 돌아간다
            {
                cargo.transform.DOKill();
                cargo.transform.SetParent(null, true);
                if (shelf != null && shelf.HasSpace) shelf.Store(cargo);
                else
                {
                    cargo.Release();
                    gone++;
                }
            }
            foreach (var worker in chasers) worker.Career.Learn(worker == by ? fun.Config.ThiefExperience : fun.Config.ThiefExperience / 2);
            if (by != null) fun.Show.Speak(by, CatchLines);
            fun.Toasts.Show(Core.ToastKind.Info, $"{(by != null ? by.DisplayName : "사장님")}, 너구리를 잡았어요! +₩{prize}", body.position, "너구리");
            Leave();
        }

        void PlaceLabel()
        {
            var on = Chasing < fun.Config.Chasers;
            if (label.gameObject.activeSelf != on) label.gameObject.SetActive(on);
            if (on) FunPack.Pin(label, body.position + Vector3.up * 3f, 10f);
        }

        // ── 모습 (도형) ─────────────────────────────
        // shortcut: 너구리 모델이 없어 기본 도형으로 만든다 — 모델이 나오면 Build만 바꿀 것

        void Waddle()
        {
            var pace = State == Phase.Flee ? 16f : 10f;
            look.localRotation = State == Phase.Grab || puffing ? Quaternion.Euler(12f + 6f * Mathf.Sin(Time.time * 18f), 0f, 0f) : Quaternion.Euler(0f, 0f, 9f * Mathf.Sin(Time.time * pace));
            look.localPosition = Vector3.up * (puffing ? 0f : 0.12f * Mathf.Abs(Mathf.Sin(Time.time * pace)));
        }

        void Build()
        {
            var paint = fun.Show.Paint;
            Color fur = new(0.52f, 0.47f, 0.43f), dark = new(0.2f, 0.17f, 0.16f), pale = new(0.93f, 0.9f, 0.85f), soil = new(0.45f, 0.31f, 0.2f);
            hole = new GameObject("ThiefHole").transform;
            hole.SetParent(fun.Show.transform, false);
            hole.position = home;
            MachinePart.Shape(PrimitiveType.Cylinder, hole, new Vector3(0f, 0.02f, 0f), new Vector3(2f, 0.02f, 2f), Vector3.zero, soil, paint);
            MachinePart.Shape(PrimitiveType.Cylinder, hole, new Vector3(0f, 0.04f, 0f), new Vector3(1.4f, 0.02f, 1.4f), Vector3.zero, dark, paint);
            body = new GameObject("ParcelThief").transform;
            body.SetParent(fun.Show.transform, false);
            look = new GameObject("Look").transform;
            look.SetParent(body, false);
            MachinePart.Shape(PrimitiveType.Sphere, look, new Vector3(0f, 0.55f, 0f), new Vector3(0.95f, 1f, 1.05f), Vector3.zero, fur, paint);
            MachinePart.Shape(PrimitiveType.Sphere, look, new Vector3(0f, 0.5f, 0.2f), new Vector3(0.7f, 0.75f, 0.75f), Vector3.zero, pale, paint);
            MachinePart.Shape(PrimitiveType.Sphere, look, new Vector3(0f, 0.98f, 0.5f), new Vector3(0.82f, 0.68f, 0.7f), Vector3.zero, fur, paint);
            MachinePart.Shape(PrimitiveType.Sphere, look, new Vector3(0f, 1f, 0.66f), new Vector3(0.74f, 0.26f, 0.44f), Vector3.zero, dark, paint); // 눈가 가면
            MachinePart.Shape(PrimitiveType.Sphere, look, new Vector3(0f, 0.86f, 0.84f), new Vector3(0.3f, 0.24f, 0.26f), Vector3.zero, pale, paint);
            MachinePart.Shape(PrimitiveType.Sphere, look, new Vector3(0f, 0.9f, 0.98f), Vector3.one * 0.1f, Vector3.zero, dark, paint);
            for (var side = -1; side <= 1; side += 2)
            {
                MachinePart.Shape(PrimitiveType.Sphere, look, new Vector3(0.28f * side, 1.32f, 0.42f), new Vector3(0.24f, 0.28f, 0.14f), Vector3.zero, dark, paint);
                MachinePart.Shape(PrimitiveType.Sphere, look, new Vector3(0.17f * side, 1.03f, 0.87f), Vector3.one * 0.11f, Vector3.zero, Color.white, paint);
                MachinePart.Shape(PrimitiveType.Sphere, look, new Vector3(0.26f * side, 0.1f, 0.12f), new Vector3(0.28f, 0.2f, 0.4f), Vector3.zero, dark, paint);
            }
            for (var i = 0; i < 4; i++) // 줄무늬 꼬리
                MachinePart.Shape(PrimitiveType.Sphere, look, new Vector3(0f, 0.45f + 0.16f * i, -0.6f - 0.2f * i), new Vector3(0.42f - 0.04f * i, 0.38f, 0.3f), Vector3.zero, i % 2 == 0 ? fur : dark, paint);
        }
    }
}
