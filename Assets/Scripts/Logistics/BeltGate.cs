using UnityEngine;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 컨베이어 게이트 (M28-4): 벨트 한 칸(`Distance`)을 **플레이어만** 지나갈 수 있게 한다. 플레이어가 게이트 칸에 들어오면
    /// 그 벨트의 막는 상자와 플레이어 충돌을 끄고(`Physics.IgnoreCollision`) 벨트를 멈춘다(`Occupied` → ConveyorBelt.Halted). 나가면 되돌린다.
    /// 알바 A* 격자는 막는 상자 그대로라 알바는 못 지나간다 (벨트 저장 전 길 검사도 게이트 없이 본다).
    /// 벨트 자식이라 벨트를 철거하면 같이 없어진다. 모양 = 벨트 위 노란 판 + 양옆 기둥 + 위 가로대 `임시`.
    /// </summary>
    public sealed class BeltGate : MonoBehaviour, APC.Core.IUpdate
    {
        APC.Core.TickSlot tick; // R9-4: Unity Update 대신 Ticker 목록
        [Inject] void BindTicker(APC.Core.Ticker ticker) => tick.Bind(ticker, this);
        [Inject] APC.Characters.PlayerMover playerMover; // R2-5
        const float Along = 0.5f;  // 벨트 방향 반 칸 (m)
        const float Margin = 0.6f; // 벨트 양옆 들어오는 여유 (m)

        CharacterController player;
        Collider[] blocks;
        bool ignoring;

        public ConveyorBelt Belt { get; private set; }

        /// <summary>벨트 Start에서 게이트 칸 가운데까지 (m).</summary>
        public float Distance { get; private set; }

        /// <summary>플레이어가 지나가는 중 (벨트 멈춤).</summary>
        public bool Occupied { get; private set; }

        public static BeltGate Create(ConveyorBelt belt, float distance)
        {
            var go = new GameObject("BeltGate");
            go.transform.SetParent(belt.transform, false);
            var gate = go.AddComponent<BeltGate>();
            Core.Spawn.Resolver?.Inject(gate); // 코드로 붙임 — 주입 직접 (R9-4에서 찾음: 옛엔 빠져 playerMover가 비어 게이트가 벨트를 못 세웠다)
            gate.Belt = belt;
            gate.Distance = distance;
            belt.PoseAt(distance, out var point, out var dir);
            go.transform.SetPositionAndRotation(point, Quaternion.LookRotation(dir));
            var config = belt.Config;
            var width = config.BeltWidth;
            Part(config, go.transform, new Vector3(0f, config.BeltHeight + 0.02f, 0f), new Vector3(width + 0.1f, 0.04f, 0.9f), new Color(0.98f, 0.8f, 0.1f));
            foreach (var side in new[] { -1f, 1f })
                Part(config, go.transform, new Vector3(side * (width * 0.5f + 0.08f), 0.7f, 0f), new Vector3(0.1f, 1.4f, 0.1f), new Color(0.2f, 0.2f, 0.2f));
            Part(config, go.transform, new Vector3(0f, 1.4f, 0f), new Vector3(width + 0.3f, 0.1f, 0.1f), new Color(0.98f, 0.8f, 0.1f));
            belt.AddGate(gate);
            return gate;
        }

        static void Part(Data.LogisticsConfig config, Transform parent, Vector3 position, Vector3 size, Color color)
        {
            var part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(parent, false);
            part.transform.localPosition = position;
            part.transform.localScale = size;
            var renderer = part.GetComponent<Renderer>();
            var material = config.BeltMaterial;
            if (material != null) renderer.sharedMaterial = material;
            var block = new MaterialPropertyBlock();
            block.SetColor(Shader.PropertyToID("_BaseColor"), color);
            renderer.SetPropertyBlock(block);
        }

        void APC.Core.IUpdate.OnUpdate()
        {
            if (player == null)
            {
                var mover = playerMover; // R2-5: 옛 FindFirstObjectByType
                if (mover == null) return;
                player = mover.GetComponent<CharacterController>();
                if (player == null) return;
            }
            var local = transform.InverseTransformPoint(player.transform.position);
            var inside = Mathf.Abs(local.z) <= Along && Mathf.Abs(local.x) <= Belt.Config.BeltWidth * 0.5f + Margin;
            Occupied = inside;
            if (inside != ignoring) SetIgnore(inside);
        }

        void SetIgnore(bool value)
        {
            ignoring = value;
            blocks ??= Belt.GetComponentsInChildren<BoxCollider>(true);
            foreach (var block in blocks)
            {
                if (block != null && player != null) Physics.IgnoreCollision(player, block, value);
            }
        }

        void OnEnable() => tick.Start(this);
        void OnDisable() => tick.Stop(this);

        void OnDestroy()
        {
            if (ignoring) SetIgnore(false);
            if (Belt != null) Belt.RemoveGate(this);
        }
    }
}
