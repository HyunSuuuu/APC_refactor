using APC.Core;
using APC.Staff;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;
using VContainer;
using APC.Visuals;

namespace APC.UI
{
    /// <summary>
    /// 알바 정보 시트 (M50-14, GDD 10 `확정` 2026-12-14): 게임 화면에서 알바를 짧게 탭하면(`StaffDragger`) 화면 아래에 보기만 시트 —
    /// 이름 · 직무 · 능력치 · 일급 · 밀린 일급 · 스트레스. 게임은 멈추지 않는다. 바닥 탭 · ✕ · 팝업 · 해고 · 퇴근이면 닫힘.
    /// 명찰 모양 (2026-12-16 사용자 샘플): 왼쪽 증명사진(<see cref="StaffPortrait"/>) · 능력치 캡슐 게이지 4개 · 일급 돈 그림.
    /// 처음 쓸 때 코드로 만든다 (씬 수정 없음). 트윈은 DOTween 무료 기능만 쓴다.
    /// </summary>
    public sealed class StaffInfoSheet : MonoBehaviour
    {
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Cameras.CameraRig cameraRig; // R2-5
        [Inject] APC.Economy.PartService partService; // R2-5
        static StaffInfoSheet instance;
        StaffWorker worker;
        GameObject panel;
        CanvasScaler scaler;
        bool open; // 내려가는 연출 동안 panel은 켜져 있어도 닫힌 것
        int openedFrame;
        float closedTime = -100f;
        StaffWorker closedWorker;

        public static StaffWorker Shown => instance != null && instance.open ? instance.worker : null;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() => instance = null;

        public static void Show(StaffWorker target)
        {
            if (target == null) return;
            if (instance == null) instance = Build();
            instance.worker = target;
            instance.openedFrame = Time.frameCount;
            instance.Open();
        }

        /// <summary>닫으면 카메라도 플레이어로 (알바 지켜보기 끝, 2026-12-16 사용자: 아무 데나 탭하면 돌아옴).</summary>
        public static void Hide()
        {
            if (instance == null || !instance.open) return;
            instance.Close();
            instance.closedTime = Time.unscaledTime;
            instance.closedWorker = instance.worker;
            var rig = instance.cameraRig;
            if (rig != null && rig.Watching != null) rig.Watch(null);
        }

        /// <summary>씬의 알바 탭에 묶는다 (GameLifetimeScope, R5-2: 옛 StaffDragger의 직접 호출).</summary>
        public static void Attach(StaffTaps taps) => taps.Tapped += OnTapped;

        /// <summary>시트가 열려 있으면 누른 순간 닫히며 카메라도 돌아온다(Hide) — 같은 알바를 다시 탭한 것이면 그대로 닫힌 채.</summary>
        static void OnTapped(StaffWorker who)
        {
            if (who == null || JustClosed(who)) return;
            Show(who);
            var rig = instance.cameraRig;
            if (rig != null) rig.Watch(who.transform); // 시트 + 카메라가 그 알바를 따라감
        }

        /// <summary>이번 탭이 막 이 알바의 시트를 닫았나 — 같은 알바를 다시 탭하면 닫힌 채로 (StaffDragger가 다시 열지 않음).</summary>
        public static bool JustClosed(StaffWorker who) => instance != null && instance.closedWorker == who && Time.unscaledTime - instance.closedTime < 0.5f; // 탭 = 누르고 떼기 (StaffDragger.HoldSeconds 안)

        void OnDestroy()
        {
            if (instance == this) instance = null;
            if (portrait != null) portrait.Release();
            Destroy(portrait);
        }

        void Update()
        {
            if (!open) return;
            var gm = gameManager;
            if (worker == null || worker.Fired || worker.OffDuty || gm == null || gm.IsGameplayInputBlocked)
            {
                Hide();
                return;
            }
            if (Time.frameCount != openedFrame)
            {
                foreach (var pointer in Controls.PointerInput.Active)
                {
                    if (pointer.Phase != TouchPhase.Began) continue;
                    if (Controls.UiHitTest.IsOverUi(pointer.Position)) continue; // 시점 회전 등 버튼은 알바를 계속 보며 누름 (2026-12-16 사용자) — 창을 여는 버튼은 위 입력 막힘으로 닫힘
                    Hide(); // 바닥을 탭하면 닫힘 (그 탭이 다른 알바면 StaffDragger가 다시 연다)
                    return;
                }
            }
            Refresh();
        }

        // ── 열기 · 닫기 ──

        static readonly Color Brown = new Color32(0x4A, 0x37, 0x28, 255), Dark = new Color32(0x35, 0x26, 0x1B, 255), Cream = new Color32(0xFA, 0xF5, 0xEC, 255),
            PhotoBack = new Color32(0xEF, 0xE4, 0xD2, 255), SubText = new Color32(0x8A, 0x70, 0x58, 255), LabelText = new Color32(0x6E, 0x58, 0x43, 255);

        const float Bottom = 200f; // `임시` — 조이스틱 · 아래 버튼 위
        const float GaugeSeconds = 0.76f, GaugeStagger = 0.065f;

        void Open()
        {
            open = true;
            panel.SetActive(true);
            Layout(Screen.width > Screen.height);
            Refresh();

            var model = worker.Model;
            photo.enabled = model != null;
            if (model != null) StaffPortrait.Capture(model, portrait, PhotoBack);

            DOTween.Kill(this);
            card.anchoredPosition = new Vector2(0f, -card.sizeDelta.y);
            group.alpha = 0f;
            group.blocksRaycasts = true;
            card.DOAnchorPosY(Bottom, 0.36f).SetEase(Ease.OutBack, 0.8f).SetUpdate(true).SetId(this).SetLink(panel);
            group.DOFade(1f, 0.24f).SetUpdate(true).SetId(this).SetLink(panel);

            var stats = worker.Stats;
            var max = database.Staff.StatMax;
            PlayGauge(0, stats.moveSpeed, max);
            PlayGauge(1, stats.carry, max);
            PlayGauge(2, stats.accuracy, max);
            PlayGauge(3, stats.stressMax, max);
            totalLabel.text = $"합계 {stats.Total}/{max * gauges.Length}";
        }

        void Close()
        {
            open = false;
            group.blocksRaycasts = false;
            DOTween.Kill(this);
            foreach (var gauge in gauges) gauge.Show(1f);
            card.DOAnchorPosY(-card.sizeDelta.y, 0.2f).SetEase(Ease.InQuad).SetUpdate(true).SetId(this).SetLink(panel).OnComplete(() => panel.SetActive(false));
            group.DOFade(0f, 0.2f).SetUpdate(true).SetId(this).SetLink(panel);
        }

        // ── 게이지 ──

        /// <summary>캡슐 게이지 한 줄. 양 끝 반원은 그대로, 가운데 직선 길이만 바뀐다 (폭은 높이 아래로 안 줄임 = 원).</summary>
        sealed class Gauge
        {
            public RectTransform Row, Track, Fill;
            public TextMeshProUGUI Name, Number;
            public int Value, Max;
            int shown;

            public void Show(float progress)
            {
                var full = Track.sizeDelta.x - GaugeLine * 2f;
                Fill.gameObject.SetActive(progress > 0f && Value > 0);
                Fill.sizeDelta = new Vector2(Mathf.Clamp(full * Value / Max * progress, GaugeFill, full), GaugeFill);
                var number = Mathf.Min(Value, Mathf.RoundToInt(Value * progress));
                if (progress > 0f && number == shown) return;
                shown = number;
                Number.text = $"{number}/{Max}";
            }
        }

        const float GaugeHeight = 34f, GaugeLine = 4f, GaugeFill = GaugeHeight - GaugeLine * 2f;

        void PlayGauge(int index, int value, int max)
        {
            var gauge = gauges[index];
            gauge.Max = Mathf.Max(1, max);
            gauge.Value = Mathf.Clamp(value, 0, gauge.Max);
            gauge.Show(0f);
            var full = gauge.Value == gauge.Max; // 가득이면 튕기지 않음 (사용자)
            DOVirtual.Float(0f, 1f, GaugeSeconds, gauge.Show).SetDelay(index * GaugeStagger)
                .SetEase((time, duration, _, _) => full ? OutQuint(time / duration) : OutQuintBound(time / duration))
                .SetUpdate(true).SetId(this).SetLink(panel);
        }

        static float OutQuint(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 5f);

        /// <summary>OutQuint로 7.5% 넘게 갔다가 끝에서 흔들리며 1로 (샘플 UI와 같은 식).</summary>
        static float OutQuintBound(float t)
        {
            const float split = 0.68f, overshoot = 0.075f;
            if (t >= 1f) return 1f;
            if (t < split) return OutQuint(t / split) * (1f + overshoot);
            var v = (t - split) / (1f - split);
            return 1f + overshoot * Mathf.Pow(1f - v, 1.8f) * Mathf.Cos(v * Mathf.PI * 1.5f);
        }

        // ── 글 (바뀔 때만) ──

        (StaffWorker worker, Data.StaffRole? role, bool key, int unpaid, int days, int stress, bool rest, int traits) shownInfo;

        void Refresh()
        {
            var landscape = Screen.width > Screen.height;
            if (landscape != laidLandscape) Layout(landscape); // 화면 회전

            var rules = database.Staff;
            var part = partService != null ? Mathf.Max(1, partService.Part.CurrentValue) : 1;
            var duty = worker.Duty;
            var role = duty.GetRoleForPart(part);
            var stress = worker.Stress;
            var info = (worker, role, role != null && duty.HasKeyForPart(part), duty.UnpaidWage, duty.UnpaidDays, Mathf.FloorToInt(stress.Value), stress.Full, worker.Traits.Version);
            if (info.Equals(shownInfo)) return;
            shownInfo = info;

            header.color = role is { } r ? Color.Lerp(rules.GetRoleColor(r), Dark, 0.25f) : SubText; // 밝은 직무 색 위에서도 크림색 글이 읽히게
            codeLabel.text = $"STAFF #{worker.Number:00}";
            roleLabel.text = role is { } named ? APC.Data.StaffRules.RoleName(named) + (info.Item3 ? "  <color=#FFD75E>열쇠</color>" : "") : "대기 명단";
            nameLabel.text = worker.DisplayName;
            wageLabel.text = $"일급 ₩{worker.Traits.ApplyWage(rules.GetWage(worker.Stats.Total)):N0}";
            var stressText = $"스트레스 {info.Item6}/{Mathf.RoundToInt(stress.Max)}";
            stateLabel.text = (stress.Full ? $"<color=#C8372D>{stressText}</color>" : stressText)
                + (duty.UnpaidWage > 0 ? $"    <color=#C4551A>밀린 일급 ₩{duty.UnpaidWage:N0} · {duty.UnpaidDays}일</color>" : "");
            if (StaffTraits.Summarize(database.Traits, worker.Stats, worker.Traits.Slots) is { Length: > 0 } traits) stateLabel.text += $"    <size=80%><color=#28757A>{traits}</color></size>"; // 특성 시연 씬만 (IdeaProposal 4.4)

            // 머리띠: 왼쪽 번호 · 직무, 오른쪽 일급 · ✕
            var x = 34f + codeLabel.preferredWidth + 18f;
            Place(roleChip, x, 16f, roleLabel.preferredWidth + 32f, HeaderHeight - 32f);
            var wage = wageLabel.preferredWidth + 18f; // 글 폭에 돈 그림 자리(margin)가 들어 있음
            Place(wageChip, card.sizeDelta.x - 92f - wage, 12f, wage, HeaderHeight - 24f);
        }

        // ── 배치 ──

        const float HeaderHeight = 80f;

        void Layout(bool landscape)
        {
            laidLandscape = landscape;
            shownInfo = default; // 머리띠 칸은 Refresh가 새 폭에 맞춰 다시 놓음
            scaler.referenceResolution = landscape ? new Vector2(1920f, 1080f) : new Vector2(1080f, 1920f); // 화면 회전 — 가로는 1920 × 1080 기준
            var width = landscape ? 1240f : 1000f;
            var photoSize = landscape ? 160f : 210f;
            var body = photoSize + 84f; // 사진 + 이름 · 합계
            var top = HeaderHeight + 26f;
            card.sizeDelta = new Vector2(width, top + body + 24f);
            Place(headerRect, 7f, 7f, width - 14f, HeaderHeight - 7f);
            Place(headerLine, 7f, HeaderHeight, width - 14f, 5f);
            Place(closeRect, width - 78f, 16f, 50f, 50f);
            Place(frameRect, 36f, top, photoSize, photoSize);
            Place(nameLabel.rectTransform, 16f, top + photoSize + 8f, photoSize + 40f, 42f);
            Place(totalLabel.rectTransform, 16f, top + photoSize + 48f, photoSize + 40f, 32f);
            Place(divider, 36f + photoSize + 30f, top, 4f, body);

            var left = 36f + photoSize + 64f;
            var columns = landscape ? 2 : 1;
            var rows = gauges.Length / columns;
            const float gap = 44f, nameWidth = 150f, numberWidth = 72f;
            var rowWidth = (width - 40f - left - gap * (columns - 1)) / columns;
            var rowHeight = (body - 46f) / rows;
            for (var i = 0; i < gauges.Length; i++)
            {
                var gauge = gauges[i];
                Place(gauge.Row, left + i % columns * (rowWidth + gap), top + i / columns * rowHeight, rowWidth, rowHeight);
                Place(gauge.Name.rectTransform, 0f, 0f, nameWidth, rowHeight);
                Place(gauge.Track, nameWidth, (rowHeight - GaugeHeight) * 0.5f, rowWidth - nameWidth - numberWidth, GaugeHeight);
                Place(gauge.Number.rectTransform, rowWidth - numberWidth, 0f, numberWidth, rowHeight);
                if (gauge.Max > 0) gauge.Show(1f); // 보는 중에 회전하면 새 폭으로 (연출 중이면 다음 프레임이 이어 감)
            }
            Place(stateLabel.rectTransform, left, top + body - 44f, width - 40f - left, 44f);
        }

        /// <summary>부모 왼쪽 위 기준 자리.</summary>
        static void Place(RectTransform rect, float x, float y, float width, float height)
        {
            rect.anchorMin = rect.anchorMax = rect.pivot = new Vector2(0f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
        }

        // ── 만들기 ──

        RectTransform card, headerRect, headerLine, closeRect, frameRect, divider, roleChip, wageChip;
        CanvasGroup group;
        UIShape header;
        RawImage photo;
        RenderTexture portrait;
        TextMeshProUGUI codeLabel, roleLabel, wageLabel, nameLabel, totalLabel, stateLabel;
        readonly Gauge[] gauges = new Gauge[4];
        bool laidLandscape;
        TMP_FontAsset font;
        Sprite capsule;

        static StaffInfoSheet Build()
        {
            var root = new GameObject(nameof(StaffInfoSheet), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 450; // HUD 위, 끌기 링(500) 아래
            var sheet = root.AddComponent<StaffInfoSheet>();
            Spawn.Inject(root); // R2-5 (만들기는 주입값을 안 씀 — 열 때 읽는다)
            sheet.scaler = root.GetComponent<CanvasScaler>();
            sheet.scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            sheet.scaler.matchWidthOrHeight = 0.5f;
            sheet.BuildCard();
            return sheet;
        }

        void BuildCard()
        {
            font = System.Array.Find(Resources.FindObjectsOfTypeAll<TMP_FontAsset>(), f => f.name == "TmoneyRoundWindExtraBold SDF"); // StaffDragger와 같은 폰트
            capsule = Resources.Load<Sprite>("HUD_Capsule");

            card = Node("Card", transform);
            panel = card.gameObject;
            group = panel.AddComponent<CanvasGroup>();
            card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0f);

            Stretch(Shape("Shadow", card, new Color32(0x3D, 0x2D, 0x20, 255), 42f), 0f, -14f);
            var back = Shape("Back", card, Cream, 42f, Brown, 7f);
            Stretch(back, 0f, 0f);
            back.raycastTarget = true; // 명찰 위 탭은 안 닫힘 (UiHitTest)

            header = Shape("Header", card, Brown, 35f, default, 0f, true);
            headerRect = header.rectTransform;
            headerLine = Shape("HeaderLine", card, Brown, 0f).rectTransform;

            // 명찰 집게
            var clip = Shape("Clip", card, new Color32(0x6E, 0x56, 0x41, 255), 12f, Dark, 5f).rectTransform;
            clip.anchorMin = clip.anchorMax = new Vector2(0.5f, 1f);
            clip.anchoredPosition = new Vector2(0f, 4f);
            clip.sizeDelta = new Vector2(150f, 42f);
            var slot = Capsule("Slot", clip, new Color(Cream.r, Cream.g, Cream.b, 0.8f), 12f);
            slot.sizeDelta = new Vector2(88f, 12f);

            codeLabel = Text("Code", card, 28f, Cream, TextAlignmentOptions.MidlineLeft);
            Place(codeLabel.rectTransform, 34f, 10f, 260f, HeaderHeight - 14f);
            roleChip = Shape("Role", card, new Color(Dark.r, Dark.g, Dark.b, 0.4f), 14f).rectTransform;
            roleLabel = Text("Label", roleChip, 28f, Cream, TextAlignmentOptions.Center);
            Stretch(roleLabel, 0f, 0f);

            wageChip = Shape("Wage", card, new Color(Dark.r, Dark.g, Dark.b, 0.4f), 14f).rectTransform;
            var money = Node("Money", wageChip).gameObject.AddComponent<Image>();
            money.sprite = System.Array.Find(Resources.LoadAll<Sprite>("HUD_UIMoney"), s => s.name == "UIMoney_0"); // 돈다발 + 동전
            money.preserveAspect = true;
            money.raycastTarget = false;
            Place(money.rectTransform, 8f, 1f, 62f, HeaderHeight - 26f);
            wageLabel = Text("Label", wageChip, 30f, Cream, TextAlignmentOptions.MidlineLeft);
            Stretch(wageLabel, 0f, 0f);
            wageLabel.margin = new Vector4(74f, 0f, 0f, 0f);

            var close = Shape("Close", card, Cream, 12f, Dark, 4f);
            close.raycastTarget = true;
            closeRect = close.rectTransform;
            var button = close.gameObject.AddComponent<Button>();
            button.targetGraphic = close;
            button.onClick.AddListener(Hide);
            var cross = Node("Icon", closeRect).gameObject.AddComponent<Image>();
            cross.sprite = Resources.Load<Sprite>("HUD_IconClose");
            cross.color = Brown;
            cross.raycastTarget = false;
            Stretch(cross, 0f, 0f, 11f);

            // 증명사진
            frameRect = Shape("Frame", card, Brown, 26f).rectTransform;
            var mask = Shape("Mask", frameRect, PhotoBack, 20f);
            Stretch(mask, 0f, 0f, 6f);
            mask.gameObject.AddComponent<Mask>();
            photo = Node("Photo", mask.transform).gameObject.AddComponent<RawImage>();
            photo.raycastTarget = false;
            portrait = new RenderTexture(256, 256, 24) { name = "StaffPortrait", antiAliasing = 4 };
            photo.texture = portrait;
            Stretch(photo, 0f, 0f);
            nameLabel = Text("Name", card, 34f, Brown, TextAlignmentOptions.Center);
            totalLabel = Text("Total", card, 25f, SubText, TextAlignmentOptions.Center);

            // 점선
            divider = Node("Divider", card);
            const int dashes = 11;
            for (var i = 0; i < dashes; i++)
            {
                var dash = Shape("Dash", divider, new Color32(0xDF, 0xCF, 0xAF, 255), 2f).rectTransform;
                dash.anchorMin = new Vector2(0f, (i + 0.2f) / dashes);
                dash.anchorMax = new Vector2(1f, (i + 0.8f) / dashes);
                dash.offsetMin = dash.offsetMax = Vector2.zero;
            }

            BuildGauge(0, "이동속도", new Color32(0x6F, 0x82, 0x5A, 255));
            BuildGauge(1, "힘", new Color32(0xC8, 0x6D, 0x44, 255));
            BuildGauge(2, "정확도", new Color32(0xD4, 0x9B, 0x35, 255));
            BuildGauge(3, "멘탈", new Color32(0x7D, 0x6A, 0x8A, 255)); // 스트레스 최대치 능력치
            stateLabel = Text("State", card, 28f, LabelText, TextAlignmentOptions.MidlineLeft);
            panel.SetActive(false);
        }

        void BuildGauge(int index, string title, Color color)
        {
            var row = Node(title, card);
            var track = Capsule("Track", row, new Color32(0xBF, 0xA8, 0x86, 255), GaugeHeight);
            var inner = Capsule("Inner", track, new Color32(0xE5, 0xD7, 0xC2, 255), GaugeFill);
            inner.anchorMin = Vector2.zero;
            inner.anchorMax = Vector2.one;
            inner.offsetMin = Vector2.one * GaugeLine;
            inner.offsetMax = Vector2.one * -GaugeLine;
            var fill = Capsule("Fill", track, color, GaugeFill);
            Place(fill, GaugeLine, GaugeLine, GaugeFill, GaugeFill);
            gauges[index] = new Gauge
            {
                Row = row, Track = track, Fill = fill,
                Name = Text("Name", row, 30f, LabelText, TextAlignmentOptions.MidlineLeft),
                Number = Text("Number", row, 30f, Brown, TextAlignmentOptions.MidlineRight),
            };
            gauges[index].Name.text = title;
        }

        static RectTransform Node(string name, Transform parent)
        {
            var rect = (RectTransform)new GameObject(name, typeof(RectTransform)).transform;
            rect.SetParent(parent, false);
            return rect;
        }

        static UIShape Shape(string name, Transform parent, Color fill, float radius, Color outline = default, float outlineWidth = 0f, bool topOnly = false)
        {
            var shape = Node(name, parent).gameObject.AddComponent<UIShape>();
            shape.Setup(UIShape.Kind.RoundRect, fill, outline, outlineWidth, radius, topOnly);
            return shape;
        }

        /// <summary>양 끝이 지름 = 높이인 반원인 캡슐 (Sliced — 폭이 바뀌어도 반원은 그대로).</summary>
        RectTransform Capsule(string name, Transform parent, Color color, float height)
        {
            var image = Node(name, parent).gameObject.AddComponent<Image>();
            image.sprite = capsule;
            image.type = Image.Type.Sliced;
            image.pixelsPerUnitMultiplier = capsule.rect.height / height;
            image.color = color;
            image.raycastTarget = false;
            return image.rectTransform;
        }

        TextMeshProUGUI Text(string name, Transform parent, float size, Color color, TextAlignmentOptions alignment)
        {
            var text = Node(name, parent).gameObject.AddComponent<TextMeshProUGUI>();
            if (font != null) text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }

        static void Stretch(Graphic graphic, float x, float y, float inset = 0f)
        {
            var rect = graphic.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(x + inset, y + inset);
            rect.offsetMax = new Vector2(x - inset, y - inset);
        }
    }
}
