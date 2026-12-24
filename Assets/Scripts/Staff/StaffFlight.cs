using System;
using System.Collections;
using APC.Characters;
using APC.Site;
using DG.Tweening;
using UnityEngine;

namespace APC.Staff
{
    /// <summary>출근 착지 (2026-12-24 사용자): 보통 · 낙하산 · 머리부터 처박힘.</summary>
    public enum Landing { Normal, Parachute, Crash }

    /// <summary>대포로 출퇴근하는 알바의 포물선 (`CannonShow`). 나는 동안 `StaffCommute.Flying`이 판단 · 길찾기를 멈춘다.</summary>
    public sealed class StaffFlight : MonoBehaviour
    {
        CharacterAnimator body;
        CannonShow show; // 연기 · 대포 칠 (R15: 원본 정적 CannonShow.Smoke · 재질 찾기)
        TrailRenderer trail; // 직무 색 꼬리 — 멀리서도 뻗는 방향이 보이게
        Vector3 from, to;
        float arc, seconds, time, turns, yaw;
        Action landed;
        Landing landing;

        const float GlideSeconds = 3f, StuckSeconds = 2f;

        public static StaffFlight Of(StaffWorker worker)
        {
            if (worker.TryGetComponent<StaffFlight>(out var flight)) return flight;
            flight = worker.gameObject.AddComponent<StaffFlight>();
            flight.body = worker.GetComponent<CharacterAnimator>();
            flight.show = worker.cannonShow;
            flight.trail = AddTrail(worker.gameObject, worker.database.Logistics.BeltOverlayMaterial);
            return flight;
        }

        /// <param name="color">꼬리 색. null이면 꼬리 없음 (대포에 올라탈 때).</param>
        public void Fly(Vector3 goal, float height, float duration, float spins, Color? color, Action then, Landing how = Landing.Normal)
        {
            from = transform.position;
            to = goal;
            arc = height;
            seconds = duration;
            turns = how == Landing.Crash ? spins + 0.5f : spins; // 반 바퀴 더 돌아 머리부터
            landing = how;
            time = 0f;
            landed = then;
            var d = goal - from;
            yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
            body.UseHandling = spins > 0f;
            trail.Clear();
            if (color != null) StartTrail(trail, color.Value);
        }

        void Update()
        {
            if (landed == null) return;
            time += Time.deltaTime;
            var t = Mathf.Clamp01(time / seconds);
            var at = Vector3.Lerp(from, to, t) + Vector3.up * (4f * arc * t * (1f - t));
            transform.SetPositionAndRotation(at, Quaternion.Euler(t < 1f ? 360f * turns * t : 0f, yaw, 0f));
            if (landing == Landing.Parachute && t >= 0.5f)
            {
                StartCoroutine(Glide(TakeLanded()));
                return;
            }
            if (t < 1f) return;
            if (landing == Landing.Crash)
            {
                StartCoroutine(Stuck(TakeLanded()));
                return;
            }
            TakeLanded()();
        }

        Action TakeLanded()
        {
            var then = landed;
            landed = null; // 먼저 비운다 — then이 다음 비행을 바로 시작할 수 있다
            body.UseHandling = false;
            trail.emitting = false;
            return then;
        }

        /// <summary>가장 높은 곳에서 낙하산을 펴고 흔들리며 내려온다.</summary>
        IEnumerator Glide(Action then)
        {
            var start = transform.position;
            var chute = BuildChute(trail.startColor);
            chute.DOScale(1f, 0.3f).From(0f).SetEase(Ease.OutBack).SetLink(chute.gameObject);
            body.UseHandling = true;
            for (var t = 0f; t < 1f; t += Time.deltaTime / GlideSeconds)
            {
                transform.SetPositionAndRotation(Vector3.Lerp(start, to, t), Quaternion.Euler(0f, yaw, Mathf.Sin(t * GlideSeconds * 3.5f) * 16f * (1f - t)));
                yield return null;
            }
            transform.SetPositionAndRotation(to, Quaternion.Euler(0f, yaw, 0f));
            chute.DOKill();
            chute.DOScale(new Vector3(1.2f, 0f, 1.2f), 0.35f).SetLink(chute.gameObject).OnComplete(() => Destroy(chute.gameObject));
            body.UseHandling = false;
            then();
        }

        Transform BuildChute(Color color)
        {
            var root = new GameObject("Chute").transform;
            root.SetParent(transform, false);
            var paint = show.Paint;
            MachinePart.Shape(PrimitiveType.Sphere, root, new Vector3(0f, 3.6f, 0f), new Vector3(3.2f, 1.5f, 3.2f), Vector3.zero, color, paint);
            MachinePart.Shape(PrimitiveType.Sphere, root, new Vector3(0f, 4.15f, 0f), new Vector3(1.4f, 0.6f, 1.4f), Vector3.zero, Color.white, paint);
            for (var i = 0; i < 4; i++) // 어깨에서 낙하산 가장자리까지 줄
            {
                var rim = Quaternion.Euler(0f, 45f + 90f * i, 0f) * new Vector3(0f, 3.5f, 1.4f);
                var hand = Vector3.up * 1.1f;
                var rope = MachinePart.Shape(PrimitiveType.Cylinder, root, (rim + hand) * 0.5f, new Vector3(0.05f, (rim - hand).magnitude * 0.5f, 0.05f), Vector3.zero, Color.white, paint);
                rope.localRotation = Quaternion.FromToRotation(Vector3.up, rim - hand);
            }
            return root;
        }

        /// <summary>머리부터 꽂혀 버둥거리다 뽑혀 나와 도리도리한다.</summary>
        IEnumerator Stuck(Action then)
        {
            show.Smoke(to + Vector3.up * 0.3f, 2f);
            var stuck = to + Vector3.up * 0.65f; // 머리만 땅속
            for (var t = 0f; t < StuckSeconds; t += Time.deltaTime)
            {
                // 작은 원을 돌면 `CharacterAnimator`가 걷는 자세 = 다리가 버둥거린다
                transform.SetPositionAndRotation(stuck + new Vector3(Mathf.Sin(t * 20f), 0f, Mathf.Cos(t * 20f)) * 0.06f, Quaternion.Euler(180f + Mathf.Sin(t * 17f) * 9f, yaw, Mathf.Sin(t * 13f) * 11f));
                yield return null;
            }
            show.Smoke(to + Vector3.up * 0.3f, 1f);
            body.UseHandling = true;
            for (var t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
            {
                transform.SetPositionAndRotation(Vector3.Lerp(stuck, to, t) + Vector3.up * (6f * t * (1f - t)), Quaternion.Euler(180f * (1f - t), yaw, 0f));
                yield return null;
            }
            body.UseHandling = false;
            for (var t = 0f; t < 1f; t += Time.deltaTime / 0.7f)
            {
                transform.SetPositionAndRotation(to, Quaternion.Euler(0f, yaw + Mathf.Sin(t * Mathf.PI * 6f) * 35f, 0f));
                yield return null;
            }
            then();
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
    }
}
