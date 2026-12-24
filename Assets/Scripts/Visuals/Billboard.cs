using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace APC.Visuals
{
    /// <summary>
    /// 월드 글자(수량, 이름 등)가 항상 카메라를 향하게 한다. R9-5: 매 프레임 일은 `Billboards`(씬 서비스 하나)가 한다 — 켜진 동안 그 목록에 든다.
    /// 코드로 붙일 때는 `Billboard.AddTo(go)` (주입까지).
    /// </summary>
    public sealed class Billboard : MonoBehaviour
    {
        Billboards system;
        bool wanted; // 켜졌는데 아직 주입 전이면 주입 때 든다 (Registration과 같은 규칙)
        internal int slot = -1;
        Vector3 basePosition; // 부모 로컬 — 당기기 전 자리
        float pull;

        // 서로 겹치지 않게 미는 글자 (KeepApart) — 목록 · 밀기는 씬 서비스 LabelSpread
        const float NudgeSpeed = 8f;    // 밀려나는 빠르기 (초당 m) `임시`
        LabelSpread spread;
        internal TMP_Text label;
        Vector2 nudge; // 화면 오른쪽 · 위로 민 거리 (m)
        internal Vector2 nudgeGoal;

        /// <summary>
        /// 놓인 자리에서 카메라 쪽으로 이만큼(m) 당겨 그린다 — 높이 쌓인 상자에 가리지 않게 (보관 수량 글자, 2026-12-09 `임시`).
        /// 정사영 카메라라 크기는 그대로.
        /// </summary>
        public float PullToCamera
        {
            get => pull;
            set
            {
                if (pull <= 0f) basePosition = transform.localPosition;
                pull = value;
                if (pull <= 0f) transform.localPosition = basePosition;
            }
        }

        /// <summary>놓인 높이(부모 로컬 y)를 바꾼다 — 당기는 중이면 transform을 직접 옮겨도 다음 프레임에 옛 자리로 돌아간다 (선반 강화 뒤 용량 글자가 1단계 높이에 남던 버그, 2026-12-13).</summary>
        public void SetHeight(float y)
        {
            if (pull <= 0f) basePosition = transform.localPosition;
            basePosition.y = y;
            if (pull <= 0f) transform.localPosition = basePosition;
        }

        /// <summary>이 글자를 다른 KeepApart 글자와 화면에서 겹치지 않게 민다 (선반 · 파레트 용량, 2026-12-14 사용자). PullToCamera와 같이 쓴다.</summary>
        public void KeepApart(TMP_Text text, LabelSpread labels)
        {
            if (labels == null) return; // 컨테이너 없는 씬 — 밀지 않음
            if (spread == null) (spread = labels).Add(this);
            label = text;
        }

        void OnDestroy() => spread?.Remove(this);

        [VContainer.Inject]
        void BindSystem(Billboards target)
        {
            system = target;
            if (wanted) target?.Add(this);
        }

        void OnEnable()
        {
            wanted = true;
            system?.Add(this);
        }

        void OnDisable()
        {
            wanted = false;
            system?.Remove(this);
        }

        /// <summary>코드로 만든 글자에 붙이고 주입한다 (AddComponent만 하면 목록에 안 든다).</summary>
        public static Billboard AddTo(GameObject go)
        {
            var board = go.AddComponent<Billboard>();
            Core.Spawn.Resolver?.Inject(board);
            return board;
        }

        /// <summary>겹친 네모를 적게 겹친 쪽 축으로 반씩 밀어낸다. 순서 · 자리가 같으면 결과도 같다 (떨리지 않음).</summary>
        public static void Separate(List<Rect> rects)
        {
            // shortcut: 모든 쌍 비교, 글자가 수백 개로 늘면 화면 칸으로 나눠 비교
            for (var pass = 0; pass < 16; pass++)
            {
                var moved = false;
                for (var i = 0; i < rects.Count; i++)
                for (var k = i + 1; k < rects.Count; k++)
                {
                    var a = rects[i];
                    var b = rects[k];
                    var x = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin);
                    var y = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin);
                    if (x <= 0.001f || y <= 0.001f) continue;
                    var push = x < y
                        ? new Vector2(a.center.x < b.center.x ? x : -x, 0f) * 0.5f
                        : new Vector2(0f, a.center.y < b.center.y ? y : -y) * 0.5f;
                    a.center -= push;
                    b.center += push;
                    rects[i] = a;
                    rects[k] = b;
                    moved = true;
                }
                if (!moved) return;
            }
        }

        internal Vector3 Anchor => transform.parent != null ? transform.parent.TransformPoint(basePosition) : basePosition;

        // Billboards가 프레임마다 (카메라 방향은 거기서 한 번). 같은 값이면 쓰지 않는다 — transform을 쓰면 렌더러 · 자식이 매번 다시 계산된다
        internal void Face(Billboards view, float unscaledStep)
        {
            if (label != null && !label.enabled) return; // 줌아웃 때 숨긴 용량 글자 (원본)
            var t = transform;
            if (pull <= 0f)
            {
                if (t.rotation != view.Facing) t.rotation = view.Facing;
                return;
            }
            var position = Anchor - view.Forward * pull;
            if (label != null)
            {
                nudge = Vector2.MoveTowards(nudge, nudgeGoal, NudgeSpeed * unscaledStep);
                position += view.Right * nudge.x + view.Up * nudge.y;
            }
            t.GetPositionAndRotation(out var oldPosition, out var oldRotation);
            if (oldRotation != view.Facing || (oldPosition - position).sqrMagnitude > 1e-10f) t.SetPositionAndRotation(position, view.Facing);
        }
    }
}
