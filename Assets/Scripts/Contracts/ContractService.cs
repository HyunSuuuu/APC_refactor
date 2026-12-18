using System.Collections;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Contracts
{
    /// <summary>
    /// 회사 입고 (GDD 6.3). 계약 시스템은 삭제했다 (2026-11-13): 회사는 **입고 시작 레벨이 되면 자동으로** 들어온다.
    /// 들어오면 ① 입고 트럭이 그 회사도 고르기 시작하고(가중치, StockBalancer) ② 그 회사 주문이 생기기 시작한다 (OrderService가 OnContracted를 구독).
    /// `Contracted` · `OnContracted` 이름은 기존 구독자를 위해 그대로 둔다 (= 입고 중인 회사). 씬에 하나 둔다.
    /// </summary>
    public sealed class ContractService : MonoBehaviour
    {
        [Inject] APC.Core.LevelProgress levelProgress; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5

        readonly List<CompanyDefinition> contracted = new();
        readonly Subject<CompanyDefinition> contractedSubject = new();

        /// <summary>입고가 시작된 회사 (레벨 순).</summary>
        public IReadOnlyList<CompanyDefinition> Contracted => contracted;
        public bool HasAnyContract => contracted.Count > 0;

        /// <summary>회사 입고가 시작될 때마다 그 회사를 보낸다.</summary>
        public Observable<CompanyDefinition> OnContracted => contractedSubject;

        IEnumerator Start()
        {
            // 한 프레임 기다린다: 구독자(OrderService · PartService)가 Start에서 OnContracted를 구독한 뒤에 Lv.1 회사를 보낸다.
            yield return null;
            levelProgress.Level.Subscribe(Activate).AddTo(this);
        }

        void OnDestroy()
        {
            contractedSubject.Dispose();
        }

        void Activate(int level)
        {
            foreach (var company in database.Companies)
            {
                if (company.UnlockLevel > level || contracted.Contains(company)) continue;
                contracted.Add(company);
                contractedSubject.OnNext(company);
            }
        }
    }
}
