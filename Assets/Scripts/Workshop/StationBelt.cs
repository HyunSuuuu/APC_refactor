using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Logistics;
using DG.Tweening;
using UnityEngine;
using VContainer;

namespace APC.Workshop
{
    /// <summary>
    /// 작업대 사이 벨트 (IdeaProposal 3.7): 앞 작업대 출력칸 → 다음 작업대 입력칸을 머리 위로 잇는다. 사람이 나르지 않아도 재료가 넘어간다.
    /// 바닥 벨트(`ConveyorBelt`)와 따로다 — 그쪽은 하차 팔레트 → 분류 작업대만. 높이 떠 있어 알바 길을 막지 않는다 (격자 다시 굽기 없음).
    /// shortcut: 길은 ㄱ자 하나, 놓는 화면 없이 가까운 짝을 자동으로 잇는다 — 정식으로 넣으면 `BeltSiteMap`의 끝점으로 합칠 것
    /// </summary>
    public sealed class StationBelt : MonoBehaviour, IUpdate
    {
        const float Height = 2.15f;
        const float Width = 0.5f;

        TickSlot tick;
        [Inject] void BindTicker(Ticker ticker) => tick.Bind(ticker, this);
        Registration<StationBelt> registration;
        [Inject] void BindRegistry(Registry<StationBelt> registry) => registration.Bind(registry, this);
        [Inject] GameDatabase database;

        struct Rider
        {
            public Cargo Cargo;
            public float At; // 길 위 거리 (m)
        }

        readonly List<Rider> riders = new();
        readonly Vector3[] path = new Vector3[3];
        float length, firstLeg, nextSend;
        Transform origin; // 거미줄이 옮겨지면 벨트도 함께 (길 = 이 자리 기준)

        public Workstation From { get; private set; }
        public Workstation To { get; private set; }
        /// <summary>지금까지 넘긴 수.</summary>
        public int Moved { get; private set; }

        /// <summary>두 작업대를 잇는다. 이미 이어졌거나 너무 멀거나 넘길 것이 없으면 null.</summary>
        public static StationBelt Connect(Workstation from, Workstation to, Registry<StationBelt> belts, GameDatabase database)
        {
            if (from == null || to == null || from == to) return null;
            foreach (var belt in belts) if (belt.From == from && belt.To == to) return null;
            var path = PathOf(from, to);
            if (Vector3.Distance(path[0], path[1]) + Vector3.Distance(path[1], path[2]) > database.Workshop.BeltMaxLength) return null;
            return Make(from, to, database, path, null);
        }

        /// <summary>정해진 길(꺾이는 곳까지 3점, `origin` 기준)로 잇는다 — 거미줄 갈래. 이미 이어졌으면 null.</summary>
        internal static StationBelt Connect(Workstation from, Workstation to, Registry<StationBelt> belts, GameDatabase database, Vector3[] path, Transform origin)
        {
            foreach (var belt in belts) if (belt.From == from && belt.To == to) return null;
            return Make(from, to, database, path, origin);
        }

        static StationBelt Make(Workstation from, Workstation to, GameDatabase database, Vector3[] path, Transform origin)
        {
            var go = new GameObject($"StationBelt_{from.DisplayName}_{to.DisplayName}");
            go.SetActive(false);
            if (origin != null) go.transform.SetParent(origin, false);
            var made = go.AddComponent<StationBelt>();
            made.From = from;
            made.To = to;
            made.origin = origin;
            path.CopyTo(made.path, 0);
            made.firstLeg = Vector3.Distance(path[0], path[1]);
            made.length = made.firstLeg + Vector3.Distance(path[1], path[2]);
            Spawn.Inject(go);
            go.SetActive(true);
            made.Draw(database.Logistics.BeltMaterial, database.Logistics.BeltArrowMaterial);
            return made;
        }

        static Vector3[] PathOf(Workstation from, Workstation to)
        {
            var a = from.OutputZone.transform.position;
            var b = to.InputZone.transform.position;
            a = Vector3.Lerp(from.WorkPoint.position, a, 0.6f);
            b = Vector3.Lerp(to.WorkPoint.position, b, 0.35f);
            a.y = b.y = Height;
            var corner = Mathf.Abs(a.x - b.x) > Mathf.Abs(a.z - b.z) ? new Vector3(b.x, Height, a.z) : new Vector3(a.x, Height, b.z);
            return new[] { a, corner, b };
        }

        /// <summary>앞 작업대가 만드는 것을 다음 작업대가 받는가.</summary>
        public static bool Fits(Workstation from, Workstation to)
        {
            for (var i = 0; i < from.TrayCount; i++) if (to.Takes(from.TrayItem(i))) return true;
            return false;
        }

        void Draw(Material material, Material arrows)
        {
            for (var i = 0; i < 2; i++)
            {
                var a = path[i];
                var b = path[i + 1];
                var d = Vector3.Distance(a, b);
                if (d < 0.05f) continue;
                var middle = (a + b) * 0.5f;
                var turn = Quaternion.LookRotation(b - a);
                Box(middle + Vector3.down * 0.06f, turn, new Vector3(Width, 0.08f, d + Width), material, new Color(0.35f, 0.38f, 0.45f));
                Box(middle + turn * new Vector3(Width * 0.5f, 0.02f, 0f), turn, new Vector3(0.05f, 0.14f, d + Width), material, new Color(0.98f, 0.76f, 0.2f));
                Box(middle + turn * new Vector3(-Width * 0.5f, 0.02f, 0f), turn, new Vector3(0.05f, 0.14f, d + Width), material, new Color(0.98f, 0.76f, 0.2f));
            }
            foreach (var foot in new[] { path[0], path[1], path[2] })
                Box(new Vector3(foot.x, Height * 0.5f, foot.z), Quaternion.identity, new Vector3(0.08f, Height, 0.08f), material, new Color(0.55f, 0.58f, 0.64f));
        }

        void Box(Vector3 position, Quaternion rotation, Vector3 scale, Material material, Color color)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.SetLocalPositionAndRotation(position, rotation);
            go.transform.localScale = scale;
            var renderer = go.GetComponent<Renderer>();
            if (material != null) renderer.sharedMaterial = material;
            Visuals.TintedMaterials.Apply(renderer, color);
        }

        void OnEnable()
        {
            registration.Enable(this);
            tick.Start(this);
        }

        void OnDisable()
        {
            registration.Disable(this);
            tick.Stop(this);
            foreach (var rider in riders) // 치우면 위에 있던 것은 다음 작업대로 바로
            {
                if (rider.Cargo == null) continue;
                if (To != null) { To.Expect(rider.Cargo.Item, -1); To.Put(rider.Cargo); }
                else rider.Cargo.Release();
            }
            riders.Clear();
        }

        void IUpdate.OnUpdate()
        {
            if (From == null || To == null || !From.isActiveAndEnabled || !To.isActiveAndEnabled)
            {
                Destroy(gameObject);
                return;
            }
            var config = database.Workshop;
            if (Time.time >= nextSend) TrySend(config);
            for (var i = riders.Count - 1; i >= 0; i--)
            {
                var rider = riders[i];
                rider.At += config.BeltSpeed * Time.deltaTime;
                if (rider.At >= length)
                {
                    riders.RemoveAt(i);
                    To.Expect(rider.Cargo.Item, -1);
                    To.Put(rider.Cargo);
                    Moved++;
                    continue;
                }
                rider.Cargo.transform.position = Vector3.MoveTowards(rider.Cargo.transform.position, PointAt(rider.At), 12f * Time.deltaTime);
                riders[i] = rider;
            }
        }

        void TrySend(WorkshopConfig config)
        {
            for (var i = 0; i < From.TrayCount; i++)
            {
                var item = From.TrayItem(i);
                if (From.TrayStock(i) <= 0 || To.Free(item) <= 0) continue;
                var cargo = From.TakeFromTray(i);
                cargo.Origin = CargoOrigin.Material;
                To.Expect(item, 1);
                var t = cargo.transform;
                t.DOKill();
                t.SetParent(null, true);
                t.localScale = Vector3.one;
                t.rotation = Quaternion.identity;
                riders.Add(new Rider { Cargo = cargo });
                nextSend = Time.time + config.BeltInterval;
                return;
            }
        }

        Vector3 PointAt(float at) => origin != null ? origin.TransformPoint(OnPath(at)) : OnPath(at);

        Vector3 OnPath(float at) => at <= firstLeg
            ? Vector3.Lerp(path[0], path[1], firstLeg > 0f ? at / firstLeg : 1f)
            : Vector3.Lerp(path[1], path[2], (at - firstLeg) / Mathf.Max(0.01f, length - firstLeg));
    }
}
