using System.Collections.Generic;
using APC.Core;
using APC.Interaction;
using APC.Site;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using VContainer;

namespace APC.Logistics
{
    /// <summary>
    /// 넘쳐서 터진 선반의 고장과 수리 (2026-12-10 사용자, `임시` 값은 LogisticsConfig).
    /// - 고장: 용량 0(넣기 · 꺼내기 막힘, `Shelf.SetBroken`), 선반 모델 기울어짐 + 회색,
    ///   수량 글자 대신 `RepairTag`(깜빡이는 경고 · 렌치 + 게이지) + 빨간 테두리 (UI 문서 16).
    /// - 플레이어가 둘레 존에 서면 머리 위 말풍선에서 고른다: [₩ 바로 수리] = 돈 내고 뾰로롱 바로 / [직접 수리] = `RepairSeconds`초 동안 못 움직이며 뚝딱 (연기).
    /// - [광고 수리] = 보상형 광고를 보면 돈 수리처럼 바로 (2026-12-12 사용자).
    /// - 알바도 직접 수리 (StaffWorker.TryRepair — 돈 안 냄). 누군가 고치는 동안 다른 사람은 직접 수리를 못 한다.
    ///   알바가 고치는 중에도 플레이어는 말풍선에서 돈 · 광고로 바로 고칠 수 있다 (2026-12-12 사용자).
    /// - 수리소가 있어야 고친다 (GDD 7.6, 플레이어 · 수리소 알바), 작업대 · 크레인이 빠르게 한다. 고장 난 선반은 보관함에 못 넣고 판매만.
    /// - 고치기 싫으면 오브젝트 배치에서 빼면 된다 (지우면 고장도 같이 사라짐). 세이브에는 남기지 않는다 `임시`.
    /// </summary>
    public sealed class StorageRepair : MonoBehaviour, APC.Core.IUpdate
    {
        APC.Core.TickSlot tick; // R9-4: Unity Update 대신 Ticker 목록 — 고장 난 동안만 돈다
        [Inject] void BindTicker(APC.Core.Ticker ticker) => tick.Bind(ticker, this);
        [Inject] APC.Core.Wallet wallet; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Rules.IAds adService; // R2-5
        [Inject] BrokenStorages broken; // 옛 정적 목록 (남김 다시 고치기)
        [Inject] Registry<Site.PlacedObject> placed; // 수리소 · 작업대 · 크레인 (GDD 7.6)
        [Inject] Toasts toasts;
        [Inject] Vfx.VfxPool vfx; // R14: 공용 이펙트 풀 (원본 정적 VfxPool)
        static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        static readonly Color BrokenTint = new(0.45f, 0.45f, 0.47f);
        static readonly Color PayColor = new(1f, 0.82f, 0.3f);
        static readonly Color FixColor = new(0.55f, 0.85f, 1f);
        static readonly Color AdColor = new(0.6f, 0.9f, 0.55f);
        const string AdPlacement = "storage_repair";
        const float KnockInterval = 0.45f;
        static readonly Vector3 FillSize = new(0.93f, 0.85f, 0.93f); // 속 채움 상자 / 선반 크기 — 기둥 · 윗판 밖으로 나오지 않게
        const float PromptHeight = 5f; // 고장 표시(`RepairTag`) 위
        static readonly Color Grey = new(0.7f, 0.7f, 0.7f);

        Shelf shelf;
        Transform[] models;
        Quaternion[] modelRotations;
        readonly List<Renderer> tinted = new();
        MaterialPropertyBlock block;
        Interactor repairer;
        float progress;
        float knockTimer;
        int knocks;
        GameObject prompt;
        Interactor promptFor;
        Image payButton;
        Image fixButton;
        Image adButton;

        public bool IsBroken { get; private set; }

        const float SmokeInterval = 1.6f; // 고장 난 동안 연기 `임시`
        const float NeedNoticeInterval = 1.5f;
        float smokeAt, needNoticeAt;
        TextMeshProUGUI fixLabel;

        /// <summary>고칠 수 있나 — 수리소가 있어야 한다. 없으면 판매하고 새로 산다 (GDD 7.6).</summary>
        bool CanFix => placed.CountPlaced(CenterMap.Workshop) > 0;

        /// <summary>수리 속도 배율: 작업대 +50% · 크레인 +100% (더한다, 여러 개여도 한 번).</summary>
        float Speed
        {
            get
            {
                var center = database.Center;
                return 1f + (placed.CountPlaced(CenterMap.Workbench) > 0 ? center.WorkbenchRepair : 0f) + (placed.CountPlaced(CenterMap.Crane) > 0 ? center.CraneRepair : 0f);
            }
        }

        /// <summary>지금 고치는 사람 (없으면 null). 다른 사람은 못 고친다.</summary>
        public Interactor Repairer => repairer;

        /// <summary>디버그 (BrokenStorages.DebugFixAll): 돈 수리처럼 바로 고침 (돈은 안 씀).</summary>
        internal void DebugFix() => Fix(paid: true);

        internal static StorageRepair Attach(Shelf shelf)
        {
            var repair = shelf.gameObject.AddComponent<StorageRepair>();
            Core.Spawn.Resolver?.Inject(repair); // R2-5 코드로 붙임 — 주입 직접 (Awake는 주입값을 안 씀)
            repair.shelf = shelf;
            repair.models = shelf.ShakeTargets;
            repair.modelRotations = new Quaternion[repair.models.Length];
            return repair;
        }

        void OnEnable()
        {
            if (!IsBroken) return;
            broken?.Add(this);
            tick.Start(this);
        }

        void OnDisable()
        {
            tick.Stop(this);
            broken?.Remove(this);
            StopRepair();
            HidePrompt();
        }

        public void Break()
        {
            if (IsBroken) return;
            IsBroken = true;
            if (isActiveAndEnabled) tick.Start(this);
            progress = 0f;
            shelf.SetBroken(true);
            broken?.Add(this);

            var bounds = new Bounds(transform.position, Vector3.zero);
            block ??= new MaterialPropertyBlock();
            tinted.Clear();
            var lean = Quaternion.Euler(LeanAngle(), 0f, LeanAngle()); // 두 짝이 한 덩어리로 같이 기운다 (선반 로컬)
            for (var i = 0; i < models.Length; i++)
            {
                var model = models[i];
                modelRotations[i] = model.localRotation;
                model.DOLocalRotateQuaternion(lean * modelRotations[i], 0.35f).SetEase(Ease.OutBounce).SetLink(gameObject);
                var icon = model.TryGetComponent<ShelfModel>(out var shelfModel) ? shelfModel.IconRenderer : null;
                foreach (var r in model.GetComponentsInChildren<Renderer>())
                {
                    if (r == icon) continue;
                    r.GetPropertyBlock(block);
                    block.SetColor(BaseColorId, BrokenTint);
                    r.SetPropertyBlock(block);
                    tinted.Add(r);
                    bounds.Encapsulate(r.bounds);
                    SetOutline(r, shelf.BrokenOutline, true);
                }
            }

            shelf.CountLabel.text = ""; // 고장 표시가 대신한다
            shelf.RepairTag.Show(new Vector3(transform.position.x, bounds.max.y, transform.position.z));
            var fill = shelf.BrokenFill.transform;
            var size = transform.InverseTransformVector(bounds.size); // 선반은 90도씩만 돈다
            size = Vector3.Scale(new Vector3(Mathf.Abs(size.x), Mathf.Abs(size.y), Mathf.Abs(size.z)), FillSize);
            var center = transform.InverseTransformPoint(bounds.center);
            center.y = size.y * 0.5f + 0.05f; // 바닥에 붙여 아래 판 밑까지 막는다
            fill.localPosition = lean * center;
            fill.localRotation = lean;
            fill.localScale = size;
            fill.gameObject.SetActive(true);
            var name = TryGetComponent<PlacedObject>(out var self) ? database.Objects.Get(self.Id)?.displayName : null;
            toasts.Show(ToastKind.Broken, database.AlbaMessage(CanFix ? "msg_shelf_broken" : "msg_shelf_broken_no_shop", name ?? "선반"), transform.position, name);
        }

        static float LeanAngle() => Random.Range(5f, 9f) * (Random.value < 0.5f ? -1f : 1f);

        // 외곽선 재질을 맨 뒤 슬롯에 더하거나 뺀다 (마지막 서브메시를 한 번 더 그림 — 선반은 서브메시 1개)
        static void SetOutline(Renderer r, Material[] outline, bool on)
        {
            var materials = new List<Material>(r.sharedMaterials);
            if (on) materials.AddRange(outline);
            else materials.RemoveRange(materials.Count - outline.Length, outline.Length);
            r.SetSharedMaterials(materials);
        }

        void Fix(bool paid)
        {
            if (!IsBroken) return;
            StopRepair();
            HidePrompt();
            IsBroken = false;
            tick.Stop(this);
            broken?.Remove(this);
            for (var i = 0; i < models.Length; i++)
            {
                models[i].DOKill();
                models[i].localRotation = modelRotations[i];
            }
            foreach (var r in tinted)
            {
                if (r == null) continue;
                r.SetPropertyBlock(null);
                SetOutline(r, shelf.BrokenOutline, false);
            }
            tinted.Clear();
            shelf.RepairTag.Hide();
            shelf.BrokenFill.SetActive(false);
            shelf.SetBroken(false); // 글자 0/용량

            transform.DOKill(true);
            transform.DOPunchScale(Vector3.one * 0.2f, 0.4f, 6, 0.5f).SetLink(gameObject);
            if (paid) Sparkle(transform.position + Vector3.up * 1.2f);
            else Smoke(transform.position + Vector3.up * 0.5f, 1.5f, 10, 0.3f);
            ShowNotice(paid ? "뾰로롱~" : "수리 완료!");
        }

        /// <summary>
        /// 둘레 존이 부른다 (고장 동안 옮기기 대신, 멈춘 뒤 대기 시간이 지나면 매 프레임).
        /// 알바 = 바로 직접 수리 (누가 고치는 중이면 안 함), 플레이어 = 고르는 말풍선 (알바가 고치는 중에도 — 돈 · 광고로 바로 고치기).
        /// </summary>
        public void Tick(Interactor who)
        {
            if (!IsBroken || repairer == who) return;
            if (!CanFix)
            {
                if (who.RestrictToTarget || Time.time < needNoticeAt) return;
                needNoticeAt = Time.time + NeedNoticeInterval;
                ShowNotice("수리소가 필요해요");
                return;
            }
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
            var look = transform.position - who.transform.position;
            look.y = 0f;
            if (look.sqrMagnitude > 0.01f) who.transform.rotation = Quaternion.LookRotation(look);
        }

        void StopRepair()
        {
            if (repairer != null && repairer.TryGetComponent<Characters.PlayerMover>(out var mover)) mover.Frozen = false;
            if (repairer != null && repairer.TryGetComponent<Characters.CharacterAnimator>(out var anim)) anim.UsePacking = false;
            if (repairer != null) ShowCarried(repairer, true);
            repairer = null;
            if (IsBroken) shelf.RepairTag.SetProgress(false, 0f, 0);
        }

        static void ShowCarried(Interactor who, bool visible)
        {
            if (!who.TryGetComponent<CarryStack>(out var stack)) return;
            foreach (var cargo in stack.Items) cargo.Visual.gameObject.SetActive(visible);
        }

        void APC.Core.IUpdate.OnUpdate()
        {
            if (!IsBroken) return;
            if (repairer != null) TickRepair();
            else if (Time.time >= smokeAt)
            {
                smokeAt = Time.time + SmokeInterval;
                Smoke(transform.position + Vector3.up * 1.6f, 1f, 3, 0.5f);
            }
            if (!IsBroken) return; // TickRepair가 고침
            if (promptFor != null)
            {
                if (!InMyZone(promptFor)) HidePrompt();
                else
                {
                    var cam = Camera.main;
                    // 선반 가운데 낮은 자리라 앞쪽 팔에 '직접 수리' 버튼이 통째로 가렸다 → 용량 글자처럼 카메라 쪽으로 (2026-12-13)
                    if (cam != null) prompt.transform.SetPositionAndRotation(transform.position + Vector3.up * PromptHeight - cam.transform.forward * Shelf.LabelPull, cam.transform.rotation);
                    var cash = wallet.Cash.CurrentValue;
                    payButton.color = cash >= database.Logistics.RepairCost ? PayColor : Grey;
                    fixButton.color = repairer == null ? FixColor : Grey; // 알바가 고치는 중이면 직접 수리 못 함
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
            var speed = Speed * repairer.Pace;
            var seconds = database.Logistics.RepairSeconds;
            progress += Time.deltaTime * speed;
            knockTimer -= Time.deltaTime;
            if (knockTimer <= 0f)
            {
                knockTimer = KnockInterval;
                Knock();
            }
            shelf.RepairTag.SetProgress(true, progress / seconds, Mathf.CeilToInt(Mathf.Max(0f, seconds - progress) / speed));
            if (progress >= seconds) Fix(paid: false);
        }

        // 뚝딱: 모델이 튀고, 두 번에 한 번 연기 · 글자. 고치는 사람은 packing 애니 (StartRepair — 옛 꾸벅 트윈 삭제, 2026-12-12)
        void Knock()
        {
            knocks++;
            transform.DOKill(true);
            transform.DOPunchScale(new Vector3(0.06f, -0.08f, 0.06f), 0.25f, 4, 0.5f).SetLink(gameObject);
            if (knocks % 2 == 0) return;
            var hit = Vector3.Lerp(repairer.transform.position, transform.position, 0.6f) + Vector3.up * 0.6f;
            Smoke(hit, 0.8f, 6, 0.15f);
            ShowNotice(knocks % 4 == 1 ? "뚝딱" : "쾅");
        }

        bool InMyZone(Interactor who) => who.CurrentZone is CargoZone zone && zone.Repair == this;

        void ShowNotice(string text)
        {
            var label = shelf.CountLabel;
            Visuals.FloatingNotice.Show(label, label.transform.position + Vector3.up * 0.5f, text, database.Carry.NoticeMaterial);
        }

        // ── 고르는 말풍선 (플레이어) ─────────────────────────

        void ShowPrompt(Interactor who)
        {
            if (prompt == null) prompt = BuildPrompt();
            fixLabel.text = $"직접 수리\n<size=75%>{Mathf.CeilToInt((database.Logistics.RepairSeconds - progress) / Speed)}초</size>"; // 작업대 · 크레인 · 남은 진행만큼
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
            var cost = database.Logistics.RepairCost;
            if (!IsBroken) return;
            if (!wallet.TrySpend(cost, SpendKind.Repair))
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
            var config = database.Logistics;
            var go = new GameObject("RepairPrompt", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            go.transform.SetParent(transform, false);
            var canvas = go.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.WorldSpace;
            canvas.worldCamera = Camera.main;
            canvas.sortingOrder = 11;
            ((RectTransform)go.transform).sizeDelta = new Vector2(840f, 170f);
            payButton = AddButton(go.transform, "Pay", -280f, $"₩{config.RepairCost:N0}\n<size=75%>바로 수리</size>", PayColor, OnPay);
            adButton = AddButton(go.transform, "Ad", 0f, "광고 보고\n<size=75%>바로 수리</size>", AdColor, OnAd);
            fixButton = AddButton(go.transform, "Fix", 280f, $"직접 수리\n<size=75%>{config.RepairSeconds:0}초</size>", FixColor, OnFix);
            fixLabel = fixButton.GetComponentInChildren<TextMeshProUGUI>(true);
            go.SetActive(false);
            return go;
        }

        Image AddButton(Transform parent, string name, float x, string text, Color color, UnityEngine.Events.UnityAction onClick)
        {
            var config = database.Logistics;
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

        /// <summary>작업 연기(VFX_WorkDust, LogisticsConfig.OverflowSmoke) 한 번 — 크기 배율 · 처음 뿜는 수 · 뿜는 시간.</summary>
        void Smoke(Vector3 position, float scale, int burst, float emitTime) => vfx?.Play(database.Logistics.OverflowSmoke, position, scale, burst, emitTime);

        // 뾰로롱: 반짝이(황금 트럭 재질)가 한 번 터져 위로 흩어짐
        void Sparkle(Vector3 position)
        {
            var golden = database.GoldenTruck;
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
