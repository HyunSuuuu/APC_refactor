using DG.Tweening;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>
    /// 설정 창 스위치. 누르면 썸(동그라미)이 밀려가고 트랙 그림이 켜짐 ↔ 꺼짐으로 바뀐다. OutBack 이징으로 끝에서 살짝 지나쳤다 돌아온다(관성 바운스).
    /// 기능 연결: <see cref="onValueChanged"/>(사용자가 누를 때만)를 구독하고, 저장된 값은 <see cref="SetIsOn"/>(이벤트 없음)로.
    /// </summary>
    public sealed class MorphToggle : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] bool isOn = true;

        [Header("참조")]
        [SerializeField] Image trackImage;
        [SerializeField] Sprite trackOnSprite, trackOffSprite;
        [SerializeField, Tooltip("굴러가는 썸 (가로 위치만 바뀜)")] RectTransform thumb;

        [Header("모양")]
        [SerializeField, Tooltip("꺼짐일 때 썸의 X")] float thumbOffX;
        [SerializeField, Tooltip("꺼짐 → 켜짐 이동 거리")] float travel = 100f;

        [Header("연출")]
        [SerializeField, Min(0f)] float duration = 0.42f;
        [SerializeField, Min(0f), Tooltip("끝에서 지나치는 정도 (OutBack overshoot, 0 = 바운스 없음)")] float overshoot = 1.2f;

        [Tooltip("사용자가 눌렀을 때 (값 = 켜짐 여부)")]
        public UnityEvent<bool> onValueChanged = new();

        float t;
        Tween tween;

        public bool IsOn => isOn;

        void OnEnable()
        {
            t = isOn ? 1f : 0f;
            Apply(t);
        }

        void OnDisable()
        {
            tween?.Kill();
            tween = null;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left) return;
            Toggle();
        }

        /// <summary>사용자 입력과 같다 — 연출 + <see cref="onValueChanged"/>.</summary>
        public void Toggle()
        {
            Set(!isOn, true);
            onValueChanged.Invoke(isOn);
        }

        /// <summary>저장된 값을 보여 줄 때 (이벤트 없음).</summary>
        public void SetIsOn(bool on, bool animate = false)
        {
            if (!isActiveAndEnabled) { isOn = on; return; }
            Set(on, animate);
        }

        void Set(bool on, bool animate)
        {
            isOn = on;
            tween?.Kill();
            float end = on ? 1f : 0f;
            if (!animate)
            {
                t = end;
                Apply(t);
                return;
            }
            tween = DOTween.To(() => t, v => { t = v; Apply(v); }, end, duration)
                .SetEase(Ease.OutBack, overshoot)
                .SetUpdate(true)
                .SetLink(gameObject);
        }

        // v는 바운스로 0~1을 살짝 넘을 수 있다 — 위치는 넘긴 값 그대로(관성)
        void Apply(float v)
        {
            thumb.anchoredPosition = new Vector2(thumbOffX + travel * v, thumb.anchoredPosition.y);
            trackImage.sprite = v >= 0.5f ? trackOnSprite : trackOffSprite;
        }
    }
}
