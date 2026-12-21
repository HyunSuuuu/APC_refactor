using System.Collections.Generic;
using UnityEngine;

namespace APC.Visuals
{
    /// <summary>
    /// 서로 겹치지 않게 미는 월드 글자 목록 (씬 서비스, 옛 Billboard 정적 목록 — 남김 다시 고치기).
    /// 직교 카메라라 줌은 상관없고, 글자 폭 · 시점 회전 · 선반 이동만 자리를 바꾼다 → 매 프레임 안 풀고 0.2초마다.
    /// </summary>
    public sealed class LabelSpread
    {
        const float SpreadInterval = 0.2f;
        const float SpreadGap = 0.12f; // 글자 사이 (m) `임시`

        readonly List<Billboard> apart = new();
        readonly List<Billboard> shown = new();
        readonly List<Rect> boxes = new();
        float nextSpread;

        internal void Add(Billboard board) => apart.Add(board);
        internal void Remove(Billboard board) => apart.Remove(board);

        /// <summary>그릴 때마다 불림 — 0.2초가 지났으면 다시 민다.</summary>
        internal void Tick(Transform cam)
        {
            if (Time.unscaledTime < nextSpread) return;
            nextSpread = Time.unscaledTime + SpreadInterval;
            shown.Clear();
            boxes.Clear();
            foreach (var board in apart)
            {
                board.nudgeGoal = Vector2.zero;
                if (!board.isActiveAndEnabled || !board.label.enabled || string.IsNullOrEmpty(board.label.text)) continue;
                var bounds = board.label.textBounds;
                var scale = board.transform.lossyScale;
                var size = new Vector2(bounds.size.x * scale.x + SpreadGap, bounds.size.y * scale.y + SpreadGap);
                var anchor = board.Anchor;
                var center = new Vector2(Vector3.Dot(anchor, cam.right) + bounds.center.x * scale.x, Vector3.Dot(anchor, cam.up) + bounds.center.y * scale.y);
                board.nudgeGoal = -center;
                shown.Add(board);
                boxes.Add(new Rect(center - size * 0.5f, size));
            }
            Billboard.Separate(boxes);
            for (var i = 0; i < shown.Count; i++) shown[i].nudgeGoal += boxes[i].center;
        }
    }
}
