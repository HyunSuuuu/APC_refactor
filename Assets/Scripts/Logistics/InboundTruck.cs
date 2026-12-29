using System.Collections.Generic;
using APC.Data;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>입고 트럭 1대 (GDD 7.1). 실은 화물 목록과 남은 수량 표시만 가진다. 이동은 InboundBay가 한다.</summary>
    public sealed class InboundTruck : MonoBehaviour, IPooledTruck, APC.Core.IUpdate
    {
        APC.Core.TickSlot tick; // R9-4: Unity Update 대신 Ticker 목록
        [Inject] void BindTicker(APC.Core.Ticker ticker) => tick.Bind(ticker, this);
        [Inject] APC.Core.Registry<APC.Logistics.OutboundBay> outboundBays; // R3-1
        [Inject] APC.Core.Registry<APC.Logistics.SharedStorage> sharedStorages; // R3-1
        [Inject] APC.Core.LevelProgress levelProgress; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] Warehouse warehouse; // R2-5
        [Inject] APC.Cameras.CameraRig cameraRig; // R2-5
        [Inject] APC.Site.FullMap fullMap; // 전체 맵 프로토타입 씬에만 (R14)
        [Inject] CargoPool cargoPool; // R2-5
        [Inject] APC.Core.Registry<LandmarkSorter> sorters; // R14: 전체 맵 분류기 (냉동 · 온실 상자 섞기)
        APC.Core.Registration<InboundTruck> registration; // 켜진 동안 Registry<InboundTruck>에 (적재량 말풍선)
        [Inject] void BindRegistry(APC.Core.Registry<InboundTruck> registry) => registration.Bind(registry, this);
        [SerializeField, Tooltip("화물이 튀어나오는 위치 (픽업 존 쪽 옆면)")] Transform cargoExit;
        [SerializeField] TMP_Text countLabel;

        [Header("모델 (색 × 트럭 단계, M16-4) — 갈아 끼우기 · 문 · 바퀴는 TruckRig (M36-2)")]
        [SerializeField] TruckRig rig;
        [SerializeField, Tooltip("황금 트럭 모델 [0] Small · [1] Middle · [2] Big. 있으면 금색 칠하기 대신 이 모델")] GameObject[] goldModels = new GameObject[3];

        readonly List<ItemDefinition> load = new();
        readonly ReactiveProperty<int> remaining = new(0);

        /// <summary>색 트럭이면 그 색. 일반 트럭(분류 전 상자, GDD 6.2)이면 null — Game 하차 트럭은 모두 일반.</summary>
        public CompanyDefinition Company { get; private set; }
        public bool HasCargo => load.Count > 0;
        public ReadOnlyReactiveProperty<int> Remaining => remaining;

        /// <summary>싣고 온 상자 수.</summary>
        public int Capacity { get; private set; }

        /// <summary>적재량 말풍선(`UI.LoadTags`)이 붙는 자리.</summary>
        public Vector3 TagPoint => rig.Top;

        /// <summary>하차 알바가 집으러 오는 중인 수 (GDD 7.5 예약). 같은 화물을 두고 여러 알바가 오지 않게.</summary>
        public int Reserved { get; private set; }

        /// <summary>아직 아무도 예약하지 않은 화물 수.</summary>
        public int Available => Mathf.Max(0, load.Count - Reserved);

        /// <summary>아직 트럭에 남은 그 품목 수 (상차 주문 색 후보 확인용, GDD 7.5).</summary>
        public int CountOf(ItemDefinition item)
        {
            var n = 0;
            foreach (var loaded in load)
            {
                if (loaded == item) n++;
            }
            return n;
        }

        public void Reserve(int count) => Reserved += count;
        public void Unreserve(int count) => Reserved = Mathf.Max(0, Reserved - count);

        void Awake() => remaining.Subscribe(n => countLabel.SetText("{0}", n)).AddTo(this);

        // 전체 맵은 이 글자를 안 쓴다 — 새 물류센터는 `UI.LoadTags` 말풍선 (UI 문서 14)
        void Start()
        {
            if (fullMap != null) countLabel.enabled = false;
            else if (cameraRig != null) cameraRig.HideWhenZoomedOut(countLabel, this); // 줌아웃하면 남은 개수 글자 숨김 (2026-11-30, Start = 풀이 먼저 만들어도 카메라 Awake 뒤)
        }

        void OnEnable() { registration.Enable(this); tick.Start(this); }
        void OnDisable() { registration.Disable(this); tick.Stop(this); }
        void OnDestroy() => remaining.Dispose();

        /// <summary>TruckPool에 돌려줄 때: 실은 화물 · 예약 · 황금 상태를 지운다 (모델은 다음 Load가 바꾼다).</summary>
        public void ResetForPool()
        {
            load.Clear();
            remaining.Value = 0;
            Reserved = 0;
            Company = null;
            Golden = false;
            foreach (var r in goldenRenderers)
            {
                if (r != null) r.SetPropertyBlock(null);
            }
            goldenRenderers.Clear();
            // shortcut: 황금 반짝임은 드물어서 풀링하지 않고 지운다 — 황금 확률이 오르면 켜고 끄기로
            if (goldenSparkle != null) Destroy(goldenSparkle);
            goldenSparkle = null;
            countLabel.transform.DOKill(true);
        }

        /// <summary>황금 트럭 (GDD 7.9): 실은 것은 모두 금덩이. 사람이 꺼내지 않고 TruckPickupZone이 존 바닥에 쏟는다.</summary>
        public bool Golden { get; private set; }

        readonly List<Renderer> goldenRenderers = new();
        MaterialPropertyBlock goldenBlock;
        GameObject goldenSparkle;

        /// <summary>황금 트럭으로 만든다: 몸체 금색(깜빡임) · 반짝임 파티클. 값은 GoldenTruckConfig (도착할 때 읽음, 색은 매 프레임). 점광원은 뺐다 (최적화 2차 4.1 — 셰이더가 빛을 안 받음).</summary>
        public void MakeGolden()
        {
            Golden = true;
            var config = database.GoldenTruck;
            goldenBlock = new MaterialPropertyBlock();
            var goldModel = goldModels != null && truckStep < goldModels.Length ? goldModels[truckStep] : null;
            if (goldModel != null) SetModel(goldModel); // 금 모델이면 칠하지 않는다 (반짝임만)
            else
            {
                foreach (var r in GetComponentsInChildren<Renderer>())
                {
                    if (r is ParticleSystemRenderer || r.GetComponent<TMP_Text>() != null) continue;
                    goldenRenderers.Add(r);
                }
            }
            if (config.UseSparkle) CreateSparkle(config);
            ApplyGolden(config);
        }

        void APC.Core.IUpdate.OnUpdate()
        {
            if (Golden) ApplyGolden(database.GoldenTruck);
        }

        void ApplyGolden(GoldenTruckConfig config)
        {
            var pulse = config.Pulse(Time.time);
            var color = Color.Lerp(config.BodyColor, config.PulseColor, pulse);
            foreach (var r in goldenRenderers)
            {
                if (r == null) continue;
                goldenBlock.Clear();
                goldenBlock.SetColor("_BaseColor", color);
                if (config.SolidColor) goldenBlock.SetTexture("_BaseMap", Texture2D.whiteTexture);
                r.SetPropertyBlock(goldenBlock);
            }
        }

        void CreateSparkle(GoldenTruckConfig config)
        {
            var go = goldenSparkle = new GameObject("GoldenSparkle");
            go.transform.SetParent(transform, false);
            go.transform.localPosition = config.SparkleCenter;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true;
            main.startLifetime = config.SparkleLifetime;
            main.startSize = new ParticleSystem.MinMaxCurve(config.SparkleSize * 0.5f, config.SparkleSize);
            main.startSpeed = 0f;
            main.startColor = config.SparkleColor;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 500;
            var emission = ps.emission;
            emission.rateOverTime = config.SparkleRate;
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = config.SparkleArea;
            var velocity = ps.velocityOverLifetime;
            velocity.enabled = true;
            velocity.space = ParticleSystemSimulationSpace.World;
            velocity.x = new ParticleSystem.MinMaxCurve(0f, 0f);
            velocity.y = new ParticleSystem.MinMaxCurve(config.SparkleRise, config.SparkleRise);
            velocity.z = new ParticleSystem.MinMaxCurve(0f, 0f);
            var size = ps.sizeOverLifetime; // 커졌다 작아지며 반짝
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.3f, 1f), new Keyframe(1f, 0f)));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = config.SparkleMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
        }

        int truckStep;

        public void Load(CompanyDefinition company, IEnumerable<ItemDefinition> items)
        {
            Company = company;
            load.Clear();
            load.AddRange(items);
            remaining.Value = Capacity = load.Count;
            truckStep = 0; // 하차 트럭 단계 없음 (M46-4 — TruckStep은 상차 트럭)
            SetModel(database.Logistics.GetNormalTruckModel(0)); // 하차 트럭 = 흰색 (M47-5, 옛: 회사 색)
        }

        /// <summary>일반 트럭 (GDD 6.2 · 7.2a): 색 없는 미분류 상자 count개, 모델 = 흰색 하차 트럭 (M47-5, 옛 M36-2: 회사 트럭 색 중 무작위).</summary>
        public void LoadNormal(int count)
        {
            Company = null;
            load.Clear();
            for (var i = 0; i < count; i++) load.Add(null);
            remaining.Value = Capacity = load.Count;
            truckStep = 0;
            SetModel(database.Logistics.GetNormalTruckModel(0));
        }

        void SetModel(GameObject prefab) => rig.SetModel(prefab);

        /// <summary>내린 상자 수 (누적, 상자 총수 점검용 `CastleFlowProbe`). 골든 트럭은 뺀다.</summary>
        public static int TakenCount { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => TakenCount = 0;

        /// <summary>화물 1개를 꺼내 옆면에 만든다. 받는 쪽(운반 스택)이 날려 보낸다.</summary>
        public Cargo TakeCargo()
        {
            if (!HasCargo) return null;

            var item = load[^1];
            load.RemoveAt(load.Count - 1);
            remaining.Value = load.Count;

            countLabel.transform.DOKill(true);
            countLabel.transform.DOPunchScale(Vector3.one * 0.25f, 0.2f, 6, 0.5f);

            // 일반 트럭 = 분류 전 상자 — 색은 하차 때 정한다 (M45-2 — 옛: 스캔할 때, GDD 7.3)
            var cargo = cargoPool.Spawn(item, Golden ? CargoState.Gold : CargoState.Normal, null, cargoExit.position);
            cargo.Origin = CargoOrigin.Truck;
            if (!Golden) TakenCount++;
            if (Company == null && !Golden) cargo.MarkUnsorted(SharedStorage.PickInboundItem(sharedStorages, outboundBays, warehouse, database, levelProgress.Level.CurrentValue), LandmarkSorter.PickBranch(fullMap, sorters));
            return cargo;
        }
    }
}
