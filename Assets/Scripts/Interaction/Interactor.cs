using System.Collections.Generic;
using APC.Logistics;
using UnityEngine;
using VContainer;

namespace APC.Interaction
{
    /// <summary>
    /// 존과 상호작용하는 주체 (플레이어, 알바). 자기 위치의 존을 찾아 매 프레임 진행시킨다.
    /// 존 안에서 readyDelay 이상 가만히 있어야 상호작용이 시작된다 (GDD 5.3).
    /// </summary>
    public sealed class Interactor : MonoBehaviour, APC.Core.IUpdate
    {
        APC.Core.TickSlot tick; // R9-4: Unity Update 대신 Ticker 목록
        [Inject] void BindTicker(APC.Core.Ticker ticker) => tick.Bind(ticker, this);
        [Inject] APC.Core.Registry<APC.Interaction.InteractionZone> interactionZones; // R3-1
        [Inject] APC.Staff.RestTrashCarry trashCarry; // 옛 RestTrash 정적 (남김 다시 고치기)
        // 이 속도(m/s) 이하면 가만히 있는 것으로 본다. 이동 방식(조이스틱·네비메시)과 무관하게 위치 변화로 판단한다.
        const float StillSpeed = 0.05f;

        APC.Core.Registration<Interactor> registration; // R3-1
        [Inject] void BindRegistry(APC.Core.Registry<Interactor> registry) => registration.Bind(registry, this);

        [SerializeField] CarryStack stack;

        float readyDelay = 0.5f;
        float transferInterval = 0.15f;
        float stillTime;
        Vector3 lastPosition;
        InteractionZone zone;

        public CarryStack Stack => stack;
        public InteractionZone CurrentZone => zone;

        /// <summary>이번 프레임에 멈춰 있는가.</summary>
        public bool IsStill => stillTime > 0f;

        /// <summary>존 안팎 상관없이 멈춰 있은 시간 (초). 하차 스캔 시작 대기 (GDD 7.3).</summary>
        public float StillTime => stillTime;

        /// <summary>하차 칸 공간에서 스캔할 수 있는가 (GDD 7.3). 플레이어 = true, 알바는 하차 알바가 스캔하러 갔을 때만 켠다.</summary>
        public bool AllowScan { get; set; } = true;

        /// <summary>스캔 정확도 % (M25-1). 플레이어 100 (틀리지 않음), 알바는 스탯 정확도.</summary>
        public int Accuracy { get; set; } = 100;

        /// <summary>운반 존 상호작용 가능 상태 (존 안에서 readyDelay 이상 멈춰 있음).</summary>
        public bool IsReady => stillTime >= readyDelay;

        /// <summary>대기 진행도 0~1 (존 바닥 표시용). 알바가 목표가 아닌 존을 지나갈 때는 0.</summary>
        public float ReadyProgress => IsBlockedHere ? 0f : readyDelay <= 0f ? 1f : Mathf.Clamp01(stillTime / readyDelay);

        /// <summary>
        /// 알바 규칙 (M6): true면 <see cref="Target"/> 존에서만 상호작용한다 — 지나가거나 기다리다 다른 존에 걸려도 아무것도 옮기지 않는다.
        /// </summary>
        public bool RestrictToTarget { get; set; }


        /// <summary>RestrictToTarget일 때 상호작용할 존 (작업 지점에 도착하면 알바가 정한다).</summary>
        public InteractionZone Target { get; set; }

        /// <summary>알바가 기차에 못 실은 상자를 집은 자리에 되돌려 놓는 중 (전체 맵).</summary>
        internal bool PutsBack { get; set; }

        /// <summary>
        /// 알바가 그 존에서 집으려고 잡아 둔 예약 수 (품목별, 트럭 예약은 품목 무관). 존은 남의 예약만 빼고 보도록 이만큼 더한다 (2026-11-26).
        /// 플레이어는 null → 0.
        /// </summary>
        public System.Func<InteractionZone, Data.ItemDefinition, int> OwnReservation { get; set; }

        public int Reserved(InteractionZone at, Data.ItemDefinition item) => OwnReservation?.Invoke(at, item) ?? 0;

        /// <summary>내려놓기 / 집기 허용 (알바가 작업 종류에 맞춰 끈다 — 예: 하차 알바는 팔레트에서 집지 않음). 기본 둘 다 true.</summary>
        public bool AllowDrop { get; set; } = true;

        /// <summary>신선 작업장 알바 (IdeaProposal 3.5): 작업대 재료를 나른다. 다른 알바는 재료를 안 집고, 이 알바는 색 상자를 안 집는다.</summary>
        public bool Materials { get; set; }

        /// <summary>작업대 속도 배율 (신선 담당 특성). 플레이어 = 1.</summary>
        public float WorkSpeed { get; set; } = 1f;

        /// <summary>트럭에 실을 때 슬쩍할 확률 (도벽 성격). 플레이어 = 0.</summary>
        public float TheftChance { get; set; }

        /// <summary>지게차 알바 (M11-8): 모든 색 · 적재량 힘 × 배수. D도 누구나 다룸 (2026-12-10).</summary>
        public bool Forklift { get; set; }
        public bool AllowPick { get; set; } = true;

        bool IsBlockedHere => RestrictToTarget && zone != Target;

        /// <summary>집기/내려놓기 간격 (초). 플레이어 = PlayerConfig, 알바 = StaffRules.</summary>
        public float TransferInterval => transferInterval;

        /// <summary>CargoZone이 간격을 재는 타이머. 상호작용이 막 시작되면 간격만큼 차 있어 첫 1개는 바로 옮긴다.</summary>
        internal float TransferTimer { get; set; }

        /// <summary>
        /// 작업 고정 (GDD 5.4, 플레이어만): 들고 있는 화물이 있으면 **같은 출처의 화물만** 더 집을 수 있다.
        /// 예: 팔레트에서 분류용으로 집은 화물을 들고 있으면, 선반에서 주문용 화물을 집지 않는다 (다 내려놓아야 다음 일).
        /// </summary>
        public bool TaskLock { get; private set; }

        /// <summary>내려놓기 ↔ 집기를 바꿀 때 쉬는 시간 (초). 0이면 없음 (알바).</summary>
        public float SwitchCooldown { get; private set; }

        enum TransferKind { None, Drop, Pick }

        TransferKind lastKind;
        float lastTransferTime;

        public void Configure(float interval, float delay)
        {
            transferInterval = Mathf.Max(0.01f, interval);
            readyDelay = Mathf.Max(0f, delay);
        }

        /// <summary>플레이어 규칙 (작업 고정 · 전환 쿨타임).</summary>
        public void ConfigureRules(bool taskLock, float switchCooldown)
        {
            TaskLock = taskLock;
            SwitchCooldown = Mathf.Max(0f, switchCooldown);
        }

        /// <summary>내려놓기(drop = true) / 집기를 지금 할 수 있는가 — 반대 동작 직후 쿨타임 동안은 막는다.</summary>
        internal bool CanTransfer(bool drop)
        {
            if (!(drop ? AllowDrop : AllowPick)) return false;
            var kind = drop ? TransferKind.Drop : TransferKind.Pick;
            return lastKind == TransferKind.None || lastKind == kind || Time.time - lastTransferTime >= SwitchCooldown;
        }

        internal void NotifyTransfer(bool drop)
        {
            lastKind = drop ? TransferKind.Drop : TransferKind.Pick;
            lastTransferTime = Time.time;
            Worked?.Invoke(1);
        }

        /// <summary>일을 했다 (상자 1개 집기 · 내려놓기 · 분류 = 1, M27-2). 알바가 스트레스로 받는다.</summary>
        public event System.Action<int> Worked;

        /// <summary>분류 자리가 부른다 (상자 n개).</summary>
        public void NotifyWork(int boxes)
        {
            if (boxes > 0) Worked?.Invoke(boxes);
        }

        /// <summary>작업 고정: 이 출처의 화물을 더 집어도 되는가.</summary>
        internal bool CanPickOrigin(CargoOrigin origin)
        {
            if (!RestrictToTarget && trashCarry != null && trashCarry.Carried > 0) return false; // 플레이어가 휴게실 쓰레기를 들고 있으면 상자 못 듦 (M44-5)
            if (!TaskLock || stack == null) return true;
            foreach (var cargo in stack.Items)
            {
                if (cargo.Origin != origin) return false;
            }
            return true;
        }

        void OnEnable()
        {
            registration.Enable(this);
            tick.Start(this);
            lastPosition = transform.position;
            stillTime = 0f;
        }

        void OnDisable()
        {
            registration.Disable(this);
            tick.Stop(this);
            SetZone(null);
        }

        void APC.Core.IUpdate.OnUpdate()
        {
            var deltaTime = Time.deltaTime;
            if (deltaTime <= 0f) return;

            var position = transform.position;
            var moved = position - lastPosition;
            moved.y = 0f;
            lastPosition = position;
            stillTime = moved.magnitude / deltaTime <= StillSpeed ? stillTime + deltaTime : 0f;

            // 존이 겹친 곳에 선 알바는 자기 목표 존을 먼저 — 이웃 선반 존에 잡혀 영영 못 내려놓았다 (2026-12-02)
            SetZone(RestrictToTarget && Target != null && Target.isActiveAndEnabled && Target.Contains(position) ? Target : InteractionZone.FindAt(interactionZones, position));

            if (zone == null || IsBlockedHere || !(zone.TicksWhileMoving || (zone.WaitsForReadyDelay ? IsReady : IsStill)))
            {
                TransferTimer = transferInterval;
                return;
            }
            zone.Tick(this, deltaTime);
        }

        /// <summary>이번에 들어온 존에서 집었다 / 거기서 집은 종류를 되돌려 놓았다 — 서 있는 동안 집고 놓기를 반복하지 않게 (CargoZone, 2026-12-02). 존이 바뀌면 지운다.</summary>
        internal bool PickedHere { get; set; }
        internal bool ReturnedHere { get; set; }

        void SetZone(InteractionZone next)
        {
            if (next == zone) return;
            PickedHere = ReturnedHere = false;
            var previous = zone;
            zone = next;
            if (previous != null) previous.Exit(this);
            if (next != null) next.Enter(this);
        }
    }
}
