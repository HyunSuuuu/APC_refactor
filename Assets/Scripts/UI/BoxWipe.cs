using System;
using System.Collections;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>
    /// 택배 상자 화면 전환 (2026-12-29 사용자 샘플 1번): 상자 모양 구멍이 한 점으로 오므라들어 상자로 포장되고, 다음 자리로 폴짝 옮겨 가 열린다.
    /// 다 가려진 순간에 화면을 바꾼다. 도는 동안 터치를 막고, 멈춘 시간에도 돈다.
    /// </summary>
    public sealed class BoxWipe : MonoBehaviour
    {
        [SerializeField, Tooltip("도는 동안만 켠다")] GameObject cover;
        [SerializeField] BoxHole hole;
        [SerializeField, Tooltip("포장된 상자 그림")] CanvasGroup box;
        [SerializeField, Tooltip("상자 위 테이프 — 왼쪽에서 오른쪽으로 채워진다")] Image tape;
        [SerializeField, Min(0.1f), Tooltip("전체 시간 (초)")] float seconds = 0.95f;

        // 전체를 0 ~ 1로 본 시각 `임시`
        const float Closed = 0.36f, Packed = 0.44f, Swap = 0.46f, Moved = 0.64f;
        const float OpenRadius = 2400f, BoxRadius = 222f, Hop = 78f, MaxStep = 0.05f;

        public bool IsPlaying { get; private set; }

        void Awake() => cover.SetActive(false); // 씬에서 고치느라 켜 둔 채 저장해도 꺼진 채 시작

        /// <summary>from에서 닫고 to에서 연다 (화면 좌표, 매 프레임 읽어 움직이는 플레이어를 따라간다). swap = 다 가려진 순간, done = 다 열린 뒤.</summary>
        public void Play(Func<Vector3> from, Func<Vector3> to, Action swap, Action done = null)
        {
            if (!IsPlaying) StartCoroutine(Run(from, to, swap, done));
        }

        IEnumerator Run(Func<Vector3> from, Func<Vector3> to, Action swap, Action done)
        {
            IsPlaying = true;
            cover.SetActive(true);
            var start = Vector3.zero;
            var swapped = false;
            for (var t = 0f; t < 1f; t += Mathf.Min(Time.unscaledDeltaTime, MaxStep) / seconds) // 바꾸는 프레임이 길어도 건너뛰지 않게
            {
                if (!swapped)
                {
                    start = from();
                    if (t >= Swap)
                    {
                        swapped = true;
                        swap();
                    }
                }
                Draw(t, start, swapped ? to() : start);
                yield return null;
            }
            cover.SetActive(false);
            IsPlaying = false;
            done?.Invoke();
        }

        void Draw(float t, Vector3 from, Vector3 to)
        {
            var move = Part(t, Swap, Moved);
            var at = Vector3.Lerp(from, to, DOVirtual.EasedValue(0f, 1f, move, Ease.InOutCubic));
            at.z = 0f;
            var place = (RectTransform)hole.transform;
            place.position = at; // Overlay 캔버스라 화면 좌표 = 월드 좌표
            place.anchoredPosition += Vector2.up * (Mathf.Sin(move * Mathf.PI) * Hop);

            var open = Part(t, Moved, 1f);
            var radius = t < Moved
                ? DOVirtual.EasedValue(OpenRadius, BoxRadius, Part(t, 0f, Closed), Ease.OutCubic)
                : DOVirtual.EasedValue(BoxRadius, OpenRadius, open, Ease.InCubic);
            if (t < Moved) radius *= 1f + 0.16f * Mathf.Sin(Part(t, 0.34f, 0.5f) * Mathf.PI); // 포장되며 통통
            hole.Set(radius, Mathf.Lerp(14f, 27f, radius / 1200f));

            box.alpha = t < Moved ? Part(t, 0.32f, Packed) : 1f - Part(open, 0f, 0.45f);
            box.transform.localScale = Vector3.one * (radius / BoxRadius);
            tape.fillAmount = Mathf.Lerp(0.2f, 0.82f, Part(t, 0.38f, 0.56f)); // 그림에서 테이프가 있는 폭
        }

        static float Part(float t, float from, float to) => Mathf.InverseLerp(from, to, t);
    }
}
