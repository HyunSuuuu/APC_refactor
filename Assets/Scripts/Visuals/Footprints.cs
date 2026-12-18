using System.Collections.Generic;
using APC.Cameras;
using APC.Characters;
using APC.Staff;
using UnityEngine;
using VContainer;

namespace APC.Visuals
{
    /// <summary>
    /// 발자국 (2026-12-14, 사용자): 플레이어 · 걷는 알바가 걸음마다 왼발 · 오른발 자국을 찍고 1초 동안 옅어진다. **Game 씬에만** 둔다(TycoonTest는 `TycoonTestBuilder`가 지움).
    /// 화면 안에 있을 때만 찍고, 줌아웃(`CameraRig.ZoomedOut` — 외곽선 · 용량 글자와 같은 기준)이면 아무도 안 찍는다 (LOD).
    /// 파티클 시스템 하나를 모두가 같이 쓴다 (캐릭터마다 붙이면 드로가 사람 수만큼). 수명 · 크기 · 색 · 옅어짐은 같은 오브젝트의 ParticleSystem에서 조정.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class Footprints : MonoBehaviour
    {
        [Inject] APC.Core.Registry<APC.Staff.StaffWorker> staffWorkers; // R3-1
        [Inject] APC.Cameras.CameraRig cameraRig; // R2-5
        const float Lift = 0.15f; // 바닥 타일 윗면(0.117) · 블롭 그림자(0.14) 위

        [SerializeField] PlayerMover player;
        [SerializeField, Min(0.1f), Tooltip("한 걸음 (m) `임시`")] float stride = 0.7f;
        [SerializeField, Min(0f), Tooltip("가운데에서 좌우로 벌린 거리 (m) `임시`")] float side = 0.2f;

        sealed class Step
        {
            public Vector3 last;
            public bool left;
        }

        readonly Dictionary<Transform, Step> steps = new();
        ParticleSystem prints;
        Camera view;

        void Awake() => prints = GetComponent<ParticleSystem>();

        void LateUpdate()
        {
            var rig = cameraRig;
            if (view == null) view = Camera.main;
            if (view == null || (rig != null && rig.ZoomedOut.CurrentValue))
            {
                steps.Clear();
                return;
            }
            if (player != null) Walk(player.transform, true);
            var workers = staffWorkers;
            foreach (var worker in workers) Walk(worker.transform, !worker.Riding && !worker.Dragged);
            if (steps.Count > workers.Count + 1) steps.Clear(); // 퇴근 · 퇴사한 알바 — 남은 사람은 반 걸음만 늦어진다
        }

        void Walk(Transform walker, bool onFoot)
        {
            var position = walker.position;
            if (!steps.TryGetValue(walker, out var step))
            {
                steps.Add(walker, new Step { last = position });
                return;
            }
            var move = position - step.last;
            move.y = 0f;
            var distance = move.magnitude;
            if (onFoot && distance < stride) return;
            step.last = position;
            if (!onFoot || distance > stride * 4f) return; // 순간이동이면 자국 없이 다시 시작

            step.left = !step.left;
            var onScreen = view.WorldToViewportPoint(position); // 걸음마다 한 번만 잰다
            if (onScreen.x < 0f || onScreen.x > 1f || onScreen.y < 0f || onScreen.y > 1f) return;
            var forward = move / distance;
            var right = new Vector3(forward.z, 0f, -forward.x);
            prints.Emit(new ParticleSystem.EmitParams
            {
                position = position + right * (step.left ? -side : side) + Vector3.up * Lift,
                rotation = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg,
            }, 1);
        }
    }
}
