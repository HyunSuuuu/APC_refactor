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
    /// 대포 등장 (새 물류센터, GDD 10.1): 센터 확장 건물 옆 대포가 고용한 알바를 한 번 쏜다 — 바로 옆에 내려 배치를 기다린다(직무가 이미 있으면 일터로). 퇴근 · 체력 · 일당은 없다 (N0-3, 옛 규칙은 git `5401c89a`).
    /// 플레이어 탑승(`CannonRide`)과 대방출 · 큰 주문(`MassLaunch` · `BigOrder`)은 코드만 두고 꺼 둔다 — 대방출 임시 알바만 대포로 떠난다.
    /// `FullMapStart`가 `Begin`, `CenterArranger`가 `Follow`를 부른다.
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

        [Header("꺼 둔 기능 (GDD 13.2)")]
        [SerializeField, Tooltip("큰 주문 · 대방출")] bool bigEvents;
        [SerializeField, Tooltip("플레이어가 대포를 탄다")] bool playerRide;

        [Header("대포 조절 (Play 중에 바꿔도 바로 적용)")]
        [SerializeField, Range(3f, 20f), Tooltip("대포 기둥 높이 (m)")] float cannonHeight = 7.8f;
        [SerializeField, Range(0f, 40f), Tooltip("알바가 날아가는 포물선 높이 (m). 플레이어는 1.8배")] float arcHeight = 11f;
        [SerializeField, Range(0.2f, 5f), Tooltip("날아가는 속도 배율. 1 = 1.5초에 도착, 2 = 두 배 빠르게")] float flySpeed = 1f;
        [SerializeField, Range(0.1f, 5f), Tooltip("발사 간격 (초). 작을수록 자주 쏜다")] float shotInterval = 0.6f;

        [Header("등장")]
        [SerializeField, Range(0f, 1f), Tooltip("낙하산으로 내려올 확률. 대방출 때는 2배")] float parachuteChance = 0.1f;
        [SerializeField, Range(0f, 1f), Tooltip("머리부터 처박힐 확률. 대방출 때는 2배")] float crashChance = 0.08f;

        [Header("대방출 (성 1 · 2 · 3단계)")]
        [SerializeField, Tooltip("게이지가 가득 차는 출고 상자 수")] int[] releaseBoxes = { 60, 200, 500 };
        [SerializeField, Tooltip("한 번에 쏘는 임시 알바 수")] int[] releaseCrew = { 10, 20, 30 };
        [SerializeField, Min(1f), Tooltip("임시 알바가 일하는 시간 (초)")] float releaseSeconds = 40f;

        [Header("한마디")]
        [SerializeField, Range(0f, 1f), Tooltip("내린 알바 · 떠나는 임시 알바가 말할 확률")] float talkChance = 0.5f;
        [SerializeField] string[] arriveLines = { "첫 출근입니다!", "지하철보다 빠르네요", "안전벨트는 없나요?", "잘 부탁드려요 사장님" };
        [SerializeField] string[] crashLines = { "이거 산재죠?", "흙 맛 봤습니다" };
        [SerializeField] string[] firedLines = { "저도 사장님 해고할래요", "추천서는 써 주시나요?" };
        [SerializeField] string[] tempLines = { "이게 단기 알바구나", "인생에서 가장 긴 40초" };

        internal const float BurstGap = 0.15f; // 대방출 발사 간격
        const float AimSeconds = 8f;       // 구역을 안 고르면 아무 데나 쏜다 `임시`
        const float OutsideDistance = 16f; // 담장 너머 이만큼 (m) `임시`
        internal const float LandRadius = 4.6f; // 건물 가운데에서 내리는 자리까지

        [VContainer.Inject] SiteGrid siteGrid;
        [VContainer.Inject] SiteExpansion siteExpansion;
        [VContainer.Inject] GameManager gameManager;
        [VContainer.Inject] GameDatabase database;
        [VContainer.Inject] StaffService staff;
        [VContainer.Inject] Registry<PlacedObject> placedObjects;
        [VContainer.Inject] RailNetwork network;
        [VContainer.Inject] Vfx.VfxPool vfx;
        [VContainer.Inject] Cameras.CameraRig rig;
        SpeechBubble.Showing talking; // 한마디 (R15: 원본 정적 목록)

        readonly Queue<StaffWorker> leaving = new(); // 대포 안에서 떠날 차례를 기다리는 임시 알바
        readonly List<RectTransform> tags = new();
        readonly List<(Transform part, float y, float scale)> parts = new(); // 프리팹에서의 높이
        Vector3?[] spots; // 구역 자리. 건물이 아직 없으면 null
        Transform root, tower, barrel, muzzle;
        CenterSizeConfig sizes; // 새 물류센터에만
        Vector3 castle;
        CannonRide ride;    // playerRide가 꺼져 있으면 null
        MassLaunch release; // bigEvents가 꺼져 있으면 null
        Canvas canvas;
        float nextShot, aimUntil;
        bool lastWasArrival;

        public bool Running => root != null;
        public int Leaving => leaving.Count;

        /// <summary>도형으로 만드는 소품이 함께 쓰는 단색 장난감 재질 (`TintedMaterials`로 칠함).</summary>
        internal Material Paint => cannon.GetComponentInChildren<Renderer>(true).sharedMaterial;
        public Zone[] Zones => zones;
        public Vector3 Muzzle => muzzle.position;
        public Vector3 Foot => tower.position;

        /// <summary>배치 안 한 알바가 내리고 기다리는 곳: 대포 앞, 센터 확장 건물 반대쪽.</summary>
        internal Vector3 WaitPoint => Foot + (Foot - castle).normalized * 3f;
        internal float ArcHeight => arcHeight;
        internal float FlySpeed => flySpeed;
        internal int ReleaseNeed => ByStage(releaseBoxes);
        internal int ReleaseCrew => ByStage(releaseCrew);
        internal float ReleaseSeconds => releaseSeconds;
        public MassLaunch Release => release;

        /// <summary>큰 주문 (대포를 세울 때 생긴다, 원본 정적 BigOrder.Instance). 세우기 전 · bigEvents가 꺼짐 = null.</summary>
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
            sizes = database.Center != null ? database.Center.Sizes : null;
            if (sizes != null) sizes.EditorValuesChanged += FitHeight;
            FitHeight();
            spots = new Vector3?[zones.Length];
            BuildCanvas();
            Follow();
            if (playerRide)
            {
                ride = new GameObject("PlayerRide").AddComponent<CannonRide>();
                ride.transform.SetParent(root, false);
                Spawn.Inject(ride.gameObject);
                ride.Setup(this, canvas.transform);
            }
            if (bigEvents)
            {
                release = root.gameObject.AddComponent<MassLaunch>();
                BigOrder = root.gameObject.AddComponent<Orders.BigOrder>();
                Spawn.Inject(root.gameObject);
                release.Setup(this, canvas.transform);
            }
            nextShot = Time.time + 1.5f; // 길찾기를 다시 구운 뒤
        }

        /// <summary>성이 자라 배치가 바뀌었다: 성 옆으로 옮기고 구역 자리를 다시 찾는다.</summary>
        public void Follow()
        {
            if (!Running) return;
            System.Array.Clear(spots, 0, spots.Length);
            foreach (var placed in placedObjects)
            {
                if (placed.Id == CenterMap.Castle) castle = placed.transform.position;
                for (var i = 0; i < zones.Length; i++) if (placed.Id == zones[i].id) spots[i] = placed.transform.position;
            }
            tower.position = castle + cannonOffset;
        }

        void OnDestroy()
        {
            if (sizes != null) sizes.EditorValuesChanged -= FitHeight;
        }

        /// <summary>전체 크기 · 기둥 높이 배율(`CenterSizeConfig`)을 건다. 기둥만 늘이고 띠는 비율대로, 갑판 · 포신은 기둥 꼭대기에 얹는다.</summary>
        void FitHeight()
        {
            const float pillar = 5.2f; // 프리팹 기둥 높이 (로컬)
            FindDeep(tower, "Art").localScale = Vector3.one * (sizes != null ? sizes.Cannon : 1f); // 충돌 상자는 뿌리에 있어 그대로
            var now = cannonHeight * (sizes != null ? sizes.CannonPillar : 1f) / tower.localScale.y;
            foreach (var (part, y, scale) in parts)
            {
                part.gameObject.SetActive(y >= pillar || now > 0f); // 기둥 높이 0 = 기둥 · 띠 없이 포신만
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
            Shoot(blocked);
            if (!DOTween.IsTweening(barrel)) barrel.localScale = Vector3.one * (release != null && release.Ready ? 1.12f + 0.08f * Mathf.Sin(Time.time * 9f) : 1f); // 가득 차면 씰룩
        }

        void LateUpdate()
        {
            if (Running && canvas.enabled) PlaceLabels();
        }

        /// <param name="blocked">창 · 사장실이 떠 있다. 고용한 알바는 그동안에도 온다 (2026-12-28 사용자).</param>
        void Shoot(bool blocked)
        {
            if (blocked && (ride != null || release != null)) return;
            if (ride != null && ride.Inside)
            {
                if (Time.time >= aimUntil) FireAt(RandomZone());
                return;
            }
            if (Time.time < nextShot || release != null && release.Firing) return;
            // 오는 사람 · 떠나는 임시 알바를 번갈아 — 한쪽 줄만 길어지지 않게
            var arrival = lastWasArrival && leaving.Count > 0 ? null : NextArrival();
            if (arrival != null) FireIn(arrival);
            else if (leaving.Count > 0) FireOut(leaving.Dequeue());
            else return;
            lastWasArrival = arrival != null;
            nextShot = Time.time + (lastWasArrival ? shotInterval : BurstGap);
        }

        // ── 등장 · 임시 알바 떠나기 ───────────────────────────

        /// <summary>고용했는데 아직 안 온 알바 (먼저 고용한 순서).</summary>
        StaffWorker NextArrival()
        {
            foreach (var worker in staff.Workers)
                if (worker != null && !worker.gameObject.activeSelf) return worker;
            return null;
        }

        internal void FireIn(StaffWorker worker)
        {
            var goal = LandingFor(worker);
            Aim(goal);
            worker.Commute.Launch(Muzzle);
            var odds = Random.value / (worker.Commute.Temp ? 2f : 1f);
            var how = odds < parachuteChance ? Landing.Parachute : odds < parachuteChance + crashChance ? Landing.Crash : Landing.Normal;
            Launch(worker, goal, () =>
            {
                Smoke(goal + Vector3.up * 0.3f, 1f);
                worker.Commute.Land(goal);
                if (!worker.Commute.Temp) Say(worker, how == Landing.Crash ? crashLines : arriveLines);
            }, how);
        }

        /// <summary>걸어온 임시 알바가 대포에 올라탄다.</summary>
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
            Say(worker, tempLines);
        }

        /// <summary>해고돼 걸어 나가는 알바의 한마디.</summary>
        internal void SayGoodbye(StaffWorker worker) => Say(worker, firedLines);

        void Say(StaffWorker worker, string[] lines)
        {
            if (lines.Length == 0 || Random.value >= talkChance) return;
            SpeechBubble.Say(talking ??= new SpeechBubble.Showing(rig, database.Logistics), worker.transform, lines[Random.Range(0, lines.Length)], root);
        }

        /// <summary>트럭이 떠났다 (`OutboundBay`): 대방출 게이지.</summary>
        internal void Shipped(Orders.Order order) => release?.Charge(order.LoadedCount, order.Big && order.IsFulfilled);

        void Launch(StaffWorker worker, Vector3 goal, System.Action then, Landing how = Landing.Normal)
            => StaffFlight.Of(worker).Fly(goal, arcHeight, 1.5f / flySpeed, 2f, database.Staff.GetRoleColor(worker.Role), then, how);

        /// <summary>직무의 일터: 하차 = 하차장, 보관 = 맡은 구역(분류기 · 창고 · 그쪽 적재함, 분류기가 없으면 선반), 상차 = 적재함.</summary>
        Vector3 LandingFor(StaffWorker worker)
        {
            var spread = Random.insideUnitCircle * 1.5f;
            var beside = WaitPoint + new Vector3(spread.x, 0f, spread.y);
            if (worker.Role == StaffRole.Idle) return ShowWalker.Ground(siteGrid, beside);
            var zone = worker.WorkZone;
            var id = zone switch
            {
                WorkZone.Middle or WorkZone.Lower => "Shelf",
                _ => worker.Role switch { StaffRole.Unload => "Unload", StaffRole.Scan or StaffRole.Sort when placedObjects.CountPlaced(CenterMap.Sorter) > 0 => CenterMap.Sorter,
                    StaffRole.Repair or StaffRole.Wrap when worker.Post != null => worker.Post.Id, _ => "Shelf" },
            };
            var at = castle;
            var seen = 0;
            foreach (var placed in placedObjects) // 같은 것이 여럿이면 고르게 하나
                if (placed.Id.StartsWith(id) && (zone is not (WorkZone.Middle or WorkZone.Lower) || network.DistrictAt(placed.transform.position, true) == (int)zone) && Random.Range(0, ++seen) == 0) at = placed.transform.position;
            if (seen == 0) return ShowWalker.Ground(siteGrid, beside); // 일터를 아직 안 놓았다 — 성 안이 아니라 대포 앞에
            var inward = (castle - at).normalized * LandRadius; // 벽 밖에 떨어지지 않게 성 쪽으로
            return ShowWalker.Ground(siteGrid, at + inward + new Vector3(spread.x, 0f, spread.y));
        }

        /// <summary>가장 가까운 담장 너머.</summary>
        Vector3 Outside()
        {
            siteGrid.TryGetOpenRect(out var land);
            return OutsideOf(land, Foot);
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
            if (release != null) release.PlaceButton(ride != null && ride.Riding);
            if (ride == null) return;
            ride.PlaceButton(release != null && release.Firing);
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
