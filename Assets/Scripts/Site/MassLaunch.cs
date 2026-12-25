using System.Collections;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Logistics;
using APC.Orders;
using APC.Staff;
using UnityEngine;
using VContainer;

namespace APC.Site
{
    /// <summary>
    /// 대방출 (성 맵, 2026-12-24 사용자): 출고한 상자로 게이지가 차면 [대방출!]을 눌러 임시 알바를 쏟아낸다. 공짜.
    /// 임시 알바(`StaffCommute.Temp`)는 명단 · 정원 · 저장에 없고, 급한 직무를 골라 일하다 시간이 되면 든 상자를 놓고 연기와 함께 사라진다 (2026-12-25, 옛: 대포로 퇴근). 값은 `CannonShow` Inspector.
    /// R15: CannonShow가 만든 뒤 주입한다 (원본 정적 StaffService · OrderService · Warehouse · All 목록). Update는 Ticker로.
    /// </summary>
    public sealed class MassLaunch : MonoBehaviour, IUpdate
    {
        TickSlot tick;
        [Inject] void BindTicker(Ticker ticker) => tick.Bind(ticker, this);
        [Inject] StaffService staff;
        [Inject] OrderService orders;
        [Inject] Warehouse warehouse;
        [Inject] Registry<StaffWorker> workers;
        [Inject] Registry<SharedStorage> storages;
        [Inject] Registry<InboundBay> bays;

        const int MapMax = 100;
        const float RethinkSeconds = 2f;

        readonly List<StaffWorker> crew = new();
        CannonShow show;
        RectTransform button;
        float charge, nextThink;

        /// <summary>쏟아내는 중 — 평소 발사와 플레이어 탑승을 멈춘다.</summary>
        public bool Firing { get; private set; }

        /// <summary>쏜 임시 알바가 아직 일하는 중.</summary>
        public bool Working => crew.Count > 0;
        public bool Ready => charge >= show.ReleaseNeed && !Firing && !Working;

        internal void Setup(CannonShow owner, Transform canvas)
        {
            show = owner;
            button = ShowLabel.Create(canvas, "대방출!", new Color(1f, 0.76f, 0.2f), new Color(0.35f, 0.16f, 0.05f), new Vector2(330f, 116f), 60f, Release);
            button.anchorMin = button.anchorMax = new Vector2(0.5f, 0f);
            button.gameObject.SetActive(false);
        }

        /// <summary>출고한 상자만큼 찬다. 큰 주문에 성공하면 가득.</summary>
        public void Charge(int boxes, bool full = false) => charge = full ? show.ReleaseNeed : Mathf.Min(charge + boxes, show.ReleaseNeed);

        internal void PlaceButton(bool riding)
        {
            var on = Ready && !riding;
            if (button.gameObject.activeSelf != on) button.gameObject.SetActive(on);
            if (!on) return;
            button.anchoredPosition = new Vector2(0f, 250f * ShowLabel.Unit); // 아래 단추 줄 위
            button.localScale = Vector3.one * (ShowLabel.Unit * (1f + 0.06f * Mathf.Sin(Time.unscaledTime * 7f)));
        }

        public void Release()
        {
            if (Ready) StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            Firing = true;
            charge = 0f;
            for (var left = Mathf.Min(show.ReleaseCrew, MapMax - workers.Count); left > 0; left--)
            {
                var worker = staff.SpawnTemp(Need());
                if (worker == null) break;
                crew.Add(worker);
                show.FireIn(worker);
                yield return new WaitForSeconds(CannonShow.BurstGap);
            }
            Firing = false;
            yield return new WaitForSeconds(show.ReleaseSeconds);
            foreach (var worker in crew) if (worker != null) worker.Fire(); // 든 상자를 마저 놓고 사라진다
            crew.Clear();
        }

        void OnEnable() => tick.Start(this);

        void OnDisable() => tick.Stop(this);

        public void OnUpdate()
        {
            if (crew.Count == 0 || Time.time < nextThink) return;
            nextThink = Time.time + RethinkSeconds;
            foreach (var worker in crew) // 할 일이 끊긴 사람은 급한 곳으로
            {
                if (worker == null || worker.Commute.Flying || worker.State is not (StaffWorker.Phase.Parked or StaffWorker.Phase.Waiting) || worker.Stack.Count.CurrentValue > 0) continue;
                var role = Need();
                if (role != worker.Role) worker.Assign(role);
            }
        }

        /// <summary>싣기를 기다리는 주문이 있고 선반에 물건이 있으면 상차, 아니면 많이 쌓인 쪽 (하차 · 보관).</summary>
        StaffRole Need()
        {
            int load = 0, sorted = 0, unload = 0;
            foreach (var order in orders.Orders)
            {
                if (order.State.CurrentValue != OrderState.Docked) continue;
                var item = order.Lines[0].Item;
                load += Mathf.Min(orders.GetDemand(item), warehouse.GetShelfCount(item));
            }
            foreach (var storage in storages) if (storage.Kind == StorageKind.Sorted) sorted += storage.Stored;
            foreach (var bay in bays) if (bay.DockedTruck != null) unload += bay.DockedTruck.Remaining.CurrentValue;
            foreach (var worker in crew) // 날아가는 사람은 아직 예약을 못 했다
            {
                if (worker == null || !worker.Commute.Flying) continue;
                if (worker.Role == StaffRole.Pick) load -= worker.Stack.Capacity.CurrentValue;
                else if (worker.Role == StaffRole.Sort) sorted -= worker.Stack.Capacity.CurrentValue;
                else unload -= worker.Stack.Capacity.CurrentValue;
            }
            return load > 0 ? StaffRole.Pick : sorted > unload ? StaffRole.Sort : StaffRole.Unload;
        }
    }
}
