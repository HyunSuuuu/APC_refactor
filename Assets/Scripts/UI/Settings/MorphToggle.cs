using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using APC.Visuals;

namespace APC.UI
{
    /// <summary>
    /// 설정 창 그림자 토글 — 아이콘 모프 연출. 누르면 썸(동그라미)이 굴러가며 아이콘이 X ↔ 체크로 바뀐다.
    /// 오른쪽(켜짐)으로 갈 때 시계 방향 360°, 왼쪽(꺼짐)으로 갈 때 반시계 360° — 굴러가는 방향과 회전 방향이 같다.
    /// OutBack 이징으로 끝에서 살짝 지나쳤다 돌아온다(관성 바운스).
    /// 기능 연결: <see cref="onValueChanged"/>(사용자가 누를 때만)를 구독하고, 저장된 값은 <see cref="SetIsOn"/>(이벤트 없음)로.
    /// </summary>
    public sealed class MorphToggle : MonoBehaviour, IPointerClickHandler
    {
        [SerializeField] bool isOn = true;

        [Header("참조")]
        [SerializeField] UIShape track;
        [SerializeField, Tooltip("그림 트랙 (NewGame 설정 창) — 쓰면 track은 비운다")] Image trackImage;
        [SerializeField] Sprite trackOnSprite, trackOffSprite;
        [SerializeField, Tooltip("굴러가는 썸 (가로 위치만 바뀜)")] RectTransform thumb;
        [SerializeField, Tooltip("돌아가는 아이콘")] MorphIcon icon;
        [SerializeField, Tooltip("상태 글자 (비워도 됨)")] TMP_Text stateLabel;
        [SerializeField] string onText = "실시간 그림자 켜짐 (ON)";
        [SerializeField] string offText = "실시간 그림자 꺼짐 (OFF)";

        [Header("모양")]
        [SerializeField, Tooltip("꺼짐일 때 썸의 X")] float thumbOffX;
        [SerializeField, Tooltip("꺼짐 → 켜짐 이동 거리")] float travel = 100f;
        [SerializeField] Color trackOn = new(0.435f, 0.510f, 0.353f, 1f);
        [SerializeField] Color trackOff = new(0.780f, 0.698f, 0.576f, 1f);
        [SerializeField] Color trackOutline = new(0.239f, 0.176f, 0.125f, 1f);
        [SerializeField] Color iconOn = new(0.435f, 0.510f, 0.353f, 1f);
        [SerializeField] Color iconOff = new(0.722f, 0.322f, 0.227f, 1f);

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
            if (stateLabel != null) stateLabel.text = isOn ? onText : offText;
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
            if (stateLabel != null) stateLabel.text = on ? onText : offText;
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

        // v는 바운스로 0~1을 살짝 넘을 수 있다 — 위치 · 회전은 넘긴 값 그대로(관성), 모양 · 색은 0~1로 자름
        void Apply(float v)
        {
            float k = Mathf.Clamp01(v);
            if (thumb != null)
            {
                var p = thumb.anchoredPosition;
                thumb.anchoredPosition = new Vector2(thumbOffX + travel * v, p.y);
            }
            if (icon != null)
            {
                icon.rectTransform.localEulerAngles = new Vector3(0f, 0f, -360f * v); // 음수 = 시계 방향
                icon.Morph = k;
                icon.color = k >= 0.5f ? iconOn : iconOff;
            }
            if (track != null) track.SetColors(k >= 0.5f ? trackOn : trackOff, trackOutline);
            if (trackImage != null) trackImage.sprite = k >= 0.5f ? trackOnSprite : trackOffSprite;
        }
    }
}
