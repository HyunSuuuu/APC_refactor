using System.IO;
using APC.Data;
using Newtonsoft.Json.Linq;
using NUnit.Framework;
using UnityEngine;

namespace APC.Tests
{
    /// <summary>
    /// R8-3: 세이브 버전마다 픽스처 1개 → 최신 → 값 비교. 새 버전을 만들면 그 전 버전의 픽스처(`save_v{N}.json`)를 더하고 여기에 한 줄.
    /// 서버 세이브도 로컬 JSON이 된 뒤 같은 `SaveMigrations.Migrate`를 지난다.
    /// </summary>
    public sealed class SaveMigrationTests
    {
        static string Fixture(string name) => File.ReadAllText(Path.Combine(Application.dataPath, "Tests", "Fixtures", name));

        /// <summary>읽고 → 최신 → SaveDto. 최종 형태 세이브(2026-12-18, R0-3 기준선)의 값.</summary>
        static void AssertFinalForm(string json, SaveVersionCheck expected, int expectedFrom)
        {
            Assert.That(SaveMigrations.Migrate(json, out var migrated, out var from), Is.EqualTo(expected));
            Assert.That(from, Is.EqualTo(expectedFrom));
            var data = JsonUtility.FromJson<SaveDto>(migrated);
            Assert.That(data.user.version, Is.EqualTo(SaveMigrations.Current));
            Assert.That(data.region.level, Is.EqualTo(15));
            Assert.That(data.region.xp, Is.EqualTo(474500));
            Assert.That(data.user.day, Is.EqualTo(1));
            Assert.That(data.user.part, Is.EqualTo(1));
            Assert.That(data.user.guides.Length, Is.EqualTo(21));
            Assert.That(data.user.truckCounts, Is.EqualTo(new[] { 50, 18 }));
            Assert.That(data.user.forklifts, Is.EqualTo(4));
            Assert.That(data.staff.Length, Is.EqualTo(39));
            Assert.That(data.modules.Length, Is.EqualTo(98));
            var objects = 0;
            foreach (var m in data.modules) objects += m.objects.Length;
            Assert.That(objects, Is.EqualTo(330));
            Assert.That(data.region.belts.belts.Length, Is.EqualTo(6));
        }

        [Test]
        public void PreRelease12_MigratesToCurrent() => AssertFinalForm(Fixture("save_final_form.json").Replace("\"version\":11,", "\"version\":12,"), SaveVersionCheck.Migrated, SaveMigrations.PreRelease);

        [Test]
        public void V2_ReadsAsIs() => AssertFinalForm(Fixture("save_v2.json"), SaveVersionCheck.Current, 2);

        /// <summary>R14: v1(원본 개발 11 모양)은 하차장 · 팔레트 자리가 달라 새로 시작 (원본 M58 사용자 결정).</summary>
        [Test]
        public void V1_IsTooOld() => Assert.That(SaveMigrations.Migrate(Fixture("save_v1.json"), out _, out _), Is.EqualTo(SaveVersionCheck.TooOld));

        [Test]
        public void FutureVersion_IsNotRead()
        {
            var json = Fixture("save_v1.json").Replace("\"version\":1,", "\"version\":99,");
            Assert.That(SaveMigrations.Migrate(json, out var result, out var from), Is.EqualTo(SaveVersionCheck.Future));
            Assert.That(from, Is.EqualTo(99));
            Assert.That(result, Is.SameAs(json)); // 손대지 않음
        }

        /// <summary>개발 버전 4 ~ 11은 옛처럼 새로 시작 (미래 버전으로 보고 저장을 막으면 안 됨).</summary>
        [TestCase(4)]
        [TestCase(10)]
        [TestCase(11)]
        public void OldDevVersion_IsTooOld(int version)
        {
            var json = Fixture("save_final_form.json").Replace("\"version\":11,", $"\"version\":{version},");
            Assert.That(SaveMigrations.Migrate(json, out _, out _), Is.EqualTo(SaveVersionCheck.TooOld));
        }

        [Test]
        public void NoVersion_IsTooOld() => Assert.That(SaveMigrations.Migrate("{\"user\":{}}", out _, out _), Is.EqualTo(SaveVersionCheck.TooOld));

        /// <summary>shortcut 가드: 출시 버전이 개발 번호(4 ~ 11)에 닿으면 개발 버전 처리를 지워야 한다 — 안 그러면 새 세이브를 옛것으로 버린다.</summary>
        [Test]
        public void Current_IsBelowDevVersions() => Assert.That(SaveMigrations.Current, Is.LessThan(SaveMigrations.DevFirst));

        /// <summary>R8 완료 확인: 가짜 v1 → v2(필드 이름 바꾸기) 사슬로 옛 파일이 새 이름으로 읽힌다 — 진짜 `Current`는 그대로.</summary>
        [Test]
        public void FakeV1ToV2_RenamesField()
        {
            var chain = new ISaveMigration[] { new RenameUserField(1, 2, "padPaid", "piggyPaid") };
            var json = Fixture("save_v1.json").Replace("\"padPaid\":0", "\"padPaid\":123");
            Assert.That(SaveMigrations.Migrate(json, chain, 2, out var migrated, out var from), Is.EqualTo(SaveVersionCheck.Migrated));
            Assert.That(from, Is.EqualTo(1));
            var user = (JObject)JObject.Parse(migrated)["user"];
            Assert.That(user.Value<int>("version"), Is.EqualTo(2));
            Assert.That(user.Value<int>("piggyPaid"), Is.EqualTo(123));
            Assert.That(user["padPaid"], Is.Null);
        }

        sealed class RenameUserField : ISaveMigration
        {
            readonly string from, to;
            public RenameUserField(int fromVersion, int toVersion, string from, string to) { From = fromVersion; To = toVersion; this.from = from; this.to = to; }
            public int From { get; }
            public int To { get; }
            public void Apply(JObject save)
            {
                var user = (JObject)save["user"];
                user[to] = user[from];
                user.Remove(from);
            }
        }
    }
}
