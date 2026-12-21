using APC.Cameras;
using APC.Controls;
using UnityEngine;
using UnityEngine.InputSystem;
using Touch = UnityEngine.InputSystem.EnhancedTouch.Touch;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace APC.UI
{
    /// <summary>
    /// 벨트 설치 화면의 손가락 · 마우스 (R6-2, 옛 BeltPlacer.ReadPointer · PressAt · DragTo).
    /// 시작 자리나 그리던 끝을 잡고 끌면 그리기(`BeltDraft.Drawing`, 가장자리면 화면이 따라감), 다른 바닥을 끌면 화면 이동, 짧게 누르면 그 자리 누르기.
    /// PC: 이동 = 미리보기, 휠 = 줌. 모바일: 두 손가락 = 이동 · 줌.
    /// </summary>
    sealed class BeltPointer
    {
        readonly CameraRig rig;
        readonly BeltDraft draft;
        readonly float dragThreshold;
        readonly System.Func<Vector2, bool> tryBeginStroke;

        Vector2 pressPosition;
        bool pressOverUi;
        bool dragging;
        bool multiTouch;

        public BeltPointer(CameraRig rig, BeltDraft draft, float dragThreshold, System.Func<Vector2, bool> tryBeginStroke)
        {
            this.rig = rig;
            this.draft = draft;
            this.dragThreshold = dragThreshold;
            this.tryBeginStroke = tryBeginStroke;
        }

        public void Reset() => dragging = multiTouch = pressOverUi = false;

        public void EndStroke()
        {
            draft.Drawing = dragging = false;
            if (rig != null) rig.EndDragPan();
        }

        /// <summary>끌던 미리보기는 버리고 고정한 점까지만 남긴다.</summary>
        public void CancelStroke()
        {
            draft.CancelStroke();
            EndStroke();
            draft.ShowPoints();
        }

        public void Read(out Vector2? hover, out Vector2? click)
        {
            hover = null;
            click = null;
            if (Touchscreen.current != null && Touch.activeTouches.Count > 0) // 터치 장치가 없으면 EnhancedTouch를 부르지 않음 (PointerInput과 같음)
            {
                var touches = Touch.activeTouches;
                var allEnding = true;
                foreach (var t in touches) allEnding &= t.phase is TouchPhase.Ended or TouchPhase.Canceled;
                if (touches.Count >= 2)
                {
                    if (draft.Drawing) CancelStroke(); // 그리다가 두 번째 손가락 = 화면 이동 · 줌
                    multiTouch = true;
                    var a = touches[0];
                    var b = touches[1];
                    var now = (a.screenPosition + b.screenPosition) * 0.5f;
                    rig.PanTopDown(now - (a.delta + b.delta) * 0.5f, now);
                    var before = Vector2.Distance(a.screenPosition - a.delta, b.screenPosition - b.delta);
                    var after = Vector2.Distance(a.screenPosition, b.screenPosition);
                    if (before > 1f && after > 1f) rig.ZoomTopDown(before / after);
                }
                else if (!multiTouch)
                {
                    var t = touches[0];
                    if (t.phase == TouchPhase.Began) PressAt(t.screenPosition);
                    else DragTo(t.screenPosition - t.delta, t.screenPosition);
                    if (t.phase == TouchPhase.Canceled) CancelStroke();
                    if (draft.Drawing) hover = t.screenPosition;
                    if (t.phase == TouchPhase.Ended && !pressOverUi && (draft.Drawing || !dragging)) click = t.screenPosition;
                }
                if (allEnding) multiTouch = false;
                return;
            }

            var mouse = Mouse.current;
            if (mouse == null || Application.isMobilePlatform) return; // 휴대폰의 가상 마우스가 손을 뗀 뒤 미리보기를 엉뚱한 곳으로 끌지 않게
            var position = mouse.position.ReadValue();
            var button = mouse.leftButton;
            if (button.wasPressedThisFrame) PressAt(position);
            else if (button.isPressed) DragTo(position - mouse.delta.ReadValue(), position);
            if (button.wasReleasedThisFrame && !pressOverUi && (draft.Drawing || !dragging)) click = position;
            if (button.wasReleasedThisFrame && !draft.Drawing) dragging = false;
            var overUi = UiHitTest.IsOverUi(position);
            if (draft.Drawing || (!dragging && !overUi)) hover = position;
            var scroll = mouse.scroll.ReadValue().y;
            if (!overUi && !Mathf.Approximately(scroll, 0f)) rig.ZoomTopDown(scroll > 0f ? 0.9f : 1.1f);
        }

        void PressAt(Vector2 position)
        {
            pressPosition = position;
            draft.Drawing = dragging = false;
            pressOverUi = UiHitTest.IsOverUi(position);
        }

        /// <summary>누른 채 움직임: 벨트 시작 자리나 그리던 끝을 잡았으면 그리기(가장자리면 화면이 따라감), 아니면 화면 이동.</summary>
        void DragTo(Vector2 from, Vector2 position)
        {
            if (pressOverUi) return;
            if (!dragging)
            {
                if ((position - pressPosition).magnitude <= Mathf.Max(dragThreshold, Screen.dpi * 0.08f)) return; // 약 2mm — 손가락은 눌러도 조금 흔들린다
                dragging = true;
                draft.Drawing = tryBeginStroke(pressPosition);
                from = pressPosition;
            }
            if (draft.Drawing) rig.DragEdgePan(position);
            else rig.PanTopDown(from, position);
        }
    }
}
