using APC.Core;
using DG.Tweening;
using UnityEngine;
using VContainer;

namespace APC.Site
{
    /// <summary>
    /// 한 가지 일만 하는 구역 건물 (성 맵, 2026-12-23): 앞 발판에 돈을 내면 강화된다.
    /// 휴식 공간 = 알바 이동 속도, 알바 교육장 = 한 번에 드는 수, 설비 수리소 = 분류기 부품(`MachinePart`)을 팔고 플레이어가 끼우면 분류 속도. 값은 `FullMapConfig` `임시`.
    /// R15: 원본 정적 단계 · 배율 → `CastleWorks`(씬 서비스). 플레이어 · 발판 프리팹은 주입.
    /// </summary>
    public sealed class ZoneBuilding : MonoBehaviour
    {
        public enum Kind { Rest, Training, Workshop }

        [SerializeField] Kind kind;
        [SerializeField, Tooltip("강화할 때 튀는 모습")] Transform art;
        [SerializeField, Tooltip("발판 자리 (로컬)")] Vector3 padSpot = new(0f, 0f, -4.5f);

        [Inject] CastleWorks works;
        [Inject] CannonShow show;
        [Inject] SiteGrid siteGrid;
        [Inject] Data.GameDatabase database;
        [Inject] Characters.PlayerMover player;

        void Start()
        {
            if (kind == Kind.Workshop) StartCoroutine(SpawnPad()); // 휴게실 · 교육장 3번 강화는 없앴다 (N0-3). 분류기 부품은 N2-5에서 분류기 메뉴로 옮긴다
        }

        int Level => works.Level(kind);

        string Title => kind switch
        {
            Kind.Rest => "알바 이동 속도 +",
            Kind.Training => $"알바 드는 수 {works.StaffCarry} → {works.StaffCarry + 1}",
            _ => works.SorterLevel == 1 ? "엔진" : "로켓",
        };

        /// <summary>플레이어가 비켜야 다음 발판이 나온다 (`LockedLandmark`와 같은 까닭).</summary>
        System.Collections.IEnumerator SpawnPad()
        {
            var parts = kind == Kind.Workshop;
            if (parts) yield return new WaitUntil(() => !works.PartWaiting && works.SorterLevel > 0); // 끼운 뒤 다음 것
            if (Level >= works.Prices.Length) yield break;
            yield return new WaitUntil(() => (player.transform.position - transform.TransformPoint(padSpot)).sqrMagnitude > 2.5f * 2.5f);
            var pad = Spawn.Instantiate(siteGrid.GetComponent<SiteUnlocker>().PadPrefab, transform); // 주입 (발판도 상호작용 구역)
            pad.transform.localPosition = padSpot;
            pad.transform.rotation = Quaternion.identity;
            pad.Setup(null, Title, works.Prices[Level]);
            pad.Purchased += Upgrade;
            if (parts)
            {
                var sample = MachinePart.Build(works.SorterLevel + 1, pad.transform, show.Paint); // 무엇을 사는지 그림으로
                sample.localPosition = new Vector3(0f, 2.2f, 0f);
                sample.localScale *= 0.6f;
            }
            FacilityPop.Play(pad.transform, database.Logistics.FacilityPopDuration);
        }

        void Upgrade()
        {
            if (kind == Kind.Workshop) works.DropSorterPart(transform.TransformPoint(padSpot + Vector3.back * 2.5f));
            else works.Raise(kind);
            art.DOKill(true);
            art.DOPunchScale(Vector3.one * 0.15f, 0.5f, 6, 0.5f).SetLink(gameObject);
            StartCoroutine(SpawnPad());
        }

        /// <summary>디버그 [최종 형태]: 돈 없이 끝까지.</summary>
        public void DebugMax()
        {
            StopAllCoroutines();
            foreach (var pad in GetComponentsInChildren<Interaction.PurchasePad>()) Destroy(pad.gameObject);
            if (kind != Kind.Workshop) return;
            works.ClearParts();
            works.Raise(kind, works.Prices.Length);
        }
    }
}
