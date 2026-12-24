using APC.Cameras;
using APC.Characters;
using APC.Interaction;
using APC.Logistics;
using APC.Staff;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 플레이어 대포 타기 (`CannonShow`, 2026-12-23 사용자): 대포 곁에 가면 [대포 타기] → 포신으로 쏙 → 구역 이름표를 누르면 그리로 날아간다 (안 고르면 아무 데나). 상자를 들고 있으면 못 탄다.
    /// 타는 동안은 이동 · 상자 옮기기를 멈추고, 카메라는 플레이어를 따라간다. 날 때 이 오브젝트가 플레이어를 따라가며 꼬리를 그린다.
    /// R14: 카메라 · 플레이어 · 부지는 주입 (`CannonShow`가 만든 뒤 `Spawn.Inject`).
    /// </summary>
    public sealed class CannonRide : MonoBehaviour
    {
        enum State { Ground, Enter, Inside, Fly }

        const float Reach = 4.5f; // 대포 기둥 가운데에서 `임시`

        [VContainer.Inject] CameraRig rig;
        [VContainer.Inject] PlayerMover playerMover;
        [VContainer.Inject] SiteGrid grid;
        [VContainer.Inject] Data.GameDatabase database;
        [VContainer.Inject] CastleWorks works;
        CannonShow show;
        PlayerMover player;
        CharacterController body;
        Interactor hands;
        CarryStack carried;
        CharacterAnimator pose;
        TrailRenderer trail;
        RectTransform button;
        Vector3 from, to;
        State state;
        float time, seconds, height, yaw;

        /// <summary>포신 안에서 구역을 기다린다.</summary>
        public bool Inside => state == State.Inside;
        public bool Riding => state != State.Ground;

        internal void Setup(CannonShow owner, Transform canvas)
        {
            show = owner;
            player = playerMover;
            body = player.GetComponent<CharacterController>();
            hands = player.GetComponent<Interactor>();
            carried = player.GetComponent<CarryStack>();
            pose = player.GetComponent<CharacterAnimator>();
            trail = StaffFlight.AddTrail(gameObject, database.Logistics.BeltOverlayMaterial);
            button = ShowLabel.Create(canvas, "대포 타기", new Color(0.93f, 0.33f, 0.27f), Color.white, new Vector2(230f, 78f), 36f, Board);
            button.gameObject.SetActive(false);
        }

        bool Carrying => carried.Count.CurrentValue > 0 || works.Held != null;

        /// <summary>대포에 탄다.</summary>
        public void Board()
        {
            if (Riding || Carrying) return;
            if (rig.Mode.CurrentValue == CameraMode.Free || rig.Watching != null) rig.FollowPlayer();
            Hold(true);
            Hop(State.Enter, player.transform.position, show.Muzzle, 4f, 0.8f);
        }

        internal void Launch(int target)
        {
            var away = Random.insideUnitCircle.normalized * CannonShow.LandRadius;
            Hop(State.Fly, show.Muzzle, ShowWalker.Ground(grid, show.Spot(target) + new Vector3(away.x, 0f, away.y)), show.ArcHeight * 1.8f, 2f / show.FlySpeed);
            transform.position = from;
            StaffFlight.StartTrail(trail, show.Zones[target].color);
        }

        void Hop(State next, Vector3 start, Vector3 goal, float arc, float duration)
        {
            state = next;
            from = start;
            to = goal;
            height = arc;
            seconds = duration;
            time = 0f;
            var d = goal - start;
            yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            player.transform.localScale = Vector3.one;
        }

        void Update()
        {
            if (state is State.Enter or State.Fly) Move(Time.deltaTime);
        }

        void Move(float deltaTime)
        {
            time += deltaTime;
            var t = Mathf.Clamp01(time / seconds);
            var at = Vector3.Lerp(from, to, t) + Vector3.up * (4f * height * t * (1f - t));
            player.transform.SetPositionAndRotation(at, Quaternion.Euler(state == State.Fly ? 1080f * t : 0f, yaw, 0f));
            transform.position = at;
            if (t < 1f) return;
            if (state == State.Enter)
            {
                state = State.Inside;
                player.transform.localScale = Vector3.zero;
                show.PlayerLoaded();
                return;
            }
            trail.emitting = false;
            show.Smoke(to + Vector3.up * 0.3f, 2.5f);
            Release();
        }

        void Release()
        {
            state = State.Ground;
            player.transform.localScale = Vector3.one;
            player.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            Hold(false);
        }

        void Hold(bool on)
        {
            if (rig != null) rig.Riding = on;
            pose.UseHandling = on;
            player.enabled = body.enabled = hands.enabled = !on; // 켜 두면 중력 · 벽 막기가 나는 몸을 끌어내린다
        }

        internal void PlaceButton(bool busy)
        {
            var d = player.transform.position - show.Foot;
            var near = !busy && !Riding && !Carrying && new Vector2(d.x, d.z).magnitude < Reach;
            if (button.gameObject.activeSelf != near) button.gameObject.SetActive(near);
            if (!near) return;
            var unit = ShowLabel.Unit;
            button.localScale = Vector3.one * unit;
            button.position = (Vector2)Camera.main.WorldToScreenPoint(player.transform.position + Vector3.up * 2f) + new Vector2(0f, 70f * unit);
        }

        /// <summary>타는 중에 발사대가 꺼지면 대포 옆 바닥에 내려 준다.</summary>
        void OnDestroy()
        {
            if (!Riding || player == null) return;
            if (state != State.Ground) player.transform.position = ShowWalker.Ground(grid, show.Foot + Vector3.back * Reach) + Vector3.up * 0.1f;
            Release();
        }
    }
}
