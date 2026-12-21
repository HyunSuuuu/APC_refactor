using System.Collections.Generic;
using APC.Core;
using APC.Interaction;
using APC.Logistics;
using TMPro;
using UnityEngine;
using static APC.UI.BeltGeometry;

namespace APC.UI
{
    /// <summary>설치 화면 위쪽 안내 한 줄. 미리보기가 띄운 '못 붙는 이유'는 바뀔 때만 고친다 (저장 · 클릭 안내를 매 프레임 덮지 않게).</summary>
    sealed class BeltHint
    {
        readonly TMP_Text label;
        string shownReason;

        public BeltHint(TMP_Text label) => this.label = label;

        public void Show(string text)
        {
            if (label != null) label.text = text;
        }

        public void Reason(string why, string fallback)
        {
            if (why == shownReason) return;
            shownReason = why;
            Show(why ?? fallback);
        }

        public void Forget() => shownReason = null;
    }

    /// <summary>
    /// 그리던 벨트 한 줄 (R6-2, 옛 BeltPlacer 안): Start(하차 팔레트 출구 · 분리 자리) → 고정한 점 → 미리보기 · 연결 구간 → End(분류 테이블 · 합류 자리).
    /// 누르기 · 끌어 그리기(M50-11)가 점을 늘리고, 판정(교차 금지 · 자기 겹침 · 끝 1칸 곧게 · 꺾임 사이 2칸)을 여기서 한다. 막힌 곳 돌아가기는 `BeltRouter`.
    /// </summary>
    sealed class BeltDraft
    {
        public const string StartHint = "하차 팔레트에서 끌어 벨트를 그리세요 · 깔린 벨트에서 끌면 나눔(분리)";
        public const float GrabRadius = 1.5f; // 그리던 끝을 잡는 거리 (m) `임시`
        const float TraceStep = 0.65f; // 끝 칸 가운데에서 이만큼(칸) 벗어나야 다음 칸 — 칸 경계에서 손이 떨려도 톱니가 안 생기게 `임시`
        const int ConnectBackCells = 8; // 존 · 벨트에 곧게 붙으려고 되감아 보는 최대 칸 수 `임시`

        readonly BeltSiteMap map;
        readonly BeltRouter router;
        readonly BeltHint hint;
        readonly Registry<ConveyorBelt> belts;
        readonly Data.GameDatabase database;

        readonly List<Vector3> points = new(); // 확정한 점. 0 = Start 존 중심
        readonly Stack<int> undoCounts = new(); // 끌기(누르기) 한 번마다 그 전 점 수 — 선택 취소가 통째로 되돌린다
        readonly List<Vector3> path = new();   // 지금 보이는 경로 (Start 변에서 시작, 미리보기 · 연결 구간 포함)
        readonly List<Vector3> tail = new();
        readonly List<Vector3> samples = new();

        InteractionZone startZone;
        IBeltStart start;
        InteractionZone hoverZone;  // Start 고르기 전: 누르면 Start가 될 존
        BeltExit? hoverExit;        // Start 고르기 전: 누르면 시작할 하차 팔레트 출구 (M54-4)
        BeltExit? startExit;        // 시작한 출구 — 첫 점이 이미 존 변 (TrimStart 안 함), 앞 곧은 1칸은 지우지 않음
        bool fromExit => startExit != null;
        InteractionZone endZone;    // End가 될 (또는 된) 존
        IBeltEnd end;
        bool pathValid;
        bool done;
        BeltTap? startTap;  // 분리: 깔린 벨트 위에서 시작
        BeltTap? endTap;    // 합류: 깔린 벨트 위에서 끝남
        BeltTap? hoverTap;  // 시작 전: 누르면 분리 시작이 될 자리
        string drawHint;
        int strokeKeep;     // 이번 끌기 전의 점 수 — 끌기가 만든 점은 이 뒤만

        public BeltDraft(BeltSiteMap map, BeltHint hint, Registry<ConveyorBelt> belts, Data.GameDatabase database)
        {
            this.map = map;
            this.hint = hint;
            this.belts = belts;
            this.database = database;
            router = new BeltRouter(this, map, database);
        }

        Data.LogisticsConfig Config => database.Logistics;

        /// <summary>벨트를 끌어 그리는 중 (M50-11) — 아니면 끌기 = 화면 이동. 포인터 입력이 켜고 끈다.</summary>
        public bool Drawing { get; set; }
        /// <summary>마지막 포인터 바닥 위치 (누른 벨트 찾기).</summary>
        public Vector3 LastGround { get; set; }

        public List<Vector3> Points => points;
        public List<Vector3> Path => path;
        public InteractionZone StartZone => startZone;
        public InteractionZone HoverZone => hoverZone;
        public InteractionZone EndZone => endZone;
        public BeltExit? HoverExit => hoverExit;
        public IBeltStart Start => start;
        public IBeltEnd End => end;
        public BeltTap? StartTap => startTap;
        public BeltTap? EndTap => endTap;
        public BeltTap? HoverTap => hoverTap;
        public bool Done => done;
        public bool Started => start != null || startTap != null;
        public bool Ending => end != null || endTap != null;

        public int Cost => path.Count < 2 ? 0 : ConveyorBelt.CostOf(path, Config) + NewJunctions * Config.BeltJunctionCost;

        /// <summary>저장하면 새로 생길 지점 수 (깔린 구간 위에 붙는 끝마다 1, 이미 있는 지점은 0).</summary>
        public int NewJunctions => (startTap is { Junction: null } ? 1 : 0) + (endTap is { Junction: null } ? 1 : 0);

        /// <summary>그리던 것을 모두 지운다 (포인터 상태는 입력이 지움).</summary>
        public void Reset()
        {
            points.Clear();
            undoCounts.Clear();
            path.Clear();
            startZone = hoverZone = endZone = null;
            startTap = endTap = hoverTap = null;
            hoverExit = null;
            startExit = null;
            hint.Forget();
            start = null;
            end = null;
            pathValid = done = false;
            tail.Clear();
            router.Forget();
        }

        /// <summary>[최종 형태]: 그 출구를 누를 자리로 (화살표를 누른 것과 같게).</summary>
        public void Hover(BeltExit exit)
        {
            hoverExit = exit;
            hoverZone = exit.Zone;
        }

        // ── 끌어 그리기 (M50-11) ─────────────────────────────

        /// <summary>누른 채 움직이기 시작: 벨트 시작 자리나 그리던 끝(reach m 안)을 잡았으면 그리기 시작.</summary>
        public bool BeginStroke(Vector3 ground, float reach)
        {
            strokeKeep = 1;
            if (!Started)
            {
                UpdatePreview(ground); // 누른 자리의 하차 팔레트 · 깔린 벨트
                if (hoverZone == null && hoverTap == null) return false;
                Click();
                return Started;
            }
            LastGround = ground;
            if (points.Count == 1 && startZone != null && startZone.Contains(ground)) return true;
            var toTip = points[^1] - ground;
            toTip.y = 0f;
            if (toTip.magnitude > reach) return false;
            if (done) // 이어진 뒤에도 끝을 다시 잡으면 되돌려 끌 수 있다 (2026-12-16 사용자)
            {
                done = false;
                hint.Show(drawHint);
                ShowPoints();
            }
            strokeKeep = points.Count;
            return true;
        }

        /// <summary>끌던 미리보기는 버리고 고정한 점까지만 남긴다 (끌기 끝은 입력이).</summary>
        public void CancelStroke()
        {
            if (Drawing && points.Count > strokeKeep) points.RemoveRange(strokeKeep, points.Count - strokeKeep);
        }

        public void ShowPoints()
        {
            path.Clear();
            path.AddRange(points);
            tail.Clear();
            end = null;
            endZone = null;
            endTap = null;
            pathValid = false;
        }

        // ── 그리기 ───────────────────────────────────────────

        /// <summary>선택 취소: End 확정 → 마지막 끌기(누르기) → … → Start 순으로 하나씩 되돌린다. Start까지 지우면 resetAll.</summary>
        public void Undo(System.Action resetAll)
        {
            if (done)
            {
                done = false;
                hint.Show(drawHint);
            }
            else if (undoCounts.Count > 0)
            {
                var keep = undoCounts.Pop();
                points.RemoveRange(keep, points.Count - keep);
            }
            else if (Started) resetAll();
            if (!Started) hint.Show(StartHint);
            ShowPoints();
        }

        public void Click()
        {
            if (done) return;
            if (!Started)
            {
                if (hoverZone != null && hoverExit is { } exit)
                {
                    startZone = hoverZone;
                    start = BeltSiteMap.AsStart(startZone);
                    startExit = exit;
                    points.Add(exit.Edge); // 출구 = 존 변 (M54-4, 옛: 존 가운데 1m 칸에서 첫 방향으로)
                    points.Add(exit.Edge + exit.Out * (EndStraight + Config.BeltWidth * 0.5f)); // 끝 1칸은 곧게 (M40-9)
                    drawHint = "끝을 잡고 이어 끌어 분류 테이블이나 깔린 벨트(합류) 위에서 떼세요";
                }
                else if (hoverTap != null)
                {
                    startTap = hoverTap; // 분리 (M40-2): 깔린 벨트에서 직각으로 나가 분류 테이블로
                    points.Add(hoverTap.Value.Point);
                    drawHint = "끝을 잡고 이어 끌어 분류 테이블 위에서 떼세요";
                }
                else
                {
                    if (map.BeltAt(LastGround) == null) hint.Show("여기서는 벨트를 시작할 수 없어요");
                    return; // 벨트 위 못 붙는 자리: 이유는 미리보기가 안내
                }
                hoverTap = null;
                hint.Show(drawHint);
                return;
            }
            if (Drawing && points.Count > strokeKeep) undoCounts.Push(strokeKeep);
            if (!pathValid) return;
            if (end != null || endTap != null)
            {
                done = true;
                hint.Show("[저장]을 누르면 설치돼요");
                return;
            }
            if (Drawing) return; // 지나간 칸은 끄는 동안 이미 들어감 (Trace)
            undoCounts.Push(points.Count);
            points.AddRange(tail);
        }

        public void UpdatePreview(Vector3 ground)
        {
            var before = LastGround;
            LastGround = ground;
            if (done) return;
            if (!Started)
            {
                // 하차 팔레트는 출구 화살표에서만 시작 (M54-4) — 팔레트 안을 누르면 안내만
                hoverExit = map.NearestExit(ground);
                hoverZone = hoverExit?.Zone;
                hoverTap = null;
                string why = null;
                if (hoverZone == null && map.ZoneAt(ground, z => BeltSiteMap.AsStart(z) != null) != null) why = "하차 팔레트 둘레의 화살표에서 끌어 시작하세요";
                else if (hoverZone == null && map.TryTap(ground, true, out var tap, out why)) hoverTap = tap;
                hint.Reason(hoverZone == null && hoverTap == null ? why : null, StartHint);
                return;
            }

            ShowPoints();
            if (Drawing)
            {
                Trace(before, ground);
                ShowPoints();
            }

            var target = map.ZoneAt(ground, z => BeltSiteMap.AsEnd(z) != null);
            var candidate = BeltSiteMap.AsEnd(target);
            if (candidate != null && target != startZone && ConveyorBelt.CanTakeBelt(belts, candidate)) // 분류 테이블 1줄 (M28-3) · 분류 작업대 3줄 (M54)
            {
                endZone = target;
                string bent = null;
                if (ConnectBack(() => TryConnect(target, tail, out bent)) || router.TryRoute(ground, target, false, tail))
                {
                    bent = null;
                    ShowTail();
                    end = candidate;
                }
                TrimStart(path);
                hint.Reason(bent, drawHint);
                return;
            }

            // 합류 (M40-2): 하차 팔레트에서 시작한 줄의 끝을 깔린 벨트 위에 — 벨트 → 벨트는 안 됨
            string reason = null;
            var under = map.BeltAt(ground);
            if (Drawing && under != null && under.DistanceTo(ground) > Config.BeltWidth * 0.6f) under = null; // 끌 때는 벨트 바로 위에서만 붙는다 — 옆을 지나가는 길이 합류로 튀지 않게
            if (start != null && (under != null || map.NearJunction(ground) != null))
            {
                if (map.TryTap(ground, false, out var tap, out reason))
                {
                    endTap = tap;
                    string bent = null;
                    if (ConnectBack(() => TryConnectTap(tap.Point, tail, out bent)) || router.TryRoute(tap.Point, null, true, tail))
                    {
                        ShowTail();
                        TrimStart(path);
                        hint.Reason(null, drawHint);
                        return;
                    }
                    endTap = null;
                    reason = bent ?? "거기로는 직각으로 이을 길이 없어요";
                }
            }
            else if (startTap != null && under != null && under != startTap.Value.Belt) reason = "깔린 벨트끼리는 이을 수 없어요 — 분류 테이블로 보내세요";

            if (Drawing) pathValid = points.Count > strokeKeep;
            else if (router.TryRoute(ground, null, false, tail)) ShowTail();
            TrimStart(path);
            if (pathValid && reason == null && BentEndReason(path, false) is { } bentStart)
            {
                reason = bentStart; // 시작 쪽 꺾임이 너무 가까움 — 그 꺾임을 되돌려야 함 (M40-9)
                pathValid = false;
            }
            hint.Reason(reason, drawHint);
        }

        /// <summary>고정한 점 + 이어 붙일 tail을 보이는 경로로 (ConnectBack이 점을 줄였을 수 있어 다시 쌓는다).</summary>
        void ShowTail()
        {
            path.Clear();
            path.AddRange(points);
            path.AddRange(tail);
            pathValid = true;
        }

        // ── 지나간 칸을 따라 깔기 (M50-11, 2026-12-15 사용자) ───────

        /// <summary>포인터가 앞 프레임 자리에서 지금 자리까지 지나간 칸을 차례로 잇는다 (빨리 끌어 건너뛴 칸도).</summary>
        void Trace(Vector3 from, Vector3 to)
        {
            var steps = Mathf.Max(1, Mathf.CeilToInt(Flat(to - from).magnitude / (Config.BeltSnap * 0.25f)));
            for (var i = 1; i <= steps; i++) Follow(Vector3.Lerp(from, to, (float)i / steps));
        }

        /// <summary>끝에서 ground 쪽 칸으로: 그리던 길 위면 거기까지 되감고, 빈 칸이면 잇는다. 막힌 칸은 건너뛰고, 다시 빈 칸에 나오면 돌아가는 길로 잇는다.</summary>
        void Follow(Vector3 ground)
        {
            var size = Config.BeltSnap;
            var tip = points[^1];
            var delta = Flat(ground - tip) / size;
            var x = Mathf.Abs(delta.x) < TraceStep ? 0 : Mathf.RoundToInt(delta.x);
            var z = Mathf.Abs(delta.z) < TraceStep ? 0 : Mathf.RoundToInt(delta.z);
            if (x == 0 && z == 0) return;
            if (Mathf.Abs(x) == 1 && Mathf.Abs(z) == 1) // 대각선 칸은 더 간 쪽부터 한 칸씩
            {
                if (Mathf.Abs(delta.x) >= Mathf.Abs(delta.z)) z = 0;
                else x = 0;
            }
            var next = tip + new Vector3(x * size, 0f, z * size);
            if (Rewind(next) || !CellOpen(next) || !router.TryRoute(next, null, true, tail)) return;
            foreach (var q in tail)
            {
                // 곧게 이어지면 점을 늘리지 않고 끝만 옮긴다
                if (points.Count > strokeKeep && Vector3.Cross(points[^1] - points[^2], q - points[^1]).sqrMagnitude < 0.0001f) points[^1] = q;
                else points.Add(q);
            }
        }

        /// <summary>point가 그리던 길 위면 그 뒤를 지운다. 앞 끌기로 깐 곳까지 되돌아가면 그 끌기도 짧아진다 (선택 취소로 안 살아남).</summary>
        bool Rewind(Vector3 point)
        {
            for (var i = 1; i < points.Count; i++)
            {
                if (DistanceToSegment(point, points[i - 1], points[i]) > 0.01f) continue;
                points.RemoveRange(i, points.Count - i);
                if ((point - points[^1]).sqrMagnitude > 0.0001f) points.Add(point);
                if (startExit is { } se && points.Count < 2) points.Add(se.Edge + se.Out * (EndStraight + Config.BeltWidth * 0.5f)); // 출구 앞 곧은 1칸 (M54-4)
                else if (points.Count == 2 && startZone != null) // 하차 팔레트 앞 곧은 1칸보다 짧아지면 처음부터
                {
                    var out1 = points[1] - points[0];
                    var need = EndStraight + Config.BeltWidth * 0.5f;
                    if (fromExit) points[1] = points[0] + out1.normalized * need; // 출구 앞 곧은 1칸은 남긴다 (M54-4)
                    else if (out1.magnitude < (Mathf.Abs(out1.x) > Mathf.Abs(out1.z) ? startZone.WorldRect.width : startZone.WorldRect.height) * 0.5f + need - 0.01f) points.RemoveAt(1);
                }
                strokeKeep = Mathf.Min(strokeKeep, points.Count);
                while (undoCounts.Count > 0 && undoCounts.Peek() >= strokeKeep) undoCounts.Pop();
                router.Forget();
                return true;
            }
            return false;
        }

        /// <summary>지금 끝에서 안 붙으면 이번에 깐 길을 한 칸씩 되감으며 붙여 본다 (끝 1칸은 곧아야 해서 존 바로 앞에서는 못 꺾는다). 다 안 되면 그대로 둔다.</summary>
        bool ConnectBack(System.Func<bool> connect)
        {
            if (connect()) return true;
            if (!Drawing || points.Count <= strokeKeep) return false;
            var saved = new List<Vector3>(points);
            for (var i = 0; i < ConnectBackCells && points.Count > strokeKeep; i++)
            {
                Rewind(Vector3.MoveTowards(points[^1], points[^2], Config.BeltSnap));
                if (connect()) return true;
            }
            points.Clear();
            points.AddRange(saved);
            router.Forget();
            return false;
        }

        // ── 판정 ─────────────────────────────────────────────

        /// <summary>길 찾기가 지나갈 수 있는 칸: 시설 · 존 · 깔린 벨트가 없고, 하차 팔레트 안과 이미 고정한 길 위가 아니다.</summary>
        public bool CellOpen(Vector3 point)
        {
            if (startZone != null && startZone.Contains(point)) return false;
            for (var i = 1; i < points.Count; i++)
            {
                if (DistanceToSegment(point, points[i - 1], points[i]) < Config.BeltWidth - 0.05f) return false;
            }
            return PointFree(point, null);
        }

        /// <summary>
        /// End 존에 축 맞춰 잇기 (GDD 7.10): 마지막 점 P에서 존 중심 가로 축(옆 변으로 들어감) 또는 세로 축(위 · 아래 변)으로 꺾는다.
        /// P에 가까운 변을 먼저, 막혔으면 다른 쪽. 꺾임 점 = (P.x, 중심.z) 또는 (중심.x, P.z) — P가 이미 축 위면 꺾임 없이 일직선.
        /// 아직 꺾임 점이 없고 꺾임 점이 Start 존 안에 생기면, 두 존 변 사이 가운데에서 꺾는다 (Start 축으로 나가 End 축으로 들어감, Z 모양).
        /// </summary>
        bool TryConnect(InteractionZone zone, List<Vector3> tail, out string bent)
        {
            bent = null;
            var p = points[^1];
            var rect = BeltSiteMap.EndRect(zone, out var closed);
            var c = new Vector3(rect.center.x, 0f, rect.center.y);
            var axis = map.EndAxis(zone, rect); // 들어가는 축 — 변까지 거리는 실제 중심 c 기준
            var gapX = Mathf.Abs(p.x - c.x) - rect.width * 0.5f;
            var gapZ = Mathf.Abs(p.z - c.z) - rect.height * 0.5f;
            var sideFirst = gapX >= gapZ;
            for (var i = 0; i < 2; i++)
            {
                tail.Clear();
                var horizontal = sideFirst == (i == 0); // true = End 옆 변(가로 축)으로 들어감
                if (horizontal ? gapX <= 0f : gapZ <= 0f) continue;
                var sign = Mathf.Sign(horizontal ? p.x - c.x : p.z - c.z); // End 중심에서 P 쪽
                if ((horizontal ? new Vector3(sign, 0f, 0f) : new Vector3(0f, 0f, sign)) == closed) continue; // 분류 작업대 쪽 변 (M54-3)
                var edge = horizontal
                    ? new Vector3(c.x + sign * rect.width * 0.5f, 0f, axis.z)
                    : new Vector3(axis.x, 0f, c.z + sign * rect.height * 0.5f);
                var corner = horizontal ? new Vector3(p.x, 0f, axis.z) : new Vector3(axis.x, 0f, p.z);
                if (points.Count == 1 && startZone != null && startZone.Contains(corner))
                {
                    // Start 변 ~ End 변 사이 가운데에서 꺾기
                    var startRect = startZone.WorldRect;
                    var from = horizontal ? p.x - sign * startRect.width * 0.5f : p.z - sign * startRect.height * 0.5f;
                    var to = horizontal ? edge.x : edge.z;
                    if ((from - to) * sign <= 0f) continue; // 두 존이 그 방향으로 겹침
                    var mid = (from + to) * 0.5f;
                    tail.Add(horizontal ? new Vector3(mid, 0f, p.z) : new Vector3(p.x, 0f, mid));
                    tail.Add(horizontal ? new Vector3(mid, 0f, axis.z) : new Vector3(axis.x, 0f, mid));
                }
                else tail.Add(corner);
                tail.Add(edge);

                var free = true;
                var drawn = new List<Vector3>(points);
                foreach (var q in tail)
                {
                    free &= SegmentFree(drawn[^1], q, zone) && !OverlapsSelf(drawn[^1], q, drawn);
                    drawn.Add(q);
                }
                if (!free) continue;
                TrimStart(drawn);
                bent = BentEndReason(drawn, true);
                if (bent == null) return true;
            }
            tail.Clear();
            return false;
        }

        /// <summary>경로 첫 점(Start 존 중심)을 첫 구간 방향의 존 변으로 옮긴다 — 벨트는 존 가장자리에서 나간다.</summary>
        public void TrimStart(List<Vector3> line)
        {
            if (line.Count < 2 || startZone == null || fromExit) return; // 분리는 지점 점에서 바로 나감, 출구(M54-4)는 이미 변
            var rect = startZone.WorldRect;
            var offset = line[1] - line[0];
            var dir = offset.normalized;
            var extent = Mathf.Abs(dir.x) > 0.5f ? rect.width * 0.5f : rect.height * 0.5f;
            if (offset.magnitude > extent) line[0] += dir * extent; // shortcut: 첫 꺾임이 존 안이면 중심에서 시작 — 존이 2m 넘게 크면 그때 처리
        }

        /// <summary>
        /// M40-9 (2026-12-07 사용자): 하차 팔레트 · 분류 테이블에 붙는 끝 1칸(`EndStraight` `임시`)은 곧아야 한다 — 끝맺음은 1자 모델만 맡음(ㄱ자 모델에 끝 모양 없음).
        /// 꺾임 칸 가운데가 끝에서 EndStraight + 반 폭 이상. 지점(합류 · 분리) 쪽 끝은 예외(T · + 모델). 어기면 이유 글귀, 아니면 null.
        /// </summary>
        public string BentEndReason(List<Vector3> line, bool endAtZone)
        {
            var need = EndStraight + Config.BeltWidth * 0.5f - 0.01f;
            if (startZone != null && StraightRun(line, false) < need) return "하차 팔레트에서 1칸은 곧게 나간 뒤 꺾어 주세요";
            if (endAtZone && StraightRun(line, true) < need) return "분류 테이블 앞 1칸은 곧게 들어가게 해 주세요";
            if (ShortestTurnGap(line) < MinTurnGap - 0.05f) return $"꺾은 뒤 {MinTurnGap:0}칸은 곧게 가야 해요";
            return null;
        }

        /// <summary>붙는 자리에서 벨트 폭 안 — 깔린 벨트와 닿는 그 칸은 교차 금지 예외. 깔린 벨트를 따라 나란히 가면 폭 밖에서 막힌다 (= 직각만).</summary>
        bool NearTap(BeltTap? tap, Vector3 point)
            => tap is { } t && Vector2.Distance(new Vector2(t.Point.x, t.Point.z), new Vector2(point.x, point.z)) < Config.BeltWidth - 0.01f;

        /// <summary>합류 끝 잇기: 마지막 점 P에서 붙는 점 q로 한 번 꺾어(또는 일직선) 들어간다. 두 꺾는 방법 중 막히지 않는 것.</summary>
        bool TryConnectTap(Vector3 q, List<Vector3> tail, out string bent)
        {
            bent = null;
            var p = points[^1];
            for (var i = 0; i < 2; i++)
            {
                tail.Clear();
                var corner = i == 0 ? new Vector3(q.x, 0f, p.z) : new Vector3(p.x, 0f, q.z);
                if ((corner - p).sqrMagnitude > 0.0001f && (corner - q).sqrMagnitude > 0.0001f) tail.Add(corner);
                tail.Add(q);
                if ((q - p).sqrMagnitude < 0.0001f) break;
                var free = true;
                var drawn = new List<Vector3>(points);
                foreach (var next in tail)
                {
                    free &= SegmentFree(drawn[^1], next, null) && !OverlapsSelf(drawn[^1], next, drawn);
                    drawn.Add(next);
                }
                if (!free) continue;
                TrimStart(drawn);
                bent = BentEndReason(drawn, false); // 합류 끝(지점)은 예외 — 시작 쪽만
                if (bent == null) return true;
            }
            tail.Clear();
            return false;
        }

        /// <summary>
        /// 자기 벨트 겹침 (GDD 7.10): a → b(a = drawn의 끝)가 이미 그린 구간과 벨트 폭 안으로 가까워지는가.
        /// a 둘레(꺾이는 자리)는 뺀다 — 같은 자리를 오가는 지그재그 · 되돌아가기 · 자기 경로 가로지르기를 막는다.
        /// </summary>
        public bool OverlapsSelf(Vector3 a, Vector3 b, List<Vector3> drawn)
        {
            for (var i = drawn.Count - 1; i > 0; i--) // 꺾임 칸에서는 온 쪽 빼고 세 방향만 — 1칸 되돌아가기는 아래 표본 검사에 안 걸림 (2026-12-07 버그)
            {
                var back = drawn[i] - drawn[i - 1];
                if (back.sqrMagnitude < 0.0001f) continue;
                if (Vector3.Dot(back, b - a) < -0.0001f) return true;
                break;
            }
            var width = Config.BeltWidth;
            var length = Vector3.Distance(a, b);
            var first = width + 0.05f; // 직각으로 꺾은 직후 표본은 앞 구간과 거리 = 정확히 폭 → 부동소수 오차로 겹침 판정 안 나게
            if (length <= first) return false;
            var dir = (b - a) / length;
            for (var d = first; d <= length + 0.001f; d += 0.5f)
            {
                var p = a + dir * Mathf.Min(d, length);
                for (var i = 1; i < drawn.Count; i++)
                {
                    if (DistanceToSegment(p, drawn[i - 1], drawn[i]) < width) return true;
                }
            }
            return false;
        }

        /// <summary>
        /// a → b에 벨트를 놓을 수 있는가 (M20-4): 벨트 폭 사각형이 열린 모듈 칸 안이고, 시설 · **깔린 벨트(교차 금지)** · 다른 존과 겹치지 않음 —
        /// 겹칠 때만 막힘(여유 0)이라 시설 바로 옆 · 좁은 틈도 지나간다. Start 존 · allowedEnd 존 안의 표본은 건너뜀 (예외).
        /// </summary>
        public bool SegmentFree(Vector3 a, Vector3 b, InteractionZone allowedEnd)
        {
            samples.Clear();
            ConveyorBelt.Footprint(a, b, samples);
            foreach (var point in samples)
            {
                if (!PointFree(point, allowedEnd)) return false;
            }
            return true;
        }

        /// <summary>그 점에 벨트 폭 사각형 하나를 놓을 수 있는가 (SegmentFree의 표본 하나). 붙는 칸만 교차 금지 예외 (GDD 7.10a).</summary>
        bool PointFree(Vector3 point, InteractionZone allowedEnd)
            => NearTap(startTap, point) || NearTap(endTap, point) || map.PointFree(point, startZone, allowedEnd);
    }
}
