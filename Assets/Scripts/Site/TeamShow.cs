using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Staff;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Duty = APC.Staff.WorkTeam.Duty;
using APC.Visuals;

namespace APC.Site
{
    /// <summary>
    /// 조별 출동 (전체 맵 발표용 시안, 2026-12-23 사용자, `NewGame_Teams` 씬): 사장실에서 부채꼴로 뻗은 구역에 사장이 알바를 조별로 보내고, 조는 구역을 돌아다니며 일한다.
    /// 구역 이름표 = 보내기, 아래 작은 단추 = 매니저 고용(그 구역을 자동으로 보냄). 아래 단추 3개로 시간 방식을 바꿔 비교한다.
    /// 여기 알바는 고용 명단에 없고 실제 상자 · 돈에 영향을 주지 않는다. `FullMapFinalForm`이 `Begin`을 부른다.
    /// </summary>
    public sealed partial class TeamShow : MonoBehaviour
    {
        public enum ZoneKind { Work, Lesson, Rest, Pro }

        [System.Serializable]
        public struct Zone
        {
            public string name;
            public ZoneKind kind;
            public Color color;
            public Vector3 at;
            [Tooltip("이름표에 적는 하는 일")] public string task;
            [Tooltip("새로 세울 건물 (이미 있는 랜드마크면 비움)")] public GameObject building;
            [Tooltip("번갈아 들고 다니는 상자 (모습만)")] public GameObject box;
            [Tooltip("한 명이 미는 카트 (모습만)")] public GameObject cart;
        }

        /// <summary>시간 방식. 시간은 모두 초.</summary>
        [System.Serializable]
        public struct Pace
        {
            public string name;
            [Tooltip("하루 길이")] public float day;
            [Tooltip("일하는 조가 머무는 시간 (0 = 하루가 끝날 때까지)")] public float work;
            [Tooltip("보낼 기회가 다시 차는 간격 (0 = 언제나 보냄)")] public float window;
            [Tooltip("한 번에 차는 기회")] public int sends;
            [Tooltip("신입 4명이 오는 간격")] public float rookies;
            public float lesson, rest, proShift;
            [Tooltip("퇴근한 알바가 다시 대기하기까지 (0 = 다음 날 아침)")] public float home;
            [Tooltip("일한 지 이만큼 지나면 쉬고 싶어 한다")] public Vector2 tired;
            [Tooltip("급한 일이 끝난 뒤 다음 급한 일까지")] public float urgentEvery;
            [Tooltip("급한 일에 조가 닿아야 하는 시간")] public float urgentTime;
        }

        [SerializeField] Zone[] zones;
        [SerializeField] Pace[] paces;
        [SerializeField, Tooltip("처음 고르는 시간 방식")] int startPace;

        const int TeamSize = 4;
        const int TeamsPerZone = 2;
        const int Regulars = 24;        // 늘 나오는 알바 `임시`
        const int MaxRookies = 12;      // `임시`
        const int MaxTired = 6;         // `임시`
        static readonly Color Ink = new(0.24f, 0.16f, 0.1f);
        static readonly Color Paper = new(1f, 0.98f, 0.93f);
        static readonly Color Off = new(0.8f, 0.78f, 0.74f);

        // R14: 원본 정적 Instance → `App.TeamShowLifetimeScope`가 등록 (NewGame_Teams 씬에만)
        [VContainer.Inject] SiteGrid siteGrid;
        [VContainer.Inject] FullMap fullMap;
        [VContainer.Inject] GameManager gameManager;
        [VContainer.Inject] Cameras.CameraRig cameraRig;
        [VContainer.Inject] Rail.RailTrack track;
        [VContainer.Inject] Registry<PlacedObject> placedObjects;
        [VContainer.Inject] Registry<Rail.RailStation> railStations;

        readonly List<WorkTeam> teams = new();
        readonly Stack<TeamCrew> spare = new();
        readonly List<float> resting = new();                      // 퇴근한 알바가 다시 대기하는 때
        readonly Dictionary<TeamCrew, RectTransform> tags = new(); // `쉴래요` · `매니저`
        readonly Stack<RectTransform> spareTags = new();
        RectTransform[] labels, chips;
        Vector2[] labelAt;
        TextMeshProUGUI[] states;
        RectTransform[] paceButtons;
        RectTransform panel;
        TextMeshProUGUI info;
        bool[] sentToday;
        FanSectors fan;
        Transform root, office;
        Canvas canvas;
        int regulars, trained, rookies, sendsLeft, tiredCount;
        float dayEnds, nextWindow, nextRookies, nextText, sayUntil;

        public bool Running => root != null;
        public Zone[] Zones => zones;
        public int PaceIndex { get; private set; }
        public int Day { get; private set; }
        public int Waiting => regulars + trained;
        public int Rookies => rookies;
        public int TiredCount => tiredCount;
        public int SendsLeft => sendsLeft;
        Pace Now => paces[PaceIndex];
        bool OnceADay => Now.work <= 0f;

        // ── 시작 ──────────────────────────────────────────────

        /// <summary>새 건물 · 화면 글자를 만들고 첫 조를 내보낸다. 부른 뒤 `SiteGrid.NotifyMoved`로 길찾기를 다시 굽는다.</summary>
        public void Begin()
        {
            if (Running) return;
            foreach (var entry in siteGrid.Entries)
                if (entry.instance != null && entry.instance.gameObject.activeSelf && entry.instance.Kind != SiteModule.ModuleKind.Empty) office = entry.instance.transform;
            root = new GameObject("TeamShow").transform;
            root.SetParent(siteGrid.transform, false); // 길찾기는 Site 아래 충돌체만 장애물로 읽는다
            fan = new FanSectors(office.position, System.Array.ConvertAll(zones, z => z.at));
            foreach (var zone in zones) if (zone.building != null) Instantiate(zone.building, zone.at, Quaternion.identity, root);
            managers = new Temper[zones.Length];
            sendableSince = new float[zones.Length];
            sentToday = new bool[zones.Length];
            BuildCanvas();
            StartCoroutine(BeginSoon());
        }

        System.Collections.IEnumerator BeginSoon()
        {
            yield return new WaitForSeconds(1.5f); // 길찾기를 다시 구운 뒤
            MeasureZones();
            SetPace(startPace);
            cameraRig.LookAt(office.position, float.MaxValue); // 사장 시점 — 사방으로 뻗는 모습이 한눈에
        }

        /// <summary>시간 방식을 바꾸고 처음부터 (고용한 매니저는 그대로).</summary>
        public void SetPace(int index)
        {
            foreach (var team in teams)
            {
                foreach (var crew in team.Crew) Store(crew);
                team.Crew.Clear();
            }
            teams.Clear();
            resting.Clear();
            PaceIndex = index;
            Day = 0;
            trained = tiredCount = 0;
            rookies = TeamSize * 2;
            NewDay();
            nextRookies = Time.time + Now.rookies;
            nextWindow = Time.time + Now.window;
            for (var i = 0; i < zones.Length; i++)
            {
                sendableSince[i] = float.MaxValue;
                if (managers[i] != Temper.None) AddManager(i);
                if (!OnceADay && zones[i].kind == ZoneKind.Work) SendOut(i, Duty.Work, TeamSize, Now.work); // 시작하자마자 사방으로 뻗는다
            }
            sendsLeft = Now.sends;
            choosing = -1;
            sayUntil = 0f;
            ResetUrgent();
            nextText = 0f;
            for (var i = 0; i < paceButtons.Length; i++) paceButtons[i].GetComponent<UIShape>().color = i == index ? zones[0].color : Paper;
        }

        void NewDay()
        {
            Day++;
            dayEnds = Time.time + Now.day;
            if (Day > 1 && !OnceADay) return;
            regulars = Regulars;
            System.Array.Clear(sentToday, 0, sentToday.Length);
            foreach (var team in teams) if (team.Job is Duty.Work or Duty.Rest) team.Leave(); // 한 번 보내기: 하루가 끝나면 모두 퇴근
        }

        // ── 매 프레임 ─────────────────────────────────────────

        void Update()
        {
            if (!Running) return;
            canvas.enabled = !gameManager.IsGameplayInputBlocked && Camera.main != null;
            if (Day == 0 || Time.deltaTime <= 0f) return;
            if (canvas.enabled) ReadTap();
            var now = Time.time;
            for (var i = teams.Count - 1; i >= 0; i--)
            {
                teams[i].Tick();
                if (teams[i].Gone) teams.RemoveAt(i);
            }
            for (var i = resting.Count - 1; i >= 0; i--)
            {
                if (now < resting[i]) continue;
                resting.RemoveAt(i);
                regulars++;
            }
            if (now >= dayEnds) NewDay();
            if (Now.window > 0f && now >= nextWindow)
            {
                nextWindow = now + Now.window;
                sendsLeft = Now.sends;
            }
            if (now >= nextRookies)
            {
                nextRookies = now + Now.rookies;
                rookies = Mathf.Min(rookies + TeamSize, MaxRookies);
            }
            FindTired(Time.deltaTime);
            KeepPros();
            ManagersSend(now);
            TickUrgent(now);
        }

        /// <summary>일하는 동안 기운이 빠지고, 다 빠지면 쉬고 싶어 한다. 빠지는 속도는 그 구역 매니저 성격에 달렸다.</summary>
        void FindTired(float deltaTime)
        {
            foreach (var team in teams)
            {
                if (team.Job != Duty.Work || team.Leaving) continue;
                var spent = deltaTime * TireRate(managers[team.Zone]);
                foreach (var crew in team.Crew)
                {
                    if (crew.Tired) continue;
                    crew.Energy -= spent;
                    if (crew.Energy > 0f || tiredCount >= MaxTired) continue;
                    crew.Tired = true;
                    tiredCount++;
                    Tag(crew, "쉴래요", Color.white, Ink);
                }
            }
        }

        /// <summary>설비 전문가는 바깥에서 알아서 출근하고, 교대 시간이 되면 다음 조가 들어온다.</summary>
        void KeepPros()
        {
            for (var i = 0; i < zones.Length; i++)
                if (zones[i].kind == ZoneKind.Pro && TeamsIn(i, Duty.Pro) == 0) teams.Add(new WorkTeam(this, i, Duty.Pro, NewCrew(TeamSize, Exit(i)), Now.proShift));
        }

        // ── 보내기 ────────────────────────────────────────────

        int TeamsIn(int zone, Duty job)
        {
            var count = 0;
            foreach (var team in teams) if (team.Zone == zone && team.Job == job && !team.Leaving) count++;
            return count;
        }

        public bool CanSend(int zone) => (Now.window <= 0f || sendsLeft > 0) && zones[zone].kind switch
        {
            ZoneKind.Work => !sentToday[zone] && TeamsIn(zone, Duty.Work) < TeamsPerZone && Waiting >= TeamSize,
            ZoneKind.Lesson => rookies > 0 && TeamsIn(zone, Duty.Lesson) < TeamsPerZone,
            ZoneKind.Rest => tiredCount > 0 && TeamsIn(zone, Duty.Rest) < TeamsPerZone,
            _ => false,
        };

        /// <summary>구역 이름표를 눌렀다. 급한 일이 있으면 그것부터.</summary>
        public void Press(int zone)
        {
            choosing = -1;
            if (zone == UrgentZone) SendUrgent();
            else Send(zone);
        }

        /// <summary>평소처럼 보낸다 (사장 또는 매니저).</summary>
        public void Send(int zone)
        {
            if (Day == 0 || !CanSend(zone)) return;
            sendsLeft--;
            nextText = 0f;
            switch (zones[zone].kind)
            {
                case ZoneKind.Work:
                    SendOut(zone, Duty.Work, TeamSize, OnceADay ? float.PositiveInfinity : Now.work);
                    if (!OnceADay) break;
                    if (Waiting >= TeamSize) SendOut(zone, Duty.Work, TeamSize, float.PositiveInfinity); // 하루치를 한꺼번에
                    sentToday[zone] = true;
                    break;
                case ZoneKind.Lesson:
                    var size = Mathf.Min(rookies, TeamSize);
                    rookies -= size;
                    SendOut(zone, Duty.Lesson, size, Now.lesson);
                    break;
                case ZoneKind.Rest:
                    GatherTired(zone);
                    break;
            }
        }

        WorkTeam SendOut(int zone, Duty job, int size, float stay, bool hurry = false)
        {
            var crews = NewCrew(size, Door(zone));
            if (job == Duty.Work)
                foreach (var crew in crews)
                {
                    crew.Daily = trained > 0; // 교육을 받고 온 사람부터
                    if (crew.Daily) trained--;
                    else regulars--;
                    Rested(crew);
                }
            var team = new WorkTeam(this, zone, job, crews, stay, hurry);
            teams.Add(team);
            return team;
        }

        /// <summary>쉬고 싶다는 사람을 모든 구역에서 모아 한 조로 휴식 공간에 보낸다.</summary>
        void GatherTired(int zone)
        {
            var group = new List<TeamCrew>();
            foreach (var team in teams)
            {
                if (team.Job != Duty.Work || team.Leaving) continue;
                for (var i = team.Crew.Count - 1; i >= 0; i--)
                {
                    var crew = team.Crew[i];
                    if (!crew.Tired) continue;
                    team.Crew.RemoveAt(i);
                    team.Away++;
                    crew.Home = team;
                    ClearTired(crew);
                    group.Add(crew);
                }
                team.RefreshFlag();
            }
            if (group.Count > 0) teams.Add(new WorkTeam(this, zone, Duty.Rest, group, Now.rest));
        }

        internal void ClearTired(TeamCrew crew)
        {
            if (!crew.Tired) return;
            crew.Tired = false;
            tiredCount--;
            Untag(crew);
        }

        List<TeamCrew> NewCrew(int count, Vector3 at, float scale = 1f)
        {
            var list = new List<TeamCrew>(count);
            for (var i = 0; i < count; i++)
            {
                var crew = spare.Count > 0 ? spare.Pop() : TeamCrew.Create(root, fullMap.Config.StationCrew);
                crew.Appear(at, scale);
                list.Add(crew);
            }
            return list;
        }

        void Store(TeamCrew crew)
        {
            ClearTired(crew);
            Untag(crew);
            crew.Vanish();
            spare.Push(crew);
        }

        // ── 조가 부르는 것 ─────────────────────────────────────

        /// <summary>맡은 일을 마치고 나간 사람.</summary>
        internal void Dismiss(TeamCrew crew, Duty job)
        {
            if (job == Duty.Lesson) trained++;
            else if (job is Duty.Work or Duty.Rest && !crew.Daily && Now.home > 0f) resting.Add(Time.time + Now.home);
            Store(crew);
        }

        /// <summary>기운을 새로 채운다 (출동할 때 · 쉬고 원래 조로 돌아갈 때).</summary>
        internal void Rested(TeamCrew crew) => crew.Energy = Random.Range(Now.tired.x, Now.tired.y);

        /// <summary>사장실 벽 밖, 그 구역 쪽.</summary>
        internal Vector3 Door(int zone) => fan.Point(fan.Angle(zone, 0.5f), 8.5f);

        /// <summary>구역 바깥쪽 부지 끝.</summary>
        internal Vector3 Exit(int zone)
        {
            var angle = fan.Angle(zone, 0.5f);
            return fan.Point(angle, fan.Reach(angle, 3f));
        }

        internal Vector3 RandomSpot(int zone)
        {
            var nav = StaffNav.Ensure(siteGrid);
            var spot = zones[zone].at;
            for (var i = 0; i < 12; i++)
            {
                spot = fan.Spot(zone, Random.value, Random.value, 8.5f, 3f);
                if (nav == null || nav.TrySnap(spot, out var snapped) && (snapped - spot).sqrMagnitude < 1f && (track == null || !track.OnTrack(snapped))) return spot;
            }
            return spot;
        }

        /// <summary>매니저가 들를 곳: 제 구역에서 일하는 조 옆.</summary>
        internal Vector3 TeamToVisit(int zone)
        {
            var skip = Random.Range(0, TeamsPerZone);
            Vector3? found = null;
            foreach (var team in teams)
            {
                if (team.Zone != zone || team.Job == Duty.Manager || team.Leaving) continue;
                found = team.Spot + Vector3.back * (zones[zone].kind is ZoneKind.Lesson or ZoneKind.Rest ? 5.5f : 2.8f);
                if (skip-- <= 0) break;
            }
            return found ?? RandomSpot(zone);
        }

        // ── 발밑 표시 ─────────────────────────────────────────

        readonly Dictionary<Color, Mesh> discs = new();

        /// <summary>발밑에 까는 구역 색 원판 — 멀리서도 어느 구역 사람인지 보인다.</summary>
        internal Mesh Disc(Color color)
        {
            if (discs.TryGetValue(color, out var mesh)) return mesh;
            const int Sides = 20;
            var verts = new Vector3[Sides + 1];
            var colors = new Color[Sides + 1];
            var tris = new int[Sides * 3];
            for (var i = 0; i <= Sides; i++)
            {
                colors[i] = new Color(color.r * 0.8f, color.g * 0.8f, color.b * 0.8f, 0.9f);
                if (i == 0) continue;
                verts[i] = FanSectors.Direction(i * Mathf.PI * 2f / Sides) * 0.95f;
                tris[i * 3 - 2] = i;
                tris[i * 3 - 1] = i % Sides + 1;
            }
            return discs[color] = new Mesh { name = "TeamDisc", vertices = verts, colors = colors, triangles = tris };
        }

        // ── 화면 글자 ─────────────────────────────────────────

        void BuildCanvas()
        {
            canvas = ShowLabel.NewCanvas(root);
            labels = new RectTransform[zones.Length];
            labelAt = new Vector2[zones.Length];
            chips = new RectTransform[zones.Length];
            states = new TextMeshProUGUI[zones.Length];
            for (var i = 0; i < zones.Length; i++)
            {
                var zone = i;
                labels[i] = ShowLabel.Create(canvas.transform, zones[i].name, Paper, Ink, new Vector2(196f, 88f), 24f, () => Press(zone));
                states[i] = labels[i].GetComponentInChildren<TextMeshProUGUI>();
                if (zones[i].kind == ZoneKind.Pro) continue; // 전문직은 매니저가 필요 없다
                chips[i] = ShowLabel.Create(labels[i], "Manager", Paper, Ink, new Vector2(150f, 44f), 20f, () => choosing = choosing == zone ? -1 : zone);
                chips[i].anchoredPosition = new Vector2(0f, -62f);
            }
            BuildChooser();
            panel = ShowLabel.Create(canvas.transform, "Info", Paper, Ink, new Vector2(860f, 62f), 26f);
            info = panel.GetComponentInChildren<TextMeshProUGUI>();
            panel.pivot = new Vector2(0.5f, 0f);
            paceButtons = new RectTransform[paces.Length];
            for (var i = 0; i < paces.Length; i++)
            {
                var index = i;
                paceButtons[i] = ShowLabel.Create(panel, paces[i].name, Paper, Ink, new Vector2(280f, 62f), 26f, () => SetPace(index));
                paceButtons[i].anchoredPosition = new Vector2((i - (paces.Length - 1) * 0.5f) * 290f, 70f);
            }
        }

        void Tag(TeamCrew crew, string text, Color fill, Color ink)
        {
            var rect = spareTags.Count > 0 ? spareTags.Pop() : ShowLabel.Create(canvas.transform, "Tag", Color.white, Ink, new Vector2(104f, 40f), 20f);
            rect.sizeDelta = new Vector2(48f + text.Length * 18f, 40f);
            rect.GetComponent<UIShape>().color = fill;
            var label = rect.GetComponentInChildren<TextMeshProUGUI>();
            label.text = text;
            label.color = ink;
            rect.SetAsFirstSibling(); // 구역 이름표 뒤로
            rect.gameObject.SetActive(true);
            tags[crew] = rect;
        }

        void Untag(TeamCrew crew)
        {
            if (!tags.Remove(crew, out var rect)) return;
            rect.gameObject.SetActive(false);
            spareTags.Push(rect);
        }

        void LateUpdate()
        {
            if (!Running || !canvas.enabled || Day == 0) return;
            var camera = Camera.main;
            var unit = ShowLabel.Unit;
            foreach (var pair in tags)
            {
                pair.Value.gameObject.SetActive(Opened >= 0);
                pair.Value.localScale = Vector3.one * unit;
                pair.Value.position = (Vector2)camera.WorldToScreenPoint(pair.Key.transform.position + Vector3.up) + new Vector2(0f, 46f * unit);
            }
            panel.gameObject.SetActive(Opened >= 0 || Time.time < sayUntil); // 급한 일 결과는 잠깐 알린다
            foreach (var button in paceButtons) button.gameObject.SetActive(Opened >= 0);
            panel.localScale = Vector3.one * unit;
            panel.position = new Vector2(Screen.width * 0.5f, 165f * unit);
            var low = new Vector2(110f * unit, 420f * unit); // 아래 단추 줄 위
            var high = new Vector2(Screen.width - 110f * unit, Screen.height - 230f * unit); // 위쪽 돈 · 시계 아래
            for (var i = 0; i < labels.Length; i++) // 급한 구역이 화면 밖이면 가장자리에 붙는다 — 어느 쪽인지 보이고 바로 보낼 수 있게
            {
                var p = (Vector2)camera.WorldToScreenPoint(zones[i].at + Vector3.up * heights[i]) + new Vector2(0f, 60f * unit);
                var shown = i == UrgentZone || i == Opened;
                if (labels[i].gameObject.activeSelf != shown) labels[i].gameObject.SetActive(shown);
                if (chips[i] != null) chips[i].gameObject.SetActive(i == Opened);
                labelAt[i] = new Vector2(Mathf.Clamp(p.x, low.x, high.x), Mathf.Clamp(p.y, low.y, high.y));
                labels[i].localScale = Vector3.one * unit;
            }
            SpreadLabels(unit, low, high);
            if (Time.unscaledTime >= nextText)
            {
                nextText = Time.unscaledTime + 0.25f;
                WriteTexts();
            }
            PulseUrgent(unit);
            PlaceChooser(unit);
        }

        /// <summary>겹친 이름표(아래 매니저 단추까지)를 덜 겹친 쪽으로 서로 밀어낸다 — 3 × 4 부지는 구역이 가까워 그대로 두면 단추가 가려진다.</summary>
        void SpreadLabels(float unit, Vector2 low, Vector2 high)
        {
            var size = new Vector2(204f, 138f) * unit;
            for (var pass = 0; pass < 24; pass++)
            {
                var moved = false;
                for (var i = 0; i < labels.Length; i++)
                    for (var j = i + 1; j < labels.Length; j++)
                    {
                        if (!labels[i].gameObject.activeSelf || !labels[j].gameObject.activeSelf) continue;
                        var d = labelAt[j] - labelAt[i];
                        var over = size - new Vector2(Mathf.Abs(d.x), Mathf.Abs(d.y));
                        if (over.x <= 0.5f || over.y <= 0.5f) continue;
                        moved = true;
                        var push = over.x < over.y ? new Vector2(d.x < 0f ? -over.x : over.x, 0f) : new Vector2(0f, d.y < 0f ? -over.y : over.y);
                        labelAt[i] = Vector2.Max(low, Vector2.Min(high, labelAt[i] - push * 0.5f));
                        labelAt[j] = Vector2.Max(low, Vector2.Min(high, labelAt[j] + push * 0.5f));
                    }
                if (!moved) break;
            }
            for (var i = 0; i < labels.Length; i++) labels[i].position = labelAt[i];
        }

        void WriteTexts()
        {
            for (var i = 0; i < zones.Length; i++)
            {
                var zone = zones[i];
                states[i].SetText($"{zone.name}\n<size=20>{StateOf(i)}</size>");
                labels[i].GetComponent<UIShape>().color = zone.kind == ZoneKind.Pro || CanSend(i) ? zone.color : Off;
                if (chips[i] == null) continue;
                WriteChip(i);
            }
            if (Time.time < sayUntil) return;
            var hours = 8f + 12f * (1f - Mathf.Clamp01((dayEnds - Time.time) / Now.day)); // 08시 ~ 20시
            var send = Now.window <= 0f ? "" : $"  |  보내기 {Mathf.Max(sendsLeft, 0)}번 ({Mathf.CeilToInt(nextWindow - Time.time)}초 뒤 {Now.sends}번)";
            info.SetText($"{Day}일째 {(int)hours:00}시  |  대기 {Waiting}명 · 신입 {rookies}명{send}");
        }

        /// <summary>아래 정보 줄에 잠깐 알린다.</summary>
        void Say(string text)
        {
            info.SetText(text);
            sayUntil = Time.time + 3f;
        }

        string StateOf(int i)
        {
            if (i == UrgentZone) return UrgentText;
            switch (zones[i].kind)
            {
                case ZoneKind.Pro: return zones[i].task;
                case ZoneKind.Lesson: return rookies > 0 ? $"신입 {rookies}명 대기" : "신입 없음";
                case ZoneKind.Rest: return tiredCount > 0 ? $"쉴래요 {tiredCount}명" : "요청 없음";
            }
            var count = TeamsIn(i, Duty.Work);
            if (sentToday[i]) return $"{count}조 · 내일 다시";
            if (count >= TeamsPerZone) return $"{count}조 · {zones[i].task}";
            if (Waiting < TeamSize) return "대기 알바 부족";
            return count == 0 ? "비었어요" : $"{count}조 · 더 보내기";
        }
    }
}
