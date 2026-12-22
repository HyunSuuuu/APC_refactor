using System;
using APC.Data;
using DG.Tweening;
using UnityEngine;

namespace APC.Logistics
{
    /// <summary>
    /// 시설에 쌓인 화물 목록 + 배치 연출. 공용 보관소 · 선반이 쓴다.
    /// R9-1: 쌓인 상자는 데이터(`CargoInfo`)만 남고 `CargoRenderer`가 한꺼번에 그린다. GameObject(`Cargo`)는 날아오는 동안 · 작업대 위에 올린 동안(Body)만.
    /// 들어올 때는 포물선으로 자기 칸에 착지하고(그때 GameObject는 풀로), 중간이 빠지면 뒤 화물들이 앞 칸으로 당겨진다(데이터 그대로 위치만 보간).
    /// </summary>
    public sealed class CargoPile
    {
        struct Entry
        {
            public CargoInfo Info;
            public Cargo Body;    // 이 상자를 GameObject가 맡는 동안 (날아오는 중 · 작업대 위) — 그동안 그리지 않는다
            public bool Parked;   // 작업대 위 (Detach) — 칸으로 당기지 않는다
            public Vector3 From, To; // 옮김 연출 (root 로컬). 끝나면 To
            public float MoveStart, MoveTime;
            public float PunchStart, PunchAmount, PunchTime;
            public Vector3 Offset; // 겉모습만 옆으로 (넘침 휘청, StorageOverflow)
        }

        readonly Transform root;
        readonly Func<int, Vector3> slotPosition;
        readonly Func<CarryConfig> config; // 쓸 때 읽는다 — 주인이 주입받기 전에 만들 수 있어서 (R2-5: 옛 GameManager.Instance)
        readonly Func<CargoPool> pool;
        Entry[] entries = new Entry[8];
        int count;
        bool tracked;
        float animateUntil; // 이 시각까지 옮김 · 펀치 연출 중인 상자가 있다 (그동안 그림 캐시를 매 프레임 다시)

        public CargoPile(Transform root, Func<int, Vector3> slotPosition, Func<CarryConfig> config, Func<CargoPool> pool)
        {
            this.root = root;
            this.slotPosition = slotPosition;
            this.config = config;
            this.pool = pool;
        }

        public int Count => count;

        /// <summary>i번째 상자 데이터 (0 = 맨 먼저 쌓인 것). 읽기만 — 바꿀 때는 `SetInfo`.</summary>
        public ref readonly CargoInfo this[int index] => ref entries[index].Body != null ? ref entries[index].Body.Info : ref entries[index].Info; // 날아오는 중엔 GameObject 쪽이 최신

        /// <summary>이 순번부터는 그리지 않는다 (0 = 모두 보임). 개수 · 집기는 그대로 — 분류 테이블 한 줄 탑 (2026-12-13), 선반 칸 밖 (2026-12-10).</summary>
        public int VisibleMax
        {
            get => visibleMax;
            set { if (visibleMax != value) { visibleMax = value; Changed(); } }
        }

        int visibleMax;

        /// <summary>상자 크기 배율 (선반 `boxScale`).</summary>
        public float Scale
        {
            get => scale;
            set { if (!Mathf.Approximately(scale, value)) { scale = value; Changed(); } }
        }

        float scale = 1f;

        /// <summary>플레이어를 가리는 동안 구멍 (선반과 같이, 2026-12-13).</summary>
        public bool Cut
        {
            get => cut;
            set { if (cut != value) { cut = value; Changed(); } }
        }

        bool cut;

        public Transform Root => root;

        /// <summary>그리는가 — 주인이 켜지고 꺼질 때 정한다 (보관함에 들어간 선반 · 꺼진 보관소, OnEnable · OnDisable).</summary>
        public bool Shown
        {
            get => shown;
            set { if (shown != value) { shown = value; Changed(); } }
        }

        bool shown = true;

        /// <summary>주인이 지워짐 (OnDestroy) — 그림 목록에서 빠진다.</summary>
        public void Forget() => Forgotten = true;

        internal bool Forgotten { get; private set; }

        bool Hidden(int index) => visibleMax > 0 && index >= visibleMax;

        CarryConfig Config => config();

        public void Add(Cargo cargo) => Add(cargo, Config.JumpPower, Config.FlyDuration);

        /// <summary>튀는 높이 · 비행 시간을 직접 정해 쌓는다 (황금 트럭 금 쏟기). 착지하면 GameObject는 풀로 돌아가고 데이터만 남는다.</summary>
        public void Add(Cargo cargo, float jumpPower, float flyDuration)
        {
            cargo.LandedAt = Time.time + flyDuration;
            var to = slotPosition(count);
            Append(new Entry { Info = cargo.Info, Body = cargo, To = to });
            var t = cargo.transform;
            t.DOKill();
            t.SetParent(root, true);
            t.DOLocalJump(to, jumpPower, 1, flyDuration).OnComplete(() => Land(cargo));
            t.DOLocalRotateQuaternion(Quaternion.identity, flyDuration);
        }

        /// <summary>날지 않고 바로 데이터로 쌓는다 (선반 칸 밖 — 안으로 빨려 들어가는 연출은 부르는 쪽).</summary>
        public void Add(in CargoInfo info) => Append(new Entry { Info = info, To = slotPosition(count) });

        void Append(Entry entry)
        {
            if (!tracked && pool() is { } p) // 처음 쌓일 때 그림 목록에 (CargoRenderer)
            {
                p.Piles.Add(this);
                tracked = true;
            }
            if (count == entries.Length) Array.Resize(ref entries, count * 2);
            entries[count++] = entry;
            Changed();
        }

        // 날아온 상자가 칸에 앉음: 그사이 바뀐 데이터(색 공개 등)를 받고 GameObject는 풀로
        void Land(Cargo cargo)
        {
            var i = IndexOfBody(cargo);
            if (i < 0) return;
            ref var e = ref entries[i];
            e.Info = cargo.Info;
            e.Body = null;
            e.Parked = false;
            e.MoveTime = 0f;
            if (!Hidden(i)) StartPunch(ref e, Config.LandPunch, Config.LandPunchDuration);
            cargo.Release();
            Changed();
        }

        /// <summary>빼낸 화물은 받는 쪽이 옮긴다. 데이터로만 있던 상자는 그 자리에 GameObject로 되살린다.</summary>
        public Cargo RemoveAt(int index)
        {
            var e = entries[index];
            var cargo = e.Body;
            if (cargo == null)
            {
                cargo = pool().Spawn(e.Info.Item, e.Info.State, root, Current(in e));
                cargo.Become(in e.Info);
                cargo.transform.localScale = Vector3.one * scale;
            }
            count--;
            Array.Copy(entries, index + 1, entries, index, count - index);
            entries[count] = default;
            cargo.transform.DOKill();
            cargo.Visual.localPosition = Vector3.zero; // 넘침 휘청 되돌림 (StorageOverflow)
            cargo.Visual.localRotation = Quaternion.identity;
            cargo.Visual.gameObject.SetActive(true);

            var duration = Config.ReflowDuration;
            var now = Time.time;
            for (var i = index; i < count; i++)
            {
                ref var rest = ref entries[i];
                var slot = slotPosition(i);
                if (rest.Body != null)
                {
                    if (rest.Parked) { rest.To = slot; continue; } // 작업대 위 상자는 그대로 (분류가 끝나면 빠진다)
                    var body = rest.Body;
                    var t = body.transform;
                    t.DOKill();
                    t.localRotation = Quaternion.identity;
                    t.DOLocalMove(slot, duration).SetEase(Ease.OutQuad).OnComplete(() => Land(body));
                    rest.To = slot;
                    continue;
                }
                rest.From = Current(in rest);
                rest.To = slot;
                rest.MoveStart = now;
                rest.MoveTime = duration;
            }
            animateUntil = Mathf.Max(animateUntil, now + duration);
            Changed();
            return cargo;
        }

        /// <summary>
        /// 상자를 더미에 남긴 채 GameObject로 꺼내 둔다 (분류 작업대 판 위, M54-2). 개수 · 넘침은 그대로, 칸으로 당기지 않는다.
        /// `RemoveAt`하면 이 GameObject가 나온다.
        /// </summary>
        public Cargo Detach(int index)
        {
            ref var e = ref entries[index];
            if (e.Body == null)
            {
                e.Body = pool().Spawn(e.Info.Item, e.Info.State, root, Current(in e));
                e.Body.Become(in e.Info);
                e.Body.transform.localScale = Vector3.one * scale;
            }
            e.Parked = true;
            Changed();
            return e.Body;
        }

        public int IndexOfBody(Cargo cargo)
        {
            for (var i = 0; i < count; i++)
                if (ReferenceEquals(entries[i].Body, cargo)) return i;
            return -1;
        }

        /// <summary>데이터를 바꾼다 (분류 결과 등). GameObject가 맡은 상자면 그쪽도.</summary>
        public void SetInfo(int index, in CargoInfo info)
        {
            ref var e = ref entries[index];
            e.Info = info;
            if (e.Body != null) e.Body.Become(in info);
            Changed();
        }

        /// <summary>통 튀기 (분류 · 쌓일 때).</summary>
        public void Punch(int index, float amount, float duration)
        {
            ref var e = ref entries[index];
            if (e.Body != null) e.Body.Punch(amount, duration);
            else StartPunch(ref e, amount, duration);
            Changed();
        }

        void StartPunch(ref Entry e, float amount, float duration)
        {
            e.PunchStart = Time.time;
            e.PunchAmount = amount;
            e.PunchTime = duration;
            animateUntil = Mathf.Max(animateUntil, Time.time + duration);
        }

        /// <summary>겉모습만 옆으로 (넘침 휘청). 매 프레임 부르는 쪽이 정한다.</summary>
        public void SetOffset(int index, Vector3 offset)
        {
            ref var e = ref entries[index];
            if (e.Offset == offset) return;
            e.Offset = offset;
            Changed();
        }

        /// <summary>칸 높이 (root 로컬 y) — 넘침 휘청 세기.</summary>
        public float SlotHeight(int index) => entries[index].To.y;

        /// <summary>모두 없앤다 (GameObject로 맡던 것은 풀로).</summary>
        public void Clear()
        {
            for (var i = 0; i < count; i++)
                if (entries[i].Body != null) entries[i].Body.Release();
            Array.Clear(entries, 0, count);
            count = 0;
            Changed();
        }

        /// <summary>이 순번부터 뒤를 모두 지운다 (선반 넘침 — 칸 밖 상자는 흩뿌리지 않고 사라짐).</summary>
        public void DropFrom(int index)
        {
            if (index >= count) return;
            index = Mathf.Max(0, index);
            for (var i = index; i < count; i++)
                if (entries[i].Body != null) entries[i].Body.Release();
            Array.Clear(entries, index, count - index);
            count = index;
            Changed();
        }

        /// <summary>칸 자리를 다시 잰다 (선반 단계 — 칸 수 · 단 높이가 바뀜). 날아오는 상자는 그대로.</summary>
        public void Relayout()
        {
            for (var i = 0; i < count; i++)
                if (entries[i].Body == null) entries[i].To = slotPosition(i);
            Changed();
        }

        static Vector3 Current(in Entry e)
        {
            if (e.MoveTime <= 0f) return e.To;
            var p = (Time.time - e.MoveStart) / e.MoveTime;
            if (p >= 1f) return e.To;
            p = 1f - (1f - p) * (1f - p); // Ease.OutQuad (옛 DOLocalMove와 같음)
            return Vector3.LerpUnclamped(e.From, e.To, p);
        }

        // DOPunchScale(vibrato 6, elasticity 0.5)를 닮은 감쇠 진동
        static float PunchScale(in Entry e)
        {
            if (e.PunchTime <= 0f) return 1f;
            var p = (Time.time - e.PunchStart) / e.PunchTime;
            if (p >= 1f || p < 0f) return 1f;
            return 1f + e.PunchAmount * Mathf.Sin(p * Mathf.PI * 6f) * (1f - p);
        }

        // ── 그림 (CargoRenderer) ─────────────────────────────
        internal int Version { get; private set; }
        internal CargoRenderer.PileCache RenderCache;
        internal bool Animating => Time.time < animateUntil;

        void Changed() => Version++;

        /// <summary>그릴 상자마다 (데이터, root 로컬 위치, 크기)를 넘긴다 — 회전 없음. GameObject가 맡은 것 · 숨긴 것은 뺀다.</summary>
        internal void ForEachDrawn<T>(ref T visitor) where T : struct, IDrawVisitor
        {
            for (var i = 0; i < count; i++)
            {
                ref readonly var e = ref entries[i];
                if (e.Body != null || Hidden(i)) continue;
                visitor.Visit(in e.Info, Current(in e) + e.Offset * scale, scale * PunchScale(in e));
            }
        }

        internal interface IDrawVisitor
        {
            void Visit(in CargoInfo info, Vector3 local, float scale);
        }
    }
}
