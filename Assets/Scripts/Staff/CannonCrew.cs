using System;
using APC.Characters;
using APC.Logistics;
using APC.Rail;
using APC.Site;
using UnityEngine;
using Mischief = APC.Site.CannonShow.Mischief;
using Random = UnityEngine.Random;

namespace APC.Staff
{
    /// <summary>
    /// 대포로 출근하는 알바 (`CannonShow`): 날아감 → 구역을 돌며 일함 → (가끔 딴짓) → 걸어서 사장실로. 모습은 역원 프리팹을 같이 쓴다.
    /// </summary>
    public sealed class CannonCrew : MonoBehaviour
    {
        enum State { Inside, Hop, Work, Seek, Slack, Return }

        const float Speed = 5f;
        internal const float WorkRadius = 4.6f;    // 구역 가운데에서 일하는 자리까지
        const float SlackSeconds = 30f;   // 그냥 두면 이만큼 놀다가 돌아간다 `임시`
        const float SlackChance = 0.8f;   // `임시`

        [VContainer.Inject] TrainService trains;
        [VContainer.Inject] RailTrack track;
        [VContainer.Inject] Warehouse warehouse;
        [VContainer.Inject] SiteGrid grid;
        [VContainer.Inject] Core.GameManager gameManager;
        CannonShow show;
        CharacterAnimator body;
        Transform model;
        TrailRenderer trail; // 날아가는 동안만 구역 색 꼬리 — 멀리서도 뻗는 방향이 보이게
        ShowWalker walker;
        State state;

        // 뛰기 (발사 · 올라타기 · 잡혀가기)
        Vector3 from, to;
        Transform seat;       // 움직이는 곳(기차)으로 뛸 때
        Vector3 seatOffset;
        float height, seconds, time, spin;
        Action landed;

        int target;           // 지금 일하는 구역
        int tasks;
        float busyUntil;
        float until;
        bool atSpot;
        Vector3 spot;

        /// <summary>원래 구역.</summary>
        public int Zone { get; private set; }

        /// <summary>하려는(또는 하는) 딴짓.</summary>
        internal Mischief Plan { get; private set; }

        internal Transform Seat => Plan != Mischief.None ? seat : null;

        public bool Slacking => state == State.Slack;

        internal void Setup(CannonShow owner, int zone)
        {
            show = owner;
            Zone = target = zone;
            body = GetComponent<CharacterAnimator>();
            walker = new ShowWalker(transform, grid, track, trains);
            model = transform.Find("Model");
            var looks = model.GetComponentsInChildren<Animator>(true);
            var pick = Random.Range(0, looks.Length);
            for (var i = 0; i < looks.Length; i++) looks[i].gameObject.SetActive(i == pick);
            transform.Find("Flag").gameObject.SetActive(false);
            trail = AddTrail(gameObject, gameManager.Database.Logistics.BeltOverlayMaterial);
            GoInside();
        }

        internal static TrailRenderer AddTrail(GameObject to, Material material)
        {
            var trail = to.AddComponent<TrailRenderer>();
            trail.sharedMaterial = material;
            trail.time = 0.9f;
            trail.widthCurve = AnimationCurve.Linear(0f, 1.3f, 1f, 0f);
            trail.minVertexDistance = 0.5f;
            trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            trail.emitting = false;
            return trail;
        }

        internal static void StartTrail(TrailRenderer trail, Color color)
        {
            trail.Clear();
            trail.startColor = color;
            trail.endColor = new Color(color.r, color.g, color.b, 0f);
            trail.emitting = true;
        }

        void OnDestroy() => walker?.Release();

        void GoInside()
        {
            state = State.Inside;
            Pose(false, false, false);
            model.gameObject.SetActive(false);
            show.Enter(this);
        }

        /// <summary>대포에서 그 구역으로. big = 딴짓하다 잡힌 알바 (더 높이, 떨어진 구역이 신난다).</summary>
        internal void Launch(int zone, float delay, bool big)
        {
            target = zone;
            tasks = Random.Range(2, 5);
            var ground = walker.Ground(Spot());
            transform.position = show.Muzzle;
            Hop(ground, big ? 20f : 11f, big ? 2f : 1.5f, big ? 3f : 2f, () =>
            {
                show.Smoke(ground + Vector3.up * 0.3f, big ? 2.5f : 1f);
                if (big) show.Excite(target);
                state = State.Work;
                NextSpot();
            });
            time = -delay;
            StartTrail(trail, show.Zones[zone].color);
        }

        /// <summary>딴짓하다 들켰다 — 대포로.</summary>
        internal void Catch()
        {
            EndSlack();
            Hop(show.Muzzle, 9f, 0.9f, 2f, () =>
            {
                state = State.Inside;
                Pose(false, false, false);
                model.gameObject.SetActive(false);
                show.Load(this);
            });
        }

        void Update()
        {
            var deltaTime = Time.deltaTime;
            if (deltaTime <= 0f) return;
            // 큰 발사가 떨어진 구역은 신나서 깡충거리며 일한다
            var excited = state == State.Work && show.Excited(target);
            model.localPosition = excited ? Vector3.up * (Mathf.Abs(Mathf.Sin(Time.time * 9f + Zone)) * 0.5f) : Vector3.zero;
            switch (state)
            {
                case State.Hop: Flying(deltaTime); break;
                case State.Work: Work(excited); break;
                case State.Seek: Seek(); break;
                case State.Slack: Slack(); break;
                case State.Return: Return(); break;
            }
        }

        // ── 일 ───────────────────────────────────────────────

        Vector3 Spot()
        {
            var a = Random.value * Mathf.PI * 2f;
            return show.Zones[target].at + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * WorkRadius;
        }

        void NextSpot()
        {
            spot = Spot();
            atSpot = false;
        }

        void Work(bool excited)
        {
            if (!atSpot)
            {
                if (!walker.Walk(spot, excited ? Speed * 1.7f : Speed)) return;
                atSpot = true;
                busyUntil = Time.time + Random.Range(2f, 4f) * (excited ? 0.5f : 1f);
                Face(show.Zones[target].at);
                body.UsePacking = true;
                return;
            }
            if (Time.time < busyUntil) return;
            body.UsePacking = false;
            if (--tasks > 0)
            {
                NextSpot();
                return;
            }
            var kind = show.Zones[target].mischief;
            Plan = Random.value < SlackChance && show.MaySlackOff(this, kind) ? kind : Mischief.None;
            until = Time.time + 25f;
            state = Plan is Mischief.Roof or Mischief.Nap ? State.Seek : State.Return;
            if (Plan == Mischief.Nap && !FindBed()) GiveUp();
        }

        void Return()
        {
            if (!walker.Walk(show.Chair != null ? show.Chair.position : show.Muzzle, Speed)) return;
            if (Plan != Mischief.Chair)
            {
                Hop(show.Muzzle, 4f, 0.8f, 0f, GoInside); // 대포로 쏙
                return;
            }
            walker.Stop();
            HopOnto(show.Chair, new Vector3(0f, 0.35f, 0f), 1f); // 앉는 높이 `임시`
        }

        // ── 딴짓 ─────────────────────────────────────────────

        /// <summary>올라탈 것을 찾는다: 기차는 지나갈 때까지, 적재함은 옆까지 걸어가서.</summary>
        void Seek()
        {
            if (Time.time > until)
            {
                GiveUp();
                return;
            }
            if (Plan == Mischief.Roof)
            {
                var engine = trains != null ? trains.EngineNear(transform.position, 16f) : null;
                if (engine != null && !show.Taken(engine)) HopOnto(engine, Vector3.up * Top(engine), 1.5f);
                return;
            }
            if (walker.Walk(seat.position, Speed)) HopOnto(seat, Vector3.up * (Top(seat) + 0.25f), 1.5f);
        }

        /// <summary>가장 가까운 적재함.</summary>
        bool FindBed()
        {
            Transform bed = null;
            var best = 30f * 30f;
            foreach (var shelf in warehouse.Shelves)
            {
                var d = (shelf.transform.position - transform.position).sqrMagnitude;
                if (d >= best || show.Taken(shelf.transform)) continue;
                best = d;
                bed = shelf.transform;
            }
            seat = bed;
            return bed != null;
        }

        static float Top(Transform t)
        {
            var top = t.position.y;
            foreach (var r in t.GetComponentsInChildren<MeshRenderer>())
                if (r.enabled && r.GetComponent<TMPro.TMP_Text>() == null) top = Mathf.Max(top, r.bounds.max.y);
            return top - t.position.y;
        }

        void HopOnto(Transform onto, Vector3 offset, float arc)
        {
            Hop(onto.position + offset, arc + 1.5f, 0.7f, 0f, () =>
            {
                state = State.Slack;
                until = Time.time + SlackSeconds;
                seat = onto;
                Pose(Plan == Mischief.Roof, Plan == Mischief.Chair, false);
                show.SlackStarted(this);
            });
            seat = onto;
            seatOffset = offset;
        }

        void Slack()
        {
            if (seat == null || !seat.gameObject.activeInHierarchy || Time.time > until)
            {
                EndSlack();
                Hop(walker.Ground(transform.position), 1.5f, 0.6f, 0f, () => state = State.Return);
                return;
            }
            transform.position = seat.position + seatOffset;
            if (Plan == Mischief.Nap)
            {
                transform.rotation = Quaternion.Euler(-90f, 45f, 0f); // 등을 대고 눕는다
                transform.position -= transform.up * 0.6f;            // 몸 가운데가 적재함 가운데에
            }
            else if (Plan == Mischief.Chair) transform.rotation = Quaternion.Euler(0f, seat.eulerAngles.y + ChairYaw, 0f);
            else
            {
                transform.rotation = seat.rotation;
                transform.position -= seat.forward * 0.6f; // 굴뚝 뒤 운전석 지붕
            }
        }

        const float ChairYaw = 180f; // 의자 모델의 앞

        void EndSlack()
        {
            show.SlackEnded(this);
            Plan = Mischief.None;
            seat = null;
            Pose(false, false, false);
        }

        void GiveUp()
        {
            EndSlack();
            state = State.Return;
        }

        // ── 뛰기 ─────────────────────────────────────────────

        void Hop(Vector3 goal, float arc, float duration, float turns, Action then)
        {
            walker.Stop();
            from = transform.position;
            to = goal;
            seat = null;
            height = arc;
            seconds = duration;
            spin = turns;
            time = 0f;
            landed = then;
            state = State.Hop;
            transform.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
            Face(goal);
            Pose(turns > 0f, false, false);
        }

        void Flying(float deltaTime)
        {
            time += deltaTime;
            var visible = time >= 0f; // 여럿을 차례로 쏠 때 아직 포신 안
            if (model.gameObject.activeSelf != visible) model.gameObject.SetActive(visible);
            if (!visible) return;
            var t = Mathf.Clamp01(time / seconds);
            var goal = seat != null ? seat.position + seatOffset : to;
            transform.position = Vector3.Lerp(from, goal, t) + Vector3.up * (4f * height * t * (1f - t));
            if (spin > 0f) model.localRotation = Quaternion.Euler(360f * spin * t, 0f, 0f);
            if (t < 1f) return;
            model.localRotation = Quaternion.identity;
            Pose(false, false, false);
            trail.emitting = false;
            landed();
        }

        void Pose(bool flail, bool sit, bool pack)
        {
            body.UseHandling = flail;
            body.UseSitting = sit;
            body.UsePacking = pack;
        }

        void Face(Vector3 at)
        {
            var d = at - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(d);
        }
    }
}
