using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using APC.Data;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace APC.Server
{
    /// <summary>
    /// 서버 세이브 컬럼 규칙 — 뒤끝 `Save` 테이블과 Firebase `users/{uid}` 문서가 같은 컬럼을 쓴다 (2026-12-15 최종 스키마).
    /// 행 하나 = 유저 하나: `user_{칼럼}` · `region_{칼럼}`은 DTO 필드에서 자동으로(스키마 CSV에 칼럼을 더하면 여기도 늘어남), `staff` · `modules`는 표 전체를 JSON 글자 하나로.
    /// int · enum은 int 컬럼(콘솔에서 바로 고침), 글자는 그대로, 나머지(bool · float · 목록)는 JSON 글자.
    /// 스키마 전(세이브 버전 6까지) 컬럼은 읽지 않는다 — 행에 남아 있어도 무시.
    /// shortcut: 지역이 하나라 region은 컬럼, 지역이 늘면 `regions` 목록으로 바꾼다.
    /// </summary>
    public static class SaveColumns
    {
        enum Kind { Json, Int, Text } // Json = JSON 조각을 글자로 · Int = 숫자 · Text = JSON 문자열 값 그대로

        static readonly string VersionColumn = "user_" + nameof(UserDto.version);

        /// <summary>컬럼 ← 세이브 JSON 위치 (표, 표 안 칼럼 — null이면 표 통째로).</summary>
        static readonly List<(string column, string table, string field, Kind kind)> Map = BuildMap();

        static List<(string, string, string, Kind)> BuildMap()
        {
            var map = new List<(string, string, string, Kind)>();
            Add("user", typeof(UserDto));
            Add("region", typeof(RegionDto));
            map.Add(("staff", "staff", null, Kind.Json));
            map.Add(("modules", "modules", null, Kind.Json));
            return map;

            void Add(string table, Type dto)
            {
                foreach (var field in dto.GetFields())
                    map.Add(($"{table}_{field.Name}", table, field.Name, field.FieldType == typeof(int) || field.FieldType.IsEnum ? Kind.Int : field.FieldType == typeof(string) ? Kind.Text : Kind.Json));
            }
        }

        /// <summary>읽을 컬럼 이름 전부.</summary>
        public static IEnumerable<string> AllColumns
        {
            get { foreach (var m in Map) yield return m.column; }
        }

        /// <summary>
        /// 서버 행(컬럼 → 값. 숫자는 int · long · 숫자 글자 아무거나)을 세이브 JSON 한 덩어리로 합친다.
        /// written에는 서버에 있는 값을 쓸 때와 같은 꼴(int · string)로 채운다 (바뀐 것만 보내려고).
        /// 버전 컬럼이 없으면(스키마 전 행) null = 세이브 없음. 값이 깨져 있으면 예외.
        /// </summary>
        public static string Merge(IReadOnlyDictionary<string, object> row, Dictionary<string, object> written)
        {
            written.Clear();
            if (!row.TryGetValue(VersionColumn, out var version) || version == null || version.ToString().Length == 0) return null;

            var root = new JObject();
            foreach (var m in Map)
            {
                if (!row.TryGetValue(m.column, out var raw) || raw == null) continue;
                JToken token = m.kind switch
                {
                    Kind.Json => JToken.Parse(raw.ToString()),
                    Kind.Int => ToInt(raw),
                    _ => raw.ToString(),
                };
                written[m.column] = m.kind == Kind.Int ? (int)token : (object)raw.ToString();
                if (m.field == null) root[m.table] = token;
                else ((JObject)(root[m.table] ??= new JObject()))[m.field] = token;
            }
            return root.ToString(Formatting.None);
        }

        /// <summary>세이브 JSON → 컬럼 값 (int 또는 string). JSON이 깨져 있으면 예외.</summary>
        public static Dictionary<string, object> Split(string json)
        {
            var root = JObject.Parse(json);
            var values = new Dictionary<string, object>();
            foreach (var m in Map)
            {
                var token = m.field == null ? root[m.table] : root[m.table]?[m.field];
                if (token == null || token.Type == JTokenType.Null) continue;
                values[m.column] = m.kind switch
                {
                    Kind.Json => (object)token.ToString(Formatting.None),
                    Kind.Int => token.Value<int>(),
                    _ => token.Value<string>(),
                };
            }
            return values;
        }

        /// <summary>values 중 written과 다른 것만 (rowExists가 false면 전부 — 새 행).</summary>
        public static Dictionary<string, object> Changed(Dictionary<string, object> values, Dictionary<string, object> written, bool rowExists)
        {
            var sent = new Dictionary<string, object>();
            foreach (var (column, value) in values)
            {
                object old = null;
                if (rowExists && written.TryGetValue(column, out old) && Equals(old, value)) continue;
                sent[column] = value;
                if (old is string before && value is string after) LogFirstDiff(column, before, after);
            }
            return sent;
        }

        /// <summary>글자 컬럼이 왜 "바뀜"인지 — 처음 다른 위치 앞뒤를 찍는다 (2026-12-10, objects가 접속마다 다시 가는 원인 찾기).</summary>
        static void LogFirstDiff(string column, string before, string after)
        {
            var i = 0;
            var n = Math.Min(before.Length, after.Length);
            while (i < n && before[i] == after[i]) i++;
            var from = Math.Max(0, i - 40);
            string Cut(string s) => s.Substring(from, Math.Min(s.Length, i + 40) - from);
            GameLog.Info($"[Server] {column} 바뀜 @{i} (길이 {before.Length}→{after.Length})\n  서버 …{Cut(before)}…\n  지금 …{Cut(after)}…");
        }

        /// <summary>보낸 컬럼 · 바이트 로그. 바이트 = 값을 JSON으로 쓴 UTF-8 크기 (문자열은 따옴표 · 이스케이프 포함). 전체 = {"컬럼":값,...} 본문 크기 (HTTP 헤더 빼고).</summary>
        public static void LogSent(string kind, Dictionary<string, object> sent, string fullJson)
        {
            var total = Encoding.UTF8.GetByteCount(JsonConvert.SerializeObject(sent));
            var sb = new StringBuilder($"[Server] 세이브 {kind} — 컬럼 {sent.Count}개 · {total:N0}B (세이브 전체 {Encoding.UTF8.GetByteCount(fullJson):N0}B) :");
            foreach (var (column, value) in sent)
                sb.Append(' ').Append(column).Append(' ').Append(Encoding.UTF8.GetByteCount(JsonConvert.SerializeObject(value)).ToString("N0")).Append('B');
            GameLog.Info(sb.ToString());
        }

        static int ToInt(object value) => Convert.ToInt32(value is string s ? int.Parse(s, CultureInfo.InvariantCulture) : value, CultureInfo.InvariantCulture);
    }
}
