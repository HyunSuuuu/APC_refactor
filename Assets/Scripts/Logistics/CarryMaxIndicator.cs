using APC.Core;
using APC.Data;
using DG.Tweening;
using R3;
using TMPro;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>최대 적재 시 머리 위에 MAX 표시 + 바운스 (GDD 5.4, 체크리스트 M2-6).</summary>
    public sealed class CarryMaxIndicator : MonoBehaviour
    {
        [Inject] APC.Data.GameDatabase database; // R2-5
        [SerializeField] CarryStack stack;
        [SerializeField, Tooltip("MAX 표시 (그림 max · 글자 등). 스택 anchor의 자식으로 두지 않는다. 크기는 자식에서 정한다 (루트는 연출로 1배 기준)")] Component label;
        [SerializeField, Min(0f), Tooltip("캐릭터 발밑에서 MAX 표시까지 높이 (m) — 머리 위 (모델 키 약 1.5m)")] float headHeight = 2.2f;
        [SerializeField, Tooltip("화면 오른쪽으로 비키는 거리 (m, 음수면 왼쪽). 0 = 머리 위 그대로 (2026-12-14 사용자)")] float sideOffset;
        [SerializeField, Min(0f), Tooltip("카메라 쪽으로 당기는 거리 (m) — 화면 위치는 거의 그대로, 든 상자보다 앞에 그려져 가리지 않게 (2026-12-14, 2.5 → 5)")] float towardCamera = 5f;

        /// <summary>캐릭터 키 배율 (`CenterSizeConfig`).</summary>
        public float HeadScale { get; set; } = 1f;

        CarryConfig config;
        Camera cam;
        Transform labelTransform;

        void Start()
        {
            config = database.Carry;
            cam = Camera.main;
            labelTransform = label.transform;
            label.gameObject.SetActive(false);

            stack.Load
                .CombineLatest(stack.Capacity, (load, capacity) => load >= capacity)
                .DistinctUntilChanged()
                .Subscribe(SetVisible)
                .AddTo(this);
        }

        void SetVisible(bool full)
        {
            labelTransform.DOKill();
            if (!full)
            {
                label.gameObject.SetActive(false);
                return;
            }

            label.gameObject.SetActive(true);
            labelTransform.localScale = Vector3.zero;
            labelTransform.DOScale(1f, 0.25f).SetEase(Ease.OutBack, 3f).OnComplete(() =>
                labelTransform.DOScale(config.MaxPulseScale, config.MaxPulsePeriod * 0.5f)
                    .SetEase(Ease.InOutSine)
                    .SetLoops(-1, LoopType.Yoyo));
        }

        void LateUpdate()
        {
            if (!label.gameObject.activeSelf) return;
            labelTransform.position = transform.position + Vector3.up * (headHeight * HeadScale); // 상자 위가 아니라 머리 위 (2026-11-18)
            if (cam == null) return;
            var view = cam.transform;
            labelTransform.position += view.right * sideOffset - view.forward * towardCamera; // 상자에 가려서 화면 옆 · 앞으로 (2026-12-14)
            labelTransform.rotation = view.rotation;
        }
    }
}
