using System.Collections.Generic;
using APC.Core;
using APC.Site;
using DG.Tweening;
using R3;
using UnityEngine;
using UnityEngine.Rendering;
using VContainer;

namespace APC.Visuals
{
    /// <summary>
    /// 구운 그림자 (2026-11-27). 메인 라이트 그림자를 끈 대신, 부지가 바뀔 때만(시작 · 해금 · 모듈 이동 · 레벨업 = 공사 울타리)
    /// 실제 빛 방향 직교 투영으로 정적 물체 실루엣을 찍어 마스크로 두고, 바닥 높이의 판 하나(`APC/BakedShadow`)가
    /// 그 마스크를 투영해 어둡게 한다 — 프레임마다 그림자를 계산하지 않는다 (판 드로 1).
    /// 찍는 것 = 그림자를 드리우던(`shadowCastingMode` ≠ Off) 켜진 MeshRenderer 중 높이 0.15m 이상 (벽 · 기둥 · 선반 · 소품).
    /// 캐릭터(스킨) · 상자 · 트럭(그림자 끔) · 바닥 타일은 빠진다. 그림자는 바닥에만 생긴다 (물체 옆면 · 위에는 없음).
    /// **바뀜** (2026-11-30, 해금 때 Profiler 튐): 2초 동안 0.1초마다 굽던 것 → 다음 프레임(WallCutout 스캔과 겹치지 않게) · 팝 끝 · 2초 뒤 3번.
    /// 씬 전체 찾기는 다음 프레임 · 2초 뒤에만 하고 후보 목록을 캐시, 카메라 Render 대신 CommandBuffer로 후보만 그린다(나머지 렌더러를 껐다 켜지 않음).
    /// **바뀜** (2026-12-02, 사용자): 벽(SiteWalls) 그림자는 마스크 R, 그 밖은 A로 나눠 찍어 덮개가 공장 안에는 벽 그림자를 안 깐다(바깥은 둠).
    /// 사무실 방 벽(모듈 `Walls`)도 R (2026-12-07, 사용자 — 빛은 건물 · 방 한가운데 천장, 벽 그림자는 안쪽으로 지지 않음).
    /// 파산(공장 불 꺼짐)이면 덮개 · 블롭 셰이더가 공장 안 그림자를 모두 안 깐다 — DayLighting 칸 마스크 · `_DayInteriorShade`를 읽음, 다시 굽지 않음.
    /// **바뀜** (2026-12-07, M41-4 — 회전 뒤 툭 바뀌어 버벅이는 느낌): 마스크 2장을 번갈아 쓴다. 시점 회전이 시작되면 도착 빛 방향으로 다른 장에 굽고,
    /// 덮개가 옛 마스크 → 새 마스크를 회전과 같은 곡선으로 섞는다(`_BakedShadowFade` = 옛 마스크 몫). 다 돈 뒤 바깥 벽이 다시 지어지면 한 번 더 굽고 짧게 섞는다.
    /// SiteGrid가 붙인다.
    /// </summary>
    public sealed class BakedShadows : MonoBehaviour
    {
        [Inject] APC.Core.Registry<APC.Site.WallFadeTarget> wallFadeTargets; // R3-1
        [Inject] APC.Site.SiteWalls siteWalls; // R2-5
        [Inject] APC.Core.GameManager gameManager; // R2-5
        [Inject] APC.Core.LevelProgress levelProgress; // R2-5
        [Inject] APC.Data.GameDatabase database; // R2-5
        [Inject] APC.Site.SiteGrid siteGrid; // R2-5
        const float RebakeWindow = 2f;   // 변화 뒤 마지막으로 다시 찾고 굽는 때 — 늦게 생기는 선반 · 시작 연출을 따라감
        const float PopMargin = 0.1f;    // 팝 연출(FacilityPop)이 끝나고 이만큼 뒤에 굽는다
        const float FloorHeight = 0.13f; // 바닥 타일 윗면(0.117) 위
        const float MinHeight = 0.15f;   // 이보다 납작한 것(바닥 · 발판 · 글자)은 찍지 않는다
        const float TexelSize = 0.06f;   // 마스크 한 칸 (m)
        const int MaxSize = 2048;
        const int CasterPass = 1;        // APC/BakedShadow의 "Caster" 패스 (실루엣만, URP는 안 그림)
        const float SunTilt = 10f;       // 그림자만의 빛 기울기 (수직에서 몇 도). 공장 천장 빛이라 씬 빛 방향은 축만 쓴다 (2026-12-14 사용자) `임시`
        const float WallFadeSeconds = 0.25f; // 회전 뒤 바깥 벽을 다시 지은 다음 굽기를 섞는 시간 `임시`

        static readonly int MaskId = Shader.PropertyToID("_BakedShadowMask");
        static readonly int MatrixId = Shader.PropertyToID("_BakedShadowVP");
        static readonly int PrevMaskId = Shader.PropertyToID("_BakedShadowMaskPrev");
        static readonly int PrevMatrixId = Shader.PropertyToID("_BakedShadowVPPrev");
        static readonly int FadeId = Shader.PropertyToID("_BakedShadowFade");

        readonly List<Renderer> casters = new();
        readonly List<int> subMeshes = new();
        readonly List<bool> walls = new(); // 벽 그림자는 마스크 R — 공장 안에는 안 깐다 (2026-12-02)
        CommandBuffer commands;
        Material material;
        Material wallMaterial;
        readonly RenderTexture[] masks = new RenderTexture[2]; // 번갈아 굽는다 — 섞는 동안 옛 장이 남게 (M41-4)
        readonly Matrix4x4[] matrices = new Matrix4x4[2];
        int current;
        Bounds lastGround;
        Tween fade;
        float nextFade;         // 다음 예약 굽기를 섞는 시간 (0 = 바로)
        Transform overlay;
        int scanFrame = -1;     // 이 프레임에 다시 찾고 굽는다
        float popBake = -1f;    // 팝이 끝난 뒤 굽는 때 (캐시 목록)
        float windowBake = -1f; // 마지막으로 다시 찾고 굽는 때

        /// <summary>마지막으로 구운 시간 (ms, 측정용).</summary>
        public static float LastBakeMs { get; private set; }

        void Start()
        {
            var grid = siteGrid;
            if (grid != null)
            {
                grid.OnUnlocked.Subscribe(_ => Schedule()).AddTo(this);
                grid.OnMoved.Subscribe(_ => Schedule()).AddTo(this);
            }
            if (gameManager != null) levelProgress.Level.Subscribe(_ => Schedule()).AddTo(this);
            Cameras.CameraRig.Turning.Subscribe(t => BakeNow(t.sun, t.seconds)).AddTo(this); // 시점 회전 시작: 도착 방향으로 미리 굽고 도는 동안 섞음 (M41-4)
            Cameras.CameraRig.Quarter.Skip(1).Subscribe(_ => { BakeNextFrame(); nextFade = WallFadeSeconds; }).AddTo(this); // 다 돈 뒤 바깥 벽이 바뀜 (M38-1) — 한 번 더 굽고 짧게 섞음
            Schedule();
        }

        /// <summary>다음 프레임에 찾고 굽고, 팝이 끝난 뒤 한 번, RebakeWindow 뒤에 다시 찾고 한 번 굽는다.</summary>
        public void Schedule()
        {
            var now = Time.unscaledTime; // 정산 팝업 등 시간 멈춤에도 굽는다
            scanFrame = Time.frameCount + 1; // 해금 프레임은 WallCutout 스캔 · 벽 다시 세우기로 이미 무겁다. 선반(ShelfSlot.Start)도 다음 프레임에 생김
            var pop = gameManager != null ? database.Logistics.FacilityPopDuration : 0.4f;
            popBake = now + pop + PopMargin;
            windowBake = now + RebakeWindow;
        }

        void LateUpdate()
        {
            if (BlobShadow.Hidden) return; // 숨긴 동안은 굽지 않고 예약만 남긴다 — 켜면 남은 예약(최소 RebakeWindow)이 굽는다
            var now = Time.unscaledTime;
            var scan = scanFrame >= 0 && Time.frameCount >= scanFrame;
            var bake = scan;
            if (scan) scanFrame = -1;
            if (popBake >= 0f && now >= popBake)
            {
                popBake = -1f;
                bake = true;
            }
            if (windowBake >= 0f && now >= windowBake)
            {
                windowBake = -1f;
                scan = bake = true;
            }
            if (!bake) return;

            var watch = System.Diagnostics.Stopwatch.StartNew();
            if (scan) FindCasters();
            var sun = Sun();
            if (sun != null) Bake(sun.transform.rotation, nextFade);
            nextFade = 0f;
            LastBakeMs = (float)watch.Elapsed.TotalMilliseconds;
        }

        /// <summary>그림자 후보를 씬에서 찾아 캐시한다 (크기 · 켜짐은 구울 때 본다 — 팝 중엔 크기 0이라).</summary>
        void FindCasters()
        {
            casters.Clear();
            subMeshes.Clear();
            walls.Clear();
            var wallsComponent = siteWalls; // R2-5: 옛 FindFirstObjectByType
            var wallRoots = new List<Transform>();
            if (wallsComponent != null && wallsComponent.Root != null) wallRoots.Add(wallsComponent.Root); // SiteWalls는 부지 루트에 붙어 있어 부모 검사로는 전부 걸린다
            // 사무실 방 벽(모듈 `Walls`)도 벽 채널 — 빛은 건물 · 방 한가운데 천장에 있어 벽 그림자가 안쪽으로 지지 않는다 (2026-12-07, 사용자)
            if (siteGrid != null)
                foreach (var entry in siteGrid.Entries)
                {
                    var room = entry.instance != null ? entry.instance.transform.Find("Walls") : null;
                    if (room != null) wallRoots.Add(room);
                }
            // 하차 · 상차장 주차장(truck_parking · 기둥)도 벽 채널 — 그림자가 공장 안으로 들어오지 않게 (M42-5, 2026-12-08 사용자)
            foreach (var target in wallFadeTargets) wallRoots.Add(target.transform);
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if (r.shadowCastingMode == ShadowCastingMode.Off) continue;
                // 캐릭터(CarryStack)에 붙은 것 = 도구 · 지게차 · 든 상자는 움직이므로 빼고 블롭 그림자로 (2026-11-27)
                if (r.GetComponentInParent<Logistics.CarryStack>() != null) continue;
                if (r.GetComponentInParent<ExpansionPad>() != null) continue; // 해금 타일은 그림자 없음 (2026-11-27, 사용자)
                var filter = r.GetComponent<MeshFilter>();
                var mesh = filter != null ? filter.sharedMesh : null;
                if (mesh == null) continue;
                casters.Add(r);
                subMeshes.Add(mesh.subMeshCount);
                walls.Add(wallRoots.Exists(root => r.transform.IsChildOf(root)));
            }
        }

        /// <summary>지금 바로 sun 방향으로 굽고 seconds 동안 옛 그림자에서 섞는다 (시점 회전 시작).</summary>
        void BakeNow(Quaternion sun, float seconds)
        {
            if (BlobShadow.Hidden) return;
            Bake(sun, seconds);
        }

        void Bake(Quaternion sun, float fadeSeconds)
        {
            if (material == null) material = Resources.Load<Material>("M_BakedShadow");
            if (material == null) return;
            if (wallMaterial == null)
            {
                wallMaterial = new Material(material) { name = "M_BakedShadow (Wall)" };
                wallMaterial.SetColor("_CasterColor", new Color(1f, 0f, 0f, 0f));
            }

            var bounds = new Bounds();
            var any = false;
            foreach (var r in casters)
            {
                if (!IsCasting(r)) continue;
                if (any) bounds.Encapsulate(r.bounds);
                else bounds = r.bounds;
                any = true;
            }
            if (any) Render(Quaternion.Euler(90f - SunTilt, sun.eulerAngles.y, 0f), bounds, fadeSeconds);
        }

        /// <summary>그림자에서 뺄 오브젝트 (배치 화면에서 고른 것, 2026-12-01). 바꾼 뒤 `BakeNextFrame`.</summary>
        public static Transform Excluded { get; set; }

        static bool IsCasting(Renderer r)
            => r != null && r.enabled && !r.forceRenderingOff && r.gameObject.activeInHierarchy && r.bounds.size.y >= MinHeight
               && (Excluded == null || !r.transform.IsChildOf(Excluded));

        /// <summary>다음 프레임에 한 번만 찾고 굽는다 (팝 · 2초 뒤 재굽기 없음 — 배치 화면 편집용, 2026-12-01).</summary>
        public void BakeNextFrame() => scanFrame = Time.frameCount + 1;

        void Render(Quaternion rotation, Bounds casterBounds, float fadeSeconds)
        {
            // 빛 공간에서 물체 + 바닥에 떨어지는 그림자까지 덮는 상자
            var toLight = Quaternion.Inverse(rotation);
            var forward = rotation * Vector3.forward;
            var ground = casterBounds;
            var reach = forward.y < -0.05f ? casterBounds.max.y / -forward.y : 0f; // 가장 높은 꼭대기의 그림자가 닿는 수평 거리
            ground.Encapsulate(new Vector3(casterBounds.center.x + forward.x * reach, FloorHeight, casterBounds.center.z + forward.z * reach));
            var min = Vector3.positiveInfinity;
            var max = Vector3.negativeInfinity;
            for (var i = 0; i < 8; i++)
            {
                var corner = new Vector3((i & 1) == 0 ? ground.min.x : ground.max.x, (i & 2) == 0 ? ground.min.y : ground.max.y, (i & 4) == 0 ? ground.min.z : ground.max.z);
                var p = toLight * corner;
                min = Vector3.Min(min, p);
                max = Vector3.Max(max, p);
            }
            var size = max - min;
            var width = Mathf.Clamp(Mathf.CeilToInt(size.x / TexelSize), 64, MaxSize);
            var height = Mathf.Clamp(Mathf.CeilToInt(size.y / TexelSize), 64, MaxSize);

            var fading = fadeSeconds > 0f && masks[current] != null;
            var previous = current;
            if (fading) current ^= 1; // 섞을 땐 다른 장에 굽는다
            var mask = masks[current];
            if (mask == null || mask.width != width || mask.height != height)
            {
                if (mask != null) mask.Release();
                mask = masks[current] = new RenderTexture(width, height, 0, RenderTextureFormat.ARGB32) { name = "BakedShadowMask", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
            }

            // 예전 직교 카메라와 같은 행렬: 빛 공간 상자 앞(min.z − 1)에서 빛 방향을 본다
            var eye = rotation * new Vector3((min.x + max.x) * 0.5f, (min.y + max.y) * 0.5f, min.z - 1f);
            var view = Matrix4x4.Scale(new Vector3(1f, 1f, -1f)) * Matrix4x4.TRS(eye, rotation, Vector3.one).inverse;
            var projection = Matrix4x4.Ortho(-size.x * 0.5f, size.x * 0.5f, -size.y * 0.5f, size.y * 0.5f, 0.01f, size.z + 2f);

            commands ??= new CommandBuffer { name = "BakedShadows" };
            commands.Clear();
            commands.SetRenderTarget(mask);
            commands.ClearRenderTarget(false, true, Color.clear);
            commands.SetViewProjectionMatrices(view, projection);
            for (var i = 0; i < casters.Count; i++)
            {
                if (!IsCasting(casters[i])) continue;
                var caster = walls[i] ? wallMaterial : material;
                for (var s = 0; s < subMeshes[i]; s++) commands.DrawRenderer(casters[i], caster, s, CasterPass);
            }
            Graphics.ExecuteCommandBuffer(commands);

            matrices[current] = projection * view;
            Shader.SetGlobalTexture(MaskId, mask);
            Shader.SetGlobalMatrix(MatrixId, matrices[current]);
            fade?.Kill();
            if (fading)
            {
                Shader.SetGlobalTexture(PrevMaskId, masks[previous]);
                Shader.SetGlobalMatrix(PrevMatrixId, matrices[previous]);
                fade = DOVirtual.Float(1f, 0f, fadeSeconds, v => Shader.SetGlobalFloat(FadeId, v))
                    .SetEase(Ease.InOutCubic).SetUpdate(true).SetLink(gameObject); // 카메라 회전과 같은 곡선
                var both = ground;
                both.Encapsulate(lastGround); // 섞는 동안 옛 그림자 자리도 덮는다
                Overlay(both);
            }
            else
            {
                Shader.SetGlobalFloat(FadeId, 0f);
                Overlay(ground);
            }
            lastGround = ground;
        }

        /// <summary>바닥 높이의 판 하나 (그림자가 떨어지는 범위).</summary>
        void Overlay(Bounds ground)
        {
            if (overlay == null)
            {
                var go = new GameObject("BakedShadowOverlay");
                overlay = go.transform;
                go.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterial = material;
                renderer.shadowCastingMode = ShadowCastingMode.Off;
                renderer.receiveShadows = false;
                renderer.enabled = !BlobShadow.Hidden;
            }
            overlay.SetPositionAndRotation(new Vector3(ground.center.x, FloorHeight, ground.center.z), Quaternion.Euler(90f, 0f, 0f));
            overlay.localScale = new Vector3(ground.size.x, ground.size.z, 1f);
        }

        static Light Sun()
        {
            if (RenderSettings.sun != null) return RenderSettings.sun;
            foreach (var light in FindObjectsByType<Light>(FindObjectsSortMode.None))
                if (light.type == LightType.Directional && light.gameObject.activeInHierarchy) return light; // 컴포넌트는 CameraRig가 Play 중 끈다(그러면 RenderSettings.sun도 null) — 방향만 읽음
            return null;
        }

        void OnDestroy()
        {
            foreach (var m in masks) if (m != null) m.Release();
            fade?.Kill();
            commands?.Release();
            if (wallMaterial != null) Destroy(wallMaterial);
            if (overlay != null) Destroy(overlay.gameObject);
        }
    }
}
