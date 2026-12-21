using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;
using VContainer;

namespace APC.Staff
{
    /// <summary>
    /// 휴게실 쓰레기 줍기 · 버리기 (씬 서비스, 옛 RestTrash 정적 목록 · 풀 — 남김 다시 고치기).
    /// 플레이어 손에 든 쓰레기(맨 아래부터) · 모델별로 꺼 둔 쓰레기 풀(최적화 3차 C7)을 갖는다.
    /// </summary>
    public sealed class RestTrashCarry
    {
        readonly IObjectResolver resolver;
        readonly List<RestTrash> held = new(); // 0 = 맨 아래
        readonly Dictionary<GameObject, Stack<RestTrash>> pool = new(); // 모델 → 버려서 꺼 둔 쓰레기

        public RestTrashCarry(IObjectResolver resolver) => this.resolver = resolver;

        /// <summary>플레이어가 들고 있는 쓰레기 수 (플레이어 한 명).</summary>
        public int Carried => held.Count;

        /// <summary>쓰레기 하나를 소파(parent) 앞에 남긴다 — 풀에 있으면 다시 쓴다.</summary>
        public RestTrash Spawn(Transform parent, GameObject model, Vector3 position, float scale)
        {
            // 소파 자식 — 옮기거나 돌리면 쓰레기도 같이 간다 (2026-12-11 사용자 → M53-6 소파)
            var rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * model.transform.rotation;
            RestTrash piece = null;
            if (pool.TryGetValue(model, out var pooled))
                while (piece == null && pooled.Count > 0) piece = pooled.Pop(); // 지워진 것은 건너뜀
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
                foreach (var c in go.GetComponentsInChildren<Collider>()) Object.Destroy(c);
                foreach (var r in go.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                piece = go.AddComponent<RestTrash>();
                piece.model = model;
                resolver.Inject(piece); // 코드로 붙임 — Instantiate 때 주입은 이 컴포넌트 전이라 직접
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

        /// <summary>주운 쓰레기를 손 위에 얹는다 — 놓일 높이(손 기준) 반환.</summary>
        internal float Pick(RestTrash piece)
        {
            var y = 0f;
            foreach (var p in held) y += p.height;
            held.Add(piece);
            return y;
        }

        /// <summary>든 쓰레기를 모두 버렸다 (쓰레기통) — 위에서부터 하나씩 target으로 날아가 사라진다.</summary>
        public void ClearCarried(Vector3 target)
        {
            for (var i = held.Count - 1; i >= 0; i--)
            {
                var piece = held[i];
                if (piece == null) continue;
                var t = piece.transform;
                t.DOKill();
                t.SetParent(null, true);
                var delay = (held.Count - 1 - i) * 0.04f;
                t.DOJump(target, 1f, 1, 0.3f).SetDelay(delay).SetLink(piece.gameObject);
                t.DOScale(0f, 0.3f).SetDelay(delay).SetEase(Ease.InQuad).SetLink(piece.gameObject).OnComplete(() => Release(piece));
            }
            held.Clear();
        }

        /// <summary>쓰레기통에 버린 뒤: 지우지 않고 꺼서 같은 모델 풀에 둔다 — 다음 Spawn이 다시 씀 (전엔 Instantiate · Destroy).</summary>
        void Release(RestTrash piece)
        {
            if (piece == null) return;
            piece.gameObject.SetActive(false);
            if (!pool.TryGetValue(piece.model, out var pooled)) pool[piece.model] = pooled = new Stack<RestTrash>();
            pooled.Push(piece);
        }

        static Vector3 Div(Vector3 a, Vector3 b) => new(a.x / Mathf.Max(1e-4f, b.x), a.y / Mathf.Max(1e-4f, b.y), a.z / Mathf.Max(1e-4f, b.z));
    }
}
