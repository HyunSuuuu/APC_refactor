using MyCSVSystem;
using UnityEngine;

namespace APC.Data
{
    /// <summary>
    /// 알바 메시지 표 (M50-16, 알바 기획서 v1.7 12.9 [Alba_Message]). 행은 CSV 패키지가 `Assets/Data/Tables/AlbaMessage.csv`에서 채운다.
    /// `Get(key, 인자…)` = `string.Format`. 키가 없으면 키를 그대로 돌려줌(빠진 글이 화면에 드러나게).
    /// </summary>
    [CreateAssetMenu(menuName = "APC/Data/Alba Message Table", fileName = "AlbaMessageTable")]
    public sealed class AlbaMessageTable : CsvTableAsset<AlbaMessageRow>
    {
        protected override string KeyOf(AlbaMessageRow row) => row.key;

        public string Get(string key, params object[] args)
        {
            if (!TryGet(key, out var row) || string.IsNullOrEmpty(row.text)) return key;
            return args == null || args.Length == 0 ? row.text : string.Format(row.text, args);
        }
    }
}
