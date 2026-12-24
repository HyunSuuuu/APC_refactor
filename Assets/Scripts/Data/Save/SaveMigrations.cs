using System.Collections.Generic;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace APC.Data
{
    /// <summary>세이브 변환 한 단계 (R8): `From` 버전 JSON을 `To` 버전 모양으로 고친다. `user.version`은 `SaveMigrations`가 바꾼다.</summary>
    public interface ISaveMigration
    {
        int From { get; }
        int To { get; }
        void Apply(JObject save);
    }

    /// <summary>세이브를 읽을 수 있나.</summary>
    public enum SaveVersionCheck
    {
        Current,  // 지금 버전 그대로
        Migrated, // 옛 버전 → 변환 사슬로 지금 버전
        Future,   // 앱보다 새 버전 — 읽지 않는다 (덮어쓰지도 않는다)
        TooOld,   // 변환 길이 없는 옛 버전 — 새로 시작
    }

    /// <summary>
    /// 세이브 버전 · 변환 사슬 (R8). 출시 세이브는 버전 1부터. 읽을 때 `user.version`에서 `Current`까지 `From`이 맞는 변환을 차례로 적용한다.
    /// 스키마(`Assets/Data/Schema/*.csv`)를 바꾸면: `Current`를 올리고 `Chain`에 그 변환을 더하고 `Assets/Tests/Fixtures/save_v{옛 버전}.json` 픽스처 테스트를 둔다.
    /// </summary>
    public static class SaveMigrations
    {
        /// <summary>지금 세이브 버전. 1 = 원본 개발 11 모양 (M56-6), 2 = 하차장 12 × 6m · 팔레트 8m (원본 M58 · 개발 12, R14) — 1은 새로 시작 (원본 사용자 결정).</summary>
        public const int Current = 2;

        /// <summary>출시 전 마지막 개발 버전 (원본 `GameSave.Version` 12, M58). 출시 버전 2와 같은 모양이라 숫자만 바꾼다. 개발 11(= 출시 1 모양)은 새로 시작.</summary>
        public const int PreRelease = 12;

        /// <summary>
        /// 개발 버전 4 ~ 11 (원본은 버전이 다르면 새로 시작) — 앱보다 새 버전이 아니라 너무 옛것으로 친다.
        /// shortcut: 출시 버전이 4에 닿으면 개발 번호와 겹친다 — 그 전에 개발 버전 처리(`DevFirst` · `PreRelease` 변환)를 지운다 (테스트 `Current_IsBelowDevVersions`가 막음).
        /// </summary>
        public const int DevFirst = 4;

        static readonly ISaveMigration[] Chain =
        {
            new Renumber(PreRelease, Current), // 개발 12 → 2 (같은 모양). 1 → 2 변환은 없음 = 새로 시작
        };

        public static IReadOnlyList<ISaveMigration> Steps => Chain;

        /// <summary>json을 current 버전으로. result = 변환된 JSON(그대로면 원본), from = 파일의 버전. 깨진 JSON은 예외.</summary>
        public static SaveVersionCheck Migrate(string json, out string result, out int from)
        {
            var check = Migrate(json, Chain, Current, out result, out from);
            return check == SaveVersionCheck.Future && from >= DevFirst && from < PreRelease ? SaveVersionCheck.TooOld : check;
        }

        public static SaveVersionCheck Migrate(string json, IReadOnlyList<ISaveMigration> chain, int current, out string result, out int from)
        {
            result = json;
            var root = JObject.Parse(json);
            var version = (root["user"] as JObject)?.Value<int?>("version") ?? 0;
            from = version;
            if (version == current) return SaveVersionCheck.Current;
            for (var guard = 0; version != current; guard++)
            {
                var step = Find(chain, version);
                if (step == null || guard > chain.Count) return version > current && step == null ? SaveVersionCheck.Future : SaveVersionCheck.TooOld;
                step.Apply(root);
                version = step.To;
                if (root["user"] is JObject user) user["version"] = version;
            }
            result = root.ToString(Formatting.None);
            return SaveVersionCheck.Migrated;
        }

        static ISaveMigration Find(IReadOnlyList<ISaveMigration> chain, int from)
        {
            foreach (var step in chain)
            {
                if (step.From == from) return step;
            }
            return null;
        }

        /// <summary>모양은 그대로, 버전 숫자만.</summary>
        sealed class Renumber : ISaveMigration
        {
            public Renumber(int from, int to) { From = from; To = to; }
            public int From { get; }
            public int To { get; }
            public void Apply(JObject save) { }
        }
    }
}
