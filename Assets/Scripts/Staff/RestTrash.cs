using APC.Logistics;
using DG.Tweening;
using UnityEngine;
using VContainer;

namespace APC.Staff
{
    /// <summary>
    /// 쓰레기 1개 (2026-12-10 사용자): 다 쉰 알바가 남긴다 (RestArea.DropTrash). **M53-6**: 앉았던 소파 앞에, 그 소파(`Owner`) 자식 · 목록으로 (옛 M49: 휴게실 바닥 무작위).
    /// 플레이어가 `PickupRadius` 안을 지나가면 저절로 주워 `Carried`에 더한다 → 쓰레기통(TrashBinZone)에 버린다.
    /// **M44-5 (규칙 1210)**: 상자를 들고 있으면 줍지 않고, 한 번에 `MaxCarried`(임시)까지. 쓰레기를 들고 있으면 상자를 못 든다 (Interactor.CanPickOrigin).
    /// 주운 쓰레기는 택배처럼 손(운반 스택 바닥)에 쌓인다 (2026-12-11, 머리 위 개수 글자 삭제).
    /// </summary>
    public sealed class RestTrash : MonoBehaviour
    {
        APC.Core.Registration<RestTrash> registration; // 켜진 동안 Registry<RestTrash>에 (옛 Find — 남김 다시 고치기)
        [Inject] void BindRegistry(APC.Core.Registry<RestTrash> registry) => registration.Bind(registry, this);

        [Inject] APC.Core.Registry<APC.Logistics.CashCollector> cashCollectors; // R3-1
        const float PickupRadius = 1.2f; // `임시`
        public const int MaxCarried = 10; // 플레이어가 한 번에 드는 쓰레기 `임시` (M44-5)

        static readonly System.Collections.Generic.List<RestTrash> Held = new(); // 0 = 맨 아래
        static readonly System.Collections.Generic.Dictionary<GameObject, System.Collections.Generic.Stack<RestTrash>> Pool = new(); // 모델 → 버려서 꺼 둔 쓰레기 (최적화 3차 C7)

        bool picked;
        float height;            // 쌓을 때 한 칸 높이 (모델 크기)
        Quaternion baseRotation; // 모델 기본 자세 (눕힌 각도)
        GameObject model;        // 풀 열쇠

        /// <summary>남긴 소파 (주우면 그 소파 목록에서 빠짐).</summary>
        internal RestSeat Owner { get; set; }

        /// <summary>플레이어가 들고 있는 쓰레기 수 (플레이어 한 명).</summary>
        public static int Carried { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            Carried = 0;
            Held.Clear();
            Pool.Clear();
        }

        internal static RestTrash Spawn(Transform parent, GameObject model, Vector3 position, float scale)
        {
            // 소파 자식 — 옮기거나 돌리면 쓰레기도 같이 간다 (2026-12-11 사용자 → M53-6 소파)
            var rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * model.transform.rotation;
            RestTrash piece = null;
            if (Pool.TryGetValue(model, out var pooled))
                while (piece == null && pooled.Count > 0) piece = pooled.Pop(); // 씬이 바뀌어 지워진 것은 건너뜀
            GameObject go;
            if (piece != null)
            {
                go = piece.gameObject;
                go.transform.DOKill();
                go.transform.SetParent(parent, true);
                go.transform.SetPositionAndRotation(position, rotation);
                go.SetActive(true);
                piece.picked = false;
            }
            else
            {
                go = Core.Spawn.Instantiate(model, position, rotation, parent);
                go.name = "RestTrash";
                foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
                foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                piece = go.AddComponent<RestTrash>();
                piece.model = model;
            }
            go.transform.localScale = Vector3.one; // 부모 크기를 빼고 맞춘다
            go.transform.localScale = Div(model.transform.localScale * scale, go.transform.lossyScale);
            piece.Owner = null;
            piece.baseRotation = model.transform.rotation;
            var bounds = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in go.GetComponentsInChildren<Renderer>()) bounds.Encapsulate(r.bounds);
            piece.height = Mathf.Max(0.05f, bounds.size.y);
            go.transform.DOPunchScale(Vector3.one * 0.3f, 0.3f, 6, 0.5f).SetLink(go);
            return piece;
        }

        void Update()
        {
            if (picked || cashCollectors.Count == 0) return;
            var player = cashCollectors[0];
            if (Carried >= MaxCarried) return;
            var offset = player.transform.position - transform.position;
            offset.y = 0f;
            if (offset.sqrMagnitude > PickupRadius * PickupRadius) return; // 거리 먼저 — GetComponent는 반경 안에서만 (최적화 3차 C5)
            var stack = player.GetComponent<CarryStack>();
            if (stack != null && stack.Count.CurrentValue > 0) return; // 상자를 든 채로는 안 주움

            picked = true;
            if (Owner != null) Owner.RemoveTrash(this);
            Owner = null;
            // 택배처럼 손(운반 스택 바닥) 위에 쌓는다 (2026-12-11 사용자)
            var anchor = stack != null ? stack.Anchor : player.transform;
            var y = 0f;
            foreach (var piece in Held) y += piece.height;
            Held.Add(this);
            SetCarried(Held.Count);
            transform.DOKill();
            transform.SetParent(anchor, true);
            transform.DOLocalJump(new Vector3(0f, y, 0f), 1f, 1, 0.3f).SetLink(gameObject);
            var localBase = Quaternion.Inverse(anchor.rotation) * baseRotation;
            transform.DOLocalRotateQuaternion(Quaternion.Euler(0f, Random.Range(-25f, 25f), 0f) * localBase, 0.3f).SetLink(gameObject);
        }

        /// <summary>든 쓰레기를 모두 버렸다 (쓰레기통) — 위에서부터 하나씩 target으로 날아가 사라진다.</summary>
        public static void ClearCarried(Vector3 target)
        {
            for (var i = Held.Count - 1; i >= 0; i--)
            {
                var piece = Held[i];
                if (piece == null) continue;
                var t = piece.transform;
                t.DOKill();
                t.SetParent(null, true);
                var delay = (Held.Count - 1 - i) * 0.04f;
                t.DOJump(target, 1f, 1, 0.3f).SetDelay(delay).SetLink(piece.gameObject);
                t.DOScale(0f, 0.3f).SetDelay(delay).SetEase(Ease.InQuad).SetLink(piece.gameObject).OnComplete(piece.Release);
            }
            Held.Clear();
            SetCarried(0);
        }

        /// <summary>쓰레기통에 버린 뒤: 지우지 않고 꺼서 같은 모델 풀에 둔다 — 다음 Spawn이 다시 씀 (최적화 3차 C7, 전엔 Instantiate · Destroy).</summary>
        void Release()
        {
            gameObject.SetActive(false);
            if (!Pool.TryGetValue(model, out var pooled)) Pool[model] = pooled = new System.Collections.Generic.Stack<RestTrash>();
            pooled.Push(this);
        }

        static Vector3 Div(Vector3 a, Vector3 b) => new(a.x / Mathf.Max(1e-4f, b.x), a.y / Mathf.Max(1e-4f, b.y), a.z / Mathf.Max(1e-4f, b.z));

        // 머리 위 개수 글자는 뺌 — 손에 쌓인 쓰레기로 보임 (2026-12-11 사용자)
        static void SetCarried(int value) => Carried = value;

        void OnEnable() => registration.Enable(this);
        void OnDisable() => registration.Disable(this);
    }
}
