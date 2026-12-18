using System.Collections.Generic;
using APC.Logistics;
using TMPro;
using UnityEngine;

namespace APC.UI
{
    /// <summary>
    /// 오브젝트 배치 화면 동안 시설 용량 글자(선반 · 팔레트 · 작업대 "10/90")를 숨긴다 (2026-12-15 사용자).
    /// 벨트 설치 화면의 이름 표시는 `conveyorBelt` 브랜치에 있다.
    /// </summary>
    public static class PlacementLabels
    {
        static readonly List<GameObject> hidden = new();

        public static void Enter(IEnumerable<SharedStorage> storages) // R3-1: 목록을 인자로
        {
            Exit();
            foreach (var shelf in Object.FindObjectsByType<Shelf>(FindObjectsSortMode.None)) Hide(shelf.CountLabel);
            if (storages != null) foreach (var storage in storages) Hide(storage.CountLabel);
        }

        public static void Exit()
        {
            foreach (var go in hidden) if (go != null) go.SetActive(true);
            hidden.Clear();
        }

        static void Hide(TMP_Text label)
        {
            if (label == null || !label.gameObject.activeSelf) return;
            label.gameObject.SetActive(false);
            hidden.Add(label.gameObject);
        }
    }
}
