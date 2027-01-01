using System;
using System.Collections.Generic;
using APC.UI;
using APC.Visuals;
using TMPro;
using UnityEditor;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 설정 창을 뺀 나머지 팝업 · 배너 · 알림에 고고 스타일을 입힌다 (GogoSkinPreview가 부름).
/// 팝업마다 코드가 색을 다시 칠하고 칸을 새로 만들기 때문에, 그리기 직전에 켜져 있는 그래픽을 훑어 색이 바뀐 것만 고고 팔레트로 옮긴다.
/// 색의 뜻(초록 = 확인, 빨강 = 취소, 파랑 = 이동 …)은 같은 계열 파스텔로 남긴다. 그림이 든 스프라이트는 건드리지 않는다.
/// shortcut: 매 프레임 훑어서 에디터 미리보기용으로만 — 정식 적용 때는 씬 색 · 스프라이트를 직접 바꾼다.
/// </summary>
static class GogoPopupSkin
{
    static readonly HashSet<string> Skip = new() { "Joystick", "CameraButton", "LevelHud", "CashHud", "PartDialHud", "SettingsButton", "SettingsPopup", "GuideArrowCanvas", "MiniMap", "CashFly" };
    static readonly HashSet<string> RoundSprites = new() { "UISprite", "RoundedPanel", "PillBar", "HUD_Capsule", "ui_rounded_square_0", "Index", "UIMoney_2" };
    static readonly Color Sky = new(0.78f, 0.9f, 1f), Lilac = new(0.82f, 0.78f, 1f), Kraft = new(1f, 0.87f, 0.68f);

    static readonly List<Transform> roots = new();
    static readonly Dictionary<Graphic, Color> painted = new();
    static readonly List<Graphic> found = new();
    static Sprite coin;

    public static void Begin(Transform hud)
    {
        roots.Clear();
        painted.Clear();
        coin = GogoSkinPreview.Load("icon_coin");
        foreach (Transform child in hud) if (!Skip.Contains(child.name)) roots.Add(child);
        var tutorial = GameObject.Find("TutorialCanvas");
        if (tutorial != null) roots.Add(tutorial.transform);
        foreach (var view in hud.GetComponentsInChildren<ContractPopup>(true)) SkinBoard(view.transform.Find("BodyPortrait/Panel"));
        Canvas.preWillRenderCanvases -= Paint;
        Canvas.preWillRenderCanvases += Paint;
        EditorApplication.playModeStateChanged += End;
    }

    static void End(PlayModeStateChange state)
    {
        if (state != PlayModeStateChange.ExitingPlayMode) return;
        Canvas.preWillRenderCanvases -= Paint;
        EditorApplication.playModeStateChanged -= End;
    }

    /// <summary>클립보드 판 → 크림색 창 + 리본.</summary>
    static void SkinBoard(Transform panel)
    {
        if (panel == null) return;
        panel.Find("PaperStack/PaperBack1").GetComponent<Image>().enabled = false;
        panel.Find("PaperStack/PaperBack2").GetComponent<Image>().enabled = false;
        panel.Find("MetalClip").GetComponent<Image>().enabled = false;
        GogoSkinPreview.Ribbon((RectTransform)panel, 0.55f);
    }

    static void Paint()
    {
        if (!Application.isPlaying) return;
        // 알림 줄은 씬에 없으면 처음 뜰 때 프리팹에서 만들어진다
        var toast = UnityEngine.Object.FindFirstObjectByType<ToastQueue>();
        if (toast != null && !roots.Contains(toast.transform)) roots.Add(toast.transform);
        foreach (var root in roots)
        {
            if (root == null || !root.gameObject.activeInHierarchy) continue;
            root.GetComponentsInChildren(false, found);
            foreach (var g in found) Paint(g);
        }
    }

    static void Paint(Graphic g)
    {
        var known = painted.TryGetValue(g, out var last);
        if (known && Same(g.color, last)) return;
        switch (g)
        {
            case TMP_Text text: PaintText(text, known); break;
            case UIShape shape: PaintShape(shape, known); break;
            case Image image: PaintImage(image, known); break;
        }
        painted[g] = g.color;
    }

    static bool Same(Color a, Color b) => Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.004f; // 투명도는 연출이라 그대로 둔다

    static void PaintText(TMP_Text text, bool known)
    {
        if (!known) text.font = text.fontSize >= 44f || text.name.EndsWith("Title", StringComparison.Ordinal) ? GogoSkinPreview.Black : GogoSkinPreview.Bold;
        Color.RGBToHSV(text.color, out var h, out var s, out var v);
        h *= 360f;
        var strong = s > 0.55f && v > 0.4f;
        var color = !strong || h is >= 15f and < 70f ? GogoSkinPreview.Ink
            : h is >= 70f and < 185f ? new Color(0.24f, 0.58f, 0.42f)
            : h is >= 185f and < 260f ? new Color(0.3f, 0.48f, 0.74f) : new Color(0.86f, 0.36f, 0.38f);
        text.color = WithAlpha(color, text.color.a);
    }

    static void PaintShape(UIShape shape, bool known)
    {
        if (shape.name.StartsWith("Ring", StringComparison.Ordinal) || shape.name is "Flash" or "Shine") return;
        var to = shape.name switch
        {
            "Shadow" => GogoSkinPreview.ShadowColor,
            "Panel" or "Frame" => GogoSkinPreview.Cream,
            "StripLine" => new Color(1f, 1f, 1f, 0f),
            "Inner" => GogoSkinPreview.Mint,
            _ => Map(shape.color),
        };
        if (!known && shape.name != "Body") // 자물쇠 몸통은 테두리가 있어야 읽힌다
        {
            var so = new SerializedObject(shape);
            so.FindProperty("outlineWidth").floatValue = 0f;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
        shape.color = to;
    }

    static void PaintImage(Image image, bool known)
    {
        var from = image.color;
        var size = image.rectTransform.rect.size;
        if (!known && image.TryGetComponent(out Outline outline)) outline.enabled = false;
        if (from.a < 0.02f) return;

        var sprite = image.sprite != null ? image.sprite.name : null;
        if (sprite is "UIMoney_0" or "money")
        {
            image.sprite = coin;
            image.preserveAspect = true;
            return;
        }
        Color.RGBToHSV(from, out _, out var s, out var v);
        if (v < 0.2f && from.a < 0.98f)
        {
            if (image.name.Contains("Shadow")) { image.color = GogoSkinPreview.ShadowColor; if (sprite == "UISprite") Round(image, size, 48f); return; }
            var screen = ((RectTransform)image.canvas.rootCanvas.transform).rect.size;
            if (size.y > screen.y * 0.6f) return; // 화면 전체 어둡게는 그대로
        }

        var small = Mathf.Min(size.x, size.y);
        var round = sprite != null ? RoundSprites.Contains(sprite) : small >= 40f; // 스프라이트 없는 네모(알림 줄 등)도 둥글게, 얇은 구분선은 그대로
        if (sprite == "ui_rounded_frame_0" && s < 0.05f && v > 0.9f) { image.color = new Color(1f, 1f, 1f, 0f); return; } // 강화 전 흰 테두리 (단계 색 테두리는 남김)
        if (!round && s < 0.05f && v > 0.9f) return; // 색을 입히지 않은 그림

        var to = image.name switch
        {
            "Panel" or "PaperFront" when size.y > 600f => GogoSkinPreview.Cream,
            _ when sprite == "UIMoney_2" => GogoSkinPreview.CoinChip,
            _ => Map(from),
        };
        if (sprite is "PillBar" && to == Kraft) to = GogoSkinPreview.Disabled; // 게이지 바탕
        if (to == GogoSkinPreview.Cream && small is > 90f and < 600f && !image.TryGetComponent<TMP_InputField>(out _) && image.GetComponentInParent<ContractPopup>() != null) to = GogoSkinPreview.Cell; // 창 바탕과 구분되는 카드
        if (!round && sprite != null) to = Color.Lerp(to, GogoSkinPreview.Ink, 0.08f); // 봉투 덮개처럼 색만 입힌 그림은 바탕과 구분되게
        if (image.transform.parent != null && image.transform.parent.name == "TabsBehind") to = Color.Lerp(to, GogoSkinPreview.Disabled, 0.55f); // 안 고른 탭
        image.color = WithAlpha(to, v < 0.3f && from.a > 0.5f ? 0.97f : from.a);
        if (known || !round) return;

        Round(image, size, sprite is "PillBar" or "HUD_Capsule" ? small * 0.5f : small > 600f ? 56f : sprite == "Index" ? 44f : Mathf.Min(30f, small * 0.32f));
        if (image.TryGetComponent<Button>(out _))
        {
            var shadow = image.gameObject.AddComponent<Shadow>();
            shadow.effectColor = GogoSkinPreview.ShadowColor;
            shadow.effectDistance = new Vector2(0f, -Mathf.Max(3f, size.y * 0.07f));
        }
    }

    static void Round(Image image, Vector2 size, float radius)
    {
        image.sprite = GogoSkinPreview.RoundSprite;
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 24f / Mathf.Max(1f, Mathf.Min(radius, Mathf.Min(size.x, size.y) * 0.5f));
    }

    /// <summary>원래 색 → 같은 계열의 고고 색.</summary>
    static Color Map(Color c)
    {
        Color.RGBToHSV(c, out var h, out var s, out var v);
        h *= 360f;
        if (s < 0.12f) return v > 0.93f ? GogoSkinPreview.Cream : GogoSkinPreview.Disabled;
        if (h is >= 15f and < 70f)
        {
            if (v < 0.62f) return GogoSkinPreview.Sunny;
            if (s < 0.28f) return v > 0.93f ? GogoSkinPreview.Cell : GogoSkinPreview.Disabled;
            return s > 0.5f ? GogoSkinPreview.Sunny : Kraft;
        }
        if (h is >= 70f and < 192f) return GogoSkinPreview.Mint;
        if (h is >= 192f and < 248f) return Sky;
        if (h is >= 248f and < 310f) return Lilac;
        return v < 0.4f ? GogoSkinPreview.Sunny : GogoSkinPreview.Pinky; // 짙은 자갈색 버튼
    }

    static Color WithAlpha(Color c, float a) => new(c.r, c.g, c.b, a);
}
