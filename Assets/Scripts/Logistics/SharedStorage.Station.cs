using APC.Data;

namespace APC.Logistics
{
    /// <summary>
    /// 전체 맵 분류기끼리의 규칙: 냉동 · 온실 창고행 상자 (GDD 13.1). 기차에서 되돌아온 상자의 제자리는 `Rail.RailNetwork.HomeOf`.
    /// 원본 2026-12-24부터 역에는 상자가 쌓이지 않는다(승강장 `PlatformZone`이 기차에 바로 싣고 내림) — 옛 역 칸(StationIn · StationOut) 규칙은 지웠다.
    /// R14: 원본은 정적 목록 · `RailStation` 정적 수를 읽었다 — 주입한 `Storages` · `RailNetwork`(`rail`, 기차 없는 씬 null) · `carried`로.
    /// </summary>
    public sealed partial class SharedStorage
    {
        // ── 냉동 · 온실 창고로 보내는 자리 (메인 분류기 옆, 전체 맵) ──

        /// <summary>메인 분류기가 그 창고로 보낼 상자를 내놓을 자리. 창고가 안 열렸으면 null.</summary>
        internal SharedStorage TransferOf(CargoBranch branch)
        {
            foreach (var storage in Storages)
                if (storage.kind == StorageKind.Transfer && storage.branch == branch) return storage;
            return null;
        }

        internal bool HasTransferRoom => pile.Count < capacity;

        /// <summary>메인 입구에 있는 창고행 상자인가.</summary>
        bool Relays(in CargoInfo cargo) => kind == StorageKind.Scan && branch == CargoBranch.Main && cargo.Branch != CargoBranch.Main;

        bool CanRelay(in CargoInfo cargo) => TransferOf(cargo.Branch) is { HasTransferRoom: true };

        /// <summary>그 창고 입구에 더 보낼 수 있는 수 = 빈자리 − 들고 가는 상자 − 기차의 상자.</summary>
        int AnnexRoom(CargoOrigin origin)
        {
            var free = 0;
            foreach (var storage in Storages)
                if (storage.kind == StorageKind.Scan && storage.IntakeOrigin == origin) free += storage.capacity - storage.pile.Count;
            return free - carried.CountOrigin(origin) - (rail != null ? rail.InTransit(origin) : 0);
        }

        /// <summary>이 분류기 입구가 받는 출처 (Transfer면 내주는 출처).</summary>
        internal CargoOrigin IntakeOrigin => LandmarkSorter.OriginOf(branch);
    }
}
