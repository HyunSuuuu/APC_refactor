using APC.Core;
using APC.Interaction;
using APC.Logistics;
using R3;
using UnityEngine;
using VContainer;

namespace APC.Characters
{
    /// <summary>플레이어의 운반 · 상호작용 수치를 PlayerConfig에서 적용한다 (GDD 5.1). 적재 수는 업그레이드 단계(`PlayerUpgrades`)를 따른다.</summary>
    [RequireComponent(typeof(CarryStack), typeof(Interactor))]
    public sealed class PlayerSetup : MonoBehaviour
    {
        [Inject] APC.Core.PlayerUpgrades playerUpgrades; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [SerializeField, Tooltip("적재 도구 단계별 모델 ([0] = 구루마, [1] = 롤테이너). 자식 StackAnchor부터 상자를 쌓는다 (GDD 5.4)")]
        GameObject[] tools = new GameObject[0];

        /// <summary>지금 켜진 적재 도구의 렌더러 (맨손이면 빈 배열). PlayerMover가 벽에 닿지 않게 쓴다.</summary>
        public Renderer[] ToolRenderers { get; private set; } = new Renderer[0];

        /// <summary>
        /// 도구(구루마 · 롤테이너) 발밑 타원 그림자 (2026-11-27). 저사양 등급에서만 보인다 (BlobShadow).
        /// 플레이어 자식으로 둔다 — 도구 아래에 두면 ToolRenderers(벽 거리 계산)에 섞인다.
        /// </summary>
        void ToolShadow()
        {
            var shadow = transform.Find(ToolShadowName);
            if (ToolRenderers.Length == 0)
            {
                if (shadow != null) shadow.gameObject.SetActive(false);
                return;
            }
            var min = new Vector2(float.MaxValue, float.MaxValue);
            var max = new Vector2(float.MinValue, float.MinValue);
            foreach (var r in ToolRenderers)
            {
                var b = r.localBounds;
                for (var i = 0; i < 8; i++)
                {
                    var corner = b.center + Vector3.Scale(b.extents, new Vector3((i & 1) == 0 ? -1f : 1f, (i & 2) == 0 ? -1f : 1f, (i & 4) == 0 ? -1f : 1f));
                    var p = transform.InverseTransformPoint(r.transform.TransformPoint(corner));
                    min = Vector2.Min(min, new Vector2(p.x, p.z));
                    max = Vector2.Max(max, new Vector2(p.x, p.z));
                }
            }
            var center = (min + max) * 0.5f;
            shadow = Visuals.BlobShadow.Attach(gameObject, ToolShadowName, (max - min) * 1.5f, new Vector3(center.x, 0f, center.y)); // 도구 바닥판이 덮으므로 크게 — 가장자리가 밖으로 보이게
            if (shadow != null) shadow.gameObject.SetActive(true);
        }

        const string ToolShadowName = "ToolShadow";

        void Start()
        {
            Visuals.BlobShadow.Attach(gameObject, 1.1f); // 메인 라이트 그림자 대신 (2026-11-26)
            var config = database.Player;
            var stack = GetComponent<CarryStack>();
            var handAnchor = stack.Anchor;
            var upgrades = playerUpgrades;
            var animator = GetComponent<CharacterAnimator>();
            TryGetComponent<CarryMaxIndicator>(out var max);
            Visuals.SizedModel.Attach(gameObject, database, sizes => sizes.Player, GetComponentInChildren<Animator>().transform,
                size => { if (max != null) max.HeadScale = size; }, handAnchor, transform.Find("HeadGauge"));
            // 적재량 강화 (M32-1 · M33-2): 단계마다 손에 드는 수만 늘고, 구루마 · 롤테이너를 밀고 다니는 것은 삭제 — 도구 모델은 늘 끄고 손에 쌓는다
            foreach (var tool in tools)
            {
                if (tool != null) tool.SetActive(false);
            }
            ToolRenderers = new Renderer[0];
            if (animator != null) animator.PushTool = 0;
            stack.UseAnchor(handAnchor);
            upgrades.CarryStep.Subscribe(_ => stack.SetCapacity(upgrades.Capacity)).AddTo(this); // 업그레이드 탭 (GDD 5.1)
            var interactor = GetComponent<Interactor>();
            interactor.Configure(config.PickInterval, config.InteractionDelay);
            interactor.ConfigureRules(taskLock: true, config.TransferSwitchCooldown); // GDD 5.4 — 플레이어만
        }
    }
}
