using System.IO;
using NUnit.Framework;
using UnityEngine;

namespace APC.Tests
{
    /// <summary>R1-1: 테스트 실행 확인 + R0-3 기준선 파일(Fixtures)이 읽히는지. 실제 규칙 테스트는 R1-3.</summary>
    public sealed class FixtureTests
    {
        static string Fixture(string name) => Path.Combine(Application.dataPath, "Tests", "Fixtures", name);

        [Test]
        public void PriceTable_HasHeaderAndRows()
        {
            var lines = File.ReadAllLines(Fixture("price_of.csv"));
            Assert.That(lines[1], Does.StartWith("id,price,priceRate,priceGroup,startCount,p1"));
            Assert.That(lines.Length - 2, Is.EqualTo(37)); // 설명 줄 + 머리 줄 빼고 오브젝트 37종
        }

        [Test]
        public void FinalFormSave_IsVersion11()
        {
            var json = File.ReadAllText(Fixture("save_final_form.json"));
            Assert.That(json, Does.Contain("\"version\":11"));
        }
    }
}
