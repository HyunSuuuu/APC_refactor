using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace APC.UI
{
    /// <summary>
    /// 미니맵 세 모습을 켜고 끈다 (2026-12-28, UI 문서 17 · 18 · 19). 모두 씬에 놓아 두고 하나만 `SetActive(true)`. 처음엔 [지도] 버튼으로 접혀 있다.
    /// 기본을 누르면 버튼으로 접히고, 아래 [확대]를 누르면 큰 지도. 큰 지도의 축소 = 기본, X = 버튼.
    /// </summary>
    public sealed class MiniMapView : MonoBehaviour
    {
        [Serializable]
        struct ZoneTag
        {
            [Tooltip("이 이름으로 시작하는 건물 (PlacedObject.Id)")] public string id;
            public RectTransform tag;
            [Tooltip("건물 가운데에서 옮기는 px — 이름표끼리 안 겹치게")] public Vector2 offset;
        }

        [SerializeField] MiniMap map;
        [SerializeField, Tooltip("세 모습의 부모 — 걷는 중에만 켠다")] GameObject body;
        [SerializeField, Tooltip("[지도] 버튼")] Button icon;
        [SerializeField, Tooltip("지도 버튼의 느낌표 — 거의 찬 곳이 있을 때")] GameObject alert;
        [SerializeField, Tooltip("기본 지도 — 누르면 접힌다")] Button basic;
        [SerializeField] Button expand;
        [SerializeField, Tooltip("확대 지도")] GameObject large;
        [SerializeField] Button shrink;
        [SerializeField] Button close;
        [SerializeField, Tooltip("확대 지도의 구역 이름표")] ZoneTag[] tags;

        const float LargeScale = 880f / MiniMap.Side; // 확대 지도 배율 (UI 문서 18)
        int placed; // 이름표를 맞춘 바탕

        void Awake()
        {
            icon.onClick.AddListener(() => Show(basic.gameObject));
            basic.onClick.AddListener(() => Show(icon.gameObject));
            expand.onClick.AddListener(() => Show(large));
            shrink.onClick.AddListener(() => Show(basic.gameObject));
            close.onClick.AddListener(() => Show(icon.gameObject));
            // 씬에서 고치느라 켜 둔 모습과 상관없이 접힌 채 시작
            icon.gameObject.SetActive(true);
            basic.gameObject.SetActive(false);
            large.SetActive(false);
        }

        void Show(GameObject shown)
        {
            icon.gameObject.SetActive(shown == icon.gameObject);
            basic.gameObject.SetActive(shown == basic.gameObject);
            large.SetActive(shown == large);
            var t = shown.transform;
            t.DOKill();
            t.localScale = Vector3.one * 0.7f;
            t.DOScale(1f, 0.32f).SetEase(Ease.OutBack, 1.4f).SetUpdate(true).SetLink(shown);
        }

        void LateUpdate()
        {
            var visible = map.Visible;
            if (body.activeSelf != visible) body.SetActive(visible);
            if (!visible) return;
            if (icon.gameObject.activeSelf) alert.SetActive(map.AnyNearFull);
            if (placed == map.Version) return;
            placed = map.Version;
            foreach (var zone in tags)
            {
                var found = map.TryFind(zone.id, out var at);
                zone.tag.gameObject.SetActive(found);
                if (!found) continue;
                at = at * LargeScale + zone.offset;
                var room = (((RectTransform)large.transform).rect.size - zone.tag.rect.size) * 0.5f - Vector2.one * 12f; // 카메라를 돌려도 틀 안에
                zone.tag.localPosition = new Vector2(Mathf.Clamp(at.x, -room.x, room.x), Mathf.Clamp(at.y, -room.y, room.y));
            }
        }
    }
}
