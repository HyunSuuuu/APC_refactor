using APC.EditorTools;
using NUnit.Framework;
using UnityEngine;

namespace APC.Tests
{
    /// <summary>캐릭터 그늘 마스크 (`CharacterShadeMask`, 2026-12-31): TGA 알파가 PSD 픽셀의 제자리에 들어가고 색은 그대로다.</summary>
    public sealed class CharacterShadeMaskTests
    {
        // 2 × 2, 파일에 적힌 순서대로 알파 10 · 20 · 30 · 40
        static byte[] Tga(bool topFirst, byte bits = 32)
        {
            var bytes = new byte[18 + 16];
            (bytes[2], bytes[12], bytes[14], bytes[16], bytes[17]) = (2, 2, 2, bits, (byte)(topFirst ? 0x28 : 8));
            for (var i = 0; i < 4; i++) bytes[18 + i * 4 + 3] = (byte)((i + 1) * 10);
            return bytes;
        }

        static Color32[] Pixels(int count)
        {
            var pixels = new Color32[count];
            for (var i = 0; i < count; i++) pixels[i] = new Color32(1, 2, 3, 255);
            return pixels;
        }

        [TestCase(false, new[] { 10, 20, 30, 40 })]
        [TestCase(true, new[] { 30, 40, 10, 20 })] // 위 줄부터 적힌 파일은 뒤집는다
        public void CopiesAlpha_KeepsColor(bool topFirst, int[] expected)
        {
            var pixels = Pixels(4);
            Assert.IsTrue(CharacterShadeMask.TryApply(Tga(topFirst), pixels, 2, 2));
            for (var i = 0; i < 4; i++) Assert.AreEqual(new Color32(1, 2, 3, (byte)expected[i]), pixels[i]);
        }

        [Test]
        public void DifferentSize_PicksNearest()
        {
            var pixels = Pixels(16);
            Assert.IsTrue(CharacterShadeMask.TryApply(Tga(false), pixels, 4, 4));
            Assert.AreEqual((10, 20, 30, 40), ((int)pixels[0].a, (int)pixels[3].a, (int)pixels[12].a, (int)pixels[15].a));
        }

        [Test]
        public void UnreadableFile_ChangesNothing()
        {
            var pixels = Pixels(4);
            Assert.IsFalse(CharacterShadeMask.TryApply(Tga(false, 24), pixels, 2, 2));
            Assert.IsFalse(CharacterShadeMask.TryApply(new byte[5], pixels, 2, 2));
            Assert.AreEqual(255, pixels[0].a);
        }
    }
}
