using System.Collections.Generic;
using APC.Core;
using APC.Interaction;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 넘쳐서 터진 파레트 · 선반의 고장과 수리 (2026-12-10 사용자, `임시` 값은 LogisticsConfig).
    /// - 고장: 용량 0(넣기 · 꺼내기 · 벨트 막힘, `IOverflowStorage.SetBroken`), 선반 모델 기울어짐 + 회색, 수량 글자 자리에 빨간 '수리 필요'.
    /// - 플레이어가 둘레 존에 서면 머리 위 말풍선에서 고른다: [₩ 바로 수리] = 돈 내고 뾰로롱 바로 / [직접 수리] = `repairSeconds`(5초) 동안 못 움직이며 뚝딱 (연기).
    /// - [광고 수리] = 보상형 광고를 보면 돈 수리처럼 바로 (2026-12-12 사용자).
    /// - 알바도 직접 수리 (StaffWorker.TryRepair — 돈 안 냄). 누군가 고치는 동안 다른 사람은 직접 수리를 못 한다.
    ///   알바가 고치는 중에도 플레이어는 말풍선에서 돈 · 광고로 바로 고칠 수 있다 (2026-12-12 사용자).
    /// - 고치기 싫으면 오브젝트 배치에서 빼면 된다 (지우면 고장도 같이 사라짐). 세이브에는 남기지 않는다 `임시`.
    /// </summary>
    public sealed class StorageRepair : MonoBehaviour
    {
        [Inject] APC.Ads.AdService adService; // R2-5
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color BrokenTint = new(0.45f, 0.45f, 0.47f);
        static readonly Color BrokenText = new(0.9f, 0.15f, 0.15f);
        static readonly Color PayColor = new(1f, 0.82f, 0.3f);
        static readonly Color FixColor = new(0.55f, 0.85f, 1f);
        static readonly Color AdColor = new(0.6f, 0.9f, 0.55f);
        const string AdPlacement = "storage_repair";
        const float KnockInterval = 0.45f;
        const float PromptHeight = 3.6f;
        static readonly Color Grey = new(0.7f, 0.7f, 0.7f);
        static readonly List<StorageRepair> BrokenList = new();

        IOverflowStorage storage;
        Transform body; // 연출 중심 — 선반 = 뿌리, 파레트 = 판 둘레 존 (하차 · 상차 보관함은 모듈 전체라서)
        bool cleanupOnly; // 분류대: 수리 없이 '수습 중...' 뒤 저절로
        Transform[] models;
        Quaternion[] modelRotations;
        Mesh[] modelMeshes; // 찌그러뜨리기 전 메시 (파레트 판)
        readonly List<Renderer> tinted = new();
        MaterialPropertyBlock block;
        Color labelColor;
        Interactor repairer;
        float progress;
        int shownSeconds = -1; // 글자에 쓴 남은 초 — 바뀔 때만 다시 씀
        float knockTimer;
        int knocks;
        GameObject prompt;
        Interactor promptFor;
        Image payButton;
        Image fixButton;
        Image adButton;

        /// <summary>고장 난 것 전부 (알바가 고칠 것 찾기). 읽기만.</summary>
        public static List<StorageRepair> AllBroken => BrokenList;

        public bool IsBroken { get; private set; }

        /// <summary>지금 고치는 사람 (없으면 null). 다른 사람은 못 고친다.</summary>
        public Interactor Repairer => repairer;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => BrokenList.Clear();

        /// <summary>디버그 (DebugMenu): 고장 난 것 전부 돈 수리처럼 바로 고침 (돈은 안 씀).</summary>
        public static void DebugFixAll()
        {
            for (var i = BrokenList.Count - 1; i >= 0; i--) BrokenList[i].Fix(paid: true);
        }

        /// <param name="models">기울이고 회색으로 칠할 모델 (선반 모델 · 파레트 판 `Box_Interaction` — 판은 찌그러뜨림).</param>
        /// <param name="body">말풍선 · 두드림 · 연기 중심.</param>
        /// <param name="cleanupOnly">고칠 판이 없는 바닥 분류대: '수습 중...' `RepairSeconds` 뒤 저절로 다시 씀 (알바 · 말풍선 없음).</param>
        internal static StorageRepair Attach(GameObject go, IOverflowStorage storage, Transform[] models, Transform body, bool cleanupOnly)
        {
            var repair = go.AddComponent<StorageRepair>();
            Core.Spawn.Resolver?.Inject(repair); // R2-5 코드로 붙임 — 주입 직접 (Awake는 주입값을 안 씀)
            repair.storage = storage;
            repair.body = body != null ? body : go.transform;
            repair.cleanupOnly = cleanupOnly;
            repair.models = models ?? new Transform[0];
            repair.modelRotations = new Quaternion[repair.models.Length];
            repair.modelMeshes = new Mesh[repair.models.Length];
            return repair;
        }

        void OnEnable()
        {
            if (IsBroken && !cleanupOnly && !BrokenList.Contains(this)) BrokenList.Add(this);
        }

        void OnDestroy()
        {
            for (var i = 0; i < models.Length; i++) RestoreMesh(i);
        }

        void OnDisable()
        {
            BrokenList.Remove(this);
            StopRepair();
            HidePrompt();
        }

        public void Break()
        {
            if (IsBroken) return;
            IsBroken = true;
            progress = 0f;
            shownSeconds = -1;
            storage.SetBroken(true);
            if (cleanupOnly)
            {
                SetLabel(CountdownText("수습 중", GameManager.Instance.Database.Logistics.RepairSeconds), new Color(1f, 0.6f, 0.2f));
                return;
            }
            BrokenList.Add(this);

            block ??= new MaterialPropertyBlock();
            tinted.Clear();
            for (var i = 0; i < models.Length; i++)
            {
                var model = models[i];
                modelRotations[i] = model.localRotation;
                var board = Crumple(i); // 파레트 판: 찌그러뜨림 + 살짝 기울임 (넓어서 조금만)
                var angle = board ? new Vector2(2f, 4f) : new Vector2(5f, 9f);
                var tilt = Quaternion.Euler(Random.Range(angle.x, angle.y) * (Random.value < 0.5f ? -1f : 1f), 0f, Random.Range(angle.x, angle.y) * (Random.value < 0.5f ? -1f : 1f));
                model.DOLocalRotateQuaternion(modelRotations[i] * tilt, 0.35f).SetEase(Ease.OutBounce).SetLink(gameObject);
                var icon = model.TryGetComponent<ShelfModel>(out var shelfModel) ? shelfModel.IconRenderer : null;
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    if (r == icon) continue;
                    r.GetPropertyBlock(block);
                    block.SetColor(BaseColorId, BrokenTint);
                    r.SetPropertyBlock(block);
                    tinted.Add(r);
                }
            }

            SetLabel("수리 필요", BrokenText);
        }

        void SetLabel(string text, Color color)
        {
            var label = storage.CountLabel;
            if (label == null) return;
            labelColor = label.color;
            label.text = text;
            label.color = color;
        }

        /// <summary>
        /// 판 모델(MeshFilter 있음)을 찌그러뜨린 사본 메시로 바꾼다 — 판 위가 군데군데 꺼지고 한쪽 모서리가 푹 내려앉음 (월드 아래로, 판 크기 비례).
        /// 선반 모델(자식 여럿)은 안 함 → false.
        /// </summary>
        bool Crumple(int index)
        {
            if (!models[index].TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null) return false;
            var source = filter.sharedMesh;
            if (!source.isReadable) return false; // FBX Read/Write 꺼져 있으면 기울임 · 회색만 (Box_Interaction.fbx는 켜 둠)
            modelMeshes[index] = source;
            var mesh = Instantiate(source);
            mesh.name = source.name + " (Crumpled)";
            var vertices = mesh.vertices;
            var t = models[index];
            var size = Mathf.Max(0.5f, source.bounds.size.magnitude * t.lossyScale.x);
            var corner = new Vector2(Random.value < 0.5f ? -1f : 1f, Random.value < 0.5f ? -1f : 1f);
            var seed = Random.value * 50f;
            for (var v = 0; v < vertices.Length; v++)
            {
                var world = t.TransformPoint(vertices[v]);
                var local = world - t.position;
                var u = new Vector2(local.x, local.z) / (size * 0.5f); // 대략 −1 ~ 1
                var dent = Mathf.PerlinNoise(seed + u.x * 2.2f, seed + u.y * 2.2f) * 0.07f * size; // 군데군데 꺼짐
                var sag = Mathf.Clamp01(Vector2.Dot(u, corner) * 0.7f) * 0.09f * size;      // 한쪽 모서리 내려앉음
                world.y -= dent + sag;
                vertices[v] = t.InverseTransformPoint(world);
            }
            mesh.vertices = vertices;
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            filter.sharedMesh = mesh;
            return true;
        }

        void RestoreMesh(int index)
        {
            if (modelMeshes[index] == null || models[index] == null) return;
            var filter = models[index].GetComponent<MeshFilter>();
            if (filter.sharedMesh != modelMeshes[index]) Destroy(filter.sharedMesh);
            filter.sharedMesh = modelMeshes[index];
            modelMeshes[index] = null;
        }

        void Fix(bool paid)
        {
            if (!IsBroken) return;
            StopRepair();
            HidePrompt();
            IsBroken = false;
            BrokenList.Remove(this);
            for (var i = 0; i < models.Length; i++)
            {
                models[i].DOKill();
                models[i].localRotation = modelRotations[i];
                RestoreMesh(i);
            }
            foreach (var r in tinted)
            {
                if (r != null) r.SetPropertyBlock(null);
            }
            tinted.Clear();
            if (storage.CountLabel != null) storage.CountLabel.color = labelColor;
            storage.SetBroken(false); // 글자 0/용량
            if (cleanupOnly) { if (paid) ShowNotice("뾰로롱~"); return; } // 분류대 수습 끝: 저절로면 조용히

            body.DOKill(true);
            body.DOPunchScale(Vector3.one * 0.2f, 0.4f, 6, 0.5f).SetLink(gameObject);
            if (paid) Sparkle(body.position + Vector3.up * 1.2f);
            else Smoke(body.position + Vector3.up * 0.5f, 1.5f, 10, 0.3f);
            ShowNotice(paid ? "뾰로롱~" : "수리 완료!");
        }

        /// <summary>
        /// 둘레 존이 부른다 (고장 동안 옮기기 대신, 멈춘 뒤 대기 시간이 지나면 매 프레임).
        /// 알바 = 바로 직접 수리 (누가 고치는 중이면 안 함), 플레이어 = 고르는 말풍선 (알바가 고치는 중에도 — 돈 · 광고로 바로 고치기).
        /// </summary>
        public void Tick(Interactor who)
        {
            if (!IsBroken || repairer == who) return;
            if (cleanupOnly) { if (!who.RestrictToTarget && promptFor != who) ShowPrompt(who); return; } // 수습 중 색 라인: 플레이어만 돈 · 광고로 바로 (2026-12-16 사용자)
            if (who.RestrictToTarget) { if (repairer == null) StartRepair(who); } // 알바 (고치러 온 알바만 — Target일 때만 불림)
            else if (promptFor != who) ShowPrompt(who);
        }

        void StartRepair(Interactor who)
        {
            if (promptFor == who) HidePrompt(); // 알바가 시작해도 옆 플레이어 말풍선은 그대로
            repairer = who;
            knockTimer = 0f;
            knocks = 0;
            if (who.TryGetComponent<Characters.PlayerMover>(out var mover)) mover.Frozen = true;
            if (who.TryGetComponent<Characters.CharacterAnimator>(out var anim)) anim.UsePacking = true; // 수리 모션 = packing (2026-12-12 사용자, 옛: 두드릴 때마다 꾸벅)
            ShowCarried(who, false); // 수리 동안 든 상자 숨김 (2026-12-11)
            var look = body.position - who.transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f) who.transform.rotation = Quaternion.LookRotation(look);
        }

        void StopRepair()
        {
            if (repairer != null && repairer.TryGetComponent<Characters.PlayerMover>(out var mover)) mover.Frozen = false;
            if (repairer != null && repairer.TryGetComponent<Characters.CharacterAnimator>(out var anim)) anim.UsePacking = false;
            if (repairer != null) ShowCarried(repairer, true);
            repairer = null;
        }

        static void ShowCarried(Interactor who, bool visible)
        {
            if (!who.TryGetComponent<CarryStack>(out var stack)) return;
            foreach (var cargo in stack.Items) cargo.Visual.gameObject.SetActive(visible);
        }

        void Update()
        {
            if (!IsBroken) return;
            if (cleanupOnly)
            {
                // 수리 중처럼 남은 초를 보여 준다 (2026-12-12 사용자 — 스캔구역 색라인 '수습 중...'은 얼마나 기다릴지 몰랐다)
                var cleanup = GameManager.Instance.Database.Logistics.RepairSeconds;
                progress += Time.deltaTime;
                if (progress >= cleanup) Fix(paid: false);
                else ShowCountdown("수습 중", cleanup);
            }
            else if (repairer != null) TickRepair();
            if (!IsBroken) return; // TickRepair · 수습이 고침
            if (promptFor != null)
            {
                if (!InMyZone(promptFor)) HidePrompt();
                else
                {
                    var cam = Camera.main;
                    // 선반 가운데 낮은 자리라 앞쪽 팔에 '직접 수리' 버튼이 통째로 가렸다 → 용량 글자처럼 카메라 쪽으로 (2026-12-13)
                    if (cam != null) prompt.transform.SetPositionAndRotation(body.position + Vector3.up * PromptHeight - cam.transform.forward * Shelf.LabelPull, cam.transform.rotation);
                    var cash = GameManager.Instance.Wallet.Cash.CurrentValue;
                    payButton.color = cash >= GameManager.Instance.Database.Logistics.RepairCost ? PayColor : Grey;
                    if (fixButton != null) fixButton.color = repairer == null ? FixColor : Grey; // 알바가 고치는 중이면 직접 수리 못 함
                    var ads = adService;
                    adButton.color = ads != null && !ads.IsShowing ? AdColor : Grey;
                }
            }
        }

        void TickRepair()
        {
            // 고치는 사람이 사라지거나 끌려 나가면 멈춤 (진행은 남음)
            if (!repairer.isActiveAndEnabled || !InMyZone(repairer))
            {
                StopRepair();
                return;
            }
            var seconds = GameManager.Instance.Database.Logistics.RepairSeconds;
            progress += Time.deltaTime;
            knockTimer -= Time.deltaTime;
            if (knockTimer <= 0f)
            {
                knockTimer = KnockInterval;
                Knock();
            }
            ShowCountdown("수리 중", seconds);
            if (progress >= seconds) Fix(paid: false);
        }

        /// <summary>수량 글자 자리에 "{what} N초" (남은 초, 올림) — 초가 바뀔 때만 글자를 만든다.</summary>
        void ShowCountdown(string what, float seconds)
        {
            var left = Mathf.CeilToInt(Mathf.Max(0f, seconds - progress));
            var label = storage.CountLabel;
            if (left == shownSeconds || label == null) return;
            shownSeconds = left;
            label.text = CountdownText(what, left);
        }

        static string CountdownText(string what, float left) => $"{what} {Mathf.CeilToInt(left)}초";

        // 뚝딱: 모델이 튀고, 두 번에 한 번 연기 · 글자. 고치는 사람은 packing 애니 (StartRepair — 옛 꾸벅 트윈 삭제, 2026-12-12)
        void Knock()
        {
            knocks++;
            var target = models.Length == 0 ? body : modelMeshes[0] != null ? models[0] : models[0].parent; // 파레트 = 판만, 선반 = 뿌리
            target.DOKill(true);
            target.DOPunchScale(new Vector3(0.06f, -0.08f, 0.06f), 0.25f, 4, 0.5f).SetLink(gameObject);
            if (knocks % 2 == 0) return;
            var hit = Vector3.Lerp(repairer.transform.position, body.position, 0.6f) + Vector3.up * 0.6f;
            Smoke(hit, 0.8f, 6, 0.15f);
            ShowNotice(knocks % 4 == 1 ? "뚝딱" : "쾅");
        }

        bool InMyZone(Interactor who) => who.CurrentZone is CargoZone zone && zone.Repair == this;

        void ShowNotice(string text)
        {
            var label = storage.CountLabel;
            if (label != null) UI.FloatingNotice.Show(label, label.transform.position + Vector3.up * 0.5f, text);
        }

        // ── 고르는 말풍선 (플레이어) ─────────────────────────

        void ShowPrompt(Interactor who)
        {
            if (prompt == null) prompt = BuildPrompt();
            promptFor = who;
            prompt.SetActive(true);
            prompt.transform.DOKill();
            prompt.transform.localScale = Vector3.zero;
            prompt.transform.DOScale(0.01f, 0.2f).SetEase(Ease.OutBack).SetLink(prompt);
        }

        void HidePrompt()
        {
            promptFor = null;
            if (prompt != null) prompt.SetActive(false);
        }

        void OnPay()
        {
            var cost = GameManager.Instance.Database.Logistics.RepairCost;
            if (!IsBroken) return;
            if (!GameManager.Instance.Wallet.TrySpend(cost))
            {
                ShowNotice("돈이 모자라요");
                return;
            }
            Fix(paid: true);
        }

        void OnFix()
        {
            if (promptFor == null) return;
            if (repairer != null) ShowNotice("알바가 고치는 중이에요");
            else StartRepair(promptFor);
        }

        void OnAd()
        {
            var ads = adService;
            if (!IsBroken || ads == null || ads.IsShowing) return;
            ads.ShowRewarded(AdPlacement, () =>
            {
                if (this != null && IsBroken) Fix(paid: true);
            }, _ => { if (this != null) ShowNotice("광고를 못 불러왔어요"); });
        }

        GameObject BuildPrompt()
        {
            var config = GameManager.Instance.Database.Logistics;
            var go = new GameObject("RepairPrompt", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;
            canvas.sortingOrder = 11;
            ((RectTransform)go.transform).sizeDelta = new Vector2(840f, 170f);
            payButton = AddButton(go.transform, "Pay", cleanupOnly ? -140f : -280f, $"₩{config.RepairCost:N0}\n<size=75%>바로 수리</size>", PayColor, OnPay);
            adButton = AddButton(go.transform, "Ad", cleanupOnly ? 140f : 0f, "광고 보고\n<size=75%>바로 수리</size>", AdColor, OnAd);
            if (!cleanupOnly) fixButton = AddButton(go.transform, "Fix", 280f, $"직접 수리\n<size=75%>{config.RepairSeconds:0}초</size>", FixColor, OnFix);
            go.SetActive(false);
            return go;
        }

        static Image AddButton(Transform parent, string name, float x, string text, Color color, UnityEngine.Events.UnityAction onClick)
        {
            var config = GameManager.Instance.Database.Logistics;
            var image = new GameObject(name, typeof(RectTransform)).AddComponent<Image>();
            image.transform.SetParent(parent, false);
            image.rectTransform.anchoredPosition = new Vector2(x, 0f);
            image.rectTransform.sizeDelta = new Vector2(260f, 150f);
            image.sprite = config.ScanBubbleSprite;
            image.type = image.sprite != null && image.sprite.border != Vector4.zero ? Image.Type.Sliced : Image.Type.Simple;
            image.color = color;
            image.gameObject.AddComponent<Button>().onClick.AddListener(onClick);

            var label = new GameObject("Text", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
            label.transform.SetParent(image.transform, false);
            if (config.ScanFont != null) label.font = config.ScanFont;
            label.text = text;
            label.fontSize = 36f;
            label.fontStyle = FontStyles.Bold;
            label.color = new Color(0.15f, 0.15f, 0.18f);
            label.alignment = TextAlignmentOptions.Center;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.raycastTarget = false;
            label.rectTransform.anchorMin = Vector2.zero;
            label.rectTransform.anchorMax = Vector2.one;
            label.rectTransform.offsetMin = Vector2.zero;
            label.rectTransform.offsetMax = Vector2.zero;
            return image;
        }

        // ── 연출 ─────────────────────────

        /// <summary>작업 연기(VFX_WorkDust) 한 번 — 크기 배율 · 처음 뿜는 수 · 뿜는 시간.</summary>
        public static void Smoke(Vector3 position, float scale, int burst, float emitTime)
        {
            var prefab = GameManager.Instance.Database.Logistics.OverflowSmoke;
            if (prefab == null) return;
            var smoke = Core.Spawn.Instantiate(prefab, position, Quaternion.identity);
            smoke.transform.localScale = Vector3.one * scale;
            if (smoke.TryGetComponent<ParticleSystem>(out var puff)) puff.Emit(burst);
            DOVirtual.DelayedCall(emitTime, () =>
            {
                foreach (var ps in smoke.GetComponentsInChildren<ParticleSystem>()) ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            }).SetLink(smoke);
            Destroy(smoke, emitTime + 4f);
        }

        // 뾰로롱: 반짝이(황금 트럭 재질)가 한 번 터져 위로 흩어짐
        static void Sparkle(Vector3 position)
        {
            var golden = GameManager.Instance.Database.GoldenTruck;
            var go = new GameObject("RepairSparkle");
            go.transform.position = position;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = false;
            main.duration = 0.2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 4.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.5f), Color.white);
            main.gravityModifier = 0.4f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            var emission = ps.emission;
            emission.rateOverTime = 0f;
            emission.SetBursts(new[] { new ParticleSystem.Burst(0f, 40) });
            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = 0.6f;
            var size = ps.sizeOverLifetime;
            size.enabled = true;
            size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0f)));
            var renderer = go.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial = golden.SparkleMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            Destroy(go, 1.5f);
        }
    }
}
