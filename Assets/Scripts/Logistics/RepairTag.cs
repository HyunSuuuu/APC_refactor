using TMPro;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 고장 난 선반 위 표시 (UI 문서 16, GDD 7.6): 고장 = 깜빡이는 경고 아이콘 120, 수리 중 = 렌치 100 + 진행 게이지 300 × 36.
    /// 선반 프리팹 안에 꺼진 채 있고 `StorageRepair`가 켜고 끈다. 월드 스프라이트, 크기 1 = 문서 100px. 새 물류센터에서만.
    /// </summary>
    public sealed class RepairTag : MonoBehaviour, APC.Core.ILateUpdate
    {
        [SerializeField, Tooltip("고장 — 고치는 사람이 없을 때 켠다")] SpriteRenderer warning;
        [SerializeField, Tooltip("수리 중 — 렌치 + 게이지")] GameObject repair;
        [SerializeField, Tooltip("왼쪽부터 차는 막대 (Sliced)")] SpriteRenderer fill;
        [SerializeField, Tooltip("게이지 가운데 남은 초")] TMP_Text left;
        [SerializeField, Min(0.1f), Tooltip("경고 아이콘이 한 번 깜빡이는 시간 (초) `임시`")] float blink = 0.8f;
        [SerializeField, Range(0f, 1f), Tooltip("깜빡일 때 가장 옅은 정도 `임시`")] float faint = 0.2f;
        [SerializeField, Tooltip("이 화면 세로 절반(m)까지는 문서 크기 그대로, 더 멀면 줄인다 `임시`")] float fullSizeUntil = 9f;
        [SerializeField, Range(0.2f, 1f), Tooltip("가장 멀 때 크기 `임시`")] float smallest = 0.5f;

        const float FillWidth = 2.92f, FillHeight = 0.28f;
        const float Gap = 0.3f; // 선반 꼭대기에서 띄우는 거리 (m)

        [Inject] Visuals.Billboards billboards;
        [Inject] void BindTicker(APC.Core.Ticker ticker) => tick.Bind(ticker, this);
        APC.Core.TickSlot tick;

        Vector3 at;
        int shownLeft = -1;

        void OnEnable() => tick.Start(this);
        void OnDisable() => tick.Stop(this);

        /// <param name="top">선반 꼭대기 가운데 (월드).</param>
        public void Show(Vector3 top)
        {
            at = top + Vector3.up * Gap;
            SetProgress(false, 0f, 0);
            gameObject.SetActive(true);
        }

        public void Hide() => gameObject.SetActive(false);

        /// <param name="ratio">수리 진행 0 ~ 1.</param>
        /// <param name="seconds">남은 초.</param>
        public void SetProgress(bool repairing, float ratio, int seconds)
        {
            if (repair.activeSelf != repairing) repair.SetActive(repairing);
            if (warning.gameObject.activeSelf == repairing) warning.gameObject.SetActive(!repairing);
            if (!repairing) return;
            var width = Mathf.Max(FillHeight, FillWidth * Mathf.Clamp01(ratio)); // 둥근 끝이 찌그러지지 않는 가장 짧은 길이
            fill.size = new Vector2(width, FillHeight);
            var place = fill.transform.localPosition;
            place.x = (width - FillWidth) * 0.5f;
            fill.transform.localPosition = place;
            if (seconds == shownLeft) return;
            shownLeft = seconds;
            left.SetText("{0}초", seconds);
        }

        void APC.Core.ILateUpdate.OnLateUpdate()
        {
            if (!billboards.HasCamera) return;
            billboards.PlaceTag(transform, at, Shelf.LabelPull, fullSizeUntil, smallest);
            if (!warning.gameObject.activeSelf) return;
            var color = warning.color;
            color.a = Mathf.Lerp(faint, 1f, 0.5f + 0.5f * Mathf.Cos(Time.time / blink * 2f * Mathf.PI));
            warning.color = color;
        }
    }
}
