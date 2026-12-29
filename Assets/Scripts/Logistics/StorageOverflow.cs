using System.Collections.Generic;
using APC.Core;
using APC.Site;
using DG.Tweening;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>넘침을 지켜볼 상자 보관 오브젝트 (파레트 = SharedStorage, 선반 = Shelf).</summary>
    public interface IOverflowStorage
    {
        int Stored { get; }
        int Capacity { get; }

        /// <summary>쌓인 상자 데이터 (파레트 휘청 · 디버그 채우기, R9-1).</summary>
        CargoPile Pile { get; }

        /// <summary>쌓인 상자를 모두 빼서 into에 담는다 (Release는 받는 쪽).</summary>
        void DumpAll(List<Cargo> into);

        /// <summary>고장 (터진 뒤 수리 전): 용량 0으로 넣기 · 빈자리 계산을 막고, 고치면 되돌린다 (2026-12-10).</summary>
        void SetBroken(bool broken);

        TMPro.TMP_Text CountLabel { get; }
    }

    /// <summary>
    /// 상자 보관 오브젝트의 넘침 (2026-12-09 `임시`): `OverflowWarnRatio`(90%) 차면 경고 — 파레트는 상자 더미가 천천히 휘청(밑은 조금 · 위로 갈수록 크게),
    /// 선반은 흔들리며 부풀었다 줄었다 (곧 터질 듯, 가득 찬 시간이 길수록 조금 빠르고 크게). 2026-12-10: 프레임마다 무작위로 떨던 것을 부드러운 사인으로 · 느리게.
    /// 가득 찬 채 `OverflowBurstDelay`(5초) 지나면 파레트 상자는 한쪽으로 넘어지고, 선반은 연기와 함께 터진다 → 상자는 모두 사라지고 고장 (`StorageRepair`).
    /// 덜 차면 시간은 처음부터. SharedStorage · Shelf가 Awake에서 붙인다.
    /// </summary>
    public sealed class StorageOverflow : MonoBehaviour, APC.Core.IUpdate
    {
        APC.Core.TickSlot tick; // R9-4: Unity Update 대신 Ticker 목록
        [Inject] void BindTicker(APC.Core.Ticker ticker) => tick.Bind(ticker, this);
        APC.Core.Registration<StorageOverflow> registration; // 켜진 동안 Registry<StorageOverflow>에 (옛 Find — 남김 다시 고치기)
        [Inject] void BindRegistry(APC.Core.Registry<StorageOverflow> registry) => registration.Bind(registry, this);

        [Inject] APC.Core.Registry<APC.Logistics.OutboundBay> outboundBays; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.SharedStorage> sharedStorages; // R3-1
        [Inject] APC.Core.LevelProgress levelProgress; // R2-5
        [Inject] Vfx.VfxPool vfx; // R14: 공용 이펙트 풀
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] Warehouse warehouse; // R2-5
        [Inject] APC.Core.TutorialProgress tutorial; // R5-2: 옛 UI.TutorialGuide
        [Inject] CargoPool cargoPool; // R2-5
        [Inject] APC.Cameras.CameraRig cameraRig; // R14: 게이지 줌아웃 (옛 StorageGauge 안 CameraRig.Instance)
        [Inject] APC.Site.FullMap fullMap; // 전체 맵 프로토타입 씬에만 (R14)
        const float VanishDelay = 1.6f; // 흩어진 상자가 사라지기 시작할 때 (초)
        const float VanishTime = 0.3f;
        const float SmokeEmitTime = 1.2f;

        static readonly List<Cargo> Dumped = new(); // 메인 스레드 · 재진입 없음

        IOverflowStorage storage;
        Transform pileRoot; // 파레트: 휘청이는 상자 더미 뿌리
        bool isShelf;
        bool warning;

        /// <summary>파레트 휘청을 끈다 — 하차장 구덩이는 쌓인 뒤 움직이지 않음 (2026-12-18 사용자). 넘침 · 터짐 판정은 그대로.</summary>
        public bool NoSway { get; set; }
        Transform[] shakers; // 선반: 상자 뿌리 + 선반 모델 (뿌리는 배치가 옮기므로 안 건드림)
        Vector3[] shakerPositions;
        Vector3[] shakerScales;
        float fullFor;
        float phase;
        // 파레트 휘청: 상자 수가 바뀔 때만 다시 잰다 (500개 더미에서 프레임마다 두 번 돌던 것, 2026-12-10)
        int swayCount = -1;
        float swayTop;
        int swayFirst;

        /// <summary>가득 찬 채 지난 시간 (초).</summary>
        public float FullFor => fullFor;

        /// <summary>터진 뒤 수리 (2026-12-10).</summary>
        public StorageRepair Repair { get; private set; }

        public static StorageOverflow Attach(GameObject go, IOverflowStorage storage, Transform pileRoot, bool isShelf)
        {
            var overflow = go.AddComponent<StorageOverflow>();
            Core.Spawn.Resolver?.Inject(overflow); // R2-5 코드로 붙임 — 주입 직접
            overflow.storage = storage;
            overflow.pileRoot = pileRoot != null ? pileRoot : go.transform;
            overflow.isShelf = isShelf;
            overflow.phase = Random.value * 10f; // 여러 더미가 같이 흔들리지 않게
            Transform[] models = null;
            Transform body = go.transform; // 수리 연출 중심 (말풍선 · 두드림 · 연기)
            var cleanupOnly = false;
            if (!isShelf)
            {
                // 파레트 (2026-12-10 사용자): 바닥 판 모델(`Box_Interaction`)이 있는 것(하차 · 분류 작업대 · 상차 중간)만 고장 → 수리,
                // 바닥 테두리뿐인 색 라인은 '수습 중...' 뒤 저절로 다시 씀. 하차 · 상차는 보관함이 모듈 전체(Content)라 몸통 = 판 둘레 존
                var board = FindChild(go.transform, "Box_Interaction");
                cleanupOnly = board == null;
                if (board != null) models = new[] { board };
                var zone = go.GetComponentInChildren<StorageZone>(true);
                if (zone != null) body = zone.transform;
            }
            if (isShelf)
            {
                models = go.GetComponent<Shelf>().ShakeTargets; // 선반 모델마다 또는 단계 모델 묶음 (M47-4)
                overflow.shakers = new Transform[models.Length + 1];
                overflow.shakers[0] = overflow.pileRoot;
                models.CopyTo(overflow.shakers, 1);
                overflow.shakerPositions = new Vector3[overflow.shakers.Length];
                overflow.shakerScales = new Vector3[overflow.shakers.Length];
            }
            overflow.Repair = StorageRepair.Attach(go, storage, models, body, cleanupOnly);
            return overflow;
        }

        static Transform FindChild(Transform root, string name)
        {
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
            {
                if (t.name == name) return t;
            }
            return null;
        }

        void OnEnable() { registration.Enable(this); tick.Start(this); }

        void OnDisable()
        {
            registration.Disable(this);
            tick.Stop(this);
            StopWarning();
        }

        /// <summary>디버그 (DebugMenu): 플레이어에게 가장 가까운, 고장 안 난 팔레트(shelf false) · 선반(true).</summary>
        public static StorageOverflow DebugNearest(bool shelf)
        {
            var collectors = Core.DebugServices.Get<Core.Registry<CashCollector>>(); // 디버그 전용 (R3-1)
            if (collectors == null || collectors.Count == 0) return null;
            var from = collectors[0].transform.position;
            StorageOverflow best = null;
            var bestDistance = float.MaxValue;
            foreach (var overflow in (System.Collections.Generic.IEnumerable<StorageOverflow>)Core.DebugServices.Get<Core.Registry<StorageOverflow>>() ?? new StorageOverflow[0]) // 옛 Find
            {
                if (overflow.isShelf != shelf || overflow.storage.Capacity <= 0) continue;
                var distance = (overflow.transform.position - from).sqrMagnitude;
                if (distance >= bestDistance) continue;
                best = overflow;
                bestDistance = distance;
            }
            return best;
        }

        /// <summary>디버그: 가득 채움 → 경고 → 5초 뒤 무너짐 / 터짐 (그동안 알바가 빼 가면 다시 처음부터). now면 바로.</summary>
        public void DebugOverfill(bool now)
        {
            // 그 보관함에 원래 오는 상자로: 하차 · 분류 작업대 = 미분류(트럭처럼), 색 라인 = 제 색, 선반 = 제 품목, 상차 = 있는 상자 색(없으면 첫 품목).
            // 예전엔 더미 첫 상자 색을 베껴서 미분류(색 null) 더미면 색 없는 '분류된' 상자가 생겨 알바 PlanForShelves가 null 키로 터졌다 (2026-12-10)
            var shared = storage as SharedStorage;
            var unsorted = shared != null && (shared.Kind == StorageKind.Pallet || shared.Kind == StorageKind.Scan);
            var item = storage is Shelf shelf ? shelf.Item : shared.Item;
            if (item == null && !unsorted)
            {
                var pile = storage.Pile;
                for (var i = 0; i < pile.Count; i++)
                {
                    if (pile[i].Item != null) { item = pile[i].Item; break; }
                }
                if (item == null) item = database.Companies[0].Items[0];
            }
            for (var guard = storage.Capacity; storage.Stored < storage.Capacity && guard > 0; guard--)
            {
                var before = storage.Stored;
                var cargo = cargoPool.Spawn(item, CargoState.Normal, null, transform.position + Vector3.up * 2f);
                if (unsorted) cargo.MarkUnsorted(SharedStorage.PickInboundItem(sharedStorages, outboundBays, warehouse, database, levelProgress.Level.CurrentValue));
                if (storage is Shelf s)
                {
                    cargo.Origin = CargoOrigin.Storage;
                    s.Store(cargo);
                }
                else ((SharedStorage)storage).ReturnFromBelt(cargo);
                if (storage.Stored == before) break; // 다른 곳으로 갔음 (분류 작업대 → 색 라인)
            }
            if (now) Burst();
        }

        void APC.Core.IUpdate.OnUpdate()
        {
            var capacity = storage.Capacity;
            if (capacity <= 0) return; // 고장 중 (용량 0)
            var config = database.Logistics;
            var stored = storage.Stored;
            if (fullMap != null && (!isShelf || fullMap.IsPreview())) // 터짐 · 수리 없이 표시만: 발표 시안 전부 · 새 물류센터의 팔레트 · 분류기 (GDD 7.2 — 선반만 터진다)
            {
                if (fullMap.IsCenter() && storage is SharedStorage { Kind: StorageKind.Pallet }) // 하차 팔레트는 휘청이기만
                {
                    var load = (float)stored / capacity;
                    if (load >= config.OverflowWarnRatio) Warn(Mathf.InverseLerp(config.OverflowWarnRatio, 1f, load));
                    else StopWarning();
                    return; // 수는 말풍선(`UI.LoadTags`)이 보인다
                }
                if (Time.time < nextMark) return;
                nextMark = Time.time + MarkInterval;
                UpdateMark(stored, capacity, config.OverflowWarnRatio);
                return;
            }
            var guiding = tutorial.Guiding; // 안내 중엔 시간 · 확률 판정을 멈춘다 (경고 흔들림은 그대로) — 2026-12-12 사용자
            var limit = storage is Shelf shelf ? shelf.Limit : storage is SharedStorage shared ? shared.Limit : capacity;
            if (limit > capacity)
            {
                RollUpdate(config, stored, capacity, limit, guiding);
                return;
            }
            fullFor = stored < capacity ? 0f : guiding ? fullFor : fullFor + Time.deltaTime;
            if (fullFor >= config.OverflowBurstDelay)
            {
                Burst();
                return;
            }
            var fill = (float)stored / capacity;
            if (fill >= config.OverflowWarnRatio) Warn(Mathf.InverseLerp(config.OverflowWarnRatio, 1f, fill) + fullFor / config.OverflowBurstDelay);
            else StopWarning();
        }

        const float MarkInterval = 0.5f;
        float nextMark;
        Visuals.StorageGauge gauge;

        // 전체 맵 (2026-12-22 사용자): 글자 없이 아이콘 + 게이지. 90%부터 빨강 + 느낌표, 분류기 입구는 자리가 막힌 색을 아이콘에
        void UpdateMark(int stored, int capacity, float warnRatio)
        {
            var shared = storage as SharedStorage;
            if (gauge == null)
            {
                if (storage.CountLabel == null) return;
                var item = shared != null ? shared.Item : ((Shelf)storage).Item;
                gauge = Visuals.StorageGauge.Replace(storage.CountLabel, shared != null ? shared.GaugeIcon : Visuals.StorageGauge.Icon.Box, item != null ? item.TapeColor : Color.white);
            }
            var blocked = shared != null && shared.Kind == StorageKind.Scan ? shared.BlockedItem() : null;
            gauge.Show((float)stored / capacity, blocked != null || stored >= capacity * warnRatio, cameraRig != null && cameraRig.ZoomedOut.CurrentValue, blocked != null ? blocked.TapeColor : null);
        }

        // 선반 · 하차 팔레트 (2026-12-12 사용자): 정량까지는 안 터짐, 정량 × 1.5까지 더 넣을 수 있고 넘은 동안 10초마다 확률(넘친 비율)로 터짐. 정량 이하로 내려가면 시간 처음부터
        void RollUpdate(Data.LogisticsConfig config, int stored, int capacity, int limit, bool guiding)
        {
            if (stored <= capacity)
            {
                fullFor = 0f;
                var fill = (float)stored / capacity;
                if (fill >= config.OverflowWarnRatio) Warn(Mathf.InverseLerp(config.OverflowWarnRatio, 1f, fill) * 0.5f); // 정량 근처 = 살짝만
                else StopWarning();
                return;
            }
            var over = limit > capacity ? Mathf.Clamp01((float)(stored - capacity) / (limit - capacity)) : 1f;
            if (!guiding) fullFor += Time.deltaTime;
            if (fullFor >= config.ShelfBurstRollInterval)
            {
                fullFor = 0f;
                if (Random.value < over)
                {
                    Burst();
                    return;
                }
            }
            Warn(0.5f + over * 1.5f); // 넘칠수록 크게 (2 = 최대)
        }

        /// <param name="strength">0 = 막 90% · 1 = 가득 · 2 = 곧 터짐</param>
        void Warn(float strength)
        {
            if (!warning)
            {
                warning = true;
                swayCount = -1;
                if (isShelf)
                {
                    for (var i = 0; i < shakers.Length; i++)
                    {
                        shakerPositions[i] = shakers[i].localPosition;
                        shakerScales[i] = shakers[i].localScale;
                    }
                }
            }
            if (isShelf) Bulge(strength);
            else if (!NoSway) Sway(strength);
        }

        // 경고 세기 0 ~ 2 → 흔들림 크기 배율: 처음엔 아주 작게, 곧 터질 때 크게 (제곱으로 커짐, 2026-12-10 사용자). 속도는 늘 같음
        static float Ramp(float strength) => Mathf.Clamp01(strength * 0.5f) * Mathf.Clamp01(strength * 0.5f);

        // 선반: 부들부들 떨림(매 프레임 무작위) + 부풀었다 줄었다 (꽉 차서 터지려는 모양) — 사인 흔들림이 아니라 떨림이 맞다 (2026-12-10 사용자). 부풀기 속도 일정, 떨림 · 부풀기 크기만 점점
        void Bulge(float strength)
        {
            if (Time.timeScale <= 0f) return; // 멈춘 동안(배치 화면)은 그대로
            var t = Time.time + phase;
            var ramp = Ramp(strength);
            var amp = 0.003f + 0.04f * ramp; // `임시`
            var offset = new Vector3(Random.Range(-amp, amp), 0f, Random.Range(-amp, amp));
            var pulse = 0.5f + 0.5f * Mathf.Sin(t * 8f);
            var swell = (0.004f + 0.06f * ramp) * pulse; // `임시`
            var scale = new Vector3(1f + swell, 1f + swell * 0.5f, 1f + swell);
            for (var i = 0; i < shakers.Length; i++)
            {
                shakers[i].localPosition = shakerPositions[i] + offset;
                shakers[i].localScale = Vector3.Scale(shakerScales[i], scale);
            }
        }

        // 파레트: 상자마다 겉모습(Visual)만 옆으로 — 높이 비율²만큼, 위일수록 늦게 따라와 휘청 (CarryStack 휘어짐과 같은 방식). 한 번 흔들리는 데 약 3 ~ 4초
        void Sway(float strength)
        {
            var pile = storage.Pile;
            if (swayCount != pile.Count) MeasureSway(pile);
            if (swayTop < 0.01f) return;
            var reach = 0.04f + 0.9f * Ramp(strength); // 맨 위 상자가 움직이는 폭 (m) — 속도 일정, 폭만 점점 `임시`
            var t = (Time.time + phase) * 1.8f;
            for (var i = swayFirst; i < pile.Count; i++)
            {
                var h = Mathf.Clamp01(pile.SlotHeight(i) / swayTop);
                var k = h * h * reach;
                var lag = h * 0.8f;
                pile.SetOffset(i, new Vector3(Mathf.Sin(t - lag) * k, 0f, Mathf.Sin(t * 1.3f - lag) * k * 0.6f));
            }
        }

        // 높이 1/4 아래 상자(움직임 6% 아래)는 제자리로 두고 건너뛴다. 쌓는 순서 = 아래부터라 앞쪽 상자가 아래
        void MeasureSway(CargoPile pile)
        {
            swayCount = pile.Count;
            swayTop = 0f;
            for (var i = 0; i < pile.Count; i++) swayTop = Mathf.Max(swayTop, pile.SlotHeight(i));
            swayFirst = 0;
            while (swayFirst < pile.Count && pile.SlotHeight(swayFirst) < swayTop * 0.25f)
            {
                pile.SetOffset(swayFirst, Vector3.zero);
                swayFirst++;
            }
        }

        void StopWarning()
        {
            if (!warning) return;
            warning = false;
            if (!isShelf)
            {
                var pile = storage.Pile;
                for (var i = 0; i < pile.Count; i++) pile.SetOffset(i, Vector3.zero);
                return;
            }
            for (var i = 0; i < shakers.Length; i++)
            {
                shakers[i].localPosition = shakerPositions[i];
                shakers[i].localScale = shakerScales[i];
            }
        }

        void Burst()
        {
            StopWarning();
            fullFor = 0f;
            Dumped.Clear();
            storage.DumpAll(Dumped);
            Fling(Dumped.ToArray(), isShelf ? transform.position : pileRoot.position, isShelf);
            Dumped.Clear();

            if (isShelf) Explode();
            Repair.Break();
        }

        /// <summary>
        /// 흩어짐 연출 — 상자마다 트윈 3개(점프 · 회전 · 크기) 대신 트윈 하나가 모든 상자를 움직인다 (500개 더미 = 트윈 1,500개였음, 2026-12-10).
        /// 오브젝트가 지워져도 상자는 끝에 풀로 돌아가도록 연결(SetLink)하지 않는다.
        /// </summary>
        static void Fling(Cargo[] boxes, Vector3 center, bool shelf)
        {
            var n = boxes.Length;
            if (n == 0) return;
            var from = new Vector3[n];
            var to = new Vector3[n];
            var jump = new float[n];
            var duration = new float[n];
            var fromRotation = new Quaternion[n];
            var toRotation = new Quaternion[n];
            var fall = Random.insideUnitCircle.normalized;
            var fallDir = new Vector3(fall.x, 0f, fall.y);
            var fallAxis = Vector3.Cross(Vector3.up, fallDir);
            var longest = 0f;
            for (var i = 0; i < n; i++)
            {
                var t = boxes[i].transform;
                t.DOKill();
                t.SetParent(null, true);
                from[i] = t.position;
                fromRotation[i] = t.rotation;
                if (shelf)
                {
                    // 터짐: 사방으로 튕겨 나감
                    var d = Random.insideUnitCircle.normalized * Random.Range(1.5f, 3.5f);
                    to[i] = center + new Vector3(d.x, 0f, d.y);
                    jump[i] = Random.Range(1.5f, 3f);
                    duration[i] = Random.Range(0.6f, 0.9f);
                    toRotation[i] = Random.rotation;
                }
                else
                {
                    // 넘어짐: 높이 있던 상자일수록 쓰러지는 쪽으로 멀리 (더미가 통째로 눕는 모양)
                    var height = Mathf.Max(0f, from[i].y - center.y);
                    var side = Random.insideUnitCircle * 0.4f;
                    to[i] = center + fallDir * (height + Random.Range(0.2f, 0.8f)) + new Vector3(side.x, 0f, side.y);
                    jump[i] = 0.3f;
                    duration[i] = 0.45f + height * 0.03f;
                    toRotation[i] = Quaternion.AngleAxis(90f + Random.Range(-25f, 25f), fallAxis) * fromRotation[i];
                }
                to[i].y = center.y;
                longest = Mathf.Max(longest, duration[i]);
            }

            var total = longest + VanishDelay + VanishTime;
            DOVirtual.Float(0f, total, total, time =>
            {
                for (var i = 0; i < n; i++)
                {
                    var t = boxes[i].transform;
                    var p = Mathf.Clamp01(time / duration[i]);
                    t.position = Vector3.Lerp(from[i], to[i], p) + Vector3.up * (jump[i] * 4f * p * (1f - p));
                    t.rotation = Quaternion.Slerp(fromRotation[i], toRotation[i], p);
                    t.localScale = Vector3.one * (1f - Mathf.Clamp01((time - duration[i] - VanishDelay) / VanishTime));
                }
            }).SetEase(Ease.Linear).OnComplete(() =>
            {
                foreach (var cargo in boxes) cargo.Release();
            });
        }

        void Explode()
        {
            transform.DOKill(true);
            transform.DOPunchScale(Vector3.one * 0.3f, 0.5f, 8, 0.6f).SetLink(gameObject);
            vfx?.Play(database.Logistics.OverflowSmoke, transform.position + Vector3.up, 3f, 25, SmokeEmitTime, showZoomedOut: true); // 큰 사건이라 줌아웃에도 보임 (2026-12-17 사용자). 작업 구름은 초당 22개라 터지는 순간 한 번에 뭉게
        }
    }
}
