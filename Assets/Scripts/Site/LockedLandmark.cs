using System.Collections;
using APC.Core;
using APC.Data;
using DG.Tweening;
using UnityEngine;

namespace APC.Site
{
    /// <summary>돈을 내고 여는 랜드마크 (전체 맵: 기차역 · 냉동 · 온실). 처음엔 회색, 차례가 되면 앞에 발판이 나온다.</summary>
    public abstract class LockedLandmark : MonoBehaviour
    {
        [SerializeField, Tooltip("열리기 전 회색으로 칠할 모습")] Transform art;
        [SerializeField, Tooltip("열리기 전 재질")] Material lockedMaterial;
        [SerializeField, Tooltip("열리면 켜지는 것")] GameObject[] openParts;
        [SerializeField, Tooltip("발판 자리 (로컬). 첫 번째 = 열기")] protected Vector3[] padSpots;

        [VContainer.Inject] protected FullMap fullMap; // 전체 맵 씬에만 놓인다 (R14: 옛 FullMap.Instance)
        [VContainer.Inject] protected SiteGrid siteGrid;
        [VContainer.Inject] Characters.PlayerMover playerMover;
        [VContainer.Inject] GameDatabase database;

        protected FullMapConfig Config => fullMap.Config;

        Renderer[] renderers;
        Material[] openMaterials;
        Transform player;

        public bool Unlocked { get; private set; }

        protected abstract string Title { get; }
        protected abstract int Price { get; }
        /// <summary>열린 뒤 알림창 문장 (UI 문서 12).</summary>
        protected abstract string OpenedMessage { get; }

        /// <summary>발판이 나와도 되는 차례인가.</summary>
        protected virtual bool Ready => true;

        /// <summary>발판 없이 놓자마자 열린다 (새 물류센터: 상점에서 이미 값을 냈다).</summary>
        protected virtual bool OpensFree => false;

        protected abstract void Opened();

        IEnumerator Start()
        {
            player = playerMover.transform;
            renderers = art.GetComponentsInChildren<Renderer>();
            openMaterials = System.Array.ConvertAll(renderers, r => r.sharedMaterial);
            if (!OpensFree) foreach (var r in renderers) r.sharedMaterial = lockedMaterial;
            foreach (var part in openParts) part.SetActive(false);
            if (OpensFree)
            {
                yield return new WaitForSeconds(0.1f); // 배치 화면(멈춘 시간)에서 저장한 뒤
                Unlock();
                yield break;
            }
            yield return new WaitUntil(() => Ready);
            SpawnPad(0, Title, Price, Unlock, true);
        }

        protected void SpawnPad(int spot, string title, int price, System.Action bought, bool opens = false) => StartCoroutine(SpawnWhenClear(spot, title, price, bought, opens));

        /// <summary>플레이어가 그 자리에서 비켜야 새 발판이 나온다 — 서 있는 채로 다음 것까지 사지 않게.</summary>
        IEnumerator SpawnWhenClear(int spot, string title, int price, System.Action bought, bool opens)
        {
            var at = transform.TransformPoint(padSpots[spot]);
            yield return new WaitUntil(() => (player.position - at).sqrMagnitude > 2.5f * 2.5f);
            var pad = Spawn.Instantiate(siteGrid.GetComponent<SiteUnlocker>().PadPrefab, transform); // 주입 (발판도 상호작용 구역)
            pad.transform.localPosition = padSpots[spot];
            pad.transform.rotation = Quaternion.identity; // 글자는 늘 카메라 쪽
            pad.Setup(null, title, price);
            if (opens) pad.SetOpensSpace(OpenedMessage, renderers);
            pad.Purchased += bought;
            FacilityPop.Play(pad.transform, database.Logistics.FacilityPopDuration);
        }

        /// <summary>디버그 [최종 형태]: 돈 없이 열고 끝까지 강화한다. 발판은 남기지 않는다.</summary>
        public void DebugMax()
        {
            Unlock();
            StopAllCoroutines(); // 나올 차례를 기다리던 발판
            foreach (var pad in GetComponentsInChildren<Interaction.PurchasePad>()) Destroy(pad.gameObject);
            Maxed();
        }

        protected virtual void Maxed() { }

        internal void Unlock()
        {
            if (Unlocked) return;
            Unlocked = true;
            for (var i = 0; i < renderers.Length; i++) renderers[i].sharedMaterial = openMaterials[i];
            art.DOPunchScale(Vector3.one * 0.15f, 0.5f, 6, 0.5f).SetLink(gameObject);
            foreach (var part in openParts) part.SetActive(true);
            Opened();
        }
    }
}
