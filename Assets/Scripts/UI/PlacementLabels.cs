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
    public sealed class PlacementLabels // 씬 서비스 (옛 정적 클래스 + Find — 남김 다시 고치기)
    {
        readonly List<GameObject> hidden = new();
        readonly Core.Registry<Shelf> shelves;
        readonly Core.Registry<SharedStorage> storages;

        public PlacementLabels(Core.Registry<Shelf> shelves, Core.Registry<SharedStorage> storages)
        {
            this.shelves = shelves;
            this.storages = storages;
        }

        public void Enter()
        {
            Exit();
            foreach (var shelf in shelves) Hide(shelf.CountLabel);
            foreach (var storage in storages) Hide(storage.CountLabel);
        }

        public void Exit()
        {
            foreach (var go in hidden) if (go != null) go.SetActive(true);
            hidden.Clear();
        }

        void Hide(TMP_Text label)
        {
            if (label == null || !label.gameObject.activeSelf) return;
            label.gameObject.SetActive(false);
            hidden.Add(label.gameObject);
        }
    }
}
