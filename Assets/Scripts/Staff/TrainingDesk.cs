using System;
using System.Collections.Generic;
using APC.Core;
using APC.Data;
using APC.Site;
using APC.Visuals;
using TMPro;
using UnityEngine;
using VContainer;

namespace APC.Staff
{
    /// <summary>교육 종류 (GDD 10.6): 걷기 = 이동 · 운동 = 힘(헬스장) · 상담 = 스트레스 최대치(상담소).</summary>
    public enum Lesson { Walk, Gym, Counsel }

    /// <summary>
    /// 알바 교육장 (N6, GDD 10.6) — 씬 서비스, 새 물류센터만 (다른 씬은 null). 알바를 교육장에 놓으면 <see cref="Asked"/>로 고르는 창이 뜨고,
    /// 고르면 교육비를 내고 교육장에 배치된다. 교육장 옆에 도착한 때부터 시간이 가고, 끝나면 능력치 +1단계 · 대기로 돌아간다.
    /// 도중에 다른 일터로 옮기거나 · 해고하거나 · 교육장을 치우면 교육비를 돌려준다 `임시`.
    /// </summary>
    public sealed class TrainingDesk : MonoBehaviour
    {
        sealed class Course
        {
            public StaffWorker Worker;
            public PlacedObject Hall;
            public Lesson Lesson;
            public int Paid;
            public float Elapsed;
            public TextMeshPro Label;
        }

        const float Near = 12f;         // 교육장에서 이만큼 안에 서 있으면 배우는 중 (m)
        const float LabelHeight = 9.5f; // `임시`

        [Inject] GameDatabase database;
        [Inject] StaffService staff;
        [Inject] Wallet wallet;
        [Inject] Toasts toasts;
        [Inject] Registry<PlacedObject> placedObjects;
        readonly List<Course> courses = new();

        /// <summary>알바를 교육장에 놓았다 — 화면이 고르는 창을 띄운다.</summary>
        public event Action<StaffWorker, PlacedObject> Asked;

        public static TrainingDesk Create(IObjectResolver resolver)
        {
            var desk = new GameObject(nameof(TrainingDesk)).AddComponent<TrainingDesk>();
            resolver.Inject(desk);
            return desk;
        }

        public static string Name(Lesson lesson) => lesson switch { Lesson.Walk => "걷기", Lesson.Gym => "운동", _ => "상담" };
        public static string StatName(Lesson lesson) => lesson switch { Lesson.Walk => "이동", Lesson.Gym => "힘", _ => "스트레스 최대치" };
        public static int Level(StaffStats stats, Lesson lesson) => lesson switch { Lesson.Walk => stats.moveSpeed, Lesson.Gym => stats.carry, _ => stats.stressMax };

        public int Price(StaffWorker worker, Lesson lesson) => database.Center.TrainingPricePerStep * Level(worker.Stats, lesson);

        /// <summary>교육을 못 하는 까닭. 할 수 있으면 null.</summary>
        public string WhyNot(StaffWorker worker, PlacedObject hall, Lesson lesson)
        {
            if (Level(worker.Stats, lesson) >= database.Staff.StatMax) return "이미 최고 단계예요";
            if (lesson == Lesson.Gym && placedObjects.CountPlaced(CenterMap.Gym) == 0) return "헬스장이 필요해요";
            if (lesson == Lesson.Counsel && placedObjects.CountPlaced(CenterMap.Counsel) == 0) return "상담소가 필요해요";
            if (hall == null || worker.Post != hall && staff.FreeSeats(hall) <= 0) return "교육장에 자리가 없어요";
            return wallet.Cash.CurrentValue < Price(worker, lesson) ? "돈이 모자라요" : null;
        }

        /// <summary>알바를 교육장에 놓았다. 자리가 없으면 false (이미 배우는 중이면 그대로).</summary>
        public bool Ask(StaffWorker worker, PlacedObject hall)
        {
            if (worker.Post == hall) return true;
            if (staff.FreeSeats(hall) <= 0) return false;
            Asked?.Invoke(worker, hall);
            return false; // 고를 때까지는 하던 자리로
        }

        public bool TryStart(StaffWorker worker, PlacedObject hall, Lesson lesson)
        {
            if (worker == null || worker.Fired || WhyNot(worker, hall, lesson) != null || worker.Post == hall) return false;
            var price = Price(worker, lesson);
            if (!staff.AssignTo(worker, hall)) return false;
            wallet.TrySpend(price, SpendKind.Training);
            courses.Add(new Course { Worker = worker, Hall = hall, Lesson = lesson, Paid = price, Label = BuildLabel(hall) });
            return true;
        }

        void Update()
        {
            for (var i = courses.Count - 1; i >= 0; i--)
            {
                var course = courses[i];
                var worker = course.Worker;
                if (worker == null || worker.Fired || course.Hall == null || worker.Post != course.Hall)
                {
                    wallet.Refund(course.Paid, SpendKind.Training);
                    Close(i);
                    continue;
                }
                var learning = !worker.Dragged && worker.State is StaffWorker.Phase.Parked or StaffWorker.Phase.Waiting && !worker.Carrying
                    && StaffTargeting.FlatDistance(worker.transform.position, course.Hall.transform.position) < Near;
                Pose(worker, learning);
                if (learning)
                {
                    course.Elapsed += Time.deltaTime;
                    var toHall = course.Hall.transform.position - worker.transform.position;
                    toHall.y = 0f;
                    worker.transform.rotation = Quaternion.LookRotation(toHall); // 칠판을 본다
                }
                var left = database.Center.TrainingSeconds - course.Elapsed;
                course.Label.SetText(learning || course.Elapsed > 0f ? "교육 중 {0}초" : "기다리는 중", Mathf.Max(0, Mathf.CeilToInt(left)));
                if (left > 0f) continue;

                var stats = worker.Stats;
                if (course.Lesson == Lesson.Walk) stats.moveSpeed++;
                else if (course.Lesson == Lesson.Gym) stats.carry++;
                else stats.stressMax++;
                worker.Train(stats);
                Close(i);
                staff.MoveToReserve(worker);
                toasts.Show(ToastKind.Trained, database.AlbaMessage("msg_trained", $"{worker.Number}번", Name(course.Lesson)), worker.transform.position, $"{worker.Number}번");
            }
        }

        void Close(int index)
        {
            var course = courses[index];
            courses.RemoveAt(index);
            if (course.Worker != null) Pose(course.Worker, false);
            if (course.Label != null) Destroy(course.Label.gameObject);
        }

        static void Pose(StaffWorker worker, bool on)
        {
            if (worker.TryGetComponent<Characters.CharacterAnimator>(out var animator)) animator.UsePacking = on; // `임시` — 교육 동작 대기
        }

        TextMeshPro BuildLabel(PlacedObject hall)
        {
            var text = new GameObject("TrainingLabel").AddComponent<TextMeshPro>();
            text.transform.SetParent(hall.transform, false);
            text.transform.localPosition = Vector3.up * LabelHeight;
            if (database.Logistics.ScanFont != null) text.font = database.Logistics.ScanFont;
            text.fontSize = 10f;
            text.fontStyle = FontStyles.Bold;
            text.alignment = TextAlignmentOptions.Center;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.outlineWidth = 0.2f;
            text.outlineColor = Color.black;
            Billboard.AddTo(text.gameObject);
            return text;
        }
    }
}
