using APC.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using APC.Visuals;

namespace APC.EditorTools
{
    /// <summary>
    /// HUD Canvas에 설정 창(SettingsPopup)을 가로(Body) · 세로(BodyPortrait) 두 벌 하이어라키로, 설정 버튼(SettingsButton)을 시계 패널 옆에 배치한다 (시안 설정샘플UI.html).
    /// 치수는 시안 px × 배율(가로 2.3 · 세로 2.8)로 정한다. 만든 뒤 씬을 저장한다.
    /// 메뉴: APC/UI/Build Settings Popup (이미 있으면 멈춤) · APC/UI/Rebuild Settings Popup (지우고 다시 — 손으로 고친 값 사라짐)
    /// </summary>
    public static class SettingsPopupBuilder
    {
        const string RootName = "SettingsPopup";
        const string ButtonName = "SettingsButton";
        // 시계 패널(PartDialHud) 그림 = 오른쪽에서 50 ~ 210, 위에서 ~279 (가로 · 세로 같음, 2026-12-07 잰 값)
        const float ButtonX = -(210f + 16f);  // 가로: 시계 패널 왼쪽 + 16 띄움
        const float ButtonY = -50f;
        static readonly Vector2 ButtonPortraitPos = new(-(50f + (160f - 104f) * 0.5f), -(279f + 16f)); // 세로: 돈 패널과 겹쳐 시계 패널 아래 가운데
        const string HazardPath = "Assets/Resources/HUD_HazardStripe.png";
        const string FontPath = "Assets/Fonts/TmoneyRoundWindExtraBold SDF.asset";
        const float LandscapeScale = 2.3f;
        const float PortraitScale = 2.8f;

        static readonly Color Ink = Hex("#3D2D20");
        static readonly Color Brown = Hex("#4A3728");
        static readonly Color Paper = Hex("#FAF5EC");
        static readonly Color HeaderBg = Hex("#EFE4D2");
        static readonly Color SectionBg = Hex("#F2E7D5");
        static readonly Color SectionLine = Hex("#D9C3A3");
        static readonly Color SubText = Hex("#8A7058");
        static readonly Color Yellow = Hex("#E6B645");
        static readonly Color TrackBg = Hex("#DFCFAF");
        static readonly Color TrackLine = Hex("#BFA886");
        static readonly Color NotchLine = Hex("#35261B");
        static readonly Color NotchShadow = Hex("#8C735B");
        static readonly Color LabelNormal = Hex("#6E5843");
        static readonly Color Green = Hex("#6F825A");
        static readonly Color Orange = Hex("#C86D44");
        static readonly Color BadgeGuest = Hex("#DFCFAF");
        static readonly Color BadgeGuestText = Hex("#7A624D");
        static readonly Color Dim = new(0.165f, 0.122f, 0.086f, 0.58f);

        static float S = 1f;
        static TMP_FontAsset font;
        static Sprite hazard;

        static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString(hex, out var c);
            return c;
        }

        static float P(float px) => px * S;

        [MenuItem("APC/UI/Build Settings Popup")]
        public static void Build() => Run(false);

        [MenuItem("APC/UI/Rebuild Settings Popup")]
        public static void Rebuild() => Run(true);

        static void Run(bool overwrite)
        {
            var canvas = FindHudCanvas();
            if (canvas == null)
            {
                Debug.LogError("[SettingsPopupBuilder] 열린 씬에서 HUD Canvas를 찾지 못했습니다.");
                return;
            }
            var existing = canvas.transform.Find(RootName);
            var existingButton = canvas.transform.Find(ButtonName);
            if (existing != null || existingButton != null)
            {
                if (!overwrite)
                {
                    Debug.LogWarning("[SettingsPopupBuilder] SettingsPopup · SettingsButton이 이미 있습니다. 덮어쓰려면 APC/UI/Rebuild Settings Popup.");
                    return;
                }
                if (existing != null) Object.DestroyImmediate(existing.gameObject);
                if (existingButton != null) Object.DestroyImmediate(existingButton.gameObject);
            }

            font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontPath);
            hazard = AssetDatabase.LoadAssetAtPath<Sprite>(HazardPath);
            if (font == null || hazard == null)
            {
                Debug.LogError("[SettingsPopupBuilder] 폰트 또는 HUD_HazardStripe 스프라이트가 없습니다.");
                return;
            }

            // HUD 설정 버튼 (시계 패널 왼쪽)
            var openButton = BuildOpenButton(canvas.transform);
            var dial = canvas.transform.Find("PartDialHud");
            if (dial != null) openButton.transform.SetSiblingIndex(dial.GetSiblingIndex() + 1);
            openButton.gameObject.SetActive(false); // HUD 규칙: 꺼진 채 저장, UiBootstrap이 켬

            // 창 (ContractPopup과 같은 구조: 루트 항상 켬 → Body · BodyPortrait 중 한 벌만 켬)
            var root = Node(RootName, canvas.transform);
            Stretch(root);
            root.SetAsLastSibling();
            var popup = root.gameObject.AddComponent<SettingsPopup>();

            var so = new SerializedObject(popup);
            so.FindProperty("openButton").objectReferenceValue = openButton;
            BuildView(so.FindProperty("landscape"), root, true);
            BuildView(so.FindProperty("portrait"), root, false);
            so.ApplyModifiedPropertiesWithoutUndo();

            root.Find("Body").gameObject.SetActive(false);
            root.Find("BodyPortrait").gameObject.SetActive(false);
            root.gameObject.SetActive(false);

            var scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Selection.activeGameObject = root.gameObject;
            Debug.Log($"[SettingsPopupBuilder] {scene.name} 씬 HUD Canvas/{RootName} (Body · BodyPortrait) · {ButtonName} 생성 · 저장 완료.");
        }

        /// <summary>
        /// HUD 오른쪽 위, 시계 패널(PartDialHud: 오른쪽 위 −50, −50 · 폭 200) 왼쪽의 톱니 프레스 버튼.
        /// HUD 캔버스 단위 그대로(배율 1) — 가로 · 세로 같은 자리 규칙.
        /// </summary>
        static Button BuildOpenButton(Transform canvas)
        {
            S = 1f;
            const float size = 104f, depth = 10f;
            var button = PressBtn((RectTransform)canvas, ButtonName, Brown, Ink, 5f, 24f, depth, depth - 2f, out var face);
            Place(button.rectTransform(), TopRight, TopRight, TopRight, new Vector2(ButtonX, ButtonY), new Vector2(size, size + depth));
            var orient = button.gameObject.AddComponent<OrientationRect>();
            var oso = new SerializedObject(orient);
            oso.FindProperty("portraitAnchorMin").vector2Value = TopRight;
            oso.FindProperty("portraitAnchorMax").vector2Value = TopRight;
            oso.FindProperty("portraitPivot").vector2Value = TopRight;
            oso.FindProperty("portraitPosition").vector2Value = ButtonPortraitPos;
            oso.FindProperty("portraitSize").vector2Value = new Vector2(size, size + depth);
            oso.ApplyModifiedPropertiesWithoutUndo();

            var gear = Node("Gear", face.rectTransform);
            Place(gear, Center, Center, Center, Vector2.zero, new Vector2(64f, 64f));
            for (int i = 0; i < 8; i++)
            {
                var tooth = Shape(gear, "Tooth" + i, UIShape.Kind.RoundRect, Yellow, Yellow, 0f, 3f).rectTransform;
                float a = i * 45f;
                var dir = Quaternion.Euler(0f, 0f, a) * Vector3.up;
                Place(tooth, Center, Center, Center, (Vector2)(dir * 24f), new Vector2(14f, 16f));
                tooth.localEulerAngles = new Vector3(0f, 0f, a);
            }
            var ring = Shape(gear, "Ring", UIShape.Kind.Ring, Yellow, Yellow, 0f, 0f);
            ring.RingWidth = 13f;
            Place(ring.rectTransform, Center, Center, Center, Vector2.zero, new Vector2(50f, 50f));
            return button;
        }

        static Canvas FindHudCanvas()
        {
            var scene = SceneManager.GetActiveScene();
            foreach (var c in Resources.FindObjectsOfTypeAll<Canvas>())
                if (c.gameObject.scene == scene && c.name == "HUD Canvas") return c;
            return null;
        }

        // ───────────────────────── 레이아웃 한 벌 ─────────────────────────

        static void BuildView(SerializedProperty view, RectTransform parent, bool landscape)
        {
            S = landscape ? LandscapeScale : PortraitScale;
            var layout = Node(landscape ? "Body" : "BodyPortrait", parent);
            Stretch(layout);
            var dim = Node("Dim", layout);
            Stretch(dim);
            var dimImage = dim.gameObject.AddComponent<Image>();
            dimImage.color = Dim;
            dimImage.raycastTarget = true; // 뒤 게임 터치 막기

            float frame = P(3f + 9f);                 // 바깥 테두리 + 사선 띠
            float outline = P(2.5f);                  // 본체 테두리
            float popupW = P(landscape ? 660f : 342f);
            float bodyW = popupW - frame * 2f;
            float pad = P(landscape ? 14f : 16f);
            float gap = P(landscape ? 12f : 14f);
            float actionsGap = landscape ? P(12f + 2f) : P(16f + 4f);
            float innerW = bodyW - pad * 2f;
            float headerH = outline + P(56f) + P(2f);

            float fpsH = P(128f);
            float shadowH = landscape ? fpsH : P(66f);
            float accountH = landscape ? P(60f) : P(108f);
            float actionsH = P(48f + 6f);
            float contentH = landscape
                ? fpsH + gap + accountH + actionsGap + actionsH
                : fpsH + gap + shadowH + gap + accountH + actionsGap + actionsH;
            float bodyH = headerH + pad + contentH + pad + outline;
            float popupH = bodyH + frame * 2f;

            // 팝업 틀 + 헤더
            var body = BuildFrame(layout, "Popup", popupW, popupH);
            var close = BuildHeader(body, outline, "환경 설정", "SITE SETTINGS", false);

            // 본문
            float y = headerH + pad;
            FpsNotchSelector fps;
            MorphToggle shadow;
            if (landscape)
            {
                float half = (innerW - gap) * 0.5f;
                var fpsRt = Section(body, "Fps");
                TopLeft(fpsRt, pad, y, half, fpsH);
                fps = BuildFps(fpsRt, half);
                var shadowRt = Section(body, "Shadow");
                TopLeft(shadowRt, pad + half + gap, y, half, fpsH);
                shadow = BuildShadow(shadowRt);
                y += fpsH + gap;
            }
            else
            {
                var fpsRt = Section(body, "Fps");
                TopStretch(fpsRt, pad, pad, y, fpsH);
                fps = BuildFps(fpsRt, innerW);
                y += fpsH + gap;
                var shadowRt = Section(body, "Shadow");
                TopStretch(shadowRt, pad, pad, y, shadowH);
                shadow = BuildShadow(shadowRt);
                y += shadowH + gap;
            }

            var accountRt = Section(body, "Account");
            TopStretch(accountRt, pad, pad, y, accountH);
            var account = BuildAccount(accountRt, landscape);
            y += accountH + actionsGap;

            float actionsW = landscape ? Mathf.Min(innerW, P(380f)) : innerW;
            var actions = Node("Actions", body);
            Place(actions, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -y), new Vector2(actionsW, actionsH));
            float btnW = (actionsW - P(12f)) * 0.5f;
            var resume = ActionButton(actions, "ResumeButton", "게임 재개", Green);
            Place(resume.rectTransform(), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(btnW, actionsH));
            var quit = ActionButton(actions, "QuitButton", "게임 종료", Orange);
            Place(quit.rectTransform(), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), Vector2.zero, new Vector2(btnW, actionsH));

            // 게임 종료 확인창 (설정 창 위, 꺼 둠)
            var confirm = BuildQuitConfirm(layout, landscape, out var confirmCancel, out var confirmQuit);

            view.FindPropertyRelative("quitConfirm").objectReferenceValue = confirm.gameObject;
            view.FindPropertyRelative("quitCancelButton").objectReferenceValue = confirmCancel;
            view.FindPropertyRelative("quitConfirmButton").objectReferenceValue = confirmQuit;
            view.FindPropertyRelative("root").objectReferenceValue = layout.gameObject;
            view.FindPropertyRelative("closeButton").objectReferenceValue = close;
            view.FindPropertyRelative("fps").objectReferenceValue = fps;
            view.FindPropertyRelative("shadow").objectReferenceValue = shadow;
            view.FindPropertyRelative("account").objectReferenceValue = account;
            view.FindPropertyRelative("resumeButton").objectReferenceValue = resume;
            view.FindPropertyRelative("quitButton").objectReferenceValue = quit;
        }

        // ───────────────────────── 부분 ─────────────────────────

        /// <summary>팝업 틀: 아래 그림자 · 진한 테두리 · 사선 띠(둥근 마스크) · 베이지 본체. 본체를 돌려준다.</summary>
        static RectTransform BuildFrame(RectTransform parent, string name, float width, float height)
        {
            float frame = P(3f + 9f);
            var popupRt = Node(name, parent);
            Place(popupRt, Center, Center, Center, new Vector2(0f, P(4f)), new Vector2(width, height));

            var dropShadow = Shape(popupRt, "DropShadow", UIShape.Kind.RoundRect, Ink, Ink, 0f, 16f);
            Shift(dropShadow.rectTransform, P(8f));
            var frameShape = Shape(popupRt, "Frame", UIShape.Kind.RoundRect, Ink, Ink, 0f, 16f);
            Stretch(frameShape.rectTransform);

            var clip = Shape(popupRt, "HazardMask", UIShape.Kind.RoundRect, Color.white, Color.white, 0f, 13f);
            Stretch(clip.rectTransform, P(3f), P(3f), P(3f), P(3f));
            clip.gameObject.AddComponent<Mask>().showMaskGraphic = false;
            var stripes = Node("Hazard", clip.rectTransform);
            Stretch(stripes);
            var stripeImage = stripes.gameObject.AddComponent<Image>();
            stripeImage.sprite = hazard;
            stripeImage.type = Image.Type.Tiled;
            stripeImage.pixelsPerUnitMultiplier = 0.4f;
            stripeImage.raycastTarget = false;

            var body = Shape(popupRt, "Body", UIShape.Kind.RoundRect, Paper, Ink, 2.5f, 12f).rectTransform;
            Stretch(body, frame, frame, frame, frame);
            return body;
        }

        /// <summary>
        /// 게임 종료 확인창 — 설정 창과 같은 틀(사선 띠 · 헤더) + 안내 글 + [취소](서브) · [종료](빨강) 프레스 버튼.
        /// 설정 창 위를 한 번 더 어둡게 덮는다. 루트를 돌려준다 (꺼진 채).
        /// </summary>
        static RectTransform BuildQuitConfirm(RectTransform layout, bool landscape, out Button cancel, out Button quit)
        {
            var root = Node("QuitConfirm", layout);
            Stretch(root);
            var dim = root.gameObject.AddComponent<Image>();
            dim.color = Dim;
            dim.raycastTarget = true; // 뒤 설정 창 터치 막기

            float frame = P(3f + 9f);
            float outline = P(2.5f);
            float pad = P(16f);
            float headerH = outline + P(56f) + P(2f);
            float messageH = P(52f);
            float buttonsH = P(48f + 6f);
            float popupW = P(landscape ? 320f : 300f);
            float bodyH = headerH + pad + messageH + P(18f) + buttonsH + pad + outline;
            var body = BuildFrame(root, "Dialog", popupW, bodyH + frame * 2f);
            BuildHeader(body, outline, "게임 종료", "QUIT GAME", true);

            float y = headerH + pad;
            var message = Label(body, "Message", "정말로 게임을 종료할까요?", 15f, Brown, TextAlignmentOptions.Center);
            TopStretch(message.rectTransform, pad, pad, y + P(4f), P(22f));
            var note = Label(body, "Note", "진행 상황은 자동으로 저장됩니다.", 11f, SubText, TextAlignmentOptions.Center);
            TopStretch(note.rectTransform, pad, pad, y + P(30f), P(16f));
            y += messageH + P(18f);

            var buttons = Node("Buttons", body);
            TopStretch(buttons, pad, pad, y, buttonsH);
            float innerW = popupW - frame * 2f - pad * 2f;
            float btnW = (innerW - P(12f)) * 0.5f;
            cancel = PressBtn(buttons, "CancelButton", HeaderBg, Ink, 2.5f, 12f, 6f, 5f, out var cancelFace);
            Place(cancel.rectTransform(), MidLeft, MidLeft, MidLeft, Vector2.zero, new Vector2(btnW, buttonsH));
            var cancelLabel = Label(cancelFace.rectTransform, "Label", "취소", 14f, Brown, TextAlignmentOptions.Center);
            Stretch(cancelLabel.rectTransform);
            quit = ActionButton(buttons, "QuitButton", "종료", Orange);
            Place(quit.rectTransform(), MidRight, MidRight, MidRight, Vector2.zero, new Vector2(btnW, buttonsH));

            root.gameObject.SetActive(false);
            return root;
        }

        /// <summary>헤더 (아이콘 · 제목 · 영문 부제). warning이면 아이콘 = 노란 "!" · 닫기 버튼 없음(null), 아니면 톱니 + 닫기 버튼.</summary>
        static Button BuildHeader(RectTransform body, float outline, string titleText, string subText, bool warning)
        {
            var header = Shape(body, "Header", UIShape.Kind.RoundRect, HeaderBg, HeaderBg, 0f, 12f - 2.5f, true).rectTransform;
            TopStretch(header, outline, outline, outline, P(56f));
            var line = Shape(body, "HeaderLine", UIShape.Kind.RoundRect, Ink, Ink, 0f, 0f).rectTransform;
            TopStretch(line, outline, outline, outline + P(56f), P(2f));

            var iconBox = Shape(header, "Icon", UIShape.Kind.RoundRect, Brown, Brown, 0f, 6f).rectTransform;
            Place(iconBox, MidLeft, MidLeft, MidLeft, new Vector2(P(16f), 0f), new Vector2(P(24f), P(24f)));
            if (warning)
            {
                var mark = Label(iconBox, "Mark", "!", 15f, Yellow, TextAlignmentOptions.Center);
                Stretch(mark.rectTransform);
            }
            else
            {
                var ring = Shape(iconBox, "Gear", UIShape.Kind.Ring, Yellow, Yellow, 0f, 0f);
                ring.RingWidth = P(3.2f);
                Place(ring.rectTransform, Center, Center, Center, Vector2.zero, new Vector2(P(13f), P(13f)));
                var dot = Shape(iconBox, "GearDot", UIShape.Kind.Circle, Yellow, Yellow, 0f, 0f);
                Place(dot.rectTransform, Center, Center, Center, Vector2.zero, new Vector2(P(4f), P(4f)));
            }

            float textX = P(16f + 24f + 8f);
            var title = Label(header, "Title", titleText, 14f, Brown, TextAlignmentOptions.BottomLeft);
            Place(title.rectTransform, MidLeft, MidLeft, new Vector2(0f, 0f), new Vector2(textX, P(-1f)), new Vector2(P(160f), P(18f)));
            var sub = Label(header, "Sub", subText, 10f, SubText, TextAlignmentOptions.TopLeft);
            Place(sub.rectTransform, MidLeft, MidLeft, new Vector2(0f, 1f), new Vector2(textX, P(-1f)), new Vector2(P(160f), P(13f)));
            if (warning) return null;

            var close = PressBtn(header, "CloseButton", HeaderBg, Brown, 2f, 8f, 4f, 3f, out var face);
            Place(close.rectTransform(), MidRight, MidRight, MidRight, new Vector2(-P(16f), -P(2f)), new Vector2(P(32f), P(32f + 4f)));
            var x = Node("Icon", face.rectTransform);
            Place(x, Center, Center, Center, Vector2.zero, new Vector2(P(18f), P(18f)));
            var xIcon = x.gameObject.AddComponent<MorphIcon>();
            xIcon.color = Brown;
            xIcon.raycastTarget = false;
            var iconSo = new SerializedObject(xIcon);
            iconSo.FindProperty("morph").floatValue = 0f;
            iconSo.FindProperty("strokeWidth").floatValue = 3.4f;
            iconSo.ApplyModifiedPropertiesWithoutUndo();
            return close;
        }

        static FpsNotchSelector BuildFps(RectTransform section, float width)
        {
            TitleBlock(section, "프레임 (FPS)", "화면 주사율 설정", false);

            var badge = Shape(section, "Readout", UIShape.Kind.RoundRect, Brown, Brown, 0f, 4f).rectTransform;
            Place(badge, TopRight, TopRight, TopRight, new Vector2(-P(14f), -P(18f)), new Vector2(P(58f), P(20f)));
            var readout = Label(badge, "Text", "60 FPS", 12f, Yellow, TextAlignmentOptions.Center);
            Stretch(readout.rectTransform);

            float trackH = P(44f);
            var track = Shape(section, "Track", UIShape.Kind.RoundRect, TrackBg, TrackLine, 2f, 12f).rectTransform;
            TopStretch(track, P(14f), P(14f), P(14f + 30f + 12f + 4f), trackH);
            float slotW = (width - P(28f) - P(12f)) / 3f;

            // 노치 (칸 글자 아래에 깔림): 그림자 · 아래 꼭지 · 몸통
            var notch = Node("Notch", track);
            Place(notch, Center, Center, Center, new Vector2(0f, P(4f)), new Vector2(slotW - P(1f), P(42f)));
            var notchShadow = Shape(notch, "Shadow", UIShape.Kind.RoundRect, NotchShadow, NotchShadow, 0f, 8f);
            Shift(notchShadow.rectTransform, P(5f));
            var pointer = Shape(notch, "Pointer", UIShape.Kind.RoundRect, NotchLine, NotchLine, 0f, 0f).rectTransform;
            Place(pointer, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), Center, Vector2.zero, new Vector2(P(8.5f), P(8.5f)));
            pointer.localEulerAngles = new Vector3(0f, 0f, 45f);
            var notchBody = Shape(notch, "Body", UIShape.Kind.RoundRect, Brown, NotchLine, 2f, 8f);
            Stretch(notchBody.rectTransform);

            int[] values = { 30, 60, 120 };
            var slots = new Button[3];
            var labels = new TMP_Text[3];
            for (int i = 0; i < 3; i++)
            {
                var slot = Node("Slot" + values[i], track);
                Place(slot, Center, Center, Center, new Vector2((i - 1) * slotW, 0f), new Vector2(slotW, trackH - P(12f)));
                var hit = slot.gameObject.AddComponent<UIRaycastArea>();
                var button = slot.gameObject.AddComponent<Button>();
                button.transition = Selectable.Transition.None;
                button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
                button.targetGraphic = hit;
                var label = Label(slot, "Label", values[i].ToString(), 12f, LabelNormal, TextAlignmentOptions.Center);
                Stretch(label.rectTransform);
                slots[i] = button;
                labels[i] = label;
            }

            var selector = section.gameObject.AddComponent<FpsNotchSelector>();
            var so = new SerializedObject(selector);
            so.FindProperty("notch").objectReferenceValue = notch;
            SetArray(so.FindProperty("slots"), slots);
            SetArray(so.FindProperty("labels"), labels);
            so.FindProperty("readout").objectReferenceValue = readout;
            so.FindProperty("index").intValue = 1;
            so.FindProperty("selectedColor").colorValue = Paper;
            so.FindProperty("normalColor").colorValue = LabelNormal;
            so.FindProperty("labelLift").floatValue = P(4f);
            so.ApplyModifiedPropertiesWithoutUndo();
            notch.anchoredPosition = new Vector2(0f, notch.anchoredPosition.y); // 60 칸
            return selector;
        }

        static MorphToggle BuildShadow(RectTransform section)
        {
            var sub = TitleBlock(section, "그림자 효과", "실시간 그림자 켜짐 (ON)", true);

            var toggle = Node("Toggle", section);
            Place(toggle, MidRight, MidRight, MidRight, new Vector2(-P(14f), 0f), new Vector2(P(74f), P(38f)));
            var track = Shape(toggle, "Track", UIShape.Kind.RoundRect, Green, Ink, 2f, 19f, false, true);
            Stretch(track.rectTransform);
            var inset = Shape(track.rectTransform, "InsetShade", UIShape.Kind.RoundRect, new Color(0f, 0f, 0f, 0.16f), Color.clear, 0f, 15f, true);
            TopStretch(inset.rectTransform, P(4f), P(4f), P(2f), P(3f));

            float thumbOff = P(4f + 15f);
            var thumb = Node("Thumb", toggle);
            Place(thumb, MidLeft, MidLeft, Center, new Vector2(thumbOff + P(36f), 0f), new Vector2(P(30f), P(30f)));
            var thumbShadow = Shape(thumb, "Shadow", UIShape.Kind.Circle, Ink, Ink, 0f, 0f);
            Shift(thumbShadow.rectTransform, P(2f));
            var thumbFace = Shape(thumb, "Face", UIShape.Kind.Circle, Paper, Ink, 2f, 0f);
            Stretch(thumbFace.rectTransform);
            var iconRt = Node("Icon", thumb);
            Place(iconRt, Center, Center, Center, Vector2.zero, new Vector2(P(18f), P(18f)));
            var icon = iconRt.gameObject.AddComponent<MorphIcon>();
            icon.color = Green;
            icon.raycastTarget = false;

            var morph = toggle.gameObject.AddComponent<MorphToggle>();
            var so = new SerializedObject(morph);
            so.FindProperty("isOn").boolValue = true;
            so.FindProperty("track").objectReferenceValue = track;
            so.FindProperty("thumb").objectReferenceValue = thumb;
            so.FindProperty("icon").objectReferenceValue = icon;
            so.FindProperty("stateLabel").objectReferenceValue = sub;
            so.FindProperty("thumbOffX").floatValue = thumbOff;
            so.FindProperty("travel").floatValue = P(36f);
            so.ApplyModifiedPropertiesWithoutUndo();
            return morph;
        }

        static SettingsAccountView BuildAccount(RectTransform section, bool landscape)
        {
            var status = TitleBlock(section, "계정 연동", "게스트 계정 (미연동)", landscape);

            float btnW = P(150f);
            var badge = Shape(section, "Badge", UIShape.Kind.RoundRect, BadgeGuest, Color.clear, 0f, 4f);
            var google = PressBtn(section, "GoogleButton", HeaderBg, Brown, 2f, 8f, 4f, 3f, out var face);
            if (landscape)
            {
                Place(google.rectTransform(), MidRight, MidRight, MidRight, new Vector2(-P(16f), 0f), new Vector2(btnW, P(36f + 4f)));
                Place(badge.rectTransform, MidRight, MidRight, MidRight, new Vector2(-P(16f) - btnW - P(12f), P(2f)), new Vector2(P(64f), P(18f)));
            }
            else
            {
                Place(badge.rectTransform, TopRight, TopRight, TopRight, new Vector2(-P(14f), -P(19f)), new Vector2(P(64f), P(18f)));
                TopStretch(google.rectTransform(), P(14f), P(14f), P(14f + 30f + 10f), P(36f + 4f));
            }
            var badgeText = Label(badge.rectTransform, "Text", "GUEST", 10f, BadgeGuestText, TextAlignmentOptions.Center);
            Stretch(badgeText.rectTransform);

            var content = Node("Content", face.rectTransform);
            Stretch(content);
            var row = content.gameObject.AddComponent<HorizontalLayoutGroup>();
            row.childAlignment = TextAnchor.MiddleCenter;
            row.spacing = P(6f);
            row.childControlWidth = true;
            row.childControlHeight = false;
            row.childForceExpandWidth = false;
            row.childForceExpandHeight = false;
            var g = Shape(content, "G", UIShape.Kind.Circle, Brown, Brown, 0f, 0f);
            g.rectTransform.sizeDelta = new Vector2(P(16f), P(16f));
            var gLayout = g.gameObject.AddComponent<LayoutElement>();
            gLayout.preferredWidth = P(16f);
            gLayout.preferredHeight = P(16f);
            var gText = Label(g.rectTransform, "Text", "G", 10f, Paper, TextAlignmentOptions.Center);
            Stretch(gText.rectTransform);
            var label = Label(content, "Label", "Google 연동", 11f, Brown, TextAlignmentOptions.Center);
            label.rectTransform.sizeDelta = new Vector2(P(90f), P(16f));

            var view = section.gameObject.AddComponent<SettingsAccountView>();
            var so = new SerializedObject(view);
            so.FindProperty("googleButton").objectReferenceValue = google;
            so.FindProperty("statusText").objectReferenceValue = status;
            so.FindProperty("badge").objectReferenceValue = badge;
            so.FindProperty("badgeText").objectReferenceValue = badgeText;
            so.FindProperty("buttonFace").objectReferenceValue = face;
            so.FindProperty("buttonLabel").objectReferenceValue = label;
            so.ApplyModifiedPropertiesWithoutUndo();
            return view;
        }

        static Button ActionButton(RectTransform parent, string name, string text, Color fill)
        {
            var button = PressBtn(parent, name, fill, Ink, 2.5f, 12f, 6f, 5f, out var face);
            var label = Label(face.rectTransform, "Label", text, 14f, Paper, TextAlignmentOptions.Center);
            Stretch(label.rectTransform);
            return button;
        }

        /// <summary>제목 + 작은 설명. middle이면 칸 세로 가운데, 아니면 위(안쪽 14). 설명 글자를 돌려준다.</summary>
        static TextMeshProUGUI TitleBlock(RectTransform section, string title, string sub, bool middle)
        {
            var block = Node("Text", section);
            if (middle) Place(block, MidLeft, MidLeft, MidLeft, new Vector2(P(14f), 0f), new Vector2(P(200f), P(30f)));
            else Place(block, TopLeft2, TopLeft2, TopLeft2, new Vector2(P(14f), -P(14f)), new Vector2(P(200f), P(30f)));
            var t = Label(block, "Title", title, 12f, Brown, TextAlignmentOptions.TopLeft);
            Place(t.rectTransform, TopLeft2, new Vector2(1f, 1f), TopLeft2, Vector2.zero, new Vector2(0f, P(16f)));
            var s = Label(block, "Sub", sub, 10f, SubText, TextAlignmentOptions.BottomLeft);
            Place(s.rectTransform, Vector2.zero, new Vector2(1f, 0f), Vector2.zero, Vector2.zero, new Vector2(0f, P(13f)));
            return s;
        }

        static RectTransform Section(RectTransform parent, string name)
            => Shape(parent, name, UIShape.Kind.RoundRect, SectionBg, SectionLine, 2f, 12f).rectTransform;

        /// <summary>프레스 버튼: 루트(터치 · Button · PressButton) → Shadow(depth만큼 아래) · Face. 루트 높이 = 면 높이 + depth.</summary>
        static Button PressBtn(RectTransform parent, string name, Color fill, Color line, float lineW, float radius, float depth, float press, out UIShape face)
        {
            var root = Node(name, parent);
            var hit = root.gameObject.AddComponent<UIRaycastArea>();
            var button = root.gameObject.AddComponent<Button>();
            button.transition = Selectable.Transition.None;
            button.navigation = new UnityEngine.UI.Navigation { mode = UnityEngine.UI.Navigation.Mode.None };
            button.targetGraphic = hit;

            var shadow = Shape(root, "Shadow", UIShape.Kind.RoundRect, line, line, 0f, radius);
            Stretch(shadow.rectTransform, 0f, 0f, P(depth), 0f);
            face = Shape(root, "Face", UIShape.Kind.RoundRect, fill, line, lineW, radius);
            Stretch(face.rectTransform, 0f, 0f, 0f, P(depth));

            var press3d = root.gameObject.AddComponent<PressButton>();
            var so = new SerializedObject(press3d);
            so.FindProperty("face").objectReferenceValue = face.rectTransform;
            so.FindProperty("selectable").objectReferenceValue = button;
            so.FindProperty("pressDepth").floatValue = P(press);
            so.ApplyModifiedPropertiesWithoutUndo();
            return button;
        }

        // ───────────────────────── 도우미 ─────────────────────────

        static readonly Vector2 Center = new(0.5f, 0.5f);
        static readonly Vector2 MidLeft = new(0f, 0.5f);
        static readonly Vector2 MidRight = new(1f, 0.5f);
        static readonly Vector2 TopRight = new(1f, 1f);
        static readonly Vector2 TopLeft2 = new(0f, 1f);

        static RectTransform rectTransform(this Component c) => (RectTransform)c.transform;

        static RectTransform Node(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.layer = LayerMask.NameToLayer("UI");
            var rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
            return rt;
        }

        /// <summary>radius · outline은 시안 px (배율 곱함).</summary>
        static UIShape Shape(Transform parent, string name, UIShape.Kind kind, Color fill, Color outline, float outlineW, float radius, bool topOnly = false, bool raycast = false)
        {
            var rt = Node(name, parent);
            var shape = rt.gameObject.AddComponent<UIShape>();
            shape.Setup(kind, fill, outline, P(outlineW), P(radius), topOnly);
            shape.raycastTarget = raycast;
            return shape;
        }

        /// <summary>글자 크기는 시안 px (배율 곱함).</summary>
        static TextMeshProUGUI Label(Transform parent, string name, string text, float sizePx, Color color, TextAlignmentOptions align)
        {
            var rt = Node(name, parent);
            var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
            t.font = font;
            t.text = text;
            t.fontSize = P(sizePx);
            t.color = color;
            t.alignment = align;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Overflow;
            t.raycastTarget = false;
            return t;
        }

        static void Place(RectTransform rt, Vector2 anchorMin, Vector2 anchorMax, Vector2 pivot, Vector2 pos, Vector2 size)
        {
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.pivot = pivot;
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;
        }

        static void Stretch(RectTransform rt, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.pivot = Center;
            rt.offsetMin = new Vector2(left, bottom);
            rt.offsetMax = new Vector2(-right, -top);
        }

        /// <summary>부모를 꽉 채운 채 아래로 d만큼 민다 (그림자).</summary>
        static void Shift(RectTransform rt, float d) => Stretch(rt, 0f, 0f, d, -d);

        static void TopLeft(RectTransform rt, float x, float y, float w, float h)
            => Place(rt, TopLeft2, TopLeft2, TopLeft2, new Vector2(x, -y), new Vector2(w, h));

        static void TopStretch(RectTransform rt, float left, float right, float y, float h)
        {
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(0.5f, 1f);
            rt.anchoredPosition = new Vector2((left - right) * 0.5f, -y);
            rt.sizeDelta = new Vector2(-(left + right), h);
        }

        static void SetArray(SerializedProperty prop, Object[] items)
        {
            prop.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }
    }
}
