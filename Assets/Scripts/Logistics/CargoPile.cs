using System;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using DG.Tweening;
using UnityEngine;

namespace APC.Logistics
{
    /// <summary>
    /// 시설에 쌓인 화물 목록 + 배치 연출. 공용 보관소 · 선반 등이 쓴다.
    /// 들어올 때는 포물선으로 자기 칸에 착지하고, 중간이 빠지면 뒤 화물들이 앞 칸으로 당겨진다.
    /// </summary>
    public sealed class CargoPile
    {
        readonly Transform root;
        readonly Func<int, Vector3> slotPosition;
        readonly List<Cargo> items = new();
        readonly Func<CarryConfig> config; // 쓸 때 읽는다 — 주인이 주입받기 전에 만들 수 있어서 (R2-5: 옛 GameManager.Instance)

        public CargoPile(Transform root, Func<int, Vector3> slotPosition, Func<CarryConfig> config)
        {
            this.root = root;
            this.slotPosition = slotPosition;
            this.config = config;
        }

        public List<Cargo> Items => items; // 읽기만 한다 — 구체 타입은 foreach 열거자 박싱을 없애려고 (알바 판단마다, 2026-11-26)
        public int Count => items.Count;

        /// <summary>이 순번부터는 모델을 숨긴다 (0 = 모두 보임). 개수 · 집기는 그대로 — 분류 테이블 한 줄 탑 (2026-12-13).</summary>
        public int VisibleMax { get; set; }

        bool Hidden(int index) => VisibleMax > 0 && index >= VisibleMax;

        CarryConfig Config => config();

        public void Add(Cargo cargo) => Add(cargo, Config.JumpPower, Config.FlyDuration);

        /// <summary>튀는 높이 · 비행 시간을 직접 정해 쌓는다 (황금 트럭 금 쏟기).</summary>
        public void Add(Cargo cargo, float jumpPower, float flyDuration)
        {
            items.Add(cargo);
            var config = Config;
            var t = cargo.transform;
            t.DOKill();
            t.SetParent(root, true);
            cargo.LandedAt = Time.time + flyDuration;
            t.DOLocalJump(slotPosition(items.Count - 1), jumpPower, 1, flyDuration)
                .OnComplete(() =>
                {
                    if (Hidden(items.IndexOf(cargo))) cargo.Visual.gameObject.SetActive(false); // 날아가는 모습은 보이고 앉으면 숨김
                    else cargo.Punch(config.LandPunch, config.LandPunchDuration);
                });
            t.DOLocalRotateQuaternion(Quaternion.identity, flyDuration);
        }

        /// <summary>빼낸 화물은 받는 쪽이 옮긴다.</summary>
        public Cargo RemoveAt(int index)
        {
            var cargo = items[index];
            items.RemoveAt(index);
            cargo.SetCut(false);
            cargo.transform.DOKill();
            cargo.Visual.localPosition = Vector3.zero; // 넘침 휘청 · 우겨넣은 기울기 되돌림 (StorageOverflow · Shelf)
            cargo.Visual.localRotation = Quaternion.identity;
            cargo.Visual.gameObject.SetActive(true);

            var duration = Config.ReflowDuration;
            for (var i = index; i < items.Count; i++)
            {
                var t = items[i].transform;
                t.DOKill();
                t.localRotation = Quaternion.identity;
                t.DOLocalMove(slotPosition(i), duration).SetEase(Ease.OutQuad);
                if (VisibleMax > 0) items[i].Visual.gameObject.SetActive(!Hidden(i));
            }
            return cargo;
        }
    }
}
