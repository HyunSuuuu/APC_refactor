using UnityEngine;
using VContainer;

namespace APC.Staff
{
    /// <summary>
    /// 지게차 구역 (M28-5, 기획 발표 PPT): 주차 자리(`spots`)에 **알바가 안 탄 지게차**가 서 있다 = 가진 대수(SiteExpansion.Forklifts) − 탄 알바 수. 열쇠 받은 알바가 와서 타고, 내릴 때 여기 세운다 (2026-12-10).
    /// 지게차 구역을 놓아야 컴퓨터 `구역` 탭에서 지게차를 살 수 있다. 지게차 운반 규칙(D 가구)은 그대로 — 기획 뒤.
    /// 지게차 모델(`forkliftModel`)은 자리마다 처음 한 번 만들어 켜고 끈다.
    /// **M53-4 (2026-12-15 사용자, GDD 4.2)**: 지게차 구역 모듈 삭제 → 오브젝트 상점 '지게차' = 이 컴포넌트가 붙은 주차 자리 1개 + 지게차 1대(2 × 3m).
    /// 대수 = 놓인 자리 수(`Count`), 서 있는 지게차 = 자리 수 − 탄 알바 수. 자리가 여러 개라 탈 때 · 세울 때 가장 가까운 자리.
    /// </summary>
    public sealed class ForkliftYard : MonoBehaviour
    {
        [Inject] APC.Data.GameDatabase database; // R2-5
        [SerializeField, Tooltip("주차 자리 (지게차가 서는 곳 · 방향)")] Transform[] spots;
        [SerializeField, Tooltip("서 있는 지게차 모델 (Prop Forklift)")] GameObject forkliftModel;
        [SerializeField, Tooltip("모델 재질 (M_Prop)")] Material material;

        GameObject parked; // 서 있는 지게차 모델 (자리 하나)

        internal const float ShadowSize = 2.4f; // 지게차 블롭 그림자 지름 (m) — 탄 알바와 같게
        const float BoardRadius = 2f; // 놓은 곳이 주차 지게차에서 이만큼 안 (m) `임시`

        // 놓인 주차 자리 (M53-4: 오브젝트 1개 = 자리 1 = 지게차 1대). 앞에서부터 FreeCount개가 '서 있는' 지게차 — 탈 때 · 세울 때 순서를 맞바꾼다
        static readonly System.Collections.Generic.List<ForkliftYard> all = new();

        bool closing;

        Transform Spot => spots != null && spots.Length > 0 ? spots[0] : transform;

        /// <summary>놓인 지게차 주차 자리 수 = 가진 지게차 대수 (M53-4, 옛 SiteExpansion.Forklifts 산 대수).</summary>
        public static int Count => all.Count;

        /// <summary>열쇠를 줄 수 있는 자리가 있는가.</summary>
        public static bool Open => all.Exists(y => !y.closing);

        /// <summary>보관함으로 치우려고 탄 지게차를 다 세우기를 기다리는 구역이 있는가 (ModulePanel이 그동안 [적용]을 막음).</summary>
        public static bool Closing => all.Exists(y => y.closing);

        /// <summary>그 모듈 안의 지게차 구역을 치우는 중으로 표시 — 열쇠를 못 주고, 다 세우면 ModulePanel이 치운다. 구역이 없으면 false.</summary>
        public static bool Close(Component module)
        {
            var yard = module != null ? module.GetComponentInChildren<ForkliftYard>(true) : null;
            if (yard == null) return false;
            yard.closing = true;
            return true;
        }

        void OnEnable() => all.Add(this);

        void OnDisable() => all.Remove(this);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => all.Clear();

        /// <summary>
        /// 알바를 주차 지게차 위에 놓음 (M38-3, GDD 5.1): ground 가까이 서 있는 지게차를 찾아 그 자리를 돌려준다.
        /// 그 자리가 서 있는 것 중 마지막이 되게 맞바꾼다 — 지게차 알바가 늘면 Update가 바로 그것을 끈다.
        /// </summary>
        public static bool TryBoard(Vector3 ground, out Transform spot)
        {
            spot = null;
            var index = Nearest(ground, BoardRadius * BoardRadius);
            if (index < 0) return false;
            spot = SwapToLastShown(index);
            return true;
        }

        /// <summary>지금 서 있는(아무도 안 탄) 지게차 수 = 자리 수 − 탄 알바 수 (열쇠, 2026-12-10).</summary>
        public static int FreeCount => Mathf.Max(0, all.Count - StaffWorker.CountRiding());

        /// <summary>
        /// 알바가 갈 주차 자리: board = from에서 가장 가까이 서 있는 지게차(없으면 **돌아올 지게차가 설 자리**에서 기다림 — 세울 자리와 같음, M56-8), 아니면 세울 빈 자리(서 있는 것 다음).
        /// 자리가 없으면 false.
        /// </summary>
        public static bool TryGetSpot(bool board, Vector3 from, out Transform spot)
        {
            spot = null;
            if (all.Count == 0) return false;
            var shownNow = Mathf.Min(FreeCount, all.Count);
            var nearest = board ? NearestShown(from, shownNow) : -1;
            spot = all[nearest >= 0 ? nearest : Mathf.Min(shownNow, all.Count - 1)].Spot;
            return true;
        }

        /// <summary>
        /// 탈 때 (2026-12-10 사용자): ground에서 가장 가까이 서 있는 지게차 자리를 서 있는 것 중 마지막과 맞바꿔 돌려준다 — 탄 뒤 Update가 그것을 끈다.
        /// 서 있는 지게차가 없으면 null.
        /// </summary>
        public static Transform ClaimForBoard(Vector3 ground)
        {
            var index = NearestShown(ground, Mathf.Min(FreeCount, all.Count));
            return index < 0 ? null : SwapToLastShown(index);
        }

        static Transform SwapToLastShown(int index)
        {
            var last = Mathf.Min(FreeCount, all.Count) - 1;
            (all[index], all[last]) = (all[last], all[index]);
            return all[last].Spot;
        }

        /// <summary>서 있는 자리(0 ~ count−1) 중 ground에서 가장 가까운 것. 없으면 −1.</summary>
        static int NearestShown(Vector3 ground, int count)
        {
            var index = -1;
            var best = float.MaxValue;
            for (var i = 0; i < count; i++)
            {
                var d = all[i].Spot.position - ground;
                d.y = 0f;
                if (d.sqrMagnitude >= best) continue;
                best = d.sqrMagnitude;
                index = i;
            }
            return index;
        }

        /// <summary>알바를 놓으면 탈 수 있는 주차 지게차마다 바닥 사각형 (StaffDragger 표시) — 판정 원(BoardRadius)에 꼭 들어가는 크기라 안쪽은 늘 탄다.</summary>
        public static System.Collections.Generic.IEnumerable<Rect> BoardRects()
        {
            var side = BoardRadius * Mathf.Sqrt(2f);
            for (var i = 0; i < Mathf.Min(FreeCount, all.Count); i++)
            {
                var p = all[i].Spot.position;
                yield return new Rect(p.x - side * 0.5f, p.z - side * 0.5f, side, side);
            }
        }

        /// <summary>ground 가까이 주차 지게차가 있는가 (StaffDragger 표시용 — TryBoard와 달리 아무것도 안 바꾼다).</summary>
        public static bool CanBoard(Vector3 ground) => Nearest(ground, BoardRadius * BoardRadius) >= 0;

        static int Nearest(Vector3 ground, float maxSqr)
        {
            var index = NearestShown(ground, Mathf.Min(FreeCount, all.Count));
            if (index < 0) return -1;
            var d = all[index].Spot.position - ground;
            d.y = 0f;
            return d.sqrMagnitude < maxSqr ? index : -1;
        }

        void Update()
        {
            if (forkliftModel == null) return;
            var on = all.IndexOf(this) < FreeCount; // 서 있는 것 = 목록 앞쪽 (탄 알바 수만큼 빠짐)
            if (on && parked == null)
            {
                parked = Core.Spawn.Instantiate(forkliftModel, Spot, false);
                foreach (var r in parked.GetComponentsInChildren<Renderer>())
                {
                    if (material != null) r.sharedMaterial = material;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; // 타고 나가면 구운 그림자가 남는다 → 블롭으로 (2026-12-14 사용자)
                }
                Visuals.BlobShadow.Attach(parked, ShadowSize);
                Core.FacilityPop.Play(parked.transform, database.Logistics.FacilityPopDuration);
            }
            if (parked != null && parked.activeSelf != on) parked.SetActive(on);
        }
    }
}
