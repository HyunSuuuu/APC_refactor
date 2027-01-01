using UnityEngine;

namespace APC.UI
{
    /// <summary>
    /// 파트 변경 회전 다이얼(Concept A: 호 회전 + 상단 고정 삼각형)용 툰 셰이더 스프라이트 생성기.
    /// 외부 SVG 없이 1회 SDF 안티앨리어싱으로 선명한 크라프트 하우징 · 반원 마스크 · 3등분 휠 · 삼각형 마커 · 피벗 · 배지를 만든다.
    /// </summary>
    internal static class PartDialArt
    {
        public static readonly Color InkBrown = new(0.231f, 0.153f, 0.102f, 1f);   // #3B271A
        public static readonly Color PanelBeige = new(0.937f, 0.878f, 0.761f, 1f); // #EFE0C2
        public static readonly Color Kraft = new(0.851f, 0.655f, 0.416f, 1f);      // #D9A76A
        public static readonly Color PhaseAm = new(0.961f, 0.761f, 0.259f, 1f);    // #F5C242
        public static readonly Color PhasePm = new(0.918f, 0.463f, 0.157f, 1f);    // #EA7628
        public static readonly Color PhaseDawn = new(0.180f, 0.290f, 0.384f, 1f);  // #2E4A62
        public static readonly Color AccentRed = new(0.851f, 0.306f, 0.231f, 1f);  // #D94E3B

        // HTML viewBox 420 x 245, 피벗 (210, 196) Y-down → Unity Y-up (210, 49)
        public const float StageW = 420f;
        public const float StageH = 245f;
        public const float PivotX = 210f;
        public const float PivotY = 49f;
        public const float WheelSize = 340f;

        const float Scale = 2f; // 2x 고해상도 렌더링

        static Sprite housingSprite;
        static Sprite arcMaskSprite;
        static Sprite arcOutlineSprite;
        static Sprite wheelSprite;
        static Sprite pivotCoverSprite;
        static Sprite markerSprite;
        static Sprite badgeFillSprite;
        static Sprite badgeOutlineSprite;
        static Sprite panelBgSprite;

        public static Sprite Housing => housingSprite != null ? housingSprite : housingSprite = BuildHousing();
        public static Sprite ArcMask => arcMaskSprite != null ? arcMaskSprite : arcMaskSprite = BuildArcMask();
        public static Sprite ArcOutline => arcOutlineSprite != null ? arcOutlineSprite : arcOutlineSprite = BuildArcOutline();
        public static Sprite Wheel => wheelSprite != null ? wheelSprite : wheelSprite = BuildWheel();
        public static Sprite PivotCover => pivotCoverSprite != null ? pivotCoverSprite : pivotCoverSprite = BuildPivotCover();
        public static Sprite TopMarker => markerSprite != null ? markerSprite : markerSprite = BuildTopMarker();
        public static Sprite BadgeFill => badgeFillSprite != null ? badgeFillSprite : badgeFillSprite = BuildRoundedRect(156, 38, 10f, Color.white, Color.clear, 0f);
        public static Sprite BadgeOutline => badgeOutlineSprite != null ? badgeOutlineSprite : badgeOutlineSprite = BuildRoundedRect(156, 38, 10f, Color.clear, InkBrown, 3.5f);
        public static Sprite PanelBg => panelBgSprite != null ? panelBgSprite : panelBgSprite = BuildRoundedRect(500, 300, 22f, PanelBeige, InkBrown, 4.5f);

        /// <summary>
        /// HTML 샘플 UI의 evaluateToonSpringAngle 2단계 물리 커브:
        /// Stage 1 (0 ~ 0.24): Anticipation (반대 방향 뒤로 땡김, EaseOutQuad)
        /// Stage 2 (0.24 ~ 1.0): 급회전 + 감쇠 조화 진동(Spring Bounce)
        /// </summary>
        public static float EvaluateToonSpringAngle(float t, float startAngle, float targetAngle, float antDeg, float bounce)
        {
            var delta = targetAngle - startAngle;
            if (Mathf.Abs(delta) < 0.001f) return targetAngle;

            var dir = delta >= 0f ? 1f : -1f;
            var scaleFactor = Mathf.Clamp(Mathf.Abs(delta) / 90f, 0.75f, 1.35f);
            var pullBack = startAngle - dir * (antDeg * scaleFactor);

            const float split = 0.24f;
            if (t < split)
            {
                var u = t / split;
                var easeOut = 1f - (1f - u) * (1f - u);
                return startAngle + (pullBack - startAngle) * easeOut;
            }

            var u2 = (t - split) / (1f - split);
            var travel = targetAngle - pullBack;
            var zeta = 0.42f - bounce * 0.20f;
            var omega = 9.5f + bounce * 6.5f;
            var decay = Mathf.Exp(-zeta * omega * u2);
            var springWave = decay * Mathf.Cos(omega * u2);
            var endCorrection = Mathf.Exp(-zeta * omega) * Mathf.Cos(omega) * u2;
            var progress = 1f - (springWave - endCorrection);
            return pullBack + travel * progress;
        }

        static Sprite BuildHousing()
        {
            var w = Mathf.RoundToInt(StageW * Scale);
            var h = Mathf.RoundToInt(StageH * Scale);
            var tex = NewTex(w, h);
            var pixels = new Color32[w * h];

            // HTML: M 35 202 A 175 175 ... L 292 202 A 82 82 ... (pivot Y=49, bottom line at y=43 in Y-up)
            const float bottomY = 43f;
            for (var py = 0; py < h; py++)
            {
                var y = (py + 0.5f) / Scale;
                for (var px = 0; px < w; px++)
                {
                    var x = (px + 0.5f) / Scale;

                    // 하드 오프셋 그림자 (+5, -6 in Y-up)
                    var dShadow = SdfArcBand(x - 5f, y + 6f, PivotX, PivotY, 175f, 82f, bottomY);
                    var col = Color.clear;
                    col = BlendOver(col, WithAlpha(InkBrown, Coverage(dShadow)));

                    // 본체 (크라프트 채움 + 4.5px 잉크 외곽선)
                    var dMain = SdfArcBand(x, y, PivotX, PivotY, 175f, 82f, bottomY);
                    col = BlendOver(col, WithAlpha(Kraft, Coverage(dMain)));
                    col = BlendOver(col, WithAlpha(InkBrown, StrokeCoverage(dMain, 4.5f)));

                    pixels[py * w + px] = col;
                }
            }
            return FinishSprite(tex, pixels);
        }

        static Sprite BuildArcMask()
        {
            var w = Mathf.RoundToInt(StageW * Scale);
            var h = Mathf.RoundToInt(StageH * Scale);
            var tex = NewTex(w, h);
            var pixels = new Color32[w * h];

            for (var py = 0; py < h; py++)
            {
                var y = (py + 0.5f) / Scale;
                for (var px = 0; px < w; px++)
                {
                    var x = (px + 0.5f) / Scale;
                    var d = SdfArcBand(x, y, PivotX, PivotY, 164f, 74f, PivotY);
                    pixels[py * w + px] = WithAlpha(Color.white, Coverage(d));
                }
            }
            return FinishSprite(tex, pixels);
        }

        static Sprite BuildArcOutline()
        {
            var w = Mathf.RoundToInt(StageW * Scale);
            var h = Mathf.RoundToInt(StageH * Scale);
            var tex = NewTex(w, h);
            var pixels = new Color32[w * h];

            for (var py = 0; py < h; py++)
            {
                var y = (py + 0.5f) / Scale;
                for (var px = 0; px < w; px++)
                {
                    var x = (px + 0.5f) / Scale;
                    var d = SdfArcBand(x, y, PivotX, PivotY, 164f, 74f, PivotY);
                    pixels[py * w + px] = WithAlpha(InkBrown, StrokeCoverage(d, 4.5f));
                }
            }
            return FinishSprite(tex, pixels);
        }

        static Sprite BuildWheel()
        {
            var size = Mathf.RoundToInt(WheelSize * Scale);
            var tex = NewTex(size, size);
            var pixels = new Color32[size * size];
            const float c = WheelSize * 0.5f;
            const float rOuter = 166f;
            const float rInner = 72f;

            for (var py = 0; py < size; py++)
            {
                var dy = (py + 0.5f) / Scale - c;
                for (var px = 0; px < size; px++)
                {
                    var dx = (px + 0.5f) / Scale - c;
                    var r = Mathf.Sqrt(dx * dx + dy * dy);
                    var dRing = Mathf.Max(r - rOuter, rInner - r);
                    var ringAlpha = Coverage(dRing);
                    if (ringAlpha <= 0f)
                    {
                        pixels[py * size + px] = new Color32(0, 0, 0, 0);
                        continue;
                    }

                    // 12시 = 0도, 시계 방향 양수 (0~360)
                    var deg = Mathf.Atan2(dx, dy) * Mathf.Rad2Deg;
                    if (deg < 0f) deg += 360f;

                    // AM: [-60, 60] (300~360, 0~60), PM: [60, 180], DAWN: [180, 300]
                    Color fill;
                    if (deg < 60f || deg >= 300f) fill = PhaseAm;
                    else if (deg < 180f) fill = PhasePm;
                    else fill = PhaseDawn;

                    var col = WithAlpha(fill, ringAlpha);

                    // 섹터 경계선 (60°, 180°, 300°) — 두께 4px
                    var dDivider = Mathf.Min(
                        DistToRay(dx, dy, 60f, rInner, rOuter),
                        Mathf.Min(DistToRay(dx, dy, 180f, rInner, rOuter), DistToRay(dx, dy, 300f, rInner, rOuter)));
                    col = BlendOver(col, WithAlpha(InkBrown, Coverage(dDivider - 2.0f) * ringAlpha));

                    // 섹터 내부 장식 눈금 (±30° from 0, 120, 240 => 30, 90, 150, 210, 270, 330)
                    var dTick = 999f;
                    for (var a = 30f; a < 360f; a += 60f)
                        dTick = Mathf.Min(dTick, DistToRay(dx, dy, a, 152f, 163f));
                    col = BlendOver(col, WithAlpha(InkBrown, Coverage(dTick - 1.5f) * ringAlpha));

                    pixels[py * size + px] = col;
                }
            }
            return FinishSprite(tex, pixels);
        }

        static Sprite BuildPivotCover()
        {
            var w = Mathf.RoundToInt(StageW * Scale);
            var h = Mathf.RoundToInt(StageH * Scale);
            var tex = NewTex(w, h);
            var pixels = new Color32[w * h];

            // HTML: 반원 (144,202)-(276,202) r=66 (bottomY=43), 리벳 (164,55)/(256,55) r=4, 캡 (210,63) r=14, 점 r=5
            for (var py = 0; py < h; py++)
            {
                var y = (py + 0.5f) / Scale;
                for (var px = 0; px < w; px++)
                {
                    var x = (px + 0.5f) / Scale;
                    var col = Color.clear;

                    var dSemi = SdfArcBand(x, y, PivotX, 43f, 66f, 0f, 43f);
                    col = BlendOver(col, WithAlpha(PanelBeige, Coverage(dSemi)));
                    col = BlendOver(col, WithAlpha(InkBrown, StrokeCoverage(dSemi, 4.5f)));

                    // 좌/우 리벳
                    var dRivetL = Vector2.Distance(new Vector2(x, y), new Vector2(164f, 55f)) - 4f;
                    var dRivetR = Vector2.Distance(new Vector2(x, y), new Vector2(256f, 55f)) - 4f;
                    var dRivet = Mathf.Min(dRivetL, dRivetR);
                    col = BlendOver(col, WithAlpha(Kraft, Coverage(dRivet)));
                    col = BlendOver(col, WithAlpha(InkBrown, StrokeCoverage(dRivet, 2.2f)));

                    // 중앙 피벗 캡
                    var dCap = Vector2.Distance(new Vector2(x, y), new Vector2(PivotX, 63f)) - 14f;
                    col = BlendOver(col, WithAlpha(PhaseAm, Coverage(dCap)));
                    col = BlendOver(col, WithAlpha(InkBrown, StrokeCoverage(dCap, 4.0f)));

                    var dDot = Vector2.Distance(new Vector2(x, y), new Vector2(PivotX, 63f)) - 5f;
                    col = BlendOver(col, WithAlpha(InkBrown, Coverage(dDot)));

                    pixels[py * w + px] = col;
                }
            }
            return FinishSprite(tex, pixels);
        }

        static Sprite BuildTopMarker()
        {
            // 상단 12시 고정 역삼각형 마커 (36 x 34 여유 공간)
            const float mw = 36f;
            const float mh = 34f;
            var w = Mathf.RoundToInt(mw * Scale);
            var h = Mathf.RoundToInt(mh * Scale);
            var tex = NewTex(w, h);
            var pixels = new Color32[w * h];

            // 역삼각형: 꼭짓점 아래 (18, 6), 위 좌 (6, 27), 위 우 (30, 27)
            var p0 = new Vector2(18f, 6f);
            var p1 = new Vector2(6f, 27f);
            var p2 = new Vector2(30f, 27f);

            for (var py = 0; py < h; py++)
            {
                var y = (py + 0.5f) / Scale;
                for (var px = 0; px < w; px++)
                {
                    var x = (px + 0.5f) / Scale;
                    var d = SdfTriangle(new Vector2(x, y), p0, p1, p2);
                    var col = Color.clear;
                    col = BlendOver(col, WithAlpha(AccentRed, Coverage(d)));
                    col = BlendOver(col, WithAlpha(InkBrown, StrokeCoverage(d, 3.5f)));
                    pixels[py * w + px] = col;
                }
            }
            return FinishSprite(tex, pixels);
        }

        static Sprite BuildRoundedRect(int logicalW, int logicalH, float radius, Color fill, Color stroke, float strokeW)
        {
            var w = Mathf.RoundToInt(logicalW * Scale);
            var h = Mathf.RoundToInt(logicalH * Scale);
            var tex = NewTex(w, h);
            var pixels = new Color32[w * h];
            var half = new Vector2(logicalW * 0.5f - strokeW * 0.5f - 1f, logicalH * 0.5f - strokeW * 0.5f - 1f);
            var center = new Vector2(logicalW * 0.5f, logicalH * 0.5f);

            for (var py = 0; py < h; py++)
            {
                var y = (py + 0.5f) / Scale;
                for (var px = 0; px < w; px++)
                {
                    var x = (px + 0.5f) / Scale;
                    var d = SdfRoundedBox(new Vector2(x, y) - center, half, radius);
                    var col = Color.clear;
                    if (fill.a > 0f) col = BlendOver(col, WithAlpha(fill, Coverage(d)));
                    if (stroke.a > 0f && strokeW > 0f) col = BlendOver(col, WithAlpha(stroke, StrokeCoverage(d, strokeW)));
                    pixels[py * w + px] = col;
                }
            }
            return FinishSprite(tex, pixels);
        }

        static float SdfArcBand(float x, float y, float cx, float cy, float rOuter, float rInner, float bottomY)
        {
            var dx = x - cx;
            var dy = y - cy;
            var r = Mathf.Sqrt(dx * dx + dy * dy);
            var dRing = rInner > 0f ? Mathf.Max(r - rOuter, rInner - r) : (r - rOuter);
            return Mathf.Max(dRing, bottomY - y);
        }

        static float SdfRoundedBox(Vector2 p, Vector2 b, float r)
        {
            var q = new Vector2(Mathf.Abs(p.x) - b.x + r, Mathf.Abs(p.y) - b.y + r);
            return Mathf.Min(Mathf.Max(q.x, q.y), 0f) + new Vector2(Mathf.Max(q.x, 0f), Mathf.Max(q.y, 0f)).magnitude - r;
        }

        static float SdfTriangle(Vector2 p, Vector2 p0, Vector2 p1, Vector2 p2)
        {
            var e0 = p1 - p0; var e1 = p2 - p1; var e2 = p0 - p2;
            var v0 = p - p0; var v1 = p - p1; var v2 = p - p2;
            var pq0 = v0 - e0 * Mathf.Clamp01(Vector2.Dot(v0, e0) / Vector2.Dot(e0, e0));
            var pq1 = v1 - e1 * Mathf.Clamp01(Vector2.Dot(v1, e1) / Vector2.Dot(e1, e1));
            var pq2 = v2 - e2 * Mathf.Clamp01(Vector2.Dot(v2, e2) / Vector2.Dot(e2, e2));
            var s = Mathf.Sign(e0.x * e2.y - e0.y * e2.x);
            var d0 = new Vector2(Vector2.Dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x));
            var d1 = new Vector2(Vector2.Dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x));
            var d2 = new Vector2(Vector2.Dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x));
            var minX = Mathf.Min(d0.x, Mathf.Min(d1.x, d2.x));
            var minY = Mathf.Min(d0.y, Mathf.Min(d1.y, d2.y));
            return -Mathf.Sqrt(minX) * Mathf.Sign(minY);
        }

        static float DistToRay(float dx, float dy, float degFromTopCW, float rMin, float rMax)
        {
            var rad = degFromTopCW * Mathf.Deg2Rad;
            var dirX = Mathf.Sin(rad);
            var dirY = Mathf.Cos(rad);
            var proj = Mathf.Clamp(dx * dirX + dy * dirY, rMin, rMax);
            var px = dirX * proj;
            var py = dirY * proj;
            var ex = dx - px;
            var ey = dy - py;
            return Mathf.Sqrt(ex * ex + ey * ey);
        }

        static float Coverage(float sdf) => Mathf.Clamp01(0.5f - sdf * Scale * 0.5f);
        static float StrokeCoverage(float sdf, float width) => Mathf.Clamp01(0.5f - (Mathf.Abs(sdf) - width * 0.5f) * Scale * 0.5f);
        static Color WithAlpha(Color c, float a) => new(c.r, c.g, c.b, c.a * a);

        static Color BlendOver(Color dst, Color src)
        {
            var outA = src.a + dst.a * (1f - src.a);
            if (outA <= 0.0001f) return Color.clear;
            return new Color(
                (src.r * src.a + dst.r * dst.a * (1f - src.a)) / outA,
                (src.g * src.a + dst.g * dst.a * (1f - src.a)) / outA,
                (src.b * src.a + dst.b * dst.a * (1f - src.a)) / outA,
                outA);
        }

        static Texture2D NewTex(int w, int h) => new(w, h, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        static Sprite FinishSprite(Texture2D tex, Color32[] pixels)
        {
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f);
        }
    }
}
