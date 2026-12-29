using System.Collections.Generic;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 트럭 문 · 바퀴 (M36-2 B1): 모델 안에서 이름으로 문(`Left_Door` · `Right_Door` — 뒷문 또는 Prop_2 지붕 뚜껑, M47-5)과 바퀴(`Wheel`)를 찾아 코드로 돌린다.
    /// 색 트럭 15개는 부품 이름 번호가 금색 `*_Truck_Door_Wheel` 클립과 달라 클립을 같이 못 쓴다 → 각도만 그 클립 끝 값에서 가져옴.
    /// 바퀴 = 트럭이 앞뒤로 움직인 거리만큼 로컬 x축으로 굴림. 문 = 주차하면 열고 떠날 때 닫음 (Bay가 `SetDoorsOpen`).
    /// 모델 갈아 끼우기(`SetModel`)도 여기 — 하차 트럭(회사 색 × 단계) · 상차 트럭(일반 갈색 × 단계)이 같이 쓴다 (옛 InboundTruck.SetModel).
    /// </summary>
    public sealed class TruckRig : MonoBehaviour, APC.Core.ILateUpdate
    {
        APC.Core.TickSlot tick; // R9-4: Unity Update 대신 Ticker 목록
        [Inject] void BindTicker(APC.Core.Ticker ticker) => tick.Bind(ticker, this);
        [Inject] APC.Data.GameDatabase database; // R2-5
        /// <summary>렌더링 원인 가르기용 (2026-12-04, RenderingTest 씬의 `RenderingProbe`만 바꿈). Normal 외에는 측정 전용.</summary>
        public enum DebugMode { Normal, NoRig, Plain, Hidden }
        public static DebugMode DebugView = DebugMode.Normal;

        [Header("모델 (색 × 트럭 단계, M16-4)")]
        [SerializeField, Tooltip("모델을 갈아 끼울 부모 (자식 모델은 SetModel 때 바뀜)")] Transform modelRoot;
        [SerializeField, Tooltip("갈아 끼운 모델에 입힐 재질 (M_Prop)")] Material modelMaterial;
        [SerializeField, Min(0.1f)] float modelScale = 0.85f;
        [SerializeField, Tooltip("모델 뒷면(짐칸 문)이 놓일 로컬 z — 주차 · 상자 위치 기준. 트럭 원점이 주차 점(ParkPoint)이므로 뒷면 끝 = 주차 점 + 앞 × 이 값 (InboundBay 기즈모)")] float backZ = -2.2f;

        [Header("문 · 바퀴 (M36-2)")]
        [SerializeField, Tooltip("문이 열리는 각도 (수직축, 왼 +, 오른 −). Door_Wheel 클립 끝 = 90~100°")] float doorAngle = 95f;
        [SerializeField, Min(0.01f), Tooltip("문 여닫는 시간 (초)")] float doorDuration = 0.5f;
        [SerializeField, Min(0.05f), Tooltip("바퀴 반지름 (m, 모델 크기 1 기준)")] float wheelRadius = 0.35f;

        /// <summary>문 하나: 닫힌 자리 · 경첩(부모 로컬) · 축 · 여는 방향.</summary>
        struct Door
        {
            public Transform t;
            public Vector3 closedPos, hinge, axis;
            public Quaternion closedRot;
            public float sign;
        }

        readonly List<Door> doors = new();
        readonly List<Transform> wheels = new();
        readonly List<Quaternion> wheelBase = new();

        Transform model;
        Vector3 lastPosition;
        float wheelAngle;
        float door;       // 0 = 닫힘, 1 = 열림
        float doorTarget;

        /// <summary>모델을 바꿨을 때 (InboundTruck.SetModel · 프리팹 기본 모델). 문은 닫힌 채로.</summary>
        public void Bind(GameObject target)
        {
            doors.Clear(); wheels.Clear(); wheelBase.Clear();
            model = target != null ? target.transform : null;
            if (model == null) return;
            foreach (var t in model.GetComponentsInChildren<Transform>(true))
            {
                var n = t.name;
                if (n.Contains("Left_Door") || n.Contains("Right_Door")) doors.Add(MakeDoor(t, n.Contains("Left_Door")));
                else if (n.Contains("Wheel")) { wheels.Add(t); wheelBase.Add(t.localRotation); }
            }
            door = doorTarget = 0f;
            wheelAngle = 0f;
            lastPosition = transform.position;
            ApplyDoors();
        }

        public void SetDoorsOpen(bool open) => doorTarget = open ? 1f : 0f;

        /// <summary>모델 뒷면이 놓이는 로컬 z (주차 끝점 기즈모용).</summary>
        public float BackZ => backZ;

        /// <summary>
        /// 뒷문(Prop_1): 제 피벗에서 세로축, 왼 +, 오른 −. 지붕 뚜껑(Prop_2, 납작한 문, M47-5): 바깥 모서리가 경첩, 트럭 길이축으로 위로 젖힘 —
        /// Level2는 두 문 이름이 다 `Right_Door`이고 피벗이 판 가운데라 이름 · 피벗 대신 모양 · 위치로 정한다. 크기 0인 트럭이어도 되게 로컬 TRS로 계산.
        /// </summary>
        Door MakeDoor(Transform t, bool left)
        {
            var door = new Door { t = t, closedPos = t.localPosition, closedRot = t.localRotation, hinge = t.localPosition, axis = Vector3.up, sign = left ? 1f : -1f };
            if (!t.TryGetComponent<MeshFilter>(out var mf) || mf.sharedMesh == null || t.parent == null) return door;
            var parentToModel = Matrix4x4.identity; // 문 부모 → 모델 뿌리
            for (var p = t.parent; p != null && p != model; p = p.parent) parentToModel = Matrix4x4.TRS(p.localPosition, p.localRotation, p.localScale) * parentToModel;
            var toModel = parentToModel * Matrix4x4.TRS(t.localPosition, t.localRotation, t.localScale);
            var mb = mf.sharedMesh.bounds;
            Vector3 min = Vector3.positiveInfinity, max = Vector3.negativeInfinity;
            for (var i = 0; i < 8; i++)
            {
                var c = toModel.MultiplyPoint3x4(mb.center + Vector3.Scale(mb.extents, new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1)));
                min = Vector3.Min(min, c);
                max = Vector3.Max(max, c);
            }
            var size = max - min;
            if (size.y > 0.3f * Mathf.Max(size.x, size.z)) return door; // 세로 문
            var center = (min + max) * 0.5f;
            var outer = center.x >= 0f ? max.x : min.x;
            var modelToParent = parentToModel.inverse;
            door.hinge = modelToParent.MultiplyPoint3x4(new Vector3(outer, center.y, center.z));
            door.axis = modelToParent.MultiplyVector(Vector3.forward).normalized;
            door.sign = center.x >= 0f ? -1f : 1f; // 안쪽 모서리가 위로
            return door;
        }

        /// <summary>문이 다 열렸다 (Bay가 기다렸다가 하차 · 상차를 시작).</summary>
        public bool DoorsOpen => doorTarget >= 1f && door >= 1f;

        /// <summary>문이 다 닫혔다 (Bay가 기다렸다가 출발).</summary>
        public bool DoorsClosed => doorTarget <= 0f && door <= 0f;

        /// <summary>
        /// 모델을 갈아 끼운다: 크기 `modelScale`, 뒷면(로컬 −z 끝)을 `backZ`에 맞춤 → 모델 길이가 달라도 주차 · 상자 위치는 그대로.
        /// 트럭이 크기 1일 때(생성 직후) 불러야 한다 — 줄 · 주차 연출로 크기 0이 되기 전.
        /// </summary>
        public void SetModel(GameObject prefab)
        {
            if (prefab == null || modelRoot == null) return;
            if (DebugView == DebugMode.Plain) prefab = PlainTemplate();
            // 풀 트럭: 한 번 만든 모델은 지우지 않고 켜고 끈다 (매 운행 Destroy · Instantiate가 GC · 끊김)
            if (models.Count == 0)
            {
                for (var i = modelRoot.childCount - 1; i >= 0; i--) Destroy(modelRoot.GetChild(i).gameObject); // 프리팹에 들어 있던 기본 모델
            }
            Resize();
            if (activeModel != null) activeModel.SetActive(false);
            if (!models.TryGetValue(prefab, out activeModel))
            {
                activeModel = CreateModel(prefab);
                models[prefab] = activeModel;
            }
            activeModel.SetActive(true);
            Bind(activeModel);
            if (footprints.TryGetValue(activeModel, out var foot))
                Visuals.BlobShadow.Attach(gameObject, "BlobShadow", foot.size * BlobScale, new Vector3(foot.center.x, 0f, foot.center.y));
        }

        const float BlobScale = 1.1f; // 차체보다 살짝 넓게 `임시`
        readonly Dictionary<GameObject, (Vector2 size, Vector2 center, float top)> footprints = new(); // 모델 → 트럭 로컬 바닥 크기 · 중심 · 지붕 높이

        /// <summary>모델 지붕 가운데 (월드) — 적재량 말풍선이 붙는다.</summary>
        public Vector3 Top => activeModel != null && footprints.TryGetValue(activeModel, out var foot) ? transform.TransformPoint(foot.center.x, foot.top, foot.center.y) : transform.position;

        static GameObject plainTemplate;

        /// <summary>깡통 트럭 (DebugMode.Plain): 큐브 렌더러 1개 · Animator · 문 · 바퀴 없음. 꺼 둔 템플릿을 모든 트럭이 복제.</summary>
        static GameObject PlainTemplate()
        {
            if (plainTemplate != null) return plainTemplate;
            plainTemplate = new GameObject("PlainTruckTemplate");
            plainTemplate.SetActive(false);
            var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
            box.transform.SetParent(plainTemplate.transform, false);
            box.transform.localPosition = new Vector3(0f, 1.5f, 0f);
            box.transform.localScale = new Vector3(2.5f, 3f, 7f); // shortcut: 큰 트럭 크기 어림 — 픽셀 양만 조금 다름, 측정용이라 그대로
            return plainTemplate;
        }

        readonly Dictionary<GameObject, GameObject> models = new(); // 모델 프리팹 → 이 트럭에 만든 모델
        GameObject activeModel;

        GameObject CreateModel(GameObject prefab)
        {
            var created = Core.Spawn.Instantiate(prefab, modelRoot);
            created.SetActive(true); // 깡통 템플릿은 꺼진 채 복제됨 → 켜야 아래 렌더러 검색에 잡힘 (fbx 모델은 이미 켜져 있어 그대로)
            var t = created.transform;
            t.localRotation = prefab.transform.localRotation;
            foreach (var r in created.GetComponentsInChildren<Renderer>())
                Visuals.PropPalette.Apply(r, modelMaterial, database.Logistics.LegacyPropMaterial); // 옛 모델이면 옛 팔레트 (M22)
            foreach (var c in created.GetComponentsInChildren<Collider>()) Destroy(c);
            if (DebugView == DebugMode.NoRig) foreach (var a in created.GetComponentsInChildren<Animator>(true)) Destroy(a);
            if (DebugView == DebugMode.Hidden) foreach (var r in created.GetComponentsInChildren<Renderer>(true)) r.forceRenderingOff = true;
            Fit(created);
            return created;
        }

        /// <summary>모델 크기 = `modelScale` × 새 물류센터 배율. 뒷면 · 바닥 그림자를 다시 맞춘다.</summary>
        void Fit(GameObject created)
        {
            var keepScale = transform.localScale;
            transform.localScale = Vector3.one; // 풀에서 크기 0으로 돌아온 트럭이어도 뒷면을 잴 수 있게
            var shown = created.activeSelf;
            created.SetActive(true); // 꺼진 모델은 크기를 못 잰다
            var t = created.transform;
            t.localScale = Vector3.one * (modelScale * size);
            t.localPosition = Vector3.zero;
            var minZ = float.MaxValue;
            foreach (var r in created.GetComponentsInChildren<Renderer>())
            {
                var b = r.bounds;
                foreach (var x in new[] { b.min.x, b.max.x })
                foreach (var z in new[] { b.min.z, b.max.z })
                    minZ = Mathf.Min(minZ, modelRoot.InverseTransformPoint(new Vector3(x, b.center.y, z)).z);
            }
            t.localPosition = new Vector3(0f, 0f, backZ - minZ);
            // 블롭 그림자(저사양) 크기
            Vector2 min = new(float.MaxValue, float.MaxValue), max = new(float.MinValue, float.MinValue);
            var top = 0f;
            foreach (var r in created.GetComponentsInChildren<Renderer>())
            {
                var b = r.bounds;
                top = Mathf.Max(top, transform.InverseTransformPoint(b.max).y);
                foreach (var x in new[] { b.min.x, b.max.x })
                foreach (var z in new[] { b.min.z, b.max.z })
                {
                    var p = transform.InverseTransformPoint(new Vector3(x, b.center.y, z));
                    min = Vector2.Min(min, new Vector2(p.x, p.z));
                    max = Vector2.Max(max, new Vector2(p.x, p.z));
                }
            }
            if (min.x <= max.x) footprints[created] = (max - min, (min + max) * 0.5f, top);
            created.SetActive(shown);
            transform.localScale = keepScale;
        }

        float size = 1f; // 지금 모델들에 건 새 물류센터 배율
        Data.CenterSizeConfig Sizes => database != null && database.Center != null ? database.Center.Sizes : null;

        void Resize()
        {
            var sizes = Sizes;
            if (sizes == null) return;
            var now = TryGetComponent<InboundTruck>(out _) ? sizes.UnloadTruck : sizes.LoadTruck;
            if (now == size) return;
            size = now;
            foreach (var made in models.Values) Fit(made);
        }

        void OnEnable()
        {
            lastPosition = transform.position;
            tick.Start(this);
            if (Sizes is { } sizes) sizes.EditorValuesChanged += Resize;
        }

        void OnDisable()
        {
            tick.Stop(this);
            if (Sizes is { } sizes) sizes.EditorValuesChanged -= Resize;
        }

        void APC.Core.ILateUpdate.OnLateUpdate()
        {
            if (model == null) return;
            if (DebugView == DebugMode.NoRig)
            {
                if (door != doorTarget) { door = doorTarget; ApplyDoors(); } // 문은 한 번에, 바퀴는 안 돌림
                return;
            }
            if (wheels.Count > 0)
            {
                var delta = transform.position - lastPosition;
                var scale = Mathf.Max(0.01f, model.lossyScale.z);
                if (delta.sqrMagnitude < 4f) // 2m 넘게 뛴 프레임 = 풀 · 줄 자리로 순간이동 → 굴리지 않음
                    wheelAngle = Mathf.Repeat(wheelAngle + Vector3.Dot(delta, model.forward) / (wheelRadius * scale) * Mathf.Rad2Deg, 360f);
                var spin = Quaternion.AngleAxis(wheelAngle, Vector3.right);
                for (var i = 0; i < wheels.Count; i++) wheels[i].localRotation = spin * wheelBase[i];
            }
            lastPosition = transform.position;

            // 정확히 비교: MoveTowards는 목표에 딱 닿는다. Approximately면 고정 120fps에서 0.9999997에 멈춰 DoorsOpen(>= 1)이 영영 false → 하차 안 함 (2026-12-14)
            if (door != doorTarget)
            {
                door = Mathf.MoveTowards(door, doorTarget, Time.deltaTime / doorDuration);
                ApplyDoors();
            }
        }

        void ApplyDoors()
        {
            var a = Mathf.SmoothStep(0f, 1f, door) * doorAngle;
            foreach (var d in doors)
            {
                var turn = Quaternion.AngleAxis(a * d.sign, d.axis);
                d.t.localPosition = d.hinge + turn * (d.closedPos - d.hinge);
                d.t.localRotation = turn * d.closedRot;
            }
        }
    }
}
