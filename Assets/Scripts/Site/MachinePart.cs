using System;
using System.Collections.Generic;
using APC.Characters;
using APC.Interaction;
using APC.Logistics;
using APC.Visuals;
using DG.Tweening;
using UnityEngine;

namespace APC.Site
{
    /// <summary>
    /// 분류기 톱니바퀴 — 분류기를 놓은 맨 처음에만 나오고, 끼우면 사라진다 (2026-12-24 · 12-29 사용자): 플레이어가 빈손으로 다가가면 머리 위로 들고, 끼울 기계 앞에 서 있으면 뚝딱거려 끼운다.
    /// 드는 동안 상자 · 발판 · 대포는 쓰지 못한다. 숫자 없이 화살표와 기계 옆의 같은 부품 그림으로만 알려 준다.
    /// R15: 원본 정적 목록 · Held → `CastleWorks`(씬 서비스)가 지니고, 만들기도 거기서(`SpawnPart`). 플레이어 · 연기는 주입.
    /// </summary>
    public sealed class MachinePart : MonoBehaviour
    {
        const float PickReach = 1.6f, FitReach = 5f; // `임시`
        const float FitSeconds = 2f, KnockSeconds = 0.4f;

        [VContainer.Inject] CastleWorks works;
        [VContainer.Inject] CannonShow show;
        [VContainer.Inject] SiteGrid grid;
        [VContainer.Inject] PlayerMover player;

        Func<Transform> target;
        Action fitted;
        Interactor hands;
        CarryStack stack;
        CharacterAnimator pose;
        Transform look, ghost;
        Vector3 machineAt;
        float progress, nextKnock;

        /// <param name="target">끼울 기계 — 성이 자라면 자리가 바뀌므로 매번 묻는다.</param>
        internal void Setup(Func<Transform> target, Action fitted)
        {
            this.target = target;
            this.fitted = fitted;
            hands = player.GetComponent<Interactor>();
            stack = player.GetComponent<CarryStack>();
            pose = player.GetComponent<CharacterAnimator>();
            look = Build(transform, show.Paint);
            look.localPosition = Vector3.up * 1.1f;
            look.DOLocalMoveY(1.4f, 0.7f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(gameObject);
            transform.DORotate(new Vector3(0f, 360f, 0f), 4f, RotateMode.FastBeyond360).SetEase(Ease.Linear).SetLoops(-1).SetLink(gameObject);
        }

        void OnDestroy()
        {
            if (works == null) return;
            works.Remove(this);
            if (works.Held == this) Release();
            if (works.Pointing == transform) works.Pointing = null;
        }

        void Update()
        {
            if (target == null) return;
            var held = works.Held;
            if (held != this)
            {
                if (target() is { } home && home.position != machineAt) // 처음 나올 때 · 기계가 옮겨졌을 때 — 건물에 묻히지 않게 기계 앞으로
                {
                    transform.position = Staff.ShowWalker.Ground(grid, home.position + home.forward * -6f);
                    machineAt = home.position;
                }
                if (held == null) works.Pointing = transform;
                if (held == null && stack.Count.CurrentValue == 0 && hands.enabled && Near(transform.position, PickReach)) PickUp();
                return;
            }
            var machine = target();
            works.Pointing = machine;
            if (machine == null) return;
            if (ghost == null) ShowGhost(machine);
            var fitting = Near(machine.position, FitReach) && player.MoveAmount < 0.1f;
            pose.UsePacking = fitting;
            if (!fitting) return;
            progress += Time.deltaTime;
            if (Time.time >= nextKnock)
            {
                nextKnock = Time.time + KnockSeconds;
                look.DOKill(true);
                look.DOPunchScale(look.localScale * 0.25f, 0.25f, 6, 0.5f).SetLink(gameObject);
                show.Smoke(Vector3.Lerp(player.transform.position, machine.position, 0.5f) + Vector3.up, 0.8f);
            }
            if (progress >= FitSeconds) Fit();
        }

        bool Near(Vector3 at, float reach)
        {
            var d = player.transform.position - at;
            return d.x * d.x + d.z * d.z < reach * reach;
        }

        void PickUp()
        {
            works.Held = this;
            hands.enabled = false; // 상자 · 발판
            pose.UseCarrying = true;
            transform.DOKill();
            look.DOKill();
            transform.SetParent(player.transform, false);
            transform.localRotation = Quaternion.identity;
            transform.localPosition = Vector3.up * 2.1f;
            look.localPosition = Vector3.up * 0.6f;
            transform.DOPunchScale(Vector3.one * 0.3f, 0.3f, 6, 0.5f).SetLink(gameObject);
        }

        /// <summary>끼울 자리에 같은 부품이 커졌다 작아졌다 한다.</summary>
        void ShowGhost(Transform machine)
        {
            ghost = Build(machine, show.Paint);
            ghost.localPosition = new Vector3(-2.1f, 1.2f, 2.3f); // 미끄럼틀(−x · −z 면)을 가리지 않는 모서리
            ghost.DOScale(ghost.localScale * 0.55f, 0.45f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetLink(ghost.gameObject);
        }

        void Fit()
        {
            fitted(); // 연기는 `SorterMotion`이 단계가 오를 때
            Destroy(gameObject);
        }

        void Release()
        {
            works.Held = null;
            if (ghost != null) Destroy(ghost.gameObject);
            works.Pointing = null;
            if (player == null) return;
            hands.enabled = true;
            pose.UseCarrying = pose.UsePacking = false;
        }

        // ── 모습 (도형) ───────────────────────────────────────
        // shortcut: 아트 모델이 없어 기본 도형으로 만든다 — 모델이 나오면 Build만 바꿀 것

        static readonly Color Yellow = new(0.98f, 0.8f, 0.36f), Red = new(0.93f, 0.36f, 0.33f);

        /// <summary>톱니바퀴 — 얼굴이 옆(x)을 본다.</summary>
        /// <param name="paint">단색 장난감 재질 (`CannonShow.Paint`).</param>
        static Transform Build(Transform parent, Material paint)
        {
            var root = new GameObject("Part").transform; // 크기는 부르는 쪽이 바꾸므로 안쪽만 돈다
            root.SetParent(parent, false);
            var wheel = new GameObject("Wheel").transform;
            wheel.SetParent(root, false);
            Shape(PrimitiveType.Cylinder, wheel, Vector3.zero, new Vector3(1.5f, 0.16f, 1.5f), new Vector3(0f, 0f, 90f), Yellow, paint);
            Shape(PrimitiveType.Cylinder, wheel, Vector3.zero, new Vector3(0.6f, 0.24f, 0.6f), new Vector3(0f, 0f, 90f), Red, paint);
            for (var i = 0; i < 8; i++)
            {
                var turn = Quaternion.Euler(i * 45f, 0f, 0f);
                Shape(PrimitiveType.Cube, wheel, turn * Vector3.up * 0.82f, new Vector3(0.3f, 0.36f, 0.34f), turn.eulerAngles, Yellow, paint);
            }
            wheel.DOLocalRotate(new Vector3(360f, 0f, 0f), 2f, RotateMode.FastBeyond360).SetEase(Ease.Linear).SetLoops(-1).SetLink(root.gameObject);
            return root;
        }

        internal static Transform Shape(PrimitiveType type, Transform parent, Vector3 at, Vector3 size, Vector3 euler, Color color, Material paint)
        {
            var go = GameObject.CreatePrimitive(type);
            var body = go.GetComponent<Collider>();
            body.enabled = false; // Destroy는 프레임 끝 — 그 전에 길찾기를 구워도 막지 않게
            Destroy(body);
            var t = go.transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            t.localRotation = Quaternion.Euler(euler);
            t.localScale = size;
            var renderer = go.GetComponent<Renderer>();
            renderer.sharedMaterial = paint;
            TintedMaterials.Apply(renderer, color);
            return t;
        }
    }
}
