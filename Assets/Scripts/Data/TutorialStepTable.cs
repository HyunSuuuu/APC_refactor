using System.Collections.Generic;
using MyCSVSystem;
using UnityEngine;

namespace APC.Data
{
    /// <summary>
    /// 튜토리얼 · 열림 안내 단계 표 (R7, `Assets/Data/Tables/TutorialStep.csv`). 한 줄 = 한 단계(글 · 탭 잠금 · 화살표 대상 · 끝 조건), 같은 `guide`끼리 파일 순서대로.
    /// 단계를 돌리는 코드(`TutorialGuide`)는 종류(`TutorialTarget` · `TutorialDone`)만 안다 — 순서 · 글을 바꾸려면 CSV만 고친다.
    /// </summary>
    [CreateAssetMenu(menuName = "APC/Data/Tutorial Step Table", fileName = "TutorialStepTable")]
    public sealed class TutorialStepTable : CsvTableAsset<TutorialStepRow>
    {
        [System.NonSerialized] Dictionary<string, List<TutorialStepRow>> byGuide;

        protected override string KeyOf(TutorialStepRow row) => row.id;

        /// <summary>그 안내의 단계 (brief = 해 본 뒤의 짧은 단계). 없으면 빈 목록.</summary>
        public IReadOnlyList<TutorialStepRow> Steps(string guide, bool brief)
        {
            if (byGuide == null)
            {
                byGuide = new Dictionary<string, List<TutorialStepRow>>();
                foreach (var row in Rows)
                {
                    var key = Key(row.guide, row.brief);
                    if (!byGuide.TryGetValue(key, out var list)) byGuide[key] = list = new List<TutorialStepRow>();
                    list.Add(row);
                }
            }
            return byGuide.TryGetValue(Key(guide, brief), out var found) ? found : (IReadOnlyList<TutorialStepRow>)System.Array.Empty<TutorialStepRow>();
        }

        static string Key(string guide, bool brief) => brief ? guide + "/brief" : guide;

        protected override void OnDataChanged()
        {
            base.OnDataChanged();
            byGuide = null;
        }

        protected override void Validate(IReadOnlyList<TutorialStepRow> rows, CsvImportContext context)
        {
            byGuide = null;
            var ids = new HashSet<string>();
            foreach (var row in rows)
            {
                if (string.IsNullOrEmpty(row.id) || !ids.Add(row.id)) context.Error($"TutorialStep: id '{row.id}'가 비었거나 겹침");
                if (string.IsNullOrEmpty(row.guide)) context.Error($"TutorialStep {row.id}: guide가 빔");
                if (row.spot != null && row.spot.Length != 0 && row.spot.Length != 4) context.Error($"TutorialStep {row.id}: spot은 x|y|w|d 4개");
                if ((row.target == TutorialTarget.Glow || row.done == TutorialDone.WalkSpot) && (row.spot == null || row.spot.Length != 4)) context.Error($"TutorialStep {row.id}: Glow · WalkSpot은 spot이 필요");
                if (row.done == TutorialDone.PlacedCount && (row.doneArg == null || row.doneArg.Split('|').Length != 2)) context.Error($"TutorialStep {row.id}: PlacedCount 인자 = 오브젝트|개수");
            }
        }
    }
}
