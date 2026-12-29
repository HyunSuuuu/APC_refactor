using APC.Logistics;
using TMPro;
using UnityEngine;
using VContainer;
using APC.Visuals;

namespace APC.Interaction
{
    /// <summary>
    /// 운반 존 (GDD 5.3, 체크리스트 M2-3). 간격마다 1개씩 옮긴다.
    /// 받을 수 있는 화물이 있으면 내려놓기를 먼저 하고, 없으면 집는다.
    /// 플레이어 규칙 (GDD 5.4): 내려놓기 ↔ 집기를 바꿀 때 쿨타임, 들고 있는 일과 다른 출처의 화물은 집지 않음 (작업 고정).
    /// 하위 클래스는 "받는 품목"(CanReceive/Receive)과 "주는 품목"(TryGive, GiveOrigin)만 정한다.
    /// </summary>
    public abstract class CargoZone : InteractionZone
    {
        [Inject] protected APC.Data.GameDatabase database; // R2-5 (하위 Zone도 씀 — 같은 이름 주입 필드가 둘이면 VContainer 오류)
        [Inject] protected APC.Site.FullMap fullMap; // 전체 맵 프로토타입 씬에만 (R14, 옛 FullMap.Instance) — 하위 Zone도 이것을 씀
        [Inject] APC.Characters.PlayerMover player; // 성 맵 자리 표시를 가까울 때만 (R15, 원본 FindFirstObjectByType)

        /// <summary>바닥 자리 표시를 이 사람이 가까울 때만 보인다 (성 맵 — 선반 36개에 늘 떠 있으면 바닥이 어지럽다). 다른 맵은 null = 늘.</summary>
        protected Transform MarksNear => fullMap != null && fullMap.Config.Castle && player != null ? player.transform : null;
        const float NoticeInterval = 1.5f;

        float lastNotice = -99f;

        /// <summary>이 존이 넣고 꺼내는 보관함의 수리 (파레트 · 선반). 없으면 null.</summary>
        public virtual StorageRepair Repair => null;

        public sealed override void Tick(Interactor who, float deltaTime)
        {
            if (Repair is { IsBroken: true } repair) // 터져서 고장 — 옮기기 대신 수리 (2026-12-10)
            {
                repair.Tick(who);
                return;
            }
            who.TransferTimer += deltaTime;
            if (who.TransferTimer < who.TransferInterval) return;

            // 옮길 것이 없으면 간격을 채운 채로 둬서, 생기는 즉시 옮긴다.
            var moved = TryTransfer(who);
            who.TransferTimer = moved ? 0f : who.TransferInterval;
            if (!moved) Work(who, deltaTime);
        }

        /// <summary>옮길 것이 없을 때 서서 하는 일 (랩핑, N5). true = 일하는 중.</summary>
        protected virtual bool Work(Interactor who, float deltaTime) => false;

        bool TryTransfer(Interactor who)
        {
            var stack = who.Stack;
            if (stack == null) return false;

            if (ReadyToReceive && who.CanTransfer(drop: true))
            {
                // 이 존에서 집은 종류는 이번에 집었으면 되돌려 놓지 않는다 (나갔다 오면 됨)
                var dropped = stack.TakeTopMatching(cargo => CanReceive(cargo, who) && CanReceiveNow(cargo) && !(who.PickedHere && cargo.Origin == GiveOrigin));
                if (dropped != null)
                {
                    if (dropped.Origin == GiveOrigin) who.ReturnedHere = true; // 되돌려 놓았으면 이번엔 다시 집지 않는다
                    Receive(dropped, who);
                    who.NotifyTransfer(drop: true);
                    return true;
                }
                if (stack.Count.CurrentValue > 0) OnNothingDropped(who);
            }

            if (who.ReturnedHere || (stack.IsFull && !IgnoresCarryCapacity) || !who.CanTransfer(drop: false) || !CanPick(who)) return false;
            if (!TryGive(who, out var given)) return false;
            stack.TryAdd(given, IgnoresCarryCapacity);
            who.PickedHere = true;
            who.NotifyTransfer(drop: false);
            return true;
        }

        /// <summary>들고 있는 화물 중 이 존이 지금 받을 수 있는 것이 있는가 (알바 배달 목적지 찾기).</summary>
        public bool CanReceiveAny(Interactor who)
        {
            if (who.Stack == null) return false;
            foreach (var cargo in who.Stack.Items)
            {
                if (CanReceive(cargo, who)) return true;
            }
            return false;
        }

        /// <summary>지금 집으면 줄 화물이 있는가 (꺼내지는 않는다, 알바 작업 대상 찾기). 주는 존은 TryGive와 같은 조건으로 덮어쓴다.</summary>
        public virtual bool HasCargoFor(Interactor who) => false;

        /// <summary>false면 이번엔 내려놓지 않고 기다린다 (상차 트럭 싣는 속도, M46-6). 받을 품목 판단(CanReceive)과 따로 — 알바 목적지 찾기는 그대로.</summary>
        protected virtual bool ReadyToReceive => true;

        /// <summary>true면 적재 수(손 3 · 구루마 8 …)와 상관없이 준다 — 상한은 TryGive가 정한다 (쓰레기 5개, 옛 GDD 7.9).</summary>
        protected virtual bool IgnoresCarryCapacity => false;

        /// <summary>이 존이 주는 화물의 출처 (작업 고정 확인용). 주지 않는 존은 그대로 둔다.</summary>
        protected virtual CargoOrigin GiveOrigin => CargoOrigin.None;

        /// <summary>작업 고정: 들고 있는 일과 같은 출처를 주는 존인가.</summary>
        protected virtual bool CanPick(Interactor who) => who.CanPickOrigin(GiveOrigin);

        /// <summary>이 화물을 받을 수 있는가 (빈자리 포함).</summary>
        protected virtual bool CanReceive(Cargo cargo, Interactor who) => false;

        /// <summary>받을 화물이지만 지금은 못 받으면 false (기차가 아직 안 옴). 알바 목적지 찾기는 `CanReceive`만 본다.</summary>
        protected virtual bool CanReceiveNow(Cargo cargo) => true;

        /// <summary>받은 화물을 보관하고 날아오는 연출을 한다. 화물은 이미 스택에서 빠져 있다.</summary>
        protected virtual void Receive(Cargo cargo, Interactor who) { }

        /// <summary>화물을 들고 멈췄는데 하나도 못 내려놓았다 (알림용, GDD 5.4 · 7.3). 기본은 아무것도 안 함.</summary>
        protected virtual void OnNothingDropped(Interactor who) { }

        /// <summary>떠오르는 알림 글자 ('넣을 수 없음' 등). 플레이어만, 존마다 1.5초에 한 번.</summary>
        protected void Notice(Interactor who, TMP_Text template, Vector3 position, string text)
        {
            if (who.RestrictToTarget || Time.time - lastNotice < NoticeInterval) return; // RestrictToTarget = 알바
            lastNotice = Time.time;
            if (fullMap != null) FloatingNotice.ShowIcon(StorageGauge.Sprite(StorageGauge.Icon.Warn), position, 1.4f); // 전체 맵은 글자 대신 느낌표
            else FloatingNotice.Show(template, position, text, database.Carry.NoticeMaterial);
        }

        /// <summary>'넣을 수 없음' 그림 (candoit). 플레이어만, 존마다 1.5초에 한 번.</summary>
        protected void NoticeCannotDrop(Interactor who, Vector3 position)
        {
            if (who.RestrictToTarget || Time.time - lastNotice < NoticeInterval) return;
            lastNotice = Time.time;
            var carry = database.Carry;
            FloatingNotice.ShowIcon(carry.CannotDropIcon, position, carry.CannotDropIconSize);
        }

        /// <summary>줄 화물을 꺼낸다. 날아가는 연출은 스택이 한다. 수요 기반 집기(GDD 7.5)는 여기서 거른다.</summary>
        protected virtual bool TryGive(Interactor who, out Cargo cargo)
        {
            cargo = null;
            return false;
        }
    }
}
