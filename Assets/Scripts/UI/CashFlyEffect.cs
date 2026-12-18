using System;
using System.Collections.Generic;
using APC.Data;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>
    /// 주운 현금이 HUD 저금통 아이콘으로 날아가는 연출 (GDD 7.6 · 12.1). 달러 아이콘(`Art/Temp/Dollor`)이 플레이어 위치 둘레 원(`startRadius`) 안 무작위 지점에서
    /// 포물선(2차 베지어)을 그리며 저금통 아이콘으로 날아가고, 도착하면 콜백(저금통 += 금액)과 아이콘 튐.
    /// DOTween으로 움직인다 (파티클은 움직이는 UI 목표 · 도착 콜백을 다루기 어려움). 값은 CashFlyConfig (속도 · 크기 그래프 포함).
    /// HUD Canvas(Screen Space Overlay)에 둔다.
    /// 상차장 현금 · 금 줍기는 아이콘을 날리지 않고 <see cref="PopAmount"/>로 머리 위에 `+금액`을 띄운다 (2026-12-07 사용자, M41-9). 깨기 연출(BrokeCash)은 Fly 그대로.
    /// </summary>
    public sealed class CashFlyEffect : MonoBehaviour
    {
        [SerializeField, Tooltip("달러 아이콘 원본 (꺼진 채, 풀에서 복제)")] Image iconTemplate;
        [SerializeField, Tooltip("날아갈 곳 = HUD 저금통 아이콘")] RectTransform target;
        [SerializeField, Tooltip("연출 값 (Assets/Data/CashFlyConfig) — 시간 · 속도 그래프 · 포물선 · 크기 그래프")] CashFlyConfig config;
        [Header("머리 위 +금액 (M41-9)")]
        [SerializeField, Tooltip("+금액 글자 원본 (꺼진 채, 풀에서 복제)")] TMP_Text amountTemplate;
        [SerializeField, Tooltip("글자를 띄울 높이 (줍는 사람 발 기준, m)")] float headHeight = 2.6f;
        [SerializeField, Tooltip("떠오르는 거리 (캔버스 단위)")] float riseDistance = 80f;
        [SerializeField, Min(0.1f), Tooltip("떠서 사라지기까지 (초)")] float popDuration = 1f;
        [SerializeField, Tooltip("이 시간(초) 안에 또 주우면 같은 글자에 금액을 더한다 — 다발이 0.1초마다 날아와 글자가 쌓이지 않게")] float mergeWindow = 0.4f;

        sealed class AmountPop
        {
            public TMP_Text text;
            public Transform who;
            public int value;
            public float age;
            public float lastAdd;
        }

        readonly Stack<Image> pool = new();
        readonly List<AmountPop> pops = new();
        readonly Stack<TMP_Text> textPool = new();
        Canvas canvas;
        Camera worldCamera;

        public static CashFlyEffect Instance { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Instance = null;

        void Awake()
        {
            Instance = this;
            canvas = GetComponentInParent<Canvas>();
            iconTemplate.gameObject.SetActive(false);
            if (amountTemplate != null) amountTemplate.gameObject.SetActive(false);
        }

        /// <summary>줍는 사람 머리 위에 `+금액`을 띄운다. 방금 띄운 글자가 있으면 거기에 더한다.</summary>
        public void PopAmount(Transform who, int value)
        {
            if (amountTemplate == null || who == null || value <= 0) return;
            for (var i = pops.Count - 1; i >= 0; i--)
            {
                var p = pops[i];
                if (p.who != who || Time.time - p.lastAdd > mergeWindow) continue;
                p.value += value;
                p.lastAdd = Time.time;
                p.age = Mathf.Min(p.age, popDuration * 0.2f); // 계속 주우면 낮은 자리에 머문다
                p.text.text = $"+{p.value:N0}";
                p.text.transform.DOKill(true);
                p.text.transform.DOPunchScale(Vector3.one * 0.25f, 0.2f, 6, 0.5f).SetLink(p.text.gameObject);
                return;
            }

            var text = textPool.Count > 0 ? textPool.Pop() : Core.Spawn.Instantiate(amountTemplate, amountTemplate.transform.parent);
            text.gameObject.SetActive(true);
            text.transform.SetAsLastSibling();
            text.transform.localScale = Vector3.one;
            text.text = $"+{value:N0}";
            pops.Add(new AmountPop { text = text, who = who, value = value, lastAdd = Time.time });
            Place(pops[^1]);
        }

        void LateUpdate()
        {
            for (var i = pops.Count - 1; i >= 0; i--)
            {
                var p = pops[i];
                p.age += Time.deltaTime;
                if (p.age >= popDuration || p.who == null)
                {
                    p.text.transform.DOKill();
                    p.text.gameObject.SetActive(false);
                    textPool.Push(p.text);
                    pops.RemoveAt(i);
                    continue;
                }
                Place(p);
            }
        }

        // 머리 위 화면 자리 + 떠오름, 끝 40%에 흐려짐
        void Place(AmountPop p)
        {
            if (worldCamera == null) worldCamera = Camera.main;
            if (worldCamera == null) return;
            var t = p.age / popDuration;
            var screen = worldCamera.WorldToScreenPoint(p.who.position + Vector3.up * headHeight);
            var scale = canvas != null ? canvas.scaleFactor : 1f;
            p.text.rectTransform.position = (Vector2)screen + Vector2.up * (riseDistance * scale * (1f - (1f - t) * (1f - t)));
            p.text.alpha = screen.z > 0f ? Mathf.Clamp01((1f - t) / 0.4f) : 0f;
        }

        void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        /// <summary>월드 위치에서 저금통 아이콘으로 날린다. 도착하면 onArrive.</summary>
        public void Fly(Vector3 worldPosition, Action onArrive)
        {
            if (worldCamera == null) worldCamera = Camera.main;
            if (worldCamera == null || target == null)
            {
                onArrive?.Invoke();
                return;
            }

            var c = CashFlyConfig.OrDefault(config);
            var scale = canvas != null ? canvas.scaleFactor : 1f;
            Vector2 start = (Vector2)worldCamera.WorldToScreenPoint(worldPosition) + UnityEngine.Random.insideUnitCircle * (c.StartRadius * scale);
            Vector2 end = target.position; // Screen Space Overlay: 월드 = 화면 좌표
            var control = (start + end) * 0.5f + Vector2.up * (c.ArcHeight * scale);

            var icon = Get();
            var rect = icon.rectTransform;
            rect.sizeDelta = Vector2.one * c.Size;
            rect.position = start;
            rect.localScale = Vector3.one * c.EvaluateScale(0f);
            // 시간은 일정하게 흐르고(Linear), 속도 · 크기는 그래프로 정한다
            DOVirtual.Float(0f, 1f, c.Duration, time =>
                {
                    var t = c.EvaluateMove(time);
                    var a = Vector2.LerpUnclamped(start, control, t);
                    var b = Vector2.LerpUnclamped(control, end, t);
                    rect.position = Vector2.LerpUnclamped(a, b, t);
                    rect.localScale = Vector3.one * c.EvaluateScale(time);
                })
                .SetEase(Ease.Linear)
                .SetLink(icon.gameObject)
                .OnComplete(() =>
                {
                    Release(icon);
                    onArrive?.Invoke();
                    if (c.TargetPunch <= 0f) return;
                    target.DOKill(true);
                    target.DOPunchScale(Vector3.one * c.TargetPunch, c.TargetPunchDuration, 6, 0.5f).SetLink(target.gameObject);
                });
        }

        Image Get()
        {
            var icon = pool.Count > 0 ? pool.Pop() : Core.Spawn.Instantiate(iconTemplate, iconTemplate.transform.parent);
            icon.gameObject.SetActive(true);
            icon.transform.SetAsLastSibling();
            return icon;
        }

        void Release(Image icon)
        {
            if (icon == null) return;
            icon.gameObject.SetActive(false);
            pool.Push(icon);
        }
    }
}
