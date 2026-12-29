using System.Collections.Generic;
using Unity.Profiling;
using UnityEngine;
using VContainer.Unity;

namespace APC.Visuals
{
    /// <summary>
    /// 카메라를 보는 월드 글자 · 머리 위 표시를 한 곳에서 돌린다 (R9-5). 옛: `Billboard`마다 LateUpdate에서 `Camera.main`을 찾고 회전 · 위치를 매 프레임 썼다(337개).
    /// 카메라 방향은 프레임마다 한 번 읽고(`Facing` · `Forward` …), 글자는 회전 · 위치가 실제로 달라질 때만 transform에 쓴다.
    /// 모든 LateUpdate(카메라 이동 `CameraRig` 포함) 뒤에 돈다 (VContainer PostLateTick). 머리 위 표시(`StressGauge` · `ForkliftWaitBubble` · `ScanIndicator`)도 같은 방향을 쓴다.
    /// </summary>
    public sealed class Billboards : IPostLateTickable
    {
        static readonly ProfilerMarker Marker = new("Billboards.PostLateTick");
        readonly List<Billboard> boards = new();
        readonly LabelSpread spread;
        Transform cameraTransform;
        Camera view;
        int frame = -1;

        public Billboards(LabelSpread spread) => this.spread = spread;

        /// <summary>이번 프레임 카메라 회전 (카메라가 없으면 identity) — 머리 위 표시가 같은 값을 쓴다.</summary>
        public Quaternion Facing { get; private set; } = Quaternion.identity;
        public Vector3 Forward { get; private set; } = Vector3.forward;
        public Vector3 Right { get; private set; } = Vector3.right;
        public Vector3 Up { get; private set; } = Vector3.up;

        /// <summary>카메라를 찾았나 (없으면 돌리지 않는다 — 옛과 같게).</summary>
        public bool HasCamera => Refresh();

        /// <summary>
        /// 크기 1 = UI 문서 100px(1080 기준)로 만든 월드 표시를 `at`에 놓고 카메라를 보게 한다. 화면 세로 절반이 `fullSizeUntil`보다 멀면 `smallest`배까지 줄인다.
        /// `pull`만큼 카메라 쪽으로 당겨 상자에 가리지 않게 한다 (정사영이라 크기 그대로). `HasCamera`일 때만 부른다.
        /// </summary>
        public void PlaceTag(Transform tag, Vector3 at, float pull, float fullSizeUntil, float smallest)
        {
            var half = view.orthographicSize;
            var pixel = 2f * half / Screen.height * Mathf.Min(Screen.width, Screen.height) / 1080f; // 문서 1px의 월드 크기
            tag.localScale = Vector3.one * (100f * pixel * Mathf.Clamp(fullSizeUntil / half, smallest, 1f));
            tag.SetPositionAndRotation(at - Forward * pull, Facing);
        }

        internal void Add(Billboard board)
        {
            if (board.slot >= 0) return;
            board.slot = boards.Count;
            boards.Add(board);
        }

        // 빈자리는 맨 뒤 것으로 메운다 — 글자끼리 순서는 뜻이 없다 (밀어내기 목록은 LabelSpread가 따로 가짐)
        internal void Remove(Billboard board)
        {
            var i = board.slot;
            if (i < 0) return;
            var last = boards.Count - 1;
            if (i != last)
            {
                boards[i] = boards[last];
                boards[i].slot = i;
            }
            boards.RemoveAt(last);
            board.slot = -1;
        }

        public int Count => boards.Count;

        bool Refresh()
        {
            if (frame == Time.frameCount) return cameraTransform != null;
            frame = Time.frameCount;
            if (cameraTransform == null)
            {
                var cam = Camera.main;
                if (cam == null) return false;
                view = cam;
                cameraTransform = cam.transform;
            }
            Facing = cameraTransform.rotation;
            Forward = Facing * Vector3.forward;
            Right = Facing * Vector3.right;
            Up = Facing * Vector3.up;
            return true;
        }

        void IPostLateTickable.PostLateTick()
        {
            using var _ = Marker.Auto();
            if (!Refresh()) return;
            spread?.Tick(cameraTransform); // 0.2초마다 밀어내기 다시 (옛: 밀어내는 글자마다 불렀고 안에서 걸렀다)
            var step = Time.unscaledDeltaTime;
            for (var i = 0; i < boards.Count; i++) boards[i].Face(this, step);
        }
    }
}
