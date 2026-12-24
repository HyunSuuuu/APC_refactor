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
    /// 걷기 먼지(2026-12-17)도 같은 걸음에 같은 방식 — `walkDust` 프리팹 사본 하나를 자식으로 만들어 걸음마다 발밑에 Emit (먼지 모양은 프리팹에서 조정).
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class Footprints : MonoBehaviour
    {
        [Inject] APC.Core.Registry<APC.Staff.StaffWorker> staffWorkers; // R3-1
        [Inject] APC.Cameras.CameraRig cameraRig; // R2-5
        const float Lift = 0.15f; // 바닥 타일 윗면(0.117) · 블롭 그림자(0.14) 위
        const int DustMaxParticles = 300; // 임시 — 프리팹 30은 한 사람 기준. 화면 안 알바 100명 × 걸음 약 3/초 × 수명 0.6초 ≈ 180

        [SerializeField] PlayerMover player;
        [SerializeField, Min(0.1f), Tooltip("한 걸음 (m) `임시`")] float stride = 0.7f;
        [SerializeField, Min(0f), Tooltip("가운데에서 좌우로 벌린 거리 (m) `임시`")] float side = 0.2f;
        [SerializeField, Tooltip("걸음마다 발밑 먼지 (VFX_WalkDust, 없으면 발자국만)")] ParticleSystem walkDust;
        [SerializeField, Min(0), Tooltip("한 걸음에 먼지 수 `임시` (프리팹 원래 값 = 1m에 1개)")] int dustPerStep = 1;

        sealed class Step
        {
            public Vector3 last;
            public bool left;
        }

        readonly Dictionary<Transform, Step> steps = new();
        ParticleSystem prints;
        ParticleSystem dust;
        Camera view;

        void Awake()
        {
            prints = GetComponent<ParticleSystem>();
            if (walkDust == null) return;
            dust = Instantiate(walkDust, transform, true); // 월드 회전 그대로 — 프리팹의 눕힌 원(Shape 회전 X 90)이 바닥에 맞게
            var emission = dust.emission;
            emission.enabled = false; // 스스로 뿜지 않고 걸음마다 Emit으로만 (Rate over Distance는 사본이 안 움직여 0)
            var main = dust.main;
            main.maxParticles = DustMaxParticles;
            dust.Play();
        }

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
            var foot = position + right * (step.left ? -side : side);
            prints.Emit(new ParticleSystem.EmitParams
            {
                position = foot + Vector3.up * Lift,
                rotation = Mathf.Atan2(forward.x, forward.z) * Mathf.Rad2Deg,
            }, 1);
            if (dust != null && dustPerStep > 0)
                dust.Emit(new ParticleSystem.EmitParams { position = foot, applyShapeToPosition = true }, dustPerStep); // 발 둘레 원에서 바깥으로 퍼짐
        }
    }
}
