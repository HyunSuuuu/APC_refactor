using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

namespace APC.Controls
{
    /// <summary>화면 좌표가 UI 위인지 판정한다. UI 위에서 시작한 터치는 조이스틱·카메라가 무시한다 (GDD 3.1).</summary>
    public static class UiHitTest
    {
        static readonly List<RaycastResult> Results = new();
        static readonly List<Func<Vector2, bool>> Areas = new();
        static PointerEventData eventData;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => Areas.Clear();

        /// <summary>
        /// EventSystem에 안 잡히는 화면 영역(IMGUI 디버그 메뉴 등)을 더한다 (R5-2: 옛 `DebugMenu.ContainsScreenPoint` 직접 호출 —
        /// Game 층이 Debug 층을 모르게 Debug가 스스로 등록한다). 같은 판정을 두 번 더하지 않는다.
        /// </summary>
        public static void AddArea(Func<Vector2, bool> contains)
        {
            if (!Areas.Contains(contains)) Areas.Add(contains);
        }

        public static void RemoveArea(Func<Vector2, bool> contains) => Areas.Remove(contains);

        /// <param name="screenPosition">Input System 화면 좌표 (왼쪽 아래 원점, px)</param>
        public static bool IsOverUi(Vector2 screenPosition)
        {
            foreach (var contains in Areas)
                if (contains(screenPosition)) return true;

            var eventSystem = EventSystem.current;
            if (eventSystem == null) return false;

            if (eventData == null || eventData.currentInputModule != eventSystem.currentInputModule)
                eventData = new PointerEventData(eventSystem);

            eventData.position = screenPosition;
            Results.Clear();
            eventSystem.RaycastAll(eventData, Results);
            return Results.Count > 0;
        }
    }
}
