using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>
    /// 오브젝트 구매 페이지의 원목 블럭 기차 (2026-12-29): 오른쪽에서 들어와 1호차에 서고, 칸을 옮기거나 나갈 때만 움직인다.
    /// 그림 · 자리는 모두 씬 `HudTop/ObjectShop`에 있고 여기는 움직이기만 한다. 바퀴는 기차가 간 만큼만 구른다.
    /// </summary>
    public sealed class BuyTrain : MonoBehaviour
    {
        const float RailSeconds = 0.3f, PuffSeconds = 0.7f;

        [SerializeField, Tooltip("1080 × 1920 판 — 이보다 낮은 화면(가로)은 줄여서 다 보이게")] RectTransform stage;
        [SerializeField, Tooltip("기관차 + 칸 전체. x = 0이면 기관차 왼쪽 끝이 화면 가운데")] RectTransform track;
        [SerializeField] RectTransform rail;
        [SerializeField, Tooltip("돈 · 닫기 · 칸 버튼")] RectTransform top;
        [SerializeField, Tooltip("뒤를 어둡게")] Graphic dim;
        [SerializeField] RectTransform[] cars;
        [SerializeField, Tooltip("달릴 때 흔들리는 몸통 (바퀴 빼고)")] RectTransform[] shells;
        [SerializeField] RectTransform[] wheels;
        [SerializeField, Tooltip("굴뚝 연기")] Graphic[] puffs;
        [SerializeField] float enterSeconds = 1.4f, moveSeconds = 0.6f, leaveSeconds = 0.5f;
        [SerializeField, Range(0f, 1f), Tooltip("흔들림 세기")] float shake = 0.2f;

        float lastX, dimAlpha, railY, topY;
        bool ready;
        Vector2 puffAt;

        /// <summary>판 좌표로 본 화면 너비의 절반.</summary>
        float HalfWidth => ((RectTransform)transform).rect.width * 0.5f / stage.localScale.x;

        void Setup()
        {
            if (ready) return;
            ready = true;
            dimAlpha = dim.color.a;
            railY = rail.anchoredPosition.y;
            topY = top.anchoredPosition.y;
            puffAt = puffs[0].rectTransform.anchoredPosition;
        }

        /// <summary>오른쪽에서 들어와 1호차에 선다.</summary>
        public void Enter()
        {
            Setup();
            Place(HalfWidth + 60f);
            rail.anchoredPosition = new Vector2(0f, railY - rail.rect.height);
            top.anchoredPosition = new Vector2(0f, topY + 420f);
            dim.color = new Color(dim.color.r, dim.color.g, dim.color.b, 0f);
            Surround(railY, topY, dimAlpha);
            Go(0, enterSeconds);
        }

        public void Go(int car) => Go(car, moveSeconds);

        void Go(int car, float seconds) => Run(-cars[car].anchoredPosition.x, seconds).OnComplete(Rest);

        /// <summary>왼쪽으로 빠져나간다.</summary>
        public void Leave(Action done)
        {
            Surround(railY - rail.rect.height, topY + 420f, 0f);
            Run(-HalfWidth - track.rect.width, leaveSeconds).OnComplete(() =>
            {
                Rest();
                done();
            });
        }

        void Surround(float railTo, float topTo, float alpha)
        {
            rail.DOKill();
            top.DOKill();
            dim.DOKill();
            rail.DOAnchorPosY(railTo, RailSeconds).SetUpdate(true);
            top.DOAnchorPosY(topTo, RailSeconds).SetUpdate(true);
            dim.DOFade(alpha, RailSeconds).SetUpdate(true);
        }

        Tween Run(float to, float seconds)
        {
            track.DOKill();
            return track.DOAnchorPosX(to, seconds).SetEase(Ease.OutCubic).SetUpdate(true).OnUpdate(Roll);
        }

        void Place(float x)
        {
            track.anchoredPosition = new Vector2(x, track.anchoredPosition.y);
            lastX = x;
        }

        void Roll()
        {
            var x = track.anchoredPosition.x;
            var turn = (lastX - x) / (wheels[0].rect.width * 0.47f) * Mathf.Rad2Deg; // 그림 가장자리 여백을 뺀 반지름
            lastX = x;
            foreach (var wheel in wheels) wheel.Rotate(0f, 0f, turn);
            var now = Time.unscaledTime;
            for (var i = 0; i < shells.Length; i++)
            {
                shells[i].anchoredPosition = new Vector2(shells[i].anchoredPosition.x, Mathf.Abs(Mathf.Sin(now * 27f + i)) * 13f * shake);
                shells[i].localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 19f + i) * 1.2f * shake);
            }
            for (var i = 0; i < puffs.Length; i++)
            {
                var t = Mathf.Repeat(now / PuffSeconds + (float)i / puffs.Length, 1f);
                puffs[i].enabled = true;
                puffs[i].rectTransform.anchoredPosition = puffAt + new Vector2(133f, 165f) * t;
                puffs[i].rectTransform.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.7f, t);
                puffs[i].color = new Color(1f, 1f, 1f, 0.9f * (1f - t));
            }
        }

        void Rest()
        {
            Roll();
            foreach (var shell in shells)
            {
                shell.anchoredPosition = new Vector2(shell.anchoredPosition.x, 0f);
                shell.localRotation = Quaternion.identity;
            }
            foreach (var puff in puffs) puff.enabled = false;
        }

        void OnRectTransformDimensionsChange()
        {
            if (stage != null) stage.localScale = Vector3.one * Mathf.Min(1f, ((RectTransform)transform).rect.height / stage.rect.height);
        }

        void OnDisable() // 기찻길 그리기는 나가는 연출 없이 바로 닫는다
        {
            track.DOKill();
            rail.DOKill();
            top.DOKill();
            dim.DOKill();
        }
    }
}
