using APC.Core;
using APC.Data;
using APC.Site;
using DG.Tweening;
using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 분류기 움직임 (성 맵, 2026-12-24 사용자): 상자가 들어 있는 동안 꼭대기 손잡이와 기둥 스프링이 한 바퀴씩 돌고 별이 빨라지고, 내보낼 색 자리가 꽉 차면 모두 멈춘다.
    /// 부품 단계(`CastleWorks.SorterLevel`)만큼 빨라진다. `LandmarkSorter`가 붙이고 주입한다.
    /// R15: 원본 정적 단계 · CannonShow.Smoke → 주입. Update는 Ticker로.
    /// </summary>
    public sealed class SorterMotion : MonoBehaviour, IUpdate
    {
        TickSlot tick;
        [Inject] void BindTicker(Ticker ticker) => tick.Bind(ticker, this);
        [Inject] CastleWorks works;
        [Inject] CannonShow show;

        const float CheckInterval = 0.2f;
        const float CoughSeconds = 3f; // 부품이 없을 때 연기를 뱉는 간격 `임시`
        static readonly float[] Tempo = { 0.6f, 1f, 1.7f, 2.6f }; // 부품 단계마다 움직임 빠르기 `임시`

        LandmarkSorter sorter;
        Transform art;
        Tween spin;
        SorterStars stars;
        bool working;
        int level = -1;
        float nextCheck, nextCough;

        bool Main => sorter.Branch == CargoBranch.Main;

        void Awake()
        {
            sorter = GetComponent<LandmarkSorter>();
            art = transform.Find("Art");
            if (!Main) return; // 도는 부분은 메인 모델에만 있다
            stars = GetComponentInChildren<SorterStars>();
            // 꼭대기 손잡이(`Object001` 방울 · `Shape005` 막대)와 기둥 스프링 — 모델의 원점이 가운데 축이라 한 축에 묶어 돌린다.
            // 건물이 크기 0에서 커지는 중이라 월드 값을 지키며 옮기면 크기 0이 굳는다 — 로컬 값만 쓴다.
            var axis = new GameObject("Spin").transform;
            foreach (var t in art.GetComponentsInChildren<Transform>())
            {
                if (t.name is not ("Object001" or "Shape005" or "Spring001")) continue;
                if (axis.parent == null) axis.SetParent(t.parent, false);
                t.SetParent(axis, false);
            }
            // 한 벌만 되풀이하고 멈춤 · 빠르기만 바꾼다 — 상자마다 트윈을 걸지 않는다
            spin = axis.DOLocalRotate(new Vector3(0f, 360f, 0f), TurnSeconds, RotateMode.FastBeyond360).SetEase(Ease.Linear).SetLoops(-1).SetLink(gameObject).Pause();
            spin.OnStepComplete(() => { if (!working) spin.Pause(); });
        }

        const float TurnSeconds = 1.2f; // 한 바퀴 (부품 단계 1) `임시`

        void OnEnable() => tick.Start(this);

        void OnDisable() => tick.Stop(this);

        public void OnUpdate()
        {
            if (Time.time < nextCheck || works == null) return;
            nextCheck = Time.time + CheckInterval;
            if (level != works.SorterLevel) Fit(works.SorterLevel);
            var intake = sorter.Intake;
            var next = intake.Stored > 0 && (intake.BlockedItem() == null || intake.CanScan);
            if (next != working) SetWorking(next);
            if (!working || level > 0 || Time.time < nextCough) return;
            nextCough = Time.time + CoughSeconds;
            if (show != null) show.Smoke(art.position + Vector3.up * 2.6f, 1f);
        }

        void SetWorking(bool on)
        {
            working = on;
            if (working) spin?.Play(); // 멈추는 것은 한 바퀴를 마친 뒤 (OnStepComplete)
            SetStarTempo();
        }

        void SetStarTempo()
        {
            if (stars != null) stars.Tempo = working ? 1f + Tempo[level] : 1f;
        }

        /// <summary>부품 단계에 맞춘다: 빠르기. 오르는 순간 연기로 알린다.</summary>
        void Fit(int to)
        {
            var raised = level >= 0 && to > level;
            level = to;
            if (!Main) return; // 도는 부분 · 별은 메인에만
            spin.timeScale = Tempo[level];
            if (raised && show != null) show.Smoke(art.position + Vector3.up * 2f, 3f);
            SetStarTempo();
        }
    }
}
