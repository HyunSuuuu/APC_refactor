using APC.Characters;
using APC.Site;
using DG.Tweening;
using UnityEngine;

namespace APC.Staff
{
    /// <summary>
    /// 조에 딸린 알바 한 명 (`TeamShow`): 시킨 자리로 걷고 시킨 동작을 한다. 어디서 무엇을 할지는 `WorkTeam`이 정한다.
    /// 모습은 역원 프리팹을 같이 쓴다. 한 번 만든 뒤 켜고 꺼서 다시 쓴다.
    /// </summary>
    sealed class TeamCrew : MonoBehaviour
    {
        public enum Pose { None, Pack, Sit }

        const float WalkSpeed = 5f, RunSpeed = 8f;
        const float SitDrop = 0.32f; // 바닥에 앉게 낮추는 높이 `임시`

        CharacterAnimator body;
        ShowWalker walker;
        Transform model, hands;
        GameObject flag, box, cart, cartLoad;
        Renderer cloth;
        MeshFilter disc;
        GameObject boxPrefab;
        Vector3 goal;
        float startAt, speed;

        /// <summary>쉬러 간 동안 돌아갈 조.</summary>
        public WorkTeam Home;
        /// <summary>교육을 받고 온 일일 알바 — 일을 마치면 대기실로 다시 오지 않는다.</summary>
        public bool Daily;
        /// <summary>쉬고 싶다고 했다.</summary>
        public bool Tired;
        /// <summary>남은 기운 (초). 다 빠지면 쉬고 싶어 한다.</summary>
        public float Energy;
        /// <summary>나르는 중 (놓을 곳으로 가는 길).</summary>
        public bool Loaded;
        /// <summary>집기 · 놓기가 끝나는 때. 0 = 걷는 중.</summary>
        public float DoneAt;
        /// <summary>일하며 바라보는 곳.</summary>
        public Vector3 Look;

        public bool Arrived { get; private set; } = true;

        [VContainer.Inject] SiteGrid grid;
        [VContainer.Inject] Rail.RailTrack track;
        [VContainer.Inject] Rail.TrainService trains;
        [VContainer.Inject] Core.GameManager gameManager;

        /// <summary>look = 역원 프리팹 (FullMapConfig.StationCrew, 모습만 같이 씀). 주입은 여기서 (R14: 원본 정적 Instance).</summary>
        public static TeamCrew Create(Transform parent, GameObject look)
        {
            var go = Instantiate(look, parent);
            go.GetComponent<Rail.StationCrew>().enabled = false; // 모습만 같이 쓴다
            var crew = go.AddComponent<TeamCrew>();
            Core.Spawn.Inject(go);
            crew.body = go.GetComponent<CharacterAnimator>();
            crew.walker = new ShowWalker(go.transform, crew.grid, crew.track, crew.trains);
            crew.model = go.transform.Find("Model");
            crew.hands = go.transform.Find("StackAnchor");
            crew.flag = go.transform.Find("Flag").gameObject;
            crew.cloth = crew.flag.transform.Find("Cloth").GetComponent<Renderer>();
            var looks = crew.model.GetComponentsInChildren<Animator>(true);
            var pick = Random.Range(0, looks.Length);
            for (var i = 0; i < looks.Length; i++) looks[i].gameObject.SetActive(i == pick);
            Visuals.SkinnedCombine.Combine(looks[pick].gameObject, crew.gameManager.Database.BoneSkins);
            Visuals.BlobShadow.Attach(go, 1.1f);
            crew.flag.transform.localScale = Vector3.one * 1.7f; // 멀리서도 조가 보이게
            crew.disc = new GameObject("Disc", typeof(MeshRenderer)).AddComponent<MeshFilter>();
            crew.disc.transform.SetParent(go.transform, false);
            crew.disc.transform.localPosition = Vector3.up * 0.09f;
            var renderer = crew.disc.GetComponent<MeshRenderer>();
            renderer.sharedMaterial = crew.gameManager.Database.Logistics.BeltOverlayMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            go.SetActive(false);
            return crew;
        }

        void OnDestroy() => walker?.Release();

        public void Appear(Vector3 at, float scale)
        {
            transform.position = walker.Ground(at);
            transform.localScale = Vector3.one * scale;
            Home = null;
            Daily = Tired = false;
            Arrived = true;
            Do(Pose.None, at);
            gameObject.SetActive(true);
        }

        public void Vanish()
        {
            walker.Release();
            Hold(null);
            Push(null);
            SetFlag(null);
            model.DOKill();
            gameObject.SetActive(false);
        }

        public void SetFlag(Color? color)
        {
            flag.SetActive(color != null);
            if (color != null) Visuals.TintedMaterials.Apply(cloth, color.Value);
        }

        public void SetDisc(Mesh mesh) => disc.sharedMesh = mesh;

        /// <summary>손에 든 상자 (모습만). null = 빈손.</summary>
        public void Hold(GameObject prefab)
        {
            body.UseCarrying = prefab != null;
            if (prefab != null && prefab != boxPrefab)
            {
                if (box != null) Destroy(box);
                box = Instantiate(prefab, hands);
                boxPrefab = prefab;
            }
            if (box != null) box.SetActive(prefab != null);
        }

        /// <summary>미는 카트와 그 위의 짐 (모습만). null = 없음.</summary>
        public void Push(GameObject prefab, GameObject load = null)
        {
            body.PushTool = prefab != null ? 1 : 0;
            if (prefab != null && cart == null) cart = Instantiate(prefab, transform.position + transform.forward * 1.15f, transform.rotation, transform);
            if (cart != null) cart.SetActive(prefab != null);
            if (load != null && cartLoad == null)
            {
                cartLoad = Instantiate(load, cart.transform);
                cartLoad.transform.localPosition = Vector3.up * 0.2f; // 카트 판 높이
            }
            if (cartLoad != null) cartLoad.SetActive(load != null);
        }

        public void Go(Vector3 to, float delay, bool run = false)
        {
            speed = run ? RunSpeed : WalkSpeed;
            walker.Stop();
            goal = to;
            startAt = Time.time + delay;
            Arrived = false;
        }

        public void Do(Pose pose, Vector3 look)
        {
            body.UsePacking = pose == Pose.Pack;
            body.UseSitting = pose == Pose.Sit;
            model.localPosition = pose == Pose.Sit ? Vector3.down * SitDrop : Vector3.zero;
            var d = look - transform.position;
            d.y = 0f;
            if (d.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(d);
        }

        void Update()
        {
            if (Arrived || Time.deltaTime <= 0f || Time.time < startAt) return;
            if (body.UsePacking || body.UseSitting) Do(Pose.None, goal);
            Arrived = walker.Walk(goal, speed);
        }
    }
}
