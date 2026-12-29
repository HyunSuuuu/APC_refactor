using APC.Cameras;
using APC.Core;
using APC.Logistics;
using APC.Rail;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.UI
{
    /// <summary>
    /// 구운 바탕(<see cref="MiniMap"/>) 위의 움직이는 표시 (2026-12-28): 내 위치 · 보는 곳 · 기차 · 거의 찬 곳. 기본 · 확대 지도에 하나씩.
    /// 씬에 놓아 둔 오브젝트를 0.2초마다 옮기고 켜고 끄기만 한다. 좌표는 지도 단위(한 변 <see cref="MiniMap.Side"/>).
    /// </summary>
    public sealed class MiniMapMarks : MonoBehaviour
    {
        const float Interval = 0.2f;
        const float Piece = 5f; // m — 기차 한 토막
        static readonly Color32 Engine = new(248, 128, 138, 255), Car = new(255, 217, 97, 255);

        [SerializeField] MiniMap map;
        [SerializeField, Tooltip("구운 바탕을 보여 줄 곳 (굽기 전에는 꺼 둠)")] RawImage ground;
        [SerializeField] RectTransform me;
        [SerializeField, Tooltip("지금 보는 곳 테두리")] RectTransform view;
        [SerializeField, Tooltip("기차 토막들")] Image[] trainPieces;
        [SerializeField, Tooltip("거의 찬 곳 빨간 점들")] RectTransform[] fullDots;

        [Inject] CameraRig rig;
        [Inject] RailTrack track;
        [Inject] TrainService trains;
        [Inject] Registry<SharedStorage> piles;
        [Inject] Registry<CashCollector> collectors;

        float next;

        void OnEnable() => next = 0f; // 켜자마자 맞춘다

        void LateUpdate()
        {
            if (Time.unscaledTime < next || map.Version == 0) return;
            next = Time.unscaledTime + Interval;

            ground.texture = map.Texture;
            ground.enabled = true;
            me.gameObject.SetActive(collectors.Count > 0);
            if (collectors.Count > 0) me.localPosition = map.Point(collectors[0].transform.position);
            ShowView();
            ShowTrains();
            ShowFull();
        }

        void ShowView()
        {
            const float edge = MiniMap.Side * 0.5f - 10f;
            Vector2 min = Vector2.one * float.MaxValue, max = -min;
            for (var i = 0; i < 4; i++)
            {
                if (!rig.ScreenToGround(new Vector2(i is 1 or 2 ? Screen.width : 0f, i >= 2 ? Screen.height : 0f), out var ground))
                {
                    view.gameObject.SetActive(false);
                    return;
                }
                var p = map.Point(ground);
                p = new Vector2(Mathf.Clamp(p.x, -edge, edge), Mathf.Clamp(p.y, -edge, edge));
                min = Vector2.Min(min, p);
                max = Vector2.Max(max, p);
            }
            view.gameObject.SetActive(true);
            view.localPosition = (min + max) * 0.5f;
            view.sizeDelta = max - min + Vector2.one * 4f; // 선 굵기만큼
        }

        // shortcut: 씬에 놓아 둔 수까지만 보인다, 기차나 거의 찬 곳이 더 많아지면 씬에 오브젝트를 늘린다
        void ShowTrains()
        {
            var used = 0;
            if (track != null && trains != null && track.Loop is { } loop)
                foreach (var (head, length) in trains.Trains)
                    for (var back = 0f; back < length && used < trainPieces.Length; back += Piece)
                    {
                        loop.Sample(head - back, out var front, out _);
                        loop.Sample(head - back - Piece, out var rear, out _);
                        Vector2 a = map.Point(front), b = map.Point(rear);
                        var piece = trainPieces[used++];
                        piece.color = back == 0f ? Engine : Car;
                        piece.rectTransform.localPosition = (a + b) * 0.5f;
                        piece.rectTransform.localRotation = Quaternion.FromToRotation(Vector3.right, a - b);
                    }
            for (var i = 0; i < trainPieces.Length; i++) trainPieces[i].gameObject.SetActive(i < used);
        }

        void ShowFull()
        {
            var used = 0;
            foreach (var pile in piles)
                if (used < fullDots.Length && map.NearFull(pile)) fullDots[used++].localPosition = map.Point(pile.transform.position);
            for (var i = 0; i < fullDots.Length; i++) fullDots[i].gameObject.SetActive(i < used);
        }
    }
}
