using APC.Data;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace APC.Workshop
{
    /// <summary>
    /// 작업대 위 표시 (IdeaProposal 3.4): 일하는 중이면 원형 게이지, 멈췄으면 까닭 하나 — 재료 그림(회색) · 사람 없음 · 가득.
    /// 이름은 늘 작게. 월드 캔버스를 코드로 만들고 카메라 보기는 `Billboard`.
    /// </summary>
    public sealed class StationView : MonoBehaviour
    {
        static readonly Color Ink = new(0.2f, 0.16f, 0.12f);
        static readonly Color Working = new(0.35f, 0.85f, 0.45f);
        static readonly Color NeedMaterial = new(0.62f, 0.62f, 0.66f);
        static readonly Color NeedWorker = new(0.3f, 0.6f, 0.98f);
        static readonly Color Full = new(0.96f, 0.45f, 0.3f);

        Workstation station;
        GameObject bubble;
        Image bubbleBack, icon, ring;
        GameObject ringRoot;
        TMP_Text text;
        StationBlock shown = (StationBlock)(-1);
        RecipeInput shownMissing;
        float blockedSince;

        public static StationView Create(Workstation station, GameDatabase database)
        {
            var go = new GameObject("StationView", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(station.transform, false);
            go.transform.localPosition = new Vector3(0f, 2.9f, 0f);
            go.transform.localScale = Vector3.one * 0.014f;
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 9;
            ((RectTransform)go.transform).sizeDelta = new Vector2(260f, 160f);
            var view = go.AddComponent<StationView>();
            view.station = station;
            var config = database.Logistics;
            var font = config.ScanFont;

            var name = Label(go.transform, font, 26f, Color.white, new Vector2(0f, -58f), new Vector2(240f, 34f));
            name.text = station.DisplayName;
            name.fontStyle = FontStyles.Bold;
            name.outlineWidth = 0.25f;
            name.outlineColor = new Color32(40, 32, 24, 255);

            view.ringRoot = new GameObject("Ring", typeof(RectTransform));
            view.ringRoot.transform.SetParent(go.transform, false);
            Picture(view.ringRoot.transform, config.ScanRingSprite, new Color(0f, 0f, 0f, 0.4f), Vector2.zero, new Vector2(84f, 84f));
            view.ring = Picture(view.ringRoot.transform, config.ScanRingSprite, Working, Vector2.zero, new Vector2(84f, 84f));
            view.ring.type = Image.Type.Filled;
            view.ring.fillMethod = Image.FillMethod.Radial360;
            view.ring.fillOrigin = (int)Image.Origin360.Top;
            Picture(view.ringRoot.transform, config.ScanRingSprite, Color.white, Vector2.zero, new Vector2(54f, 54f));

            view.bubbleBack = Picture(go.transform, config.ScanBubbleSprite, Color.white, new Vector2(0f, 12f), new Vector2(176f, 74f));
            view.bubbleBack.type = config.ScanBubbleSprite != null && config.ScanBubbleSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            view.bubble = view.bubbleBack.gameObject;
            view.icon = Picture(view.bubble.transform, null, Color.white, new Vector2(-52f, 0f), new Vector2(56f, 56f));
            view.text = Label(view.bubble.transform, font, 25f, Ink, new Vector2(30f, 0f), new Vector2(112f, 64f));
            view.text.fontStyle = FontStyles.Bold;

            Visuals.Billboard.AddTo(go).PullToCamera = 5f;
            view.bubble.SetActive(false);
            view.ringRoot.SetActive(false);
            return view;
        }

        static Image Picture(Transform parent, Sprite sprite, Color color, Vector2 position, Vector2 size)
        {
            var image = new GameObject("Image", typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.rectTransform.anchoredPosition = position;
            image.rectTransform.sizeDelta = size;
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            image.preserveAspect = false;
            return image;
        }

        static TMP_Text Label(Transform parent, TMP_FontAsset font, float size, Color color, Vector2 position, Vector2 box)
        {
            var label = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(parent, false);
            label.rectTransform.anchoredPosition = position;
            label.rectTransform.sizeDelta = box;
            if (font != null) label.font = font;
            label.fontSize = size;
            label.color = color;
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            return label;
        }

        internal void Refresh()
        {
            var block = station.Block;
            if (block == StationBlock.None) ring.fillAmount = station.Progress;
            if (block == shown && station.Missing == shownMissing)
            {
                if (block != StationBlock.None && !bubble.activeSelf && Time.time - blockedSince >= 0.6f) Pop(); // 잠깐 끊긴 것은 안 띄운다
                return;
            }
            var sameState = block == shown;
            shown = block;
            shownMissing = station.Missing;
            ringRoot.SetActive(block == StationBlock.None);
            if (block == StationBlock.None)
            {
                bubble.SetActive(false);
                return;
            }
            if (!sameState)
            {
                blockedSince = Time.time;
                bubble.SetActive(false);
            }
            var missing = station.Missing != null && station.Missing.items.Length > 0 ? station.Missing.items[0] : null;
            icon.sprite = missing != null ? missing.Icon : null;
            icon.enabled = block == StationBlock.NoMaterial && icon.sprite != null;
            icon.color = new Color(0.72f, 0.72f, 0.72f, 0.95f); // 회색 재료 그림 = 아직 없음
            text.rectTransform.anchoredPosition = new Vector2(icon.enabled ? 30f : 0f, 0f);
            (text.text, bubbleBack.color) = block switch
            {
                StationBlock.NoMaterial => ($"{(station.Missing != null ? station.Missing.label : "재료")}\n없음", Color.Lerp(Color.white, NeedMaterial, 0.35f)),
                StationBlock.NoWorker => ("일할 사람\n없음", Color.Lerp(Color.white, NeedWorker, 0.45f)),
                _ => ("출력칸\n가득", Color.Lerp(Color.white, Full, 0.55f)),
            };
        }

        void Pop()
        {
            bubble.SetActive(true);
            var t = bubble.transform;
            t.DOKill();
            t.localScale = Vector3.one * 0.6f;
            t.DOScale(1f, 0.25f).SetEase(Ease.OutBack).SetLink(gameObject);
        }

        /// <summary>알바가 실수해 게이지가 뒤로 갔다.</summary>
        internal void Slip()
        {
            ringRoot.transform.DOKill(true);
            ringRoot.transform.DOShakePosition(0.35f, 14f, 16).SetLink(gameObject);
            ring.DOKill();
            ring.color = Full;
            ring.DOColor(Working, 0.6f).SetLink(gameObject);
        }
    }
}
