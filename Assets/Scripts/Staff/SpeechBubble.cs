using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace APC.Staff
{
    /// <summary>
    /// 대포에서 내리거나 해고된 알바의 한마디 (성 맵, 2026-12-24 사용자). 한 번에 최대 3개, 2.5초. 줌아웃하면 숨긴다. 대사는 `CannonShow` Inspector.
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
            var rect = ForkliftWaitBubble.Build(parent, "SpeechBubble", showing.config, out var bubble, out var text);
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
