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
    public sealed class CargoPile : ICargoDrawn
    {
        struct Entry
        {
            public CargoInfo Info;
            public Cargo Body;    // 이 상자를 GameObject가 맡는 동안 (날아오는 중 · 작업대 위) — 그동안 그리지 않는다
            public bool Parked;   // 작업대 위 (Detach) — 칸으로 당기지 않는다
            public Vector3 From, To; // 옮김 연출 (root 로컬). 끝나면 To
            public Quaternion FromRotation, Rotation; // 칸 회전 (SlotRotation, R14) — 옮김 연출 동안 From → Rotation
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

        public bool Forgotten { get; private set; }

        /// <summary>중간이 빠지면 맨 위(마지막) 1개만 그 자리로 옮긴다 — 뒤 화물을 모두 당기지 않음 (하차장 구덩이: 쌓인 수만큼 트윈이 생기지 않게).</summary>
        public bool FillGapFromTop { get; set; }

        /// <summary>칸마다 앉는 회전 (null = 똑바로). 하차장 구덩이: 물리로 굴러 앉은 듯 제각각.</summary>
        public Func<int, Quaternion> SlotRotation { get; set; }

        /// <summary>
        /// 착지 = 쏟아진 공처럼 (하차장 구덩이): 가운데 쪽 비탈에 먼저 떨어져 자기 칸까지 데굴데굴 굴러 내려와 멈춘다 (튐 없음).
        /// 공마다 비행 시간 · 높이 · 떨어지는 곳 · 굴러가는 거리가 다르다. 멈춘 뒤엔 움직이지 않음. 끄면 자기 칸에 바로 착지.
        /// </summary>
        public bool RollIn { get; set; }

        /// <summary>굴리는 공 반지름 = 모델 바닥(기준점) ~ 가운데 (하차장 구덩이가 캡슐 크기로 정함). 0이면 굴리지 않고 미끄러짐.</summary>
        public float RollRadius { get; set; }

        const float RollMin = 0.25f; // 굴러 내려오는 거리 (m) — 이 사이에서 무작위, 가운데 칸은 더 짧게 `임시`
        const float RollMax = 1.3f;
        const float RollSlope = 0.55f; // 떨어지는 곳 높이 = 굴러갈 거리 × 이 값 (더미 비탈) `임시`
        const float SlideSeconds = 0.3f;
        const float RollStartSpeed = 6f; // 굴러가기 시작 속도 (m/초) — OutQuint는 처음 속도 = 평균 × 5 `임시`

        Quaternion RotationAt(int index) => SlotRotation != null ? SlotRotation(index) : Quaternion.identity;

        /// <summary>기계가 삼킨다 (성 맵 분류기): 날아 들어가면 안 그리고, 빠질 때 뒤 화물을 당기지 않는다.</summary>
        public bool Swallow
        {
            get => swallow;
            set { if (swallow != value) { swallow = value; Changed(); } }
        }

        bool swallow;

        bool Hidden(int index) => swallow || visibleMax > 0 && index >= visibleMax;

        CarryConfig Config => config();

        public void Add(Cargo cargo) => Add(cargo, Config.JumpPower, Config.FlyDuration);

        /// <summary>튀는 높이 · 비행 시간을 직접 정해 쌓는다 (황금 트럭 금 쏟기). 착지하면 GameObject는 풀로 돌아가고 데이터만 남는다.</summary>
        /// <param name="slide">먼저 여기까지 미끄러진 뒤 튄다 (월드, 성 맵 분류기 미끄럼틀).</param>
        public void Add(Cargo cargo, float jumpPower, float flyDuration, Vector3? slide = null)
        {
            cargo.RodeTrain = false; // 새 자리에 놓였으면 다음 길은 다시 기차로
            cargo.District = 0;
            var index = count;
            var to = slotPosition(index);
            var slotRotation = RotationAt(index);
            var t = cargo.transform;
            t.DOKill();
            t.SetParent(root, true);
            if (RollIn)
            {
                // 가운데(더미 기준점) 쪽으로 조금 비틀어 — 모두 똑같이 곧게 굴러오지 않게
                var inward = Quaternion.Euler(0f, UnityEngine.Random.Range(-40f, 40f), 0f) * new Vector3(-to.x, 0f, -to.z);
                var roll = Mathf.Min(UnityEngine.Random.Range(RollMin, RollMax), Mathf.Max(RollMin, inward.magnitude));
                // 기준점 = 모델 바닥이라 공 가운데(center)로 굴리고, 매번 기준점 = 가운데 − 회전 × 반지름으로 되돌린다
                var radius = Mathf.Max(0.01f, RollRadius);
                var slotCenter = to + slotRotation * (Vector3.up * RollRadius);
                var touchCenter = slotCenter + inward.normalized * roll + Vector3.up * (roll * RollSlope);
                var path = slotCenter - touchCenter;
                var axis = Vector3.Cross(Vector3.up, path).normalized; // 굴러가는 방향의 오른쪽 축 = 미끄러짐 없는 구름
                var angle = RollRadius > 0f ? path.magnitude / radius * Mathf.Rad2Deg : 0f;
                var touchRotation = Quaternion.AngleAxis(-angle, axis) * slotRotation;
                var touch = touchCenter - touchRotation * (Vector3.up * RollRadius);
                var fly = flyDuration * UnityEngine.Random.Range(0.8f, 1.25f);
                var rollTime = 5f * path.magnitude / RollStartSpeed + 0.1f;
                cargo.LandedAt = Time.time + fly + rollTime;
                Append(new Entry { Info = cargo.Info, Body = cargo, To = to, Rotation = slotRotation });
                DOTween.Sequence().SetTarget(t)
                    .Append(t.DOLocalJump(touch, jumpPower * UnityEngine.Random.Range(0.6f, 1.4f), 1, fly).SetEase(Ease.Linear))
                    .Join(t.DOLocalRotateQuaternion(touchRotation, fly).SetEase(Ease.OutQuad)) // 날아오는 동안 굴러가기 시작할 각도로만
                    .Append(DOTween.To(() => 0f, k =>
                    {
                        var rotation = Quaternion.AngleAxis(-angle * (1f - k), axis) * slotRotation;
                        t.localRotation = rotation;
                        t.localPosition = Vector3.Lerp(touchCenter, slotCenter, k) - rotation * (Vector3.up * RollRadius);
                    }, 1f, rollTime).SetEase(Ease.OutQuint)) // 굴러간 거리만큼 돎 — 속도가 줄면 도는 것도 같이 줄어듦
                    .OnComplete(() => Land(cargo, punch: false)); // 굴러 멈춤 — 튀지 않는다 (원본: 숨길 칸이면 숨기기만)
                return;
            }
            cargo.LandedAt = Time.time + flyDuration + (slide != null ? SlideSeconds : 0f);
            Append(new Entry { Info = cargo.Info, Body = cargo, To = to, Rotation = slotRotation });
            if (slide != null) t.DOMove(slide.Value, SlideSeconds).SetEase(Ease.InQuad).OnComplete(Jump);
            else Jump();
            t.DOLocalRotateQuaternion(slotRotation, flyDuration);

            void Jump() => t.DOLocalJump(to, jumpPower, 1, flyDuration).OnComplete(() => Land(cargo));
        }

        /// <summary>날지 않고 바로 데이터로 쌓는다 (선반 칸 밖 — 안으로 빨려 들어가는 연출은 부르는 쪽).</summary>
        public void Add(in CargoInfo info) => Append(new Entry { Info = info, To = slotPosition(count), Rotation = RotationAt(count) });

        void Append(Entry entry)
        {
            if (!tracked && pool() is { } p) // 처음 쌓일 때 그림 목록에 (CargoRenderer)
            {
                p.Drawn.Add(this);
                tracked = true;
            }
            if (count == entries.Length) Array.Resize(ref entries, count * 2);
            entries[count++] = entry;
            Changed();
        }

        // 날아온 상자가 칸에 앉음: 그사이 바뀐 데이터(색 공개 등)를 받고 GameObject는 풀로
        void Land(Cargo cargo, bool punch = true)
        {
            var i = IndexOfBody(cargo);
            if (i < 0) return;
            ref var e = ref entries[i];
            e.Info = cargo.Info;
            e.Body = null;
            e.Parked = false;
            e.MoveTime = 0f;
            if (punch && !Hidden(i)) StartPunch(ref e, Config.LandPunch, Config.LandPunchDuration);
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
                cargo.transform.localRotation = CurrentRotation(in e);
            }
            var fillFromTop = FillGapFromTop && index < count - 1;
            count--;
            if (fillFromTop) entries[index] = entries[count]; // 맨 위 1개만 빈 칸으로 — 나머지는 제자리 (원본 M58)
            else Array.Copy(entries, index + 1, entries, index, count - index);
            entries[count] = default;
            cargo.transform.DOKill();
            cargo.Visual.localPosition = Vector3.zero; // 넘침 휘청 되돌림 (StorageOverflow)
            cargo.Visual.localRotation = Quaternion.identity;
            cargo.Visual.gameObject.SetActive(true);

            if (Swallow) return cargo;
            var duration = Config.ReflowDuration;
            var now = Time.time;
            for (var i = index; i < (fillFromTop ? index + 1 : count); i++)
            {
                ref var rest = ref entries[i];
                var slot = slotPosition(i);
                if (rest.Body != null)
                {
                    if (rest.Parked) { rest.To = slot; continue; } // 작업대 위 상자는 그대로 (분류가 끝나면 빠진다)
                    var body = rest.Body;
                    var t = body.transform;
                    t.DOKill();
                    rest.Rotation = RotationAt(i);
                    t.DOLocalRotateQuaternion(rest.Rotation, duration);
                    t.DOLocalMove(slot, duration).SetEase(Ease.OutQuad).OnComplete(() => Land(body));
                    rest.To = slot;
                    continue;
                }
                rest.From = Current(in rest);
                rest.FromRotation = CurrentRotation(in rest);
                rest.Rotation = RotationAt(i);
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
                e.Body.transform.localRotation = CurrentRotation(in e);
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

        /// <summary>칸 자리를 다시 잰다 (선반 단계 — 칸 수 · 단 높이가 바뀜, 상자 크기 배율 CargoPool). 날아오는 상자는 그대로, 놓인 상자는 연출을 끊고 바로.</summary>
        public void Relayout()
        {
            var now = Time.time;
            for (var i = 0; i < count; i++)
            {
                ref var e = ref entries[i];
                if (e.Body != null) continue;
                e.To = slotPosition(i);
                e.Rotation = RotationAt(i);
                e.MoveTime = 0f;
                e.Info.LandedAt = Mathf.Min(e.Info.LandedAt, now);
            }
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

        static Quaternion CurrentRotation(in Entry e)
        {
            if (e.MoveTime <= 0f) return e.Rotation;
            var p = (Time.time - e.MoveStart) / e.MoveTime;
            if (p >= 1f) return e.Rotation;
            return Quaternion.SlerpUnclamped(e.FromRotation, e.Rotation, 1f - (1f - p) * (1f - p));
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
        int ICargoDrawn.Version => version;
        CargoRenderer.PileCache ICargoDrawn.RenderCache { get; set; }
        bool ICargoDrawn.Animating => Time.time < animateUntil;
        bool ICargoDrawn.Visible => shown && count > 0;
        int version;

        void Changed() => version++;

        /// <summary>그릴 상자마다 (데이터, root 로컬 위치, 크기, 칸 회전)를 넘긴다. GameObject가 맡은 것 · 숨긴 것은 뺀다.</summary>
        void ICargoDrawn.ForEachDrawn<T>(ref T visitor)
        {
            for (var i = 0; i < count; i++)
            {
                ref readonly var e = ref entries[i];
                if (e.Body != null || Hidden(i)) continue;
                visitor.Visit(in e.Info, Current(in e) + e.Offset * scale, scale * PunchScale(in e), SlotRotation != null ? CurrentRotation(in e) : Quaternion.identity);
            }
        }
    }
}
