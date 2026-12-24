using System.Collections.Generic;
using APC.UI;
using APC.Visuals;
using DG.Tweening;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// 고고 다이노 UI 스타일 미리보기 (로컬 전용 — git 제외, 빌드에 안 들어감).
/// 메뉴 APC/UI/고고 스타일 미리보기를 켜 두면 Play 때 HUD · 설정 창에 색 · 모양 · 폰트 · 움직임을 덧입힌다.
/// 씬 · 프리팹 · 기존 코드는 그대로라 Play를 멈추면 원래 모습. 이 폴더를 지우면 흔적이 남지 않는다.
/// </summary>
static class GogoSkinPreview
{
    const string Art = "Assets/_GogoPreview/Art/";
    const string MenuPath = "APC/UI/고고 스타일 미리보기";
    const string Key = "APC.GogoSkinPreview";

    // GogoUIStyle.cs 값 그대로
    internal static readonly Color Ink = new(0.45f, 0.33f, 0.24f), Cream = new(1f, 0.98f, 0.91f), Sunny = new(1f, 0.85f, 0.38f), Mint = new(0.62f, 0.89f, 0.74f),
        Pinky = new(0.98f, 0.62f, 0.66f), Disabled = new(0.92f, 0.89f, 0.84f), ShadowColor = new(0.42f, 0.3f, 0.22f, 0.2f), CoinChip = new(1f, 0.93f, 0.7f),
        Cell = new(1f, 0.95f, 0.8f), Clear = new(0f, 0f, 0f, 0f);

    static Sprite round;
    static TMP_FontAsset bold, black;
    internal static Sprite RoundSprite => round;
    internal static TMP_FontAsset Bold => bold;
    internal static TMP_FontAsset Black => black;
    static float born;

    [MenuItem(MenuPath)]
    static void ToggleMenu()
    {
        var on = !EditorPrefs.GetBool(Key);
        EditorPrefs.SetBool(Key, on);
        if (on && Application.isPlaying) Apply();
    }

    [MenuItem(MenuPath, true)]
    static bool ToggleMenuCheck()
    {
        Menu.SetChecked(MenuPath, EditorPrefs.GetBool(Key));
        return true;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void AutoApply()
    {
        // HUD가 자기 Start를 끝낸 뒤에 입힌다
        if (EditorPrefs.GetBool(Key)) DOVirtual.DelayedCall(0.3f, Apply, true);
    }

    static void Apply()
    {
        var hud = GameObject.Find("HUD Canvas");
        var settings = Object.FindFirstObjectByType<SettingsPopup>(FindObjectsInactive.Include); // 사본에는 정적 Instance가 없다 (R2-5)
        if (hud == null || settings == null) { Debug.LogWarning("[GogoSkinPreview] HUD Canvas · SettingsPopup이 없는 씬이라 건너뜀"); return; }
        round = MakeRound();
        bold = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>(Art + "CookieRun-Bold.otf"));
        black = TMP_FontAsset.CreateFontAsset(AssetDatabase.LoadAssetAtPath<Font>(Art + "CookieRun-Black.otf"));
        // 쿠키런에 없는 글자(→ 등)는 원래 폰트로
        var original = hud.transform.Find("CashHud/Amount").GetComponent<TMP_Text>().font;
        bold.fallbackFontAssetTable = new List<TMP_FontAsset> { original };
        black.fallbackFontAssetTable = new List<TMP_FontAsset> { original };
        born = 0f;

        SkinHud(hud.transform);
        SkinSettings(settings.Landscape);
        SkinSettings(settings.Portrait);
        GogoPopupSkin.Begin(hud.transform);
        settings.onOpenChanged.AddListener(open => { if (open) PanelPop(settings.Current.root.transform.Find("Popup")); });
    }

    // ------------------------------------------------------------------ HUD

    static void SkinHud(Transform hud)
    {
        var level = hud.Find("LevelHud");
        Panel(level, Cream);
        Texts(level, bold);
        Icon(level.Find("XpIcon"), "icon_star", Color.white);
        level.Find("XpBack").GetComponent<Image>().color = Disabled;
        level.Find("XpBack/XpFill/Bar").GetComponent<Image>().color = Mint;

        var cash = hud.Find("CashHud");
        Panel(cash, CoinChip);
        Texts(cash, bold);
        Icon(cash.Find("Icon"), "icon_coin", Color.white);

        var dial = hud.Find("PartDialHud/Content");
        Panel(dial.Find("Panel"), dial.Find("Panel").GetComponent<Image>().color); // 색은 파트마다 PartDialHud가 바꿈
        Texts(dial, bold);
        dial.Find("DayTab").GetComponent<Image>().color = Mint;

        Panel(hud.Find("CameraButton/LabelPanel"), new Color(1f, 0.76f, 0.82f));
        Icon(hud.Find("CameraButton/CameraIcon"), "ui_photo", Ink, 0.6f);
        Panel(hud.Find("CameraButton/RotateButton/LabelPanel"), new Color(0.78f, 0.9f, 1f));
        Icon(hud.Find("CameraButton/RotateButton/Icon"), "ui_retry", Ink);
        Texts(hud.Find("CameraButton"), bold);

        var gear = hud.Find("SettingsButton");
        Shape(gear.Find("Shadow"), ShadowColor, 34f);
        Shape(gear.Find("Face"), new Color(0.86f, 0.92f, 0.86f), 34f);
        foreach (var part in gear.Find("Face/Gear").GetComponentsInChildren<UIShape>(true)) part.color = Ink;

        Juice(gear);
        Juice(hud.Find("CameraButton"));
        Juice(hud.Find("CameraButton/RotateButton"));
    }

    // ------------------------------------------------------------------ 설정 창

    static void SkinSettings(SettingsPopup.View view)
    {
        if (view.root == null) return;
        foreach (var shape in view.root.GetComponentsInChildren<UIShape>(true)) RecolorShape(shape);
        foreach (var text in view.root.GetComponentsInChildren<TMP_Text>(true))
        {
            var sub = Hex(text) == "8A7058";
            text.font = text.name == "Title" ? black : bold;
            text.color = sub ? new Color(Ink.r, Ink.g, Ink.b, 0.7f) : Ink;
        }
        foreach (var image in view.root.GetComponentsInChildren<Image>(true))
        {
            if (image.name == "Hazard") image.transform.parent.gameObject.SetActive(false); // 노랑 · 검정 줄무늬 틀
        }

        // 켜질 때 스크립트가 다시 칠하는 색
        Set(view.shadow, ("trackOn", Mint), ("trackOff", Disabled), ("trackOutline", Clear), ("iconOn", new Color(0.3f, 0.65f, 0.45f)), ("iconOff", Pinky));
        Set(view.fps, ("selectedColor", Ink), ("normalColor", new Color(Ink.r, Ink.g, Ink.b, 0.6f)));

        Face(view.resumeButton, Mint);
        Face(view.quitButton, Pinky);
        Face(view.quitCancelButton, Cream);
        Face(view.quitConfirmButton, Pinky);
        Face(view.closeButton, new Color(1f, 0.93f, 0.78f));

        Ribbon((RectTransform)view.root.transform.Find("Popup"), 0.64f);
    }

    /// <summary>창 위 가운데 보라 리본.</summary>
    internal static void Ribbon(RectTransform popup, float widthRatio)
    {
        var ribbon = new GameObject("GogoRibbon", typeof(RectTransform)).AddComponent<Image>();
        ribbon.transform.SetParent(popup, false);
        ribbon.sprite = Load("eg_ribbon");
        ribbon.preserveAspect = true;
        ribbon.raycastTarget = false;
        var rect = ribbon.rectTransform;
        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
        var width = Mathf.Min(560f, popup.rect.width * widthRatio); // 가로 창에서 너무 커지지 않게
        rect.sizeDelta = new Vector2(width, width * 132f / 704f);
        rect.anchoredPosition = new Vector2(0f, rect.sizeDelta.y * 0.12f);
    }

    static void RecolorShape(UIShape shape)
    {
        var card = Hex(shape) == "F2E7D5"; // 설정 항목 칸 ('Shadow'라는 이름의 그림자 설정 칸도 여기)
        if (card) { Shape(shape.transform, Cell, 44f); return; }
        switch (shape.name)
        {
            case "Shadow":
            case "DropShadow": Shape(shape.transform, ShadowColor, 48f); return;
            case "Frame":
            case "Body" when Hex(shape) == "FAF5EC": Shape(shape.transform, Cream, 64f); return;
            case "Header":
            case "HeaderLine": shape.enabled = false; return;
            case "Track": Shape(shape.transform, Cream, 44f); return;
            case "Body": Shape(shape.transform, Sunny, 40f); return; // FPS 노치
            case "Pointer": shape.color = Sunny; return;
            case "Icon": Shape(shape.transform, Mint, 24f); return;
            case "Gear":
            case "GearDot": shape.color = Ink; return;
            case "Readout": Shape(shape.transform, Mint, 28f); return;
            case "Badge": Shape(shape.transform, Disabled, 25f); return;
            case "G": Shape(shape.transform, CoinChip, 22f); return;
            case "Face": Shape(shape.transform, Cream, 44f); return;
            case "InsetShade": shape.enabled = false; return;
        }
    }

    static void Face(Button button, Color color)
    {
        if (button != null) Shape(button.transform.Find("Face"), color, 44f);
    }

    // ------------------------------------------------------------------ 도우미

    static string Hex(Graphic g) => ColorUtility.ToHtmlStringRGB(g.color);

    internal static Sprite Load(string name)
    {
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(Art + name + ".png");
        return Sprite.Create(tex, new Rect(0f, 0f, tex.width, tex.height), new Vector2(0.5f, 0.5f));
    }

    static void Icon(Transform t, string name, Color color, float scale = 1f)
    {
        var image = t.GetComponent<Image>();
        image.sprite = Load(name);
        image.preserveAspect = true;
        image.color = color;
        if (scale == 1f) return;
        image.rectTransform.localScale = Vector3.one * scale; // 부모에 맞춰 늘어나는 아이콘이라 sizeDelta로는 안 줄어듦
    }

    /// <summary>동글 네모 + 아래로 높이의 7% 그림자 (GogoUIDraw.Bubble).</summary>
    static void Panel(Transform t, Color color)
    {
        var image = t.GetComponent<Image>();
        image.sprite = round;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 0.7f;
        image.color = color;
        var shadow = t.gameObject.AddComponent<Shadow>();
        shadow.effectColor = ShadowColor;
        shadow.effectDistance = new Vector2(0f, -Mathf.Max(3f, image.rectTransform.rect.height * 0.07f));
        shadow.useGraphicAlpha = false;
    }

    static void Texts(Transform root, TMP_FontAsset font)
    {
        foreach (var text in root.GetComponentsInChildren<TMP_Text>(true)) { text.font = font; text.color = Ink; }
    }

    static void Shape(Transform t, Color fill, float radius)
    {
        if (t == null || !t.TryGetComponent(out UIShape shape)) return;
        var so = new SerializedObject(shape);
        so.FindProperty("outlineWidth").floatValue = 0f;
        so.FindProperty("cornerRadius").floatValue = Mathf.Min(radius, Mathf.Min(shape.rectTransform.rect.width, shape.rectTransform.rect.height) * 0.5f);
        so.ApplyModifiedPropertiesWithoutUndo();
        shape.SetColors(fill, Clear);
    }

    static void Set(Component target, params (string name, Color value)[] colors)
    {
        if (target == null) return;
        var so = new SerializedObject(target);
        foreach (var (name, value) in colors) so.FindProperty(name).colorValue = value;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static Sprite MakeRound()
    {
        const int size = 64;
        const float radius = 24f, half = size * 0.5f;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (var y = 0; y < size; y++)
        for (var x = 0; x < size; x++)
        {
            var dx = Mathf.Max(0f, Mathf.Abs(x + 0.5f - half) - (half - radius));
            var dy = Mathf.Max(0f, Mathf.Abs(y + 0.5f - half) - (half - radius));
            tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(radius - Mathf.Sqrt(dx * dx + dy * dy) + 0.5f)));
        }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, Vector4.one * 24f);
    }

    // ------------------------------------------------------------------ 움직임

    /// <summary>창 열기: 감쇠 스프링 1 − 0.38·e^(−13t)·cos(21t).</summary>
    static void PanelPop(Transform popup)
    {
        popup.DOKill();
        DOVirtual.Float(0f, 0.4f, 0.4f, t => popup.localScale = Vector3.one * (t >= 0.4f ? 1f : 1f - 0.38f * Mathf.Exp(-13f * t) * Mathf.Cos(21f * t)))
            .SetEase(Ease.Linear).SetUpdate(true).SetTarget(popup).SetLink(popup.gameObject);
    }

    /// <summary>버튼: 처음 뿅(0.2 → 1.18 → 0.94 → 1, 차례로), 누르면 꾹(0.82) → 떼면 통.</summary>
    static void Juice(Transform button)
    {
        button.localScale = Vector3.one * 0.2f;
        DOTween.Sequence().SetUpdate(true).SetTarget(button).SetLink(button.gameObject)
            .AppendInterval(born)
            .Append(button.DOScale(1.18f, 0.12f)).Append(button.DOScale(0.94f, 0.1f)).Append(button.DOScale(1f, 0.1f));
        born += 0.035f;

        var trigger = button.gameObject.AddComponent<EventTrigger>();
        On(trigger, EventTriggerType.PointerDown, () => { button.DOKill(); button.DOScale(new Vector3(0.91f, 0.82f, 1f), 0.05f).SetUpdate(true).SetLink(button.gameObject); });
        On(trigger, EventTriggerType.PointerUp, () => { button.DOKill(); button.DOScale(1f, 0.35f).SetEase(Ease.OutBack, 4f).SetUpdate(true).SetLink(button.gameObject); });
    }

    static void On(EventTrigger trigger, EventTriggerType type, UnityEngine.Events.UnityAction action)
    {
        var entry = new EventTrigger.Entry { eventID = type };
        entry.callback.AddListener(_ => action());
        trigger.triggers.Add(entry);
    }
}
