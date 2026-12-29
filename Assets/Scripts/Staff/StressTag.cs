using APC.Site;
using TMPro;
using UnityEngine;
using VContainer;

namespace APC.Staff
{
    /// <summary>
    /// 알바 머리 위 스트레스 표시 (UI 문서 15, GDD 10.5): 표정 100 + 게이지 120 × 18, 위에 짧은 글(`지침` · `₩ n일`). 알바 프리팹 안에 있고 늘 보인다.
    /// 월드 스프라이트라 크기는 1 = 문서 100px로 만들고, 화면에서 문서 크기가 되게 카메라 넓이에 맞춰 키운다.
    /// 새 물류센터에서만 — 다른 씬은 옛 막대(`StressGauge`) 그대로.
    /// </summary>
    public sealed class StressTag : MonoBehaviour, APC.Core.ILateUpdate
    {
        [SerializeField] StaffWorker worker;
        [SerializeField, Tooltip("보이는 부분 전체 (하늘을 날 때 끈다)")] GameObject body;
        [SerializeField, Tooltip("편함 · 보통 · 힘듦 — 하나만 켠다")] GameObject[] faces;
        [SerializeField, Tooltip("왼쪽부터 차는 막대 (Sliced)")] SpriteRenderer fill;
        [SerializeField, Tooltip("표정 위 글 칸 — 글이 있을 때만 켠다")] GameObject noteBox;
        [SerializeField] TMP_Text note;
        [SerializeField, Tooltip("왼쪽 = 스트레스 0, 오른쪽 = 가득")] Gradient colors;
        [SerializeField, Range(0f, 1f), Tooltip("여기부터 보통 표정 `임시`")] float sosoFrom = 0.4f;
        [SerializeField, Range(0f, 1f), Tooltip("여기부터 힘든 표정 `임시`")] float badFrom = 0.75f;
        [SerializeField, Tooltip("이 화면 세로 절반(m)까지는 문서 크기 그대로, 더 멀면 줄인다 `임시`")] float fullSizeUntil = 9f;
        [SerializeField, Range(0.2f, 1f), Tooltip("가장 멀 때 크기 `임시`")] float smallest = 0.4f;
        [SerializeField, Tooltip("발에서 머리 위까지 (m) `임시`")] float lift = 2.2f;

        const float FillWidth = 1.12f, FillHeight = 0.1f;
        const float Pull = 8f; // 든 상자에 가리지 않게 카메라 쪽으로 (정사영이라 크기 그대로, `임시`)

        [Inject] Visuals.Billboards billboards;
        [Inject] void BindTicker(APC.Core.Ticker ticker) => tick.Bind(ticker, this);
        APC.Core.TickSlot tick;

        float shown = -1f;
        int noted; // 보이는 글: 0 = 없음, −1 = 지침, n = 일급이 밀린 날 수

        void OnEnable() => tick.Start(this);
        void OnDisable() => tick.Stop(this);

        void APC.Core.ILateUpdate.OnLateUpdate()
        {
            if (!worker.fullMap.IsCenter())
            {
                gameObject.SetActive(false);
                return;
            }
            var show = !worker.Commute.Flying && billboards.HasCamera;
            if (body.activeSelf != show) body.SetActive(show);
            if (!show) return;
            Place();
            var stress = worker.Stress;
            ShowRatio(stress.Max > 0f ? Mathf.Clamp01(stress.Value / stress.Max) : 0f);
            ShowNote(worker.Tired ? -1 : worker.Duty.UnpaidDays);
        }

        void Place()
        {
            var half = Camera.main.orthographicSize;
            var pixel = 2f * half / Screen.height * Mathf.Min(Screen.width, Screen.height) / 1080f; // 문서 1px의 월드 크기
            transform.localScale = Vector3.one * (100f * pixel * Mathf.Clamp(fullSizeUntil / half, smallest, 1f));
            var owner = worker.transform;
            transform.SetPositionAndRotation(owner.position + Vector3.up * (lift * owner.lossyScale.y) - billboards.Forward * Pull, billboards.Facing);
        }

        void ShowRatio(float ratio)
        {
            if (Mathf.Approximately(ratio, shown)) return;
            shown = ratio;
            var face = ratio >= badFrom ? 2 : ratio >= sosoFrom ? 1 : 0;
            for (var i = 0; i < faces.Length; i++) faces[i].SetActive(i == face);
            fill.enabled = ratio > 0f;
            var width = Mathf.Max(FillHeight, FillWidth * ratio); // 둥근 끝이 찌그러지지 않는 가장 짧은 길이
            fill.size = new Vector2(width, FillHeight);
            var at = fill.transform.localPosition;
            at.x = (width - FillWidth) * 0.5f;
            fill.transform.localPosition = at;
            fill.color = colors.Evaluate(ratio);
        }

        void ShowNote(int key)
        {
            if (key == noted) return;
            noted = key;
            noteBox.SetActive(key != 0);
            if (key < 0) note.text = "지침";
            else if (key > 0) note.SetText("₩ {0}일", key);
        }
    }
}
