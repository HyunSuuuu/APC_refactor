using System.Collections.Generic;
using APC.Core;
using APC.Data;
using DG.Tweening;
using UnityEngine;
using UnityEngine.Pool;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 분류기 유리 안을 떠다니는 별 (2026-12-29 사용자): 입구에 든 상자 수만큼 그 상자 색으로 늘고 줄며, 유리 · 바닥 · 가운데 기둥에 부딪히면 튕긴다.
    /// 상자가 쉴 새 없이 드나들어 별은 풀에서 꺼내 쓴다. 물리 없이 이 Update 하나가 모두 옮긴다. 이 오브젝트의 자리 = 유리 공의 가운데.
    /// </summary>
    public sealed class SorterStars : MonoBehaviour, IUpdate
    {
        [SerializeField, Tooltip("별을 세는 입구 더미")] SharedStorage intake;
        [SerializeField, Tooltip("별 프리팹 (가운데가 원점)")] GameObject starPrefab;
        [SerializeField, Min(1), Tooltip("가장 많이 보이는 수 — 상자가 더 많아도 여기까지 `임시`")] int max = 30;
        [SerializeField, Tooltip("별 가운데가 다니는 공 반지름 (유리 안쪽 − 별 반지름)")] float shell = 1.42f;
        [SerializeField, Tooltip("별 가운데가 내려가는 가장 낮은 높이 (로컬 y)")] float floor = -0.45f;
        [SerializeField, Tooltip("가운데 기둥에서 떨어지는 거리")] float pole = 0.55f;
        [SerializeField, Tooltip("떠다니는 빠르기 (m/초) `임시`")] float speed = 0.9f;

        const float CheckInterval = 0.2f, GrowSeconds = 0.35f, ShrinkSeconds = 0.15f;
        const float FlySeconds = 0.6f; // 상자가 투입구까지 나는 시간 — 닿을 때 별이 생긴다

        struct Star
        {
            public Transform Body;
            public ItemDefinition Item;
            public Vector3 At, Velocity;
            public float Spin;
        }

        TickSlot tick;
        [Inject] void BindTicker(Ticker ticker) => tick.Bind(ticker, this);

        readonly List<Star> stars = new();
        readonly Dictionary<ItemDefinition, ObjectPool<Transform>> pools = new(); // 색마다 — 재질은 만들 때 한 번만 넣는다 (컷아웃이 바꿔 끼운 재질을 덮지 않게)
        readonly List<Material> tinted = new();
        readonly List<ItemDefinition> wanted = new();
        static readonly int HueTurnId = Shader.PropertyToID("_HueTurn"), SaturationId = Shader.PropertyToID("_HueTurnSaturation"), BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color StarColor = new Color32(250, 150, 150, 255); // 별 그림의 색 (텍스처에서 잼) — 별 그림을 바꾸면 같이 고친다
        float nextCheck;

        /// <summary>빠르기 배율 — 분류하는 동안 빨라진다 (`SorterMotion`).</summary>
        public float Tempo { get; set; } = 1f;

        ObjectPool<Transform> PoolOf(ItemDefinition item)
        {
            if (pools.TryGetValue(item, out var pool)) return pool;
            // 별 그림 색 → 상자 색: 색상은 돌리고 채도 · 밝기는 곱한다. 셰이더가 선형 색으로 계산하므로 선형으로 잰다
            var material = new Material(starPrefab.GetComponentInChildren<Renderer>().sharedMaterial);
            Color.RGBToHSV(StarColor.linear, out var fromHue, out var fromSaturation, out var fromValue);
            Color.RGBToHSV(item.TapeColor.linear, out var hue, out var saturation, out var value);
            material.SetFloat(HueTurnId, Mathf.Repeat(hue - fromHue, 1f) * 360f);
            material.SetFloat(SaturationId, saturation / fromSaturation);
            var bright = value / fromValue;
            material.SetColor(BaseColorId, new Color(bright, bright, bright).gamma);
            tinted.Add(material);
            return pools[item] = new ObjectPool<Transform>(
                () =>
                {
                    var star = Instantiate(starPrefab, transform).transform;
                    star.GetComponentInChildren<Renderer>().sharedMaterial = material;
                    return star;
                },
                star => star.gameObject.SetActive(true),
                star => star.gameObject.SetActive(false),
                star => { if (star != null) Destroy(star.gameObject); }, defaultCapacity: max, maxSize: max * 2);
        }

        void OnEnable() => tick.Start(this);

        void OnDisable() => tick.Stop(this);

        void OnDestroy()
        {
            foreach (var material in tinted) Destroy(material);
        }

        public void OnUpdate()
        {
            if (Time.time >= nextCheck)
            {
                nextCheck = Time.time + CheckInterval;
                wanted.Clear();
                for (var i = 0; i < Mathf.Min(intake.Stored, max); i++)
                    if (intake.Pile[i].Item is { } item) wanted.Add(item);
                for (var i = stars.Count - 1; i >= 0; i--)
                    if (!wanted.Remove(stars[i].Item)) RemoveAt(i); // 그 색 상자가 나갔다
                foreach (var item in wanted) Add(item); // 남은 것 = 아직 별이 없는 상자
            }
            var step = Time.deltaTime * Tempo;
            for (var i = 0; i < stars.Count; i++)
            {
                var star = stars[i];
                star.At = Bounce(star.At + star.Velocity * step, ref star.Velocity);
                star.Body.localPosition = star.At;
                star.Body.localRotation = Quaternion.Euler(0f, star.Spin * step, 0f) * star.Body.localRotation;
                stars[i] = star;
            }
        }

        Vector3 Bounce(Vector3 at, ref Vector3 velocity)
        {
            if (at.sqrMagnitude > shell * shell)
            {
                var outward = at.normalized;
                at = outward * shell;
                if (Vector3.Dot(velocity, outward) > 0f) velocity = Vector3.Reflect(velocity, outward);
            }
            if (at.y < floor)
            {
                at.y = floor;
                velocity.y = Mathf.Abs(velocity.y);
            }
            var side = new Vector3(at.x, 0f, at.z);
            if (side.sqrMagnitude >= pole * pole) return at;
            var away = side.sqrMagnitude > 0f ? side.normalized : Vector3.right;
            if (Vector3.Dot(velocity, away) < 0f) velocity = Vector3.Reflect(velocity, away);
            return away * pole + Vector3.up * at.y;
        }

        void Add(ItemDefinition item)
        {
            var body = PoolOf(item).Get();
            var turn = Random.Range(0f, Mathf.PI * 2f);
            var star = new Star
            {
                Body = body,
                Item = item,
                At = new Vector3(Mathf.Cos(turn), Random.Range(0f, 0.6f), Mathf.Sin(turn)) * (pole + 0.1f),
                Velocity = Random.onUnitSphere * (speed * Random.Range(0.7f, 1.3f)),
                Spin = Random.Range(60f, 160f) * (Random.value < 0.5f ? -1f : 1f),
            };
            body.DOKill();
            body.localPosition = star.At;
            body.localRotation = Quaternion.Euler(0f, Random.Range(0f, 360f), Random.Range(-25f, 25f)); // 세워서 돌려야 별 모양이 읽힌다
            body.localScale = Vector3.zero;
            body.DOScale(1f, GrowSeconds).SetDelay(FlySeconds).SetEase(Ease.OutBack).SetLink(body.gameObject);
            stars.Add(star);
        }

        void RemoveAt(int index)
        {
            var body = stars[index].Body;
            var pool = pools[stars[index].Item];
            stars.RemoveAt(index);
            body.DOKill();
            body.DOScale(0f, ShrinkSeconds).SetEase(Ease.InBack).SetLink(body.gameObject).OnComplete(() => pool.Release(body));
        }
    }
}
