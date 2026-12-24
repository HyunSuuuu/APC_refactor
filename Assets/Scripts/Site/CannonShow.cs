using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Logistics;
using APC.Rail;
using APC.Staff;
using DG.Tweening;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 대포 출퇴근 (성 맵, 2026-12-23 사용자): 맵 가운데 성 옆 대포가 고용 알바를 일터로 쏘고, 체력이 다한 알바를 맵 밖으로 쏜다.
    /// 정원제: 명단(`StaffService.Workers`)은 그대로이고, 퇴근해 꺼진 알바가 잠시 뒤 일당을 받고 다른 모습으로 다시 온다.
    /// 플레이어도 탄다 (`CannonRide`). `FullMapStart`가 `Begin`, `CastleArranger.Arrange`가 `Follow`를 부른다.
    /// R14 · R15: 원본 정적 Instance · Commutes · Smoke → 씬 스코프 등록 + 인스턴스 (Game 씬 = null). 탑승 · 대방출 · 큰 주문은 만든 뒤 주입한다.
    /// </summary>
    public sealed class CannonShow : MonoBehaviour
    {
        [System.Serializable]
        public struct Zone
        {
            public string name;
            public Color color;
            [Tooltip("놓인 건물의 ObjectCatalog id — 그 자리가 구역. 아직 없는 건물이면 못 고른다")] public string id;
        }

        [SerializeField, Tooltip("플레이어가 고르는 구역")] Zone[] zones;
        [SerializeField, Tooltip("대포: 자식 `Barrel`(돌아가는 포신, +z가 앞) · 그 아래 `Muzzle`(포구)")] GameObject cannon;
        [SerializeField, Tooltip("성 가운데에서 대포까지. 기본 화면에서 성 바로 뒤")] Vector3 cannonOffset = new(-4.2f, 0f, 4.2f);

        [Header("대포 조절 (Play 중에 바꿔도 바로 적용)")]
        [SerializeField, Range(3f, 20f), Tooltip("대포 기둥 높이 (m)")] float cannonHeight = 7.8f;
        [SerializeField, Range(0f, 40f), Tooltip("알바가 날아가는 포물선 높이 (m). 플레이어는 1.8배")] float arcHeight = 11f;
        [SerializeField, Range(0.2f, 5f), Tooltip("날아가는 속도 배율. 1 = 1.5초에 도착, 2 = 두 배 빠르게")] float flySpeed = 1f;
        [SerializeField, Range(0.1f, 5f), Tooltip("발사 간격 (초). 출근 · 퇴근이 함께 쓴다. 작을수록 자주 쏜다")] float shotInterval = 0.6f;

        [Header("출퇴근 (다음 출근부터 적용)")]
        [SerializeField, Tooltip("체력 = 알바가 한 번 출근해서 배달하는 횟수: X = 최소, Y = 최대")] Vector2Int workCount = new(8, 12);
        [SerializeField, Min(0), Tooltip("일당 (₩). 출근할 때 낸다. 첫 출근은 고용금에 들어 있다")] int shiftPay = 8;
        [SerializeField, Min(0f), Tooltip("교대 시간 (초): 퇴근한 뒤 다음 알바가 올 때까지")] float shiftGap = 3f;

        [SerializeField, Range(0f, 1f), Tooltip("출근할 때 낙하산으로 내려올 확률. 대방출 때는 2배")] float parachuteChance = 0.1f;
        [SerializeField, Range(0f, 1f), Tooltip("출근할 때 머리부터 처박힐 확률. 대방출 때는 2배")] float crashChance = 0.08f;

        [Header("대방출 (성 1 · 2 · 3단계)")]
        [SerializeField, Tooltip("게이지가 가득 차는 출고 상자 수")] int[] releaseBoxes = { 60, 200, 500 };
        [SerializeField, Tooltip("한 번에 쏘는 임시 알바 수")] int[] releaseCrew = { 10, 20, 30 };
        [SerializeField, Min(1f), Tooltip("임시 알바가 일하는 시간 (초)")] float releaseSeconds = 40f;

        [Header("퇴근 한마디 ({n} = 그날 나른 상자 수)")]
        [SerializeField, Range(0f, 1f), Tooltip("퇴근하는 알바가 말할 확률")] float talkChance = 0.5f;
        [SerializeField] string[] leaveLines = { "허리가 퇴근했습니다", "오늘 상자 {n}개, 꿈에도 나오겠네", "일당 받았으니 치킨이다!", "사장님 저 갑니다 붙잡지 마세요", "내일의 나야 미안해", "집 가서 택배 뜯어야지", "발이 먼저 퇴근했어요" };
        [SerializeField] string[] shotLines = { "퇴근이다아아아!", "지하철보다 빠르다!", "안전벨트 없나요?", "엄마 나 날아!" };
        [SerializeField] string[] bonkedLines = { "아까 그거 산재죠?", "흙 맛 봤습니다" };
        [SerializeField] string[] coldLines = { "이제 콧물이 녹아요" };
        [SerializeField] string[] tempLines = { "이게 단기 알바구나", "인생에서 가장 긴 40초" };
        [SerializeField] string[] firedLines = { "저도 사장님 해고할래요", "추천서는 써 주시나요?" };

        internal const float BurstGap = 0.15f; // 대방출 발사 간격
        const float AimSeconds = 8f;       // 구역을 안 고르면 아무 데나 쏜다 `임시`
        const float OutsideDistance = 16f; // 담장 너머 이만큼 (m) `임시`
        internal const float LandRadius = 4.6f; // 건물 가운데에서 내리는 자리까지

        [VContainer.Inject] SiteGrid siteGrid;
        [VContainer.Inject] SiteExpansion siteExpansion;
        [VContainer.Inject] GameManager gameManager;
        [VContainer.Inject] Wallet wallet;
        [VContainer.Inject] GameDatabase database;
        [VContainer.Inject] StaffService staff;
        [VContainer.Inject] Registry<PlacedObject> placedObjects;
        [VContainer.Inject] RailNetwork network;
        [VContainer.Inject] Vfx.VfxPool vfx;
        [VContainer.Inject] Cameras.CameraRig rig;
        SpeechBubble.Showing talking; // 퇴근 한마디 (R15: 원본 정적 목록)

        readonly Queue<StaffWorker> leaving = new(); // 대포 안에서 퇴근 차례를 기다린다
        readonly List<RectTransform> tags = new();
        readonly List<(Transform part, float y, float scale)> parts = new(); // 프리팹에서의 높이
        Vector3?[] spots; // 구역 자리. 건물이 아직 없으면 null
        Transform root, tower, barrel, muzzle;
        Vector3 castle;
        CannonRide ride;
        MassLaunch release;
        Canvas canvas;
        float nextShot, aimUntil;
        bool lastWasArrival;

        public bool Running => root != null;
        public int Leaving => leaving.Count;

        /// <summary>도형으로 만드는 소품이 함께 쓰는 단색 장난감 재질 (`TintedMaterials`로 칠함).</summary>
        internal Material Paint => cannon.GetComponentInChildren<Renderer>(true).sharedMaterial;
        public int ShiftPay => shiftPay;
        public Zone[] Zones => zones;
        public Vector3 Muzzle => muzzle.position;
        public Vector3 Foot => tower.position;
        internal float ArcHeight => arcHeight;
        internal float FlySpeed => flySpeed;
        internal float ShiftGap => shiftGap;
        internal int ReleaseNeed => ByStage(releaseBoxes);
        internal int ReleaseCrew => ByStage(releaseCrew);
        internal float ReleaseSeconds => releaseSeconds;
        public MassLaunch Release => release;

        /// <summary>큰 주문 (대포를 세울 때 생긴다, 원본 정적 BigOrder.Instance). 세우기 전 = null.</summary>
        public Orders.BigOrder BigOrder { get; private set; }

        int ByStage(int[] values) => values[Mathf.Clamp(siteExpansion.Stage.CurrentValue - 1, 0, values.Length - 1)];
        internal Vector3 Spot(int zone) => spots[zone] ?? castle;

        // ── 세우기 ───────────────────────────────────────────

        /// <summary>대포를 세운다 (새 게임 시작). 부른 뒤 `SiteGrid.NotifyMoved`로 길찾기를 다시 굽는다.</summary>
        public void Begin()
        {
            if (Running) return;
            root = new GameObject("CannonShow").transform;
            root.SetParent(siteGrid.transform, false); // 길찾기는 Site 아래 충돌체만 장애물로 읽는다
            tower = Spawn.Instantiate(cannon, root).transform;
            barrel = FindDeep(tower, "Barrel");
            muzzle = FindDeep(tower, "Muzzle");
            foreach (Transform part in FindDeep(tower, "Art")) parts.Add((part, part.localPosition.y, part.localScale.y));
            FitHeight();
            spots = new Vector3?[zones.Length];
            BuildCanvas();
            Follow();
            ride = new GameObject("PlayerRide").AddComponent<CannonRide>();
            ride.transform.SetParent(root, false);
            Spawn.Inject(ride.gameObject);
            ride.Setup(this, canvas.transform);
            release = root.gameObject.AddComponent<MassLaunch>();
            BigOrder = root.gameObject.AddComponent<Orders.BigOrder>();
            Spawn.Inject(root.gameObject); // 대방출 · 큰 주문
            release.Setup(this, canvas.transform);
            nextShot = Time.time + 1.5f; // 길찾기를 다시 구운 뒤
        }

        /// <summary>성이 자라 배치가 바뀌었다: 성 옆으로 옮기고 구역 자리를 다시 찾는다.</summary>
        public void Follow()
        {
            if (!Running) return;
            System.Array.Clear(spots, 0, spots.Length);
            foreach (var placed in placedObjects)
            {
                if (placed.Id == CastleStages.Castle) castle = placed.transform.position;
                for (var i = 0; i < zones.Length; i++) if (placed.Id == zones[i].id) spots[i] = placed.transform.position;
            }
            tower.position = castle + cannonOffset;
        }

        /// <summary>기둥만 늘이고 띠는 비율대로, 갑판 · 포신은 기둥 꼭대기에 얹는다.</summary>
        void FitHeight()
        {
            const float pillar = 5.2f; // 프리팹 기둥 높이 (로컬)
            var now = cannonHeight / tower.localScale.y;
            foreach (var (part, y, scale) in parts)
            {
                part.localPosition = new Vector3(part.localPosition.x, y < pillar ? y * now / pillar : y + now - pillar, part.localPosition.z);
                if (part.name == "Tower") part.localScale = new Vector3(part.localScale.x, scale * now / pillar, part.localScale.z);
            }
        }

        void OnValidate()
        {
            if (!Application.isPlaying || !Running) return;
            FitHeight();
            tower.position = castle + cannonOffset;
        }

        static Transform FindDeep(Transform from, string name)
        {
            foreach (var t in from.GetComponentsInChildren<Transform>(true)) if (t.name == name) return t;
            return null;
        }

        // ── 매 프레임 ─────────────────────────────────────────

        void Update()
        {
            if (!Running) return;
            var blocked = gameManager.IsGameplayInputBlocked || Camera.main == null;
            canvas.enabled = !blocked;
            if (!blocked) Shoot();
            if (!DOTween.IsTweening(barrel)) barrel.localScale = Vector3.one * (release.Ready ? 1.12f + 0.08f * Mathf.Sin(Time.time * 9f) : 1f); // 가득 차면 씰룩
        }

        void LateUpdate()
        {
            if (Running && canvas.enabled) PlaceLabels();
        }

        void Shoot()
        {
            if (ride.Inside)
            {
                if (Time.time >= aimUntil) FireAt(RandomZone());
                return;
            }
            if (Time.time < nextShot || release.Firing) return;
            // 출근 · 퇴근을 번갈아 — 한쪽 줄만 길어지지 않게
            var burst = false;
            var arrival = lastWasArrival && leaving.Count > 0 ? null : NextArrival();
            if (arrival != null) FireIn(arrival);
            else if (leaving.Count > 0)
            {
                var worker = leaving.Dequeue();
                burst = worker.Commute.Temp;
                FireOut(worker);
            }
            else return;
            lastWasArrival = arrival != null;
            nextShot = Time.time + (burst ? BurstGap : shotInterval);
        }

        // ── 출근 · 퇴근 ───────────────────────────────────────

        /// <summary>교대 시간이 지난 알바 중 가장 오래 기다린 알바. 일당을 못 내면 돈이 생길 때까지 안 온다 (첫 출근은 고용금에 포함).</summary>
        StaffWorker NextArrival()
        {
            var broke = wallet.Cash.CurrentValue < shiftPay;
            StaffWorker best = null;
            foreach (var worker in staff.Workers)
            {
                if (worker == null || worker.gameObject.activeSelf || worker.Duty.InReserve || Time.time < worker.Commute.ReturnAt || broke && worker.Commute.ShiftOwed) continue;
                if (best == null || worker.Commute.ReturnAt < best.Commute.ReturnAt) best = worker;
            }
            return best;
        }

        internal void FireIn(StaffWorker worker)
        {
            if (worker.Commute.ShiftOwed) wallet.TrySpend(shiftPay);
            var goal = LandingFor(worker);
            Aim(goal);
            worker.Commute.BeginShift(Muzzle, worker.Commute.Temp ? int.MaxValue : Random.Range(Mathf.Max(1, workCount.x), Mathf.Max(1, workCount.x, workCount.y) + 1));
            var odds = Random.value / (worker.Commute.Temp ? 2f : 1f);
            var how = odds < parachuteChance ? Landing.Parachute : odds < parachuteChance + crashChance ? Landing.Crash : Landing.Normal;
            worker.Commute.Bonked = how == Landing.Crash;
            Launch(worker, goal, () =>
            {
                Smoke(goal + Vector3.up * 0.3f, 1f);
                worker.Commute.Land(goal);
            }, how);
        }

        /// <summary>걸어온 알바가 대포에 올라탄다.</summary>
        internal void Board(StaffWorker worker) => StaffFlight.Of(worker).Fly(Muzzle, 4f, 0.8f, 0f, null, () =>
        {
            worker.transform.localScale = Vector3.zero; // 포신 안
            leaving.Enqueue(worker);
        });

        void FireOut(StaffWorker worker)
        {
            var goal = Outside();
            Aim(goal);
            worker.transform.position = Muzzle;
            worker.transform.localScale = Vector3.one;
            Launch(worker, goal, worker.Vanish);
            Talk(worker, true);
        }

        /// <summary>퇴근 한마디. 한 번 출근에 한 번만.</summary>
        internal void Talk(StaffWorker worker, bool shot)
        {
            if (worker.Commute.Spoke || Random.value >= talkChance) return;
            var lines = worker.Commute.Temp ? tempLines : worker.Fired ? firedLines : worker.Commute.Bonked ? bonkedLines
                : shot ? shotLines : worker.WorkZone == WorkZone.Cold ? coldLines : leaveLines;
            if (lines.Length == 0) return;
            worker.Commute.Spoke = SpeechBubble.Say(talking ??= new SpeechBubble.Showing(rig, database.Logistics), worker.transform, lines[Random.Range(0, lines.Length)].Replace("{n}", worker.Commute.Delivered.ToString()), root);
        }

        /// <summary>트럭이 떠났다 (`OutboundBay`): 대방출 게이지.</summary>
        internal void Shipped(Orders.Order order) => release.Charge(order.LoadedCount, order.Big && order.IsFulfilled);

        void Launch(StaffWorker worker, Vector3 goal, System.Action then, Landing how = Landing.Normal)
            => StaffFlight.Of(worker).Fly(goal, arcHeight, 1.5f / flySpeed, 2f, database.Staff.GetRoleColor(worker.Role), then, how);

        /// <summary>직무의 일터: 하차 = 하차장, 보관 = 맡은 구역(분류기 · 창고 · 그쪽 적재함), 상차 = 적재함.</summary>
        Vector3 LandingFor(StaffWorker worker)
        {
            var zone = worker.WorkZone;
            var id = zone switch
            {
                WorkZone.Cold => CastleStages.Cold,
                WorkZone.Warm => CastleStages.Warm,
                WorkZone.Middle or WorkZone.Lower => "Shelf",
                _ => worker.Role switch { StaffRole.Unload => "Unload", StaffRole.Sort => CastleStages.Sorter, _ => "Shelf" },
            };
            var at = castle;
            var seen = 0;
            foreach (var placed in placedObjects) // 같은 것이 여럿이면 고르게 하나
                if (placed.Id.StartsWith(id) && (zone is not (WorkZone.Middle or WorkZone.Lower) || network.DistrictAt(placed.transform.position, true) == (int)zone) && Random.Range(0, ++seen) == 0) at = placed.transform.position;
            var inward = (castle - at).normalized * LandRadius; // 벽 밖에 떨어지지 않게 성 쪽으로
            var spread = Random.insideUnitCircle * 1.5f;
            return ShowWalker.Ground(siteGrid, at + inward + new Vector3(spread.x, 0f, spread.y));
        }

        /// <summary>가장 가까운 담장 너머.</summary>
        Vector3 Outside()
        {
            var cells = CastleStages.Cells(siteExpansion.Stage.CurrentValue);
            return OutsideOf(Rect.MinMaxRect(cells.xMin * 12f - 6f, -(cells.yMax - 2) * 12f - 6f, (cells.xMax - 1) * 12f + 6f, -(cells.yMin - 1) * 12f + 6f), Foot);
        }

        public static Vector3 OutsideOf(Rect land, Vector3 from)
        {
            float west = from.x - land.xMin, east = land.xMax - from.x, south = from.z - land.yMin, north = land.yMax - from.z;
            var near = Mathf.Min(west, east, south, north);
            if (near == east) return new Vector3(land.xMax + OutsideDistance, 0f, from.z);
            if (near == west) return new Vector3(land.xMin - OutsideDistance, 0f, from.z);
            return new Vector3(from.x, 0f, near == north ? land.yMax + OutsideDistance : land.yMin - OutsideDistance);
        }

        void Aim(Vector3 at)
        {
            var d = at - barrel.position;
            d.y = 0f;
            barrel.rotation = Quaternion.LookRotation(d) * Quaternion.Euler(-45f, 0f, 0f);
            barrel.DOKill(true);
            barrel.DOPunchScale(new Vector3(0.25f, 0.25f, -0.3f), 0.35f, 6, 0.5f).SetLink(barrel.gameObject);
        }

        /// <summary>착지 · 발사 연기 (성 맵 소품이 함께 쓴다).</summary>
        public void Smoke(Vector3 at, float scale) =>
            vfx?.Play(database.Logistics.OverflowSmoke, at, scale, 12, 0.15f, showZoomedOut: true);

        // ── 플레이어 ──────────────────────────────────────────

        internal void PlayerLoaded()
        {
            aimUntil = Time.time + AimSeconds;
            for (var i = 0; i < tags.Count; i++) tags[i].gameObject.SetActive(spots[i] != null);
        }

        /// <summary>대포 안의 플레이어를 그 구역으로 쏜다.</summary>
        public void FireAt(int zone)
        {
            if (!ride.Inside) return;
            Aim(Spot(zone));
            ride.Launch(zone);
            nextShot = Time.time + 1.5f;
            foreach (var tag in tags) tag.gameObject.SetActive(false);
            Smoke(Muzzle, 2.5f);
        }

        int RandomZone()
        {
            var pick = 0;
            var seen = 0;
            for (var i = 0; i < spots.Length; i++) if (spots[i] != null && Random.Range(0, ++seen) == 0) pick = i;
            return pick;
        }

        // ── 화면 글자 ─────────────────────────────────────────

        void BuildCanvas()
        {
            canvas = ShowLabel.NewCanvas(root);
            for (var i = 0; i < zones.Length; i++)
            {
                var zone = i;
                var tag = ShowLabel.Create(canvas.transform, zones[i].name, zones[i].color, Color.white, new Vector2(190f, 72f), 36f, () => FireAt(zone));
                tag.gameObject.SetActive(false);
                tags.Add(tag);
            }
        }

        void PlaceLabels()
        {
            ride.PlaceButton(release.Firing);
            release.PlaceButton(ride.Riding);
            if (!ride.Inside) return;
            var camera = Camera.main;
            var unit = ShowLabel.Unit;
            var margin = new Vector2(120f, 240f) * unit; // 위 돈 · 시계, 아래 단추 줄을 피한다
            for (var i = 0; i < tags.Count; i++) // 화면 밖 구역은 가장자리에 붙는다 — 어느 쪽인지 보이게
            {
                var p = (Vector2)camera.WorldToScreenPoint(Spot(i) + Vector3.up * 7f);
                p.x = Mathf.Clamp(p.x, margin.x, Screen.width - margin.x);
                p.y = Mathf.Clamp(p.y, margin.y, Screen.height - margin.y);
                tags[i].position = p;
                tags[i].localScale = Vector3.one * (unit * (1f + Mathf.Sin(Time.unscaledTime * 6f + i) * 0.05f));
            }
        }
    }
}
