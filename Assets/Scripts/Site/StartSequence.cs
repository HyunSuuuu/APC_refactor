using System;
using System.Collections;
using System.Collections.Generic;
using APC.Characters;
using APC.Core;
using APC.Data;
using APC.Economy;
using DG.Tweening;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Site
{
    /// <summary>
    /// 시작 — 빈 땅에서 건물 세우기 (옛 GDD 9.6). SiteGrid 오브젝트에 붙는다 (SiteGrid.Awake보다 먼저 돌아야 함).
    /// ① 씬에 놓인 시작 모듈(isStartArea)을 모두 꺼 두고(SiteGrid.Park), 13칸 둘레에 공사 울타리(입구 칸만 트임) · 플레이어는 입구 앞 도로변.
    /// ② 발판을 하나씩: 건물 → 하차 1 → A보관 → 상차 1 → 사무실 (비용 EconomyConfig.StartBuildCost, XP 없음).
    ///    건물을 사면 플레이어가 선 칸부터 거리 순서로 칸이 열리며 바닥 · 쓰레기장이 팝 (안 지은 모듈 칸은 빈 바닥 자리표시).
    /// ③ 상차 1을 지으면 하차 트럭 시작(TrucksOpen), 사무실을 지으면 끝(OfficeBuilt): 저금통 · 파트 시계 · 레벨 건설 타일.
    /// 그 전엔 주운 돈이 바로 지갑으로 (Wallet.DirectToCash). 디버그 [시작 건너뛰기] = Skip.
    /// 이 컴포넌트가 없으면(또는 꺼져 있으면) 옛 Lv.1 시작 그대로.
    /// </summary>
    [DefaultExecutionOrder(-950)] // GameManager(-1000) 뒤, SiteGrid(0) 앞
    public sealed class StartSequence : MonoBehaviour
    {
        [Inject] APC.Core.Wallet wallet; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Economy.PartService partService; // R2-5

        /// <summary>사무실까지 다 지었는가. 시작 순서가 없으면 처음부터 true.</summary>
        public static bool OfficeBuilt { get; private set; } = true;

        /// <summary>하차 트럭이 와도 되는가 (상차 1을 지은 뒤).</summary>
        public static bool TrucksOpen { get; private set; } = true;

        readonly List<string> startIds = new();
        readonly List<ConstructionFence> fences = new();
        SiteGrid grid;
        SiteUnlocker unlocker;
        ExpansionPad pad;
        GameObject entranceGround;
        Transform player;
        Vector3 playerHome;
        Quaternion playerHomeRotation;
        int step = -1;

        public bool Running => this != null && !OfficeBuilt;

        /// <summary>
        /// 튜토리얼(M29-1, 시작 발판 없이 사무실만 지은 채 시작): 구역 · 선반을 다 놓을 때까지 파트 시계 · 트럭을 멈춘다.
        /// `OfficeBuilt` false = 튜토리얼 구간(첫 트럭만 · 튜토리얼 트럭 상자 5 · 레벨 건설 타일 없음), 같은 규칙을 빌려 쓴다.
        /// </summary>
        public static void HoldForTutorial()
        {
            OfficeBuilt = false;
            TrucksOpen = false;
        }

        /// <summary>튜토리얼: 구역 · 선반을 다 놓음 → 하차 트럭이 온다.</summary>
        public static void OpenTrucks() => TrucksOpen = true;

        /// <summary>튜토리얼 영수증을 확인했거나 튜토리얼이 끝남 → 보통 게임 (파트가 안 돌고 있으면 1파트).</summary>
        public static void ReleaseTutorial(PartService parts)
        {
            if (OfficeBuilt) return;
            OfficeBuilt = true;
            TrucksOpen = true;
            if (parts != null) parts.BeginFirstPart();
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            OfficeBuilt = true;
            TrucksOpen = true;
        }

        /// <summary>디버그 [시작 건너뛰기]: 시작 모듈을 모두 짓고 옛 Lv.1 시작 상태로 (플레이어 원래 자리).</summary>
        public void Skip()
        {
            if (!Running) return;
            StopAllCoroutines();
            if (pad != null) Destroy(pad.gameObject);
            pad = null;
            ClearFences();
            foreach (var id in startIds) grid.Unlock(id);
            grid.SetExtraWalkable(Array.Empty<Vector2Int>());
            if (entranceGround != null) Destroy(entranceGround);
            if (player != null) Teleport(playerHome, playerHomeRotation);
            Finish();
        }

        void Finish()
        {
            OfficeBuilt = true;
            TrucksOpen = true;
            wallet.DirectToCash = false;
            if (partService != null) partService.BeginFirstPart();
            if (unlocker != null) unlocker.Refresh(); // 이제 레벨 건설 타일 (B보관 …)
        }

        void ClearFences()
        {
            foreach (var fence in fences)
            {
                if (fence == null) continue;
                var t = fence.transform;
                t.DOKill();
                t.DOScale(0f, 0.2f).SetEase(Ease.InBack).SetLink(fence.gameObject).OnComplete(() => Destroy(t.gameObject));
            }
            fences.Clear();
        }

        void Teleport(Vector3 position, Quaternion rotation)
        {
            var controller = player.GetComponent<CharacterController>();
            if (controller != null) controller.enabled = false; // 켜져 있으면 위치가 되돌아간다
            player.SetPositionAndRotation(position, rotation);
            if (controller != null) controller.enabled = true;
        }
    }
}
