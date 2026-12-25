using System.Collections.Generic;
using APC.Core;
using UnityEngine;
using VContainer;

namespace APC.Staff
{
    /// <summary>
    /// 교육 시설 (IdeaProposal 4.4): 교육자 자리 2 + 교육생 자리 n. 자리와 진행 표시만 — 규칙은 `TraitService`, 알바가 오가는 것은 `TrainingTripState`.
    /// </summary>
    public sealed class TrainingRoom : MonoBehaviour
    {
        Registration<TrainingRoom> registration;
        [Inject] void BindRegistry(Registry<TrainingRoom> registry) => registration.Bind(registry, this);

        [SerializeField, Tooltip("교육자 자리 (2)")] Transform[] teacherSeats;
        [SerializeField, Tooltip("교육생 자리")] Transform[] studentSeats;
        [SerializeField, Tooltip("진행 막대 (x 크기 0 ~ 1)")] Transform progressBar;
        [SerializeField] TMPro.TMP_Text label;

        /// <summary>지금 교육 (없으면 null).</summary>
        public TrainingSession Session { get; internal set; }

        public int TeacherCount => teacherSeats.Length;
        public int StudentCount => studentSeats.Length;

        internal Transform TeacherSeat(int index) => teacherSeats[index];
        internal Transform StudentSeat(int index) => studentSeats[index];

        void OnEnable() => registration.Enable(this);
        void OnDisable() => registration.Disable(this);

        internal void Show(string text, float progress)
        {
            if (label != null && label.text != text) label.text = text;
            if (progressBar != null) progressBar.localScale = new Vector3(Mathf.Clamp01(progress), 1f, 1f);
        }
    }

    /// <summary>교육 한 번: 교육자 2 · 교육생 n · 지난 시간. 알바가 자리에 다 앉은 뒤부터 센다.</summary>
    public sealed class TrainingSession
    {
        public readonly TrainingRoom Room;
        public readonly List<StaffWorker> Teachers = new();
        public readonly List<StaffWorker> Students = new();
        public float Elapsed;
        public float Seconds;
        internal float StartedAt;

        public TrainingSession(TrainingRoom room) => Room = room;

        public float Progress => Seconds > 0f ? Mathf.Clamp01(Elapsed / Seconds) : 1f;

        internal bool IsTeacher(StaffWorker worker) => Teachers.Contains(worker);

        internal Transform SeatOf(StaffWorker worker)
        {
            var i = Teachers.IndexOf(worker);
            if (i >= 0) return Room.TeacherSeat(i);
            i = Students.IndexOf(worker);
            return i >= 0 ? Room.StudentSeat(i) : null;
        }

        internal IEnumerable<StaffWorker> Everyone()
        {
            foreach (var worker in Teachers) yield return worker;
            foreach (var worker in Students) yield return worker;
        }
    }
}
