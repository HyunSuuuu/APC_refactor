using TMPro;
using UnityEngine;
using Duty = APC.Staff.WorkTeam.Duty;
using APC.Visuals;

namespace APC.Site
{
    /// <summary>
    /// 구역 매니저 (2026-12-23 사용자): 고용하면 그 구역에 자동으로 보낸다. 급한 일은 맡지 않는다.
    /// 성급한 매니저 = 자리가 나면 바로 보내지만 알바가 빨리 지친다 · 다정한 매니저 = 느리게 보내지만 알바가 오래 버틴다.
    /// </summary>
    public sealed partial class TeamShow
    {
        public enum Temper { None, Hasty, Kind }

        const int RookieGather = 3;   // 교육 · 휴식 매니저는 이만큼 모이면 보낸다 `임시`

        Temper[] managers;
        float[] sendableSince;        // 보낼 수 있게 된 때. 못 보내면 MaxValue
        RectTransform chooser;
        RectTransform fireChip;
        int choosing = -1;

        static string NameOf(Temper temper) => temper == Temper.Hasty ? "성급한" : "다정한";
        static float Delay(Temper temper) => temper == Temper.Hasty ? 1f : 6f;                                  // `임시`
        static float TireRate(Temper temper) => temper switch { Temper.Hasty => 2f, Temper.Kind => 0.5f, _ => 1f }; // `임시`

        public Temper ManagerOf(int zone) => managers[zone];

        /// <summary>매니저 고용 · 바꾸기 · 내보내기(None). 값은 아직 없다.</summary>
        public void Hire(int zone, Temper temper)
        {
            choosing = -1;
            if (Day == 0 || zones[zone].kind == ZoneKind.Pro || managers[zone] == temper) return;
            managers[zone] = temper;
            nextText = 0f;
            foreach (var team in teams) if (team.Zone == zone && team.Job == Duty.Manager) team.Leave();
            if (temper != Temper.None) AddManager(zone);
        }

        void AddManager(int zone)
        {
            var crew = NewCrew(1, Door(zone), 1.25f);
            Tag(crew[0], $"{NameOf(managers[zone])} 매니저", zones[zone].color, Ink);
            teams.Add(new Staff.WorkTeam(this, zone, Duty.Manager, crew, float.PositiveInfinity));
        }

        /// <summary>보낼 수 있게 된 지 성격만큼 지난 매니저 가운데, 조가 가장 적은 구역부터 하나씩.</summary>
        void ManagersSend(float now)
        {
            var best = -1;
            var fewest = int.MaxValue;
            for (var i = 0; i < zones.Length; i++)
            {
                if (managers[i] == Temper.None || !CanSend(i) || zones[i].kind == ZoneKind.Lesson && rookies < RookieGather || zones[i].kind == ZoneKind.Rest && tiredCount < RookieGather)
                {
                    sendableSince[i] = float.MaxValue;
                    continue;
                }
                if (sendableSince[i] > now) sendableSince[i] = now;
                var count = zones[i].kind == ZoneKind.Work ? TeamsIn(i, Duty.Work) : 0;
                if (now - sendableSince[i] < Delay(managers[i]) || count >= fewest) continue;
                best = i;
                fewest = count;
            }
            if (best < 0) return;
            sendableSince[best] = float.MaxValue;
            Send(best);
        }

        // ── 고르기 ────────────────────────────────────────────

        void BuildChooser()
        {
            chooser = ShowLabel.Create(canvas.transform, "", Paper, Ink, new Vector2(400f, 150f), 20f);
            chooser.pivot = new Vector2(0.5f, 1f); // 내보내기 줄은 아래로 늘어난다
            Choice(Temper.Hasty, "성급한\n<size=17>바로 보냄 · 빨리 지침</size>", new Vector2(-98f, -52f), new Vector2(188f, 84f));
            Choice(Temper.Kind, "다정한\n<size=17>느긋함 · 오래 버팀</size>", new Vector2(98f, -52f), new Vector2(188f, 84f));
            fireChip = Choice(Temper.None, "내보내기", new Vector2(0f, -122f), new Vector2(150f, 40f));
            chooser.gameObject.SetActive(false);
        }

        RectTransform Choice(Temper temper, string text, Vector2 at, Vector2 size)
        {
            var rect = ShowLabel.Create(chooser, text, temper == Temper.None ? Off : Color.white, Ink, size, 24f, () => Hire(choosing, temper));
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 1f);
            rect.anchoredPosition = at;
            return rect;
        }

        void PlaceChooser(float unit)
        {
            var shown = choosing >= 0;
            if (chooser.gameObject.activeSelf != shown) chooser.gameObject.SetActive(shown);
            if (!shown) return;
            chooser.SetAsLastSibling();
            chooser.localScale = Vector3.one * unit;
            var p = (Vector2)labels[choosing].position;
            var half = 205f * unit;
            chooser.position = new Vector2(Mathf.Clamp(p.x, half, Screen.width - half), p.y + (p.y > 560f * unit ? -92f : 205f) * unit); // 아래 단추 줄에 닿으면 위로
            var hired = managers[choosing] != Temper.None;
            fireChip.gameObject.SetActive(hired);
            chooser.sizeDelta = new Vector2(400f, hired ? 150f : 104f);
        }

        void WriteChip(int zone)
        {
            var temper = managers[zone];
            chips[zone].GetComponentInChildren<TextMeshProUGUI>().SetText(temper == Temper.None ? "매니저 고용" : $"자동 · {NameOf(temper)}");
            chips[zone].GetComponent<UIShape>().color = temper == Temper.None ? Paper : zones[zone].color;
        }
    }
}
