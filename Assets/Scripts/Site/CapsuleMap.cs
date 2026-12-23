using System;
using DG.Tweening;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 캡슐토이 시험 맵(NewGame 전용, 문서 `Document/Capsule`): 2층 = 맨 위 행(부지 z &gt; <see cref="boundaryZ"/>) · 높이 <see cref="upperHeight"/>.
    /// 1층 ↔ 2층은 엘리베이터로만 — 플레이어는 정거장에 서면 타고, 알바는 StaffNav가 층이 다르면 엘리베이터를 거쳐 걷게 한다.
    /// 씬에 없으면(Game.unity) 모든 게 옛 평면 그대로.
    /// </summary>
    public sealed class CapsuleMap : MonoBehaviour
    {
        public static CapsuleMap Instance { get; private set; }

        [SerializeField, Tooltip("2층 바닥 높이 (m) `임시`")] float upperHeight = 9.94f;
        [SerializeField, Tooltip("이 z보다 북쪽 = 2층 (맨 위 행 남쪽 끝)")] float boundaryZ = -6f;
        [SerializeField] Transform lowerStop;
        [SerializeField] Transform upperStop;
        [SerializeField, Tooltip("위아래로 움직이는 칸 (연출)")] Transform cab;
        [SerializeField, Tooltip("정거장에서 타는 거리 (m)")] float boardRadius = 0.9f;
        [SerializeField, Tooltip("오르내리는 시간 (초) `임시`")] float rideSeconds = 1.6f;
        [SerializeField, Min(1), Tooltip("알바가 한 번에 드는 캡슐 수 (구 모양이라) `임시`")] int staffCapsuleCarry = 2;

        Transform player;
        bool playerRiding;
        bool waitLeave; // 내린 정거장을 벗어나야 다시 탄다

        public float UpperHeight => upperHeight;
        public int StaffCapsuleCarry => staffCapsuleCarry;
        public Vector3 LowerStop => lowerStop.position;
        public Vector3 UpperStop => upperStop.position;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake() => Instance = this;

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        public bool IsUpper(Vector3 world) => world.z > boundaryZ;
        public static bool OnUpper(Vector3 world) => Instance != null && Instance.IsUpper(world);
        public float FloorY(Vector3 world) => IsUpper(world) ? upperHeight : 0f;

        /// <summary>부지 칸이 2층인가 (칸 가운데로 판단).</summary>
        public bool IsUpperCell(Vector2Int cell) => SiteGrid.Instance != null && IsUpper(SiteGrid.Instance.CellCenter(cell));

        /// <summary>이 층의 엘리베이터 정거장.</summary>
        public Vector3 StopOn(bool upper) => upper ? UpperStop : LowerStop;

        /// <summary>body를 정거장 → 칸 → 다른 층 정거장으로 옮긴다 (물리 · 길찾기는 부르는 쪽이 끈다). 끝나면 done.</summary>
        public void Ride(Transform body, bool up, Action done)
        {
            var to = StopOn(up);
            var bottom = new Vector3(cab.position.x, 0f, cab.position.z);
            var top = bottom + Vector3.up * upperHeight;
            var half = rideSeconds * 0.2f;
            body.DOKill();
            var seq = DOTween.Sequence().SetLink(body.gameObject);
            seq.Append(body.DOMove(up ? bottom : top, half).SetEase(Ease.Linear));
            seq.Append(body.DOMove(up ? top : bottom, rideSeconds - half * 2f).SetEase(Ease.InOutSine));
            seq.Join(cab.DOMoveY(up ? upperHeight : 0f, rideSeconds - half * 2f).From(up ? 0f : upperHeight).SetEase(Ease.InOutSine));
            seq.Append(body.DOMove(to, half).SetEase(Ease.Linear));
            seq.OnComplete(() => done?.Invoke());
        }

        void Update()
        {
            if (player == null)
            {
                var mover = FindFirstObjectByType<Characters.PlayerMover>();
                if (mover == null) return;
                player = mover.transform;
            }
            if (playerRiding) return;
            var position = player.position;
            var upper = IsUpper(position);
            var near = Flat(position - StopOn(upper)) <= boardRadius && Mathf.Abs(position.y - FloorY(position)) < 1.5f;
            if (waitLeave)
            {
                if (!near) waitLeave = false;
                return;
            }
            if (near) RidePlayer(!upper);
        }

        void RidePlayer(bool up)
        {
            var mover = player.GetComponent<Characters.PlayerMover>();
            var controller = player.GetComponent<CharacterController>();
            playerRiding = true;
            mover.Frozen = true;
            mover.enabled = false; // 꺼진 CharacterController에 Move를 부르지 않게
            if (controller != null) controller.enabled = false;
            Ride(player, up, () =>
            {
                if (controller != null) controller.enabled = true;
                mover.enabled = true;
                mover.Frozen = false;
                playerRiding = false;
                waitLeave = true;
            });
        }

        static float Flat(Vector3 v) => new Vector2(v.x, v.z).magnitude;

        void OnDrawGizmos()
        {
            Gizmos.color = Color.cyan;
            if (lowerStop != null) Gizmos.DrawWireSphere(lowerStop.position, boardRadius);
            if (upperStop != null) Gizmos.DrawWireSphere(upperStop.position, boardRadius);
        }
    }
}
