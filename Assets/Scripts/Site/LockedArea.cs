using System.Collections;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using DG.Tweening;
using UnityEngine;
using VContainer;

namespace APC.Site
{
    /// <summary>
    /// 잠긴 구역 (N2-3, GDD 4.5): 첫 상차 게이트를 놓으면 그 옆 벽 자리에 자물쇠와 돈 발판이 생긴다. 값(`CenterConfig.LockedAreaPrice`)은 나눠 내도 된다.
    /// 다 내면 `CenterShop.AreaOpen` — 두 번째 상차 게이트부터 살 수 있고 파랑이 열린다. 자리는 게이트를 따라다니고, 다른 물건이 서면 옆 빈자리로 비킨다.
    /// 새 물류센터에만 있다.
    /// </summary>
    public sealed class LockedArea : MonoBehaviour
    {
        const float Step = 7f;                             // 게이트 6m + 벽 한 칸 (GDD 4.5)
        const float PadIn = 2f, LockOut = 0.2f, LockHeight = 2.5f; // 발판은 안쪽, 자물쇠는 벽 쪽에 떠서 돈다 `임시`
        const float LookEvery = 0.4f, ClearOf = 2.5f;      // 자리 다시 보기 (초) · 서 있는 채로 돈이 빠지지 않게 비켜야 나온다 (m)
        const float PadHalf = 1.1f;                        // 돈 발판 2.2m의 절반
        static readonly Vector2 GateSize = new(4f, 6f);

        [Inject] GameDatabase database;
        [Inject] SiteGrid grid;
        [Inject] CenterShop shop;
        [Inject] INotices notices;
        [Inject] Characters.PlayerMover player;
        [Inject] Registry<PlacedObject> placed;

        CenterRules rules;
        ExpansionPad pad;
        Transform model;
        readonly List<Rect> solids = new();

        /// <summary>돈 발판 (게이트가 없거나 열었으면 null · 꺼짐).</summary>
        public ExpansionPad Pad => pad;

        public static LockedArea Create(IObjectResolver resolver)
        {
            var area = new GameObject("LockedArea").AddComponent<LockedArea>();
            resolver.Inject(area);
            area.rules = new CenterRules(area.database, area.placed);
            return area;
        }

        IEnumerator Start()
        {
            var wait = new WaitForSeconds(LookEvery);
            while (true)
            {
                yield return wait;
                if (Look()) yield break;
            }
        }

        /// <summary>자리를 맞춘다. 이미 열렸으면 치우고 true.</summary>
        bool Look()
        {
            Transform gate = null;
            solids.Clear();
            foreach (var obj in placed)
            {
                if (!obj.gameObject.activeInHierarchy || !database.Center.Buildings.TryGet(obj.Id, out var row)) continue;
                if (row.afterArea) shop.AreaOpen = true; // [최종 형태]처럼 뒤의 것이 이미 놓였다
                if (gate == null && CenterShop.IsLoadGate(row)) gate = obj.transform;
                var item = rules.Describe(obj.Id, obj.transform, obj.transform.position, obj.transform.eulerAngles.y);
                solids.Add(CenterMove.Move(item.Solid, item.At));
            }
            if (shop.AreaOpen)
            {
                if (pad != null && pad.enabled) Destroy(pad.gameObject);
                if (model != null) Destroy(model.gameObject);
                Destroy(gameObject);
                return true;
            }
            var show = grid.TryGetOpenRect(out var land) && gate != null;
            if (show)
            {
                var at = SpotBeside(land, gate.position, solids);
                var padAt = at + Vector3.left * PadIn;
                if (pad == null)
                {
                    if ((player.transform.position - padAt).sqrMagnitude < ClearOf * ClearOf) return false;
                    Build();
                }
                if ((pad.transform.position - padAt).sqrMagnitude > 0.0001f)
                {
                    pad.transform.position = padAt;
                    model.position = at + new Vector3(LockOut, LockHeight, 0f);
                }
            }
            if (pad == null) return false;
            pad.gameObject.SetActive(show);
            model.gameObject.SetActive(show);
            return false;
        }

        void Build()
        {
            pad = Spawn.Instantiate(grid.GetComponent<SiteUnlocker>().PadPrefab, transform); // 주입 (발판도 상호작용 구역)
            pad.name = "LockedAreaPad";
            pad.Setup(null, "잠긴 구역\n<size=70%>돈 넣기</size>", database.Center.LockedAreaPrice);
            pad.Purchased += Open;
            FacilityPop.Play(pad.transform, database.Logistics.FacilityPopDuration);
            model = Instantiate(database.Center.LockModel, transform).transform;
            model.DORotate(new Vector3(0f, 360f, 0f), 6f, RotateMode.LocalAxisAdd).SetEase(Ease.Linear).SetLoops(-1).SetLink(model.gameObject);
        }

        void Open()
        {
            shop.AreaOpen = true; // 다음 Look이 남은 것을 치운다
            var opened = model;
            model = null;
            opened.SetParent(null);
            DOTween.Kill(opened);
            DOTween.Sequence().Append(opened.DOPunchScale(Vector3.one * 0.35f, 0.35f, 6, 0.5f)).Append(opened.DOScale(0f, 0.25f).SetEase(Ease.InBack))
                .SetLink(opened.gameObject).OnComplete(() => Destroy(opened.gameObject));
            notices.Show("새로운 공간 개방", "두 번째 상차 게이트를 놓을 수 있어요!\n파랑 게이트와 선반도 상점에 열렸어요.");
        }

        /// <summary>게이트 옆 벽 자리 중 가장 가까운 빈 곳 (게이트 하나 + 안쪽 돈 발판이 들어갈 만큼). 아래쪽 먼저 — 시퀀스의 둘째 상차 게이트 자리(위쪽은 보관 구역). 벽이 다 찼으면 게이트 안쪽 앞.</summary>
        public static Vector3 SpotBeside(Rect land, Vector3 gate, IReadOnlyList<Rect> solids)
        {
            for (var step = 1; step * Step < land.height; step++)
            for (var side = -1; side <= 1; side += 2)
            {
                var z = gate.z + side * step * Step;
                var body = Rect.MinMaxRect(gate.x - PadIn - PadHalf, z - GateSize.y * 0.5f, gate.x + GateSize.x * 0.5f, z + GateSize.y * 0.5f);
                if (body.yMin < land.yMin || body.yMax > land.yMax) continue;
                var free = true;
                foreach (var solid in solids) free &= !solid.Overlaps(body);
                if (free) return new Vector3(gate.x, 0f, z);
            }
            return new Vector3(gate.x - GateSize.x, 0f, gate.z);
        }
    }
}
