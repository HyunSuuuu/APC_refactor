using System.IO;
using APC.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace APC.EditorTools
{
    /// <summary>
    /// HUD Canvas에 오프라인 보상 '크래프트 월급 봉투' 팝업(OfflineRewardPopup)을
    /// 가로(Body) · 세로(BodyPortrait, 좌우 여백 15 → 폭 1050) 분리 하이어라키로 배치한다.
    /// 진행 바(FillArea + Fill)는 끝이 완전한 반원인 9슬라이스 PillBar.png를 사용한다.
    /// 메뉴: APC/UI/Build Offline Reward Popup
    /// </summary>
    public static class OfflineRewardPopupBuilder
    {
        static readonly Color KraftBg = new(0.839f, 0.737f, 0.588f, 1f);      // #D6BC96
        static readonly Color KraftFlap = new(0.788f, 0.675f, 0.510f, 1f);    // #C9AC82
        static readonly Color KraftBack = new(0.722f, 0.596f, 0.439f, 1f);    // #B89870
        static readonly Color PaperBg = new(0.980f, 0.961f, 0.925f, 1f);      // #FAF5EC
        static readonly Color NetBoxBg = new(0.949f, 0.906f, 0.835f, 1f);     // #F2E7D5
        static readonly Color InkBrown = new(0.290f, 0.216f, 0.157f, 1f);     // #4A3728
        static readonly Color SubBrown = new(0.478f, 0.384f, 0.302f, 1f);     // #7A624D
        static readonly Color SealRed = new(0.784f, 0.427f, 0.267f, 1f);      // #C86D44
        static readonly Color MinusRed = new(0.722f, 0.322f, 0.227f, 1f);     // #B8523A
        static readonly Color AdGreen = new(0.345f, 0.604f, 0.282f, 1f);      // #589A48
        static readonly Color TrackBg = new(0.749f, 0.639f, 0.486f, 1f);      // #BFA37C

        [MenuItem("APC/UI/Build Offline Reward Popup")]
        public static void BuildInActiveScene()
        {
            var canvas = FindHudCanvas();
            if (canvas == null)
            {
                Debug.LogError("[OfflineRewardPopupBuilder] HUD Canvas를 찾지 못했습니다.");
                return;
            }

            var roundedSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Temp/PartDial/RoundedPanel.png");
            var circleSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/Temp/PartDial/CircleDot.png");
            var flapSprite = EnsureFlapSprite();
            var pillSprite = EnsurePillSprite();
            var font = FindProjectFont(canvas);

            var existing = canvas.transform.Find("OfflineRewardPopup");
            if (existing != null) Object.DestroyImmediate(existing.gameObject);

            // Root (always active)
            var rootGo = new GameObject("OfflineRewardPopup", typeof(RectTransform), typeof(OfflineRewardPopup));
            var rootRt = rootGo.GetComponent<RectTransform>();
            rootRt.SetParent(canvas.transform, false);
            Stretch(rootRt);
            rootRt.SetAsLastSibling();

            // Dim Overlay (toggled by SetActive)
            var overlayGo = new GameObject("Overlay", typeof(RectTransform), typeof(Image), typeof(CanvasGroup));
            var overlayRt = overlayGo.GetComponent<RectTransform>();
            overlayRt.SetParent(rootRt, false);
            Stretch(overlayRt);
            var overlayImg = overlayGo.GetComponent<Image>();
            overlayImg.color = new Color(0.12f, 0.08f, 0.05f, 0.65f);
            overlayImg.raycastTarget = true;
            var overlayGroup = overlayGo.GetComponent<CanvasGroup>();

            var popup = rootGo.GetComponent<OfflineRewardPopup>();
            var so = new SerializedObject(popup);
            so.FindProperty("overlay").objectReferenceValue = overlayGo;
            so.FindProperty("overlayGroup").objectReferenceValue = overlayGroup;

            // 가로 레이아웃 (Body: 기준 폭 680)
            BuildView(so.FindProperty("landscape"), "Body", overlayRt, scale: 1.0f, roundedSprite, circleSprite, flapSprite, pillSprite, font);

            // 세로 레이아웃 (BodyPortrait: 1080 기준 좌우 여백 15 → 폭 1050, scale = 1050 / 680 ≈ 1.544)
            BuildView(so.FindProperty("portrait"), "BodyPortrait", overlayRt, scale: 1050f / 680f, roundedSprite, circleSprite, flapSprite, pillSprite, font);

            so.ApplyModifiedPropertiesWithoutUndo();
            overlayGo.SetActive(false);

            var scene = SceneManager.GetActiveScene();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("[OfflineRewardPopupBuilder] 가로(Body) · 세로(BodyPortrait, 폭 1050) OfflineRewardPopup 생성 및 Game.unity 저장 완료.");
        }

        static void BuildView(SerializedProperty viewProp, string rootName, RectTransform parent, float scale,
            Sprite roundedSprite, Sprite circleSprite, Sprite flapSprite, Sprite pillSprite, TMP_FontAsset font)
        {
            float S(float v) => Mathf.Round(v * scale);

            var viewGo = new GameObject(rootName, typeof(RectTransform));
            var viewRt = viewGo.GetComponent<RectTransform>();
            viewRt.SetParent(parent, false);
            Stretch(viewRt);

            // =========================================================
            // 1단계: 닫힌 월급 봉투
            // =========================================================
            var closedW = S(680f);
            var closedH = S(520f);
            var closedRt = NewRect("ClosedEnvelope", viewRt, new Vector2(closedW, closedH), Vector2.zero);
            var closedImg = closedRt.gameObject.AddComponent<Image>();
            closedImg.sprite = roundedSprite;
            closedImg.type = Image.Type.Sliced;
            closedImg.color = KraftBg;
            var openBtn = closedRt.gameObject.AddComponent<Button>();
            openBtn.targetGraphic = closedImg;

            var flapRt = NewRect("Flap", closedRt, new Vector2(closedW, S(220f)), Vector2.zero);
            flapRt.anchorMin = new Vector2(0.5f, 1f);
            flapRt.anchorMax = new Vector2(0.5f, 1f);
            flapRt.pivot = new Vector2(0.5f, 1f);
            flapRt.anchoredPosition = Vector2.zero;
            var flapImg = flapRt.gameObject.AddComponent<Image>();
            flapImg.sprite = flapSprite;
            flapImg.color = KraftFlap;
            flapImg.raycastTarget = false;

            var sealRt = NewRect("SealBadge", closedRt, new Vector2(S(116f), S(116f)), new Vector2(0f, S(52f)));
            var sealImg = sealRt.gameObject.AddComponent<Image>();
            sealImg.sprite = circleSprite;
            sealImg.color = SealRed;
            sealImg.raycastTarget = false;
            AddText("Text", sealRt, "OPEN", font, S(28f), PaperBg, Vector2.zero, new Vector2(S(110f), S(50f)), FontStyles.Bold);

            var tagRt = NewRect("TitleTag", closedRt, new Vector2(S(360f), S(50f)), new Vector2(0f, S(-46f)));
            var tagImg = tagRt.gameObject.AddComponent<Image>();
            tagImg.sprite = roundedSprite;
            tagImg.type = Image.Type.Sliced;
            tagImg.color = PaperBg;
            tagImg.raycastTarget = false;
            AddText("Text", tagRt, "부재중 정산 월급 봉투", font, S(26f), InkBrown, Vector2.zero, new Vector2(S(340f), S(44f)), FontStyles.Bold);

            var closedMsg = AddText("Message", closedRt, "알바 3명이 3시간 20분 동안\n일한 정산서가 도착했어요",
                font, S(30f), InkBrown, new Vector2(0f, S(-124f)), new Vector2(S(600f), S(96f)), FontStyles.Bold);

            var hintRt = NewRect("TapHint", closedRt, new Vector2(S(340f), S(60f)), new Vector2(0f, S(-206f)));
            var hintImg = hintRt.gameObject.AddComponent<Image>();
            hintImg.sprite = roundedSprite;
            hintImg.type = Image.Type.Sliced;
            hintImg.color = InkBrown;
            hintImg.raycastTarget = false;
            AddText("Text", hintRt, "터치해서 봉투 열기", font, S(28f), PaperBg, Vector2.zero, new Vector2(S(320f), S(50f)), FontStyles.Bold);

            // =========================================================
            // 2단계: 열린 봉투 + 정산 종이
            // =========================================================
            var openW = S(680f);
            var openH = S(820f);
            var openedRt = NewRect("OpenedEnvelope", viewRt, new Vector2(openW, openH), Vector2.zero);

            var backFlapRt = NewRect("BackFlap", openedRt, new Vector2(S(620f), S(90f)), new Vector2(0f, S(345f)));
            var backFlapImg = backFlapRt.gameObject.AddComponent<Image>();
            backFlapImg.sprite = roundedSprite;
            backFlapImg.type = Image.Type.Sliced;
            backFlapImg.color = KraftBack;
            backFlapImg.raycastTarget = false;

            var paperRt = NewRect("Paper", openedRt, new Vector2(S(636f), S(480f)), new Vector2(0f, S(108f)));
            var paperImg = paperRt.gameObject.AddComponent<Image>();
            paperImg.sprite = roundedSprite;
            paperImg.type = Image.Type.Sliced;
            paperImg.color = PaperBg;
            paperImg.raycastTarget = false;
            var paperGroup = paperRt.gameObject.AddComponent<CanvasGroup>();

            var subHdr = AddText("SubHeader", paperRt, "부재중 정산서", font, S(24f), SubBrown, new Vector2(S(-170f), S(198f)), new Vector2(S(260f), S(36f)), FontStyles.Bold);
            subHdr.alignment = TextAlignmentOptions.MidlineLeft;
            var elapsedHdr = AddText("ElapsedHeader", paperRt, "3시간 20분 근무 완료", font, S(34f), InkBrown, new Vector2(S(-80f), S(156f)), new Vector2(S(440f), S(48f)), FontStyles.Bold);
            elapsedHdr.alignment = TextAlignmentOptions.MidlineLeft;

            var stampRt = NewRect("StampBadge", paperRt, new Vector2(S(104f), S(104f)), new Vector2(S(230f), S(168f)));
            var stampImg = stampRt.gameObject.AddComponent<Image>();
            stampImg.sprite = circleSprite;
            stampImg.color = SealRed;
            stampImg.raycastTarget = false;
            AddText("Text", stampRt, "정산\n완료", font, S(24f), PaperBg, Vector2.zero, new Vector2(S(96f), S(84f)), FontStyles.Bold);

            var netBoxRt = NewRect("NetBox", paperRt, new Vector2(S(560f), S(130f)), new Vector2(0f, S(46f)));
            var netBoxImg = netBoxRt.gameObject.AddComponent<Image>();
            netBoxImg.sprite = roundedSprite;
            netBoxImg.type = Image.Type.Sliced;
            netBoxImg.color = NetBoxBg;
            netBoxImg.raycastTarget = false;
            AddText("Label", netBoxRt, "최종 지급액", font, S(24f), SubBrown, new Vector2(0f, S(36f)), new Vector2(S(300f), S(34f)), FontStyles.Bold);
            var netAmountTxt = AddText("Amount", netBoxRt, "+₩1,250", font, S(52f), InkBrown, new Vector2(0f, S(-18f)), new Vector2(S(520f), S(68f)), FontStyles.Bold);

            var grossTitle = AddText("GrossTitle", paperRt, "알바 3명 수익", font, S(28f), SubBrown, new Vector2(S(-130f), S(-80f)), new Vector2(S(300f), S(42f)), FontStyles.Bold);
            grossTitle.alignment = TextAlignmentOptions.MidlineLeft;
            var grossVal = AddText("GrossValue", paperRt, "+₩2,000", font, S(28f), InkBrown, new Vector2(S(140f), S(-80f)), new Vector2(S(280f), S(42f)), FontStyles.Bold);
            grossVal.alignment = TextAlignmentOptions.MidlineRight;

            var wageTitle = AddText("WageTitle", paperRt, "월급 차감", font, S(28f), SubBrown, new Vector2(S(-130f), S(-128f)), new Vector2(S(300f), S(42f)), FontStyles.Bold);
            wageTitle.alignment = TextAlignmentOptions.MidlineLeft;
            var wageVal = AddText("WageValue", paperRt, "-₩600", font, S(28f), MinusRed, new Vector2(S(140f), S(-128f)), new Vector2(S(280f), S(42f)), FontStyles.Bold);
            wageVal.alignment = TextAlignmentOptions.MidlineRight;


            // 앞쪽 봉투 주머니 (Pocket)
            var pocketRt = NewRect("Pocket", openedRt, new Vector2(openW, S(270f)), new Vector2(0f, S(-250f)));
            var pocketImg = pocketRt.gameObject.AddComponent<Image>();
            pocketImg.sprite = roundedSprite;
            pocketImg.type = Image.Type.Sliced;
            pocketImg.color = KraftBg;
            pocketImg.raycastTarget = false;

            var capLeft = AddText("CapTitle", pocketRt, "최대 5시간 누적", font, S(24f), InkBrown, new Vector2(S(-160f), S(92f)), new Vector2(S(280f), S(36f)), FontStyles.Bold);
            capLeft.alignment = TextAlignmentOptions.MidlineLeft;
            var progTxt = AddText("ProgressText", pocketRt, "3시간 20분 / 5시간", font, S(24f), InkBrown, new Vector2(S(150f), S(92f)), new Vector2(S(300f), S(36f)), FontStyles.Bold);
            progTxt.alignment = TextAlignmentOptions.MidlineRight;

            // FillArea + Fill (끝이 완전한 반원인 9슬라이스 PillBar.png, 늘어난 느낌 0%)
            var barH = S(24f);
            var barPpuMult = 64f / barH; // 64px 높이 원본 반원(r=32)이 barH 높이에서 정확한 반원(r=barH/2)으로 유지됨
            var fillAreaRt = NewRect("FillArea", pocketRt, new Vector2(S(600f), barH), new Vector2(0f, S(52f)));
            var trackImg = fillAreaRt.gameObject.AddComponent<Image>();
            trackImg.sprite = pillSprite;
            trackImg.type = Image.Type.Sliced;
            trackImg.pixelsPerUnitMultiplier = barPpuMult;
            trackImg.color = TrackBg;
            trackImg.raycastTarget = false;

            var fillGo = new GameObject("Fill", typeof(RectTransform), typeof(Image));
            var fillRt = fillGo.GetComponent<RectTransform>();
            fillRt.SetParent(fillAreaRt, false);
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = new Vector2(0.66f, 1f);
            fillRt.offsetMin = Vector2.zero;
            fillRt.offsetMax = Vector2.zero;
            var fillImg = fillGo.GetComponent<Image>();
            fillImg.sprite = pillSprite;
            fillImg.type = Image.Type.Sliced;
            fillImg.pixelsPerUnitMultiplier = barPpuMult;
            fillImg.color = InkBrown;
            fillImg.raycastTarget = false;

            // 하단 2분할 버튼 (각 절반 폭)
            var claimRt = NewRect("ClaimButton", pocketRt, new Vector2(S(292f), S(116f)), new Vector2(S(-154f), S(-44f)));
            var claimImg = claimRt.gameObject.AddComponent<Image>();
            claimImg.sprite = roundedSprite;
            claimImg.type = Image.Type.Sliced;
            claimImg.color = InkBrown;
            var claimBtn = claimRt.gameObject.AddComponent<Button>();
            claimBtn.targetGraphic = claimImg;
            var claimLbl = AddText("Label", claimRt, "보상 받기\n+₩1,250", font, S(30f), PaperBg, Vector2.zero, new Vector2(S(276f), S(104f)), FontStyles.Bold);

            var adRt = NewRect("AdDoubleButton", pocketRt, new Vector2(S(292f), S(116f)), new Vector2(S(154f), S(-44f)));
            var adImg = adRt.gameObject.AddComponent<Image>();
            adImg.sprite = roundedSprite;
            adImg.type = Image.Type.Sliced;
            adImg.color = AdGreen;
            var adBtn = adRt.gameObject.AddComponent<Button>();
            adBtn.targetGraphic = adImg;
            var adLbl = AddText("Label", adRt, "광고 2배\n+₩2,500", font, S(30f), PaperBg, Vector2.zero, new Vector2(S(276f), S(104f)), FontStyles.Bold);

            // 직렬화 바인딩
            viewProp.FindPropertyRelative("root").objectReferenceValue = viewGo;
            viewProp.FindPropertyRelative("closedRoot").objectReferenceValue = closedRt;
            viewProp.FindPropertyRelative("openButton").objectReferenceValue = openBtn;
            viewProp.FindPropertyRelative("closedFlap").objectReferenceValue = flapRt;
            viewProp.FindPropertyRelative("sealBadge").objectReferenceValue = sealRt;
            viewProp.FindPropertyRelative("closedMessageLabel").objectReferenceValue = closedMsg;
            viewProp.FindPropertyRelative("openedRoot").objectReferenceValue = openedRt;
            viewProp.FindPropertyRelative("paperRect").objectReferenceValue = paperRt;
            viewProp.FindPropertyRelative("paperGroup").objectReferenceValue = paperGroup;
            viewProp.FindPropertyRelative("stampBadge").objectReferenceValue = stampRt;
            viewProp.FindPropertyRelative("elapsedHeaderLabel").objectReferenceValue = elapsedHdr;
            viewProp.FindPropertyRelative("netAmountLabel").objectReferenceValue = netAmountTxt;
            viewProp.FindPropertyRelative("grossTitleLabel").objectReferenceValue = grossTitle;
            viewProp.FindPropertyRelative("grossValueLabel").objectReferenceValue = grossVal;
            viewProp.FindPropertyRelative("wageValueLabel").objectReferenceValue = wageVal;
            viewProp.FindPropertyRelative("progressTextLabel").objectReferenceValue = progTxt;
            viewProp.FindPropertyRelative("progressFillBar").objectReferenceValue = fillImg;
            viewProp.FindPropertyRelative("claimButton").objectReferenceValue = claimBtn;
            viewProp.FindPropertyRelative("claimButtonLabel").objectReferenceValue = claimLbl;
            viewProp.FindPropertyRelative("adDoubleButton").objectReferenceValue = adBtn;
            viewProp.FindPropertyRelative("adDoubleButtonLabel").objectReferenceValue = adLbl;
        }

        static Canvas FindHudCanvas()
        {
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.name == "HUD Canvas") return c;
            return Object.FindFirstObjectByType<Canvas>(FindObjectsInactive.Include);
        }

        static TMP_FontAsset FindProjectFont(Canvas canvas)
        {
            var tmp = canvas.GetComponentInChildren<TMP_Text>(true);
            return tmp != null && tmp.font != null ? tmp.font : TMP_Settings.defaultFontAsset;
        }

        /// <summary>양 끝이 완전한 반원(128x64, r=31, 9슬라이스 좌우 보더 32)인 캡슐 바 스프라이트 생성.</summary>
        static Sprite EnsurePillSprite()
        {
            const string path = "Assets/Art/Temp/PartDial/PillBar.png";
            const int w = 128, h = 64;
            const float r = 31f;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            var cy = h * 0.5f;
            var leftCx = 32f;
            var rightCx = w - 32f;

            for (var y = 0; y < h; y++)
            {
                var fy = y + 0.5f;
                for (var x = 0; x < w; x++)
                {
                    var fx = x + 0.5f;
                    var cx = Mathf.Clamp(fx, leftCx, rightCx);
                    var dx = fx - cx;
                    var dy = fy - cy;
                    var dist = Mathf.Sqrt(dx * dx + dy * dy);
                    var a = Mathf.Clamp01(0.5f - (dist - r));
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }

            tex.SetPixels32(px);
            tex.Apply(false, false);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.spriteBorder = new Vector4(32, 0, 32, 0);
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.filterMode = FilterMode.Bilinear;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static Sprite EnsureFlapSprite()
        {
            const string path = "Assets/Art/Temp/PartDial/EnvelopeFlap.png";
            var existing = AssetDatabase.LoadAssetAtPath<Sprite>(path);
            if (existing != null) return existing;

            const int w = 512, h = 256;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
            var px = new Color32[w * h];
            for (var y = 0; y < h; y++)
            {
                var ny = 1f - (y + 0.5f) / h;
                for (var x = 0; x < w; x++)
                {
                    var nx = Mathf.Abs(((x + 0.5f) / w) - 0.5f) * 2f;
                    var edge = (1f - nx) * 0.94f - ny;
                    var a = Mathf.Clamp01(edge * h * 0.5f + 0.5f);
                    px[y * w + x] = new Color(1f, 1f, 1f, a);
                }
            }
            tex.SetPixels32(px);
            tex.Apply(false, false);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllBytes(path, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);

            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            var imp = AssetImporter.GetAtPath(path) as TextureImporter;
            if (imp != null)
            {
                imp.textureType = TextureImporterType.Sprite;
                imp.spriteImportMode = SpriteImportMode.Single;
                imp.alphaIsTransparency = true;
                imp.mipmapEnabled = false;
                imp.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }

        static RectTransform NewRect(string name, Transform parent, Vector2 size, Vector2 pos)
        {
            var go = new GameObject(name, typeof(RectTransform));
            var rt = go.GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = size;
            rt.anchoredPosition = pos;
            return rt;
        }

        static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        static TMP_Text AddText(string name, Transform parent, string text, TMP_FontAsset font, float size, Color color, Vector2 pos, Vector2 box, FontStyles style)
        {
            var rt = NewRect(name, parent, box, pos);
            var tmp = rt.gameObject.AddComponent<TextMeshProUGUI>();
            tmp.text = text;
            if (font != null) tmp.font = font;
            tmp.fontSize = size;
            tmp.fontStyle = style;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.raycastTarget = false;
            return tmp;
        }
    }
}
