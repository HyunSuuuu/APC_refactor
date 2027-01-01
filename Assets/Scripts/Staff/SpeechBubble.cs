using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace APC.Staff
{
    /// <summary>
    /// 알바의 한마디 (도착 · 해고, 2026-12-24 사용자). 한 번에 최대 3개, 2.5초. 줌아웃하면 숨긴다. 대사는 `CannonShow` Inspector.
    /// R15: 원본 정적 목록 · CameraRig.Instance → 말풍선 목록(`Showing`)을 CannonShow가 들고 카메라 · 설정과 함께 넘긴다.
    /// </summary>
    public sealed class SpeechBubble : MonoBehaviour
    {
        const int Max = 3;
        const float Seconds = 2.5f;
        const float FontSize = 26f;

        /// <summary>지금 떠 있는 말풍선 (CannonShow 하나에 하나).</summary>
        public sealed class Showing
        {
            internal readonly List<SpeechBubble> list = new();
            internal readonly Cameras.CameraRig rig;
            internal readonly float height;
            internal readonly Data.LogisticsConfig config;

            public Showing(Cameras.CameraRig rig, Data.LogisticsConfig config)
            {
                this.rig = rig;
                this.config = config;
                height = config.ScanIndicatorHeight;
            }
        }

        Showing showing;
        Transform speaker;
        Canvas canvas;
        float until;

        /// <summary>말한다. 이미 3명이 말하고 있으면 false.</summary>
        public static bool Say(Showing showing, Transform speaker, string line, Transform parent)
        {
            if (showing.list.Count >= Max) return false;
            var rect = Build(parent, showing.config, out var bubble, out var text);
            text.fontSize = FontSize;
            text.text = line = TwoLines(line);
            bubble.rectTransform.sizeDelta = text.GetPreferredValues(line) + new Vector2(36f, 24f);
            bubble.rectTransform.pivot = new Vector2(0.5f, 0f);
            bubble.rectTransform.anchoredPosition = Vector2.down * 26f; // 위로 자란다 — 꼬리는 그대로
            var view = rect.gameObject.AddComponent<SpeechBubble>();
            view.showing = showing;
            view.speaker = speaker;
            view.canvas = rect.GetComponent<Canvas>();
            view.until = Time.time + Seconds;
            showing.list.Add(view);
            view.LateUpdate();
            return true;
        }

        /// <summary>긴 말은 가운데에 가장 가까운 띄어쓰기에서 두 줄로 (세로 화면 폭).</summary>
        static string TwoLines(string line)
        {
            if (line.Length <= 10) return line;
            var best = -1;
            for (var i = 0; i < line.Length; i++)
                if (line[i] == ' ' && (best < 0 || Mathf.Abs(i - line.Length / 2) < Mathf.Abs(best - line.Length / 2))) best = i;
            return best < 0 ? line : line.Remove(best, 1).Insert(best, "\n");
        }

        /// <summary>머리 위 말풍선 판 (월드 캔버스).</summary>
        static RectTransform Build(Transform owner, Data.LogisticsConfig config, out Image bubble, out TextMeshProUGUI text)
        {
            var go = new GameObject("SpeechBubble", typeof(RectTransform), typeof(Canvas));
            go.transform.SetParent(owner, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.sortingOrder = 10;
            var rect = (RectTransform)go.transform;
            rect.sizeDelta = new Vector2(200f, 100f);
            rect.localScale = Vector3.one * 0.018f;

            var tail = AddImage("Tail", rect, new Vector2(0f, -26f), new Vector2(16f, 16f), null);
            tail.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 45f);
            bubble = AddImage("Bubble", rect, Vector2.zero, new Vector2(110f, 52f), config.ScanBubbleSprite);
            bubble.type = config.ScanBubbleSprite != null && config.ScanBubbleSprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            text = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            text.transform.SetParent(bubble.transform, false);
            if (config.ScanFont != null) text.font = config.ScanFont;
            text.color = new Color(0.15f, 0.15f, 0.18f);
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            var tr = text.rectTransform;
            tr.anchorMin = Vector2.zero;
            tr.anchorMax = Vector2.one;
            tr.offsetMin = tr.offsetMax = Vector2.zero;
            return rect;
        }

        static Image AddImage(string name, Transform parent, Vector2 position, Vector2 size, Sprite sprite)
        {
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.rectTransform.anchoredPosition = position;
            image.rectTransform.sizeDelta = size;
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }

        void OnDestroy() => showing?.list.Remove(this);

        void LateUpdate()
        {
            if (speaker == null || !speaker.gameObject.activeSelf || Time.time >= until)
            {
                Destroy(gameObject);
                return;
            }
            canvas.enabled = speaker.localScale.x > 0f && (showing.rig == null || !showing.rig.ZoomedOut.CurrentValue); // 포신 안에서는 안 보인다
            transform.position = speaker.position + Vector3.up * showing.height;
            if (Camera.main != null) transform.rotation = Camera.main.transform.rotation;
        }
    }
}
