using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using APC.Data;
using MyCSVSystem;
using UnityEditor;
using UnityEngine;

namespace APC.EditorTools
{
    /// <summary>
    /// 밸런스 CSV ↔ SO 양방향 맞추기 (2026-12-15): `Assets/Data/Balance/{Economy · Level · Upgrade · Price}.csv`.
    /// 게임은 지금처럼 SO만 읽는다. CSV를 저장하면 → SO, SO를 저장(Ctrl+S)하면 → CSV. 같이 바뀌면 CSV가 이긴다. 값이 같으면 아무 파일도 쓰지 않아 서로 되부르지 않는다.
    /// CSV에 잘못된 값이 하나라도 있으면 그 표는 SO에 넣지 않고 콘솔 에러만 낸다 (그동안 SO → CSV도 막아 고치던 CSV를 덮지 않음).
    /// CSV로 줄을 더하고 뺄 수 있는 것은 Upgrade 단계(트럭 단계 · 싣는 수 빼고)뿐 — 모듈 · 오브젝트 · 레벨은 프리팹 · 부지가 필요해 SO에서 더하면 CSV에 생긴다.
    /// `#` 열은 설명(SO → CSV 때 다시 씀)이라 고쳐도 게임에 안 들어간다.
    /// </summary>
    sealed class BalanceSync : AssetPostprocessor
    {
        const string Folder = "Assets/Data/Balance/";
        const string PendingCsv = "APC.BalanceSync.Csv", PendingSo = "APC.BalanceSync.So"; // SessionState — 컴파일로 다시 불러와도 남게

        const string Economy = "Assets/Data/EconomyConfig.asset", Player = "Assets/Data/PlayerConfig.asset", Staff = "Assets/Data/StaffRules.asset",
            Logistics = "Assets/Data/LogisticsConfig.asset", Golden = "Assets/Data/GoldenTruckConfig.asset", Site = "Assets/Data/SiteLayout.asset",
            Levels = "Assets/Data/LevelTable.asset", Objects = "Assets/Data/ObjectCatalog.asset", Companies = "Assets/Data/Companies/";

        /// <summary>표 한 줄: A열 id + 값 칸(SO 칸, null = 빈칸) + 설명 칸.</summary>
        sealed class Line
        {
            public string Id;
            public SerializedProperty[] Values;
            public string[] Notes;
        }

        sealed class Table
        {
            public string Name;
            public string[] Values, Types, Korean, Notes; // 값 열 이름 · 타입 · 한글, 설명 열 이름. Korean[0] = A열
            public string IdColumn = "id";
            public Func<Assets, List<Line>> Build;
            public string Path => Folder + Name + ".csv";
        }

        /// <summary>한 번의 맞추기에 쓰는 SO들. RowCount = CSV가 원하는 줄 수 (null이면 배열 길이를 안 바꿈).</summary>
        sealed class Assets
        {
            readonly Dictionary<string, SerializedObject> opened = new();
            public Func<string, int> RowCount;

            public SerializedProperty Find(string path, string property) => Open(path).FindProperty(property) ?? throw new InvalidOperationException($"{path}에 {property} 칸이 없음");

            SerializedObject Open(string path)
            {
                if (opened.TryGetValue(path, out var so)) return so;
                var asset = AssetDatabase.LoadMainAssetAtPath(path);
                if (asset == null) throw new InvalidOperationException($"{path}가 없음");
                return opened[path] = new SerializedObject(asset);
            }

            public bool Changed => opened.Values.Any(so => so.hasModifiedProperties);

            public void Save()
            {
                foreach (var so in opened.Values)
                {
                    if (!so.ApplyModifiedPropertiesWithoutUndo()) continue;
                    EditorUtility.SetDirty(so.targetObject);
                    AssetDatabase.SaveAssetIfDirty(so.targetObject);
                }
            }
        }

        static readonly (string key, string asset, string field, string note)[] EconomyKeys =
        {
            ("startingCash", Economy, "startingCash", "시작 돈 (₩)"),
            ("utilityIntervalDays", Economy, "utilityIntervalDays", "공과금 내는 간격 (일)"),
            ("landTaxPerCell", Economy, "landTaxPerCell", "토지세 = 열린 부지 칸 1개당 (₩)"),
            ("electricityPerBeltTile", Economy, "electricityPerBeltTile", "전기세 = 벨트 칸 1개당 (₩)"),
            ("waterPerStaff", Economy, "waterPerStaff", "수도세 = 알바 1명당 (₩)"),
            ("arrearsInterest", Economy, "arrearsInterest", "밀린 공과금 하루 이자 (0.015 = 1.5%)"),
            ("bankruptMisses", Economy, "bankruptMisses", "공과금을 이만큼 못 내면 파산 (번)"),
            ("piggyFullMin", Economy, "piggyFullMin", "저금통 가득 기준 최소값 (₩)"),
            ("piggyFullRatio", Economy, "piggyFullRatio", "저금통 가득 기준 = 어제 순수익 × 이 값"),
            ("cashPerBundle", Economy, "cashPerBundle", "지폐 다발 1개 금액 (₩)"),
            ("goldenTruckChance", Golden, "chance", "황금 트럭 확률 (0.0005 = 0.05%)"),
            ("goldenValueMultiplier", Golden, "valueMultiplier", "금 1덩이 = 지폐 다발 × 이 값"),
            ("offlineMaxHours", Economy, "offlineMaxHours", "오프라인 수익 최대 시간"),
            ("offlineMinSeconds", Economy, "offlineMinSeconds", "이보다 짧게 꺼 두면 오프라인 수익 없음 (초)"),
            ("playerCarry", Player, "maxCarry", "사장 힘 기본값 = 강화 전 드는 상자 수"),
            ("playerMoveSpeed", Player, "moveSpeed", "사장 이동속도 기본값 = 강화 전 (m/s)"),
            ("staffStatMin", Staff, "statMin", "알바 능력치 최소 (1 ~ 5)"),
            ("staffStatMax", Staff, "statMax", "알바 능력치 최대 (1 ~ 5)"),
            ("staffMoveSpeedMin", Staff, "baseMoveSpeed", "알바 이동속도 최소 (m/s)"),
            ("staffMoveSpeedMax", Staff, "maxMoveSpeed", "알바 이동속도 최대 (m/s)"),
            ("staffStressMin", Staff, "stressMaxMin", "알바 스트레스 게이지 최소"),
            ("staffStressMax", Staff, "stressMaxMax", "알바 스트레스 게이지 최대"),
            ("staffAccuracyMin", Staff, "accuracyMin", "알바 정확도 최소"),
            ("forkliftCarryMultiplier", Staff, "forkliftCarryMultiplier", "지게차 적재 수 = 알바 힘 적재 수 × 이 값"),
            ("wagePerStat", Staff, "wagePerStat", "일급 = 능력치 합 × 이 값 (₩)"),
            ("hireCostPerStat", Staff, "hireCostPerStat", "고용금 = 능력치 합 × 이 값 (₩)"),
            ("postCostFirst", Staff, "manualRefreshCost", "하루 두 번째 공고 비용 (₩, 첫 공고 무료)"),
            ("postCostStep", Staff, "manualRefreshCostStep", "공고마다 오르는 비용 (₩)"),
            ("unpaidRunawayChance", Staff, "unpaidRunawayChance", "일급 1일 밀린 알바가 출근 때 도망갈 확률"),
            ("unpaidRunawayDays", Staff, "unpaidRunawayDays", "일급이 이만큼 밀리면 반드시 도망 (일)"),
            ("restStageBonus", Economy, "restStageBonus", "휴게 물건 단계마다 회복 +비율"),
            ("forkliftCost", Economy, "forkliftCost", "지게차 1대 값 (₩)"),
            ("loadTruckPrice", Player, "outboundTruckPrice", "상차 트럭 기본 값 (₩, 첫 1대 무료 뒤 n번째 = 값 × 비율^(n−1))"),
            ("loadTruckRate", Player, "outboundTruckRate", "상차 트럭 살수록 오르는 비율"),
            ("unloadTruckPrice", Logistics, "inboundTruckPrice", "하차 트럭 기본 값 (₩, 첫 1대 무료 뒤 n번째 = 값 × 비율^(n−1))"),
            ("unloadTruckRate", Logistics, "inboundTruckRate", "하차 트럭 살수록 오르는 비율"),
            ("unloadTrucksPerDock", Logistics, "inboundTrucksPerDock", "하차장 1곳에 하차 트럭 최대 (대)"),
            ("beltCostPerMeter", Logistics, "beltCostPerMeter", "벨트 1m당 설치비 (₩)"),
            ("beltGateCost", Logistics, "beltGateCost", "게이트 설치비 (₩)"),
            ("beltJunctionCost", Logistics, "beltJunctionCost", "합류 · 분리 지점 설치비 (₩)"),
            ("beltRefundRate", Logistics, "beltRefundRate", "벨트 철거 환불 비율"),
        };

        static readonly Table[] Tables =
        {
            new()
            {
                Name = "Economy", IdColumn = "key", Values = new[] { "value" }, Types = new[] { "float" }, Korean = new[] { "키", "값" }, Notes = new[] { "#설명" },
                Build = a => EconomyKeys.Select(k => new Line { Id = k.key, Values = new[] { a.Find(k.asset, k.field) }, Notes = new[] { k.note } }).ToList(),
            },
            new()
            {
                Name = "Level", IdColumn = "level", Values = new[] { "width", "height", "earnedRequired", "cost", "unlockNote" }, Types = new[] { "int", "int", "int", "int", "string" },
                Korean = new[] { "레벨 (= 장)", "부지 열 수", "부지 행 수", "필요 누적 번 돈 (₩)", "확장 비용 (₩)", "해금 메모 (레벨업 배너)" }, Notes = Array.Empty<string>(),
                Build = BuildLevel,
            },
            new()
            {
                Name = "Upgrade", Values = new[] { "value", "unlockLevel", "cost" }, Types = new[] { "float", "int", "int" },
                Korean = new[] { "종류 + 단계", "효과 값", "해금 레벨", "비용 (₩)" }, Notes = new[] { "#설명" }, Build = BuildUpgrade,
            },
            new()
            {
                Name = "Price", Values = new[] { "price", "unlockLevel", "priceRate" }, Types = new[] { "int", "int", "float" },
                Korean = new[] { "ID", "가격 (₩, 상자 = 1개당 수입, 오브젝트 = 첫 개)", "해금 레벨", "살수록 오르는 비율 (n번째 = 가격 × 비율^(n−1))" }, Notes = new[] { "#종류", "#이름" }, Build = BuildPrice,
            },
        };

        static List<Line> BuildLevel(Assets a)
        {
            var stages = a.Find(Site, "stages");
            var notes = a.Find(Levels, "rows");
            if (stages.arraySize != notes.arraySize) throw new InvalidOperationException($"SiteLayout 장 {stages.arraySize}개와 LevelTable 레벨 {notes.arraySize}개 수가 다름");
            var lines = new List<Line>();
            for (var i = 0; i < stages.arraySize; i++)
            {
                var stage = stages.GetArrayElementAtIndex(i);
                lines.Add(new Line
                {
                    Id = (i + 1).ToString(),
                    Values = new[] { stage.FindPropertyRelative("size.x"), stage.FindPropertyRelative("size.y"), stage.FindPropertyRelative("earnedRequired"), stage.FindPropertyRelative("cost"), notes.GetArrayElementAtIndex(i).FindPropertyRelative("unlockNote") },
                    Notes = Array.Empty<string>(),
                });
            }
            return lines;
        }

        static List<Line> BuildUpgrade(Assets a)
        {
            var lines = new List<Line>();
            Steps("carry", Player, "carrySteps", 1, "힘 = 손으로 드는 상자 수");
            Steps("speed", Player, "speedSteps", 1, "이동속도 (m/s)");
            Steps("truckStage", Player, "truckSteps", 1, "트럭 단계 강화 — 상차 · 하차 따로 사지만 레벨 · 비용은 이 표 (M56-7). 싣는 수는 truckLoad 줄", fixedLength: true);
            foreach (var path in CompanyPaths()) // 색마다 다름 — truckLoad + 회사 ID + 단계
                Steps("truckLoad" + a.Find(path, "id").stringValue, path, "outboundCapacity", 1, $"상차 트럭 싣는 수 ({a.Find(path, "displayName").stringValue})", fixedLength: true);
            Steps("truckMax", Player, "outboundTruckMax", 1, "레벨마다 상차 트럭 최대 (대, 비용 칸) — 번호 = 레벨");
            Steps("truckPerDock", Player, "outboundTrucksPerDock", 1, "레벨마다 상차장 1곳에 들어오는 최대 (대, 비용 칸) — 번호 = 레벨");
            Steps("shelfStage", Economy, "shelfStageCosts", 2, "선반 단계 강화");
            Steps("restStage", Economy, "restStageCosts", 2, "휴게 물건 · 쓰레기통 단계 강화");
            return lines;

            void Steps(string kind, string asset, string field, int first, string note, bool fixedLength = false)
            {
                var array = a.Find(asset, field);
                if (a.RowCount != null && !fixedLength)
                {
                    var old = array.arraySize;
                    var want = a.RowCount(kind);
                    if (want > 0 && want != old) array.arraySize = want; // 0줄 = 실수로 지움 → 아래 '줄이 없음' 오류
                    for (var i = old; i < array.arraySize; i++)
                        if (array.GetArrayElementAtIndex(i).FindPropertyRelative("name") is { } name) name.stringValue = $"{i + 1}단계";
                }
                for (var i = 0; i < array.arraySize; i++)
                {
                    var step = array.GetArrayElementAtIndex(i);
                    var plain = step.propertyType == SerializedPropertyType.Integer; // int[] = 비용만
                    lines.Add(new Line
                    {
                        Id = kind + (i + first),
                        Values = field == "outboundCapacity" ? new[] { step, null, null }
                            : plain ? new[] { null, null, step }
                            : new[] { field == "truckSteps" ? null : step.FindPropertyRelative("value"), step.FindPropertyRelative("unlockLevel"), step.FindPropertyRelative("cost") }, // truckSteps의 value는 게임이 안 읽음
                        Notes = new[] { note },
                    });
                }
            }
        }

        static List<Line> BuildPrice(Assets a)
        {
            var lines = new List<Line>();
            foreach (var path in CompanyPaths())
                lines.Add(new Line { Id = "Box" + a.Find(path, "id").stringValue, Values = new[] { a.Find(path, "contractUnitPrice"), a.Find(path, "unlockLevel"), null }, Notes = new[] { "상자", a.Find(path, "displayName").stringValue + " 상자" } });
            foreach (var m in Elements(a.Find(Site, "modules")))
            {
                var id = m.FindPropertyRelative("id").stringValue;
                if (id.StartsWith("Empty_", StringComparison.Ordinal)) continue; // 빈 땅 — 사는 것이 아님
                lines.Add(new Line { Id = id, Values = new[] { m.FindPropertyRelative("cost"), m.FindPropertyRelative("unlockLevel"), null }, Notes = new[] { "모듈", m.FindPropertyRelative("content").stringValue } });
            }
            foreach (var o in Elements(a.Find(Objects, "objects")))
                lines.Add(new Line { Id = o.FindPropertyRelative("id").stringValue, Values = new[] { o.FindPropertyRelative("price"), o.FindPropertyRelative("unlockLevel"), o.FindPropertyRelative("priceRate") }, Notes = new[] { "오브젝트", o.FindPropertyRelative("displayName").stringValue } });
            return lines;
        }

        static IEnumerable<string> CompanyPaths()
            => AssetDatabase.FindAssets("t:" + nameof(CompanyDefinition), new[] { Companies.TrimEnd('/') }).Select(AssetDatabase.GUIDToAssetPath).OrderBy(p => p, StringComparer.Ordinal);

        static IEnumerable<SerializedProperty> Elements(SerializedProperty array)
        {
            for (var i = 0; i < array.arraySize; i++) yield return array.GetArrayElementAtIndex(i);
        }

        // ── 언제 맞추나 ──

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            var csv = imported.Where(p => Tables.Any(t => t.Path == p)).ToArray();
            var so = imported.Any(p => p is Economy or Player or Staff or Logistics or Golden or Site or Levels or Objects || p.StartsWith(Companies));
            if (csv.Length == 0 && !so) return;
            if (csv.Length > 0) SessionState.SetString(PendingCsv, SessionState.GetString(PendingCsv, "") + "|" + string.Join("|", csv));
            if (so) SessionState.SetBool(PendingSo, true);
            Schedule();
        }

        [InitializeOnLoadMethod]
        static void Schedule()
        {
            EditorApplication.update -= Flush;
            EditorApplication.update += Flush;
        }

        static void Flush()
        {
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return; // 가져오는 도중엔 에셋을 저장하지 않는다
            EditorApplication.update -= Flush;
            var csv = SessionState.GetString(PendingCsv, "").Split('|');
            var so = SessionState.GetBool(PendingSo, false);
            SessionState.EraseString(PendingCsv);
            SessionState.EraseBool(PendingSo);
            foreach (var table in Tables)
            {
                if (csv.Contains(table.Path)) CsvToSo(table);
                else if (so) SoToCsv(table);
            }
        }

        // ── 맞추기 ──

        static void CsvToSo(Table table)
        {
            var assets = new Assets();
            var errors = new List<string>();
            var rowErrors = new List<string>();
            Read(table, assets, errors, rowErrors);
            errors.AddRange(rowErrors);
            if (errors.Count > 0) { Report(table, errors, "SO에 넣지 않음"); return; }
            if (!assets.Changed) return;
            assets.Save();
            Debug.Log($"[밸런스] {table.Name}.csv → SO");
        }

        static void SoToCsv(Table table)
        {
            if (File.Exists(table.Path))
            {
                var now = new Assets();
                var errors = new List<string>();
                var rowErrors = new List<string>(); // SO에서 줄이 늘거나 준 것 — CSV를 다시 쓰면 풀린다
                Read(table, now, errors, rowErrors);
                if (errors.Count > 0) { Report(table, errors, "SO가 바뀌었지만 CSV에 쓰지 않음 — CSV부터 고칠 것"); return; }
                if (rowErrors.Count == 0 && !now.Changed) return;
            }
            Directory.CreateDirectory(Folder);
            File.WriteAllText(table.Path, ToCsv(table), new UTF8Encoding(true)); // BOM — 엑셀이 한글을 읽게
            AssetDatabase.ImportAsset(table.Path);
            Debug.Log($"[밸런스] SO → {table.Name}.csv");
        }

        static void Report(Table table, List<string> errors, string result) => Debug.LogError($"[밸런스] {table.Path} 오류 {errors.Count}개 — {result}\n- " + string.Join("\n- ", errors));

        /// <summary>CSV 값을 SO 칸(메모리)에 넣어 본다. 저장은 부르는 쪽이. errors = 값 · 형식 오류, rowErrors = SO와 줄이 안 맞음.</summary>
        static void Read(Table table, Assets assets, List<string> errors, List<string> rowErrors)
        {
            string text;
            try { text = new UTF8Encoding(false, true).GetString(File.ReadAllBytes(table.Path)); }
            catch (DecoderFallbackException) { errors.Add("UTF-8이 아님 — 엑셀에서 'CSV UTF-8(쉼표로 분리)'로 저장할 것"); return; }
            var rows = CSVParser.ParseCSV(text, errors);
            if (errors.Count > 0) return;
            if (rows.Count < 2) { errors.Add("1행(이름) · 2행(타입)이 없음"); return; }

            var header = rows[0].Select(h => h.Trim()).ToList();
            var columns = table.Values.Select(v => header.IndexOf(v)).ToArray();
            for (var c = 0; c < columns.Length; c++) if (columns[c] < 0) errors.Add($"'{table.Values[c]}' 열이 없음");
            if (header[0] != table.IdColumn) errors.Add($"A열은 '{table.IdColumn}'이어야 함");
            if (errors.Count > 0) return;

            var cells = new Dictionary<string, List<string>>();
            foreach (var row in rows.Skip(2))
            {
                var id = row[0].Trim();
                if (id.StartsWith("#") || row.All(string.IsNullOrWhiteSpace)) continue;
                if (!cells.TryAdd(id, row)) errors.Add($"'{id}' 줄이 두 번 나옴");
            }

            assets.RowCount = kind => cells.Keys.Count(id => SiteLayout.IsKind(id, kind));
            var lines = table.Build(assets);
            foreach (var line in lines)
            {
                if (!cells.Remove(line.Id, out var row)) { rowErrors.Add($"'{line.Id}' 줄이 없음"); continue; }
                for (var c = 0; c < columns.Length; c++)
                {
                    if (line.Values[c] == null) continue;
                    var error = Set(line.Values[c], columns[c] < row.Count ? row[columns[c]] : "");
                    if (error != null) errors.Add($"'{line.Id}' {table.Values[c]}: {error}");
                }
            }
            foreach (var id in cells.Keys) rowErrors.Add($"'{id}'는 SO에 없는 줄");
        }

        /// <summary>칸 하나를 넣는다. 잘못된 값이면 이유.</summary>
        static string Set(SerializedProperty property, string raw)
        {
            if (property.propertyType == SerializedPropertyType.String)
            {
                if (property.stringValue != raw) property.stringValue = raw;
                return null;
            }
            raw = raw.Trim();
            var isInt = property.propertyType == SerializedPropertyType.Integer;
            if (!float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) || float.IsNaN(number) || float.IsInfinity(number)) return $"'{raw}'은(는) 숫자가 아님";
            var whole = 0;
            if (isInt && !int.TryParse(raw, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out whole)) return $"'{raw}'은(는) 정수가 아님";
            var (min, max) = Limits(property);
            if (number < min || number > max) return $"{raw}은(는) 범위 밖 ({min} ~ {(max == float.MaxValue ? "" : max.ToString(CultureInfo.InvariantCulture))})";
            if (isInt) { if (property.intValue != whole) property.intValue = whole; }
            else if (property.floatValue != number) property.floatValue = number;
            return null;
        }

        /// <summary>인스펙터와 같은 범위 — 필드의 [Min] · [Range]. 없으면 0 이상.</summary>
        static (float min, float max) Limits(SerializedProperty property)
        {
            var type = property.serializedObject.targetObject.GetType();
            FieldInfo field = null;
            foreach (var part in property.propertyPath.Replace(".Array.data[", "[").Split('.'))
            {
                field = type.GetField(part.Split('[')[0], BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (field == null) break;
                type = field.FieldType.IsArray ? field.FieldType.GetElementType() : field.FieldType.IsGenericType ? field.FieldType.GetGenericArguments()[0] : field.FieldType;
            }
            if (field?.GetCustomAttribute<RangeAttribute>() is { } range) return (range.min, range.max);
            return (field?.GetCustomAttribute<MinAttribute>()?.min ?? 0f, float.MaxValue);
        }

        static string ToCsv(Table table)
        {
            var sb = new StringBuilder();
            Row(new[] { table.IdColumn }.Concat(table.Values).Concat(table.Notes));
            Row(new[] { "string" }.Concat(table.Types).Concat(table.Notes.Select(_ => "string")));
            Row(table.Korean.Select((k, i) => i == 0 ? "#" + k : k).Concat(table.Notes.Select(n => n.TrimStart('#'))));
            foreach (var line in table.Build(new Assets())) Row(new[] { line.Id }.Concat(line.Values.Select(Text)).Concat(line.Notes));
            return sb.ToString();

            void Row(IEnumerable<string> cells) => sb.Append(string.Join(",", cells.Select(Quote))).Append("\r\n");
            static string Quote(string s) => s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) >= 0 ? "\"" + s.Replace("\"", "\"\"") + "\"" : s;
            static string Text(SerializedProperty p) => p == null ? "" : p.propertyType switch
            {
                SerializedPropertyType.Integer => p.intValue.ToString(CultureInfo.InvariantCulture),
                SerializedPropertyType.Float => p.floatValue.ToString(CultureInfo.InvariantCulture),
                _ => p.stringValue,
            };
        }

        /// <summary>네 표가 SO와 같은지 · 잘못된 값을 막는지 본다. 파일은 안 바꾼다.</summary>
        [MenuItem("APC/Data/밸런스 CSV 자가 점검")]
        static void SelfCheck()
        {
            var ok = true;
            foreach (var table in Tables)
            {
                var assets = new Assets();
                var errors = new List<string>();
                if (File.Exists(table.Path)) Read(table, assets, errors, errors);
                else errors.Add("파일이 없음 — SO를 저장하면 생김");
                if (errors.Count == 0 && assets.Changed) errors.Add("SO와 값이 다름 — CSV나 SO를 다시 저장할 것");
                if (errors.Count == 0) continue;
                ok = false;
                Report(table, errors, "점검");
            }
            var probe = new Assets();
            ok &= Check(Set(probe.Find(Economy, "utilityIntervalDays"), "0") != null, "[Min(1)] 아래 값을 막아야 함");
            ok &= Check(Set(probe.Find(Economy, "startingCash"), "1.5") != null, "정수 칸에 소수를 막아야 함");
            ok &= Check(Set(probe.Find(Golden, "chance"), "2") != null, "[Range] 밖을 막아야 함");
            ok &= Check(Set(probe.Find(Economy, "arrearsInterest"), "0.02") == null && probe.Changed, "맞는 값은 들어가야 함");
            if (ok) Debug.Log("[밸런스] 자가 점검 통과 — 표 4개가 SO와 같음 · 잘못된 값 거부");

            static bool Check(bool pass, string message)
            {
                if (!pass) Debug.LogError("[밸런스] 자가 점검 실패 — " + message);
                return pass;
            }
        }
    }
}
