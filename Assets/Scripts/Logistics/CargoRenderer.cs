using System.Collections.Generic;
using APC.Data;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using VContainer.Unity;

namespace APC.Logistics
{
    /// <summary>그려질 상자 묶음 (R9) — 더미(`CargoPile`) · 벨트(`ConveyorBelt`). 처음 상자가 생길 때 `CargoPool.Drawn`에 스스로 넣는다.</summary>
    internal interface ICargoDrawn
    {
        Transform Root { get; }
        /// <summary>그릴 것이 있고 켜져 있다.</summary>
        bool Visible { get; }
        /// <summary>주인이 지워짐 — 목록에서 뺀다.</summary>
        bool Forgotten { get; }
        /// <summary>상자 · 위치가 바뀔 때마다 오른다.</summary>
        int Version { get; }
        /// <summary>연출 중 — 버전이 그대로여도 매 프레임 다시 잰다.</summary>
        bool Animating { get; }
        bool Cut { get; }
        CargoRenderer.PileCache RenderCache { get; set; }
        void ForEachDrawn<T>(ref T visitor) where T : struct, IDrawVisitor;
    }

    internal interface IDrawVisitor
    {
        /// <summary>Root 로컬 위치 · 크기 · 칸 회전 (더미 — 하차장 구덩이만 회전, 나머지는 identity).</summary>
        void Visit(in CargoInfo info, Vector3 local, float scale, Quaternion rotation);
        /// <summary>월드 위치 · 방향 (크기 1 — 벨트).</summary>
        void VisitWorld(in CargoInfo info, Vector3 position, Quaternion rotation);
    }

    /// <summary>
    /// 쌓인 상자를 한꺼번에 그린다 (R9-2). 더미(`CargoPile`) · 벨트의 데이터를 모델 조각(메시 · 재질)별로 모아 `Graphics.RenderMeshInstanced`.
    /// 모양은 종류(품목 · 상태 — 금 포함)마다 `Cargo` 하나를 풀에서 꺼내 실제로 꾸민 결과를 읽어 둔다 → GameObject 상자와 같은 모델 · 재질 · 테이프 색.
    /// 더미마다 행렬을 캐시하고 바뀐 더미(쌓기 · 빼기 · 연출 중 · 옮김)만 다시 계산한다.
    /// </summary>
    public sealed class CargoRenderer : ILateTickable
    {
        const int MaxPerDraw = 1023;
        static readonly ProfilerMarker Marker = new("CargoRenderer.LateTick");
        static readonly ProfilerMarker GatherMarker = new("CargoRenderer.Gather");
        static readonly ProfilerMarker DrawMarker = new("CargoRenderer.Draw");

        readonly CargoPool pool;

        internal sealed class Part
        {
            public Mesh Mesh;
            public int Submesh;
            public Material Material;
            public MaterialPropertyBlock Props; // 테이프 색 (모델 없는 옛 상자)
            public Matrix4x4 Local;             // 상자 루트 기준
            public int Layer;
            public uint RenderingLayer;
            public ShadowCastingMode Shadows;
            public bool ReceiveShadows;
            public Batch Plain, Cut; // 이 조각을 모으는 배치 (구멍 없음 · 있음) — 상자마다 사전을 찾지 않게
        }

        internal sealed class Batch
        {
            public Part Part;
            public bool Cut;
            public readonly List<Matrix4x4> Matrices = new();
        }

        /// <summary>더미 하나의 그림 캐시 (CargoPile.RenderCache) — 배치마다 행렬 목록. 그릴 때 배치에 통째로 붙인다.</summary>
        internal sealed class PileCache
        {
            public int Version = -1;
            public Matrix4x4 Root;
            public bool Visible;
            public readonly List<Group> Groups = new();
            public readonly Dictionary<Part[], Group[]> LookGroups = new(); // 모양마다 묶음 배열 — 다시 모을 때 새로 만들지 않게 (R10 GC: 움직이는 벨트는 매 프레임 다시 모음)
            public bool LookCut; // LookGroups를 만든 구멍 여부 — 바뀌면 비움
        }

        internal sealed class Group
        {
            public Batch Batch;
            public readonly List<Matrix4x4> Matrices = new();
            public Matrix4x4 Base; // Root × 크기 × 조각 — 상자 위치(회전 없음)만 더하면 된다 (이번 계산의 Scale 기준)
            public float BaseScale = float.NaN;
        }

        readonly Dictionary<(ItemDefinition, CargoState, bool unsorted, CargoBranch branch), Part[]> looks = new();
        readonly List<Batch> batches = new();
        readonly Dictionary<Material, Material> instanced = new();

        int frame;

        public CargoRenderer(CargoPool pool) => this.pool = pool;

        public void LateTick()
        {
            if (pool == null) return;
            using var _ = Marker.Auto();
            // 바뀐 더미(쌓기 · 빼기 · 연출 · 옮김 · 켜고 끔)가 있을 때만 배치를 다시 모은다 — 없으면 지난 프레임 것을 그대로 그림
            // 더미마다 매 프레임 네이티브 호출을 하지 않는다: 켜고 끔 · 지워짐은 주인이 알리고(Shown · Forget), 옮김은 hasChanged 하나만
            var dirty = false;
            var piles = pool.Drawn;
            var sweep = ++frame % 300 == 0; // Forget 없이 지워진 주인 (안전망)
            for (var i = piles.Count - 1; i >= 0; i--)
            {
                var pile = piles[i];
                if (pile.Forgotten || (sweep && pile.Root == null))
                {
                    piles.RemoveAt(i);
                    dirty = true;
                    continue;
                }
                var cache = pile.RenderCache ??= new PileCache();
                var visible = pile.Visible;
                if (visible != cache.Visible)
                {
                    cache.Visible = visible;
                    dirty = true;
                }
                if (visible && Refresh(pile, cache)) dirty = true;
            }
            if (dirty)
            {
                using var gather = GatherMarker.Auto();
                foreach (var batch in batches) batch.Matrices.Clear();
                foreach (var pile in piles)
                {
                    var cache = pile.RenderCache;
                    if (cache == null || !cache.Visible) continue;
                    foreach (var group in cache.Groups) group.Batch.Matrices.AddRange(group.Matrices);
                }
            }
            using var draw = DrawMarker.Auto();
            foreach (var batch in batches)
            {
                var n = batch.Matrices.Count;
                if (n == 0) continue;
                var part = batch.Part;
                var rp = new RenderParams(batch.Cut ? Visuals.WallCutout.CutoutOf(part.Material) : part.Material)
                {
                    layer = part.Layer,
                    renderingLayerMask = batch.Cut ? part.RenderingLayer | Visuals.WallCutout.ShelfLayer : part.RenderingLayer,
                    shadowCastingMode = part.Shadows,
                    receiveShadows = part.ReceiveShadows,
                    matProps = part.Props,
                };
                for (var start = 0; start < n; start += MaxPerDraw)
                    Graphics.RenderMeshInstanced(rp, part.Mesh, part.Submesh, batch.Matrices, Mathf.Min(MaxPerDraw, n - start), start);
            }
        }

        // 더미가 바뀌었으면 행렬을 다시 잰다 (바뀌었으면 true). 옮김 = 선반 배치 끌기 · 이동
        bool Refresh(ICargoDrawn pile, PileCache cache)
        {
            var moved = pile.Root.hasChanged;
            if (cache.Version == pile.Version && !pile.Animating && !moved) return false;
            if (moved) pile.Root.hasChanged = false;
            var root = pile.Root.localToWorldMatrix;
            cache.Version = pile.Version;
            cache.Root = root;
            foreach (var group in cache.Groups) group.Matrices.Clear();
            foreach (var group in cache.Groups) group.BaseScale = float.NaN; // 받침 행렬은 Root가 바뀌었을 수 있으니 다시
            if (cache.LookCut != pile.Cut)
            {
                cache.LookGroups.Clear();
                cache.LookCut = pile.Cut;
            }
            var visitor = new Collector { Renderer = this, Cache = cache, Root = root, Cut = pile.Cut };
            pile.ForEachDrawn(ref visitor);
            return true;
        }

        struct Collector : IDrawVisitor
        {
            public CargoRenderer Renderer;
            public PileCache Cache;
            public Matrix4x4 Root;
            public bool Cut;

            ItemDefinition lastItem;
            CargoState lastState;
            bool lastUnsorted;
            CargoBranch lastBranch;
            Part[] lastLook; // 같은 품목이 이어지면 모양 · 묶음을 다시 찾지 않는다 (선반 · 라인은 한 색)
            Group[] lastGroups;

            // 상자는 회전 없이 위치 · 크기만 → 행렬 곱 대신 받침 행렬(Root × 크기 × 조각)에 Root 방향으로 돌린 위치만 더한다
            public void Visit(in CargoInfo info, Vector3 local, float scale, Quaternion rotation)
            {
                Look(in info);
                if (rotation.x != 0f || rotation.y != 0f || rotation.z != 0f) // 돌아간 칸 (하차장 구덩이 캡슐, R14) — 상자마다 행렬을 곱한다
                {
                    var pose = Root * Matrix4x4.TRS(local, rotation, new Vector3(scale, scale, scale));
                    for (var i = 0; i < lastLook.Length; i++) lastGroups[i].Matrices.Add(pose * lastLook[i].Local);
                    return;
                }
                var offset = Root.MultiplyVector(local);
                for (var i = 0; i < lastLook.Length; i++)
                {
                    var group = lastGroups[i];
                    if (group.BaseScale != scale) // 펀치 중인 상자 · 이번 계산의 첫 상자
                    {
                        group.Base = Root * Matrix4x4.Scale(new Vector3(scale, scale, scale)) * lastLook[i].Local;
                        group.BaseScale = scale;
                    }
                    var m = group.Base;
                    m.m03 += offset.x;
                    m.m13 += offset.y;
                    m.m23 += offset.z;
                    group.Matrices.Add(m);
                }
            }

            // 벨트: 꺾이는 곳마다 방향이 달라 상자마다 행렬을 곱한다 (벨트 위 상자는 더미보다 훨씬 적음)
            public void VisitWorld(in CargoInfo info, Vector3 position, Quaternion rotation)
            {
                Look(in info);
                var pose = Matrix4x4.TRS(position, rotation, Vector3.one);
                for (var i = 0; i < lastLook.Length; i++) lastGroups[i].Matrices.Add(pose * lastLook[i].Local);
            }

            void Look(in CargoInfo info)
            {
                if (lastLook != null && ReferenceEquals(info.Item, lastItem) && info.State == lastState && info.Unsorted == lastUnsorted && info.Branch == lastBranch) return; // UnityEngine.Object != 는 네이티브 검사라 느림
                lastItem = info.Item;
                lastState = info.State;
                lastUnsorted = info.Unsorted;
                lastBranch = info.Branch;
                lastLook = Renderer.LookOf(in info);
                if (Cache.LookGroups.TryGetValue(lastLook, out lastGroups)) return;
                lastGroups = new Group[lastLook.Length];
                for (var i = 0; i < lastLook.Length; i++) lastGroups[i] = GroupOf(Renderer.BatchOf(lastLook[i], Cut));
                Cache.LookGroups[lastLook] = lastGroups;
            }

            Group GroupOf(Batch batch)
            {
                var groups = Cache.Groups;
                for (var i = 0; i < groups.Count; i++)
                    if (groups[i].Batch == batch) return groups[i];
                var group = new Group { Batch = batch };
                groups.Add(group);
                return group;
            }
        }

        Batch BatchOf(Part part, bool cut)
        {
            var batch = cut ? part.Cut : part.Plain;
            if (batch != null) return batch;
            batch = new Batch { Part = part, Cut = cut };
            if (cut) part.Cut = batch;
            else part.Plain = batch;
            batches.Add(batch);
            return batch;
        }

        // 모양 = 품목 · 상태 · 분류 전(캡슐, M57-8 — 옛 M45-2는 품목 모델 그대로) · 갈래(전체 맵 창고 캡슐)
        Part[] LookOf(in CargoInfo info)
        {
            var key = (info.Item, info.State, info.Unsorted && info.State != CargoState.Gold, info.Branch);
            if (looks.TryGetValue(key, out var parts)) return parts;
            var cargo = pool.Spawn(info.Item, info.State, null, new Vector3(0f, -1000f, 0f));
            if (key.Item3) cargo.MarkUnsorted(info.Item, info.Branch);
            var toCargo = cargo.transform.worldToLocalMatrix;
            var list = new List<Part>();
            foreach (var r in cargo.GetComponentsInChildren<MeshRenderer>())
            {
                if (!r.enabled || !r.TryGetComponent<MeshFilter>(out var filter) || filter.sharedMesh == null) continue;
                MaterialPropertyBlock props = null;
                if (r.HasPropertyBlock())
                {
                    props = new MaterialPropertyBlock();
                    r.GetPropertyBlock(props);
                }
                var materials = r.sharedMaterials;
                for (var s = 0; s < materials.Length && s < filter.sharedMesh.subMeshCount; s++)
                {
                    if (materials[s] == null) continue;
                    list.Add(new Part
                    {
                        Mesh = filter.sharedMesh, Submesh = s, Material = Instanced(materials[s]), Props = props,
                        Local = toCargo * r.localToWorldMatrix, Layer = r.gameObject.layer, RenderingLayer = r.renderingLayerMask,
                        Shadows = r.shadowCastingMode, ReceiveShadows = r.receiveShadows,
                    });
                }
            }
            cargo.Release();
            parts = list.ToArray();
            looks[key] = parts;
            return parts;
        }

        // RenderMeshInstanced는 GPU 인스턴싱이 켜진 재질만 받는다. 재질 에셋에서 켜 둬야 한다 — 런타임 사본만 켜면 빌드에 인스턴싱 변형이 없어
        // 기기에서 상자가 안 보인다 (Instancing Variants = Strip Unused, 2026-12-23 실기기에서 발견 · CargoMaterialTests가 지킴). 에디터용으로만 사본을 둔다
        Material Instanced(Material source)
        {
            if (source.enableInstancing) return source;
            if (instanced.TryGetValue(source, out var copy)) return copy;
            Debug.LogError($"[CargoRenderer] 재질 '{source.name}'에 Enable GPU Instancing이 꺼져 있다 — 빌드에서 쌓인 상자가 안 보인다", source);
            copy = new Material(source) { name = source.name + " (Instanced)", enableInstancing = true };
            instanced[source] = copy;
            return copy;
        }
    }
}
