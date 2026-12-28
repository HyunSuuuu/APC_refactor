using System;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using DG.Tweening;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 머리 위 운반 스택 (GDD 5.4, 체크리스트 M2-2). 플레이어와 알바가 같이 쓴다.
    /// 품목이 섞여도 되고, 중간 상자가 빠지면 위 상자들이 내려앉는다.
    /// </summary>
    public sealed class CarryStack : MonoBehaviour, APC.Core.ILateUpdate
    {
        APC.Core.TickSlot tick; // R9-4: Unity Update 대신 Ticker 목록
        [Inject] void BindTicker(APC.Core.Ticker ticker) => tick.Bind(ticker, this);
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [SerializeField, Tooltip("스택 바닥 위치 (머리 위). 출렁 연출로 크기가 바뀌므로 다른 것을 자식으로 두지 않는다")]
        Transform anchor;

        readonly List<Cargo> items = new();
        readonly ReactiveProperty<int> count = new(0);
        readonly ReactiveProperty<int> capacity = new(1);
        readonly ReactiveProperty<int> load = new(0);

        CarryConfig config;
        Transform homeAnchor;
        int gridSide = 1;
        float gridSpacing;
        Vector3 lastAnchorPosition;
        Vector3 lean;
        Vector3 leanVelocity;
        bool settled; // 기울기가 0으로 멈췄고 그 모습을 이미 썼다 — 상자를 넣고 빼거나 움직이면 풀림 (최적화 3차 C3)
        Tween bounce;

        public Transform Anchor => anchor;

        /// <summary>0번 = 맨 아래. 읽기만 한다 (넣고 빼기는 TryAdd · TakeTopMatching) — 구체 타입은 존 판단마다 foreach 박싱을 없애려고 (알바 100명 GC, 2026-11-25).</summary>
        public List<Cargo> Items => items;

        public ReadOnlyReactiveProperty<int> Count => count;
        public ReadOnlyReactiveProperty<int> Capacity => capacity;
        /// <summary>찬 칸 수 — 래핑 박스는 2칸 (GDD 7.7). 그 밖에는 `Count`와 같다.</summary>
        public ReadOnlyReactiveProperty<int> Load => load;
        public int Room => Mathf.Max(0, capacity.Value - load.Value);
        public bool IsFull => load.Value >= capacity.Value;

        /// <summary>그만큼 칸을 차지하는 것을 더 들 수 있나. 빈손이면 늘 1개는 든다.</summary>
        public bool Fits(int slots) => items.Count == 0 || Room >= slots;
        public float BoxHeight => config != null ? config.BoxHeight : 0.5f;

        void Awake() => config = gameManager != null ? database.Carry : null;

        void Start()
        {
            config ??= database.Carry;
            lastAnchorPosition = anchor.position;
        }

        void OnDestroy()
        {
            count.Dispose();
            capacity.Dispose();
            load.Dispose();
        }

        /// <summary>
        /// 스택 바닥을 바꾼다 (맨손 ↔ 지게차 팔레트, GDD 5.4). null = 처음 바닥(머리 위). 든 상자는 새 바닥으로 옮겨 다시 쌓는다.
        /// perSide > 1 = 한 층에 perSide × perSide 격자로 깔고 위로 쌓음 (지게차 팔레트, 2026-12-09).
        /// </summary>
        public void UseAnchor(Transform newAnchor, int perSide = 1, float spacing = 0f)
        {
            homeAnchor ??= anchor;
            if (newAnchor == null) newAnchor = homeAnchor;
            gridSide = Mathf.Max(1, perSide);
            gridSpacing = spacing;
            if (newAnchor == anchor) { if (config != null) Reflow(0); return; }
            bounce?.Kill(true);
            anchor.localScale = Vector3.one;
            anchor = newAnchor;
            foreach (var cargo in items) cargo.transform.SetParent(anchor, true);
            lastAnchorPosition = anchor.position;
            if (config != null) Reflow(0);
        }

        /// <summary>최대 적재 수 (플레이어 = PlayerConfig, 알바 = 힘 스탯).</summary>
        /// <summary>어느 스택이든 화물이 들어오거나 나가면 +1 (`CarriedIndex` 다시 세기, 2026-11-26).</summary>
        public static int Version { get; private set; }

        void OnEnable() { Version++; tick.Start(this); }
        void OnDisable() { Version++; tick.Stop(this); }

        public void SetCapacity(int value) => capacity.Value = Mathf.Max(1, value);

        /// <summary>맨 위에 올린다. 화물은 지금 위치에서 포물선을 그리며 날아온다.</summary>
        public bool TryAdd(Cargo cargo, bool ignoreCapacity = false)
        {
            if (cargo == null || (IsFull && !ignoreCapacity)) return false; // 쓰레기는 적재 수와 상관없이 존이 상한(5)을 정한다

            items.Add(cargo);
            settled = false;
            Version++;
            load.Value += cargo.HandSlots;
            count.Value = items.Count;

            var t = cargo.transform;
            t.DOKill();
            t.SetParent(anchor, true);
            t.localScale = Vector3.one; // 출렁이는 중(anchor 크기 ≠ 1)에 붙으면 그 크기를 되돌리는 값이 상자에 굳어 크기가 들쭉날쭉했다 (집는 간격 0.1초 < 출렁 0.2초, 2026-12-14)
            t.DOLocalJump(SlotPosition(items.Count - 1), config.JumpPower, 1, config.FlyDuration)
                .OnComplete(() => cargo.Punch(config.LandPunch, config.LandPunchDuration));
            t.DOLocalRotateQuaternion(Quaternion.identity, config.FlyDuration);
            Bounce();
            return true;
        }

        /// <summary>조건에 맞는 화물을 위에서부터 찾아 빼낸다. 없으면 null. 빼낸 화물의 이동 연출은 받는 쪽이 한다.</summary>
        public Cargo TakeTopMatching(Func<Cargo, bool> predicate)
        {
            for (var i = items.Count - 1; i >= 0; i--)
            {
                var cargo = items[i];
                if (!predicate(cargo)) continue;

                items.RemoveAt(i);
                settled = false;
                Version++;
                load.Value -= cargo.HandSlots;
                count.Value = items.Count;
                cargo.transform.DOKill();
                cargo.Visual.localPosition = Vector3.zero;
                cargo.Visual.localRotation = Quaternion.identity; // 휘어짐 기울기 되돌림
                Reflow(i);
                Bounce();
                return cargo;
            }
            return null;
        }

        void APC.Core.ILateUpdate.OnLateUpdate()
        {
            var deltaTime = Time.deltaTime;
            if (config == null || deltaTime <= 0f) return;

            // 관성 기울기: 이동 반대쪽으로 기울고 스프링으로 돌아온다. 위층일수록 많이 기운다.
            var position = anchor.position;
            var velocity = (position - lastAnchorPosition) / deltaTime;
            lastAnchorPosition = position;
            velocity.y = 0f;

            var target = Vector3.ClampMagnitude(-velocity * config.LeanPerSpeed, config.MaxLeanPerLevel);
            leanVelocity += (target - lean) * (config.SpringStiffness * deltaTime);
            leanVelocity *= Mathf.Exp(-config.SpringDamping * deltaTime);
            lean += leanVelocity * deltaTime;

            // 서 있고 기울기도 다 돌아왔으면 0 기울기를 한 번 쓰고, 그 뒤로는 상자마다 쓰기를 건너뜀 (서 있는 알바 · 지게차)
            if (velocity.sqrMagnitude < 1e-6f && lean.sqrMagnitude < 1e-8f && leanVelocity.sqrMagnitude < 1e-8f)
            {
                if (settled) return;
                lean = leanVelocity = Vector3.zero;
                settled = true;
            }
            else settled = false;

            // 휘어짐: 층마다 기울기 합 = lean × LeanFactor(i) (곡선 — 위로 갈수록 더 크게), 상자는 아래 상자에서 이어진 방향으로 기운다
            var perLayer = gridSide * gridSide; // 격자(지게차 팔레트)면 층 단위로 기운다
            for (var i = 0; i < items.Count; i++)
            {
                var cargo = items[i];
                var layer = i / perLayer;
                var factor = config.LeanFactor(layer);
                var previous = layer == 0 ? 0f : config.LeanFactor(layer - 1);
                cargo.Visual.position = cargo.transform.position + lean * factor;
                if (config.TiltAlongCurve)
                {
                    var height = Mathf.Max(0.05f, cargo.HeightScale * config.BoxHeight);
                    var up = anchor.up * height + lean * (factor - previous);
                    cargo.Visual.rotation = Quaternion.FromToRotation(anchor.up, up) * cargo.transform.rotation;
                }
            }
        }

        /// <summary>아래 화물들의 높이 합 (납작한 쓰레기는 촘촘히 쌓인다). 격자면 층 × 상자 한 칸 높이.</summary>
        Vector3 SlotPosition(int index)
        {
            if (gridSide > 1)
            {
                var perLayer = gridSide * gridSide;
                var cell = index % perLayer;
                var half = (gridSide - 1) * 0.5f;
                var spacing = gridSpacing * config.BoxScale;
                return new Vector3((cell % gridSide - half) * spacing, index / perLayer * config.BoxHeight, (cell / gridSide - half) * spacing);
            }
            var y = 0f;
            for (var i = 0; i < index && i < items.Count; i++) y += items[i].HeightScale * config.BoxHeight;
            return new Vector3(0f, y, 0f);
        }

        /// <summary>상자 크기 배율이 바뀜 (CargoPool).</summary>
        internal void Relayout() => Reflow(0);

        void Reflow(int fromIndex)
        {
            for (var i = fromIndex; i < items.Count; i++)
            {
                var t = items[i].transform;
                t.DOKill();
                t.localRotation = Quaternion.identity;
                t.DOLocalMove(SlotPosition(i), config.ReflowDuration).SetEase(Ease.OutQuad);
            }
        }

        void Bounce()
        {
            bounce?.Kill(true);
            anchor.localScale = Vector3.one;
            bounce = anchor.DOPunchScale(config.StackBounce, config.StackBounceDuration, 6, 0.5f).SetLink(gameObject);
        }
    }
}
