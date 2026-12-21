using System.Collections.Generic;
using APC.Cameras;
using APC.Controls;
using UnityEngine;
using UnityEngine.InputSystem;

namespace APC.UI
{
    /// <summary>
    /// 배치 화면의 손가락 · 마우스 (R6-3, 옛 ObjectPlacer.Update 입력 부분): 누른 순간 오브젝트 위면 고르고 끌기, 빈 곳이면 카메라 이동,
    /// 두 손가락 · 휠 = 줌. UI 위에서 시작한 손가락은 지도에 안 씀.
    /// </summary>
    sealed class ObjectPointer
    {
        readonly ObjectEditor editor;
        readonly float wheelZoom;
        readonly HashSet<int> uiPointers = new();
        readonly List<PointerSample> drag = new(2);

        public ObjectPointer(ObjectEditor editor, float wheelZoom)
        {
            this.editor = editor;
            this.wheelZoom = wheelZoom;
        }

        public void Clear() => uiPointers.Clear();

        public void Read(CameraRig rig)
        {
            drag.Clear();
            var released = false;
            foreach (var pointer in PointerInput.Active)
            {
                if (pointer.Phase == UnityEngine.InputSystem.TouchPhase.Began && UiHitTest.IsOverUi(pointer.Position)) uiPointers.Add(pointer.Id);
                if (pointer.IsEnding)
                {
                    released |= !uiPointers.Contains(pointer.Id);
                    uiPointers.Remove(pointer.Id);
                    continue;
                }
                if (!uiPointers.Contains(pointer.Id)) drag.Add(pointer);
            }
            if (released && drag.Count == 0) editor.EndDrag();
            if (drag.Count == 1)
            {
                // 누른 순간: 오브젝트 위면 고르고 끌기, 빈 곳이면 고르기 풀고 카메라 (2단계)
                if (drag[0].Phase == UnityEngine.InputSystem.TouchPhase.Began) editor.Press(drag[0].Position);
                if (editor.DraggingObject) editor.DragTo(drag[0].Position);
                else if (drag[0].Delta.sqrMagnitude > 0f) rig.PanTopDown(drag[0].PreviousPosition, drag[0].Position);
            }
            else if (drag.Count >= 2)
            {
                var before = Vector2.Distance(drag[0].PreviousPosition, drag[1].PreviousPosition);
                var now = Vector2.Distance(drag[0].Position, drag[1].Position);
                if (before > 1f && now > 1f) rig.ZoomTopDown(before / now);
            }
            var mouse = Mouse.current;
            if (mouse != null && !UiHitTest.IsOverUi(mouse.position.ReadValue()))
            {
                var scroll = mouse.scroll.ReadValue().y;
                if (!Mathf.Approximately(scroll, 0f)) rig.ZoomTopDown(scroll > 0f ? 1f / wheelZoom : wheelZoom);
            }
        }
    }
}
