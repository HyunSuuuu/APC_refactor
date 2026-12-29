using System.Collections.Generic;
using APC.Logistics;
using UnityEngine;

namespace APC.UI
{
    /// <summary>
    /// 오브젝트 배치 화면 동안 시설 용량 글자(선반 · 팔레트 · 작업대 "10/90")와 고장 · 알바 스트레스 표시를 숨긴다 (2026-12-15 사용자).
    /// 벨트 설치 화면의 이름 표시는 `conveyorBelt` 브랜치에 있다.
    /// </summary>
    public sealed class PlacementLabels // 씬 서비스 (옛 정적 클래스 + Find — 남김 다시 고치기)
    {
        readonly List<GameObject> hidden = new();
        readonly Core.Registry<Shelf> shelves;
        readonly Core.Registry<SharedStorage> storages;
        readonly Core.Registry<Staff.StaffWorker> workers;

        public PlacementLabels(Core.Registry<Shelf> shelves, Core.Registry<SharedStorage> storages, Core.Registry<Staff.StaffWorker> workers)
        {
            this.shelves = shelves;
            this.storages = storages;
            this.workers = workers;
        }

        public void Enter()
        {
            Exit();
            foreach (var shelf in shelves)
            {
                Hide(shelf.CountLabel != null ? shelf.CountLabel.gameObject : null);
                Hide(shelf.RepairTag != null ? shelf.RepairTag.gameObject : null);
            }
            foreach (var storage in storages) Hide(storage.CountLabel != null ? storage.CountLabel.gameObject : null);
            foreach (var worker in workers) Hide(worker.StressTag != null ? worker.StressTag.gameObject : null);
        }

        public void Exit()
        {
            foreach (var go in hidden) if (go != null) go.SetActive(true);
            hidden.Clear();
        }

        void Hide(GameObject go)
        {
            if (go == null || !go.activeSelf) return;
            go.SetActive(false);
            hidden.Add(go);
        }
    }
}
